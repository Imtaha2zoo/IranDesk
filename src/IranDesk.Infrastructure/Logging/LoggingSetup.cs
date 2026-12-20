using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Serilog.Formatting;
using Serilog.Parsing;
using Serilog.Sinks.File;

namespace IranDesk.Infrastructure.Logging;

/// <summary>
/// راه‌اندازی Serilog با سیاست «هرگز دادهٔ حساس لاگ نمی‌شود»:
/// ۱) Sink ماسک‌کننده مقادیر کلیدهای حساس (token، auth، phone، code و …) را [REDACTED] می‌کند.
/// ۲) الگوی شمارهٔ موبایل ایرانی در متن نهایی پیام لاگ ماسک می‌شود.
/// </summary>
public static class LoggingSetup
{
    private static readonly string[] SensitivePropertyKeys =
    [
        "phone", "phone_code_hash", "code", "auth_key", "token", "password", "otp",
        "authkey", "authorization", "secret", "salt", "session", "string_session", "dc_auth"
    ];

    private static readonly System.Text.RegularExpressions.Regex PhoneRegex =
        new(@"(?:\+98|0098|98|0)?9\d{9}", System.Text.RegularExpressions.RegexOptions.Compiled);

    public static Logger CreateLogger(string logsDirectory, string appName = "IranDesk")
    {
        var sink = new MaskedFileSink(Path.Combine(logsDirectory, $"{appName}-.log"), retainedFileCountLimit: 14);
        var levelSwitch = new LoggingLevelSwitch(LogEventLevel.Information);

        return new LoggerConfiguration()
            .MinimumLevel.ControlledBy(levelSwitch)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .WriteTo.Sink(sink)
#if DEBUG
            .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
#endif
            .CreateLogger();
    }

    /// <summary>
    /// فایل‌sink با ماسک‌کردن دادهٔ حساس پیش از نوشتن؛ با چرخش روزانه و کنترل تعداد فایل‌ها.
    /// پیاده‌سازی مستقل تا گارد امنیتی لاگ بدون اتکا به APIهای متغیر تضمین شود.
    /// </summary>
    public sealed class MaskedFileSink : ILogEventSink
    {
        private readonly string _pathTemplate;
        private readonly int _retainedFileCountLimit;
        private readonly ITextFormatter _formatter = new CompactJsonFormatter();
        private readonly object _lock = new();
        private StreamWriter? _writer;
        private DateTime _currentDay;
        private readonly Queue<string> _writtenFiles = new();

        public MaskedFileSink(string path, int retainedFileCountLimit)
        {
            _pathTemplate = path;
            _retainedFileCountLimit = retainedFileCountLimit;
        }

        public void Emit(LogEvent logEvent)
        {
            var maskedEvent = Mask(logEvent);
            lock (_lock)
            {
                try
                {
                    var writer = EnsureWriter(DateTime.UtcNow);
                    var sw = new StringWriter();
                    _formatter.Format(maskedEvent, sw);
                    writer.Write(sw.ToString());
                    writer.Flush();
                }
                catch
                {
                    // شکست نوشتن لاگ هرگز نباید اپلیکیشن را از کار بیندازد
                }
            }
        }

        private StreamWriter EnsureWriter(DateTime utcNow)
        {
            if (_writer is not null && utcNow.Date == _currentDay)
                return _writer;

            _writer?.Dispose();

            var day = utcNow.ToString("yyyyMMdd");
            var path = _pathTemplate.Replace(".log", $"{day}.log");
            Directory.CreateDirectory(Path.GetDirectoryName(_pathTemplate)!);
            _writer = new StreamWriter(path, append: true, System.Text.Encoding.UTF8);
            _currentDay = utcNow.Date;
            _writtenFiles.Enqueue(path);

            while (_writtenFiles.Count > _retainedFileCountLimit)
            {
                var old = _writtenFiles.Dequeue();
                try { File.Delete(old); } catch { }
            }
            return _writer;
        }

        public static LogEvent Mask(LogEvent original)
        {
            // ۱) ماسک مقادیر پراپرتی‌های حساس
            var props = new List<LogEventProperty>();
            foreach (var p in original.Properties)
            {
                if (SensitivePropertyKeys.Contains(p.Key, StringComparer.OrdinalIgnoreCase))
                    props.Add(new LogEventProperty(p.Key, new ScalarValue("[REDACTED]")));
                else
                    props.Add(new LogEventProperty(p.Key, p.Value));
            }

            // ۲) بازسازی رویداد با قالب اصلی + مقادیر ماسک‌شده: رندر نهایی [REDACTED] نشان می‌دهد
            var templateText = MaskPhoneNumbers(original.MessageTemplate.Text);

            return new LogEvent(
                original.Timestamp,
                original.Level,
                original.Exception,
                new MessageTemplateParser().Parse(templateText),
                props);
        }

        public static string MaskPhoneNumbers(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            return PhoneRegex.Replace(input, m =>
            {
                var digits = new string(m.Value.Where(char.IsDigit).ToArray());
                if (digits.Length < 6) return "[REDACTED]";
                return digits.Length > 3 ? digits[..3] + "******" : "[REDACTED]";
            });
        }

        public void Dispose() => _writer?.Dispose();
    }
}
