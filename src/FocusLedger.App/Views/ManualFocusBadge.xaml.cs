using System;
using System.Windows;
using System.Windows.Forms;

namespace FocusLedger.App.Views;

/// <summary>
/// 手动记录时的顶部悬浮提示。主窗口被最小化或切到别的程序时出现，
/// 提醒「当前这段正在被记成专注时间」，点击穿透，不影响使用。
/// </summary>
public partial class ManualFocusBadge : Window
{
    public ManualFocusBadge()
    {
        InitializeComponent();
    }

    /// <summary>贴在工作区顶部居中。</summary>
    public void CenterOnTop()
    {
        var work = Screen.PrimaryScreen?.WorkingArea
                   ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);

        UpdateLayout();

        double width = ActualWidth > 0 ? ActualWidth : Width;
        double height = ActualHeight > 0 ? ActualHeight : Height;

        double scale = 1.0;
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is { } target)
        {
            scale = target.TransformToDevice.M11;
            if (scale <= 0)
            {
                scale = 1.0;
            }
        }

        Left = (work.Left / scale) + ((work.Width / scale) - width) / 2;
        Top = (work.Top / scale) + 10;
    }
}
