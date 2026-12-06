using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Cli.Commands;

public sealed class CurrentCommand
{
    private readonly AccountManagementService _accountService;
    private readonly IConsoleOutput _output;

    public CurrentCommand(AccountManagementService accountService, IConsoleOutput output)
    {
        _accountService = accountService;
        _output = output;
    }

    public async Task<int> ExecuteAsync(ParsedCommand command, CancellationToken cancellationToken)
    {
        var snapshot = await _accountService.RefreshAsync(cancellationToken).ConfigureAwait(false);

        if (!snapshot.CliAvailability.IsInstalled)
        {
            return CommandSupport.Fail(
                _output,
                command,
                snapshot.CliAvailability.ErrorMessage ?? "GitHub CLI (gh) ist nicht verfügbar.",
                ExitCodes.GhUnavailable);
        }

        var active = snapshot.Accounts.FirstOrDefault(a => a.IsActive);
        if (active is null)
        {
            return CommandSupport.Fail(
                _output,
                command,
                "Kein aktiver GitHub-Account gefunden.",
                ExitCodes.AccountNotFound);
        }

        if (command.Json)
        {
            _output.WriteLine(JsonOutput.Serialize(new
            {
                username = active.Username,
                host = active.Host,
                protocol = active.GitProtocol,
                tokenValid = active.IsTokenValid
            }));
        }
        else
        {
            _output.WriteLine(active.Username);
        }

        return ExitCodes.Ok;
    }
}