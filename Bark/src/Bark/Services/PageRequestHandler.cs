using System.Net;
using System.Security.Cryptography;
using System.Text;
using Bark.Configuration;
using Bark.Models;
using Bark.Services.Extensions;
using Bark.Services.Layout;
using Bark.Services.Rendering;
using Bark.Services.Theming;
using Microsoft.Net.Http.Headers;

namespace Bark.Services;

/// <summary>Startup-computed settings the catch-all page route needs on every request</summary>
public sealed record PageRequestSettings(
    string BasePath,
    string? CustomCsp,
    string ThemeDir,
    string WebRootPath,
    string DocsRootAbsolute,
    string? PublicBaseUrl,
    string? CliTheme = null)
{
    /// <summary>Blank means absent. An empty setting must not count as "configured" and mask a later source.</summary>
    public static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().TrimEnd('/');

    /// <summary>Precedence: <c>--base-url</c>, then <c>Docs:PublicBaseUrl</c>, then the bare <c>PublicBaseUrl</c> alias.</summary>
    public static string? ResolvePublicBaseUrl(string? cliBaseUrl, string? docsOption, string? alias) =>
        Normalize(cliBaseUrl) ?? Normalize(docsOption) ?? Normalize(alias);

    /// <summary>Absolute origin for canonical URLs, feeds and sitemaps; <c>PublicBaseUrl</c> wins because the Host header is caller-supplied and unfiltered unless <c>AllowedHosts</c> is set.</summary>
    public string Origin(HttpContext context) =>
        Normalize(PublicBaseUrl) ?? $"{context.Request.Scheme}://{context.Request.Host}";
}

/// <summary>Handles the catch-all documentation page route; lookup, ETag/304, CSP nonce, layout assembly</summary>
public sealed class PageRequestHandler
{
    private readonly DocumentationService _docs;
    private readonly MarkdownService _markdown;
    private readonly DocsOptions _docsOptions;
    private readonly ThemeOptions _themeOptions;
    private readonly PageRequestSettings _settings;
    private readonly ILogger<PageRequestHandler> _logger;
    private readonly RepoStatsProvider _repoStats;
    private readonly string _iconsDir;
    private readonly string? _fallbackIconsDir;

    public PageRequestHandler(
        DocumentationService docs,
        MarkdownService markdown,
        DocsOptions docsOptions,
        ThemeOptions themeOptions,
        PageRequestSettings settings,
        ILogger<PageRequestHandler> logger,
        RepoStatsProvider repoStats)
    {
        _docs = docs;
        _markdown = markdown;
        _docsOptions = docsOptions;
        _themeOptions = themeOptions;
        _settings = settings;
        _logger = logger;
        _repoStats = repoStats;
        _iconsDir = Path.Combine(settings.WebRootPath, "icons");
        var defaultIconsDir = Path.Combine(AppContext.BaseDirectory, "wwwroot-default", "icons");
        _fallbackIconsDir = Directory.Exists(defaultIconsDir) ? defaultIconsDir : null;
    }

    private static string? ResolveSocialImage(string? image, string origin, string basePath)
    {
        if (string.IsNullOrWhiteSpace(image))
            return null;
        if (image.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || image.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return image;
        var path = image.StartsWith('/') ? image : "/" + image;
        return $"{origin}{basePath}{path}";
    }

    internal static string ComputeETag(string origin, long buildVersion, string html)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{CspNonce.ProcessSalt}:{buildVersion}:{origin}:"));
        hash.AppendData(Encoding.UTF8.GetBytes(html));
        return Convert.ToBase64String(hash.GetHashAndReset()).TrimEnd('=');
    }

