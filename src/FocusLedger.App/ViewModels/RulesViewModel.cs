using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.Core;
using UiLanguage = FocusLedger.App.Localization.Localization;

namespace FocusLedger.App.ViewModels;

public sealed partial class RuleRow : ObservableObject
{
    private readonly Action<RuleRow> _changed;

    [ObservableProperty] private bool isNew;

    public RuleRow(Rule rule, Action<RuleRow> changed)
    {
        Rule = rule;
        _changed = changed;
        MatchText = rule.Pattern;
        string mode = Loc.T(rule.MatchType switch
        {
            RuleMatchType.Process => "Rule_App",
            RuleMatchType.TitleContains => "Rule_Keyword",
            _ => "Rule_MatchType"
        });
        bool profile = rule.IsBuiltin && rule.Label?.StartsWith("身份包", StringComparison.Ordinal) == true;
        SourceText = Loc.T(!rule.IsBuiltin ? "Rules_Custom" : profile ? "Rule_Profile" : "Rules_Builtin");
        string? label = rule.Label switch
        {
            "学习关键词" => Loc.T("Rule_Study"),
            "任务·写作与编码" => Loc.T("Rule_Work"),
            "任务·文献阅读" => Loc.T("Rule_Reference"),
            "任务·学术站点" => Loc.T("Rule_Academic"),
            "分心·通讯娱乐" => Loc.T("Rule_Social"),
            "分心·娱乐站点" => Loc.T("Rule_Leisure"),
            "中性·浏览器" => Loc.T("Rule_Browser"),
            "中性·系统" => Loc.T("Rule_System"),
            _ when profile => ProfileName(rule.Label!),
            _ when !rule.IsBuiltin && rule.Label != rule.Pattern => rule.Label,
            _ => null
        };
        LabelText = rule.MatchType == RuleMatchType.TitleRegex ? Loc.T("Rules_Regex", string.Empty).Trim()
            : string.IsNullOrWhiteSpace(label) ? mode : $"{mode}  ·  {label}";
    }

    private static string ProfileName(string label)
    {
        var name = label[(label.IndexOf('·') + 1)..];
        foreach (var entry in RulePacks.All)
            if (entry.LabelZh == name)
                return UiLanguage.Instance.IsEnglish ? entry.LabelEn : entry.LabelZh;
        return UiLanguage.Instance.IsEnglish ? Loc.T("Rule_Profile") : name;
    }

    public Rule Rule { get; private set; }
    public string MatchText { get; }
    public string LabelText { get; }
    public string SourceText { get; }
    public bool IsBuiltin => Rule.IsBuiltin;
    public bool IsUser => !Rule.IsBuiltin;
    public string CategoryHint => Loc.T(IsUser ? "Rules_CycleHint" : "Rule_BuiltinHint");
    public string CategoryText => RulesViewModel.CategoryName(Rule.Context);
    public bool IsTask => Rule.Context == ContextLevel.Task;
    public bool IsDistraction => Rule.Context == ContextLevel.Distraction;
    public bool Enabled
    {
        get => Rule.Enabled;
        set
        {
            if (value == Rule.Enabled) return;
            Rule = Rule with { Enabled = value };
            OnPropertyChanged();
            _changed(this);
        }
    }

    public void ChangeCategory(ContextLevel next)
    {
        Rule = Rule with { Context = next };
        OnPropertyChanged(nameof(CategoryText));
        OnPropertyChanged(nameof(IsTask));
        OnPropertyChanged(nameof(IsDistraction));
    }
}

public sealed record RecentWindow(string App, string Title)
{
    public string Display => string.IsNullOrWhiteSpace(Title) ? App : $"{App}  ·  {Title}";
}

public sealed partial class RulesViewModel : ObservableObject
{
    private readonly RuleService _rules;
    private readonly RecordingService _recording;
    private AppLanguage? _language;
    private IReadOnlyList<RuleRow> _all = Array.Empty<RuleRow>();
    private int? _newId;
    private int _recentVersion;

