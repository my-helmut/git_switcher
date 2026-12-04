using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Infrastructure.Git;
using GitHubSwitcher.Infrastructure.Ssh;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Infrastructure.Tests;

public sealed class GitAdapterTests
{
    [Theory]
    [InlineData("https://github.com/octocat/hello-world.git", true, null, "https://github.com/octocat/hello-world")]
    [InlineData("git@github.com:octocat/hello-world.git", true, "github.com", "https://github.com/octocat/hello-world")]
    [InlineData("git@github-work:acme/platform.git", true, "github-work", "https://github.com/acme/platform")]
    [InlineData("ssh://git@github.com/octocat/hello-world.git", true, "github.com", "https://github.com/octocat/hello-world")]
    [InlineData("https://gitlab.com/org/project.git", false, null, "https://gitlab.com/org/project")]
    public void RemoteUrlAnalysis_ParsesGitHubAndWebUrls(
        string remoteUrl,
        bool expectedIsGitHub,
        string? expectedAlias,
        string expectedWebUrl)
    {
        var (isGitHub, alias) = GitAdapter.AnalyzeRemoteUrl(remoteUrl);
        var webUrl = GitAdapter.TryConvertRemoteToWebUrl(remoteUrl);

        Assert.Equal(expectedIsGitHub, isGitHub);
        Assert.Equal(expectedAlias, alias);
        Assert.Equal(expectedWebUrl, webUrl);
    }

    [Fact]
    public async Task SetLocalIdentityAsync_RunsGitConfigLocalForNameAndEmail()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"ghswitcher-git-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var runner = Substitute.For<IProcessRunner>();
            runner.RunAsync(Arg.Any<ProcessRunRequest>(), Arg.Any<CancellationToken>())
                .Returns(new ProcessRunResult(0, "", ""));

            var adapter = new GitAdapter(runner, NullLogger<GitAdapter>.Instance);
            var result = await adapter.SetLocalIdentityAsync(tempDir, "Alice Dev", "alice@company.example");

            Assert.True(result.IsSuccess);
            await runner.Received(1).RunAsync(
                Arg.Is<ProcessRunRequest>(r =>
                    r.FileName == "git" &&
                    r.WorkingDirectory == tempDir &&
                    r.Arguments.SequenceEqual(new[] { "config", "--local", "user.name", "Alice Dev" })),
                Arg.Any<CancellationToken>());
            await runner.Received(1).RunAsync(
                Arg.Is<ProcessRunRequest>(r =>
                    r.FileName == "git" &&
                    r.WorkingDirectory == tempDir &&
                    r.Arguments.SequenceEqual(new[] { "config", "--local", "user.email", "alice@company.example" })),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}

public sealed class SshParserAndAdapterTests : IDisposable
{
    private readonly string _tempSshDir;

    public SshParserAndAdapterTests()
    {
        _tempSshDir = Path.Combine(Path.GetTempPath(), $"ghswitcher-ssh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempSshDir);
    }

    [Fact]
    public void ParseConfig_ParsesMultipleHostsCommentsAndDirectives()
    {
        const string sshConfig = """
            # Global defaults
            Host *
                AddKeysToAgent yes

            Host github.com
                HostName github.com
                User git
                IdentityFile ~/.ssh/id_ed25519_private
                IdentitiesOnly yes

            Host github-work
                HostName=github.com
                User git
                IdentityFile "~/.ssh/id_ed25519_work" # work key
                IdentitiesOnly no
            """;

        var hosts = SshConfigParser.ParseConfig(sshConfig);

        Assert.Equal(2, hosts.Count);
        Assert.Equal("github.com", hosts[0].HostAlias);
        Assert.True(hosts[0].IdentitiesOnly);
        Assert.Equal("~/.ssh/id_ed25519_private", hosts[0].IdentityFile);

        Assert.Equal("github-work", hosts[1].HostAlias);
        Assert.Equal("github.com", hosts[1].HostName);
        Assert.False(hosts[1].IdentitiesOnly);
        Assert.Equal("~/.ssh/id_ed25519_work", hosts[1].IdentityFile);
    }

    [Fact]
    public void ParseConnectionTestOutput_DetectsGitHubSuccessBanner()
    {
        const string output = "Hi detlef-private! You've successfully authenticated, but GitHub does not provide shell access.";
        var parsed = SshConfigParser.ParseConnectionTestOutput("github.com", output);

        Assert.True(parsed.IsAuthenticated);
        Assert.Equal("detlef-private", parsed.AuthenticatedUsername);
    }

    [Fact]
    public async Task SshAdapter_ReadsKeysAndConfigFromDirectory()
    {
        await File.WriteAllTextAsync(Path.Combine(_tempSshDir, "id_ed25519.pub"), "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAITest alice@private");
        await File.WriteAllTextAsync(Path.Combine(_tempSshDir, "id_ed25519"), "PRIVATE KEY PLACEHOLDER");
        await File.WriteAllTextAsync(Path.Combine(_tempSshDir, "config"), "Host github-work\n  HostName github.com\n  IdentitiesOnly yes\n");

        var adapter = new SshAdapter(Substitute.For<IProcessRunner>(), NullLogger<SshAdapter>.Instance, _tempSshDir);

        var keys = await adapter.GetKeysAsync();
        var hosts = await adapter.GetHostConfigsAsync();

        var key = Assert.Single(keys);
        Assert.Equal("id_ed25519", key.Name);
        Assert.Equal("ssh-ed25519", key.KeyType);
        Assert.Equal("alice@private", key.Comment);
        Assert.True(key.HasPrivateKey);

        var host = Assert.Single(hosts);
        Assert.Equal("github-work", host.HostAlias);
        Assert.True(host.IdentitiesOnly);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempSshDir))
        {
            Directory.Delete(_tempSshDir, recursive: true);
        }
    }
}
