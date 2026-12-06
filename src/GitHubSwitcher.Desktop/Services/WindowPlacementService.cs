using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Desktop.Services;

/// <summary>
/// Loads, applies, and persists the size and position of the main window so that the desktop
/// application reopens with the same geometry across sessions.
/// </summary>
public sealed class WindowPlacementService
{
    private const double MinimumRestorableWidth = 320;
    private const double MinimumRestorableHeight = 240;
    private const int TitleBarProbeOffsetX = 32;
    private const int TitleBarProbeOffsetY = 12;

    private readonly ISettingsStore _settingsStore;
    private readonly ILogger<WindowPlacementService> _logger;
    private readonly DispatcherTimer _captureTimer;

    private WindowPlacementSettings? _lastNormalPlacement;
    private Window? _trackedWindow;

    public WindowPlacementService(
        ISettingsStore settingsStore,
        ILogger<WindowPlacementService> logger)
    {
        _settingsStore = settingsStore;
        _logger = logger;

        // Delay captures slightly: when Windows maximizes a window, resize events can arrive
        // before Avalonia reports the new WindowState. Checking after the message has been
        // processed keeps the last real normal placement instead of the maximized bounds.
        _captureTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _captureTimer.Tick += (_, _) =>
        {
            _captureTimer.Stop();
            if (_trackedWindow is not null)
            {
                CaptureNormalPlacement(_trackedWindow);
            }
        };
    }

    public WindowPlacementSettings? Load()
    {
        try
        {
            // Run the async settings load on the thread pool; blocking the UI thread on a task
            // that might capture the UI synchronization context can deadlock the dispatcher.
            return Task.Run(async () => await _settingsStore.LoadAsync().ConfigureAwait(false))
                .GetAwaiter()
                .GetResult()
                .WindowPlacement;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load the saved main window placement.");
            return null;
        }
    }

    public void Restore(Window window, WindowPlacementSettings? placement)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (placement is null || !TryNormalize(window, placement, out var normalized))
        {
            AttachTracking(window);
            return;
        }

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Width = normalized.Width;
        window.Height = normalized.Height;
        window.Position = new PixelPoint(normalized.X, normalized.Y);

        _lastNormalPlacement = normalized;
        AttachTracking(window);

        window.Opened += (_, _) =>
        {
            EnsureVisible(window);

            if (placement.IsMaximized)
            {
                window.WindowState = WindowState.Maximized;
            }
        };
    }

    public async Task SaveAsync(Window window, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(window);

        CaptureNormalPlacement(window);

        if (_lastNormalPlacement is null)
        {
            return;
        }

        var placement = _lastNormalPlacement with
        {
            IsMaximized = window.WindowState == WindowState.Maximized
        };

        try
        {
            var latest = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _settingsStore
                .SaveAsync(latest with { WindowPlacement = placement }, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not persist the main window placement.");
        }
    }

    private static bool TryNormalize(
        Window window,
        WindowPlacementSettings placement,
        out WindowPlacementSettings normalized)
    {
        normalized = placement;

        if (!double.IsFinite(placement.Width) || !double.IsFinite(placement.Height))
        {
            return false;
        }

        var minWidth = window.MinWidth > 0 ? window.MinWidth : MinimumRestorableWidth;
        var minHeight = window.MinHeight > 0 ? window.MinHeight : MinimumRestorableHeight;

        normalized = placement with
        {
            Width = Math.Max(placement.Width, minWidth),
            Height = Math.Max(placement.Height, minHeight)
        };

        return true;
    }

    private void AttachTracking(Window window)
    {
        _trackedWindow = window;

        window.Opened += (_, _) => CaptureNormalPlacement(window);
        window.PositionChanged += (_, _) => ScheduleCapture();
        window.Resized += (_, _) => ScheduleCapture();
        window.Closing += (_, _) =>
        {
            _captureTimer.Stop();
            CaptureNormalPlacement(window);
        };
    }

    private void ScheduleCapture()
    {
        _captureTimer.Stop();
        _captureTimer.Start();
    }

    private void CaptureNormalPlacement(Window window)
    {
        if (window.WindowState != WindowState.Normal)
        {
            return;
        }

        var clientSize = window.ClientSize;
        if (!double.IsFinite(clientSize.Width) || !double.IsFinite(clientSize.Height) ||
            clientSize.Width <= 0 || clientSize.Height <= 0)
        {
            return;
        }

        _lastNormalPlacement = new WindowPlacementSettings
        {
            X = window.Position.X,
            Y = window.Position.Y,
            Width = clientSize.Width,
            Height = clientSize.Height
        };
    }

    private void EnsureVisible(Window window)
    {
        if (window.WindowState != WindowState.Normal)
        {
            return;
        }

        try
        {
            var screens = window.Screens;
            var position = window.Position;
            var probe = new PixelPoint(position.X + TitleBarProbeOffsetX, position.Y + TitleBarProbeOffsetY);

            if (screens.All.Any(screen => screen.WorkingArea.Contains(probe)))
            {
                return;
            }

            var primary = screens.Primary;
            if (primary is null)
            {
                return;
            }

            var area = primary.WorkingArea;
            var widthInPixels = (int)Math.Round(window.ClientSize.Width * primary.Scaling);
            var heightInPixels = (int)Math.Round(window.ClientSize.Height * primary.Scaling);

            window.Position = new PixelPoint(
                area.X + Math.Max(0, (area.Width - widthInPixels) / 2),
                area.Y + Math.Max(0, (area.Height - heightInPixels) / 2));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not verify that the restored main window placement is on a screen.");
        }
    }
}
