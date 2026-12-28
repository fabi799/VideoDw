namespace VideoDw.Core.Models;

public sealed record ProgressUpdate(
    string RawLine,
    double? Percentage = null,
    string? Speed = null,
    string? Eta = null,
    DownloadStatus? StatusHint = null,
    string? Title = null,
    string? FinalFilePath = null);
