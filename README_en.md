# GitHub Account Switcher

Cross-platform open-source application (**Windows 11**, **Linux**, **macOS**) for convenient management of multiple GitHub accounts based on the **GitHub CLI (`gh`)** – with an Avalonia desktop GUI and the lean CLI **`gitswitch`**.

## Core Features

- **Account management via `gh`:** Recognizes existing accounts, displays the active account, 1-click switching (`gh auth switch`), logging out (`gh auth logout`) and integrated **OAuth device code dialog** (`gh auth login --web`) directly in Avalonia.
- **No own token management:** All authentication and credential storage stays completely with the GitHub CLI (`gh`). The application only stores non-sensitive metadata (display label, `user.name`/`user.email`, SSH alias, optional browser profile).
- **Local repository detection & assignment:** Scans configured project folders with display of Name, Remote URL, Branch, local Git identity (`user.name` / `user.email`), deviation detection and optional synchronization of `git config --local user.name/user.email`.
- **Path-based rule system:** Glob rules (e.g., `~/src/work/**` → Corporate account) with priorities, live preview and optional automatic switching.
- **SSH diagnostics:** Reads `~/.ssh/*.pub` and `~/.ssh/config`, detects typical misconfigurations (e.g., missing `IdentitiesOnly yes`, missing `IdentityFile`) and connection test (`ssh -T git@<host>`).
- **Browser integration & system tray:** Opens GitHub profiles and repositories (including optional per-account browser profile) and system tray with quick-switch menu.
- **CLI `gitswitch`:** The same account features on the command line (`list`, `use`, `current`, `login`, `logout`, `status`) including `--json` for scripts. `use` performs a complete switch including the global Git identity by default; `--no-identity` is the opt-out.

## Prerequisites

