using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Infrastructure.Ssh;

public sealed class SshAdapter : ISshAdapter
{
    private const string SshExecutable = "ssh";

    private readonly IProcessRunner _processRunner;
    private readonly ILogger<SshAdapter> _logger;
    private readonly string _sshDirectory;

    public SshAdapter(
        IProcessRunner processRunner,
        ILogger<SshAdapter> logger,
        string? customSshDirectory = null)
    {
        _processRunner = processRunner;
        _logger = logger;
        _sshDirectory = string.IsNullOrWhiteSpace(customSshDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh")
            : customSshDirectory;
    }

    public async Task<ToolAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(SshExecutable, ["-V"], Timeout: TimeSpan.FromSeconds(10)),
            cancellationToken).ConfigureAwait(false);

        if (result.ExecutableNotFound)
        {
            return new ToolAvailability(
                "ssh",
                IsInstalled: false,
                Version: null,
                ErrorMessage: "OpenSSH (ssh) wurde nicht im PATH gefunden.");
        }

        // OpenSSH writes its version banner to stderr.
        var versionLine = (!string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardError : result.StandardOutput)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Trim();

        return new ToolAvailability("ssh", !string.IsNullOrWhiteSpace(versionLine) || result.IsSuccess, versionLine);
    }

    public async Task<IReadOnlyList<SshKeyInfo>> GetKeysAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_sshDirectory))
        {
            return [];
        }

        var keys = new List<SshKeyInfo>();
        string[] pubFiles;
        try
        {
            pubFiles = Directory.GetFiles(_sshDirectory, "*.pub", SearchOption.TopDirectoryOnly);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            _logger.LogWarning(ex, "Could not enumerate SSH public keys in '{Directory}'.", _sshDirectory);
            return [];
        }

        foreach (var pubPath in pubFiles.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var content = await File.ReadAllTextAsync(pubPath, cancellationToken).ConfigureAwait(false);
                var (keyType, comment) = SshConfigParser.ParsePublicKeyLine(content);
                var privatePath = pubPath[..^4]; // strip ".pub"
                var hasPrivate = File.Exists(privatePath);
                var name = Path.GetFileNameWithoutExtension(pubPath);

                keys.Add(new SshKeyInfo(
                    Name: name,
                    PublicKeyPath: pubPath,
                    PrivateKeyPath: hasPrivate ? privatePath : null,
                    HasPrivateKey: hasPrivate,
                    KeyType: keyType,
                    Comment: comment));
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                _logger.LogDebug(ex, "Skipping unreadable SSH public key '{Path}'.", pubPath);
            }
        }

        return keys;
    }

    public async Task<IReadOnlyList<SshHostConfig>> GetHostConfigsAsync(CancellationToken cancellationToken = default)
    {
        var configPath = Path.Combine(_sshDirectory, "config");
        if (!File.Exists(configPath))
        {
            return [];
        }

        try
        {
            var content = await File.ReadAllTextAsync(configPath, cancellationToken).ConfigureAwait(false);
            return SshConfigParser.ParseConfig(content);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            _logger.LogWarning(ex, "Could not read SSH config file '{Path}'.", configPath);
            return [];
        }
    }

    public async Task<SshConnectionTestResult> TestConnectionAsync(
        string hostAlias = "github.com",
        CancellationToken cancellationToken = default)
    {
        var target = hostAlias.Contains('@', StringComparison.Ordinal)
            ? hostAlias
            : $"git@{hostAlias}";

        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(
                SshExecutable,
                [
                    "-T",
                    "-o", "BatchMode=yes",
                    "-o", "ConnectTimeout=8",
                    "-o", "StrictHostKeyChecking=accept-new",
                    target
                ],
                Timeout: TimeSpan.FromSeconds(15)),
            cancellationToken).ConfigureAwait(false);

        if (result.ExecutableNotFound)
        {
            return new SshConnectionTestResult(
                hostAlias,
                IsAuthenticated: false,
                AuthenticatedUsername: null,
                RawOutput: "OpenSSH (ssh) wurde nicht im PATH gefunden.");
        }

        var combined = string.Join(
            Environment.NewLine,
            new[] { result.StandardOutput.Trim(), result.StandardError.Trim() }
                .Where(s => !string.IsNullOrWhiteSpace(s)));

        return SshConfigParser.ParseConnectionTestOutput(hostAlias, combined);
    }
}
