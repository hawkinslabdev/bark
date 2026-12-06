using System.Text;
using Bark.Models;
using Bark.Services.Layout;

namespace Bark.Services.Rendering;

public static class LocaleSwitcherRenderer
{
    private const string TranslateIcon =
        "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" " +
        "stroke-linejoin=\"round\" aria-hidden=\"true\"><path d=\"m5 8 6 6\"/><path d=\"m4 14 6-6 2-3\"/><path d=\"M2 5h12\"/>" +
        "<path d=\"M7 2h1\"/><path d=\"m22 22-5-10-5 10\"/><path d=\"M14 18h6\"/></svg>";

    public static string Build(
        Config? config,
        string currentCode,
        string currentPath,
        string basePath,
        Localization localization)
    {
        var options = Options(config, currentCode, currentPath, basePath);
        if (options.Count < 2)
            return string.Empty;

        var currentLabel = (options.Find(option => option.IsCurrent) ?? options[0]).Label;
        var toggleLabel = LayoutProvider.HtmlEncode($"{localization.LocaleSwitcher} ({currentLabel})");
        var html = new StringBuilder();
        html.Append("<div class=\"locale-switcher\">")
            .Append("<button type=\"button\" class=\"locale-toggle icon-btn\" id=\"locale-toggle\" aria-haspopup=\"menu\" aria-controls=\"locale-dropdown\" aria-expanded=\"false\" aria-label=\"")
            .Append(toggleLabel).Append("\" title=\"").Append(toggleLabel)
            .Append("\">")
            .Append(TranslateIcon)
            .Append("</button>")
            .Append("<div class=\"locale-dropdown\" id=\"locale-dropdown\" hidden role=\"menu\" aria-labelledby=\"locale-toggle\">");

        foreach (var option in options)
        {
            html.Append("<a class=\"locale-option")
                .Append(option.IsCurrent ? " locale-option--current\"" : "\"")
                .Append(" role=\"menuitem\"");
            AppendLinkAttributes(html, option);
        }

        return html.Append("</div></div>").ToString();
    }

    public static string BuildDrawer(
        Config? config,
        string currentCode,
        string currentPath,
        string basePath,
        Localization localization)
    {
        var options = Options(config, currentCode, currentPath, basePath);
        if (options.Count < 2)
            return string.Empty;

        var html = new StringBuilder();
        html.Append("<nav class=\"sidebar-locales\" aria-label=\"")
            .Append(LayoutProvider.HtmlEncode(localization.LocaleSwitcher)).Append("\">");

        foreach (var option in options)
        {
            html.Append("<a class=\"sidebar-locale-link\"");
            AppendLinkAttributes(html, option);
        }

        return html.Append("</nav>").ToString();
    }

    private static void AppendLinkAttributes(StringBuilder html, LocaleOption option)
    {
        html.Append(" hreflang=\"").Append(LayoutProvider.HtmlEncode(option.Lang))
            .Append("\" href=\"").Append(LayoutProvider.HtmlEncode(option.Href)).Append('"');

        if (option.IsCurrent)
            html.Append(" aria-current=\"true\"");

        html.Append('>').Append(LayoutProvider.HtmlEncode(option.Label)).Append("</a>");
    }

    private static List<LocaleOption> Options(Config? config, string currentCode, string currentPath, string basePath)
    {
        var rootCode = LocaleRouting.RootCode(config);
        var codes = new List<string> { rootCode };
        codes.AddRange(LocaleRouting.LocaleCodes(config).Where(code => code != rootCode));
        if (codes.Count < 2)
            return [];

        var currentPrefix = currentCode == rootCode ? string.Empty : currentCode;
        var currentLocale = LocaleRouting.LocalePartOf(config, currentPrefix) is { Length: > 0 } locale ? locale : rootCode;
        var version = LocaleRouting.VersionPartOf(config, currentPrefix);
        var rootPath = LocaleRouting.Delocalize(currentPrefix, currentPath);

        return codes.Select(code =>
        {
            var prefix = LocaleRouting.TreeOf(code == rootCode ? string.Empty : code, version);
            var target = LocaleRouting.Localize(prefix, rootPath);
            if (target.Equals("index", StringComparison.OrdinalIgnoreCase))
                target = string.Empty;
            return new LocaleOption(
                LocaleRouting.LabelOf(config, code),
                LocaleRouting.LangOf(config, code),
                UrlPaths.Href(basePath, target),
                code == currentLocale);
        }).ToList();
    }

    private sealed record LocaleOption(string Label, string Lang, string Href, bool IsCurrent);
}
