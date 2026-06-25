using System.IO;
using System.Windows;
using System.Windows.Input;
using ScreenPen.Services;

namespace ScreenPen;

public partial class SettingsWindow : Window
{
    private Dictionary<string, string> _editedHotkeys;

    public SettingsWindow()
    {
        InitializeComponent();
        _editedHotkeys = new Dictionary<string, string>(SettingsService.Current.Hotkeys);
        LoadSettings();
    }

    private void LoadSettings()
    {
        TxtToggleWindow.Text = _editedHotkeys.GetValueOrDefault("ToggleWindow", "");
        TxtNewPage.Text = _editedHotkeys.GetValueOrDefault("NewPage", "");
        TxtUndo.Text = _editedHotkeys.GetValueOrDefault("Undo", "");
        TxtRedo.Text = _editedHotkeys.GetValueOrDefault("Redo", "");
        TxtEraser.Text = _editedHotkeys.GetValueOrDefault("EraserMode", "");
        TxtClipboard.Text = _editedHotkeys.GetValueOrDefault("CopyToClipboard", "");
        TxtExportPdf.Text = _editedHotkeys.GetValueOrDefault("ExportPdf", "");
        TxtQuit.Text = _editedHotkeys.GetValueOrDefault("Quit", "");

        TxtUndoDepth.Text = SettingsService.Current.UndoDepth.ToString();
        CmbPdfQuality.Text = SettingsService.Current.PdfQuality;
        ChkStartMinimized.IsChecked = SettingsService.Current.StartMinimized;
        ChkAutoStart.IsChecked = SettingsService.Current.AutoStart;
    }

    #region 快捷键修改

    private async void StartHotkeyCapture(string key, TextBox target)
    {
        target.Text = "按下快捷键...";
        target.Focus();

        // 等待按键
        var tcs = new TaskCompletionSource<(ModifierKeys mods, Key k)>();
        KeyEventHandler? handler = null;
        handler = (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                target.Text = _editedHotkeys.GetValueOrDefault(key, "");
                KeyDown -= handler;
                tcs.TrySetResult((ModifierKeys.None, Key.None));
                return;
            }

            if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl ||
                e.Key == Key.LeftAlt || e.Key == Key.RightAlt ||
                e.Key == Key.LeftShift || e.Key == Key.RightShift ||
                e.Key == Key.LWin || e.Key == Key.RWin)
                return;

            var mods = Keyboard.Modifiers;
            KeyDown -= handler;
            tcs.TrySetResult((mods, e.Key));
        };

        KeyDown += handler;
        var result = await tcs.Task;

        if (result.k != Key.None)
        {
            var binding = BuildBindingString(result.mods, result.k);
            target.Text = binding;
            _editedHotkeys[key] = binding;
        }
    }

    private static string BuildBindingString(ModifierKeys mods, Key key)
    {
        var parts = new List<string>();
        if ((mods & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((mods & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((mods & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((mods & ModifierKeys.Windows) != 0) parts.Add("Win");
        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    private void BtnChange_ToggleWindow_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("ToggleWindow", TxtToggleWindow);
    private void BtnChange_NewPage_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("NewPage", TxtNewPage);
    private void BtnChange_Undo_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("Undo", TxtUndo);
    private void BtnChange_Redo_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("Redo", TxtRedo);
    private void BtnChange_Eraser_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("EraserMode", TxtEraser);
    private void BtnChange_Clipboard_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("CopyToClipboard", TxtClipboard);
    private void BtnChange_ExportPdf_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("ExportPdf", TxtExportPdf);
    private void BtnChange_Quit_Click(object sender, RoutedEventArgs e)
        => StartHotkeyCapture("Quit", TxtQuit);

    #endregion

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        SettingsService.Current.Hotkeys = new Dictionary<string, string>(_editedHotkeys);

        if (int.TryParse(TxtUndoDepth.Text, out int depth) && depth > 0)
            SettingsService.Current.UndoDepth = depth;

        SettingsService.Current.PdfQuality = (CmbPdfQuality.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "原画";
        SettingsService.Current.StartMinimized = ChkStartMinimized.IsChecked == true;
        SettingsService.Current.AutoStart = ChkAutoStart.IsChecked == true;

        SettingsService.Save();

        // 自启动处理
        SetAutoStart(SettingsService.Current.AutoStart);

        DialogResult = true;
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static void SetAutoStart(bool enable)
    {
        var startupPath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            "ScreenPen.lnk");

        try
        {
            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (exePath != null && !File.Exists(startupPath))
                {
                    // 使用 WScript.Shell 创建快捷方式
                    Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
                    if (shellType != null)
                    {
                        dynamic shell = Activator.CreateInstance(shellType)!;
                        dynamic shortcut = shell.CreateShortcut(startupPath);
                        shortcut.TargetPath = exePath;
                        shortcut.WorkingDirectory = System.IO.Path.GetDirectoryName(exePath);
                        shortcut.Save();
                    }
                }
            }
            else
            {
                if (File.Exists(startupPath))
                    File.Delete(startupPath);
            }
        }
        catch { /* 静默处理 */ }
    }
}
