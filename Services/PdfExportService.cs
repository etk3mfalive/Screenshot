using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using ScreenPen.Models;

namespace ScreenPen.Services;

/// <summary>
/// PDF 导出服务 - 使用基础 PDF 格式生成
/// </summary>
public static class PdfExportService
{
    public static void ExportCurrentPage(PageModel page, string filePath)
    {
        ExportPages(new[] { page }, filePath);
    }

    public static void ExportAllPages(IList<PageModel> pages, string filePath)
    {
        ExportPages(pages, filePath);
    }

    private static void ExportPages(IList<PageModel> pages, string filePath)
    {
        var imageStreams = new List<byte[]>();

        try
        {
            foreach (var page in pages)
            {
                using var bmp = RenderPageToBitmap(page);
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Jpeg);
                imageStreams.Add(ms.ToArray());
            }

            WritePdf(imageStreams, filePath);
        }
        finally
        {
            // 清理临时流
            foreach (var _ in imageStreams) { }
        }
    }

    private static Bitmap RenderPageToBitmap(PageModel page)
    {
        var bounds = ScreenCaptureService.VirtualScreenBounds;
        var bmp = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);

        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        // 白色背景（白板）——不截屏
        g.Clear(System.Drawing.Color.White);

        // 绘制所有笔划
        foreach (var stroke in page.Strokes)
        {
            DrawStroke(g, stroke);
        }

        return bmp;
    }

    private static void DrawStroke(Graphics g, Stroke stroke)
    {
        if (stroke.SmoothPoints.Count < 2) return;

        using var pen = CreatePen(stroke);
        var points = stroke.SmoothPoints.Select(p => new PointF((float)p.X, (float)p.Y)).ToArray();

        if (points.Length == 2)
        {
            g.DrawLine(pen, points[0], points[1]);
        }
        else
        {
            // 使用贝塞尔曲线绘制
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddCurve(points, 0.5f);  // tension 0.5 产生平滑曲线
            g.DrawPath(pen, path);
        }
    }

    private static System.Drawing.Pen CreatePen(Stroke stroke)
    {
        var color = System.Drawing.Color.FromArgb(
            stroke.Color.A, stroke.Color.R, stroke.Color.G, stroke.Color.B);

        var pen = new System.Drawing.Pen(color, (float)stroke.Thickness);

        pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
        pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
        pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;

        // 荧光笔：半透明、更宽
        if (stroke.BrushType == BrushType.Highlighter)
        {
            pen.Color = System.Drawing.Color.FromArgb(100, color.R, color.G, color.B);
            pen.Width = (float)(stroke.Thickness * 2.5);
        }

        return pen;
    }

    /// <summary>
    /// 将页面渲染为 Bitmap 并复制到剪贴板
    /// </summary>
    public static void CopyToClipboard(PageModel page)
    {
        using var bmp = RenderPageToBitmap(page);
        // 使用 System.Drawing 的剪贴板操作需要特殊处理
        // 保存为临时文件再用 WPF Clipboard
        var tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenPen_clipboard.png");
        bmp.Save(tempPath, ImageFormat.Png);

        // 通过 WPF 的 Clipboard 来设置（在 UI 线程调用）
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            try
            {
                var wpfBmp = System.Windows.Media.Imaging.BitmapFrame.Create(
                    new Uri(tempPath), System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                System.Windows.Clipboard.SetImage(wpfBmp);
            }
            catch { }
        });

        try { File.Delete(tempPath); } catch { }
    }

    #region Minimal PDF Writer

    private static void WritePdf(List<byte[]> jpegImages, string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Create);
        using var writer = new StreamWriter(fs, System.Text.Encoding.ASCII);

        var offsets = new List<long>();
        var pageWidth = ScreenCaptureService.VirtualScreenBounds.Width;
        var pageHeight = ScreenCaptureService.VirtualScreenBounds.Height;

        writer.Write("%PDF-1.4\r\n");

        // 为每个图片创建页面和 XObject
        var xObjects = new List<string>();
        for (int i = 0; i < jpegImages.Count; i++)
        {
            xObjects.Add($"/Im{i}");
        }

        for (int i = 0; i < jpegImages.Count; i++)
        {
            var img = jpegImages[i];

            // Catalog / Pages
            // 1: catalog, 2: pages, 3+i*3: page, 4+i*3: content, 5+i*3: image

            // 我们将使用简化的对象编号
        }

        // 简化：使用单个页面包含所有图片（垂直排列）
        // 为简单起见，每个页面一个 PDF 页面

        var objNum = 1;
        var catalogObj = objNum++;
        var pagesObj = objNum++;
        var pageObjs = new List<int>();
        var contentObjs = new List<int>();
        var imageObjs = new List<int>();

        for (int i = 0; i < jpegImages.Count; i++)
        {
            pageObjs.Add(objNum++);
            contentObjs.Add(objNum++);
            imageObjs.Add(objNum++);
        }

        // 写入图片对象
        for (int i = 0; i < jpegImages.Count; i++)
        {
            offsets.Add(fs.Position);
            writer.Write($"{imageObjs[i]} 0 obj\r\n");
            writer.Write("<<\r\n");
            writer.Write("  /Type /XObject\r\n");
            writer.Write("  /Subtype /Image\r\n");
            writer.Write($"  /Width {pageWidth}\r\n");
            writer.Write($"  /Height {pageHeight}\r\n");
            writer.Write("  /ColorSpace /DeviceRGB\r\n");
            writer.Write("  /BitsPerComponent 8\r\n");
            writer.Write($"  /Length {jpegImages[i].Length}\r\n");
            writer.Write("  /Filter /DCTDecode\r\n");
            writer.Write(">>\r\n");
            writer.Write("stream\r\n");
            writer.Flush();
            fs.Write(jpegImages[i], 0, jpegImages[i].Length);
            writer.Write("\r\nendstream\r\n");
            writer.Write("endobj\r\n");
        }

        // 写入内容流
        for (int i = 0; i < jpegImages.Count; i++)
        {
            offsets.Add(fs.Position);
            var content = $"q {pageWidth} 0 0 {pageHeight} 0 0 cm /Im{i} Do Q";
            var contentBytes = System.Text.Encoding.ASCII.GetBytes(content);

            writer.Write($"{contentObjs[i]} 0 obj\r\n");
            writer.Write($"<< /Length {contentBytes.Length} >>\r\n");
            writer.Write("stream\r\n");
            writer.Flush();
            fs.Write(contentBytes, 0, contentBytes.Length);
            writer.Write("\r\nendstream\r\n");
            writer.Write("endobj\r\n");
        }

        // 写入页面对象
        for (int i = 0; i < jpegImages.Count; i++)
        {
            offsets.Add(fs.Position);
            writer.Write($"{pageObjs[i]} 0 obj\r\n");
            writer.Write("<<\r\n");
            writer.Write("  /Type /Page\r\n");
            writer.Write($"  /Parent {pagesObj} 0 R\r\n");
            writer.Write($"  /MediaBox [0 0 {pageWidth} {pageHeight}]\r\n");
            writer.Write($"  /Contents {contentObjs[i]} 0 R\r\n");
            writer.Write("  /Resources <<\r\n");
            writer.Write("    /XObject <<\r\n");
            writer.Write($"      /Im{i} {imageObjs[i]} 0 R\r\n");
            writer.Write("    >>\r\n");
            writer.Write("  >>\r\n");
            writer.Write(">>\r\n");
            writer.Write("endobj\r\n");
        }

        // 写入 Pages 对象
        offsets.Add(fs.Position);
        writer.Write($"{pagesObj} 0 obj\r\n");
        writer.Write("<<\r\n");
        writer.Write("  /Type /Pages\r\n");
        writer.Write($"  /Count {jpegImages.Count}\r\n");
        writer.Write("  /Kids [");
        foreach (var p in pageObjs) writer.Write($" {p} 0 R");
        writer.Write(" ]\r\n");
        writer.Write(">>\r\n");
        writer.Write("endobj\r\n");

        // 写入 Catalog
        offsets.Add(fs.Position);
        writer.Write($"{catalogObj} 0 obj\r\n");
        writer.Write("<<\r\n");
        writer.Write("  /Type /Catalog\r\n");
        writer.Write($"  /Pages {pagesObj} 0 R\r\n");
        writer.Write(">>\r\n");
        writer.Write("endobj\r\n");

        // 写入交叉引用表和尾部
        var xrefOffset = fs.Position;
        writer.Write("xref\r\n");
        writer.Write($"0 {objNum}\r\n");
        writer.Write("0000000000 65535 f \r\n");
        for (int i = 1; i < objNum; i++)
        {
            writer.Write($"{offsets[i - 1]:D10} 00000 n \r\n");
        }

        writer.Write("trailer\r\n");
        writer.Write("<<\r\n");
        writer.Write($"  /Size {objNum}\r\n");
        writer.Write($"  /Root {catalogObj} 0 R\r\n");
        writer.Write(">>\r\n");
        writer.Write("startxref\r\n");
        writer.Write($"{xrefOffset}\r\n");
        writer.Write("%%EOF\r\n");
        writer.Flush();
    }

    #endregion
}
