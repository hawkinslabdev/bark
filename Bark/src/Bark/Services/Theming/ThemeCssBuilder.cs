using System.Text;

namespace Bark.Services.Theming;

/// <summary>Renders a theme's token dictionaries into the <c>:root</c> and dark-mode CSS blocks.</summary>
public static class ThemeCssBuilder
{
    /// <summary>Dark tokens go in both the OS query and <c>[data-theme="dark"]</c>, so the in-page toggle wins over the OS.</summary>
    public static string BuildTokenCss(IBarkTheme theme, bool enableDarkMode)
    {
        var light = Merge(ThemeDefaults.Light, theme.LightTokens);
        var sb = new StringBuilder();

        sb.Append("        :root {\n            color-scheme: ")
          .Append(enableDarkMode ? "light dark" : "light").Append(";\n")
          .Append(RenderVars(light))
          .Append("        }\n");

        if (!enableDarkMode)
            return sb.ToString();

        var dark = "            color-scheme: dark;\n" + RenderVars(Merge(ThemeDefaults.Dark, theme.DarkTokens));

        sb.Append("        @media (prefers-color-scheme: dark) {\n")
          .Append("            :root:not([data-theme=\"light\"]) {\n").Append(dark).Append("            }\n")
          .Append("        }\n")
          .Append("        :root[data-theme=\"dark\"] {\n").Append(dark).Append("        }\n")
          .Append("        :root[data-theme=\"light\"] { color-scheme: light; }\n");

        return sb.ToString();
    }

    /// <summary>Inline <c>html</c> background per mode. Applies before the external stylesheet loads.</summary>
    public static string BuildCanvasCss(IBarkTheme theme, bool enableDarkMode)
    {
        var light = Merge(ThemeDefaults.Light, theme.LightTokens)["--bg-color"];
        var css = $":where(html){{background-color:{light}}}";
        if (!enableDarkMode)
            return css;
        var dark = Merge(Merge(ThemeDefaults.Light, theme.LightTokens), theme.DarkTokens)["--bg-color"];
        return css +
               $"@media (prefers-color-scheme: dark){{:where(html:not([data-theme=\"light\"])){{background-color:{dark}}}}}" +
               $":where(html[data-theme=\"dark\"]){{background-color:{dark}}}";
    }

    /// <summary>The four tokens <c>Get404Layout</c> inlines in its own miniature stylesheet.</summary>
    public static string BuildMinimalTokenCss(IBarkTheme theme)
    {
        string[] keys = ["--bg-color", "--text-color", "--text-muted", "--accent"];
        var light = Merge(ThemeDefaults.Light, theme.LightTokens);
        var dark = Merge(light, Merge(ThemeDefaults.Dark, theme.DarkTokens));
        return string.Join(";", keys.Select(k => $"{k}:{dark[k]}"));
    }

    /// <summary>Light values for the 404 page's own <c>:root</c> block.</summary>
    public static string BuildMinimalLightTokenCss(IBarkTheme theme)
    {
        string[] keys = ["--bg-color", "--text-color", "--text-muted", "--accent"];
        var light = Merge(ThemeDefaults.Light, theme.LightTokens);
        return string.Join("", keys.Select(k => $"            {k}: {light[k]};\n"));
    }

    private static Dictionary<string, string> Merge(
        IReadOnlyDictionary<string, string> baseTokens,
        IReadOnlyDictionary<string, string> overrides)
    {
        var merged = new Dictionary<string, string>(baseTokens, StringComparer.Ordinal);
        foreach (var (key, value) in overrides)
            merged[key] = value;
        return merged;
    }

    private static string RenderVars(Dictionary<string, string> tokens)
    {
        var sb = new StringBuilder();
        foreach (var (key, value) in tokens.OrderBy(t => t.Key, StringComparer.Ordinal))
            sb.Append("            ").Append(key).Append(": ").Append(value).Append(";\n");
        return sb.ToString();
    }
}
