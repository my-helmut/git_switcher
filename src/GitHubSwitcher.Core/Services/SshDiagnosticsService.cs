using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Services;

public sealed record SshOverviewSnapshot(
    ToolAvailability SshAvailability,
    IReadOnlyList<SshKeyInfo> Keys,
    IReadOnlyList<SshHostConfig> HostConfigs,
    IReadOnlyList<SshDiagnostic> Diagnostics);

public sealed class SshDiagnosticsService
{
    private readonly ISshAdapter _sshAdapter;
    private readonly ISettingsStore _settingsStore;

    public SshDiagnosticsService(ISshAdapter sshAdapter, ISettingsStore settingsStore)
    {
        _sshAdapter = sshAdapter;
        _settingsStore = settingsStore;
    }

    public async Task<SshOverviewSnapshot> AnalyzeAsync(
        IReadOnlyList<LocalRepository>? repositories = null,
        CancellationToken cancellationToken = default)
    {
        var availability = await _sshAdapter.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        var keys = await _sshAdapter.GetKeysAsync(cancellationToken).ConfigureAwait(false);
        var hosts = await _sshAdapter.GetHostConfigsAsync(cancellationToken).ConfigureAwait(false);
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);

        var diagnostics = EvaluateDiagnostics(availability, keys, hosts, settings.AccountProfiles, repositories);
        return new SshOverviewSnapshot(availability, keys, hosts, diagnostics);
    }

    public Task<SshConnectionTestResult> TestConnectionAsync(
        string hostAlias = "github.com",
        CancellationToken cancellationToken = default)
    {
        var target = string.IsNullOrWhiteSpace(hostAlias) ? "github.com" : hostAlias.Trim();
        return _sshAdapter.TestConnectionAsync(target, cancellationToken);
    }

    public static IReadOnlyList<SshDiagnostic> EvaluateDiagnostics(
        ToolAvailability availability,
        IReadOnlyList<SshKeyInfo> keys,
        IReadOnlyList<SshHostConfig> hosts,
        IReadOnlyList<AccountProfileSettings> accountProfiles,
        IReadOnlyList<LocalRepository>? repositories = null)
    {
        var diagnostics = new List<SshDiagnostic>();

        if (!availability.IsInstalled)
        {
            diagnostics.Add(new SshDiagnostic(
                SshDiagnosticSeverity.Error,
                "SSH_MISSING",
                availability.ErrorMessage ?? "OpenSSH (ssh) wurde nicht im PATH gefunden."));
        }

        if (keys.Count == 0)
        {
            diagnostics.Add(new SshDiagnostic(
                SshDiagnosticSeverity.Info,
                "SSH_NO_KEYS",
                "Keine öffentlichen SSH-Schlüssel (*.pub) im ~/.ssh-Verzeichnis gefunden."));
        }

        foreach (var key in keys)
        {
            if (!key.HasPrivateKey)
            {
                diagnostics.Add(new SshDiagnostic(
                    SshDiagnosticSeverity.Warning,
                    "SSH_ORPHAN_PUBKEY",
                    $"Für den öffentlichen Schlüssel '{key.Name}' wurde kein passender privater Schlüssel gefunden.",
                    key.PublicKeyPath));
            }
        }

        var githubHosts = hosts
            .Where(h => string.Equals(h.HostName, "github.com", StringComparison.OrdinalIgnoreCase)
                     || h.HostAlias.Contains("github", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (githubHosts.Count > 1)
        {
            foreach (var host in githubHosts.Where(h => !h.IdentitiesOnly))
            {
                diagnostics.Add(new SshDiagnostic(
                    SshDiagnosticSeverity.Warning,
                    "SSH_IDENTITIES_ONLY_MISSING",
                    $"Host '{host.HostAlias}' hat kein 'IdentitiesOnly yes'. Bei mehreren GitHub-Accounts kann ssh dadurch den falschen Schlüssel senden.",
                    host.HostAlias));
            }
        }

        foreach (var host in githubHosts)
        {
            if (!string.IsNullOrWhiteSpace(host.IdentityFile))
            {
                var expanded = ExpandHome(host.IdentityFile);
                if (!File.Exists(expanded))
                {
                    diagnostics.Add(new SshDiagnostic(
                        SshDiagnosticSeverity.Error,
                        "SSH_IDENTITY_FILE_MISSING",
                        $"IdentityFile '{host.IdentityFile}' für Host '{host.HostAlias}' existiert nicht.",
                        host.HostAlias));
                }
            }
        }

        var configuredAliases = new HashSet<string>(hosts.Select(h => h.HostAlias), StringComparer.OrdinalIgnoreCase);

        foreach (var profile in accountProfiles.Where(p => !string.IsNullOrWhiteSpace(p.SshHostAlias)))
        {
            if (!configuredAliases.Contains(profile.SshHostAlias!))
            {
                diagnostics.Add(new SshDiagnostic(
                    SshDiagnosticSeverity.Warning,
                    "SSH_PROFILE_ALIAS_UNDEFINED",
                    $"Account '{profile.Username}' verweist auf SSH-Alias '{profile.SshHostAlias}', der nicht in ~/.ssh/config definiert ist.",
                    profile.SshHostAlias));
            }
        }

        if (repositories is not null)
        {
            foreach (var repo in repositories)
            {
                if (!string.IsNullOrWhiteSpace(repo.RemoteHostAlias) &&
                    !string.Equals(repo.RemoteHostAlias, "github.com", StringComparison.OrdinalIgnoreCase) &&
                    !configuredAliases.Contains(repo.RemoteHostAlias))
                {
                    diagnostics.Add(new SshDiagnostic(
                        SshDiagnosticSeverity.Warning,
                        "SSH_REPO_ALIAS_UNDEFINED",
                        $"Repository '{repo.Name}' verwendet SSH-Host-Alias '{repo.RemoteHostAlias}', der nicht in ~/.ssh/config gefunden wurde.",
                        repo.Path));
                }
            }
        }

        if (diagnostics.Count == 0)
        {
            diagnostics.Add(new SshDiagnostic(
                SshDiagnosticSeverity.Info,
                "SSH_OK",
                "Keine offensichtlichen SSH-Fehlkonfigurationen erkannt."));
        }

        return diagnostics;
    }

    private static string ExpandHome(string path)
    {
        var trimmed = path.Trim().Trim('"');
        if (trimmed.StartsWith("~/", StringComparison.Ordinal) ||
            trimmed.StartsWith("~\\", StringComparison.Ordinal))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, trimmed[2..]);
        }

        return trimmed;
    }
}
