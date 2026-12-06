using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Cli.Commands;

public sealed class LoginCommand
{
    private readonly IGitHubCliAdapter _ghAdapter;
    private readonly IProcessRunner _processRunner;
    private readonly AccountManagementService _accountService;
    private readonly IConsoleOutput _output;

    public LoginCommand(
        IGitHubCliAdapter ghAdapter,
        IProcessRunner processRunner,
        AccountManagementService accountService,
        IConsoleOutput output)
    {
        _ghAdapter = ghAdapter;
        _processRunner = processRunner;
        _accountService = accountService;
        _output = output;
    }

    public async Task<int> ExecuteAsync(ParsedCommand command, CancellationToken cancellationToken)
    {
        if (!_output.IsInteractive)
        {
            return CommandSupport.Fail(
                _output,
                command,
                "'gitswitch login' benötigt ein interaktives Terminal (gh auth login).",
                ExitCodes.Usage);
        }

        var availability = await _ghAdapter.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        if (!availability.IsInstalled)
        {
            return CommandSupport.Fail(
                _output,
                command,
                availability.ErrorMessage ?? "GitHub CLI (gh) ist nicht verfügbar.",
                ExitCodes.GhUnavailable);
        }

        var host = CommandSupport.Normalize(command.Host) ?? "github.com";
        var protocol = command.Ssh ? "ssh" : "https";

        if (!command.Json)
        {
            _output.WriteLine($"Starte 'gh auth login' für {host} ({protocol})...");
        }

        var exitCode = await _processRunner
            .RunInheritedAsync(
                new ProcessRunRequest(
                    "gh",
                    ["auth", "login", "--hostname", host, "--git-protocol", protocol, "--web"]),
                cancellationToken)
            .ConfigureAwait(false);

        if (exitCode != 0)
        {
            return CommandSupport.Fail(
                _output,
                command,
                $"gh auth login endete mit Exit-Code {exitCode}.",
                ExitCodes.Error);
        }

        var snapshot = await _accountService.RefreshAsync(cancellationToken).ConfigureAwait(false);
        var active = snapshot.Accounts.FirstOrDefault(a => a.IsActive);

        if (command.Json)
        {
            _output.WriteLine(JsonOutput.Serialize(new
            {
                host,
                protocol,
                activeUsername = active?.Username
            }));
        }
        else
        {
            _output.WriteLine(active is null
                ? "GitHub-Anmeldung abgeschlossen."
                : $"GitHub-Anmeldung abgeschlossen. Aktiver Account: {active.Username} ({active.Host})");
        }

        return ExitCodes.Ok;
    }
}