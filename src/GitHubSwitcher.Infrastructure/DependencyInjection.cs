using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Infrastructure.Git;
using GitHubSwitcher.Infrastructure.GitHubCli;
using GitHubSwitcher.Infrastructure.Platform;
using GitHubSwitcher.Infrastructure.Process;
using GitHubSwitcher.Infrastructure.Ssh;
using GitHubSwitcher.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace GitHubSwitcher.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGitHubSwitcherInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IProcessRunner, SystemProcessRunner>();
        services.AddSingleton<ISettingsStore>(sp =>
            new JsonSettingsStore(sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<JsonSettingsStore>>()));
        services.AddSingleton<IGitHubCliAdapter, GitHubCliAdapter>();
        services.AddSingleton<IGitAdapter, GitAdapter>();
        services.AddSingleton<ISshAdapter>(sp =>
            new SshAdapter(
                sp.GetRequiredService<IProcessRunner>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<SshAdapter>>()));
        services.AddSingleton<IBrowserLauncher, CrossPlatformBrowserLauncher>();

        return services;
    }
}
