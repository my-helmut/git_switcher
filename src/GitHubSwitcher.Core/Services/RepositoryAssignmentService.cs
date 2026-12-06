using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Services;

public sealed class RepositoryAssignmentService
{
    private readonly ISettingsStore _settingsStore;
    private readonly RuleEngineService _ruleEngine;
    private readonly AccountManagementService _accountService;
    private readonly IGitAdapter _gitAdapter;

    public RepositoryAssignmentService(
        ISettingsStore settingsStore,
        RuleEngineService ruleEngine,
        AccountManagementService accountService,
        IGitAdapter gitAdapter)
    {
        _settingsStore = settingsStore;
        _ruleEngine = ruleEngine;
        _accountService = accountService;
        _gitAdapter = gitAdapter;
    }

    public async Task<IReadOnlyList<ResolvedRepositoryAssignment>> ResolveAssignmentsAsync(
        IReadOnlyList<LocalRepository> repositories,
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var activeUsername = _accountService.ActiveAccount?.Username;

        var explicitByPath = new Dictionary<string, RepositoryAssignment>(StringComparer.OrdinalIgnoreCase);
        foreach (var assignment in settings.RepositoryAssignments)
        {
            explicitByPath[RuleEngineService.NormalizePath(assignment.RepositoryPath)] = assignment;
        }

        var profileByUser = new Dictionary<string, AccountProfileSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in settings.AccountProfiles)
        {
            profileByUser[profile.Username] = profile;
        }

        var resolved = new List<ResolvedRepositoryAssignment>(repositories.Count);
        foreach (var repo in repositories)
        {
            var normalizedRepoPath = RuleEngineService.NormalizePath(repo.Path);

            string? assignedAccount = null;
            var assignedHost = "github.com";
            var source = AssignmentSource.None;
            string? matchedRuleName = null;

            if (explicitByPath.TryGetValue(normalizedRepoPath, out var explicitAssignment))
            {
                assignedAccount = explicitAssignment.AccountUsername;
                assignedHost = explicitAssignment.Host;
                source = AssignmentSource.Explicit;
            }
            else
            {
                var matchedRule = _ruleEngine.Match(repo.Path, settings.AccountRules);
                if (matchedRule is not null)
                {
                    assignedAccount = matchedRule.AccountUsername;
                    assignedHost = matchedRule.Host;
                    source = AssignmentSource.Rule;
                    matchedRuleName = matchedRule.Name;
                }
            }

            var isAccountMismatch = !string.IsNullOrWhiteSpace(assignedAccount) &&
                                    !string.Equals(assignedAccount, activeUsername, StringComparison.OrdinalIgnoreCase);

            var isGitIdentityMismatch = false;
            if (!string.IsNullOrWhiteSpace(assignedAccount) &&
                profileByUser.TryGetValue(assignedAccount, out var profile))
            {
                if (!string.IsNullOrWhiteSpace(profile.GitUserName) &&
                    !string.Equals(repo.GitUserName, profile.GitUserName, StringComparison.Ordinal))
                {
                    isGitIdentityMismatch = true;
                }

                if (!string.IsNullOrWhiteSpace(profile.GitUserEmail) &&
                    !string.Equals(repo.GitUserEmail, profile.GitUserEmail, StringComparison.OrdinalIgnoreCase))
                {
                    isGitIdentityMismatch = true;
                }
            }

            resolved.Add(new ResolvedRepositoryAssignment(
                Repository: repo,
                AssignedAccountUsername: assignedAccount,
                Source: source,
                MatchedRuleName: matchedRuleName,
                IsAccountMismatch: isAccountMismatch,
                IsGitIdentityMismatch: isGitIdentityMismatch,
                AssignedHost: string.IsNullOrWhiteSpace(assignedHost) ? "github.com" : assignedHost));
        }

        return resolved;
    }

    public async Task SetExplicitAssignmentAsync(
        string repositoryPath,
        string? accountUsername,
        string host = "github.com",
        CancellationToken cancellationToken = default)
    {
        var normalizedTarget = RuleEngineService.NormalizePath(repositoryPath);
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);

        var remaining = settings.RepositoryAssignments
            .Where(a => !string.Equals(
                RuleEngineService.NormalizePath(a.RepositoryPath),
                normalizedTarget,
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (!string.IsNullOrWhiteSpace(accountUsername))
        {
            remaining.Add(new RepositoryAssignment
            {
                RepositoryPath = repositoryPath,
                AccountUsername = accountUsername.Trim(),
                Host = host
            });
        }

        await _settingsStore.SaveAsync(settings with { RepositoryAssignments = remaining }, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<GitHubOperationResult> SwitchToRepositoryAccountAsync(
        ResolvedRepositoryAssignment resolved,
        bool? syncGitIdentityOverride = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(resolved.AssignedAccountUsername))
        {
            return GitHubOperationResult.Fail("Diesem Repository ist noch kein GitHub-Account zugeordnet.");
        }

        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var shouldSyncGitIdentity = syncGitIdentityOverride ?? settings.SyncGitIdentityOnSwitch;

        var switchResult = await _accountService.SwitchAccountAsync(
            resolved.AssignedAccountUsername,
            resolved.AssignedHost,
            shouldSyncGitIdentity,
            cancellationToken).ConfigureAwait(false);

        if (!switchResult.IsSuccess || !shouldSyncGitIdentity)
        {
            return switchResult;
        }

        var profile = await _accountService.GetAccountProfileAsync(
            resolved.AssignedAccountUsername,
            resolved.AssignedHost,
            cancellationToken).ConfigureAwait(false);

        var gitUserName = Normalize(profile?.GitUserName);
        var gitUserEmail = Normalize(profile?.GitUserEmail);

        if (gitUserName is null && gitUserEmail is null)
        {
            // AccountManagementService already added a warning for the missing profile.
            return switchResult;
        }

        var identityResult = await _gitAdapter.SetLocalIdentityAsync(
            resolved.Repository.Path,
            gitUserName,
            gitUserEmail,
            cancellationToken).ConfigureAwait(false);

        if (!identityResult.IsSuccess)
        {
            return switchResult.WithWarning(
                $"Lokale Git-Identität nicht gesetzt: {identityResult.Message}");
        }

        return switchResult with
        {
            Message = $"{switchResult.Message} {identityResult.Message}".Trim(),
            IdentityUpdated = true
        };
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public async Task<GitHubOperationResult> SyncGitIdentityAsync(
        string repositoryPath,
        string accountUsername,
        string host = "github.com",
        CancellationToken cancellationToken = default)
    {
        var profile = await _accountService.GetAccountProfileAsync(accountUsername, host, cancellationToken)
            .ConfigureAwait(false);

        if (profile is null ||
            (string.IsNullOrWhiteSpace(profile.GitUserName) && string.IsNullOrWhiteSpace(profile.GitUserEmail)))
        {
            return GitHubOperationResult.Fail(
                $"Für '{accountUsername}' ist noch kein Git-Profil (user.name / user.email) hinterlegt.");
        }

        return await _gitAdapter.SetLocalIdentityAsync(
            repositoryPath,
            profile.GitUserName,
            profile.GitUserEmail,
            cancellationToken).ConfigureAwait(false);
    }
}
