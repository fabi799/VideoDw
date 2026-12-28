using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VideoDw.Core.Models;

namespace VideoDw.Core.Services;

public sealed record ExtractedBinariesInfo(
    string BinDirectory,
    string YtDlpPath,
    string FfmpegPath,
    string FfprobePath,
    bool AnyExtracted);

public sealed class BinaryExtractor
{
    public const string DefaultManifestResourceName = "VideoDw.EmbeddedBinaries.binaries-manifest.json";
    private const string StateFileName = ".embedded_state.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _binDirectory;
    private readonly Func<string, Stream?> _resourceProvider;
    private readonly string _manifestResourceName;
    private readonly long _minYtDlpValidBytes;

    public BinaryExtractor(
        Assembly resourceAssembly,
        string? binDirectory = null,
        string manifestResourceName = DefaultManifestResourceName,
        long minYtDlpValidBytes = 1_000_000)
        : this(
            name => resourceAssembly.GetManifestResourceStream(name),
            binDirectory,
            manifestResourceName,
            minYtDlpValidBytes)
    {
    }

    public BinaryExtractor(
        Func<string, Stream?> resourceProvider,
        string? binDirectory = null,
        string manifestResourceName = DefaultManifestResourceName,
        long minYtDlpValidBytes = 1_000_000)
    {
        _resourceProvider = resourceProvider ?? throw new ArgumentNullException(nameof(resourceProvider));
        _binDirectory = string.IsNullOrWhiteSpace(binDirectory) ? GetDefaultBinDirectory() : binDirectory;
        _manifestResourceName = manifestResourceName;
        _minYtDlpValidBytes = minYtDlpValidBytes;
    }

    public static string GetDefaultBinDirectory()
    {
        var localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
        return Path.Combine(localAppData, "VideoDw", "bin");
    }

