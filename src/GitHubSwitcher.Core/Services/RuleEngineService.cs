using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Core.Services;

public sealed class RuleEngineService
{
    private readonly ISettingsStore _settingsStore;

    public RuleEngineService(ISettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
    }

    public async Task<IReadOnlyList<AccountRule>> GetRulesAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        return SortByPriority(settings.AccountRules);
    }

    public async Task SaveRulesAsync(IReadOnlyList<AccountRule> rules, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var updated = settings with { AccountRules = rules.ToList() };
        await _settingsStore.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
    }

    public async Task UpsertRuleAsync(AccountRule rule, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var list = settings.AccountRules.Where(r => r.Id != rule.Id).Append(rule).ToList();
        await _settingsStore.SaveAsync(settings with { AccountRules = list }, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteRuleAsync(Guid ruleId, CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var list = settings.AccountRules.Where(r => r.Id != ruleId).ToList();
        await _settingsStore.SaveAsync(settings with { AccountRules = list }, cancellationToken).ConfigureAwait(false);
    }

    public AccountRule? Match(
        string repositoryPath,
        IEnumerable<AccountRule> rules,
        string? homeDirectory = null,
        bool? caseSensitiveOverride = null)
    {
        if (string.IsNullOrWhiteSpace(repositoryPath))
        {
            return null;
        }

        var isCaseSensitive = caseSensitiveOverride ?? RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        var normalizedRepoPath = NormalizePath(repositoryPath, homeDirectory);

        foreach (var rule in SortByPriority(rules.Where(r => r.IsEnabled)))
        {
            if (IsPathMatch(normalizedRepoPath, rule.PathPattern, homeDirectory, isCaseSensitive))
            {
                return rule;
            }
        }

        return null;
    }

    public static bool IsPathMatch(
        string normalizedRepositoryPath,
        string pattern,
        string? homeDirectory = null,
        bool? caseSensitiveOverride = null)
    {
        if (string.IsNullOrWhiteSpace(normalizedRepositoryPath) || string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        var isCaseSensitive = caseSensitiveOverride ?? RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        var normalizedRepo = NormalizePath(normalizedRepositoryPath, homeDirectory);
        var normalizedPattern = NormalizePath(pattern, homeDirectory);

        var regexPattern = GlobToRegex(normalizedPattern);
        var options = RegexOptions.CultureInvariant | (isCaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
        return Regex.IsMatch(normalizedRepo, regexPattern, options);
    }

    public static string NormalizePath(string rawPath, string? homeDirectory = null)
    {
        var trimmed = rawPath.Trim();
        if (trimmed.StartsWith("~/", StringComparison.Ordinal) ||
            trimmed.StartsWith("~\\", StringComparison.Ordinal) ||
            trimmed == "~")
        {
            var home = string.IsNullOrWhiteSpace(homeDirectory)
                ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                : homeDirectory;

            trimmed = trimmed.Length == 1
                ? home
                : Path.Combine(home, trimmed[2..]);
        }

        var unified = trimmed.Replace('\\', '/');
        while (unified.Contains("//", StringComparison.Ordinal))
        {
            unified = unified.Replace("//", "/", StringComparison.Ordinal);
        }

        if (unified.Length > 1 && unified.EndsWith('/'))
        {
            unified = unified.TrimEnd('/');
        }

        return unified;
    }

    public static IReadOnlyList<AccountRule> SortByPriority(IEnumerable<AccountRule> rules)
    {
        return rules
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.PathPattern.Length)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GlobToRegex(string normalizedPattern)
    {
        var sb = new StringBuilder("^");
        var i = 0;
        while (i < normalizedPattern.Length)
        {
            var c = normalizedPattern[i];
            if (c == '*')
            {
                if (i + 1 < normalizedPattern.Length && normalizedPattern[i + 1] == '*')
                {
                    // Match across path separators (e.g. **/ or /**)
                    if (i + 2 < normalizedPattern.Length && normalizedPattern[i + 2] == '/')
                    {
                        sb.Append("(?:.*/)?");
                        i += 3;
                    }
                    else
                    {
                        sb.Append(".*");
                        i += 2;
                    }
                }
                else
                {
                    // Single '*' matches any characters within a single path segment
                    sb.Append("[^/]*");
                    i++;
                }
            }
            else if (c == '?')
            {
                sb.Append("[^/]");
                i++;
            }
            else
            {
                sb.Append(Regex.Escape(c.ToString()));
                i++;
            }
        }

        sb.Append('$');
        return sb.ToString();
    }
}
