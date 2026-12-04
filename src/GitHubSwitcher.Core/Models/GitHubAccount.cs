namespace GitHubSwitcher.Core.Models;

public sealed record GitHubAccount(
    string Username,
    string Host,
    bool IsActive,
    string GitProtocol,
    bool IsTokenValid,
    IReadOnlyList<string> TokenScopes,
    string? StatusDetail = null);
