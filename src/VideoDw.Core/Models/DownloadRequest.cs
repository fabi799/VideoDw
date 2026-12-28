namespace VideoDw.Core.Models;

public sealed record DownloadRequest(
    string Url,
    DownloadFormat Format,
    string OutputDirectory,
    TimeRange? TimeRange = null);
