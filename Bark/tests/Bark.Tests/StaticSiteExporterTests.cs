using Bark.Models;
using Bark.Services;

namespace Bark.Tests;

public sealed class StaticSiteExporterTests
{
    [Fact]
    public void ExportPaths_WritesRootPagesUnderEveryLocalePrefix()
    {
        var config = new Config { Lang = "en", Locales = new() { ["root"] = new(), ["nl"] = new(), ["de"] = new() } };
        var paths = StaticSiteExporter.ExportPaths(["index", "guide/what-is-bark", "nl"], config);

        Assert.Contains("nl/guide/what-is-bark", paths);
        Assert.Contains("de/guide/what-is-bark", paths);
        Assert.Contains("de", paths);
        // The translated nl index already exists; the fallback must not duplicate it.
        Assert.Single(paths, p => p == "nl");
        // A locale page is never re-prefixed with another locale.
        Assert.DoesNotContain("de/nl", paths);
    }

    [Fact]
    public void ExportPaths_IncludesVersionRootsWithoutIndex()
    {
        var config = new Config { Lang = "en", Versions = VersionConfigs.Folders("v1.0") };
        var paths = StaticSiteExporter.ExportPaths(["index", "v1.0/guide/install"], config);

        Assert.Contains("v1.0", paths);
    }

    [Fact]
    public void RedirectStub_HtmlEncodesTarget()
    {
        var html = StaticSiteExporter.RedirectStub("/v1.0/guide/\"a&b/");

        Assert.Contains("content=\"0; url=/v1.0/guide/&quot;a&amp;b/\"", html);
        Assert.DoesNotContain("\"a&b", html);
        Assert.Contains("location.replace(\"/v1.0/guide/\\u0022a\\u0026b/\")", html);
    }
}
