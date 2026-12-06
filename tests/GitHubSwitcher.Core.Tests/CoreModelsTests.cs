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

        Assert.Equal(2, settings.SchemaVersion);
        Assert.Equal("System", settings.Theme);
        Assert.True(settings.MinimizeToTrayOnClose);
        Assert.Null(settings.WindowPlacement);
        Assert.False(settings.AutoSwitchOnRepositorySelect);
        Assert.True(settings.SyncGitIdentityOnSwitch);
        Assert.Equal(4, settings.RepositoryScanMaxDepth);
        Assert.Empty(settings.AccountProfiles);
        Assert.Empty(settings.RepositoryAssignments);
        Assert.Empty(settings.AccountRules);
    }

    [Fact]
    public void AppSettingsMigrations_Schema1_EnablesIdentitySyncOnce()
    {
        var legacy = new AppSettings
        {
            SchemaVersion = 1,
            SyncGitIdentityOnSwitch = false
        };

        var migrated = AppSettingsMigrations.Apply(legacy);

        Assert.Equal(2, migrated.SchemaVersion);
        Assert.True(migrated.SyncGitIdentityOnSwitch);
    }

    [Fact]
    public void AppSettingsMigrations_Schema2_PreservesExplicitOptOut()
    {
        var current = new AppSettings
        {
            SchemaVersion = 2,
            SyncGitIdentityOnSwitch = false
        };

        var migrated = AppSettingsMigrations.Apply(current);

        Assert.Equal(2, migrated.SchemaVersion);
        Assert.False(migrated.SyncGitIdentityOnSwitch);
    }
}
