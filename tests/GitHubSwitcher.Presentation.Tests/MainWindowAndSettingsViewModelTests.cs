using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;
using GitHubSwitcher.Presentation.Abstractions;
using GitHubSwitcher.Presentation.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Presentation.Tests;

public sealed class MainWindowAndSettingsViewModelTests
{
    private static (MainWindowViewModel MainVm, SettingsViewModel SettingsVm, AccountManagementService AccountService) CreateSut(
        ISettingsStore settingsStore,
        IGitHubCliAdapter? ghAdapter = null)
    {
        ghAdapter ??= Substitute.For<IGitHubCliAdapter>();
        ghAdapter.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new GitHubCliAvailability(true, "2.67.0", true));
        ghAdapter.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new GitHubAccount("detlef-private", "github.com", true, "https", true, ["repo"])]);

        var gitAdapter = Substitute.For<IGitAdapter>();
        gitAdapter.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new ToolAvailability("git", true, "2.45.1"));

        var sshAdapter = Substitute.For<ISshAdapter>();
        sshAdapter.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new ToolAvailability("ssh", true, "OpenSSH_9.6"));
        sshAdapter.GetKeysAsync(Arg.Any<CancellationToken>()).Returns([]);
        sshAdapter.GetHostConfigsAsync(Arg.Any<CancellationToken>()).Returns([]);

        var accountService = new AccountManagementService(
            ghAdapter,
            settingsStore,
            gitAdapter,
            NullLogger<AccountManagementService>.Instance);
        var ruleEngine = new RuleEngineService(settingsStore);
        var discoveryService = new RepositoryDiscoveryService(gitAdapter, NullLogger<RepositoryDiscoveryService>.Instance);
        var assignmentService = new RepositoryAssignmentService(settingsStore, ruleEngine, accountService, gitAdapter);
        var sshDiagnosticsService = new SshDiagnosticsService(sshAdapter, settingsStore);

        var browser = Substitute.For<IBrowserLauncher>();
        var clipboard = Substitute.For<IClipboardService>();
        var dialogs = Substitute.For<IDialogService>();

        var accountsVm = new AccountsViewModel(accountService, browser, clipboard, dialogs);
        var reposVm = new RepositoriesViewModel(settingsStore, discoveryService, assignmentService, accountService, browser, dialogs);
        var rulesVm = new RulesViewModel(ruleEngine, accountService);
        var sshVm = new SshViewModel(sshDiagnosticsService);
        var settingsVm = new SettingsViewModel(settingsStore, ghAdapter, gitAdapter, sshAdapter);

        var mainVm = new MainWindowViewModel(
            settingsStore,
            accountService,
            accountsVm,
            reposVm,
            rulesVm,
            sshVm,
            settingsVm);

        return (mainVm, settingsVm, accountService);
    }

    [Fact]
    public async Task InitializeAsync_LoadsSettingsToolsAndActiveAccount()
    {
        var settingsStore = Substitute.For<ISettingsStore>();
        settingsStore.SettingsFilePath.Returns("/tmp/settings.json");
        settingsStore.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            Theme = "Dark",
            MinimizeToTrayOnClose = false,
            SyncGitIdentityOnSwitch = true
        });

        var (mainVm, settingsVm, _) = CreateSut(settingsStore);

        string? notifiedTheme = null;
        mainVm.ThemeChanged += (_, theme) => notifiedTheme = theme;

        await mainVm.InitializeAsync();

        Assert.Equal("Dark", mainVm.SelectedTheme);
        Assert.Equal("Dark", notifiedTheme);
        Assert.False(mainVm.MinimizeToTrayOnClose);
        Assert.True(settingsVm.SyncGitIdentityOnSwitch);
        Assert.Equal("detlef-private (github.com)", mainVm.ActiveAccountDisplay);
        Assert.Equal(3, settingsVm.ToolChecks.Count);
        Assert.All(settingsVm.ToolChecks, t => Assert.True(t.IsAvailable));
    }

    [Fact]
    public void SelectingNavigationItem_SwitchesCurrentPage()
    {
        var settingsStore = Substitute.For<ISettingsStore>();
        settingsStore.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings());
        var (mainVm, _, _) = CreateSut(settingsStore);

        mainVm.SelectedNavigationItem = mainVm.NavigationItems.First(i => i.Section == NavigationSection.Rules);

        Assert.Same(mainVm.RulesViewModel, mainVm.CurrentPage);
    }

    [Fact]
    public async Task SettingsSaveCommand_PersistsUpdatedValuesAndNotifiesMainWindow()
    {
        var settingsStore = Substitute.For<ISettingsStore>();
        settingsStore.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings());

        var (mainVm, settingsVm, _) = CreateSut(settingsStore);

        await settingsVm.LoadAsync();
        settingsVm.SelectedTheme = "Light";
        settingsVm.SyncGitIdentityOnSwitch = true;
        settingsVm.MinimizeToTrayOnClose = false;

        string? notifiedTheme = null;
        mainVm.ThemeChanged += (_, theme) => notifiedTheme = theme;

        await settingsVm.SaveCommand.ExecuteAsync(null);

        await settingsStore.Received(1).SaveAsync(
            Arg.Is<AppSettings>(s =>
                s.Theme == "Light" &&
                s.SyncGitIdentityOnSwitch &&
                !s.MinimizeToTrayOnClose),
            Arg.Any<CancellationToken>());
        Assert.Equal("Light", notifiedTheme);
        Assert.False(mainVm.MinimizeToTrayOnClose);
    }

    [Fact]
    public async Task SettingsSaveCommand_PreservesSavedWindowPlacement()
    {
        var settingsStore = Substitute.For<ISettingsStore>();
        settingsStore.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            WindowPlacement = new WindowPlacementSettings
            {
                X = 200,
                Y = 100,
                Width = 1200,
                Height = 800
            }
        });

        var (_, settingsVm, _) = CreateSut(settingsStore);

        await settingsVm.LoadAsync();
        settingsVm.SelectedTheme = "Light";
        await settingsVm.SaveCommand.ExecuteAsync(null);

        await settingsStore.Received(1).SaveAsync(
            Arg.Is<AppSettings>(s =>
                s.WindowPlacement != null &&
                s.WindowPlacement.X == 200 &&
                s.WindowPlacement.Y == 100 &&
                s.WindowPlacement.Width == 1200 &&
                s.WindowPlacement.Height == 800),
            Arg.Any<CancellationToken>());
    }
}

