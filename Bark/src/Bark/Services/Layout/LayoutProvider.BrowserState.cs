using Bark.Models;

namespace Bark.Services.Layout;

public static partial class LayoutProvider
{
    internal static string GetThemeAttribute(ThemeMode mode, bool enableDarkMode) => mode switch
    {
        ThemeMode.Dark => " data-theme=\"dark\"",
        ThemeMode.Light => " data-theme=\"light\"",
        _ when !enableDarkMode => " data-theme=\"light\"",
        _ => "",
    };

    internal static string GetBrowserStateHead(string basePath, string nonceAttr, ThemeMode mode, bool enableDarkMode, bool hasToc = false)
    {
        var colorScheme = mode switch
        {
            ThemeMode.Dark => "dark",
            ThemeMode.Light => "light",
            _ => enableDarkMode ? "light dark" : "light",
        };

        var tocAttr = hasToc ? " data-bark-toc" : "";
        return $$"""
    <meta name="color-scheme" content="{{colorScheme}}">
    <script{{nonceAttr}} data-bark-base-path="{{HtmlEncode(basePath)}}"{{tocAttr}}>
    (function() {
        // Web Storage already separates schemes, hosts and ports. The base path separates mounts.
        const prefix = 'bark:v1:' + encodeURIComponent(document.currentScript.dataset.barkBasePath) + ':';
        const root = document.documentElement;
        const scheme = document.querySelector('meta[name="color-scheme"]');
        const preferences = getStorage('localStorage');
        const session = getStorage('sessionStorage');
        const pending = new Map();

        function getStorage(name) {
            try { return window[name]; } catch { return null; }
        }
        function read(name) {
            if (pending.has(name)) return pending.get(name);
            const storage = name === 'sidebar-scroll' ? session : preferences;
            try { return storage?.getItem(prefix + name) ?? null; } catch { return null; }
        }
        function write(name, value) {
            const storage = name === 'sidebar-scroll' ? session : preferences;
            pending.set(name, value);
            if (!storage) return;
            try {
                if (value === null) storage.removeItem(prefix + name);
                else storage.setItem(prefix + name, value);
                pending.delete(name);
            } catch { /* Keep the choice in memory if storage is unavailable. */ }
        }

        let resolvedTheme = scheme.content;
        window.barkState = { read, write, isDark: () => resolvedTheme === 'dark' };
        if (document.currentScript.hasAttribute('data-bark-toc') && read('toc-collapsed') === '1')
            root.classList.add('toc-collapsed');
        if (resolvedTheme !== 'light dark') return;

        const systemDark = window.matchMedia('(prefers-color-scheme: dark)');
        const systemTheme = () => systemDark.matches ? 'dark' : 'light';
        let toggle;
        let transitionFrame;

        function applyTheme() {
            const stored = read('theme');
            const override = stored === 'light' || stored === 'dark' ? stored : null;
            const next = override ?? systemTheme();
            const changed = resolvedTheme !== next;
            if (changed && document.body) {
                root.classList.add('no-theme-transition');
                cancelAnimationFrame(transitionFrame);
                transitionFrame = requestAnimationFrame(() => {
                    transitionFrame = requestAnimationFrame(() => root.classList.remove('no-theme-transition'));
                });
            }
            if (override) root.dataset.theme = override;
            else delete root.dataset.theme;
            scheme.content = override ?? 'light dark';
            resolvedTheme = next;
            toggle?.setAttribute('aria-checked', String(next === 'dark'));
            if (changed && document.body) document.dispatchEvent(new Event('bark-theme-change'));
        }

        applyTheme();
        document.addEventListener('DOMContentLoaded', () => {
            toggle = document.getElementById('theme-toggle');
            if (!toggle) return;
            toggle.setAttribute('aria-checked', String(resolvedTheme === 'dark'));
            toggle.addEventListener('click', () => {
                const next = resolvedTheme === 'dark' ? 'light' : 'dark';
                write('theme', next === systemTheme() ? null : next);
                applyTheme();
            });
        });
        systemDark.addEventListener('change', applyTheme);
        window.addEventListener('storage', event => {
            if (event.storageArea === preferences && (event.key === prefix + 'theme' || event.key === null)) applyTheme();
        });
        window.addEventListener('pageshow', event => {
            if (event.persisted) applyTheme();
        });
    })();
    </script>
    """;
    }
}
