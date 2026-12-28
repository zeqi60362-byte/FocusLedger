using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusLedger.App.Controls;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.Core;

namespace FocusLedger.App.ViewModels;

public sealed record StateChip(string Label, string Value, System.Windows.Media.Brush Fill);

public sealed record FocusAppRow(string Name, string Duration, IReadOnlyList<BarSlice> Bar);

public sealed partial class TodayViewModel : ObservableObject
{
    private readonly RecordingService _recording;
    private readonly RuleService _rules;
    private readonly DispatcherTimer _timer;

    [ObservableProperty]
    private IReadOnlyList<Segment> segments = Array.Empty<Segment>();

    [ObservableProperty]
    private long windowStart;

    [ObservableProperty]
    private long windowEnd;

    [ObservableProperty]
    private string headline = "—";

    [ObservableProperty]
    private IReadOnlyList<FocusAppRow> focusApps = [];

    [ObservableProperty]
    private string totalText = "—";

    [ObservableProperty]
    private string breakdown = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<StateChip> chips = Array.Empty<StateChip>();

    [ObservableProperty]
    private string current = string.Empty;

    /// <summary>下钻卡第一行：时间 / 状态 / 时长（加粗显示）。</summary>
    [ObservableProperty]
    private string detailHeadline = string.Empty;

    /// <summary>下钻卡第二块：应用与标题。</summary>
    [ObservableProperty]
    private string detailBody = string.Empty;

    [ObservableProperty]
    private string coverage = string.Empty;

    [ObservableProperty]
    private bool isRecording;

    [ObservableProperty]
    private string zoom = "hour";

    public bool IsHourZoom => Zoom == "hour";

    public bool IsSixZoom => Zoom == "six";

    public bool IsDayZoom => Zoom == "day";

    partial void OnZoomChanged(string value)
    {
        OnPropertyChanged(nameof(IsHourZoom));
        OnPropertyChanged(nameof(IsSixZoom));
        OnPropertyChanged(nameof(IsDayZoom));
    }

    [ObservableProperty]
    private string recordButtonText = string.Empty;

    [ObservableProperty]
    private string dateLabel = string.Empty;

    [ObservableProperty]
    private bool isManualFocus;

    [ObservableProperty]
    private string manualText = "手动记录";

    [ObservableProperty] private IReadOnlyList<BarSlice> slices = [];
    public bool Showing { get; set; } = true;
    private Segment? _selected;

    /// <summary>用户手动点过时间轴上的某一段。没点过就一直跟着「现在」走。</summary>
    [ObservableProperty] private bool manualSelection;
    [ObservableProperty] private string reason = "";
    [RelayCommand] private void Latest() { ManualSelection = false; Refresh(); }

    public IntentViewModel Intent { get; }

    public TodayViewModel(RecordingService recording, RuleService rules, IntentViewModel intent)
    {
        _recording = recording;
        _rules = rules;
        Intent = intent;

        ApplyZoom("hour");
        Refresh();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += (_, _) =>
        {
            if (Showing) Refresh();
            else { SyncTracking(); Intent.Refresh(); }
        };
        _timer.Start();
    }

    [RelayCommand]
    private void SetZoom(string? mode)
    {
        Zoom = mode ?? "day";
        ApplyZoom(Zoom);
    }

    [RelayCommand]
    private async Task ToggleRecordingAsync()
    {
        await _recording.ToggleAsync().ConfigureAwait(true);
        Refresh();
    }

    private static System.Windows.Media.Brush StateBrush(string key) =>
        System.Windows.Application.Current?.TryFindResource(key) as System.Windows.Media.Brush
        ?? System.Windows.Media.Brushes.Gray;

    [RelayCommand]
    private void ToggleManualFocus()
    {
        if (_recording.IsManualFocus)
        {
            _recording.StopManualFocus();
        }
        else
        {
            _recording.StartManualFocus();
        }

        Refresh();
    }

