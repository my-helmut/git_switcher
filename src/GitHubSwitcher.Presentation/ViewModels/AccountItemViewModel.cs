using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class AccountItemViewModel : ViewModelBase
{
    private readonly Func<AccountItemViewModel, Task> _onSwitch;
    private readonly Func<AccountItemViewModel, Task> _onLogout;
    private readonly Func<AccountItemViewModel, Task> _onOpenProfile;
    private readonly Func<AccountItemViewModel, Task> _onSaveProfile;

    public GitHubAccount Account { get; }

    public string Username => Account.Username;
    public string Host => Account.Host;
    public bool IsActive => Account.IsActive;
    public bool CanSwitch => true;
    public string SwitchButtonText => Account.IsActive ? "Identität aktualisieren" : "Aktivieren";
    public string GitProtocol => Account.GitProtocol;
    public bool IsTokenValid => Account.IsTokenValid;
    public string StatusBadge => Account.IsActive
        ? "Aktiv"
        : Account.IsTokenValid ? "Bereit" : "Token ungültig";
    public string ScopesSummary => Account.TokenScopes.Count > 0
        ? string.Join(", ", Account.TokenScopes)
        : "Standard";

    [ObservableProperty]
    private string _displayLabel;

    [ObservableProperty]
    private string _gitUserName;

    [ObservableProperty]
    private string _gitUserEmail;

    [ObservableProperty]
    private string _sshHostAlias;

    [ObservableProperty]
    private string _browserExecutable;

    [ObservableProperty]
    private string _browserArgumentsTemplate;

    [ObservableProperty]
    private bool _isEditingProfile;

    [ObservableProperty]
    private string? _profileFeedback;

    public string HeaderTitle => string.IsNullOrWhiteSpace(DisplayLabel)
        ? Username
        : $"{Username} ({DisplayLabel})";

    public string GitIdentitySummary =>
        string.IsNullOrWhiteSpace(GitUserName) && string.IsNullOrWhiteSpace(GitUserEmail)
            ? "Nicht konfiguriert"
            : $"{GitUserName} <{GitUserEmail}>".Trim();

    public AccountItemViewModel(
        GitHubAccount account,
        AccountProfileSettings? profile,
        Func<AccountItemViewModel, Task> onSwitch,
        Func<AccountItemViewModel, Task> onLogout,
        Func<AccountItemViewModel, Task> onOpenProfile,
        Func<AccountItemViewModel, Task> onSaveProfile)
    {
        Account = account;
        _onSwitch = onSwitch;
        _onLogout = onLogout;
        _onOpenProfile = onOpenProfile;
        _onSaveProfile = onSaveProfile;

        _displayLabel = profile?.DisplayLabel ?? string.Empty;
        _gitUserName = profile?.GitUserName ?? string.Empty;
        _gitUserEmail = profile?.GitUserEmail ?? string.Empty;
        _sshHostAlias = profile?.SshHostAlias ?? string.Empty;
        _browserExecutable = profile?.BrowserExecutable ?? string.Empty;
        _browserArgumentsTemplate = profile?.BrowserArgumentsTemplate ?? string.Empty;
    }

    partial void OnDisplayLabelChanged(string value) => OnPropertyChanged(nameof(HeaderTitle));
    partial void OnGitUserNameChanged(string value) => OnPropertyChanged(nameof(GitIdentitySummary));
    partial void OnGitUserEmailChanged(string value) => OnPropertyChanged(nameof(GitIdentitySummary));

    public AccountProfileSettings ToProfileSettings() => new()
    {
        Username = Username,
        Host = Host,
        DisplayLabel = NullIfEmpty(DisplayLabel),
        GitUserName = NullIfEmpty(GitUserName),
        GitUserEmail = NullIfEmpty(GitUserEmail),
        SshHostAlias = NullIfEmpty(SshHostAlias),
        BrowserExecutable = NullIfEmpty(BrowserExecutable),
        BrowserArgumentsTemplate = NullIfEmpty(BrowserArgumentsTemplate)
    };

    [RelayCommand]
    private Task SwitchAsync() => _onSwitch(this);

    [RelayCommand]
    private Task LogoutAsync() => _onLogout(this);

    [RelayCommand]
    private Task OpenProfileAsync() => _onOpenProfile(this);

    [RelayCommand]
    private void ToggleProfileEditor()
    {
        IsEditingProfile = !IsEditingProfile;
        ProfileFeedback = null;
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        await _onSaveProfile(this);
        ProfileFeedback = "Profil gespeichert.";
        IsEditingProfile = false;
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
