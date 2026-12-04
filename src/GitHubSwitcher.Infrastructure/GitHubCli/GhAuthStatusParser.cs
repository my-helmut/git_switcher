using System.Text.RegularExpressions;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Infrastructure.GitHubCli;

public static partial class GhAuthStatusParser
{
    private static readonly Version MinSwitchVersion = new(2, 40, 0);

    [GeneratedRegex(@"\x1B\[[0-9;]*[A-Za-z]", RegexOptions.Compiled)]
    private static partial Regex AnsiEscapeRegex();

    [GeneratedRegex(@"gh\s+version\s+(?<ver>\d+\.\d+\.\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex VersionRegex();

    [GeneratedRegex(@"Logged\s+in\s+to\s+(?<host>\S+)\s+(?:account|as)\s+(?<user>[^\s(]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex LoggedInRegex();

    [GeneratedRegex(@"Failed\s+to\s+log\s+in\s+to\s+(?<host>\S+)\s+account\s+(?<user>[^\s(]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex FailedLoginRegex();

    [GeneratedRegex(@"Active\s+account:\s*(?<val>true|false)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ActiveAccountRegex();

    [GeneratedRegex(@"Git\s+operations\s+protocol:\s*(?<proto>\S+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GitProtocolRegex();

    [GeneratedRegex(@"Token\s+scopes:\s*(?<scopes>.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TokenScopesRegex();

    [GeneratedRegex(@"\b(?<code>[A-Z0-9]{4}-[A-Z0-9]{4})\b", RegexOptions.Compiled)]
    private static partial Regex OneTimeCodeRegex();

    [GeneratedRegex(@"https://[^\s""'<>]+", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex HttpsUrlRegex();

    public static (string? VersionText, bool SupportsAccountSwitch) ParseVersion(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return (null, false);
        }

        var clean = StripAnsi(output);
        var match = VersionRegex().Match(clean);
        if (!match.Success)
        {
            return (null, false);
        }

        var versionText = match.Groups["ver"].Value;
        var parsed = Version.TryParse(versionText, out var version) && version >= MinSwitchVersion;
        return (versionText, parsed);
    }

    public static IReadOnlyList<GitHubAccount> ParseAccounts(string combinedOutput)
    {
        if (string.IsNullOrWhiteSpace(combinedOutput))
        {
            return [];
        }

        var clean = StripAnsi(combinedOutput);
        var lines = clean.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        var accounts = new List<AccountBuilder>();
        AccountBuilder? current = null;
        string? currentHostHeading = null;

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            // Detect top-level host heading (non-indented line without spaces, e.g. "github.com")
            if (!char.IsWhiteSpace(rawLine[0]) && !trimmed.Contains(' ') && trimmed.Contains('.'))
            {
                currentHostHeading = trimmed;
                continue;
            }

            var loggedInMatch = LoggedInRegex().Match(trimmed);
            if (loggedInMatch.Success)
            {
                current = new AccountBuilder
                {
                    Host = loggedInMatch.Groups["host"].Value,
                    Username = loggedInMatch.Groups["user"].Value,
                    IsTokenValid = true,
                    StatusDetail = trimmed
                };
                accounts.Add(current);
                continue;
            }

            var failedMatch = FailedLoginRegex().Match(trimmed);
            if (failedMatch.Success)
            {
                current = new AccountBuilder
                {
                    Host = failedMatch.Groups["host"].Value,
                    Username = failedMatch.Groups["user"].Value,
                    IsTokenValid = false,
                    StatusDetail = trimmed
                };
                accounts.Add(current);
                continue;
            }

            if (current is null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(current.Host) && !string.IsNullOrWhiteSpace(currentHostHeading))
            {
                current.Host = currentHostHeading;
            }

            var activeMatch = ActiveAccountRegex().Match(trimmed);
            if (activeMatch.Success)
            {
                current.HasExplicitActiveFlag = true;
                current.IsActive = string.Equals(activeMatch.Groups["val"].Value, "true", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            var protoMatch = GitProtocolRegex().Match(trimmed);
            if (protoMatch.Success)
            {
                current.GitProtocol = protoMatch.Groups["proto"].Value.ToLowerInvariant();
                continue;
            }

            var scopesMatch = TokenScopesRegex().Match(trimmed);
            if (scopesMatch.Success)
            {
                var rawScopes = scopesMatch.Groups["scopes"].Value;
                current.TokenScopes = rawScopes
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(s => s.Trim('\'', '"', ' '))
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToList();
                continue;
            }

            if (trimmed.Contains("token in", StringComparison.OrdinalIgnoreCase) &&
                trimmed.Contains("invalid", StringComparison.OrdinalIgnoreCase))
            {
                current.IsTokenValid = false;
                current.StatusDetail = trimmed;
            }
        }

        // Compatibility with older single-account gh outputs where no "Active account:" line was printed.
        if (accounts.Count == 1 && !accounts[0].HasExplicitActiveFlag && accounts[0].IsTokenValid)
        {
            accounts[0].IsActive = true;
        }

        return accounts
            .Select(a => new GitHubAccount(
                Username: a.Username,
                Host: string.IsNullOrWhiteSpace(a.Host) ? "github.com" : a.Host,
                IsActive: a.IsActive,
                GitProtocol: string.IsNullOrWhiteSpace(a.GitProtocol) ? "https" : a.GitProtocol,
                IsTokenValid: a.IsTokenValid,
                TokenScopes: a.TokenScopes,
                StatusDetail: a.StatusDetail))
            .ToList();
    }

    public static string? TryExtractOneTimeCode(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        var match = OneTimeCodeRegex().Match(StripAnsi(line));
        return match.Success ? match.Groups["code"].Value : null;
    }

    public static string? TryExtractVerificationUrl(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        var match = HttpsUrlRegex().Match(StripAnsi(line));
        return match.Success ? match.Value.TrimEnd('.', ',', ')', ']') : null;
    }

    public static string StripAnsi(string input) => AnsiEscapeRegex().Replace(input, string.Empty);

    private sealed class AccountBuilder
    {
        public string Host { get; set; } = "github.com";
        public string Username { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool HasExplicitActiveFlag { get; set; }
        public string GitProtocol { get; set; } = "https";
        public bool IsTokenValid { get; set; } = true;
        public List<string> TokenScopes { get; set; } = [];
        public string? StatusDetail { get; set; }
    }
}
