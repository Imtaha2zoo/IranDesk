using System.Net.Http.Json;
using System.Text.Json;

namespace IranDesk.Infrastructure.Network;

/// <summary>
/// پوشش HttpClient با تلاش مجدد محدود برای خطاهای گذرا (۵xx و قطع شبکه)
/// و پشتیبانی از Retry-After. فقط برای درخواست‌های idempotent (GET) تلاش مجدد انجام می‌شود.
/// </summary>
public sealed class ApiHttpClient(HttpClient http, int maxRetries = 3)
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken ct = default,
        bool allowRetry = false)
    {
        HttpResponseMessage? response = null;
        for (var attempt = 0; attempt <= maxRetries; attempt++)
        {
            response = await http.SendAsync(request, ct);
            if (!IsTransient(response)) break;
            if (attempt == maxRetries) break;

            var delay = GetRetryDelay(response, attempt);
            if (request.Method != HttpMethod.Get && !allowRetry) break;
            await Task.Delay(delay, ct);
        }
        return response!;
    }

    public async Task<T?> GetJsonAsync<T>(string url, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var response = await SendAsync(request, ct, allowRetry: true);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOpts, ct);
    }

    private static bool IsTransient(HttpResponseMessage response)
        => (int)response.StatusCode >= 500 || response.StatusCode == System.Net.HttpStatusCode.RequestTimeout;

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        if (response.Headers.RetryAfter?.Delta is { } delta) return delta;
        return TimeSpan.FromMilliseconds(400 * Math.Pow(2, attempt));
    }
}
