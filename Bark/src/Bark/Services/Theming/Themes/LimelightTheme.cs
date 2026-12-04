namespace Bark.Services.Theming.Themes;

/// <summary>Pale lime-tinted ground, electric lime accent with a cyan counterpart.</summary>
public sealed class LimelightTheme : IBarkTheme
{
    public string Name => "limelight";

    public string Label => "Limelight";

    private static readonly ThemePalette Palette = new()
    {
        Neutral = new(120, 0.022),
        Accent = new(128, 0.2),
        AccentAlt = new(215, 0.13),
        LightAccentTone = 0.55,
        DarkGround = 0.17,
        DarkAccentTone = 0.86
    };

    public IReadOnlyDictionary<string, string> LightTokens { get; } = Palette.Light();

    public IReadOnlyDictionary<string, string> DarkTokens { get; } = Palette.Dark();

    public string ComponentCss => """
                .bark-feature-icon {
                    color: var(--accent-alt);
                }
                #scroll-indicator {
                    background-color: var(--accent-alt);
                }
        """;
}
