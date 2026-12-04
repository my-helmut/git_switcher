using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using GitHubSwitcher.Desktop.Views;
using GitHubSwitcher.Presentation.Abstractions;
using GitHubSwitcher.Presentation.ViewModels;

namespace GitHubSwitcher.Desktop.Services;

public sealed class AvaloniaDialogService : IDialogService
{
    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmButtonText = "Bestätigen",
        string cancelButtonText = "Abbrechen")
    {
        return Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var owner = GetMainWindow();
            var result = false;

            var dialog = new Window
            {
                Title = title,
                Width = 440,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                WindowStartupLocation = owner is not null
                    ? WindowStartupLocation.CenterOwner
                    : WindowStartupLocation.CenterScreen
            };

            var confirmButton = new Button
            {
                Content = confirmButtonText,
                MinWidth = 100
            };
            confirmButton.Click += (_, _) =>
            {
                result = true;
                dialog.Close();
            };

            var cancelButton = new Button
            {
                Content = cancelButtonText,
                MinWidth = 100
            };
            cancelButton.Click += (_, _) => dialog.Close();

            dialog.Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new TextBlock
                    {
                        Text = message,
                        TextWrapping = TextWrapping.Wrap
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 10,
                        Children = { cancelButton, confirmButton }
                    }
                }
            };

            if (owner is not null)
            {
                await dialog.ShowDialog(owner);
            }
            else
            {
                dialog.Show();
            }

            return result;
        });
    }

    public Task<bool> ShowOAuthLoginDialogAsync(OAuthLoginDialogViewModel viewModel)
    {
        return Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var owner = GetMainWindow();
            var dialog = new OAuthLoginDialog
            {
                DataContext = viewModel
            };

            var result = false;
            viewModel.RequestClose += (_, completed) =>
            {
                result = completed;
                dialog.Close();
            };

            dialog.Closing += (_, _) => viewModel.CancelIfRunning();

            if (owner is not null)
            {
                await dialog.ShowDialog(owner);
            }
            else
            {
                dialog.Show();
            }

            return result || viewModel.IsCompleted;
        });
    }

    public Task<string?> PickFolderAsync(string title)
    {
        return Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var owner = GetMainWindow();
            if (owner is null)
            {
                return null;
            }

            var topLevel = TopLevel.GetTopLevel(owner);
            if (topLevel?.StorageProvider is null)
            {
                return null;
            }

            var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false
            });

            var first = folders.FirstOrDefault();
            return first?.TryGetLocalPath();
        });
    }

    private static Window? GetMainWindow() =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
}
