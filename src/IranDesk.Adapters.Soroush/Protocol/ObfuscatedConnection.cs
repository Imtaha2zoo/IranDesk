using System.Net.WebSockets;
using IranDesk.Core.Exceptions;
using Serilog;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>
/// اتصال Obfuscated+Abridged MTProto روی WebSocket سروش پلاس.
/// الگوی واقعی کلاینت رسمی: هدر ۶۴ بایتی با کلیدهای CTR مشتق‌شده، سپس همهٔ داده‌ها
/// از جریان CTR می‌گذرند و بسته‌ها با کدک Abridged قاب می‌گیرند.
/// </summary>
public sealed class ObfuscatedConnection : IAsyncDisposable
{
    private readonly Uri _endpoint;
    private readonly string _origin;
    private ClientWebSocket? _ws;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private CtrCipher? _encryptor;
    private CtrCipher? _decryptor;

    public event EventHandler<byte[]>? PacketReceived;

    public ObfuscatedConnection(Uri? endpoint = null, string? origin = null)
    {
        _endpoint = endpoint ?? SoroushEndpoints.DefaultWebSocketUri;
        _origin = origin ?? SoroushEndpoints.WebOrigin;
    }

    public bool IsConnected => _ws is { State: WebSocketState.Open };

    /// <summary>اتصال و ارسال هدر obfuscation (۶۴ بایت رمزشده با الگوی MTProto).</summary>
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (_ws is not null) throw new InvalidOperationException("اتصال قبلاً برقرار شده است.");

        var header = BuildObfuscationHeader(out var encryptor, out var decryptor);
        _encryptor = encryptor;
        _decryptor = decryptor;
        _decryptBuffer.Clear(); // باقی‌ماندهٔ اتصال قبلی نباید باقی بماند

