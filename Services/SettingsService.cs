using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Input;
using ScreenPen.Models;

namespace ScreenPen.Services;

/// <summary>
/// 设置数据模型
/// </summary>
public class AppSettings
{
    // 快捷键
    public Dictionary<string, string> Hotkeys { get; set; } = new()
    {
        ["ToggleWindow"] = "Ctrl+Shift+D",
        ["NewPage"] = "Ctrl+Shift+N",
        ["Undo"] = "Ctrl+Z",
        ["Redo"] = "Ctrl+Y",
        ["EraserMode"] = "Ctrl+Shift+E",
        ["CopyToClipboard"] = "Ctrl+Shift+C",
        ["ExportPdf"] = "Ctrl+Shift+S",
        ["Quit"] = "Ctrl+Shift+Q"
    };

    public string DefaultBrushType { get; set; } = "Ballpoint";
    public double DefaultBrushSize { get; set; } = 1.5;
    public string DefaultColor { get; set; } = "#FF0000";
    public int UndoDepth { get; set; } = 50;
    public string PdfQuality { get; set; } = "Original";
    public bool StartMinimized { get; set; } = false;
    public bool AutoStart { get; set; } = false;

    // 自定义颜色列表 (hex) — 笔记工具精简为 5 色
    public List<string> CustomColors { get; set; } = new()
    {
        "#FF0000",  // 红
        "#FFD700",  // 黄
        "#0080FF",  // 蓝
        "#8000FF",  // 紫
        "#000000"   // 黑
    };
}

/// <summary>
/// 设置服务：读写 JSON 配置文件
/// </summary>
public static class SettingsService
{
    private static readonly string SettingsDir = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenPen");
    private static readonly string SettingsPath = System.IO.Path.Combine(SettingsDir, "settings.json");
    private static readonly object _lock = new();

    public static AppSettings Current { get; private set; } = new();

    public static void Load()
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(SettingsDir);
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null) Current = loaded;
                }
            }
            catch { /* 使用默认设置 */ }
        }
    }

    public static void Save()
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(SettingsDir);
                var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch { /* 静默失败 */ }
        }
    }
}
