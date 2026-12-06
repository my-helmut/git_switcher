using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Cli.Commands;

public sealed class ListCommand
{
    private readonly AccountManagementService _accountService;
    private readonly IGitAdapter _gitAdapter;
    private readonly IConsoleOutput _output;

    public ListCommand(
        AccountManagementService accountService,
        IGitAdapter gitAdapter,
        IConsoleOutput output)
    {
        _accountService = accountService;
        _gitAdapter = gitAdapter;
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

        var gitAvailability = await _gitAdapter.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        var globalIdentity = gitAvailability.IsInstalled
            ? await _gitAdapter.GetGlobalIdentityAsync(cancellationToken).ConfigureAwait(false)
            : new GitIdentity(null, null);

        var rows = new List<AccountRow>(snapshot.Accounts.Count);
        foreach (var account in snapshot.Accounts)
        {
            var key = AccountManagementService.ProfileKey(account.Host, account.Username);
            snapshot.Profiles.TryGetValue(key, out var profile);

            var identity = account.IsActive
                ? CommandSupport.EvaluateIdentity(profile, globalIdentity, gitAvailability.IsInstalled)
                : CommandSupport.IdentityUnavailable;

            rows.Add(new AccountRow(
                account.Username,
                account.Host,
                account.GitProtocol,
                account.IsTokenValid,
                account.IsActive,
                identity));
        }

        if (command.Json)
        {
            var payload = rows.Select(r => new
            {
                username = r.Username,
                host = r.Host,
                protocol = r.Protocol,
                tokenValid = r.TokenValid,
                active = r.Active,
                identity = r.Identity
            });

            _output.WriteLine(JsonOutput.Serialize(payload));
            return ExitCodes.Ok;
        }

        if (rows.Count == 0)
        {
            _output.WriteLine("Keine angemeldeten GitHub-Accounts gefunden. Bitte 'gitswitch login' ausführen.");
            return ExitCodes.Ok;
        }

        CommandSupport.PrintAccountTable(_output, rows);

        if (!string.IsNullOrWhiteSpace(snapshot.CliAvailability.ErrorMessage))
        {
            _output.WriteError(snapshot.CliAvailability.ErrorMessage);
        }

        return ExitCodes.Ok;
    }
}