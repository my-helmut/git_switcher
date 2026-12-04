using GitHubSwitcher.Presentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace GitHubSwitcher.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddGitHubSwitcherPresentation(this IServiceCollection services)
    {
        services.AddSingleton<AccountsViewModel>();
        services.AddSingleton<RepositoriesViewModel>();
        services.AddSingleton<RulesViewModel>();
        services.AddSingleton<SshViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();

        return services;
    }
}
