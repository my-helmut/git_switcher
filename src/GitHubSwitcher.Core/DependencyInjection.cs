using GitHubSwitcher.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GitHubSwitcher.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddGitHubSwitcherCore(this IServiceCollection services)
    {
        services.AddSingleton<AccountManagementService>();
        services.AddSingleton<RuleEngineService>();
        services.AddSingleton<RepositoryDiscoveryService>();
        services.AddSingleton<RepositoryAssignmentService>();
        services.AddSingleton<SshDiagnosticsService>();
        return services;
    }
}
