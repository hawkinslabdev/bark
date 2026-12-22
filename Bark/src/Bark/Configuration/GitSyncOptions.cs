namespace Bark.Configuration;

// deployment-level: opt-in `git clone`/`git pull` for the docs/
// mount, driven entirely by env vars (GIT_URL, GIT_USERNAME, GIT_PASSWORD, GIT_CRON) so no manual
// `git clone` or credential-in-URL step is needed before the container starts.
public sealed record GitSyncOptions
{
    public bool Enabled { get; init; }

    public string? Url { get; init; }

    public string? Root { get; init; }

    public string? Username { get; init; }

    public string? Password { get; init; }

    // standard 5-field cron expression (minute hour day-of-month month day-of-week)
    public string Cron { get; init; } = "*/5 * * * *";
}