public sealed class AccountsViewModelTests
{
    [Fact]
    public async Task RefreshAsync_WhenGhMissing_DisplaysWarning()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new GitHubCliAvailability(false, null, false, "gh fehlt"));

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings());

        var service = new AccountManagementService(
            gh,
            store,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);
        var vm = new AccountsViewModel(
            service,
            Substitute.For<IBrowserLauncher>(),
            Substitute.For<IClipboardService>(),
            Substitute.For<IDialogService>());

        await vm.RefreshAsync();

        Assert.False(vm.IsGhAvailable);
        Assert.True(vm.HasWarning);
        Assert.Equal("gh fehlt", vm.WarningMessage);
        Assert.Empty(vm.Accounts);
    }

    [Fact]
    public async Task LogoutCommand_WhenNotConfirmed_DoesNotCallGhLogout()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new GitHubCliAvailability(true, "2.67.0", true));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new GitHubAccount("alice", "github.com", true, "https", true, ["repo"])]);

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings());

        var dialogs = Substitute.For<IDialogService>();
        dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(false);

        var service = new AccountManagementService(
            gh,
            store,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);
        var vm = new AccountsViewModel(service, Substitute.For<IBrowserLauncher>(), Substitute.For<IClipboardService>(), dialogs);

        await vm.RefreshAsync();
        await vm.Accounts[0].LogoutCommand.ExecuteAsync(null);

        await gh.DidNotReceive().LogoutAccountAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SwitchCommand_OnActiveAccount_RefreshesGitIdentity()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new GitHubCliAvailability(true, "2.67.0", true));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new GitHubAccount("alice", "github.com", true, "https", true, ["repo"])]);
        gh.SwitchAccountAsync("alice", "github.com", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Switched"));

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            AccountProfiles =
            [
                new AccountProfileSettings
                {
                    Username = "alice",
                    GitUserName = "Alice",
                    GitUserEmail = "alice@example.com"
                }
            ]
        });

        var git = Substitute.For<IGitAdapter>();
        git.SetGlobalIdentityAsync("Alice", "alice@example.com", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Identity updated"));

        var service = new AccountManagementService(
            gh,
            store,
            git,
            NullLogger<AccountManagementService>.Instance);
        var vm = new AccountsViewModel(
            service,
            Substitute.For<IBrowserLauncher>(),
            Substitute.For<IClipboardService>(),
            Substitute.For<IDialogService>());

        await vm.RefreshAsync();

        var active = Assert.Single(vm.Accounts);
        Assert.Equal("Identität aktualisieren", active.SwitchButtonText);

        await active.SwitchCommand.ExecuteAsync(null);

        await git.Received(1).SetGlobalIdentityAsync(
            "Alice", "alice@example.com", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OAuthLoginDialogViewModel_CopyCodeAndOpenBrowser_CallsClipboardAndBrowser()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        var store = Substitute.For<ISettingsStore>();
        var service = new AccountManagementService(
            gh,
            store,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);
        var browser = Substitute.For<IBrowserLauncher>();
        browser.OpenUrlAsync("https://github.com/login/device", null, Arg.Any<CancellationToken>()).Returns(true);
        var clipboard = Substitute.For<IClipboardService>();

        using var vm = new OAuthLoginDialogViewModel(service, browser, clipboard)
        {
            OneTimeCode = "1234-ABCD"
        };

        await vm.CopyCodeAndOpenBrowserCommand.ExecuteAsync(null);

        await clipboard.Received(1).SetTextAsync("1234-ABCD", Arg.Any<CancellationToken>());
        await browser.Received(1).OpenUrlAsync("https://github.com/login/device", null, Arg.Any<CancellationToken>());
    }
}

