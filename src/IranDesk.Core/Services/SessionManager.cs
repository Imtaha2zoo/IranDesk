using System.Text.Json;
using IranDesk.Core.Abstractions;
using IranDesk.Core.Models;
using Microsoft.Extensions.Logging;

namespace IranDesk.Core.Services;

/// <summary>
/// مدیریت نشست کاربر: ذخیرهٔ امن (رمزنگاری‌شده)، بازگشایی و پاک‌سازی.
/// blob نشست هرگز به‌صورت متن ساده روی دیسک نمی‌نشیند.
/// </summary>
public sealed class SessionManager(
    ISessionStore store,
    ISecureStorage secureStorage,
    ILogger<SessionManager>? logger = null)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly Dictionary<string, SessionPayload> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public bool SecureStorageSupported => secureStorage.IsSupported;

    public async Task SaveAsync(SessionPayload payload, CancellationToken ct = default)
    {
        if (!secureStorage.IsSupported)
            throw new PlatformNotSupportedException("رمزنگاری نشست روی این سیستم پشتیبانی نمی‌شود (DPAPI فقط روی ویندوز است).");

        payload.LastRefreshUtc = DateTimeOffset.UtcNow;
        var json = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOpts);
        var blob = secureStorage.Protect(json);
        await store.SaveAsync(payload.AdapterId, blob, ct);

        lock (_lock)
        {
            _cache[payload.AdapterId] = payload;
        }
        logger?.LogDebug("نشست Adapter {AdapterId} با موفقیت ذخیره شد (رمزنگاری‌شده).", payload.AdapterId);
    }

    /// <summary>بازگشایی نشست؛ اگر blob خراب یا نامعتبر باشد پاک می‌شود و null برمی‌گردد.</summary>
    public async Task<SessionPayload?> LoadAsync(string adapterId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_cache.TryGetValue(adapterId, out var cached))
                return cached;
        }

        var blob = await store.LoadAsync(adapterId, ct);
        if (blob is null || blob.Length == 0)
            return null;

        try
        {
            var json = secureStorage.Unprotect(blob);
            var payload = JsonSerializer.Deserialize<SessionPayload>(json, JsonOpts);
            if (payload is not null)
            {
                lock (_cache)
                {
                    _cache[adapterId] = payload;
                }
            }
            return payload;
        }
        catch (Exception ex)
        {
            // نشست روی این سیستم قابل بازگشایی نیست (مثلاً جابه‌جایی فایل بین ماشین‌ها)
            logger?.LogWarning("بازگشایی نشست Adapter {AdapterId} ناموفق بود؛ نشست پاک می‌شود.", adapterId);
            await store.ClearAsync(adapterId, ct);
            return null;
        }
    }

    public async Task ClearAsync(string adapterId, CancellationToken ct = default)
    {
        await store.ClearAsync(adapterId, ct);
        lock (_lock)
        {
            _cache.Remove(adapterId);
        }
        logger?.LogInformation("نشست Adapter {AdapterId} به‌صورت امن پاک شد.", adapterId);
    }
}
