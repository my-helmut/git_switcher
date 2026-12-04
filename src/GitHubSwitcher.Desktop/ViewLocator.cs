using Avalonia.Controls;
using Avalonia.Controls.Templates;
using GitHubSwitcher.Desktop.Views;
using GitHubSwitcher.Presentation.ViewModels;

namespace GitHubSwitcher.Desktop;

public sealed class ViewLocator : IDataTemplate
{
    public Control? Build(object? param)
    {
        return param switch
        {
            AccountsViewModel => new AccountsView(),
            RepositoriesViewModel => new RepositoriesView(),
            RulesViewModel => new RulesView(),
            SshViewModel => new SshView(),
            SettingsViewModel => new SettingsView(),
            _ => new TextBlock { Text = $"Keine Ansicht gefunden für: {param?.GetType().Name}" }
        };
    }

    public bool Match(object? data) => data is ViewModelBase;
}
