namespace Bark.Services.Theming.Themes;

/// <summary>Warm off-white by day, deep charcoal by night, amber accent.</summary>
/// <remarks>Amber is a highlighter on paper; the contrast solver walks it down to bronze in light mode.</remarks>
public sealed class SignalTheme : IBarkTheme
{
    public string Name => "signal";

    public string Label => "Signal";

    private static readonly ThemePalette Palette = new()
    {
        Neutral = new(85, 0.022),
        Accent = new(80, 0.16),
        DarkGround = 0.16,
        DarkAccentTone = 0.84
    };

    public IReadOnlyDictionary<string, string> LightTokens { get; } = Palette.Light();

    public IReadOnlyDictionary<string, string> DarkTokens { get; } = Palette.Dark();

    public string ComponentCss => """
                .bark-feature-icon {
                    color: var(--accent);
                }
        """;
}
