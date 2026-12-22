namespace Bark.Configuration;

/// <summary>Maps the short <c>DOCS_*</c> variables onto their configuration keys.</summary>
public static class DocsEnvironment
{
    private static readonly (string Variable, string Key)[] Names =
    [
        ("DOCS_ROOT_PATH", "Docs:RootPath"),
        ("DOCS_DEFAULT_PAGE", "Docs:DefaultPage"),
        ("DOCS_BASE_PATH", "Docs:BasePath"),
        ("DOCS_ENABLE_HOT_RELOAD", "Docs:EnableHotReload"),
        ("DOCS_PUBLIC_BASE_URL", "Docs:PublicBaseUrl"),
        ("DOCS_CONTENT_SECURITY_POLICY", "Docs:ContentSecurityPolicy"),
        ("DOCS_ALLOWED_HOSTS", "AllowedHosts"),
    ];

    /// <summary>Settings for every variable that has a value. Blank means unset, as in <c>${VAR:-}</c> in a compose file.</summary>
    public static Dictionary<string, string?> Read(Func<string, string?> getVariable) =>
        Names.Select(n => (n.Key, Value: getVariable(n.Variable)))
            .Where(n => !string.IsNullOrWhiteSpace(n.Value))
            .ToDictionary(n => n.Key, n => n.Value);
}
