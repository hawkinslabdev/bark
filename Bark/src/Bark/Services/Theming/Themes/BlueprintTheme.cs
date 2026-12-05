namespace Bark.Services.Theming.Themes;

/// <summary>Cyanotype: cobalt on cool paper by day, pale lines on blueprint navy at night.</summary>
public sealed class BlueprintTheme : IBarkTheme
{
    public string Name => "blueprint";

    public string Label => "Blueprint";

    private static readonly ThemePalette Palette = new()
    {
        Neutral = new(250, 0.022),
        DarkNeutral = new(258, 0.075),
        Accent = new(245, 0.17),
        LightNeutral = new(250, 0.035),
        LightGround = 0.972,
        DarkGround = 0.27,
        LightAccentTone = 0.48,
        DarkAccentTone = 0.86
    };

    public IReadOnlyDictionary<string, string> LightTokens { get; } = Palette.Light();

    public IReadOnlyDictionary<string, string> DarkTokens { get; } = Palette.Dark();

    public string ComponentCss => """
                .bark-feature-icon {
                    color: var(--accent);
                }
        """;
}
