namespace VideoDw.Core.Models;

public enum DownloadStatus
{
    Queued,
    Downloading,
    Processing,
    Completed,
    Canceled,
    Error
}
