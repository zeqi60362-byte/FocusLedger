using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusLedger.App.Controls;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.Core;
using FocusLedger.Storage;

namespace FocusLedger.App.ViewModels;

/// <summary>
/// 意图声明：开始前承诺"接下来 N 分钟做某事"，结束时给回执。
/// </summary>
public sealed partial class IntentViewModel : ObservableObject
{
    private readonly FocusLedgerStore _store;
    private readonly RuleService _rules;

    private FocusIntent? _active;

    [ObservableProperty]
    private bool isTracking = true;

    public string TrackingHint => Text(
        "自动记录已暂停。计时和音乐照常运行，暂停期间的页面不计入统计。",
        "Tracking is paused. The timer and audio still work, but page activity won't be counted.");

    [ObservableProperty]
    private bool isActive;

    [ObservableProperty]
    private bool isEditing;

    [ObservableProperty]
    private string label = string.Empty;

    [ObservableProperty]
    private int plannedMinutes = 50;

    [ObservableProperty]
    private string remaining = string.Empty;

    [ObservableProperty]
    private string adherenceText = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<BarSlice> progressSlices = Array.Empty<BarSlice>();

    /// <summary>时间进度（已过时间 / 计划时长），蓝色。</summary>
    [ObservableProperty]
    private IReadOnlyList<BarSlice> timeSlices = Array.Empty<BarSlice>();

