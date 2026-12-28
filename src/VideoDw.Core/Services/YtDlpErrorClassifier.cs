using System.ComponentModel;

namespace VideoDw.Core.Services;

public enum YtDlpErrorCategory
{
    PrivateOrDeleted,
    AgeOrLoginRequired,
    GeoBlocked,
    InvalidUrl,
    NetworkError,
    ExtractorOrFormatError,
    LiveStreamActive,
    AccessDeniedOrAntivirus,
    Unknown
}

public sealed record ClassifiedYtDlpError(
    YtDlpErrorCategory Category,
    string ShortMessage,
    string RecommendedAction)
{
    public string ToDisplayMessage() =>
        string.IsNullOrWhiteSpace(RecommendedAction)
            ? ShortMessage
            : $"{ShortMessage} {RecommendedAction}";
}

public static class YtDlpErrorClassifier
{
    public static ClassifiedYtDlpError ClassifyException(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        var current = ex;
        while (current is not null)
        {
            if (current is UnauthorizedAccessException || current is Win32Exception)
            {
                return BuildAccessDeniedOrAntivirus();
            }

            if (current is FileNotFoundException fnf &&
                ContainsAny(fnf.Message + " " + fnf.FileName, "yt-dlp.exe", "ffmpeg.exe", "ffprobe.exe", "deno.exe", @"VideoDw\bin"))
            {
                return BuildAccessDeniedOrAntivirus();
            }

            current = current.InnerException;
        }

        return Classify(ex.Message, exitCode: -1);
    }

    public static ClassifiedYtDlpError Classify(string? errorText, int exitCode = 1)
    {
        if (string.IsNullOrWhiteSpace(errorText))
        {
            return BuildUnknown(exitCode);
        }

        return Classify([errorText], exitCode);
    }

    public static ClassifiedYtDlpError Classify(IEnumerable<string> errorLines, int exitCode = 1)
    {
        var combined = string.Join("\n", errorLines.Where(l => !string.IsNullOrWhiteSpace(l)));
        if (string.IsNullOrWhiteSpace(combined))
        {
            return BuildUnknown(exitCode);
        }

        // 0. Live stream rejected by --match-filter "!is_live" or live event not finished
        if (ContainsAny(combined,
            "does not pass filter",
            "!is_live",
            "This live event will begin",
            "live stream recording is not available",
            "Premieres in"))
        {
            return new ClassifiedYtDlpError(
                YtDlpErrorCategory.LiveStreamActive,
                "Este vídeo es un directo en emisión.",
                "Espera a que termine para descargarlo.");
        }

        // 0b. Antivirus / Access denied on binaries or output path
        if (ContainsAny(combined,
            "Access is denied",
            "Acceso denegado",
            "WinError 5",
            "PermissionError",
            "virus or potentially unwanted",
            "The operation did not complete successfully because the file contains a virus"))
        {
            return BuildAccessDeniedOrAntivirus();
        }

        // 1. Age restriction / login / bot / members-only
        if (ContainsAny(combined,
            "Sign in to confirm your age",
            "age-restricted",
            "Sign in to confirm you're not a bot",
            "Sign in to confirm you\u2019re not a bot",
            "members-only",
            "Join this channel to get access",
            "Use --cookies-from-browser",
            "requires authentication",
            "Login required"))
        {
            return new ClassifiedYtDlpError(
                YtDlpErrorCategory.AgeOrLoginRequired,
                "El vídeo requiere iniciar sesión, verificación de edad o membresía.",
                "VideoDw no usa cuentas; prueba con otro enlace público.");
        }

        // 2. Geo-blocked
        if (ContainsAny(combined,
            "not made this video available in your country",
            "not available in your country",
            "blocked it in your country",
            "geo-restricted",
            "Geo-restricted"))
        {
            return new ClassifiedYtDlpError(
                YtDlpErrorCategory.GeoBlocked,
                "El vídeo está bloqueado en tu región.",
                "No está disponible desde tu ubicación actual.");
        }

        // 3. Private / removed / unavailable
        if (ContainsAny(combined,
            "Private video",
            "This video is private",
            "Video unavailable",
            "This video has been removed",
            "This video is no longer available",
            "account associated with this video has been terminated",
            "copyright claim"))
        {
            return new ClassifiedYtDlpError(
                YtDlpErrorCategory.PrivateOrDeleted,
                "El vídeo es privado, fue eliminado o no está disponible.",
                "Comprueba el enlace en el navegador.");
        }

        // 4. Invalid / unsupported URL
        if (ContainsAny(combined,
            "is not a valid URL",
            "Unsupported URL",
            "Incomplete YouTube ID",
            "Truncated",
            "looks truncated"))
        {
            return new ClassifiedYtDlpError(
                YtDlpErrorCategory.InvalidUrl,
                "El enlace no es válido o no corresponde a un vídeo compatible.",
                "Revisa y vuelve a pegar la URL completa.");
        }

        // 5. Network / DNS / timeout / 5xx
        if (ContainsAny(combined,
            "Unable to download webpage",
            "getaddrinfo failed",
            "Name or service not known",
            "Temporary failure in name resolution",
            "Connection timed out",
            "Read timed out",
            "Connection refused",
            "RemoteDisconnected",
            "Failed to resolve",
            "Network is unreachable",
            "HTTP Error 500",
            "HTTP Error 502",
            "HTTP Error 503",
            "HTTP Error 504"))
        {
            return new ClassifiedYtDlpError(
                YtDlpErrorCategory.NetworkError,
                "Error de conexión al contactar con YouTube.",
                "Comprueba tu conexión a internet e inténtalo de nuevo.");
        }

        // 6. Extractor / signature / format / HTTP 403
        if (ContainsAny(combined,
            "Unable to extract",
            "Signature extraction failed",
            "nsig extraction failed",
            "HTTP Error 403",
            "Requested format is not available",
            "No video formats found",
            "PO Token",
            "ExtractorError",
            "Failed to extract any player response"))
        {
            return new ClassifiedYtDlpError(
                YtDlpErrorCategory.ExtractorOrFormatError,
                "Error del extractor de YouTube o formato no disponible.",
                "Pulsa «Actualizar yt-dlp» en la barra superior y reintenta.");
        }

        return BuildUnknown(exitCode);
    }

    private static ClassifiedYtDlpError BuildAccessDeniedOrAntivirus() =>
        new(
            YtDlpErrorCategory.AccessDeniedOrAntivirus,
            "Acceso denegado o binario bloqueado/eliminado por el antivirus en %LOCALAPPDATA%\\VideoDw\\bin.",
            "Añade una exclusión en tu antivirus y reinicia VideoDw para restaurar los binarios.");

    private static ClassifiedYtDlpError BuildUnknown(int exitCode) =>
        new(
            YtDlpErrorCategory.Unknown,
            $"No se pudo completar la descarga (código {exitCode}).",
            "Pulsa «Ver registro» para revisar el detalle completo.");

    private static bool ContainsAny(string text, params string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            if (text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
