using System.IO;
using System.Runtime.InteropServices;

namespace ScreenPen.Services;

/// <summary>
/// 屏幕截图服务
/// </summary>
public static class ScreenCaptureService
{
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;

    public static SD.Rectangle VirtualScreenBounds
    {
        get
        {
            int x = GetSystemMetrics(SM_XVIRTUALSCREEN);
            int y = GetSystemMetrics(SM_YVIRTUALSCREEN);
            int w = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            int h = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            return new SD.Rectangle(x, y, w, h);
        }
    }

    /// <summary>
    /// 截取全屏（所有显示器）为 PNG 字节数组
    /// </summary>
    public static byte[] CaptureFullScreen()
    {
        var bounds = VirtualScreenBounds;
        using var bitmap = new SD.Bitmap(bounds.Width, bounds.Height, SDI.PixelFormat.Format32bppArgb);
        using var g = SD.Graphics.FromImage(bitmap);
        g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size);

        using var ms = new MemoryStream();
        bitmap.Save(ms, SDI.ImageFormat.Png);
        return ms.ToArray();
    }

    /// <summary>
    /// 截取全屏为 Bitmap
    /// </summary>
    public static SD.Bitmap CaptureFullScreenBitmap()
    {
        var bounds = VirtualScreenBounds;
        var bitmap = new SD.Bitmap(bounds.Width, bounds.Height, SDI.PixelFormat.Format32bppArgb);
        using var g = SD.Graphics.FromImage(bitmap);
        g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size);
        return bitmap;
    }
}
