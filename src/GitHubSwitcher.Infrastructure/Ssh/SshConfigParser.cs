using System.Text.RegularExpressions;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Infrastructure.Ssh;

public static partial class SshConfigParser
{
    [GeneratedRegex(@"Hi\s+(?<user>[^!\s]+)!\s+You've\s+successfully\s+authenticated", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GitHubSshSuccessRegex();

    public static IReadOnlyList<SshHostConfig> ParseConfig(string configContent)
    {
        if (string.IsNullOrWhiteSpace(configContent))
        {
            return [];
        }

        var blocks = new List<HostBlock>();
        HostBlock? current = null;

        var lines = configContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            var line = StripComment(rawLine).Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (!TrySplitDirective(line, out var keyword, out var value))
            {
                continue;
            }

            if (string.Equals(keyword, "Host", StringComparison.OrdinalIgnoreCase))
            {
                var aliases = value
                    .Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(a => !string.Equals(a, "*", StringComparison.Ordinal))
                    .ToList();

                current = new HostBlock(aliases);
                blocks.Add(current);
                continue;
            }

            if (current is null)
            {
                continue;
            }

            if (string.Equals(keyword, "HostName", StringComparison.OrdinalIgnoreCase))
            {
                current.HostName = Unquote(value);
            }
            else if (string.Equals(keyword, "User", StringComparison.OrdinalIgnoreCase))
            {
                current.User = Unquote(value);
            }
            else if (string.Equals(keyword, "IdentityFile", StringComparison.OrdinalIgnoreCase))
            {
                current.IdentityFile ??= Unquote(value);
            }
            else if (string.Equals(keyword, "IdentitiesOnly", StringComparison.OrdinalIgnoreCase))
            {
                current.IdentitiesOnly = string.Equals(Unquote(value), "yes", StringComparison.OrdinalIgnoreCase);
            }
        }

        var result = new List<SshHostConfig>();
        foreach (var block in blocks)
        {
            foreach (var alias in block.Aliases)
            {
                result.Add(new SshHostConfig(
                    HostAlias: alias,
                    HostName: block.HostName,
                    User: block.User,
                    IdentityFile: block.IdentityFile,
                    IdentitiesOnly: block.IdentitiesOnly));
            }
        }

        return result;
    }

    public static SshConnectionTestResult ParseConnectionTestOutput(string hostAlias, string combinedOutput)
    {
        var trimmed = (combinedOutput ?? string.Empty).Trim();
        var match = GitHubSshSuccessRegex().Match(trimmed);
        if (match.Success)
        {
            return new SshConnectionTestResult(
                HostAlias: hostAlias,
                IsAuthenticated: true,
                AuthenticatedUsername: match.Groups["user"].Value,
                RawOutput: trimmed);
        }

        return new SshConnectionTestResult(
            HostAlias: hostAlias,
            IsAuthenticated: false,
            AuthenticatedUsername: null,
            RawOutput: trimmed);
    }

    public static (string KeyType, string? Comment) ParsePublicKeyLine(string publicKeyContent)
    {
        if (string.IsNullOrWhiteSpace(publicKeyContent))
        {
            return ("unknown", null);
        }

        var firstLine = publicKeyContent
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Trim();

        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return ("unknown", null);
        }

        var parts = firstLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        var keyType = parts.Length > 0 ? parts[0] : "unknown";
        var comment = parts.Length >= 3 ? parts[2].Trim() : null;
        return (keyType, comment);
    }

    private static string StripComment(string line)
    {
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (c == '#' && !inQuotes)
            {
                return line[..i];
            }
        }

        return line;
    }

    private static bool TrySplitDirective(string line, out string keyword, out string value)
    {
        var eqIdx = line.IndexOf('=');
        var wsIdx = line.IndexOfAny([' ', '\t']);

        int splitIndex;
        if (eqIdx >= 0 && (wsIdx < 0 || eqIdx < wsIdx))
        {
            splitIndex = eqIdx;
        }
        else if (wsIdx >= 0)
        {
            splitIndex = wsIdx;
        }
        else
        {
            keyword = string.Empty;
            value = string.Empty;
            return false;
        }

        keyword = line[..splitIndex].Trim();
        value = line[(splitIndex + 1)..].Trim().TrimStart('=').Trim();
        return !string.IsNullOrWhiteSpace(keyword) && !string.IsNullOrWhiteSpace(value);
    }

    private static string Unquote(string value) => value.Trim().Trim('"');

    private sealed class HostBlock(List<string> aliases)
    {
        public List<string> Aliases { get; } = aliases;
        public string? HostName { get; set; }
        public string? User { get; set; }
        public string? IdentityFile { get; set; }
        public bool IdentitiesOnly { get; set; }
    }
}
