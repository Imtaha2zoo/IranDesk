using System.Security.Cryptography;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// رمز AES-IGE (Infinite Garble Extension) مورد استفادهٔ MTProto.
/// پیاده‌سازی روی AES-ECB پایه؛ ورودی/خروجی باید مضرب ۱۶ بایت باشد.
/// </summary>
public static class AesIgeCipher
{
    public static byte[] Encrypt(ReadOnlySpan<byte> plaintext, byte[] key, byte[] iv32)
    {
        Validate(plaintext, key, iv32);
        using var aes = CreateAes(key);
        using var encryptor = aes.CreateEncryptor();

        // iv32 = [xIV(16) || yIV(16)] در قرارداد MTProto: اول ۱۶ بایت برای x (چیپر)، دوم برای y (پلین‌تکست)
        var xPrev = iv32.AsSpan(0, 16).ToArray();
        var yPrev = iv32.AsSpan(16, 16).ToArray();
        var output = new byte[plaintext.Length];

        for (var offset = 0; offset < plaintext.Length; offset += 16)
        {
            var block = plaintext.Slice(offset, 16).ToArray();
            var xIn = new byte[16];
            for (var i = 0; i < 16; i++) xIn[i] = (byte)(block[i] ^ xPrev[i]);
            var xOut = encryptor.TransformFinalBlock(xIn, 0, 16);
            var cipherBlock = new byte[16];
            for (var i = 0; i < 16; i++) cipherBlock[i] = (byte)(xOut[i] ^ yPrev[i]);
            cipherBlock.CopyTo(output, offset);
            xPrev = cipherBlock;
            yPrev = block;
        }
        return output;
    }

    public static byte[] Decrypt(ReadOnlySpan<byte> ciphertext, byte[] key, byte[] iv32)
    {
        Validate(ciphertext, key, iv32);
        using var aes = CreateAes(key);
        using var decryptor = aes.CreateDecryptor();

        var xPrev = iv32.AsSpan(0, 16).ToArray();
        var yPrev = iv32.AsSpan(16, 16).ToArray();
        var output = new byte[ciphertext.Length];

        for (var offset = 0; offset < ciphertext.Length; offset += 16)
        {
            var cipherBlock = ciphertext.Slice(offset, 16).ToArray();
            var xIn = new byte[16];
            for (var i = 0; i < 16; i++) xIn[i] = (byte)(cipherBlock[i] ^ yPrev[i]);
            var xOut = decryptor.TransformFinalBlock(xIn, 0, 16);
            var plainBlock = new byte[16];
            for (var i = 0; i < 16; i++) plainBlock[i] = (byte)(xOut[i] ^ xPrev[i]);
            plainBlock.CopyTo(output, offset);
            xPrev = cipherBlock;
            yPrev = plainBlock;
        }
        return output;
    }

    private static Aes CreateAes(byte[] key)
    {
        var aes = Aes.Create();
        aes.KeySize = 256;
        aes.Key = key;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        return aes;
    }

    private static void Validate(ReadOnlySpan<byte> data, byte[] key, byte[] iv32)
    {
        if (key.Length != 32) throw new ArgumentException("کلید AES-IGE باید ۳۲ بایت باشد.");
        if (iv32.Length != 32) throw new ArgumentException("IV ایج‌اِی باید ۳۲ بایت باشد.");
        if (data.Length == 0 || data.Length % 16 != 0)
            throw new ArgumentException("طول دادهٔ IGE باید مضرب ۱۶ بایت باشد.");
    }
}
