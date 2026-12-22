using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Bark.Services;

public sealed class AssetVersioning
{
    public static AssetVersioning Current { get; set; } = new(null);

    private readonly string? _assetsDir;
    private readonly string[] _webRoots;
    private readonly ConcurrentDictionary<string, (long Ticks, long Length, string Version)> _cache = new();

    public AssetVersioning(string? assetsDir, params string[] webRoots)
    {
        _assetsDir = assetsDir is null ? null : Path.GetFullPath(assetsDir);
        _webRoots = [.. webRoots.Select(Path.GetFullPath)];
    }

    public string Apply(string url)
    {
        const string marker = "/assets/";
        var idx = url.IndexOf(marker, StringComparison.Ordinal);
        if (idx < 0 || url.Contains('?'))
            return url;

        var rel = Uri.UnescapeDataString(url[(idx + marker.Length)..]);
        var version = Version(_assetsDir, rel);
        return version is null ? url : $"{url}?v={version}";
    }

    /// <summary>Like <see cref="Apply"/>, and also versions files served from wwwroot.</summary>
    public string ApplySite(string url, string basePath)
    {
        var versioned = Apply(url);
        if (versioned != url || url.Contains('?') || !url.StartsWith(basePath + "/", StringComparison.Ordinal))
            return versioned;

        var rel = Uri.UnescapeDataString(url[(basePath.Length + 1)..]);
        var version = _webRoots.Select(root => Version(root, rel)).FirstOrDefault(v => v is not null);
        return version is null ? url : $"{url}?v={version}";
    }

    private string? Version(string? root, string rel)
    {
        if (root is null || rel.Length == 0)
            return null;

        var full = Path.GetFullPath(Path.Combine(root, rel));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(full))
            return null;

        var info = new FileInfo(full);
        if (_cache.TryGetValue(full, out var hit) && hit.Ticks == info.LastWriteTimeUtc.Ticks && hit.Length == info.Length)
            return hit.Version;

        var version = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{info.LastWriteTimeUtc.Ticks}-{info.Length}")))[..8];
        _cache[full] = (info.LastWriteTimeUtc.Ticks, info.Length, version);
        return version;
    }
}
