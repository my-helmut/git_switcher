namespace GitHubSwitcher.Core.Models;

public static class AppSettingsMigrations
{
    /// <summary>
    /// Applies in-memory migrations to settings loaded from disk. The migrated settings are only
    /// persisted when the desktop app saves them; the CLI never writes to settings.json.
    /// </summary>
    public static AppSettings Apply(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.SchemaVersion < 2)
        {
            // Introduced in schema 2: switching an account also updates the global Git identity
            // by default. Previous defaults were opt-in, so migrate existing files once.
            settings = settings with
            {
                SchemaVersion = 2,
                SyncGitIdentityOnSwitch = true
            };
        }

        return settings;
    }
}