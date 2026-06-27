using System.IO;

namespace ScreenPen.Services;

/// <summary>
/// 系统托盘服务
/// </summary>
public sealed class TrayService : IDisposable
{
    private WF.NotifyIcon? _notifyIcon;
    private readonly Action<string> _onAction;
    private bool _disposed;

    public TrayService(Action<string> onAction)
    {
        _onAction = onAction;
    }

    public void Initialize()
    {
        _notifyIcon = new WF.NotifyIcon
        {
            Icon = GetDefaultIcon(),
            Text = "ScreenPen - 屏幕画笔",
            Visible = true
        };

        var menu = new WF.ContextMenuStrip();

        menu.Items.Add("显示/隐藏标注窗口", null, (_, _) => _onAction("ToggleWindow"));
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("新建页面", null, (_, _) => _onAction("NewPage"));
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("导出当前页为 PDF", null, (_, _) => _onAction("ExportCurrentPdf"));
        menu.Items.Add("导出所有页为 PDF", null, (_, _) => _onAction("ExportPdf"));
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("设置", null, (_, _) => _onAction("Settings"));
        menu.Items.Add("退出", null, (_, _) => _onAction("Quit"));

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => _onAction("ToggleWindow");
    }

    public void ShowBalloonTip(string title, string text, WF.ToolTipIcon icon = WF.ToolTipIcon.Info)
    {
        _notifyIcon?.ShowBalloonTip(3000, title, text, icon);
    }

    private static SD.Icon GetDefaultIcon()
    {
        try
        {
            var exePath = System.Reflection.Assembly.GetEntryAssembly()?.Location;
            if (exePath != null)
            {
                var icoPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exePath)!, "ScreenPen.ico");
                if (File.Exists(icoPath))
                    return new SD.Icon(icoPath);
            }
        }
        catch { }

        // Fallback: simple pen icon
        using var bmp = new SD.Bitmap(32, 32);
        using var g = SD.Graphics.FromImage(bmp);
        g.Clear(SD.Color.Transparent);
        using var pen = new SD.Pen(SD.Color.DodgerBlue, 2.5f);
        pen.StartCap = SD2D.LineCap.Round;
        pen.EndCap = SD2D.LineCap.Round;
        g.SmoothingMode = SD2D.SmoothingMode.AntiAlias;
        g.DrawLine(pen, 4, 28, 26, 6);
        using var brush = new SD.SolidBrush(SD.Color.DodgerBlue);
        g.FillEllipse(brush, 2, 26, 8, 8);
        return SD.Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _notifyIcon?.Dispose();
            _disposed = true;
        }
    }
}
