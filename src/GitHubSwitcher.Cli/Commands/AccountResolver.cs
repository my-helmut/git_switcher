using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Cli.Commands;

public sealed record AccountResolution(GitHubAccount? Account, string? Error);

public static class AccountResolver
{
    public static AccountResolution Resolve(
        IReadOnlyList<GitHubAccount> accounts,
        string username,
        string? host)
    {
        if (accounts.Count == 0)
        {
            return new AccountResolution(
                null,
                "Keine GitHub-Accounts gefunden. Bitte zuerst 'gitswitch login' ausführen.");
        }

        var matches = accounts
            .Where(a => string.Equals(a.Username, username, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
        {
            return new AccountResolution(null, $"Account '{username}' wurde nicht gefunden. {Describe(accounts)}");
        }

        if (!string.IsNullOrWhiteSpace(host))
        {
            matches = matches
                .Where(a => string.Equals(a.Host, host.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 0)
            {
                return new AccountResolution(
                    null,
                    $"Account '{username}' ist für Host '{host}' nicht angemeldet. {Describe(accounts)}");
            }
        }

        if (matches.Count > 1)
        {
            var hosts = string.Join(", ", matches.Select(m => m.Host));
            return new AccountResolution(
                null,
                $"Account '{username}' ist auf mehreren Hosts vorhanden ({hosts}). Bitte --host angeben.");
        }

        return new AccountResolution(matches[0], null);
    }

    private static string Describe(IReadOnlyList<GitHubAccount> accounts)
    {
        var available = string.Join(
            ", ",
            accounts
                .OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase)
                .Select(a => $"{a.Username} ({a.Host})"));

        return available.Length == 0 ? string.Empty : $"Verfügbar: {available}.";
    }
}