using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Abstractions;

public interface ISshAdapter
{
    Task<ToolAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SshKeyInfo>> GetKeysAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SshHostConfig>> GetHostConfigsAsync(CancellationToken cancellationToken = default);
    Task<SshConnectionTestResult> TestConnectionAsync(string hostAlias = "github.com", CancellationToken cancellationToken = default);
}
