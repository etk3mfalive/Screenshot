using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ScreenPen.Models;
using ScreenPen.Services;

namespace ScreenPen.Controls;

public partial class Toolbar : UserControl
{
    #region 事件

    public event Action<BrushType>? BrushTypeChanged;
    public event Action<Color>? ColorChanged;
    public event Action<double>? BrushSizeChanged;
    public event Action<ToolType>? ToolChanged;
    public event Action? UndoRequested;
    public event Action? RedoRequested;
    public event Action? NewPageRequested;
    public event Action? ExportPdfRequested;
    public event Action? ExportAllPdfRequested;
    public event Action? ClipboardRequested;
    public event Action? SettingsRequested;
    public event Action? HideRequested;
    public event Action? PrevPageRequested;
    public event Action? NextPageRequested;

    #endregion

    private Color _currentColor = Colors.Red;
    private readonly List<Border> _colorBorders = new();
    private bool _isDragging;
    private Point _dragStart;

    public Toolbar()
    {
        InitializeComponent();
        LoadColors();
        if (SizeLabel != null)
        {
            double pct = SizeSlider.Value / 100.0;
            double size = Math.Max(0.5, Math.Pow(pct, 2.0) * 50.0);
            SizeLabel.Text = ((int)Math.Round(size)).ToString();
        }
    }

    #region 拖动支持

