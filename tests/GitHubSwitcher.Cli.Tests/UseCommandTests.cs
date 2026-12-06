using GitHubSwitcher.Cli.Commands;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Cli.Tests;

public sealed class UseCommandTests
{
    private static AppSettings SettingsWithProfile(
        string username = "alice-work",
        string? name = "Alice Work",
        string? email = "alice@work.example",
        bool syncGitIdentity = true) =>
        new()
        {
            SyncGitIdentityOnSwitch = syncGitIdentity,
            AccountProfiles =
            [
                new AccountProfileSettings
                {
                    Username = username,
                    GitUserName = name,
                    GitUserEmail = email
                }
            ]
        };

    [Fact]
    public async Task Use_SwitchesAccountAndSetsGlobalIdentity()
    {
        var git = TestData.CreateGitAdapter();
        var (service, gh, _) = TestData.CreateAccountService(
            [TestData.Account("alice-work", active: true)],
            SettingsWithProfile(),
            gitAdapter: git);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice-work"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await gh.Received(1).SwitchAccountAsync("alice-work", "github.com", Arg.Any<CancellationToken>());
        await git.Received(1).SetGlobalIdentityAsync(
            "Alice Work", "alice@work.example", Arg.Any<CancellationToken>());

        Assert.Contains("Aktiver Account: alice-work (github.com)", output.StdOut);
        Assert.Contains("Git-Identität (global): Alice Work <alice@work.example>", output.StdOut);
    }

    [Fact]
    public async Task Use_IgnoresDesktopSettingAndAlwaysSwitchesIdentity()
    {
        var git = TestData.CreateGitAdapter();
        var (service, _, _) = TestData.CreateAccountService(
            [TestData.Account("alice-work")],
            SettingsWithProfile(syncGitIdentity: false),
            gitAdapter: git);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice-work"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await git.Received(1).SetGlobalIdentityAsync(
            "Alice Work", "alice@work.example", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Use_WithNoIdentity_LeavesGitUntouched()
    {
        var git = TestData.CreateGitAdapter();
        var (service, _, _) = TestData.CreateAccountService(
            [TestData.Account("alice-work")],
            SettingsWithProfile(),
            gitAdapter: git);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice-work", NoIdentity: true),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await git.DidNotReceive().SetGlobalIdentityAsync(
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        Assert.Contains("Git-Identität unverändert", output.StdOut);
    }

    [Fact]
    public async Task Use_WithoutProfile_WarnsButStillSucceeds()
    {
        var git = TestData.CreateGitAdapter();
        var (service, _, _) = TestData.CreateAccountService(
            [TestData.Account("alice-work")],
            gitAdapter: git);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice-work"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await git.DidNotReceive().SetGlobalIdentityAsync(
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        Assert.Contains("kein Git-Profil", output.StdErr);
    }

    [Fact]
    public async Task Use_DryRun_DoesNotExecuteAnything()
    {
        var git = TestData.CreateGitAdapter();
        var (service, gh, _) = TestData.CreateAccountService(
            [TestData.Account("alice-work")],
            SettingsWithProfile(),
            gitAdapter: git);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice-work", DryRun: true),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await gh.DidNotReceive().SwitchAccountAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await git.DidNotReceive().SetGlobalIdentityAsync(
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        Assert.Contains("gh auth switch --hostname github.com --user alice-work", output.StdOut);
        Assert.Contains("git config --global user.name \"Alice Work\"", output.StdOut);
    }

    [Fact]
    public async Task Use_UnknownAccount_ReturnsNotFound()
    {
        var (service, gh, _) = TestData.CreateAccountService([TestData.Account("alice")]);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "bob"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.AccountNotFound, exitCode);
        Assert.Contains("nicht gefunden", output.StdErr);
        await gh.DidNotReceive().SwitchAccountAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Use_AmbiguousHosts_RequiresHostOption()
    {
        var (service, _, _) = TestData.CreateAccountService(
            [
                TestData.Account("alice", host: "github.com"),
                TestData.Account("alice", host: "github.example.com")
            ]);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.AccountNotFound, exitCode);
        Assert.Contains("mehreren Hosts", output.StdErr);
    }

    [Fact]
    public async Task Use_SelectsAccountByHost()
    {
        var (service, gh, _) = TestData.CreateAccountService(
            [
                TestData.Account("alice", host: "github.com"),
                TestData.Account("alice", host: "ghe.example.com")
            ],
            SettingsWithProfile("alice", "Alice GHE", "alice@ghe.example"));

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice", Host: "ghe.example.com"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await gh.Received(1).SwitchAccountAsync("alice", "ghe.example.com", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Use_GhTooOld_ReturnsGhUnavailable()
    {
        var (service, gh, _) = TestData.CreateAccountService(
            [TestData.Account("alice")],
            availability: new GitHubCliAvailability(true, "2.30.0", false));

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.GhUnavailable, exitCode);
        Assert.Contains("2.40.0", output.StdErr);
        await gh.DidNotReceive().SwitchAccountAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Use_GitIdentityFailure_ReturnsErrorAfterSwitch()
    {
        var git = TestData.CreateGitAdapter();
        git.SetGlobalIdentityAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Fail("git config fehlgeschlagen."));

        var (service, gh, _) = TestData.CreateAccountService(
            [TestData.Account("alice")],
            SettingsWithProfile("alice"),
            gitAdapter: git);

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Error, exitCode);
        await gh.Received(1).SwitchAccountAsync("alice", "github.com", Arg.Any<CancellationToken>());
        Assert.Contains("globale Git-Identität", output.StdErr);
    }

    [Fact]
    public async Task Use_Json_ReturnsMachineReadablePayload()
    {
        var (service, _, _) = TestData.CreateAccountService(
            [TestData.Account("alice")],
            SettingsWithProfile("alice"));

        var output = new FakeConsoleOutput();
        var command = new UseCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Use, "alice", Json: true),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("\"username\":\"alice\"", output.StdOut);
        Assert.Contains("\"identityUpdated\":true", output.StdOut);
    }
}