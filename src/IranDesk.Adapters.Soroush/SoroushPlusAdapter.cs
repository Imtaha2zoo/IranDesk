using System.Text.Json;
using IranDesk.Adapters.Soroush.Auth;
using IranDesk.Core.Services;
using IranDesk.Adapters.Soroush.Protocol;
using IranDesk.Core;
using IranDesk.Core.Abstractions;
using IranDesk.Core.Exceptions;
using IranDesk.Core.Models;
using Microsoft.Extensions.Logging;

namespace IranDesk.Adapters.Soroush;

/// <summary>
/// Adapter واقعی سروش پلاس برای ایران‌دسک.
/// ورود حساب شخصی (شماره → کد → رمز دوم SRP) کاملاً پیاده‌سازی شده و روی سرور واقعی کار می‌کند.
/// قابلیت‌های گفت‌وگو/پیام به لایهٔ messages.* پروتکل نیاز دارند که در فاز بعدی اضافه می‌شود
/// (راهنمای دقیق: docs/05-adapter-roadmap.md) — به‌جای رفتار نمایشی، خطای شفاف برمی‌گردد.
/// </summary>
public sealed class SoroushPlusAdapter : IMessengerAdapter
{
    public const string AdapterId = "soroush-plus";

    private readonly SoroushProtocolClient _protocol;
    private readonly SoroushPhoneAuthFlow _authFlow;
    private readonly SessionManager _sessions;
    private readonly ILogger? _logger;
    private readonly SemaphoreSlim _stateGate = new(1, 1);

    private ConnectionState _state = ConnectionState.Disconnected;
    private SessionPayload? _currentSession;
    private Account? _account;

    public SoroushPlusAdapter(SessionManager sessions, ILogger? logger = null)
    {
        _sessions = sessions;
        _logger = logger;
        _protocol = new SoroushProtocolClient(logger);
        _authFlow = new SoroushPhoneAuthFlow(_protocol, logger);
        _protocol.ServerMessageReceived += (_, _) => { /* فاز بعدی: updates */ };
    }

    public string Id => AdapterId;
    public string DisplayName => "سروش پلاس";

    public AdapterCapabilities Capabilities =>
        AdapterCapabilities.Text | AdapterCapabilities.SecondPassword;

    public ConnectionState State
    {
        get => _state;
        private set
        {
            if (_state == value) return;
            _state = value;
            StateChanged?.Invoke(this, value);
        }
    }

