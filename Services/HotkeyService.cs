using System.Runtime.InteropServices;
using System.Windows.Input;

namespace ScreenPen.Services;

/// <summary>
/// 全局热键服务 (P/Invoke RegisterHotKey)
/// </summary>
public sealed class HotkeyService : IDisposable
{
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private IntPtr _hwnd;
    private int _nextId = 1;
    private readonly Dictionary<int, (string Name, Action Callback)> _hotkeys = new();
    private bool _disposed;

    public event Action<string>? HotkeyPressed;

    public HotkeyService(IntPtr hwnd)
    {
        _hwnd = hwnd;
    }

    public void RegisterAll(Dictionary<string, string> bindings, Action<string> callback)
    {
        UnregisterAll();

        foreach (var kvp in bindings)
        {
            if (TryParseBinding(kvp.Value, out uint mods, out uint vk))
            {
                int id = _nextId++;
                if (RegisterHotKey(_hwnd, id, mods, vk))
                {
                    _hotkeys[id] = (kvp.Key, () => callback(kvp.Key));
                }
            }
        }
    }

    public void Trigger(int id)
    {
        if (_hotkeys.TryGetValue(id, out var entry))
        {
            entry.Callback?.Invoke();
            HotkeyPressed?.Invoke(entry.Name);
        }
    }

    public void UnregisterAll()
    {
        foreach (var id in _hotkeys.Keys.ToList())
        {
            UnregisterHotKey(_hwnd, id);
        }
        _hotkeys.Clear();
        _nextId = 1;
    }

    public static bool TryParseBinding(string binding, out uint modifiers, out uint vk)
    {
        modifiers = 0;
        vk = 0;

        var parts = binding.Split('+', StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            switch (part.ToLower())
            {
                case "ctrl": modifiers |= 0x0002; break;
                case "alt": modifiers |= 0x0001; break;
                case "shift": modifiers |= 0x0004; break;
                case "win": modifiers |= 0x0008; break;
                default:
                    // 尝试解析为 Key
                    if (Enum.TryParse<Key>(part, true, out var key))
                    {
                        vk = (uint)KeyInterop.VirtualKeyFromKey(key);
                    }
                    else
                    {
                        return false;
                    }
                    break;
            }
        }
        return vk != 0;
    }

    public static string BindingToString(uint modifiers, uint vk)
    {
        var parts = new List<string>();
        if ((modifiers & 0x0002) != 0) parts.Add("Ctrl");
        if ((modifiers & 0x0001) != 0) parts.Add("Alt");
        if ((modifiers & 0x0004) != 0) parts.Add("Shift");
        if ((modifiers & 0x0008) != 0) parts.Add("Win");
        parts.Add(KeyInterop.KeyFromVirtualKey((int)vk).ToString());
        return string.Join("+", parts);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            UnregisterAll();
            _disposed = true;
        }
    }
}
