using System.Numerics;
using System.Security.Cryptography;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// کمک‌تابع‌های عددی و رمزنگاری پایهٔ MTProto. همهٔ تبدیل‌های endian اینجا متمرکزند.
/// </summary>
public static class MtprotoPrimitives
{
    public const int AesBlockSize = 16;

    /// <summary>BigInteger → بایت‌های big-endian با طول دقیق (بدون صفرِ ابتدایی الگو).</summary>
    public static byte[] ToBigEndianBytes(BigInteger value, bool signed = false)
    {
        var length = (value.ToByteArray().Length);
        if (signed && value.Sign >= 0)
        {
            // مطابق الگوی Telethon برای اعداد علامت‌دار مثبت: حداقل طول که بیت علامت حفظ شود
            var little = value.ToByteArray(); // little-endian با بایت علامت
            return little.AsSpan().ToArray().Reverse().ToArray();
        }
        var le = value.ToByteArray(); // little endian، آخرین بایت علامت
        var be = le.Reverse().ToArray();
        // حذف صفرهای ابتدایی غیر ضروری (اگر بیت علامت صفر باشد)
        if (be.Length > 1 && be[0] == 0x00 && (be[1] & 0x80) == 0)
        {
            var firstNonZero = Array.FindIndex(be, b => b != 0);
            if (firstNonZero > 0) be = be[firstNonZero..];
        }
        return be;
    }

    /// <summary>بایت‌های big-endian unsigned → BigInteger (تفسیر صحیح بدون علامت).</summary>
    public static BigInteger FromBigEndianUnsigned(byte[] bigEndianBytes)
    {
        var le = bigEndianBytes.Reverse().ToArray();
        // اگر بایتِ پرارزش (آخر آرایهٔ LE) بیت علامت داشت، بایت صفر اضافه می‌کنیم
        // تا BigInteger آن را منفی تفسیر نکند (مکمل دو = مقدار کاملاً اشتباه)
        if (le.Length > 0 && (le[^1] & 0x80) != 0)
        {
            Array.Resize(ref le, le.Length + 1);
            le[^1] = 0x00;
        }
        return new BigInteger(le);
    }

    /// <summary>طول بایتِ لازم برای نمایش عدد (الگوی rsa.get_byte_array در پروتکل).</summary>
    public static byte[] GetByteArray(BigInteger integer)
    {
        // مطابق الگوی MTProto: طول متغیر، big-endian
        var le = integer.ToByteArray();
        var be = le.Reverse().ToArray();
        var firstNonZero = Array.FindIndex(be, b => b != 0);
        if (firstNonZero < 0) return [0];
        return be[firstNonZero..];
    }

    /// <summary>نمایش عدد در دقیقاً n بایت big-endian (با صفر ابتدایی در صورت نیاز).</summary>
    public static byte[] ToPaddedBigEndian(BigInteger value, int byteCount)
    {
        var raw = GetByteArray(value);
        if (raw.Length > byteCount)
            throw new InvalidOperationException("عدد برای اندازهٔ خواسته‌شده بزرگ‌تر است.");
        var result = new byte[byteCount];
        raw.CopyTo(result, byteCount - raw.Length);
        return result;
    }

    /// <summary>افزایش شمارندهٔ ۱۶ بایتی CTR (کل ۱۲۸ بیت، big-endian).</summary>
    public static void IncrementCounter(Span<byte> counter)
    {
        for (var i = counter.Length - 1; i >= 0; i--)
        {
            if (++counter[i] != 0) break;
        }
    }

    /// <summary>تولید nonce تصادفی مطابق الگوی MTProto (int با علامت).</summary>
    public static BigInteger RandomNonce16()
    {
        Span<byte> bytes = stackalloc byte[16];
        RandomNumberGenerator.Fill(bytes);
        return new BigInteger(bytes);
    }

    public static byte[] RandomBytes(int count)
    {
        var result = new byte[count];
        RandomNumberGenerator.Fill(result);
        return result;
    }

    public static BigInteger RandomUnsigned(int byteCount)
    {
        var result = new byte[byteCount];
        RandomNumberGenerator.Fill(result);
        // حفظ مقیاس مثبت
        result[^1] &= 0x7F;
        return new BigInteger(result);
    }
}
