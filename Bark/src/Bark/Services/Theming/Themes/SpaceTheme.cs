namespace Bark.Services.Theming.Themes;

/// <summary>Lavender-grey by day, near-black navy by night, periwinkle accent. Darkest built-in.</summary>
public sealed class SpaceTheme : IBarkTheme
{
    public string Name => "space";

    public string Label => "Space";

    private static readonly ThemePalette Palette = new()
    {
        Neutral = new(278, 0.026),
        DarkNeutral = new(275, 0.035),
        LightNeutral = new(282, 0.03),
        Accent = new(275, 0.15),
        LightGround = 0.976,
        DarkGround = 0.13,
        LightAccentTone = 0.45,
        DarkAccentTone = 0.74
    };

    public IReadOnlyDictionary<string, string> LightTokens { get; } = Palette.Light();

    public IReadOnlyDictionary<string, string> DarkTokens { get; } = Palette.Dark();

    public string ComponentCss => """
                .bark-feature-icon {
                    color: var(--accent);
                }
        """;
}
