using System.Runtime.InteropServices;
using System.Text.Json;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Infrastructure.Storage;

public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ILogger<JsonSettingsStore> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public string SettingsFilePath { get; }

    public JsonSettingsStore(ILogger<JsonSettingsStore> logger, string? customFilePath = null)
    {
        _logger = logger;
        SettingsFilePath = string.IsNullOrWhiteSpace(customFilePath)
            ? ResolveDefaultSettingsPath()
            : customFilePath;
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                return new AppSettings();
            }

            await using var stream = File.OpenRead(SettingsFilePath);
            var loaded = await JsonSerializer.DeserializeAsync<AppSettings>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            return AppSettingsMigrations.Apply(loaded ?? new AppSettings());
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Settings file '{Path}' is invalid JSON. Backing up and falling back to defaults.", SettingsFilePath);
            TryBackupCorruptFile();
            return new AppSettings();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var directory = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = $"{SettingsFilePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                await using (var stream = File.Create(tempPath))
                {
                    await JsonSerializer.SerializeAsync(stream, settings, SerializerOptions, cancellationToken)
                        .ConfigureAwait(false);
                }

                File.Move(tempPath, SettingsFilePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch
                    {
                        // Ignore cleanup errors.
                    }
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private void TryBackupCorruptFile()
    {
        try
        {
            var backupPath = $"{SettingsFilePath}.corrupt.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.bak";
            File.Copy(SettingsFilePath, backupPath, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not back up corrupt settings file '{Path}'.", SettingsFilePath);
        }
    }

    public static string ResolveDefaultSettingsPath()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "GitHubAccountSwitcher", "settings.json");
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, "Library", "Application Support", "GitHubAccountSwitcher", "settings.json");
        }

        var xdgConfig = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (string.IsNullOrWhiteSpace(xdgConfig))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            xdgConfig = Path.Combine(home, ".config");
        }

        return Path.Combine(xdgConfig, "github-account-switcher", "settings.json");
    }
}
