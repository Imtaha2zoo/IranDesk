using IranDesk.Adapters.Soroush.Protocol;
using Xunit;

namespace IranDesk.Tests;

/// <summary>
/// بردارهای مرجع با پیاده‌سازی مستقل Python (کتابخانهٔ cryptography) تولید و راستی‌آزمایی شدند؛
/// اعداد hex اینجا pin شده‌اند تا هم‌ارزی C# اثبات شود.
/// </summary>
public class CryptoVectorTests
{
    // AES-256-CTR (مرجع مستقل: Python cryptography 44)
    private static readonly byte[] CtrKey = Convert.FromHexString("000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F");
    private static readonly byte[] CtrIv = Convert.FromHexString("F0F0F0F0F0F0F0F0F0F0F0F0F0F0F0F0");
    private static readonly byte[] CtrPt = Convert.FromHexString("000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F");
    private static readonly byte[] CtrCt = Convert.FromHexString("904DE65FF62BD6D6B66D3554C4680AC22F37732B669B0E2B8D6D975B5427FCE8B7FBA5D458F640AA80B417744795FE04");

    // AES-256-IGE (مرجع مستقل: Python cryptography با الگوی IGE)
    private static readonly byte[] IgeKey = Convert.FromHexString("000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F");
    private static readonly byte[] IgeIv = Convert.FromHexString("00000000000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
    private static readonly byte[] IgePt = Convert.FromHexString("000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F");
    private static readonly byte[] IgeCt = Convert.FromHexString("A591FBA8F7048E690FD1AAC2FD3C596D7CB7191239CD0C88D90882B1329127346D8C5B04F9B8D18EC4C2B0063306E86A");

    [Fact]
    public void Ctr_Encrypt_Matches_Reference_Vector()
    {
        var cipher = new CtrCipher(CtrKey, CtrIv);
        var ct = cipher.Apply(CtrPt);
        Assert.Equal(CtrCt, ct);
    }

    [Fact]
    public void Ctr_Decrypt_Matches_Reference_Vector()
    {
        var cipher = new CtrCipher(CtrKey, CtrIv);
        var pt = cipher.Apply(CtrCt);
        Assert.Equal(CtrPt, pt);
    }

    [Fact]
    public void Ige_Encrypt_Matches_Reference_Vector()
    {
        var ct = AesIgeCipher.Encrypt(IgePt, IgeKey, IgeIv);
        Assert.Equal(IgeCt, ct);
    }

    [Fact]
    public void Ige_Decrypt_Matches_Reference_Vector()
    {
        var pt = AesIgeCipher.Decrypt(IgeCt, IgeKey, IgeIv);
        Assert.Equal(IgePt, pt);
    }

    [Fact]
    public void Ige_Roundtrip_Random_Data()
    {
        var key = MtprotoPrimitives.RandomBytes(32);
        var iv = MtprotoPrimitives.RandomBytes(32);
        var pt = MtprotoPrimitives.RandomBytes(16 * 7);
        var ct = AesIgeCipher.Encrypt(pt, key, iv);
        Assert.Equal(pt, AesIgeCipher.Decrypt(ct, key, iv));
    }

    [Fact]
    public void ObfuscationHeader_Has_Valid_Constraints()
    {
        var header = ObfuscatedConnection.BuildObfuscationHeader(out var encryptor, out var decryptor);
        Assert.Equal(64, header.Length);
        Assert.NotEqual(0xEF, header[0]);

        // بازیابی tag از دید سرور: کلید/IV رمزکننده مستقیماً داخل هدر است (بایت‌های 8..56)
        var serverDecryptor = new CtrCipher(header[8..40], header[40..56]);
        var keystream = serverDecryptor.Apply(new byte[64]); // سرور هدر را خام می‌خواند و ۶۴ بایت جریان را جلو می‌برد
        var recovered = new byte[4];
        for (var i = 0; i < 4; i++)
            recovered[i] = (byte)(header[56 + i] ^ keystream[56 + i]);
        Assert.Equal(AbridgedPacketCodec.ObfuscateTag, recovered);

        // رمز و رمزگشایی دوطرفه: سرور دادهٔ کلاینت را با همان جریان رمزکنندهٔ کلاینت می‌گشاید
        var sample = MtprotoPrimitives.RandomBytes(16 * 3);
        var enc = encryptor.Apply(sample);          // کلاینت → سرور (جریان پس از هدر)
        var dec = serverDecryptor.Apply(enc);       // سرور با ادامهٔ همان جریان
        Assert.Equal(sample, dec);
    }

    [Fact]
    public void AbridgedCodec_Short_Packet_Roundtrip()
    {
        var payload = MtprotoPrimitives.RandomBytes(16 * 10);
        var packet = AbridgedPacketCodec.EncodePacket(payload);
        Assert.Equal(payload.Length + 1, packet.Length);
        Assert.Equal(40, packet[0]); // 160 بایت = ۴۰ کلمه
        var cursor = 0;
        var read = (int n) => { var slice = packet[cursor..(cursor + n)]; cursor += n; return slice; };
        var result = AbridgedPacketCodec.ReadPacket(read);
        Assert.Equal(payload, result);
    }

    [Fact]
    public void AbridgedCodec_Long_Packet_Roundtrip()
    {
        var payload = MtprotoPrimitives.RandomBytes(4 * 200); // ≥ 127 words
        var packet = AbridgedPacketCodec.EncodePacket(payload);
        Assert.Equal(0x7F, packet[0]);
        var cursor = 0;
        var read = (int n) => { var slice = packet[cursor..(cursor + n)]; cursor += n; return slice; };
        var result = AbridgedPacketCodec.ReadPacket(read);
        Assert.Equal(payload, result);
    }
}