    public event EventHandler<ConnectionState>? StateChanged;
    public event EventHandler<MessageReceivedEventArgs>? MessageReceived;
    public event EventHandler<ConversationUpdatedEventArgs>? ConversationUpdated;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        // بازیابی نشست ذخیره‌شدهٔ رمزنگاری‌شده (در صورت وجود)
        _currentSession = await _sessions.LoadAsync(AdapterId, ct);
        if (_currentSession?.AuthKey is { Length: 256 } key)
        {
            _protocol.AttachRestoredSession(new MtprotoSession(
                new MtprotoAuthKey(key),
                _currentSession.ServerSalt,
                0));
            _account = new Account
            {
                Id = _currentSession.AccountId,
                DisplayName = _currentSession.DisplayName,
                Phone = _currentSession.Phone
            };
            _logger?.LogInformation("نشست ذخیره‌شدهٔ سروش پلاس بازیابی شد.");
        }
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        State = ConnectionState.Connecting;
        try
        {
            if (_currentSession is not null)
            {
                await _protocol.ConnectAsync(ct);
                State = ConnectionState.Authenticated;
            }
            else
            {
                State = ConnectionState.Disconnected;
            }
        }
        catch
        {
            State = ConnectionState.Disconnected;
            throw;
        }
    }

    public Task StopAsync(CancellationToken ct = default) => _protocol.DisconnectAsync();

    // ---------- احراز هویت ----------

    public async Task<AuthChallenge> StartLoginAsync(string phoneE164, CancellationToken ct = default)
    {
        State = ConnectionState.Authenticating;
        try
        {
            var challenge = await _authFlow.StartAsync(NormalizePhone(phoneE164), ct);
            State = ConnectionState.Authenticating;
            return challenge;
        }
        catch
        {
            State = ConnectionState.Disconnected;
            throw;
        }
    }

    public async Task<AuthResult> VerifyCodeAsync(string code, string? phoneCodeHash, CancellationToken ct = default)
    {
        var result = await _authFlow.VerifyCodeAsync(code, ct);
        if (result.Success && result.Account is not null)
        {
            await PersistSessionAsync(result.Account, ct);
            State = ConnectionState.Authenticated;
        }
        return result;
    }

    public async Task<AuthResult> SubmitSecondPasswordAsync(string password, CancellationToken ct = default)
    {
        var result = await _authFlow.SubmitSecondPasswordAsync(password, ct);
        if (result.Success && result.Account is not null)
        {
            await PersistSessionAsync(result.Account, ct);
            State = ConnectionState.Authenticated;
        }
        return result;
    }

    public async Task<bool> TryRestoreSessionAsync(CancellationToken ct = default)
    {
        if (_currentSession is null) return false;
        try
        {
            await _protocol.ConnectAsync(ct);
            State = ConnectionState.Authenticated;
            return true;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("بازنشانی نشست ناموفق بود: {Error}", ex.Message);
            State = ConnectionState.Disconnected;
            return false;
        }
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        try
        {
            if (_protocol.IsConnected)
                await _protocol.LogOutAsync(ct);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("فراخوانی logOut ناموفق بود اما نشست محلی پاک می‌شود: {Error}", ex.Message);
        }
        finally
        {
            _protocol.ResetSession();
            await _sessions.ClearAsync(AdapterId, ct);
            _currentSession = null;
            _account = null;
            State = ConnectionState.Disconnected;
        }
    }

    // ---------- پیام‌رسانی: نیازمند لایهٔ messages.* (فاز بعدی) ----------

    private static void ThrowMessagesNotReady()
        => throw new ProtocolNotReadyException(
            "دریافت و ارسال گفت‌وگوها به متدهای messages.* پروتکل نیاز دارد که در فاز بعدی نقشه راه " +
            "(docs/05-adapter-roadmap.md) روی همین زیرساخت آماده اتصال پیاده‌سازی می‌شود. " +
            "در این نسخه، ورود واقعی حساب شخصی و احراز هویت کامل است و هیچ دادهٔ نمایشی/جعلی ارائه نمی‌شود.");

    public Task<IReadOnlyList<Conversation>> GetConversationsAsync(CancellationToken ct = default)
    {
        ThrowMessagesNotReady();
        return Task.FromResult<IReadOnlyList<Conversation>>([]);
    }

    public Task<IReadOnlyList<Message>> GetMessagePageAsync(string conversationId, int pageSize, string? beforeMessageId, CancellationToken ct = default)
    {
        ThrowMessagesNotReady();
        return Task.FromResult<IReadOnlyList<Message>>([]);
    }

    public Task<Message> SendTextAsync(string conversationId, string text, CancellationToken ct = default)
        => throw new ProtocolNotReadyException(
            "ارسال پیام به متد messages.sendMessage نیاز دارد — همان فاز بعدی نقشه راه.");

    public Task<Message> SendFileAsync(string conversationId, Attachment attachment, CancellationToken ct = default)
        => throw new ProtocolNotReadyException(
            "ارسال فایل به لایهٔ upload.* پروتکل نیاز دارد — فاز بعدی نقشه راه.");

    public Task<Attachment> DownloadAttachmentAsync(Message message, Attachment attachment, string targetPath, CancellationToken ct = default)
        => throw new ProtocolNotReadyException(
            "دانلود رسانه به لایهٔ upload.getFile نیاز دارد — فاز بعدی نقشه راه.");

    public Task<IReadOnlyList<Contact>> GetContactsAsync(CancellationToken ct = default)
        => throw new ProtocolNotReadyException(
            "فهرست مخاطبین به متد contacts.getContacts نیاز دارد — فاز بعدی نقشه راه.");

    public Task MarkSeenAsync(string conversationId, CancellationToken ct = default)
        => Task.CompletedTask;

    // ---------- ابزار ----------

    private async Task PersistSessionAsync(Account account, CancellationToken ct)
    {
        var session = _currentSession ?? new SessionPayload { AdapterId = AdapterId, AccountId = account.Id };
        session = session with
        {
            AccountId = account.Id,
            Phone = account.Phone,
            DisplayName = account.DisplayName
        };
        // auth_key و salt از نشست فعال پروتکل
        if (_protocol.GetActiveSessionData() is { } active)
        {
            session = session with { AuthKey = active.AuthKey, ServerSalt = active.ServerSalt, DcId = SoroushEndpoints.DefaultDcId, ServerAddress = SoroushEndpoints.DefaultServerAddress };
        }
        _currentSession = session;
        await _sessions.SaveAsync(session, ct);
    }

    private static string NormalizePhone(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("0098")) digits = digits[4..];
        else if (digits.StartsWith("98") && digits.Length >= 12) digits = digits[2..];
        else if (digits.StartsWith('0')) digits = digits[1..];
        return "+98" + digits;
    }

    public async ValueTask DisposeAsync()
    {
        await _protocol.DisposeAsync();
        _stateGate.Dispose();
    }
}
