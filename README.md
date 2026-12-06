# GitHub Account Switcher

Plattformübergreifende Open-Source-Anwendung (**Windows 11**, **Linux**, **macOS**) zur komfortablen Verwaltung mehrerer GitHub-Accounts auf Basis der **GitHub CLI (`gh`)** – mit Avalonia-Desktop-GUI und der schlanken CLI **`gitswitch`**.

## Kernfunktionen

- **Account-Verwaltung über `gh`:** Vorhandene Accounts erkennen, aktiven Account anzeigen, 1-Klick-Umschaltung (`gh auth switch`), Abmelden (`gh auth logout`) und integrierter **OAuth-Device-Code-Dialog** (`gh auth login --web`) direkt in Avalonia.
- **Keine eigene Token-Verwaltung:** Sämtliche Authentifizierung und Credential-Speicherung verbleibt vollständig bei der GitHub CLI (`gh`). Die Anwendung speichert nur unkritische Metadaten (Anzeige-Label, `user.name`/`user.email`, SSH-Alias, optionales Browser-Profil).
- **Lokale Repository-Erkennung & Zuordnung:** Scannen konfigurierter Projektordner mit Anzeige von Name, Remote-URL, Branch, lokaler Git-Identität (`user.name` / `user.email`), Abweichungs-Erkennung und optionaler Synchronisierung von `git config --local user.name/user.email`.
- **Pfadbasiertes Regelsystem:** Glob-Regeln (z. B. `~/src/work/**` → Firmenaccount) mit Prioritäten, Live-Vorschau und optionaler automatischer Umschaltung.
- **SSH-Diagnose:** Auslesen von `~/.ssh/*.pub` und `~/.ssh/config`, Erkennung typischer Fehlkonfigurationen (z. B. fehlendes `IdentitiesOnly yes`, fehlende `IdentityFile`) sowie Verbindungstest (`ssh -T git@<host>`).
- **Browser-Integration & System-Tray:** Öffnen von GitHub-Profilen und Repositories (inkl. optionalem Browser-Profil pro Account) sowie System-Tray mit Schnellwechsel-Menü.
- **CLI `gitswitch`:** Dieselben Account-Funktionen auf der Kommandozeile (`list`, `use`, `current`, `login`, `logout`, `status`) inklusive `--json` für Skripte. `use` wechselt standardmäßig vollständig inklusive globaler Git-Identität; `--no-identity` ist der Opt-out.

## Voraussetzungen

