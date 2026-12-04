namespace GitHubSwitcher.Presentation.Abstractions;

public interface IClipboardService
{
    Task SetTextAsync(string text, CancellationToken cancellationToken = default);
}
