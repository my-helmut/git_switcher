using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Services;
using GitHubSwitcher.Presentation.Abstractions;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class AccountsViewModel : ViewModelBase
{
    private readonly AccountManagementService _accountService;
    private readonly IBrowserLauncher _browserLauncher;
    private readonly IClipboardService _clipboardService;
    private readonly IDialogService _dialogService;

    public ObservableCollection<AccountItemViewModel> Accounts { get; } = [];

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isGhAvailable = true;

    [ObservableProperty]
    private string? _ghVersionText;

    [ObservableProperty]
    private string? _warningMessage;

    [ObservableProperty]
    private bool _hasWarning;

    [ObservableProperty]
    private string _statusMessage = "Lade GitHub-Konten...";

    [ObservableProperty]
    private bool _hasNoAccounts;

    public AccountsViewModel(
        AccountManagementService accountService,
        IBrowserLauncher browserLauncher,
        IClipboardService clipboardService,
        IDialogService dialogService)
    {
        _accountService = accountService;
        _browserLauncher = browserLauncher;
        _clipboardService = clipboardService;
        _dialogService = dialogService;
    }

    [RelayCommand]
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Prüfe GitHub CLI (gh) und lade Konten...";

        try
        {
            var snapshot = await _accountService.RefreshAsync(cancellationToken);

            IsGhAvailable = snapshot.CliAvailability.IsInstalled;
            GhVersionText = snapshot.CliAvailability.Version is null
                ? null
                : $"gh v{snapshot.CliAvailability.Version}";
            WarningMessage = snapshot.CliAvailability.ErrorMessage;
            HasWarning = !string.IsNullOrWhiteSpace(WarningMessage);

            Accounts.Clear();
            foreach (var account in snapshot.Accounts)
            {
                var key = AccountManagementService.ProfileKey(account.Host, account.Username);
                snapshot.Profiles.TryGetValue(key, out var profile);

                Accounts.Add(new AccountItemViewModel(
                    account,
                    profile,
                    SwitchToAccountAsync,
                    LogoutAccountAsync,
                    OpenAccountProfileAsync,
                    SaveAccountProfileAsync));
            }

            HasNoAccounts = IsGhAvailable && Accounts.Count == 0;

            StatusMessage = !IsGhAvailable
                ? "GitHub CLI (gh) ist nicht verfügbar."
                : Accounts.Count == 0
                    ? "Keine angemeldeten GitHub-Konten gefunden."
                    : $"{Accounts.Count} GitHub-Konto(en) über gh erkannt.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task AddAccountAsync()
    {
        if (!IsGhAvailable)
        {
            StatusMessage = "GitHub CLI (gh) muss installiert sein, um Konten anzumelden.";
            return;
        }

        using var dialogVm = new OAuthLoginDialogViewModel(_accountService, _browserLauncher, _clipboardService);
        var completed = await _dialogService.ShowOAuthLoginDialogAsync(dialogVm);
        if (completed)
        {
            await RefreshAsync();
        }
    }

    private async Task SwitchToAccountAsync(AccountItemViewModel item)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = item.IsActive
            ? $"Aktualisiere Git-Identität für '{item.Username}'..."
            : $"Wechsle auf '{item.Username}'...";

        try
        {
            var result = await _accountService.SwitchAccountAsync(item.Username, item.Host);
            StatusMessage = OperationResultFormatter.Format(result, $"Aktiver Account: {item.Username}");
        }
        finally
        {
            IsBusy = false;
        }

        await RefreshAsync();
    }

    private async Task LogoutAccountAsync(AccountItemViewModel item)
    {
        if (IsBusy)
        {
            return;
        }

        var confirmed = await _dialogService.ConfirmAsync(
            "GitHub-Account entfernen",
            $"Soll der Account '{item.Username}' ({item.Host}) wirklich aus GitHub CLI (gh) abgemeldet werden?",
            confirmButtonText: "Abmelden",
            cancelButtonText: "Abbrechen");

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = $"Melde '{item.Username}' ab...";

        try
        {
            var result = await _accountService.LogoutAccountAsync(item.Username, item.Host);
            StatusMessage = result.IsSuccess
                ? result.Message ?? $"Account '{item.Username}' abgemeldet."
                : $"{result.Message} {result.ErrorDetail}".Trim();
        }
        finally
        {
            IsBusy = false;
        }

        await RefreshAsync();
    }

    private async Task OpenAccountProfileAsync(AccountItemViewModel item)
    {
        var profile = await _accountService.GetAccountProfileAsync(item.Username, item.Host);
        var url = $"https://{item.Host}/{item.Username}";
        var opened = await _browserLauncher.OpenUrlAsync(url, profile);
        StatusMessage = opened
            ? $"Profilseite {url} im Browser geöffnet."
            : $"Konnte {url} nicht im Browser öffnen.";
    }

    private async Task SaveAccountProfileAsync(AccountItemViewModel item)
    {
        await _accountService.SaveAccountProfileAsync(item.ToProfileSettings());
        StatusMessage = $"Git-Identitätsprofil für '{item.Username}' gespeichert.";
    }
}
