namespace IranDesk.Infrastructure;

/// <summary>
/// مسیرهای دادهٔ برنامه. روی ویندوز: %LOCALAPPDATA%\IranDesk
/// (برای تست روی سایر سیستم‌ها fallback به ~/.local/share/IranDesk).
/// </summary>
public sealed class AppPaths
{
    public required string Root { get; init; }
    public string Data { get; init; } = "";
    public string Cache { get; init; } = "";
    public string MediaCache { get; init; } = "";
    public string Logs { get; init; } = "";

    public static AppPaths Default()
    {
        string baseDir;
        if (OperatingSystem.IsWindows())
        {
            baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
        else
        {
            baseDir = Environment.GetEnvironmentVariable("HOME") ?? "/tmp";
            baseDir = Path.Combine(baseDir, ".local", "share");
        }

        var root = Path.Combine(baseDir, "IranDesk");
        return new AppPaths
        {
            Root = root,
            Data = Path.Combine(root, "data"),
            Cache = Path.Combine(root, "cache"),
            MediaCache = Path.Combine(root, "cache", "media"),
            Logs = Path.Combine(root, "logs")
        };
    }

    public void EnsureAll()
    {
        Directory.CreateDirectory(Data);
        Directory.CreateDirectory(Cache);
        Directory.CreateDirectory(MediaCache);
        Directory.CreateDirectory(Logs);
    }

    public string DatabasePath => Path.Combine(Data, "irandesk.db");
}
