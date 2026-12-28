using System.Globalization;

namespace VideoDw.Core.Models;

public sealed record TimeRange(TimeSpan? Start, TimeSpan? End)
{
    public bool IsEmpty => Start is null && End is null;

    public string ToYtDlpSection()
    {
        var startStr = Start.HasValue ? FormatTimestamp(Start.Value, ':') : "00:00";
        var endStr = End.HasValue ? FormatTimestamp(End.Value, ':') : "inf";
        return $"*{startStr}-{endStr}";
    }

    public string ToFilenameSuffix()
    {
        var startStr = Start.HasValue ? FormatTimestamp(Start.Value, '-') : "00-00";
        var endStr = End.HasValue ? FormatTimestamp(End.Value, '-') : "fin";
        return $"{startStr}_{endStr}";
    }

    public string ToDisplayString()
    {
        var startStr = Start.HasValue ? FormatTimestamp(Start.Value, ':') : "Inicio";
        var endStr = End.HasValue ? FormatTimestamp(End.Value, ':') : "Fin";
        return $"{startStr} – {endStr}";
    }

    public static string FormatTimestamp(TimeSpan value, char separator)
    {
        var totalHours = (int)value.TotalHours;
        if (totalHours > 0)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{totalHours:D2}{separator}{value.Minutes:D2}{separator}{value.Seconds:D2}");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{value.Minutes:D2}{separator}{value.Seconds:D2}");
    }
}
