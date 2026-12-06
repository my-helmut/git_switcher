using GitHubSwitcher.Cli.Commands;
using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core;
using GitHubSwitcher.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Cli;

internal static class CliServices
{
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();

        services.AddLogging(builder =>
        {
            builder.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
            builder.SetMinimumLevel(LogLevel.Warning);
        });

        services.AddGitHubSwitcherCore();
        services.AddGitHubSwitcherInfrastructure();

        services.AddSingleton<IConsoleOutput, ConsoleOutput>();
        services.AddTransient<ListCommand>();
        services.AddTransient<CurrentCommand>();
        services.AddTransient<UseCommand>();
        services.AddTransient<LoginCommand>();
        services.AddTransient<LogoutCommand>();
        services.AddTransient<StatusCommand>();
        services.AddSingleton<CliApplication>();

        return services.BuildServiceProvider();
    }
}