using IranDesk.Core.Abstractions;

namespace IranDesk.UI.Services;

/// <summary>پیاده‌سازی INotificationService با اعلان شیشه‌ای WPF.</summary>
public sealed class ToastNotificationService : INotificationService
{
    public void ShowMessageNotification(string conversationTitle, string senderName, string body, string? conversationId)
        => ShowSafe(VIEWNotificationTitle(senderName, conversationTitle), body);

    public void ShowInfo(string title, string body) => ShowSafe(title, body);

    public void ShowError(string title, string body) => ShowSafe(title, body);

    public static void ShowErrorStatic(string title, string body) => ShowSafe(title, body);

    private static string VIEWNotificationTitle(string senderName, string conversationTitle)
        => string.IsNullOrWhiteSpace(conversationTitle) || conversationTitle == senderName
            ? senderName
            : $"{senderName} — {conversationTitle}";

    private static void ShowSafe(string title, string body)
    {
        try
        {
            Views.ToastWindow.Show(title, body);
        }
        catch
        {
            // شکست اعلان هرگز نباید اپلیکیشن را متوقف کند
        }
    }
}
