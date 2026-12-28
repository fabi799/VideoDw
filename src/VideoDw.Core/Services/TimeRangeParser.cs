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

    public static bool TryParseParts(
        string? startHours,
        string? startMinutes,
        string? startSeconds,
        string? endHours,
        string? endMinutes,
        string? endSeconds,
        out TimeRange? range,
        out string? errorMessage)
    {
        range = null;
        errorMessage = null;

        if (!TryParseSideParts(startHours, startMinutes, startSeconds, "inicio", out var start, out errorMessage))
        {
            return false;
        }

        if (!TryParseSideParts(endHours, endMinutes, endSeconds, "fin", out var end, out errorMessage))
        {
            return false;
        }

        if (start is null && end is null)
        {
            errorMessage = "Indica al menos el tiempo de inicio o de fin.";
            return false;
        }

        if (start.HasValue && end.HasValue && start.Value >= end.Value)
        {
            errorMessage = "El tiempo de inicio debe ser menor que el tiempo de fin.";
            return false;
        }

        if (!start.HasValue && end.HasValue && end.Value <= TimeSpan.Zero)
        {
            errorMessage = "El tiempo de fin debe ser mayor que 00:00:00.";
            return false;
        }

        range = new TimeRange(start, end);
        return true;
    }

    private static bool TryParseSideParts(
        string? hoursText,
        string? minutesText,
        string? secondsText,
        string sideLabel,
        out TimeSpan? value,
        out string? errorMessage)
    {
        value = null;
        errorMessage = null;

        var hasH = !string.IsNullOrWhiteSpace(hoursText);
        var hasM = !string.IsNullOrWhiteSpace(minutesText);
        var hasS = !string.IsNullOrWhiteSpace(secondsText);

        if (!hasH && !hasM && !hasS)
        {
            return true;
        }

        if (!TryParsePart(hoursText, 0, 99, out var hh))
        {
            errorMessage = $"Horas de {sideLabel} inválidas (usa un valor entre 00 y 99).";
            return false;
        }

        if (!TryParsePart(minutesText, 0, 59, out var mm))
        {
            errorMessage = $"Minutos de {sideLabel} inválidos (usa un valor entre 00 y 59).";
            return false;
        }

        if (!TryParsePart(secondsText, 0, 59, out var ss))
        {
            errorMessage = $"Segundos de {sideLabel} inválidos (usa un valor entre 00 y 59).";
            return false;
        }

        value = TimeSpan.FromHours(hh) + TimeSpan.FromMinutes(mm) + TimeSpan.FromSeconds(ss);
        return true;
    }

    private static bool TryParsePart(string? raw, int min, int max, out int result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var trimmed = raw.Trim();
        foreach (var ch in trimmed)
        {
            if (!char.IsAsciiDigit(ch))
            {
                return false;
            }
        }

        return int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out result) &&
               result >= min &&
               result <= max;
    }
}
