namespace VideoDw.Core.Services;

public static class TempDirectoryManager
{
    public static readonly TimeSpan DefaultStaleAge = TimeSpan.FromHours(2);

    public static string GetTempRootDirectory()
    {
        var localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
        return Path.Combine(localAppData, "VideoDw", "tmp");
    }

    public static string CreateTaskTempDirectory(Guid taskId, string? tempRootOverride = null)
    {
        var root = string.IsNullOrWhiteSpace(tempRootOverride) ? GetTempRootDirectory() : tempRootOverride;
        var taskDir = Path.Combine(root, taskId.ToString("N"));
        Directory.CreateDirectory(taskDir);
        return taskDir;
    }

    public static void TryDeleteDirectory(string? dirPath)
    {
        if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath))
        {
            return;
        }

        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                Directory.Delete(dirPath, recursive: true);
                return;
            }
            catch
            {
                if (attempt == 0)
                {
                    Thread.Sleep(100);
                }
            }
        }
    }

    /// <summary>
    /// Cleans up orphaned task temp directories older than <paramref name="maxAge"/> (default 2 hours)
    /// so opening a second VideoDw window never deletes temp files of an active download.
    /// </summary>
    public static void CleanupStaleDirectories(string? tempRootOverride = null, TimeSpan? maxAge = null)
    {
        var root = string.IsNullOrWhiteSpace(tempRootOverride) ? GetTempRootDirectory() : tempRootOverride;
        if (!Directory.Exists(root))
        {
            return;
        }

        var threshold = maxAge ?? DefaultStaleAge;
        var nowUtc = DateTime.UtcNow;

        try
        {
            foreach (var subDir in Directory.EnumerateDirectories(root))
            {
                try
                {
                    var latestWriteUtc = GetLatestActivityUtc(subDir);
                    if (nowUtc - latestWriteUtc > threshold)
                    {
                        TryDeleteDirectory(subDir);
                    }
                }
                catch
                {
                    // Never disrupt startup or another running instance
                }
            }
        }
        catch
        {
            // Non-fatal startup cleanup
        }
    }

    private static DateTime GetLatestActivityUtc(string directoryPath)
    {
        var latest = Directory.GetLastWriteTimeUtc(directoryPath);
        try
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(directoryPath, "*", SearchOption.AllDirectories))
            {
                var entryTime = File.GetLastWriteTimeUtc(entry);
                if (entryTime > latest)
                {
                    latest = entryTime;
                }
            }
        }
        catch
        {
            // Best-effort scan
        }
        return latest;
    }
}
