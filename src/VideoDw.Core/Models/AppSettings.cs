using System.Text.Json.Serialization;

namespace VideoDw.Core.Models;

public sealed class AppSettings
{
    public const int MinConcurrency = 1;
    public const int MaxConcurrencyLimit = 4;
    public const int DefaultConcurrency = 2;

    public string OutputDirectory { get; set; } = GetDefaultOutputDirectory();
    public int MaxConcurrency { get; set; } = DefaultConcurrency;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public VideoQuality VideoQuality { get; set; } = VideoQuality.Best;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public AudioQuality AudioQuality { get; set; } = AudioQuality.BestVbr;

    public static string GetDefaultOutputDirectory()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(userProfile, "Downloads", "YouTube");
    }

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(OutputDirectory))
        {
            OutputDirectory = GetDefaultOutputDirectory();
        }

        MaxConcurrency = Math.Clamp(MaxConcurrency, MinConcurrency, MaxConcurrencyLimit);

        if (!Enum.IsDefined(VideoQuality))
        {
            VideoQuality = VideoQuality.Best;
        }

        if (!Enum.IsDefined(AudioQuality))
        {
            AudioQuality = AudioQuality.BestVbr;
        }
    }
}
