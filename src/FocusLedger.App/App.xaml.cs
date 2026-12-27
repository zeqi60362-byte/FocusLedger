using System.Windows;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.Core;
using FocusLedger.App.ViewModels;
using FocusLedger.Storage;
using WinForms = System.Windows.Forms;

namespace FocusLedger.App;

public partial class App : System.Windows.Application
{
    private const string InstanceMutexName = "FocusTrace.SingleInstance";
    private const string ShowSignalName = "FocusTrace.ShowWindow";

    private Mutex? _mutex;
    private EventWaitHandle? _showSignal;
    private WinForms.NotifyIcon? _tray;
    private WinForms.ToolStripMenuItem? _pauseItem;
    private FocusLedgerStore? _store;
    private RuleService? _rules;
    private RecordingService? _recording;
    private MainViewModel? _main;
    private MainWindow? _window;
    private AppSettings? _settings;
    private bool _exiting;

    private static void WriteCrash(string source, Exception? ex)
    {
        try
        {
            string directory = AppSettings.Directory;
            System.IO.Directory.CreateDirectory(directory);

            string path = System.IO.Path.Combine(directory, "crash.log");

            // 超过 256 KB 就轮转一份，避免反复启动失败把盘写满
            if (System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length > 256 * 1024)
            {
                System.IO.File.Move(path, path + ".1", overwrite: true);
            }

            string entry = string.Join(Environment.NewLine,
                $"=== {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} ===",
                $"source : {source}",
                $"thread : {Environment.CurrentManagedThreadId}  pid: {Environment.ProcessId}",
                ex?.ToString() ?? "unknown exception object",
                string.Empty);

            System.IO.File.AppendAllText(path, entry);
        }
        catch
        {
            // 写日志本身失败也只能咽下去，不能因此再抛一次
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, a) =>
            WriteCrash("AppDomain.UnhandledException", a.ExceptionObject as Exception);
        DispatcherUnhandledException += (_, a) =>
            WriteCrash("DispatcherUnhandledException", a.Exception);
        TaskScheduler.UnobservedTaskException += (_, a) =>
            WriteCrash("TaskScheduler.UnobservedTaskException", a.Exception);

        try
        {
            await StartupCore(e);
        }
        catch (Exception ex)
        {
            // 启动期崩了要留下证据，而不是让进程无声消失
            WriteCrash("OnStartup", ex);
            System.Windows.MessageBox.Show(
                "专注实录启动失败，详细信息已写入：\n" + CrashLogPath,
                Loc.T("App_Name"),
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static string CrashLogPath => System.IO.Path.Combine(
        AppSettings.Directory, "crash.log");

    private async Task StartupCore(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, InstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            // 已有实例：通知它把窗口叫到前面，然后本进程静默退出。
            // 不要用 MessageBox——那会留下一个没人点的模态框，进程一直挂着。
            try
            {
                using var signal = EventWaitHandle.OpenExisting(ShowSignalName);
                signal.Set();
            }
            catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException)
            {
                // 打开失败就算了，直接退出
            }

            Shutdown();
            return;
        }

        StartShowSignalListener();

        this.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        _settings = AppSettings.Load();

        Localization.Localization.Instance.SetLanguage(
            string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase)
                ? AppLanguage.English
                : AppLanguage.Chinese);

        ThemeService.Apply(ThemeService.Parse(_settings.Theme), null);
        FocusAudio.Initialize(_settings);

        // --db 让程序跑在指定的数据库上：拍界面截图、演示、或多套数据并存时用，
        // 不会碰到 %LOCALAPPDATA% 下那份真实账本。
        string? customDb = ArgValue(e.Args, "--db");
        _store = new FocusLedgerStore(customDb ?? FocusLedgerStore.DefaultDatabasePath);
        _store.Initialize();
        if (customDb == null && _settings.RetentionEnabled && _settings.RetentionDays is > 0 and <= 36500)
        {
            long cutoff = DateTimeOffset.UtcNow.AddDays(-_settings.RetentionDays).ToUnixTimeMilliseconds();
            await Task.Run(() => { while (_store.PruneSamples(cutoff) == 50_000) { } });
        }

        _rules = new RuleService(_store, _settings.Profile);
        _recording = new RecordingService(_store, _settings, _rules);
        await _recording.InitializeAsync();

        var intent = new IntentViewModel(_store, _rules);
        var today = new TodayViewModel(_recording, _rules, intent);
        var report = new ReportViewModel(_store, _rules, _recording);
        var rulesView = new RulesViewModel(_rules, _recording);
        var calendar = new CalendarViewModel(_store, _settings.HolidayRegion);
        var settingsView = new SettingsViewModel(_settings, _store, _recording, _rules);
        _main = new MainViewModel(today, report, rulesView, calendar, settingsView, _recording);

        settingsView.RulesRequested += (_, _) => _main?.ShowRules();
        settingsView.LanguageChanged += (_, _) => { _main?.RebuildForLanguage(); UpdateTrayState(); };

        // 节假日被导入或换了地区：计划页要重新读一遍，否则还标着旧数据
        settingsView.HolidaysChanged += (_, _) => calendar.ReloadHolidays(settingsView.HolidayRegion);

        // 规则一变，所有页面重算。用 BeginInvoke 避免在绑定更新中途重建列表。
        _rules.Changed += (_, _) => Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Background,
            new Action(() => _main?.OnRulesChanged()));

