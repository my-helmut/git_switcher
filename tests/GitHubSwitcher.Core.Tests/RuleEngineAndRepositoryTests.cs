using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace GitHubSwitcher.Core.Tests;

public sealed class RuleEngineServiceTests
{
    [Theory]
    [InlineData("/home/user/src/work/app-a", "~/src/work/*", "/home/user", true, true)]
    [InlineData("/home/user/src/work/nested/app-a", "~/src/work/*", "/home/user", true, false)]
    [InlineData("/home/user/src/work/nested/app-a", "~/src/work/**", "/home/user", true, true)]
    [InlineData(@"C:\Users\Alice\Projects\Work\Repo1", @"~/Projects/work/*", @"C:\Users\Alice", false, true)]
    [InlineData("/home/user/src/Work/app", "~/src/work/*", "/home/user", true, false)]
    public void IsPathMatch_HandlesGlobsHomeAndCaseSensitivity(
        string repoPath,
        string pattern,
        string homeDir,
        bool caseSensitive,
        bool expectedMatch)
    {
        var actual = RuleEngineService.IsPathMatch(repoPath, pattern, homeDir, caseSensitive);
        Assert.Equal(expectedMatch, actual);
    }

    [Fact]
    public void Match_RespectsPriorityAndDisabledRules()
    {
        var engine = new RuleEngineService(Substitute.For<ISettingsStore>());
        var rules = new List<AccountRule>
        {
            new() { Name = "Low", PathPattern = "~/src/**", AccountUsername = "general", Priority = 10, IsEnabled = true },
            new() { Name = "DisabledHigh", PathPattern = "~/src/work/**", AccountUsername = "disabled-acct", Priority = 100, IsEnabled = false },
            new() { Name = "High", PathPattern = "~/src/work/**", AccountUsername = "company", Priority = 50, IsEnabled = true }
        };

        var matched = engine.Match("/home/dev/src/work/service-a", rules, "/home/dev", caseSensitiveOverride: true);

        Assert.NotNull(matched);
        Assert.Equal("company", matched.AccountUsername);
        Assert.Equal("High", matched.Name);
    }
}

public sealed class RepositoryDiscoveryServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public RepositoryDiscoveryServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"ghswitcher-discovery-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public async Task DiscoverAsync_FindsGitDirsAndWorktreesAndSkipsExcludedDirs()
    {
        var repoA = Path.Combine(_tempRoot, "repo-a");
        Directory.CreateDirectory(Path.Combine(repoA, ".git"));

        var worktree = Path.Combine(_tempRoot, "team", "repo-wt");
        Directory.CreateDirectory(worktree);
        await File.WriteAllTextAsync(Path.Combine(worktree, ".git"), "gitdir: ../.git/worktrees/repo-wt");

        var ignoredNodeModules = Path.Combine(_tempRoot, "node_modules", "fake-repo");
        Directory.CreateDirectory(Path.Combine(ignoredNodeModules, ".git"));

        var gitAdapter = Substitute.For<IGitAdapter>();
        gitAdapter.InspectRepositoryAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var p = ci.ArgAt<string>(0);
                return new LocalRepository(Path.GetFileName(p), p, "https://github.com/org/repo", "main", "Dev", "dev@example.com", true);
            });

        var discovery = new RepositoryDiscoveryService(gitAdapter, NullLogger<RepositoryDiscoveryService>.Instance);
        var repos = await discovery.DiscoverAsync([_tempRoot], maxDepth: 4);

        Assert.Equal(2, repos.Count);
        Assert.Contains(repos, r => r.Name == "repo-a");
        Assert.Contains(repos, r => r.Name == "repo-wt");
        Assert.DoesNotContain(repos, r => r.Name == "fake-repo");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}

