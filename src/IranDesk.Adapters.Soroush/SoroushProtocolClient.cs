using System.Numerics;
using IranDesk.Adapters.Soroush.Auth;
using IranDesk.Adapters.Soroush.Protocol;
using IranDesk.Core.Exceptions;
using IranDesk.Core.Models;
using Microsoft.Extensions.Logging;

namespace IranDesk.Adapters.Soroush;

/// <summary>
/// کلاینت پروتکل سروش پلاس: مدیریت اتصال، دست‌دادن کلید، نشست رمزنگاری‌شده و متدهای TL احراز هویت.
/// متدهای پیام‌رسانی (messages.*) در فاز بعدی روی همین زیرساخت اضافه می‌شوند (docs/05-adapter-roadmap.md).
/// </summary>
public sealed class SoroushProtocolClient(ILogger? logger = null) : IAsyncDisposable
{
    private ObfuscatedConnection? _connection;
    private MtprotoSession? _session;
    private readonly SemaphoreSlim _requestGate = new(1, 1);

    public bool IsConnected => _connection?.IsConnected == true;
    public bool HasSession => _session is not null;

    /// <summary>اتصال و (در صورت نیاز) دست‌دادن کلید احراز.</summary>
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (_connection?.IsConnected == true) return;
        await DisconnectAsync();

        var connection = new ObfuscatedConnection();
        await connection.ConnectAsync(ct);

