using System.Text.Json;
using System.Text.Json.Serialization;

namespace VideoDw.Core.Models;

public sealed class AppSettings
{
    public const int MinConcurrency = 1;
    public const int MaxConcurrencyLimit = 4;
    public const int DefaultConcurrency = 2;

    public string OutputDirectory { get; set; } = GetDefaultOutputDirectory();
    public int MaxConcurrency { get; set; } = DefaultConcurrency;

    [JsonConverter(typeof(SafeEnumJsonConverter<VideoQuality>))]
    public VideoQuality VideoQuality { get; set; } = VideoQuality.Best;

    [JsonConverter(typeof(SafeEnumJsonConverter<AudioQuality>))]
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

internal sealed class SafeEnumJsonConverter<TEnum> : JsonConverter<TEnum>
    where TEnum : struct, Enum
{
    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var raw = reader.GetString();
            if (!string.IsNullOrWhiteSpace(raw) &&
                Enum.TryParse<TEnum>(raw, ignoreCase: true, out var parsed) &&
                Enum.IsDefined(parsed))
            {
                return parsed;
            }
            return default;
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var num))
        {
            var val = (TEnum)Enum.ToObject(typeof(TEnum), num);
            return Enum.IsDefined(val) ? val : default;
        }

        reader.Skip();
        return default;
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}
