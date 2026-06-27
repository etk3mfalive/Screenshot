using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ScreenPen.Models;
using ScreenPen.Services;

namespace ScreenPen.Controls;

/// <summary>
/// 自定义绘制画布：使用 Path 子元素渲染笔划
/// </summary>
public class DrawCanvas : Canvas
{
    #region 依赖属性

    public static readonly DependencyProperty CurrentBrushTypeProperty =
        DependencyProperty.Register(nameof(CurrentBrushType), typeof(BrushType), typeof(DrawCanvas),
            new PropertyMetadata(BrushType.Ballpoint));

    public static readonly DependencyProperty CurrentColorProperty =
        DependencyProperty.Register(nameof(CurrentColor), typeof(Color), typeof(DrawCanvas),
            new PropertyMetadata(Colors.Red));

    public static readonly DependencyProperty CurrentThicknessProperty =
        DependencyProperty.Register(nameof(CurrentThickness), typeof(double), typeof(DrawCanvas),
            new PropertyMetadata(3.0));

    public static readonly DependencyProperty CurrentToolProperty =
        DependencyProperty.Register(nameof(CurrentTool), typeof(ToolType), typeof(DrawCanvas),
            new PropertyMetadata(ToolType.Pen));

    public static readonly DependencyProperty EraserRadiusProperty =
        DependencyProperty.Register(nameof(EraserRadius), typeof(double), typeof(DrawCanvas),
            new PropertyMetadata(20.0));

    public BrushType CurrentBrushType
    {
        get => (BrushType)GetValue(CurrentBrushTypeProperty);
        set => SetValue(CurrentBrushTypeProperty, value);
    }

    public Color CurrentColor
    {
        get => (Color)GetValue(CurrentColorProperty);
        set => SetValue(CurrentColorProperty, value);
    }

    public double CurrentThickness
    {
        get => (double)GetValue(CurrentThicknessProperty);
        set => SetValue(CurrentThicknessProperty, value);
    }

    public ToolType CurrentTool
    {
        get => (ToolType)GetValue(CurrentToolProperty);
        set => SetValue(CurrentToolProperty, value);
    }

    public double EraserRadius
    {
        get => (double)GetValue(EraserRadiusProperty);
        set => SetValue(EraserRadiusProperty, value);
    }

    #endregion

    private PageModel _currentPage = new();
    private Stroke? _currentStroke;
    private bool _isDrawing;
    private readonly List<Point> _rawInput = new();

    // 预览用的临时 Path
    private Path? _previewPath;

    // 橡皮擦可视化圆圈
    private Ellipse? _eraserCircle;

    // Stroke → Path 映射，用于橡皮擦和撤销
    private readonly Dictionary<Stroke, Path> _strokeToPath = new();

    // 撤销/重做栈
    private readonly Stack<UndoAction> _undoStack = new();
    private readonly Stack<UndoAction> _redoStack = new();
    private int _maxUndoDepth = 50;

    public PageModel CurrentPage => _currentPage;

    public DrawCanvas()
    {
        Background = Brushes.Transparent;
        ClipToBounds = true;
        Focusable = true;

        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseMove += OnMouseMove;
        MouseWheel += OnMouseWheel;
    }

    public void SetPage(PageModel page)
    {
        // 清除旧页面的所有视觉元素
        Children.Clear();
        _strokeToPath.Clear();

        _currentPage = page;

        // 重新渲染已有笔划
        foreach (var stroke in _currentPage.Strokes)
        {
            var path = CreatePathForStroke(stroke);
            Children.Add(path);
            _strokeToPath[stroke] = path;
        }
    }

    public void SetMaxUndoDepth(int depth) => _maxUndoDepth = depth;

