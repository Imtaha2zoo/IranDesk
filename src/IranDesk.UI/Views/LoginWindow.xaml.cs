using System.ComponentModel;
using System.Net.Sockets;
using System.Windows;
using IranDesk.Core.Models;
using IranDesk.UI.Native;
using IranDesk.UI.Resources;
using IranDesk.UI.ViewModels;

namespace IranDesk.UI.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
        Loaded += OnLoaded;
        Closing += OnClosing;
        _viewModel.LoginSucceeded += OnLoginSucceeded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AcrylicBlur.Apply(this, alpha: 0x99);
        _ = ProbeServerAsync();
    }

    /// <summary>
    /// بررسی سریع دسترس‌پذیری شبکهٔ سرور سروش پلاس (DNS + TCP/TLS).
    /// فقط برای اطلاع کاربر است؛ هیچ درخواستی به پروتکل زده نمی‌شود و
    /// هر شکستی بی‌صدا در وضعیت نوار پایین نمایش داده می‌شود — بدون کرش.
    /// </summary>
    private async System.Threading.Tasks.Task ProbeServerAsync()
    {
        ServerStatusText.Text = PersianText.ServerProbeChecking;
        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            await client.ConnectAsync(SoroushEndpointsHost, 443, timeout.Token);
            ServerStatusText.Text = PersianText.ServerProbeOk;
        }
        catch (OperationCanceledException)
        {
            ServerStatusText.Text = PersianText.ServerProbeTimeout;
        }
        catch (Exception)
        {
            ServerStatusText.Text = PersianText.ServerProbeFail;
        }
    }

    /// <summary>آدرس سرور پیام‌رسانی سروش پلاس (همان مقصد ترنسپورت MTProto).</summary>
    private const string SoroushEndpointsHost = "im-server.splus.ir";

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        // هیچ تایمر پس‌زمینه‌ای باقی نمی‌ماند؛ انیمیشن اسپینر توسط Storyboard خود XAML کنترل می‌شود.
    }

    private void OnLoginSucceeded(AuthResult result)
    {
        LoginCompleted?.Invoke(this, result);
    }

    /// <summary>پس از ورود موفق، پنجرهٔ ورود بسته می‌شود و پوستهٔ اصلی باز می‌شود.</summary>
    public event EventHandler<AuthResult>? LoginCompleted;

    private void OnSecondPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.PasswordBox box)
            _viewModel.SecondPassword = box.Password;
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
