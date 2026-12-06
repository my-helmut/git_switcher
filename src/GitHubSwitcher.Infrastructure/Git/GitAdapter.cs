using System.Text.RegularExpressions;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Infrastructure.Git;

public sealed partial class GitAdapter : IGitAdapter
{
    private const string GitExecutable = "git";

    private readonly IProcessRunner _processRunner;
    private readonly ILogger<GitAdapter> _logger;

    [GeneratedRegex(@"^git@(?<host>[^:]+):(?<path>.+?)(?:\.git)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ScpSshRemoteRegex();

    [GeneratedRegex(@"git\s+version\s+(?<ver>[^\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GitVersionRegex();

    public GitAdapter(IProcessRunner processRunner, ILogger<GitAdapter> logger)
    {
        _processRunner = processRunner;
        _logger = logger;
    }

    public async Task<ToolAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(GitExecutable, ["--version"], Timeout: TimeSpan.FromSeconds(10)),
            cancellationToken).ConfigureAwait(false);

        if (result.ExecutableNotFound)
        {
            return new ToolAvailability(
                "git",
                IsInstalled: false,
                Version: null,
                ErrorMessage: "Git CLI (git) wurde nicht im PATH gefunden.");
        }

        var match = GitVersionRegex().Match(result.StandardOutput);
        var version = match.Success ? match.Groups["ver"].Value.Trim() : result.StandardOutput.Trim();
        return new ToolAvailability("git", result.IsSuccess, string.IsNullOrWhiteSpace(version) ? null : version);
    }

    public async Task<LocalRepository?> InspectRepositoryAsync(
        string repositoryPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(repositoryPath) || !Directory.Exists(repositoryPath))
        {
            return null;
        }

        var remoteUrl = await GetRemoteUrlAsync(repositoryPath, cancellationToken).ConfigureAwait(false);
        var branch = await GetCurrentBranchAsync(repositoryPath, cancellationToken).ConfigureAwait(false);
        var userName = await GetGitConfigValueAsync(repositoryPath, "user.name", cancellationToken).ConfigureAwait(false);
        var userEmail = await GetGitConfigValueAsync(repositoryPath, "user.email", cancellationToken).ConfigureAwait(false);

        var (isGitHub, hostAlias) = AnalyzeRemoteUrl(remoteUrl);
        var name = Path.GetFileName(repositoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        return new LocalRepository(
            Name: string.IsNullOrWhiteSpace(name) ? repositoryPath : name,
            Path: Path.GetFullPath(repositoryPath),
            RemoteUrl: remoteUrl,
            CurrentBranch: branch,
            GitUserName: userName,
            GitUserEmail: userEmail,
            IsGitHubRemote: isGitHub,
            RemoteHostAlias: hostAlias);
    }

    public async Task<GitHubOperationResult> SetLocalIdentityAsync(
        string repositoryPath,
        string? userName,
        string? userEmail,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(repositoryPath) || !Directory.Exists(repositoryPath))
        {
            return GitHubOperationResult.Fail("Repository-Verzeichnis existiert nicht.");
        }

        return await SetIdentityAsync(
            scope: "--local",
            scopeLabel: "Lokale",
            workingDirectory: repositoryPath,
            userName,
            userEmail,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<GitHubOperationResult> SetGlobalIdentityAsync(
        string? userName,
        string? userEmail,
        CancellationToken cancellationToken = default)
    {
        return await SetIdentityAsync(
            scope: "--global",
            scopeLabel: "Globale",
            workingDirectory: null,
            userName,
            userEmail,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<GitIdentity> GetGlobalIdentityAsync(CancellationToken cancellationToken = default)
    {
        var userName = await GetGlobalConfigValueAsync("user.name", cancellationToken).ConfigureAwait(false);
        var userEmail = await GetGlobalConfigValueAsync("user.email", cancellationToken).ConfigureAwait(false);
        return new GitIdentity(userName, userEmail);
    }

    private async Task<GitHubOperationResult> SetIdentityAsync(
        string scope,
        string scopeLabel,
        string? workingDirectory,
        string? userName,
        string? userEmail,
        CancellationToken cancellationToken)
    {
        var updatedFields = new List<string>();

        if (!string.IsNullOrWhiteSpace(userName))
        {
            var res = await _processRunner.RunAsync(
                new ProcessRunRequest(
                    GitExecutable,
                    ["config", scope, "user.name", userName.Trim()],
                    WorkingDirectory: workingDirectory,
                    Timeout: TimeSpan.FromSeconds(10)),
                cancellationToken).ConfigureAwait(false);

            if (!res.IsSuccess)
            {
                _logger.LogWarning(
                    "Failed to set git user.name ({Scope}) in '{Path}': {Error}",
                    scope,
                    workingDirectory ?? "<global>",
                    res.StandardError);
                return GitHubOperationResult.Fail("git config user.name fehlgeschlagen.", res.StandardError.Trim());
            }

            updatedFields.Add($"user.name='{userName.Trim()}'");
        }

        if (!string.IsNullOrWhiteSpace(userEmail))
        {
            var res = await _processRunner.RunAsync(
                new ProcessRunRequest(
                    GitExecutable,
                    ["config", scope, "user.email", userEmail.Trim()],
                    WorkingDirectory: workingDirectory,
                    Timeout: TimeSpan.FromSeconds(10)),
                cancellationToken).ConfigureAwait(false);

            if (!res.IsSuccess)
            {
                _logger.LogWarning(
                    "Failed to set git user.email ({Scope}) in '{Path}': {Error}",
                    scope,
                    workingDirectory ?? "<global>",
                    res.StandardError);
                return GitHubOperationResult.Fail("git config user.email fehlgeschlagen.", res.StandardError.Trim());
            }

            updatedFields.Add($"user.email='{userEmail.Trim()}'");
        }

        if (updatedFields.Count == 0)
        {
            return GitHubOperationResult.Fail("Weder user.name noch user.email waren angegeben.");
        }

        return GitHubOperationResult.Ok(
            $"{scopeLabel} Git-Identität aktualisiert ({string.Join(", ", updatedFields)}).");
    }

    private async Task<string?> GetGlobalConfigValueAsync(string configKey, CancellationToken cancellationToken)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GitExecutable,
                ["config", "--global", configKey],
                Timeout: TimeSpan.FromSeconds(5)),
            cancellationToken).ConfigureAwait(false);

        return result.IsSuccess && !string.IsNullOrWhiteSpace(result.StandardOutput)
            ? result.StandardOutput.Trim()
            : null;
    }

    public static (bool IsGitHubRemote, string? RemoteHostAlias) AnalyzeRemoteUrl(string? remoteUrl)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return (false, null);
        }

        var trimmed = remoteUrl.Trim();

        // SCP-style SSH remote: git@github.com:owner/repo.git or git@github-work:owner/repo.git
        var scpMatch = ScpSshRemoteRegex().Match(trimmed);
        if (scpMatch.Success)
        {
            var host = scpMatch.Groups["host"].Value;
            var isGitHub = host.Contains("github", StringComparison.OrdinalIgnoreCase);
            return (isGitHub, host);
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            var host = uri.Host;
            var isGitHub = host.Contains("github", StringComparison.OrdinalIgnoreCase);
            var isSshScheme = string.Equals(uri.Scheme, "ssh", StringComparison.OrdinalIgnoreCase);
            return (isGitHub, isSshScheme ? host : null);
        }

        return (false, null);
    }

