using FocusLedger.Collector.Windows;
using FocusLedger.Core;
using FocusLedger.Storage;

namespace FocusLedger.App.Services;

/// <summary>
/// 采集调度：后台跑采集循环，按批写入 SQLite，并向界面广播"当前状态变了"。
/// 暂停时必须真正停止采集（不安装钩子），而不是继续采了丢掉。
/// </summary>
public sealed class RecordingService : IAsyncDisposable
{
    private const int FlushBatch = 1; // Save promptly so a short focus session can be reviewed immediately.

    private const string SelfAppName = "FocusTrace.exe";

    private readonly FocusLedgerStore _store;
    private readonly AppSettings _settings;
    private readonly RuleService _rules;
    private readonly List<Sample> _today = new();
    private readonly List<Sample> _pending = new();
    private readonly Queue<Sample> _recent = new();
    private readonly object _gate = new();
    private readonly SemaphoreSlim _transition = new(1, 1);
    private DateOnly _day = DateOnly.FromDateTime(DateTime.Now);

    private CancellationTokenSource? _cts;
    private Task? _loop;
    private CollectorService? _collector;

    public RecordingService(FocusLedgerStore store, AppSettings settings, RuleService rules)
    {
        _store = store;
        _settings = settings;
        _rules = rules;
    }

    public bool IsRecording { get; private set; }

    public Sample? Current { get; private set; }

    /// <summary>最近一个窗口判定出的状态，用于托盘图标着色。</summary>
    public ActivityState? CurrentState { get; private set; }

    public event EventHandler? Changed;

    private long? _manualStartUtcMs;

    public bool IsManualFocus => _manualStartUtcMs is not null;

    public long ManualStartUtcMs => _manualStartUtcMs ?? 0;

