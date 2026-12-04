using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Xunit;

namespace GitHubSwitcher.Core.Tests;

public sealed class CoreModelsTests
{
    [Fact]
    public void ProcessRunResult_IsSuccess_OnlyWhenZeroExitAndNotTimedOutOrMissing()
    {
        Assert.True(new ProcessRunResult(0, "ok", "").IsSuccess);
        Assert.False(new ProcessRunResult(1, "", "err").IsSuccess);
        Assert.False(new ProcessRunResult(0, "", "", TimedOut: true).IsSuccess);
        Assert.False(new ProcessRunResult(0, "", "", ExecutableNotFound: true).IsSuccess);
    }

    [Fact]
    public void AppSettings_DefaultValues_AreSafeAndNonSecret()
    {
        var settings = new AppSettings();

        Assert.Equal(1, settings.SchemaVersion);
        Assert.Equal("System", settings.Theme);
        Assert.True(settings.MinimizeToTrayOnClose);
        Assert.False(settings.AutoSwitchOnRepositorySelect);
        Assert.False(settings.SyncGitIdentityOnSwitch);
        Assert.Equal(4, settings.RepositoryScanMaxDepth);
        Assert.Empty(settings.AccountProfiles);
        Assert.Empty(settings.RepositoryAssignments);
        Assert.Empty(settings.AccountRules);
    }
}
