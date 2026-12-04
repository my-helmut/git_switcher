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

        var service = new AccountManagementService(gh, store, NullLogger<AccountManagementService>.Instance);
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
        var service = new AccountManagementService(gh, store, NullLogger<AccountManagementService>.Instance);

        var result = await service.SwitchAccountAsync("alice-work");

        Assert.True(result.IsSuccess);
        Assert.Equal("alice-work", service.ActiveAccount?.Username);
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

        var service = new AccountManagementService(gh, store, NullLogger<AccountManagementService>.Instance);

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
