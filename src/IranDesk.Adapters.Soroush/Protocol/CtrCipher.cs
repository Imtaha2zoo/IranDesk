using System.Security.Cryptography;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// رمز AES-256-CTR با شمارندهٔ ۱۲۸ بیتی (استفاده در ترنسپورت obfuscated).
/// برای هر جریان باید یک نمونهٔ مستقل نگه داشته شود؛ نمونه stateful است.
/// </summary>
public sealed class CtrCipher(byte[] key, byte[] initialCounter)
{
    private readonly byte[] _key = key.Length == 32 ? key : throw new ArgumentException("کلید AES-256 باید ۳۲ بایت باشد.");
    private byte[] _counter = (byte[])initialCounter.Clone();
    private readonly byte[] _keystreamBlock = new byte[16];
    private int _blockOffset = 16; // بلاک جدید لازم است
    private readonly object _lock = new();

    public void Apply(ReadOnlySpan<byte> input, Span<byte> output)
    {
        lock (_lock)
        {
            for (var i = 0; i < input.Length; i++)
            {
                if (_blockOffset == 16)
                {
                    RefreshKeystream();
                    _blockOffset = 0;
                }
                output[i] = (byte)(input[i] ^ _keystreamBlock[_blockOffset++]);
            }
        }
    }

    public byte[] Apply(byte[] input)
    {
        var output = new byte[input.Length];
        Apply(input, output);
        return output;
    }

    private void RefreshKeystream()
    {
        using var aes = Aes.Create();
        aes.Key = _key;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        using var enc = aes.CreateEncryptor();
        var block = enc.TransformFinalBlock(_counter, 0, 16);
        MtprotoPrimitives.IncrementCounter(_counter); // پس از رمز بلاک جاری، شمارنده برای بلاک بعد افزایش می‌یابد
        block.CopyTo(_keystreamBlock, 0);
    }
}
