using IranDesk.Core.Exceptions;
using IranDesk.Core.Models;

using System.Numerics;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// سازنده و تجزیه‌کنندهٔ TL متدهای احراز هویت سروش پلاس.
/// همهٔ شناسه‌های سازنده (constructor IDs) از کد تولیدشدهٔ TL پروتکل راستی‌آزمایی شده‌اند
/// (مستندات: docs/06-soroush-protocol-notes.md).
/// </summary>
public static class SoroushAuthTl
{
    // ---- متدهای درخواست ----
    public const uint AuthSendCode = 0xA677244F;
    public const uint AuthSignIn = 0x8D52A951;
    public const uint AuthCheckPassword = 0xD18B4D16;
    public const uint AuthLogOut = 0x3E72BA19;
    public const uint AuthResendCode = 0x3EF1A9BF;
    public const uint AccountGetPassword = 0x548A30F5;
    public const uint CodeSettingsCtor = 0xAD253D78;
    public const uint InputCheckPasswordSrpCtor = 0xD27FF082;
    public const uint VectorCtor = 0x1CB5C415;

    // ---- پاسخ‌ها ----
    public const uint AuthSentCode = 0x5E002502;
    public const uint AuthSentCodeSuccess = 0x2390FE44;
    public const uint AuthAuthorization = 0x2EA2C0D4;
    public const uint AuthAuthorizationSignUpRequired = 0x44747E9A;
    public const uint AccountPasswordCtor = 0x957B50FB;
    public const uint PasswordKdfAlgoCtor = 0x3A912D4A;
    public const uint UserCtor = 0x274DB727;
    public const uint UserEmptyCtor = 0xD3BC4B7A;
    public const uint RpcErrorCtor = 0x2144CA19;

    // ---------- پوشش استاندارد اولین درخواست ----------
    public const uint InvokeWithLayerCtor = 0xDA9B0D0D;
    public const uint InitConnectionCtor = 0xC7C5E67F;

    /// <summary>
    /// هر درخواست باید در InvokeWithLayer(190, InitConnection(...)) پیچیده شود؛
    /// در غیر این صورت سرور اتصال را می‌بندد (راستی‌آزمایی زنده).
    /// </summary>
    public static byte[] BuildInvokeWrapper(byte[] innerQuery, int apiId, string deviceModel,
        string systemVersion, string appVersion, string langCode)
    {
        var inner = new TlWriter();
        inner.WriteUInt(InitConnectionCtor);
        inner.WriteUInt(0); // flags: بدون proxy/params
        inner.WriteInt(apiId);
        inner.WriteString(deviceModel);
        inner.WriteString(systemVersion);
        inner.WriteString(appVersion);
        inner.WriteString(langCode);      // system_lang_code
        inner.WriteString("");            // lang_pack
        inner.WriteString(langCode);      // lang_code
        inner.WriteRawBytes(innerQuery);

        var w = new TlWriter();
        w.WriteUInt(InvokeWithLayerCtor);
        w.WriteInt(190); // لایهٔ پروتکل کلاینت وب رسمی
        w.WriteRawBytes(inner.ToArray());
        return w.ToArray();
    }

    // ---------- درخواست‌ها ----------

    /// <summary>auth.sendCode# a677244f phone api_id api_hash settings</summary>
    public static byte[] BuildSendCode(string phone, int apiId, string apiHash)
    {
        var w = new TlWriter();
        w.WriteUInt(AuthSendCode);
        w.WriteString(phone);
        w.WriteInt(apiId);
        w.WriteString(apiHash);
        // CodeSettings با همهٔ پرچم‌ها خالی (برنامهٔ دسکتاپ ما فلیش‌کال/فایربیس ندارد)
        w.WriteUInt(CodeSettingsCtor);
        w.WriteUInt(0); // flags = 0
        return w.ToArray();
    }

    /// <summary>auth.signIn# 8d52a951 flags phone phone_code_hash [phone_code]</summary>
    public static byte[] BuildSignIn(string phone, string phoneCodeHash, string? code)
    {
        var flags = 0u | (string.IsNullOrEmpty(code) ? 0u : 1u);
        var w = new TlWriter();
        w.WriteUInt(AuthSignIn);
        w.WriteUInt(flags);
        w.WriteString(phone);
        w.WriteString(phoneCodeHash);
        if ((flags & 1) != 0) w.WriteString(code!);
        return w.ToArray();
    }

    /// <summary>auth.checkPassword# d18b4d16 password:InputCheckPasswordSRP</summary>
    public static byte[] BuildCheckPassword(long srpId, byte[] a, byte[] m1)
    {
        var w = new TlWriter();
        w.WriteUInt(AuthCheckPassword);
        w.WriteUInt(InputCheckPasswordSrpCtor);
        w.WriteLong(srpId);
        w.WriteBytes(a);
        w.WriteBytes(m1);
        return w.ToArray();
    }

    /// <summary>auth.resendCode# 3ef1a9bf phone phone_code_hash</summary>
    public static byte[] BuildResendCode(string phone, string phoneCodeHash)
    {
        var w = new TlWriter();
        w.WriteUInt(AuthResendCode);
        w.WriteString(phone);
        w.WriteString(phoneCodeHash);
        return w.ToArray();
    }

    /// <summary>account.getPassword# 548a30f5 (بدون پارامتر)</summary>
    public static byte[] BuildGetPassword()
    {
        var w = new TlWriter();
        w.WriteUInt(AccountGetPassword);
        return w.ToArray();
    }

    /// <summary>auth.logOut# 3e72ba19</summary>
    public static byte[] BuildLogOut()
    {
        var w = new TlWriter();
        w.WriteUInt(AuthLogOut);
        return w.ToArray();
    }

