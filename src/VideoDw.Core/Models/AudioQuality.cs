namespace VideoDw.Core.Models;

public enum AudioQuality
{
    BestVbr = 0,
    Kbps320 = 320,
    Kbps192 = 192,
    Kbps128 = 128
}

public static class AudioQualityExtensions
{
    public static string ToDisplayLabel(this AudioQuality quality) => quality switch
    {
        AudioQuality.BestVbr => "Máxima (VBR)",
        AudioQuality.Kbps320 => "320 kbps",
        AudioQuality.Kbps192 => "192 kbps",
        AudioQuality.Kbps128 => "128 kbps",
        _ => "Máxima (VBR)"
    };

    public static string ToShortBadge(this AudioQuality quality) => quality switch
    {
        AudioQuality.BestVbr => "Máxima",
        AudioQuality.Kbps320 => "320k",
        AudioQuality.Kbps192 => "192k",
        AudioQuality.Kbps128 => "128k",
        _ => "Máxima"
    };

    public static string ToYtDlpArgument(this AudioQuality quality) => quality switch
    {
        AudioQuality.BestVbr => "0",
        AudioQuality.Kbps320 => "320K",
        AudioQuality.Kbps192 => "192K",
        AudioQuality.Kbps128 => "128K",
        _ => "0"
    };
}
