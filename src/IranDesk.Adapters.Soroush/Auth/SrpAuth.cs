using System.Numerics;
using System.Security.Cryptography;
using IranDesk.Adapters.Soroush.Protocol;

namespace IranDesk.Adapters.Soroush.Auth;

/// <summary>
/// الگوریتم SRP رمز دوم سروش پلاس (PasswordKdfAlgoSHA256SHA256PBKDF2HMACSHA512iter100000SHA256ModPow).
/// پیاده‌سازی دقیقاً مطابق الگوریتم مرجع compute_check در پروتکل (نسخهٔ tdesktop سروش پلاس).
/// </summary>
public static class SrpAuth
{
    private const int Pbkdf2Iterations = 100000;
    private const int HashSize = 256;

    /// <summary>
    /// compute_hash: sha256(salt1,pw,salt1) → sha256(salt2,h1,salt2) → PBKDF2-SHA512(100k) → sha256(salt2,h3,salt2)
    /// </summary>
    public static byte[] ComputePasswordHash(byte[] salt1, byte[] salt2, byte[] password)
    {
        var h1 = Sha256(salt1, password, salt1);
        var h2 = Sha256(salt2, h1, salt2);
        var h3 = Rfc2898DeriveBytes.Pbkdf2(h2, salt1, Pbkdf2Iterations, HashAlgorithmName.SHA512, 64);
        return Sha256(salt2, h3, salt2);
    }

    /// <summary>مقدار g^x mod p برای KDF.</summary>
    public static byte[] ComputeDigest(byte[] salt1, byte[] salt2, BigInteger g, byte[] pBytes, byte[] password)
    {
        var p = MtprotoPrimitives.FromBigEndianUnsigned(pBytes);
        var value = BigInteger.ModPow(g, new BigInteger(ComputePasswordHash(salt1, salt2, password)), p);
        return Padded256(value);
    }

    /// <summary>
    /// compute_check کامل: خروجی (srpId, A, M1) برای auth.checkPassword.
    /// </summary>
    public static (long SrpId, byte[] A, byte[] M1) ComputeCheckFull(
        byte[] salt1, byte[] salt2, BigInteger g, byte[] pBytes, byte[] srpB, long srpId, byte[] password)
    {
        var p = MtprotoPrimitives.FromBigEndianUnsigned(pBytes);
        var b = MtprotoPrimitives.FromBigEndianUnsigned(srpB);

        CheckPrimeAndGood(pBytes, g);
        if (b <= 0 || p - b <= 0)
            throw new InvalidOperationException("پارامتر B سرور نامعتبر است.");

        var pwHash = ComputePasswordHash(salt1, salt2, password);
        var x = MtprotoPrimitives.FromBigEndianUnsigned(pwHash);

        var pForHash = Padded256(p);
        var gForHash = Padded256(g);
        var bForHash = Padded256(b);

        var gX = BigInteger.ModPow(g, x, p);
        var k = MtprotoPrimitives.FromBigEndianUnsigned(Sha256(pForHash, gForHash));
        var kgX = (k * gX) % p;

        BigInteger a = 0, bigA = 0, u = 0;
        byte[] aForHash = [];
        for (var attempt = 0; attempt < 64; attempt++)
        {
            a = MtprotoPrimitives.RandomUnsigned(256);
            bigA = BigInteger.ModPow(g, a, p);
            if (!IsGoodModExpFirst(bigA, p)) continue;
            aForHash = Padded256(bigA);
            u = MtprotoPrimitives.FromBigEndianUnsigned(Sha256(aForHash, bForHash));
            if (u.Sign > 0) break;
        }
        if (u.Sign <= 0) throw new InvalidOperationException("تولید A معتبر ناموفق بود.");

        // نکته: عملگر % در #C باقیماندهٔ علامت‌دار است؛ برای حساب پیمانه‌ای صحیحِ مرجع باید نرمال‌سازی اقلدسی شود
        var gB = ((b - kgX) % p + p) % p;
        if (gB.Sign <= 0 || !IsGoodModExpFirst(gB, p))
            throw new InvalidOperationException("g_b نامعتبر است.");

        var ux = u * x;
        var aUx = a + ux;
        var s = BigInteger.ModPow(gB, aUx, p);
        var kA = Sha256(Padded256(s));
        var m1 = Sha256(
            Xor(Sha256(pForHash), Sha256(gForHash)),
            Sha256(salt1),
            Sha256(salt2),
            aForHash,
            bForHash,
            kA);

        return (srpId, aForHash, m1);
    }

    // ---------- بررسی اعتبار p و g (الگوی مرجع) ----------

