using GitHubSwitcher.Cli.Commands;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Xunit;

namespace GitHubSwitcher.Cli.Tests;

public sealed class ListCommandTests
{
    private static AppSettings SettingsWithProfile(
        string username,
        string? name,
        string? email) =>
        new()
        {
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
    public async Task List_MarksActiveAccountAndShowsMatchingIdentity()
    {
        var (service, _, _) = TestData.CreateAccountService(
            [
                TestData.Account("alice-private", active: true),
                TestData.Account("alice-work")
            ],
            SettingsWithProfile("alice-private", "Alice Private", "alice@private.example"));

        var git = TestData.CreateGitAdapter(identity: new GitIdentity("Alice Private", "alice@private.example"));
        var output = new FakeConsoleOutput();
        var command = new ListCommand(service, git, output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.List), CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("*  alice-private", output.StdOut);
        Assert.Contains("alice-work", output.StdOut);
        Assert.Contains("IDENTITY", output.StdOut);
        Assert.Contains("ok", output.StdOut);
        Assert.DoesNotContain("mismatch", output.StdOut);
    }

    [Fact]
    public async Task List_ShowsMismatchWhenGlobalIdentityDiffers()
    {
        var (service, _, _) = TestData.CreateAccountService(
            [TestData.Account("alice", active: true)],
            SettingsWithProfile("alice", "Alice", "alice@private.example"));

        var git = TestData.CreateGitAdapter(identity: new GitIdentity("Alice", "other@example.com"));
        var output = new FakeConsoleOutput();
        var command = new ListCommand(service, git, output);

        await command.ExecuteAsync(new ParsedCommand(CliCommand.List), CancellationToken.None);

        Assert.Contains("mismatch", output.StdOut);
    }

    [Fact]
    public async Task List_WithoutProfile_ShowsDash()
    {
        var (service, _, _) = TestData.CreateAccountService([TestData.Account("alice", active: true)]);

        var git = TestData.CreateGitAdapter(identity: new GitIdentity("Alice", "alice@example.com"));
        var output = new FakeConsoleOutput();
        var command = new ListCommand(service, git, output);

        await command.ExecuteAsync(new ParsedCommand(CliCommand.List), CancellationToken.None);

        Assert.Contains("  -", output.StdOut);
    }

    [Fact]
    public async Task List_Json_ContainsAccountFields()
    {
        var (service, _, _) = TestData.CreateAccountService(
            [TestData.Account("alice", active: true, protocol: "ssh")],
            SettingsWithProfile("alice", "Alice", "alice@example.com"));

        var git = TestData.CreateGitAdapter(identity: new GitIdentity("Alice", "alice@example.com"));
        var output = new FakeConsoleOutput();
        var command = new ListCommand(service, git, output);

        await command.ExecuteAsync(new ParsedCommand(CliCommand.List, Json: true), CancellationToken.None);

        Assert.Contains("\"username\":\"alice\"", output.StdOut);
        Assert.Contains("\"protocol\":\"ssh\"", output.StdOut);
        Assert.Contains("\"active\":true", output.StdOut);
        Assert.Contains("\"identity\":\"ok\"", output.StdOut);
    }

    [Fact]
    public async Task List_WithoutGh_ReturnsGhUnavailable()
    {
        var (service, _, _) = TestData.CreateAccountService(
            availability: new GitHubCliAvailability(
                false,
                null,
                false,
                "GitHub CLI (gh) wurde nicht im PATH gefunden."));

        var output = new FakeConsoleOutput();
        var command = new ListCommand(service, TestData.CreateGitAdapter(installed: false), output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.List), CancellationToken.None);

        Assert.Equal(ExitCodes.GhUnavailable, exitCode);
        Assert.Contains("nicht im PATH", output.StdErr);
    }
}