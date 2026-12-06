using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Core.Tests;

public sealed class AccountManagementServiceTests
{
    [Fact]
    public async Task RefreshAsync_LoadsAccountsAndProfilesAndRaisesAccountsChanged()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new GitHubCliAvailability(true, "2.67.0", true));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([
                new GitHubAccount("alice-private", "github.com", true, "https", true, ["repo"]),
                new GitHubAccount("alice-work", "github.com", false, "ssh", true, ["repo"])
            ]);

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>())
            .Returns(new AppSettings
            {
                AccountProfiles =
                [
                    new AccountProfileSettings
                    {
                        Username = "alice-work",
                        DisplayLabel = "Firma",
                        GitUserName = "Alice Work",
                        GitUserEmail = "alice@work.example"
                    }
                ]
            });

        var service = new AccountManagementService(
            gh,
            store,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);
        IReadOnlyList<GitHubAccount>? raisedAccounts = null;
        service.AccountsChanged += (_, list) => raisedAccounts = list;

        var snapshot = await service.RefreshAsync();

        Assert.True(snapshot.CliAvailability.IsInstalled);
        Assert.Equal(2, snapshot.Accounts.Count);
        Assert.NotNull(raisedAccounts);
        Assert.Equal("alice-private", service.ActiveAccount?.Username);
        Assert.True(snapshot.Profiles.ContainsKey("github.com/alice-work"));
    }

    [Fact]
    public async Task SwitchAccountAsync_CallsAdapterAndRefreshesActiveAccount()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.SwitchAccountAsync("alice-work", "github.com", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Switched"));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([
                new GitHubAccount("alice-private", "github.com", false, "https", true, ["repo"]),
                new GitHubAccount("alice-work", "github.com", true, "ssh", true, ["repo"])
            ]);

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings());
        var service = new AccountManagementService(
            gh,
            store,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);

        var result = await service.SwitchAccountAsync("alice-work");

        Assert.True(result.IsSuccess);
        Assert.Equal("alice-work", service.ActiveAccount?.Username);
    }

    [Fact]
    public async Task SwitchAccountAsync_SyncsGlobalIdentityByDefault()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.SwitchAccountAsync("alice-work", "github.com", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Switched"));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new GitHubAccount("alice-work", "github.com", true, "https", true, ["repo"])]);

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            AccountProfiles =
            [
                new AccountProfileSettings
                {
                    Username = "alice-work",
                    GitUserName = "Alice Work",
                    GitUserEmail = "alice@work.example"
                }
            ]
        });

        var git = Substitute.For<IGitAdapter>();
        git.SetGlobalIdentityAsync("Alice Work", "alice@work.example", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Identity updated"));

        var service = new AccountManagementService(
            gh,
            store,
            git,
            NullLogger<AccountManagementService>.Instance);

        var result = await service.SwitchAccountAsync("alice-work");

        Assert.True(result.IsSuccess);
        Assert.True(result.IdentityUpdated);
        await git.Received(1).SetGlobalIdentityAsync(
            "Alice Work", "alice@work.example", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SwitchAccountAsync_WhenSyncDisabled_SkipsGitConfig()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.SwitchAccountAsync("alice-work", "github.com", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Switched"));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new GitHubAccount("alice-work", "github.com", true, "https", true, ["repo"])]);

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            SyncGitIdentityOnSwitch = false,
            AccountProfiles =
            [
                new AccountProfileSettings
                {
                    Username = "alice-work",
                    GitUserName = "Alice Work",
                    GitUserEmail = "alice@work.example"
                }
            ]
        });

        var git = Substitute.For<IGitAdapter>();
        var service = new AccountManagementService(
            gh,
            store,
            git,
            NullLogger<AccountManagementService>.Instance);

        var result = await service.SwitchAccountAsync("alice-work");

        Assert.True(result.IsSuccess);
        Assert.False(result.IdentityUpdated);
        await git.DidNotReceive().SetGlobalIdentityAsync(
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SwitchAccountAsync_WithoutProfile_SucceedsWithWarning()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.SwitchAccountAsync("alice-work", "github.com", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Switched"));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new GitHubAccount("alice-work", "github.com", true, "https", true, ["repo"])]);

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings());

        var git = Substitute.For<IGitAdapter>();
        var service = new AccountManagementService(
            gh,
            store,
            git,
            NullLogger<AccountManagementService>.Instance);

        var result = await service.SwitchAccountAsync("alice-work");

        Assert.True(result.IsSuccess);
        Assert.False(result.IdentityUpdated);
        Assert.Contains(result.Warnings, w => w.Contains("kein Git-Profil", StringComparison.Ordinal));
        await git.DidNotReceive().SetGlobalIdentityAsync(
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SwitchAccountAsync_WhenGitFails_ReturnsFailureAfterSwitch()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.SwitchAccountAsync("alice-work", "github.com", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Switched"));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new GitHubAccount("alice-work", "github.com", true, "https", true, ["repo"])]);

        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            AccountProfiles =
            [
                new AccountProfileSettings
                {
                    Username = "alice-work",
                    GitUserName = "Alice Work",
                    GitUserEmail = "alice@work.example"
                }
            ]
        });

        var git = Substitute.For<IGitAdapter>();
        git.SetGlobalIdentityAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Fail("git config fehlgeschlagen."));

        var service = new AccountManagementService(
            gh,
            store,
            git,
            NullLogger<AccountManagementService>.Instance);

        var result = await service.SwitchAccountAsync("alice-work");

        Assert.False(result.IsSuccess);
        Assert.Contains("globale Git-Identität", result.Message, StringComparison.Ordinal);
        await gh.Received(1).SwitchAccountAsync("alice-work", "github.com", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveAccountProfileAsync_UpsertsProfileWithoutDuplicating()
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        var store = Substitute.For<ISettingsStore>();
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            AccountProfiles =
            [
                new AccountProfileSettings { Username = "alice", GitUserName = "Old Name" }
            ]
        });

        var service = new AccountManagementService(
            gh,
            store,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);

        await service.SaveAccountProfileAsync(new AccountProfileSettings
        {
            Username = "alice",
            GitUserName = "New Name",
            GitUserEmail = "alice@new.example"
        });

        await store.Received(1).SaveAsync(
            Arg.Is<AppSettings>(s =>
                s.AccountProfiles.Count == 1 &&
                s.AccountProfiles[0].GitUserName == "New Name" &&
                s.AccountProfiles[0].GitUserEmail == "alice@new.example"),
            Arg.Any<CancellationToken>());
    }
}
