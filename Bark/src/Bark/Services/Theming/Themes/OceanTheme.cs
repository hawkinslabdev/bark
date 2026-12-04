namespace Bark.Services.Theming.Themes;

/// <summary>Sea-mist blue ground, deep petrol accent.</summary>
public sealed class OceanTheme : IBarkTheme
{
    public string Name => "ocean";

    public string Label => "Ocean";

    private static readonly ThemePalette Palette = new()
    {
        Neutral = new(222, 0.026),
        DarkNeutral = new(232, 0.05),
        Accent = new(212, 0.12),
        LightGround = 0.97,
        LightAccentTone = 0.42,
        DarkGround = 0.2,
        DarkAccentTone = 0.78
    };

    public IReadOnlyDictionary<string, string> LightTokens { get; } = Palette.Light();

    public IReadOnlyDictionary<string, string> DarkTokens { get; } = Palette.Dark();

    public string ComponentCss => """
                .bark-feature-icon {
                    color: var(--accent);
                }
        """;
}
