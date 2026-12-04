using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitHubSwitcher.Core.Models;
using GitHubSwitcher.Core.Services;

namespace GitHubSwitcher.Presentation.ViewModels;

public sealed partial class RulesViewModel : ViewModelBase
{
    private readonly RuleEngineService _ruleEngine;
    private readonly AccountManagementService _accountService;
    private IReadOnlyList<LocalRepository> _knownRepositories = [];
    private Guid? _editingRuleId;

    public ObservableCollection<AccountRule> Rules { get; } = [];
    public ObservableCollection<string> AvailableAccounts { get; } = [];

    [ObservableProperty]
    private AccountRule? _selectedRule;

    [ObservableProperty]
    private string _editorName = string.Empty;

    [ObservableProperty]
    private string _editorPathPattern = "~/src/work/**";

    [ObservableProperty]
    private string _editorAccountUsername = string.Empty;

    [ObservableProperty]
    private int _editorPriority = 10;

    [ObservableProperty]
    private bool _editorIsEnabled = true;

    [ObservableProperty]
    private string _previewSummary = "Keine Repositories für Vorschau geladen.";

    [ObservableProperty]
    private string _statusMessage = "Erstelle Pfad-Regeln (z. B. ~/src/work/** → Firmenaccount).";

    public event EventHandler? RulesChanged;

    public RulesViewModel(
        RuleEngineService ruleEngine,
        AccountManagementService accountService)
    {
        _ruleEngine = ruleEngine;
        _accountService = accountService;

        _accountService.AccountsChanged += (_, accounts) => RefreshAccountChoices(accounts);
    }

    partial void OnEditorPathPatternChanged(string value) => UpdateMatchPreview();

    partial void OnSelectedRuleChanged(AccountRule? value)
    {
        if (value is null)
        {
            return;
        }

        _editingRuleId = value.Id;
        EditorName = value.Name;
        EditorPathPattern = value.PathPattern;
        EditorAccountUsername = value.AccountUsername;
        EditorPriority = value.Priority;
        EditorIsEnabled = value.IsEnabled;
        UpdateMatchPreview();
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        RefreshAccountChoices(_accountService.CachedAccounts);

        var rules = await _ruleEngine.GetRulesAsync(cancellationToken);
        Rules.Clear();
        foreach (var rule in rules)
        {
            Rules.Add(rule);
        }

        UpdateMatchPreview();
    }

    public void UpdateKnownRepositories(IReadOnlyList<LocalRepository> repositories)
    {
        _knownRepositories = repositories;
        UpdateMatchPreview();
    }

    [RelayCommand]
    public void NewRule()
    {
        SelectedRule = null;
        _editingRuleId = null;
        EditorName = string.Empty;
        EditorPathPattern = "~/src/work/**";
        EditorAccountUsername = AvailableAccounts.FirstOrDefault() ?? string.Empty;
        EditorPriority = Rules.Count > 0 ? Rules.Max(r => r.Priority) + 10 : 10;
        EditorIsEnabled = true;
        StatusMessage = "Neue Regel vorbereiten und speichern.";
        UpdateMatchPreview();
    }

    [RelayCommand]
    public async Task SaveRuleAsync()
    {
        if (string.IsNullOrWhiteSpace(EditorName) ||
            string.IsNullOrWhiteSpace(EditorPathPattern) ||
            string.IsNullOrWhiteSpace(EditorAccountUsername))
        {
            StatusMessage = "Bitte Name, Pfadmuster und Ziel-Account angeben.";
            return;
        }

        var rule = new AccountRule
        {
            Id = _editingRuleId ?? Guid.NewGuid(),
            Name = EditorName.Trim(),
            PathPattern = EditorPathPattern.Trim(),
            AccountUsername = EditorAccountUsername.Trim(),
            Priority = EditorPriority,
            IsEnabled = EditorIsEnabled
        };

        await _ruleEngine.UpsertRuleAsync(rule);
        await LoadAsync();
        SelectedRule = Rules.FirstOrDefault(r => r.Id == rule.Id);
        StatusMessage = $"Regel '{rule.Name}' gespeichert.";
        RulesChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public async Task DeleteRuleAsync(AccountRule? rule)
    {
        var target = rule ?? SelectedRule;
        if (target is null)
        {
            return;
        }

        await _ruleEngine.DeleteRuleAsync(target.Id);
        if (_editingRuleId == target.Id)
        {
            NewRule();
        }

        await LoadAsync();
        StatusMessage = $"Regel '{target.Name}' gelöscht.";
        RulesChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public async Task MoveRuleUpAsync(AccountRule? rule)
    {
        var target = rule ?? SelectedRule;
        if (target is null)
        {
            return;
        }

        var updated = target with { Priority = target.Priority + 10 };
        await _ruleEngine.UpsertRuleAsync(updated);
        await LoadAsync();
        SelectedRule = Rules.FirstOrDefault(r => r.Id == updated.Id);
        RulesChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public async Task MoveRuleDownAsync(AccountRule? rule)
    {
        var target = rule ?? SelectedRule;
        if (target is null)
        {
            return;
        }

        var updated = target with { Priority = Math.Max(0, target.Priority - 10) };
        await _ruleEngine.UpsertRuleAsync(updated);
        await LoadAsync();
        SelectedRule = Rules.FirstOrDefault(r => r.Id == updated.Id);
        RulesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshAccountChoices(IReadOnlyList<GitHubAccount> accounts)
    {
        AvailableAccounts.Clear();
        foreach (var username in accounts.Select(a => a.Username).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            AvailableAccounts.Add(username);
        }

        if (string.IsNullOrWhiteSpace(EditorAccountUsername) && AvailableAccounts.Count > 0)
        {
            EditorAccountUsername = AvailableAccounts[0];
        }
    }

    private void UpdateMatchPreview()
    {
        if (_knownRepositories.Count == 0)
        {
            PreviewSummary = "Tipp: Scanne unter 'Repositories' deine Projektordner für eine Live-Vorschau.";
            return;
        }

        if (string.IsNullOrWhiteSpace(EditorPathPattern))
        {
            PreviewSummary = "Kein Pfadmuster angegeben.";
            return;
        }

        var matches = _knownRepositories
            .Where(r => RuleEngineService.IsPathMatch(r.Path, EditorPathPattern))
            .Select(r => r.Name)
            .ToList();

        PreviewSummary = matches.Count == 0
            ? "Muster trifft aktuell auf 0 bekannte Repositories zu."
            : $"Trifft auf {matches.Count} Repository(s) zu: {string.Join(", ", matches.Take(5))}{(matches.Count > 5 ? " ..." : string.Empty)}";
    }
}
