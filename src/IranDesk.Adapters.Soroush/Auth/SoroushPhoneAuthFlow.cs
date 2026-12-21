using IranDesk.Adapters.Soroush.Protocol;
using IranDesk.Core.Exceptions;
using IranDesk.Core.Models;
using Microsoft.Extensions.Logging;

namespace IranDesk.Adapters.Soroush.Auth;

/// <summary>
/// جریان ورود حساب شخصی سروش پلاس با شمارهٔ موبایل:
/// ارسال کد → تأیید کد → (در صورت نیاز) رمز دوم با SRP.
/// نشست پس از موفقیت با DPAPI رمزنگاری و ذخیره می‌شود.
/// </summary>
public sealed class SoroushPhoneAuthFlow(SoroushProtocolClient protocol, Microsoft.Extensions.Logging.ILogger? logger = null)
{
    private string? _pendingPhone;
    private string? _pendingPhoneCodeHash;
    private SoroushAuthTl.PasswordSrpParams? _pendingSrpParams;

    /// <summary>مرحلهٔ جاری برای بازیابی وضعیت UI پس از بازگشت به برنامه.</summary>
    public LoginStage CurrentStage { get; private set; } = LoginStage.Failed;

    public string? PendingPhone => _pendingPhone;
    public string? PendingPhoneCodeHash => _pendingPhoneCodeHash;

    public async Task<AuthChallenge> StartAsync(string phoneE164, CancellationToken ct = default)
    {
        if (!protocol.IsConnected)
            await protocol.ConnectAsync(ct);

        _pendingPhone = phoneE164;
        var challenge = await protocol.SendCodeAsync(phoneE164, ct);
        _pendingPhoneCodeHash = challenge.PhoneCodeHash;
        CurrentStage = LoginStage.EnterCode;
        logger?.LogInformation("کد تأیید برای ورود ارسال شد.");
        return challenge;
    }

    public async Task ResendCodeAsync(CancellationToken ct = default)
    {
        if (_pendingPhone is null || _pendingPhoneCodeHash is null)
            throw new IranDeskException("NO_PENDING_AUTH", "ابتدا شمارهٔ موبایل را وارد کنید.");
        await protocol.ResendCodeAsync(_pendingPhone, _pendingPhoneCodeHash, ct);
    }

    public async Task<AuthResult> VerifyCodeAsync(string code, CancellationToken ct = default)
    {
        if (_pendingPhone is null || _pendingPhoneCodeHash is null)
            throw new IranDeskException("NO_PENDING_AUTH", "ابتدا شمارهٔ موبایل را وارد کنید.");

        try
        {
            var result = await protocol.SignInAsync(_pendingPhone, _pendingPhoneCodeHash, code, ct);
            CurrentStage = result.NextStage;
            return result;
        }
        catch (SoroushAuthTl.RpcErrorException ex) when (
            ex.RpcMessage.Contains("SESSION_PASSWORD_NEEDED", StringComparison.OrdinalIgnoreCase))
        {
            // رمز دوم فعال است؛ پارامترهای SRP را بگیر
            _pendingSrpParams = await protocol.GetPasswordParamsAsync(ct);
            CurrentStage = LoginStage.EnterSecondPassword;
            return new AuthResult
            {
                Success = false,
                NextStage = LoginStage.EnterSecondPassword,
                ErrorMessage = null
            };
        }
        catch (SoroushAuthTl.RpcErrorException ex)
        {
            CurrentStage = LoginStage.Failed;
            throw MapRpcError(ex);
        }
    }

    public async Task<AuthResult> SubmitSecondPasswordAsync(string password, CancellationToken ct = default)
    {
        if (_pendingSrpParams is null)
            throw new IranDeskException("NO_PENDING_SRP", "ابتدا کد تأیید را تأیید کنید.");

        try
        {
            var result = await protocol.CheckPasswordAsync(_pendingSrpParams, System.Text.Encoding.UTF8.GetBytes(password), ct);
            CurrentStage = LoginStage.Authenticated;
            _pendingSrpParams = null;
            return result;
        }
        catch (InvalidOperationException ex)
        {
            throw new AuthException(AuthErrorKind.InvalidSecondPassword, "رمز دوم نادرست است؛ دوباره تلاش کنید.", ex);
        }
        catch (SoroushAuthTl.RpcErrorException ex)
        {
            throw MapRpcError(ex);
        }
    }

    private static AuthException MapRpcError(SoroushAuthTl.RpcErrorException ex) => ex.RpcMessage switch
    {
        var m when m.Contains("PHONE_NUMBER_INVALID", StringComparison.OrdinalIgnoreCase) =>
            new AuthException(AuthErrorKind.InvalidPhone, "شمارهٔ موبایل نامعتبر است."),
        var m when m.Contains("PHONE_CODE_INVALID", StringComparison.OrdinalIgnoreCase) =>
            new AuthException(AuthErrorKind.InvalidCode, "کد تأیید نادرست است."),
        var m when m.Contains("PHONE_CODE_EXPIRED", StringComparison.OrdinalIgnoreCase) =>
            new AuthException(AuthErrorKind.CodeExpired, "کد تأیید منقضی شده است؛ کد جدید بگیرید."),
        var m when m.Contains("FLOOD_WAIT", StringComparison.OrdinalIgnoreCase) =>
            new AuthException(AuthErrorKind.FloodWait, "تلاش بیش از حد؛ چند دقیقه صبر کنید و دوباره امتحان کنید."),
        var m when m.Contains("PASSWORD_HASH_INVALID", StringComparison.OrdinalIgnoreCase) =>
            new AuthException(AuthErrorKind.InvalidSecondPassword, "رمز دوم نادرست است."),
        _ => new AuthException(AuthErrorKind.Unknown, $"خطای سرویس: {ex.RpcMessage}", ex)
    };
}
