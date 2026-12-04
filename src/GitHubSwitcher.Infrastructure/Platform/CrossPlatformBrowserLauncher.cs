using System.Diagnostics;
using System.Runtime.InteropServices;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Infrastructure.Platform;

public sealed class CrossPlatformBrowserLauncher : IBrowserLauncher
{
    private readonly ILogger<CrossPlatformBrowserLauncher> _logger;

    public CrossPlatformBrowserLauncher(ILogger<CrossPlatformBrowserLauncher> logger)
    {
        _logger = logger;
    }

    public Task<bool> OpenUrlAsync(
        string url,
        AccountProfileSettings? profile = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            _logger.LogWarning("Rejected non-HTTP(S) URL for browser launch: '{Url}'.", url);
            return Task.FromResult(false);
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(profile?.BrowserExecutable))
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = profile.BrowserExecutable,
                    UseShellExecute = false
                };

                if (!string.IsNullOrWhiteSpace(profile.BrowserArgumentsTemplate))
                {
                    var expanded = profile.BrowserArgumentsTemplate.Replace("{url}", uri.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
                    startInfo.Arguments = expanded;
                    if (!profile.BrowserArgumentsTemplate.Contains("{url}", StringComparison.OrdinalIgnoreCase))
                    {
                        startInfo.Arguments = $"{expanded} \"{uri.AbsoluteUri}\"";
                    }
                }
                else
                {
                    startInfo.ArgumentList.Add(uri.AbsoluteUri);
                }

                System.Diagnostics.Process.Start(startInfo);
                return Task.FromResult(true);
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                System.Diagnostics.Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                System.Diagnostics.Process.Start("open", uri.AbsoluteUri);
            }
            else
            {
                System.Diagnostics.Process.Start("xdg-open", uri.AbsoluteUri);
            }

            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open URL '{Url}' in browser.", uri.AbsoluteUri);
            return Task.FromResult(false);
        }
    }
}
