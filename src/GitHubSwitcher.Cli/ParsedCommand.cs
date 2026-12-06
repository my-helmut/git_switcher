namespace GitHubSwitcher.Cli;

public enum CliCommand
{
    List,
    Current,
    Use,
    Login,
    Logout,
    Status,
    Help,
    Version
}

public sealed record ParsedCommand(
    CliCommand Command,
    string? Username = null,
    string? Host = null,
    bool Json = false,
    bool NoIdentity = false,
    bool DryRun = false,
    bool Ssh = false,
    bool Yes = false);

public sealed class CliUsageException(string message) : Exception(message);