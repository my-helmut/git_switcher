using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Core.Services;

public sealed class RepositoryDiscoveryService
{
    private static readonly HashSet<string> ExcludedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        "node_modules",
        "bin",
        "obj",
        ".vs",
        ".idea",
        ".vscode",
        ".venv",
        "venv",
        "packages",
        "target",
        "dist",
        "build",
        "__pycache__"
    };

    private readonly IGitAdapter _gitAdapter;
    private readonly ILogger<RepositoryDiscoveryService> _logger;

    public RepositoryDiscoveryService(IGitAdapter gitAdapter, ILogger<RepositoryDiscoveryService> logger)
    {
        _gitAdapter = gitAdapter;
        _logger = logger;
    }

    public async Task<IReadOnlyList<LocalRepository>> DiscoverAsync(
        IEnumerable<string> rootDirectories,
        int maxDepth = 4,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var clampedDepth = Math.Clamp(maxDepth, 1, 10);
        var repoPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawRoot in rootDirectories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(rawRoot))
            {
                continue;
            }

            var expandedRoot = ExpandHome(rawRoot.Trim());
            if (!Directory.Exists(expandedRoot))
            {
                _logger.LogDebug("Scan root '{Root}' does not exist; skipping.", expandedRoot);
                continue;
            }

            ScanDirectory(expandedRoot, 0, clampedDepth, repoPaths, progress, cancellationToken);
        }

        if (repoPaths.Count == 0)
        {
            return [];
        }

        var results = new List<LocalRepository>(repoPaths.Count);
        using var concurrency = new SemaphoreSlim(4, 4);
        var tasks = repoPaths.Select(async repoPath =>
        {
            await concurrency.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                progress?.Report($"Prüfe Repository: {Path.GetFileName(repoPath)}");
                return await _gitAdapter.InspectRepositoryAsync(repoPath, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to inspect git repository at '{Path}'.", repoPath);
                return null;
            }
            finally
            {
                concurrency.Release();
            }
        });

        var inspected = await Task.WhenAll(tasks).ConfigureAwait(false);
        foreach (var repo in inspected)
        {
            if (repo is not null)
            {
                results.Add(repo);
            }
        }

        return results
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void ScanDirectory(
        string directoryPath,
        int currentDepth,
        int maxDepth,
        HashSet<string> discoveredRepoPaths,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (IsGitRepositoryRoot(directoryPath))
        {
            discoveredRepoPaths.Add(Path.GetFullPath(directoryPath));
            return;
        }

        if (currentDepth >= maxDepth)
        {
            return;
        }

        IEnumerable<string> subDirectories;
        try
        {
            subDirectories = Directory.EnumerateDirectories(directoryPath);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            _logger.LogDebug(ex, "Skipping inaccessible directory '{Path}'.", directoryPath);
            return;
        }

        foreach (var subDir in subDirectories)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var folderName = Path.GetFileName(subDir);
            if (string.IsNullOrWhiteSpace(folderName) || ExcludedDirectoryNames.Contains(folderName))
            {
                continue;
            }

            // Avoid following directory symlinks/junctions to prevent infinite cycles
            try
            {
                var attrs = File.GetAttributes(subDir);
                if (attrs.HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }
            }
            catch
            {
                continue;
            }

            if (currentDepth == 0)
            {
                progress?.Report($"Scanne {subDir}...");
            }

            ScanDirectory(subDir, currentDepth + 1, maxDepth, discoveredRepoPaths, progress, cancellationToken);
        }
    }

    private static bool IsGitRepositoryRoot(string directoryPath)
    {
        var gitMarker = Path.Combine(directoryPath, ".git");
        return Directory.Exists(gitMarker) || File.Exists(gitMarker);
    }

    private static string ExpandHome(string path)
    {
        if (path.StartsWith("~/", StringComparison.Ordinal) ||
            path.StartsWith("~\\", StringComparison.Ordinal) ||
            path == "~")
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return path.Length == 1 ? home : Path.Combine(home, path[2..]);
        }

        return path;
    }
}
