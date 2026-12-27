using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FocusLedger.App;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.App.ViewModels;
using FocusLedger.App.Views;
using FocusLedger.Storage;
using FocusLedger.Core;

internal static class Program
{
    private static int CountVisuals(DependencyObject root)
    {
        int count = root is CheckBox ? 1 : 0;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            count += CountVisuals(VisualTreeHelper.GetChild(root, i));
        return count;
    }

    private static bool CheckCache(RulesViewModel vm)
    {
        var size = new Size(780, 650);
        var host = new RulesHost { DataContext = vm };
        host.Measure(size);
        host.Arrange(new Rect(size));
        host.UpdateLayout();
        var cached = host.Child;
        if (cached is not RulesView) return false;

        var timings = new List<double>();
        for (int i = 0; i < 7; ++i)
        {
            host.DataContext = null;
            var t = Stopwatch.StartNew();
            host = new RulesHost { DataContext = vm };
            host.Measure(size);
            host.Arrange(new Rect(size));
            host.UpdateLayout();
            timings.Add(t.Elapsed.TotalMilliseconds);
            if (!ReferenceEquals(cached, host.Child)) return false;
        }
        Console.WriteLine($"Cache reused; host attach / layout median={timings.Order().ElementAt(3):F2} ms");
        return true;
    }

    private static void Preview(RulesViewModel vm, int width, int height, string name)
    {
        var page = new RulesView { DataContext = vm, Background = (Brush)Application.Current.FindResource("Bg") };
        var size = new Size(width, height);
        page.Measure(size);
        page.Arrange(new Rect(size));
        page.UpdateLayout();
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        string path = System.IO.Path.Combine(AppContext.BaseDirectory, name + ".png");
        using var stream = System.IO.File.Create(path);
        encoder.Save(stream);
    }

    [STAThread]
    public static int Main(string[] args)
    {
        var app = new App();
        app.InitializeComponent();
        using var store = new FocusLedgerStore(":memory:");
        store.Initialize();
        var rules = new RuleService(store, "design");
        // Match the 198-row baseline despite profile catalog deduplication.
        for (int i = rules.Catalog.Count; i < 198; ++i)
            store.InsertUserRule(new Rule(0, RuleMatchType.Process, $"TestApp{i}.exe",
                ContextLevel.Task, AppClass.Typing, 50, IsBuiltin: false));
        rules.Reload();
        var recorder = new RecordingService(store, new AppSettings { StartPaused = true }, rules);
        var vm = new RulesViewModel(rules, recorder);
        int controls = 0;
        foreach (var lang in new[] { AppLanguage.Chinese, AppLanguage.English })
        {
            FocusLedger.App.Localization.Localization.Instance.SetLanguage(lang);
            vm.Reload();
            var timings = new List<double>();
            for (int i = 0; i < 7; i++)
            {
                var timer = Stopwatch.StartNew();
                var view = new RulesView { DataContext = vm };
                var size = new Size(780, 650);
                view.Measure(size);
                view.Arrange(new Rect(size));
                view.UpdateLayout();
                timer.Stop();
                timings.Add(timer.Elapsed.TotalMilliseconds);
                controls = CountVisuals(view);
            }
            if (!CheckCache(vm)) return 14;
            if (args.Contains("--preview"))
            {
                ThemeService.Apply(lang == AppLanguage.Chinese ? AppTheme.Light : AppTheme.Midnight, null);
                Preview(vm, 780, 650, "rules-" + lang);
                Preview(vm, 605, 522, "compact-rules-" + lang);
            }
            Console.WriteLine($"{lang} rows={vm.Rows.Count}, checks={controls}, first={timings[0]:F1} ms, warm upper median={timings.Skip(1).Order().Take(4).Last():F2} ms");
        }
        if (Loc.T("Rule_Heading") == "Rule_Heading") return 11;
        var first = vm.Rows.First(r => r.IsBuiltin);
        first.Enabled = false;
        vm.Reload();
        bool retained = vm.Rows.Any(r => r.Rule.Id == first.Rule.Id && !r.Enabled);
        Console.WriteLine($"Disabled built-in still visible={retained}");
        if (!retained || controls < 2 || controls >= 30) return 1;
        first.Enabled = true;
        if (!rules.EffectiveRules.Contains(first.Rule)) return 2;
        vm.Query = "RHINO";
        var design = vm.Rows.Single();
        design.Enabled = false;
        rules.SetProfile("research");
        vm.Reload();
        if (vm.Rows.Count != 0) return 3;
        rules.SetProfile("research+design");
        vm.Reload();
        if (vm.Rows.Single().Enabled || rules.Current.Match("rhino.exe", "").Context != ContextLevel.Neutral) return 4;
        vm.Rows.Single().Enabled = true;
        if (rules.Current.Match("rhino.exe", "").Context != ContextLevel.Task) return 5;
        vm.SelectedRecent = new RecentWindow("chrome.exe", "测试直播 - Google Chrome");
        vm.UseWindowCommand.Execute(null);
        if (vm.Mode != 0 || vm.Pattern != "测试直播" || vm.CategoryIndex != 2) return 12;
        if (rules.UserRules.Any(r => r.Pattern == "测试直播")) return 13;
        vm.SaveRuleCommand.Execute(null);
        if (rules.Current.Match("rhino.exe", "课程 测试直播").Context != ContextLevel.Distraction) return 6;
        vm.Pattern = "测试直播";
        vm.SaveRuleCommand.Execute(null);
        if (!vm.OnlyMine || vm.Rows.Count != 1) return 7;
        vm.CycleCategoryCommand.Execute(vm.Rows.Single());
        vm.Rows.Single().Enabled = false;
        vm.Rows.Single().Enabled = true;
        if (rules.Current.Match("rhino.exe", "测试直播").Context != ContextLevel.Task) return 8;
        vm.Mode = 1;
        vm.Pattern = "ReadHere";
        vm.CategoryIndex = 1;
        vm.SaveRuleCommand.Execute(null);
        if (rules.FindProcessRule("readhere.exe")?.Context != ContextLevel.Neutral) return 9;
        rules.SetProfile("custom");
        vm.Reload();
        vm.OnlyMine = false;
        if (vm.Rows.Any(row => row.IsBuiltin) || vm.Rows.Count != rules.UserRules.Count) return 10;
        Console.WriteLine("PASS: virtualization, disabled built-in and profile rules, search, duplicate guard, overrides, persistence");
        return 0;
    }
}
