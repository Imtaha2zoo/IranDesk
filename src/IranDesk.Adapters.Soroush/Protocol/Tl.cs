using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>نوشتن اشیاء TL (Telethon-compatible binary serialization).</summary>
public sealed class TlWriter
{
    private readonly MemoryStream _ms = new();

    public TlWriter WriteInt(int value) { WriteRaw(BitConverter.GetBytes(value)); return this; }
    public TlWriter WriteUInt(uint value) { WriteRaw(BitConverter.GetBytes(value)); return this; }
    public TlWriter WriteLong(long value) { WriteRaw(BitConverter.GetBytes(value)); return this; }
    public TlWriter WriteULong(ulong value) { WriteRaw(BitConverter.GetBytes(value)); return this; }

    /// <summary>int128 / int256 خام (16/32 بایت).</summary>
    public TlWriter WriteRawBytes(ReadOnlySpan<byte> bytes) { WriteRaw(bytes); return this; }

    /// <summary>TL String/bytes با padding تا مضرب ۴.</summary>
    public TlWriter WriteBytes(ReadOnlySpan<byte> data)
    {
        if (data.Length < 254)
        {
            _ms.WriteByte((byte)data.Length);
            WriteRaw(data);
            var pad = (data.Length + 1) % 4;
            if (pad != 0) WriteRaw(new byte[4 - pad]);
        }
        else
        {
            _ms.WriteByte(0xFE);
            Span<byte> len = stackalloc byte[3];
            var l = data.Length;
            len[0] = (byte)(l & 0xFF);
            len[1] = (byte)((l >> 8) & 0xFF);
            len[2] = (byte)((l >> 16) & 0xFF);
            WriteRaw(len);
            WriteRaw(data);
            var pad = data.Length % 4;
            if (pad != 0) WriteRaw(new byte[4 - pad]);
        }
        return this;
    }

    public TlWriter WriteString(string value) => WriteBytes(System.Text.Encoding.UTF8.GetBytes(value));

    /// <summary>یک عدد صحیح بزرگ به‌صورت آرایهٔ بایت big-endian با الگوی TL (مثل pq، p، q) — بایت‌های صفر ابتدایی حذف می‌شوند.</summary>
    public TlWriter WriteBigIntBytes(BigInteger value, bool signed = false)
        => WriteBytes(MtprotoPrimitives.GetByteArray(value));

    public byte[] ToArray() => _ms.ToArray();

    private void WriteRaw(ReadOnlySpan<byte> bytes) => _ms.Write(bytes);
}

/// <summary>خواندن اشیاء TL.</summary>
public sealed class TlReader
{
    private readonly byte[] _buffer;
    private int _pos;

    public TlReader(byte[] data)
    {
        _buffer = data;
        _pos = 0;
    }

    public int Remaining => _buffer.Length - _pos;
    public int Position => _pos;

    public int ReadInt()
    {
        var v = BinaryPrimitives.ReadInt32LittleEndian(_buffer.AsSpan(_pos, 4));
        _pos += 4;
        return v;
    }

    public uint ReadUInt()
    {
        var v = BinaryPrimitives.ReadUInt32LittleEndian(_buffer.AsSpan(_pos, 4));
        _pos += 4;
        return v;
    }

    public long ReadLong()
    {
        var v = BinaryPrimitives.ReadInt64LittleEndian(_buffer.AsSpan(_pos, 8));
        _pos += 8;
        return v;
    }

    public ulong ReadULong()
    {
        var v = BinaryPrimitives.ReadUInt64LittleEndian(_buffer.AsSpan(_pos, 8));
        _pos += 8;
        return v;
    }

    /// <summary>int128/int256 یا سایر دادهٔ خام.</summary>
    public byte[] ReadRawBytes(int count)
    {
        var result = _buffer.AsSpan(_pos, count).ToArray();
        _pos += count;
        return result;
    }

    /// <summary>TL String/bytes.</summary>
    public byte[] ReadBytes()
    {
        int length;
        int headerSize;
        var first = _buffer[_pos];
        if (first < 254)
        {
            length = first;
            headerSize = 1;
        }
        else
        {
            length = _buffer[_pos + 1] | (_buffer[_pos + 2] << 8) | (_buffer[_pos + 3] << 16);
            headerSize = 4;
        }
        _pos += headerSize;
        var result = _buffer.AsSpan(_pos, length).ToArray();
        _pos += length; // ← گذر از خود داده
        var total = headerSize + length;
        var pad = total % 4;
        if (pad != 0) _pos += 4 - pad;
        return result;
    }

    public string ReadString() => System.Text.Encoding.UTF8.GetString(ReadBytes());

    /// <summary>خواندن یک عدد بزرگ TL به‌صورت big-endian unsigned (مثل pq).</summary>
    public BigInteger ReadBigIntegerFromTlBytes()
    {
        var bytes = ReadBytes();
        return MtprotoPrimitives.FromBigEndianUnsigned(bytes);
    }

    public void Skip(int count) => _pos += count;
}