    public void ClearUndoHistory()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }

    #region 鼠标事件

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try
        {
            if (CurrentTool == ToolType.Eraser)
            {
                _isDrawing = true;
                EraseAtPoint(e.GetPosition(this));
                CaptureMouse();
                return;
            }

            _isDrawing = true;
            _rawInput.Clear();
            _rawInput.Add(e.GetPosition(this));

            _currentStroke = new Stroke
            {
                Color = CurrentBrushType == BrushType.Highlighter
                    ? Color.FromArgb(100, CurrentColor.R, CurrentColor.G, CurrentColor.B)
                    : CurrentColor,
                BrushType = CurrentBrushType,
                Thickness = CurrentThickness
            };

            CaptureMouse();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"MouseDown: {ex.Message}");
        }
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawing) return;

        _isDrawing = false;
        ReleaseMouseCapture();

        // 橡皮擦模式不需要后续处理
        if (_currentStroke == null) return;

        // 贝塞尔平滑
        SmoothStroke(_currentStroke, _rawInput);

        if (_currentStroke.SmoothPoints.Count >= 2)
        {
            _currentPage.Strokes.Add(_currentStroke);
            PushUndo(new UndoAction { Type = UndoActionType.AddStroke, Stroke = _currentStroke });
            _redoStack.Clear();

            // 创建并添加可见的 Path
            var path = CreatePathForStroke(_currentStroke);
            Children.Add(path);
            _strokeToPath[_currentStroke] = path;
        }

        // 移除预览
        RemovePreviewPath();

        _currentStroke = null;
        _rawInput.Clear();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var pt = e.GetPosition(this);

        if (CurrentTool == ToolType.Eraser)
        {
            UpdateEraserCircle(pt);
            if (_isDrawing) EraseAtPoint(pt);
            return;
        }

        HideEraserCircle();

        if (_isDrawing && _currentStroke != null)
        {
            _rawInput.Add(pt);

            var preview = new Stroke
            {
                Color = _currentStroke.Color,
                BrushType = _currentStroke.BrushType,
                Thickness = _currentStroke.Thickness
            };
            SmoothStroke(preview, _rawInput);

            if (preview.SmoothPoints.Count >= 2)
            {
                UpdatePreviewPath(preview);
            }
        }
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            double delta = e.Delta > 0 ? 1 : -1;
            if (CurrentTool == ToolType.Eraser)
                EraserRadius = Math.Max(5, Math.Min(100, EraserRadius + delta * 5));
            else
                CurrentThickness = Math.Max(1, Math.Min(50, CurrentThickness + delta));
            e.Handled = true;
        }
    }

    #endregion

    #region 预览路径

    private void UpdatePreviewPath(Stroke preview)
    {
        RemovePreviewPath();

        _previewPath = CreatePathForStroke(preview);
        _previewPath.Opacity = 0.7; // 预览半透明
        Children.Add(_previewPath);
    }

    private void RemovePreviewPath()
    {
        if (_previewPath != null)
        {
            Children.Remove(_previewPath);
            _previewPath = null;
        }
    }

    #endregion

    #region 橡皮擦可视化圆圈

    private void UpdateEraserCircle(Point pt)
    {
        if (_eraserCircle == null)
        {
            _eraserCircle = new Ellipse
            {
                Width = EraserRadius * 2,
                Height = EraserRadius * 2,
                Stroke = new SolidColorBrush(Color.FromArgb(180, 255, 80, 80)),
                StrokeThickness = 2,
                Fill = new SolidColorBrush(Color.FromArgb(30, 255, 80, 80)),
                IsHitTestVisible = false
            };
            Children.Add(_eraserCircle);
        }

        _eraserCircle.Width = EraserRadius * 2;
        _eraserCircle.Height = EraserRadius * 2;
        SetLeft(_eraserCircle, pt.X - EraserRadius);
        SetTop(_eraserCircle, pt.Y - EraserRadius);
        _eraserCircle.Visibility = Visibility.Visible;
    }

    private void HideEraserCircle()
    {
        if (_eraserCircle != null)
            _eraserCircle.Visibility = Visibility.Collapsed;
    }

    #endregion

    #region Path 创建

    private static Path CreatePathForStroke(Stroke stroke)
    {
        if (stroke.SmoothPoints.Count < 2)
            return new Path { Data = Geometry.Empty };

        var figure = new PathFigure { StartPoint = stroke.SmoothPoints[0] };

        if (stroke.SmoothPoints.Count == 2)
        {
            figure.Segments.Add(new LineSegment(stroke.SmoothPoints[1], true));
        }
        else
        {
            figure.Segments.Add(new PolyLineSegment(
                new PointCollection(stroke.SmoothPoints.Skip(1)), true));
        }

        var geometry = new PathGeometry(new[] { figure });
        geometry.Freeze();

        double thickness = stroke.Thickness;
        if (stroke.BrushType == BrushType.Highlighter)
            thickness *= 3;

        var path = new Path
        {
            Data = geometry,
            Stroke = new SolidColorBrush(stroke.Color),
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            IsHitTestVisible = false  // 笔划不拦截鼠标
        };

        // 荧光笔额外加一层底色
        if (stroke.BrushType == BrushType.Highlighter)
        {
            path.Stroke = new SolidColorBrush(
                Color.FromArgb(60, stroke.Color.R, stroke.Color.G, stroke.Color.B));
        }

        return path;
    }

    #endregion

    #region 笔划平滑

    private static void SmoothStroke(Stroke stroke, List<Point> rawPoints)
    {
        if (rawPoints.Count < 2)
        {
            stroke.SmoothPoints = new List<Point>(rawPoints);
            return;
        }

        var simplified = SimplifyPoints(rawPoints, 3.0);
        List<Point> smooth;

        if (simplified.Count <= 2)
            smooth = new List<Point>(simplified);
        else
            smooth = ChaikinSmooth(simplified, 3);

        stroke.SmoothPoints = smooth;
    }

    private static List<Point> SimplifyPoints(List<Point> points, double minDistance)
    {
        if (points.Count <= 2) return new List<Point>(points);

        var result = new List<Point> { points[0] };
        foreach (var pt in points.Skip(1))
        {
            var last = result[^1];
            double dx = pt.X - last.X;
            double dy = pt.Y - last.Y;
            if (dx * dx + dy * dy >= minDistance * minDistance)
                result.Add(pt);
        }

        if (result[^1] != points[^1])
            result.Add(points[^1]);

        return result;
    }

    private static List<Point> ChaikinSmooth(List<Point> points, int iterations)
    {
        var current = new List<Point>(points);

        for (int iter = 0; iter < iterations; iter++)
        {
            if (current.Count < 3) break;
            var next = new List<Point> { current[0] };

            for (int i = 0; i < current.Count - 1; i++)
            {
                var p0 = current[i];
                var p1 = current[i + 1];
                next.Add(new Point(0.75 * p0.X + 0.25 * p1.X, 0.75 * p0.Y + 0.25 * p1.Y));
                next.Add(new Point(0.25 * p0.X + 0.75 * p1.X, 0.25 * p0.Y + 0.75 * p1.Y));
            }

            next.Add(current[^1]);
            current = next;
        }

        return current;
    }

    #endregion

    #region 橡皮擦

    private void EraseAtPoint(Point pt)
    {
        var toRemove = new List<Stroke>();
        foreach (var stroke in _currentPage.Strokes)
        {
            if (stroke.IsErasable && stroke.IntersectsWith(pt, EraserRadius))
                toRemove.Add(stroke);
        }

        foreach (var stroke in toRemove)
        {
            _currentPage.Strokes.Remove(stroke);
            if (_strokeToPath.TryGetValue(stroke, out var path))
            {
                Children.Remove(path);
                _strokeToPath.Remove(stroke);
            }
            PushUndo(new UndoAction { Type = UndoActionType.RemoveStroke, Stroke = stroke });
        }

        if (toRemove.Count > 0)
            _redoStack.Clear();
    }

    #endregion

    #region 撤销/重做

    public void Undo()
    {
        if (_undoStack.Count == 0) return;

        var action = _undoStack.Pop();
        _redoStack.Push(action);

        switch (action.Type)
        {
            case UndoActionType.AddStroke:
                if (action.Stroke != null)
                {
                    _currentPage.Strokes.Remove(action.Stroke);
                    if (_strokeToPath.TryGetValue(action.Stroke, out var path))
                    {
                        Children.Remove(path);
                        _strokeToPath.Remove(action.Stroke);
                    }
                }
                break;
            case UndoActionType.RemoveStroke:
                if (action.Stroke != null)
                {
                    _currentPage.Strokes.Add(action.Stroke);
                    var path = CreatePathForStroke(action.Stroke);
                    Children.Add(path);
                    _strokeToPath[action.Stroke] = path;
                }
                break;
            case UndoActionType.ClearPage:
                if (action.Strokes != null)
                    foreach (var s in action.Strokes)
                    {
                        _currentPage.Strokes.Add(s);
                        var p = CreatePathForStroke(s);
                        Children.Add(p);
                        _strokeToPath[s] = p;
                    }
                break;
        }
    }

    public void Redo()
    {
        if (_redoStack.Count == 0) return;

        var action = _redoStack.Pop();
        _undoStack.Push(action);

        switch (action.Type)
        {
            case UndoActionType.AddStroke:
                if (action.Stroke != null)
                {
                    _currentPage.Strokes.Add(action.Stroke);
                    var path = CreatePathForStroke(action.Stroke);
                    Children.Add(path);
                    _strokeToPath[action.Stroke] = path;
                }
                break;
            case UndoActionType.RemoveStroke:
                if (action.Stroke != null)
                {
                    _currentPage.Strokes.Remove(action.Stroke);
                    if (_strokeToPath.TryGetValue(action.Stroke, out var p))
                    {
                        Children.Remove(p);
                        _strokeToPath.Remove(action.Stroke);
                    }
                }
                break;
            case UndoActionType.ClearPage:
                _currentPage.Strokes.Clear();
                Children.Clear();
                _strokeToPath.Clear();
                break;
        }
    }

    public void ClearCurrentPageStrokes()
    {
        var strokes = _currentPage.Strokes.ToList();
        if (strokes.Count == 0) return;

        _currentPage.Strokes.Clear();
        Children.Clear();
        _strokeToPath.Clear();

        PushUndo(new UndoAction { Type = UndoActionType.ClearPage, Strokes = strokes });
        _redoStack.Clear();
    }

    private void PushUndo(UndoAction action)
    {
        _undoStack.Push(action);
        while (_undoStack.Count > _maxUndoDepth)
        {
            var arr = _undoStack.ToArray();
            _undoStack.Clear();
            foreach (var a in arr.Take(_maxUndoDepth).Reverse())
                _undoStack.Push(a);
        }
    }

    #endregion
}

#region 撤销支持类型

public enum UndoActionType
{
    AddStroke,
    RemoveStroke,
    ClearPage
}

public class UndoAction
{
    public UndoActionType Type { get; set; }
    public Stroke? Stroke { get; set; }
    public List<Stroke>? Strokes { get; set; }
}

#endregion
