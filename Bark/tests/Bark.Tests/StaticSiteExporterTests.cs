using Bark.Models;
using Bark.Services;
using Bark.Services.Theming;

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
    public void ExportPaths_IncludesRootWithoutIndex()
    {
        Assert.Contains("index", StaticSiteExporter.ExportPaths(["guide/install"], null));
        Assert.Single(StaticSiteExporter.ExportPaths(["index"], null));
    }

    [Fact]
    public void RedirectStub_HtmlEncodesTarget()
    {
        var html = StaticSiteExporter.RedirectStub("/v1.0/guide/\"a&b/", Theme());

        Assert.Contains("content=\"0; url=/v1.0/guide/&quot;a&amp;b/\"", html);
        Assert.DoesNotContain("\"a&b", html);
        Assert.Contains("location.replace(\"/v1.0/guide/\\u0022a\\u0026b/\")", html);
    }

    [Fact]
    public void RedirectStub_PaintsThemeCanvasAndStoredChoiceBeforeLeaving()
    {
        var theme = ThemeRegistry.Resolve("space");
        var html = StaticSiteExporter.RedirectStub("/guide/", Theme(theme, basePath: "/docs"));

        Assert.Contains(ThemeCssBuilder.BuildCanvasCss(theme, enableDarkMode: true), html, StringComparison.Ordinal);
        Assert.Contains("data-bark-base-path=\"/docs\"", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("data-bark-base-path", StringComparison.Ordinal) < html.IndexOf("location.replace", StringComparison.Ordinal));
    }

    [Fact]
    public void RedirectStub_KeepsForcedThemeMode()
    {
        var html = StaticSiteExporter.RedirectStub("/guide/", Theme(mode: ThemeMode.Dark));

        Assert.StartsWith("<!DOCTYPE html><html data-theme=\"dark\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RedirectStub_UsesTargetTitleAndFallsBackToTarget()
    {
        Assert.Contains("<title>A &amp; B | Bark</title>", StaticSiteExporter.RedirectStub("/guide/", Theme(), "A & B | Bark"), StringComparison.Ordinal);
        Assert.Contains("<title>https://example.com/</title>", StaticSiteExporter.RedirectStub("https://example.com/", Theme()), StringComparison.Ordinal);
    }

    private static StaticSiteExporter.RedirectTheme Theme(IBarkTheme? theme = null, ThemeMode mode = ThemeMode.Auto, string basePath = "") =>
        new(theme ?? ThemeRegistry.Default, mode, EnableDarkMode: true, basePath);
}
