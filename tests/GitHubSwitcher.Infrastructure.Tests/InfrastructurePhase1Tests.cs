using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Infrastructure.Process;
using GitHubSwitcher.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GitHubSwitcher.Infrastructure.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _tempDir;

    public JsonSettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"ghswitcher-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task LoadAsync_WhenFileDoesNotExist_ReturnsDefaultSettings()
    {
        var filePath = Path.Combine(_tempDir, "settings.json");
        var store = new JsonSettingsStore(NullLogger<JsonSettingsStore>.Instance, filePath);

        var settings = await store.LoadAsync();

        Assert.Equal("System", settings.Theme);
        Assert.True(settings.MinimizeToTrayOnClose);
        Assert.Empty(settings.AccountRules);
    }

    [Fact]
    public async Task SaveAndLoadAsync_RoundTripsAllProperties()
    {
        var filePath = Path.Combine(_tempDir, "nested", "settings.json");
        var store = new JsonSettingsStore(NullLogger<JsonSettingsStore>.Instance, filePath);

        var original = new AppSettings
        {
            Theme = "Dark",
            AutoSwitchOnRepositorySelect = true,
            SyncGitIdentityOnSwitch = true,
            MinimizeToTrayOnClose = false,
            WindowPlacement = new WindowPlacementSettings
            {
                X = 120,
                Y = 80,
                Width = 1280,
                Height = 720,
                IsMaximized = true
            },
            RepositoryScanMaxDepth = 6,
            RepositoryScanRoots = [@"C:\Projects", "~/src"],
            AccountProfiles =
            [
                new AccountProfileSettings
                {
                    Username = "alice-work",
                    DisplayLabel = "Work",
                    GitUserName = "Alice Dev",
                    GitUserEmail = "alice@company.example"
                }
            ],
            RepositoryAssignments =
            [
                new RepositoryAssignment
                {
                    RepositoryPath = @"C:\Projects\repo-a",
                    AccountUsername = "alice-work"
                }
            ],
            AccountRules =
            [
                new AccountRule
                {
                    Name = "Work folder",
                    PathPattern = "~/src/work/*",
                    AccountUsername = "alice-work",
                    Priority = 10
                }
            ]
        };

        await store.SaveAsync(original);
        var loaded = await store.LoadAsync();

        Assert.Equal("Dark", loaded.Theme);
        Assert.True(loaded.AutoSwitchOnRepositorySelect);
        Assert.True(loaded.SyncGitIdentityOnSwitch);
        Assert.False(loaded.MinimizeToTrayOnClose);
        var placement = Assert.IsType<WindowPlacementSettings>(loaded.WindowPlacement);
        Assert.Equal(120, placement.X);
        Assert.Equal(80, placement.Y);
        Assert.Equal(1280, placement.Width);
        Assert.Equal(720, placement.Height);
        Assert.True(placement.IsMaximized);
        Assert.Equal(6, loaded.RepositoryScanMaxDepth);
        Assert.Equal(2, loaded.RepositoryScanRoots.Count);
        Assert.Single(loaded.AccountProfiles);
        Assert.Equal("alice@company.example", loaded.AccountProfiles[0].GitUserEmail);
        Assert.Single(loaded.RepositoryAssignments);
        Assert.Single(loaded.AccountRules);
    }

    [Fact]
    public async Task LoadAsync_MigratesLegacySchemaInMemoryWithoutRewritingFile()
    {
        var filePath = Path.Combine(_tempDir, "settings.json");
        await File.WriteAllTextAsync(filePath, """
            {
              "schemaVersion": 1,
              "syncGitIdentityOnSwitch": false
            }
            """);

        var store = new JsonSettingsStore(NullLogger<JsonSettingsStore>.Instance, filePath);

        var loaded = await store.LoadAsync();

        Assert.Equal(2, loaded.SchemaVersion);
        Assert.True(loaded.SyncGitIdentityOnSwitch);

        var raw = await File.ReadAllTextAsync(filePath);
        Assert.Contains("\"schemaVersion\": 1", raw, StringComparison.Ordinal);
        Assert.Contains("false", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoadAsync_WhenJsonIsCorrupt_ReturnsDefaultsAndBacksUpFile()
    {
        var filePath = Path.Combine(_tempDir, "settings.json");
        await File.WriteAllTextAsync(filePath, "{ invalid json !!!");
        var store = new JsonSettingsStore(NullLogger<JsonSettingsStore>.Instance, filePath);

        var loaded = await store.LoadAsync();

        Assert.Equal("System", loaded.Theme);
        var backups = Directory.GetFiles(_tempDir, "settings.json.corrupt.*.bak");
        Assert.Single(backups);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}

public sealed class SystemProcessRunnerTests
{
    [Fact]
    public async Task RunAsync_WithDotnetVersion_ReturnsSuccessAndOutput()
    {
        var runner = new SystemProcessRunner(NullLogger<SystemProcessRunner>.Instance);

        var result = await runner.RunAsync(new ProcessRunRequest("dotnet", ["--version"]));

        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.StandardOutput));
    }

    [Fact]
    public async Task RunAsync_WithMissingExecutable_SetsExecutableNotFound()
    {
        var runner = new SystemProcessRunner(NullLogger<SystemProcessRunner>.Instance);

        var result = await runner.RunAsync(new ProcessRunRequest($"nonexistent-tool-{Guid.NewGuid():N}", []));

        Assert.False(result.IsSuccess);
        Assert.True(result.ExecutableNotFound);
        Assert.Equal(127, result.ExitCode);
    }
}
