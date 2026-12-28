using System.Globalization;
using System.Text.RegularExpressions;
using VideoDw.Core.Models;

namespace VideoDw.Core.Services;

public static partial class YtDlpProgressParser
{
    [GeneratedRegex(@"^\[download\]\s+(\d+(?:\.\d+)?)%\s+of\s+~?\s*[^\s]+(?:\s+at\s+([^\s]+))?(?:\s+ETA\s+([^\s]+))?", RegexOptions.Compiled)]
    private static partial Regex StandardDownloadRegex();

    [GeneratedRegex(@"^\[download\]\s+Destination:\s+(.+)$", RegexOptions.Compiled)]
    private static partial Regex DestinationRegex();

    [GeneratedRegex(@"^\[(?:Merger|ExtractAudio)\]\s+(?:Merging formats into|Destination:)\s+""?([^""]+)""?$", RegexOptions.Compiled)]
    private static partial Regex PostProcessDestinationRegex();

    [GeneratedRegex(@"time=(\d{2}:\d{2}:\d{2}\.\d+).*?speed=\s*([^\s]+)", RegexOptions.Compiled)]
    private static partial Regex FfmpegProgressRegex();

    public static ProgressUpdate ParseLine(string? rawLine)
    {
        if (string.IsNullOrWhiteSpace(rawLine))
        {
            return new ProgressUpdate(string.Empty);
        }

        var line = rawLine.Trim();

        // 1. Structured title marker
        if (line.StartsWith(YtDlpArgumentBuilder.TitlePrefix, StringComparison.Ordinal))
        {
            var title = line[YtDlpArgumentBuilder.TitlePrefix.Length..].Trim();
            if (!string.IsNullOrWhiteSpace(title) && !title.Equals("NA", StringComparison.OrdinalIgnoreCase))
            {
                return new ProgressUpdate(line, Title: title);
            }
            return new ProgressUpdate(line);
        }

        // 2. Structured final output filepath marker
        if (line.StartsWith(YtDlpArgumentBuilder.FilePrefix, StringComparison.Ordinal))
        {
            var filePath = line[YtDlpArgumentBuilder.FilePrefix.Length..].Trim();
            if (!string.IsNullOrWhiteSpace(filePath) && !filePath.Equals("NA", StringComparison.OrdinalIgnoreCase))
            {
                return new ProgressUpdate(line, FinalFilePath: filePath);
            }
            return new ProgressUpdate(line);
        }

        // 3. Structured progress template
        if (line.StartsWith(YtDlpArgumentBuilder.ProgressPrefix, StringComparison.Ordinal))
        {
            var payload = line[YtDlpArgumentBuilder.ProgressPrefix.Length..];
            var parts = payload.Split('|');
            double? pct = parts.Length > 0 ? ParsePercentage(parts[0]) : null;
            string? speed = parts.Length > 1 ? CleanMetric(parts[1]) : null;
            string? eta = parts.Length > 2 ? CleanMetric(parts[2]) : null;

            return new ProgressUpdate(
                line,
                Percentage: pct,
                Speed: speed,
                Eta: eta,
                StatusHint: DownloadStatus.Downloading);
        }

        // 4. Standard yt-dlp [download] progress line
        var stdMatch = StandardDownloadRegex().Match(line);
        if (stdMatch.Success)
        {
            var pct = ParsePercentage(stdMatch.Groups[1].Value);
            var speed = stdMatch.Groups[2].Success ? CleanMetric(stdMatch.Groups[2].Value) : null;
            var eta = stdMatch.Groups[3].Success ? CleanMetric(stdMatch.Groups[3].Value) : null;

            return new ProgressUpdate(
                line,
                Percentage: pct,
                Speed: speed,
                Eta: eta,
                StatusHint: DownloadStatus.Downloading);
        }

        // 5. Already downloaded
        if (line.StartsWith("[download]", StringComparison.Ordinal) &&
            line.Contains("has already been downloaded", StringComparison.OrdinalIgnoreCase))
        {
            return new ProgressUpdate(line, Percentage: 100.0, StatusHint: DownloadStatus.Processing);
        }

        // 6. Destination path fallback
        var destMatch = DestinationRegex().Match(line);
        if (destMatch.Success)
        {
            return new ProgressUpdate(line, StatusHint: DownloadStatus.Downloading, FinalFilePath: destMatch.Groups[1].Value.Trim());
        }

        // 7. Post-processing stages
        if (line.StartsWith("[ExtractAudio]", StringComparison.Ordinal) ||
            line.StartsWith("[Merger]", StringComparison.Ordinal) ||
            line.StartsWith("[EmbedThumbnail]", StringComparison.Ordinal) ||
            line.StartsWith("[Metadata]", StringComparison.Ordinal) ||
            line.StartsWith("[FixupM4a]", StringComparison.Ordinal) ||
            line.StartsWith("[VideoRemuxer]", StringComparison.Ordinal))
        {
            var postDest = PostProcessDestinationRegex().Match(line);
            var filePath = postDest.Success ? postDest.Groups[1].Value.Trim() : null;
            return new ProgressUpdate(line, StatusHint: DownloadStatus.Processing, FinalFilePath: filePath);
        }

        // 8. FFmpeg progress during --download-sections or remuxing (video & audio)
        var ffMatch = FfmpegProgressRegex().Match(line);
        if (ffMatch.Success)
        {
            var speed = CleanMetric(ffMatch.Groups[2].Value);
            return new ProgressUpdate(
                line,
                Speed: speed is not null ? $"ffmpeg {speed}" : null,
                Eta: ffMatch.Groups[1].Value,
                StatusHint: DownloadStatus.Processing);
        }

        return new ProgressUpdate(line);
    }

    private static double? ParsePercentage(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var cleaned = raw.Trim().TrimEnd('%').Trim();
        if (double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return Math.Clamp(value, 0.0, 100.0);
        }

        return null;
    }

    private static string? CleanMetric(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var cleaned = raw.Trim();
        if (cleaned.Equals("NA", StringComparison.OrdinalIgnoreCase) ||
            cleaned.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
            cleaned.Equals("Unknown B/s", StringComparison.OrdinalIgnoreCase) ||
            cleaned.Equals("N/A", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return cleaned;
    }
}
