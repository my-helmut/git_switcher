using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Core.Services;

public sealed record AccountSnapshot(
    GitHubCliAvailability CliAvailability,
    IReadOnlyList<GitHubAccount> Accounts,
    IReadOnlyDictionary<string, AccountProfileSettings> Profiles);

public sealed class AccountManagementService
{
    private readonly IGitHubCliAdapter _ghAdapter;
    private readonly ISettingsStore _settingsStore;
    private readonly IGitAdapter _gitAdapter;
    private readonly ILogger<AccountManagementService> _logger;
    private readonly SemaphoreSlim _operationGate = new(1, 1);

    private IReadOnlyList<GitHubAccount> _cachedAccounts = [];

    public event EventHandler<IReadOnlyList<GitHubAccount>>? AccountsChanged;

    public IReadOnlyList<GitHubAccount> CachedAccounts => _cachedAccounts;

    public GitHubAccount? ActiveAccount => _cachedAccounts.FirstOrDefault(a => a.IsActive);

    public AccountManagementService(
        IGitHubCliAdapter ghAdapter,
        ISettingsStore settingsStore,
        IGitAdapter gitAdapter,
        ILogger<AccountManagementService> logger)
    {
        _ghAdapter = ghAdapter;
        _settingsStore = settingsStore;
        _gitAdapter = gitAdapter;
        _logger = logger;
    }

    public async Task<AccountSnapshot> RefreshAsync(CancellationToken cancellationToken = default)
    {
        var availability = await _ghAdapter.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var profiles = BuildProfileLookup(settings.AccountProfiles);

        if (!availability.IsInstalled)
        {
            _cachedAccounts = [];
            AccountsChanged?.Invoke(this, _cachedAccounts);
            return new AccountSnapshot(availability, _cachedAccounts, profiles);
        }

        var accounts = await _ghAdapter.GetAccountsAsync(cancellationToken).ConfigureAwait(false);
        _cachedAccounts = accounts;
        AccountsChanged?.Invoke(this, _cachedAccounts);

        return new AccountSnapshot(availability, _cachedAccounts, profiles);
    }

    public async Task<GitHubOperationResult> SwitchAccountAsync(
        string username,
        string host = "github.com",
        bool? syncGitIdentity = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return GitHubOperationResult.Fail("Benutzername darf nicht leer sein.");
        }

        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _logger.LogInformation(
                "Switching active GitHub account to '{Username}' on '{Host}'.",
                username,
                host);

            var switchResult = await _ghAdapter.SwitchAccountAsync(username, host, cancellationToken)
                .ConfigureAwait(false);

            if (!switchResult.IsSuccess)
            {
                return switchResult;
            }

            await RefreshAccountsOnlyAsync(cancellationToken).ConfigureAwait(false);

            var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
            var shouldSyncIdentity = syncGitIdentity ?? settings.SyncGitIdentityOnSwitch;
            if (!shouldSyncIdentity)
            {
                return switchResult;
            }

            var profile = settings.AccountProfiles.FirstOrDefault(p =>
                string.Equals(p.Username, username, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.Host, host, StringComparison.OrdinalIgnoreCase));

            var gitUserName = Normalize(profile?.GitUserName);
            var gitUserEmail = Normalize(profile?.GitUserEmail);

            if (gitUserName is null && gitUserEmail is null)
            {
                return switchResult.WithWarning(
                    $"Für '{username}' ist kein Git-Profil (user.name / user.email) in settings.json hinterlegt; "
                        + "die globale Git-Identität bleibt unverändert.");
            }

            var identityResult = await _gitAdapter
                .SetGlobalIdentityAsync(gitUserName, gitUserEmail, cancellationToken)
                .ConfigureAwait(false);

            if (!identityResult.IsSuccess)
            {
                return GitHubOperationResult.Fail(
                    $"{switchResult.Message} Die globale Git-Identität konnte nicht gesetzt werden.".Trim(),
                    identityResult.ErrorDetail ?? identityResult.Message);
            }

            return GitHubOperationResult
                .Ok($"{switchResult.Message} {identityResult.Message}".Trim())
                .WithIdentityUpdated();
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<GitHubOperationResult> LogoutAccountAsync(
        string username,
        string host = "github.com",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return GitHubOperationResult.Fail("Benutzername darf nicht leer sein.");
        }

        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _logger.LogInformation("Logging out GitHub account '{Username}' on '{Host}'.", username, host);
            var result = await _ghAdapter.LogoutAccountAsync(username, host, cancellationToken).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                await RefreshAccountsOnlyAsync(cancellationToken).ConfigureAwait(false);
            }

            return result;
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<GitHubOperationResult> LoginWithOAuthAsync(
        string host = "github.com",
        string gitProtocol = "https",
        IProgress<GitHubOAuthLoginUpdate>? progress = null,
        CancellationToken cancellationToken = default)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _logger.LogInformation("Starting GitHub OAuth login via gh CLI for host '{Host}' ({Protocol}).", host, gitProtocol);
            var result = await _ghAdapter.LoginWithOAuthAsync(host, gitProtocol, progress, cancellationToken)
                .ConfigureAwait(false);

            if (result.IsSuccess)
            {
                await RefreshAccountsOnlyAsync(cancellationToken).ConfigureAwait(false);
            }

            return result;
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task SaveAccountProfileAsync(
        AccountProfileSettings profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
            var updatedProfiles = settings.AccountProfiles
                .Where(p => !(string.Equals(p.Username, profile.Username, StringComparison.OrdinalIgnoreCase)
                           && string.Equals(p.Host, profile.Host, StringComparison.OrdinalIgnoreCase)))
                .Append(profile)
                .OrderBy(p => p.Username, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var updated = settings with { AccountProfiles = updatedProfiles };
            await _settingsStore.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<AccountProfileSettings?> GetAccountProfileAsync(
        string username,
        string host = "github.com",
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        return settings.AccountProfiles.FirstOrDefault(p =>
            string.Equals(p.Username, username, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(p.Host, host, StringComparison.OrdinalIgnoreCase));
    }

    private async Task RefreshAccountsOnlyAsync(CancellationToken cancellationToken)
    {
        var accounts = await _ghAdapter.GetAccountsAsync(cancellationToken).ConfigureAwait(false);
        _cachedAccounts = accounts;
        AccountsChanged?.Invoke(this, _cachedAccounts);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Dictionary<string, AccountProfileSettings> BuildProfileLookup(
        IEnumerable<AccountProfileSettings> profiles)
    {
        var map = new Dictionary<string, AccountProfileSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in profiles)
        {
            var key = $"{profile.Host}/{profile.Username}";
            map[key] = profile;
        }

        return map;
    }

    public static string ProfileKey(string host, string username) => $"{host}/{username}";
}
