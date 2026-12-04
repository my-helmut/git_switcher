using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Services;
using GitHubSwitcher.Presentation.Abstractions;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class OAuthLoginDialogViewModel : ViewModelBase, IDisposable
{
    private readonly AccountManagementService _accountService;
    private readonly IBrowserLauncher _browserLauncher;
    private readonly IClipboardService _clipboardService;
    private CancellationTokenSource? _loginCts;

    public IReadOnlyList<string> AvailableProtocols { get; } = ["https", "ssh"];

    [ObservableProperty]
    private string _host = "github.com";

    [ObservableProperty]
    private string _selectedProtocol = "https";

    [ObservableProperty]
    private string? _oneTimeCode;

    [ObservableProperty]
    private string _verificationUrl = "https://github.com/login/device";

    [ObservableProperty]
    private string _statusMessage = "Wähle das gewünschte Git-Protokoll und starte die Anmeldung über GitHub CLI (gh).";

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private bool _hasCode;

    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private string? _logOutput;

    public event EventHandler<bool>? RequestClose;

    public OAuthLoginDialogViewModel(
        AccountManagementService accountService,
        IBrowserLauncher browserLauncher,
        IClipboardService clipboardService)
    {
        _accountService = accountService;
        _browserLauncher = browserLauncher;
        _clipboardService = clipboardService;
    }

    [RelayCommand]
    public async Task StartLoginAsync()
    {
        if (IsRunning)
        {
            return;
        }

        _loginCts?.Dispose();
        _loginCts = new CancellationTokenSource();

        IsRunning = true;
        IsCompleted = false;
        HasError = false;
        HasCode = false;
        OneTimeCode = null;
        LogOutput = string.Empty;
        StatusMessage = "Starte GitHub OAuth-Login über 'gh auth login --web'...";

        var progress = new Progress<GitHubOAuthLoginUpdate>(ApplyUpdate);

        try
        {
            var result = await _accountService.LoginWithOAuthAsync(
                Host.Trim(),
                SelectedProtocol,
                progress,
                _loginCts.Token);

            if (result.IsSuccess)
            {
                IsCompleted = true;
                StatusMessage = result.Message ?? "Anmeldung erfolgreich abgeschlossen.";
            }
            else
            {
                HasError = true;
                StatusMessage = result.Message ?? "Anmeldung fehlgeschlagen.";
                if (!string.IsNullOrWhiteSpace(result.ErrorDetail))
                {
                    AppendLog(result.ErrorDetail);
                }
            }
        }
        finally
        {
            IsRunning = false;
        }
    }

    [RelayCommand]
    public async Task CopyCodeAsync()
    {
        if (string.IsNullOrWhiteSpace(OneTimeCode))
        {
            return;
        }

        await _clipboardService.SetTextAsync(OneTimeCode);
        StatusMessage = $"Einmalcode {OneTimeCode} in die Zwischenablage kopiert.";
    }

    [RelayCommand]
    public async Task CopyCodeAndOpenBrowserAsync()
    {
        if (!string.IsNullOrWhiteSpace(OneTimeCode))
        {
            await _clipboardService.SetTextAsync(OneTimeCode);
        }

        var opened = await _browserLauncher.OpenUrlAsync(VerificationUrl);
        StatusMessage = opened
            ? $"Code kopiert und {VerificationUrl} im Browser geöffnet. Warte auf Bestätigung..."
            : $"Browser konnte nicht automatisch gestartet werden. Bitte öffne {VerificationUrl} manuell.";
    }

    [RelayCommand]
    public void CancelOrClose()
    {
        if (IsRunning)
        {
            _loginCts?.Cancel();
            StatusMessage = "Breche laufende Anmeldung ab...";
            return;
        }

        RequestClose?.Invoke(this, IsCompleted);
    }

    public void CancelIfRunning()
    {
        if (IsRunning)
        {
            _loginCts?.Cancel();
        }
    }

    private void ApplyUpdate(GitHubOAuthLoginUpdate update)
    {
        if (!string.IsNullOrWhiteSpace(update.OneTimeCode))
        {
            OneTimeCode = update.OneTimeCode;
            HasCode = true;
        }

        if (!string.IsNullOrWhiteSpace(update.VerificationUrl))
        {
            VerificationUrl = update.VerificationUrl;
        }

        if (!string.IsNullOrWhiteSpace(update.Message))
        {
            AppendLog(update.Message);
        }

        StatusMessage = update.Stage switch
        {
            GitHubOAuthStage.Starting => "Verbinde mit GitHub CLI...",
            GitHubOAuthStage.WaitingForUserAuthorization => "Kopiere den Einmalcode und bestätige die Anmeldung im Browser.",
            GitHubOAuthStage.Completed => "Anmeldung erfolgreich abgeschlossen!",
            GitHubOAuthStage.Cancelled => "Anmeldung abgebrochen.",
            GitHubOAuthStage.Failed => "Anmeldung fehlgeschlagen.",
            _ => StatusMessage
        };
    }

    private void AppendLog(string message)
    {
        LogOutput = string.IsNullOrEmpty(LogOutput)
            ? message
            : $"{LogOutput}{Environment.NewLine}{message}";
    }

    public void Dispose()
    {
        _loginCts?.Cancel();
        _loginCts?.Dispose();
    }
}