    private void Toolbar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _dragStart = e.GetPosition(this);
        CaptureMouse();
    }

    private void Toolbar_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;

        // 在 Grid 中使用 Margin + HorizontalAlignment 模拟拖动
        var parent = this.Parent as Grid;
        if (parent == null) return;

        var currentPos = e.GetPosition(parent);
        double newLeft = currentPos.X - _dragStart.X;
        double newTop = currentPos.Y - _dragStart.Y;

        this.HorizontalAlignment = HorizontalAlignment.Left;
        this.VerticalAlignment = VerticalAlignment.Top;
        this.Margin = new Thickness(newLeft, newTop, 0, 0);
    }

    private void Toolbar_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        ReleaseMouseCapture();
    }

    #endregion

    #region 颜色系统

    private void LoadColors()
    {
        ColorPanel.Items.Clear();
        _colorBorders.Clear();

        foreach (var hex in SettingsService.Current.CustomColors)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                AddColorButton(color);
            }
            catch { }
        }
    }

    private void AddColorButton(Color color)
    {
        var border = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(color),
            BorderThickness = new Thickness(2),
            BorderBrush = color == _currentColor
                ? new SolidColorBrush(Colors.White)
                : Brushes.Transparent,
            Margin = new Thickness(2, 0, 2, 0),
            Cursor = Cursors.Hand,
            Tag = color
        };

        border.MouseLeftButtonDown += (s, e) =>
        {
            _currentColor = color;
            UpdateColorSelection();
            ColorChanged?.Invoke(color);
        };

        // 滚轮切换颜色
        border.MouseWheel += (s, e) =>
        {
            var idx = _colorBorders.IndexOf(border);
            if (idx >= 0 && _colorBorders.Count > 0)
            {
                idx = e.Delta > 0
                    ? (idx + 1) % _colorBorders.Count
                    : (idx - 1 + _colorBorders.Count) % _colorBorders.Count;
                var newBorder = _colorBorders[idx];
                if (newBorder.Tag is Color c)
                {
                    _currentColor = c;
                    UpdateColorSelection();
                    ColorChanged?.Invoke(c);
                }
            }
            e.Handled = true;
        };

        _colorBorders.Add(border);
        ColorPanel.Items.Add(border);
    }

    private void UpdateColorSelection()
    {
        foreach (var b in _colorBorders)
        {
            if (b.Tag is Color c && c == _currentColor)
                b.BorderBrush = new SolidColorBrush(Colors.White);
            else
                b.BorderBrush = Brushes.Transparent;
        }
    }

    private void BtnAddColor_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new WF.ColorDialog
        {
            Color = SD.Color.FromArgb(_currentColor.R, _currentColor.G, _currentColor.B),
            FullOpen = true,
            AllowFullOpen = true
        };

        if (dialog.ShowDialog() == WF.DialogResult.OK)
        {
            var c = dialog.Color;
            var newColor = Color.FromArgb(c.A, c.R, c.G, c.B);
            var hex = $"#{newColor.R:X2}{newColor.G:X2}{newColor.B:X2}";

            if (!SettingsService.Current.CustomColors.Contains(hex))
            {
                SettingsService.Current.CustomColors.Add(hex);
                SettingsService.Save();
                AddColorButton(newColor);
            }
        }
    }

    #endregion

    #region 笔刷按钮

    private void SetActiveBrush(BrushType type)
    {
        BtnBallpoint.IsChecked = type == BrushType.Ballpoint;
        BtnHighlighter.IsChecked = type == BrushType.Highlighter;
        BtnFountainPen.IsChecked = type == BrushType.FountainPen;
        BtnPencil.IsChecked = type == BrushType.Pencil;

        // 切换回画笔模式
        BtnEraser.IsChecked = false;
        ToolChanged?.Invoke(ToolType.Pen);

        BrushTypeChanged?.Invoke(type);
    }

    private void BtnBallpoint_Click(object sender, RoutedEventArgs e) => SetActiveBrush(BrushType.Ballpoint);
    private void BtnHighlighter_Click(object sender, RoutedEventArgs e) => SetActiveBrush(BrushType.Highlighter);
    private void BtnFountainPen_Click(object sender, RoutedEventArgs e) => SetActiveBrush(BrushType.FountainPen);
    private void BtnPencil_Click(object sender, RoutedEventArgs e) => SetActiveBrush(BrushType.Pencil);

    #endregion

    #region 工具按钮

    private void BtnEraser_Click(object sender, RoutedEventArgs e)
    {
        // 取消笔刷选中
        BtnBallpoint.IsChecked = false;
        BtnHighlighter.IsChecked = false;
        BtnFountainPen.IsChecked = false;
        BtnPencil.IsChecked = false;

        var isEraser = BtnEraser.IsChecked == true;
        ToolChanged?.Invoke(isEraser ? ToolType.Eraser : ToolType.Pen);
    }

    private void BtnUndo_Click(object sender, RoutedEventArgs e) => UndoRequested?.Invoke();
    private void BtnRedo_Click(object sender, RoutedEventArgs e) => RedoRequested?.Invoke();
    private void BtnClipboard_Click(object sender, RoutedEventArgs e) => ClipboardRequested?.Invoke();
    private void BtnNewPage_Click(object sender, RoutedEventArgs e) => NewPageRequested?.Invoke();
    private void BtnExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Shift)
            ExportPdfRequested?.Invoke();
        else
            ExportAllPdfRequested?.Invoke();
    }

    private void BtnPrevPage_Click(object sender, RoutedEventArgs e) => PrevPageRequested?.Invoke();
    private void BtnNextPage_Click(object sender, RoutedEventArgs e) => NextPageRequested?.Invoke();

    /// <summary>更新页码显示，仅多页时可见</summary>
    public void UpdatePageLabel(int current, int total)
    {
        if (total <= 1)
        {
            PageLabel.Visibility = Visibility.Collapsed;
            BtnPrevPage.Visibility = Visibility.Collapsed;
            BtnNextPage.Visibility = Visibility.Collapsed;
        }
        else
        {
            PageLabel.Text = $"{current}/{total}";
            PageLabel.Visibility = Visibility.Visible;
            BtnPrevPage.Visibility = Visibility.Visible;
            BtnNextPage.Visibility = Visibility.Visible;
        }
    }
    private void BtnSettings_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();
    private void BtnHide_Click(object sender, RoutedEventArgs e) => HideRequested?.Invoke();

    #endregion

    #region 大小滑块

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (SizeLabel == null) return;
        // 非线性映射：0-100% → 0.5-50px，细端精细
        double pct = e.NewValue / 100.0;
        double size = Math.Max(0.5, Math.Pow(pct, 2.0) * 50.0);
        int displaySize = (int)Math.Round(size);
        SizeLabel.Text = displaySize.ToString();
        BrushSizeChanged?.Invoke(size);
    }

    #endregion

    public void SelectBrush(BrushType brushType)
    {
        SetActiveBrush(brushType);
    }

    public void ToggleEraser()
    {
        BtnEraser.IsChecked = !BtnEraser.IsChecked;
        BtnEraser_Click(this, new RoutedEventArgs());
    }

    public void SetCurrentColor(Color color)
    {
        _currentColor = color;
        UpdateColorSelection();
    }
}
