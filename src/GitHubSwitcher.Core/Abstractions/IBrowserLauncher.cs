using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Abstractions;

public interface IBrowserLauncher
{
    Task<bool> OpenUrlAsync(
        string url,
        AccountProfileSettings? profile = null,
        CancellationToken cancellationToken = default);
}