public sealed class RulesAndSshViewModelTests
{
    [Fact]
    public async Task RulesViewModel_SaveRuleAndLivePreview_WorksEndToEnd()
    {
        var savedSettings = new AppSettings();
        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(_ => savedSettings);
        store.SaveAsync(Arg.Any<AppSettings>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                savedSettings = ci.ArgAt<AppSettings>(0);
                return Task.CompletedTask;
            });

        var ruleEngine = new RuleEngineService(store);
        var accountService = new AccountManagementService(
            Substitute.For<IGitHubCliAdapter>(),
            store,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);

        var vm = new RulesViewModel(ruleEngine, accountService);
        vm.UpdateKnownRepositories([
            new LocalRepository("work-api", @"C:\Projects\work\work-api", "https://github.com/org/work-api", "main", null, null, true),
            new LocalRepository("home-app", @"C:\Projects\home\home-app", "https://github.com/me/home-app", "main", null, null, true)
        ]);

        vm.EditorName = "Work Rule";
        vm.EditorPathPattern = @"C:\Projects\work\*";
        vm.EditorAccountUsername = "company-dev";
        vm.EditorPriority = 50;

        Assert.Contains("work-api", vm.PreviewSummary);
        Assert.DoesNotContain("home-app", vm.PreviewSummary);

        await vm.SaveRuleCommand.ExecuteAsync(null);

        var rule = Assert.Single(vm.Rules);
        Assert.Equal("Work Rule", rule.Name);
        Assert.Equal("company-dev", rule.AccountUsername);
    }

    [Fact]
    public async Task SshViewModel_RefreshAndTestConnection_PopulatesDiagnosticsAndResult()
    {
        var sshAdapter = Substitute.For<ISshAdapter>();
        sshAdapter.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new ToolAvailability("ssh", true, "OpenSSH_9.6"));
        sshAdapter.GetKeysAsync(Arg.Any<CancellationToken>())
            .Returns([new SshKeyInfo("id_ed25519", "/home/u/.ssh/id_ed25519.pub", "/home/u/.ssh/id_ed25519", true, "ssh-ed25519", "u@host")]);
        sshAdapter.GetHostConfigsAsync(Arg.Any<CancellationToken>())
            .Returns([new SshHostConfig("github-work", "github.com", "git", null, true)]);
        sshAdapter.TestConnectionAsync("github-work", Arg.Any<CancellationToken>())
            .Returns(new SshConnectionTestResult("github-work", true, "alice-work", "Hi alice-work! You've successfully authenticated"));

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings());

        var vm = new SshViewModel(new SshDiagnosticsService(sshAdapter, store));

        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Single(vm.Keys);
        Assert.Contains("github-work", vm.TestableHosts);

        vm.SelectedTestHost = "github-work";
        await vm.TestConnectionCommand.ExecuteAsync(null);

        Assert.True(vm.HasConnectionTestResult);
        Assert.Contains("alice-work", vm.ConnectionTestSummary);
    }
}
