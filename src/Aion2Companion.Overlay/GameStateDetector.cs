using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace Aion2Companion.Overlay;

public enum GameUiState
{
    InGameCombat,
    InGameMenuOrInventory,
    NotFocused
}

public readonly record struct MonitorBoundsDip(
    double Left,
    double Top,
    double Width,
    double Height,
    double DpiScaleX,
    double DpiScaleY,
    bool IsAttachedToGame,
    PhysicalRect PhysicalBounds = default);

/// <summary>
/// Non-invasive, anti-cheat-safe Win32 game state & viewport detector.
/// Reads only foreground window ownership (GetForegroundWindow + GetWindowThreadProcessId),
/// OS hardware cursor visibility (GetCursorInfo), and AION2 window/monitor bounds — zero memory reads, zero hooks.
/// </summary>
public sealed class GameStateDetector : IDisposable
{
    private const int CURSOR_SHOWING = 0x00000001;
    private const int DefaultPollIntervalMs = 250;
    private const long DefaultDebounceMs = 380;
    private const long MenuCursorHysteresisMs = 1200;
    private const long NotFocusedHysteresisMs = 450;
    private const long CombatReturnHysteresisMs = 250;
    private const int BoundsJitterThresholdPx = 6;
    private const long PidCacheTtlMs = 2000;
    private const long ProcessScanTtlMs = 2500;
    private const int MinGameClientWidth = 320;
    private const int MinGameClientHeight = 240;

    private readonly DispatcherTimer _pollTimer;
    private readonly long _debounceMs;

    private GameUiState _currentState = GameUiState.NotFocused;
    private GameUiState? _pendingState;
    private long _pendingSinceMs;

    private uint _cachedPid;
    private bool _cachedPidIsAion2;
    private long _cachedPidTimestampMs;

    private IntPtr _gameHwnd;
    private long _lastProcessScanMs;
    private bool _isAion2Running;
    private bool _isAion2Minimized;
    private PhysicalRect _lastGamePhysicalRect;

    private bool _disposed;

    public GameUiState CurrentState => _currentState;
    public bool IsAion2Focused => _currentState is GameUiState.InGameCombat or GameUiState.InGameMenuOrInventory;
    public bool IsOwnProcessFocused { get; private set; }
    public bool IsAion2Running => _isAion2Running;
    public bool IsAion2Minimized => _isAion2Minimized;
    public IntPtr GameWindowHandle => _gameHwnd;

    public event Action<GameUiState>? StateChanged;
    public event Action? GameBoundsChanged;

