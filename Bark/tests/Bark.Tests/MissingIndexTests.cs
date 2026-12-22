using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Bark.Tests;

public sealed class MissingIndexTests
{
    private sealed class Factory(string docs) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("urls", "http://127.0.0.1:0");
            builder.UseSetting("Docs:RootPath", docs);
            builder.UseSetting("Docs:EnableHotReload", "false");
        }
    }

    private static async Task<HttpResponseMessage> GetRootAsync(params (string Path, string Content)[] files)
    {
        var docs = Directory.CreateTempSubdirectory("bark-no-index-");
        try
        {
            foreach (var (path, content) in files)
            {
                var full = Path.Combine(docs.FullName, path);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                await File.WriteAllTextAsync(full, content);
            }

            await using var factory = new Factory(docs.FullName);
            var client = factory.CreateClient(new() { AllowAutoRedirect = false });
            return await client.GetAsync("/?q=1");
        }
        finally
        {
            docs.Delete(true);
        }
    }

    [Fact]
    public async Task Root_RedirectsToFirstNavigationPage()
    {
        using var response = await GetRootAsync(("guide/install.md", "# Install\n"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/guide/install/?q=1", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Root_PrefersSidebarOrder()
    {
        using var response = await GetRootAsync(
            ("guide/a.md", "# A\n"),
            ("guide/b.md", "# B\n"),
            ("config.json", """{"sidebar": {"": [{"title": "B", "path": "guide/b"}, {"title": "A", "path": "guide/a"}]}}"""));

        Assert.Equal("/guide/b/?q=1", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Root_WithoutAnyPages_ShowsSetupPage()
    {
        using var response = await GetRootAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("set up your homepage", await response.Content.ReadAsStringAsync());
    }
}
