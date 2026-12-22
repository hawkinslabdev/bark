using Bark.Configuration;
using Microsoft.Extensions.Configuration;

namespace Bark.Tests;

public sealed class DocsEnvironmentTests
{
    [Fact]
    public void ShortNames_OverrideDocsSettings()
    {
        var variables = new Dictionary<string, string?>
        {
            ["DOCS_ROOT_PATH"] = "/content",
            ["DOCS_DEFAULT_PAGE"] = "guide/install",
            ["DOCS_BASE_PATH"] = "/repo",
            ["DOCS_ENABLE_HOT_RELOAD"] = "false",
            ["DOCS_PUBLIC_BASE_URL"] = "https://docs.example.com",
            ["DOCS_CONTENT_SECURITY_POLICY"] = "default-src 'self'",
            ["DOCS_ALLOWED_HOSTS"] = "docs.example.com",
        };
        var configuration = Build(variables, new() { ["Docs:BasePath"] = "/old" });

        Assert.Equal(new DocsOptions
        {
            RootPath = "/content",
            DefaultPage = "guide/install",
            BasePath = "/repo",
            EnableHotReload = false,
            PublicBaseUrl = "https://docs.example.com",
        }, configuration.GetSection("Docs").Get<DocsOptions>());
        Assert.Equal("default-src 'self'", configuration["Docs:ContentSecurityPolicy"]);
        Assert.Equal("docs.example.com", configuration["AllowedHosts"]);
    }

    [Fact]
    public void BlankShortName_KeepsTheExistingSetting()
    {
        var configuration = Build(new() { ["DOCS_ENABLE_HOT_RELOAD"] = "" }, new() { ["Docs:EnableHotReload"] = "false" });

        Assert.False(configuration.GetSection("Docs").Get<DocsOptions>()!.EnableHotReload);
    }

    private static IConfiguration Build(Dictionary<string, string?> variables, Dictionary<string, string?> settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .AddInMemoryCollection(DocsEnvironment.Read(variables.GetValueOrDefault))
            .Build();
}
