using System.Windows;
using System.Windows.Threading;
using IranDesk.Core;
using IranDesk.Core.Abstractions;
using IranDesk.Core.Models;
using IranDesk.Infrastructure;
using IranDesk.Infrastructure.Database;
using IranDesk.Infrastructure.Logging;
using IranDesk.Infrastructure.Security;
using IranDesk.Adapters.Soroush;
using IranDesk.Core.Exceptions;
using IranDesk.Core.Services;
using IranDesk.UI.Resources;
using IranDesk.UI.Services;
using IranDesk.UI.ViewModels;
using IranDesk.UI.Views;
using Microsoft.Extensions.Logging;
using Serilog;

namespace IranDesk.UI;

/// <summary>
/// نقطهٔ ورود و ترکیب وابستگی‌ها (composition root) — بدون کانتینر DI خارجی
/// تا وابستگی‌ها حداقل بمانند.
/// </summary>
public partial class App : Application
{
    public static AppServices Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // خطاهای منت‌هندل‌شده هرگز بی‌صدا نابود نشوند
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        try
        {
            var paths = AppPaths.Default();
            paths.EnsureAll();
            Log.Logger = LoggingSetup.CreateLogger(paths.Logs);
            Log.Information("ایران‌دسک آغاز شد (نسخه 0.3.0).");

            var database = new IranDeskDatabase(paths.DatabasePath, Log.Logger);
            database.Initialize();

            ISecureStorage secureStorage = new DpapiSecureStorage();
            var sessionStore = new SqliteSessionStore(database);
            var conversationRepository = new SqliteConversationRepository(database);
            var messageRepository = new SqliteMessageRepository(database);
            var contactRepository = new SqliteContactRepository(database);
            var sessionManager = new SessionManager(sessionStore, secureStorage);
            INotificationService notifications = new ToastNotificationService();

            var adapter = new SoroushPlusAdapter(sessionManager, CreateLogger<SoroushPlusAdapter>());
            var client = new MessengerClient(adapter, messageRepository, conversationRepository, notifications,
                CreateLogger<MessengerClient>());

            Services = new AppServices(client, adapter, paths, notifications, sessionManager, contactRepository);

            StartFlow();
        }
        catch (Exception ex)
        {
            // اگر راه‌اندازی اولیه شکست خورد، هرگز بی‌صدا کرش نمی‌کنیم:
            // پیام واضح + مسیر لاگ‌ها برای کاربر نمایش داده می‌شود.
            try { Log.Fatal(ex, "راه‌اندازی اولیه شکست خورد."); Log.CloseAndFlush(); } catch { }
            MessageBox.Show(
                "راه‌اندازی اولیهٔ ایران‌دسک ناموفق بود:\n\n" + ex.Message +
                "\n\nگزارش کامل در این پوشه ذخیره شده است:\n" +
                System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "IranDesk", "logs"),
                "ایران‌دسک", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    /// <summary>
    /// جریان شروع: راه‌اندازی Adapter (بازیابی نشست ذخیره‌شده از دیتابیس) و سپس تلاش برای
    /// ورود بی‌صدا؛ در صورت نبود/نامعتبر بودن نشست یا نبود شبکه → پنجرهٔ ورود.
    /// </summary>
    private async void StartFlow()
    {
        try
        {
            // مهم: InitializeAsync باید فراخوانی شود تا نشست ذخیره‌شده از دیتابیس خوانده شود؛
            // در نسخهٔ قبل فراخوانی نمی‌شد و بازیابی نشست همیشه ناموفق بود.
            await Services.Client.StartAsync();

            var restored = await Services.Client.TryRestoreSessionAsync();
            if (restored)
            {
                ToastWindow.Show(PersianText.NoticeTitle, PersianText.SessionRestored);
                OpenShell();
                return;
            }
        }
        catch (Exception ex)
        {
            Log.Warning("بازنشانی نشست انجام نشد: {Error}", ex.Message);
        }
        OpenLogin();
    }

    private void OpenLogin()
    {
        var loginVm = new LoginViewModel(Services.Client);
        var loginWindow = new LoginWindow(loginVm);
        loginWindow.LoginCompleted += (_, _) =>
        {
            OpenShell();
            loginWindow.Close();
        };
        loginWindow.Closed += (_, _) =>
        {
            // اگر کاربر پنجرهٔ ورود را بست و پوسته باز نشده، برنامه خارج می‌شود.
            // با BeginInvoke بررسی با تأخیر انجام می‌شود تا بسته‌شدن پنجرهٔ ورود
            // هنگام ورود موفق (قبل از باز شدن پوسته) باعث خاموشی برنامه نشود.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Windows.Count == 0) Shutdown();
            }), System.Windows.Threading.DispatcherPriority.Background);
        };
        loginWindow.Show();
        MainWindow = loginWindow;
    }

    private void OpenShell()
    {
        var shellVm = new ShellViewModel(Services.Client, RestoreAccountForDisplay());
        var shellWindow = new ShellWindow(shellVm);
        shellWindow.LogoutRequested += (_, _) =>
        {
            shellWindow.Close();
            OpenLogin();
        };
        shellWindow.Show();
        MainWindow = shellWindow;
    }

    /// <summary>اطلاعات نمایشی حساب از Adapter (بدون دادهٔ رمز).</summary>
    private Account? RestoreAccountForDisplay()
    {
        var adapter = Services.Adapter;
        return adapter.State is Core.ConnectionState.Authenticated
            ? new Account { Id = "current", DisplayName = "" }
            : null;
    }

    private static ILogger<T> CreateLogger<T>() where T : class
        => new SerilogLogger<T>(Log.Logger);

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "خطای منت‌هندل‌شده در UI.");
        var message = e.Exception is IranDeskException ide ? ide.Message : PersianText.GenericError;
        MessageBox.Show(message, PersianText.ErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        Log.Fatal(e.ExceptionObject as Exception, "خطای منت‌هندل‌شده در سطح AppDomain.");
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "خطای نادیده‌مانده در Task — برای جلوگیری از خاموشی ناگهانی علامت‌خوانده شد.");
        e.SetObserved();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("ایران‌دسک بسته شد.");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}

