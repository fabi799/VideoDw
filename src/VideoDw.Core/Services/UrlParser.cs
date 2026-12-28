namespace VideoDw.Core.Services;

public static class UrlParser
{
    public static IReadOnlyList<string> ParseUrls(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return Array.Empty<string>();
        }

        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var lines = rawInput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            var cleaned = CleanLine(rawLine);
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                continue;
            }

            if (seen.Add(cleaned))
            {
                results.Add(cleaned);
            }
        }

        return results;
    }

    public static string CleanLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return string.Empty;
        }

        var trimmed = line.Trim();

        // Strip matching surrounding quotes repeatedly (e.g. "\"https://...\"" or "'https://...'")
        while (trimmed.Length >= 2 &&
               ((trimmed[0] == '"' && trimmed[^1] == '"') ||
                (trimmed[0] == '\'' && trimmed[^1] == '\'')))
        {
            trimmed = trimmed[1..^1].Trim();
        }

        // Also strip stray leading/trailing quotes if unbalanced
        trimmed = trimmed.Trim('"', '\'').Trim();
        return trimmed;
    }

    public static bool IsValidHttpUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) &&
               !string.IsNullOrWhiteSpace(uri.Host);
    }

    public static bool IsPurePlaylistUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        if (host != "youtube.com" &&
            host != "www.youtube.com" &&
            host != "m.youtube.com" &&
            host != "music.youtube.com")
        {
            return false;
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        if (!path.Equals("/playlist", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var query = uri.Query.TrimStart('?');
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        var hasList = false;
        var hasVideo = false;
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eqIdx = pair.IndexOf('=');
            var key = eqIdx >= 0 ? pair[..eqIdx] : pair;
            var val = eqIdx >= 0 ? pair[(eqIdx + 1)..] : string.Empty;

            if (key.Equals("list", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(val))
            {
                hasList = true;
            }
            else if (key.Equals("v", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(val))
            {
                hasVideo = true;
            }
        }

        return hasList && !hasVideo;
    }
}
