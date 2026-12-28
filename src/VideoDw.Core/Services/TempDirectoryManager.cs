namespace VideoDw.Core.Services;

public static class TempDirectoryManager
{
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

    public static void CleanupStaleDirectories(string? tempRootOverride = null)
    {
        var root = string.IsNullOrWhiteSpace(tempRootOverride) ? GetTempRootDirectory() : tempRootOverride;
        if (!Directory.Exists(root))
        {
            return;
        }

        try
        {
            foreach (var subDir in Directory.EnumerateDirectories(root))
            {
                TryDeleteDirectory(subDir);
            }
        }
        catch
        {
            // Non-fatal startup cleanup
        }
    }
}
