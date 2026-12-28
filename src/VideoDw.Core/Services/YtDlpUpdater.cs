namespace VideoDw.Core.Services;

public sealed record YtDlpUpdateResult(
    bool Success,
    string VersionBefore,
    string VersionAfter,
    string OutputSummary);

public static class YtDlpUpdater
{
    public static async Task<string> GetVersionAsync(string ytDlpPath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(ytDlpPath))
        {
            return "desconocida";
        }

        string? version = null;
        var result = await ProcessTreeRunner.RunAsync(
                ytDlpPath,
                ["--version"],
                onOutputLine: line =>
                {
                    if (version is null && !string.IsNullOrWhiteSpace(line))
                    {
                        version = line.Trim();
                    }
                },
                workingDirectory: Path.GetDirectoryName(ytDlpPath),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return result.ExitCode == 0 && !string.IsNullOrWhiteSpace(version)
            ? version
            : "desconocida";
    }

    public static async Task<YtDlpUpdateResult> UpdateAsync(
        string ytDlpPath,
        Action<string>? onLog = null,
        CancellationToken cancellationToken = default)
    {
        var versionBefore = await GetVersionAsync(ytDlpPath, cancellationToken).ConfigureAwait(false);
        var lines = new List<string>();

        void Capture(string line)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                lock (lines)
                {
                    lines.Add(line.Trim());
                }
                onLog?.Invoke(line);
            }
        }

        var runResult = await ProcessTreeRunner.RunAsync(
                ytDlpPath,
                ["-U"],
                onOutputLine: Capture,
                onErrorLine: Capture,
                workingDirectory: Path.GetDirectoryName(ytDlpPath),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var versionAfter = await GetVersionAsync(ytDlpPath, cancellationToken).ConfigureAwait(false);
        var summary = lines.Count > 0 ? string.Join(" | ", lines.TakeLast(2)) : string.Empty;

        return new YtDlpUpdateResult(
            Success: !runResult.Canceled && runResult.ExitCode == 0,
            VersionBefore: versionBefore,
            VersionAfter: versionAfter,
            OutputSummary: summary);
    }
}
