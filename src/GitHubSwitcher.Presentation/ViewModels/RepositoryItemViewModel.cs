using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class RepositoryItemViewModel : ViewModelBase
{
    public const string AutoOptionLabel = "(Automatisch / Regel)";

    private readonly Func<RepositoryItemViewModel, string?, Task> _onAssignmentChanged;
    private readonly Func<RepositoryItemViewModel, Task> _onSwitchAccount;
    private readonly Func<RepositoryItemViewModel, Task> _onSyncGitIdentity;
    private readonly Func<RepositoryItemViewModel, Task> _onOpenInBrowser;
    private bool _suppressSelectionCallback;

    public ResolvedRepositoryAssignment Resolved { get; }
    public LocalRepository Repository => Resolved.Repository;

    public string Name => Repository.Name;
    public string Path => Repository.Path;
    public string RemoteUrlDisplay => string.IsNullOrWhiteSpace(Repository.RemoteUrl) ? "Kein Remote" : Repository.RemoteUrl;
    public string BranchDisplay => string.IsNullOrWhiteSpace(Repository.CurrentBranch) ? "-" : Repository.CurrentBranch;
    public string GitIdentityDisplay =>
        string.IsNullOrWhiteSpace(Repository.GitUserName) && string.IsNullOrWhiteSpace(Repository.GitUserEmail)
            ? "Nicht gesetzt"
            : $"{Repository.GitUserName} <{Repository.GitUserEmail}>".Trim();

    public string? AssignedAccountUsername => Resolved.AssignedAccountUsername;
    public bool HasAssignedAccount => !string.IsNullOrWhiteSpace(AssignedAccountUsername);
    public bool IsAccountMismatch => Resolved.IsAccountMismatch;
    public bool IsGitIdentityMismatch => Resolved.IsGitIdentityMismatch;
    public bool HasAnyMismatch => IsAccountMismatch || IsGitIdentityMismatch;
    public bool CanOpenInBrowser => !string.IsNullOrWhiteSpace(Repository.RemoteUrl);

    public string AssignmentSummary => Resolved.Source switch
    {
        AssignmentSource.Explicit => $"{AssignedAccountUsername} (Explizit)",
        AssignmentSource.Rule => $"{AssignedAccountUsername} (Regel: {Resolved.MatchedRuleName})",
        _ => "Nicht zugeordnet"
    };

    public string StatusBadge =>
        !HasAssignedAccount ? "Ohne Zuordnung"
        : IsAccountMismatch ? "Account weicht ab"
        : IsGitIdentityMismatch ? "Git-Identität weicht ab"
        : "Übereinstimmend";

    public IReadOnlyList<string> AccountOptions { get; }

    [ObservableProperty]
    private string _selectedAccountOption;

    public RepositoryItemViewModel(
        ResolvedRepositoryAssignment resolved,
        IReadOnlyList<string> availableAccounts,
        Func<RepositoryItemViewModel, string?, Task> onAssignmentChanged,
        Func<RepositoryItemViewModel, Task> onSwitchAccount,
        Func<RepositoryItemViewModel, Task> onSyncGitIdentity,
        Func<RepositoryItemViewModel, Task> onOpenInBrowser)
    {
        Resolved = resolved;
        _onAssignmentChanged = onAssignmentChanged;
        _onSwitchAccount = onSwitchAccount;
        _onSyncGitIdentity = onSyncGitIdentity;
        _onOpenInBrowser = onOpenInBrowser;

        var options = new List<string> { AutoOptionLabel };
        options.AddRange(availableAccounts);
        if (!string.IsNullOrWhiteSpace(resolved.AssignedAccountUsername) &&
            !options.Contains(resolved.AssignedAccountUsername, StringComparer.OrdinalIgnoreCase))
        {
            options.Add(resolved.AssignedAccountUsername);
        }

        AccountOptions = options;

        _suppressSelectionCallback = true;
        _selectedAccountOption = resolved.Source == AssignmentSource.Explicit &&
                                 !string.IsNullOrWhiteSpace(resolved.AssignedAccountUsername)
            ? resolved.AssignedAccountUsername
            : AutoOptionLabel;
        _suppressSelectionCallback = false;
    }

    partial void OnSelectedAccountOptionChanged(string value)
    {
        if (_suppressSelectionCallback)
        {
            return;
        }

        var targetAccount = string.Equals(value, AutoOptionLabel, StringComparison.Ordinal)
            ? null
            : value;

        _ = _onAssignmentChanged(this, targetAccount);
    }

    [RelayCommand]
    private Task SwitchAccountAsync() => _onSwitchAccount(this);

    [RelayCommand]
    private Task SyncGitIdentityAsync() => _onSyncGitIdentity(this);

    [RelayCommand]
    private Task OpenInBrowserAsync() => _onOpenInBrowser(this);
}
