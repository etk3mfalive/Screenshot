using System.Windows.Media;

namespace ScreenPen.Models;

/// <summary>
/// 单条笔划数据
/// </summary>
public class Stroke
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public List<Point> RawPoints { get; set; } = new();
    public List<Point> SmoothPoints { get; set; } = new();  // 贝塞尔平滑后的点
    public Color Color { get; set; } = Colors.Red;
    public BrushType BrushType { get; set; } = BrushType.Ballpoint;
    public double Thickness { get; set; } = 3.0;
    public bool IsErasable { get; set; } = true;

    /// <summary>
    /// 创建此笔划的几何图形用于渲染
    /// </summary>
    public Geometry CreateGeometry()
    {
        if (SmoothPoints.Count < 2) return Geometry.Empty;

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(SmoothPoints[0], false, false);

            if (SmoothPoints.Count == 2)
            {
                ctx.LineTo(SmoothPoints[1], true, false);
            }
            else
            {
                // 使用 PolyBezier 进行平滑渲染
                var bezierPoints = ToBezierPoints(SmoothPoints);
                ctx.PolyBezierTo(bezierPoints, true, false);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>
    /// 将平滑点列表转换为贝塞尔控制点列表
    /// </summary>
    private static List<Point> ToBezierPoints(List<Point> points)
    {
        var result = new List<Point>();
        if (points.Count <= 2) return result;

        for (int i = 1; i < points.Count; i++)
        {
            var p0 = points[i - 1];
            var p1 = points[i];
            var cp = new Point((p0.X + p1.X) / 2, (p0.Y + p1.Y) / 2);
            result.Add(cp);
            result.Add(p1);
        }

        return result;
    }

    /// <summary>
    /// 判断橡皮擦圆形是否与此笔划相交
    /// </summary>
    public bool IntersectsWith(Point eraserCenter, double eraserRadius)
    {
        foreach (var pt in SmoothPoints)
        {
            double dx = pt.X - eraserCenter.X;
            double dy = pt.Y - eraserCenter.Y;
            if (dx * dx + dy * dy <= eraserRadius * eraserRadius)
                return true;
        }
        return false;
    }
}