        var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("Origin", _origin);
        ws.Options.AddSubProtocol("binary"); // سرور فقط زیرپروتکل binary را می‌پذیرد (راستی‌آزمایی زنده)
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);

        Log.Information("اتصال MTProto به {Endpoint} …", _endpoint);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            await ws.ConnectAsync(_endpoint, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // فقط تایم‌اوت اتصال؛ درخواست خود کاربر لغو نشده است
            throw new AdapterNetworkException(
                "مهلت اتصال به سرور سروش پلاس تمام شد (۲۰ ثانیه). سرور پاسخگو نبود؛ " +
                "اینترنت، فیلترشکن/VPN یا محدودیت شبکه را بررسی کنید و دوباره تلاش کنید.");
        }
        catch (WebSocketException ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            throw new AdapterNetworkException(
                "اتصال به سرور سروش پلاس رد شد (" + detail + "). " +
                "اگر روی سرور خارج از ایران هستید، ممکن است سرور آی‌پی خارجی را محدود کرده باشد.", ex);
        }
        _ws = ws;

        // ارسال هدر به‌صورت یک فریم باینری (بدون کدک length؛ هدر مستقیم می‌رود)
        await SendFrameAsync(header, ct);
        Log.Information("ترنسپورت MTProto متصل شد.");
    }

    /// <summary>ساخت هدر obfuscation دقیقاً مطابق الگوی مرجع.</summary>
    public static byte[] BuildObfuscationHeader(out CtrCipher encryptor, out CtrCipher decryptor)
    {
        byte[] random;
        while (true)
        {
            random = MtprotoPrimitives.RandomBytes(64);
            if (random[0] == 0xEF) continue;
            var head4 = random.AsSpan(0, 4).ToArray();
            if (head4.SequenceEqual("PVrG"u8) || head4.SequenceEqual("GET "u8) || head4.SequenceEqual("POST"u8))
                continue;
            if (random[4] == 0 && random[5] == 0 && random[6] == 0 && random[7] == 0) continue;
            break;
        }

        var encryptKey = random[8..40];
        var encryptIv = random[40..56];

        // الگوی مرجع: reversed = random[55:7:-1] یعنی ایندکس‌های 55،54،…،8
        var reversed = new List<byte>(48);
        for (var i = 55; i > 7; i--) reversed.Add(random[i]);
        var rev = reversed.ToArray();
        var decryptKey = rev[0..32];
        var decryptIv = rev[32..48];

        encryptor = new CtrCipher(encryptKey, encryptIv);
        decryptor = new CtrCipher(decryptKey, decryptIv);

        var buffer = (byte[])random.Clone();
        // قرار دادن تگ کدک در [56:60]
        AbridgedPacketCodec.ObfuscateTag.CopyTo(buffer.AsSpan(56, 4));
        // رمز کردن جریان و جایگزینی [56:64] با همان بخش از خروجی رمز
        var encrypted = encryptor.Apply(buffer);
        encrypted[56..64].CopyTo(buffer.AsSpan(56, 8));
        return buffer;
    }

    /// <summary>ارسال یک بستهٔ MTProto (قاب‌گیری با کدک Abridged + رمز CTR).</summary>
    public async Task SendPacketAsync(byte[] packet, CancellationToken ct = default)
    {
        if (_ws is null || _ws.State != WebSocketState.Open)
            throw new AdapterNetworkException("اتصال MTProto باز نیست.");
        if (_encryptor is null) throw new AdapterNetworkException("ترنسپورت رمزنشده است.");

        var framed = AbridgedPacketCodec.EncodePacket(packet);
        var encrypted = _encryptor.Apply(framed);
        if (Environment.GetEnvironmentVariable("IRANDESK_WIRE_DUMP") == "1")
            Console.Error.WriteLine("WIRE-OUT " + Convert.ToHexString(framed));
        await SendFrameAsync(encrypted, ct);
    }

    /// <summary>خواندن یک بستهٔ کامل (شامل فریم‌های WebSocket تا اتمام بسته). Pull-based.</summary>
    public async Task<byte[]> ReceivePacketAsync(CancellationToken ct = default)
    {
        if (_decryptor is null) throw new AdapterNetworkException("ترنسپورت رمزنشده است.");
        var first = (await ReadThroughDecryptorAsync(1, ct))[0];
        var words = (int)first;
        if (words >= 127)
        {
            var more = await ReadThroughDecryptorAsync(3, ct);
            words = more[0] | (more[1] << 8) | (more[2] << 16);
        }
        return await ReadThroughDecryptorAsync(words << 2, ct);
    }

    private readonly Queue<byte> _decryptBuffer = new();

    private async Task<byte[]> ReadThroughDecryptorAsync(int count, CancellationToken ct)
    {
        while (_decryptBuffer.Count < count)
        {
            var frame = await ReceiveFrameAsync(ct);
            if (frame is null || frame.Length == 0)
                throw new AdapterNetworkException("سرور اتصال را بست.");
            foreach (var b in _decryptor!.Apply(frame))
                _decryptBuffer.Enqueue(b);
        }
        var result = new byte[count];
        for (var i = 0; i < count; i++) result[i] = _decryptBuffer.Dequeue();
        return result;
    }

    private async Task SendFrameAsync(byte[] data, CancellationToken ct)
    {
        var ws = _ws!;
        await _sendGate.WaitAsync(ct);
        try
        {
            await ws.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Binary, true, ct);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private async Task<byte[]?> ReceiveFrameAsync(CancellationToken ct)
    {
        var ws = _ws;
        if (ws is null || ws.State != WebSocketState.Open) return null;
        var buffer = new byte[128 * 1024];
        using var ms = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                Log.Warning("سرور WS را بست: code={Code}، reason={Reason}", result.CloseStatus, result.CloseStatusDescription);
                return null;
            }
            ms.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        return ms.ToArray();
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        // حلقهٔ پس‌زمینه برای رویدادها (پیام‌های بدون درخواست) — در Adapter برای updates استفاده می‌شود
        try
        {
            while (!ct.IsCancellationRequested && _ws is { State: WebSocketState.Open })
            {
                var packet = await ReceivePacketAsync(ct);
                PacketReceived?.Invoke(this, packet);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Log.Warning("حلقهٔ دریافت MTProto متوقف شد: {Error}", ex.Message);
        }
    }

    public async Task CloseAsync(CancellationToken ct = default)
    {
        var ws = Interlocked.Exchange(ref _ws, null);
        await _cts.CancelAsync();
        if (ws is not null)
        {
            try
            {
                if (ws.State == WebSocketState.Open)
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
            }
            catch { }
            ws.Dispose();
        }
    }

    /// <summary>بستن اتصال فعلی و ساخت اتصال تازه با هدر obfuscation جدید (برای تلاش مجدد دست‌دادن).</summary>
    public async Task ReconnectAsync(CancellationToken ct = default)
    {
        await CloseAsync(ct);
        // بازسازی CancellationTokenSource و جریان‌های رمز برای اتصال تازه
        await ConnectAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        _cts.Dispose();
        _sendGate.Dispose();
    }
}
