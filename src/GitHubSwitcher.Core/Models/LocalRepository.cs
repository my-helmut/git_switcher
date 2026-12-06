namespace GitHubSwitcher.Core.Models;

public enum AssignmentSource
{
    None = 0,
    Rule = 1,
    Explicit = 2
}

public sealed record LocalRepository(
    string Name,
    string Path,
    string? RemoteUrl,
    string? CurrentBranch,
    string? GitUserName,
    string? GitUserEmail,
    bool IsGitHubRemote,
    string? RemoteHostAlias = null);

public sealed record ResolvedRepositoryAssignment(
    LocalRepository Repository,
    string? AssignedAccountUsername,
    AssignmentSource Source,
    string? MatchedRuleName,
    bool IsAccountMismatch,
    bool IsGitIdentityMismatch,
    string AssignedHost = "github.com");
