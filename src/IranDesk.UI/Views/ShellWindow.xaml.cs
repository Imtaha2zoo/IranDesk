using System.Windows;
using System.Windows.Threading;
using IranDesk.UI.Native;
using IranDesk.UI.Resources;
using IranDesk.UI.Services;
using IranDesk.UI.ViewModels;

namespace IranDesk.UI.Views;

public partial class ShellWindow : Window
{
    private readonly ShellViewModel _viewModel;
    private readonly DispatcherTimer _loadTimer;

    public ShellWindow(ShellViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
        Loaded += OnLoaded;
        Closed += OnClosed;

        _viewModel.LoggedOut += () => Dispatcher.Invoke(() =>
        {
            LogoutRequested?.Invoke(this, EventArgs.Empty);
        });

        // تلاش برای بارگذاری گفت‌وگوها پس از باز شدن پوسته
        _loadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _loadTimer.Tick += async (_, _) =>
        {
            _loadTimer.Stop();
            try
            {
                await _viewModel.LoadConversationsAsync();
            }
            catch (IranDesk.Core.Exceptions.ProtocolNotReadyException)
            {
                // وضعیت صادقانه در UI نمایش داده می‌شود
            }
            catch (Exception ex)
            {
                ToastNotificationService.ShowErrorStatic(PersianText.ErrorTitle, PersianText.NetworkError);
                Serilog.Log.Warning("بارگذاری گفت‌وگوها ناموفق: {Error}", ex.Message);
            }
        };
        _loadTimer.Start();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AcrylicBlur.Apply(this, alpha: 0x8C);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _loadTimer.Stop();
    }

    /// <summary>پس از خروج از حساب، به پنجرهٔ ورود برمی‌گردیم.</summary>
    public event EventHandler? LogoutRequested;

    private void OnComposerKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
                return; // Shift+Enter = خط جدید
            e.Handled = true;
            if (_viewModel.SendMessageCommand.CanExecute(null))
                _viewModel.SendMessageCommand.Execute(null);
        }
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
