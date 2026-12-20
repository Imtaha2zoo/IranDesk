using System.Net.WebSockets;
using IranDesk.Core.Exceptions;
using Serilog;

namespace IranDesk.Infrastructure.Network;

public sealed class ResilientWebSocketOptions
{
    public IDictionary<string, string> RequestHeaders { get; init; } = new Dictionary<string, string>();
    public TimeSpan KeepAliveInterval { get; init; } = TimeSpan.FromSeconds(20);
    public int InitialReconnectDelayMs { get; init; } = 1000;
    public int MaxReconnectDelayMs { get; init; } = 30000;
    /// <summary>پس از هر اتصال موفق (شامل اتصال مجدد) صدا زده می‌شود؛ برای دست‌دادن مجدد لایهٔ بالاتر.</summary>
    public Func<CancellationToken, Task>? OnConnectedAsync { get; set; }
}

/// <summary>
/// کلاینت WebSocket با اتصال مجدد خودکار (بک‌آف نمایی + jitter)، keepalive و
/// پشتیبانی از فریم‌های متنی/باینری. هستهٔ ارتباط زندهٔ Adapterها.
/// </summary>
public sealed class ResilientWebSocketClient(Uri endpoint, ResilientWebSocketOptions? options = null) : IAsyncDisposable
{
    private readonly Uri _endpoint = endpoint;
    private readonly ResilientWebSocketOptions _options = options ?? new ResilientWebSocketOptions();
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly CancellationTokenSource _lifetimeCts = new();
    private ClientWebSocket? _ws;
    private Task? _pumpTask;
    private int _reconnectAttempt;

    public event EventHandler<Core.ConnectionState>? StateChanged;
    public event EventHandler<byte[]>? BinaryReceived;
    public event EventHandler<string>? TextReceived;

    public Core.ConnectionState State { get; private set; } = Core.ConnectionState.Disconnected;
    public bool IsConnected => State is Core.ConnectionState.Connected;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (_pumpTask is not null) throw new InvalidOperationException("کلاینت قبلاً شروع شده است.");
        _pumpTask = PumpLoopAsync(_lifetimeCts.Token);
        await Task.CompletedTask;
        ct.ThrowIfCancellationRequested();
    }

    private async Task PumpLoopAsync(CancellationToken lifetime)
    {
        while (!lifetime.IsCancellationRequested)
        {
            try
            {
                SetState(Core.ConnectionState.Connecting);
                using var socketCts = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
                var ws = new ClientWebSocket();
                foreach (var (key, value) in _options.RequestHeaders)
                    ws.Options.SetRequestHeader(key, value);
                ws.Options.KeepAliveInterval = _options.KeepAliveInterval;

                Log.Information("اتصال WebSocket به {Endpoint} …", SanitizeEndpoint());
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(socketCts.Token);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
                await ws.ConnectAsync(_endpoint, timeoutCts.Token);
                _ws = ws;
                _reconnectAttempt = 0;
                SetState(Core.ConnectionState.Connected);
                Log.Information("WebSocket متصل شد: {Endpoint}", SanitizeEndpoint());

                if (_options.OnConnectedAsync is not null)
                    await _options.OnConnectedAsync(socketCts.Token);

                await ReceiveLoopAsync(ws, socketCts.Token);
            }
            catch (OperationCanceledException) when (_lifetimeCts.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.Warning("اتصال WebSocket قطع شد: {Error}", ex.Message);
            }
            finally
            {
                await CloseSocketQuietlyAsync();
            }

            if (lifetime.IsCancellationRequested) break;

            _reconnectAttempt++;
            SetState(Core.ConnectionState.Reconnecting);
            var delay = Math.Min(
                _options.MaxReconnectDelayMs,
                _options.InitialReconnectDelayMs * (int)Math.Pow(2, Math.Min(_reconnectAttempt, 5)));
            delay += Random.Shared.Next(0, 300); // jitter برای جلوگیری از thundering herd
            Log.Information("اتصال مجدد پس از {Delay} میلی‌ثانیه (تلاش {N}) …", delay, _reconnectAttempt);
            try
            {
                await Task.Delay(delay, lifetime);
            }
            catch (OperationCanceledException) { break; }
        }
        SetState(Core.ConnectionState.Disconnected);
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                if (result.MessageType is WebSocketMessageType.Close)
                    return;
                message.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Binary)
                BinaryReceived?.Invoke(this, message.ToArray());
            else
                TextReceived?.Invoke(this, System.Text.Encoding.UTF8.GetString(message.ToArray()));
        }
    }

    public async Task SendAsync(byte[] payload, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_lifetimeCts.IsCancellationRequested, this);
        await _sendGate.WaitAsync(ct);
        try
        {
            var ws = _ws;
            if (ws is null || ws.State != WebSocketState.Open)
                throw new AdapterNetworkException("اتصال WebSocket باز نیست.");
            await ws.SendAsync(new ArraySegment<byte>(payload), WebSocketMessageType.Binary, true, ct);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    public async Task SendAsync(string text, CancellationToken ct = default)
        => await SendAsync(System.Text.Encoding.UTF8.GetBytes(text), ct);

    public async Task DisconnectAsync()
    {
        await _lifetimeCts.CancelAsync();
        await CloseSocketQuietlyAsync();
    }

    private async Task CloseSocketQuietlyAsync()
    {
        var ws = Interlocked.Exchange(ref _ws, null);
        if (ws is null) return;
        try
        {
            if (ws.State == WebSocketState.Open)
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        }
        catch { /* قطع بی‌صدا */ }
        finally
        {
            ws.Dispose();
            SetState(Core.ConnectionState.Disconnected);
        }
    }

    private void SetState(Core.ConnectionState state)
    {
        if (State == state) return;
        State = state;
        StateChanged?.Invoke(this, state);
    }

    private string SanitizeEndpoint()
    {
        // آدرس سرور حساس نیست اما برای تمیزی لاگ، کوئری‌استرینگ حذف می‌شود
        return _endpoint.GetLeftPart(System.UriPartial.Path);
    }

    public async ValueTask DisposeAsync()
    {
        await _lifetimeCts.CancelAsync();
        if (_pumpTask is not null)
        {
            try { await _pumpTask.WaitAsync(TimeSpan.FromSeconds(3)); } catch { }
        }
        await CloseSocketQuietlyAsync();
        _lifetimeCts.Dispose();
        _sendGate.Dispose();
    }
}