    [ObservableProperty] private string status = string.Empty;
    [ObservableProperty] private IReadOnlyList<RuleRow> rows = Array.Empty<RuleRow>();
    [ObservableProperty] private IReadOnlyList<RecentWindow> recents = Array.Empty<RecentWindow>();
    [ObservableProperty] private RecentWindow? selectedRecent;
    [ObservableProperty] private string query = string.Empty;
    [ObservableProperty] private bool onlyMine;
    [ObservableProperty] private string pattern = string.Empty;
    [ObservableProperty] private int mode;
    [ObservableProperty] private int categoryIndex;

    public string Example => Loc.T(Mode == 0 ? "Rule_KeywordExample" : "Rule_AppExample");
    public string Help => Loc.T(Mode == 0 ? "Rule_KeywordHint" : "Rule_AppHint");
    public string CountLabel => Rows.Count == 1 ? Loc.T("Rule_One") : Loc.T("Rule_Count", Rows.Count);
    public string EmptyMessage => Loc.T(string.IsNullOrWhiteSpace(Query) ? "Rule_NoCustom" : "Rule_NoResult");
    public bool HasRecents => Recents.Count > 0;
    public event EventHandler? RevealNew;

    public RulesViewModel(RuleService rules, RecordingService recording)
    {
        _rules = rules;
        _recording = recording;
        Reload();
    }

    // Keep the current list and scroll position when a category or enabled flag changes.
    // RulesChanged can also be fired by the settings page, where the whole catalog changes.
    public void Reload()
    {
        bool languageChanged = _language != UiLanguage.Instance.Language;
        if (!languageChanged && _all.Select(r => r.Rule).SequenceEqual(_rules.Catalog))
            return;
        if (languageChanged)
        {
            _language = UiLanguage.Instance.Language;
            Status = string.Empty;
            OnPropertyChanged(nameof(Example));
            OnPropertyChanged(nameof(Help));
        }

        var previous = languageChanged ? null : _all.ToDictionary(r => r.Rule);
        _all = _rules.Catalog.Select(rule =>
        {
            var row = previous?.GetValueOrDefault(rule) ?? new RuleRow(rule, OnEnabledChanged);
            row.IsNew = row.IsUser && row.Rule.Id == _newId;
            return row;
        }).ToArray();
        Filter();
    }

    partial void OnQueryChanged(string value) => Filter();
    partial void OnOnlyMineChanged(bool value) => Filter();
    partial void OnModeChanged(int value)
    {
        OnPropertyChanged(nameof(Example));
        OnPropertyChanged(nameof(Help));
    }

