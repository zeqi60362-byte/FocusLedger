using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;

namespace FocusLedger.App.ViewModels;

public sealed record NavEntry(string Title, string Hint, object ViewModel, string Icon)
{
    public override string ToString() => Title;
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly RecordingService _recording;
    private readonly DispatcherTimer _statusTimer;

    private readonly TodayViewModel _today;
    private readonly ReportViewModel _report;
    private readonly RulesViewModel _rules;
    private readonly CalendarViewModel _calendar;
    private readonly SettingsViewModel _settings;

    [ObservableProperty]
    private NavEntry? selected;

    [ObservableProperty]
    private object? current;

    [ObservableProperty]
    private string statusText = string.Empty;

    public ObservableCollection<NavEntry> Entries { get; } = new();

    public MainViewModel(
        TodayViewModel today,
        ReportViewModel report,
        RulesViewModel rules,
        CalendarViewModel calendar,
        SettingsViewModel settings,
        RecordingService recording)
    {
        _recording = recording;
        _today = today;
        _report = report;
        _rules = rules;
        _calendar = calendar;
        _settings = settings;

        BuildEntries(0);

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _statusTimer.Tick += (_, _) => UpdateStatus();
        _statusTimer.Start();
        UpdateStatus();
    }

    private void BuildEntries(int selectedIndex)
    {
        Entries.Clear();
        Entries.Add(new NavEntry(Loc.T("Nav_Today"), Loc.T("Nav_TodayHint"), _today, "\uE80F"));
        Entries.Add(new NavEntry(Loc.T("Nav_Report"), Loc.T("Nav_ReportHint"), _report, "\uE9D2"));
        Entries.Add(new NavEntry(Loc.T("Nav_Plan"), Loc.T("Nav_PlanHint"), _calendar, "\uE787"));
        Entries.Add(new NavEntry(Loc.T("Nav_Rules"), Loc.T("Nav_RulesHint"), _rules, "\uE9D5"));
        Entries.Add(new NavEntry(Loc.T("Nav_Settings"), Loc.T("Nav_SettingsHint"), _settings, "\uE713"));

        Selected = Entries[Math.Clamp(selectedIndex, 0, Entries.Count - 1)];
    }

    /// <summary>切换语言后重建导航并刷新所有页面文案。</summary>
    public void RebuildForLanguage()
    {
        int index = Selected is null ? 0 : Entries.IndexOf(Selected);
        BuildEntries(index < 0 ? 0 : index);
        RefreshAll();
    }

    partial void OnSelectedChanged(NavEntry? value)
    {
        Current = value?.ViewModel;
        _today.Showing = Current == _today;

        if (value?.ViewModel != _settings) FocusAudio.StopPreview();
        if (value?.ViewModel == _today)
        {
            _today.Refresh();
            _calendar.RefreshTodayPlans();
        }
        if (value?.ViewModel == _settings) _settings.RefreshStorageInfo();
        if (value?.ViewModel is ReportViewModel report)
        {
            report.Load();
        }
    }

    public event EventHandler? QuitRequested;
    [RelayCommand]
    private void Quit() => QuitRequested?.Invoke(this, EventArgs.Empty);

    public void ShowToday() => Selected = Entries[0];

    public void ShowReport() => Selected = Entries[1];

    [RelayCommand]
    private void ShowTodayReport()
    {
        _report.SelectToday();
        ShowReport();
    }

    [RelayCommand]
    private void ShowTodayPlans()
    {
        _calendar.GoTodayCommand.Execute(null);
        Selected = Entries[2];
    }

    /// <summary>规则页排在预期计划之后，索引跟着走。</summary>
    public void ShowRules() => Selected = Entries[3];

    public void UpdateStatus()
    {
        StatusText = _recording.IsRecording ? Loc.T("Status_Recording") : Loc.T("Status_Paused");
        if (_today.Showing) _calendar.RefreshTodayPlans();
    }

    public TodayViewModel Today => _today;
    public CalendarViewModel Calendar => _calendar;
    public SettingsViewModel Settings => _settings;
    public void OnRulesChanged()
    {
        _rules.Reload();
        if (Current == _today) _today.Refresh();
        if (Current == _report) _report.Load();
    }

    public void RefreshAll()
    {
        UpdateStatus();
        _today.Refresh();
        if (Current == _report) _report.Load();
        _rules.Reload();
        _calendar.Reload();
        _settings.RefreshStorageInfo();
    }
}
