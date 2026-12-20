using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace IranDesk.UI.Converters;

/// <summary>
/// چیدمان حباب‌ها در RTL: پیام‌های خودمان سمت چپ، پیام‌های دیگران سمت راست.
/// </summary>
public sealed class OutgoingAlignmentConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? HorizontalAlignment.Left : HorizontalAlignment.Right;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>انتخاب استایل حباب بر اساس فرستنده.</summary>
public sealed class BubbleStyleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value is true ? "OutgoingBubble" : "IncomingBubble";
        return Application.Current.TryFindResource(key) is Style style ? style : Binding.DoNothing;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>true → Left (برای زمان پیام در حباب خروجی).</summary>
public sealed class OutgoingFooterAlignmentConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? HorizontalAlignment.Left : HorizontalAlignment.Right;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
