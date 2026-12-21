using System.Numerics;
using System.Security.Cryptography;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>کلید احراز هویت MTProto به‌همراه aux_hash و key_id.</summary>
public sealed class MtprotoAuthKey
{
    public byte[] Key { get; }
    public ulong AuxHash { get; }
    public byte[] KeyId { get; }

    public MtprotoAuthKey(byte[] key)
    {
        if (key.Length != 256)
            throw new ArgumentException("auth_key باید ۲۵۶ بایت باشد.");
        Key = key;
        var sha1 = SHA1.HashData(key);
        AuxHash = BitConverter.ToUInt64(sha1, 0);
        KeyId = sha1[12..20];
    }

    /// <summary>new_nonce_hash = SHA1(new_nonce(32 خام) + [number:u8] + aux_hash_LE)[4:20] به‌صورت LE signed long.</summary>
    public long CalcNewNonceHash(byte[] newNonce32, int number)
    {
        if (newNonce32.Length != 32)
            throw new ArgumentException("new_nonce باید دقیقاً ۳۲ بایت خام باشد.");
        var data = new byte[32 + 1 + 8];
        newNonce32.CopyTo(data, 0);
        data[32] = (byte)number;
        BitConverter.GetBytes(AuxHash).CopyTo(data, 33);
        var hash = SHA1.HashData(data);
        return BitConverter.ToInt64(hash, 4);
    }
}

/// <summary>
/// مشتق‌سازی کلیدها بر اساس الگوریتم دقیق MTProto 2.0 (راستی‌آزمایی‌شده با مرجع):
/// msg_key_large = SHA256(auth_key[88+x : 88+x+32] + plaintext)
/// msg_key = msg_key_large[8 : 24]
/// sha256a = SHA256(msg_key + auth_key[x : x+36])
/// sha256b = SHA256(auth_key[x+40 : x+76] + msg_key)
/// aes_key = sha256a[0:8] + sha256b[8:24] + sha256a[24:32]
/// aes_iv  = sha256b[0:8] + sha256a[8:24] + sha256b[24:32]
/// x = 0 برای کلاینت‌به‌سرور، 8 برای سرور‌به‌کلاینت.
/// </summary>
public static class MtprotoKeys
{
    /// <summary>auth_key_id = SHA1(auth_key)[12:20].</summary>
    public static byte[] AuthKeyId(byte[] authKey) => SHA1.HashData(authKey)[12..20];

    /// <summary>
    /// کلید/IV موقت مرحلهٔ دست‌دادن (الگوی generate_key_data_from_nonce با SHA1).
    /// ورودی‌ها باید ۱۶ و ۳۲ بایت خام باشند.
    /// </summary>
    public static (byte[] Key, byte[] Iv) GenerateKeyDataFromNonce(byte[] serverNonce16, byte[] newNonce32)
    {
        if (serverNonce16.Length != 16 || newNonce32.Length != 32)
            throw new ArgumentException("طول nonce ها نادرست است.");
        var h1 = SHA1.HashData(newNonce32.Concat(serverNonce16).ToArray());
        var h2 = SHA1.HashData(serverNonce16.Concat(newNonce32).ToArray());
        var h3 = SHA1.HashData(newNonce32.Concat(newNonce32).ToArray());

        var key = h1.Concat(h2.AsSpan(0, 12).ToArray()).ToArray();
        var iv = h2[12..20].Concat(h3).Concat(newNonce32.AsSpan(0, 4).ToArray()).ToArray();
        return (key, iv);
    }

    public static (byte[] MsgKey, byte[] AesKey, byte[] AesIv) DeriveSessionKeys(byte[] authKey, ReadOnlySpan<byte> plaintext, int x)
    {
        var msgKeyLarge = SHA256.HashData(authKey.AsSpan(88 + x, 32).ToArray().Concat(plaintext.ToArray()).ToArray());
        var msgKey = msgKeyLarge[8..24];
        var (aesKey, aesIv) = DeriveKeysFromMsgKey(authKey, msgKey, x);
        return (msgKey, aesKey, aesIv);
    }

    /// <summary>مشتق کلید/IV از msg_key (ساختار _calc_key مرجع: سه‌بخشی از دو SHA256).</summary>
    public static (byte[] AesKey, byte[] AesIv) DeriveKeysFromMsgKey(byte[] authKey, byte[] msgKey, int x)
    {
        var sha256a = SHA256.HashData(msgKey.Concat(authKey.AsSpan(x, 36).ToArray()).ToArray());
        var sha256b = SHA256.HashData(authKey.AsSpan(x + 40, 36).ToArray().Concat(msgKey).ToArray());
        var aesKey = sha256a[0..8].Concat(sha256b[8..24]).Concat(sha256a[24..32]).ToArray();
        var aesIv = sha256b[0..8].Concat(sha256a[8..24]).Concat(sha256b[24..32]).ToArray();
        return (aesKey, aesIv);
    }

    /// <summary>server_salt = new_nonce XOR server_nonce (۸ بایت اول).</summary>
    public static long ComputeNewServerSalt(byte[] newNonce32, byte[] serverNonce16)
    {
        var xored = new byte[8];
        for (var i = 0; i < 8; i++)
            xored[i] = (byte)(newNonce32[i] ^ serverNonce16[i]);
        return BitConverter.ToInt64(xored, 0);
    }
}
