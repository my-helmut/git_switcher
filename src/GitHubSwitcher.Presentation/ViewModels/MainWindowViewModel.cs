using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly ISettingsStore _settingsStore;
    private readonly AccountManagementService _accountService;

    public AccountsViewModel AccountsViewModel { get; }
    public RepositoriesViewModel RepositoriesViewModel { get; }
    public RulesViewModel RulesViewModel { get; }
    public SshViewModel SshViewModel { get; }
    public SettingsViewModel SettingsViewModel { get; }

    public ObservableCollection<NavigationItem> NavigationItems { get; } =
    [
        new(NavigationSection.Accounts, "Accounts", "GitHub-Konten verwalten & umschalten"),
        new(NavigationSection.Repositories, "Repositories", "Lokale Git-Repos & Zuordnungen"),
        new(NavigationSection.Rules, "Regeln", "Pfadbasierte Account-Umschaltung"),
        new(NavigationSection.Ssh, "SSH", "Keys, Konfiguration & Verbindungstest"),
        new(NavigationSection.Settings, "Einstellungen", "App-Optionen, Theme & System-Check")
    ];

    [ObservableProperty]
    private NavigationItem? _selectedNavigationItem;

    [ObservableProperty]
    private ViewModelBase _currentPage;

    [ObservableProperty]
    private string _activeAccountDisplay = "Kein aktiver Account erkannt";

    [ObservableProperty]
    private string _statusMessage = "Bereit";

    [ObservableProperty]
    private string _selectedTheme = "System";

    [ObservableProperty]
    private bool _minimizeToTrayOnClose = true;

    public event EventHandler<string>? ThemeChanged;

    public MainWindowViewModel(
        ISettingsStore settingsStore,
        AccountManagementService accountService,
        AccountsViewModel accountsViewModel,
        RepositoriesViewModel repositoriesViewModel,
        RulesViewModel rulesViewModel,
        SshViewModel sshViewModel,
        SettingsViewModel settingsViewModel)
    {
        _settingsStore = settingsStore;
        _accountService = accountService;
        AccountsViewModel = accountsViewModel;
        RepositoriesViewModel = repositoriesViewModel;
        RulesViewModel = rulesViewModel;
        SshViewModel = sshViewModel;
        SettingsViewModel = settingsViewModel;

        _currentPage = AccountsViewModel;
        _selectedNavigationItem = NavigationItems[0];

        _accountService.AccountsChanged += (_, accounts) =>
        {
            UpdateActiveAccountDisplay(accounts);
            _ = RepositoriesViewModel.ReevaluateAssignmentsAsync();
        };

        RulesViewModel.RulesChanged += (_, _) =>
        {
            _ = RepositoriesViewModel.ReevaluateAssignmentsAsync();
        };

        RepositoriesViewModel.RepositoriesDiscovered += (_, _) =>
        {
            RulesViewModel.UpdateKnownRepositories(RepositoriesViewModel.DiscoveredRepositories);
            SshViewModel.UpdateKnownRepositories(RepositoriesViewModel.DiscoveredRepositories);
        };

        SettingsViewModel.SettingsSaved += (_, settings) =>
        {
            MinimizeToTrayOnClose = settings.MinimizeToTrayOnClose;
            if (!string.Equals(SelectedTheme, settings.Theme, StringComparison.OrdinalIgnoreCase))
            {
                SelectedTheme = settings.Theme;
                ThemeChanged?.Invoke(this, settings.Theme);
            }

            StatusMessage = "Einstellungen gespeichert.";
        };
    }

    partial void OnSelectedNavigationItemChanged(NavigationItem? value)
    {
        if (value is null)
        {
            return;
        }

        CurrentPage = value.Section switch
        {
            NavigationSection.Accounts => AccountsViewModel,
            NavigationSection.Repositories => RepositoriesViewModel,
            NavigationSection.Rules => RulesViewModel,
            NavigationSection.Ssh => SshViewModel,
            NavigationSection.Settings => SettingsViewModel,
            _ => AccountsViewModel
        };

        if (value.Section == NavigationSection.Ssh && SshViewModel.Keys.Count == 0 && SshViewModel.Diagnostics.Count == 0)
        {
            _ = SshViewModel.RefreshAsync();
        }
    }

    [RelayCommand]
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.LoadAsync(cancellationToken);
        SelectedTheme = settings.Theme;
        MinimizeToTrayOnClose = settings.MinimizeToTrayOnClose;
        ThemeChanged?.Invoke(this, settings.Theme);

        await SettingsViewModel.LoadAsync(cancellationToken);
        await AccountsViewModel.RefreshAsync(cancellationToken);
        await RulesViewModel.LoadAsync(cancellationToken);
        await RepositoriesViewModel.LoadScanRootsAsync(cancellationToken);

        if (RepositoriesViewModel.ScanRoots.Count > 0)
        {
            await RepositoriesViewModel.ScanAsync(cancellationToken);
        }

        StatusMessage = AccountsViewModel.StatusMessage;
    }

    public async Task SwitchAccountFromTrayAsync(string username, string host)
    {
        var result = await _accountService.SwitchAccountAsync(username, host);
        StatusMessage = result.IsSuccess
            ? result.Message ?? $"Auf '{username}' gewechselt."
            : $"{result.Message} {result.ErrorDetail}".Trim();
        await AccountsViewModel.RefreshAsync();
    }

    [RelayCommand]
    private void NavigateTo(NavigationSection section)
    {
        SelectedNavigationItem = NavigationItems.FirstOrDefault(i => i.Section == section);
    }

    private void UpdateActiveAccountDisplay(IReadOnlyList<GitHubAccount> accounts)
    {
        var active = accounts.FirstOrDefault(a => a.IsActive);
        ActiveAccountDisplay = active is null
            ? "Kein aktiver Account erkannt"
            : $"{active.Username} ({active.Host})";
    }
}
