---
title: Environment Variables
description: Configuring Bark via environment variables for Docker and container deployments
---

# Environment Variables

Every `appsettings.json` setting can be supplied as an environment variable through the ASP.NET Core configuration system. Key reference: [Site Config](/reference/site-config).

## How the mapping works

Double underscores (`__`) in variable names map to the `:` section separator.

For example, `Docs:RootPath` becomes `Docs__RootPath`, and `Docs:Themes:PrimaryColor` becomes `Docs__Themes__PrimaryColor`.

Common settings have a short name. The short name wins when both are set; an empty value is ignored.

| Short name | Setting |
|---|---|
| `DOCS_ROOT_PATH` | `Docs:RootPath` |
| `DOCS_DEFAULT_PAGE` | `Docs:DefaultPage` |
| `DOCS_BASE_PATH` | `Docs:BasePath` |
| `DOCS_ENABLE_HOT_RELOAD` | `Docs:EnableHotReload` |
| `DOCS_PUBLIC_BASE_URL` | `Docs:PublicBaseUrl` |
| `DOCS_CONTENT_SECURITY_POLICY` | `Docs:ContentSecurityPolicy` |
| `DOCS_ALLOWED_HOSTS` | `AllowedHosts` |

Git sync has no `appsettings.json` section; it is configured with [`GIT_*` variables](/guide/deploy) only.

## Public base URL

`DOCS_PUBLIC_BASE_URL` sets the public origin of the site:

```bash
DOCS_PUBLIC_BASE_URL=https://docs.example.com
```

An `https` value also turns on HSTS. It is used for absolute URLs in `sitemap.xml`, `robots.txt`, `llms.txt`, the RSS feed, and the `canonical` and `og:url` tags. When unset, these URLs derive from the request's `Host` header, which the client controls. On a public host, a forged `Host` produces a `Sitemap:` line pointing elsewhere, and a CDN can cache and serve that response.

`DOCS_ALLOWED_HOSTS` rejects requests for other hostnames:

```bash
DOCS_ALLOWED_HOSTS=docs.example.com
```

`Docs__PublicBaseUrl` and `PublicBaseUrl` also work. Static export sets the same value through `--base-url`; the variable applies to server mode only.

## Server URL and port

`ASPNETCORE_URLS` sets the Kestrel listening address:

```bash
ASPNETCORE_URLS=http://+:8080
```

Multiple addresses are separated by semicolons:

```bash
ASPNETCORE_URLS=http://+:8080;https://+:8443
```

## Examples

The same variables apply to any process environment.

**`docker run`:**

```bash
docker run \
  -e DOCS_ROOT_PATH=/docs \
  -e DOCS_BASE_PATH=/my-repo \
  -e DOCS_PUBLIC_BASE_URL=https://docs.example.com \
  -e DOCS_ALLOWED_HOSTS=docs.example.com \
  -e ASPNETCORE_URLS=http://+:8080 \
  -v /path/to/your/docs:/docs \
  -p 8080:8080 \
  your-bark-image
```

**`docker-compose.yml`:**

```yaml
services:
  docs:
    build: .
    ports:
      - "8080:8080"
    environment:
      ASPNETCORE_URLS: http://+:8080
      DOCS_ROOT_PATH: /docs
      DOCS_BASE_PATH: /my-repo
      DOCS_PUBLIC_BASE_URL: https://docs.example.com
      DOCS_ENABLE_HOT_RELOAD: "false"
      DOCS_ALLOWED_HOSTS: docs.example.com
    volumes:
      - ./docs:/docs
```
