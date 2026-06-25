using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;

namespace ScreenPen.Models;

/// <summary>
/// 页面模型：一张全屏截图 + 其上的标注
/// </summary>
public class PageModel
{
    public int Index { get; set; }
    public byte[]? BackgroundImageBytes { get; set; }  // PNG 格式的截图
    public ObservableCollection<Stroke> Strokes { get; set; } = new();

    /// <summary>
    /// 创建背景图片的 BitmapImage
    /// </summary>
    public BitmapImage? CreateBackgroundImage()
    {
        if (BackgroundImageBytes == null || BackgroundImageBytes.Length == 0) return null;

        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.StreamSource = new MemoryStream(BackgroundImageBytes);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
