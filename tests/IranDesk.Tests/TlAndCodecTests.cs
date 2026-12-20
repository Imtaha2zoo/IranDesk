using System.Numerics;
using IranDesk.Adapters.Soroush.Protocol;
using Xunit;

namespace IranDesk.Tests;

/// <summary>سازنده و خوانندهٔ TL.</summary>
public class TlPrimitivesTests
{
    [Fact]
    public void Int_Roundtrip()
    {
        var w = new TlWriter().WriteInt(-42).WriteUInt(0xDEADBEEF).WriteLong(long.MaxValue);
        var r = new TlReader(w.ToArray());
        Assert.Equal(-42, r.ReadInt());
        Assert.Equal(0xDEADBEEFu, r.ReadUInt());
        Assert.Equal(long.MaxValue, r.ReadLong());
    }

    [Fact]
    public void ShortString_Roundtrip_WithPadding()
    {
        var w = new TlWriter().WriteString("سلام ایران‌دسک");
        var r = new TlReader(w.ToArray());
        Assert.Equal("سلام ایران‌دسک", r.ReadString());
    }

    [Fact]
    public void LongString_UsesExtendedHeader()
    {
        var payload = new byte[600];
        Random.Shared.NextBytes(payload);
        var w = new TlWriter().WriteBytes(payload);
        var bytes = w.ToArray();
        Assert.Equal(0xFE, bytes[0]); // هدر طول بلند
        var r = new TlReader(bytes);
        Assert.Equal(payload, r.ReadBytes());
    }

    [Fact]
    public void BigInteger_Roundtrip()
    {
        var value = BigInteger.Parse("340282366920938463463374607431768211456"); // 2^128
        var w = new TlWriter().WriteBigIntBytes(value);
        var r = new TlReader(w.ToArray());
        var back = MtprotoPrimitives.FromBigEndianUnsigned(r.ReadBytes());
        Assert.Equal(value, back);
    }

    [Fact]
    public void ToRaw16_FillsSixteenBytes()
    {
        var raw = HandshakeTl.ToRaw16(MtprotoPrimitives.RandomNonce16());
        Assert.Equal(16, raw.Length);
    }
}

/// <summary>تجزیهٔ pq.</summary>
public class PqSolverTests
{
    [Theory]
    [InlineData(35L, 5, 7)]
    [InlineData(3127L, 53, 59)]
    [InlineData(10403L, 101, 103)] // 101×103
    public void Factorize_SmallSemiprimes(long pq, long p, long q)
    {
        var (pp, qq) = PqSolver.Factorize(pq);
        Assert.Equal(pq, pp * qq);
        Assert.Equal(Math.Min(p, q), pp);
        Assert.Equal(Math.Max(p, q), qq);
    }

    [Fact]
    public void Factorize_CompositeWithBigFactors()
    {
        // 1000003 × 1000033
        var pq = (BigInteger)1000003 * 1000033;
        var (p, q) = PqSolver.Factorize(pq);
        Assert.Equal(pq, p * q);
    }
}
