using System.Windows;
using IranDesk.UI.Resources;

namespace IranDesk.UI.Views;

/// <summary>اعلان شیشه‌ای کم‌حجم در گوشهٔ پایین صفحه، با بسته‌شدن خودکار.</summary>
public partial class ToastWindow : Window
{
    private readonly System.Windows.Threading.DispatcherTimer _autoClose;

    public ToastWindow(string title, string body, int autoCloseSeconds = 4)
    {
        InitializeComponent();
        TitleText.Text = title;
        BodyText.Text = body;
        PositionBottomRight();
        MouseDown += (_, _) => Close();

        _autoClose = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(autoCloseSeconds) };
        _autoClose.Tick += (_, _) => Close();
        _autoClose.Start();
    }

    private void PositionBottomRight()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 12;
        Top = workArea.Bottom - 40;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // اعلان روی همهٔ پنجره‌ها ولی بدون جلب فوکوس
        Native.ShowWithoutActivation.Apply(this);
    }

    public static void Show(string title, string body, int autoCloseSeconds = 4)
    {
        if (Application.Current is null) return;
        var dispatcher = Application.Current.Dispatcher;
        if (!dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => Show(title, body, autoCloseSeconds));
            return;
        }
        var toast = new ToastWindow(title, body, autoCloseSeconds);
        toast.Closed += (_, _) =>
        {
            // اعلان‌های بعدی روی هم نمی‌نشینند؛ ساده و سبک
        };
        toast.Show();
    }
}

/// <summary>پنجره بدون جلب فوکوس (WS_EX_NOACTIVATE).</summary>
file static class Native
{
    public static class ShowWithoutActivation
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOPMOST = 0x00000008;

        public static void Apply(System.Windows.Window window)
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (hwnd == 0) return;
            var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOPMOST);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong(nint hWnd, int nIndex);

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong(nint hWnd, int nIndex, int dwNewLong);
    }
}