    public static string? TryConvertRemoteToWebUrl(string? remoteUrl)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return null;
        }

        var trimmed = remoteUrl.Trim();
        var scpMatch = ScpSshRemoteRegex().Match(trimmed);
        if (scpMatch.Success)
        {
            var host = scpMatch.Groups["host"].Value;
            var path = scpMatch.Groups["path"].Value.TrimStart('/');
            var normalizedHost = host.Contains("github", StringComparison.OrdinalIgnoreCase) && !host.Contains('.')
                ? "github.com"
                : host;
            return $"https://{normalizedHost}/{path}";
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            var cleanPath = uri.AbsolutePath.Trim('/');
            if (cleanPath.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            {
                cleanPath = cleanPath[..^4];
            }

            if (uri.Scheme is "http" or "https")
            {
                return $"https://{uri.Host}/{cleanPath}";
            }

            if (string.Equals(uri.Scheme, "ssh", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedHost = uri.Host.Contains("github", StringComparison.OrdinalIgnoreCase) && !uri.Host.Contains('.')
                    ? "github.com"
                    : uri.Host;
                return $"https://{normalizedHost}/{cleanPath}";
            }
        }

        return null;
    }

    private async Task<string?> GetRemoteUrlAsync(string repositoryPath, CancellationToken cancellationToken)
    {
        var originResult = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GitExecutable,
                ["remote", "get-url", "origin"],
                WorkingDirectory: repositoryPath,
                Timeout: TimeSpan.FromSeconds(5)),
            cancellationToken).ConfigureAwait(false);

        if (originResult.IsSuccess && !string.IsNullOrWhiteSpace(originResult.StandardOutput))
        {
            return originResult.StandardOutput.Trim();
        }

        var remotesResult = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GitExecutable,
                ["remote"],
                WorkingDirectory: repositoryPath,
                Timeout: TimeSpan.FromSeconds(5)),
            cancellationToken).ConfigureAwait(false);

        if (!remotesResult.IsSuccess)
        {
            return null;
        }

        var firstRemote = remotesResult.StandardOutput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(firstRemote))
        {
            return null;
        }

        var fallback = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GitExecutable,
                ["remote", "get-url", firstRemote],
                WorkingDirectory: repositoryPath,
                Timeout: TimeSpan.FromSeconds(5)),
            cancellationToken).ConfigureAwait(false);

        return fallback.IsSuccess && !string.IsNullOrWhiteSpace(fallback.StandardOutput)
            ? fallback.StandardOutput.Trim()
            : null;
    }

    private async Task<string?> GetCurrentBranchAsync(string repositoryPath, CancellationToken cancellationToken)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GitExecutable,
                ["rev-parse", "--abbrev-ref", "HEAD"],
                WorkingDirectory: repositoryPath,
                Timeout: TimeSpan.FromSeconds(5)),
            cancellationToken).ConfigureAwait(false);

        if (result.IsSuccess && !string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            var branch = result.StandardOutput.Trim();
            if (!string.Equals(branch, "HEAD", StringComparison.Ordinal))
            {
                return branch;
            }

            // Detached HEAD: show short SHA
            var shaResult = await _processRunner.RunAsync(
                new ProcessRunRequest(
                    GitExecutable,
                    ["rev-parse", "--short", "HEAD"],
                    WorkingDirectory: repositoryPath,
                    Timeout: TimeSpan.FromSeconds(5)),
                cancellationToken).ConfigureAwait(false);

            return shaResult.IsSuccess && !string.IsNullOrWhiteSpace(shaResult.StandardOutput)
                ? $"detached@{shaResult.StandardOutput.Trim()}"
                : "detached";
        }

        // Unborn branch (fresh git init with no commits yet)
        var symRef = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GitExecutable,
                ["symbolic-ref", "--short", "HEAD"],
                WorkingDirectory: repositoryPath,
                Timeout: TimeSpan.FromSeconds(5)),
            cancellationToken).ConfigureAwait(false);

        return symRef.IsSuccess && !string.IsNullOrWhiteSpace(symRef.StandardOutput)
            ? $"{symRef.StandardOutput.Trim()} (unborn)"
            : null;
    }

    private async Task<string?> GetGitConfigValueAsync(
        string repositoryPath,
        string configKey,
        CancellationToken cancellationToken)
    {
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(
                GitExecutable,
                ["config", configKey],
                WorkingDirectory: repositoryPath,
                Timeout: TimeSpan.FromSeconds(5)),
            cancellationToken).ConfigureAwait(false);

        return result.IsSuccess && !string.IsNullOrWhiteSpace(result.StandardOutput)
            ? result.StandardOutput.Trim()
            : null;
    }
}
