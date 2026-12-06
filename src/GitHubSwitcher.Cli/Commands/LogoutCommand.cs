using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Cli.Commands;

public sealed class LogoutCommand
{
    private readonly AccountManagementService _accountService;
    private readonly IConsoleOutput _output;

    public LogoutCommand(AccountManagementService accountService, IConsoleOutput output)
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
                "'logout' erwartet genau einen Benutzernamen.",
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

        if (!command.Yes)
        {
            if (!_output.IsInteractive)
            {
                return CommandSupport.Fail(
                    _output,
                    command,
                    "Nicht-interaktiver Aufruf: bitte '--yes' angeben, um die Abmeldung zu bestätigen.",
                    ExitCodes.Usage);
            }

            if (!_output.Confirm($"Account '{account.Username}' ({account.Host}) aus gh abmelden?", defaultValue: false))
            {
                _output.WriteLine("Abgebrochen.");
                return ExitCodes.Ok;
            }
        }

        var result = await _accountService
            .LogoutAccountAsync(account.Username, account.Host, cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            return CommandSupport.Fail(
                _output,
                command,
                CommandSupport.FormatResult(result),
                ExitCodes.Error);
        }

        if (command.Json)
        {
            _output.WriteLine(JsonOutput.Serialize(new
            {
                username = account.Username,
                host = account.Host,
                loggedOut = true
            }));
        }
        else
        {
            _output.WriteLine($"Account '{account.Username}' ({account.Host}) abgemeldet.");
        }

        return ExitCodes.Ok;
    }
}