namespace GitHubSwitcher.Cli;

public static class CommandLineParser
{
    public const string HelpText = """
        gitswitch – GitHub-Account-Wechsler auf Basis der GitHub CLI (gh)

        VERWENDUNG
          gitswitch [list] [--json]
          gitswitch current [--json]
          gitswitch use <username> [--host <host>] [--no-identity] [--dry-run] [--json]
          gitswitch login [--host <host>] [--ssh] [--json]
          gitswitch logout <username> [--host <host>] [--yes] [--json]
          gitswitch status [--json]
          gitswitch <username>        Alias für "use <username>"

        BESCHREIBUNG
          Ohne Argumente werden alle bekannten GitHub-Accounts aufgelistet; der
          aktive Account ist mit "*" markiert.

          "use" schaltet den aktiven gh-Account um und schreibt anschließend die
          globale Git-Identität (git config --global user.name/user.email) aus dem
          Account-Profil in settings.json. Mit --no-identity bleibt git unverändert.

        OPTIONEN
          --host <host>    Hostname (Standard: github.com)
          --no-identity    Git-Identität nicht verändern
          --dry-run        Kommandos nur anzeigen, nichts ausführen
          --ssh            Login mit SSH-Protokoll (Standard: https)
          --yes            Abmeldung ohne Rückfrage bestätigen
          --json           Maschinenlesbare Ausgabe
          -h, --help       Diese Hilfe anzeigen
          -v, --version    Version anzeigen

        EXIT-CODES
          0  Erfolg
          1  Ausführungsfehler
          2  Ungültige Argumente
          3  gh nicht installiert oder zu alt (< 2.40)
          4  Account nicht gefunden
        """;

