using System.Text.Json.Serialization;

namespace VideoDw.Core.Models;

public sealed class BinariesManifest
{
    [JsonPropertyName("generatedUtc")]
    public string GeneratedUtc { get; set; } = string.Empty;

    [JsonPropertyName("tools")]
    public List<EmbeddedBinaryEntry> Tools { get; set; } = [];
}

public sealed class EmbeddedBinaryEntry
{
    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("resourceName")]
    public string ResourceName { get; set; } = string.Empty;

    [JsonPropertyName("compression")]
    public string Compression { get; set; } = "gzip";

    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = string.Empty;

    [JsonPropertyName("uncompressedBytes")]
    public long UncompressedBytes { get; set; }

    [JsonPropertyName("compressedBytes")]
    public long CompressedBytes { get; set; }
}
