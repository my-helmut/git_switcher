using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using GitHubSwitcher.Core;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;
using GitHubSwitcher.Desktop.Services;
using GitHubSwitcher.Desktop.Views;
using GitHubSwitcher.Infrastructure;
using GitHubSwitcher.Presentation;
using GitHubSwitcher.Presentation.Abstractions;
using GitHubSwitcher.Presentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Desktop;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private TrayIcon? _trayIcon;
    private MainWindow? _mainWindow;
    private WindowPlacementService? _windowPlacementService;
    private bool _isExplicitExit;
    private bool _isShutdownInProgress;
    private bool _allowWindowClose;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var mainViewModel = _serviceProvider.GetRequiredService<MainWindowViewModel>();
            var accountService = _serviceProvider.GetRequiredService<AccountManagementService>();
            _windowPlacementService = _serviceProvider.GetRequiredService<WindowPlacementService>();

            mainViewModel.ThemeChanged += (_, theme) => Dispatcher.UIThread.Post(() => ApplyTheme(theme));

            _mainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };

            _windowPlacementService.Restore(_mainWindow, _windowPlacementService.Load());

            _mainWindow.Closing += async (_, args) =>
            {
                if (_allowWindowClose)
                {
                    return;
                }

                if (!_isExplicitExit && mainViewModel.MinimizeToTrayOnClose)
                {
                    args.Cancel = true;
                    _mainWindow.Hide();
                    _ = _windowPlacementService.SaveAsync(_mainWindow);
                    return;
                }

                args.Cancel = true;
                await RequestShutdownAsync(desktop);
            };

            desktop.MainWindow = _mainWindow;
            desktop.Exit += (_, _) =>
            {
                _trayIcon?.Dispose();
                _serviceProvider?.Dispose();
            };

            InitializeTrayIcon(desktop, mainViewModel, accountService);

            _ = mainViewModel.InitializeAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
        });

        services.AddGitHubSwitcherCore();
        services.AddGitHubSwitcherInfrastructure();
        services.AddGitHubSwitcherPresentation();

        services.AddSingleton<IClipboardService, AvaloniaClipboardService>();
        services.AddSingleton<IDialogService, AvaloniaDialogService>();
        services.AddSingleton<WindowPlacementService>();
    }

    private async Task RequestShutdownAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (_isShutdownInProgress)
        {
            return;
        }

        _isShutdownInProgress = true;

        try
        {
            if (_mainWindow is not null && _windowPlacementService is not null)
            {
                await _windowPlacementService.SaveAsync(_mainWindow);
            }
        }
        finally
        {
            _allowWindowClose = true;
            desktop.Shutdown();
        }
    }

    private void InitializeTrayIcon(
        IClassicDesktopStyleApplicationLifetime desktop,
        MainWindowViewModel viewModel,
        AccountManagementService accountService)
    {
        var activeAccountItem = new NativeMenuItem($"Aktiv: {viewModel.ActiveAccountDisplay}")
        {
            IsEnabled = false
        };

        var switchMenu = new NativeMenu();
        var switchMenuItem = new NativeMenuItem("Account wechseln")
        {
            Menu = switchMenu
        };

        var showItem = new NativeMenuItem("Fenster öffnen");
        showItem.Click += (_, _) => ShowMainWindow();

        var exitItem = new NativeMenuItem("Beenden");
        exitItem.Click += async (_, _) =>
        {
            _isExplicitExit = true;
            await RequestShutdownAsync(desktop);
        };

        var menu = new NativeMenu
        {
            activeAccountItem,
            switchMenuItem,
            new NativeMenuItemSeparator(),
            showItem,
            exitItem
        };

        WindowIcon? icon = null;
        var iconUri = new Uri("avares://GitHubSwitcher.Desktop/Assets/app-icon.png");
        if (AssetLoader.Exists(iconUri))
        {
            using var stream = AssetLoader.Open(iconUri);
            icon = new WindowIcon(stream);
        }

        _trayIcon = new TrayIcon
        {
            ToolTipText = "GitHub Account Switcher",
            Icon = icon,
            Menu = menu,
            IsVisible = true
        };
        _trayIcon.Clicked += (_, _) => ShowMainWindow();

        void RebuildTrayAccounts(IReadOnlyList<GitHubAccount> accounts)
        {
            Dispatcher.UIThread.Post(() =>
            {
                switchMenu.Items.Clear();
                if (accounts.Count == 0)
                {
                    switchMenu.Items.Add(new NativeMenuItem("Keine Konten verfügbar") { IsEnabled = false });
                }
                else
                {
                    foreach (var account in accounts)
                    {
                        var label = account.IsActive
                            ? $"● {account.Username} ({account.Host})"
                            : $"{account.Username} ({account.Host})";

                        var item = new NativeMenuItem(label)
                        {
                            IsEnabled = !account.IsActive
                        };
                        item.Click += (_, _) => _ = viewModel.SwitchAccountFromTrayAsync(account.Username, account.Host);
                        switchMenu.Items.Add(item);
                    }
                }

                activeAccountItem.Header = $"Aktiv: {viewModel.ActiveAccountDisplay}";
                if (_trayIcon is not null)
                {
                    _trayIcon.ToolTipText = $"GitHub Account Switcher ({viewModel.ActiveAccountDisplay})";
                }
            });
        }

        accountService.AccountsChanged += (_, accounts) => RebuildTrayAccounts(accounts);
        RebuildTrayAccounts(accountService.CachedAccounts);

        var icons = new TrayIcons { _trayIcon };
        TrayIcon.SetIcons(this, icons);
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    private void ApplyTheme(string theme)
    {
        RequestedThemeVariant = theme.ToLowerInvariant() switch
        {
            "light" => ThemeVariant.Light,
            "dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}
