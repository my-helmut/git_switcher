namespace GitHubSwitcher.Core.Abstractions;

public sealed record ProcessRunRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory = null,
    TimeSpan? Timeout = null,
    IReadOnlyDictionary<string, string?>? EnvironmentVariables = null);

public sealed record ProcessRunResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut = false,
    bool ExecutableNotFound = false)
{
    public bool IsSuccess => ExitCode == 0 && !TimedOut && !ExecutableNotFound;
}

public interface IInteractiveProcess : IAsyncDisposable
{
    event EventHandler<string>? OutputReceived;
    event EventHandler<string>? ErrorReceived;

    Task WriteLineAsync(string input, CancellationToken cancellationToken = default);
    Task<int> WaitForExitAsync(CancellationToken cancellationToken = default);
    void Kill();
}

public interface IProcessRunner
{
    Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default);
    Task<IInteractiveProcess> StartInteractiveAsync(ProcessRunRequest request, CancellationToken cancellationToken = default);
}