        _session = _session; // preserve existing session if restored
        var session = _session;
        if (session is null)
        {
            logger?.LogInformation("دست‌دادن کلید احراز MTProto آغاز می‌شود…");
            var handshake = new MtprotoAuthKeyHandshake(connection, logger);
            var (key, salt, offset) = await handshake.ExecuteAsync(ct);
            _session = new MtprotoSession(key, salt, offset);
            logger?.LogInformation("کلید احراز و salt سرور آماده شد.");
        }
        _connection = connection;
        // توجه: حلقهٔ دریافت پس‌زمینه در این نسخه شروع نمی‌شود؛ چون با خواندن pull-based
        // داخل InvokeAsync تداخل (race) ایجاد می‌کرد و پاسخ‌های sendCode/signIn را
        // «می‌دزدید» — یکی از دلایل ناموفق بودن اتصال در نسخهٔ قبل.
        // رویدادهای خودجوش سرور در فاز بعدی (لایهٔ messages.* / updates) با هماهنگ‌سازی
        // خواندن فعال می‌شود.
    }

    /// <summary>بازنشانی نشست (پس از خروج).</summary>
    public void ResetSession()
    {
        _session = null;
    }

    /// <summary>دادهٔ نشست فعال برای ذخیرهٔ امن (کلید احراز + salt).</summary>
    public (byte[] AuthKey, long ServerSalt)? GetActiveSessionData()
        => _session is { } s ? (s.AuthKey.Key, s.ServerSalt) : null;

    /// <summary>بازنشانی کامل برای اتصال مجدد با نشست ذخیره‌شده.</summary>
    public void AttachRestoredSession(MtprotoSession session) => _session = session;

    /// <summary>ارسال یک درخواست TL و دریافت نتیجهٔ RPC با پمپاژ پیام‌های خدماتی سرور.</summary>
    public async Task<byte[]> InvokeAsync(byte[] tlRequest, CancellationToken ct = default)
    {
        if (_connection is null || !_connection.IsConnected || _session is null)
            throw new AdapterNetworkException("ابتدا به سرور سروش پلاس متصل شوید.");

        await _requestGate.WaitAsync(ct);
        try
        {
            var wrapped = SoroushAuthTl.BuildInvokeWrapper(tlRequest,
                SoroushEndpoints.ApiId, SoroushEndpoints.DeviceModel,
                SoroushEndpoints.SystemVersion, SoroushEndpoints.AppVersion, SoroushEndpoints.LangCode);
            var encrypted = _session.BuildEncryptedMessage(wrapped);
            await _connection.SendPacketAsync(encrypted, ct);

            var resends = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var response = await _connection.ReceivePacketAsync(ct);
                var body = _session.DecryptServerResponse(response);

                var result = ProcessServerBody(body);
                if (result is not null)
                    return result;

                if (_pendingResend)
                {
                    _pendingResend = false;
                    if (++resends > 3)
                        throw new AdapterNetworkException("سرور بیش از حد salt نامعتبر برگرداند.");
                    encrypted = _session.BuildEncryptedMessage(wrapped);
                    await _connection.SendPacketAsync(encrypted, ct);
                }
            }
        }
        finally
        {
            _requestGate.Release();
        }
    }

    private bool _pendingResend;

    /// <summary>
    /// پردازش بدنهٔ رمزگشایی‌شدهٔ سرور: container/new_session/bad_salt/rpc_result/gzip.
    /// خروجی: بدنهٔ نتیجهٔ RPC برای درخواست جاری یا null اگر پیام خدمتی بود.
    /// </summary>
    private byte[]? ProcessServerBody(byte[] body)
    {
        var reader = new TlReader(body);
        var ctor = reader.ReadUInt();
        switch (ctor)
        {
            case HandshakeTl.MessageContainer:
            {
                var count = reader.ReadInt();
                byte[]? found = null;
                for (var i = 0; i < count; i++)
                {
                    reader.ReadLong(); // msg_id
                    reader.ReadInt();  // seq_no
                    var len = reader.ReadInt();
                    var inner = reader.ReadRawBytes(len);
                    var sub = ProcessServerBody(inner);
                    found ??= sub;
                }
                return found;
            }
            case HandshakeTl.NewSessionCreated:
            {
                reader.Skip(8 + 8); // first_msg_id + unique_id
                var salt = reader.ReadLong();
                _session.ServerSalt = salt;
                _lastKnownSalt = salt;
                return null;
            }
            case HandshakeTl.BadServerSalt:
            {
                reader.Skip(8 + 4 + 4); // bad_msg_id + bad_msg_seqno + error_code
                var newSalt = reader.ReadLong();
                _session.ServerSalt = newSalt;
                _lastKnownSalt = newSalt;
                _pendingResend = true;
                return null;
            }
            case HandshakeTl.GzipPacked:
            {
                var packed = reader.ReadBytes();
                var unpacked = DecompressGzip(packed);
                return ProcessServerBody(unpacked);
            }
            case HandshakeTl.RpcResult:
            {
                reader.Skip(8); // req_msg_id
                var innerCtor = reader.ReadUInt();
                if (innerCtor == HandshakeTl.GzipPacked)
                {
                    var packed = reader.ReadBytes();
                    var unpacked = DecompressGzip(packed);
                    return unpacked;
                }
                // بازگرداندن کل نتیجه (شامل سازنده)
                var rest = body[(int)reader.Position..];
                return rest;
            }
            default:
                return null; // pong/msgs_ack/ping و سایر پیام‌های خدمتی
        }
    }

    private long? _lastKnownSalt;

    private static byte[] DecompressGzip(byte[] packed)
    {
        using var input = new MemoryStream(packed);
        using var gzip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    // ---------- متدهای احراز هویت ----------

    public async Task<AuthChallenge> SendCodeAsync(string phoneE164, CancellationToken ct = default)
    {
        var body = await InvokeAsync(SoroushAuthTl.BuildSendCode(phoneE164, SoroushEndpoints.ApiId, SoroushEndpoints.ApiHash), ct);
        var (ctor, reader) = SoroushAuthTl.ParseResponse(body);
        if (ctor != SoroushAuthTl.AuthSentCode)
            throw new AdapterNetworkException($"پاسخ غیرمنتظره برای sendCode: {ctor:X8}");
        return SoroushAuthTl.ParseSentCode(reader, phoneE164);
    }

    public async Task<AuthResult> SignInAsync(string phoneE164, string phoneCodeHash, string code, CancellationToken ct = default)
    {
        var body = await InvokeAsync(SoroushAuthTl.BuildSignIn(phoneE164, phoneCodeHash, code), ct);
        var (ctor, reader) = SoroushAuthTl.ParseResponse(body);
        return ctor switch
        {
            SoroushAuthTl.AuthAuthorization => SoroushAuthTl.ParseAuthorization(reader),
            SoroushAuthTl.AuthAuthorizationSignUpRequired =>
                throw new IranDeskException("SIGNUP_REQUIRED", "این شماره در سروش پلاس ثبت‌نام نشده است؛ ابتدا در اپ موبایل ثبت‌نام کنید."),
            _ => throw new AdapterNetworkException($"پاسخ غیرمنتظره برای signIn: {ctor:X8}")
        };
    }

    public async Task<SoroushAuthTl.PasswordSrpParams> GetPasswordParamsAsync(CancellationToken ct = default)
    {
        var body = await InvokeAsync(SoroushAuthTl.BuildGetPassword(), ct);
        return SoroushAuthTl.ParseAccountPassword(body);
    }

    public async Task<AuthResult> CheckPasswordAsync(SoroushAuthTl.PasswordSrpParams srpParams, byte[] password, CancellationToken ct = default)
    {
        var (srpId, a, m1) = SrpAuth.ComputeCheckFull(
            srpParams.Salt1, srpParams.Salt2, srpParams.G, srpParams.P, srpParams.SrpB, srpParams.SrpId, password);
        var body = await InvokeAsync(SoroushAuthTl.BuildCheckPassword(srpId, a, m1), ct);
        var (ctor, reader) = SoroushAuthTl.ParseResponse(body);
        if (ctor != SoroushAuthTl.AuthAuthorization)
            throw new AdapterNetworkException($"پاسخ غیرمنتظره برای checkPassword: {ctor:X8}");
        return SoroushAuthTl.ParseAuthorization(reader);
    }

    public async Task<bool> LogOutAsync(CancellationToken ct = default)
    {
        var body = await InvokeAsync(SoroushAuthTl.BuildLogOut(), ct);
        return true;
    }

    public Task ResendCodeAsync(string phone, string phoneCodeHash, CancellationToken ct = default)
        => InvokeAsync(SoroushAuthTl.BuildResendCode(phone, phoneCodeHash), ct);

    private async Task ReceiveLoopAsync(ObfuscatedConnection connection, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && connection.IsConnected)
            {
                var packet = await connection.ReceivePacketAsync(ct);
                if (_session is not null)
                {
                    try
                    {
                        var body = _session.DecryptServerResponse(packet);
                        OnServerMessage(body);
                    }
                    catch (Exception ex)
                    {
                        logger?.LogDebug("پیام غیرقابل رمزگشایی از سرور (ممکن است متعلق به نشست دیگری باشد): {Error}", ex.Message);
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            logger?.LogWarning("حلقهٔ دریافت نشست متوقف شد: {Error}", ex.Message);
        }
    }

    /// <summary>رویدادهای خودجوش سرور (به‌روزرسانی‌ها) — فاز بعدی در messages layer مصرف می‌شود.</summary>
    public event EventHandler<byte[]>? ServerMessageReceived;

    private void OnServerMessage(byte[] body) => ServerMessageReceived?.Invoke(this, body);

    public async Task DisconnectAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _requestGate.Dispose();
    }
}
