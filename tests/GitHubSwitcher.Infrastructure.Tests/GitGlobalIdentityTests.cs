using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Infrastructure.Git;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Infrastructure.Tests;

public sealed class GitGlobalIdentityTests
{
    [Fact]
    public async Task SetGlobalIdentityAsync_RunsGitConfigGlobalForNameAndEmail()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, string.Empty, string.Empty));

        var adapter = new GitAdapter(runner, NullLogger<GitAdapter>.Instance);

        var result = await adapter.SetGlobalIdentityAsync("Alice Dev", "alice@company.example");

        Assert.True(result.IsSuccess);
        await runner.Received(1).RunAsync(
            Arg.Is<ProcessRunRequest>(r =>
                r.FileName == "git" &&
                r.WorkingDirectory == null &&
                r.Arguments.SequenceEqual(new[] { "config", "--global", "user.name", "Alice Dev" })),
            Arg.Any<CancellationToken>());
        await runner.Received(1).RunAsync(
            Arg.Is<ProcessRunRequest>(r =>
                r.FileName == "git" &&
                r.WorkingDirectory == null &&
                r.Arguments.SequenceEqual(new[] { "config", "--global", "user.email", "alice@company.example" })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetGlobalIdentityAsync_WithoutValues_Fails()
    {
        var runner = Substitute.For<IProcessRunner>();
        var adapter = new GitAdapter(runner, NullLogger<GitAdapter>.Instance);

        var result = await adapter.SetGlobalIdentityAsync(null, " ");

        Assert.False(result.IsSuccess);
        await runner.DidNotReceive().RunAsync(
            Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetGlobalIdentityAsync_ReadsGlobalConfigValues()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(
                Arg.Is<ProcessRunRequest>(r =>
                    r.Arguments.SequenceEqual(new[] { "config", "--global", "user.name" })),
                Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "Alice Dev\n", string.Empty));
        runner.RunAsync(
                Arg.Is<ProcessRunRequest>(r =>
                    r.Arguments.SequenceEqual(new[] { "config", "--global", "user.email" })),
                Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "alice@company.example\n", string.Empty));

        var adapter = new GitAdapter(runner, NullLogger<GitAdapter>.Instance);

        var identity = await adapter.GetGlobalIdentityAsync();

        Assert.Equal("Alice Dev", identity.UserName);
        Assert.Equal("alice@company.example", identity.UserEmail);
    }

    [Fact]
    public async Task GetGlobalIdentityAsync_UnsetValues_ReturnsNulls()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(1, string.Empty, "unset"));

        var adapter = new GitAdapter(runner, NullLogger<GitAdapter>.Instance);

        var identity = await adapter.GetGlobalIdentityAsync();

        Assert.Null(identity.UserName);
        Assert.Null(identity.UserEmail);
    }
}