    [ObservableProperty]
    private string timeProgressText = string.Empty;

    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };

    public IReadOnlyList<MusicOption> MusicOptions => FocusAudio.Options;

    public string MusicMode
    {
        get => FocusAudio.Mode;
        set { if (!string.IsNullOrWhiteSpace(value)) FocusAudio.Mode = value; }
    }

    public double MusicVolume
    {
        get => FocusAudio.Volume;
        set => FocusAudio.Volume = value;
    }

    public bool HasMusic => MusicMode != "none";
    public bool IsFolder => MusicMode == "folder";
    public bool CanSkip => FocusAudio.CanSkip;
    public bool CanPlay => !FocusAudio.IsOpening || FocusAudio.IsPreviewing;
    public string ActiveTrack => FocusAudio.CurrentTrack;
    public string TrackNumber => FocusAudio.TrackPosition;
    public string VolumeLabel => Text("音量", "Volume");
    public string MusicButtonText => IsActive
        ? FocusAudio.HasError ? Text("重试", "Retry")
            : FocusAudio.IsPaused ? Text("继续", "Resume") : Text("暂停", "Pause")
        : FocusAudio.IsPreviewing ? Text("停止", "Stop") : Text("试听", "Preview");
    public string MusicPickText => Text("选目录", "Folder");
    public string PreviousText => Text("上一首", "Previous");
    public string NextText => Text("下一首", "Next");
    public string IdleHint => Text("选好任务和时长，结束时回顾这段时间的投入。", "Set a goal and a timer, then review how the session went.");
    public string DurationHint => Text("可输入 5 至 600 分钟", "Enter 5–600 minutes");

    public string MusicHint
    {
        get
        {
            if (!HasMusic) return string.Empty;
            if (FocusAudio.HasError || FocusAudio.IsOpening) return FocusAudio.Status;
            if (IsFolder && string.IsNullOrEmpty(FocusAudio.Folder))
                return Text("请选择单曲或文件夹", "Choose a track or folder first");
            if (!IsActive && IsFolder) return FocusAudio.IsPreviewing ? ActiveTrack : FocusAudio.Folder;
            return string.Empty;
        }
    }

    private static string Text(string zh, string en) => Localization.Localization.Instance.IsEnglish ? en : zh;

    private void OnAudioChanged(object? sender, EventArgs args)
    {
        OnPropertyChanged(nameof(MusicMode));
        OnPropertyChanged(nameof(MusicVolume));
        OnPropertyChanged(nameof(HasMusic));
        OnPropertyChanged(nameof(IsFolder));
        OnPropertyChanged(nameof(CanSkip));
        OnPropertyChanged(nameof(CanPlay));
        OnPropertyChanged(nameof(ActiveTrack));
        OnPropertyChanged(nameof(TrackNumber));
        OnPropertyChanged(nameof(MusicButtonText));
        OnPropertyChanged(nameof(MusicHint));
    }

    [RelayCommand]
    private void ToggleMusic()
    {
        if (IsActive) FocusAudio.TogglePause();
        else if (FocusAudio.IsPreviewing) FocusAudio.StopPreview();
        else FocusAudio.Preview(MusicMode);
    }

    [RelayCommand]
    private void PickSong() => FocusAudio.ChooseTrack();

    [RelayCommand]
    private void PickMusic()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("Settings_MusicPick") };
        if (dialog.ShowDialog() == true) FocusAudio.Folder = dialog.FolderName;
    }

    [RelayCommand]
    private void MusicPrevious() => FocusAudio.Previous();

    [RelayCommand]
    private void MusicNext() => FocusAudio.Next();

    [ObservableProperty]
    private bool hasResult;

    [ObservableProperty]
    private string resultText = string.Empty;

    [ObservableProperty]
    private string activeLabel = string.Empty;

    public IReadOnlyList<int> Durations { get; } = new[] { 25, 50, 90 };

    /// <summary>
    /// 剩余时间。超过一小时要带上小时，否则 mm:ss 只取分钟分量——
    /// 90 分钟会被显示成 30:00，看起来像点错了时长。
    /// </summary>
    private static string FormatRemaining(long remainingMs)
    {
        var span = TimeSpan.FromMilliseconds(Math.Max(0, remainingMs));
        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{span.Minutes:00}:{span.Seconds:00}";
    }

    public int? SelectedDuration
    {
        get => DurationValid && Durations.Contains(PlannedMinutes) ? PlannedMinutes : null;
        set
        {
            if (value.HasValue) DurationInput = value.Value.ToString();
        }
    }

    private string _durationInput = "50";
    public string DurationInput
    {
        get => _durationInput;
        set
        {
            if (!SetProperty(ref _durationInput, value)) return;
            if (int.TryParse(value, out int minutes) && minutes is >= 5 and <= 600)
                PlannedMinutes = minutes;
            OnPropertyChanged(nameof(DurationValid));
            OnPropertyChanged(nameof(SelectedDuration));
            StartCommand.NotifyCanExecuteChanged();
        }
    }

    public bool DurationValid => int.TryParse(DurationInput, out int minutes) && minutes is >= 5 and <= 600;

    partial void OnPlannedMinutesChanged(int value)
    {
        int clamped = Math.Clamp(value, 5, 600);
        if (clamped != value)
        {
            PlannedMinutes = clamped;
            return;
        }
        DurationInput = value.ToString();
    }

    public IntentViewModel(FocusLedgerStore store, RuleService rules)
    {
        _store = store;
        _rules = rules;
        FocusAudio.TrackChanged += OnAudioChanged;
        Localization.Localization.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            OnPropertyChanged(nameof(IdleHint));
            OnPropertyChanged(nameof(TrackingHint));
            OnPropertyChanged(nameof(VolumeLabel));
            OnPropertyChanged(nameof(MusicPickText));
            OnPropertyChanged(nameof(PreviousText));
            OnPropertyChanged(nameof(NextText));
            OnPropertyChanged(nameof(DurationHint));
            UpdateResult();
        };
        _clock.Tick += (_, _) => TickClock();
        _active = _store.LoadRunningIntent();
        if (_active != null)
        {
            FocusAudio.StartSession(restored: true);
            _clock.Start();
        }
        Refresh();
    }

    public bool ShowIdle => !IsActive && !IsEditing;

    public bool ShowEditor => IsEditing;

    public bool ShowActive => IsActive;

    [RelayCommand]
    private void BeginEdit()
    {
        if (IsActive) return;
        FocusAudio.StopPreview();
        IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        FocusAudio.StopPreview();
        IsEditing = false;
    }

    [RelayCommand(CanExecute = nameof(DurationValid))]
    private void Start()
    {
        if (IsActive) return;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long end = now + PlannedMinutes * 60_000L;
        string text = string.IsNullOrWhiteSpace(Label) ? Loc.T("Intent_DefaultLabel") : Label.Trim();

        long id = _store.CreateIntent(now, end, text);

        _active = new FocusIntent((int)id, now, end, text, IntentStatus.Running, null);
        IsEditing = false;
        IsActive = true;
        HasResult = false;
        _lastResult = null;
        ResultText = string.Empty;
        FocusAudio.StartSession();
        _clock.Start();
        Refresh();
    }

    [RelayCommand]
    private void Finish() => Complete(automatic: false);

    [RelayCommand]
    private void Abandon()
    {
        if (_active is null)
        {
            return;
        }

        FocusAudio.Stop();
        _store.FinishIntent(_active.Id, IntentStatus.Abandoned, 0);
        _lastResult = new SessionResult(_active.Label, null, false);
        UpdateResult();
        ClearActive();
    }

    // The clock continues in the tray. Only the slower Today refresh reads samples.
    private bool TickClock()
    {
        if (_active == null) return false;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long remainingMs = _active.PlannedEndUtcMs - now;
        if (remainingMs <= 0)
        {
            Complete(automatic: true);
            return false;
        }

        long totalMs = Math.Max(1, _active.PlannedEndUtcMs - _active.StartUtcMs);
        long elapsedMs = Math.Clamp(now - _active.StartUtcMs, 0, totalMs);
        int percent = (int)Math.Round(elapsedMs * 100.0 / totalMs);
        TimeSlices =
        [
            new BarSlice(elapsedMs, Res("StateSilent")),
            new BarSlice(Math.Max(1, totalMs - elapsedMs), Brushes.Transparent)
        ];
        TimeProgressText = Loc.T("Intent_TimeProgress", percent);
        Remaining = Loc.T("Intent_Remaining", FormatRemaining(((remainingMs + 999) / 1000) * 1000));
        return true;
    }

    public void Refresh()
    {
        if (_active == null || !TickClock()) return;
        IsActive = true;
        ActiveLabel = _active.Label;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long until = Math.Min(now, _active.PlannedEndUtcMs);
        var segments = new SegmentBuilder(_rules.Current)
            .Build(_store.LoadSamples(_active.StartUtcMs, until));

        var outcome = IntentEvaluator.Evaluate(_active, segments, until);
        AdherenceText = Loc.T("Intent_Adherence", outcome.TrackedSeconds > 0 ? outcome.Adherence.ToString("P0") : "—");
        ProgressSlices = new[]
        {
            new BarSlice(Math.Max(0.0001, outcome.Adherence), Res("StateActive")),
            new BarSlice(Math.Max(0.0001, 1 - outcome.Adherence), Brushes.Transparent)
        };
    }

    private sealed record SessionResult(string Label, IntentOutcome? Outcome, bool Automatic);
    private SessionResult? _lastResult;

    private void Complete(bool automatic)
    {
        if (_active == null) return;
        FocusAudio.Stop();
        long until = automatic ? _active.PlannedEndUtcMs
            : Math.Clamp(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _active.StartUtcMs, _active.PlannedEndUtcMs);
        var segments = new SegmentBuilder(_rules.Current).Build(_store.LoadSamples(_active.StartUtcMs, until));
        var outcome = IntentEvaluator.Evaluate(_active, segments, until);
        _store.FinishIntent(_active.Id, IntentStatus.Completed, outcome.Adherence);
        _lastResult = new SessionResult(_active.Label, outcome, automatic);
        UpdateResult();
        ClearActive();
    }

    private void UpdateResult()
    {
        if (_lastResult == null) return;
        HasResult = true;
        var outcome = _lastResult.Outcome;
        if (outcome == null)
        {
            ResultText = Loc.T("Intent_Abandoned", _lastResult.Label);
            return;
        }

        string suffix = Loc.T(_lastResult.Automatic ? "Intent_OnTime" : "Intent_Early");
        string caution = outcome.UntrackedRatio > 0.3 ? Loc.T("Intent_Untracked") : string.Empty;
        string minutes = outcome.WindowSeconds < 60 ? "<1" : (outcome.WindowSeconds / 60).ToString("0.#");
        if (outcome.TrackedSeconds <= 0)
        {
            ResultText = $"{_lastResult.Label} · {Loc.T("Intent_Minutes", minutes)} {suffix} · " +
                Text("未记录页面活动", "No page activity recorded");
            return;
        }
        ResultText = Loc.T("Intent_Result", _lastResult.Label, minutes, outcome.Adherence.ToString("P0"), suffix, caution);
    }

    private void ClearActive()
    {
        _clock.Stop();
        _active = null;
        IsActive = false;
        Remaining = string.Empty;
        AdherenceText = string.Empty;
        ProgressSlices = Array.Empty<BarSlice>();
    }

    private static Brush Res(string key) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush
        ?? new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80));

    partial void OnIsEditingChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowIdle));
        OnPropertyChanged(nameof(ShowEditor));
    }

    partial void OnIsActiveChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowIdle));
        OnPropertyChanged(nameof(ShowActive));
        OnAudioChanged(this, EventArgs.Empty);
    }

}
