using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32;
using ScreenPen.Controls;
using ScreenPen.Models;
using ScreenPen.Services;

namespace ScreenPen;

public partial class MainWindow : Window
{
    #region P/Invoke

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private const int VK_RBUTTON = 0x02;

    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private const uint SWP_SHOWWINDOW = 0x0040;

    #endregion

    private HotkeyService? _hotkeyService;
    private TrayService? _trayService;
    private readonly ObservableCollection<PageModel> _pages = new();
    private int _currentPageIndex = -1;
    private bool _isRightDragging;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        Closing += (_, e) => MainWindow_Closing(e);
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            SettingsService.Load();
            _trayService = new TrayService(OnTrayAction);
            _trayService.Initialize();

            var hwnd = new WindowInteropHelper(this).EnsureHandle();
            var source = HwndSource.FromHwnd(hwnd);
            source?.AddHook(WndProc);

            _hotkeyService = new HotkeyService(hwnd);
            RegisterHotkeys();
            WireToolbarEvents();

            DrawCanvasControl.SetMaxUndoDepth(SettingsService.Current.UndoDepth);
            DrawCanvasControl.MouseRightButtonDown += OnRightButtonDown;

            CoverAllScreens();

            if (SettingsService.Current.StartMinimized)
            {
                Hide();
            }
            else
            {
                CreateBlankPage();
                Show();
                SetFullScreen();
                CenterToolbar();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"启动失败: {ex.Message}\n\n{ex.StackTrace}",
                "ScreenPen 错误", MessageBoxButton.OK, MessageBoxImage.Error);
            Application.Current.Shutdown();
        }
    }

    #region 工具栏事件

    private void WireToolbarEvents()
    {
        ToolbarControl.BrushTypeChanged += type =>
        {
            DrawCanvasControl.CurrentBrushType = type;
            DrawCanvasControl.CurrentTool = ToolType.Pen;
        };
        ToolbarControl.ColorChanged += color => DrawCanvasControl.CurrentColor = color;
        ToolbarControl.BrushSizeChanged += size => DrawCanvasControl.CurrentThickness = size;
        ToolbarControl.ToolChanged += tool => DrawCanvasControl.CurrentTool = tool;
        ToolbarControl.UndoRequested += () => DrawCanvasControl.Undo();
        ToolbarControl.RedoRequested += () => DrawCanvasControl.Redo();
        ToolbarControl.ClipboardRequested += CopyToClipboard;
        ToolbarControl.NewPageRequested += NewPage;
        ToolbarControl.PrevPageRequested += () => SwitchPage(-1);
        ToolbarControl.NextPageRequested += () => SwitchPage(1);
        ToolbarControl.ExportPdfRequested += ExportCurrentPdf;
        ToolbarControl.ExportAllPdfRequested += ExportAllPdf;
        ToolbarControl.SettingsRequested += OpenSettings;
        ToolbarControl.HideRequested += HideToTray;
    }

    #endregion

    #region 系统托盘

    private void OnTrayAction(string action)
    {
        Dispatcher.Invoke(() =>
        {
            switch (action)
            {
                case "ToggleWindow": ToggleWindow(); break;
                case "NewPage": NewPage(); break;
                case "ExportPdf": ExportAllPdf(); break;
                case "ExportCurrentPdf": ExportCurrentPdf(); break;
                case "ExportAllPdf": ExportAllPdf(); break;
                case "Settings": OpenSettings(); break;
                case "Quit":
                    _hotkeyService?.Dispose();
                    _trayService?.Dispose();
                    Application.Current.Shutdown();
                    break;
            }
        });
    }

    public void ToggleWindow()
    {
        if (IsVisible) { HideToTray(); }
        else
        {
            if (_pages.Count == 0) CreateBlankPage();
            Show();
            SetFullScreen();
            CenterToolbar();
            Activate();
        }
    }

    private void HideToTray() => Hide();

    #endregion

    #region 窗口布局

    private void CenterToolbar()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            ToolbarControl.HorizontalAlignment = HorizontalAlignment.Center;
            ToolbarControl.VerticalAlignment = VerticalAlignment.Top;
            ToolbarControl.Margin = new Thickness(0, 10, 0, 0);
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void SetFullScreen()
    {
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        WindowState = WindowState.Normal;
    }

    private void CoverAllScreens()
    {
        SetFullScreen();
        var hwnd = new WindowInteropHelper(this).Handle;
        _ = SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_SHOWWINDOW | 0x0002);
    }

    #endregion

    #region 页面管理（无截图，完全空白页）

    private void CreateBlankPage()
    {
        var page = new PageModel { Index = 0 };
        _pages.Add(page);
        _currentPageIndex = 0;
        DrawCanvasControl.SetPage(page);
        UpdatePageLabel();
    }

    private void NewPage()
    {
        var page = new PageModel { Index = _pages.Count };
        _pages.Add(page);
        _currentPageIndex = _pages.Count - 1;
        DrawCanvasControl.SetPage(page);
        DrawCanvasControl.ClearUndoHistory();
        UpdatePageLabel();
    }

    private void SwitchPage(int delta)
    {
        if (_pages.Count < 2) return;
        int newIndex = _currentPageIndex + delta;
        if (newIndex < 0 || newIndex >= _pages.Count) return;

        // 保存当前页状态后切换
        _currentPageIndex = newIndex;
        DrawCanvasControl.SetPage(_pages[_currentPageIndex]);
        UpdatePageLabel();
    }

    private void UpdatePageLabel()
    {
        ToolbarControl.UpdatePageLabel(_currentPageIndex + 1, _pages.Count);
    }

    #endregion

    #region 右键穿透

    private System.Windows.Threading.DispatcherTimer? _rightClickTimer;

    private void OnRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isRightDragging) return;
        _isRightDragging = true;
        Hide();

        _rightClickTimer = new System.Windows.Threading.DispatcherTimer
        { Interval = TimeSpan.FromMilliseconds(50) };
        _rightClickTimer.Tick += CheckRightButtonRelease;
        _rightClickTimer.Start();
    }

    private void CheckRightButtonRelease(object? sender, EventArgs e)
    {
        short state = GetAsyncKeyState(VK_RBUTTON);
        if ((state & 0x8000) != 0) return;

        _rightClickTimer?.Stop();
        _rightClickTimer = null;
        _isRightDragging = false;

        Dispatcher.Invoke(() =>
        {
            Show();
            SetFullScreen();
            Activate();
        });
    }

    #endregion

    #region 导出

    private void ExportCurrentPdf()
    {
        if (_currentPageIndex < 0 || _currentPageIndex >= _pages.Count) return;
        var dialog = new SaveFileDialog
        {
            Filter = "PDF 文件|*.pdf",
            DefaultExt = "pdf",
            FileName = $"ScreenPen_{DateTime.Now:yyyyMMdd_HHmmss}.pdf"
        };
        if (dialog.ShowDialog() == true)
        {
            var page = _pages[_currentPageIndex];
            var path = dialog.FileName;
            Task.Run(() =>
            {
                PdfExportService.ExportCurrentPage(page, path);
                Dispatcher.Invoke(() =>
                    _trayService?.ShowBalloonTip("ScreenPen", "PDF 导出成功！"));
            });
        }
    }

    private void ExportAllPdf()
    {
        if (_pages.Count == 0) return;
        var dialog = new SaveFileDialog
        {
            Filter = "PDF 文件|*.pdf",
            DefaultExt = "pdf",
            FileName = $"ScreenPen_All_{DateTime.Now:yyyyMMdd_HHmmss}.pdf"
        };
        if (dialog.ShowDialog() == true)
        {
            var pages = _pages.ToList();
            var path = dialog.FileName;
            Task.Run(() =>
            {
                PdfExportService.ExportAllPages(pages, path);
                Dispatcher.Invoke(() =>
                    _trayService?.ShowBalloonTip("ScreenPen", "全部页面 PDF 导出成功！"));
            });
        }
    }

    private void CopyToClipboard()
    {
        if (_currentPageIndex < 0 || _currentPageIndex >= _pages.Count) return;
        try
        {
            PdfExportService.CopyToClipboard(_pages[_currentPageIndex]);
            _trayService?.ShowBalloonTip("ScreenPen", "已复制到剪贴板！");
        }
        catch (Exception ex)
        {
            _trayService?.ShowBalloonTip("ScreenPen", $"截图失败: {ex.Message}",
                WF.ToolTipIcon.Error);
        }
    }

    #endregion

    #region 设置 + 热键 + 杂项

    private void OpenSettings()
    {
        var w = new SettingsWindow { Owner = this };
        if (w.ShowDialog() == true)
        {
            DrawCanvasControl.SetMaxUndoDepth(SettingsService.Current.UndoDepth);
            RegisterHotkeys();
        }
    }

    private void RegisterHotkeys()
    {
        _hotkeyService?.RegisterAll(SettingsService.Current.Hotkeys, HandleHotkey);
    }

    private void HandleHotkey(string name)
    {
        Dispatcher.Invoke(() =>
        {
            switch (name)
            {
                case "ToggleWindow": ToggleWindow(); break;
                case "NewPage": NewPage(); break;
                case "Undo": DrawCanvasControl.Undo(); break;
                case "Redo": DrawCanvasControl.Redo(); break;
                case "EraserMode": ToolbarControl.ToggleEraser(); break;
                case "CopyToClipboard": CopyToClipboard(); break;
                case "ExportPdf": ExportAllPdf(); break;
                case "ExportCurrentPdf": ExportCurrentPdf(); break;
                case "Quit":
                    _hotkeyService?.Dispose();
                    _trayService?.Dispose();
                    Application.Current.Shutdown();
                    break;
            }
        });
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0312) // WM_HOTKEY
        {
            _hotkeyService?.Trigger(wParam.ToInt32());
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { HideToTray(); return; }

        // 数字键 1-0 切换到对应页面
        int pageNum = e.Key switch
        {
            Key.D1 => 1, Key.D2 => 2, Key.D3 => 3, Key.D4 => 4, Key.D5 => 5,
            Key.D6 => 6, Key.D7 => 7, Key.D8 => 8, Key.D9 => 9, Key.D0 => 10,
            _ => -1
        };

        if (pageNum > 0 && pageNum <= _pages.Count)
        {
            _currentPageIndex = pageNum - 1;
            DrawCanvasControl.SetPage(_pages[_currentPageIndex]);
            UpdatePageLabel();
        }
    }

    private void MainWindow_Closing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        HideToTray();
    }

    #endregion
}