    public async Task<ExtractedBinariesInfo> EnsureExtractedAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_binDirectory);

        using var manifestStream = _resourceProvider(_manifestResourceName)
            ?? throw new InvalidOperationException($"No se encontró el manifiesto de binarios embebidos '{_manifestResourceName}'.");

        var manifest = await JsonSerializer.DeserializeAsync<BinariesManifest>(
                manifestStream, JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("El manifiesto de binarios embebidos está vacío o corrupto.");

        var statePath = Path.Combine(_binDirectory, StateFileName);
        var state = LoadState(statePath);
        var anyExtracted = false;

        foreach (var tool in manifest.Tools)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var targetPath = Path.Combine(_binDirectory, tool.FileName);
            var isYtDlp = tool.FileName.Equals("yt-dlp.exe", StringComparison.OrdinalIgnoreCase);

            bool needsExtract;
            if (isYtDlp)
            {
                needsExtract = ShouldExtractYtDlp(targetPath, tool, state);
            }
            else
            {
                needsExtract = !IsFileMatchingSha256(targetPath, tool.Sha256);
            }

            if (needsExtract)
            {
                progress?.Report($"Extrayendo {tool.FileName}...");
                await ExtractGZipResourceAsync(tool.ResourceName, targetPath, tool.Sha256, cancellationToken)
                    .ConfigureAwait(false);
                anyExtracted = true;

                if (isYtDlp)
                {
                    state.EmbeddedYtDlpSha256 = tool.Sha256;
                    state.EmbeddedYtDlpVersion = tool.Version;
                    SaveState(statePath, state);
                }
            }
        }

        return new ExtractedBinariesInfo(
            BinDirectory: _binDirectory,
            YtDlpPath: Path.Combine(_binDirectory, "yt-dlp.exe"),
            FfmpegPath: Path.Combine(_binDirectory, "ffmpeg.exe"),
            FfprobePath: Path.Combine(_binDirectory, "ffprobe.exe"),
            AnyExtracted: anyExtracted);
    }

    private bool ShouldExtractYtDlp(string targetPath, EmbeddedBinaryEntry embedded, EmbeddedExtractionState state)
    {
        if (!File.Exists(targetPath))
        {
            return true;
        }

        var fileInfo = new FileInfo(targetPath);
        if (fileInfo.Length < _minYtDlpValidBytes || !HasPeHeader(targetPath))
        {
            return true;
        }

        // If this VideoDw build has the same embedded yt-dlp as last time, keep existing file
        // so updates performed via `yt-dlp.exe -U` are preserved across app restarts.
        if (!string.IsNullOrWhiteSpace(state.EmbeddedYtDlpSha256) &&
            state.EmbeddedYtDlpSha256.Equals(embedded.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // App was upgraded (or state file missing): if existing yt-dlp matches the old embedded hash,
        // it was never user-updated, so safely upgrade it to the new embedded binary.
        if (!string.IsNullOrWhiteSpace(state.EmbeddedYtDlpSha256) &&
            IsFileMatchingSha256(targetPath, state.EmbeddedYtDlpSha256))
        {
            return true;
        }

        // If state file was missing, check if existing file already matches current embedded hash.
        if (IsFileMatchingSha256(targetPath, embedded.Sha256))
        {
            state.EmbeddedYtDlpSha256 = embedded.Sha256;
            state.EmbeddedYtDlpVersion = embedded.Version;
            SaveState(Path.Combine(_binDirectory, StateFileName), state);
            return false;
        }

        // Existing valid PE yt-dlp differs from both old and new embedded hash (likely user-updated via -U).
        // Preserve it and record current embedded hash so we don't keep re-checking.
        if (!string.IsNullOrWhiteSpace(state.EmbeddedYtDlpSha256))
        {
            state.EmbeddedYtDlpSha256 = embedded.Sha256;
            state.EmbeddedYtDlpVersion = embedded.Version;
            SaveState(Path.Combine(_binDirectory, StateFileName), state);
            return false;
        }

        return true;
    }

    private async Task ExtractGZipResourceAsync(
        string resourceName,
        string destinationPath,
        string expectedSha256,
        CancellationToken cancellationToken)
    {
        using var compressedStream = _resourceProvider(resourceName)
            ?? throw new InvalidOperationException($"No se encontró el recurso embebido '{resourceName}'.");

        var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var gzip = new GZipStream(compressedStream, CompressionMode.Decompress))
            using (var outFile = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await gzip.CopyToAsync(outFile, cancellationToken).ConfigureAwait(false);
            }

            if (!string.IsNullOrWhiteSpace(expectedSha256) && !IsFileMatchingSha256(tempPath, expectedSha256))
            {
                throw new InvalidOperationException(
                    $"Fallo de integridad SHA-256 al extraer '{Path.GetFileName(destinationPath)}'.");
            }

            File.Move(tempPath, destinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore cleanup failure */ }
            }
        }
    }

    private static bool HasPeHeader(string filePath)
    {
        try
        {
            Span<byte> header = stackalloc byte[2];
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return fs.Read(header) == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
        }
        catch
        {
            return false;
        }
    }

    private static bool IsFileMatchingSha256(string filePath, string expectedSha256)
    {
        if (!File.Exists(filePath) || string.IsNullOrWhiteSpace(expectedSha256))
        {
            return false;
        }

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var hash = SHA256.HashData(fs);
            var hex = Convert.ToHexStringLower(hash);
            return hex.Equals(expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static EmbeddedExtractionState LoadState(string statePath)
    {
        try
        {
            if (File.Exists(statePath))
            {
                var json = File.ReadAllText(statePath, Encoding.UTF8);
                return JsonSerializer.Deserialize<EmbeddedExtractionState>(json, JsonOptions)
                    ?? new EmbeddedExtractionState();
            }
        }
        catch
        {
            // Ignore corrupt state
        }

        return new EmbeddedExtractionState();
    }

    private static void SaveState(string statePath, EmbeddedExtractionState state)
    {
        try
        {
            var json = JsonSerializer.Serialize(state, JsonOptions);
            File.WriteAllText(statePath, json, new UTF8Encoding(false));
        }
        catch
        {
            // Non-fatal
        }
    }

    private sealed class EmbeddedExtractionState
    {
        [JsonPropertyName("embeddedYtDlpSha256")]
        public string? EmbeddedYtDlpSha256 { get; set; }

        [JsonPropertyName("embeddedYtDlpVersion")]
        public string? EmbeddedYtDlpVersion { get; set; }
    }
}
