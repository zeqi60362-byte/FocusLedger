using System.Windows;
using FocusLedger.App.Services;

namespace FocusLedger.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Views.RulesHost.WarmUp(PageHost);
        ThemeService.ApplyTitleBar(this, ThemeService.CurrentTheme is AppTheme.Dark or AppTheme.Midnight);
    }
}