/// <summary>نگاشت Serilog به ILogger<T> بدون وابستگی اضافی.</summary>
internal sealed class SerilogLogger<T>(Serilog.ILogger logger) : ILogger<T> where T : class
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;
        var message = formatter(state, exception);
        logger.Write(MapLevel(logLevel), exception, "[{Category}] {Message}", typeof(T).Name, message);
    }

    private static Serilog.Events.LogEventLevel MapLevel(LogLevel level) => level switch
    {
        LogLevel.Trace => Serilog.Events.LogEventLevel.Verbose,
        LogLevel.Debug => Serilog.Events.LogEventLevel.Debug,
        LogLevel.Information => Serilog.Events.LogEventLevel.Information,
        LogLevel.Warning => Serilog.Events.LogEventLevel.Warning,
        LogLevel.Error => Serilog.Events.LogEventLevel.Error,
        LogLevel.Critical => Serilog.Events.LogEventLevel.Fatal,
        _ => Serilog.Events.LogEventLevel.Information
    };
}

/// <summary>اشتراک سرویس‌های ترکیب‌شده بین پنجره‌ها.</summary>
public sealed class AppServices(
    MessengerClient client,
    IMessengerAdapter adapter,
    AppPaths paths,
    INotificationService notifications,
    SessionManager sessionManager,
    IContactRepository contactRepository)
{
    public MessengerClient Client { get; } = client;
    public IMessengerAdapter Adapter { get; } = adapter;
    public AppPaths Paths { get; } = paths;
    public INotificationService Notifications { get; } = notifications;
    public SessionManager Sessions { get; } = sessionManager;
    public IContactRepository Contacts { get; } = contactRepository;
}
