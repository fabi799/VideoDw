using System.Globalization;
using System.Text.RegularExpressions;
using VideoDw.Core.Models;

namespace VideoDw.Core.Services;

public static partial class TimeRangeParser
{
    [GeneratedRegex(@"^(\d{1,3}):([0-5]\d)$", RegexOptions.Compiled)]
    private static partial Regex MmSsRegex();

    [GeneratedRegex(@"^(\d{1,3}):([0-5]\d):([0-5]\d)$", RegexOptions.Compiled)]
    private static partial Regex HhMmSsRegex();

    public static bool TryParseTimestamp(string? input, out TimeSpan result)
    {
        result = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();

        var mmSs = MmSsRegex().Match(trimmed);
        if (mmSs.Success)
        {
            var minutes = int.Parse(mmSs.Groups[1].Value, CultureInfo.InvariantCulture);
            var seconds = int.Parse(mmSs.Groups[2].Value, CultureInfo.InvariantCulture);
            result = TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
            return true;
        }

        var hhMmSs = HhMmSsRegex().Match(trimmed);
        if (hhMmSs.Success)
        {
            var hours = int.Parse(hhMmSs.Groups[1].Value, CultureInfo.InvariantCulture);
            var minutes = int.Parse(hhMmSs.Groups[2].Value, CultureInfo.InvariantCulture);
            var seconds = int.Parse(hhMmSs.Groups[3].Value, CultureInfo.InvariantCulture);
            result = TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
            return true;
        }

        return false;
    }

    public static bool TryParse(
        string? startText,
        string? endText,
        out TimeRange? range,
        out string? errorMessage)
    {
        range = null;
        errorMessage = null;

        var hasStart = !string.IsNullOrWhiteSpace(startText);
        var hasEnd = !string.IsNullOrWhiteSpace(endText);

        if (!hasStart && !hasEnd)
        {
            errorMessage = "Indica al menos el tiempo de inicio o de fin (MM:SS o HH:MM:SS).";
            return false;
        }

        TimeSpan? start = null;
        TimeSpan? end = null;

        if (hasStart)
        {
            if (!TryParseTimestamp(startText, out var parsedStart))
            {
                errorMessage = "Formato de inicio inválido. Usa MM:SS o HH:MM:SS (por ejemplo, 01:20 o 01:02:30).";
                return false;
            }
            start = parsedStart;
        }

        if (hasEnd)
        {
            if (!TryParseTimestamp(endText, out var parsedEnd))
            {
                errorMessage = "Formato de fin inválido. Usa MM:SS o HH:MM:SS (por ejemplo, 02:45 o 01:05:00).";
                return false;
            }
            end = parsedEnd;
        }

        if (start.HasValue && end.HasValue && start.Value >= end.Value)
        {
            errorMessage = "El tiempo de inicio debe ser menor que el tiempo de fin.";
            return false;
        }

        if (!start.HasValue && end.HasValue && end.Value <= TimeSpan.Zero)
        {
            errorMessage = "El tiempo de fin debe ser mayor que 00:00.";
            return false;
        }

        range = new TimeRange(start, end);
        return true;
    }
}
