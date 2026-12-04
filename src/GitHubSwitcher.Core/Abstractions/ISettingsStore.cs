using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Abstractions;

public interface ISettingsStore
{
    string SettingsFilePath { get; }

    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
