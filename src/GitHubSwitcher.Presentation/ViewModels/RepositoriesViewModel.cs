using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;
using GitHubSwitcher.Presentation.Abstractions;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class RepositoriesViewModel : ViewModelBase
{
    private readonly ISettingsStore _settingsStore;
    private readonly RepositoryDiscoveryService _discoveryService;
    private readonly RepositoryAssignmentService _assignmentService;
    private readonly AccountManagementService _accountService;
    private readonly IBrowserLauncher _browserLauncher;
    private readonly IDialogService _dialogService;

    private List<LocalRepository> _discoveredRepositories = [];
    private List<RepositoryItemViewModel> _allItems = [];

    public IReadOnlyList<LocalRepository> DiscoveredRepositories => _discoveredRepositories;

    public ObservableCollection<string> ScanRoots { get; } = [];
    public ObservableCollection<RepositoryItemViewModel> FilteredRepositories { get; } = [];

    [ObservableProperty]
    private RepositoryItemViewModel? _selectedRepository;

    [ObservableProperty]
    private string _newScanRootPath = string.Empty;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _showOnlyMismatches;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = "Füge mindestens einen Scan-Ordner hinzu und starte die Repository-Erkennung.";

    [ObservableProperty]
    private bool _hasNoRepositories = true;

    public event EventHandler? RepositoriesDiscovered;

    public RepositoriesViewModel(
        ISettingsStore settingsStore,
        RepositoryDiscoveryService discoveryService,
        RepositoryAssignmentService assignmentService,
        AccountManagementService accountService,
        IBrowserLauncher browserLauncher,
        IDialogService dialogService)
    {
        _settingsStore = settingsStore;
        _discoveryService = discoveryService;
        _assignmentService = assignmentService;
        _accountService = accountService;
        _browserLauncher = browserLauncher;
        _dialogService = dialogService;
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnShowOnlyMismatchesChanged(bool value) => ApplyFilter();

    partial void OnSelectedRepositoryChanged(RepositoryItemViewModel? value)
    {
        if (value is null || !value.IsAccountMismatch)
        {
            return;
        }

        _ = HandleRepositorySelectedAsync(value);
    }

    public async Task LoadScanRootsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.LoadAsync(cancellationToken);
        ScanRoots.Clear();
        foreach (var root in settings.RepositoryScanRoots)
        {
            ScanRoots.Add(root);
        }
    }

    [RelayCommand]
    public async Task BrowseAndAddScanRootAsync()
    {
        var picked = await _dialogService.PickFolderAsync("Repository-Wurzelverzeichnis auswählen");
        if (!string.IsNullOrWhiteSpace(picked))
        {
            await AddScanRootInternalAsync(picked);
        }
    }

    [RelayCommand]
    public async Task AddScanRootAsync()
    {
        if (string.IsNullOrWhiteSpace(NewScanRootPath))
        {
            return;
        }

        var path = NewScanRootPath.Trim();
        NewScanRootPath = string.Empty;
        await AddScanRootInternalAsync(path);
    }

    [RelayCommand]
    public async Task RemoveScanRootAsync(string? rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return;
        }

        var settings = await _settingsStore.LoadAsync();
        var updatedRoots = settings.RepositoryScanRoots
            .Where(r => !string.Equals(r, rootPath, StringComparison.OrdinalIgnoreCase))
            .ToList();

        await _settingsStore.SaveAsync(settings with { RepositoryScanRoots = updatedRoots });
        ScanRoots.Remove(rootPath);
        StatusMessage = $"Scan-Ordner '{rootPath}' entfernt.";
    }

    [RelayCommand]
    public async Task ScanAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var settings = await _settingsStore.LoadAsync(cancellationToken);
            if (settings.RepositoryScanRoots.Count == 0)
            {
                _discoveredRepositories = [];
                _allItems = [];
                ApplyFilter();
                StatusMessage = "Keine Scan-Ordner konfiguriert.";
                return;
            }

            StatusMessage = "Scanne konfigurierte Verzeichnisse nach Git-Repositories...";
            var progress = new Progress<string>(msg => StatusMessage = msg);
            var discovered = await _discoveryService.DiscoverAsync(
                settings.RepositoryScanRoots,
                settings.RepositoryScanMaxDepth,
                progress,
                cancellationToken);

            _discoveredRepositories = discovered.ToList();
            await ReevaluateAssignmentsAsync(cancellationToken);
            RepositoriesDiscovered?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ReevaluateAssignmentsAsync(CancellationToken cancellationToken = default)
    {
        var resolved = await _assignmentService.ResolveAssignmentsAsync(_discoveredRepositories, cancellationToken);
        var accountNames = _accountService.CachedAccounts
            .Select(a => a.Username)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(u => u, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _allItems = resolved
            .Select(r => new RepositoryItemViewModel(
                r,
                accountNames,
                HandleExplicitAssignmentChangedAsync,
                SwitchToRepositoryAccountAsync,
                SyncRepositoryGitIdentityAsync,
                OpenRepositoryInBrowserAsync))
            .ToList();

        ApplyFilter();

        var mismatchCount = _allItems.Count(i => i.IsAccountMismatch);
        StatusMessage = _allItems.Count == 0
            ? "Keine Git-Repositories gefunden."
            : mismatchCount > 0
                ? $"{_allItems.Count} Repository(s) gefunden ({mismatchCount} mit abweichendem Account)."
                : $"{_allItems.Count} Repository(s) gefunden.";
    }

    private async Task AddScanRootInternalAsync(string path)
    {
        var settings = await _settingsStore.LoadAsync();
        if (settings.RepositoryScanRoots.Any(r => string.Equals(r, path, StringComparison.OrdinalIgnoreCase)))
        {
            StatusMessage = $"Ordner '{path}' ist bereits als Scan-Ordner eingetragen.";
            return;
        }

        var updatedRoots = settings.RepositoryScanRoots.Append(path).ToList();
        await _settingsStore.SaveAsync(settings with { RepositoryScanRoots = updatedRoots });
        ScanRoots.Add(path);
        StatusMessage = $"Scan-Ordner '{path}' hinzugefügt.";

        await ScanAsync();
    }

    private async Task HandleRepositorySelectedAsync(RepositoryItemViewModel item)
    {
        var settings = await _settingsStore.LoadAsync();
        if (!settings.AutoSwitchOnRepositorySelect)
        {
            return;
        }

        await SwitchToRepositoryAccountAsync(item);
    }

    private async Task HandleExplicitAssignmentChangedAsync(RepositoryItemViewModel item, string? accountUsername)
    {
        await _assignmentService.SetExplicitAssignmentAsync(item.Path, accountUsername);
        StatusMessage = string.IsNullOrWhiteSpace(accountUsername)
            ? $"Explizite Zuordnung für '{item.Name}' entfernt."
            : $"Repository '{item.Name}' dem Account '{accountUsername}' zugeordnet.";
        await ReevaluateAssignmentsAsync();
    }

    private async Task SwitchToRepositoryAccountAsync(RepositoryItemViewModel item)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _assignmentService.SwitchToRepositoryAccountAsync(item.Resolved);
            StatusMessage = result.IsSuccess
                ? result.Message ?? $"Account auf '{item.AssignedAccountUsername}' gewechselt."
                : $"{result.Message} {result.ErrorDetail}".Trim();
        }
        finally
        {
            IsBusy = false;
        }

        // Re-inspect repository if Git identity may have been updated
        await ScanAsync();
    }

    private async Task SyncRepositoryGitIdentityAsync(RepositoryItemViewModel item)
    {
        if (IsBusy || string.IsNullOrWhiteSpace(item.AssignedAccountUsername))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _assignmentService.SyncGitIdentityAsync(item.Path, item.AssignedAccountUsername);
            StatusMessage = result.IsSuccess
                ? result.Message ?? "Git-Identität aktualisiert."
                : $"{result.Message} {result.ErrorDetail}".Trim();
        }
        finally
        {
            IsBusy = false;
        }

        await ScanAsync();
    }

    private async Task OpenRepositoryInBrowserAsync(RepositoryItemViewModel item)
    {
        var webUrl = TryConvertRemoteToWebUrl(item.Repository.RemoteUrl);
        if (string.IsNullOrWhiteSpace(webUrl))
        {
            StatusMessage = $"Remote-URL von '{item.Name}' kann nicht als Web-URL geöffnet werden.";
            return;
        }

        AccountProfileSettings? profile = null;
        if (!string.IsNullOrWhiteSpace(item.AssignedAccountUsername))
        {
            profile = await _accountService.GetAccountProfileAsync(item.AssignedAccountUsername);
        }

        var opened = await _browserLauncher.OpenUrlAsync(webUrl, profile);
        StatusMessage = opened
            ? $"Repository {webUrl} im Browser geöffnet."
            : $"Konnte {webUrl} nicht im Browser öffnen.";
    }

    private void ApplyFilter()
    {
        FilteredRepositories.Clear();
        var query = SearchText.Trim();

        foreach (var item in _allItems)
        {
            if (ShowOnlyMismatches && !item.HasAnyMismatch)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(query) &&
                !item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !item.Path.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !(item.AssignedAccountUsername?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) &&
                !(item.Repository.CurrentBranch?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
            {
                continue;
            }

            FilteredRepositories.Add(item);
        }

        HasNoRepositories = FilteredRepositories.Count == 0;
    }

    private static string? TryConvertRemoteToWebUrl(string? remoteUrl)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return null;
        }

        var trimmed = remoteUrl.Trim();
        var scpMatch = Regex.Match(trimmed, @"^git@(?<host>[^:]+):(?<path>.+?)(?:\.git)?$", RegexOptions.IgnoreCase);
        if (scpMatch.Success)
        {
            var host = scpMatch.Groups["host"].Value;
            var path = scpMatch.Groups["path"].Value.TrimStart('/');
            var normalizedHost = host.Contains("github", StringComparison.OrdinalIgnoreCase) && !host.Contains('.')
                ? "github.com"
                : host;
            return $"https://{normalizedHost}/{path}";
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            var cleanPath = uri.AbsolutePath.Trim('/');
            if (cleanPath.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            {
                cleanPath = cleanPath[..^4];
            }

            return $"https://{uri.Host}/{cleanPath}";
        }

        return null;
    }
}
