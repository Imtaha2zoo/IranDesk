using System.Buffers.Binary;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// کدک Abridged ترنسپورت MTProto (راستی‌آزمایی‌شده با کلاینت رسمی):
/// ارسال: طول‌برحسب‌کلمه‌های ۴ بایتی؛ اگر < 127 یک بایت، وگرنه 0x7f + ۳ بایت LE.
/// دریافت: ۱ بایت (یا ۰x۷f + ۳ بایت) سپس داده.
/// </summary>
public static class AbridgedPacketCodec
{
    public const byte CodecTag = 0xEF;
    public static readonly byte[] ObfuscateTag = [0xEF, 0xEF, 0xEF, 0xEF];

    public static byte[] EncodePacket(ReadOnlySpan<byte> payload)
    {
        if (payload.Length % 4 != 0)
            throw new ArgumentException("طول payload ترنسپورت باید مضرب ۴ باشد.");
        var words = payload.Length >> 2;
        if (words < 127)
        {
            var result = new byte[payload.Length + 1];
            result[0] = (byte)words;
            payload.CopyTo(result.AsSpan(1));
            return result;
        }

        var extended = new byte[payload.Length + 4];
        extended[0] = 0x7F;
        extended[1] = (byte)(words & 0xFF);
        extended[2] = (byte)((words >> 8) & 0xFF);
        extended[3] = (byte)((words >> 16) & 0xFF);
        payload.CopyTo(extended.AsSpan(4));
        return extended;
    }

    /// <summary>
    /// خواندن یک بستهٔ کامل از جریان. readExact: تابعی که دقیقاً n بایت می‌خواند.
    /// </summary>
    public static byte[] ReadPacket(Func<int, byte[]> readExact)
    {
        var first = readExact(1)[0];
        var words = (int)first;
        if (words >= 127)
        {
            var more = readExact(3);
            words = more[0] | (more[1] << 8) | (more[2] << 16);
        }
        return readExact(words << 2);
    }
}
