using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Cli.Commands;

public sealed class StatusCommand
{
    private readonly AccountManagementService _accountService;
    private readonly IGitAdapter _gitAdapter;
    private readonly ISettingsStore _settingsStore;
    private readonly IConsoleOutput _output;

    public StatusCommand(
        AccountManagementService accountService,
        IGitAdapter gitAdapter,
        ISettingsStore settingsStore,
        IConsoleOutput output)
    {
        _accountService = accountService;
        _gitAdapter = gitAdapter;
        _settingsStore = settingsStore;
        _output = output;
    }

    public async Task<int> ExecuteAsync(ParsedCommand command, CancellationToken cancellationToken)
    {
        var snapshot = await _accountService.RefreshAsync(cancellationToken).ConfigureAwait(false);
        var gitAvailability = await _gitAdapter.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        var globalIdentity = gitAvailability.IsInstalled
            ? await _gitAdapter.GetGlobalIdentityAsync(cancellationToken).ConfigureAwait(false)
            : new GitIdentity(null, null);

        var active = snapshot.Accounts.FirstOrDefault(a => a.IsActive);

        if (command.Json)
        {
            _output.WriteLine(JsonOutput.Serialize(new
            {
                ghInstalled = snapshot.CliAvailability.IsInstalled,
                ghVersion = snapshot.CliAvailability.Version,
                ghSupportsAccountSwitch = snapshot.CliAvailability.SupportsAccountSwitch,
                ghError = snapshot.CliAvailability.ErrorMessage,
                activeUsername = active?.Username,
                activeHost = active?.Host,
                activeTokenValid = active?.IsTokenValid,
                gitInstalled = gitAvailability.IsInstalled,
                gitVersion = gitAvailability.Version,
                gitUserName = globalIdentity.UserName,
                gitUserEmail = globalIdentity.UserEmail,
                settingsPath = _settingsStore.SettingsFilePath
            }));

            return snapshot.CliAvailability.IsInstalled ? ExitCodes.Ok : ExitCodes.GhUnavailable;
        }

        _output.WriteLine(snapshot.CliAvailability.IsInstalled
            ? $"gh             : {snapshot.CliAvailability.Version ?? "unbekannt"} "
                + $"(Account-Switch: {(snapshot.CliAvailability.SupportsAccountSwitch ? "ja" : "nein")})"
            : "gh             : nicht gefunden");

        _output.WriteLine(active is null
            ? "Aktiver Account : (keiner)"
            : $"Aktiver Account : {active.Username} ({active.Host}), "
                + $"Token {(active.IsTokenValid ? "gültig" : "ungültig")}");

        _output.WriteLine(gitAvailability.IsInstalled
            ? $"git            : {gitAvailability.Version ?? "unbekannt"}"
            : "git            : nicht gefunden");

        if (!gitAvailability.IsInstalled)
        {
            _output.WriteLine("Git global     : (nicht verfügbar)");
        }
        else if (globalIdentity.UserName is null && globalIdentity.UserEmail is null)
        {
            _output.WriteLine("Git global     : (nicht gesetzt)");
        }
        else
        {
            var identity = string.Join(
                " ",
                new[]
                {
                    globalIdentity.UserName,
                    globalIdentity.UserEmail is null ? null : $"<{globalIdentity.UserEmail}>"
                }.Where(part => !string.IsNullOrWhiteSpace(part)));

            _output.WriteLine($"Git global     : {identity}");
        }

        _output.WriteLine($"Settings       : {_settingsStore.SettingsFilePath}");

        if (!snapshot.CliAvailability.IsInstalled)
        {
            if (!string.IsNullOrWhiteSpace(snapshot.CliAvailability.ErrorMessage))
            {
                _output.WriteError(snapshot.CliAvailability.ErrorMessage);
            }

            return ExitCodes.GhUnavailable;
        }

        if (!string.IsNullOrWhiteSpace(snapshot.CliAvailability.ErrorMessage))
        {
            _output.WriteError(snapshot.CliAvailability.ErrorMessage);
        }

        return ExitCodes.Ok;
    }
}