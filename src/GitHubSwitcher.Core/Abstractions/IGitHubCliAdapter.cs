using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Abstractions;

public sealed record GitHubCliAvailability(
    bool IsInstalled,
    string? Version,
    bool SupportsAccountSwitch,
    string? ErrorMessage = null);

public sealed record GitHubOperationResult(
    bool IsSuccess,
    string? Message = null,
    string? ErrorDetail = null)
{
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public bool IdentityUpdated { get; init; }

    public static GitHubOperationResult Ok(string? message = null) => new(true, message);
    public static GitHubOperationResult Fail(string message, string? errorDetail = null) => new(false, message, errorDetail);

    public GitHubOperationResult WithWarning(string warning) =>
        this with { Warnings = [.. Warnings, warning] };

    public GitHubOperationResult WithIdentityUpdated(bool updated = true) =>
        this with { IdentityUpdated = updated };
}

public enum GitHubOAuthStage
{
    Starting = 0,
    WaitingForUserAuthorization = 1,
    Completed = 2,
    Failed = 3,
    Cancelled = 4
}

public sealed record GitHubOAuthLoginUpdate(
    GitHubOAuthStage Stage,
    string? OneTimeCode = null,
    string? VerificationUrl = null,
    string? Message = null);

public interface IGitHubCliAdapter
{
    Task<GitHubCliAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GitHubAccount>> GetAccountsAsync(CancellationToken cancellationToken = default);
    Task<GitHubOperationResult> SwitchAccountAsync(string username, string host = "github.com", CancellationToken cancellationToken = default);
    Task<GitHubOperationResult> LogoutAccountAsync(string username, string host = "github.com", CancellationToken cancellationToken = default);
    Task<GitHubOperationResult> LoginWithOAuthAsync(
        string host = "github.com",
        string gitProtocol = "https",
        IProgress<GitHubOAuthLoginUpdate>? progress = null,
        CancellationToken cancellationToken = default);
}
