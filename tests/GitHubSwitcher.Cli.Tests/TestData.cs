using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace GitHubSwitcher.Cli.Tests;

internal static class TestData
{
    public static GitHubAccount Account(
        string username,
        bool active = false,
        string host = "github.com",
        string protocol = "https",
        bool tokenValid = true) =>
        new(username, host, active, protocol, tokenValid, ["repo"]);

    public static (
        AccountManagementService Service,
        IGitHubCliAdapter Gh,
        ISettingsStore Store) CreateAccountService(
        IReadOnlyList<GitHubAccount>? accounts = null,
        AppSettings? settings = null,
        GitHubCliAvailability? availability = null,
        IGitAdapter? gitAdapter = null)
    {
        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(availability ?? new GitHubCliAvailability(true, "2.67.0", true));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns(accounts ?? []);
        gh.SwitchAccountAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("umgeschaltet"));
        gh.LogoutAccountAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("abgemeldet"));

        var store = Substitute.For<ISettingsStore>();
        store.SettingsFilePath.Returns(@"C:\settings\settings.json");
        store.LoadAsync(Arg.Any<CancellationToken>()).Returns(settings ?? new AppSettings());

        var git = gitAdapter ?? CreateGitAdapter();
        var service = new AccountManagementService(
            gh,
            store,
            git,
            NullLogger<AccountManagementService>.Instance);

        return (service, gh, store);
    }

    public static IGitAdapter CreateGitAdapter(
        bool installed = true,
        GitIdentity? identity = null)
    {
        var git = Substitute.For<IGitAdapter>();
        git.CheckAvailabilityAsync(Arg.Any<CancellationToken>())
            .Returns(new ToolAvailability("git", installed, installed ? "2.43.0" : null));
        git.GetGlobalIdentityAsync(Arg.Any<CancellationToken>())
            .Returns(identity ?? new GitIdentity(null, null));
        git.SetGlobalIdentityAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Git-Identität aktualisiert."));

        return git;
    }
}