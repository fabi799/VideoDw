namespace VideoDw.Core.Models;

public enum VideoQuality
{
    Best = 0,
    P2160 = 2160,
    P1440 = 1440,
    P1080 = 1080,
    P720 = 720,
    P480 = 480
}

public static class VideoQualityExtensions
{
    public static string ToDisplayLabel(this VideoQuality quality) => quality switch
    {
        VideoQuality.Best => "Máxima",
        VideoQuality.P2160 => "4K (2160p)",
        VideoQuality.P1440 => "1440p",
        VideoQuality.P1080 => "1080p",
        VideoQuality.P720 => "720p",
        VideoQuality.P480 => "480p",
        _ => "Máxima"
    };

    public static string ToShortBadge(this VideoQuality quality) => quality switch
    {
        VideoQuality.Best => "Máxima",
        VideoQuality.P2160 => "4K",
        VideoQuality.P1440 => "1440p",
        VideoQuality.P1080 => "1080p",
        VideoQuality.P720 => "720p",
        VideoQuality.P480 => "480p",
        _ => "Máxima"
    };

    public static int? GetMaxHeight(this VideoQuality quality) => quality switch
    {
        VideoQuality.P2160 => 2160,
        VideoQuality.P1440 => 1440,
        VideoQuality.P1080 => 1080,
        VideoQuality.P720 => 720,
        VideoQuality.P480 => 480,
        _ => null
    };
}