        _window = new MainWindow { DataContext = _main };
        _window.Closing += OnWindowClosing;
        _main.QuitRequested += (_, _) => ExitApplication();
        _window.Activated += (_, _) => UpdateManualBadge();
        _window.Deactivated += (_, _) => UpdateManualBadge();
        _window.StateChanged += (_, _) => UpdateManualBadge();

        CreateTray();

        if (!e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase))
        {
            _window.Show();
        }
    }

    private void StartShowSignalListener()
    {
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);

        var thread = new Thread(() =>
        {
            while (true)
            {
                if (!_showSignal.WaitOne())
                {
                    return;
                }

                Dispatcher.BeginInvoke(new Action(ShowWindow));
            }
        })
        {
            IsBackground = true,
            Name = "FocusTrace.ShowSignal"
        };

        thread.Start();
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_exiting)
        {
            return;
        }

        e.Cancel = true;
        FocusAudio.StopPreview();
        _window?.Hide();
    }

    private void CreateTray()
    {
        _tray = new WinForms.NotifyIcon
        {
            Icon = TrayIcon.Build(_recording?.IsRecording ?? false, _recording?.CurrentState),
            Visible = true,
            Text = Loc.T("App_Name")
        };

        _tray.DoubleClick += (_, _) => ShowWindow();

        var open = new WinForms.ToolStripMenuItem(Loc.T("Tray_Open"), null, (_, _) => ShowWindow());

        _pauseItem = new WinForms.ToolStripMenuItem(
            _recording?.IsRecording == true ? "暂停记录" : "继续记录",
            null,
            async (_, _) => await ToggleRecordingAsync());

        var exclude = new WinForms.ToolStripMenuItem(Loc.T("Tray_Exclude"), null, (_, _) => ExcludeCurrentApp());
        exclude.Enabled = _recording?.Current is not null;

        var quit = new WinForms.ToolStripMenuItem(Loc.T("Tray_Quit"), null, (_, _) => ExitApplication());

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(open);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_pauseItem);
        menu.Items.Add(exclude);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(quit);

        _tray.ContextMenuStrip = menu;
        _tray.ContextMenuStrip.Opening += (_, _) =>
        {
            open.Text = Loc.T("Tray_Open");
            exclude.Text = Loc.T("Tray_Exclude");
            quit.Text = Loc.T("Tray_Quit");
            exclude.Enabled = _recording?.Current is not null;
        };

        if (_recording is not null)
        {
            _recording.Changed += (_, _) => UpdateTrayState();
        }

        UpdateTrayState();
    }

    private Views.ManualFocusBadge? _badge;

    /// <summary>手动记录期间，主窗口不在前台时在屏幕顶部显示悬浮提示。</summary>
    private void UpdateManualBadge()
    {
        if (_exiting || _recording is null)
        {
            return;
        }

        bool active = _recording.IsManualFocus;
        bool appInFront = _window is { IsVisible: true }
            && _window.WindowState != WindowState.Minimized
            && _window.IsActive;

        bool show = active && !appInFront;

        if (!show)
        {
            if (_badge is { IsVisible: true })
            {
                _badge.Hide();
            }

            return;
        }

        if (_badge is null)
        {
            _badge = new Views.ManualFocusBadge();
            _badge.Show();
            _badge.CenterOnTop();
            return;
        }

        if (!_badge.IsVisible)
        {
            _badge.Show();
            _badge.CenterOnTop();
        }
    }

    private void UpdateTrayState()
    {
        // 退出流程里不再碰托盘：NotifyIcon.Dispose() 内部会把 Icon 置空并再触发一次
        // UpdateIcon，此时对象已经半销毁，会抛 NRE。
        if (_exiting)
        {
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(UpdateTrayState);
            return;
        }

        if (_tray is null || _recording is null || _exiting)
        {
            return;
        }

        // 托盘图标只是界面装饰，更新失败绝不能让进程退出（AGENTS.md §3.3）。
        // 出问题时照样写 crash.log，但不再把 DispatcherUnhandledException 拖下水。
        try
        {
            bool recording = _recording.IsRecording;
            var state = _recording.CurrentState;
            string suffix = recording ? StateName(state) : Loc.T("Status_Paused").TrimStart('○', ' ');

            _tray.Text = recording ? $"{Loc.T("App_Name")} · {suffix}" : $"{Loc.T("App_Name")} · {suffix}";
            _tray.Icon = TrayIcon.Build(recording, state);
        }
        catch (Exception ex)
        {
            WriteCrash("UpdateTrayState", ex);
            return;
        }

        try
        {
            UpdateManualBadge();
        }
        catch (Exception ex)
        {
            WriteCrash("UpdateManualBadge", ex);
        }

        bool isRecording = _recording.IsRecording;
#if DEBUG
        try
        {
            string log = System.IO.Path.Combine(
                AppSettings.Directory, "state-debug.log");
            System.IO.File.AppendAllText(log,
                $"{DateTime.Now:HH:mm:ss}   -> tray icon set: rec={isRecording} state={_recording.CurrentState?.ToString() ?? "null"}{Environment.NewLine}");
        }
        catch
        {
            // 诊断日志失败不影响主流程
        }
#endif

        if (_pauseItem is not null)
        {
            _pauseItem.Text = isRecording ? Loc.T("Today_Pause") : Loc.T("Today_Resume");
        }

        _main?.UpdateStatus();
    }

    /// <summary>取形如 <c>--name value</c> 的命令行参数值；没给返回 null。</summary>
    private static string? ArgValue(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static string StateName(ActivityState? state) => state switch
    {
        ActivityState.ActiveFocus => Loc.T("State_ActiveFull"),
        ActivityState.SilentFocus => Loc.T("State_SilentFull"),
        ActivityState.OffTask => Loc.T("State_OffTaskFull"),
        ActivityState.Away => Loc.T("State_AwayFull"),
        _ => Loc.T("Status_Recording").TrimStart('●', ' ')
    };

    private async Task ToggleRecordingAsync()
    {
        if (_recording is null)
        {
            return;
        }

        await _recording.ToggleAsync();
        UpdateTrayState();
        _main?.Entries
            .Select(entry => entry.ViewModel)
            .OfType<TodayViewModel>()
            .FirstOrDefault()
            ?.Refresh();
    }

    private void ExcludeCurrentApp()
    {
        string? app = _recording?.Current?.App;
        if (_settings is null || string.IsNullOrEmpty(app))
        {
            return;
        }

        if (!_settings.ExcludedApps.Contains(app, StringComparer.OrdinalIgnoreCase))
        {
            _settings.ExcludedApps.Add(app);
            _settings.Save();
        }

        _tray?.ShowBalloonTip(2000, Loc.T("App_Name"), Loc.T("Tray_Excluded", app), WinForms.ToolTipIcon.Info);
    }

    private void ShowWindow()
    {
        if (_window is null)
        {
            return;
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Show();
        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
    }

    private void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        FocusAudio.Stop();
        _recording?.StopManualFocus();

        _settings?.Save();

        if (_recording is not null)
        {
            _recording.PauseAsync().GetAwaiter().GetResult();
        }

        if (_tray is not null)
        {
            // NotifyIcon.Dispose() 内部会把 Icon 置空再触发一次 UpdateIcon，偶尔抛 NRE。
            // 退出路径上不该因为一个托盘图标崩掉（数据此时已经 flush 过了）。
            try
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            catch (Exception ex)
            {
                WriteCrash("ExitApplication.Tray", ex);
            }
        }

        _store?.Dispose();
        _window?.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _store?.Dispose();
        _showSignal?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
