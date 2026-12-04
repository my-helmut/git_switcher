# GitHub Account Switcher

Plattformübergreifende Open-Source-Desktop-Anwendung (**Windows 11**, **Linux**, **macOS**) zur komfortablen Verwaltung mehrerer GitHub-Accounts auf Basis der **GitHub CLI (`gh`)**.

## Kernfunktionen

- **Account-Verwaltung über `gh`:** Vorhandene Accounts erkennen, aktiven Account anzeigen, 1-Klick-Umschaltung (`gh auth switch`), Abmelden (`gh auth logout`) und integrierter **OAuth-Device-Code-Dialog** (`gh auth login --web`) direkt in Avalonia.
- **Keine eigene Token-Verwaltung:** Sämtliche Authentifizierung und Credential-Speicherung verbleibt vollständig bei der GitHub CLI (`gh`).
- **Lokale Repository-Erkennung & Zuordnung:** Scannen konfigurierter Projektordner mit Anzeige von Name, Remote-URL, Branch, lokaler Git-Identität (`user.name` / `user.email`), Abweichungs-Erkennung und optionaler Synchronisierung von `git config --local user.name/user.email`.
- **Pfadbasiertes Regelsystem:** Glob-Regeln (z. B. `~/src/work/**` → Firmenaccount) mit Prioritäten, Live-Vorschau und optionaler automatischer Umschaltung.
- **SSH-Diagnose:** Auslesen von `~/.ssh/*.pub` und `~/.ssh/config`, Erkennung typischer Fehlkonfigurationen (z. B. fehlendes `IdentitiesOnly yes`, fehlende `IdentityFile`) sowie Verbindungstest (`ssh -T git@<host>`).
- **Browser-Integration & System-Tray:** Öffnen von GitHub-Profilen und Repositories (inkl. optionalem Browser-Profil pro Account) sowie System-Tray mit Schnellwechsel-Menü.

## Voraussetzungen

- [.NET 10 SDK / Runtime](https://dotnet.microsoft.com/) (zum Bauen bzw. für Framework-Dependent-Betrieb)
- [GitHub CLI (`gh`)](https://cli.github.com/) >= `2.40.0` (für `gh auth switch`)
- `git` (für Repository-Erkennung & optionale `git config`-Synchronisierung)
- `ssh` / OpenSSH (optional, für SSH-Verbindungstests)

## Architektur

Die Solution folgt einer strikten Schichtentrennung, sodass die Fach- und Präsentationslogik unabhängig vom GUI-Framework testbar und austauschbar bleibt:

- `src/GitHubSwitcher.Core` – Domänenmodelle, Interfaces, Services (`AccountManagementService`, `RepositoryDiscoveryService`, `RuleEngineService`, `RepositoryAssignmentService`, `SshDiagnosticsService`)
- `src/GitHubSwitcher.Infrastructure` – CLI-Adapter (`gh`, `git`, `ssh`), `SystemProcessRunner`, `JsonSettingsStore`, `CrossPlatformBrowserLauncher`
- `src/GitHubSwitcher.Presentation` – UI-agnostische MVVM-ViewModels (`CommunityToolkit.Mvvm`, ohne Avalonia-Referenz)
- `src/GitHubSwitcher.Desktop` – Avalonia-UI-Shell, Views, Dialoge und System-Tray

## Entwicklung

```bash
# Wiederherstellen & Bauen
dotnet restore GitHubSwitcher.slnx
dotnet build GitHubSwitcher.slnx --no-restore

# Alle Unit-Tests ausführen
dotnet test GitHubSwitcher.slnx --no-build

# Anwendung starten
dotnet run --project src/GitHubSwitcher.Desktop
```

## Self-Contained Publish

```bash
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=win-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=linux-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-arm64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-x64
```

## Lizenz

Veröffentlicht unter der [MIT-Lizenz](LICENSE).
