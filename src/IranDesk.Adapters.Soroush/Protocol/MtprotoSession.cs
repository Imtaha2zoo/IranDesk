using System.Security.Cryptography;
using IranDesk.Core.Exceptions;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// فرستندهٔ نشست رمزنگاری‌شدهٔ MTProto 2.0 پس از دست‌دادن کلید:
/// [auth_key_id(8)] [msg_key(16)] [IGE( [salt(8)][session_id(8)][msg_id(8)][seq_no(4)][len(4)][body][padding] )]
/// </summary>
public sealed class MtprotoSession
{
    private readonly MtprotoAuthKey _authKey;
    private readonly byte[] _sessionId = MtprotoPrimitives.RandomBytes(8);
    private long _lastMsgId;
    private int _seqNo;
    private readonly object _lock = new();

    public long ServerSalt { get; set; }
    public long TimeOffsetSeconds { get; set; }
    public MtprotoAuthKey AuthKey => _authKey;

    public MtprotoSession(MtprotoAuthKey authKey, long serverSalt, int timeOffset)
    {
        _authKey = authKey;
        ServerSalt = serverSalt;
        TimeOffsetSeconds = timeOffset;
    }

    public byte[] BuildEncryptedMessage(byte[] body)
    {
        lock (_lock)
        {
            if (Environment.GetEnvironmentVariable("IRANDESK_SESSION_DUMP") == "1")
                DumpSessionInputs(body);
            var msgId = NextMsgId();
            var seqNo = NextSeqNo();
            var innerLen = 8 + 8 + 8 + 4 + 4 + body.Length;
            // padding مطابق الگوی مرجع: همیشه ≥ ۱۲ بایت و کل پیام مضرب ۱۶
            var padLen = ((16 - ((innerLen + 12) % 16)) % 16) + 12;
            var padded = innerLen + padLen;
            var plaintext = new byte[padded];
            BitConverter.GetBytes((ulong)ServerSalt).CopyTo(plaintext, 0);
            BitConverter.GetBytes((ulong)BitConverter.ToInt64(_sessionId, 0)).CopyTo(plaintext, 8);
            BitConverter.GetBytes((ulong)msgId).CopyTo(plaintext, 16);
            BitConverter.GetBytes(seqNo).CopyTo(plaintext, 24);
            BitConverter.GetBytes(body.Length).CopyTo(plaintext, 28);
            body.CopyTo(plaintext, 32);
            // padding تصادفی طبق پروتکل
            var padding = MtprotoPrimitives.RandomBytes(padded - innerLen);
            padding.CopyTo(plaintext, 32 + body.Length);

            var (msgKey, aesKey, aesIv) = MtprotoKeys.DeriveSessionKeys(_authKey.Key, plaintext, x: 0);
            var cipher = AesIgeCipher.Encrypt(plaintext, aesKey, aesIv);

            var result = new byte[8 + 16 + cipher.Length];
            _authKey.KeyId.CopyTo(result, 0);
            msgKey.CopyTo(result, 8);
            cipher.CopyTo(result, 24);
            return result;
        }
    }

    /// <summary>رمزگشایی پاسخ سرور و بازگرداندن بدنهٔ TL (بدون container).</summary>
    public byte[] DecryptServerResponse(byte[] encryptedMessage)
    {
        if (encryptedMessage.Length < 24 + 16)
            throw new AdapterNetworkException("پیام رمزشدهٔ سرور بسیار کوتاه است.");
        var keyId = encryptedMessage.AsSpan(0, 8).ToArray();
        if (!keyId.SequenceEqual(_authKey.KeyId))
            throw new AdapterNetworkException("auth_key_id پاسخ ناهمسان است.");

        var msgKey = encryptedMessage.AsSpan(8, 16).ToArray();
        var cipher = encryptedMessage[24..];

        var (aesKey, aesIv) = DeriveServerKeys(msgKey);
        var plaintext = AesIgeCipher.Decrypt(cipher, aesKey, aesIv);

        // راستی‌آزمایی msg_key بر اساس plaintext دریافتی
        var (expectedKey, _, _) = MtprotoKeys.DeriveSessionKeys(_authKey.Key, plaintext, x: 8);
        if (!expectedKey.AsSpan().SequenceEqual(msgKey))
            throw new AdapterNetworkException("msg_key پاسخ نامعتبر است — داده ممکن است دستکاری شده باشد.");

        var msgId = BitConverter.ToInt64(plaintext, 16);
        var bodyLen = BitConverter.ToInt32(plaintext, 28);
        if (bodyLen < 0 || 32 + bodyLen > plaintext.Length)
            throw new AdapterNetworkException("طول بدنهٔ پاسخ نامعتبر است.");
        return plaintext[32..(32 + bodyLen)];
    }

