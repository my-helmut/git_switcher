using GitHubSwitcher.Presentation.ViewModels;

namespace GitHubSwitcher.Presentation.Abstractions;

public interface IDialogService
{
    Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmButtonText = "Bestätigen",
        string cancelButtonText = "Abbrechen");

    Task<bool> ShowOAuthLoginDialogAsync(OAuthLoginDialogViewModel viewModel);

    Task<string?> PickFolderAsync(string title);
}