public sealed class RepositoryAssignmentServiceTests
{
    [Fact]
    public async Task ResolveAssignmentsAsync_ExplicitOverridesRuleAndDetectsMismatches()
    {
        var settingsStore = Substitute.For<ISettingsStore>();
        settingsStore.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            AccountProfiles =
            [
                new AccountProfileSettings { Username = "company", GitUserName = "Alice Work", GitUserEmail = "alice@work.example" }
            ],
            AccountRules =
            [
                new AccountRule { Name = "Work Rule", PathPattern = "C:/src/work/**", AccountUsername = "company", Priority = 20 }
            ],
            RepositoryAssignments =
            [
                new RepositoryAssignment { RepositoryPath = @"C:\src\work\override-repo", AccountUsername = "personal" }
            ]
        });

        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.CheckAvailabilityAsync(Arg.Any<CancellationToken>()).Returns(new GitHubCliAvailability(true, "2.67.0", true));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>()).Returns([
            new GitHubAccount("personal", "github.com", true, "https", true, ["repo"]),
            new GitHubAccount("company", "github.com", false, "https", true, ["repo"])
        ]);

        var accountService = new AccountManagementService(
            gh,
            settingsStore,
            Substitute.For<IGitAdapter>(),
            NullLogger<AccountManagementService>.Instance);
        await accountService.RefreshAsync();

        var assignmentService = new RepositoryAssignmentService(
            settingsStore,
            new RuleEngineService(settingsStore),
            accountService,
            Substitute.For<IGitAdapter>());

        var repos = new List<LocalRepository>
        {
            new("service-a", @"C:\src\work\service-a", "https://github.com/org/service-a", "main", "Alice Personal", "alice@home.example", true),
            new("override-repo", @"C:\src\work\override-repo", "https://github.com/alice/override-repo", "main", "Alice Personal", "alice@home.example", true)
        };

        var resolved = await assignmentService.ResolveAssignmentsAsync(repos);

        var serviceA = resolved.Single(r => r.Repository.Name == "service-a");
        Assert.Equal("company", serviceA.AssignedAccountUsername);
        Assert.Equal(AssignmentSource.Rule, serviceA.Source);
        Assert.True(serviceA.IsAccountMismatch);
        Assert.True(serviceA.IsGitIdentityMismatch);

        var overrideRepo = resolved.Single(r => r.Repository.Name == "override-repo");
        Assert.Equal("personal", overrideRepo.AssignedAccountUsername);
        Assert.Equal(AssignmentSource.Explicit, overrideRepo.Source);
        Assert.False(overrideRepo.IsAccountMismatch);
    }

    [Fact]
    public async Task SwitchToRepositoryAccountAsync_WhenSyncEnabled_AlsoUpdatesLocalGitConfig()
    {
        var settingsStore = Substitute.For<ISettingsStore>();
        settingsStore.LoadAsync(Arg.Any<CancellationToken>()).Returns(new AppSettings
        {
            SyncGitIdentityOnSwitch = true,
            AccountProfiles =
            [
                new AccountProfileSettings { Username = "company", GitUserName = "Alice Work", GitUserEmail = "alice@work.example" }
            ]
        });

        var gh = Substitute.For<IGitHubCliAdapter>();
        gh.SwitchAccountAsync("company", "github.com", Arg.Any<CancellationToken>()).Returns(GitHubOperationResult.Ok("Switched"));
        gh.GetAccountsAsync(Arg.Any<CancellationToken>()).Returns([new GitHubAccount("company", "github.com", true, "https", true, ["repo"])]);

        var git = Substitute.For<IGitAdapter>();
        git.SetGlobalIdentityAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Global updated"));
        git.SetLocalIdentityAsync(@"C:\src\work\repo", "Alice Work", "alice@work.example", Arg.Any<CancellationToken>())
            .Returns(GitHubOperationResult.Ok("Git updated"));

        var accountService = new AccountManagementService(
            gh,
            settingsStore,
            git,
            NullLogger<AccountManagementService>.Instance);
        var assignmentService = new RepositoryAssignmentService(settingsStore, new RuleEngineService(settingsStore), accountService, git);

        var repo = new LocalRepository("repo", @"C:\src\work\repo", "https://github.com/org/repo", "main", null, null, true);
        var resolved = new ResolvedRepositoryAssignment(repo, "company", AssignmentSource.Explicit, null, true, true);

        var result = await assignmentService.SwitchToRepositoryAccountAsync(resolved);

        Assert.True(result.IsSuccess);
        Assert.True(result.IdentityUpdated);
        await git.Received(1).SetGlobalIdentityAsync("Alice Work", "alice@work.example", Arg.Any<CancellationToken>());
        await git.Received(1).SetLocalIdentityAsync(@"C:\src\work\repo", "Alice Work", "alice@work.example", Arg.Any<CancellationToken>());
    }
}

public sealed class SshDiagnosticsServiceTests
{
    [Fact]
    public void EvaluateDiagnostics_FlagsMissingIdentitiesOnlyAndUndefinedAlias()
    {
        var availability = new ToolAvailability("ssh", true, "OpenSSH_9.6");
        var keys = new List<SshKeyInfo>
        {
            new("id_ed25519_orphan", "/tmp/id_ed25519_orphan.pub", null, false, "ssh-ed25519", "orphan@test")
        };
        var hosts = new List<SshHostConfig>
        {
            new("github.com", "github.com", "git", null, IdentitiesOnly: false),
            new("github-work", "github.com", "git", null, IdentitiesOnly: false)
        };
        var profiles = new List<AccountProfileSettings>
        {
            new() { Username = "oss", SshHostAlias = "github-oss" }
        };

        var diagnostics = SshDiagnosticsService.EvaluateDiagnostics(availability, keys, hosts, profiles);

        Assert.Contains(diagnostics, d => d.Code == "SSH_ORPHAN_PUBKEY");
        Assert.Contains(diagnostics, d => d.Code == "SSH_IDENTITIES_ONLY_MISSING");
        Assert.Contains(diagnostics, d => d.Code == "SSH_PROFILE_ALIAS_UNDEFINED" && d.RelatedTarget == "github-oss");
    }
}
