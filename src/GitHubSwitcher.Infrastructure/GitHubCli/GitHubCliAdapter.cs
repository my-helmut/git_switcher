using System.Text;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Infrastructure.GitHubCli;

public sealed class GitHubCliAdapter : IGitHubCliAdapter
{
    private const string GhExecutable = "gh";
    private const string DefaultDeviceUrl = "https://github.com/login/device";

    private readonly IProcessRunner _processRunner;
    private readonly ILogger<GitHubCliAdapter> _logger;

    public GitHubCliAdapter(IProcessRunner processRunner, ILogger<GitHubCliAdapter> logger)
    {
        _processRunner = processRunner;
        _logger = logger;
    }

    public async Task<GitHubCliAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(GhExecutable, ["--version"], Timeout: TimeSpan.FromSeconds(10)),
            cancellationToken).ConfigureAwait(false);

        if (result.ExecutableNotFound)
        {
            return new GitHubCliAvailability(
                IsInstalled: false,
                Version: null,
                SupportsAccountSwitch: false,
                ErrorMessage: "GitHub CLI (gh) wurde nicht im PATH gefunden. Bitte installiere gh (https://cli.github.com).");
        }

        var combined = CombineOutputs(result);
        var (version, supportsSwitch) = GhAuthStatusParser.ParseVersion(combined);

        if (!result.IsSuccess && version is null)
        {
            return new GitHubCliAvailability(
                IsInstalled: false,
                Version: null,
                SupportsAccountSwitch: false,
                ErrorMessage: string.IsNullOrWhiteSpace(combined)
                    ? "GitHub CLI (gh) konnte nicht ausgeführt werden."
                    : combined.Trim());
        }

        string? warning = supportsSwitch
            ? null
            : $"Installierte gh-Version ({version ?? "unbekannt"}) unterstützt 'gh auth switch' ggf. nicht. Empfohlen: gh >= 2.40.0.";

        return new GitHubCliAvailability(
            IsInstalled: true,
            Version: version,
            SupportsAccountSwitch: supportsSwitch,
            ErrorMessage: warning);
    }

    public async Task<IReadOnlyList<GitHubAccount>> GetAccountsAsync(CancellationToken cancellationToken = default)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(GhExecutable, ["auth", "status"], Timeout: TimeSpan.FromSeconds(15)),
            cancellationToken).ConfigureAwait(false);

        if (result.ExecutableNotFound)
        {
            return [];
        }

        var combined = CombineOutputs(result);
        return GhAuthStatusParser.ParseAccounts(combined);
    }

    public async Task<GitHubOperationResult> SwitchAccountAsync(
        string username,
        string host = "github.com",
        CancellationToken cancellationToken = default)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GhExecutable,
                ["auth", "switch", "--hostname", host, "--user", username],
                Timeout: TimeSpan.FromSeconds(15)),
            cancellationToken).ConfigureAwait(false);

        if (result.IsSuccess)
        {
            return GitHubOperationResult.Ok($"Aktiver Account auf '{username}' ({host}) umgeschaltet.");
        }

        var detail = CombineOutputs(result).Trim();
        _logger.LogWarning("gh auth switch failed for {Username}: {Detail}", username, detail);
        return GitHubOperationResult.Fail(
            $"Account-Wechsel auf '{username}' fehlgeschlagen.",
            string.IsNullOrWhiteSpace(detail) ? $"Exit-Code {result.ExitCode}" : detail);
    }

    public async Task<GitHubOperationResult> LogoutAccountAsync(
        string username,
        string host = "github.com",
        CancellationToken cancellationToken = default)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GhExecutable,
                ["auth", "logout", "--hostname", host, "--user", username],
                Timeout: TimeSpan.FromSeconds(15)),
            cancellationToken).ConfigureAwait(false);

        if (result.IsSuccess)
        {
            return GitHubOperationResult.Ok($"Account '{username}' ({host}) abgemeldet.");
        }

        var detail = CombineOutputs(result).Trim();
        _logger.LogWarning("gh auth logout failed for {Username}: {Detail}", username, detail);
        return GitHubOperationResult.Fail(
            $"Abmeldung von '{username}' fehlgeschlagen.",
            string.IsNullOrWhiteSpace(detail) ? $"Exit-Code {result.ExitCode}" : detail);
    }

    public async Task<GitHubOperationResult> LoginWithOAuthAsync(
        string host = "github.com",
        string gitProtocol = "https",
        IProgress<GitHubOAuthLoginUpdate>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedProtocol = string.Equals(gitProtocol, "ssh", StringComparison.OrdinalIgnoreCase)
            ? "ssh"
            : "https";

        progress?.Report(new GitHubOAuthLoginUpdate(
            GitHubOAuthStage.Starting,
            Message: $"Starte 'gh auth login' für {host} ({normalizedProtocol})..."));

        var env = new Dictionary<string, string?>
        {
            // Prevent gh from spawning a second browser window automatically;
            // Avalonia displays the code & offers an explicit browser button.
            ["GH_BROWSER"] = string.Empty
        };

        var request = new ProcessRunRequest(
            GhExecutable,
            ["auth", "login", "--hostname", host, "--git-protocol", normalizedProtocol, "--web"],
            EnvironmentVariables: env);

        IInteractiveProcess process;
        try
        {
            process = await _processRunner.StartInteractiveAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not start interactive gh auth login process.");
            progress?.Report(new GitHubOAuthLoginUpdate(GitHubOAuthStage.Failed, Message: ex.Message));
            return GitHubOperationResult.Fail("GitHub CLI konnte für OAuth-Login nicht gestartet werden.", ex.Message);
        }

        await using (process.ConfigureAwait(false))
        {
            var outputLog = new StringBuilder();
            string? detectedCode = null;
            string detectedUrl = host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                ? DefaultDeviceUrl
                : $"https://{host}/login/device";
            var enterSent = 0;

            void HandleLine(string rawLine)
            {
                var line = GhAuthStatusParser.StripAnsi(rawLine).Trim();
                if (string.IsNullOrWhiteSpace(line))
                {
                    return;
                }

                lock (outputLog)
                {
                    outputLog.AppendLine(line);
                }

                var code = GhAuthStatusParser.TryExtractOneTimeCode(line);
                if (!string.IsNullOrWhiteSpace(code))
                {
                    detectedCode = code;
                }

                var url = GhAuthStatusParser.TryExtractVerificationUrl(line);
                if (!string.IsNullOrWhiteSpace(url))
                {
                    detectedUrl = url;
                }

                if (detectedCode is not null)
                {
                    progress?.Report(new GitHubOAuthLoginUpdate(
                        GitHubOAuthStage.WaitingForUserAuthorization,
                        OneTimeCode: detectedCode,
                        VerificationUrl: detectedUrl,
                        Message: line));
                }
                else
                {
                    progress?.Report(new GitHubOAuthLoginUpdate(
                        GitHubOAuthStage.Starting,
                        Message: line));
                }

                // Advance gh's "Press Enter to open ... in your browser" prompt so polling begins.
                if (line.Contains("Press Enter", StringComparison.OrdinalIgnoreCase) &&
                    Interlocked.Exchange(ref enterSent, 1) == 0)
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await process.WriteLineAsync(string.Empty, cancellationToken).ConfigureAwait(false);
                        }
                        catch
                        {
                            // Process may have exited or been cancelled concurrently.
                        }
                    }, CancellationToken.None);
                }
            }

            process.OutputReceived += (_, line) => HandleLine(line);
            process.ErrorReceived += (_, line) => HandleLine(line);

            using var cancelRegistration = cancellationToken.Register(() => process.Kill());

            try
            {
                var exitCode = await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                if (exitCode == 0)
                {
                    progress?.Report(new GitHubOAuthLoginUpdate(
                        GitHubOAuthStage.Completed,
                        OneTimeCode: detectedCode,
                        VerificationUrl: detectedUrl,
                        Message: "GitHub-Anmeldung erfolgreich abgeschlossen."));

                    return GitHubOperationResult.Ok("Neuer GitHub-Account erfolgreich über OAuth angemeldet.");
                }

                var logText = outputLog.ToString().Trim();
                progress?.Report(new GitHubOAuthLoginUpdate(
                    GitHubOAuthStage.Failed,
                    OneTimeCode: detectedCode,
                    VerificationUrl: detectedUrl,
                    Message: string.IsNullOrWhiteSpace(logText) ? $"gh auth login endete mit Code {exitCode}." : logText));

                return GitHubOperationResult.Fail("OAuth-Anmeldung fehlgeschlagen.", logText);
            }
            catch (OperationCanceledException)
            {
                process.Kill();
                progress?.Report(new GitHubOAuthLoginUpdate(
                    GitHubOAuthStage.Cancelled,
                    Message: "OAuth-Anmeldung abgebrochen."));
                return GitHubOperationResult.Fail("OAuth-Anmeldung wurde abgebrochen.");
            }
        }
    }

    private static string CombineOutputs(ProcessRunResult result)
    {
        if (string.IsNullOrWhiteSpace(result.StandardError))
        {
            return result.StandardOutput;
        }

        if (string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return result.StandardError;
        }

        return $"{result.StandardOutput}{Environment.NewLine}{result.StandardError}";
    }
}
