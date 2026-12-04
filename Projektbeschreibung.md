## Projektbeschreibung: GitHub Account Switcher

#### Zielsetzung

Entwicklung einer plattformübergreifenden Open-Source-Anwendung zur komfortablen Verwaltung mehrerer GitHub-Accounts auf einem Arbeitsplatzrechner.

Die Anwendung soll die von GitHub CLI (gh) bereitgestellten Funktionen zur Authentifizierung und Account-Umschaltung nutzen und eine benutzerfreundliche Oberfläche bereitstellen. Ziel ist es, den Wechsel zwischen privaten, beruflichen und projektbezogenen GitHub-Identitäten zu vereinfachen, ohne dass Anwender manuell Konfigurationsdateien bearbeiten oder Kommandozeilenbefehle ausführen müssen.

Die Anwendung soll unter Windows, Linux und macOS lauffähig sein und insbesondere für Entwickler geeignet sein, die regelmäßig mit mehreren GitHub-Konten arbeiten.

#### Problemstellung

GitHub unterstützt mehrere Accounts, jedoch erfolgt die Verwaltung aktuell überwiegend über:

GitHub CLI (gh auth)
Git-Konfigurationsdateien
SSH-Konfigurationen
unterschiedliche PATs (Personal Access Tokens)
Browser-Sessions

Die Verwaltung wird insbesondere dann unübersichtlich, wenn:

verschiedene GitHub-Konten verwendet werden
mehrere Geräte genutzt werden
unterschiedliche Repositories verschiedenen Accounts zugeordnet sind
VS Code, Git CLI und GitHub CLI gleichzeitig verwendet werden

Aktuelle Open-Source-Lösungen sind überwiegend CLI-basiert und für weniger technisch versierte Nutzer wenig komfortabel.

#### Hauptanforderungen

Accountverwaltung

Die Anwendung soll:

vorhandene GitHub-Konten erkennen
neue Konten über GitHub OAuth anmelden können
Konten entfernen können
aktiven Account anzeigen
zwischen Konten umschalten können

Die Anwendung soll nach Möglichkeit auf die GitHub CLI aufsetzen und keine eigene Tokenverwaltung implementieren.

Integration mit GitHub CLI

Die Lösung soll vorhandene Funktionen von GitHub CLI nutzen:

Beispiele:

gh auth login
gh auth logout
gh auth status
gh auth switch


Die Anwendung soll primär als grafische Oberfläche für diese Funktionen dienen.

#### Repository-Erkennung

Die Software soll lokale Git-Repositories erkennen können.

Für jedes Repository sollen mindestens angezeigt werden:

Repositoryname
Remote URL
aktueller Branch
verwendeter GitHub-Account
Git-Identität (Name / E-Mail)
Zuordnung von Repositories

Repositories sollen einem GitHub-Account zugeordnet werden können.

Beispiel:

snipwright               -> account: detlef-private
company-project-a        -> account: company
opensource-library       -> account: detlef-oss


Beim Öffnen eines Repositories soll die Anwendung prüfen, ob die Zuordnung mit dem aktuell aktiven Account übereinstimmt.

#### Regelsystem

Optional soll eine regelbasierte Umschaltung möglich sein.

Beispiele:

~/src/private/*
    -> privater Account

~/src/work/*
    -> Firmenaccount

~/src/opensource/*
    -> Open-Source-Account


Beim Erkennen eines passenden Repositories soll automatisch auf den zugeordneten Account umgeschaltet werden können.

#### SSH-Unterstützung

Die Anwendung soll vorhandene SSH-Konfigurationen erkennen.

Mögliche Funktionen:

Auflistung vorhandener SSH-Keys
Anzeige der Zuordnung zu GitHub-Konten
Erkennung potenzieller Fehlkonfigurationen
Test der SSH-Verbindung

Beispiel:

ssh -T git@github.com


Die Software soll keine eigenen kryptographischen Verfahren implementieren.

#### Browser-Integration

Optional soll die Anwendung:

das Browserprofil des aktiven Accounts öffnen können
GitHub-Profilseiten direkt öffnen können
Login-Seiten starten können

Die tatsächliche Browserverwaltung bleibt dem Betriebssystem überlassen.

Multi-Plattform-Anforderungen

Unterstützte Betriebssysteme:

Windows 11
Linux (Ubuntu, Fedora, Debian)
macOS

Die Anwendung soll auf allen Plattformen möglichst identisch bedienbar sein.

#### Nichtziele

Nicht Bestandteil des Projekts:

eigene Git-Implementierung
eigene OAuth-Implementierung
eigene Speicherverwaltung für Tokens
eigenes Credential-Management
GitHub Enterprise Spezialfunktionen (erste Version)
Verwaltung anderer SCM-Systeme (GitLab, Bitbucket)
Technische Anforderungen
Architektur

Modulare Architektur mit klaren Verantwortlichkeiten:

UI
│
├── Account Management
├── Repository Discovery
├── Rule Engine
├── GitHub CLI Adapter
├── Git Adapter
├── SSH Adapter
└── Settings Storage


Jedes Modul soll unabhängig testbar sein.

#### Bevorzugte Technologien

Empfehlung:

.NET 10
Avalonia UI
MVVM Pattern


Alternative GUI-Frameworks sollen austauschbar bleiben.

Zukunftserweiterungen

#### Mögliche spätere Funktionen:

GitLab-Unterstützung
Bitbucket-Unterstützung
Synchronisierung von Einstellungen zwischen Geräten
Cloud Backup der Konfiguration
VS-Code-Erweiterung
Shell-Integration
Tray-Anwendung
automatische Account-Umschaltung beim Repositorywechsel
Erkennung falsch konfigurierter Commits vor dem Push
Erfolgskriterien

#### Die Anwendung gilt als erfolgreich, wenn ein Entwickler auf beliebigen unterstützten Plattformen:

mehrere GitHub-Konten verwalten kann,
den aktiven Account mit einem Klick wechseln kann,
die Accountzuordnung seiner Repositories sehen kann,
GitHub CLI weiterhin als technische Basis verwendet wird,
keine Tokens oder Zugangsdaten durch die Anwendung selbst verwaltet werden müssen.

