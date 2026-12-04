# GitHub Account Switcher

Cross-platform open-source desktop application (**Windows 11**, **Linux**, **macOS**) for convenient management of multiple GitHub accounts based on the **GitHub CLI (`gh`)**.

## Core Features

- **Account management via `gh`:** Recognizes existing accounts, displays the active account, 1-click switching (`gh auth switch`), logging out (`gh auth logout`) and integrated **OAuth device code dialog** (`gh auth login --web`) directly in Avalonia.
- **No own token management:** All authentication and credential storage stays completely with the GitHub CLI (`gh`).
- **Local repository detection & assignment:** Scans configured project folders with display of Name, Remote URL, Branch, local Git identity (`user.name` / `user.email`), deviation detection and optional synchronization of `git config --local user.name/user.email`.
- **Path-based rule system:** Glob rules (e.g., `~/src/work/**` → Corporate account) with priorities, live preview and optional automatic switching.
- **SSH diagnostics:** Reads `~/.ssh/*.pub` and `~/.ssh/config`, detects typical misconfigurations (e.g., missing `IdentitiesOnly yes`, missing `IdentityFile`) and connection test (`ssh -T git@<host>`).
- **Browser integration & system tray:** Opens GitHub profiles and repositories (including optional per-account browser profile) and system tray with quick-switch menu.

## Prerequisites

- [.NET 10 SDK / Runtime](https://dotnet.microsoft.com/) (for building or framework-dependent operation)
- [GitHub CLI (`gh`)](https://cli.github.com/) >= `2.40.0` (for `gh auth switch`)
- `git` (for repository detection & optional `git config` sync)
- `ssh` / OpenSSH (optional, for SSH connection tests)

## Architecture

The solution follows a strict layered separation so domain logic and presentation remain independent of the GUI framework:

- `src/GitHubSwitcher.Core` – Domain models, interfaces, services (`AccountManagementService`, `RepositoryDiscoveryService`, `RuleEngineService`, `RepositoryAssignmentService`, `SshDiagnosticsService`)
- `src/GitHubSwitcher.Infrastructure` – CLI adapters (`gh`, `git`, `ssh`), `SystemProcessRunner`, `JsonSettingsStore`, `CrossPlatformBrowserLauncher`
- `src/GitHubSwitcher.Presentation` – UI-agnostic MVVM ViewModels (`CommunityToolkit.Mvvm`, without Avalonia reference)
- `src/GitHubSwitcher.Desktop` – Avalonia UI shell, Views, Dialogues and System Tray

## Development

```bash
# Restore & build
dotnet restore GitHubSwitcher.slnx
dotnet build GitHubSwitcher.slnx --no-restore

# Run all unit tests
dotnet test GitHubSwitcher.slnx --no-build

# Start the application
dotnet run --project src/GitHubSwitcher.Desktop
```

## Self-Contained Publish

```bash
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=win-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=linux-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-arm64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-x64
```

## License

Published under the [MIT License](LICENSE).
