using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Infrastructure.GitHubCli;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Infrastructure.Tests;

public sealed class GhAuthStatusParserTests
{
    [Fact]
    public void ParseAccounts_ModernMultiAccountOutput_ParsesAllFields()
    {
        const string output = """
            github.com
              ✓ Logged in to github.com account detlef-private (keyring)
              - Active account: true
              - Git operations protocol: https
              - Token: gho_************************************
              - Token scopes: 'gist', 'read:org', 'repo'

              ✓ Logged in to github.com account company-dev (keyring)
              - Active account: false
              - Git operations protocol: ssh
              - Token: gho_************************************
              - Token scopes: 'repo', 'workflow'
            """;

        var accounts = GhAuthStatusParser.ParseAccounts(output);

        Assert.Equal(2, accounts.Count);

        Assert.Equal("detlef-private", accounts[0].Username);
        Assert.Equal("github.com", accounts[0].Host);
        Assert.True(accounts[0].IsActive);
        Assert.Equal("https", accounts[0].GitProtocol);
        Assert.True(accounts[0].IsTokenValid);
        Assert.Equal(["gist", "read:org", "repo"], accounts[0].TokenScopes);

        Assert.Equal("company-dev", accounts[1].Username);
        Assert.False(accounts[1].IsActive);
        Assert.Equal("ssh", accounts[1].GitProtocol);
        Assert.Equal(["repo", "workflow"], accounts[1].TokenScopes);
    }

    [Fact]
    public void ParseAccounts_LegacySingleAccountOutput_MarksAccountActive()
    {
        const string output = """
            github.com
              ✓ Logged in to github.com as alice (/home/alice/.config/gh/hosts.yml)
              ✓ Git operations for github.com configured to use ssh protocol.
              - Git operations protocol: ssh
              - Token scopes: 'repo'
            """;

        var accounts = GhAuthStatusParser.ParseAccounts(output);

        var account = Assert.Single(accounts);
        Assert.Equal("alice", account.Username);
        Assert.True(account.IsActive);
        Assert.Equal("ssh", account.GitProtocol);
    }

    [Fact]
    public void ParseAccounts_WithInvalidTokenAndAnsiColors_MarksTokenInvalid()
    {
        const string output = "\x1B[1mgithub.com\x1B[0m\n  \x1B[31mX\x1B[0m Failed to log in to github.com account expired-user (keyring)\n  - Active account: false\n  - The token in keyring is invalid.";

        var accounts = GhAuthStatusParser.ParseAccounts(output);

        var account = Assert.Single(accounts);
        Assert.Equal("expired-user", account.Username);
        Assert.False(account.IsTokenValid);
        Assert.False(account.IsActive);
    }

    [Fact]
    public void ParseAccounts_WhenNotLoggedIn_ReturnsEmpty()
    {
        var accounts = GhAuthStatusParser.ParseAccounts("You are not logged into any GitHub hosts. To log in, run: gh auth login");
        Assert.Empty(accounts);
    }

    [Theory]
    [InlineData("gh version 2.67.0 (2025-02-11)\nhttps://github.com/cli/cli/releases/tag/v2.67.0", "2.67.0", true)]
    [InlineData("gh version 2.40.0 (2023-12-13)", "2.40.0", true)]
    [InlineData("gh version 2.39.1 (2023-11-28)", "2.39.1", false)]
    public void ParseVersion_DetectsVersionAndSwitchSupport(string output, string expectedVersion, bool expectedSupport)
    {
        var (version, supportsSwitch) = GhAuthStatusParser.ParseVersion(output);

        Assert.Equal(expectedVersion, version);
        Assert.Equal(expectedSupport, supportsSwitch);
    }

    [Fact]
    public void ExtractOAuthDetails_FindsOneTimeCodeAndUrl()
    {
        Assert.Equal("AB12-CD34", GhAuthStatusParser.TryExtractOneTimeCode("! First copy your one-time code: AB12-CD34"));
        Assert.Equal("https://github.com/login/device", GhAuthStatusParser.TryExtractVerificationUrl("Open this URL to continue in your web browser: https://github.com/login/device"));
    }
}

public sealed class GitHubCliAdapterTests
{
    [Fact]
    public async Task CheckAvailabilityAsync_WhenGhMissing_ReturnsNotInstalled()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(127, "", "not found", ExecutableNotFound: true));

        var adapter = new GitHubCliAdapter(runner, NullLogger<GitHubCliAdapter>.Instance);
        var result = await adapter.CheckAvailabilityAsync();

        Assert.False(result.IsInstalled);
        Assert.False(result.SupportsAccountSwitch);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task SwitchAccountAsync_PassesExpectedArgumentsToGh()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "Switched active account", ""));

        var adapter = new GitHubCliAdapter(runner, NullLogger<GitHubCliAdapter>.Instance);
        var result = await adapter.SwitchAccountAsync("company-dev", "github.com");

        Assert.True(result.IsSuccess);
        await runner.Received(1).RunAsync(
            Arg.Is<ProcessRunRequest>(r =>
                r.FileName == "gh" &&
                r.Arguments.SequenceEqual(new[] { "auth", "switch", "--hostname", "github.com", "--user", "company-dev" })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginWithOAuthAsync_ExtractsDeviceCodeAndAdvancesPrompt()
    {
        var interactive = new FakeInteractiveProcess();
        var runner = Substitute.For<IProcessRunner>();
        runner.StartInteractiveAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>())
            .Returns(interactive);

        var adapter = new GitHubCliAdapter(runner, NullLogger<GitHubCliAdapter>.Instance);
        var updates = new List<GitHubOAuthLoginUpdate>();
        var progress = new SyncProgress<GitHubOAuthLoginUpdate>(updates.Add);

        var loginTask = adapter.LoginWithOAuthAsync("github.com", "https", progress);

        interactive.EmitOutput("! First copy your one-time code: 9F8E-7D6C");
        interactive.EmitOutput("Press Enter to open https://github.com/login/device in your browser...");
        await interactive.WaitForInputAsync();
        interactive.Complete(0);

        var result = await loginTask;

        Assert.True(result.IsSuccess);
        Assert.Contains(updates, u => u.Stage == GitHubOAuthStage.WaitingForUserAuthorization && u.OneTimeCode == "9F8E-7D6C");
        Assert.Contains(updates, u => u.Stage == GitHubOAuthStage.Completed);
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    private sealed class FakeInteractiveProcess : IInteractiveProcess
    {
        private readonly TaskCompletionSource<int> _exitTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _inputReceivedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public event EventHandler<string>? OutputReceived;
        public event EventHandler<string>? ErrorReceived;

        public void EmitOutput(string line) => OutputReceived?.Invoke(this, line);
        public void EmitError(string line) => ErrorReceived?.Invoke(this, line);
        public void Complete(int exitCode) => _exitTcs.TrySetResult(exitCode);
        public Task WaitForInputAsync() => _inputReceivedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        public Task WriteLineAsync(string input, CancellationToken cancellationToken = default)
        {
            _inputReceivedTcs.TrySetResult();
            return Task.CompletedTask;
        }

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken = default) => _exitTcs.Task;
        public void Kill() => _exitTcs.TrySetCanceled();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
