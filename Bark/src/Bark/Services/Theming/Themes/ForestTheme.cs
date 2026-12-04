namespace Bark.Services.Theming.Themes;

/// <summary>Warm paper by day, dark bark by night, moss green accent.</summary>
public sealed class ForestTheme : IBarkTheme
{
    public string Name => "forest";

    public string Label => "Forest";

    private static readonly ThemePalette Palette = new()
    {
        Neutral = new(85, 0.024),
        Accent = new(140, 0.075),
        LightGround = 0.975,
        DarkGround = 0.2,
        LightAccentTone = 0.44,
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
