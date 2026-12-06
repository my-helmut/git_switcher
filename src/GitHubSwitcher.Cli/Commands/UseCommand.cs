using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Cli.Commands;

public sealed class UseCommand
{
    private readonly AccountManagementService _accountService;
    private readonly IConsoleOutput _output;

    public UseCommand(AccountManagementService accountService, IConsoleOutput output)
    {
        _accountService = accountService;
        _output = output;
    }

    public async Task<int> ExecuteAsync(ParsedCommand command, CancellationToken cancellationToken)
    {
        var username = CommandSupport.Normalize(command.Username);
        if (username is null)
        {
            return CommandSupport.Fail(
                _output,
                command,
                "'use' erwartet genau einen Benutzernamen.",
                ExitCodes.Usage);
        }

        var snapshot = await _accountService.RefreshAsync(cancellationToken).ConfigureAwait(false);

        if (!snapshot.CliAvailability.IsInstalled)
        {
            return CommandSupport.Fail(
                _output,
                command,
                snapshot.CliAvailability.ErrorMessage ?? "GitHub CLI (gh) ist nicht verfügbar.",
                ExitCodes.GhUnavailable);
        }

        if (!snapshot.CliAvailability.SupportsAccountSwitch)
        {
            return CommandSupport.Fail(
                _output,
                command,
                $"Die installierte gh-Version ({snapshot.CliAvailability.Version ?? "unbekannt"}) unterstützt "
                    + "'gh auth switch' nicht. Bitte gh >= 2.40.0 installieren.",
                ExitCodes.GhUnavailable);
        }

        var resolution = AccountResolver.Resolve(snapshot.Accounts, username, command.Host);
        if (resolution.Account is null)
        {
            return CommandSupport.Fail(
                _output,
                command,
                resolution.Error ?? $"Account '{username}' wurde nicht gefunden.",
                ExitCodes.AccountNotFound);
        }

        var account = resolution.Account;
        var profile = await _accountService
            .GetAccountProfileAsync(account.Username, account.Host, cancellationToken)
            .ConfigureAwait(false);

        var gitUserName = CommandSupport.Normalize(profile?.GitUserName);
        var gitUserEmail = CommandSupport.Normalize(profile?.GitUserEmail);
        var syncIdentity = !command.NoIdentity;

        if (command.DryRun)
        {
            var dryRunWarning = syncIdentity && gitUserName is null && gitUserEmail is null
                ? $"Für '{account.Username}' ist kein Git-Profil (user.name / user.email) in settings.json hinterlegt; "
                    + "die globale Git-Identität bleibt unverändert."
                : null;

            return PrintDryRun(
                command,
                account.Username,
                account.Host,
                gitUserName,
                gitUserEmail,
                dryRunWarning);
        }

        // The CLI always performs a complete switch unless --no-identity is given. It deliberately
        // does not read the desktop checkbox, so scripts get predictable behaviour.
        var switchResult = await _accountService
            .SwitchAccountAsync(account.Username, account.Host, syncIdentity, cancellationToken)
            .ConfigureAwait(false);

        if (!switchResult.IsSuccess)
        {
            return CommandSupport.Fail(
                _output,
                command,
                CommandSupport.FormatResult(switchResult),
                ExitCodes.Error);
        }

        if (command.Json)
        {
            _output.WriteLine(JsonOutput.Serialize(new
            {
                username = account.Username,
                host = account.Host,
                switched = true,
                identityUpdated = switchResult.IdentityUpdated,
                gitUserName = switchResult.IdentityUpdated ? gitUserName : null,
                gitUserEmail = switchResult.IdentityUpdated ? gitUserEmail : null,
                warnings = switchResult.Warnings
            }));

            return ExitCodes.Ok;
        }

        _output.WriteLine($"Aktiver Account: {account.Username} ({account.Host})");

        if (command.NoIdentity)
        {
            _output.WriteLine("Git-Identität unverändert (--no-identity).");
        }
        else if (switchResult.IdentityUpdated)
        {
            var identity = string.Join(
                " ",
                new[]
                {
                    gitUserName,
                    gitUserEmail is null ? null : $"<{gitUserEmail}>"
                }.Where(part => !string.IsNullOrWhiteSpace(part)));

            _output.WriteLine($"Git-Identität (global): {identity}");
        }

        foreach (var warning in switchResult.Warnings)
        {
            _output.WriteError(warning);
        }

        return ExitCodes.Ok;
    }

    private int PrintDryRun(
        ParsedCommand command,
        string username,
        string host,
        string? gitUserName,
        string? gitUserEmail,
        string? warning)
    {
        var commands = new List<string>
        {
            $"gh auth switch --hostname {host} --user {username}"
        };

        if (!command.NoIdentity)
        {
            if (gitUserName is not null)
            {
                commands.Add($"git config --global user.name {CommandSupport.Quote(gitUserName)}");
            }

            if (gitUserEmail is not null)
            {
                commands.Add($"git config --global user.email {CommandSupport.Quote(gitUserEmail)}");
            }
        }

        if (command.Json)
        {
            _output.WriteLine(JsonOutput.Serialize(new
            {
                dryRun = true,
                username,
                host,
                commands,
                warnings = warning is null ? [] : new[] { warning }
            }));

            return ExitCodes.Ok;
        }

        foreach (var line in commands)
        {
            _output.WriteLine(line);
        }

        if (warning is not null)
        {
            _output.WriteError(warning);
        }

        return ExitCodes.Ok;
    }
}