    public void StartManualFocus()
    {
        _manualStartUtcMs ??= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void StopManualFocus()
    {
        if (_manualStartUtcMs is not { } start)
        {
            return;
        }

        long end = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _manualStartUtcMs = null;

        if (end - start >= 10_000)
        {
            _store.AddManualFocus(start, end);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void CancelManualFocus()
    {
        _manualStartUtcMs = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<ManualSpan> ManualSpans(DateOnly date)
    {
        var (from, to) = DailyAggregator.DayRangeUtc(date, TimeZoneInfo.Local);
        var spans = _store.LoadManualFocus(from, to)
            .Select(x => new ManualSpan(x.Start, x.End))
            .ToList();

        // 正在进行的这一段也要算进去，否则界面要等停止后才变化
        if (_manualStartUtcMs is { } start)
        {
            spans.Add(new ManualSpan(start, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        }

        return spans;
    }

    /// <summary>最近若干分钟内出现过的不同窗口，按时间倒序。</summary>
    public IReadOnlyList<Sample> RecentWindows(int minutes = 30, int max = 12)
    {
        long cut = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - minutes * 60_000L;
        List<Sample> snapshot;
        lock (_gate)
        {
            snapshot = _today.ToList();
        }

        return snapshot
            .Where(s => s.TsUtcMs >= cut && !string.IsNullOrEmpty(s.App))
            .GroupBy(s => s.App + "|" + s.Title, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(s => s.TsUtcMs).First())
            .OrderByDescending(s => s.TsUtcMs)
            .Take(max)
            .ToList();
    }

    public async Task InitializeAsync()
    {
        LoadToday();

        if (!_settings.StartPaused)
        {
            await StartAsync().ConfigureAwait(false);
        }
    }

    public void ReloadToday()
    {
        LoadToday();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task StartAsync()
    {
        if (IsRecording)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _collector = new CollectorService(_rules);
        await _collector.StartAsync().ConfigureAwait(false);

        IsRecording = true;
        var token = _cts.Token;
        _loop = Task.Run(() => RunAsync(token), CancellationToken.None);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task PauseAsync()
    {
        if (!IsRecording)
        {
            return;
        }

        IsRecording = false;
        CurrentState = null;
        _cts?.Cancel();

        if (_loop is not null)
        {
            try
            {
                await _loop.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // 采集线程未及时退出时不阻塞界面，钩子会在进程结束时释放
            }
        }

        Flush();
        _collector?.Dispose();
        _collector = null;
        _cts?.Dispose();
        _cts = null;
        _loop = null;

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task ToggleAsync()
    {
        if (!await _transition.WaitAsync(0)) return;
        try
        {
            if (IsRecording) await PauseAsync();
            else await StartAsync();
            _settings.StartPaused = !IsRecording;
            _settings.Save();
        }
        finally { _transition.Release(); }
    }

    public IReadOnlyList<Sample> SnapshotToday()
    {
        lock (_gate)
        {
            return _today.ToArray();
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        if (_collector is null)
        {
            return;
        }

        try
        {
            await foreach (var sample in _collector.CollectAsync(null, token).ConfigureAwait(false))
            {
                if (_settings.IsExcluded(sample.App) || string.Equals(sample.App, SelfAppName, StringComparison.OrdinalIgnoreCase))
                    continue;
                Current = sample;

                bool flush;
                lock (_gate)
                {
                    var localDay = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(sample.TsUtcMs).LocalDateTime);
                    if (localDay != _day)
                    {
                        _today.Clear();
                        _recent.Clear();
                        _day = localDay;
                    }
                    _today.Add(sample);
                    _pending.Add(sample);

                    _recent.Enqueue(sample);
                    while (_recent.Count > 15)
                    {
                        _recent.Dequeue();
                    }

                    flush = _pending.Count >= FlushBatch;
                }

                UpdateCurrentState();

                if (flush)
                {
                    Flush();
                }

                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (OperationCanceledException)
        {
            // 正常的暂停路径
        }
        catch (Exception)
        {
            // 采集异常不得让应用退出；界面会显示"已停止"
            IsRecording = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>用最近 60 秒的样本算一次判定，供托盘图标取色。</summary>
    private void UpdateCurrentState()
    {
        Sample[] window;
        lock (_gate)
        {
            window = _recent.ToArray();
        }

        if (window.Length == 0)
        {
            return;
        }

        // 托盘是"即时指示灯"，用最近 30 秒判，反应快一些；
        // 日报仍然是 60 秒窗口的正式判定，两者口径不同但方向一致。
        long nowMs = window[^1].TsUtcMs;
        var recent = window.Where(s => nowMs - s.TsUtcMs <= 30_000).ToArray();
        long spanMs = recent.Length == 0 ? 0 : recent[^1].TsUtcMs - recent[0].TsUtcMs;
        if (spanMs < 25_000)
        {
            return;
        }

        var segments = new SegmentBuilder(_rules.Current).Build(recent, finalize: false);
        if (segments.Count > 0)
        {
            CurrentState = segments[^1].State;
#if DEBUG
            try
            {
                string log = System.IO.Path.Combine(
                    AppSettings.Directory, "state-debug.log");
                System.IO.File.AppendAllText(log,
                    $"{DateTime.Now:HH:mm:ss} n={recent.Length} span={spanMs / 1000}s state={CurrentState}{Environment.NewLine}");
            }
            catch
            {
                // 诊断日志失败不影响主流程
            }
#endif
        }
    }

    private void Flush()
    {
        List<Sample> batch;
        lock (_gate)
        {
            if (_pending.Count == 0)
            {
                return;
            }

            batch = new List<Sample>(_pending);
            _pending.Clear();
        }

        try
        {
            _store.AppendSamples(batch);
        }
        catch (Exception)
        {
            // 写失败时把数据放回队列，下次再试
            lock (_gate)
            {
                _pending.InsertRange(0, batch);
            }
        }
    }

    private void LoadToday()
    {
        var (start, end) = DailyAggregator.DayRangeUtc(
            DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);

        var samples = _store.LoadSamples(start, end);

        lock (_gate)
        {
            _today.Clear();
            _day = DateOnly.FromDateTime(DateTime.Now);
            _recent.Clear();
            Current = null;
            _today.AddRange(samples);
        }

        // 启动时用最近一条非自身样本兜底，否则刚打开面板时"刚才在用的窗口"是空的
        if (samples.Count > 0)
        {
            var last = samples[^1];
            long ageMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - last.TsUtcMs;
            if (ageMs < 30 * 60 * 1000
                && !string.Equals(last.App, SelfAppName, StringComparison.OrdinalIgnoreCase))
            {
                Current = last;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await PauseAsync().ConfigureAwait(false);
    }
}
