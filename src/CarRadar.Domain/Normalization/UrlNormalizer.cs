using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace CarRadar.Normalization;

/// <summary>
/// Canonical form of an ad URL, so the same ad reached through different links (tracking parameters,
/// www/m. hosts, trailing slash) gets the same hash.
/// </summary>
public static class UrlNormalizer
{
    private static readonly string[] TrackingParameterPrefixes = { "utm_", "__" };

    private static readonly string[] TrackingParameters =
    {
        "fbclid", "gclid", "msclkid", "ref", "refid", "ref_src", "mibextid", "rdid", "share_url",
        "igshid", "si", "source", "from", "sfnsn", "s", "_rdc", "_rdr"
    };

    // Facebook carries the post identity in a few query parameters; everything else there is tracking.
    private static readonly string[] FacebookIdentityParameters = { "story_fbid", "id", "v", "fbid", "set", "multi_permalinks" };

    /// <summary>Returns the canonical absolute URL, or null when the text is not an absolute http(s) URL.</summary>
    public static string? Normalize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant();
        foreach (var prefix in new[] { "www.", "m.", "web.", "mobile." })
        {
            if (host.StartsWith(prefix, StringComparison.Ordinal) && host.Count(c => c == '.') > 1)
            {
                host = host[prefix.Length..];
                break;
            }
        }

        var isFacebook = host is "facebook.com" or "fb.com";
        var query = HttpUtility.ParseQueryString(uri.Query);
        var kept = query.AllKeys
            .Where(k => k != null)
            .Select(k => k!)
            .Where(k => isFacebook
                ? FacebookIdentityParameters.Contains(k, StringComparer.OrdinalIgnoreCase)
                : !TrackingParameters.Contains(k, StringComparer.OrdinalIgnoreCase) &&
                  !TrackingParameterPrefixes.Any(p => k.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(k => k, StringComparer.Ordinal)
            .Select(k => $"{Uri.EscapeDataString(k)}={Uri.EscapeDataString(query[k] ?? string.Empty)}")
            .ToList();

        var path = uri.AbsolutePath.TrimEnd('/');
        var sb = new StringBuilder("https://").Append(host);
        if (!uri.IsDefaultPort)
        {
            sb.Append(':').Append(uri.Port);
        }

        sb.Append(path);
        if (kept.Count > 0)
        {
            sb.Append('?').Append(string.Join('&', kept));
        }

        return sb.ToString();
    }

    /// <summary>Lower-case hex SHA-256 of the canonical URL (64 characters).</summary>
    public static string Hash(string normalizedUrl) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedUrl))).ToLowerInvariant();
}