- [.NET 10 SDK / Runtime](https://dotnet.microsoft.com/) (for building or framework-dependent operation)
- [GitHub CLI (`gh`)](https://cli.github.com/) >= `2.40.0` (for `gh auth switch`)
- `git` (for repository detection & `git config` synchronization)
- `ssh` / OpenSSH (optional, for SSH connection tests)

## Quick Start

```bash
# Desktop app
dotnet run --project src/GitHubSwitcher.Desktop

# CLI
dotnet run --project src/GitHubSwitcher.Cli -- list
dotnet run --project src/GitHubSwitcher.Cli -- use alice-work
```

## Desktop Usage

1. **Accounts:** Accounts are read from `gh auth status`. **“+ Account anmelden (OAuth)”** starts the device-code flow; the code can be copied and the verification page opened in the browser. **Aktivieren** (for an already active account **Identität aktualisieren**) runs `gh auth switch` and – if the setting “Git-Identität beim Umschalten automatisch setzen” is enabled – additionally sets the global Git identity. **"Profil / Git"** stores per-account `user.name`, `user.email`, display label, SSH host alias and an optional browser profile.
2. **Repositories:** Configured scan roots are searched for Git repositories. Remote, branch and local Git identity are shown per repository; deviations from the assigned account are highlighted. **Account wechseln** switches the gh account and – if enabled in settings – synchronizes the global Git identity and additionally `git config --local` for the repository.
3. **Rules:** Glob rules such as `~/src/work/**` assign repositories to an account automatically. Highest priority wins; explicit repository assignments override rules.
4. **SSH:** List of public keys and host entries from `~/.ssh`, hints for missing `IdentityFile`/`IdentitiesOnly` settings, and a connection test per host alias.
5. **Settings & tray:** Theme, scan roots/depth, automatic switching on repository selection and Git identity sync. The tray menu allows quick switching without an open window.

## CLI (`gitswitch`)

The CLI uses the same Core services and the same `settings.json` as the desktop app. It only reads the configuration and never writes to it. Authentication and credentials remain with `gh`. A CLI switch is always complete; the GUI checkbox only applies to the GUI, and `--no-identity` is the only CLI opt-out.

### Installation

```bash
# As a global .NET tool from a local build
dotnet pack src/GitHubSwitcher.Cli -o ./artifacts
dotnet tool install --global --add-source ./artifacts GitHubSwitcher.Cli

# Alternatively directly from the repository
dotnet run --project src/GitHubSwitcher.Cli -- <command>
```

The tool command is `gitswitch`.

### Commands

| Command | Description |
|---|---|
| `gitswitch` / `gitswitch list` | All accounts in a table; the active account is marked with `*`. |
| `gitswitch current` | Prints only the active username (script-friendly). |
| `gitswitch use <user>` | Switches the gh account and sets the global Git identity from the account profile. |
| `gitswitch <user>` | Short form for `use <user>`. |
| `gitswitch login` | Starts `gh auth login` interactively in the terminal. |
| `gitswitch logout <user>` | Logs out the account via `gh auth logout`. |
| `gitswitch status` | Shows gh/git versions, active account, global Git identity and paths. |

Aliases: `ls`, `whoami`, `switch`/`set`, `add`, `remove`, `info`.

### Options

| Option | Applies to | Meaning |
|---|---|---|
| `--host <host>` | `use`, `login`, `logout` | Hostname (default: `github.com`). |
| `--no-identity` | `use` | Switch the gh account only; leave `git config` untouched. The only CLI opt-out; the desktop checkbox is ignored. |
| `--dry-run` | `use` | Print the commands without executing them. |
| `--ssh` | `login` | Login with the SSH protocol instead of HTTPS. |
| `--yes` | `logout` | Confirm logout without a prompt (required without a TTY). |
| `--json` | all except `help`/`version` | Machine-readable output. |
| `-h`, `--help` | global | Show help. |
| `-v`, `--version` | global | Show version. |

### Examples

```bash
# Show accounts
gitswitch

# Query the active account in scripts
user=$(gitswitch current)

# Switch account (gh + global Git identity)
gitswitch use alice-work

# Switch gh only, do not touch git config
gitswitch use alice-work --no-identity

# Preview the commands
gitswitch use alice-work --dry-run

# Enterprise host
gitswitch use alice --host github.example.com

# OAuth login with SSH
gitswitch login --host github.com --ssh

# Log out without a prompt
gitswitch logout alice-work --yes

# Diagnostics
gitswitch status
```

Example output of `gitswitch`:

```
   USERNAME         HOST        PROTOCOL  TOKEN  IDENTITY
   ---------------  ----------  --------  -----  --------
*  alice-work       github.com  ssh       valid  ok
   alice-private    github.com  https     valid  -
```

`IDENTITY` compares the global Git identity with the profile of the active account: `ok`, `mismatch` or `-` (no profile or git unavailable).

### JSON Output

`--json` prints compact JSON to stdout; log messages always go to stderr.

`gitswitch list --json`:

```json
[
  {
    "username": "alice-work",
    "host": "github.com",
    "protocol": "ssh",
    "tokenValid": true,
    "active": true,
    "identity": "ok"
  }
]
```

`gitswitch use alice-work --json`:

```json
{
  "username": "alice-work",
  "host": "github.com",
  "switched": true,
  "identityUpdated": true,
  "gitUserName": "Alice Work",
  "gitUserEmail": "alice@work.example",
  "warnings": []
}
```

`gitswitch status --json`:

```json
{
  "ghInstalled": true,
  "ghVersion": "2.103.3",
  "ghSupportsAccountSwitch": true,
  "activeUsername": "alice-work",
  "activeHost": "github.com",
  "activeTokenValid": true,
  "gitInstalled": true,
  "gitVersion": "2.45.1",
  "gitUserName": "Alice Work",
  "gitUserEmail": "alice@work.example",
  "settingsPath": "C:\\Users\\alice\\AppData\\Roaming\\GitHubAccountSwitcher\\settings.json"
}
```

On errors with `--json`, `{"error":"…"}` is printed; the exit code remains meaningful.

### Exit Codes

| Code | Meaning |
|---|---|
| `0` | Success |
| `1` | Execution error (e.g., `gh auth switch` or `git config` failed) |
| `2` | Invalid arguments or missing interactive terminal |
| `3` | `gh` not installed or older than `2.40` |
| `4` | Account not found or no active account |

## How Account Switching Works

Important: switching an account affects **only the GitHub CLI**. It is not a change of the commit identity and not a change of the SSH configuration.

| Action | Commands executed |
|---|---|
| Read accounts | `gh auth status` |
| Switch account (desktop, checkbox on – default; `gitswitch use`) | `gh auth switch --hostname <host> --user <user>`, `gh auth status` again, then `git config --global user.name` and/or `user.email` from the account profile |
| Switch account (desktop, checkbox off; CLI `--no-identity`) | only `gh auth switch --hostname <host> --user <user>` and `gh auth status` |
| Repository switch (desktop, “Account wechseln”) | as above, plus `git config --local user.name/user.email` for the repository |
| Login | `gh auth login --hostname <host> --git-protocol https\|ssh --web` |
| Logout | `gh auth logout --hostname <host> --user <user>` |
| Repository scan | `git remote get-url origin`, `git rev-parse --abbrev-ref HEAD`, `git config user.name`, `git config user.email` |
| SSH test | `ssh -T -o BatchMode=yes -o ConnectTimeout=8 -o StrictHostKeyChecking=accept-new git@<host>` |

**What switching does not do:**

- It does not change any tokens or credentials – `gh auth switch` only sets the active `user` entry for the host in the gh configuration.
- It changes the commit identity **by default** through the global Git configuration. Only if the GUI checkbox is disabled or the CLI runs with `--no-identity`, `user.name`/`user.email` stay untouched.
- The CLI always performs a complete switch and deliberately ignores the desktop checkbox; `--no-identity` is the only CLI opt-out.
- It does not change the SSH configuration. For SSH remotes (`git@github.com:…`, `git@github-work:…`), `~/.ssh/config` decides which key is used.
- It does not change remote URLs.
- For HTTPS pushes, the switch only takes effect if the gh credential helper is configured (`gh auth setup-git`). With SSH, `gh auth switch` has no effect on the push.
- A `git config --local` inside the repository still takes precedence over the global identity.

## Configuration & Paths

`settings.json` (shared by GUI and CLI, contains no tokens):

| System | Path |
|---|---|
| Windows | `%APPDATA%\GitHubAccountSwitcher\settings.json` |
| macOS | `~/Library/Application Support/GitHubAccountSwitcher/settings.json` |
| Linux | `$XDG_CONFIG_HOME/github-account-switcher/settings.json` or `~/.config/github-account-switcher/settings.json` |

The gh configuration itself is usually located at `~/.config/gh/hosts.yml` (on Windows typically `%APPDATA%\GitHub CLI\hosts.yml`).

When a file with `schemaVersion: 1` is loaded, `syncGitIdentityOnSwitch` is migrated to `true` once (schema 2). The migration happens in memory and is only persisted the next time the desktop app saves settings – the CLI still never writes to `settings.json`.

When the main window is closed, the desktop app additionally stores its size and position (`windowPlacement`) and restores them on the next start. If the saved window lies outside all screens, it is centered on the primary screen.

## Architecture

The solution follows a strict layered separation so domain logic and presentation remain independent of the GUI framework:

- `src/GitHubSwitcher.Core` – Domain models, interfaces, services (`AccountManagementService`, `RepositoryDiscoveryService`, `RuleEngineService`, `RepositoryAssignmentService`, `SshDiagnosticsService`)
- `src/GitHubSwitcher.Infrastructure` – CLI adapters (`gh`, `git`, `ssh`), `SystemProcessRunner`, `JsonSettingsStore`, `CrossPlatformBrowserLauncher`
- `src/GitHubSwitcher.Presentation` – UI-agnostic MVVM ViewModels (`CommunityToolkit.Mvvm`, without Avalonia reference)
- `src/GitHubSwitcher.Desktop` – Avalonia UI shell, Views, Dialogues and System Tray
- `src/GitHubSwitcher.Cli` – `gitswitch` command-line frontend (uses Core + Infrastructure, no UI dependency)

## Development

```bash
# Restore & build
dotnet restore GitHubSwitcher.slnx
dotnet build GitHubSwitcher.slnx --no-restore

# Run all unit tests
dotnet test GitHubSwitcher.slnx --no-build

# Start the application
dotnet run --project src/GitHubSwitcher.Desktop

# Run the CLI
dotnet run --project src/GitHubSwitcher.Cli -- list
```

## Troubleshooting

| Problem | Cause / solution |
|---|---|
| `gh auth switch` not supported | Update `gh` to >= `2.40.0` (`gitswitch status` shows the version). |
| `GitHub CLI (gh) wurde nicht im PATH gefunden` (gh was not found in PATH) | Install `gh` and check PATH. |
| `Für … ist kein Git-Profil … hinterlegt` (no Git profile configured) | Save `user.name`/`user.email` in the GUI under **Accounts → Profil / Git**; the CLI only reads. |
| HTTPS push uses the wrong account | Run `gh auth setup-git` once; the credential helper reads the active gh account. |
| SSH push uses the wrong key | Check `~/.ssh/config` (`IdentityFile`, `IdentitiesOnly yes`) and test with `ssh -T git@<alias>`. |
| `gitswitch login` aborts | Login requires an interactive terminal (`gh auth login`). |
| Wrong commits after switching | Check the global identity (`gitswitch status`) and re-run `gitswitch use <user>` if needed; mind local overrides. |
| GUI does not switch the Git identity | Enable the “Git-Identität beim Umschalten automatisch setzen” checkbox and store `user.name`/`user.email` under **Accounts → Profil / Git**. |
| CLI switches despite the disabled checkbox | Expected: the CLI is always complete; only `--no-identity` disables the identity switch. |

## Self-Contained Publish

```bash
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=win-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=linux-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-arm64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-x64
```

Alternatively, `./makex64.ps1` builds both Windows x64 single-file binaries into `dist\x64`: `GitHubSwitcher.Desktop.exe` and `gitswitch.exe`.

## License

Published under the [MIT License](LICENSE).