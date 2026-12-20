using System.Numerics;
using System.Security.Cryptography;
using IranDesk.Adapters.Soroush;
using IranDesk.Adapters.Soroush.Auth;
using IranDesk.Adapters.Soroush.Protocol;
using Xunit;

namespace IranDesk.Tests;

/// <summary>
/// تست انتها‌به‌انتهای ریاضیات SRP رمز دوم:
/// کلاینت M1 را با الگوریتم پروتکل می‌سازد و «شبیه‌ساز سرور» آن را با مسیر مستقل راستی‌آزمایی می‌کند.
/// p و g مقادیر استاندارد تست (پایهٔ ۲۰۴۸ بیتی الگوی MTProto در اختیار سرور واقعی است؛
/// اینجا p تستی ۵۱۲ بیتی اول با شرط g صادق استفاده می‌شود فقط برای سرعت تست).
/// </summary>
public class SrpTests
{
    private static readonly byte[] TestPrime =
        Convert.FromHexString(
            "C71CAEB9C6B1C9048E6C522F70F13F73980D40238E3E21C14934D037563D930F48198A0AA7C14058229493D22530F4DBFA336F6E0AC925139543AED44CCE7C3720FD51F69458705AC68CD4FE6B6B13ABDC9746512969328454F18FAF8C595F642477FE96BB2A941D5BCD1D4AC8CC49880708FA9B378E3C4F3A9060BEE67CF9A4A4A695811051907E162753B56B0F6B410DBA74D8A84B2A14B3144E0EF1284754FD17ED950D5965B4B9DD46582DB1178D169C6BC465B0D6FF9CA3928FEF5B9AE4E418FC15E83EBEA0F87FA9FF5EED70050DED2849F47BF959D956850CE929851F0D8115F635B105EE2E4E15D04B2454BF6F4FADF034B10403119CD8E3B92FCC5B");

    [Fact]
    public void Srp_Client_M1_Is_Verified_By_Server_Simulation()
    {
        var salt1 = MtprotoPrimitives.RandomBytes(16);
        var salt2 = MtprotoPrimitives.RandomBytes(16);
        var g = (BigInteger)2;
        var p = MtprotoPrimitives.FromBigEndianUnsigned(TestPrime);
        var password = "رمز دوم تستی"u8.ToArray();

        // ---- سرور: تولید B و بررسی M1 ----
        var x = MtprotoPrimitives.FromBigEndianUnsigned(SrpAuth.ComputePasswordHash(salt1, salt2, password));
        var v = BigInteger.ModPow(g, x, p);
        var b = MtprotoPrimitives.RandomUnsigned(256);
        var k = MtprotoPrimitives.FromBigEndianUnsigned(Sha256(Padded(p), Padded(g)));

        var gB = BigInteger.ModPow(g, b, p);
        var srpB = Padded((k * v + gB) % p);
        var srpId = 12345L;

        // ---- کلاینت: compute_check ----
        var (id, aBytes, m1) = SrpAuth.ComputeCheckFull(salt1, salt2, g, TestPrime, srpB, srpId, password);
        Assert.Equal(srpId, id);

        // ---- سرور: راستی‌آزمایی مستقل M1 ----
        var bigA = MtprotoPrimitives.FromBigEndianUnsigned(aBytes);
        var bigB = MtprotoPrimitives.FromBigEndianUnsigned(srpB);
        var u = MtprotoPrimitives.FromBigEndianUnsigned(Sha256(Padded(bigA), Padded(bigB)));
        var s = BigInteger.ModPow((bigA * BigInteger.ModPow(v, u, p)) % p, b, p);
        var kA = Sha256(Padded(s));
        var expectedM1 = Sha256(
            Xor(Sha256(Padded(p)), Sha256(Padded(g))),
            Sha256(salt1),
            Sha256(salt2),
            Padded(bigA),
            Padded(bigB),
            kA);

        Assert.Equal(expectedM1, m1);
    }

    [Fact]
    public void ComputePasswordHash_Is_Deterministic()
    {
        var s1 = MtprotoPrimitives.RandomBytes(8);
        var s2 = MtprotoPrimitives.RandomBytes(8);
        var pw = "test"u8.ToArray();
        Assert.Equal(SrpAuth.ComputePasswordHash(s1, s2, pw), SrpAuth.ComputePasswordHash(s1, s2, pw));
        Assert.NotEqual(SrpAuth.ComputePasswordHash(s1, s2, pw), SrpAuth.ComputePasswordHash(s1, s2, "other"u8.ToArray()));
    }

    private static byte[] Padded(BigInteger value) => MtprotoPrimitives.ToPaddedBigEndian(value, 256);

    private static byte[] Sha256(params byte[][] parts)
    {
        using var ms = new MemoryStream();
        foreach (var part in parts) ms.Write(part, 0, part.Length);
        return SHA256.HashData(ms.ToArray());
    }

    private static byte[] Xor(byte[] a, byte[] b)
    {
        var result = new byte[Math.Max(a.Length, b.Length)];
        for (var i = 0; i < result.Length; i++)
            result[i] = (byte)((i < a.Length ? a[i] : 0) ^ (i < b.Length ? b[i] : 0));
        return result;
    }
}

/// <summary>تست محاسبهٔ کلیدها و شناسه‌های MTProto.</summary>
public class MtprotoKeysTests
{
    [Fact]
    public void AuthKey_Has_Valid_KeyId()
    {
        var key = MtprotoPrimitives.RandomBytes(256);
        var authKey = new MtprotoAuthKey(key);
        var sha1 = System.Security.Cryptography.SHA1.HashData(key);
        Assert.Equal(sha1[12..20], authKey.KeyId);
    }

