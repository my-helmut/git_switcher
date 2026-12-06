using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using GitHubSwitcher.Core.Abstractions;
using Microsoft.Extensions.Logging;

namespace GitHubSwitcher.Infrastructure.Process;

public sealed class SystemProcessRunner : IProcessRunner
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
    private readonly ILogger<SystemProcessRunner> _logger;

    public SystemProcessRunner(ILogger<SystemProcessRunner> logger)
    {
        _logger = logger;
    }

    public async Task<ProcessRunResult> RunAsync(
        ProcessRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var startInfo = CreateStartInfo(request, redirectStandardInput: false);

        using var process = new System.Diagnostics.Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
            {
                return new ProcessRunResult(-1, string.Empty, $"Failed to start process '{request.FileName}'.");
            }
        }
        catch (Win32Exception ex)
        {
            _logger.LogWarning(ex, "Executable '{FileName}' could not be started.", request.FileName);
            return new ProcessRunResult(
                ExitCode: 127,
                StandardOutput: string.Empty,
                StandardError: ex.Message,
                TimedOut: false,
                ExecutableNotFound: true);
        }

        var timeout = request.Timeout ?? DefaultTimeout;
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        var stdoutTask = process.StandardOutput.ReadToEndAsync(linkedCts.Token);
        var stderrTask = process.StandardError.ReadToEndAsync(linkedCts.Token);

        try
        {
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            var stdout = await stdoutTask.ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);

            return new ProcessRunResult(process.ExitCode, stdout, stderr);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            TryKillProcess(process);
            _logger.LogWarning("Process '{FileName}' timed out after {Timeout}.", request.FileName, timeout);
            return new ProcessRunResult(-1, string.Empty, $"Process '{request.FileName}' timed out after {timeout.TotalSeconds:0.#}s.", TimedOut: true);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            throw;
        }
    }

    public async Task<int> RunInheritedAsync(
        ProcessRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var startInfo = CreateStartInfo(request, redirectStandardInput: false, inheritStandardStreams: true);

        using var process = new System.Diagnostics.Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
            {
                _logger.LogWarning("Executable '{FileName}' could not be started.", request.FileName);
                return 127;
            }
        }
        catch (Win32Exception ex)
        {
            _logger.LogWarning(ex, "Executable '{FileName}' could not be started.", request.FileName);
            return 127;
        }

        using var cancelRegistration = cancellationToken.Register(() => TryKillProcess(process));

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return process.ExitCode;
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            throw;
        }
    }

    public Task<IInteractiveProcess> StartInteractiveAsync(
        ProcessRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var startInfo = CreateStartInfo(request, redirectStandardInput: true);
        var process = new System.Diagnostics.Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
            {
                process.Dispose();
                throw new InvalidOperationException($"Failed to start interactive process '{request.FileName}'.");
            }
        }
        catch
        {
            process.Dispose();
            throw;
        }

        IInteractiveProcess interactive = new InteractiveSystemProcess(process);
        return Task.FromResult(interactive);
    }

    private static ProcessStartInfo CreateStartInfo(
        ProcessRunRequest request,
        bool redirectStandardInput,
        bool inheritStandardStreams = false)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            UseShellExecute = false,
            CreateNoWindow = !inheritStandardStreams,
            RedirectStandardOutput = !inheritStandardStreams,
            RedirectStandardError = !inheritStandardStreams,
            RedirectStandardInput = redirectStandardInput && !inheritStandardStreams,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        if (!string.IsNullOrWhiteSpace(request.WorkingDirectory))
        {
            startInfo.WorkingDirectory = request.WorkingDirectory;
        }

        foreach (var arg in request.Arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        if (request.EnvironmentVariables is not null)
        {
            foreach (var (key, value) in request.EnvironmentVariables)
            {
                if (value is null)
                {
                    startInfo.Environment.Remove(key);
                }
                else
                {
                    startInfo.Environment[key] = value;
                }
            }
        }

        return startInfo;
    }

    private static void TryKillProcess(System.Diagnostics.Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore race conditions when the process exits concurrently.
        }
    }

    private sealed class InteractiveSystemProcess : IInteractiveProcess
    {
        private readonly System.Diagnostics.Process _process;
        private readonly CancellationTokenSource _readCts = new();
        private readonly Task _stdoutReader;
        private readonly Task _stderrReader;
        private bool _disposed;

        public event EventHandler<string>? OutputReceived;
        public event EventHandler<string>? ErrorReceived;

        public InteractiveSystemProcess(System.Diagnostics.Process process)
        {
            _process = process;
            _stdoutReader = ReadStreamAsync(_process.StandardOutput, line => OutputReceived?.Invoke(this, line), _readCts.Token);
            _stderrReader = ReadStreamAsync(_process.StandardError, line => ErrorReceived?.Invoke(this, line), _readCts.Token);
        }

        public async Task WriteLineAsync(string input, CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            await _process.StandardInput.WriteLineAsync(input.AsMemory(), cancellationToken).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        public async Task<int> WaitForExitAsync(CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            await _process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            await Task.WhenAll(_stdoutReader, _stderrReader).ConfigureAwait(false);
            return _process.ExitCode;
        }

        public void Kill()
        {
            if (_disposed)
            {
                return;
            }

            TryKillProcess(_process);
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            TryKillProcess(_process);
            await _readCts.CancelAsync().ConfigureAwait(false);

            try
            {
                await Task.WhenAll(_stdoutReader, _stderrReader).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected on cancellation.
            }

            _readCts.Dispose();
            _process.Dispose();
        }

        private static async Task ReadStreamAsync(
            StreamReader reader,
            Action<string> onLine,
            CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                    if (line is null)
                    {
                        break;
                    }

                    onLine(line);
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown.
            }
            catch (ObjectDisposedException)
            {
                // Expected if stream is closed concurrently.
            }
        }
    }
}