    public static ParsedCommand Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Count == 0)
        {
            return new ParsedCommand(CliCommand.List);
        }

        CliCommand? command = null;
        var positionals = new List<string>();
        var json = false;
        var noIdentity = false;
        var dryRun = false;
        var ssh = false;
        var yes = false;
        string? host = null;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];

            if (arg is "-h" or "--help" or "help")
            {
                return new ParsedCommand(CliCommand.Help);
            }

            if (arg is "-v" or "--version" or "version")
            {
                return new ParsedCommand(CliCommand.Version);
            }

            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                var separatorIndex = arg.IndexOf('=');
                var name = separatorIndex >= 0 ? arg[..separatorIndex] : arg;
                var inlineValue = separatorIndex >= 0 ? arg[(separatorIndex + 1)..] : null;

                switch (name)
                {
                    case "--json":
                        json = true;
                        break;
                    case "--no-identity":
                        noIdentity = true;
                        break;
                    case "--dry-run":
                        dryRun = true;
                        break;
                    case "--ssh":
                        ssh = true;
                        break;
                    case "--yes":
                        yes = true;
                        break;
                    case "--host":
                        host = inlineValue ?? NextValue(args, ref i, "--host");
                        break;
                    default:
                        throw new CliUsageException($"Unbekannte Option '{name}'.");
                }

                continue;
            }

            if (arg.StartsWith("-", StringComparison.Ordinal))
            {
                throw new CliUsageException($"Unbekannte Option '{arg}'.");
            }

            if (command is null && TryMapCommand(arg, out var mapped))
            {
                command = mapped;
                continue;
            }

            // "gitswitch <username>" is an alias for "gitswitch use <username>".
            command ??= CliCommand.Use;
            positionals.Add(arg);
        }

        command ??= CliCommand.List;

        return command switch
        {
            CliCommand.List or CliCommand.Current or CliCommand.Status => ValidateInspectionCommand(
                command.Value, positionals, host, noIdentity, dryRun, ssh, yes, json),
            CliCommand.Use => ValidateUseCommand(positionals, host, noIdentity, dryRun, ssh, yes, json),
            CliCommand.Login => ValidateLoginCommand(positionals, host, noIdentity, dryRun, ssh, yes, json),
            CliCommand.Logout => ValidateLogoutCommand(positionals, host, noIdentity, dryRun, ssh, yes, json),
            _ => new ParsedCommand(command.Value, Json: json)
        };
    }

    private static ParsedCommand ValidateInspectionCommand(
        CliCommand command,
        List<string> positionals,
        string? host,
        bool noIdentity,
        bool dryRun,
        bool ssh,
        bool yes,
        bool json)
    {
        if (positionals.Count > 0)
        {
            throw new CliUsageException($"'{command.ToString().ToLowerInvariant()}' erwartet keine weiteren Argumente.");
        }

        RejectUnsupportedFlags(command, host, noIdentity, dryRun, ssh, yes);
        return new ParsedCommand(command, Json: json);
    }

    private static ParsedCommand ValidateUseCommand(
        List<string> positionals,
        string? host,
        bool noIdentity,
        bool dryRun,
        bool ssh,
        bool yes,
        bool json)
    {
        if (positionals.Count != 1)
        {
            throw new CliUsageException("'use' erwartet genau einen Benutzernamen.");
        }

        if (ssh)
        {
            throw new CliUsageException("Option '--ssh' gilt nur für 'login'.");
        }

        if (yes)
        {
            throw new CliUsageException("Option '--yes' gilt nur für 'logout'.");
        }

        return new ParsedCommand(
            CliCommand.Use,
            Username: positionals[0],
            Host: host,
            Json: json,
            NoIdentity: noIdentity,
            DryRun: dryRun);
    }

    private static ParsedCommand ValidateLoginCommand(
        List<string> positionals,
        string? host,
        bool noIdentity,
        bool dryRun,
        bool ssh,
        bool yes,
        bool json)
    {
        if (positionals.Count > 0)
        {
            throw new CliUsageException("'login' erwartet keine weiteren Argumente.");
        }

        if (noIdentity)
        {
            throw new CliUsageException("Option '--no-identity' gilt nur für 'use'.");
        }

        if (dryRun)
        {
            throw new CliUsageException("Option '--dry-run' gilt nur für 'use'.");
        }

        if (yes)
        {
            throw new CliUsageException("Option '--yes' gilt nur für 'logout'.");
        }

        return new ParsedCommand(CliCommand.Login, Host: host, Json: json, Ssh: ssh);
    }

    private static ParsedCommand ValidateLogoutCommand(
        List<string> positionals,
        string? host,
        bool noIdentity,
        bool dryRun,
        bool ssh,
        bool yes,
        bool json)
    {
        if (positionals.Count != 1)
        {
            throw new CliUsageException("'logout' erwartet genau einen Benutzernamen.");
        }

        if (noIdentity)
        {
            throw new CliUsageException("Option '--no-identity' gilt nur für 'use'.");
        }

        if (dryRun)
        {
            throw new CliUsageException("Option '--dry-run' gilt nur für 'use'.");
        }

        if (ssh)
        {
            throw new CliUsageException("Option '--ssh' gilt nur für 'login'.");
        }

        return new ParsedCommand(CliCommand.Logout, Username: positionals[0], Host: host, Json: json, Yes: yes);
    }

    private static void RejectUnsupportedFlags(
        CliCommand command,
        string? host,
        bool noIdentity,
        bool dryRun,
        bool ssh,
        bool yes)
    {
        var name = command.ToString().ToLowerInvariant();

        if (host is not null)
        {
            throw new CliUsageException($"Option '--host' gilt nicht für '{name}'.");
        }

        if (noIdentity)
        {
            throw new CliUsageException($"Option '--no-identity' gilt nicht für '{name}'.");
        }

        if (dryRun)
        {
            throw new CliUsageException($"Option '--dry-run' gilt nicht für '{name}'.");
        }

        if (ssh)
        {
            throw new CliUsageException($"Option '--ssh' gilt nicht für '{name}'.");
        }

        if (yes)
        {
            throw new CliUsageException($"Option '--yes' gilt nicht für '{name}'.");
        }
    }

    private static string NextValue(IReadOnlyList<string> args, ref int index, string option)
    {
        var next = index + 1;
        if (next >= args.Count || args[next].StartsWith("--", StringComparison.Ordinal))
        {
            throw new CliUsageException($"Option '{option}' erwartet einen Wert.");
        }

        index = next;
        return args[next];
    }

    private static bool TryMapCommand(string value, out CliCommand command)
    {
        switch (value.ToLowerInvariant())
        {
            case "list":
            case "ls":
                command = CliCommand.List;
                return true;
            case "current":
            case "whoami":
                command = CliCommand.Current;
                return true;
            case "use":
            case "switch":
            case "set":
                command = CliCommand.Use;
                return true;
            case "login":
            case "add":
                command = CliCommand.Login;
                return true;
            case "logout":
            case "remove":
                command = CliCommand.Logout;
                return true;
            case "status":
            case "info":
                command = CliCommand.Status;
                return true;
            default:
                command = default;
                return false;
        }
    }
}