    private void SyncTracking()
    {
        IsRecording = _recording.IsRecording;
        Intent.IsTracking = IsRecording;
        RecordButtonText = IsRecording ? Loc.T("Today_Pause") : Loc.T("Today_Resume");

    }

    public void Refresh()
    {
        SyncTracking();
        var localization = Localization.Localization.Instance;
        DateLabel = DateTime.Now.ToString(
            localization.IsEnglish ? "dddd, MMM d, yyyy" : "yyyy 年 M 月 d 日 dddd",
            localization.Culture);

        var today = DateOnly.FromDateTime(DateTime.Now);
        var samples = _recording.SnapshotToday();
        var segments = new SegmentBuilder(_rules.Current).Build(samples);
        segments = ManualFocusOverlay.ApplyWithGaps(segments, _recording.ManualSpans(today), today);
        Segments = segments;

        var summary = DailyAggregator.Aggregate(segments, today, TimeZoneInfo.Local);

        IsManualFocus = _recording.IsManualFocus;
        ManualText = IsManualFocus
            ? Loc.T("Today_ManualActive", Fmt.Duration((DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - _recording.ManualStartUtcMs) / 1000.0))
            : Loc.T("Today_ManualIdle");

        string ClockTime(double sec)
        {
            int t = (int)Math.Max(0,Math.Round(sec));
            if (t < 60 && t > 0) return localization.IsEnglish ? $"{t}s" : $"{t} 秒";
            if (t < 3600) return localization.IsEnglish ? $"{t / 60} min" : $"{t / 60} 分钟";
            return localization.IsEnglish ? $"{t / 3600}h {t / 60 % 60:D2}m" : $"{t / 3600} 小时 {t / 60 % 60:D2} 分";
        }

        Headline = ClockTime(summary.EffectiveSeconds);
        TotalText = ClockTime(summary.AccountedSeconds);
        Chips = new[]
        {
            new StateChip(Loc.T("State_ActiveFull"), ClockTime(summary.ActiveSeconds), StateBrush("StateActive")),
            new StateChip(Loc.T("State_SilentFull"), ClockTime(summary.SilentSeconds), StateBrush("StateSilent")),
            new StateChip(Loc.T("State_OffTaskFull"), ClockTime(summary.OffTaskSeconds), StateBrush("StateOffTask")),
            new StateChip(Loc.T("State_AwayFull"), ClockTime(summary.AwaySeconds), StateBrush("StateIdle"))
        };
        Slices = [new(summary.ActiveSeconds,Chips[0].Fill),new(summary.SilentSeconds,Chips[1].Fill),
            new(summary.OffTaskSeconds,Chips[2].Fill),new(summary.AwaySeconds,Chips[3].Fill)];
        Breakdown = summary.AccountedSeconds == 0 ? "—" : summary.EffectiveRatio.ToString("0%");

        // 手动记录会覆盖前台应用的状态，不能把纸笔学习时间归给当时打开的软件。
        FocusApps = segments
            .Where(s => (s.State is ActivityState.ActiveFocus or ActivityState.SilentFocus)
                && s.RuleId != ManualFocusOverlay.RuleId && !string.IsNullOrWhiteSpace(s.App))
            .GroupBy(s => Fmt.AppName(s.App), StringComparer.OrdinalIgnoreCase)
            .Select(g => new
            {
                Name = g.Key,
                Deep = g.Where(s => s.State == ActivityState.ActiveFocus).Sum(s => s.DurationSeconds),
                Quiet = g.Where(s => s.State == ActivityState.SilentFocus).Sum(s => s.DurationSeconds)
            })
            .OrderByDescending(a => a.Deep + a.Quiet)
            .Take(3)
            .Select(a => new FocusAppRow(a.Name, ClockTime(a.Deep + a.Quiet),
                [new(a.Deep, Chips[0].Fill), new(a.Quiet, Chips[1].Fill),
                 new(Math.Max(0, summary.EffectiveSeconds - a.Deep - a.Quiet), System.Windows.Media.Brushes.Transparent)]))
            .ToArray();

        string top = summary.TopDistractions.Count > 0
            ? "  ·  " + string.Join(" / ", summary.TopDistractions.Select(d => $"{d.App} {Fmt.Duration(d.Seconds)}"))
            : string.Empty;

        Coverage = Loc.T("Today_Coverage",
            samples.Count,
            Fmt.Duration(segments.Sum(s => s.DurationSeconds)),
            summary.FocusBlocks,
            top);

        var currentSample = _recording.Current;
        Current = currentSample is null
            ? Loc.T("Today_Waiting")
            : $"{currentSample.App}  ·  {Trim(currentSample.Title, 60)}";

        // 没手动点过时间轴，就把最新的一段（也就是现在正在用的应用）直接铺在下面，
        // 不用先点一下才看得到内容。
        if (ManualSelection && _selected != null)
        {
            var instant = _selected.StartUtcMs;
            _selected = segments.FirstOrDefault(s => s.StartUtcMs <= instant && s.EndUtcMs > instant);
            ManualSelection = _selected != null;
        }
        if (!ManualSelection)
        {
            _selected = segments.Count > 0 ? segments[segments.Count - 1] : null;
        }

        RenderDetail();

        if (Zoom is "hour" or "six")
        {
            ApplyZoom(Zoom);
        }
        else
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var (dayStart, dayEnd) = DailyAggregator.DayRangeUtc(today, TimeZoneInfo.Local);
            WindowStart = dayStart;
            WindowEnd = Math.Max(dayEnd, now + 60_000);
        }