    /// <summary>Absolute front-matter redirects need the target host declared in <c>config.json</c>'s <c>redirectHosts</c>; anything else is an open redirect on the docs domain.</summary>
    internal static bool IsAllowedRedirectHost(string target, string requestHost, IReadOnlyList<string>? allowedHosts)
    {
        if (!Uri.TryCreate(target, UriKind.Absolute, out var uri))
            return false;

        if (uri.Host.Equals(requestHost, StringComparison.OrdinalIgnoreCase))
            return true;

        return allowedHosts is { Count: > 0 }
            && allowedHosts.Any(h => uri.Host.Equals(h.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    internal static string ExpandFooterVariables(string footer, string brand, string? title) =>
        footer
            .Replace("{year}", DateTime.UtcNow.Year.ToString())
            .Replace("{brand}", brand)
            .Replace("{title}", title ?? string.Empty);

    public async Task HandleAsync(string? path, HttpContext context)
    {
        var basePath = _settings.BasePath;

        var isRootRequest = path == null || path == "" || path == "/";
        if (isRootRequest)
            path = _docsOptions.DefaultPage ?? "index";

        path = (path ?? "").Trim('/');

        var config = _docs.SiteConfig;

        // Per request, not at startup: config.json hot-reloads, appsettings does not.
        var (themeName, themeMode) = ThemeSelection.Split(_settings.CliTheme ?? _themeOptions.Name ?? config?.Theme);
        var theme = ThemeRegistry.Resolve(themeName);

        var route = LocaleRouting.Resolve(config, path);
        var l = _docs.Locales.For(route.Code);
        var htmlLang = LocaleRouting.LangOf(config, route.Code);
        path = route.ContentPath;

        var page = await _docs.GetPageAsync(route.ContentPath, context.RequestAborted);
        var servedFallback = false;
        if (page == null && route.FallbackPath is { Length: > 0 } fallbackPath)
        {
            page = await _docs.GetPageAsync(fallbackPath, context.RequestAborted);
            servedFallback = page != null;
        }

        // No index.md means no landing page, so the first page takes its place.
        if (page == null && (isRootRequest || route.Prefix.Length > 0 && path.Equals(route.Prefix, StringComparison.OrdinalIgnoreCase))
            && await FirstPageInTreeAsync(route, config, context.RequestAborted) is { } firstPage)
        {
            context.Response.Redirect(UrlPaths.Href(basePath, firstPage) + context.Request.QueryString);
            return;
        }

        if (page == null && isRootRequest)
            page = await BuildSafeRootPage(_docs, basePath, l, context.RequestAborted);

        if (page == null && VersionSwitcherRenderer.LatestAlias(VersionSwitcherRenderer.Active(config), basePath, path) is { } latestTarget)
        {
            context.Response.Redirect(latestTarget + context.Request.QueryString);
            return;
        }

        if (page == null)
        {
            var notFoundNonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            var notFoundCss = ThemeProvider.BuildThemeCss(_themeOptions, notFoundNonce) + ThemeProvider.BuildCustomCssLink(_themeOptions, _settings.ThemeDir, basePath);
            context.Response.Headers.ContentSecurityPolicy = SecurityHeaders.BuildNonceCsp(
                _settings.CustomCsp ?? SecurityHeaders.DefaultCsp, notFoundNonce);
            context.Response.StatusCode = 404;
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync(LayoutProvider.Get404Layout(LayoutProvider.HtmlEncode, basePath, htmlLang, theme,
                themeMode, l, route.Prefix, notFoundCss, ThemeProvider.UseDarkMode(_themeOptions), notFoundNonce));
            return;
        }

        if (page.Redirect is { Length: > 0 } redirectTarget)
        {
            var isAbsolute = redirectTarget.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || redirectTarget.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

            // Browsers read '\' as '/' and drop tabs/newlines, so "/\evil.example" would leave the origin as a "relative" target.
            var unsafeRelative = !isAbsolute && (redirectTarget.StartsWith("//", StringComparison.Ordinal)
                || redirectTarget.Any(ch => ch == '\\' || char.IsControl(ch) || char.IsWhiteSpace(ch)));

            if (unsafeRelative || (isAbsolute && !IsAllowedRedirectHost(redirectTarget, context.Request.Host.Host, config?.RedirectHosts)))
            {
                _logger.LogWarning(
                    "Page {Page} redirects to {Target}, which is neither a plain site path nor a host listed in config.json redirectHosts; redirect ignored",
                    page.Path, redirectTarget);
            }
            else
            {
                string resolvedRedirect;
                if (isAbsolute)
                {
                    resolvedRedirect = redirectTarget;
                }
                else
                {
                    var trimmed = LocaleRouting.Localize(route.Prefix, redirectTarget);
                    resolvedRedirect = trimmed.Length == 0
                        ? (basePath.Length == 0 ? "/" : $"{basePath}/")
                        : (basePath.Length == 0 ? $"/{trimmed}/" : $"{basePath}/{trimmed}/");
                }

                context.Response.Redirect(resolvedRedirect, permanent: false);
                return;
            }
        }

        var origin = _settings.Origin(context);
        var extensions = _docs.Extensions;

        // The real nonce derives from the ETag, which needs the finished HTML first.
        var nonce = CspNonce.Placeholder;
        var hasMermaid = page.HtmlContent.Contains("class=\"mermaid\"", StringComparison.Ordinal);

        var nav = await _docs.GetNavigationAsync(route.Code, context.RequestAborted);
        var navHtml = page.ShowSidebar
            ? NavigationHtmlRenderer.BuildNavigationHtml(nav, path, config, basePath, route.Prefix, l, _docs.ApiMethodOf)
            : "";
        var topNavHtml = NavigationHtmlRenderer.BuildTopNavHtml(config?.TopNav, path, basePath, l, route.Prefix);
        var mobileTopNavHtml = NavigationHtmlRenderer.BuildMobileTopNavHtml(config?.TopNav, path, basePath, l, route.Prefix);

        var tocHtml = page.ShowToc ? TocHtmlRenderer.BuildTocHtml(page.Headings) : null;

        var crumbs = await _docs.GetBreadcrumbsAsync(path, l, context.RequestAborted);
        var breadcrumbHtml = BreadcrumbHtmlRenderer.BuildBreadcrumbHtml(crumbs, page.Title, basePath);

        var isHomePage = page.Layout is "home" or "help";
        var paginationHtml = string.Empty;
        if (!isHomePage && page.ShowPagination)
        {
            var indexPath = LocaleRouting.Localize(route.Prefix, "index");
            var orderedPaths = NavigationHtmlRenderer.GetOrderedPaths(nav, config, path, route.Prefix)
                .Where(p => p != null && p != "index" && p != indexPath)
                .ToList();
            var currentIndex = orderedPaths.IndexOf(path);
            string? prevPath = currentIndex > 0 ? orderedPaths[currentIndex - 1] : null;
            string? nextPath = currentIndex < orderedPaths.Count - 1 ? orderedPaths[currentIndex + 1] : null;
            string? prevTitle = prevPath != null ? (await ResolveInLocaleAsync(prevPath, route.Prefix, context.RequestAborted))?.Title : null;
            string? nextTitle = nextPath != null ? (await ResolveInLocaleAsync(nextPath, route.Prefix, context.RequestAborted))?.Title : null;

            paginationHtml = PaginationHtmlRenderer.BuildPaginationHtml(prevTitle, prevPath, nextTitle, nextPath, basePath, l);
        }

        var themeCss = ThemeProvider.BuildThemeCss(_themeOptions, nonce);
        var customCssLink = ThemeProvider.BuildCustomCssLink(_themeOptions, _settings.ThemeDir, basePath);
        var customJsScript = ThemeProvider.BuildCustomJsScript(_themeOptions, _settings.ThemeDir, basePath);
        var brandText = l.Label(config?.Brand ?? config?.Title ?? ThemeProvider.GetBrandText(_themeOptions));
        var brandImage = config?.BrandImage;
        var combinedThemeCss = themeCss + customCssLink + customJsScript;

        var socialLinksHtml = await SocialLinksHtmlRenderer.BuildSocialLinksHtmlAsync(config?.SocialLinks, _iconsDir, _fallbackIconsDir, l);
        var repoStats = config?.Repo is { Length: > 0 } repoUrl ? await _repoStats.GetStatsAsync(repoUrl, context.RequestAborted) : null;
        var repoWidgetHtml = await RepoWidgetHtmlRenderer.BuildAsync(config?.Repo, repoStats, _iconsDir, _fallbackIconsDir, l);
        var footerNoteHtml = config?.Footer is { } footer
            ? $"<div class=\"content-footer\">{_markdown.ToHtml(ExpandFooterVariables(l.Label(footer), brandText, config?.Title))}</div>"
            : string.Empty;
        var bottomNavHtml = config?.BottomNav is { } bottomNav
            ? NavigationHtmlRenderer.BuildBottomNavHtml(bottomNav, basePath, l, route.Prefix)
            : string.Empty;
        var footerEndHtml = bottomNavHtml.Length == 0
            ? string.Empty
            : $"<div class=\"footer-end\">{bottomNavHtml}</div>";
        var footerHtml = footerNoteHtml.Length + footerEndHtml.Length == 0
            ? string.Empty
            : $"<div class=\"footer-bar{(footerEndHtml.Length == 0 ? "" : " footer-bar--split")}\">{footerNoteHtml}{footerEndHtml}</div>";

        var lastUpdatedHtml = !isHomePage && config?.LastUpdated == true && page.ShowLastUpdated && page.LastModified is { } lastModified
            ? $"<div class=\"last-updated\">{LayoutProvider.HtmlEncode(l.LastUpdated)} {lastModified:yyyy-MM-dd}</div>"
            : string.Empty;

        const string editLinkIcon = "<svg class=\"edit-link-icon\" viewBox=\"0 0 24 24\" width=\"16\" height=\"16\" fill=\"currentColor\" aria-hidden=\"true\">" +
            "<path d=\"M3 17.25V21h3.75L17.81 9.94l-3.75-3.75L3 17.25zM20.71 7.04c.39-.39.39-1.02 0-1.41l-2.34-2.34c-.39-.39-1.02-.39-1.41 0l-1.83 1.83 3.75 3.75 1.83-1.83z\"/></svg>";

        var editPath = page.OriginalRelativePath ?? $"{page.Path}.md";
        var encodedEditPath = string.Join("/", editPath.Split('/').Select(Uri.EscapeDataString));
        var editLinkHtml = !isHomePage && config?.EditLink is { Pattern: { Length: > 0 } pattern } editLink
            ? $"<a class=\"edit-link\" href=\"{LayoutProvider.HtmlEncode(pattern.Replace(":path", encodedEditPath))}\" " +
              $"target=\"_blank\" rel=\"noopener noreferrer nofollow\">{editLinkIcon}{LayoutProvider.HtmlEncode(l.Label(editLink.Text))}</a>"
            : string.Empty;

        var keywordsHtml = page.Keywords is { Count: > 0 } kw
            ? $"<meta name=\"keywords\" content=\"{LayoutProvider.HtmlEncode(string.Join(", ", kw.Take(20)))}\">"
            : string.Empty;

        var pageControlsEditIcon = !isHomePage && config?.PageControls?.EditLink?.Icon is { Length: > 0 } pcIconName
            ? await IconProvider.InlineSvgAsync(pcIconName, _iconsDir, _fallbackIconsDir)
            : null;
        var pageControlsHtml = !isHomePage
            ? PageControlsHtmlRenderer.BuildPageControlsHtml(page, config?.PageControls, config?.EditLink, basePath, _settings.DocsRootAbsolute, pageControlsEditIcon, l)
            : string.Empty;

        var promoBarHtml = config?.Promo is { Length: > 0 } promoSource
            ? PromoBarHtmlRenderer.BuildPromoBarHtml(_markdown.ToHtml(l.Label(promoSource)), promoSource, nonce, l)
            : string.Empty;

        var feedUrl = $"{origin}{basePath}/feed.xml";
        var rssDiscoveryHtml = $"<link rel=\"alternate\" type=\"application/rss+xml\" title=\"{LayoutProvider.HtmlEncode(config?.Brand ?? config?.Title ?? "RSS Feed")}\" href=\"{LayoutProvider.HtmlEncode(feedUrl)}\">";

        var pageSegment = page.Path == "index" ? string.Empty : $"{page.Path}/";
        var rawPath = $"{basePath}/{pageSegment}".TrimStart('/');
        var canonicalUrl = $"{origin}/{rawPath}";

        var metaDescription = string.IsNullOrEmpty(page.Description) ? config?.Description : page.Description;
        var socialImageUrl = ResolveSocialImage(page.Image ?? config?.Image ?? config?.BrandImage, origin, basePath);
        var siteName = l.Label(config?.Brand ?? config?.Title);
        var modified = isHomePage ? null : page.LastModified;

        var socialMetaHtml = SocialMetaRenderer.BuildSocialMeta(
            canonicalUrl, page.Title, metaDescription, isHomePage, socialImageUrl, siteName, htmlLang, modified);
        var structuredDataHtml = StructuredDataRenderer.BuildJsonLd(
            canonicalUrl, page.Title, metaDescription, isHomePage, origin, basePath, crumbs, socialImageUrl, siteName, modified, nonce);

        var originalHref = route.FallbackPath is { Length: > 0 } original
            ? UrlPaths.Href(basePath, original)
            : null;

        var translatedOriginal = !servedFallback && route.Prefix.Length > 0 && route.FallbackPath is { Length: > 0 } sourcePath
            ? await _docs.GetPageAsync(sourcePath, context.RequestAborted)
            : null;

        var noticeHtml = isHomePage
            ? string.Empty
            : servedFallback && originalHref is not null
            ? TranslationNoticeRenderer.Missing(l, originalHref)
            : page.MachineTranslated && originalHref is not null
            ? TranslationNoticeRenderer.Machine(l, originalHref)
            : translatedOriginal is { LastModified: { } sourceModified }
              && page.LastModified is { } translationModified
              && sourceModified > translationModified
              && originalHref is not null
                ? TranslationNoticeRenderer.Stale(l, originalHref)
                : string.Empty;

        var localeSwitcherHtml = LocaleSwitcherRenderer.Build(
            config, route.Code, route.ContentPath, basePath, l);
        var drawerLocaleHtml = LocaleSwitcherRenderer.BuildDrawer(
            config, route.Code, route.ContentPath, basePath, l);

        var versionSwitcherHtml = VersionSwitcherRenderer.Build(config, route.Code, route.ContentPath, basePath, l, _docs.PathResolves);
        var versionNoticeHtml = isHomePage ? string.Empty : VersionSwitcherRenderer.Notice(config, route.Code, route.ContentPath, basePath, l, _docs.PathResolves);
        var noIndexHtml = VersionSwitcherRenderer.CurrentIndex(config, route.Code, basePath) > 0 ? "<meta name=\"robots\" content=\"noindex\">" : string.Empty;

        var fullHtml = LayoutProvider.GetLayout(
            title: PageTitleRenderer.ComputeTitle(page.Title, config, l),
            content: versionNoticeHtml + noticeHtml + page.HtmlContent,
            navigationHtml: navHtml,
            topNavHtml: topNavHtml,
            mobileTopNavHtml: mobileTopNavHtml,
            tocHtml: tocHtml,
            breadcrumbHtml: breadcrumbHtml,
            paginationHtml: paginationHtml,
            themeCss: combinedThemeCss,
            brandText: brandText,
            brandImage: brandImage,
            brandImageSize: ImageDimensions.ForSitePath(brandImage, basePath, _settings.WebRootPath, _settings.DocsRootAbsolute),
            enableDarkMode: ThemeProvider.UseDarkMode(_themeOptions),
            showScrollIndicator: ThemeProvider.ShowScrollIndicator(_themeOptions),
            footerHtml: footerHtml,
            socialLinksHtml: socialLinksHtml,
            repoWidgetHtml: repoWidgetHtml,
            enableLiveReload: _docsOptions.EnableHotReload,
            staticSearch: _docsOptions.IsStaticExport,
            buildVersion: _docs.BuildVersion,
            favicon: config?.Favicon,
            description: metaDescription,
            isHomePage: isHomePage,
            lastUpdatedHtml: lastUpdatedHtml,
            editLinkHtml: editLinkHtml,
            basePath: basePath,
            lang: htmlLang,
            headTagsHtml: noIndexHtml + HeadTagHtmlRenderer.BuildHeadTagsHtml(config?.Head, nonce) + ExtensionHeadRenderer.Build(extensions, nonce),
            keywordsHtml: keywordsHtml,
            canonicalUrl: canonicalUrl,
            nonce: nonce,
            hasMath: page.HtmlContent.Contains("class=\"katex\"", StringComparison.Ordinal),
            hasMermaid: hasMermaid,
            isApiPage: page.Layout == "api",
            isWide: page.Layout == "wide",
            contentWidth: page.ContentWidth,
            pageControlsHtml: pageControlsHtml,
            rssDiscoveryHtml: rssDiscoveryHtml,
            promoBarHtml: promoBarHtml,
            socialMetaHtml: socialMetaHtml,
            structuredDataHtml: structuredDataHtml,
            theme: theme,
            themeMode: themeMode,
            localization: l,
            localeSwitcherHtml: localeSwitcherHtml,
            drawerLocaleHtml: drawerLocaleHtml,
            versionSwitcherHtml: versionSwitcherHtml,
            isRootLocale: route.Prefix.Length == 0,
            localePrefix: route.Prefix
        );

        // Hash the whole page: nav, footer year and repo version change without a content rebuild.
        var etag = ComputeETag(origin, _docs.BuildVersion, fullHtml);
        var entityTag = new EntityTagHeaderValue($"\"{etag}\"");
        nonce = CspNonce.Derive(etag);

        context.Response.Headers.ETag = entityTag.ToString();
        context.Response.Headers.CacheControl = "no-cache";
        if (_settings.PublicBaseUrl is null)
            context.Response.Headers.Vary = "Host";

        var hasInlineStyleTag = page.HtmlContent.Contains("<style", StringComparison.OrdinalIgnoreCase);
        var baseCsp = SecurityHeaders.WithConnectSources(
            SecurityHeaders.WithExtraSources(_settings.CustomCsp ?? SecurityHeaders.DefaultCsp, extensions.CspSources),
            page.ConnectSources);
        var pageCsp = SecurityHeaders.BuildNonceCsp(baseCsp, nonce);
        context.Response.Headers.ContentSecurityPolicy = hasMermaid || hasInlineStyleTag
            ? SecurityHeaders.WithInlineStyleElements(pageCsp)
            : pageCsp;

        // Weak comparison: proxies that compress rewrite the tag to W/"...".
        if (context.Request.GetTypedHeaders().IfNoneMatch.Any(tag =>
                tag.Equals(EntityTagHeaderValue.Any) || tag.Compare(entityTag, useStrongComparison: false)))
        {
            context.Response.StatusCode = 304;
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(fullHtml.Replace(CspNonce.Placeholder, nonce, StringComparison.Ordinal));
    }

    private async Task<DocumentationPage?> ResolveInLocaleAsync(string path, string localePrefix, CancellationToken cancellationToken)
    {
        var page = await _docs.GetPageAsync(path, cancellationToken);
        if (page is not null || localePrefix.Length == 0)
            return page;

        return await _docs.GetPageAsync(LocaleRouting.Delocalize(localePrefix, path), cancellationToken);
    }

    private async Task<string?> FirstPageInTreeAsync(LocaleRoute route, Config? config, CancellationToken cancellationToken)
    {
        var sidebarPaths = (LocaleRouting.SidebarFor(config, route.Prefix)?.Values ?? Enumerable.Empty<List<NavEntry>>())
            .SelectMany(NavigationHtmlRenderer.FlattenNavEntries)
            .Select(p => p is null ? null : NavigationHtmlRenderer.LocalizeLink(route.Prefix, p));
        var navPaths = NavigationHtmlRenderer.FlattenNavigation(await _docs.GetNavigationAsync(route.Code, cancellationToken));
        return sidebarPaths.Concat(navPaths).FirstOrDefault(p =>
            p is { Length: > 0 } && !UrlPaths.IsExternal(p) && !p.Equals(route.Prefix, StringComparison.OrdinalIgnoreCase) && _docs.PathResolves(p));
    }

    private static async Task<DocumentationPage> BuildSafeRootPage(DocumentationService docs, string basePath, Localization l, CancellationToken cancellationToken)
    {
        var pages = await docs.GetAllPagesAsync(cancellationToken);
        var linksHtml = pages.Count > 0
            ? $"<p>{l.SetupExistingPages}</p><ul>" + string.Join("", pages.OrderBy(p => p.Path)
                .Select(p => $"<li><a href=\"{UrlPaths.Href(basePath, p.Path)}\">{LayoutProvider.HtmlEncode(p.Title)}</a></li>")) + "</ul>"
            : $"<p>{l.SetupNoFiles}</p>";

        var html = $"""
            <h1>
                {l.SetupHeading}
            </h1>
            <p>
                {l.SetupBody}
            </p>
            {linksHtml}
            """;

        return new DocumentationPage(
            Path: "index",
            Title: "Let's set up your homepage",
            HtmlContent: html,
            Description: null,
            LastModified: null,
            Headings: []
        );
    }
}
