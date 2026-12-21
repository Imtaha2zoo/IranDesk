namespace IranDesk.Adapters.Soroush;

/// <summary>
/// ثابت‌های واقعی سرویس سروش پلاس که از تحلیل کلاینت رسمی راستی‌آزمایی شده‌اند.
/// مستندات کامل: docs/06-soroush-protocol-notes.md
/// </summary>
public static class SoroushEndpoints
{
    /// <summary>DC پیش‌فرض (DC3).</summary>
    public const int DefaultDcId = 3;

    /// <summary>آدرس سرور پیام‌رسانی سروش پلاس.</summary>
    public const string DefaultServerAddress = "im-server.splus.ir";

    public const int DefaultPort = 443;

    /// <summary>مسیر WebSocket برای ترنسپورت MTProto.</summary>
    public const string WebSocketPath = "/apiws";

    /// <summary>هدر Origin که کلاینت وب رسمی ارسال می‌کند (شرط سرور).</summary>
    public const string WebOrigin = "https://web.splus.ir";

    /// <summary>نشانی کامل ترنسپورت پیش‌فرض.</summary>
    public static Uri DefaultWebSocketUri => new($"wss://{DefaultServerAddress}:{DefaultPort}{WebSocketPath}");

    /// <summary>اعتبارهای اپ (همان مقادیر پیش‌فرض کلاینت رسمی).</summary>
    public const int ApiId = 1030400;
    public const string ApiHash = "6edb16cf88714a4e9a805e928c39c937";

    public const string AppVersion = "IranDesk 0.3.0";
    public const string DeviceModel = "Windows";
    public const string SystemVersion = "Windows 10/11";
    public const string LangCode = "fa";
}
