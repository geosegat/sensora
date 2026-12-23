using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace MonitorSensores;

/// <summary>
/// One keyboard shortcut that works everywhere in Windows, also with a game in front. Windows itself watches for
/// it (RegisterHotKey), so nothing reads what is typed. Written as "Ctrl+Shift+F10"; "" means none.
/// </summary>
public sealed class Hotkey : IDisposable
{
    public const string Default = "Ctrl+Shift+F10";
    private const int Id = 1, WM_HOTKEY = 0x0312;
    private const uint Alt = 1, Control = 2, Shift = 4, NoRepeat = 0x4000;

    // A window that is never seen, only to receive the shortcut: the main one may not exist yet (start in the tray).
    private readonly HwndSource _window = new(new HwndSourceParameters("Sensora hotkey") { ParentWindow = new IntPtr(-3) });
    private bool _on;

    /// <summary>False when there is no shortcut or another program took it first.</summary>
    public bool IsOn => _on;

    public event Action? Pressed;

    public Hotkey() => _window.AddHook((IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled) =>
    {
        if (msg == WM_HOTKEY && w == Id) { handled = true; Pressed?.Invoke(); }
        return IntPtr.Zero;
    });

    /// <summary>Changes the shortcut. False when it isn't valid or another program already uses it.</summary>
    public bool Set(string shortcut)
    {
        if (_on) UnregisterHotKey(_window.Handle, Id);
        _on = false;
        if (shortcut.Length == 0) return true;
        if (!TryParse(shortcut, out ModifierKeys mods, out Key key)) return false;
        uint native = NoRepeat | (mods.HasFlag(ModifierKeys.Control) ? Control : 0)
                               | (mods.HasFlag(ModifierKeys.Alt) ? Alt : 0) | (mods.HasFlag(ModifierKeys.Shift) ? Shift : 0);
        return _on = RegisterHotKey(_window.Handle, Id, native, (uint)KeyInterop.VirtualKeyFromKey(key));
    }

    /// <summary>
    /// The keys being held, as a shortcut, or null when they can't be one. F1 to F12 need one of Ctrl, Alt or Shift;
    /// any other key needs two, so copying (Ctrl+C) or typing a capital letter never turns into the shortcut.
    /// </summary>
    public static string? From(ModifierKeys mods, Key key)
    {
        mods &= ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift;
        bool function = key is >= Key.F1 and <= Key.F12;
        bool other = key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or >= Key.NumPad0 and <= Key.NumPad9
            or Key.Insert or Key.Home or Key.End or Key.PageUp or Key.PageDown or Key.Pause;
        int held = System.Numerics.BitOperations.PopCount((uint)mods);
        if (!(function && held >= 1 || other && held >= 2)) return null;
        if (key == Key.F4 && mods == ModifierKeys.Alt) return null;   // closes windows

        var parts = new List<string>();
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(key is >= Key.D0 and <= Key.D9 ? key.ToString()[1..] : key.ToString());
        return string.Join("+", parts);
    }

    /// <summary>"Ctrl + Shift + F10", to show.</summary>
    public static string Show(string shortcut) => shortcut.Replace("+", " + ");

    public static bool IsValid(string shortcut) => shortcut.Length == 0 || TryParse(shortcut, out _, out _);

    private static bool TryParse(string shortcut, out ModifierKeys mods, out Key key)
    {
        mods = ModifierKeys.None;
        key = Key.None;
        string[] parts = shortcut.Split('+');
        foreach (string part in parts[..^1])
        {
            if (part == "Ctrl") mods |= ModifierKeys.Control;
            else if (part == "Alt") mods |= ModifierKeys.Alt;
            else if (part == "Shift") mods |= ModifierKeys.Shift;
            else return false;
        }
        string name = parts[^1].Length == 1 && char.IsAsciiDigit(parts[^1][0]) ? "D" + parts[^1] : parts[^1];
        // Reading it back must give the same text, so a hand-edited settings file can't sneak in a plain letter.
        return Enum.TryParse(name, out key) && From(mods, key) == shortcut;
    }

    public void Dispose()
    {
        Set("");
        _window.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