    private static void CheckPrimeAndGood(byte[] pBytes, BigInteger g)
    {
        if (pBytes.Length != 256)
            throw new InvalidOperationException("طول p باید ۲۵۶ بایت باشد.");

        // میان‌بر مرجع: prime استاندارد پروتکل همان است و نیازی به بررسی‌های سنگین ندارد
        if (pBytes.AsSpan().SequenceEqual(KnownGoodPrime))
            return;

        var prime = MtprotoPrimitives.FromBigEndianUnsigned(pBytes);
        if (prime.GetBitLength() < 2040)
            throw new InvalidOperationException("p باید عدد اول ۲۰۴۸ بیتی باشد.");

        var gInt = (int)g;
        if (gInt == 2 && prime % 8 != 7)
            throw new InvalidOperationException("g نسبت به p نامعتبر است.");
        if (gInt == 3 && prime % 3 != 2)
            throw new InvalidOperationException("g نسبت به p نامعتبر است.");
        if (gInt == 5 && prime % 5 != 1 && prime % 5 != 4)
            throw new InvalidOperationException("g نسبت به p نامعتبر است.");
        if (gInt == 6 && prime % 24 != 19 && prime % 24 != 23)
            throw new InvalidOperationException("g نسبت به p نامعتبر است.");
        if (gInt == 7 && prime % 7 != 3 && prime % 7 != 5 && prime % 7 != 6)
            throw new InvalidOperationException("g نسبت به p نامعتبر است.");

        // بررسی اینکه (p-1)/2 و p اول باشند از طریق Miller-Rabin احتمالاتی
        if (!IsProbablePrime(prime, 16) || !IsProbablePrime((prime - 1) / 2, 16))
            throw new InvalidOperationException("p یا (p-1)/2 عدد اول نیست.");
    }

    /// <summary>prime استاندارد ۲۰۴۸ بیتی الگوریتم رمز دوم پروتکل (مقدار تأییدشده در مرجع).</summary>
    private static readonly byte[] KnownGoodPrime = Convert.FromHexString(
        "C71CAEB9C6B1C9048E6C522F70F13F73980D40238E3E21C14934D037563D930F" +
            "48198A0AA7C14058229493D22530F4DBFA336F6E0AC925139543AED44CCE7C37" +
            "20FD51F69458705AC68CD4FE6B6B13ABDC9746512969328454F18FAF8C595F64" +
            "2477FE96BB2A941D5BCD1D4AC8CC49880708FA9B378E3C4F3A9060BEE67CF9A4" +
            "A4A695811051907E162753B56B0F6B410DBA74D8A84B2A14B3144E0EF1284754" +
            "FD17ED950D5965B4B9DD46582DB1178D169C6BC465B0D6FF9CA3928FEF5B9AE4" +
            "E418FC15E83EBEA0F87FA9FF5EED70050DED2849F47BF959D956850CE929851F" +
            "0D8115F635B105EE2E4E15D04B2454BF6F4FADF034B10403119CD8E3B92FCC5B"
        );

    private static bool IsGoodModExpFirst(BigInteger modExp, BigInteger prime)
    {
        var diff = prime - modExp;
        const int minDiffBits = 2048 - 64;
        const int maxModExpSize = 256;
        if (diff.Sign < 0) return false;
        if (diff.GetBitLength() < minDiffBits) return false;
        if (modExp.GetBitLength() < minDiffBits) return false;
        if ((modExp.GetBitLength() + 7) / 8 > maxModExpSize) return false;
        return true;
    }

    /// <summary>آزمون اول بودن Miller-Rabin احتمالاتی.</summary>
    public static bool IsProbablePrime(BigInteger n, int rounds)
    {
        if (n < 2) return false;
        if (n == 2 || n == 3) return true;
        if (n.IsEven) return false;

        var d = n - 1;
        var r = 0;
        while (d.IsEven) { d /= 2; r++; }

        for (var i = 0; i < rounds; i++)
        {
            var a = MtprotoPrimitives.RandomUnsigned(16) % (n - 4) + 2;
            var x = BigInteger.ModPow(a, d, n);
            if (x == 1 || x == n - 1) continue;
            for (var j = 0; j < r - 1; j++)
            {
                x = x * x % n;
                if (x == n - 1) break;
                if (x == 1) return false;
            }
            if (x != n - 1) return false;
        }
        return true;
    }

    private static byte[] Padded256(BigInteger value) => MtprotoPrimitives.ToPaddedBigEndian(value, HashSize);

    private static byte[] Sha256(params byte[][] parts)
    {
        using var ms = new MemoryStream();
        foreach (var part in parts)
            ms.Write(part, 0, part.Length);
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