    [Fact]
    public void NewNonceHash_Matches_Reference_Formula()
    {
        var key = MtprotoPrimitives.RandomBytes(256);
        var authKey = new MtprotoAuthKey(key);
        var nonce = MtprotoPrimitives.RandomBytes(32);
        var hash = authKey.CalcNewNonceHash(nonce, 1);

        // فرمول مرجع: SHA1(new_nonce(32) + [1] + aux_hash_LE)[4:20]
        var data = nonce.Concat([(byte)1]).Concat(BitConverter.GetBytes(authKey.AuxHash)).ToArray();
        var expected = BitConverter.ToInt64(System.Security.Cryptography.SHA1.HashData(data), 4);
        Assert.Equal(expected, hash);
    }

    /// <summary>شبیه‌سازی سمت سرور برای تست رمزگشایی پاسخ (x=8 طبق پروتکل).</summary>
    private static byte[] ServerEncrypt(MtprotoAuthKey authKey, byte[] body)
    {
        var salt = BitConverter.GetBytes((ulong)0x1122334455667788);
        var sessionId = MtprotoPrimitives.RandomBytes(8);
        var msgId = BitConverter.GetBytes((ulong)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 4294967296 / 1000));
        var innerLen = 8 + 8 + 8 + 4 + 4 + body.Length;
        var padded = (innerLen + 15) / 16 * 16;
        var plaintext = new byte[padded];
        salt.CopyTo(plaintext, 0);
        sessionId.CopyTo(plaintext, 8);
        msgId.CopyTo(plaintext, 16);
        BitConverter.GetBytes(1).CopyTo(plaintext, 24);
        BitConverter.GetBytes(body.Length).CopyTo(plaintext, 28);
        body.CopyTo(plaintext, 32);
        MtprotoPrimitives.RandomBytes(padded - innerLen).CopyTo(plaintext, 32 + body.Length);

        var (msgKey, aesKey, aesIv) = MtprotoKeys.DeriveSessionKeys(authKey.Key, plaintext, x: 8);
        var cipher = AesIgeCipher.Encrypt(plaintext, aesKey, aesIv);
        var result = new byte[24 + cipher.Length];
        authKey.KeyId.CopyTo(result, 0);
        msgKey.CopyTo(result, 8);
        cipher.CopyTo(result, 24);
        return result;
    }

    [Fact]
    public void Session_Encrypt_Decrypt_Roundtrip()
    {
        var authKey = new MtprotoAuthKey(MtprotoPrimitives.RandomBytes(256));
        var session = new MtprotoSession(authKey, 0x1122334455667788, 0);
        var body = new TlWriter().WriteUInt(0xA677244F).WriteString("تست").ToArray();

        var encrypted = ServerEncrypt(authKey, body); // سرور واقعی با x=8 رمز می‌کند
        var decrypted = session.DecryptServerResponse(encrypted);
        Assert.Equal(body, decrypted);
    }

    [Fact]
    public void Session_Decrypt_Rejects_Tampered_Data()
    {
        var authKey = new MtprotoAuthKey(MtprotoPrimitives.RandomBytes(256));
        var session = new MtprotoSession(authKey, 0x1122334455667788, 0);
        var body = new TlWriter().WriteUInt(0x60469778).ToArray();
        var encrypted = ServerEncrypt(authKey, body);
        encrypted[^1] ^= 0x01; // دستکاری بایت آخر
        Assert.Throws<IranDesk.Core.Exceptions.AdapterNetworkException>(
            () => session.DecryptServerResponse(encrypted));
    }

    [Fact]
    public void ServerKeys_Have_Expected_Fingerprint_And_Size()
    {
        // اثرانگشت شناخته‌شدهٔ کلید نخست (a42bafaeb3f54a6892c03648160f7e71f3bead33 در کلاینت رسمی)
        // معادل long آن باید در لغتنامهٔ کلیدها موجود باشد:
        Assert.True(SoroushServerKeys.KeysByFingerprint.ContainsKey(1756106365847508527L),
            "اثرانگشت کلید نخست استخراج‌شده از کلاینت رسمی باید در فهرست باشد.");

        // خودسازگاری: اثرانگشت ذخیره‌شدهٔ هر کلید باید از روی modulus همان کلید بازسازی شود
        // (فرمول MTProto: ۸ بایت پایانی SHA1(tl(n)+tl(e)) با تفسیر little-endian signed)
        foreach (var (fingerprint, modulus) in SoroushServerKeys.KeysByFingerprint)
        {
            Assert.Equal(256, modulus.Length);
            Assert.Equal(fingerprint, ComputeMtprotoFingerprint(modulus));
        }
        Assert.True(SoroushServerKeys.KeysByFingerprint.Count >= 10);
    }

    private static byte[] TlBytes(byte[] data)
    {
        if (data.Length < 254)
        {
            var buffer = new byte[data.Length + 1];
            buffer[0] = (byte)data.Length;
            data.CopyTo(buffer, 1);
            return buffer;
        }
        var length = BitConverter.GetBytes(data.Length); // little-endian int32
        var buffer2 = new byte[4 + data.Length];
        buffer2[0] = 254;
        buffer2[1] = length[0];
        buffer2[2] = length[1];
        buffer2[3] = length[2];
        data.CopyTo(buffer2, 4);
        return buffer2;
    }

    private static long ComputeMtprotoFingerprint(byte[] modulus)
    {
        var exponent = new byte[] { 0x01, 0x00, 0x01 }; // 65537 در سه بایت big-endian
        var hash = SHA1.HashData(TlBytes(modulus).Concat(TlBytes(exponent)).ToArray());
        return BitConverter.ToInt64(hash, 12); // ۸ بایت پایانی، little-endian signed
    }
}
