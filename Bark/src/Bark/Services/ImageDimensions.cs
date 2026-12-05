using System.Buffers.Binary;
using System.Globalization;
using System.Xml;

namespace Bark.Services;

/// <summary>Intrinsic size of a local SVG or PNG, so an <c>img</c> can reserve its box before the file loads.</summary>
public static class ImageDimensions
{
    private sealed record Entry(string Path, long Ticks, long Length, (int Width, int Height)? Size);

    // One slot: only the brand image asks, and it rarely changes.
    private static Entry? _last;

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Maps a site path to <c>docs/assets</c> or <c>wwwroot</c>. Remote URLs and paths outside those roots give null.</summary>
    public static (int Width, int Height)? ForSitePath(string? url, string basePath, string webRootPath, string docsRootPath)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith('/') || url.StartsWith("//", StringComparison.Ordinal))
            return null;

        var path = url.Split('?', '#')[0];
        if (basePath.Length > 0 && path.StartsWith(basePath + "/", StringComparison.Ordinal))
            path = path[basePath.Length..];

        var root = Path.GetFullPath(path.StartsWith("/assets/", StringComparison.Ordinal) ? docsRootPath : webRootPath);
        var full = Path.GetFullPath(Path.Combine(root, Uri.UnescapeDataString(path.TrimStart('/'))));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return null;

        var info = new FileInfo(full);
        if (!info.Exists)
            return null;

        var last = _last;
        if (last is not null && last.Path == full && last.Ticks == info.LastWriteTimeUtc.Ticks && last.Length == info.Length)
            return last.Size;

        var size = Read(full);
        _last = new Entry(full, info.LastWriteTimeUtc.Ticks, info.Length, size);
        return size;
    }

    public static (int Width, int Height)? Read(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            Span<byte> head = stackalloc byte[24];
            if (stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && head[..8].SequenceEqual(PngSignature))
                return Whole(BinaryPrimitives.ReadInt32BigEndian(head[16..]), BinaryPrimitives.ReadInt32BigEndian(head[20..]));

            if (!file.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                return null;

            stream.Position = 0;
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            if (reader.MoveToContent() != XmlNodeType.Element || reader.LocalName != "svg")
                return null;

            if (Length(reader.GetAttribute("width")) is { } width && Length(reader.GetAttribute("height")) is { } height)
                return Scaled(width, height);

            var box = reader.GetAttribute("viewBox")?.Split([' ', ',', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
            return box is { Length: 4 } && Number(box[2]) is { } w && Number(box[3]) is { } h ? Scaled(w, h) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
        {
            return null;
        }
    }

    private static double? Length(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        return Number(trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase) ? trimmed[..^2] : trimmed);
    }

    private static double? Number(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n > 0 && double.IsFinite(n) ? n : null;

    private static (int, int)? Whole(int width, int height) => width > 0 && height > 0 ? (width, height) : null;

    // width/height attributes take integers; fractional sizes are scaled up so the ratio survives rounding.
    private static (int, int)? Scaled(double width, double height)
    {
        var factor = width == Math.Floor(width) && height == Math.Floor(height) ? 1 : 100;
        return Whole((int)Math.Min(Math.Round(width * factor), int.MaxValue), (int)Math.Min(Math.Round(height * factor), int.MaxValue));
    }
}
