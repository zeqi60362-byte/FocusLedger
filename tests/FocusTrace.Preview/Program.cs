using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FocusLedger.App;
using FocusLedger.App.Controls;
using FocusLedger.App.Views;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.App.ViewModels;
using FocusLedger.Storage;
using FocusLedger.Core;

internal static class Program
{
    private static IEnumerable<T> Visuals<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T item) yield return item;
            foreach (var nested in Visuals<T>(child)) yield return nested;
        }
    }

    [STAThread] static int Main(string[] args)
    {
        try { return Run(args); }
        catch (Exception ex) { Console.WriteLine(ex.ToString()); return 11; }
    }

    private static int Run(string[] args)
    {
        // The real App schedules OnStartup on the dispatcher, starts the tray and
        // signals other instances. Use a standalone resource host for offline tests.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (string resource in new[] { "Palette.Light", "Styles" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
                { Source = new Uri("/FocusTrace;component/Themes/" + resource + ".xaml", UriKind.Relative) });
        var output=Directory.CreateDirectory(args[0]).FullName;
        using var store = new FocusLedgerStore(":memory:");
        store.Initialize();
        var settings = new AppSettings();
        if (settings.RetentionEnabled) return 7;
        var legacy = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("""{"ApplyRetentionOnStartup":true,"RetentionDays":14}""");
        if (legacy?.RetentionEnabled != false) return 8;
        FocusAudio.Initialize(settings);
        ThemeService.Apply(AppTheme.Light,null);
        var rules = new RuleService(store);
        var recorder = new RecordingService(store,settings,rules);
        var prefs = new SettingsViewModel(settings,store,recorder,rules);
        var intent = new IntentViewModel(store,rules);
        var today = new TodayViewModel(recorder,rules,intent);
        var report = new ReportViewModel(store,rules,recorder);
        var calendar = new CalendarViewModel(store,settings.HolidayRegion);
        var main = new MainViewModel(today,report,new RulesViewModel(rules,recorder),calendar,prefs,recorder);
        prefs.LanguageChanged += (_,_)=>main.RebuildForLanguage();
        rules.Changed += (_,_)=>main.OnRulesChanged();
        var window=new MainWindow {DataContext=main};
        var root = (FrameworkElement)window.Content;
        void Render(string name,int w=1144,int h=730)
        {
            var size = new Size(w,h);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            root.Dispatcher.Invoke(()=>{}, DispatcherPriority.ApplicationIdle);
            root.UpdateLayout();
            var family = (FontFamily)app.FindResource("UiFont");
            foreach (var label in Visuals<TextBlock>(root))
            {
                if (label.Text == "深度专注与静默专注之和")
                    throw new InvalidOperationException("Unexpected duplicate focus caption.");
                if (label.Text == Loc.T("Nav_Today") && !label.FontFamily.Equals(family))
                    throw new InvalidOperationException($"Navigation font did not follow the theme in {name}.");
            }
            var b = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            b.Render(root);
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(b));
            using var file = File.Create(Path.Combine(output,name+".png"));
            e.Save(file);
            Console.WriteLine($"{name} {w}x{h} measured {root.DesiredSize}");
        }
        if (window.Title.Length < 3 || settings.StartPaused==false || recorder.IsRecording) return 1;
        Render("home");
        var home = Visuals<TodayView>(root).Single();
        var scroll = Visuals<ScrollViewer>(home).First();
        if (scroll.ScrollableHeight <= 0 || scroll.ScrollableWidth > 0 ||
            Visuals<TimelineControl>(home).Single().ActualHeight < 140)
            throw new InvalidOperationException("Expected vertical scrolling and a taller timeline.");
        Button Card(string name) => home.FindName(name) is Button { IsEnabled: true, Command: not null } card
            ? card : throw new InvalidOperationException($"Missing or inactive card: {name}");
        HashSet<string> CardText(string name) => Visuals<TextBlock>(Card(name))
            .Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text).ToHashSet();
        if (today.FocusApps.Count != 0 || calendar.TodayPlans.Count != 0 ||
            !CardText("FocusAppsCard").Contains(Loc.T("Today_NoFocusApps")) ||
            !CardText("TodayPlansCard").Contains(Loc.T("Today_NoPlans")))
            throw new InvalidOperationException("Expected an empty state in both home cards.");
        main.Selected=main.Entries[4];
        prefs.StorageInfo = "Demo · 0 records";
        prefs.RetentionEnabled = true;
        if (!AppSettings.Load().RetentionEnabled) return 9;
        prefs.RetentionEnabled = false;
        if (AppSettings.Load().RetentionEnabled) return 10;
        prefs.SetProfileCommand.Execute("research");
        prefs.SetProfileCommand.Execute("design");
        if (rules.Profile!="research+design")return 2;
        Render("profiles");
        prefs.Section=1;
        Render("themes");
        prefs.SetThemeCommand.Execute("Dark");
        Render("pine");
        prefs.IsEnglish=true;
        if (!window.Title.StartsWith("FocusTrace") || !prefs.Profiles[1].IsSelected || prefs.Profiles[1].Label!="Research")return 3;
        prefs.SetThemeCommand.Execute("Midnight");
        Render("sound-en",894,575);
        prefs.Section=0;
        Render("profiles-en",894,575);
        foreach (var item in Visuals<ListBoxItem>(root).Where(i => i.Content is string))
        {
            var text = Visuals<TextBlock>(item).Single(t => t.Text == (string)item.Content);
            var title = new FormattedText(text.Text, FocusLedger.App.Localization.Localization.Instance.Culture, FlowDirection.LeftToRight,
                new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
                text.FontSize, text.Foreground, 1);
            if (title.Width > item.ActualWidth - 20)
                throw new InvalidOperationException($"Settings tab clipped after language change: {text.Text}");
        }
        main.ShowRules();Render("rules-en",894,575);
        main.ShowToday();Render("home-en",894,575);
        intent.BeginEditCommand.Execute(null);Render("timer-en",894,575);
        intent.CancelEditCommand.Execute(null);
        main.Selected=main.Entries[4];prefs.Section=2;prefs.StorageInfo="Demo · 0 records";Render("privacy",894,575);
        prefs.IsEnglish=false;
        prefs.SetThemeCommand.Execute("Sand");
        main.Selected=main.Entries[2];Render("plan");
        prefs.SetThemeCommand.Execute("Light");
        main.ShowRules();Render("rules");
        var now = DateTimeOffset.Now;
        var day = DateOnly.FromDateTime(now.LocalDateTime);
        var end = Math.Max(now.ToUnixTimeMilliseconds(), DailyAggregator.DayRangeUtc(day).StartUtcMs + 56 * 60_000L);
        var data=Enumerable.Range(0,672).Select(i=>new Sample(end-(672-i)*5000L,0,
            i<240?"rhino.exe":i<352?"msedge.exe":i<522?"zotero.exe":"winword.exe",
            i<240?"Studio":i<352?"游戏直播":i<522?"Reading":"Notes",ContextLevel.Neutral,0.6,AppClass.Other,
            i is >=100 and <172?195:0, i is >=100 and <172 or >=352 and <522?0:25,0,0UL,
            i is >=100 and <172?0:32,0,MediaPlaybackState.None,null,null,false)).ToList();
        store.AppendSamples(data);
        recorder.ReloadToday();
        int start = Math.Clamp(now.Hour - 1, 0, 21) * 60;
        store.AddPlanRange(day, start, start + 60, "整理参考资料");
        store.AddPlanRange(day, start + 60, start + 120, "方案设计");
        store.AddPlanRange(day, start + 120, start + 180, "撰写研究笔记");
        calendar.RefreshTodayPlans(now.LocalDateTime.AddDays(1));
        if (calendar.TodayPlans.Count != 0) throw new InvalidOperationException("Plans leaked into tomorrow.");
        calendar.RefreshTodayPlans(now.LocalDateTime);
        if (calendar.TodayPlans.Count != 3 || calendar.TodayPlans.Count(p => p.IsCurrent) != 1)
            throw new InvalidOperationException("Expected three plans and one current plan.");

        main.ShowToday();Render("activity");
        home = Visuals<TodayView>(root).Single();
        scroll = Visuals<ScrollViewer>(home).First();
        var appText = CardText("FocusAppsCard");
        var planText = CardText("TodayPlansCard");
        if (!Visuals<TextBlock>(home).Any(t => t.Text.StartsWith(today.Headline) &&
                t.Text.Contains('/') && t.Text.EndsWith(today.TotalText)))
            throw new InvalidOperationException("Focused and tracked time must share the headline.");
        if (today.FocusApps.Count is < 1 or > 3 ||
            appText.Contains(Loc.T("Today_NoFocusApps")) || planText.Contains(Loc.T("Today_NoPlans")) ||
            today.FocusApps.Any(a => !appText.Contains(a.Name) || !appText.Contains(a.Duration)) ||
            calendar.TodayPlans.Any(p => !planText.Contains(p.Title) || !planText.Contains(p.TimeRange)))
            throw new InvalidOperationException("Expected today's app durations and plans in the cards.");
        Render("activity-narrow", 894, 575);
        scroll.ScrollToBottom();
        Render("activity-bottom", 894, 575);
        if (scroll.ScrollableWidth > 0 || scroll.VerticalOffset <= 0 ||
            Math.Abs(scroll.VerticalOffset - scroll.ScrollableHeight) > 1)
            throw new InvalidOperationException("Cannot reach the bottom of the narrow home page.");

        // Only simulate the UI state. Never start a real collector in the preview.
        scroll.ScrollToTop();
        today.IsRecording = true;
        today.RecordButtonText = Loc.T("Today_Pause");
        main.StatusText = Loc.T("Status_Recording");
        Render("tracking", 1144, 730);
        if (scroll.ScrollableHeight <= 0 || recorder.IsRecording)
            throw new InvalidOperationException("The active home page needs to scroll with the banner hidden.");
        today.Headline = "12 小时 08 分";
        today.TotalText = "15 小时 57 分";
        Render("long-duration", 894, 575);
        today.Refresh();
        main.UpdateStatus();

        report.PreviousDayCommand.Execute(null);
        Card("FocusAppsCard").Command!.Execute(null);
        if (main.Current != report || !report.HasData)
            throw new InvalidOperationException("The app card did not return to today's report.");
        Render("insights");
        var insights = Visuals<ReportView>(root).Single();
        var headings = Visuals<TextBlock>(insights).Select(t => t.Text).ToList();
        int stats = headings.IndexOf(Loc.T("Report_Stats"));
        if (stats < 0 || stats >= headings.IndexOf(Loc.T("Report_FlowTitle")))
            throw new InvalidOperationException("Stats must precede app flow.");
        Render("insights-full", 1144, 730 + (int)Math.Ceiling(Visuals<ScrollViewer>(insights).First().ScrollableHeight));
        Render("insights-narrow", 894, 1400);
        main.ShowToday();
        Render("activity-full", 1144, 920);
        home = Visuals<TodayView>(root).Single();
        Card("TodayPlansCard").Command!.Execute(null);
        if (main.Current != calendar || !calendar.Days.Any(d => d.IsToday && d.IsSelected && d.HasPlan))
            throw new InvalidOperationException("The plans card did not select today.");
        Render("week", 1144, 730);
        // Offline focus must contribute to the total without crediting the foreground app.
        store.AddManualFocus(data[0].TsUtcMs, end);
        main.ShowToday();
        if (today.FocusApps.Count != 0 || today.Headline != today.TotalText || today.Breakdown != 1d.ToString("0%"))
            throw new InvalidOperationException("Offline focus was attributed to an app.");
        if (AppSettings.Load().Profile!="research+design" || AppSettings.Load().Theme!="Light" ||
            recorder.IsRecording || today.Segments.Count<1 || !window.Title.StartsWith("专注实录"))return 5;
        Console.WriteLine("PASS: bilingual shell, profile persistence, themes, navigation, test data only.");
        return 0;
    }
}