- [.NET 10 SDK / Runtime](https://dotnet.microsoft.com/) (zum Bauen bzw. für Framework-Dependent-Betrieb)
- [GitHub CLI (`gh`)](https://cli.github.com/) >= `2.40.0` (für `gh auth switch`)
- `git` (für Repository-Erkennung & `git config`-Synchronisierung)
- `ssh` / OpenSSH (optional, für SSH-Verbindungstests)

## Schnellstart

```bash
# Desktop-App
dotnet run --project src/GitHubSwitcher.Desktop

# CLI
dotnet run --project src/GitHubSwitcher.Cli -- list
dotnet run --project src/GitHubSwitcher.Cli -- use alice-work
```

## Bedienung (Desktop)

1. **Accounts:** Konten werden aus `gh auth status` gelesen. Über **„+ Account anmelden (OAuth)“** startet der Device-Code-Flow; der Code kann kopiert und die Verifizierungsseite im Browser geöffnet werden. **Aktivieren** (bei bereits aktivem Account **Identität aktualisieren**) führt `gh auth switch` aus und setzt – sofern die Einstellung „Git-Identität beim Umschalten automatisch setzen“ aktiv ist – zusätzlich die globale Git-Identität. Über **„Profil / Git“** lassen sich pro Account `user.name`, `user.email`, Anzeige-Label, SSH-Host-Alias und ein optionales Browser-Profil hinterlegen.
2. **Repositories:** Konfigurierte Scan-Ordner werden nach Git-Repositories durchsucht. Pro Repository werden Remote, Branch und lokale Git-Identität angezeigt; Abweichungen zum zugeordneten Account sind markiert. **Account wechseln** schaltet den gh-Account um und synchronisiert – falls in den Einstellungen aktiviert – die globale Git-Identität sowie zusätzlich `git config --local` für das Repository.
3. **Regeln:** Glob-Regeln wie `~/src/work/**` ordnen Repositories automatisch einem Account zu. Die höchste Priorität gewinnt; explizite Repository-Zuordnungen schlagen Regeln.
4. **SSH:** Liste der Public Keys und Host-Einträge aus `~/.ssh`, Hinweise auf fehlende `IdentityFile`/`IdentitiesOnly`-Einstellungen sowie Verbindungstest pro Host-Alias.
5. **Einstellungen & Tray:** Theme, Scan-Ordner/-Tiefe, automatische Umschaltung beim Repository-Auswählen und Git-Identitäts-Sync. Das Tray-Menü erlaubt den Schnellwechsel ohne geöffnetes Fenster.

## CLI (`gitswitch`)

Die CLI nutzt dieselben Core-Services und dieselbe `settings.json` wie die Desktop-App. Sie liest die Konfiguration ausschließlich und schreibt niemals hinein. Authentifizierung und Credentials bleiben bei `gh`. Beim Wechsel ist die CLI immer vollständig; die GUI-Checkbox gilt nur für die GUI, `--no-identity` ist der einzige CLI-Opt-out.

### Installation

```bash
# Als globales .NET-Tool aus einem lokalen Build
dotnet pack src/GitHubSwitcher.Cli -o ./artifacts
dotnet tool install --global --add-source ./artifacts GitHubSwitcher.Cli

# Alternativ direkt aus dem Repository
dotnet run --project src/GitHubSwitcher.Cli -- <befehl>
```

Der Tool-Befehl heißt `gitswitch`.

### Befehle

| Befehl | Beschreibung |
|---|---|
| `gitswitch` / `gitswitch list` | Alle Accounts tabellarisch; der aktive Account ist mit `*` markiert. |
| `gitswitch current` | Gibt nur den aktiven Benutzernamen aus (scriptbar). |
| `gitswitch use <user>` | Schaltet den gh-Account um und setzt die globale Git-Identität aus dem Account-Profil. |
| `gitswitch <user>` | Kurzform für `use <user>`. |
| `gitswitch login` | Startet `gh auth login` interaktiv im Terminal. |
| `gitswitch logout <user>` | Meldet den Account über `gh auth logout` ab. |
| `gitswitch status` | Zeigt gh-/git-Version, aktiven Account, globale Git-Identität und Pfade. |

Aliase: `ls`, `whoami`, `switch`/`set`, `add`, `remove`, `info`.

### Optionen

| Option | Gilt für | Bedeutung |
|---|---|---|
| `--host <host>` | `use`, `login`, `logout` | Hostname (Standard: `github.com`). |
| `--no-identity` | `use` | Nur den gh-Account wechseln, `git config` unverändert lassen. Einziger CLI-Opt-out; die Desktop-Checkbox wird ignoriert. |
| `--dry-run` | `use` | Auszuführende Kommandos nur anzeigen, nichts ausführen. |
| `--ssh` | `login` | Login mit SSH-Protokoll statt HTTPS. |
| `--yes` | `logout` | Abmeldung ohne Rückfrage bestätigen (nötig ohne TTY). |
| `--json` | alle außer `help`/`version` | Maschinenlesbare Ausgabe. |
| `-h`, `--help` | global | Hilfe anzeigen. |
| `-v`, `--version` | global | Version anzeigen. |

### Beispiele

```bash
# Accounts anzeigen
gitswitch

# Aktiven Account in Skripten abfragen
user=$(gitswitch current)

# Account wechseln (gh + globale Git-Identität)
gitswitch use alice-work

# Nur gh wechseln, git config nicht anfassen
gitswitch use alice-work --no-identity

# Kommandos vorher prüfen
gitswitch use alice-work --dry-run

# Enterprise-Host
gitswitch use alice --host github.example.com

# OAuth-Login mit SSH
gitswitch login --host github.com --ssh

# Abmelden ohne Rückfrage
gitswitch logout alice-work --yes

# Diagnose
gitswitch status
```

Beispielausgabe von `gitswitch`:

```
   USERNAME         HOST        PROTOCOL  TOKEN  IDENTITY
   ---------------  ----------  --------  -----  --------
*  alice-work       github.com  ssh       valid  ok
   alice-private    github.com  https     valid  -
```

`IDENTITY` vergleicht die globale Git-Identität mit dem Profil des aktiven Accounts: `ok`, `mismatch` oder `-` (kein Profil bzw. git nicht verfügbar).

### JSON-Ausgabe

`--json` liefert kompaktes JSON auf stdout; Logmeldungen gehen immer nach stderr.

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

Im Fehlerfall wird bei `--json` `{"error":"…"}` ausgegeben; der Exit-Code bleibt aussagekräftig.

### Exit-Codes

| Code | Bedeutung |
|---|---|
| `0` | Erfolg |
| `1` | Ausführungsfehler (z. B. `gh auth switch` oder `git config` fehlgeschlagen) |
| `2` | Ungültige Argumente oder fehlendes interaktives Terminal |
| `3` | `gh` nicht installiert oder älter als `2.40` |
| `4` | Account nicht gefunden bzw. kein aktiver Account |

## Wie der Account-Wechsel funktioniert

Wichtig: Ein Account-Wechsel betrifft **nur die GitHub CLI**. Er ist kein Wechsel der Commit-Identität und keine Änderung der SSH-Konfiguration.

| Aktion | Ausgelöste Kommandos |
|---|---|
| Accounts lesen | `gh auth status` |
| Konto wechseln (Desktop, Checkbox an – Default; `gitswitch use`) | `gh auth switch --hostname <host> --user <user>`, erneut `gh auth status`, danach `git config --global user.name` und/oder `user.email` aus dem Account-Profil |
| Konto wechseln (Desktop, Checkbox aus; CLI `--no-identity`) | nur `gh auth switch --hostname <host> --user <user>` und `gh auth status` |
| Repository-Wechsel (Desktop, „Account wechseln“) | wie oben, zusätzlich `git config --local user.name/user.email` für das Repository |
| Login | `gh auth login --hostname <host> --git-protocol https\|ssh --web` |
| Logout | `gh auth logout --hostname <host> --user <user>` |
| Repository-Scan | `git remote get-url origin`, `git rev-parse --abbrev-ref HEAD`, `git config user.name`, `git config user.email` |
| SSH-Test | `ssh -T -o BatchMode=yes -o ConnectTimeout=8 -o StrictHostKeyChecking=accept-new git@<host>` |

**Was der Wechsel nicht macht:**

- Er ändert **keine** Tokens oder Credentials – `gh auth switch` setzt lediglich den aktiven `user`-Eintrag für den Host in der gh-Konfiguration.
- Er ändert die Commit-Identität **standardmäßig** über die globale Git-Konfiguration. Nur wenn die GUI-Checkbox deaktiviert ist oder die CLI mit `--no-identity` läuft, bleibt `user.name`/`user.email` unverändert.
- Die CLI wechselt immer vollständig und ignoriert die Desktop-Checkbox bewusst; `--no-identity` ist der einzige CLI-Opt-out.
- Er ändert **keine** SSH-Konfiguration. Bei SSH-Remotes (`git@github.com:…`, `git@github-work:…`) entscheidet `~/.ssh/config`, welcher Key verwendet wird.
- Er ändert **keine** Remote-URLs.
- Bei HTTPS-Push greift der Wechsel nur, wenn der gh-Credential-Helper eingerichtet ist (`gh auth setup-git`). Bei SSH hat `gh auth switch` keinen Einfluss auf den Push.
- Ein `git config --local` im Repository hat weiterhin Vorrang vor der globalen Identität.

## Konfiguration & Pfade

`settings.json` (wird von GUI und CLI gemeinsam genutzt, enthält keine Tokens):

| System | Pfad |
|---|---|
| Windows | `%APPDATA%\GitHubAccountSwitcher\settings.json` |
| macOS | `~/Library/Application Support/GitHubAccountSwitcher/settings.json` |
| Linux | `$XDG_CONFIG_HOME/github-account-switcher/settings.json` bzw. `~/.config/github-account-switcher/settings.json` |

Die gh-Konfiguration selbst liegt üblicherweise unter `~/.config/gh/hosts.yml` (Windows typischerweise `%APPDATA%\GitHub CLI\hosts.yml`).

Beim Laden einer Datei mit `schemaVersion: 1` wird `syncGitIdentityOnSwitch` einmalig auf `true` migriert (Schema 2). Die Migration passiert im Speicher und wird erst beim nächsten Speichern durch die Desktop-App persistiert – die CLI schreibt weiterhin nie in `settings.json`.

Die Desktop-App speichert beim Schließen des Hauptfensters zusätzlich dessen Größe und Position (`windowPlacement`) und stellt sie beim nächsten Start wieder her. Liegt das gespeicherte Fenster außerhalb aller Bildschirme, wird es auf dem primären Bildschirm zentriert.

## Architektur

Die Solution folgt einer strikten Schichtentrennung, sodass die Fach- und Präsentationslogik unabhängig vom GUI-Framework testbar und austauschbar bleibt:

- `src/GitHubSwitcher.Core` – Domänenmodelle, Interfaces, Services (`AccountManagementService`, `RepositoryDiscoveryService`, `RuleEngineService`, `RepositoryAssignmentService`, `SshDiagnosticsService`)
- `src/GitHubSwitcher.Infrastructure` – CLI-Adapter (`gh`, `git`, `ssh`), `SystemProcessRunner`, `JsonSettingsStore`, `CrossPlatformBrowserLauncher`
- `src/GitHubSwitcher.Presentation` – UI-agnostische MVVM-ViewModels (`CommunityToolkit.Mvvm`, ohne Avalonia-Referenz)
- `src/GitHubSwitcher.Desktop` – Avalonia-UI-Shell, Views, Dialoge und System-Tray
- `src/GitHubSwitcher.Cli` – Kommandozeilen-Frontend `gitswitch` (nutzt Core + Infrastructure, ohne UI-Abhängigkeit)

## Entwicklung

```bash
# Wiederherstellen & Bauen
dotnet restore GitHubSwitcher.slnx
dotnet build GitHubSwitcher.slnx --no-restore

# Alle Unit-Tests ausführen
dotnet test GitHubSwitcher.slnx --no-build

# Anwendung starten
dotnet run --project src/GitHubSwitcher.Desktop

# CLI starten
dotnet run --project src/GitHubSwitcher.Cli -- list
```

## Fehlerbehebung

| Problem | Ursache / Lösung |
|---|---|
| `gh auth switch` nicht unterstützt | `gh` auf >= `2.40.0` aktualisieren (`gitswitch status` zeigt die Version). |
| `GitHub CLI (gh) wurde nicht im PATH gefunden` | `gh` installieren und PATH prüfen. |
| `Kein Git-Profil … hinterlegt` | In der GUI unter **Accounts → Profil / Git** `user.name`/`user.email` speichern; die CLI liest nur. |
| Push über HTTPS nutzt falschen Account | `gh auth setup-git` einmalig ausführen; der Credential-Helper liest den aktiven gh-Account. |
| Push über SSH nutzt falschen Key | `~/.ssh/config` prüfen (`IdentityFile`, `IdentitiesOnly yes`) und `ssh -T git@<alias>` testen. |
| `gitswitch login` bricht ab | Der Login benötigt ein interaktives Terminal (`gh auth login`). |
| Falsche Commits nach Wechsel | Globale Identität prüfen (`gitswitch status`) und ggf. `gitswitch use <user>` erneut ausführen; lokale Overrides beachten. |
| GUI wechselt keine Git-Identität | Checkbox „Git-Identität beim Umschalten automatisch setzen“ aktivieren und unter **Accounts → Profil / Git** `user.name`/`user.email` hinterlegen. |
| CLI wechselt trotz deaktivierter Checkbox | Erwartet: Die CLI ist immer vollständig; nur `--no-identity` schaltet die Identität ab. |

## Self-Contained Publish

```bash
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=win-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=linux-x64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-arm64
dotnet publish src/GitHubSwitcher.Desktop/GitHubSwitcher.Desktop.csproj -p:PublishProfile=osx-x64
```

Alternativ erstellt `./makex64.ps1` beide Windows-x64-Single-File-Binaries unter `dist\x64`: `GitHubSwitcher.Desktop.exe` und `gitswitch.exe`.

## Lizenz

Veröffentlicht unter der [MIT-Lizenz](LICENSE).