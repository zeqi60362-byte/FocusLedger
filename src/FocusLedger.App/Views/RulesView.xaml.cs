using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Input;
using FocusLedger.App.ViewModels;

namespace FocusLedger.App.Views;

public partial class RulesView : UserControl
{
    private RulesViewModel? _current;

    public RulesView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not RulesViewModel vm) return;
        if (_current is not null) _current.RevealNew -= OnRevealNew;
        _current = vm;
        vm.RevealNew += OnRevealNew;
        vm.Reload();
        await vm.LoadRecentsAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_current is { } vm) vm.RevealNew -= OnRevealNew;
        _current = null;
    }

    private void OnRevealNew(object? sender, EventArgs e)
    {
        if (_current?.Rows.FirstOrDefault(r => r.IsNew) is { } row)
            List.ScrollIntoView(row);
    }

    private void ClearFilter(object sender, RoutedEventArgs e)
    {
        FilterBox.Clear();
        FilterBox.Focus();
    }

    private void FocusPattern(object sender, RoutedEventArgs e)
    {
        PatternBox.Focus();
        PatternBox.SelectAll();
    }

    private void OnRuleRowClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: RuleRow { IsNew: true } row })
            _current?.ClearNewCommand.Execute(row);
    }
}


/// <summary>
/// Templates normally recreate the page on every visit. Reuse one page per rules model,
/// keeping the search, draft and scroll position without tying its lifetime to the process.
/// </summary>
public sealed class RulesHost : Decorator
{
    private static readonly ConditionalWeakTable<RulesViewModel, RulesView> Pages = new();

    public RulesHost()
    {
        DataContextChanged += (_, _) => Attach();
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Child = null;
    }

    private static RulesView Page(RulesViewModel model) => Pages.GetValue(model, static vm =>
        new RulesView { DataContext = vm, UseLayoutRounding = true });

    private void Attach()
    {
        if (DataContext is not RulesViewModel model)
        {
            Child = null;
            return;
        }

        var page = Page(model);
        if (ReferenceEquals(Child, page)) return;
        if (page.Parent is RulesHost previous) previous.Child = null;
        Child = page;
    }

    public static void WarmUp(FrameworkElement outlet)
    {
        // Both steps run after visible work and pending input. The detached page reads no
        // windows and joins no event streams until it is actually loaded into the UI.
        _ = outlet.Dispatcher.InvokeAsync(() =>
        {
            if (!outlet.IsVisible || outlet.DataContext is not MainViewModel main) return;
            var model = main.Entries.Select(e => e.ViewModel).OfType<RulesViewModel>().FirstOrDefault();
            if (model is null || Pages.TryGetValue(model, out _)) return;
            var page = Page(model);
            _ = outlet.Dispatcher.InvokeAsync(() =>
            {
                if (page.Parent is not null || !outlet.IsVisible) return;
                var size = outlet.RenderSize;
                if (size.Width <= 0 || size.Height <= 0) return;
                page.Measure(size);
                page.Arrange(new Rect(size));
            }, DispatcherPriority.ApplicationIdle);
        }, DispatcherPriority.ApplicationIdle);
    }
}
