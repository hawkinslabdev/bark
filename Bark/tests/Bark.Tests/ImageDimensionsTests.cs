using Bark.Services;
using Bark.Services.Layout;

namespace Bark.Tests;

public sealed class ImageDimensionsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bark-img-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Write(string name, string content)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"800px\" height=\"400px\" viewBox=\"0 0 10 10\"/>", 800, 400)]
    [InlineData("<?xml version=\"1.0\" encoding=\"iso-8859-1\"?><!-- c --><svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 512 256\"/>", 512, 256)]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100%\" viewBox=\"0,0,24.5,12\"/>", 2450, 1200)]
    public void Read_Svg(string svg, int width, int height) =>
        Assert.Equal((width, height), ImageDimensions.Read(Write("logo.svg", svg)));

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"/>")]
    [InlineData("not xml")]
    public void Read_SvgWithoutSize_IsNull(string svg) =>
        Assert.Null(ImageDimensions.Read(Write("logo.svg", svg)));

    [Fact]
    public void Read_Png()
    {
        var path = Path.Combine(_root, "logo.png");
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 1, 0x2C, 0, 0, 0, 0x64];
        File.WriteAllBytes(path, header);
        Assert.Equal((300, 100), ImageDimensions.Read(path));
    }

    [Fact]
    public void ForSitePath_MapsAssetsToDocsAndRestToWebRoot()
    {
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 40 20\"/>";
        Write("web/brand.svg", svg);
        Write("docs/assets/logo.svg", svg.Replace("40", "60"));
        var web = Path.Combine(_root, "web");
        var docs = Path.Combine(_root, "docs");

        Assert.Equal((40, 20), ImageDimensions.ForSitePath("/brand.svg?v=1", "", web, docs));
        Assert.Equal((60, 20), ImageDimensions.ForSitePath("/docs-site/assets/logo.svg", "/docs-site", web, docs));
        Assert.Null(ImageDimensions.ForSitePath("https://example.com/brand.svg", "", web, docs));
        Assert.Null(ImageDimensions.ForSitePath("/../docs/assets/logo.svg", "", web, docs));
    }

    [Fact]
    public void Layout_ReservesBrandImageBox()
    {
        var html = LayoutProvider.GetLayout("T", "<p>x</p>", "", null, "", "", brandImage: "/brand.svg", brandImageSize: (512, 256));
        Assert.Contains("<img src=\"/brand.svg\" width=\"512\" height=\"256\" alt=\"\">", html, StringComparison.Ordinal);
    }
}