    public GameStateDetector(int pollIntervalMs = DefaultPollIntervalMs, int debounceMs = (int)DefaultDebounceMs)
    {
        _debounceMs = Math.Max(0, debounceMs);
        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(Math.Clamp(pollIntervalMs, 100, 2000))
        };
        _pollTimer.Tick += OnPollTick;
    }

    public void SetPollInterval(int pollIntervalMs)
    {
        if (_disposed)
        {
            return;
        }

        _pollTimer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(pollIntervalMs, 100, 2000));
    }

    public void Start()
    {
        if (_disposed)
        {
            return;
        }

        RefreshGameWindowHandle(forceScan: true);
        _currentState = SampleRawState();
        _pendingState = null;
        _pendingSinceMs = 0;
        _pollTimer.Start();
    }

    public void Stop()
    {
        _pollTimer.Stop();
    }

    /// <summary>
    /// Returns exact DPI-scaled WPF DIP bounds for the active AION2.exe window/monitor,
    /// falling back gracefully to the configured monitor index when Aion 2 is not running.
    /// Fixes Windows 125% / 150% / 200% DPI scaling mismatches.
    /// </summary>
    public MonitorBoundsDip GetGameMonitorBounds(Visual? dpiReference = null, int fallbackMonitorIndex = 1)
    {
        RefreshGameWindowHandle(forceScan: false);

        double visualDpiX = 1.0;
        double visualDpiY = 1.0;
        if (dpiReference is not null)
        {
            try
            {
                var dpi = VisualTreeHelper.GetDpi(dpiReference);
                if (dpi.DpiScaleX > 0) visualDpiX = dpi.DpiScaleX;
                if (dpi.DpiScaleY > 0) visualDpiY = dpi.DpiScaleY;
            }
            catch
            {
                // Ignore if visual is not yet connected to a presentation source
            }
        }

        if (_gameHwnd != IntPtr.Zero
            && Win32Interop.TryGetGameViewportAndDpi(_gameHwnd, out var phys, out double monDpiX, out double monDpiY)
            && phys.IsValid)
        {
            double sx = monDpiX > 0.5 ? monDpiX : visualDpiX;
            double sy = monDpiY > 0.5 ? monDpiY : visualDpiY;
            _lastGamePhysicalRect = phys;

            return new MonitorBoundsDip(
                Left: phys.Left / sx,
                Top: phys.Top / sy,
                Width: phys.Width / sx,
                Height: phys.Height / sy,
                DpiScaleX: sx,
                DpiScaleY: sy,
                IsAttachedToGame: true,
                PhysicalBounds: phys);
        }

        try
        {
            var screens = WinForms.Screen.AllScreens;
            int idx = Math.Clamp(fallbackMonitorIndex - 1, 0, Math.Max(0, screens.Length - 1));
            var target = screens.Length > 0 ? screens[idx] : WinForms.Screen.PrimaryScreen;
            if (target is not null)
            {
                var targetPhys = new PhysicalRect(
                    target.Bounds.Left,
                    target.Bounds.Top,
                    target.Bounds.Right,
                    target.Bounds.Bottom);

                double sx = visualDpiX;
                double sy = visualDpiY;
                if (Win32Interop.TryGetMonitorDpiForRect(
                        targetPhys.Left,
                        targetPhys.Top,
                        targetPhys.Right,
                        targetPhys.Bottom,
                        out double targetDpiX,
                        out double targetDpiY)
                    && targetDpiX > 0.5 && targetDpiY > 0.5)
                {
                    sx = targetDpiX;
                    sy = targetDpiY;
                }

                return new MonitorBoundsDip(
                    Left: targetPhys.Left / sx,
                    Top: targetPhys.Top / sy,
                    Width: targetPhys.Width / sx,
                    Height: targetPhys.Height / sy,
                    DpiScaleX: sx,
                    DpiScaleY: sy,
                    IsAttachedToGame: false,
                    PhysicalBounds: targetPhys);
            }
        }
        catch
        {
            // Fall through to WPF SystemParameters
        }

        int fallbackW = (int)Math.Round(SystemParameters.PrimaryScreenWidth * visualDpiX);
        int fallbackH = (int)Math.Round(SystemParameters.PrimaryScreenHeight * visualDpiY);
        return new MonitorBoundsDip(
            Left: 0,
            Top: 0,
            Width: SystemParameters.PrimaryScreenWidth,
            Height: SystemParameters.PrimaryScreenHeight,
            DpiScaleX: visualDpiX,
            DpiScaleY: visualDpiY,
            IsAttachedToGame: false,
            PhysicalBounds: new PhysicalRect(0, 0, fallbackW, fallbackH));
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        bool prevRunning = _isAion2Running;
        bool prevMinimized = _isAion2Minimized;
        bool prevOwnFocused = IsOwnProcessFocused;

        RefreshGameWindowHandle(forceScan: false);

        if (_gameHwnd != IntPtr.Zero
            && Win32Interop.TryGetGameViewportAndDpi(_gameHwnd, out var phys, out _, out _)
            && phys.IsValid
            && HasSignificantBoundsChange(phys, _lastGamePhysicalRect))
        {
            _lastGamePhysicalRect = phys;
            GameBoundsChanged?.Invoke();
        }
        else if (_gameHwnd == IntPtr.Zero && _lastGamePhysicalRect.IsValid)
        {
            _lastGamePhysicalRect = default;
            GameBoundsChanged?.Invoke();
        }

        var sampled = SampleRawState();
        if (sampled == _currentState)
        {
            _pendingState = null;
            if (prevRunning != _isAion2Running
                || prevMinimized != _isAion2Minimized
                || prevOwnFocused != IsOwnProcessFocused)
            {
                StateChanged?.Invoke(_currentState);
            }
            return;
        }

        long nowMs = Environment.TickCount64;
        if (_pendingState != sampled)
        {
            _pendingState = sampled;
            _pendingSinceMs = nowMs;
            if (prevRunning != _isAion2Running
                || prevMinimized != _isAion2Minimized
                || prevOwnFocused != IsOwnProcessFocused)
            {
                StateChanged?.Invoke(_currentState);
            }
            return;
        }

        long requiredMs = GetTransitionDebounceMs(_currentState, sampled);
        if (nowMs - _pendingSinceMs >= requiredMs)
        {
            _currentState = sampled;
            _pendingState = null;
            StateChanged?.Invoke(_currentState);
        }
        else if (prevRunning != _isAion2Running
            || prevMinimized != _isAion2Minimized
            || prevOwnFocused != IsOwnProcessFocused)
        {
            StateChanged?.Invoke(_currentState);
        }
    }

    private long GetTransitionDebounceMs(GameUiState from, GameUiState to)
    {
        if (to == GameUiState.InGameCombat)
        {
            return CombatReturnHysteresisMs;
        }

        if (to == GameUiState.NotFocused)
        {
            return Math.Max(NotFocusedHysteresisMs, _debounceMs);
        }

        if (from == GameUiState.InGameCombat && to == GameUiState.InGameMenuOrInventory)
        {
            return Math.Max(MenuCursorHysteresisMs, _debounceMs);
        }

        return Math.Max(CombatReturnHysteresisMs, _debounceMs);
    }

    private static bool HasSignificantBoundsChange(PhysicalRect a, PhysicalRect b)
    {
        if (!a.IsValid || !b.IsValid)
        {
            return a != b;
        }

        return Math.Abs(a.Left - b.Left) >= BoundsJitterThresholdPx
            || Math.Abs(a.Top - b.Top) >= BoundsJitterThresholdPx
            || Math.Abs(a.Width - b.Width) >= BoundsJitterThresholdPx
            || Math.Abs(a.Height - b.Height) >= BoundsJitterThresholdPx;
    }

    private void RefreshGameWindowHandle(bool forceScan)
    {
        long nowMs = Environment.TickCount64;
        if (_gameHwnd != IntPtr.Zero && Win32Interop.IsWindow(_gameHwnd))
        {
            bool visible = Win32Interop.IsWindowVisible(_gameHwnd);
            bool iconic = Win32Interop.IsIconic(_gameHwnd);
            if (visible && !iconic && HasMinimumClientRect(_gameHwnd))
            {
                _isAion2Running = true;
                _isAion2Minimized = false;
                return;
            }

            // If tracked window is minimized, keep fast-path until ProcessScanTtlMs elapses
            // so a newly launched visible window on another AION2.exe PID is still discovered.
            if (visible && iconic && !forceScan && (nowMs - _lastProcessScanMs) < ProcessScanTtlMs)
            {
                _isAion2Running = true;
                _isAion2Minimized = true;
                return;
            }
        }

        _gameHwnd = IntPtr.Zero;
        if (!forceScan && (nowMs - _lastProcessScanMs) < ProcessScanTtlMs)
        {
            return;
        }

        _lastProcessScanMs = nowMs;
        bool foundRunning = false;
        IntPtr foundHwnd = IntPtr.Zero;
        long bestArea = 0;
        IntPtr minimizedFallbackHwnd = IntPtr.Zero;
        var aion2Pids = new HashSet<uint>();

        try
        {
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (!IsAion2ProcessName(proc.ProcessName))
                    {
                        continue;
                    }

                    foundRunning = true;
                    if (proc.Id > 0)
                    {
                        aion2Pids.Add((uint)proc.Id);
                    }

                    IntPtr candidateHwnd = proc.MainWindowHandle;
                    if (candidateHwnd != IntPtr.Zero
                        && Win32Interop.IsWindow(candidateHwnd)
                        && Win32Interop.IsWindowVisible(candidateHwnd))
                    {
                        if (Win32Interop.IsIconic(candidateHwnd))
                        {
                            if (minimizedFallbackHwnd == IntPtr.Zero
                                && IsAion2WindowTitle(ReadWindowTitle(candidateHwnd)))
                            {
                                minimizedFallbackHwnd = candidateHwnd;
                            }
                        }
                        else if (TryGetClientArea(candidateHwnd, out int w, out int h)
                            && w >= MinGameClientWidth
                            && h >= MinGameClientHeight)
                        {
                            long area = (long)w * h;
                            if (area > bestArea)
                            {
                                bestArea = area;
                                foundHwnd = candidateHwnd;
                            }
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible system processes
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
            // Non-fatal
        }

        // Always enumerate top-level visible windows across ALL AION2.exe PIDs so a smaller
        // splash/bootstrapper MainWindowHandle never shadows the real full-size game window.
        if (aion2Pids.Count > 0)
        {
            try
            {
                EnumWindows((hwnd, _) =>
                {
                    if (hwnd == IntPtr.Zero
                        || !Win32Interop.IsWindow(hwnd)
                        || !Win32Interop.IsWindowVisible(hwnd))
                    {
                        return true;
                    }

                    GetWindowThreadProcessId(hwnd, out uint pid);
                    if (pid == 0 || !aion2Pids.Contains(pid))
                    {
                        return true;
                    }

                    if (Win32Interop.IsIconic(hwnd))
                    {
                        if (minimizedFallbackHwnd == IntPtr.Zero
                            && IsAion2WindowTitle(ReadWindowTitle(hwnd)))
                        {
                            minimizedFallbackHwnd = hwnd;
                        }

                        return true;
                    }

                    if (TryGetClientArea(hwnd, out int w, out int h)
                        && w >= MinGameClientWidth
                        && h >= MinGameClientHeight)
                    {
                        long area = (long)w * h;
                        if (area > bestArea)
                        {
                            bestArea = area;
                            foundHwnd = hwnd;
                        }
                    }

                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
                // Non-fatal
            }
        }

        if (foundHwnd == IntPtr.Zero && minimizedFallbackHwnd != IntPtr.Zero)
        {
            foundHwnd = minimizedFallbackHwnd;
        }

        _isAion2Running = foundRunning;
        _gameHwnd = foundHwnd;
        _isAion2Minimized = foundHwnd != IntPtr.Zero && Win32Interop.IsIconic(foundHwnd);
    }

    private GameUiState SampleRawState()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            IsOwnProcessFocused = false;
            return GameUiState.NotFocused;
        }

        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0)
        {
            IsOwnProcessFocused = false;
            return GameUiState.NotFocused;
        }

        IsOwnProcessFocused = pid == (uint)Environment.ProcessId;
        if (IsOwnProcessFocused)
        {
            return GameUiState.NotFocused;
        }

        if (!IsAion2Window(hwnd, pid))
        {
            return GameUiState.NotFocused;
        }

        // Foreground window IS Aion 2 — track its exact HWND immediately if it is the real visible game window!
        if (_gameHwnd != hwnd && IsValidVisibleGameWindow(hwnd))
        {
            _gameHwnd = hwnd;
            _isAion2Running = true;
            _isAion2Minimized = false;
            GameBoundsChanged?.Invoke();
        }

        bool cursorVisible = IsHardwareCursorVisible();
        return cursorVisible
            ? GameUiState.InGameMenuOrInventory
            : GameUiState.InGameCombat;
    }

    private static bool IsValidVisibleGameWindow(IntPtr hwnd)
    {
        return hwnd != IntPtr.Zero
            && Win32Interop.IsWindow(hwnd)
            && Win32Interop.IsWindowVisible(hwnd)
            && !Win32Interop.IsIconic(hwnd)
            && HasMinimumClientRect(hwnd);
    }

    private static bool HasMinimumClientRect(IntPtr hwnd)
    {
        return TryGetClientArea(hwnd, out int width, out int height)
            && width >= MinGameClientWidth
            && height >= MinGameClientHeight;
    }

    private static bool TryGetClientArea(IntPtr hwnd, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (!GetClientRect(hwnd, out var rect))
        {
            return false;
        }

        width = rect.Right - rect.Left;
        height = rect.Bottom - rect.Top;
        return width > 0 && height > 0;
    }

    private bool IsAion2Window(IntPtr hwnd, uint pid)
    {
        long nowMs = Environment.TickCount64;
        if (pid == _cachedPid && (nowMs - _cachedPidTimestampMs) < PidCacheTtlMs)
        {
            return _cachedPidIsAion2;
        }

        bool isAion2 = false;
        bool resolvedProcess = false;

        try
        {
            if (pid > 0 && pid <= int.MaxValue)
            {
                using var proc = Process.GetProcessById((int)pid);
                string procName = proc.ProcessName;
                resolvedProcess = true;
                isAion2 = IsAion2ProcessName(procName);
            }
        }
        catch
        {
            // Access denied or transient process exit; fall back to window title
        }

        if (!resolvedProcess)
        {
            string title = ReadWindowTitle(hwnd);
            isAion2 = IsAion2WindowTitle(title);
        }

        _cachedPid = pid;
        _cachedPidIsAion2 = isAion2;
        _cachedPidTimestampMs = nowMs;
        return isAion2;
    }

    private static bool IsAion2ProcessName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        if (name.StartsWith("Aion2Companion", StringComparison.OrdinalIgnoreCase)
            || name.Contains("AetherLog", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return name.Equals("AION2", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Aion2", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("AION2-", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("AION2_", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Aion2Client", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAion2WindowTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        string trimmed = title.Trim();
        if (trimmed.Contains("AetherLog", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("Companion", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return trimmed.Equals("AION2", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("AION 2", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Aion 2", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("AION2 ", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadWindowTitle(IntPtr hwnd)
    {
        try
        {
            var sb = new StringBuilder(256);
            int len = GetWindowText(hwnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString() : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool IsHardwareCursorVisible()
    {
        var pci = new CURSORINFO
        {
            cbSize = Marshal.SizeOf<CURSORINFO>()
        };

        if (!GetCursorInfo(ref pci))
        {
            return false;
        }

        return (pci.flags & CURSOR_SHOWING) != 0;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pollTimer.Stop();
        _pollTimer.Tick -= OnPollTick;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CURSORINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hCursor;
        public POINT ptScreenPos;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorInfo(ref CURSORINFO pci);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
}