    private void DumpSessionInputs(byte[] body)
    {
        var msgId = NextMsgId();
        var seqNo = NextSeqNo();
        Console.Error.WriteLine("SDUMP authkey=" + Convert.ToHexString(_authKey.Key));
        Console.Error.WriteLine("SDUMP salt=" + ServerSalt.ToString());
        Console.Error.WriteLine("SDUMP session=" + BitConverter.ToInt64(_sessionId, 0));
        Console.Error.WriteLine("SDUMP msgid=" + msgId);
        Console.Error.WriteLine("SDUMP seq=" + seqNo);
        Console.Error.WriteLine("SDUMP body=" + Convert.ToHexString(body));
        Console.Error.WriteLine("SDUMP out=" + Convert.ToHexString(BuildEncryptedMessageInner(body, msgId, seqNo)));
    }

    private (byte[] Key, byte[] Iv) DeriveServerKeys(byte[] msgKey)
    {
        // برای مسیر سرور به کلاینت (x=8) کلید/IV با همان ساختار _calc_key مرجع مشتق می‌شود
        return MtprotoKeys.DeriveKeysFromMsgKey(_authKey.Key, msgKey, 8);
    }

    private long NextMsgId()
    {
        // msg_id صحیح MTProto ≈ unix_seconds × 2^32 و زوج برای پیام‌های کلاینت
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + TimeOffsetSeconds;
        var id = (now << 32) & ~1L;
        if (id <= _lastMsgId) id = _lastMsgId + 2;
        _lastMsgId = id;
        return id;
    }

    private byte[] BuildEncryptedMessageInner(byte[] body, long msgId, int seqNo)
    {
        var innerLen = 8 + 8 + 8 + 4 + 4 + body.Length;
        var padLen = ((16 - ((innerLen + 12) % 16)) % 16) + 12;
        var padded = innerLen + padLen;
        var plaintext = new byte[padded];
        BitConverter.GetBytes((ulong)ServerSalt).CopyTo(plaintext, 0);
        BitConverter.GetBytes((ulong)BitConverter.ToInt64(_sessionId, 0)).CopyTo(plaintext, 8);
        BitConverter.GetBytes((ulong)msgId).CopyTo(plaintext, 16);
        BitConverter.GetBytes(seqNo).CopyTo(plaintext, 24);
        BitConverter.GetBytes(body.Length).CopyTo(plaintext, 28);
        body.CopyTo(plaintext, 32);
        var padding = MtprotoPrimitives.RandomBytes(padded - innerLen);
        padding.CopyTo(plaintext, 32 + body.Length);

        var (msgKey, aesKey, aesIv) = MtprotoKeys.DeriveSessionKeys(_authKey.Key, plaintext, x: 0);
        var cipher = AesIgeCipher.Encrypt(plaintext, aesKey, aesIv);

        var result = new byte[8 + 16 + cipher.Length];
        _authKey.KeyId.CopyTo(result, 0);
        msgKey.CopyTo(result, 8);
        cipher.CopyTo(result, 24);
        return result;
    }

    private int NextSeqNo()
    {
        var seq = _seqNo * 2 + 1;
        _seqNo++;
        return seq;
    }
}