    private void Filter()
    {
        string term = Query.Trim();
        Rows = term.Length == 0 && !OnlyMine ? _all : _all.Where(r => (!OnlyMine || r.IsUser)
            && (r.MatchText.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.LabelText.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.SourceText.Contains(term, StringComparison.OrdinalIgnoreCase))).ToArray();
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(EmptyMessage));
    }

    // Read only the in-memory snapshot. Never rescan the day on each rule edit.
    public async Task LoadRecentsAsync(bool announce = false)
    {
        int version = ++_recentVersion;
        var windows = await Task.Run(() => _recording.RecentWindows()
            .Select(s => new RecentWindow(s.App, s.Title)).ToArray());
        if (version != _recentVersion) return;
        var previous = SelectedRecent;
        Recents = windows;
        SelectedRecent = windows.FirstOrDefault(r => r == previous) ?? windows.FirstOrDefault();
        OnPropertyChanged(nameof(HasRecents));
        if (announce) Status = Loc.T("Rules_Refreshed", windows.Length);
    }

    [RelayCommand]
    private Task RefreshWindowListAsync() => LoadRecentsAsync(true);

    [RelayCommand]
    private void UseWindow()
    {
        if (SelectedRecent is not { } window) return;
        string keyword = ExtractionKeyword(window.Title);
        bool useTitle = keyword.Length >= 2 && (_rules.FindProcessRule(window.App) is not null
            || window.App.ToLowerInvariant() is "chrome.exe" or "msedge.exe" or "firefox.exe" or "brave.exe" or "opera.exe");
        Mode = useTitle ? 0 : 1;
        Pattern = useTitle ? keyword : window.App;
        CategoryIndex = useTitle ? 2 : 0;
        Status = Loc.T("Rule_Check");
    }

    [RelayCommand]
    private void SaveRule()
    {
        string text = Pattern.Trim();
        var type = Mode == 0 ? RuleMatchType.TitleContains : RuleMatchType.Process;
        if (type == RuleMatchType.Process)
        {
            if (text.Length == 0 || text.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0
                || text.Equals(".exe", StringComparison.OrdinalIgnoreCase))
            {
                Status = Loc.T("Rule_InvalidApp");
                return;
            }
            if (!text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                text += ".exe";
        }
        else if (text.Length < 2)
        {
            Status = Loc.T("Rule_Invalid");
            return;
        }
        if (_rules.UserRules.Any(r => r.MatchType == type && r.Pattern.Equals(text, StringComparison.OrdinalIgnoreCase)))
        {
            OnlyMine = true;
            Query = text;
            Status = Loc.T("Rule_Duplicate");
            return;
        }

        bool title = type == RuleMatchType.TitleContains;
        var category = CategoryIndex switch { 0 => ContextLevel.Task, 1 => ContextLevel.Neutral, _ => ContextLevel.Distraction };
        var created = _rules.AddRule(type, text, category, title ? AppClass.Reading : AppClass.Typing,
            priority: title ? 4 : 5, label: text);

        _newId = created.Id;
        Pattern = string.Empty;
        Query = string.Empty;
        Reload();
        Status = Loc.T("Rule_Saved", text, CategoryName(category));
        RevealNew?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ClearNew(RuleRow? row)
    {
        if (row is not { IsNew: true }) return;
        row.IsNew = false;
        _newId = null;
    }

    [RelayCommand]
    private void CycleCategory(RuleRow? row)
    {
        if (row is null) return;
        if (row.IsBuiltin)
        {
            Mode = row.Rule.MatchType == RuleMatchType.Process ? 1 : 0;
            Pattern = row.Rule.Pattern;
            CategoryIndex = (int)row.Rule.Context;
            Status = Loc.T("Rule_Check");
            return;
        }

        var next = row.Rule.Context switch
        {
            ContextLevel.Task => ContextLevel.Neutral,
            ContextLevel.Neutral => ContextLevel.Distraction,
            _ => ContextLevel.Task
        };
        _rules.SetCategory(row.Rule, next);
        row.ChangeCategory(next);
        Status = Loc.T("Rules_CategoryChanged", row.Rule.Pattern, CategoryName(next));
    }

    [RelayCommand]
    private void Delete(RuleRow? row)
    {
        if (row is null || row.IsBuiltin) return;
        if (System.Windows.MessageBox.Show(Loc.T("Rule_Confirm", row.Rule.Pattern), Loc.T("Rules_Title"),
                System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question,
                System.Windows.MessageBoxResult.No) != System.Windows.MessageBoxResult.Yes) return;
        _rules.Delete(row.Rule);
        if (row.Rule.Id == _newId) _newId = null;
        Status = Loc.T("Rules_Deleted", row.Rule.Pattern);
        Reload();
    }

    private void OnEnabledChanged(RuleRow row)
    {
        _rules.SetEnabled(row.Rule, row.Enabled);
        Status = Loc.T("Rules_Toggled", row.Rule.Pattern, Loc.T(row.Enabled ? "Rules_On" : "Rules_Off"));
    }

    internal static string CategoryName(ContextLevel level) => Loc.T(level switch
    {
        ContextLevel.Task => "Cat_Task",
        ContextLevel.Neutral => "Cat_Neutral",
        _ => "Cat_Distraction"
    });

    private static string ExtractionKeyword(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return string.Empty;
        string text = title.Trim();
        int extra = text.IndexOf(" 和另外", StringComparison.Ordinal);
        if (extra >= 2) text = text[..extra];
        int dash = text.LastIndexOf(" - ", StringComparison.Ordinal);
        if (dash >= 2) text = text[..dash];
        text = text.Trim();
        if (text.Length <= 60) return text;
        return text[..(char.IsHighSurrogate(text[59]) ? 59 : 60)];
    }
}
