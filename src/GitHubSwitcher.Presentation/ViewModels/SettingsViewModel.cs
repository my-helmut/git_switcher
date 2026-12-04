using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed record ToolCheckItem(
    string Name,
    bool IsAvailable,
    string StatusText,
    string Detail);

public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsStore _settingsStore;
    private readonly IGitHubCliAdapter _ghAdapter;
    private readonly IGitAdapter _gitAdapter;
    private readonly ISshAdapter _sshAdapter;
    private AppSettings _currentSettings = new();

    public IReadOnlyList<string> AvailableThemes { get; } = ["System", "Light", "Dark"];
    public ObservableCollection<ToolCheckItem> ToolChecks { get; } = [];

    public string SettingsFilePath => _settingsStore.SettingsFilePath;

    [ObservableProperty]
    private string _selectedTheme = "System";

    [ObservableProperty]
    private bool _autoSwitchOnRepositorySelect;

    [ObservableProperty]
    private bool _syncGitIdentityOnSwitch;

    [ObservableProperty]
    private bool _minimizeToTrayOnClose = true;

    [ObservableProperty]
    private int _repositoryScanMaxDepth = 4;

    [ObservableProperty]
    private string? _feedbackMessage;

    public event EventHandler<AppSettings>? SettingsSaved;

    public SettingsViewModel(
        ISettingsStore settingsStore,
        IGitHubCliAdapter ghAdapter,
        IGitAdapter gitAdapter,
        ISshAdapter sshAdapter)
    {
        _settingsStore = settingsStore;
        _ghAdapter = ghAdapter;
        _gitAdapter = gitAdapter;
        _sshAdapter = sshAdapter;
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        _currentSettings = await _settingsStore.LoadAsync(cancellationToken);
        SelectedTheme = AvailableThemes.Contains(_currentSettings.Theme) ? _currentSettings.Theme : "System";
        AutoSwitchOnRepositorySelect = _currentSettings.AutoSwitchOnRepositorySelect;
        SyncGitIdentityOnSwitch = _currentSettings.SyncGitIdentityOnSwitch;
        MinimizeToTrayOnClose = _currentSettings.MinimizeToTrayOnClose;
        RepositoryScanMaxDepth = Math.Clamp(_currentSettings.RepositoryScanMaxDepth, 1, 10);

        await CheckToolsAsync(cancellationToken);
    }

    [RelayCommand]
    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        // Reload latest settings first so scan roots/rules/profiles written by other views are preserved.
        var latest = await _settingsStore.LoadAsync(cancellationToken);
        var updated = latest with
        {
            Theme = SelectedTheme,
            AutoSwitchOnRepositorySelect = AutoSwitchOnRepositorySelect,
            SyncGitIdentityOnSwitch = SyncGitIdentityOnSwitch,
            MinimizeToTrayOnClose = MinimizeToTrayOnClose,
            RepositoryScanMaxDepth = Math.Clamp(RepositoryScanMaxDepth, 1, 10)
        };

        await _settingsStore.SaveAsync(updated, cancellationToken);
        _currentSettings = updated;
        FeedbackMessage = "Einstellungen erfolgreich gespeichert.";
        SettingsSaved?.Invoke(this, updated);
    }

    [RelayCommand]
    public async Task CheckToolsAsync(CancellationToken cancellationToken = default)
    {
        var ghTask = _ghAdapter.CheckAvailabilityAsync(cancellationToken);
        var gitTask = _gitAdapter.CheckAvailabilityAsync(cancellationToken);
        var sshTask = _sshAdapter.CheckAvailabilityAsync(cancellationToken);

        await Task.WhenAll(ghTask, gitTask, sshTask);

        var gh = ghTask.Result;
        var git = gitTask.Result;
        var ssh = sshTask.Result;

        ToolChecks.Clear();
        ToolChecks.Add(new ToolCheckItem(
            "GitHub CLI (gh)",
            gh.IsInstalled && gh.SupportsAccountSwitch,
            gh.IsInstalled ? (gh.SupportsAccountSwitch ? "Bereit" : "Update empfohlen") : "Fehlt",
            gh.ErrorMessage ?? $"Version {gh.Version} (gh auth switch unterstützt)"));

        ToolChecks.Add(new ToolCheckItem(
            "Git CLI (git)",
            git.IsInstalled,
            git.IsInstalled ? "Bereit" : "Fehlt",
            git.ErrorMessage ?? $"Version {git.Version ?? "erkannt"}"));

        ToolChecks.Add(new ToolCheckItem(
            "OpenSSH (ssh)",
            ssh.IsInstalled,
            ssh.IsInstalled ? "Bereit" : "Fehlt",
            ssh.ErrorMessage ?? ssh.Version ?? "erkannt"));
    }
}
