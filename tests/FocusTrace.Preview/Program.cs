using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FocusLedger.App;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.App.ViewModels;
using FocusLedger.Storage;
using FocusLedger.Core;

internal static class Program
{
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
        var main = new MainViewModel(today,report,new RulesViewModel(rules,recorder),new CalendarViewModel(store,settings.HolidayRegion),prefs,recorder);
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
        var end=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var data=Enumerable.Range(0,672).Select(i=>new Sample(end-(672-i)*5000L,0,
            i<240?"rhino.exe":i<352?"msedge.exe":i<522?"zotero.exe":"winword.exe",
            i<240?"Studio":i<352?"游戏直播":i<522?"Reading":"Notes",ContextLevel.Neutral,0.6,AppClass.Other,
            i is >=100 and <172?195:0, i is >=100 and <172 or >=352 and <522?0:25,0,0UL,
            i is >=100 and <172?0:32,0,MediaPlaybackState.None,null,null,false)).ToList();
        store.AppendSamples(data);
        recorder.ReloadToday();
        main.ShowToday();Render("activity");
        main.ShowReport();Render("insights");
        if (AppSettings.Load().Profile!="research+design" || AppSettings.Load().Theme!="Light" ||
            recorder.IsRecording || today.Segments.Count<1 || !window.Title.StartsWith("专注实录"))return 5;
        Console.WriteLine("PASS: bilingual shell, profile persistence, themes, navigation, test data only.");
        return 0;
    }
}
