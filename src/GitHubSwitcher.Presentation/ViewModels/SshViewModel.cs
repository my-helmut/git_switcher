using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class SshViewModel : ViewModelBase
{
    private readonly SshDiagnosticsService _sshDiagnosticsService;
    private IReadOnlyList<LocalRepository>? _knownRepositories;

    public ObservableCollection<SshKeyInfo> Keys { get; } = [];
    public ObservableCollection<SshHostConfig> HostConfigs { get; } = [];
    public ObservableCollection<SshDiagnostic> Diagnostics { get; } = [];
    public ObservableCollection<string> TestableHosts { get; } = ["github.com"];

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isSshAvailable = true;

    [ObservableProperty]
    private string? _sshVersionText;

    [ObservableProperty]
    private string _selectedTestHost = "github.com";

    [ObservableProperty]
    private string _statusMessage = "Lade SSH-Konfiguration...";

    [ObservableProperty]
    private string? _connectionTestSummary;

    [ObservableProperty]
    private string? _connectionTestRawOutput;

    [ObservableProperty]
    private bool _hasConnectionTestResult;

    public SshViewModel(SshDiagnosticsService sshDiagnosticsService)
    {
        _sshDiagnosticsService = sshDiagnosticsService;
    }

    public void UpdateKnownRepositories(IReadOnlyList<LocalRepository> repositories)
    {
        _knownRepositories = repositories;
    }

    [RelayCommand]
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Analysiere ~/.ssh Keys und Konfiguration...";

        try
        {
            var snapshot = await _sshDiagnosticsService.AnalyzeAsync(_knownRepositories, cancellationToken);

            IsSshAvailable = snapshot.SshAvailability.IsInstalled;
            SshVersionText = snapshot.SshAvailability.Version;

            Keys.Clear();
            foreach (var key in snapshot.Keys)
            {
                Keys.Add(key);
            }

            HostConfigs.Clear();
            TestableHosts.Clear();
            TestableHosts.Add("github.com");

            foreach (var host in snapshot.HostConfigs)
            {
                HostConfigs.Add(host);
                if ((string.Equals(host.HostName, "github.com", StringComparison.OrdinalIgnoreCase) ||
                     host.HostAlias.Contains("github", StringComparison.OrdinalIgnoreCase)) &&
                    !TestableHosts.Contains(host.HostAlias, StringComparer.OrdinalIgnoreCase))
                {
                    TestableHosts.Add(host.HostAlias);
                }
            }

            if (!TestableHosts.Contains(SelectedTestHost, StringComparer.OrdinalIgnoreCase))
            {
                SelectedTestHost = TestableHosts[0];
            }

            Diagnostics.Clear();
            foreach (var diag in snapshot.Diagnostics)
            {
                Diagnostics.Add(diag);
            }

            StatusMessage = $"{Keys.Count} SSH-Key(s), {HostConfigs.Count} Host-Einträge und {Diagnostics.Count} Diagnose-Hinweise gefunden.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        var target = string.IsNullOrWhiteSpace(SelectedTestHost) ? "github.com" : SelectedTestHost.Trim();
        IsBusy = true;
        StatusMessage = $"Teste SSH-Verbindung (ssh -T git@{target})...";

        try
        {
            var result = await _sshDiagnosticsService.TestConnectionAsync(target, cancellationToken);
            HasConnectionTestResult = true;
            ConnectionTestRawOutput = result.RawOutput;
            ConnectionTestSummary = result.IsAuthenticated
                ? $"Erfolgreich authentifiziert an '{result.HostAlias}' als GitHub-User '{result.AuthenticatedUsername}'."
                : $"Verbindung zu '{result.HostAlias}' nicht authentifiziert.";
            StatusMessage = ConnectionTestSummary;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
