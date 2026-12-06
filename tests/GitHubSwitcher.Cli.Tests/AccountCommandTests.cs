using GitHubSwitcher.Cli.Commands;
using GitHubSwitcher.Core.Abstractions;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Cli.Tests;

public sealed class CurrentCommandTests
{
    [Fact]
    public async Task Current_PrintsActiveUsername()
    {
        var (service, _, _) = TestData.CreateAccountService([TestData.Account("alice", active: true)]);
        var output = new FakeConsoleOutput();
        var command = new CurrentCommand(service, output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.Current), CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Equal("alice\n", output.StdOut);
    }

    [Fact]
    public async Task Current_WithoutActiveAccount_ReturnsNotFound()
    {
        var (service, _, _) = TestData.CreateAccountService([TestData.Account("alice")]);
        var output = new FakeConsoleOutput();
        var command = new CurrentCommand(service, output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.Current), CancellationToken.None);

        Assert.Equal(ExitCodes.AccountNotFound, exitCode);
    }
}

public sealed class LoginCommandTests
{
    [Fact]
    public async Task Login_WithoutInteractiveTerminal_ReturnsUsageError()
    {
        var (service, gh, _) = TestData.CreateAccountService();
        var runner = Substitute.For<IProcessRunner>();
        var output = new FakeConsoleOutput { IsInteractive = false };
        var command = new LoginCommand(gh, runner, service, output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.Login), CancellationToken.None);

        Assert.Equal(ExitCodes.Usage, exitCode);
        await runner.DidNotReceive().RunInheritedAsync(
            Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_RunsGhWithInheritedStreamsAndReportsActiveAccount()
    {
        var (service, gh, _) = TestData.CreateAccountService([TestData.Account("alice", active: true)]);
        var runner = Substitute.For<IProcessRunner>();
        runner.RunInheritedAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>()).Returns(0);

        var output = new FakeConsoleOutput { IsInteractive = true };
        var command = new LoginCommand(gh, runner, service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Login, Host: "github.example.com", Ssh: true),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await runner.Received(1).RunInheritedAsync(
            Arg.Is<ProcessRunRequest>(r =>
                r.FileName == "gh" &&
                r.Arguments.SequenceEqual(new[]
                {
                    "auth", "login", "--hostname", "github.example.com", "--git-protocol", "ssh", "--web"
                })),
            Arg.Any<CancellationToken>());
        Assert.Contains("Aktiver Account: alice (github.com)", output.StdOut);
    }

    [Fact]
    public async Task Login_NonZeroExitCode_ReturnsError()
    {
        var (service, gh, _) = TestData.CreateAccountService();
        var runner = Substitute.For<IProcessRunner>();
        runner.RunInheritedAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>()).Returns(4);

        var output = new FakeConsoleOutput { IsInteractive = true };
        var command = new LoginCommand(gh, runner, service, output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.Login), CancellationToken.None);

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains("Exit-Code 4", output.StdErr);
    }
}

public sealed class LogoutCommandTests
{
    [Fact]
    public async Task Logout_WithYes_LogsOutAccount()
    {
        var (service, gh, _) = TestData.CreateAccountService([TestData.Account("alice")]);
        var output = new FakeConsoleOutput();
        var command = new LogoutCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Logout, "alice", Yes: true),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        await gh.Received(1).LogoutAccountAsync("alice", "github.com", Arg.Any<CancellationToken>());
        Assert.Contains("abgemeldet", output.StdOut);
    }

    [Fact]
    public async Task Logout_NonInteractiveWithoutYes_ReturnsUsageError()
    {
        var (service, gh, _) = TestData.CreateAccountService([TestData.Account("alice")]);
        var output = new FakeConsoleOutput { IsInteractive = false };
        var command = new LogoutCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Logout, "alice"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Usage, exitCode);
        await gh.DidNotReceive().LogoutAccountAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Logout_InteractiveCancellation_DoesNothing()
    {
        var (service, gh, _) = TestData.CreateAccountService([TestData.Account("alice")]);
        var output = new FakeConsoleOutput { IsInteractive = true, ConfirmResult = false };
        var command = new LogoutCommand(service, output);

        var exitCode = await command.ExecuteAsync(
            new ParsedCommand(CliCommand.Logout, "alice"),
            CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("Abgebrochen.", output.StdOut);
        await gh.DidNotReceive().LogoutAccountAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}

public sealed class StatusCommandTests
{
    [Fact]
    public async Task Status_PrintsDiagnostics()
    {
        var (service, _, store) = TestData.CreateAccountService([TestData.Account("alice", active: true)]);
        var git = TestData.CreateGitAdapter(identity: new GitIdentity("Alice", "alice@example.com"));
        var output = new FakeConsoleOutput();
        var command = new StatusCommand(service, git, store, output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.Status), CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("2.67.0", output.StdOut);
        Assert.Contains("Aktiver Account : alice (github.com)", output.StdOut);
        Assert.Contains("Git global     : Alice <alice@example.com>", output.StdOut);
        Assert.Contains(@"C:\settings\settings.json", output.StdOut);
    }

    [Fact]
    public async Task Status_WithoutGh_ReturnsGhUnavailable()
    {
        var (service, _, store) = TestData.CreateAccountService(
            availability: new GitHubCliAvailability(false, null, false, "gh fehlt"));
        var git = TestData.CreateGitAdapter(installed: false);
        var output = new FakeConsoleOutput();
        var command = new StatusCommand(service, git, store, output);

        var exitCode = await command.ExecuteAsync(new ParsedCommand(CliCommand.Status), CancellationToken.None);

        Assert.Equal(ExitCodes.GhUnavailable, exitCode);
        Assert.Contains("gh             : nicht gefunden", output.StdOut);
        Assert.Contains("gh fehlt", output.StdErr);
    }
}