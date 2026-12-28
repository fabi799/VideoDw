using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using VideoDw.Core.Models;

namespace VideoDw.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (Invert)
        {
            flag = !flag;
        }
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class ZeroToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int count && count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class StatusToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush QueuedBrush = new(Color.FromRgb(0x8B, 0x92, 0xA0));
    private static readonly SolidColorBrush DownloadingBrush = new(Color.FromRgb(0xFF, 0x3B, 0x30));
    private static readonly SolidColorBrush ProcessingBrush = new(Color.FromRgb(0xF5, 0x9E, 0x0B));
    private static readonly SolidColorBrush CompletedBrush = new(Color.FromRgb(0x22, 0xC5, 0x5E));
    private static readonly SolidColorBrush CanceledBrush = new(Color.FromRgb(0x9C, 0xA3, 0xAF));
    private static readonly SolidColorBrush ErrorBrush = new(Color.FromRgb(0xEF, 0x44, 0x44));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is DownloadStatus status
            ? status switch
            {
                DownloadStatus.Queued => QueuedBrush,
                DownloadStatus.Downloading => DownloadingBrush,
                DownloadStatus.Processing => ProcessingBrush,
                DownloadStatus.Completed => CompletedBrush,
                DownloadStatus.Canceled => CanceledBrush,
                DownloadStatus.Error => ErrorBrush,
                _ => QueuedBrush
            }
            : QueuedBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class FormatEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DownloadFormat format && parameter is string param &&
            Enum.TryParse<DownloadFormat>(param, ignoreCase: true, out var target))
        {
            return format == target;
        }
        return false;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true && parameter is string param &&
            Enum.TryParse<DownloadFormat>(param, ignoreCase: true, out var target))
        {
            return target;
        }
        return Binding.DoNothing;
    }
}
