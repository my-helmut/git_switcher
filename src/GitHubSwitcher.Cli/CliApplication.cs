using GitHubSwitcher.Cli.Commands;
using GitHubSwitcher.Cli.Output;
using Microsoft.Extensions.DependencyInjection;

namespace GitHubSwitcher.Cli;

public sealed class CliApplication
{
    private readonly IServiceProvider _services;
    private readonly IConsoleOutput _output;

    public CliApplication(IServiceProvider services, IConsoleOutput output)
    {
        _services = services;
        _output = output;
    }

    public async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        ParsedCommand parsed;

        try
        {
            parsed = CommandLineParser.Parse(args);
        }
        catch (CliUsageException ex)
        {
            _output.WriteError(ex.Message);
            _output.WriteError(string.Empty);
            _output.WriteError(CommandLineParser.HelpText);
            return ExitCodes.Usage;
        }

        try
        {
            switch (parsed.Command)
            {
                case CliCommand.Help:
                    _output.WriteLine(CommandLineParser.HelpText);
                    return ExitCodes.Ok;

                case CliCommand.Version:
                    _output.WriteLine($"gitswitch {GetVersion()}");
                    return ExitCodes.Ok;

                case CliCommand.List:
                    return await _services.GetRequiredService<ListCommand>()
                        .ExecuteAsync(parsed, cancellationToken).ConfigureAwait(false);

                case CliCommand.Current:
                    return await _services.GetRequiredService<CurrentCommand>()
                        .ExecuteAsync(parsed, cancellationToken).ConfigureAwait(false);

                case CliCommand.Use:
                    return await _services.GetRequiredService<UseCommand>()
                        .ExecuteAsync(parsed, cancellationToken).ConfigureAwait(false);

                case CliCommand.Login:
                    return await _services.GetRequiredService<LoginCommand>()
                        .ExecuteAsync(parsed, cancellationToken).ConfigureAwait(false);

                case CliCommand.Logout:
                    return await _services.GetRequiredService<LogoutCommand>()
                        .ExecuteAsync(parsed, cancellationToken).ConfigureAwait(false);

                case CliCommand.Status:
                    return await _services.GetRequiredService<StatusCommand>()
                        .ExecuteAsync(parsed, cancellationToken).ConfigureAwait(false);

                default:
                    _output.WriteError($"Unbekannter Befehl '{parsed.Command}'.");
                    return ExitCodes.Usage;
            }
        }
        catch (OperationCanceledException)
        {
            _output.WriteError("Abgebrochen.");
            return ExitCodes.Error;
        }
        catch (Exception ex)
        {
            _output.WriteError($"Unerwarteter Fehler: {ex.Message}");
            return ExitCodes.Error;
        }
    }

    private static string GetVersion()
    {
        var version = typeof(CliApplication).Assembly.GetName().Version;
        return version is null ? "0.0.0" : version.ToString(3);
    }
}