namespace GitHubSwitcher.Core.Models;

public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public string Theme { get; init; } = "System";
    public bool AutoSwitchOnRepositorySelect { get; init; }
    public bool SyncGitIdentityOnSwitch { get; init; } = true;
    public bool MinimizeToTrayOnClose { get; init; } = true;
    public WindowPlacementSettings? WindowPlacement { get; init; }
    public int RepositoryScanMaxDepth { get; init; } = 4;
    public List<string> RepositoryScanRoots { get; init; } = [];
    public List<AccountProfileSettings> AccountProfiles { get; init; } = [];
    public List<RepositoryAssignment> RepositoryAssignments { get; init; } = [];
    public List<AccountRule> AccountRules { get; init; } = [];
}

/// <summary>
/// Non-sensitive metadata associated with a GitHub account.
/// Never stores tokens, passwords, or private keys.
/// </summary>
public sealed record AccountProfileSettings
{
    public required string Username { get; init; }
    public string Host { get; init; } = "github.com";
    public string? DisplayLabel { get; init; }
    public string? GitUserName { get; init; }
    public string? GitUserEmail { get; init; }
    public string? SshHostAlias { get; init; }
    public string? BrowserExecutable { get; init; }
    public string? BrowserArgumentsTemplate { get; init; }
}

/// <summary>
/// Last known size and position of the desktop main window. Coordinates are in screen pixels,
/// width and height are in device-independent units.
/// </summary>
public sealed record WindowPlacementSettings
{
    public int X { get; init; }
    public int Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public bool IsMaximized { get; init; }
}

public sealed record RepositoryAssignment
{
    public required string RepositoryPath { get; init; }
    public required string AccountUsername { get; init; }
    public string Host { get; init; } = "github.com";
}

public sealed record AccountRule
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; init; }
    public required string PathPattern { get; init; }
    public required string AccountUsername { get; init; }
    public string Host { get; init; } = "github.com";
    public int Priority { get; init; }
    public bool IsEnabled { get; init; } = true;
}
