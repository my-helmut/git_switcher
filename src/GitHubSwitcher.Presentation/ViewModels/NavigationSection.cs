namespace GitHubSwitcher.Presentation.ViewModels;

public enum NavigationSection
{
    Accounts = 0,
    Repositories = 1,
    Rules = 2,
    Ssh = 3,
    Settings = 4
}

public sealed record NavigationItem(
    NavigationSection Section,
    string Title,
    string Subtitle);