    // ---------- تجزیهٔ پاسخ‌ها ----------

    public sealed class RpcErrorException : Exception
    {
        public int ErrorCode { get; }
        public string RpcMessage { get; }

        public RpcErrorException(int code, string message)
            : base($"RPC error {code}: {message}")
        {
            ErrorCode = code;
            RpcMessage = message;
        }
    }

    /// <summary>
    /// تجزیهٔ پاسخ یک متد احراز هویت؛ rpc_error را به استثنا تبدیل می‌کند.
    /// خروجی: سازندهٔ اصلی پاسخ + خوانندهٔ TL از ابتدای بدنهٔ آن.
    /// </summary>
    public static (uint Constructor, TlReader Reader) ParseResponse(byte[] body)
    {
        var reader = new TlReader(body);
        var ctor = reader.ReadUInt();
        if (ctor == RpcErrorCtor)
        {
            var code = reader.ReadInt();
            var message = reader.ReadString();
            throw new RpcErrorException(code, message);
        }
        return (ctor, reader);
    }

    /// <summary>تجزیهٔ auth.SentCode → phone_code_hash و timeout.</summary>
    public static AuthChallenge ParseSentCode(TlReader reader, string phone)
    {
        var flags = reader.ReadUInt();
        reader.Skip(4); // نوع کد (SentCodeType) — برای ورود با پیامک نیاز نیست
        var phoneCodeHash = reader.ReadString();
        DateTimeOffset? expires = null;
        if ((flags & 4) != 0)
        {
            var timeout = reader.ReadInt();
            expires = DateTimeOffset.UtcNow.AddSeconds(timeout);
        }
        return new AuthChallenge
        {
            NextStage = LoginStage.EnterCode,
            PhoneCodeHash = phoneCodeHash,
            CodeExpiresAt = expires,
            Phone = phone
        };
    }

    /// <summary>تجزیهٔ auth.Authorization → حساب کاربری.</summary>
    public static AuthResult ParseAuthorization(TlReader reader)
    {
        var flags = reader.ReadUInt();
        var setupPasswordRequired = (flags & 2) != 0;
        if ((flags & 2) != 0) reader.ReadInt(); // otherwise_relogin_days
        if ((flags & 1) != 0) reader.ReadInt(); // tmp_sessions
        if ((flags & 4) != 0) reader.ReadBytes(); // future_auth_token
        var account = ParseUser(reader);
        if (account is null)
            throw new AdapterNetworkException("کاربر در پاسخ Authorization نامعتبر بود.");
        return new AuthResult
        {
            Success = true,
            NextStage = setupPasswordRequired ? LoginStage.EnterSecondPassword : LoginStage.Authenticated,
            Account = account
        };
    }

    /// <summary>تجزیهٔ users.User یا UserEmpty → Account (فقط فیلدهای کلیدی).</summary>
    public static Account? ParseUser(TlReader reader)
    {
        var ctor = reader.ReadUInt();
        if (ctor == UserEmptyCtor)
        {
            var id = reader.ReadLong();
            return new Account { Id = id.ToString(), DisplayName = "" };
        }
        if (ctor != UserCtor)
            throw new AdapterNetworkException($"سازندهٔ کاربر ناشناخته: {ctor:X8}");
        var flags = reader.ReadUInt();
        reader.ReadUInt(); // flags2
        var userId = reader.ReadLong();
        string? firstName = null, lastName = null, username = null, phone = null;
        if ((flags & 1) != 0) reader.ReadLong(); // access_hash
        if ((flags & 2) != 0) firstName = reader.ReadString();
        if ((flags & 4) != 0) lastName = reader.ReadString();
        if ((flags & 8) != 0) username = reader.ReadString();
        if ((flags & 16) != 0) phone = reader.ReadString();
        // بقیهٔ فیلدها (photo و …) برای این مرحله مصرف نمی‌شوند
        return new Account
        {
            Id = userId.ToString(),
            DisplayName = ((firstName ?? "") + " " + (lastName ?? "")).Trim(),
            Username = username,
            Phone = phone ?? ""
        };
    }

    /// <summary>تجزیهٔ account.Password (شامل salt ها، g، p و پارامترهای SRP).</summary>
    public sealed class PasswordSrpParams
    {
        public required byte[] Salt1 { get; init; }
        public required byte[] Salt2 { get; init; }
        public required BigInteger G { get; init; }
        public required byte[] P { get; init; }
        public required byte[] SrpB { get; init; }
        public required long SrpId { get; init; }
        public string? Hint { get; init; }
    }

    public static PasswordSrpParams ParseAccountPassword(byte[] body)
    {
        var (ctor, reader) = ParseResponse(body);
        if (ctor != AccountPasswordCtor)
            throw new AdapterNetworkException("پاسخ account.getPassword نامعتبر بود.");
        var flags = reader.ReadUInt();
        if ((flags & 4) == 0)
            throw new IranDeskException("NO_PASSWORD", "حساب شما رمز دوم ندارد؛ نیازی به رمز دوم نیست.");
        var algoCtor = reader.ReadUInt();
        if (algoCtor != PasswordKdfAlgoCtor)
            throw new AdapterNetworkException("الگوریتم رمز دوم پشتیبانی نمی‌شود.");
        var salt1 = reader.ReadBytes();
        var salt2 = reader.ReadBytes();
        var g = reader.ReadInt();
        var p = reader.ReadBytes();
        var srpB = reader.ReadBytes();
        var srpId = reader.ReadLong();
        string? hint = (flags & 8) != 0 ? reader.ReadString() : null;
        return new PasswordSrpParams
        {
            Salt1 = salt1,
            Salt2 = salt2,
            G = g,
            P = p,
            SrpB = srpB,
            SrpId = srpId,
            Hint = hint
        };
    }
}
