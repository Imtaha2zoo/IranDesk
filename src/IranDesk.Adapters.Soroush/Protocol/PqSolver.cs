using System.Numerics;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// تجزیهٔ pq به p×q با ترکیب تقسیم آزمایشی و Pollard's rho (الگوی همان پیاده‌سازی مرجع).
/// ورودی/خروجی بدون علامت.
/// </summary>
public static class PqSolver
{
    public static (BigInteger P, BigInteger Q) Factorize(BigInteger value)
    {
        if (value <= 1) return (1, 1);

        if (value.IsEven)
            return (2, value / 2);

        // تقسیم آزمایشی برای عوامل کوچک
        foreach (var prime in SmallPrimes)
        {
            if (prime * prime > value) break;
            if (value % prime == 0)
                return (prime, value / prime);
        }

        var d = PollardRho(value);
        if (d == value || d <= 1)
            throw new InvalidOperationException("تجزیهٔ pq ناموفق بود.");
        var other = value / d;
        return d < other ? (d, other) : (other, d);
    }

    private static BigInteger PollardRho(BigInteger n)
    {
        if (n % 2 == 0) return 2;

        var x = MtprotoPrimitives.RandomUnsigned(8) % n;
        if (x < 2) x = 2;
        var y = x;
        var c = MtprotoPrimitives.RandomUnsigned(8) % n;
        if (c < 1) c = 1;
        var d = BigInteger.One;

        // الگوریتم Brent برای گام‌های سریع‌تر
        while (d == BigInteger.One)
        {
            x = (x * x + c) % n;
            y = (y * y + c) % n;
            y = (y * y + c) % n;
            d = BigInteger.GreatestCommonDivisor(BigInteger.Abs(x - y), n);
            if (d == n) // راه‌اندازی مجدد با پارامتر جدید
            {
                x = MtprotoPrimitives.RandomUnsigned(8) % n;
                y = x;
                c = MtprotoPrimitives.RandomUnsigned(8) % n;
                if (c < 1) c = 1;
                d = BigInteger.One;
            }
        }
        return d;
    }

    private static readonly long[] SmallPrimes =
    [
        2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59, 61, 67,
        71, 73, 79, 83, 89, 97, 101, 103, 107, 109, 113, 127, 131, 137, 139, 149,
        151, 157, 163, 167, 173, 179, 181, 191, 193, 197, 199, 211, 223, 227, 229,
        233, 239, 241, 251, 257, 263, 269, 271, 277, 281, 283, 293, 307, 311, 313,
        317, 331, 337, 347, 349, 353, 359, 367, 373, 379, 383, 389, 397, 401, 409,
        419, 421, 431, 433, 439, 443, 449, 457, 461, 463, 467, 479, 487, 491, 499,
        503, 509, 521, 523, 541, 547, 557, 563, 569, 571, 577, 587, 593, 599, 601,
        607, 613, 617, 619, 631, 641, 643, 647, 653, 659, 661, 673, 677, 683, 691,
        701, 709, 719, 727, 733, 739, 743, 751, 757, 761, 769, 773, 787, 797, 809,
        811, 821, 823, 827, 829, 839, 853, 857, 859, 863, 877, 881, 883, 887, 907,
        911, 919, 929, 937, 941, 947, 953, 967, 971, 977, 983, 991, 997
    ];
}