        Intent.Refresh();
    }

    public void ShowDetail(Segment segment)
    {
        _selected = segment;
        ManualSelection = true;
        RenderDetail();
    }

    public void ResetDetail()
    {
        _selected = null;
        ManualSelection = false;
        RenderDetail();
    }

    private void RenderDetail()
    {
        if (_selected is null)
        {
            Reason = string.Empty;
            DetailHeadline = string.Empty;
            DetailBody = Loc.T(IsRecording ? "Today_DetailPlaceholder" : "Today_OffHint");
            return;
        }

        DetailHeadline = Loc.T("Today_DetailHead",
            Fmt.Clock(_selected.StartUtcMs),
            Fmt.Clock(_selected.EndUtcMs),
            TimelineControl.StateName(_selected.State),
            Fmt.Duration(_selected.DurationSeconds));

        Reason = Loc.T(_selected.RuleId switch {
            "R1:locked" => "WhyLock", "R2:off-task" => "WhyOff", "R3:active-task" => "WhyInput",
            "R4:active-neutral" => "WhyNeutral", "R5:media" => "WhyMedia", "R6:visual" => "WhyVisual",
            "R7:away" => "WhyAway", ManualFocusOverlay.RuleId => "ManualEntry", _ => "WhyFallback"
        });
        DetailBody = _selected.RuleId == ManualFocusOverlay.RuleId ? string.Empty : Loc.T("Today_DetailBody",
            Fmt.AppName(_selected.App),
            Trim(_selected.Title, 90));
    }

    private void ApplyZoom(string mode)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var (dayStart, dayEnd) = DailyAggregator.DayRangeUtc(
            DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);

        switch (mode)
        {
            case "hour":
                WindowStart = now - 3_600_000;
                WindowEnd = now + 300_000;
                break;
            case "six":
                WindowStart = Math.Max(now - 6 * 3_600_000, dayStart);
                WindowEnd = Math.Min(now + 300_000, dayEnd);
                break;
            default:
                WindowStart = dayStart;
                WindowEnd = dayEnd;
                break;
        }
    }

    private static string Trim(string value, int max) =>
        string.IsNullOrEmpty(value) ? Loc.T("Today_NoTitle")
        : value.Length <= max ? value
        : value[..(max - 1)] + "…";
}
