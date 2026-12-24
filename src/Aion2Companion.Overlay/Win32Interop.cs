using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Aion2Companion.Overlay;

public readonly record struct HotkeyChord(uint Modifiers, uint VirtualKey, string DisplayLabel);

public readonly record struct PhysicalRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);
    public int Height => Math.Max(0, Bottom - Top);
    public bool IsValid => Width >= 320 && Height >= 240;
}

public static class Win32Interop
{
    private const int GWL_EXSTYLE = -20;

    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;

    private const int WM_HOTKEY = 0x0312;
    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int MA_NOACTIVATE = 3;
    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int MDT_EFFECTIVE_DPI = 0;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;

    public const uint VK_E = 0x45;
    public const uint VK_L = 0x4C;
    public const uint VK_O = 0x4F;
    public const uint VK_F9 = 0x78;
    public const uint VK_F10 = 0x79;

    public const int HOTKEY_ID_BASE = 0xA100;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref RECT lprc, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
    {
        return IntPtr.Size == 8
            ? GetWindowLongPtr64(hWnd, nIndex)
            : new IntPtr(GetWindowLong32(hWnd, nIndex));
    }

    private static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
    {
        return IntPtr.Size == 8
            ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong)
            : new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));
    }

    /// <summary>
    /// Applies true QuestLog-style transparent HUD extended styles:
    /// Always keeps WS_EX_LAYERED | WS_EX_TOOLWINDOW (never appears in taskbar or Alt+Tab).
    /// Play Mode (clickThrough=true): adds WS_EX_TRANSPARENT | WS_EX_NOACTIVATE so 100% of clicks go to Aion 2.
    /// Edit Mode (clickThrough=false): removes WS_EX_TRANSPARENT | WS_EX_NOACTIVATE for crisp dragging & controls.
    /// </summary>
    public static void SetClickThrough(IntPtr hwnd, bool enabled, bool force = false)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        long currentExStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        long targetExStyle = currentExStyle | WS_EX_LAYERED | WS_EX_TOOLWINDOW;

        if (enabled)
        {
            targetExStyle |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
        }
        else
        {
            targetExStyle &= ~(long)(WS_EX_TRANSPARENT | WS_EX_NOACTIVATE);
        }

        if (!force && targetExStyle == currentExStyle)
        {
            return;
        }

        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(targetExStyle));
        SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    /// <summary>
    /// Marks the floating clickable Alt+E game pill window as a non-activating tool window
    /// (zero taskbar clutter, zero Alt+Tab entry, never steals keyboard focus from Aion 2).
    /// </summary>
    public static void SetNonActivatingToolWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        long currentExStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        long targetExStyle = currentExStyle | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED;

        if (targetExStyle == currentExStyle)
        {
            return;
        }

        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(targetExStyle));
        SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    /// <summary>
    /// Positions and sizes a native HWND using exact Win32 physical pixel coordinates in the
    /// caller's DPI coordinate space — prevents mixed-DPI multi-monitor WPF DIP drift.
    /// </summary>
    public static bool SetWindowBoundsPhysical(IntPtr hwnd, PhysicalRect bounds)
    {
        if (hwnd == IntPtr.Zero || !bounds.IsValid || !IsWindow(hwnd))
        {
            return false;
        }

        if (TryGetWindowRectPhysical(hwnd, out var cur)
            && Math.Abs(cur.Left - bounds.Left) <= 2
            && Math.Abs(cur.Top - bounds.Top) <= 2
            && Math.Abs(cur.Width - bounds.Width) <= 2
            && Math.Abs(cur.Height - bounds.Height) <= 2)
        {
            return true;
        }

        return SetWindowPos(
            hwnd,
            IntPtr.Zero,
            bounds.Left,
            bounds.Top,
            bounds.Width,
            bounds.Height,
            SWP_NOZORDER | SWP_NOACTIVATE);
    }

    public static bool TryGetWindowRectPhysical(IntPtr hwnd, out PhysicalRect bounds)
    {
        bounds = default;
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || !GetWindowRect(hwnd, out var r))
        {
            return false;
        }

        bounds = new PhysicalRect(r.Left, r.Top, r.Right, r.Bottom);
        return bounds.IsValid;
    }

    public static bool TryGetMonitorDpiForRect(
        int left,
        int top,
        int right,
        int bottom,
        out double scaleX,
        out double scaleY)
    {
        scaleX = 1.0;
        scaleY = 1.0;
        var rect = new RECT { Left = left, Top = top, Right = right, Bottom = bottom };
        IntPtr hMonitor = MonitorFromRect(ref rect, MONITOR_DEFAULTTONEAREST);
        return hMonitor != IntPtr.Zero && TryGetMonitorDpiScale(hMonitor, out scaleX, out scaleY);
    }

    /// <summary>
    /// Resolves the physical pixel viewport bounds of a target game window (prefers client area when windowed,
    /// or full monitor bounds when borderless fullscreen / maximized / minimized) plus that monitor's DPI scale.
    /// </summary>
    public static bool TryGetGameViewportAndDpi(
        IntPtr gameHwnd,
        out PhysicalRect bounds,
        out double dpiScaleX,
        out double dpiScaleY)
    {
        bounds = default;
        dpiScaleX = 1.0;
        dpiScaleY = 1.0;

        if (gameHwnd == IntPtr.Zero || !IsWindow(gameHwnd))
        {
            return false;
        }

        IntPtr hMonitor = MonitorFromWindow(gameHwnd, MONITOR_DEFAULTTONEAREST);
        if (hMonitor != IntPtr.Zero)
        {
            TryGetMonitorDpiScale(hMonitor, out dpiScaleX, out dpiScaleY);
        }

        var monInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        bool hasMonitor = hMonitor != IntPtr.Zero && GetMonitorInfo(hMonitor, ref monInfo);

        // When minimized, return the monitor bounds where Aion 2 lives so overlay stays aligned on that monitor
        if (IsIconic(gameHwnd) || !IsWindowVisible(gameHwnd))
        {
            if (hasMonitor)
            {
                bounds = new PhysicalRect(
                    monInfo.rcMonitor.Left,
                    monInfo.rcMonitor.Top,
                    monInfo.rcMonitor.Right,
                    monInfo.rcMonitor.Bottom);
                return bounds.IsValid;
            }

            return false;
        }

        // Prefer client area mapped to screen coordinates (pixel-exact for both borderless and windowed Aion 2)
        if (GetClientRect(gameHwnd, out var clientRect) && clientRect.Right > 320 && clientRect.Bottom > 240)
        {
            var topLeft = new POINT { X = clientRect.Left, Y = clientRect.Top };
            var bottomRight = new POINT { X = clientRect.Right, Y = clientRect.Bottom };
            if (ClientToScreen(gameHwnd, ref topLeft) && ClientToScreen(gameHwnd, ref bottomRight))
            {
                var candidate = new PhysicalRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);
                if (candidate.IsValid)
                {
                    // If window almost fills and aligns with monitor (borderless fullscreen), snap cleanly to exact rcMonitor
                    if (hasMonitor)
                    {
                        int monW = monInfo.rcMonitor.Right - monInfo.rcMonitor.Left;
                        int monH = monInfo.rcMonitor.Bottom - monInfo.rcMonitor.Top;
                        if (Math.Abs(candidate.Width - monW) <= 16
                            && Math.Abs(candidate.Height - monH) <= 16
                            && Math.Abs(candidate.Left - monInfo.rcMonitor.Left) <= 24
                            && Math.Abs(candidate.Top - monInfo.rcMonitor.Top) <= 24)
                        {
                            bounds = new PhysicalRect(
                                monInfo.rcMonitor.Left,
                                monInfo.rcMonitor.Top,
                                monInfo.rcMonitor.Right,
                                monInfo.rcMonitor.Bottom);
                            return true;
                        }
                    }

                    bounds = candidate;
                    return true;
                }
            }
        }

        // Fallback: DWM extended frame bounds or GetWindowRect
        if (DwmGetWindowAttribute(gameHwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out var dwmRect, Marshal.SizeOf<RECT>()) == 0)
        {
            var candidate = new PhysicalRect(dwmRect.Left, dwmRect.Top, dwmRect.Right, dwmRect.Bottom);
            if (candidate.IsValid)
            {
                bounds = candidate;
                return true;
            }
        }

        if (GetWindowRect(gameHwnd, out var winRect))
        {
            var candidate = new PhysicalRect(winRect.Left, winRect.Top, winRect.Right, winRect.Bottom);
            if (candidate.IsValid)
            {
                bounds = candidate;
                return true;
            }
        }

        if (hasMonitor)
        {
            bounds = new PhysicalRect(
                monInfo.rcMonitor.Left,
                monInfo.rcMonitor.Top,
                monInfo.rcMonitor.Right,
                monInfo.rcMonitor.Bottom);
            return bounds.IsValid;
        }

        return false;
    }

    public static bool TryGetMonitorDpiScale(IntPtr hMonitor, out double scaleX, out double scaleY)
    {
        scaleX = 1.0;
        scaleY = 1.0;
        if (hMonitor == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            if (GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out uint dpiX, out uint dpiY) == 0 && dpiX > 0 && dpiY > 0)
            {
                scaleX = dpiX / 96.0;
                scaleY = dpiY / 96.0;
                return true;
            }
        }
        catch
        {
            // Fallback on systems without shcore.dll
        }

        return false;
    }

    /// <summary>
    /// Parses configurable hotkey strings such as "Alt+E", "Ctrl+Shift+L", "Alt+Shift+L",
    /// "Ctrl+Shift+F9", "F9", "Alt+O", or German "Strg+Shift+L".
    /// </summary>
    public static bool TryParseHotkey(string? hotkeyString, out HotkeyChord chord)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(hotkeyString))
        {
            return false;
        }

        var parts = hotkeyString.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        uint modifiers = 0;
        uint vk = 0;
        string? keyDisplay = null;
        bool isStandaloneAllowedKey = false;

        foreach (var rawPart in parts)
        {
            string token = rawPart.Trim();
            if (token.Length == 0)
            {
                continue;
            }

            switch (token.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                case "strg":
                    modifiers |= MOD_CONTROL;
                    continue;
                case "alt":
                case "menu":
                    modifiers |= MOD_ALT;
                    continue;
                case "shift":
                case "umschalt":
                    modifiers |= MOD_SHIFT;
                    continue;
                case "win":
                case "windows":
                case "meta":
                case "super":
                    modifiers |= MOD_WIN;
                    continue;
            }

            if (vk != 0)
            {
                return false;
            }

            if (!TryParseVirtualKey(token, out vk, out keyDisplay, out isStandaloneAllowedKey))
            {
                return false;
            }
        }

        if (vk == 0 || string.IsNullOrEmpty(keyDisplay))
        {
            return false;
        }

        if (modifiers == 0 && !isStandaloneAllowedKey)
        {
            return false;
        }

        var labelParts = new List<string>(4);
        if ((modifiers & MOD_CONTROL) != 0) labelParts.Add("Ctrl");
        if ((modifiers & MOD_ALT) != 0) labelParts.Add("Alt");
        if ((modifiers & MOD_SHIFT) != 0) labelParts.Add("Shift");
        if ((modifiers & MOD_WIN) != 0) labelParts.Add("Win");
        labelParts.Add(keyDisplay);

        chord = new HotkeyChord(modifiers, vk, string.Join("+", labelParts));
        return true;
    }

    private static bool TryParseVirtualKey(string token, out uint vk, out string display, out bool standaloneAllowed)
    {
        vk = 0;
        display = "";
        standaloneAllowed = false;

        string upper = token.ToUpperInvariant();

        if (upper.Length == 1 && upper[0] is >= 'A' and <= 'Z')
        {
            vk = upper[0];
            display = upper;
            return true;
        }

        if (upper.Length == 1 && upper[0] is >= '0' and <= '9')
        {
            vk = upper[0];
            display = upper;
            return true;
        }

        if (upper.Length is 2 or 3 && upper[0] == 'F' && int.TryParse(upper[1..], out int fNum) && fNum is >= 1 and <= 24)
        {
            vk = (uint)(0x70 + (fNum - 1));
            display = $"F{fNum}";
            standaloneAllowed = true;
            return true;
        }

        if ((upper.StartsWith("NUMPAD", StringComparison.Ordinal) || upper.StartsWith("NUM", StringComparison.Ordinal))
            && upper[^1] is >= '0' and <= '9')
        {
            int n = upper[^1] - '0';
            vk = (uint)(0x60 + n);
            display = $"Num{n}";
            standaloneAllowed = true;
            return true;
        }

        switch (upper)
        {
            case "INS":
            case "INSERT":
                vk = 0x2D; display = "Insert"; standaloneAllowed = true; return true;
            case "DEL":
            case "DELETE":
            case "ENTF":
                vk = 0x2E; display = "Delete"; standaloneAllowed = true; return true;
            case "HOME":
            case "POS1":
                vk = 0x24; display = "Home"; standaloneAllowed = true; return true;
            case "END":
            case "ENDE":
                vk = 0x23; display = "End"; standaloneAllowed = true; return true;
            case "PGUP":
            case "PAGEUP":
                vk = 0x21; display = "PageUp"; standaloneAllowed = true; return true;
            case "PGDN":
            case "PAGEDOWN":
                vk = 0x22; display = "PageDown"; standaloneAllowed = true; return true;
            case "PAUSE":
                vk = 0x13; display = "Pause"; standaloneAllowed = true; return true;
            case "SCROLL":
            case "SCROLLLOCK":
                vk = 0x91; display = "ScrollLock"; standaloneAllowed = true; return true;
            case "TAB":
                vk = 0x09; display = "Tab"; return true;
            case "SPACE":
                vk = 0x20; display = "Space"; return true;
            case "UP":
                vk = 0x26; display = "Up"; return true;
            case "DOWN":
                vk = 0x28; display = "Down"; return true;
            case "LEFT":
                vk = 0x25; display = "Left"; return true;
            case "RIGHT":
                vk = 0x27; display = "Right"; return true;
            case "OEM3":
            case "BACKQUOTE":
            case "TILDE":
            case "~":
            case "`":
                vk = 0xC0; display = "`"; return true;
            case "MINUS":
            case "-":
                vk = 0xBD; display = "-"; return true;
            case "EQUAL":
            case "EQUALS":
            case "=":
                vk = 0xBB; display = "="; return true;
            case "COMMA":
            case ",":
                vk = 0xBC; display = ","; return true;
            case "PERIOD":
            case ".":
                vk = 0xBE; display = "."; return true;
            case "SLASH":
            case "/":
                vk = 0xBF; display = "/"; return true;
            case "SEMICOLON":
            case ";":
                vk = 0xBA; display = ";"; return true;
            case "BRACKETLEFT":
            case "[":
                vk = 0xDB; display = "["; return true;
            case "BRACKETRIGHT":
            case "]":
                vk = 0xDD; display = "]"; return true;
            case "BACKSLASH":
            case "\\":
                vk = 0xDC; display = "\\"; return true;
            default:
                return false;
        }
    }

    public static HotkeyRegistration RegisterGlobalHotkeys(
        Window window,
        Action onToggleLock,
        Action onToggleVisibility,
        string? preferredLockHotkey = null,
        string? preferredVisibilityHotkey = null)
    {
        var helper = new WindowInteropHelper(window);
        var hwnd = helper.Handle;
        var source = HwndSource.FromHwnd(hwnd);

        return new HotkeyRegistration(
            hwnd,
            source,
            onToggleLock,
            onToggleVisibility,
            preferredLockHotkey,
            preferredVisibilityHotkey);
    }

    public sealed class HotkeyRegistration : IDisposable
    {
        private readonly IntPtr _hwnd;
        private readonly HwndSource? _source;
        private readonly Action _onToggleLock;
        private readonly Action _onToggleVisibility;
        private readonly List<int> _registeredLockIds = [];
        private readonly List<int> _registeredVisibilityIds = [];
        private bool _disposed;

        public string PrimaryLockHotkey { get; }
        public string PrimaryVisibilityHotkey { get; }
        public string RegisteredLockHotkeys { get; }
        public string RegisteredVisibilityHotkeys { get; }
        public bool AnyLockHotkeyRegistered => _registeredLockIds.Count > 0;
        public bool AnyVisibilityHotkeyRegistered => _registeredVisibilityIds.Count > 0;

        public HotkeyRegistration(
            IntPtr hwnd,
            HwndSource? source,
            Action onToggleLock,
            Action onToggleVisibility,
            string? preferredLockHotkey = null,
            string? preferredVisibilityHotkey = null)
        {
            _hwnd = hwnd;
            _source = source;
            _onToggleLock = onToggleLock;
            _onToggleVisibility = onToggleVisibility;

            var lockLabels = new List<string>();
            var visLabels = new List<string>();
            var usedChords = new HashSet<(uint Mod, uint Vk)>();
            int nextId = HOTKEY_ID_BASE;

            if (_source is not null)
            {
                _source.AddHook(WndProc);
            }

            if (_hwnd != IntPtr.Zero)
            {
                var lockCandidates = new List<HotkeyChord>();
                if (TryParseHotkey(preferredLockHotkey, out var customLock))
                {
                    lockCandidates.Add(customLock);
                }

                lockCandidates.Add(new HotkeyChord(MOD_CONTROL | MOD_SHIFT, VK_L, "Ctrl+Shift+L"));
                lockCandidates.Add(new HotkeyChord(MOD_ALT | MOD_SHIFT, VK_L, "Alt+Shift+L"));
                lockCandidates.Add(new HotkeyChord(MOD_CONTROL | MOD_SHIFT, VK_F9, "Ctrl+Shift+F9"));

                foreach (var chord in lockCandidates)
                {
                    TryRegisterChord(_hwnd, ref nextId, chord, usedChords, _registeredLockIds, lockLabels);
                }

                if (_registeredLockIds.Count == 0)
                {
                    var emergencyLock = new[]
                    {
                        new HotkeyChord(MOD_ALT | MOD_SHIFT, VK_F9, "Alt+Shift+F9"),
                        new HotkeyChord(MOD_CONTROL | MOD_ALT, VK_F9, "Ctrl+Alt+F9"),
                        new HotkeyChord(0, VK_F9, "F9")
                    };
                    foreach (var chord in emergencyLock)
                    {
                        if (TryRegisterChord(_hwnd, ref nextId, chord, usedChords, _registeredLockIds, lockLabels))
                        {
                            break;
                        }
                    }
                }

                var visCandidates = new List<HotkeyChord>();
                if (TryParseHotkey(preferredVisibilityHotkey, out var customVis))
                {
                    visCandidates.Add(customVis);
                }

                visCandidates.Add(new HotkeyChord(MOD_CONTROL | MOD_SHIFT, VK_O, "Ctrl+Shift+O"));
                visCandidates.Add(new HotkeyChord(MOD_ALT | MOD_SHIFT, VK_O, "Alt+Shift+O"));

                foreach (var chord in visCandidates)
                {
                    TryRegisterChord(_hwnd, ref nextId, chord, usedChords, _registeredVisibilityIds, visLabels);
                }

                if (_registeredVisibilityIds.Count == 0)
                {
                    var emergencyVis = new[]
                    {
                        new HotkeyChord(MOD_CONTROL | MOD_SHIFT, VK_F10, "Ctrl+Shift+F10"),
                        new HotkeyChord(MOD_ALT | MOD_SHIFT, VK_F10, "Alt+Shift+F10")
                    };
                    foreach (var chord in emergencyVis)
                    {
                        if (TryRegisterChord(_hwnd, ref nextId, chord, usedChords, _registeredVisibilityIds, visLabels))
                        {
                            break;
                        }
                    }
                }
            }

            PrimaryLockHotkey = lockLabels.Count > 0 ? lockLabels[0] : "Tray";
            PrimaryVisibilityHotkey = visLabels.Count > 0 ? visLabels[0] : "Tray";

            RegisteredLockHotkeys = lockLabels.Count > 0
                ? string.Join(" / ", lockLabels.Take(2))
                : "Tray / Dashboard";

            RegisteredVisibilityHotkeys = visLabels.Count > 0
                ? string.Join(" / ", visLabels.Take(2))
                : "Tray / Dashboard";
        }

        private static bool TryRegisterChord(
            IntPtr hwnd,
            ref int nextId,
            HotkeyChord chord,
            HashSet<(uint Mod, uint Vk)> usedChords,
            List<int> idList,
            List<string> labelList)
        {
            var key = (chord.Modifiers, chord.VirtualKey);
            if (!usedChords.Add(key))
            {
                return false;
            }

            int id = nextId++;
            if (RegisterHotKey(hwnd, id, chord.Modifiers | MOD_NOREPEAT, chord.VirtualKey))
            {
                idList.Add(id);
                labelList.Add(chord.DisplayLabel);
                return true;
            }

            usedChords.Remove(key);
            return false;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (_registeredLockIds.Contains(id))
                {
                    _onToggleLock();
                    handled = true;
                }
                else if (_registeredVisibilityIds.Contains(id))
                {
                    _onToggleVisibility();
                    handled = true;
                }
            }

            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_hwnd != IntPtr.Zero && IsWindow(_hwnd))
            {
                foreach (var id in _registeredLockIds)
                {
                    UnregisterHotKey(_hwnd, id);
                }

                foreach (var id in _registeredVisibilityIds)
                {
                    UnregisterHotKey(_hwnd, id);
                }
            }

            _registeredLockIds.Clear();
            _registeredVisibilityIds.Clear();
            _source?.RemoveHook(WndProc);
        }
    }
}
