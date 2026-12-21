using IranDesk.Core.Exceptions;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// فرستندهٔ «plain» MTProto برای مرحلهٔ دست‌دادن کلید؛ بسته‌ها بدون رمز نشست:
/// [auth_key_id=0(8)] [msg_id(8)] [len(4)] [payload].
/// </summary>
public sealed class MtprotoPlainSender(ObfuscatedConnection connection)
{
    private long _lastMsgId;

    public async Task<byte[]> SendAsync(byte[] payload, CancellationToken ct = default)
    {
        var msgId = GenerateMessageId();
        var body = new byte[20 + payload.Length];
        BitConverter.GetBytes((ulong)0).CopyTo(body, 0);          // auth_key_id = 0
        BitConverter.GetBytes((ulong)msgId).CopyTo(body, 8);
        BitConverter.GetBytes(payload.Length).CopyTo(body, 16);
        payload.CopyTo(body, 20);
        await connection.SendPacketAsync(body, ct);

        var response = await connection.ReceivePacketAsync(ct);
        if (response.Length < 20)
            throw new AdapterNetworkException("پاسخ کوتاه سرور در مرحلهٔ دست‌دادن کلید.");
        var respAuthKeyId = response.AsSpan(0, 8).ToArray();
        if (respAuthKeyId.Any(b => b != 0))
            throw new AdapterNetworkException("auth_key_id پاسخ باید صفر باشد.");
        return response[20..];
    }

    /// <summary>msg_id بر اساس زمان واقعی (میل‌ثانیه × 2^32 / 1000) با قواعد monotonic.</summary>
    public long GenerateMessageId()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var id = (now * (1L << 32) / 1000) & ~1L;
        if (id <= _lastMsgId) id = _lastMsgId + 2;
        _lastMsgId = id;
        return id;
    }
}
