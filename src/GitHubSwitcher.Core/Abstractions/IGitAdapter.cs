using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Abstractions;

public sealed record ToolAvailability(
    string ToolName,
    bool IsInstalled,
    string? Version,
    string? ErrorMessage = null);

public sealed record GitIdentity(string? UserName, string? UserEmail);

public interface IGitAdapter
{
    Task<ToolAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<LocalRepository?> InspectRepositoryAsync(string repositoryPath, CancellationToken cancellationToken = default);
    Task<GitHubOperationResult> SetLocalIdentityAsync(
        string repositoryPath,
        string? userName,
        string? userEmail,
        CancellationToken cancellationToken = default);
    Task<GitHubOperationResult> SetGlobalIdentityAsync(
        string? userName,
        string? userEmail,
        CancellationToken cancellationToken = default);
    Task<GitIdentity> GetGlobalIdentityAsync(CancellationToken cancellationToken = default);
}
