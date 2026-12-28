using System.Globalization;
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
    string DenoPath,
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
    private readonly Func<string, CancellationToken, Task<string?>> _localVersionProvider;

    public BinaryExtractor(
        Assembly resourceAssembly,
        string? binDirectory = null,
        string manifestResourceName = DefaultManifestResourceName,
        long minYtDlpValidBytes = 1_000_000,
        Func<string, CancellationToken, Task<string?>>? localVersionProvider = null)
        : this(
            name => resourceAssembly.GetManifestResourceStream(name),
            binDirectory,
            manifestResourceName,
            minYtDlpValidBytes,
            localVersionProvider)
    {
    }

    public BinaryExtractor(
        Func<string, Stream?> resourceProvider,
        string? binDirectory = null,
        string manifestResourceName = DefaultManifestResourceName,
        long minYtDlpValidBytes = 1_000_000,
        Func<string, CancellationToken, Task<string?>>? localVersionProvider = null)
    {
        _resourceProvider = resourceProvider ?? throw new ArgumentNullException(nameof(resourceProvider));
        _binDirectory = string.IsNullOrWhiteSpace(binDirectory) ? GetDefaultBinDirectory() : binDirectory;
        _manifestResourceName = manifestResourceName;
        _minYtDlpValidBytes = minYtDlpValidBytes;
        _localVersionProvider = localVersionProvider ?? DefaultLocalVersionProviderAsync;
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
                needsExtract = await ShouldExtractYtDlpAsync(targetPath, tool, state, statePath, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                needsExtract = !IsFileMatchingSha256(targetPath, tool.Sha256);
            }

            if (needsExtract)
            {
                progress?.Report($"Extrayendo {tool.FileName}...");
                var useGZip = !string.Equals(tool.Compression, "none", StringComparison.OrdinalIgnoreCase);
                await ExtractResourceAsync(tool.ResourceName, targetPath, tool.Sha256, useGZip, cancellationToken)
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
            DenoPath: Path.Combine(_binDirectory, "deno.exe"),
            AnyExtracted: anyExtracted);
    }

    /// <summary>
    /// Compares two yt-dlp version strings (e.g. "2026.12.12" vs "2026.12.12.1").
    /// Returns &gt; 0 if left &gt; right, &lt; 0 if left &lt; right, 0 if equal.
    /// </summary>
    public static int CompareYtDlpVersions(string? left, string? right)
    {
        if (!TryParseVersionParts(left, out var leftParts) ||
            !TryParseVersionParts(right, out var rightParts))
        {
            return 0;
        }

        var maxLen = Math.Max(leftParts.Length, rightParts.Length);
        for (var i = 0; i < maxLen; i++)
        {
            var l = i < leftParts.Length ? leftParts[i] : 0;
            var r = i < rightParts.Length ? rightParts[i] : 0;
            if (l != r)
            {
                return l.CompareTo(r);
            }
        }

        return 0;
    }

    public static bool TryParseVersionParts(string? version, out int[] parts)
    {
        parts = [];
        if (string.IsNullOrWhiteSpace(version))
        {
            return false;
        }

        var rawSegments = version.Trim().Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (rawSegments.Length == 0)
        {
            return false;
        }

        var parsed = new List<int>(rawSegments.Length);
        foreach (var seg in rawSegments)
        {
            // Keep leading digits if a pre-release suffix is attached (e.g. "12rc1")
            var digitsEnd = 0;
            while (digitsEnd < seg.Length && char.IsDigit(seg[digitsEnd]))
            {
                digitsEnd++;
            }

            if (digitsEnd == 0 ||
                !int.TryParse(seg[..digitsEnd], NumberStyles.None, CultureInfo.InvariantCulture, out var num))
            {
                return false;
            }

            parsed.Add(num);
        }

        parts = [.. parsed];
        return true;
    }

    private async Task<bool> ShouldExtractYtDlpAsync(
        string targetPath,
        EmbeddedBinaryEntry embedded,
        EmbeddedExtractionState state,
        string statePath,
        CancellationToken cancellationToken)
    {
        // Case 1: missing binary
        if (!File.Exists(targetPath))
        {
            return true;
        }

        // Case 2: empty, truncated, or invalid PE header
        var fileInfo = new FileInfo(targetPath);
        if (fileInfo.Length < _minYtDlpValidBytes || !HasPeHeader(targetPath))
        {
            return true;
        }

        // Already identical to current embedded binary
        if (IsFileMatchingSha256(targetPath, embedded.Sha256))
        {
            if (!string.Equals(state.EmbeddedYtDlpSha256, embedded.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                state.EmbeddedYtDlpSha256 = embedded.Sha256;
                state.EmbeddedYtDlpVersion = embedded.Version;
                SaveState(statePath, state);
            }
            return false;
        }

        // Same VideoDw embedded binary as last run: valid existing yt-dlp was updated via `yt-dlp -U` -> preserve
        if (!string.IsNullOrWhiteSpace(state.EmbeddedYtDlpSha256) &&
            state.EmbeddedYtDlpSha256.Equals(embedded.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Embedded binary changed (app upgrade) or state missing: compare real versions!
        var localVersion = await _localVersionProvider(targetPath, cancellationToken).ConfigureAwait(false);
        if (TryParseVersionParts(embedded.Version, out _) && TryParseVersionParts(localVersion, out _))
        {
            var cmp = CompareYtDlpVersions(embedded.Version, localVersion);
            if (cmp > 0)
            {
                // Case 4: embedded version is newer than local -> upgrade
                return true;
            }

            // Case 3: local version is newer or equal -> preserve and record current embedded hash
            state.EmbeddedYtDlpSha256 = embedded.Sha256;
            state.EmbeddedYtDlpVersion = embedded.Version;
            SaveState(statePath, state);
            return false;
        }

        // Fallback if local binary could not report a valid version (broken executable) or matched previous embedded hash
        if (string.IsNullOrWhiteSpace(localVersion) ||
            localVersion.Equals("desconocida", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(state.EmbeddedYtDlpSha256) &&
            IsFileMatchingSha256(targetPath, state.EmbeddedYtDlpSha256))
        {
            return true;
        }

        return true;
    }

    private static async Task<string?> DefaultLocalVersionProviderAsync(string ytDlpPath, CancellationToken ct)
    {
        try
        {
            return await YtDlpUpdater.GetVersionAsync(ytDlpPath, ct).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private async Task ExtractResourceAsync(
        string resourceName,
        string destinationPath,
        string expectedSha256,
        bool isGZipCompressed,
        CancellationToken cancellationToken)
    {
        using var resourceStream = _resourceProvider(resourceName)
            ?? throw new InvalidOperationException($"No se encontró el recurso embebido '{resourceName}'.");

        var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var outFile = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                if (isGZipCompressed)
                {
                    using var gzip = new GZipStream(resourceStream, CompressionMode.Decompress);
                    await gzip.CopyToAsync(outFile, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await resourceStream.CopyToAsync(outFile, cancellationToken).ConfigureAwait(false);
                }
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
