using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using WinForms = System.Windows.Forms;

namespace Aion2Companion.Overlay;

public partial class MainWindow : Window
{
    private const int WM_HOTKEY = 0x0312;
    private const int HotkeyIdControlsAltE = 0xA250;
    private const int HotkeyIdControlsCustom = 0xA251;
    private const int HotkeyIdCombatReset = 0xA252;
    private const int GridSnapSize = 16;
    private const long MinWidgetRedrawIntervalMs = 200;
    private const int BoundsChangeTolerancePx = 6;
    private const double LootPopupFreshWindowSeconds = 10.0;
    private const double MinTimerPopupScale = 0.65;
    private const double MaxTimerPopupScale = 1.85;
    private const double DefaultTimerPopupY = 24.0;
    private const double DefaultTimerPopupBaseWidth = 380.0;
    private const double DefaultTimerPopupBaseHeight = 86.0;

    private static readonly HttpClient _overlaySettingsHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(4)
    };

    private sealed class WidgetHost
    {
        public required string Id { get; init; }
        public required WidgetDefinition Definition { get; init; }
        public required Grid OuterContainer { get; init; }
        public required Border CardSurface { get; init; }
        public required Grid BodyHost { get; init; }
        public required Grid EditChromeLayer { get; init; }
        public required Border EditHighlightBorder { get; init; }
        public required Thumb DragThumb { get; init; }
        public required Border EditTitleBar { get; init; }
        public required TextBlock SizeBadgeText { get; init; }
        public required Thumb ResizeThumb { get; init; }
    }

    private static readonly ConcurrentDictionary<Color, SolidColorBrush> _frozenBrushCache = new();
    private static readonly RadialGradientBrush FrozenRadarBgBrush = CreateFrozenRadarBgBrush();
    private static readonly FontFamily MonoFont = new("Consolas");
    private static readonly HashSet<string> ExcludedForegroundProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "AetherLog", "Aion2Companion", "Aion2Companion.Desktop", "Aion2Companion.Overlay",
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc",
        "Discord", "DiscordPTB", "DiscordCanary",
        "explorer", "Code", "devenv", "rider64",
        "WindowsTerminal", "powershell", "pwsh", "cmd", "conhost",
        "SearchHost", "ShellExperienceHost", "StartMenuExperienceHost",
        "Taskmgr", "ApplicationFrameHost", "LockApp", "ScreenClippingHost"
    };
    private static readonly string[] ExcludedForegroundTitleTokens =
    [
        "AetherLog", "Companion", "Chrome", "Edge", "Firefox", "Discord",
        "Visual Studio", "PowerShell", "Terminal"
    ];

    private static RadialGradientBrush CreateFrozenRadarBgBrush()
    {
        var brush = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.65,
            RadiusY = 0.65
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0x0E, 0x1D, 0x35), 0.0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE0, 0x08, 0x0F, 0x1E), 0.65));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xEE, 0x04, 0x07, 0x12), 1.0));
        brush.Freeze();
        return brush;
    }
    private static readonly Regex PlaceholderEntityNameRegex = new(
        @"^(Cleric|Templar|Gladiator|Assassin|Ranger|Sorcerer|Spiritmaster|Chanter|Brawler|Player|Enemy|Unknown|Summon)\s*#\d+$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Geometry CornerTopLeftGeo = ParseFrozenGeometry("M 0,10 L 0,0 L 10,0");
    private static readonly Geometry CornerTopRightGeo = ParseFrozenGeometry("M 0,0 L 10,0 L 10,10");
    private static readonly Geometry CornerBottomLeftGeo = ParseFrozenGeometry("M 0,0 L 0,10 L 10,10");
    private static readonly string[] CombatAndHealthWidgetIds =
    [
        "action-bars", "class-stacks", "damage-meter", "damage-numbers",
        "damage-taken", "death-recap", "loss-of-control", "pvp-hud",
        "skill-popups", "training-dummy",
        "boss-health", "buffs", "debuffs", "party-debuffs", "party-frames",
        "player-health", "player-stamina", "target-buffs", "target-debuffs",
        "target-health", "target-player", "party-check"
    ];
    private static readonly string[] WorldTelemetryWidgetIds =
    [
        "flight-time", "hidden-cubes", "loot-popup", "loot-tracker", "tracker", "tracker-map", "currencies"
    ];

    private static bool IsPlaceholderEntityName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && PlaceholderEntityNameRegex.IsMatch(name.Trim());

    private static Geometry ParseFrozenGeometry(string pathData)
    {
        var geo = Geometry.Parse(pathData);
        if (geo.CanFreeze && !geo.IsFrozen)
        {
            geo.Freeze();
        }
        return geo;
    }

    private static SolidColorBrush GetFrozenBrush(Color color)
    {
        return _frozenBrushCache.GetOrAdd(color, static c =>
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        });
    }

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
    private const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private delegate void WinEventDelegate(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(
        uint eventMin,
        uint eventMax,
        IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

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

    private static bool IsOwnProcessInForeground()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero)
        {
            return false;
        }

        _ = GetWindowThreadProcessId(fg, out uint pid);
        return pid == (uint)Environment.ProcessId;
    }

    private IntPtr _cachedFgHwnd;
    private uint _cachedFgPid;
    private long _cachedFgTickMs;
    private bool _cachedFgIsAion2;

    private bool IsAion2ForegroundWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !Win32Interop.IsWindow(hwnd) || Win32Interop.IsIconic(hwnd))
        {
            return false;
        }

        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == (uint)Environment.ProcessId)
        {
            return false;
        }

        long nowMs = Environment.TickCount64;
        if (hwnd == _cachedFgHwnd && pid == _cachedFgPid && (nowMs - _cachedFgTickMs) < 1000)
        {
            return _cachedFgIsAion2;
        }

        bool isAion2 = false;
        bool explicitlyExcluded = false;

        try
        {
            if (pid <= int.MaxValue)
            {
                using var proc = Process.GetProcessById((int)pid);
                string procName = proc.ProcessName ?? "";
                if (!string.IsNullOrWhiteSpace(procName))
                {
                    if (ExcludedForegroundProcesses.Contains(procName)
                        || procName.Contains("AetherLog", StringComparison.OrdinalIgnoreCase)
                        || procName.Contains("Aion2Companion", StringComparison.OrdinalIgnoreCase))
                    {
                        explicitlyExcluded = true;
                    }
                    else if (procName.Contains("Aion2", StringComparison.OrdinalIgnoreCase)
                        || procName.Contains("ProjectA2", StringComparison.OrdinalIgnoreCase))
                    {
                        isAion2 = true;
                    }
                }
            }
        }
        catch
        {
            // Access denied on elevated/anti-cheat game process or transient exit; fall back to window title below
        }

        if (!isAion2 && !explicitlyExcluded)
        {
            try
            {
                var sb = new StringBuilder(256);
                int len = GetWindowText(hwnd, sb, sb.Capacity);
                if (len > 0)
                {
                    string title = sb.ToString().Trim();
                    bool excludedTitle = false;
                    foreach (var token in ExcludedForegroundTitleTokens)
                    {
                        if (title.Contains(token, StringComparison.OrdinalIgnoreCase))
                        {
                            excludedTitle = true;
                            break;
                        }
                    }

                    if (!excludedTitle
                        && (title.Contains("AION 2", StringComparison.OrdinalIgnoreCase)
                            || title.Contains("AION2", StringComparison.OrdinalIgnoreCase)))
                    {
                        isAion2 = true;
                    }
                }
            }
            catch
            {
                // Ignore transient window title errors
            }
        }

        _cachedFgHwnd = hwnd;
        _cachedFgPid = pid;
        _cachedFgTickMs = nowMs;
        _cachedFgIsAion2 = isAion2;
        return isAion2;
    }

    private readonly OverlayClient _client;
    private readonly OverlayIconLoader _iconLoader;
    private readonly GameStateDetector _gameStateDetector;
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _gameFocusFallbackTimer;
    private readonly DispatcherTimer _timerPopupAnimTimer;
    private readonly DispatcherTimer _settingsSaveDebounceTimer;
    private readonly DispatcherTimer _widgetSaveDebounceTimer;
    private readonly DispatcherTimer _iconRefreshDebounceTimer;
    private readonly DispatcherTimer _hotkeyToastTimer;
    private WinEventDelegate? _winEventDelegate;
    private IntPtr _foregroundWinEventHook;
    private IntPtr _minimizeWinEventHook;
    private bool _hiddenByGameFocus;
    private readonly bool _enableStandaloneTray;
    private readonly Dictionary<string, ToggleButton> _widgetToggleButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Button> _stylePresetButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, WidgetHost> _widgetHosts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _lastWidgetSignatures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _lastWidgetRenderTickMs = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _widgetsAwaitingIcons = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _transparentStandbyWidgets = new(StringComparer.OrdinalIgnoreCase);
    private string? _activeRenderWidgetId;
    private DateTime _lastTelemetryReceivedUtc = DateTime.MinValue;
    private bool _lastDetectedMinimized;
    private readonly List<ActiveTimerPopupEntry> _activeTimerPopups = [];
    private readonly HashSet<string> _dismissedTimerPopupCycles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> _dismissedTimerPopupOrder = new();
    private int _testPopupCycleIndex;
    private DateTime _lastLocalTestPopupUtc = DateTime.MinValue;
    private bool _isDraggingTimerPopup;
    private Point _timerPopupDragStartCanvasPt;
    private double _timerPopupDragStartLeft;
    private double _timerPopupDragStartTop;
    private bool _isResizingTimerPopup;
    private Point _timerPopupResizeStartCanvasPt;
    private double _timerPopupResizeStartScale = 1.0;
    private bool _timerPopupPreviewInitialized;
    private string _timerPopupPreviewLang = "";

    private Win32Interop.HotkeyRegistration? _hotkeyRegistration;
    private HwndSource? _hwndSource;
    private bool _altERegistered;
    private bool _customControlsHotkeyRegistered;
    private string _registeredControlsHotkey = "";
    private bool _combatResetHotkeyRegistered;
    private string _registeredCombatResetHotkey = "";
    private DateTime _lastCombatResetHotkeyUtc = DateTime.MinValue;

    private Window? _gamePillWindow;
    private Border? _gamePillBorder;
    private Ellipse? _gamePillDot;
    private TextBlock? _gamePillLabel;
    private bool _pillDragging;
    private bool _pillMoved;
    private Point _pillMouseStartScreen;
    private Point _pillWindowStartPos;

    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ToolStripMenuItem? _trayControlsItem;
    private WinForms.ToolStripMenuItem? _trayLockItem;
    private WinForms.ToolStripMenuItem? _trayVisibilityItem;
    private Drawing.Icon? _trayBadgeIcon;
    private IntPtr _trayBadgeIconHandle;

    private UserSettingsDto _settings = new();
    private CombatSnapshotDto _latestSnapshot = new();
    private List<OverlayEncounterHistoryDto> _combatHistory = [];
    private int _selectedHistoryIndex = -1; // -1 = Live / Current Boss Hold; 0..N-1 = inspecting _combatHistory[index]
    private bool _lastSnapshotWasInCombat;
    private CombatSnapshotDto? _pendingSnapshot;
    private int _snapshotDispatchScheduled;
    private LiveTelemetryDto? _pendingTelemetry;
    private int _telemetryDispatchScheduled;
    private LiveTelemetryDto _latestTelemetry = new();
    private PvpOverlayStateDto _latestPvp = new();
    private ChecklistOverlayStateDto _latestChecklists = new();
    private List<TimerEventItemDto> _timers = [];
    private List<OverlayLayoutPresetDto> _layouts = [];
    private List<AbyssLootOverlayDto> _recentLoot = [];
    private LivePingSnapshotDto? _latestPing;
    private DetectedCharacterOverlayDto? _detectedCharacter;

    // Play Mode (Locked / Click-Through) is default so 100% of clicks go straight to Aion 2!
    private bool _isClickThrough = true;
    private bool _isSettingsDrawerOpen;
    private bool _isControlsCollapsed;
    private bool _controlsMenuHasCustomPos;
    private bool _isDraggingControlsMenu;
    private string _activeControlsTab = "widgets";
    private bool _isConnected;
    private string _connectionStatusText = "Connecting...";
    private string? _selectedWidgetId;

    private bool _isDragging;
    private WidgetHost? _draggedHost;
    private Point _dragStartCanvasPt;
    private double _dragStartLeft;
    private double _dragStartTop;
    private Point _controlsDragStartCanvasPt;
    private double _controlsDragStartLeft;
    private double _controlsDragStartTop;
    private WidgetHost? _resizingHost;
    private Point _resizeStartCanvasPt;
    private double _resizeStartW;
    private double _resizeStartH;
    private double _resizeDraftW;
    private double _resizeDraftH;
    private int _lastResizeRenderedW;
    private int _lastResizeRenderedH;

    private bool _isUpdatingDrawerControls;
    private bool _hasSyncedSettingsFromServer;
    private bool _initialRenderReady;
    private Border? _inlineWidgetPopover;
    private string? _inlinePopoverWidgetId;
    private bool _isClosed;
    private OverlayWidgetStateDto? _pendingDebouncedWidgetSave;
    private PhysicalRect _lastAppliedPhysicalRect;
    private DateTime _localEditGraceUntilUtc = DateTime.MinValue;
    private int _nextZIndex = 10;

    private Color _accentColor = Color.FromRgb(0x63, 0x66, 0xF1);
    private OverlayStyleTheme _activeTheme = OverlayWidgetCatalog.StylePresets[0];
    private GameUiState _currentGameUiState = GameUiState.NotFocused;
    private Visibility? _lastAppliedCanvasVisibility;
    private double _lastAppliedCanvasOpacity = double.NaN;
    private double _lastAppliedPillOpacity = double.NaN;
    private string _registeredEditHotkeySetting = "";
    private string _registeredToggleHotkeySetting = "";
    private bool _isOverlayDisabledByUser;
    private DateTime _lastVisibilityToggleUtc = DateTime.MinValue;
    private DateTime _lastEditToggleUtc = DateTime.MinValue;
    private DateTime _unlockedEditModeAtUtc = DateTime.MinValue;

    public bool IsClickThrough => _isClickThrough;
    public bool IsOverlayEnabled => !_isOverlayDisabledByUser && (_settings.Overlay?.Enabled ?? true);
    public bool OnlyShowInGameEnabled => _settings.Overlay?.OnlyShowInGame ?? true;
    public bool IsHiddenByGameFocus => _hiddenByGameFocus;
    public bool IsEditModeOpen => !_isClickThrough && _isSettingsDrawerOpen;
    public string ActiveLockHotkeyLabel { get; private set; } = "Alt+E / Ctrl+Shift+L";
    public string ActiveVisibilityHotkeyLabel { get; private set; } = "Ctrl+Shift+O / Alt+Shift+O";
    public string ActiveCombatResetHotkeyLabel { get; private set; } = "Ctrl+Shift+R";

    public event Action<bool>? ClickThroughChanged;
    public event Action<bool>? OverlayEnabledChanged;
    public event Action<bool>? GameFocusHiddenChanged;

    public MainWindow() : this(null, true)
    {
    }

    public MainWindow(string? apiBaseUrl = null, bool enableStandaloneTray = true)
    {
        _enableStandaloneTray = enableStandaloneTray;
        InitializeComponent();

        BuildCategoryWidgetToggles();
        BuildStylePresetCards();
        SetActiveControlsTab("widgets");
        EnsureDefaultWidgetsInitialized();

        _client = new OverlayClient(apiBaseUrl);
        _iconLoader = new OverlayIconLoader(_client.BaseUrl, OnIconAssetReady);
        _client.SnapshotReceived += OnSnapshotReceived;
        _client.HistoryUpdated += OnCombatHistoryUpdated;
        _client.TelemetryUpdated += OnTelemetryUpdated;
        _client.PvpUpdated += OnPvpUpdated;
        _client.AbyssLootReceived += OnAbyssLootReceived;
        _client.SettingsUpdated += OnSettingsUpdated;
        _client.SettingsPushed += OnSettingsPushed;
        _client.WidgetLayoutUpdated += OnWidgetLayoutUpdated;
        _client.TimersUpdated += OnTimersUpdated;
        _client.TimerPopupReceived += OnTimerPopupReceived;
        _client.ChecklistsUpdated += OnChecklistsUpdated;
        _client.LayoutsUpdated += OnLayoutsUpdated;
        _client.PingUpdated += OnPingUpdated;
        _client.CharacterUpdated += OnCharacterUpdated;
        _client.ConnectionStatusChanged += OnConnectionStatusChanged;

        _gameStateDetector = new GameStateDetector(pollIntervalMs: 250, debounceMs: 280);
        _gameStateDetector.StateChanged += OnGameUiStateChanged;
        _gameStateDetector.GameBoundsChanged += OnGameBoundsChanged;

        _tickTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _tickTimer.Tick += (_, _) =>
        {
            UpdateTimerPopupsTick();
            if (!IsCanvasHiddenForRender)
            {
                RenderTimeSensitiveWidgets();
            }
        };

        _gameFocusFallbackTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _gameFocusFallbackTimer.Tick += (_, _) => EvaluateGameFocusVisibility();

        _timerPopupAnimTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _timerPopupAnimTimer.Tick += (_, _) => AnimateActiveTimerPopups();

        _settingsSaveDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _settingsSaveDebounceTimer.Tick += (_, _) =>
        {
            _settingsSaveDebounceTimer.Stop();
            PersistSettingsAndWidgetsIfSynced();
        };

        _widgetSaveDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _widgetSaveDebounceTimer.Tick += (_, _) =>
        {
            _widgetSaveDebounceTimer.Stop();
            var pending = _pendingDebouncedWidgetSave;
            _pendingDebouncedWidgetSave = null;
            if (pending is not null)
            {
                PersistSingleWidgetImmediately(pending);
            }
        };

        _iconRefreshDebounceTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _iconRefreshDebounceTimer.Tick += (_, _) =>
        {
            _iconRefreshDebounceTimer.Stop();
            if (_isClosed || IsCanvasHiddenForRender || _widgetsAwaitingIcons.Count == 0)
            {
                return;
            }

            var pendingWidgets = _widgetsAwaitingIcons.ToArray();
            _widgetsAwaitingIcons.Clear();
            foreach (var wid in pendingWidgets)
            {
                if (IsWidgetEnabled(wid))
                {
                    RenderWidget(wid, force: true);
                }
            }
        };

        _hotkeyToastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1900)
        };
        _hotkeyToastTimer.Tick += (_, _) =>
        {
            _hotkeyToastTimer.Stop();
            HideHotkeyStatusToast();
        };

        if (!_enableStandaloneTray)
        {
            DrawerCloseOverlayButton.ToolTip = "Hide overlay (Ctrl+Shift+O)";
        }

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        SizeChanged += OnWindowSizeChanged;
        Deactivated += OnWindowDeactivated;
        Closed += OnWindowClosed;
    }

    // ==================== EXTERNAL API (USED BY DESKTOP APP & TRAY) ====================

    public void SetClickThroughExternal(bool enabled)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetClickThroughExternal(enabled));
            return;
        }

        SetClickThroughAndPersist(enabled, openDrawerOnUnlock: !enabled);
    }

    public void ToggleControlsDrawerExternal()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(ToggleControlsDrawerExternal);
            return;
        }

        ToggleControlsFromHotkeyOrPill();
    }

    public void SetOverlayEnabledExternal(bool enabled, bool persist = false)
    {
        if (_isClosed)
        {
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetOverlayEnabledExternal(enabled, persist));
            return;
        }

        ApplyOverlayEnabledState(enabled, persist);
    }

    public void SetOnlyShowInGameExternal(bool enabled)
    {
        if (_isClosed)
        {
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetOnlyShowInGameExternal(enabled));
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        if (ov.OnlyShowInGame == enabled)
        {
            return;
        }

        ov.OnlyShowInGame = enabled;
        SyncDrawerControlsFromSettings();
        EvaluateGameFocusVisibility(force: true);
    }

    public void ToggleVisibilityExternal()
    {
        if (_isClosed)
        {
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(ToggleVisibilityExternal);
            return;
        }

        // Anti-spam guard: rapid hotkey spamming never triggers DWM flash storms or focus lockups
        var now = DateTime.UtcNow;
        if ((now - _lastVisibilityToggleUtc).TotalMilliseconds < 260)
        {
            return;
        }
        _lastVisibilityToggleUtc = now;

        bool currentlyEnabled = !_isOverlayDisabledByUser && (_settings.Overlay?.Enabled ?? true);
        ApplyOverlayEnabledState(!currentlyEnabled, persist: true);
    }

    private void ApplyOverlayEnabledState(bool enabled, bool persist)
    {
        if (_isClosed)
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        bool stateChanged = ov.Enabled != enabled || _isOverlayDisabledByUser == enabled;
        ov.Enabled = enabled;
        _isOverlayDisabledByUser = !enabled;

        if (!enabled)
        {
            if (!_isClickThrough)
            {
                ov.ClickThrough = true;
                ApplyClickThroughState(true, raiseEvent: true, renderWidgets: false);
            }

            if (_isSettingsDrawerOpen)
            {
                SetSettingsDrawerOpen(false);
            }

            // NEVER call Hide()/Show() on an AllowsTransparency layered HWND after startup —
            // toggling Hide/Show strips WS_EX_TRANSPARENT/WS_EX_NOACTIVATE and causes DWM flicker/focus-steal!
            RootHostGrid.IsHitTestVisible = false;
            OverlayCanvas.Visibility = Visibility.Collapsed;
            OverlayCanvas.Opacity = 0.0;
            _lastAppliedCanvasVisibility = Visibility.Collapsed;
            _lastAppliedCanvasOpacity = 0.0;
            EditBackdropLayer.Visibility = Visibility.Collapsed;
            TimerPopupContainer.Visibility = Visibility.Collapsed;
            TimerPopupToastHost.Visibility = Visibility.Collapsed;
            _timerPopupAnimTimer.Stop();

            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                Win32Interop.SetClickThrough(hwnd, true, force: true);
                if (Win32Interop.IsWindowVisible(hwnd))
                {
                    ShowWindow(hwnd, SW_HIDE);
                }
            }

            if (_hiddenByGameFocus)
            {
                _hiddenByGameFocus = false;
                GameFocusHiddenChanged?.Invoke(false);
            }

            HideGamePill();
        }
        else
        {
            RootHostGrid.IsHitTestVisible = true;
            if (Visibility != Visibility.Visible)
            {
                Show();
            }

            bool desiredTopmost = ov.AlwaysOnTop;
            if (Topmost != desiredTopmost)
            {
                Topmost = desiredTopmost;
            }

            EvaluateGameFocusVisibility(force: true);
            if (!_hiddenByGameFocus)
            {
                FitWindowToGameOrMonitor();
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    Win32Interop.SetClickThrough(hwnd, _isClickThrough, force: true);
                    if (!Win32Interop.IsWindowVisible(hwnd))
                    {
                        ShowWindow(hwnd, SW_SHOWNOACTIVATE);
                    }
                    if (desiredTopmost)
                    {
                        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                }

                ApplyClickThroughState(_isClickThrough, raiseEvent: false, renderWidgets: true);
                UpdateGamePillVisibility();
                UpdateAutoHideVisualState(animate: false);
                SyncTimerPopupHostVisibility();
            }
        }

        UpdateTrayMenuLabels();

        if (persist)
        {
            _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
            PersistSettingsAndWidgetsIfSynced();
        }

        if (stateChanged)
        {
            OverlayEnabledChanged?.Invoke(enabled);
        }
    }

    public void ResetPositionExternal()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(ResetPositionExternal);
            return;
        }

        ResetAllWidgetPositions(openDrawer: true);
    }

    // ==================== WINDOW LIFECYCLE & DPI-SAFE VIEWPORT ALIGNMENT ====================

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        // Keep canvas invisible until initial bounds, Win32 styles, settings & widgets finish rendering (eliminates startup flicker!)
        OverlayCanvas.Opacity = 0.0;
        _lastAppliedCanvasOpacity = 0.0;
        _lastAppliedCanvasVisibility = OverlayCanvas.Visibility;
        FitWindowToGameOrMonitor();

        var hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(ControlsHotkeyWndProc);

        RegisterGlobalHotkeysFromSettings(
            _settings.OverlayEditHotkey,
            _settings.OverlayToggleHotkey,
            _settings.Overlay?.HotkeyControls,
            _settings.CombatResetHotkey);

        // Immediately enforce Play Mode click-through + WS_EX_TOOLWINDOW (no taskbar button!)
        ApplyClickThroughState(_isClickThrough, raiseEvent: false);

        // Install instant, zero-lag Win32 foreground & minimize event hooks for Game-Only visibility
        InstallForegroundWinEventHooks();

        // If Game-Only is active and Aion 2 is NOT focused at startup, hide the HWND immediately (zero startup flash!)
        if ((_settings.Overlay?.OnlyShowInGame ?? true) && !IsAion2ForegroundWindow(GetForegroundWindow()))
        {
            _hiddenByGameFocus = true;
            if (hwnd != IntPtr.Zero && Win32Interop.IsWindowVisible(hwnd))
            {
                ShowWindow(hwnd, SW_HIDE);
            }
        }

        if (_enableStandaloneTray)
        {
            InitializeStandaloneTrayIcon();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Keep overlay process at BelowNormal CPU priority so Aion 2 DirectX rendering always wins CPU/GPU scheduling
        try
        {
            using var proc = Process.GetCurrentProcess();
            if (proc.PriorityClass == ProcessPriorityClass.Normal)
            {
                proc.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
        }
        catch
        {
            // Non-fatal if OS/sandbox denies priority adjustment
        }

        FitWindowToGameOrMonitor();
        EnsureDefaultWidgetsInitialized();
        ApplySettings(_settings, applyPositionAndSize: true);
        RenderAllEnabledWidgets();

        _gameStateDetector.Start();
        _currentGameUiState = _gameStateDetector.CurrentState;
        UpdateGameStatePill(_currentGameUiState);

        // Single clean reveal after layout, styles & initial widgets are fully ready (zero startup strobe!)
        _initialRenderReady = true;
        EvaluateGameFocusVisibility(force: true);
        if (!_hiddenByGameFocus)
        {
            UpdateGamePillVisibility();
            UpdateAutoHideVisualState(animate: true);
        }

        _tickTimer.Start();
        _gameFocusFallbackTimer.Start();
        _client.Start();
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded || _isDragging || _resizingHost is not null || _isDraggingControlsMenu || _isDraggingTimerPopup || _isResizingTimerPopup)
        {
            return;
        }

        SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
        PositionControlsCardInsideViewport();
        PositionGamePillInsideViewport();
        PositionAndScaleTimerPopupContainer();
    }

    private void OnGameBoundsChanged()
    {
        if (_isClosed)
        {
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(OnGameBoundsChanged);
            return;
        }

        if (_isClosed || _hiddenByGameFocus || _isDragging || _resizingHost is not null || _isDraggingTimerPopup || _isResizingTimerPopup)
        {
            return;
        }

        FitWindowToGameOrMonitor();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);

        if (_isClosed || !IsLoaded || _isDragging || _resizingHost is not null || _isDraggingControlsMenu || _isDraggingTimerPopup || _isResizingTimerPopup)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed)
            {
                return;
            }

            SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
            PositionControlsCardInsideViewport();
            PositionGamePillInsideViewport();
            PositionAndScaleTimerPopupContainer();
        }, DispatcherPriority.Loaded);
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _isClosed = true;
        _tickTimer.Stop();
        _gameFocusFallbackTimer.Stop();
        _timerPopupAnimTimer.Stop();
        _settingsSaveDebounceTimer.Stop();
        _widgetSaveDebounceTimer.Stop();
        _iconRefreshDebounceTimer.Stop();
        _hotkeyToastTimer.Stop();
        _pendingDebouncedWidgetSave = null;

        UninstallForegroundWinEventHooks();

        _gameStateDetector.StateChanged -= OnGameUiStateChanged;
        _gameStateDetector.GameBoundsChanged -= OnGameBoundsChanged;
        _gameStateDetector.Dispose();

        UnregisterControlsHotkeys();
        UnregisterCombatResetHotkey();
        _hwndSource?.RemoveHook(ControlsHotkeyWndProc);
        _hwndSource = null;

        _hotkeyRegistration?.Dispose();
        _hotkeyRegistration = null;

        CloseGamePillWindow();
        DisposeStandaloneTrayIcon();

        _client.SnapshotReceived -= OnSnapshotReceived;
        _client.HistoryUpdated -= OnCombatHistoryUpdated;
        _client.TelemetryUpdated -= OnTelemetryUpdated;
        _client.PvpUpdated -= OnPvpUpdated;
        _client.AbyssLootReceived -= OnAbyssLootReceived;
        _client.SettingsUpdated -= OnSettingsUpdated;
        _client.SettingsPushed -= OnSettingsPushed;
        _client.WidgetLayoutUpdated -= OnWidgetLayoutUpdated;
        _client.TimersUpdated -= OnTimersUpdated;
        _client.TimerPopupReceived -= OnTimerPopupReceived;
        _client.ChecklistsUpdated -= OnChecklistsUpdated;
        _client.LayoutsUpdated -= OnLayoutsUpdated;
        _client.PingUpdated -= OnPingUpdated;
        _client.CharacterUpdated -= OnCharacterUpdated;
        _client.ConnectionStatusChanged -= OnConnectionStatusChanged;
        _client.Dispose();
        _iconLoader.Dispose();
    }

    private void FitWindowToGameOrMonitor()
    {
        if (_isClosed)
        {
            return;
        }

        try
        {
            int monitorIdx = _settings.Overlay?.MonitorIndex ?? 1;
            var bounds = _gameStateDetector.GetGameMonitorBounds(this, monitorIdx);
            if (bounds.Width < 320 || bounds.Height < 240)
            {
                return;
            }

            var hwnd = new WindowInteropHelper(this).Handle;
            bool appliedPhysical = false;

            if (hwnd != IntPtr.Zero && bounds.PhysicalBounds.IsValid)
            {
                bool hasCurrentPhys = Win32Interop.TryGetWindowRectPhysical(hwnd, out var currentPhys);
                bool physChanged = !_lastAppliedPhysicalRect.IsValid
                    || !hasCurrentPhys
                    || HasSignificantPhysicalBoundsDelta(currentPhys, bounds.PhysicalBounds, BoundsChangeTolerancePx)
                    || HasSignificantPhysicalBoundsDelta(_lastAppliedPhysicalRect, bounds.PhysicalBounds, BoundsChangeTolerancePx);

                if (physChanged)
                {
                    appliedPhysical = Win32Interop.SetWindowBoundsPhysical(hwnd, bounds.PhysicalBounds);
                    if (appliedPhysical)
                    {
                        _lastAppliedPhysicalRect = bounds.PhysicalBounds;
                        if (IsLoaded)
                        {
                            SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
                            PositionControlsCardInsideViewport();
                            PositionGamePillInsideViewport();
                            PositionAndScaleTimerPopupContainer();
                        }
                        return;
                    }
                }
                else
                {
                    return;
                }
            }

            bool changed = !IsLoaded
                || Math.Abs(Left - bounds.Left) >= BoundsChangeTolerancePx
                || Math.Abs(Top - bounds.Top) >= BoundsChangeTolerancePx
                || Math.Abs(Width - bounds.Width) >= BoundsChangeTolerancePx
                || Math.Abs(Height - bounds.Height) >= BoundsChangeTolerancePx;

            if (changed)
            {
                Left = bounds.Left;
                Top = bounds.Top;
                Width = bounds.Width;
                Height = bounds.Height;

                if (IsLoaded)
                {
                    SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
                    PositionControlsCardInsideViewport();
                    PositionGamePillInsideViewport();
                    PositionAndScaleTimerPopupContainer();
                }
            }
        }
        catch
        {
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
        }
    }

    private double GetCanvasWidth() =>
        OverlayCanvas.ActualWidth > 320 ? OverlayCanvas.ActualWidth : (Width > 320 ? Width : SystemParameters.PrimaryScreenWidth);

    private double GetCanvasHeight() =>
        OverlayCanvas.ActualHeight > 240 ? OverlayCanvas.ActualHeight : (Height > 240 ? Height : SystemParameters.PrimaryScreenHeight);

    private double LogicalToCanvasX(int logicalX) =>
        logicalX * (GetCanvasWidth() / OverlayWidgetCatalog.LogicalCanvasWidth);

    private double LogicalToCanvasY(int logicalY) =>
        logicalY * (GetCanvasHeight() / OverlayWidgetCatalog.LogicalCanvasHeight);

    private int CanvasToLogicalX(double canvasX) =>
        Math.Clamp((int)Math.Round(canvasX * (OverlayWidgetCatalog.LogicalCanvasWidth / Math.Max(320.0, GetCanvasWidth()))), 0, 1920);

    private int CanvasToLogicalY(double canvasY) =>
        Math.Clamp((int)Math.Round(canvasY * (OverlayWidgetCatalog.LogicalCanvasHeight / Math.Max(240.0, GetCanvasHeight()))), 0, 1080);

    // ==================== GLOBAL HOTKEYS ====================

    private void RegisterGlobalHotkeysFromSettings(
        string? editHotkey,
        string? toggleHotkey,
        string? controlsHotkey,
        string? combatResetHotkey = null)
    {
        if (_isClosed)
        {
            return;
        }

        string normalizedEdit = string.IsNullOrWhiteSpace(editHotkey) ? "Ctrl+Shift+L" : editHotkey.Trim();
        string normalizedToggle = string.IsNullOrWhiteSpace(toggleHotkey) ? "Ctrl+Shift+O" : toggleHotkey.Trim();
        string normalizedControls = string.IsNullOrWhiteSpace(controlsHotkey) ? "Alt+E" : controlsHotkey.Trim();
        string normalizedCombatReset = string.IsNullOrWhiteSpace(combatResetHotkey) ? "Ctrl+Shift+R" : combatResetHotkey.Trim();

        bool lockOrToggleChanged = _hotkeyRegistration is null
            || !string.Equals(_registeredEditHotkeySetting, normalizedEdit, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(_registeredToggleHotkeySetting, normalizedToggle, StringComparison.OrdinalIgnoreCase);
        bool controlsChanged = !string.Equals(_registeredControlsHotkey, normalizedControls, StringComparison.OrdinalIgnoreCase)
            || (!_altERegistered && !_customControlsHotkeyRegistered);
        bool combatResetChanged = !string.Equals(_registeredCombatResetHotkey, normalizedCombatReset, StringComparison.OrdinalIgnoreCase)
            || !_combatResetHotkeyRegistered;

        if (lockOrToggleChanged || controlsChanged || combatResetChanged)
        {
            // Cleanly unregister all global hotkeys first so swapped combos never collide with stale registrations
            UnregisterControlsHotkeys();
            UnregisterCombatResetHotkey();
            _hotkeyRegistration?.Dispose();

            _hotkeyRegistration = Win32Interop.RegisterGlobalHotkeys(
                this,
                ToggleClickThroughFromHotkey,
                ToggleVisibilityFromHotkey,
                preferredLockHotkey: normalizedEdit,
                preferredVisibilityHotkey: normalizedToggle);

            _registeredEditHotkeySetting = normalizedEdit;
            _registeredToggleHotkeySetting = normalizedToggle;

            RegisterControlsHotkeys(normalizedControls);
            RegisterCombatResetHotkey(normalizedCombatReset);
        }

        string controlsLabel = string.IsNullOrWhiteSpace(_registeredControlsHotkey) ? "Alt+E" : _registeredControlsHotkey;
        string lockPart = _hotkeyRegistration?.PrimaryLockHotkey ?? normalizedEdit;
        ActiveLockHotkeyLabel = (_altERegistered || _customControlsHotkeyRegistered)
            ? $"{controlsLabel} / {lockPart}"
            : (_hotkeyRegistration?.RegisteredLockHotkeys ?? normalizedEdit);
        ActiveVisibilityHotkeyLabel = _hotkeyRegistration?.PrimaryVisibilityHotkey ?? normalizedToggle;
        ActiveCombatResetHotkeyLabel = string.IsNullOrWhiteSpace(_registeredCombatResetHotkey)
            ? normalizedCombatReset
            : _registeredCombatResetHotkey;

        UpdateDisplayedHotkeyHints();
        UpdateTrayMenuLabels();
    }

    private void RegisterControlsHotkeys(string controlsHotkey)
    {
        UnregisterControlsHotkeys();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        if (Win32Interop.TryParseHotkey(controlsHotkey, out var chord))
        {
            _registeredControlsHotkey = chord.DisplayLabel;
            if (string.Equals(chord.DisplayLabel, "Alt+E", StringComparison.OrdinalIgnoreCase))
            {
                _altERegistered = Win32Interop.RegisterHotKey(
                    hwnd,
                    HotkeyIdControlsAltE,
                    chord.Modifiers | Win32Interop.MOD_NOREPEAT,
                    chord.VirtualKey);
            }
            else
            {
                _customControlsHotkeyRegistered = Win32Interop.RegisterHotKey(
                    hwnd,
                    HotkeyIdControlsCustom,
                    chord.Modifiers | Win32Interop.MOD_NOREPEAT,
                    chord.VirtualKey);
            }

            if (_altERegistered || _customControlsHotkeyRegistered)
            {
                return;
            }
        }

        // Safe fallback to Alt+E if custom chord was invalid or busy
        _registeredControlsHotkey = "Alt+E";
        _altERegistered = Win32Interop.RegisterHotKey(
            hwnd,
            HotkeyIdControlsAltE,
            Win32Interop.MOD_ALT | Win32Interop.MOD_NOREPEAT,
            Win32Interop.VK_E);
    }

    private void UnregisterControlsHotkeys()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            if (_altERegistered)
            {
                Win32Interop.UnregisterHotKey(hwnd, HotkeyIdControlsAltE);
            }

            if (_customControlsHotkeyRegistered)
            {
                Win32Interop.UnregisterHotKey(hwnd, HotkeyIdControlsCustom);
            }
        }

        _altERegistered = false;
        _customControlsHotkeyRegistered = false;
    }

    private void RegisterCombatResetHotkey(string combatResetHotkey)
    {
        UnregisterCombatResetHotkey();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        if (Win32Interop.TryParseHotkey(combatResetHotkey, out var chord))
        {
            _registeredCombatResetHotkey = chord.DisplayLabel;
            _combatResetHotkeyRegistered = Win32Interop.RegisterHotKey(
                hwnd,
                HotkeyIdCombatReset,
                chord.Modifiers | Win32Interop.MOD_NOREPEAT,
                chord.VirtualKey);
        }
        else
        {
            _registeredCombatResetHotkey = "Ctrl+Shift+R";
        }
    }

    private void UnregisterCombatResetHotkey()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero && _combatResetHotkeyRegistered)
        {
            Win32Interop.UnregisterHotKey(hwnd, HotkeyIdCombatReset);
        }

        _combatResetHotkeyRegistered = false;
    }

    private void UpdateDisplayedHotkeyHints()
    {
        string controlsLabel = string.IsNullOrWhiteSpace(_settings.Overlay?.HotkeyControls)
            ? (_registeredControlsHotkey is { Length: > 0 } ? _registeredControlsHotkey : "Alt+E")
            : _settings.Overlay.HotkeyControls.Trim();
        string toggleLabel = string.IsNullOrWhiteSpace(ActiveVisibilityHotkeyLabel)
            ? (string.IsNullOrWhiteSpace(_settings.OverlayToggleHotkey) ? "Ctrl+Shift+O" : _settings.OverlayToggleHotkey.Trim())
            : ActiveVisibilityHotkeyLabel;
        string combatResetLabel = string.IsNullOrWhiteSpace(ActiveCombatResetHotkeyLabel)
            ? (string.IsNullOrWhiteSpace(_settings.CombatResetHotkey) ? "Ctrl+Shift+R" : _settings.CombatResetHotkey.Trim())
            : ActiveCombatResetHotkeyLabel;

        if (EditBannerText is not null)
        {
            EditBannerText.Text = $"OVERLAY EDIT MODE · Drag widgets or menu header · Drag blue corner to resize box · {controlsLabel} or Esc when done";
        }

        if (DrawerDoneButton is not null)
        {
            DrawerDoneButton.ToolTip = $"Done — Exit Edit Mode ({controlsLabel} / Esc)";
        }

        if (ShowGameButtonLabelText is not null)
        {
            ShowGameButtonLabelText.Text = $"Game button ({controlsLabel})";
        }

        if (DrawerResetCombatButton is not null)
        {
            DrawerResetCombatButton.ToolTip = $"Reset current combat encounter ({combatResetLabel})";
        }

        if (!_enableStandaloneTray && DrawerCloseOverlayButton is not null)
        {
            DrawerCloseOverlayButton.ToolTip = $"Hide overlay ({toggleLabel})";
        }

        if (_gamePillLabel is not null)
        {
            _gamePillLabel.Text = controlsLabel;
        }

        if (_gamePillBorder is not null)
        {
            _gamePillBorder.ToolTip = $"AetherLog Overlay Controls ({controlsLabel}) — Click to toggle Edit Mode, drag to move";
        }
    }

    private void TriggerCombatResetFromHotkey()
    {
        if (_isClosed)
        {
            return;
        }

        var now = DateTime.UtcNow;
        if ((now - _lastCombatResetHotkeyUtc).TotalMilliseconds < 300)
        {
            return;
        }
        _lastCombatResetHotkeyUtc = now;

        _ = _client.ResetCombatAsync();

        bool isEn = (_settings.Language ?? "de").Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
        string msg = isEn
            ? $"↻ Combat DPS Reset ({ActiveCombatResetHotkeyLabel})"
            : $"↻ Kampf-DPS zurückgesetzt ({ActiveCombatResetHotkeyLabel})";
        ShowHotkeyStatusToast(msg, Color.FromRgb(0x38, 0xBD, 0xF8));
    }

    private void ShowHotkeyStatusToast(string message, Color accentColor)
    {
        if (_isClosed || HotkeyStatusToastBorder is null || HotkeyStatusToastText is null)
        {
            return;
        }

        HotkeyStatusToastText.Text = message;
        if (HotkeyStatusToastDot is not null)
        {
            HotkeyStatusToastDot.Fill = GetFrozenBrush(accentColor);
        }
        HotkeyStatusToastBorder.BorderBrush = GetFrozenBrush(Color.FromArgb(0xCC, accentColor.R, accentColor.G, accentColor.B));
        HotkeyStatusToastBorder.BeginAnimation(OpacityProperty, null);
        HotkeyStatusToastBorder.Visibility = Visibility.Visible;
        HotkeyStatusToastBorder.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(HotkeyStatusToastBorder.Opacity, 1.0, TimeSpan.FromMilliseconds(120)));

        _hotkeyToastTimer.Stop();
        _hotkeyToastTimer.Start();
    }

    private void HideHotkeyStatusToast()
    {
        if (_isClosed || HotkeyStatusToastBorder is null)
        {
            return;
        }

        var fadeOut = new DoubleAnimation(HotkeyStatusToastBorder.Opacity, 0.0, TimeSpan.FromMilliseconds(220));
        fadeOut.Completed += (_, _) =>
        {
            if (!_hotkeyToastTimer.IsEnabled && HotkeyStatusToastBorder is not null)
            {
                HotkeyStatusToastBorder.Visibility = Visibility.Collapsed;
            }
        };
        HotkeyStatusToastBorder.BeginAnimation(OpacityProperty, fadeOut);
    }

    private IntPtr ControlsHotkeyWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Hard Win32 guarantee: in Play Mode (click-through), NEVER activate MainWindow or steal keyboard focus (1,2,3 skills) from Aion 2!
        if (msg == Win32Interop.WM_MOUSEACTIVATE && (_isClickThrough || _isOverlayDisabledByUser))
        {
            handled = true;
            return new IntPtr(Win32Interop.MA_NOACTIVATE);
        }

        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == HotkeyIdControlsAltE || id == HotkeyIdControlsCustom)
            {
                Dispatcher.BeginInvoke(ToggleControlsFromHotkeyOrPill);
                handled = true;
            }
            else if (id == HotkeyIdCombatReset)
            {
                Dispatcher.BeginInvoke(TriggerCombatResetFromHotkey);
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_isClosed || _isClickThrough)
        {
            return;
        }

        // Ignore brief focus handoff right after unlocking edit mode
        if ((DateTime.UtcNow - _unlockedEditModeAtUtc).TotalMilliseconds < 450)
        {
            return;
        }

        // Clicking back into Aion 2 or Alt+Tabbing automatically re-locks Edit Mode so 1,2,3 keybinds NEVER get blocked!
        SetClickThroughAndPersist(true, openDrawerOnUnlock: false);
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_isClickThrough)
        {
            if (_inlineWidgetPopover is not null)
            {
                CloseInlineWidgetPopover();
                e.Handled = true;
                return;
            }

            SetClickThroughAndPersist(true, openDrawerOnUnlock: false);
            e.Handled = true;
        }
    }

    private void EditBackdropLayer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_inlineWidgetPopover is not null)
        {
            CloseInlineWidgetPopover();
            e.Handled = true;
        }
    }

    // ==================== FLOATING "Alt+E" GAME PILL WINDOW ====================

    private void EnsureGamePillWindow()
    {
        if (_isClosed || _gamePillWindow is not null)
        {
            return;
        }

        _gamePillDot = new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = GetFrozenBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        _gamePillLabel = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(_settings.Overlay?.HotkeyControls) ? "Alt+E" : _settings.Overlay.HotkeyControls,
            Foreground = GetFrozenBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
            FontFamily = MonoFont,
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };

        var stack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        stack.Children.Add(_gamePillDot);
        stack.Children.Add(_gamePillLabel);

        _gamePillBorder = new Border
        {
            Background = GetFrozenBrush(Color.FromArgb(0xDC, 0x0A, 0x0E, 0x19)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0xB0, 0x38, 0xBD, 0xF8)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(10, 4, 10, 4),
            Cursor = Cursors.Hand,
            Child = stack,
            ToolTip = "AetherLog Overlay Controls (Alt+E) — Click to toggle Edit Mode, drag to move"
        };

        _gamePillWindow = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            Content = _gamePillBorder,
            Left = Left + Math.Max(40, Width - 104),
            Top = Top + 74
        };

        _gamePillWindow.SourceInitialized += (_, _) =>
        {
            var pillHwnd = new WindowInteropHelper(_gamePillWindow).Handle;
            Win32Interop.SetNonActivatingToolWindow(pillHwnd);
            var pillSource = HwndSource.FromHwnd(pillHwnd);
            pillSource?.AddHook((IntPtr _, int msg, IntPtr _, IntPtr _, ref bool handled) =>
            {
                if (msg == Win32Interop.WM_MOUSEACTIVATE)
                {
                    handled = true;
                    return new IntPtr(Win32Interop.MA_NOACTIVATE);
                }
                return IntPtr.Zero;
            });
        };

        _gamePillBorder.MouseLeftButtonDown += (_, e) =>
        {
            _pillDragging = true;
            _pillMoved = false;
            _pillMouseStartScreen = _gamePillWindow.PointToScreen(e.GetPosition(_gamePillWindow));
            _pillWindowStartPos = new Point(_gamePillWindow.Left, _gamePillWindow.Top);
            _gamePillBorder.CaptureMouse();
            e.Handled = true;
        };

        _gamePillBorder.MouseMove += (_, e) =>
        {
            if (!_pillDragging || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var currentScreen = _gamePillWindow.PointToScreen(e.GetPosition(_gamePillWindow));
            var dpi = VisualTreeHelper.GetDpi(_gamePillWindow);
            double dx = (currentScreen.X - _pillMouseStartScreen.X) / (dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0);
            double dy = (currentScreen.Y - _pillMouseStartScreen.Y) / (dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0);

            if (Math.Abs(dx) > 5 || Math.Abs(dy) > 5)
            {
                _pillMoved = true;
            }

            if (_pillMoved)
            {
                double pillW = _gamePillWindow.ActualWidth > 20 ? _gamePillWindow.ActualWidth : 78;
                double pillH = _gamePillWindow.ActualHeight > 16 ? _gamePillWindow.ActualHeight : 28;
                double hostW = GetCanvasWidth();
                double hostH = GetCanvasHeight();
                double vMinX = SystemParameters.VirtualScreenLeft + 4;
                double vMaxX = SystemParameters.VirtualScreenLeft + Math.Max(4, SystemParameters.VirtualScreenWidth - pillW - 4);
                double vMinY = SystemParameters.VirtualScreenTop + 4;
                double vMaxY = SystemParameters.VirtualScreenTop + Math.Max(4, SystemParameters.VirtualScreenHeight - pillH - 4);
                double minX = Math.Clamp(Left + 4, vMinX, vMaxX);
                double maxX = Math.Clamp(Left + Math.Max(4, hostW - pillW - 4), minX, vMaxX);
                double minY = Math.Clamp(Top + 4, vMinY, vMaxY);
                double maxY = Math.Clamp(Top + Math.Max(4, hostH - pillH - 4), minY, vMaxY);
                _gamePillWindow.Left = Math.Clamp(_pillWindowStartPos.X + dx, minX, maxX);
                _gamePillWindow.Top = Math.Clamp(_pillWindowStartPos.Y + dy, minY, maxY);
            }
        };

        _gamePillBorder.LostMouseCapture += (_, _) =>
        {
            _pillDragging = false;
        };

        _gamePillBorder.MouseLeftButtonUp += (_, e) =>
        {
            if (!_pillDragging)
            {
                return;
            }

            _pillDragging = false;
            _gamePillBorder.ReleaseMouseCapture();

            if (!_pillMoved)
            {
                ToggleControlsFromHotkeyOrPill();
            }

            e.Handled = true;
        };
    }

    private void PositionGamePillInsideViewport()
    {
        if (_gamePillWindow is null)
        {
            return;
        }

        double pillW = _gamePillWindow.ActualWidth > 20 ? _gamePillWindow.ActualWidth : 78;
        double pillH = _gamePillWindow.ActualHeight > 16 ? _gamePillWindow.ActualHeight : 28;
        double hostW = GetCanvasWidth();
        double hostH = GetCanvasHeight();

        double vMinX = SystemParameters.VirtualScreenLeft + 4;
        double vMaxX = SystemParameters.VirtualScreenLeft + Math.Max(4, SystemParameters.VirtualScreenWidth - pillW - 4);
        double vMinY = SystemParameters.VirtualScreenTop + 4;
        double vMaxY = SystemParameters.VirtualScreenTop + Math.Max(4, SystemParameters.VirtualScreenHeight - pillH - 4);

        double minX = Math.Clamp(Left + 4, vMinX, vMaxX);
        double maxX = Math.Clamp(Left + Math.Max(4, hostW - pillW - 4), minX, vMaxX);
        double minY = Math.Clamp(Top + 4, vMinY, vMaxY);
        double maxY = Math.Clamp(Top + Math.Max(4, hostH - pillH - 4), minY, vMaxY);

        if (_gamePillWindow.Left < minX || _gamePillWindow.Left > maxX)
        {
            _gamePillWindow.Left = Math.Clamp(Left + hostW - pillW - 24, minX, maxX);
        }

        if (_gamePillWindow.Top < minY || _gamePillWindow.Top > maxY)
        {
            _gamePillWindow.Top = Math.Clamp(Top + 74, minY, maxY);
        }
    }

    private void UpdateGamePillVisibility()
    {
        if (_isClosed)
        {
            return;
        }

        bool suppressForMinimizedGame = _isClickThrough
            && _gameStateDetector.IsAion2Minimized
            && !string.Equals(_settings.Overlay?.AutoHideMode, "off", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(_latestSnapshot.Mode, "simulator", StringComparison.OrdinalIgnoreCase);

        bool shouldShow = !_isOverlayDisabledByUser
            && !_hiddenByGameFocus
            && (_settings.Overlay?.Enabled ?? true)
            && (_settings.Overlay?.ShowGameButton ?? true)
            && Visibility == Visibility.Visible
            && IsLoaded
            && !suppressForMinimizedGame;

        if (shouldShow)
        {
            EnsureGamePillWindow();
            if (_gamePillWindow is not null)
            {
                if (_gamePillLabel is not null)
                {
                    string pillText = string.IsNullOrWhiteSpace(_settings.Overlay?.HotkeyControls)
                        ? "Alt+E"
                        : _settings.Overlay.HotkeyControls;
                    if (!string.Equals(_gamePillLabel.Text, pillText, StringComparison.Ordinal))
                    {
                        _gamePillLabel.Text = pillText;
                    }
                }

                if (_gamePillBorder is not null)
                {
                    var pillBorderBrush = GetFrozenBrush(_isSettingsDrawerOpen
                        ? Color.FromRgb(0x4A, 0xDE, 0x80)
                        : Color.FromArgb(0xB8, 0x38, 0xBD, 0xF8));
                    if (!ReferenceEquals(_gamePillBorder.BorderBrush, pillBorderBrush))
                    {
                        _gamePillBorder.BorderBrush = pillBorderBrush;
                    }
                }

                if (_gamePillDot is not null)
                {
                    var pillDotBrush = GetFrozenBrush(_isSettingsDrawerOpen
                        ? Color.FromRgb(0x4A, 0xDE, 0x80)
                        : Color.FromRgb(0x38, 0xBD, 0xF8));
                    if (!ReferenceEquals(_gamePillDot.Fill, pillDotBrush))
                    {
                        _gamePillDot.Fill = pillDotBrush;
                    }
                }

                PositionGamePillInsideViewport();
                if (!_gamePillWindow.IsVisible)
                {
                    _gamePillWindow.Show();
                }

                bool desiredPillTopmost = _settings.Overlay?.AlwaysOnTop ?? true;
                if (_gamePillWindow.Topmost != desiredPillTopmost)
                {
                    _gamePillWindow.Topmost = desiredPillTopmost;
                }
            }
        }
        else
        {
            HideGamePill();
        }
    }

    private void HideGamePill()
    {
        if (_gamePillWindow is not null && _gamePillWindow.IsVisible)
        {
            _gamePillWindow.Hide();
        }
    }

    private void CloseGamePillWindow()
    {
        if (_gamePillWindow is not null)
        {
            try { _gamePillWindow.Close(); } catch { }
            _gamePillWindow = null;
            _gamePillBorder = null;
            _gamePillDot = null;
            _gamePillLabel = null;
            _lastAppliedPillOpacity = double.NaN;
        }
    }

    // ==================== STANDALONE TRAY ICON ====================

    private void InitializeStandaloneTrayIcon()
    {
        if (_trayIcon is not null)
        {
            return;
        }

        var menu = new WinForms.ContextMenuStrip();
        _trayControlsItem = new WinForms.ToolStripMenuItem("Overlay Controls (Alt+E)", null, (_, _) => ToggleControlsDrawerExternal());
        _trayLockItem = new WinForms.ToolStripMenuItem("Overlay sperren", null, (_, _) => SetClickThroughExternal(!_isClickThrough));
        _trayVisibilityItem = new WinForms.ToolStripMenuItem("Overlay ausblenden", null, (_, _) => ToggleVisibilityExternal());
        var resetPosItem = new WinForms.ToolStripMenuItem("Position zurücksetzen", null, (_, _) => ResetPositionExternal());
        var exitItem = new WinForms.ToolStripMenuItem("Beenden", null, (_, _) => Dispatcher.BeginInvoke(Close));

        menu.Items.Add(_trayControlsItem);
        menu.Items.Add(_trayLockItem);
        menu.Items.Add(_trayVisibilityItem);
        menu.Items.Add(resetPosItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        (_trayBadgeIcon, _trayBadgeIconHandle) = CreateBadgeTrayIcon();

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = _trayBadgeIcon,
            Text = "AetherLog v7.21 HUD (Alt+E für Controls)",
            ContextMenuStrip = menu,
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(ToggleControlsFromHotkeyOrPill);
        UpdateTrayMenuLabels();
    }

    private void UpdateTrayMenuLabels()
    {
        if (_trayIcon is null)
        {
            return;
        }

        string controlsLabel = string.IsNullOrWhiteSpace(_registeredControlsHotkey) ? "Alt+E" : _registeredControlsHotkey;
        string trayTip = $"AetherLog v7.21 HUD ({controlsLabel} für Controls)";
        _trayIcon.Text = trayTip.Length <= 63 ? trayTip : trayTip[..63];

        if (_trayControlsItem is not null)
        {
            _trayControlsItem.Text = $"Overlay Controls ({controlsLabel})";
        }

        if (_trayLockItem is not null)
        {
            _trayLockItem.Text = _isClickThrough
                ? $"Overlay entsperren ({ActiveLockHotkeyLabel})"
                : $"Overlay sperren ({ActiveLockHotkeyLabel})";
            _trayLockItem.Checked = _isClickThrough;
        }

        if (_trayVisibilityItem is not null)
        {
            bool isEffectivelyVisible = !_isOverlayDisabledByUser && (_settings.Overlay?.Enabled ?? true);
            _trayVisibilityItem.Text = isEffectivelyVisible
                ? $"Overlay ausblenden ({ActiveVisibilityHotkeyLabel})"
                : $"Overlay anzeigen ({ActiveVisibilityHotkeyLabel})";
        }
    }

    private void DisposeStandaloneTrayIcon()
    {
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.ContextMenuStrip?.Dispose();
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _trayControlsItem = null;
        _trayLockItem = null;
        _trayVisibilityItem = null;

        if (_trayBadgeIcon is not null)
        {
            _trayBadgeIcon.Dispose();
            _trayBadgeIcon = null;
        }

        if (_trayBadgeIconHandle != IntPtr.Zero)
        {
            Win32Interop.DestroyIcon(_trayBadgeIconHandle);
            _trayBadgeIconHandle = IntPtr.Zero;
        }
    }

    private static (Drawing.Icon Icon, IntPtr Handle) CreateBadgeTrayIcon()
    {
        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Drawing.Color.Transparent);

            using var bgBrush = new Drawing2D.LinearGradientBrush(
                new Drawing.Rectangle(1, 1, 30, 30),
                Drawing.Color.FromArgb(255, 12, 22, 44),
                Drawing.Color.FromArgb(255, 14, 165, 233),
                45f);
            using var borderPen = new Drawing.Pen(Drawing.Color.FromArgb(255, 125, 211, 252), 2f);

            g.FillEllipse(bgBrush, 1, 1, 29, 29);
            g.DrawEllipse(borderPen, 1.5f, 1.5f, 28f, 28f);

            using var font = new Drawing.Font("Segoe UI", 11.5f, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel);
            using var textBrush = new Drawing.SolidBrush(Drawing.Color.White);
            using var sf = new Drawing.StringFormat
            {
                Alignment = Drawing.StringAlignment.Center,
                LineAlignment = Drawing.StringAlignment.Center
            };
            g.DrawString("A2", font, textBrush, new Drawing.RectangleF(0, 1, 32, 31), sf);
        }

        IntPtr hIcon = bmp.GetHicon();
        var icon = Drawing.Icon.FromHandle(hIcon);
        return (icon, hIcon);
    }

    // ==================== STRICT GAME-ONLY FOREGROUND HOOK & AUTO-HIDE (v7.21) ====================

    private void InstallForegroundWinEventHooks()
    {
        if (_foregroundWinEventHook != IntPtr.Zero || _minimizeWinEventHook != IntPtr.Zero)
        {
            return;
        }

        // Keep delegate rooted in an instance field for the entire lifetime of MainWindow so GC NEVER collects it!
        _winEventDelegate = OnWinEventCallback;
        _foregroundWinEventHook = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND,
            EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            WINEVENT_OUTOFCONTEXT);
        _minimizeWinEventHook = SetWinEventHook(
            EVENT_SYSTEM_MINIMIZESTART,
            EVENT_SYSTEM_MINIMIZEEND,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            WINEVENT_OUTOFCONTEXT);
    }

    private void UninstallForegroundWinEventHooks()
    {
        if (_foregroundWinEventHook != IntPtr.Zero)
        {
            UnhookWinEvent(_foregroundWinEventHook);
            _foregroundWinEventHook = IntPtr.Zero;
        }

        if (_minimizeWinEventHook != IntPtr.Zero)
        {
            UnhookWinEvent(_minimizeWinEventHook);
            _minimizeWinEventHook = IntPtr.Zero;
        }

        _winEventDelegate = null;
    }

    private void OnWinEventCallback(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (_isClosed)
        {
            return;
        }

        // Invalidate short-lived foreground cache so Alt-Tab & minimize transitions evaluate with 0ms lag
        _cachedFgTickMs = 0;

        IntPtr targetHwnd = eventType == EVENT_SYSTEM_FOREGROUND && hwnd != IntPtr.Zero
            ? hwnd
            : GetForegroundWindow();

        if (Dispatcher.CheckAccess())
        {
            EvaluateGameFocusVisibility(targetHwnd);
        }
        else
        {
            Dispatcher.BeginInvoke(() => EvaluateGameFocusVisibility(targetHwnd), DispatcherPriority.Send);
        }
    }

    private void EvaluateGameFocusVisibility(IntPtr? eventHwnd = null, bool force = false)
    {
        if (_isClosed)
        {
            return;
        }

        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        var hwnd = new WindowInteropHelper(this).Handle;

        if (_isOverlayDisabledByUser || !ov.Enabled)
        {
            if (_hiddenByGameFocus)
            {
                _hiddenByGameFocus = false;
                GameFocusHiddenChanged?.Invoke(false);
            }
            if (hwnd != IntPtr.Zero && Win32Interop.IsWindowVisible(hwnd))
            {
                ShowWindow(hwnd, SW_HIDE);
            }
            return;
        }

        bool onlyShowInGame = ov.OnlyShowInGame;
        bool isEditMode = !_isClickThrough || _isSettingsDrawerOpen;
        bool isLiveSimActive = string.Equals(_latestSnapshot.Mode, "simulator", StringComparison.OrdinalIgnoreCase)
            && _latestSnapshot.Active;

        IntPtr fgHwnd = eventHwnd is { } explicitHwnd && explicitHwnd != IntPtr.Zero
            ? explicitHwnd
            : GetForegroundWindow();

        bool isOwnForeground = IsOwnProcessInForeground();
        bool isGameForeground = IsAion2ForegroundWindow(fgHwnd);

        // Allow visibility when: Game-Only is OFF, OR Edit Mode is open, OR Aion 2 is focused, OR Live-Sim preview while AetherLog is focused
        bool shouldAllowVisible = !onlyShowInGame
            || isEditMode
            || isGameForeground
            || (isLiveSimActive && isOwnForeground);

        bool shouldHideForFocus = !shouldAllowVisible;
        bool stateChanged = shouldHideForFocus != _hiddenByGameFocus;

        if (shouldHideForFocus)
        {
            _hiddenByGameFocus = true;

            // Temporarily hide without touching ov.Enabled or persisting Enabled=false!
            OverlayCanvas.BeginAnimation(UIElement.OpacityProperty, null);
            if (OverlayCanvas.Visibility != Visibility.Collapsed)
            {
                OverlayCanvas.Visibility = Visibility.Collapsed;
            }
            OverlayCanvas.Opacity = 0.0;
            _lastAppliedCanvasVisibility = Visibility.Collapsed;
            _lastAppliedCanvasOpacity = 0.0;

            if (TimerPopupContainer.Visibility != Visibility.Collapsed)
            {
                TimerPopupContainer.Visibility = Visibility.Collapsed;
            }
            if (TimerPopupToastHost.Visibility != Visibility.Collapsed)
            {
                TimerPopupToastHost.Visibility = Visibility.Collapsed;
            }
            _timerPopupAnimTimer.Stop();
            HideGamePill();

            if (hwnd != IntPtr.Zero && Win32Interop.IsWindowVisible(hwnd))
            {
                ShowWindow(hwnd, SW_HIDE);
            }

            if (stateChanged)
            {
                GameFocusHiddenChanged?.Invoke(true);
            }
            return;
        }

        // Tabbed back into Aion 2 (or Edit Mode / Game-Only OFF): show instantly with zero focus steal & zero flicker!
        if (stateChanged || force || (hwnd != IntPtr.Zero && !Win32Interop.IsWindowVisible(hwnd)))
        {
            _hiddenByGameFocus = false;
            RootHostGrid.IsHitTestVisible = true;

            if (Visibility != Visibility.Visible)
            {
                Show();
            }

            if (hwnd != IntPtr.Zero)
            {
                Win32Interop.SetClickThrough(hwnd, _isClickThrough, force: true);
                if (!Win32Interop.IsWindowVisible(hwnd))
                {
                    ShowWindow(hwnd, SW_SHOWNOACTIVATE);
                }
                if (ov.AlwaysOnTop)
                {
                    SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
            }

            if (_initialRenderReady)
            {
                FitWindowToGameOrMonitor();
                UpdateAutoHideVisualState(animate: false);
                UpdateGamePillVisibility();
                SyncTimerPopupHostVisibility();
                RenderAllEnabledWidgets(force: true);
            }

            if (stateChanged)
            {
                GameFocusHiddenChanged?.Invoke(false);
            }
        }
    }

    // ==================== GAME UI AUTO-HIDE / AUTO-FADE ====================

    private static bool HasSignificantPhysicalBoundsDelta(PhysicalRect a, PhysicalRect b, int thresholdPx)
    {
        if (!a.IsValid || !b.IsValid)
        {
            return a != b;
        }

        return Math.Abs(a.Left - b.Left) >= thresholdPx
            || Math.Abs(a.Top - b.Top) >= thresholdPx
            || Math.Abs(a.Width - b.Width) >= thresholdPx
            || Math.Abs(a.Height - b.Height) >= thresholdPx;
    }

    private void OnGameUiStateChanged(GameUiState state)
    {
        _currentGameUiState = state;
        bool minimizedNow = _gameStateDetector.IsAion2Minimized;
        bool minimizedChanged = minimizedNow != _lastDetectedMinimized;
        _lastDetectedMinimized = minimizedNow;

        if (_isSettingsDrawerOpen)
        {
            UpdateGameStatePill(state);
        }

        string autoHideMode = OverlayWidgetCatalog.NormalizeAutoHideMode(_settings.Overlay?.AutoHideMode);
        if (autoHideMode == "off")
        {
            return;
        }

        if (autoHideMode == "minimized" && !minimizedChanged)
        {
            return;
        }

        UpdateAutoHideVisualState(animate: autoHideMode == "fade");
    }

    private void UpdateGameStatePill(GameUiState state)
    {
        switch (state)
        {
            case GameUiState.InGameCombat:
                GameStatePillText.Text = "COMBAT";
                GameStatePillText.Foreground = GetFrozenBrush(Color.FromRgb(0x4A, 0xDE, 0x80));
                GameStatePill.Background = GetFrozenBrush(Color.FromArgb(0x22, 0x4A, 0xDE, 0x80));
                GameStatePill.BorderBrush = GetFrozenBrush(Color.FromArgb(0x55, 0x4A, 0xDE, 0x80));
                break;
            case GameUiState.InGameMenuOrInventory:
                GameStatePillText.Text = "MENU/INV";
                GameStatePillText.Foreground = GetFrozenBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                GameStatePill.Background = GetFrozenBrush(Color.FromArgb(0x24, 0xF5, 0x9E, 0x0B));
                GameStatePill.BorderBrush = GetFrozenBrush(Color.FromArgb(0x55, 0xF5, 0x9E, 0x0B));
                break;
            default:
                bool gameRunning = _gameStateDetector.IsAion2Running;
                GameStatePillText.Text = gameRunning ? (_gameStateDetector.IsAion2Minimized ? "MINIMIZED" : "AION2 BG") : "PREVIEW";
                GameStatePillText.Foreground = GetFrozenBrush(Color.FromRgb(0x7D, 0xD3, 0xFC));
                GameStatePill.Background = GetFrozenBrush(Color.FromArgb(0x1E, 0x38, 0xBD, 0xF8));
                GameStatePill.BorderBrush = GetFrozenBrush(Color.FromArgb(0x44, 0x38, 0xBD, 0xF8));
                break;
        }
    }

    private void UpdateAutoHideVisualState(bool animate)
    {
        if (!_initialRenderReady)
        {
            return;
        }

        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        if (_isOverlayDisabledByUser || _hiddenByGameFocus || !ov.Enabled || Visibility != Visibility.Visible)
        {
            if (OverlayCanvas.Visibility != Visibility.Collapsed)
            {
                OverlayCanvas.Visibility = Visibility.Collapsed;
                OverlayCanvas.Opacity = 0.0;
                _lastAppliedCanvasVisibility = Visibility.Collapsed;
                _lastAppliedCanvasOpacity = 0.0;
            }
            if (TimerPopupContainer.Visibility != Visibility.Collapsed)
            {
                TimerPopupContainer.Visibility = Visibility.Collapsed;
            }
            if (TimerPopupToastHost.Visibility != Visibility.Collapsed)
            {
                TimerPopupToastHost.Visibility = Visibility.Collapsed;
            }
            return;
        }

        double configuredOpacity = Math.Clamp(ov.Opacity, 0.25, 1.0);
        string autoHideMode = OverlayWidgetCatalog.NormalizeAutoHideMode(ov.AutoHideMode);

        bool isEditMode = !_isClickThrough;
        bool isSimulator = string.Equals(_latestSnapshot.Mode, "simulator", StringComparison.OrdinalIgnoreCase);

        bool ownProcessFocused = _gameStateDetector.IsOwnProcessFocused || IsOwnProcessInForeground();
        bool menuOpen = _currentGameUiState == GameUiState.InGameMenuOrInventory;
        bool gameMinimized = _gameStateDetector.IsAion2Minimized;
        bool gameBg = _gameStateDetector.IsAion2Running
            && _currentGameUiState == GameUiState.NotFocused
            && !ownProcessFocused;

        bool shouldSuppress = false;
        bool shouldFullHide = false;

        if (!isEditMode && !isSimulator && autoHideMode != "off")
        {
            if (autoHideMode == "minimized")
            {
                shouldSuppress = gameMinimized;
                shouldFullHide = gameMinimized;
            }
            else
            {
                shouldSuppress = gameMinimized || menuOpen || gameBg;
                shouldFullHide = shouldSuppress && (autoHideMode == "hide" || gameMinimized);
            }
        }

        Visibility targetVis;
        double targetOpacity;
        double targetPillOpacity;
        bool hidePill = false;

        if (shouldFullHide)
        {
            targetVis = Visibility.Hidden;
            targetOpacity = 0.0;
            hidePill = gameMinimized;
            targetPillOpacity = 0.30;
        }
        else if (shouldSuppress)
        {
            targetVis = Visibility.Visible;
            targetOpacity = Math.Clamp(ov.MenuFadeOpacity, 0.05, Math.Min(0.65, configuredOpacity));
            targetPillOpacity = Math.Max(0.40, targetOpacity);
        }
        else
        {
            targetVis = Visibility.Visible;
            targetOpacity = 1.0;
            targetPillOpacity = 0.96;
        }

        bool wasHidden = OverlayCanvas.Visibility != Visibility.Visible
            || (_lastAppliedCanvasVisibility.HasValue && _lastAppliedCanvasVisibility.Value != Visibility.Visible);
        bool visChanged = !_lastAppliedCanvasVisibility.HasValue
            || _lastAppliedCanvasVisibility.Value != targetVis
            || OverlayCanvas.Visibility != targetVis;
        bool opacityChanged = double.IsNaN(_lastAppliedCanvasOpacity)
            || Math.Abs(_lastAppliedCanvasOpacity - targetOpacity) >= 0.01;

        if (visChanged)
        {
            OverlayCanvas.Visibility = targetVis;
            _lastAppliedCanvasVisibility = targetVis;
        }

        SyncTimerPopupHostVisibility();

        if (opacityChanged)
        {
            _lastAppliedCanvasOpacity = targetOpacity;
            if (targetVis == Visibility.Hidden || !animate)
            {
                OverlayCanvas.BeginAnimation(UIElement.OpacityProperty, null);
                OverlayCanvas.Opacity = targetOpacity;
            }
            else
            {
                var anim = new DoubleAnimation
                {
                    To = targetOpacity,
                    Duration = TimeSpan.FromMilliseconds(shouldSuppress ? 180 : 150),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                OverlayCanvas.BeginAnimation(UIElement.OpacityProperty, anim);
            }
        }

        if (hidePill)
        {
            HideGamePill();
        }
        else
        {
            if (!shouldSuppress && (_gamePillWindow is null || !_gamePillWindow.IsVisible))
            {
                UpdateGamePillVisibility();
            }

            if (_gamePillWindow is not null)
            {
                if (double.IsNaN(_lastAppliedPillOpacity)
                    || Math.Abs(_lastAppliedPillOpacity - targetPillOpacity) >= 0.01
                    || Math.Abs(_gamePillWindow.Opacity - targetPillOpacity) >= 0.01)
                {
                    _gamePillWindow.Opacity = targetPillOpacity;
                    _lastAppliedPillOpacity = targetPillOpacity;
                }
            }
        }

        if (wasHidden && targetVis == Visibility.Visible)
        {
            RenderAllEnabledWidgets(force: true);
        }
    }

    // ==================== FLOATING DRAGGABLE & COLLAPSIBLE CONTROLS CARD (Alt+E) ====================

    private void PositionControlsCardInsideViewport()
    {
        double canvasW = GetCanvasWidth();
        double canvasH = GetCanvasHeight();

        // Keep card + scrollable body dynamically bounded inside high-DPI / small windowed game viewports
        double dynamicMaxH = Math.Max(180, Math.Min(520, canvasH - 16));
        ControlsDrawerBorder.MaxHeight = dynamicMaxH;
        ControlsScrollBody.MaxHeight = Math.Max(72, dynamicMaxH - 112);

        double cardW = ControlsDrawerBorder.ActualWidth > 100 ? ControlsDrawerBorder.ActualWidth : ControlsDrawerBorder.Width;
        if (double.IsNaN(cardW) || cardW < 100) cardW = 264;
        double cardH = _isControlsCollapsed
            ? 36
            : (ControlsDrawerBorder.ActualHeight > 36 ? Math.Min(ControlsDrawerBorder.ActualHeight, dynamicMaxH) : Math.Min(480, dynamicMaxH));

        double maxLeft = Math.Max(4, canvasW - cardW - 4);
        double maxTop = Math.Max(4, canvasH - cardH - 4);

        if (!_controlsMenuHasCustomPos)
        {
            Canvas.SetLeft(ControlsDrawerBorder, Math.Clamp(canvasW - cardW - 16, 4, maxLeft));
            Canvas.SetTop(ControlsDrawerBorder, Math.Clamp(56, 4, maxTop));
        }
        else
        {
            double curLeft = Canvas.GetLeft(ControlsDrawerBorder);
            double curTop = Canvas.GetTop(ControlsDrawerBorder);
            if (double.IsNaN(curLeft)) curLeft = canvasW - cardW - 16;
            if (double.IsNaN(curTop)) curTop = 56;
            Canvas.SetLeft(ControlsDrawerBorder, Math.Clamp(curLeft, 4, maxLeft));
            Canvas.SetTop(ControlsDrawerBorder, Math.Clamp(curTop, 4, maxTop));
        }

        Panel.SetZIndex(ControlsDrawerBorder, 100000);
    }

    private void ControlsDragThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        _isDraggingControlsMenu = true;
        _controlsDragStartCanvasPt = Mouse.GetPosition(OverlayCanvas);
        double curLeft = Canvas.GetLeft(ControlsDrawerBorder);
        double curTop = Canvas.GetTop(ControlsDrawerBorder);
        _controlsDragStartLeft = double.IsNaN(curLeft) ? Math.Max(4, GetCanvasWidth() - 280) : curLeft;
        _controlsDragStartTop = double.IsNaN(curTop) ? 56 : curTop;
        Panel.SetZIndex(ControlsDrawerBorder, 100000);
    }

    private void ControlsDragThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (!_isDraggingControlsMenu)
        {
            return;
        }

        var curPt = Mouse.GetPosition(OverlayCanvas);
        double cardW = ControlsDrawerBorder.ActualWidth > 100 ? ControlsDrawerBorder.ActualWidth : 264;
        double cardH = ControlsDrawerBorder.ActualHeight > 30 ? ControlsDrawerBorder.ActualHeight : (_isControlsCollapsed ? 36 : 480);

        double maxLeft = Math.Max(4, GetCanvasWidth() - cardW - 4);
        double maxTop = Math.Max(4, GetCanvasHeight() - cardH - 4);

        double nextLeft = Math.Clamp(_controlsDragStartLeft + (curPt.X - _controlsDragStartCanvasPt.X), 4, maxLeft);
        double nextTop = Math.Clamp(_controlsDragStartTop + (curPt.Y - _controlsDragStartCanvasPt.Y), 4, maxTop);

        Canvas.SetLeft(ControlsDrawerBorder, nextLeft);
        Canvas.SetTop(ControlsDrawerBorder, nextTop);
        _controlsMenuHasCustomPos = true;
    }

    private void ControlsDragThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _isDraggingControlsMenu = false;
    }

    private void ControlsCollapseButton_Click(object sender, RoutedEventArgs e)
    {
        _isControlsCollapsed = !_isControlsCollapsed;
        ApplyControlsCollapsedState();
    }

    private void ApplyControlsCollapsedState()
    {
        var bodyVis = _isControlsCollapsed ? Visibility.Collapsed : Visibility.Visible;
        ControlsTabStrip.Visibility = bodyVis;
        ControlsScrollBody.Visibility = bodyVis;
        ControlsFooterBorder.Visibility = bodyVis;
        ControlsHeaderBorder.BorderThickness = _isControlsCollapsed ? new Thickness(0) : new Thickness(0, 0, 0, 1);
        ControlsHeaderBorder.CornerRadius = _isControlsCollapsed ? new CornerRadius(12) : new CornerRadius(12, 12, 0, 0);
        ControlsCollapseButton.Content = _isControlsCollapsed ? "▸" : "▾";
        ControlsCollapseButton.ToolTip = _isControlsCollapsed ? "Expand Overlay Controls" : "Collapse to 264×36 bar";

        if (!_isControlsCollapsed)
        {
            ControlsDrawerBorder.UpdateLayout();
            PositionControlsCardInsideViewport();
            Dispatcher.BeginInvoke(PositionControlsCardInsideViewport, DispatcherPriority.Render);
        }
    }

    private void ControlsTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tab)
        {
            SetActiveControlsTab(tab);
        }
    }

    private void SetActiveControlsTab(string tab)
    {
        string norm = (tab ?? "widgets").Trim().ToLowerInvariant();
        _activeControlsTab = norm is "timers" or "global" ? norm : "widgets";
        bool isWidgets = _activeControlsTab == "widgets";
        bool isTimers = _activeControlsTab == "timers";
        bool isGlobal = _activeControlsTab == "global";

        WidgetsTabContent.Visibility = isWidgets ? Visibility.Visible : Visibility.Collapsed;
        TimersTabContent.Visibility = isTimers ? Visibility.Visible : Visibility.Collapsed;
        GlobalTabContent.Visibility = isGlobal ? Visibility.Visible : Visibility.Collapsed;

        StyleControlsTabButton(TabWidgetsBtn, isWidgets);
        StyleControlsTabButton(TabTimersBtn, isTimers);
        StyleControlsTabButton(TabGlobalBtn, isGlobal);
        ControlsScrollBody.ScrollToTop();
    }

    private static void StyleControlsTabButton(Button btn, bool active)
    {
        btn.Background = GetFrozenBrush(active
            ? Color.FromArgb(0x36, 0x0E, 0xA5, 0xE9)
            : Color.FromArgb(0x12, 0x94, 0xA3, 0xB8));
        btn.BorderBrush = GetFrozenBrush(active
            ? Color.FromArgb(0xBB, 0x38, 0xBD, 0xF8)
            : Color.FromArgb(0x1E, 0x94, 0xA3, 0xB8));
        btn.Foreground = GetFrozenBrush(active
            ? Color.FromRgb(0xF8, 0xFA, 0xFC)
            : Color.FromRgb(0x94, 0xA3, 0xB8));
    }

    // ==================== CLEAN 35-WIDGET RESPONSIVE BOX HOST ENGINE (ZERO SCALETRANSFORM SHRINKING!) ====================

    private static Thickness GetResponsiveCardPadding(int width, int height)
    {
        if (height < 56) return new Thickness(6, 3, 6, 3);
        if (width < 260) return new Thickness(6, 5, 6, 5);
        return new Thickness(9, 7, 9, 7);
    }

    private WidgetHost GetOrCreateWidgetHost(WidgetDefinition def)
    {
        if (_widgetHosts.TryGetValue(def.Id, out var existing))
        {
            return existing;
        }

        var bodyHost = new Grid { ClipToBounds = true };
        // True responsive box: Width = widget.W, Height = widget.H (text stays crisp & readable!)
        // Zero DropShadowEffect on fullscreen layered HWND -> zero software shader flicker/lag!
        var cardSurface = new Border
        {
            Width = def.DefaultW,
            Height = def.DefaultH,
            Background = GetFrozenBrush(Color.FromArgb(0xE6, 0x0B, 0x0F, 0x1A)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0x88, 0x38, 0xBD, 0xF8)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = GetResponsiveCardPadding(def.DefaultW, def.DefaultH),
            ClipToBounds = true,
            Child = bodyHost
        };

        // Edit-Mode Highlight Frame + 3 decorative QuestLog blue L-bracket corner accents
        var editHighlight = new Border
        {
            IsHitTestVisible = false,
            BorderBrush = GetFrozenBrush(Color.FromArgb(0xAA, 0x38, 0xBD, 0xF8)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(8),
            Background = GetFrozenBrush(Color.FromArgb(0x0D, 0x38, 0xBD, 0xF8))
        };

        var cornerTicks = BuildDecorativeCornerBrackets();

        // Dedicated full-body transparent WPF Thumb for DPI-safe, capture-safe 60fps dragging!
        // For damage-meter, leave the top 28px header clickable so ◀ / LIVE / ▶ history buttons work directly!
        bool isDamageMeterHost = string.Equals(def.Id, "damage-meter", StringComparison.OrdinalIgnoreCase);
        var dragThumb = new Thumb
        {
            Style = (Style)FindResource("WidgetDragThumbStyle"),
            Tag = def.Id,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = isDamageMeterHost ? new Thickness(0, 28, 0, 0) : new Thickness(0)
        };
        dragThumb.DragStarted += WidgetDragThumb_DragStarted;
        dragThumb.DragDelta += WidgetDragThumb_DragDelta;
        dragThumb.DragCompleted += WidgetDragThumb_DragCompleted;

        // Floating Edit-Mode Title Pill
        var titleDock = new DockPanel();
        var hideBtn = new Button
        {
            Style = (Style)FindResource("CloseButtonStyle"),
            Content = "×",
            Width = 16,
            Height = 16,
            FontSize = 11,
            Padding = new Thickness(0, -2, 0, 0),
            Tag = def.Id,
            ToolTip = $"Hide {def.Label}"
        };
        hideBtn.Click += QuickHideWidgetButton_Click;
        DockPanel.SetDock(hideBtn, Dock.Right);
        titleDock.Children.Add(hideBtn);

        // Direct per-widget Gear (⚙) settings button — configure every widget right on its window!
        var gearBtn = new Button
        {
            Style = (Style)FindResource("IconButtonStyle"),
            Content = "⚙",
            Width = 18,
            Height = 16,
            FontSize = 10,
            Padding = new Thickness(0, -1, 0, 0),
            Margin = new Thickness(2, 0, 2, 0),
            Foreground = GetFrozenBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
            Background = GetFrozenBrush(Color.FromArgb(0x28, 0xFB, 0xBF, 0x24)),
            Tag = def.Id,
            ToolTip = $"Configure {def.Label} directly (Font, Opacity, Options)"
        };
        gearBtn.Click += QuickGearWidgetButton_Click;
        DockPanel.SetDock(gearBtn, Dock.Right);
        titleDock.Children.Add(gearBtn);

        if (isDamageMeterHost)
        {
            var histBtn = new Button
            {
                Style = (Style)FindResource("IconButtonStyle"),
                Content = "📜",
                Width = 18,
                Height = 16,
                FontSize = 9.5,
                Padding = new Thickness(0, -1, 0, 0),
                Margin = new Thickness(2, 0, 0, 0),
                Foreground = GetFrozenBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                Background = GetFrozenBrush(Color.FromArgb(0x28, 0x38, 0xBD, 0xF8)),
                Tag = def.Id,
                ToolTip = "Fight History / Kampf-Verlauf"
            };
            histBtn.Click += (_, _) =>
            {
                if (string.Equals(_inlinePopoverWidgetId, "__dps-history__", StringComparison.OrdinalIgnoreCase))
                {
                    CloseInlineWidgetPopover();
                }
                else
                {
                    OpenDamageMeterHistoryPopover();
                }
            };
            DockPanel.SetDock(histBtn, Dock.Right);
            titleDock.Children.Add(histBtn);
        }

        var sizeBadgeText = new TextBlock
        {
            Text = $"{def.DefaultW}×{def.DefaultH}",
            Foreground = GetFrozenBrush(Color.FromRgb(0x7D, 0xD3, 0xFC)),
            FontFamily = MonoFont,
            FontSize = 8,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 5, 0)
        };
        DockPanel.SetDock(sizeBadgeText, Dock.Right);
        titleDock.Children.Add(sizeBadgeText);

        titleDock.Children.Add(new TextBlock
        {
            Text = def.Label.ToUpperInvariant(),
            Foreground = GetFrozenBrush(Color.FromRgb(0xE0, 0xF2, 0xFE)),
            FontFamily = MonoFont,
            FontSize = 8.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 4, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var editTitleBar = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(4, -20, 4, 0),
            Background = GetFrozenBrush(Color.FromArgb(0xF0, 0x0B, 0x15, 0x28)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0xCC, 0x38, 0xBD, 0xF8)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5, 5, 0, 0),
            Padding = new Thickness(4, 1, 2, 1),
            Child = titleDock
        };

        // Dedicated Blue L-Bracket Corner Resize Thumb — resizes W × H directly without shrinking text!
        var resizeThumb = new Thumb
        {
            Style = (Style)FindResource("QuestLogCornerResizeThumbStyle"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, -4, -4),
            Tag = def.Id,
            ToolTip = "Drag blue corner bracket to resize widget box (text stays readable)"
        };
        resizeThumb.DragStarted += WidgetResizeThumb_DragStarted;
        resizeThumb.DragDelta += WidgetResizeThumb_DragDelta;
        resizeThumb.DragCompleted += WidgetResizeThumb_DragCompleted;

        // Edit chrome layer sits on top of cardSurface and is completely Collapsed in Play Mode!
        // Explicit Z-index ensures EditTitleBar (⚙ / ×) and ResizeThumb always beat DragThumb hit-testing!
        Panel.SetZIndex(editHighlight, 1);
        Panel.SetZIndex(cornerTicks, 2);
        Panel.SetZIndex(dragThumb, 10);
        Panel.SetZIndex(resizeThumb, 20);
        Panel.SetZIndex(editTitleBar, 30);

        var editChromeLayer = new Grid
        {
            Visibility = Visibility.Collapsed,
            ClipToBounds = false
        };
        editChromeLayer.Children.Add(editHighlight);
        editChromeLayer.Children.Add(cornerTicks);
        editChromeLayer.Children.Add(dragThumb);
        editChromeLayer.Children.Add(resizeThumb);
        editChromeLayer.Children.Add(editTitleBar);

        var outerContainer = new Grid
        {
            Tag = def.Id,
            Visibility = Visibility.Collapsed,
            ClipToBounds = false
        };
        outerContainer.Children.Add(cardSurface);
        outerContainer.Children.Add(editChromeLayer);

        Canvas.SetLeft(outerContainer, LogicalToCanvasX(def.DefaultX));
        Canvas.SetTop(outerContainer, LogicalToCanvasY(def.DefaultY));
        Panel.SetZIndex(outerContainer, 5);
        OverlayCanvas.Children.Add(outerContainer);

        var host = new WidgetHost
        {
            Id = def.Id,
            Definition = def,
            OuterContainer = outerContainer,
            CardSurface = cardSurface,
            BodyHost = bodyHost,
            EditChromeLayer = editChromeLayer,
            EditHighlightBorder = editHighlight,
            DragThumb = dragThumb,
            EditTitleBar = editTitleBar,
            SizeBadgeText = sizeBadgeText,
            ResizeThumb = resizeThumb
        };

        _widgetHosts[def.Id] = host;
        return host;
    }

    private static Grid BuildDecorativeCornerBrackets()
    {
        var g = new Grid { IsHitTestVisible = false, Margin = new Thickness(-2) };
        var stroke = GetFrozenBrush(Color.FromArgb(0xBB, 0x38, 0xBD, 0xF8));

        g.Children.Add(new Path
        {
            Data = CornerTopLeftGeo,
            Stroke = stroke,
            StrokeThickness = 2,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        });
        g.Children.Add(new Path
        {
            Data = CornerTopRightGeo,
            Stroke = stroke,
            StrokeThickness = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top
        });
        g.Children.Add(new Path
        {
            Data = CornerBottomLeftGeo,
            Stroke = stroke,
            StrokeThickness = 2,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom
        });

        return g;
    }

    private void SyncAllWidgetHostContainers(bool applyPositionsAndSizes)
    {
        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        double globalOpacity = Math.Clamp(ov.Opacity, 0.25, 1.0);
        double canvasW = GetCanvasWidth();
        double canvasH = GetCanvasHeight();

        var bgColor = ParseHexColor(
            string.IsNullOrWhiteSpace(ov.BackgroundHex) ? _activeTheme.PanelBgHex : ov.BackgroundHex,
            ParseHexColor(_activeTheme.PanelBgHex, Color.FromRgb(0x0B, 0x0F, 0x1A)));
        var borderColor = ParseHexColor(_activeTheme.BorderHex, _accentColor);
        var radius = new CornerRadius(_activeTheme.CornerRadius);
        var cardBgBrush = GetFrozenBrush(Color.FromArgb(_activeTheme.PanelBgAlpha, bgColor.R, bgColor.G, bgColor.B));
        byte borderAlpha = _activeTheme.NeonGlow ? (byte)0xCC : (byte)0x88;
        var cardBorderBrush = GetFrozenBrush(Color.FromArgb(borderAlpha, borderColor.R, borderColor.G, borderColor.B));
        var cardBorderThickness = new Thickness(1);
        var zeroBorderThickness = new Thickness(0);

        foreach (var def in OverlayWidgetCatalog.All)
        {
            var state = GetOrCreateWidget(def.Id);
            if (!state.Enabled && !_widgetHosts.ContainsKey(def.Id))
            {
                continue;
            }

            var host = GetOrCreateWidgetHost(def);
            bool shouldShow = state.Enabled;
            var targetVis = shouldShow ? Visibility.Visible : Visibility.Collapsed;
            if (host.OuterContainer.Visibility != targetVis)
            {
                host.OuterContainer.Visibility = targetVis;
            }

            if (!shouldShow)
            {
                continue;
            }

            state.BaseW = def.DefaultW;
            state.BaseH = def.DefaultH;
            int boxW = Math.Clamp(state.W > 0 ? state.W : def.DefaultW, def.MinW, def.MaxW);
            int boxH = Math.Clamp(state.H > 0 ? state.H : def.DefaultH, def.MinH, def.MaxH);
            state.W = boxW;
            state.H = boxH;
            state.FontScale = Math.Clamp(state.FontScale <= 0 ? 1.0 : state.FontScale, 0.65, 1.80);

            double renderedW = Math.Min(boxW, Math.Max(def.MinW, canvasW - 8));
            double renderedH = Math.Min(boxH, Math.Max(def.MinH, canvasH - 8));
            if (double.IsNaN(host.CardSurface.Width) || Math.Abs(host.CardSurface.Width - renderedW) > 0.5)
            {
                host.CardSurface.Width = renderedW;
            }

            if (double.IsNaN(host.CardSurface.Height) || Math.Abs(host.CardSurface.Height - renderedH) > 0.5)
            {
                host.CardSurface.Height = renderedH;
            }

            var targetPadding = GetResponsiveCardPadding((int)renderedW, (int)renderedH);
            if (host.CardSurface.Padding != targetPadding)
            {
                host.CardSurface.Padding = targetPadding;
            }

            string targetSizeText = $"{boxW}×{boxH}";
            if (!string.Equals(host.SizeBadgeText.Text, targetSizeText, StringComparison.Ordinal))
            {
                host.SizeBadgeText.Text = targetSizeText;
            }

            double widgetOpacity = Math.Clamp(state.Opacity <= 0 ? 1.0 : state.Opacity, 0.25, 1.0);
            double targetOpacity = Math.Clamp(widgetOpacity * globalOpacity, 0.15, 1.0);
            if (Math.Abs(host.OuterContainer.Opacity - targetOpacity) > 0.005)
            {
                host.OuterContainer.Opacity = targetOpacity;
            }

            bool isTransparentStandby = _isClickThrough && _transparentStandbyWidgets.Contains(def.Id);
            if (state.ShowBackground && !isTransparentStandby)
            {
                if (!ReferenceEquals(host.CardSurface.Background, cardBgBrush))
                {
                    host.CardSurface.Background = cardBgBrush;
                }

                if (!ReferenceEquals(host.CardSurface.BorderBrush, cardBorderBrush))
                {
                    host.CardSurface.BorderBrush = cardBorderBrush;
                }

                if (host.CardSurface.BorderThickness != cardBorderThickness)
                {
                    host.CardSurface.BorderThickness = cardBorderThickness;
                }

                if (host.CardSurface.CornerRadius != radius)
                {
                    host.CardSurface.CornerRadius = radius;
                }
            }
            else
            {
                if (!ReferenceEquals(host.CardSurface.Background, Brushes.Transparent))
                {
                    host.CardSurface.Background = Brushes.Transparent;
                }

                if (!ReferenceEquals(host.CardSurface.BorderBrush, Brushes.Transparent))
                {
                    host.CardSurface.BorderBrush = Brushes.Transparent;
                }

                if (host.CardSurface.BorderThickness != zeroBorderThickness)
                {
                    host.CardSurface.BorderThickness = zeroBorderThickness;
                }
            }

            if (applyPositionsAndSizes)
            {
                double maxLeft = Math.Max(0, canvasW - renderedW);
                double maxTop = Math.Max(0, canvasH - renderedH);
                double targetLeft = Math.Clamp(LogicalToCanvasX(state.X), 0, maxLeft);
                double targetTop = Math.Clamp(LogicalToCanvasY(state.Y), 0, maxTop);

                double curLeft = Canvas.GetLeft(host.OuterContainer);
                if (double.IsNaN(curLeft) || Math.Abs(curLeft - targetLeft) > 0.5)
                {
                    Canvas.SetLeft(host.OuterContainer, targetLeft);
                }

                double curTop = Canvas.GetTop(host.OuterContainer);
                if (double.IsNaN(curTop) || Math.Abs(curTop - targetTop) > 0.5)
                {
                    Canvas.SetTop(host.OuterContainer, targetTop);
                }
            }

            UpdateWidgetEditChrome(host);
        }

        _client.FetchChecklists = IsWidgetEnabled("checklist") || IsWidgetEnabled("tracker");
        _client.FetchPvp = IsWidgetEnabled("pvp-hud")
            || IsWidgetEnabled("loot-popup")
            || IsWidgetEnabled("loot-tracker")
            || IsWidgetEnabled("tracker-map")
            || IsWidgetEnabled("currencies")
            || IsWidgetEnabled("character-card");
        _client.UpdateRateMs = Math.Clamp(ov.UpdateRateMs, 50, 1000);
    }

    private void UpdateWidgetEditChrome(WidgetHost host)
    {
        bool editMode = !_isClickThrough;
        bool selected = editMode && string.Equals(_selectedWidgetId, host.Id, StringComparison.OrdinalIgnoreCase);

        var targetVis = editMode ? Visibility.Visible : Visibility.Collapsed;
        if (host.EditChromeLayer.Visibility != targetVis)
        {
            host.EditChromeLayer.Visibility = targetVis;
        }

        if (!editMode)
        {
            return;
        }

        var hiBorder = GetFrozenBrush(selected
            ? Color.FromRgb(0x38, 0xBD, 0xF8)
            : Color.FromArgb(0x78, 0x38, 0xBD, 0xF8));
        if (!ReferenceEquals(host.EditHighlightBorder.BorderBrush, hiBorder))
        {
            host.EditHighlightBorder.BorderBrush = hiBorder;
        }

        var hiThickness = new Thickness(selected ? 2.0 : 1.0);
        if (host.EditHighlightBorder.BorderThickness != hiThickness)
        {
            host.EditHighlightBorder.BorderThickness = hiThickness;
        }

        var hiBg = GetFrozenBrush(selected
            ? Color.FromArgb(0x14, 0x38, 0xBD, 0xF8)
            : Color.FromArgb(0x06, 0x38, 0xBD, 0xF8));
        if (!ReferenceEquals(host.EditHighlightBorder.Background, hiBg))
        {
            host.EditHighlightBorder.Background = hiBg;
        }

        var titleBorder = GetFrozenBrush(selected
            ? Color.FromRgb(0x7D, 0xD3, 0xFC)
            : Color.FromArgb(0x99, 0x38, 0xBD, 0xF8));
        if (!ReferenceEquals(host.EditTitleBar.BorderBrush, titleBorder))
        {
            host.EditTitleBar.BorderBrush = titleBorder;
        }

        PositionWidgetEditTitleBar(host);
    }

    private static void PositionWidgetEditTitleBar(WidgetHost host)
    {
        double top = Canvas.GetTop(host.OuterContainer);
        bool nearTopEdge = !double.IsNaN(top) && top < 22;
        if (nearTopEdge)
        {
            host.EditTitleBar.VerticalAlignment = VerticalAlignment.Bottom;
            host.EditTitleBar.Margin = new Thickness(4, 0, 4, -20);
            host.EditTitleBar.CornerRadius = new CornerRadius(0, 0, 5, 5);
        }
        else
        {
            host.EditTitleBar.VerticalAlignment = VerticalAlignment.Top;
            host.EditTitleBar.Margin = new Thickness(4, -20, 4, 0);
            host.EditTitleBar.CornerRadius = new CornerRadius(5, 5, 0, 0);
        }
    }

    private void SelectWidget(string? widgetId)
    {
        _selectedWidgetId = widgetId;
        foreach (var host in _widgetHosts.Values)
        {
            UpdateWidgetEditChrome(host);
        }

        SyncSelectedWidgetInspector();
    }

    private void SyncSelectedWidgetInspector()
    {
        if (_isClickThrough || string.IsNullOrWhiteSpace(_selectedWidgetId) || !IsWidgetEnabled(_selectedWidgetId))
        {
            SelectedWidgetCard.Visibility = Visibility.Collapsed;
            return;
        }

        var state = GetOrCreateWidget(_selectedWidgetId);
        var def = OverlayWidgetCatalog.GetDefinition(_selectedWidgetId);
        SelectedWidgetCard.Visibility = Visibility.Visible;

        _isUpdatingDrawerControls = true;
        try
        {
            double fontScale = Math.Clamp(state.FontScale <= 0 ? 1.0 : state.FontScale, 0.65, 1.80);
            int fontPct = (int)Math.Round(fontScale * 100);
            SelectedWidgetTitleText.Text = def?.Label ?? state.Label;
            SelectedWidgetMetaText.Text = $"{state.W}×{state.H} · Font {fontPct}%";

            WidgetFontScaleSlider.Value = Math.Round(fontScale, 2);
            WidgetFontScaleValueText.Text = $"{fontPct}%";

            double wOpacity = Math.Clamp(state.Opacity <= 0 ? 1.0 : state.Opacity, 0.25, 1.0);
            WidgetOpacitySlider.Value = wOpacity;
            WidgetOpacityValueText.Text = $"{(int)Math.Round(wOpacity * 100)}%";

            WidgetHeaderToggle.IsChecked = state.ShowHeader;
            WidgetBgToggle.IsChecked = state.ShowBackground;
            WidgetCompactToggle.IsChecked = state.CompactMode;
        }
        finally
        {
            _isUpdatingDrawerControls = false;
        }
    }

    // ==================== DPI-SAFE WPF THUMB DRAG & TRUE RESPONSIVE BOX RESIZE ====================

    private void WidgetDragThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (_isClickThrough || sender is not Thumb thumb || thumb.Tag is not string widgetId)
        {
            return;
        }

        if (!_widgetHosts.TryGetValue(widgetId, out var host))
        {
            return;
        }

        CloseInlineWidgetPopover();
        SelectWidget(widgetId);
        Panel.SetZIndex(host.OuterContainer, ++_nextZIndex);
        Panel.SetZIndex(ControlsDrawerBorder, Math.Max(100000, _nextZIndex + 10));
        _isDragging = true;
        _draggedHost = host;
        _dragStartCanvasPt = Mouse.GetPosition(OverlayCanvas);
        double curLeft = Canvas.GetLeft(host.OuterContainer);
        double curTop = Canvas.GetTop(host.OuterContainer);
        _dragStartLeft = double.IsNaN(curLeft) ? 0 : curLeft;
        _dragStartTop = double.IsNaN(curTop) ? 0 : curTop;
    }

    private void WidgetDragThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_isClickThrough || !_isDragging || _draggedHost is null)
        {
            return;
        }

        var host = _draggedHost;
        var outer = host.OuterContainer;
        var widget = GetOrCreateWidget(host.Id);

        var curPt = Mouse.GetPosition(OverlayCanvas);
        double boxW = host.CardSurface.ActualWidth > 20 ? host.CardSurface.ActualWidth : Math.Clamp(widget.W > 0 ? widget.W : host.Definition.DefaultW, host.Definition.MinW, host.Definition.MaxW);
        double boxH = host.CardSurface.ActualHeight > 20 ? host.CardSurface.ActualHeight : Math.Clamp(widget.H > 0 ? widget.H : host.Definition.DefaultH, host.Definition.MinH, host.Definition.MaxH);
        double maxLeft = Math.Max(0, GetCanvasWidth() - boxW);
        double maxTop = Math.Max(0, GetCanvasHeight() - boxH);

        double nextLeft = Math.Clamp(_dragStartLeft + (curPt.X - _dragStartCanvasPt.X), 0, maxLeft);
        double nextTop = Math.Clamp(_dragStartTop + (curPt.Y - _dragStartCanvasPt.Y), 0, maxTop);

        Canvas.SetLeft(outer, nextLeft);
        Canvas.SetTop(outer, nextTop);
        PositionWidgetEditTitleBar(host);

        widget.X = CanvasToLogicalX(nextLeft);
        widget.Y = CanvasToLogicalY(nextTop);

        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        SelectedWidgetMetaText.Text = $"{widget.W}×{widget.H} · ({widget.X},{widget.Y})";
    }

    private void WidgetDragThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (!_isDragging || _draggedHost is null)
        {
            return;
        }

        var host = _draggedHost;
        var outer = host.OuterContainer;
        var widget = GetOrCreateWidget(host.Id);
        _isDragging = false;
        _draggedHost = null;

        double curLeft = Canvas.GetLeft(outer);
        double curTop = Canvas.GetTop(outer);
        if (double.IsNaN(curLeft)) curLeft = 0;
        if (double.IsNaN(curTop)) curTop = 0;

        double boxW = Math.Clamp(widget.W > 0 ? widget.W : host.Definition.DefaultW, host.Definition.MinW, host.Definition.MaxW);
        double boxH = Math.Clamp(widget.H > 0 ? widget.H : host.Definition.DefaultH, host.Definition.MinH, host.Definition.MaxH);
        double maxLeft = Math.Max(0, GetCanvasWidth() - boxW);
        double maxTop = Math.Max(0, GetCanvasHeight() - boxH);

        if (_settings.Overlay?.SnapToGrid ?? true)
        {
            curLeft = Math.Clamp(Math.Round(curLeft / GridSnapSize) * GridSnapSize, 0, maxLeft);
            curTop = Math.Clamp(Math.Round(curTop / GridSnapSize) * GridSnapSize, 0, maxTop);
            Canvas.SetLeft(outer, curLeft);
            Canvas.SetTop(outer, curTop);
        }

        PositionWidgetEditTitleBar(host);

        widget.X = CanvasToLogicalX(curLeft);
        widget.Y = CanvasToLogicalY(curTop);

        if (string.Equals(host.Id, "damage-meter", StringComparison.OrdinalIgnoreCase) && _settings.Overlay is not null)
        {
            _settings.Overlay.PosX = widget.X;
            _settings.Overlay.PosY = widget.Y;
        }

        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        SyncSelectedWidgetInspector();
        PersistSingleWidgetImmediately(widget);
    }

    private void WidgetResizeThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (_isClickThrough || sender is not Thumb thumb || thumb.Tag is not string widgetId)
        {
            return;
        }

        if (!_widgetHosts.TryGetValue(widgetId, out var host))
        {
            return;
        }

        CloseInlineWidgetPopover();
        SelectWidget(widgetId);
        Panel.SetZIndex(host.OuterContainer, ++_nextZIndex);
        Panel.SetZIndex(ControlsDrawerBorder, Math.Max(100000, _nextZIndex + 10));

        var widget = GetOrCreateWidget(widgetId);
        _resizingHost = host;
        _resizeStartCanvasPt = Mouse.GetPosition(OverlayCanvas);
        _resizeStartW = Math.Clamp(widget.W > 0 ? widget.W : host.Definition.DefaultW, host.Definition.MinW, host.Definition.MaxW);
        _resizeStartH = Math.Clamp(widget.H > 0 ? widget.H : host.Definition.DefaultH, host.Definition.MinH, host.Definition.MaxH);
        _resizeDraftW = _resizeStartW;
        _resizeDraftH = _resizeStartH;
        _lastResizeRenderedW = (int)Math.Round(_resizeDraftW);
        _lastResizeRenderedH = (int)Math.Round(_resizeDraftH);
    }

    private void WidgetResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_isClickThrough || _resizingHost is null)
        {
            return;
        }

        var host = _resizingHost;
        var def = host.Definition;
        var widget = GetOrCreateWidget(host.Id);

        double curLeft = Canvas.GetLeft(host.OuterContainer);
        double curTop = Canvas.GetTop(host.OuterContainer);
        if (double.IsNaN(curLeft)) curLeft = 0;
        if (double.IsNaN(curTop)) curTop = 0;

        double maxViewportW = Math.Max(def.MinW, GetCanvasWidth() - curLeft);
        double maxViewportH = Math.Max(def.MinH, GetCanvasHeight() - curTop);
        double maxW = Math.Min(def.MaxW, maxViewportW);
        double maxH = Math.Min(def.MaxH, maxViewportH);

        var curPt = Mouse.GetPosition(OverlayCanvas);
        _resizeDraftW = Math.Clamp(_resizeStartW + (curPt.X - _resizeStartCanvasPt.X), def.MinW, maxW);
        _resizeDraftH = Math.Clamp(_resizeStartH + (curPt.Y - _resizeStartCanvasPt.Y), def.MinH, maxH);

        int prevW = widget.W;
        int nextW = (int)Math.Round(_resizeDraftW);
        int nextH = (int)Math.Round(_resizeDraftH);

        widget.BaseW = def.DefaultW;
        widget.BaseH = def.DefaultH;
        widget.W = nextW;
        widget.H = nextH;

        host.CardSurface.Width = nextW;
        host.CardSurface.Height = nextH;
        host.CardSurface.Padding = GetResponsiveCardPadding(nextW, nextH);
        host.SizeBadgeText.Text = $"{nextW}×{nextH}";

        if (string.Equals(host.Id, "damage-meter", StringComparison.OrdinalIgnoreCase) && _settings.Overlay is not null)
        {
            _settings.Overlay.Width = nextW;
        }

        bool crossedThreshold = (prevW < 260) != (nextW < 260) || (prevW < 340) != (nextW < 340);
        if (crossedThreshold || Math.Abs(nextW - _lastResizeRenderedW) >= 8 || Math.Abs(nextH - _lastResizeRenderedH) >= 8)
        {
            _lastResizeRenderedW = nextW;
            _lastResizeRenderedH = nextH;
            RenderWidget(host.Id, force: true);
        }

        int fontPct = (int)Math.Round(Math.Clamp(widget.FontScale <= 0 ? 1.0 : widget.FontScale, 0.65, 1.80) * 100);
        SelectedWidgetMetaText.Text = $"{nextW}×{nextH} · Font {fontPct}%";
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
    }

    private void WidgetResizeThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (_resizingHost is null)
        {
            return;
        }

        var host = _resizingHost;
        var def = host.Definition;
        var widget = GetOrCreateWidget(host.Id);
        _resizingHost = null;

        int finalW = (int)Math.Round(_resizeDraftW);
        int finalH = (int)Math.Round(_resizeDraftH);

        if (_settings.Overlay?.SnapToGrid ?? true)
        {
            finalW = (int)(Math.Round(finalW / 8.0) * 8);
            finalH = (int)(Math.Round(finalH / 8.0) * 8);
        }

        double curLeft = Canvas.GetLeft(host.OuterContainer);
        double curTop = Canvas.GetTop(host.OuterContainer);
        if (double.IsNaN(curLeft)) curLeft = 0;
        if (double.IsNaN(curTop)) curTop = 0;

        int maxViewportW = (int)Math.Max(def.MinW, Math.Floor(GetCanvasWidth() - curLeft));
        int maxViewportH = (int)Math.Max(def.MinH, Math.Floor(GetCanvasHeight() - curTop));

        finalW = Math.Clamp(finalW, def.MinW, Math.Min(def.MaxW, maxViewportW));
        finalH = Math.Clamp(finalH, def.MinH, Math.Min(def.MaxH, maxViewportH));

        widget.BaseW = def.DefaultW;
        widget.BaseH = def.DefaultH;
        widget.W = finalW;
        widget.H = finalH;

        host.CardSurface.Width = finalW;
        host.CardSurface.Height = finalH;
        host.CardSurface.Padding = GetResponsiveCardPadding(finalW, finalH);
        host.SizeBadgeText.Text = $"{finalW}×{finalH}";

        if (string.Equals(host.Id, "damage-meter", StringComparison.OrdinalIgnoreCase) && _settings.Overlay is not null)
        {
            _settings.Overlay.Width = finalW;
        }

        RenderWidget(host.Id, force: true);
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        SyncSelectedWidgetInspector();
        PersistSingleWidgetImmediately(widget);
    }

    private void QuickHideWidgetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string widgetId)
        {
            return;
        }

        if (string.Equals(_inlinePopoverWidgetId, widgetId, StringComparison.OrdinalIgnoreCase))
        {
            CloseInlineWidgetPopover();
        }

        ToggleWidgetEnabled(widgetId, false);
        e.Handled = true;
    }

    private void QuickGearWidgetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string widgetId)
        {
            return;
        }

        if (string.Equals(_inlinePopoverWidgetId, widgetId, StringComparison.OrdinalIgnoreCase) && _inlineWidgetPopover is not null)
        {
            CloseInlineWidgetPopover();
        }
        else
        {
            SelectWidget(widgetId);
            OpenInlineWidgetPopover(widgetId);
        }

        e.Handled = true;
    }

    private void CloseInlineWidgetPopover()
    {
        if (_inlineWidgetPopover is not null)
        {
            OverlayCanvas.Children.Remove(_inlineWidgetPopover);
            _inlineWidgetPopover = null;
        }

        _inlinePopoverWidgetId = null;
    }

    private void OpenInlineWidgetPopover(string widgetId)
    {
        CloseInlineWidgetPopover();
        if (_isClickThrough || !_widgetHosts.TryGetValue(widgetId, out var host))
        {
            return;
        }

        var widget = GetOrCreateWidget(widgetId);
        var def = OverlayWidgetCatalog.GetDefinition(widgetId);
        widget.Options ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var rootStack = new StackPanel { Margin = new Thickness(0) };

        // Header row: ⚙ Title + Reset Size + Close
        var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var closeBtn = new Button
        {
            Style = (Style)FindResource("CloseButtonStyle"),
            Content = "×",
            Width = 20,
            Height = 20,
            FontSize = 12,
            ToolTip = "Close"
        };
        closeBtn.Click += (_, _) => CloseInlineWidgetPopover();
        DockPanel.SetDock(closeBtn, Dock.Right);
        hdr.Children.Add(closeBtn);

        var resetBtn = new Button
        {
            Style = (Style)FindResource("IconButtonStyle"),
            Content = "↺ Size",
            FontSize = 9.5,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 4, 0),
            ToolTip = "Reset widget size to default"
        };
        resetBtn.Click += (_, _) =>
        {
            if (def is null) return;
            widget.W = def.DefaultW;
            widget.H = def.DefaultH;
            widget.FontScale = 1.0;
            widget.Opacity = 1.0;
            _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
            SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
            RenderWidget(widgetId, force: true);
            SyncSelectedWidgetInspector();
            PersistSingleWidgetImmediately(widget);
            OpenInlineWidgetPopover(widgetId);
        };
        DockPanel.SetDock(resetBtn, Dock.Right);
        hdr.Children.Add(resetBtn);

        hdr.Children.Add(new TextBlock
        {
            Text = $"⚙ {(def?.Label ?? widget.Label)}",
            Foreground = GetFrozenBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        rootStack.Children.Add(hdr);

        void ApplyWidgetChange()
        {
            _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
            SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
            RenderWidget(widgetId, force: true);
            SyncSelectedWidgetInspector();
            PersistSingleWidgetImmediately(widget);
        }

        // Font Size Slider (Independent of box size!)
        double curFont = Math.Clamp(widget.FontScale <= 0 ? 1.0 : widget.FontScale, 0.65, 1.80);
        var fontLabelRow = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var fontValText = new TextBlock
        {
            Text = $"{(int)Math.Round(curFont * 100)}%",
            Foreground = GetFrozenBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
            FontFamily = MonoFont,
            FontSize = 10,
            FontWeight = FontWeights.Bold
        };
        DockPanel.SetDock(fontValText, Dock.Right);
        fontLabelRow.Children.Add(fontValText);
        fontLabelRow.Children.Add(new TextBlock
        {
            Text = "Font Size (independent)",
            Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            FontSize = 10
        });
        rootStack.Children.Add(fontLabelRow);

        var fontSlider = new Slider
        {
            Minimum = 0.65,
            Maximum = 1.80,
            SmallChange = 0.05,
            LargeChange = 0.1,
            Value = curFont,
            Margin = new Thickness(0, 0, 0, 6)
        };
        fontSlider.ValueChanged += (_, args) =>
        {
            widget.FontScale = Math.Round(args.NewValue, 2);
            fontValText.Text = $"{(int)Math.Round(widget.FontScale * 100)}%";
            ApplyWidgetChange();
        };
        rootStack.Children.Add(fontSlider);

        // Opacity Slider
        double curOp = Math.Clamp(widget.Opacity <= 0 ? 1.0 : widget.Opacity, 0.25, 1.0);
        var opLabelRow = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
        var opValText = new TextBlock
        {
            Text = $"{(int)Math.Round(curOp * 100)}%",
            Foreground = GetFrozenBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
            FontFamily = MonoFont,
            FontSize = 10,
            FontWeight = FontWeights.Bold
        };
        DockPanel.SetDock(opValText, Dock.Right);
        opLabelRow.Children.Add(opValText);
        opLabelRow.Children.Add(new TextBlock
        {
            Text = "Opacity",
            Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            FontSize = 10
        });
        rootStack.Children.Add(opLabelRow);

        var opSlider = new Slider
        {
            Minimum = 0.25,
            Maximum = 1.0,
            SmallChange = 0.05,
            LargeChange = 0.1,
            Value = curOp,
            Margin = new Thickness(0, 0, 0, 6)
        };
        opSlider.ValueChanged += (_, args) =>
        {
            widget.Opacity = Math.Round(args.NewValue, 2);
            opValText.Text = $"{(int)Math.Round(widget.Opacity * 100)}%";
            ApplyWidgetChange();
        };
        rootStack.Children.Add(opSlider);

        // Core Checkboxes
        CheckBox MakeCheck(string label, bool initial, Action<bool> onChanged)
        {
            var cb = new CheckBox
            {
                Content = label,
                IsChecked = initial,
                Foreground = GetFrozenBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 10.5,
                Margin = new Thickness(0, 2, 0, 2)
            };
            cb.Checked += (_, _) => { onChanged(true); ApplyWidgetChange(); };
            cb.Unchecked += (_, _) => { onChanged(false); ApplyWidgetChange(); };
            return cb;
        }

        rootStack.Children.Add(MakeCheck("Show Header", widget.ShowHeader, v => widget.ShowHeader = v));
        rootStack.Children.Add(MakeCheck("Show Background", widget.ShowBackground, v => widget.ShowBackground = v));
        rootStack.Children.Add(MakeCheck("Compact Mode", widget.CompactMode, v => widget.CompactMode = v));

        // Direct Widget-Specific Options (no submenu required!)
        void AddBoolOpt(string key, string label, bool defaultVal)
        {
            bool cur = !widget.Options.TryGetValue(key, out var raw)
                ? defaultVal
                : !string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase) && raw != "0";
            rootStack.Children.Add(MakeCheck(label, cur, v => widget.Options[key] = v ? "true" : "false"));
        }

        var specificAdded = false;
        void EnsureDivider()
        {
            if (specificAdded) return;
            specificAdded = true;
            rootStack.Children.Add(new Border
            {
                Height = 1,
                Background = GetFrozenBrush(Color.FromArgb(0x33, 0x94, 0xA3, 0xB8)),
                Margin = new Thickness(0, 6, 0, 5)
            });
            rootStack.Children.Add(new TextBlock
            {
                Text = "WIDGET OPTIONS",
                Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 3)
            });
        }

        switch (widgetId.ToLowerInvariant())
        {
            case "action-bars":
                EnsureDivider();
                AddBoolOpt("showKeybinds", "Show Keybinds", true);
                AddBoolOpt("showCooldownNumbers", "Show Cooldown Numbers", true);
                break;
            case "damage-meter":
            {
                EnsureDivider();
                AddBoolOpt("showPartyCheck", "Show Party Check", true);
                AddBoolOpt("showBossHp", "Show Boss HP Bar", true);
                AddBoolOpt("showClassIcons", "Show Class Icons", true);
                AddBoolOpt("showMultiHit", "Show Multi-Hit %", true);

                bool isEnDps = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase);
                rootStack.Children.Add(new Border
                {
                    Height = 1,
                    Background = GetFrozenBrush(Color.FromArgb(0x33, 0x94, 0xA3, 0xB8)),
                    Margin = new Thickness(0, 6, 0, 5)
                });
                AppendDamageMeterHistorySection(rootStack, isEnDps, maxItems: 8, reopenTargetId: "damage-meter");
                break;
            }
            case "damage-numbers":
                EnsureDivider();
                AddBoolOpt("critOnly", "Crits Only", false);
                AddBoolOpt("showSkillName", "Show Skill Name", true);
                AddBoolOpt("showMultiHitBadge", "Show Multi-Hit Badge", true);
                break;
            case "class-stacks":
                EnsureDivider();
                AddBoolOpt("showLabels", "Show Stack Labels", true);
                break;
            case "training-dummy":
                EnsureDivider();
                AddBoolOpt("showCritRate", "Show Crit Rate", true);
                break;
            case "target-health":
                EnsureDivider();
                AddBoolOpt("showExactHp", "Show Exact HP", true);
                break;
            case "timers":
            case "event-alerts":
            {
                EnsureDivider();
                var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
                bool isEn = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase);

                AddBoolOpt("favoritesOnly", isEn ? "Favorites Only (★)" : "Nur Favoriten (★)",
                    string.Equals(widgetId, "timers", StringComparison.OrdinalIgnoreCase) && ov.ShowFavoriteTimersOnly);

                rootStack.Children.Add(new Border
                {
                    Height = 1,
                    Background = GetFrozenBrush(Color.FromArgb(0x33, 0x94, 0xA3, 0xB8)),
                    Margin = new Thickness(0, 6, 0, 5)
                });
                rootStack.Children.Add(new TextBlock
                {
                    Text = isEn ? "SPAWN POP-UP ALERTS" : "SPAWN POP-UP ALERTS",
                    Foreground = GetFrozenBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 4)
                });

                void ApplyGlobalTimerChange(bool debounce = false)
                {
                    _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
                    SyncDrawerControlsFromSettings();
                    UpdateTimerPopupsTick();
                    RenderWidgetIfEnabled("timers");
                    RenderWidgetIfEnabled("event-alerts");
                    if (debounce)
                    {
                        ScheduleDebouncedSettingsSave();
                    }
                    else
                    {
                        PersistSettingsAndWidgetsIfSynced();
                    }
                }

                CheckBox MakeGlobalCheck(string label, bool initial, Action<bool> onChanged)
                {
                    var cb = new CheckBox
                    {
                        Content = label,
                        IsChecked = initial,
                        Foreground = GetFrozenBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                        FontSize = 10,
                        Margin = new Thickness(0, 2, 0, 2)
                    };
                    cb.Checked += (_, _) => { onChanged(true); ApplyGlobalTimerChange(); };
                    cb.Unchecked += (_, _) => { onChanged(false); ApplyGlobalTimerChange(); };
                    return cb;
                }

                rootStack.Children.Add(MakeGlobalCheck(
                    isEn ? "Spawn Pop-up Alerts" : "Spawn Pop-up Alerts",
                    ov.TimerPopupEnabled,
                    v => ov.TimerPopupEnabled = v));

                // Lead time segmented row (1m / 3m / 5m / 10m)
                rootStack.Children.Add(new TextBlock
                {
                    Text = isEn ? "Lead Time" : "Vorlaufzeit / Lead Time",
                    Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 9,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 5, 0, 3)
                });
                var leadGrid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 5) };
                var leadButtons = new List<(Button Btn, int Secs)>();
                int[] leadOpts = [60, 180, 300, 600];
                string[] leadLabels = ["1m", "3m", "5m", "10m"];
                for (int i = 0; i < leadOpts.Length; i++)
                {
                    int secVal = leadOpts[i];
                    var b = new Button
                    {
                        Style = (Style)FindResource("SegmentButtonStyle"),
                        Content = leadLabels[i],
                        Padding = new Thickness(3, 2.5, 3, 2.5),
                        FontSize = 9,
                        Margin = new Thickness(0, 0, i < leadOpts.Length - 1 ? 2 : 0, 0)
                    };
                    leadButtons.Add((b, secVal));
                    b.Click += (_, _) =>
                    {
                        ov.TimerPopupLeadSeconds = secVal;
                        foreach (var item in leadButtons)
                        {
                            StyleSegmentButton(item.Btn, ov.TimerPopupLeadSeconds == item.Secs);
                        }
                        ApplyGlobalTimerChange();
                    };
                    StyleSegmentButton(b, ov.TimerPopupLeadSeconds == secVal);
                    leadGrid.Children.Add(b);
                }
                rootStack.Children.Add(leadGrid);

                // Stay after spawn segmented row (30s / 45s / 60s)
                rootStack.Children.Add(new TextBlock
                {
                    Text = isEn ? "Stay After Spawn" : "Anzeigedauer nach Spawn",
                    Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 9,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 2, 0, 3)
                });
                var stayGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 5) };
                var stayButtons = new List<(Button Btn, int Secs)>();
                int[] stayOpts = [30, 45, 60];
                string[] stayLabels = ["30s", "45s", "60s"];
                for (int i = 0; i < stayOpts.Length; i++)
                {
                    int secVal = stayOpts[i];
                    var b = new Button
                    {
                        Style = (Style)FindResource("SegmentButtonStyle"),
                        Content = stayLabels[i],
                        Padding = new Thickness(3, 2.5, 3, 2.5),
                        FontSize = 9,
                        Margin = new Thickness(0, 0, i < stayOpts.Length - 1 ? 3 : 0, 0)
                    };
                    stayButtons.Add((b, secVal));
                    b.Click += (_, _) =>
                    {
                        ov.TimerPopupStayAfterSpawnSeconds = secVal;
                        foreach (var item in stayButtons)
                        {
                            StyleSegmentButton(item.Btn, ov.TimerPopupStayAfterSpawnSeconds == item.Secs);
                        }
                        ApplyGlobalTimerChange();
                    };
                    StyleSegmentButton(b, ov.TimerPopupStayAfterSpawnSeconds == secVal);
                    stayGrid.Children.Add(b);
                }
                rootStack.Children.Add(stayGrid);

                // Category checkboxes
                rootStack.Children.Add(MakeGlobalCheck("Field Bosses", ov.TimerPopupFieldBosses, v => ov.TimerPopupFieldBosses = v));
                rootStack.Children.Add(MakeGlobalCheck("World Bosses", ov.TimerPopupWorldBosses, v => ov.TimerPopupWorldBosses = v));
                rootStack.Children.Add(MakeGlobalCheck("Events", ov.TimerPopupEvents, v => ov.TimerPopupEvents = v));

                // Voice Alerts + Volume slider
                rootStack.Children.Add(new Border
                {
                    Height = 1,
                    Background = GetFrozenBrush(Color.FromArgb(0x28, 0x94, 0xA3, 0xB8)),
                    Margin = new Thickness(0, 5, 0, 4)
                });
                rootStack.Children.Add(MakeGlobalCheck("Voice Alerts", _settings.VoiceAlertsEnabled, v => _settings.VoiceAlertsEnabled = v));

                double curVol = Math.Clamp(_settings.VoiceVolume, 0.0, 1.0);
                var volRow = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var volValText = new TextBlock
                {
                    Text = $"{(int)Math.Round(curVol * 100)}%",
                    Foreground = GetFrozenBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                    FontFamily = MonoFont,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold
                };
                DockPanel.SetDock(volValText, Dock.Right);
                volRow.Children.Add(volValText);
                volRow.Children.Add(new TextBlock
                {
                    Text = isEn ? "Voice Volume" : "Voice Lautstärke",
                    Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                    FontSize = 9.5
                });
                rootStack.Children.Add(volRow);

                var volSlider = new Slider
                {
                    Style = (Style)FindResource("DarkSliderStyle"),
                    Minimum = 0.0,
                    Maximum = 1.0,
                    TickFrequency = 0.05,
                    IsSnapToTickEnabled = true,
                    Value = curVol,
                    Margin = new Thickness(0, 0, 0, 6)
                };
                volSlider.ValueChanged += (_, args) =>
                {
                    _settings.VoiceVolume = Math.Clamp(Math.Round(args.NewValue, 2), 0.0, 1.0);
                    volValText.Text = $"{(int)Math.Round(_settings.VoiceVolume * 100)}%";
                    ApplyGlobalTimerChange(debounce: true);
                };
                rootStack.Children.Add(volSlider);

                var testBtn = new Button
                {
                    Style = (Style)FindResource("DoneButtonStyle"),
                    Background = GetFrozenBrush(Color.FromRgb(0xD9, 0x77, 0x06)),
                    BorderBrush = GetFrozenBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                    Content = "🔔 Test Spawn Popup",
                    FontSize = 10,
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(0, 2, 0, 0),
                    ToolTip = isEn ? "Preview 6s countdown & spawn glow" : "Startet 6s Countdown & Spawn-Glow Vorschau"
                };
                testBtn.Click += (_, _) => TriggerTestSpawnPopup();
                rootStack.Children.Add(testBtn);
                break;
            }
            case "checklist":
            case "tracker":
                EnsureDivider();
                AddBoolOpt("hideCompleted", "Hide Completed", false);
                break;
            case "clock":
                EnsureDivider();
                AddBoolOpt("use24Hour", "24-Hour Format", true);
                AddBoolOpt("showSeconds", "Show Seconds", true);
                AddBoolOpt("showUtc", "Show UTC Time", true);
                break;
            case "ping":
                EnsureDivider();
                AddBoolOpt("showRegion", "Show Region", true);
                AddBoolOpt("showBars", "Show Signal Bars", true);
                break;
            case "party-check":
                EnsureDivider();
                AddBoolOpt("showGearScore", "Show Item Level / GS", true);
                break;
        }

        double canvasW = OverlayCanvas.ActualWidth > 100 ? OverlayCanvas.ActualWidth : Width;
        double canvasH = OverlayCanvas.ActualHeight > 100 ? OverlayCanvas.ActualHeight : Height;
        bool isTimerPopover = string.Equals(widgetId, "timers", StringComparison.OrdinalIgnoreCase)
            || string.Equals(widgetId, "event-alerts", StringComparison.OrdinalIgnoreCase);
        bool isDpsPopover = string.Equals(widgetId, "damage-meter", StringComparison.OrdinalIgnoreCase);
        double popWidth = isTimerPopover ? 260 : (isDpsPopover ? 264 : 236);
        double estimatedH = isTimerPopover ? 490 : (isDpsPopover ? 430 : 310);

        var popoverScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = Math.Max(260, canvasH - 36),
            Content = rootStack
        };

        var popover = new Border
        {
            Width = popWidth,
            Background = GetFrozenBrush(Color.FromArgb(0xF6, 0x0B, 0x11, 0x20)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0xDD, 0xFB, 0xBF, 0x24)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(11, 9, 11, 10),
            Child = popoverScroll
        };

        double hostLeft = Canvas.GetLeft(host.OuterContainer);
        double hostTop = Canvas.GetTop(host.OuterContainer);
        if (double.IsNaN(hostLeft)) hostLeft = 20;
        if (double.IsNaN(hostTop)) hostTop = 20;

        double hostW = host.CardSurface.Width > 0 ? host.CardSurface.Width : widget.W;

        double popLeft = hostLeft + hostW + 10;
        if (popLeft + popWidth + 8 > canvasW)
            popLeft = Math.Max(10, hostLeft - popWidth - 10);
        double popTop = Math.Clamp(hostTop, 10, Math.Max(10, canvasH - estimatedH));

        Canvas.SetLeft(popover, popLeft);
        Canvas.SetTop(popover, popTop);
        Panel.SetZIndex(popover, Math.Max(200000, ++_nextZIndex + 100));

        OverlayCanvas.Children.Add(popover);
        _inlineWidgetPopover = popover;
        _inlinePopoverWidgetId = widgetId;
    }

    // ==================== CLIENT EVENT HANDLERS ====================

    private void OnSnapshotReceived(CombatSnapshotDto snapshot)
    {
        if (_isClosed) return;
        Volatile.Write(ref _pendingSnapshot, snapshot);
        if (Interlocked.Exchange(ref _snapshotDispatchScheduled, 1) != 0)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            Interlocked.Exchange(ref _snapshotDispatchScheduled, 0);
            if (_isClosed) return;

            var latest = Interlocked.Exchange(ref _pendingSnapshot, null);
            if (latest is null) return;

            bool prevInCombat = _lastSnapshotWasInCombat;
            _lastSnapshotWasInCombat = latest.InCombat;
            bool modeChanged = !string.Equals(_latestSnapshot.Mode, latest.Mode, StringComparison.OrdinalIgnoreCase);
            bool activeChanged = _latestSnapshot.Active != latest.Active;
            bool bossHoldChanged = _latestSnapshot.BossKilledHold != latest.BossKilledHold;

            // Automatically snap back to LIVE when a fresh boss pull starts (InCombat false -> true)
            if (!prevInCombat && latest.InCombat && _selectedHistoryIndex >= 0)
            {
                _selectedHistoryIndex = -1;
            }

            _latestSnapshot = latest;

            if (modeChanged || activeChanged)
            {
                EvaluateGameFocusVisibility();
                UpdateAutoHideVisualState(animate: false);
            }

            // Per-widget signature + 200ms throttle inside RenderWidget prevents flicker without dropping events
            RenderCombatAndHealthWidgets();
            if (bossHoldChanged)
            {
                RenderWidgetIfEnabled("damage-meter", force: true);
            }
        }, DispatcherPriority.Background);
    }

    private void OnCombatHistoryUpdated(List<OverlayEncounterHistoryDto> history)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _combatHistory = history ?? [];
            if (_selectedHistoryIndex >= _combatHistory.Count)
            {
                _selectedHistoryIndex = _combatHistory.Count > 0 ? _combatHistory.Count - 1 : -1;
            }

            RenderWidgetIfEnabled("damage-meter", force: true);
            if (string.Equals(_inlinePopoverWidgetId, "__dps-history__", StringComparison.OrdinalIgnoreCase))
            {
                OpenDamageMeterHistoryPopover();
            }
            else if (string.Equals(_inlinePopoverWidgetId, "damage-meter", StringComparison.OrdinalIgnoreCase))
            {
                OpenInlineWidgetPopover("damage-meter");
            }
        }, DispatcherPriority.Background);
    }

    private void SelectCombatHistoryIndex(int index, string? reopenTargetId = null)
    {
        int next = index < 0 || _combatHistory.Count == 0
            ? -1
            : Math.Clamp(index, 0, _combatHistory.Count - 1);

        if (_selectedHistoryIndex != next)
        {
            _selectedHistoryIndex = next;
        }

        RenderWidgetIfEnabled("damage-meter", force: true);

        if (string.Equals(reopenTargetId, "__dps-history__", StringComparison.OrdinalIgnoreCase))
        {
            OpenDamageMeterHistoryPopover();
        }
        else if (string.Equals(reopenTargetId, "damage-meter", StringComparison.OrdinalIgnoreCase))
        {
            OpenInlineWidgetPopover("damage-meter");
        }
    }

    private void StepCombatHistory(int delta, string? reopenTargetId = null)
    {
        // delta > 0 => older fight (LIVE -1 -> 0 -> 1 ... -> Count-1)
        // delta < 0 => newer fight (Count-1 -> ... -> 0 -> LIVE -1)
        if (_combatHistory.Count == 0)
        {
            SelectCombatHistoryIndex(-1, reopenTargetId);
            return;
        }

        int next;
        if (delta > 0)
        {
            next = _selectedHistoryIndex < 0
                ? 0
                : Math.Min(_combatHistory.Count - 1, _selectedHistoryIndex + 1);
        }
        else
        {
            next = _selectedHistoryIndex <= 0
                ? -1
                : _selectedHistoryIndex - 1;
        }

        SelectCombatHistoryIndex(next, reopenTargetId);
    }

    private void AppendDamageMeterHistorySection(StackPanel container, bool isEn, int maxItems, string reopenTargetId)
    {
        var hdrRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var refreshBtn = new Button
        {
            Style = (Style)FindResource("IconButtonStyle"),
            Content = "↻",
            Width = 20,
            Height = 18,
            Padding = new Thickness(0, -1, 0, 0),
            FontSize = 10,
            ToolTip = isEn ? "Refresh archived fights" : "Kampf-Verlauf aktualisieren"
        };
        refreshBtn.Click += (_, _) => _ = _client.RefreshCombatHistoryAsync();
        DockPanel.SetDock(refreshBtn, Dock.Right);
        hdrRow.Children.Add(refreshBtn);

        hdrRow.Children.Add(new TextBlock
        {
            Text = isEn
                ? $"FIGHT HISTORY ({_combatHistory.Count})"
                : $"KAMPF-VERLAUF ({_combatHistory.Count})",
            Foreground = GetFrozenBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });
        container.Children.Add(hdrRow);

        // Quick ◀ | LIVE / HIST | ▶ stepper row
        var navGrid = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });

        bool canGoOlder = _combatHistory.Count > 0 && _selectedHistoryIndex < _combatHistory.Count - 1;
        bool canGoNewer = _selectedHistoryIndex >= 0;

        var prevBtn = new Button
        {
            Style = (Style)FindResource("SegmentButtonStyle"),
            Content = "◀",
            Padding = new Thickness(0, 2, 0, 2),
            FontSize = 9.5,
            Opacity = canGoOlder ? 1.0 : 0.45,
            IsEnabled = canGoOlder,
            ToolTip = isEn ? "Older fight" : "Älterer Kampf"
        };
        prevBtn.Click += (_, _) => StepCombatHistory(+1, reopenTargetId);
        Grid.SetColumn(prevBtn, 0);
        navGrid.Children.Add(prevBtn);

        string centerLabel = _selectedHistoryIndex < 0
            ? (isEn ? "● LIVE / HELD" : "● LIVE / AKTUELL")
            : $"HIST #{_selectedHistoryIndex + 1}/{_combatHistory.Count}";
        var liveBtn = new Button
        {
            Style = (Style)FindResource("SegmentButtonStyle"),
            Content = centerLabel,
            Margin = new Thickness(4, 0, 4, 0),
            Padding = new Thickness(4, 2, 4, 2),
            FontSize = 9,
            Foreground = GetFrozenBrush(_selectedHistoryIndex < 0 ? Color.FromRgb(0x6E, 0xE7, 0xB7) : Color.FromRgb(0xFD, 0xE0, 0x47)),
            BorderBrush = GetFrozenBrush(_selectedHistoryIndex < 0 ? Color.FromArgb(0x99, 0x34, 0xD3, 0x99) : Color.FromArgb(0x99, 0xFB, 0xBF, 0x24)),
            ToolTip = isEn ? "Return to Live / Boss Kill Hold" : "Zurück zu Live / Boss-Kill Hold"
        };
        liveBtn.Click += (_, _) => SelectCombatHistoryIndex(-1, reopenTargetId);
        Grid.SetColumn(liveBtn, 1);
        navGrid.Children.Add(liveBtn);

        var nextBtn = new Button
        {
            Style = (Style)FindResource("SegmentButtonStyle"),
            Content = "▶",
            Padding = new Thickness(0, 2, 0, 2),
            FontSize = 9.5,
            Opacity = canGoNewer ? 1.0 : 0.45,
            IsEnabled = canGoNewer,
            ToolTip = isEn ? "Newer fight / Live" : "Neuerer Kampf / Live"
        };
        nextBtn.Click += (_, _) => StepCombatHistory(-1, reopenTargetId);
        Grid.SetColumn(nextBtn, 2);
        navGrid.Children.Add(nextBtn);
        container.Children.Add(navGrid);

        // Live row button
        bool isLiveSelected = _selectedHistoryIndex < 0;
        string liveEnc = string.IsNullOrWhiteSpace(_latestSnapshot.EncounterName)
            ? (isEn ? "Live Encounter" : "Live-Kampf")
            : _latestSnapshot.EncounterName;
        string liveMeta = _latestSnapshot.BossKilledHold
            ? (isEn ? "✓ HELD" : "✓ BESIEGT")
            : (_latestSnapshot.InCombat ? "LIVE" : FormatDuration(_latestSnapshot.DurationSeconds));
        container.Children.Add(BuildHistoryPickerRowButton(
            title: $"● {liveEnc}",
            subtitle: $"{liveMeta} · {FormatNumber(_latestSnapshot.PartyDps)}/s",
            selected: isLiveSelected,
            accent: Color.FromRgb(0x34, 0xD3, 0x99),
            onClick: () => SelectCombatHistoryIndex(-1, reopenTargetId)));

        if (_combatHistory.Count == 0)
        {
            container.Children.Add(new TextBlock
            {
                Text = isEn ? "No archived fights yet." : "Noch keine gespeicherten Kämpfe.",
                Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                FontSize = 9.5,
                Margin = new Thickness(2, 4, 2, 2)
            });
            return;
        }

        int shown = Math.Min(maxItems, _combatHistory.Count);
        for (int i = 0; i < shown; i++)
        {
            int idx = i;
            var enc = _combatHistory[i];
            string encTitle = !string.IsNullOrWhiteSpace(enc.BossName)
                ? enc.BossName
                : (!string.IsNullOrWhiteSpace(enc.EncounterName) ? enc.EncounterName : (isEn ? "Encounter" : "Kampf"));
            string timeTag = TryParseUtcTimestamp(enc.TimestampUtc, out var utc)
                ? utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)
                : "";
            int pCount = FilterRealCombatants(enc.Combatants).Count;
            string sub = $"#{i + 1} · {FormatDuration(enc.DurationSeconds)} · {FormatNumber(enc.PartyDps)}/s"
                + (pCount > 0 ? $" · {pCount}p" : "")
                + (!string.IsNullOrEmpty(timeTag) ? $" · {timeTag}" : "");

            container.Children.Add(BuildHistoryPickerRowButton(
                title: encTitle,
                subtitle: sub,
                selected: _selectedHistoryIndex == idx,
                accent: Color.FromRgb(0x38, 0xBD, 0xF8),
                onClick: () => SelectCombatHistoryIndex(idx, reopenTargetId)));
        }
    }

    private Button BuildHistoryPickerRowButton(string title, string subtitle, bool selected, Color accent, Action onClick)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = GetFrozenBrush(selected ? Colors.White : Color.FromRgb(0xE2, 0xE8, 0xF0)),
            FontSize = 9.8,
            FontWeight = selected ? FontWeights.Bold : FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        stack.Children.Add(new TextBlock
        {
            Text = subtitle,
            Foreground = GetFrozenBrush(selected ? LightenColor(accent, 0.25) : Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontFamily = MonoFont,
            FontSize = 8.6,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var btn = new Button
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 1.5, 0, 1.5),
            Padding = new Thickness(6, 4, 6, 4),
            Background = GetFrozenBrush(selected ? Color.FromArgb(0x34, accent.R, accent.G, accent.B) : Color.FromArgb(0x16, 0x1E, 0x29, 0x3B)),
            BorderBrush = GetFrozenBrush(selected ? Color.FromArgb(0xCC, accent.R, accent.G, accent.B) : Color.FromArgb(0x30, 0x94, 0xA3, 0xB8)),
            BorderThickness = new Thickness(1),
            Style = (Style)FindResource("SegmentButtonStyle"),
            Content = stack
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private void OpenDamageMeterHistoryPopover()
    {
        CloseInlineWidgetPopover();
        if (!_widgetHosts.TryGetValue("damage-meter", out var host))
        {
            return;
        }

        bool isEn = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase);
        var rootStack = new StackPanel();

        var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var closeBtn = new Button
        {
            Style = (Style)FindResource("CloseButtonStyle"),
            Content = "×",
            Width = 20,
            Height = 20,
            FontSize = 12,
            ToolTip = isEn ? "Close" : "Schließen"
        };
        closeBtn.Click += (_, _) => CloseInlineWidgetPopover();
        DockPanel.SetDock(closeBtn, Dock.Right);
        hdr.Children.Add(closeBtn);

        hdr.Children.Add(new TextBlock
        {
            Text = isEn ? "📜 DPS Fight History" : "📜 DPS Kampf-Verlauf",
            Foreground = GetFrozenBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });
        rootStack.Children.Add(hdr);

        AppendDamageMeterHistorySection(rootStack, isEn, maxItems: 20, reopenTargetId: "__dps-history__");

        double canvasW = OverlayCanvas.ActualWidth > 100 ? OverlayCanvas.ActualWidth : Width;
        double canvasH = OverlayCanvas.ActualHeight > 100 ? OverlayCanvas.ActualHeight : Height;
        double popWidth = 272;
        double estimatedH = 380;

        var popoverScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = Math.Max(220, Math.Min(420, canvasH - 40)),
            Content = rootStack
        };

        var popover = new Border
        {
            Width = popWidth,
            Background = GetFrozenBrush(Color.FromArgb(0xF6, 0x0B, 0x11, 0x20)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0xCC, 0x38, 0xBD, 0xF8)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 9, 10, 9),
            Child = popoverScroll
        };

        double hostLeft = Canvas.GetLeft(host.OuterContainer);
        double hostTop = Canvas.GetTop(host.OuterContainer);
        if (double.IsNaN(hostLeft)) hostLeft = 20;
        if (double.IsNaN(hostTop)) hostTop = 20;

        var widget = GetOrCreateWidget("damage-meter");
        double hostW = host.CardSurface.Width > 0 ? host.CardSurface.Width : widget.W;
        double popLeft = hostLeft + hostW + 10;
        if (popLeft + popWidth + 8 > canvasW)
            popLeft = Math.Max(10, hostLeft - popWidth - 10);
        double popTop = Math.Clamp(hostTop, 10, Math.Max(10, canvasH - estimatedH));

        Canvas.SetLeft(popover, popLeft);
        Canvas.SetTop(popover, popTop);
        Panel.SetZIndex(popover, Math.Max(200000, ++_nextZIndex + 100));

        OverlayCanvas.Children.Add(popover);
        _inlineWidgetPopover = popover;
        _inlinePopoverWidgetId = "__dps-history__";
    }

    private void OnTelemetryUpdated(LiveTelemetryDto telemetry)
    {
        if (_isClosed) return;
        Volatile.Write(ref _pendingTelemetry, telemetry);
        if (Interlocked.Exchange(ref _telemetryDispatchScheduled, 1) != 0)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            Interlocked.Exchange(ref _telemetryDispatchScheduled, 0);
            if (_isClosed) return;

            var latest = Interlocked.Exchange(ref _pendingTelemetry, null);
            if (latest is null) return;

            _latestTelemetry = latest;
            _lastTelemetryReceivedUtc = DateTime.UtcNow;

            RenderCombatAndHealthWidgets();
            RenderWorldTelemetryWidgets();
            if (latest.LiveGamePingMs is > 0 && !IsCanvasHiddenForRender)
            {
                RenderWidgetIfEnabled("ping");
                RenderWidgetIfEnabled("character-card");
            }
        }, DispatcherPriority.Background);
    }

    private void OnPvpUpdated(PvpOverlayStateDto pvp)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _latestPvp = pvp;
            if (pvp.ActiveAbyssSession?.LootItems is { Count: > 0 } sessionLoot)
            {
                _recentLoot = sessionLoot.TakeLast(200).Reverse().ToList();
            }
            else if (pvp.EffectiveLootItems is { Count: > 0 } allLoot)
            {
                _recentLoot = allLoot.TakeLast(200).Reverse().ToList();
            }

            RenderWidgetIfEnabled("pvp-hud");
            RenderWidgetIfEnabled("loot-popup");
            RenderWidgetIfEnabled("loot-tracker");
            RenderWidgetIfEnabled("currencies");
            RenderWidgetIfEnabled("tracker-map");
            RenderWidgetIfEnabled("character-card");
        });
    }

    private void OnAbyssLootReceived(AbyssLootOverlayDto loot)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            if (string.IsNullOrWhiteSpace(loot.TimestampUtc))
            {
                loot.TimestampUtc = DateTime.UtcNow.ToString("O");
            }
            _recentLoot.Insert(0, loot);
            if (_recentLoot.Count > 200)
            {
                _recentLoot.RemoveAt(_recentLoot.Count - 1);
            }

            RenderWidgetIfEnabled("loot-popup", force: true);
            RenderWidgetIfEnabled("loot-tracker");
            RenderWidgetIfEnabled("currencies");
        });
    }

    private void OnSettingsPushed(UserSettingsDto incoming)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _hasSyncedSettingsFromServer = true;
            bool inLocalGrace = _isDragging
                || _resizingHost is not null
                || DateTime.UtcNow < _localEditGraceUntilUtc
                || _client.IsWithinLocalSaveGrace();
            ApplyIncomingSettings(
                incoming,
                forceApplyLocalEditable: !inLocalGrace,
                allowRemoteClickThroughSync: _enableStandaloneTray && !inLocalGrace && !_isSettingsDrawerOpen);
        });
    }

    private void OnSettingsUpdated(UserSettingsDto incoming)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _hasSyncedSettingsFromServer = true;
            bool inLocalGrace = _isDragging
                || _resizingHost is not null
                || DateTime.UtcNow < _localEditGraceUntilUtc
                || _client.IsWithinLocalSaveGrace();
            ApplyIncomingSettings(incoming, forceApplyLocalEditable: !inLocalGrace, allowRemoteClickThroughSync: false);
        });
    }

    private void OnWidgetLayoutUpdated(OverlayWidgetLayoutFromServerDto layout)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            bool inLocalGrace = _isDragging
                || _resizingHost is not null
                || DateTime.UtcNow < _localEditGraceUntilUtc
                || _client.IsWithinLocalSaveGrace();
            if (inLocalGrace || layout.Widgets is null || layout.Widgets.Count == 0)
            {
                return;
            }

            var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
            ov.Widgets ??= new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);

            foreach (var inst in layout.Widgets)
            {
                if (string.IsNullOrWhiteSpace(inst.Id) || OverlayWidgetCatalog.IsRemovedWidgetId(inst.Id))
                {
                    continue;
                }

                var def = OverlayWidgetCatalog.GetDefinition(inst.Id);
                if (def is null)
                {
                    continue;
                }

                var target = GetOrCreateWidget(inst.Id);
                target.Enabled = inst.Enabled;
                target.X = Math.Clamp(inst.X, 0, 1920);
                target.Y = Math.Clamp(inst.Y, 0, 1080);

                target.BaseW = def.DefaultW;
                target.BaseH = def.DefaultH;

                int incomingW = inst.W > 0 ? inst.W : def.DefaultW;
                int incomingH = inst.H > 0 ? inst.H : def.DefaultH;
                target.W = Math.Clamp(incomingW, def.MinW, def.MaxW);
                target.H = Math.Clamp(incomingH, def.MinH, def.MaxH);
                target.Scale = Math.Round(Math.Clamp(inst.Scale > 0 ? inst.Scale : 1.0, 0.50, 2.00), 2);

                if (inst.Opacity > 0) target.Opacity = Math.Clamp(inst.Opacity, 0.25, 1.0);
                if (inst.ShowHeader.HasValue) target.ShowHeader = inst.ShowHeader.Value;
                if (inst.ShowBackground.HasValue) target.ShowBackground = inst.ShowBackground.Value;
                if (inst.CompactMode.HasValue) target.CompactMode = inst.CompactMode.Value;
                if (inst.FontScale > 0) target.FontScale = Math.Clamp(inst.FontScale, 0.65, 1.80);
                if (inst.MaxItems > 0) target.MaxItems = Math.Clamp(inst.MaxItems, 1, 20);
                var opts = inst.Options ?? inst.CustomOptions;
                if (opts is { Count: > 0 })
                {
                    target.Options = new Dictionary<string, string>(opts, StringComparer.OrdinalIgnoreCase);
                }
            }

            if (!string.IsNullOrWhiteSpace(layout.StylePreset)) ov.StylePreset = layout.StylePreset;
            if (layout.UiScale > 0) ov.Scale = Math.Clamp(layout.UiScale, 0.65, 1.60);
            if (layout.Opacity > 0) ov.Opacity = Math.Clamp(layout.Opacity, 0.25, 1.0);
            if (layout.UpdateRateMs > 0) ov.UpdateRateMs = Math.Clamp(layout.UpdateRateMs, 50, 1000);
            ov.SnapToGrid = layout.SnapToGrid;
            ov.ShowGameButton = layout.ShowGameButton;
            if (!string.IsNullOrWhiteSpace(layout.GameButtonHotkey)) ov.HotkeyControls = layout.GameButtonHotkey;
            if (layout.ActiveMonitor is >= 1 and <= 8) ov.MonitorIndex = layout.ActiveMonitor;

            RegisterGlobalHotkeysFromSettings(
                _settings.OverlayEditHotkey,
                _settings.OverlayToggleHotkey,
                _settings.Overlay.HotkeyControls,
                _settings.CombatResetHotkey);

            ApplySettings(_settings, applyPositionAndSize: true);
            RenderAllEnabledWidgets();
        });
    }

    private void ApplyIncomingSettings(UserSettingsDto incoming, bool forceApplyLocalEditable, bool allowRemoteClickThroughSync = false)
    {
        incoming.Overlay ??= new OverlaySettingsDto();
        incoming.Overlay.Widgets ??= new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);

        // Preserve Play Mode / Edit Mode lock state unless explicitly changed via hotkey, pill, or Desktop command
        if (!forceApplyLocalEditable)
        {
            var cur = _settings.Overlay;
            bool withinLocalGrace = _client.IsWithinLocalSaveGrace(3000);
            incoming.Overlay.Enabled = cur.Enabled;
            incoming.Overlay.PosX = cur.PosX;
            incoming.Overlay.PosY = cur.PosY;
            incoming.Overlay.ClickThrough = _isClickThrough;
            incoming.Overlay.Width = cur.Width;
            incoming.Overlay.Opacity = cur.Opacity;
            incoming.Overlay.Scale = cur.Scale;
            incoming.Overlay.ShowDpsModule = cur.ShowDpsModule;
            incoming.Overlay.ShowTimerModule = cur.ShowTimerModule;
            // Always honor server-pushed alert/popup switches unless the overlay itself just saved locally (<3s)
            if (withinLocalGrace)
            {
                incoming.Overlay.ShowFavoriteTimersOnly = cur.ShowFavoriteTimersOnly;
                incoming.Overlay.TimerPopupEnabled = cur.TimerPopupEnabled;
                incoming.Overlay.TimerPopupLeadSeconds = cur.TimerPopupLeadSeconds;
                incoming.Overlay.TimerPopupStayAfterSpawnSeconds = cur.TimerPopupStayAfterSpawnSeconds;
                incoming.Overlay.TimerPopupFieldBosses = cur.TimerPopupFieldBosses;
                incoming.Overlay.TimerPopupWorldBosses = cur.TimerPopupWorldBosses;
                incoming.Overlay.TimerPopupEvents = cur.TimerPopupEvents;
                CopyTimerPopupGeometry(cur, incoming.Overlay);
                incoming.VoiceAlertsEnabled = _settings.VoiceAlertsEnabled;
                incoming.SoundAlertsEnabled = _settings.SoundAlertsEnabled;
                incoming.VoiceVolume = _settings.VoiceVolume;
                incoming.AlertLeadMinutes = _settings.AlertLeadMinutes;
            }
            incoming.Overlay.ShowSkillIcons = cur.ShowSkillIcons;
            incoming.Overlay.ShowTotalColumn = cur.ShowTotalColumn;
            incoming.Overlay.ShowCritColumn = cur.ShowCritColumn;
            incoming.Overlay.ShowHpsColumn = cur.ShowHpsColumn;
            incoming.Overlay.ShowClassBadge = cur.ShowClassBadge;
            incoming.Overlay.AutoHideMode = cur.AutoHideMode;
            incoming.Overlay.OnlyShowInGame = cur.OnlyShowInGame;
            incoming.Overlay.ActiveLayoutId = cur.ActiveLayoutId;
            incoming.Overlay.UpdateRateMs = cur.UpdateRateMs;
            incoming.Overlay.SnapToGrid = cur.SnapToGrid;
            incoming.Overlay.ShowGameButton = cur.ShowGameButton;
            incoming.Overlay.StylePreset = cur.StylePreset;
            incoming.Overlay.MonitorIndex = cur.MonitorIndex;
            if (withinLocalGrace)
            {
                incoming.Overlay.HotkeyControls = cur.HotkeyControls;
            }
            incoming.Overlay.Widgets = cur.Widgets;
        }
        else if (!allowRemoteClickThroughSync)
        {
            // Never accidentally lock or unlock from a periodic poll or SSE widget-save echo
            incoming.Overlay.ClickThrough = _isClickThrough;
        }

        _settings = incoming;
        _client.PingRegion = string.IsNullOrWhiteSpace(_settings.DefaultRegion) ? "eu" : _settings.DefaultRegion;
        EnsureDefaultWidgetsInitialized();

        RegisterGlobalHotkeysFromSettings(
            _settings.OverlayEditHotkey,
            _settings.OverlayToggleHotkey,
            _settings.Overlay.HotkeyControls,
            _settings.CombatResetHotkey);

        ApplySettings(_settings, applyPositionAndSize: forceApplyLocalEditable);
        RenderAllEnabledWidgets();
    }

    private void OnTimersUpdated(List<TimerEventItemDto> timers)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _timers = timers;
            UpdateTimerPopupsTick();
            RenderWidgetIfEnabled("timers");
            RenderWidgetIfEnabled("event-alerts");
            RenderWidgetIfEnabled("tracker-map");
        });
    }

    private void OnChecklistsUpdated(ChecklistOverlayStateDto checklists)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _latestChecklists = checklists;
            RenderWidgetIfEnabled("checklist");
            RenderWidgetIfEnabled("tracker");
        });
    }

    private void OnLayoutsUpdated(List<OverlayLayoutPresetDto> layouts)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _layouts = layouts;
            PopulateLayoutComboBox();
        });
    }

    private void OnPingUpdated(LivePingSnapshotDto ping)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _latestPing = ping;
            RenderWidgetIfEnabled("ping");
            RenderWidgetIfEnabled("character-card");
        });
    }

    private void OnCharacterUpdated(DetectedCharacterOverlayDto character)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _detectedCharacter = character;
            RenderWidgetIfEnabled("character-card");
            RenderWidgetIfEnabled("currencies");
            RenderWidgetIfEnabled("party-check");
            RenderWidgetIfEnabled("action-bars");
        });
    }

    private void OnIconAssetReady()
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed || _widgetsAwaitingIcons.Count == 0) return;
            if (!_iconRefreshDebounceTimer.IsEnabled)
            {
                _iconRefreshDebounceTimer.Start();
            }
        }, DispatcherPriority.Background);
    }

    private void OnConnectionStatusChanged(bool isConnected, string statusText)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            _isConnected = isConnected;
            _connectionStatusText = statusText;
            DrawerConnectionDot.Fill = GetFrozenBrush(isConnected
                ? Color.FromRgb(0x4A, 0xDE, 0x80)
                : Color.FromRgb(0xFA, 0xCC, 0x15));
            DrawerSyncStatusText.Text = isConnected ? "Synced" : statusText;
            RenderWidgetIfEnabled("damage-meter");
        });
    }

    // ==================== CONTROLS DRAWER & HOTKEY HANDLERS ====================

    private void ToggleControlsFromHotkeyOrPill()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastEditToggleUtc).TotalMilliseconds < 250)
        {
            return;
        }
        _lastEditToggleUtc = now;

        if (_isOverlayDisabledByUser || Visibility != Visibility.Visible || !(_settings.Overlay?.Enabled ?? true))
        {
            ApplyOverlayEnabledState(true, persist: false);
        }

        if (_isClickThrough || !_isSettingsDrawerOpen)
        {
            SetClickThroughAndPersist(false, openDrawerOnUnlock: true);
        }
        else
        {
            SetClickThroughAndPersist(true, openDrawerOnUnlock: false);
        }
    }

    private void ToggleClickThroughFromHotkey()
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            var now = DateTime.UtcNow;
            if ((now - _lastEditToggleUtc).TotalMilliseconds < 250)
            {
                return;
            }
            _lastEditToggleUtc = now;

            bool nextLocked = !_isClickThrough;
            if (!nextLocked && (_isOverlayDisabledByUser || Visibility != Visibility.Visible || !(_settings.Overlay?.Enabled ?? true)))
            {
                ApplyOverlayEnabledState(true, persist: false);
            }

            SetClickThroughAndPersist(nextLocked, openDrawerOnUnlock: !nextLocked);
        });
    }

    private void ToggleVisibilityFromHotkey() => ToggleVisibilityExternal();

    private void DoneButton_Click(object sender, RoutedEventArgs e)
    {
        SetClickThroughAndPersist(true, openDrawerOnUnlock: false);
    }

    private void ResetCombatButton_Click(object sender, RoutedEventArgs e)
    {
        _ = _client.ResetCombatAsync();
    }

    private void ResetLayoutButton_Click(object sender, RoutedEventArgs e)
    {
        ResetAllWidgetPositions(openDrawer: true);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_enableStandaloneTray)
        {
            // When hosted inside AetherLog Desktop, hide cleanly instead of destroying the HWND
            // so global hotkeys (Alt+E, Ctrl+Shift+O, Ctrl+Shift+L) remain active!
            ToggleVisibilityExternal();
            return;
        }

        Close();
    }

    private void ResetAllWidgetPositions(bool openDrawer)
    {
        var defaults = OverlayWidgetCatalog.CreateDefaultWidgetMap();
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());

        foreach (var kvp in defaults)
        {
            if (ov.Widgets.TryGetValue(kvp.Key, out var existing))
            {
                existing.X = kvp.Value.X;
                existing.Y = kvp.Value.Y;
                existing.W = kvp.Value.W;
                existing.H = kvp.Value.H;
                existing.BaseW = kvp.Value.BaseW;
                existing.BaseH = kvp.Value.BaseH;
                existing.Scale = 1.0;
                existing.FontScale = 1.0;
                existing.Opacity = 1.0;
            }
            else
            {
                ov.Widgets[kvp.Key] = kvp.Value;
            }
        }

        ov.PosX = defaults["damage-meter"].X;
        ov.PosY = defaults["damage-meter"].Y;
        ov.Width = defaults["damage-meter"].W;
        ov.Scale = 1.0;
        ov.ClickThrough = false;
        SetTimerPopupX(ov, -1);
        SetTimerPopupY(ov, DefaultTimerPopupY);
        SetTimerPopupScale(ov, 1.0);

        _controlsMenuHasCustomPos = false;
        _isControlsCollapsed = false;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        if (Visibility != Visibility.Visible)
        {
            Show();
        }

        FitWindowToGameOrMonitor();
        SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
        RenderAllEnabledWidgets();
        ApplyClickThroughState(false, raiseEvent: true);
        SetSettingsDrawerOpen(openDrawer);
        SyncSelectedWidgetInspector();
        Activate();
        PersistSettingsAndWidgetsIfSynced();
    }

    private void SetSettingsDrawerOpen(bool open)
    {
        _isSettingsDrawerOpen = open && !_isClickThrough;
        ControlsDrawerBorder.Visibility = _isSettingsDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
        EditBackdropLayer.Visibility = _isSettingsDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
        SnapGridVisual.Visibility = (_isSettingsDrawerOpen && (_settings.Overlay?.SnapToGrid ?? true))
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_isSettingsDrawerOpen)
        {
            UpdateGameStatePill(_currentGameUiState);
            PositionControlsCardInsideViewport();
            ApplyControlsCollapsedState();
            SyncDrawerControlsFromSettings();
            SyncSelectedWidgetInspector();
            _ = _client.RefreshLayoutsAsync();
            _ = _client.RefreshPingAsync();
            _ = _client.RefreshChecklistsAsync();
            _ = _client.RefreshPvpAsync();
        }

        UpdateGamePillVisibility();
        RenderAllEnabledWidgets(force: true);
    }

    private void SetClickThroughAndPersist(bool enabled, bool openDrawerOnUnlock)
    {
        _settings.Overlay.ClickThrough = enabled;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        bool willOpenDrawer = !enabled && openDrawerOnUnlock;
        ApplyClickThroughState(enabled, raiseEvent: true, renderWidgets: !willOpenDrawer);

        if (enabled)
        {
            SetSettingsDrawerOpen(false);
        }
        else if (willOpenDrawer)
        {
            _unlockedEditModeAtUtc = DateTime.UtcNow;
            SetSettingsDrawerOpen(true);
            EvaluateGameFocusVisibility(force: true);
            Activate();
        }

        EvaluateGameFocusVisibility();
        UpdateAutoHideVisualState(animate: false);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void ApplyClickThroughState(bool enabled, bool raiseEvent, bool renderWidgets = true)
    {
        bool changed = _isClickThrough != enabled;
        _isClickThrough = enabled;

        if (ResizeMode != ResizeMode.NoResize)
        {
            ResizeMode = ResizeMode.NoResize;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            Win32Interop.SetClickThrough(hwnd, enabled);
        }

        if (enabled)
        {
            CloseInlineWidgetPopover();
            _isDragging = false;
            _draggedHost = null;
            _resizingHost = null;
            _isDraggingControlsMenu = false;
            _isDraggingTimerPopup = false;
            _isResizingTimerPopup = false;
            _selectedWidgetId = null;
            if (_isSettingsDrawerOpen)
            {
                _isSettingsDrawerOpen = false;
                ControlsDrawerBorder.Visibility = Visibility.Collapsed;
                EditBackdropLayer.Visibility = Visibility.Collapsed;
            }
        }

        foreach (var host in _widgetHosts.Values)
        {
            UpdateWidgetEditChrome(host);
        }

        SyncSelectedWidgetInspector();
        UpdateTrayMenuLabels();
        UpdateGamePillVisibility();
        UpdateAutoHideVisualState(animate: false);
        SyncTimerPopupHostVisibility();
        if (renderWidgets)
        {
            RenderAllEnabledWidgets(force: true);
        }

        if (raiseEvent || changed)
        {
            ClickThroughChanged?.Invoke(_isClickThrough);
        }
    }

    // ==================== BUILD CONTROLS DRAWER WIDGETS & STYLES ====================

    private void BuildCategoryWidgetToggles()
    {
        CombatCategoryPanel.Children.Clear();
        HealthPartyCategoryPanel.Children.Clear();
        WorldTravelCategoryPanel.Children.Clear();
        StatusCategoryPanel.Children.Clear();
        _widgetToggleButtons.Clear();

        var chipStyle = (Style)FindResource("WidgetChipToggleStyle");

        foreach (var def in OverlayWidgetCatalog.All)
        {
            var btn = new ToggleButton
            {
                Style = chipStyle,
                Content = def.Label,
                Tag = def.Id,
                IsChecked = def.DefaultEnabled
            };
            btn.Click += WidgetCategoryToggle_Click;

            _widgetToggleButtons[def.Id] = btn;

            WrapPanel target = def.Category switch
            {
                "Combat" => CombatCategoryPanel,
                "Health and party" => HealthPartyCategoryPanel,
                "World and travel" => WorldTravelCategoryPanel,
                _ => StatusCategoryPanel
            };
            target.Children.Add(btn);
        }
    }

    private void BuildStylePresetCards()
    {
        StylePresetGrid.Children.Clear();
        _stylePresetButtons.Clear();

        foreach (var theme in OverlayWidgetCatalog.StylePresets)
        {
            var bg = ParseHexColor(theme.PanelBgHex, Color.FromRgb(0x0B, 0x0F, 0x1A));
            var border = ParseHexColor(theme.BorderHex, Color.FromRgb(0x38, 0xBD, 0xF8));
            var accent = ParseHexColor(theme.AccentHex, Color.FromRgb(0x63, 0x66, 0xF1));

            var swatch = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var previewBar = new Border
            {
                Width = 36,
                Height = 12,
                CornerRadius = new CornerRadius(Math.Min(5, theme.CornerRadius / 2)),
                Background = GetFrozenBrush(bg),
                BorderBrush = GetFrozenBrush(border),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 3),
                Child = new Border
                {
                    Width = 20,
                    Height = 3.5,
                    CornerRadius = new CornerRadius(2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(3, 0, 0, 0),
                    Background = GetFrozenBrush(accent)
                }
            };

            var nameText = new TextBlock
            {
                Text = theme.Name,
                Foreground = GetFrozenBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            swatch.Children.Add(previewBar);
            swatch.Children.Add(nameText);

            var cardBtn = new Button
            {
                Tag = theme.Name,
                Content = swatch,
                Margin = new Thickness(0, 0, 3, 4),
                Padding = new Thickness(3, 5, 3, 4),
                Cursor = Cursors.Hand,
                Background = GetFrozenBrush(Color.FromRgb(0x13, 0x19, 0x28)),
                BorderBrush = GetFrozenBrush(Color.FromArgb(0x28, 0x94, 0xA3, 0xB8)),
                BorderThickness = new Thickness(1)
            };

            var template = new ControlTemplate(typeof(Button));
            var bdFactory = new FrameworkElementFactory(typeof(Border), "Bd");
            bdFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bdFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bdFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bdFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bdFactory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bdFactory.AppendChild(cpFactory);
            template.VisualTree = bdFactory;
            cardBtn.Template = template;

            cardBtn.Click += StylePresetButton_Click;
            StylePresetGrid.Children.Add(cardBtn);
            _stylePresetButtons[theme.Name] = cardBtn;
        }
    }

    private void EnsureDefaultWidgetsInitialized()
    {
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.Widgets ??= new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);

        // Strip removed legacy module widgets if present in persisted data
        ov.Widgets.Remove("black-market");
        ov.Widgets.Remove("black-market-cards");
        ov.Widgets.Remove("inventory");
        ov.Widgets.Remove("wiki");
        ov.Widgets.Remove("legion");
        ov.Widgets.Remove("shop-advisor");

        var defaults = OverlayWidgetCatalog.CreateDefaultWidgetMap();

        bool wasEmpty = ov.Widgets.Count == 0;
        foreach (var kvp in defaults)
        {
            var def = OverlayWidgetCatalog.GetDefinition(kvp.Key);
            if (!ov.Widgets.TryGetValue(kvp.Key, out var existing))
            {
                var item = kvp.Value;
                if (wasEmpty)
                {
                    if (kvp.Key == "damage-meter")
                    {
                        item.Enabled = ov.ShowDpsModule;
                        item.X = Math.Clamp(ov.PosX, 0, 1920);
                        item.Y = Math.Clamp(ov.PosY, 0, 1080);
                    }
                    else if (kvp.Key == "timers")
                    {
                        item.Enabled = ov.ShowTimerModule;
                    }
                }

                ov.Widgets[kvp.Key] = item;
            }
            else
            {
                existing.BaseW = kvp.Value.BaseW;
                existing.BaseH = kvp.Value.BaseH;
                int minW = def?.MinW ?? 80;
                int maxW = def?.MaxW ?? 1400;
                int minH = def?.MinH ?? 24;
                int maxH = def?.MaxH ?? 1000;
                existing.W = Math.Clamp(existing.W > 0 ? existing.W : kvp.Value.W, minW, maxW);
                existing.H = Math.Clamp(existing.H > 0 ? existing.H : kvp.Value.H, minH, maxH);
                existing.Scale = Math.Clamp(existing.Scale <= 0 ? 1.0 : existing.Scale, 0.50, 2.00);
                existing.FontScale = Math.Clamp(existing.FontScale <= 0 ? 1.0 : existing.FontScale, 0.65, 1.80);
                if (existing.Opacity <= 0) existing.Opacity = 1.0;
                if (string.IsNullOrWhiteSpace(existing.Label)) existing.Label = kvp.Value.Label;
                if (string.IsNullOrWhiteSpace(existing.Category)) existing.Category = kvp.Value.Category;
                existing.Options ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    private OverlayWidgetStateDto GetOrCreateWidget(string id)
    {
        EnsureDefaultWidgetsInitialized();
        if (_settings.Overlay.Widgets.TryGetValue(id, out var widget))
        {
            return widget;
        }

        var def = OverlayWidgetCatalog.GetDefinition(id);
        var created = new OverlayWidgetStateDto
        {
            Id = id,
            Category = def?.Category ?? "Combat",
            Label = def?.Label ?? id,
            Enabled = def?.DefaultEnabled ?? false,
            X = def?.DefaultX ?? 60,
            Y = def?.DefaultY ?? 120,
            W = def?.DefaultW ?? 320,
            H = def?.DefaultH ?? 140,
            BaseW = def?.DefaultW ?? 320,
            BaseH = def?.DefaultH ?? 140,
            Scale = 1.0,
            Opacity = 1.0,
            ShowHeader = true,
            ShowBackground = true
        };
        _settings.Overlay.Widgets[id] = created;
        return created;
    }

    private bool IsWidgetEnabled(string id)
    {
        if (_settings.Overlay?.Widgets is not null
            && _settings.Overlay.Widgets.TryGetValue(id, out var w))
        {
            return w.Enabled;
        }

        return OverlayWidgetCatalog.GetDefinition(id)?.DefaultEnabled ?? false;
    }

    // ==================== CONTROLS DRAWER EVENT HANDLERS ====================

    private void WidgetCategoryToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls || sender is not ToggleButton toggle || toggle.Tag is not string widgetId)
        {
            return;
        }

        ToggleWidgetEnabled(widgetId, toggle.IsChecked == true);
    }

    private void ApplyWidgetCardSurfaceChrome(WidgetHost host, OverlayWidgetStateDto state, bool forceTransparentStandby)
    {
        bool showBg = state.ShowBackground && !forceTransparentStandby;
        if (showBg)
        {
            var ov = _settings.Overlay ?? new OverlaySettingsDto();
            var bgColor = ParseHexColor(
                string.IsNullOrWhiteSpace(ov.BackgroundHex) ? _activeTheme.PanelBgHex : ov.BackgroundHex,
                ParseHexColor(_activeTheme.PanelBgHex, Color.FromRgb(0x0B, 0x0F, 0x1A)));
            var borderColor = ParseHexColor(_activeTheme.BorderHex, _accentColor);
            var radius = new CornerRadius(_activeTheme.CornerRadius);
            var cardBgBrush = GetFrozenBrush(Color.FromArgb(_activeTheme.PanelBgAlpha, bgColor.R, bgColor.G, bgColor.B));
            byte borderAlpha = _activeTheme.NeonGlow ? (byte)0xCC : (byte)0x88;
            var cardBorderBrush = GetFrozenBrush(Color.FromArgb(borderAlpha, borderColor.R, borderColor.G, borderColor.B));
            var cardBorderThickness = new Thickness(1);

            if (!ReferenceEquals(host.CardSurface.Background, cardBgBrush))
            {
                host.CardSurface.Background = cardBgBrush;
            }
            if (!ReferenceEquals(host.CardSurface.BorderBrush, cardBorderBrush))
            {
                host.CardSurface.BorderBrush = cardBorderBrush;
            }
            if (host.CardSurface.BorderThickness != cardBorderThickness)
            {
                host.CardSurface.BorderThickness = cardBorderThickness;
            }
            if (host.CardSurface.CornerRadius != radius)
            {
                host.CardSurface.CornerRadius = radius;
            }
        }
        else
        {
            var zeroBorder = new Thickness(0);
            if (!ReferenceEquals(host.CardSurface.Background, Brushes.Transparent))
            {
                host.CardSurface.Background = Brushes.Transparent;
            }
            if (!ReferenceEquals(host.CardSurface.BorderBrush, Brushes.Transparent))
            {
                host.CardSurface.BorderBrush = Brushes.Transparent;
            }
            if (host.CardSurface.BorderThickness != zeroBorder)
            {
                host.CardSurface.BorderThickness = zeroBorder;
            }
        }
    }

    private void ToggleWidgetEnabled(string widgetId, bool isOn)
    {
        var widget = GetOrCreateWidget(widgetId);
        widget.Enabled = isOn;

        if (_widgetToggleButtons.TryGetValue(widgetId, out var chip))
        {
            _isUpdatingDrawerControls = true;
            chip.IsChecked = isOn;
            _isUpdatingDrawerControls = false;
        }

        if (widgetId == "damage-meter") _settings.Overlay.ShowDpsModule = isOn;
        if (widgetId == "timers") _settings.Overlay.ShowTimerModule = isOn;

        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
        RenderWidgetIfEnabled(widgetId, force: true);

        if (isOn && !_isClickThrough)
        {
            SelectWidget(widgetId);
            if (_widgetHosts.TryGetValue(widgetId, out var host))
            {
                Panel.SetZIndex(host.OuterContainer, ++_nextZIndex);
                Panel.SetZIndex(ControlsDrawerBorder, Math.Max(100000, _nextZIndex + 10));
            }
        }
        else if (!isOn && string.Equals(_selectedWidgetId, widgetId, StringComparison.OrdinalIgnoreCase))
        {
            SelectWidget(null);
        }

        if (isOn && widgetId is "checklist" or "tracker")
        {
            _ = _client.RefreshChecklistsAsync();
        }
        else if (isOn && widgetId is "pvp-hud" or "loot-popup" or "loot-tracker" or "tracker-map" or "currencies" or "character-card")
        {
            _ = _client.RefreshPvpAsync();
        }

        PersistSingleWidgetImmediately(widget);
    }

    private void WidgetFontScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _isUpdatingDrawerControls || string.IsNullOrWhiteSpace(_selectedWidgetId))
        {
            return;
        }

        var widget = GetOrCreateWidget(_selectedWidgetId);
        double val = Math.Clamp(Math.Round(e.NewValue, 2), 0.65, 1.80);
        widget.FontScale = val;
        int pct = (int)Math.Round(val * 100);
        WidgetFontScaleValueText.Text = $"{pct}%";
        SelectedWidgetMetaText.Text = $"{widget.W}×{widget.H} · Font {pct}%";
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        RenderWidgetIfEnabled(widget.Id, force: true);
        ScheduleDebouncedSingleWidgetSave(widget);
    }

    private void WidgetOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _isUpdatingDrawerControls || string.IsNullOrWhiteSpace(_selectedWidgetId))
        {
            return;
        }

        var widget = GetOrCreateWidget(_selectedWidgetId);
        double val = Math.Clamp(Math.Round(e.NewValue, 2), 0.25, 1.0);
        widget.Opacity = val;
        WidgetOpacityValueText.Text = $"{(int)Math.Round(val * 100)}%";
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        SyncAllWidgetHostContainers(applyPositionsAndSizes: false);
        ScheduleDebouncedSingleWidgetSave(widget);
    }

    private void WidgetOptionToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls || string.IsNullOrWhiteSpace(_selectedWidgetId))
        {
            return;
        }

        var widget = GetOrCreateWidget(_selectedWidgetId);
        widget.ShowHeader = WidgetHeaderToggle.IsChecked == true;
        widget.ShowBackground = WidgetBgToggle.IsChecked == true;
        widget.CompactMode = WidgetCompactToggle.IsChecked == true;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        SyncAllWidgetHostContainers(applyPositionsAndSizes: false);
        RenderWidgetIfEnabled(widget.Id, force: true);
        PersistSingleWidgetImmediately(widget);
    }

    private void WidgetResetSizeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedWidgetId))
        {
            return;
        }

        var def = OverlayWidgetCatalog.GetDefinition(_selectedWidgetId);
        var widget = GetOrCreateWidget(_selectedWidgetId);
        widget.BaseW = def?.DefaultW ?? widget.BaseW;
        widget.BaseH = def?.DefaultH ?? widget.BaseH;
        widget.Scale = 1.0;
        widget.FontScale = 1.0;
        widget.W = widget.BaseW;
        widget.H = widget.BaseH;
        widget.Opacity = 1.0;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        SyncAllWidgetHostContainers(applyPositionsAndSizes: true);
        RenderWidgetIfEnabled(widget.Id, force: true);
        SyncSelectedWidgetInspector();
        PersistSingleWidgetImmediately(widget);
    }

    private void WidgetHideBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_selectedWidgetId))
        {
            ToggleWidgetEnabled(_selectedWidgetId, false);
        }
    }

    private void DpsColumnToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls)
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.ShowFavoriteTimersOnly = ToggleFavTimersOnly.IsChecked == true;
        ov.ShowSkillIcons = ToggleSkillIcons.IsChecked == true;
        ov.ShowTotalColumn = ToggleTotalCol.IsChecked == true;
        ov.ShowCritColumn = ToggleCritCol.IsChecked == true;
        ov.ShowHpsColumn = ToggleHpsCol.IsChecked == true;
        ov.ShowClassBadge = ToggleClassBadge.IsChecked == true;

        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        SyncDrawerControlsFromSettings();
        UpdateTimerPopupsTick();
        RenderWidgetIfEnabled("damage-meter", force: true);
        RenderWidgetIfEnabled("timers", force: true);
        RenderWidgetIfEnabled("event-alerts", force: true);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void TimerPopupSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls)
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.TimerPopupEnabled = TimerPopupEnabledToggle.IsChecked == true;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        UpdateTimerPopupsTick();
        PersistSettingsAndWidgetsIfSynced();
    }

    private void TimerPopupLeadButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls || sender is not Button btn || btn.Tag is not string raw || !int.TryParse(raw, out int seconds))
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.TimerPopupLeadSeconds = Math.Clamp(seconds, 30, 1800);
        UpdateTimerPopupLeadButtons(ov.TimerPopupLeadSeconds);
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        UpdateTimerPopupsTick();
        PersistSettingsAndWidgetsIfSynced();
    }

    private void TimerPopupStayButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls || sender is not Button btn || btn.Tag is not string raw || !int.TryParse(raw, out int seconds))
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.TimerPopupStayAfterSpawnSeconds = Math.Clamp(seconds, 15, 180);
        UpdateTimerPopupStayButtons(ov.TimerPopupStayAfterSpawnSeconds);
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        UpdateTimerPopupsTick();
        PersistSettingsAndWidgetsIfSynced();
    }

    private void TimerPopupCategoryToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls)
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.TimerPopupFieldBosses = TogglePopupFieldBosses.IsChecked == true;
        ov.TimerPopupWorldBosses = TogglePopupWorldBosses.IsChecked == true;
        ov.TimerPopupEvents = TogglePopupEvents.IsChecked == true;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        UpdateTimerPopupsTick();
        PersistSettingsAndWidgetsIfSynced();
    }

    private void TimerPopupFavToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls)
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.ShowFavoriteTimersOnly = ToggleTimersTabFavOnly.IsChecked == true;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        SyncDrawerControlsFromSettings();
        UpdateTimerPopupsTick();
        RenderWidgetIfEnabled("timers", force: true);
        RenderWidgetIfEnabled("event-alerts", force: true);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void VoiceAlertsToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls)
        {
            return;
        }

        _settings.VoiceAlertsEnabled = VoiceAlertsToggle.IsChecked == true;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void VoiceVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _isUpdatingDrawerControls)
        {
            return;
        }

        double vol = Math.Clamp(Math.Round(e.NewValue, 2), 0.0, 1.0);
        _settings.VoiceVolume = vol;
        VoiceVolumeValueText.Text = $"{(int)Math.Round(vol * 100)}%";
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        ScheduleDebouncedSettingsSave();
    }

    private void TestTimerPopupButton_Click(object sender, RoutedEventArgs e)
    {
        TriggerTestSpawnPopup();
    }

    private void TestTimerPopupCategoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string cat)
        {
            TriggerTestSpawnPopup(cat);
        }
    }

    private void SwitchToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls)
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ov.OnlyShowInGame = OnlyShowInGameToggle.IsChecked == true;
        ov.SnapToGrid = SnapToGridToggle.IsChecked == true;
        ov.ShowGameButton = ShowGameButtonToggle.IsChecked == true;

        SnapGridVisual.Visibility = (_isSettingsDrawerOpen && ov.SnapToGrid)
            ? Visibility.Visible
            : Visibility.Collapsed;

        EvaluateGameFocusVisibility(force: true);
        UpdateGamePillVisibility();
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void UpdateRateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls || sender is not Button btn || btn.Tag is not string raw)
        {
            return;
        }

        if (!int.TryParse(raw, out int rateMs))
        {
            return;
        }

        _settings.Overlay.UpdateRateMs = Math.Clamp(rateMs, 50, 1000);
        _client.UpdateRateMs = _settings.Overlay.UpdateRateMs;
        UpdateRateSegmentButtons(_settings.Overlay.UpdateRateMs);
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void StylePresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls || sender is not Button btn || btn.Tag is not string presetName)
        {
            return;
        }

        var theme = OverlayWidgetCatalog.GetTheme(presetName);
        _settings.Overlay.StylePreset = theme.Name;
        _settings.Overlay.BackgroundHex = theme.PanelBgHex;
        _settings.Overlay.BarStyle = theme.BarStyle;
        _settings.AccentColor = theme.AccentHex;

        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        ApplySettings(_settings, applyPositionAndSize: false);
        RenderAllEnabledWidgets(force: true);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void AutoHideModeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingDrawerControls || sender is not Button btn || btn.Tag is not string mode)
        {
            return;
        }

        _settings.Overlay.AutoHideMode = mode;
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        UpdateAutoHideSegmentButtons(mode);
        UpdateAutoHideVisualState(animate: false);
        PersistSettingsAndWidgetsIfSynced();
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _isUpdatingDrawerControls)
        {
            return;
        }

        double value = Math.Clamp(Math.Round(e.NewValue, 2), 0.25, 1.0);
        _settings.Overlay.Opacity = value;
        OpacityValueText.Text = $"{(int)Math.Round(value * 100)}%";
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        SyncAllWidgetHostContainers(applyPositionsAndSizes: false);
        UpdateAutoHideVisualState(animate: false);
        ScheduleDebouncedSettingsSave();
    }

    private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _isUpdatingDrawerControls)
        {
            return;
        }

        double value = Math.Clamp(Math.Round(e.NewValue, 2), 0.75, 1.50);
        _settings.Overlay.Scale = value;
        ScaleValueText.Text = $"{(int)Math.Round(value * 100)}%";
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        RenderAllEnabledWidgets(force: true);
        ScheduleDebouncedSettingsSave();
    }

    private void LayoutComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingDrawerControls || LayoutComboBox.SelectedItem is not OverlayLayoutPresetDto preset)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(preset.Id))
        {
            return;
        }

        bool preserveUnlocked = !_isClickThrough;
        if (preset.Overlay is not null)
        {
            var src = preset.Overlay;
            var dst = _settings.Overlay;
            dst.Opacity = src.Opacity;
            dst.Scale = src.Scale;
            dst.Width = src.Width;
            dst.MaxRows = src.MaxRows;
            dst.ShowDpsModule = src.ShowDpsModule;
            dst.ShowTimerModule = src.ShowTimerModule;
            dst.ShowHpsColumn = src.ShowHpsColumn;
            dst.ShowCritColumn = src.ShowCritColumn;
            dst.ShowTotalColumn = src.ShowTotalColumn;
            dst.ShowClassBadge = src.ShowClassBadge;
            dst.ShowFavoriteTimersOnly = src.ShowFavoriteTimersOnly;
            dst.ShowSkillIcons = src.ShowSkillIcons;
            dst.AutoHideMode = src.AutoHideMode;
            dst.MenuFadeOpacity = src.MenuFadeOpacity;
            dst.BarStyle = src.BarStyle;
            dst.BackgroundHex = src.BackgroundHex;
            dst.StylePreset = string.IsNullOrWhiteSpace(src.StylePreset) ? dst.StylePreset : src.StylePreset;
            dst.UpdateRateMs = src.UpdateRateMs > 0 ? src.UpdateRateMs : dst.UpdateRateMs;
            dst.ActiveLayoutId = preset.Id;

            if (src.Widgets is { Count: > 0 })
            {
                dst.Widgets = new Dictionary<string, OverlayWidgetStateDto>(src.Widgets, StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                GetOrCreateWidget("damage-meter").Enabled = src.ShowDpsModule;
                GetOrCreateWidget("timers").Enabled = src.ShowTimerModule;
            }

            if (preserveUnlocked)
            {
                dst.ClickThrough = false;
            }
        }
        else
        {
            _settings.Overlay.ActiveLayoutId = preset.Id;
        }

        if (!string.IsNullOrWhiteSpace(preset.AccentColor))
        {
            _settings.AccentColor = preset.AccentColor;
        }

        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        ApplySettings(_settings, applyPositionAndSize: true);
        RenderAllEnabledWidgets();
        string settingsJson = OverlayClient.SerializeSettingsSnapshot(_settings);
        string widgetsJson = OverlayClient.SerializeWidgetsSnapshot(_settings.Overlay);
        _ = ActivateLayoutWithUnlockPreservedAsync(preset.Id, preserveUnlocked, settingsJson, widgetsJson);
    }

    private async Task ActivateLayoutWithUnlockPreservedAsync(
        string layoutId,
        bool preserveUnlocked,
        string settingsJson,
        string widgetsJson)
    {
        bool ok = await _client.ActivateLayoutAsync(layoutId).ConfigureAwait(false);
        if (!ok || preserveUnlocked)
        {
            await _client.SaveSettingsJsonAsync(settingsJson).ConfigureAwait(false);
            await _client.SaveWidgetsJsonAsync(widgetsJson).ConfigureAwait(false);
        }
    }

    private void PopulateLayoutComboBox()
    {
        _isUpdatingDrawerControls = true;
        try
        {
            LayoutComboBox.Items.Clear();

            if (_layouts.Count == 0)
            {
                string fallbackId = string.IsNullOrWhiteSpace(_settings.Overlay.ActiveLayoutId)
                    ? "default-raid"
                    : _settings.Overlay.ActiveLayoutId;
                LayoutComboBox.Items.Add(new OverlayLayoutPresetDto { Id = fallbackId, Name = fallbackId });
                LayoutComboBox.SelectedIndex = 0;
                return;
            }

            int selectedIndex = 0;
            for (int i = 0; i < _layouts.Count; i++)
            {
                var preset = _layouts[i];
                LayoutComboBox.Items.Add(preset);
                if (string.Equals(preset.Id, _settings.Overlay.ActiveLayoutId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = i;
                }
            }

            LayoutComboBox.SelectedIndex = selectedIndex;
        }
        finally
        {
            _isUpdatingDrawerControls = false;
        }
    }

    private void SyncDrawerControlsFromSettings()
    {
        _isUpdatingDrawerControls = true;
        try
        {
            var ov = _settings.Overlay ?? new OverlaySettingsDto();
            foreach (var kvp in _widgetToggleButtons)
            {
                kvp.Value.IsChecked = IsWidgetEnabled(kvp.Key);
            }

            ToggleFavTimersOnly.IsChecked = ov.ShowFavoriteTimersOnly;
            ToggleSkillIcons.IsChecked = ov.ShowSkillIcons;
            ToggleTotalCol.IsChecked = ov.ShowTotalColumn;
            ToggleCritCol.IsChecked = ov.ShowCritColumn;
            ToggleHpsCol.IsChecked = ov.ShowHpsColumn;
            ToggleClassBadge.IsChecked = ov.ShowClassBadge;

            TimerPopupEnabledToggle.IsChecked = ov.TimerPopupEnabled;
            TogglePopupFieldBosses.IsChecked = ov.TimerPopupFieldBosses;
            TogglePopupWorldBosses.IsChecked = ov.TimerPopupWorldBosses;
            TogglePopupEvents.IsChecked = ov.TimerPopupEvents;
            ToggleTimersTabFavOnly.IsChecked = ov.ShowFavoriteTimersOnly;
            UpdateTimerPopupLeadButtons(ov.TimerPopupLeadSeconds);
            UpdateTimerPopupStayButtons(ov.TimerPopupStayAfterSpawnSeconds);

            double popupScale = GetTimerPopupScale(ov);
            TimerPopupScaleSlider.Value = popupScale;
            TimerPopupScaleValueText.Text = $"{(int)Math.Round(popupScale * 100)}%";

            VoiceAlertsToggle.IsChecked = _settings.VoiceAlertsEnabled;
            double voiceVol = Math.Clamp(_settings.VoiceVolume, 0.0, 1.0);
            VoiceVolumeSlider.Value = voiceVol;
            VoiceVolumeValueText.Text = $"{(int)Math.Round(voiceVol * 100)}%";

            OnlyShowInGameToggle.IsChecked = ov.OnlyShowInGame;
            SnapToGridToggle.IsChecked = ov.SnapToGrid;
            ShowGameButtonToggle.IsChecked = ov.ShowGameButton;

            double opacity = Math.Clamp(ov.Opacity, 0.25, 1.0);
            OpacitySlider.Value = opacity;
            OpacityValueText.Text = $"{(int)Math.Round(opacity * 100)}%";

            double scale = Math.Clamp(ov.Scale, 0.75, 1.50);
            ScaleSlider.Value = scale;
            ScaleValueText.Text = $"{(int)Math.Round(scale * 100)}%";

            UpdateRateSegmentButtons(ov.UpdateRateMs);
            UpdateAutoHideSegmentButtons(ov.AutoHideMode);
            UpdateStylePresetHighlights(ov.StylePreset);
            PopulateLayoutComboBox();
        }
        finally
        {
            _isUpdatingDrawerControls = false;
        }
    }

    private void UpdateRateSegmentButtons(int rateMs)
    {
        StyleSegmentButton(Rate50Btn, rateMs <= 50);
        StyleSegmentButton(Rate100Btn, rateMs is > 50 and <= 150);
        StyleSegmentButton(Rate250Btn, rateMs is > 150 and <= 350);
        StyleSegmentButton(Rate500Btn, rateMs is > 350 and <= 750);
        StyleSegmentButton(Rate1000Btn, rateMs > 750);
    }

    private void UpdateTimerPopupLeadButtons(int leadSeconds)
    {
        int safe = leadSeconds <= 0 ? 180 : leadSeconds;
        StyleSegmentButton(TimerLead60Btn, safe <= 90);
        StyleSegmentButton(TimerLead180Btn, safe is > 90 and <= 240);
        StyleSegmentButton(TimerLead300Btn, safe is > 240 and <= 450);
        StyleSegmentButton(TimerLead600Btn, safe > 450);
    }

    private void UpdateTimerPopupStayButtons(int staySeconds)
    {
        int safe = staySeconds <= 0 ? 45 : staySeconds;
        StyleSegmentButton(TimerStay30Btn, safe <= 37);
        StyleSegmentButton(TimerStay45Btn, safe is > 37 and <= 52);
        StyleSegmentButton(TimerStay60Btn, safe > 52);
    }

    private void UpdateAutoHideSegmentButtons(string? mode)
    {
        string normalized = OverlayWidgetCatalog.NormalizeAutoHideMode(mode);
        StyleSegmentButton(AutoHideMinimizedBtn, normalized == "minimized");
        StyleSegmentButton(AutoHideFadeBtn, normalized == "fade");
        StyleSegmentButton(AutoHideHideBtn, normalized == "hide");
        StyleSegmentButton(AutoHideOffBtn, normalized == "off");
    }

    private void UpdateStylePresetHighlights(string? activePreset)
    {
        string target = string.IsNullOrWhiteSpace(activePreset) ? "Default" : activePreset.Trim();
        foreach (var kvp in _stylePresetButtons)
        {
            bool active = string.Equals(kvp.Key, target, StringComparison.OrdinalIgnoreCase);
            kvp.Value.Background = GetFrozenBrush(active
                ? Color.FromArgb(0x38, 0x0E, 0xA5, 0xE9)
                : Color.FromRgb(0x13, 0x19, 0x28));
            kvp.Value.BorderBrush = GetFrozenBrush(active
                ? Color.FromRgb(0x38, 0xBD, 0xF8)
                : Color.FromArgb(0x28, 0x94, 0xA3, 0xB8));
        }
    }

    private void StyleSegmentButton(Button button, bool active)
    {
        button.Background = GetFrozenBrush(active
            ? Color.FromArgb(0x3D, 0x0E, 0xA5, 0xE9)
            : Color.FromRgb(0x15, 0x1B, 0x2B));
        button.BorderBrush = GetFrozenBrush(active
            ? Color.FromRgb(0x38, 0xBD, 0xF8)
            : Color.FromArgb(0x24, 0x94, 0xA3, 0xB8));
        button.Foreground = GetFrozenBrush(active
            ? Color.FromRgb(0xF8, 0xFA, 0xFC)
            : Color.FromRgb(0x94, 0xA3, 0xB8));
    }

    private void ScheduleDebouncedSettingsSave()
    {
        _settingsSaveDebounceTimer.Stop();
        _settingsSaveDebounceTimer.Start();
    }

    private void ScheduleDebouncedSingleWidgetSave(OverlayWidgetStateDto widget)
    {
        _pendingDebouncedWidgetSave = widget;
        _widgetSaveDebounceTimer.Stop();
        _widgetSaveDebounceTimer.Start();
    }

    private void PersistSingleWidgetImmediately(OverlayWidgetStateDto widget)
    {
        if (_isClosed || !_hasSyncedSettingsFromServer)
        {
            return;
        }

        var copy = new OverlayWidgetStateDto
        {
            Id = widget.Id,
            Category = widget.Category,
            Label = widget.Label,
            Enabled = widget.Enabled,
            X = widget.X,
            Y = widget.Y,
            W = widget.W,
            H = widget.H,
            BaseW = widget.BaseW,
            BaseH = widget.BaseH,
            Scale = widget.Scale,
            Opacity = widget.Opacity,
            ShowHeader = widget.ShowHeader,
            ShowBackground = widget.ShowBackground,
            CompactMode = widget.CompactMode,
            FontScale = widget.FontScale,
            MaxItems = widget.MaxItems,
            Options = new Dictionary<string, string>(widget.Options ?? new(), StringComparer.OrdinalIgnoreCase)
        };

        // Snapshot widgets payload on UI thread before handing off to ThreadPool (thread-safe!)
        string fallbackWidgetsJson = OverlayClient.SerializeWidgetsSnapshot(_settings.Overlay);

        _ = Task.Run(async () =>
        {
            bool singleOk = await _client.UpdateSingleWidgetAsync(copy).ConfigureAwait(false);
            if (!singleOk)
            {
                await _client.SaveWidgetsJsonAsync(fallbackWidgetsJson).ConfigureAwait(false);
            }
        });
    }

    private void PersistSettingsAndWidgetsIfSynced()
    {
        if (_isClosed || !_hasSyncedSettingsFromServer)
        {
            return;
        }

        // Snapshot immutable JSON strings on the UI thread to prevent concurrent collection mutation
        string settingsJson = OverlayClient.SerializeSettingsSnapshot(_settings);
        string widgetsJson = OverlayClient.SerializeWidgetsSnapshot(_settings.Overlay);

        _ = Task.Run(async () =>
        {
            await _client.SaveSettingsJsonAsync(settingsJson).ConfigureAwait(false);
            await _client.SaveWidgetsJsonAsync(widgetsJson).ConfigureAwait(false);
        });
    }

    // ==================== SETTINGS & THEME APPLICATION ====================

    private void ApplySettings(UserSettingsDto settings, bool applyPositionAndSize)
    {
        var ov = settings.Overlay ?? new OverlaySettingsDto();
        _activeTheme = OverlayWidgetCatalog.GetTheme(ov.StylePreset);
        _accentColor = ParseHexColor(
            string.IsNullOrWhiteSpace(settings.AccentColor) ? _activeTheme.AccentHex : settings.AccentColor,
            ParseHexColor(_activeTheme.AccentHex, Color.FromRgb(0x63, 0x66, 0xF1)));

        bool desiredTopmost = ov.AlwaysOnTop;
        if (Topmost != desiredTopmost)
        {
            Topmost = desiredTopmost;
        }

        if (IsLoaded && (_isOverlayDisabledByUser == ov.Enabled))
        {
            ApplyOverlayEnabledState(ov.Enabled, persist: false);
        }

        if (applyPositionAndSize)
        {
            if (ov.Enabled)
            {
                FitWindowToGameOrMonitor();
            }
            if (ov.ClickThrough != _isClickThrough)
            {
                ApplyClickThroughState(ov.ClickThrough, raiseEvent: true);
            }
        }

        SyncAllWidgetHostContainers(applyPositionAndSize);

        EvaluateGameFocusVisibility();
        UpdateGamePillVisibility();
        UpdateAutoHideVisualState(animate: false);
        SyncDrawerControlsFromSettings();
        SyncSelectedWidgetInspector();
        PositionAndScaleTimerPopupContainer();
        SyncTimerPopupHostVisibility();
    }

    // ==================== RENDER DISPATCHERS FOR ALL 35 WIDGETS ====================

    private double GetEffectiveFontMultiplier(OverlayWidgetStateDto state)
    {
        double widgetFont = Math.Clamp(state.FontScale <= 0 ? 1.0 : state.FontScale, 0.65, 1.80);
        double globalScale = Math.Clamp(_settings.Overlay?.Scale ?? 1.0, 0.75, 1.50);
        return Math.Clamp(widgetFont * globalScale, 0.70, 2.00);
    }

    private double ReadableFont(OverlayWidgetStateDto state, double basePx, double minPx = 10.5, double maxPx = 18.0) =>
        Math.Round(Math.Clamp(basePx * GetEffectiveFontMultiplier(state), minPx, maxPx), 1);

    private static int ComputeVisibleRows(int widgetH, bool showHeader, double headerReserve, double rowHeight, int maxConfigured)
    {
        double reserve = showHeader ? headerReserve : 16.0;
        int byHeight = Math.Max(1, (int)((widgetH - reserve) / Math.Max(16.0, rowHeight)));
        return Math.Clamp(byHeight, 1, Math.Max(1, maxConfigured));
    }

    private void RenderAllEnabledWidgets(bool force = false)
    {
        foreach (var def in OverlayWidgetCatalog.All)
        {
            if (IsWidgetEnabled(def.Id))
            {
                RenderWidget(def.Id, force: force);
            }
        }
    }

    private bool IsCanvasHiddenForRender =>
        !_initialRenderReady
        || _hiddenByGameFocus
        || Visibility != Visibility.Visible
        || OverlayCanvas.Visibility != Visibility.Visible
        || OverlayCanvas.Opacity < 0.02;

    private void RenderTimeSensitiveWidgets()
    {
        if (IsCanvasHiddenForRender)
        {
            return;
        }

        // Core time-driven widgets + live expiring/countdown telemetry widgets
        // (signature cache inside RenderWidget guarantees idle widgets NEVER touch the visual tree!)
        RenderWidgetIfEnabled("timers");
        RenderWidgetIfEnabled("event-alerts");
        RenderWidgetIfEnabled("clock");
        RenderWidgetIfEnabled("pvp-hud");
        RenderWidgetIfEnabled("flight-time");
        RenderWidgetIfEnabled("ping");
        RenderWidgetIfEnabled("character-card");
        RenderWidgetIfEnabled("tracker-map");
        RenderWidgetIfEnabled("loot-popup");
        RenderWidgetIfEnabled("loss-of-control");
        RenderWidgetIfEnabled("buffs");
        RenderWidgetIfEnabled("debuffs");
        RenderWidgetIfEnabled("target-buffs");
        RenderWidgetIfEnabled("target-debuffs");
        RenderWidgetIfEnabled("party-debuffs");
        RenderWidgetIfEnabled("action-bars");
        RenderWidgetIfEnabled("class-stacks");
        RenderWidgetIfEnabled("skill-popups");
    }

    private void RenderCombatAndHealthWidgets()
    {
        if (IsCanvasHiddenForRender)
        {
            return;
        }

        foreach (var id in CombatAndHealthWidgetIds)
        {
            RenderWidgetIfEnabled(id);
        }
    }

    private void RenderWorldTelemetryWidgets()
    {
        if (IsCanvasHiddenForRender)
        {
            return;
        }

        foreach (var id in WorldTelemetryWidgetIds)
        {
            RenderWidgetIfEnabled(id);
        }
    }

    private void RenderWidgetIfEnabled(string id, bool force = false)
    {
        if (IsWidgetEnabled(id))
        {
            RenderWidget(id, force: force);
        }
    }

    private void RenderWidget(string id, bool force = false)
    {
        var def = OverlayWidgetCatalog.GetDefinition(id);
        if (def is null)
        {
            return;
        }

        var host = GetOrCreateWidgetHost(def);
        var state = GetOrCreateWidget(id);
        bool isEn = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase);
        bool editPreview = !_isClickThrough;

        // 1. Per-widget deterministic signature cache — skip visual tree teardown when displayed data is unchanged!
        string sig = ComputeWidgetSignature(id, state, isEn, editPreview);
        if (!force
            && _lastWidgetSignatures.TryGetValue(id, out var prevSig)
            && string.Equals(prevSig, sig, StringComparison.Ordinal))
        {
            return;
        }

        // 2. Minimum 180ms redraw throttle per widget in live Play Mode to eliminate DWM layered-HWND flicker bursts
        long nowTick = Environment.TickCount64;
        if (!force
            && !editPreview
            && _lastWidgetRenderTickMs.TryGetValue(id, out long lastTick)
            && (nowTick - lastTick) < MinWidgetRedrawIntervalMs)
        {
            return;
        }

        _lastWidgetSignatures[id] = sig;
        _lastWidgetRenderTickMs[id] = nowTick;

        bool standbyTransparent = false;
        UIElement? content;
        string? prevRenderWidget = _activeRenderWidgetId;
        _activeRenderWidgetId = id;
        try
        {
            content = id switch
            {
                // Combat (10)
                "action-bars" => BuildActionBarsWidget(state, isEn, editPreview),
                "class-stacks" => BuildClassStacksWidget(state, isEn, editPreview),
                "damage-meter" => BuildDamageMeterWidget(state, isEn, editPreview),
                "damage-numbers" => BuildDamageNumbersWidget(state, isEn, editPreview),
                "damage-taken" => BuildDamageTakenWidget(state, isEn, editPreview),
                "death-recap" => BuildDeathRecapWidget(state, isEn, editPreview),
                "loss-of-control" => BuildLossOfControlWidget(state, isEn, editPreview, out standbyTransparent),
                "pvp-hud" => BuildPvpHudWidget(state, isEn, editPreview),
                "skill-popups" => BuildSkillPopupsWidget(state, isEn, editPreview),
                "training-dummy" => BuildTrainingDummyWidget(state, isEn, editPreview),

                // Health and party (11)
                "boss-health" => BuildBossHealthWidget(state, isEn, editPreview),
                "buffs" => BuildAuraStripWidget(state, isEn, "BUFFS", GetLiveAuraItems("buffs"), isDebuff: false, editPreview),
                "debuffs" => BuildAuraStripWidget(state, isEn, "DEBUFFS", GetLiveAuraItems("debuffs"), isDebuff: true, editPreview),
                "party-debuffs" => BuildPartyDebuffsWidget(state, isEn, editPreview),
                "party-frames" => BuildPartyFramesWidget(state, isEn, editPreview),
                "player-health" => BuildPlayerHealthWidget(state, isEn, editPreview),
                "player-stamina" => BuildPlayerStaminaWidget(state, isEn, editPreview),
                "target-buffs" => BuildAuraStripWidget(state, isEn, isEn ? "TARGET BUFFS" : "ZIEL-BUFFS", GetLiveAuraItems("target-buffs"), isDebuff: false, editPreview),
                "target-debuffs" => BuildAuraStripWidget(state, isEn, isEn ? "TARGET DEBUFFS" : "ZIEL-DEBUFFS", GetLiveAuraItems("target-debuffs"), isDebuff: true, editPreview),
                "target-health" => BuildTargetHealthWidget(state, isEn, editPreview),
                "target-player" => BuildTargetPlayerWidget(state, isEn, editPreview),

                // World and travel (8)
                "event-alerts" => BuildEventAlertsWidget(state, isEn, editPreview),
                "flight-time" => BuildFlightTimeWidget(state, isEn, editPreview),
                "hidden-cubes" => BuildHiddenCubesWidget(state, isEn, editPreview),
                "loot-popup" => BuildLootPopupWidget(state, isEn, editPreview, out standbyTransparent),
                "loot-tracker" => BuildLootTrackerWidget(state, isEn, editPreview),
                "timers" => BuildTimersWidget(state, isEn),
                "tracker" => BuildTrackerWidget(state, isEn, editPreview),
                "tracker-map" => BuildTrackerMapWidget(state, isEn),

                // Status (6)
                "checklist" => BuildChecklistWidget(state, isEn),
                "clock" => BuildClockWidget(state),
                "currencies" => BuildCurrenciesWidget(state, isEn),
                "party-check" => BuildPartyCheckWidget(state, isEn, editPreview),
                "ping" => BuildPingWidget(state),
                "character-card" => BuildCharacterCardWidget(state, isEn, editPreview),
                _ => new TextBlock { Text = def.Label, Foreground = Brushes.White }
            };
        }
        finally
        {
            _activeRenderWidgetId = prevRenderWidget;
        }

        bool effectiveStandby = standbyTransparent && !editPreview;
        if (effectiveStandby)
        {
            _transparentStandbyWidgets.Add(id);
        }
        else
        {
            _transparentStandbyWidgets.Remove(id);
        }

        ApplyWidgetCardSurfaceChrome(host, state, forceTransparentStandby: effectiveStandby);
        host.BodyHost.Children.Clear();
        if (content is not null)
        {
            host.BodyHost.Children.Add(content);
        }
    }

    // ==================== UNIFIED LIVE TELEMETRY & SIGNATURE ENGINE ====================

    private double GetTelemetryAgeSeconds()
    {
        if (_lastTelemetryReceivedUtc == DateTime.MinValue)
        {
            return 0.0;
        }

        return Math.Clamp((DateTime.UtcNow - _lastTelemetryReceivedUtc).TotalSeconds, 0.0, 30.0);
    }

    private double GetLiveRemainingSeconds(TelemetryBuffItemDto item)
    {
        if (!string.IsNullOrWhiteSpace(item.ExpiresUtc)
            && DateTime.TryParse(
                item.ExpiresUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var expiresUtc))
        {
            return Math.Max(0.0, (expiresUtc - DateTime.UtcNow).TotalSeconds);
        }

        if (item.RemainingSeconds > 0)
        {
            return Math.Max(0.0, item.RemainingSeconds - GetTelemetryAgeSeconds());
        }

        return 0.0;
    }

    private double GetLiveCooldownRemainingSeconds(TelemetryActionCooldownDto cd)
    {
        if (cd.RemainingSeconds <= 0.05)
        {
            return 0.0;
        }

        return Math.Max(0.0, cd.RemainingSeconds - GetTelemetryAgeSeconds());
    }

    private List<TelemetryBuffItemDto> GetActiveLossOfControlItems()
    {
        var merged = new List<TelemetryBuffItemDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IEnumerable<TelemetryBuffItemDto> raw = (_latestTelemetry.LossOfControl ?? [])
            .Concat(_latestTelemetry.LossOfControlEffects ?? []);

        foreach (var item in raw)
        {
            if (item is null) continue;
            double rem = GetLiveRemainingSeconds(item);
            if (rem <= 0.05) continue;

            string key = $"{item.SkillCode}|{item.DisplayName}|{item.TargetName}|{item.IsSelfAny}";
            if (seen.Add(key))
            {
                merged.Add(item);
            }
        }

        return merged
            .OrderByDescending(c => c.IsSelfAny)
            .ThenByDescending(GetLiveRemainingSeconds)
            .ToList();
    }

    private List<TelemetryBuffItemDto> GetLiveAuraItems(string widgetId)
    {
        IEnumerable<TelemetryBuffItemDto> source = widgetId switch
        {
            "buffs" => (_latestTelemetry.Buffs is { Count: > 0 } b)
                ? b
                : (_latestTelemetry.ActiveBuffs ?? []).Where(a => a.IsSelfAny && !a.IsDebuff && !a.IsLossOfControl),
            "debuffs" => (_latestTelemetry.Debuffs is { Count: > 0 } d)
                ? d
                : (_latestTelemetry.ActiveDebuffs ?? []).Where(a => a.IsSelfAny),
            "target-buffs" => (_latestTelemetry.TargetBuffs is { Count: > 0 } tb)
                ? tb
                : (_latestTelemetry.ActiveBuffs ?? []).Where(a =>
                    !a.IsSelfAny && !a.IsDebuff && !a.IsLossOfControl
                    && (_latestTelemetry.ActiveTargetId == 0 || a.TargetId == _latestTelemetry.ActiveTargetId)),
            "target-debuffs" => (_latestTelemetry.TargetDebuffs is { Count: > 0 } td)
                ? td
                : (_latestTelemetry.ActiveDebuffs ?? []).Where(a =>
                    !a.IsSelfAny
                    && (_latestTelemetry.ActiveTargetId == 0 || a.TargetId == _latestTelemetry.ActiveTargetId)),
            _ => []
        };

        var active = new List<TelemetryBuffItemDto>();
        foreach (var a in source)
        {
            if (a is null) continue;
            bool hasFiniteTimer = a.RemainingSeconds > 0 || a.DurationSeconds > 0 || a.TotalSeconds > 0 || a.DurationMs > 0 || !string.IsNullOrWhiteSpace(a.ExpiresUtc);
            if (hasFiniteTimer && GetLiveRemainingSeconds(a) <= 0.05)
            {
                continue;
            }
            active.Add(a);
        }

        return active;
    }

    private List<TelemetrySkillPopupDto> GetActiveSkillPopups()
    {
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var list = new List<TelemetrySkillPopupDto>();
        foreach (var p in _latestTelemetry.SkillPopups ?? [])
        {
            if (p is null) continue;
            if (p.TimestampMs > 0 && (nowMs - p.TimestampMs) > 8000)
            {
                continue;
            }
            list.Add(p);
        }
        return list;
    }

    private static int RarityRank(string? rarity) => (rarity ?? "").Trim().ToLowerInvariant() switch
    {
        "common" or "normal" => 1,
        "rare" or "superior" => 2,
        "special" or "fabled" => 3,
        "unique" or "eternal" => 4,
        "heroic" or "mythic" or "legendary" => 5,
        _ => 2
    };

    private AbyssLootOverlayDto? GetFreshLiveLootPopup(string? minRarity = null)
    {
        var nowUtc = DateTime.UtcNow;
        int minRank = string.IsNullOrWhiteSpace(minRarity) ? 1 : RarityRank(minRarity);
        AbyssLootOverlayDto? best = null;
        DateTime bestTs = DateTime.MinValue;

        void Consider(AbyssLootOverlayDto candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate.ItemName)) return;
            if (RarityRank(candidate.Rarity) < minRank) return;
            if (!TryParseUtcTimestamp(candidate.TimestampUtc, out var tsUtc)) return;

            double ageSeconds = (nowUtc - tsUtc).TotalSeconds;
            if (ageSeconds < -5.0 || ageSeconds > LootPopupFreshWindowSeconds)
            {
                return;
            }

            if (best is null || tsUtc > bestTs)
            {
                best = candidate;
                bestTs = tsUtc;
            }
        }

        foreach (var l in _recentLoot)
        {
            Consider(l);
        }

        foreach (var t in _latestTelemetry.RecentLootPopups ?? [])
        {
            if (t is null || string.IsNullOrWhiteSpace(t.DisplayName)) continue;
            Consider(new AbyssLootOverlayDto
            {
                ItemName = t.DisplayName,
                Rarity = t.Rarity,
                IconUrl = t.IconUrl,
                Quantity = t.Quantity,
                EstimatedKinah = t.EstimatedKinah,
                Source = t.Source,
                TimestampUtc = t.TimestampUtc
            });
        }

        return best;
    }

    private List<AbyssLootOverlayDto> GetMergedSessionLoot()
    {
        var merged = new List<AbyssLootOverlayDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddItem(AbyssLootOverlayDto it)
        {
            if (string.IsNullOrWhiteSpace(it.ItemName)) return;
            string key = $"{it.ItemName}|{it.Quantity}|{it.TimestampUtc}|{it.Source}";
            if (seen.Add(key))
            {
                merged.Add(it);
            }
        }

        foreach (var t in _latestTelemetry.RecentLootPopups ?? [])
        {
            if (t is null || string.IsNullOrWhiteSpace(t.DisplayName)) continue;
            AddItem(new AbyssLootOverlayDto
            {
                ItemName = t.DisplayName,
                Rarity = t.Rarity,
                IconUrl = t.IconUrl,
                Quantity = t.Quantity,
                EstimatedKinah = t.EstimatedKinah,
                Source = t.Source,
                TimestampUtc = t.TimestampUtc
            });
        }

        foreach (var l in _recentLoot)
        {
            AddItem(l);
        }

        return merged;
    }

    private static bool TryParseUtcTimestamp(string? raw, out DateTime utc)
    {
        utc = DateTime.MinValue;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        return DateTime.TryParse(
            raw.Trim(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out utc);
    }

    private List<TelemetryPartyMemberDto> GetMergedLivePartyMembers(bool editPreview)
    {
        var byName = new Dictionary<string, TelemetryPartyMemberDto>(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<TelemetryPartyMemberDto>();

        TelemetryPartyMemberDto GetOrAdd(string name)
        {
            string trimmed = name.Trim();
            if (!byName.TryGetValue(trimmed, out var existing))
            {
                existing = new TelemetryPartyMemberDto { Name = trimmed };
                byName[trimmed] = existing;
                ordered.Add(existing);
            }
            return existing;
        }

        // 1. Primary source: PartyFrames (richest live HP / IsReady / InCombat / IsDead / IsLeader / CP / GS)
        foreach (var pf in _latestTelemetry.PartyFrames ?? [])
        {
            if (pf is null || string.IsNullOrWhiteSpace(pf.Name)) continue;
            var m = GetOrAdd(pf.Name);
            m.EntityId = pf.EntityId != 0 ? pf.EntityId : m.EntityId;
            if (!string.IsNullOrWhiteSpace(pf.ClassName)) m.ClassName = pf.ClassName;
            if (!string.IsNullOrWhiteSpace(pf.ClassIconUrl)) m.ClassIconUrl = pf.ClassIconUrl;
            if (!string.IsNullOrWhiteSpace(pf.Role)) m.Role = pf.Role;
            m.HpCurrent = pf.HpCurrent;
            m.HpMax = pf.HpMax;
            m.HpPercent = pf.HpPercent;
            if (pf.CombatPower > 0) m.CombatPower = pf.CombatPower;
            if (pf.GearScore > 0) m.GearScore = pf.GearScore;
            if (pf.Dps > 0) m.Dps = pf.Dps;
            m.IsLeader = m.IsLeader || pf.IsLeader;
            m.IsSelf = m.IsSelf || pf.IsSelf;
            m.IsReady = pf.IsReady;
            m.InCombat = m.InCombat || pf.InCombat;
            // When HpMax == 0, no HP packet has arrived yet — do NOT mark active teammates dead!
            m.IsDead = pf.IsDead || (pf.HpMax > 0 && pf.HpCurrent <= 0);
            m.ActiveDebuffCount = Math.Max(m.ActiveDebuffCount, pf.ActiveDebuffCount);
            if (!string.IsNullOrWhiteSpace(pf.LastSeenUtc)) m.LastSeenUtc = pf.LastSeenUtc;
        }

        // 2. Secondary source: PartyMembers (captures group roster even before HP frames arrive)
        foreach (var pm in _latestTelemetry.PartyMembers ?? [])
        {
            if (pm is null || string.IsNullOrWhiteSpace(pm.Name)) continue;
            bool isNew = !byName.ContainsKey(pm.Name.Trim());
            var m = GetOrAdd(pm.Name);
            if (m.EntityId == 0 && pm.EntityId != 0) m.EntityId = pm.EntityId;
            if (string.IsNullOrWhiteSpace(m.ClassName) && !string.IsNullOrWhiteSpace(pm.ClassName)) m.ClassName = pm.ClassName;
            if (string.IsNullOrWhiteSpace(m.ClassIconUrl) && !string.IsNullOrWhiteSpace(pm.ClassIconUrl)) m.ClassIconUrl = pm.ClassIconUrl;
            if (string.IsNullOrWhiteSpace(m.Role) && !string.IsNullOrWhiteSpace(pm.Role)) m.Role = pm.Role;
            if (m.CombatPower <= 0 && pm.CombatPower > 0) m.CombatPower = pm.CombatPower;
            if (m.GearScore <= 0 && pm.GearScore > 0) m.GearScore = pm.GearScore;
            if (m.Dps <= 0 && pm.Dps > 0) m.Dps = pm.Dps;
            m.IsLeader = m.IsLeader || pm.IsLeader;
            m.IsSelf = m.IsSelf || pm.IsSelf;
            if (isNew)
            {
                m.IsReady = pm.IsReady;
                m.HpPercent = pm.HpPercent > 0 ? pm.HpPercent : 100.0;
            }
            m.InCombat = m.InCombat || pm.InCombat;
            m.IsDead = m.IsDead || pm.IsDead;
            if (string.IsNullOrWhiteSpace(m.LastSeenUtc) && !string.IsNullOrWhiteSpace(pm.LastSeenUtc)) m.LastSeenUtc = pm.LastSeenUtc;
        }

        // 3. Merge live Snapshot Combatants (adds live DPS + ensures combat participants appear in roster)
        bool encounterInCombat = _latestSnapshot.InCombat || _latestTelemetry.InCombat;
        foreach (var c in _latestSnapshot.Combatants ?? [])
        {
            if (c is null || string.IsNullOrWhiteSpace(c.Name)) continue;
            bool isNew = !byName.ContainsKey(c.Name.Trim());
            var m = GetOrAdd(c.Name);
            if (string.IsNullOrWhiteSpace(m.ClassName) && !string.IsNullOrWhiteSpace(c.ClassName)) m.ClassName = c.ClassName;
            if (string.IsNullOrWhiteSpace(m.ClassIconUrl) && !string.IsNullOrWhiteSpace(c.ClassIconUrl)) m.ClassIconUrl = c.ClassIconUrl;
            if (string.IsNullOrWhiteSpace(m.Role) && !string.IsNullOrWhiteSpace(c.Role)) m.Role = c.Role;
            m.IsSelf = m.IsSelf || c.IsSelf;
            if (c.Dps > m.Dps) m.Dps = c.Dps;
            if (encounterInCombat && (c.Dps > 0 || c.TotalDamage > 0 || c.TotalHealing > 0))
            {
                m.InCombat = true;
                if (c.Dps > 0 && m.HpMax <= 0)
                {
                    m.IsDead = false;
                }
            }
            if (isNew)
            {
                m.HpPercent = 100.0;
                m.IsReady = true;
            }
        }

        // Enrich self character CP/GS if detected
        string selfName = GetActiveCharacterName(editPreview: false);
        int selfCp = GetActiveCharacterCp();
        int selfGs = GetActiveCharacterGs();
        foreach (var m in ordered)
        {
            if (m.IsSelf || (!string.IsNullOrWhiteSpace(selfName) && !string.Equals(selfName, "AetherLog", StringComparison.OrdinalIgnoreCase) && string.Equals(m.Name, selfName, StringComparison.OrdinalIgnoreCase)))
            {
                m.IsSelf = true;
                if (m.CombatPower <= 0 && selfCp > 0) m.CombatPower = selfCp;
                if (m.GearScore <= 0 && selfGs > 0) m.GearScore = selfGs;
            }
        }

        // Filter out unnamed ghost summon/placeholder entities (e.g. "Cleric #3044") whenever at least 1 real named player exists
        if (ordered.Any(m => !IsPlaceholderEntityName(m.Name)))
        {
            ordered.RemoveAll(m => IsPlaceholderEntityName(m.Name));
        }

        if (ordered.Count == 0 && editPreview)
        {
            ordered =
            [
                new TelemetryPartyMemberDto { Name = GetActiveCharacterName(true), ClassName = GetActiveCharacterClass(true), Role = "DPS", HpPercent = 96, CombatPower = Math.Max(selfCp, 3_620_000), GearScore = Math.Max(selfGs, 1620), IsSelf = true, IsLeader = true, IsReady = true, InCombat = false },
                new TelemetryPartyMemberDto { Name = "Kratos", ClassName = "Templar", Role = "Tank", HpPercent = 88, CombatPower = 3_410_000, GearScore = 1590, IsReady = true, InCombat = true },
                new TelemetryPartyMemberDto { Name = "Lyra", ClassName = "Sorcerer", Role = "DPS", HpPercent = 100, CombatPower = 3_540_000, GearScore = 1605, IsReady = true },
                new TelemetryPartyMemberDto { Name = "Seraphine", ClassName = "Cleric", Role = "Healer", HpPercent = 92, CombatPower = 3_180_000, GearScore = 1545, IsReady = false }
            ];
        }

        return ordered
            .OrderByDescending(m => m.IsSelf)
            .ThenByDescending(m => m.IsLeader)
            .ThenByDescending(m => m.Dps)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<CombatantDto> FilterRealCombatants(List<CombatantDto>? raw)
    {
        if (raw is null || raw.Count == 0)
        {
            return [];
        }

        bool hasRealNamedPlayer = raw.Any(c => c is not null && !string.IsNullOrWhiteSpace(c.Name) && !IsPlaceholderEntityName(c.Name));
        if (!hasRealNamedPlayer)
        {
            return raw.Where(c => c is not null).ToList();
        }

        return raw.Where(c => c is not null && !IsPlaceholderEntityName(c.Name)).ToList();
    }

    private static (string Glyph, Color Color, string LabelDe, string LabelEn) GetPartyMemberStatus(TelemetryPartyMemberDto m, bool encounterInCombat)
    {
        // Active DPS during combat proves the teammate is alive & fighting
        if (encounterInCombat && m.Dps > 0)
        {
            return ("⚔", Color.FromRgb(0x38, 0xBD, 0xF8), "Kampf", "Combat");
        }

        // Never mark dead when HpMax <= 0 unless explicitly flagged dead
        if (m.IsDead || (m.HpMax > 0 && m.HpCurrent <= 0))
        {
            return ("✕", Color.FromRgb(0xF8, 0x71, 0x71), "Tot", "Dead");
        }

        if (m.InCombat)
        {
            return ("⚔", Color.FromRgb(0x38, 0xBD, 0xF8), "Kampf", "Combat");
        }

        if (m.IsReady)
        {
            return ("✓", Color.FromRgb(0x4A, 0xDE, 0x80), "Bereit", "Ready");
        }

        return ("○", Color.FromRgb(0xFA, 0xCC, 0x15), "Wartet", "Waiting");
    }

    private List<TimerEventItemDto> GetFactionFilteredTimers()
    {
        if (_timers.Count == 0)
        {
            return [];
        }

        string playerFaction = (_detectedCharacter?.Profile?.Faction ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(playerFaction))
        {
            return _timers;
        }

        return _timers.Where(t => MatchesPlayerFactionFilter(t, playerFaction)).ToList();
    }

    private string ComputeWidgetSignature(string id, OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        var sb = new System.Text.StringBuilder(256);
        sb.Append(id).Append('|')
          .Append(state.W).Append('x').Append(state.H).Append('|')
          .Append(state.ShowHeader ? '1' : '0')
          .Append(state.ShowBackground ? '1' : '0')
          .Append(state.CompactMode ? '1' : '0')
          .Append(isEn ? 'E' : 'D')
          .Append(editPreview ? 'P' : 'L').Append('|')
          .Append(Math.Round(state.FontScale, 2)).Append('|')
          .Append(Math.Round(ov.Scale, 2)).Append('|')
          .Append(state.MaxItems).Append('|')
          .Append(_activeTheme.Name).Append('|')
          .Append(_accentColor.ToString()).Append('|');

        if (state.Options is { Count: > 0 })
        {
            foreach (var kv in state.Options.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
            }
        }
        sb.Append("##");

        switch (id)
        {
            case "damage-meter":
            {
                bool viewingHist = _selectedHistoryIndex >= 0 && _selectedHistoryIndex < _combatHistory.Count;
                sb.Append(_isConnected ? '1' : '0').Append('|')
                  .Append(_selectedHistoryIndex).Append('/').Append(_combatHistory.Count).Append('|')
                  .Append(_latestSnapshot.BossKilledHold ? 'H' : '-').Append('|')
                  .Append(ov.ShowTotalColumn ? '1' : '0')
                  .Append(ov.ShowCritColumn ? '1' : '0')
                  .Append(ov.ShowHpsColumn ? '1' : '0')
                  .Append(ov.ShowClassBadge ? '1' : '0')
                  .Append(ov.ShowSkillIcons ? '1' : '0').Append('|')
                  .Append(ov.BarStyle).Append('|');

                if (viewingHist)
                {
                    var h = _combatHistory[_selectedHistoryIndex];
                    sb.Append("HIST:").Append(h.Id).Append('|').Append(h.TimestampUtc).Append('|')
                      .Append((int)h.DurationSeconds).Append('|').Append((long)h.PartyDps).Append('|')
                      .Append(h.Combatants?.Count ?? 0);
                }
                else
                {
                    sb.Append(_latestSnapshot.EncounterName).Append('|')
                      .Append(_latestSnapshot.Mode).Append('|')
                      .Append(_latestSnapshot.InCombat ? '1' : '0').Append('|')
                      .Append((int)_latestSnapshot.DurationSeconds).Append('|')
                      .Append((long)_latestSnapshot.PartyDps).Append('|')
                      .Append(_latestSnapshot.BossMaxHp).Append('|')
                      .Append(Math.Round(_latestSnapshot.BossHpPercent, 1)).Append('|');
                    foreach (var c in FilterRealCombatants(_latestSnapshot.Combatants).Take(12))
                    {
                        sb.Append(c.Name).Append(':').Append(c.ClassName).Append(':')
                          .Append((long)c.Dps).Append(':').Append(c.TotalDamage).Append(':')
                          .Append((int)c.CritPercent).Append(':').Append((int)c.MultihitPercent).Append(':')
                          .Append((long)c.Hps).Append(';');
                    }
                    sb.Append("P=");
                    foreach (var p in GetMergedLivePartyMembers(editPreview).Take(8))
                    {
                        sb.Append(p.Name).Append(':').Append(p.ClassName).Append(':')
                          .Append(p.IsLeader ? 'L' : '-').Append(p.IsReady ? 'R' : '-')
                          .Append(p.InCombat ? 'C' : '-').Append(p.IsDead ? 'D' : '-').Append(';');
                    }
                }
                break;
            }
            case "action-bars":
            {
                foreach (var sk in (_latestTelemetry.ActionBarCooldowns ?? []).Take(12))
                {
                    double rem = GetLiveCooldownRemainingSeconds(sk);
                    sb.Append(sk.SkillCode).Append(':').Append(sk.DisplayName).Append(':')
                      .Append(sk.Hotkey).Append(':').Append(Math.Round(rem, 1)).Append(';');
                }
                if ((_latestTelemetry.ActionBarCooldowns?.Count ?? 0) == 0 && _detectedCharacter?.Profile is { } prof)
                {
                    sb.Append("prof:").Append(prof.Name).Append(':').Append(prof.Skills?.Count ?? 0).Append(':').Append(prof.StigmaSkills?.Count ?? 0);
                }
                break;
            }
            case "class-stacks":
            {
                var st = (_latestTelemetry.ClassStacks ?? []).FirstOrDefault();
                if (st is not null)
                {
                    sb.Append(st.DisplayName).Append(':').Append(st.Stacks).Append('/').Append(st.MaxStacks)
                      .Append(':').Append(Math.Round(GetLiveRemainingSeconds(st), 1));
                }
                break;
            }
            case "damage-numbers":
            {
                foreach (var h in (_latestTelemetry.RecentDamageNumbers ?? []).TakeLast(8))
                {
                    sb.Append(h.TimestampMs).Append(':').Append(h.SkillCode).Append(':').Append(h.Amount)
                      .Append(h.IsCrit ? 'C' : '-').Append(h.IsDouble ? 'D' : '-').Append(h.IsMulti ? 'M' : '-').Append(';');
                }
                sb.Append("ev=").Append(_latestSnapshot.RecentEvents?.Count ?? 0);
                if (_latestSnapshot.RecentEvents is { Count: > 0 } evs)
                {
                    var last = evs[^1];
                    sb.Append(':').Append(last.Timestamp).Append(':').Append(last.Amount).Append(':').Append(last.Skill);
                }
                break;
            }
            case "damage-taken":
            {
                sb.Append(_latestTelemetry.DamageTakenTotal).Append(':').Append((long)_latestTelemetry.DamageTakenDps).Append('|');
                var list = (_latestTelemetry.DamageTakenRecap?.Count > 0 ? _latestTelemetry.DamageTakenRecap : _latestTelemetry.DeathRecap) ?? [];
                foreach (var e in list.Take(6))
                {
                    sb.Append(e.Timestamp).Append(':').Append(e.DisplaySource).Append(':').Append(e.DisplaySkill).Append(':').Append(e.Amount).Append(';');
                }
                break;
            }
            case "death-recap":
            {
                var list = (_latestTelemetry.DeathRecap?.Count > 0 ? _latestTelemetry.DeathRecap : _latestTelemetry.DamageTakenRecap) ?? [];
                foreach (var e in list.TakeLast(8))
                {
                    sb.Append(e.Timestamp).Append(':').Append(e.DisplaySource).Append(':').Append(e.DisplaySkill).Append(':').Append(e.Amount).Append(';');
                }
                break;
            }
            case "loss-of-control":
            {
                foreach (var cc in GetActiveLossOfControlItems().Take(3))
                {
                    sb.Append(cc.SkillCode).Append(':').Append(cc.EffectiveCcCategory).Append(':').Append(cc.DisplayName)
                      .Append(':').Append(Math.Round(GetLiveRemainingSeconds(cc), 1)).Append(';');
                }
                break;
            }
            case "pvp-hud":
            {
                var arena = _latestPvp.ActiveArenaMatch ?? _latestPvp.Diagnostics?.ActiveArenaMatch;
                var abyss = _latestPvp.ActiveAbyssSession;
                var sum = _latestTelemetry.PvpSummary;
                sb.Append(arena?.OpponentName).Append(':').Append(arena?.DamageDealt).Append(':').Append(arena?.DamageTaken).Append('|')
                  .Append(abyss?.Zone).Append(':').Append(abyss?.Kills).Append(':').Append(abyss?.Deaths).Append(':').Append(abyss?.EffectiveApGained).Append('|')
                  .Append(sum?.InAbyss).Append(':').Append(sum?.Kills).Append(':').Append(sum?.Deaths).Append(':').Append(sum?.ApGained).Append('|')
                  .Append(ResolveDetectedAbyssOpponentServer(editPreview)).Append('|')
                  .Append(_latestPvp.ArenaMatches.Count);
                break;
            }
            case "skill-popups":
            {
                foreach (var p in GetActiveSkillPopups().Take(2))
                {
                    sb.Append(p.Id).Append(':').Append(p.DisplaySkill).Append(':').Append(p.Tag).Append(':').Append(p.Amount).Append(':').Append(p.TimestampMs).Append(';');
                }
                break;
            }
            case "training-dummy":
            {
                var d = _latestTelemetry.TrainingDummy;
                if (d is not null)
                {
                    sb.Append(d.IsActive ? '1' : '0').Append(':').Append(d.TargetName).Append(':')
                      .Append((long)d.Dps).Append(':').Append(d.TotalDamage).Append(':')
                      .Append((int)d.DurationSeconds).Append(':').Append(Math.Round(d.CritPercent, 1));
                }
                break;
            }
            case "boss-health":
            {
                var b = _latestTelemetry.BossHealth;
                sb.Append(b?.Name).Append(':').Append(b?.EffectiveCurrent).Append('/').Append(b?.EffectiveMax).Append(':').Append(Math.Round(b?.Percent ?? 0, 1))
                  .Append('|').Append(_latestSnapshot.EncounterName).Append(':').Append(_latestSnapshot.BossCurrentHp).Append('/').Append(_latestSnapshot.BossMaxHp).Append(':').Append(Math.Round(_latestSnapshot.BossHpPercent, 1));
                break;
            }
            case "buffs":
            case "debuffs":
            case "target-buffs":
            case "target-debuffs":
            {
                foreach (var a in GetLiveAuraItems(id).Take(14))
                {
                    sb.Append(a.SkillCode).Append(':').Append(a.DisplayName).Append(':').Append(a.Stacks)
                      .Append(':').Append(Math.Round(GetLiveRemainingSeconds(a), 1)).Append(a.Dispellable ? '!' : '.').Append(';');
                }
                break;
            }
            case "party-debuffs":
            {
                foreach (var d in (_latestTelemetry.PartyDebuffs ?? []).Take(8))
                {
                    double rem = GetLiveRemainingSeconds(d);
                    if (rem <= 0.05) continue;
                    sb.Append(d.MemberName).Append(':').Append(d.DisplayName).Append(':').Append(Math.Round(rem, 1)).Append(d.Dispellable ? '!' : '.').Append(';');
                }
                break;
            }
            case "party-frames":
            case "party-check":
            {
                bool encCombat = _latestSnapshot.InCombat || _latestTelemetry.InCombat;
                sb.Append(encCombat ? '1' : '0').Append('|');
                foreach (var m in GetMergedLivePartyMembers(editPreview).Take(8))
                {
                    sb.Append(m.Name).Append(':').Append(m.ClassName).Append(':').Append((int)m.HpPercent).Append(':')
                      .Append(m.CombatPower).Append(':').Append(m.GearScore).Append(':').Append(m.ActiveDebuffCount).Append(':')
                      .Append(m.IsLeader ? 'L' : '-').Append(m.IsReady ? 'R' : '-').Append(m.InCombat ? 'C' : '-').Append(m.IsDead ? 'D' : '-').Append(';');
                }
                break;
            }
            case "player-health":
            {
                var hp = _latestTelemetry.PlayerHealth;
                if (hp is not null) sb.Append(hp.EffectiveCurrent).Append('/').Append(hp.EffectiveMax).Append('+').Append(hp.Shield).Append(':').Append(Math.Round(hp.Percent, 1));
                break;
            }
            case "player-stamina":
            {
                var st = _latestTelemetry.PlayerStamina;
                if (st is not null) sb.Append(st.EffectiveCurrent).Append('/').Append(st.EffectiveMax).Append(':').Append(Math.Round(st.Percent, 1));
                break;
            }
            case "target-health":
            {
                var t = _latestTelemetry.TargetHealth;
                sb.Append(t?.Name).Append(':').Append(t?.EffectiveCurrent).Append('/').Append(t?.EffectiveMax).Append(':').Append(Math.Round(t?.Percent ?? 0, 1))
                  .Append('|').Append(_latestSnapshot.BossCurrentHp).Append('/').Append(_latestSnapshot.BossMaxHp);
                break;
            }
            case "target-player":
            {
                var tp = _latestTelemetry.TargetPlayer;
                if (tp is not null) sb.Append(tp.Name).Append(':').Append(tp.ClassName).Append(':').Append(tp.CombatPower).Append(':').Append(tp.GearScore).Append(':').Append(tp.ServerName).Append(':').Append(tp.IsHostile);
                break;
            }
            case "event-alerts":
            {
                var nowUtc = DateTime.UtcNow;
                bool favOnly = state.GetOptionBool("favoritesOnly", false);
                var urgent = TimerScheduleCalculator.GetUpcoming(GetFactionFilteredTimers(), nowUtc, take: 1, favoritesOnly: favOnly).FirstOrDefault();
                if (urgent is not null)
                {
                    sb.Append(urgent.Timer.Id).Append(':').Append(urgent.Timer.Name).Append(':')
                      .Append(urgent.IsActive ? 'A' : 'W').Append(':')
                      .Append((long)urgent.Remaining.TotalSeconds).Append(':').Append(urgent.Timer.SpawnSource);
                }
                break;
            }
            case "timers":
            {
                var nowUtc = DateTime.UtcNow;
                bool favOnly = state.GetOptionBool("favoritesOnly", ov.ShowFavoriteTimersOnly);
                bool showFieldBosses = state.GetOptionBool("showFieldBosses", true);
                var filtered = GetFactionFilteredTimers();
                if (!showFieldBosses)
                {
                    filtered = filtered.Where(t => TimerScheduleCalculator.ClassifyPopupKind(t.Category) != TimerPopupKind.FieldBoss).ToList();
                }
                int configuredMax = Math.Clamp(state.MaxItems > 0 ? state.MaxItems : 6, 1, 10);
                sb.Append(nowUtc.ToString("HHmmss", CultureInfo.InvariantCulture)).Append('|');
                foreach (var occ in TimerScheduleCalculator.GetUpcoming(filtered, nowUtc, take: configuredMax, favoritesOnly: favOnly))
                {
                    sb.Append(occ.Timer.Id).Append(':').Append(occ.IsActive ? '1' : '0').Append(':').Append((long)occ.Remaining.TotalSeconds).Append(':').Append(occ.Timer.Favorite ? 'F' : '-').Append(';');
                }
                break;
            }
            case "flight-time":
            {
                sb.Append(Math.Round(_latestTelemetry.FlightTimeSeconds, 1)).Append('/').Append(Math.Round(_latestTelemetry.FlightTimeMaxSeconds, 1))
                  .Append('|').Append(Math.Round(_latestTelemetry.FlightPowerCurrent, 1)).Append('/').Append(Math.Round(_latestTelemetry.FlightPowerMax, 1));
                break;
            }
            case "hidden-cubes":
            {
                var c = _latestTelemetry.HiddenCubeAlert;
                if (c is not null) sb.Append(c.Active ? '1' : '0').Append(':').Append(c.Zone).Append(':').Append(c.DisplayMessage).Append(':').Append(c.DistanceMeters).Append(':').Append(c.KeysRemaining);
                break;
            }
            case "loot-popup":
            {
                var fresh = GetFreshLiveLootPopup(state.GetOptionString("minRarity", "Rare"));
                if (fresh is not null)
                {
                    sb.Append(fresh.ItemName).Append(':').Append(fresh.Quantity).Append(':').Append(fresh.Rarity).Append(':').Append(fresh.EstimatedKinah).Append(':').Append(fresh.TimestampUtc);
                }
                break;
            }
            case "loot-tracker":
            {
                var all = GetMergedSessionLoot();
                long ap = _latestPvp.ActiveAbyssSession?.EffectiveApGained ?? _latestTelemetry.PvpSummary?.ApGained ?? 0;
                sb.Append(all.Count).Append(':').Append(all.Sum(x => x.EstimatedKinah * Math.Max(1, x.Quantity))).Append(':').Append(ap).Append('|');
                foreach (var it in all.Take(8))
                {
                    sb.Append(it.ItemName).Append(':').Append(it.Quantity).Append(':').Append(it.EstimatedKinah).Append(';');
                }
                break;
            }
            case "tracker":
            case "checklist":
            {
                sb.Append(_latestChecklists.ActiveCharacterId).Append(':')
                  .Append(_latestChecklists.DailyCompleted).Append('/').Append(_latestChecklists.DailyTotal).Append(':')
                  .Append(_latestChecklists.WeeklyCompleted).Append('/').Append(_latestChecklists.WeeklyTotal).Append('|');
                foreach (var t in (_latestChecklists.Tasks ?? []).Take(12))
                {
                    sb.Append(t.Id).Append('=').Append(_latestChecklists.GetTaskProgress(t.Id)).Append('/');
                }
                break;
            }
            case "tracker-map":
            {
                var arts = _latestPvp.EffectiveArtifacts;
                sb.Append(arts.Count).Append('|');
                foreach (var a in arts.Take(8)) sb.Append(a.ArtifactId).Append(':').Append(a.OwnerFaction).Append(';');
                foreach (var occ in TimerScheduleCalculator.GetUpcoming(GetFactionFilteredTimers(), DateTime.UtcNow, take: 3))
                {
                    sb.Append(occ.Timer.Id).Append(':').Append(occ.IsActive ? '1' : '0').Append(';');
                }
                break;
            }
            case "clock":
            {
                sb.Append(DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture));
                break;
            }
            case "currencies":
            {
                long ap = _latestPvp.ActiveAbyssSession?.EffectiveApGained ?? _latestTelemetry.PvpSummary?.ApGained ?? 0;
                long kinah = GetMergedSessionLoot().Sum(x => x.EstimatedKinah * Math.Max(1, x.Quantity));
                sb.Append(kinah).Append('|').Append(ap).Append('|').Append(GetActiveCharacterCp()).Append('|').Append(GetActiveCharacterGs());
                break;
            }
            case "ping":
            {
                int pingMs = ResolveEffectivePingMs();
                sb.Append(pingMs).Append('|').Append(_latestPing?.Region ?? _settings.DefaultRegion);
                break;
            }
            case "character-card":
            {
                sb.Append(GetActiveCharacterName(editPreview)).Append('|')
                  .Append(GetActiveCharacterClass(editPreview)).Append('|')
                  .Append(_detectedCharacter?.ServerName ?? _settings.DefaultServer).Append('|')
                  .Append(_detectedCharacter?.Profile?.Level ?? 0).Append('|')
                  .Append(_detectedCharacter?.Profile?.ProfileImageUrl).Append('|')
                  .Append(GetActiveCharacterCp()).Append('|')
                  .Append(GetActiveCharacterGs()).Append('|')
                  .Append(ResolveEffectivePingMs()).Append('|')
                  .Append(ResolveDetectedAbyssOpponentServer(editPreview: false));
                break;
            }
        }

        return sb.ToString();
    }

    private int ResolveEffectivePingMs()
    {
        if (_latestTelemetry.LiveGamePingMs is int livePing && livePing > 0)
        {
            return livePing;
        }

        return _latestPing?.PingMs ?? 0;
    }

    // ==================== COMBAT WIDGETS (10) ====================

    private UIElement BuildActionBarsWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 260;
        double titleFont = ReadableFont(state, 10.5, 10.5, 14.0);
        double cdFont = ReadableFont(state, 12.5, 10.5, 17.5);
        string[] defaultHotkeys = ["1", "2", "3", "4", "5", "6", "Q", "E"];

        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        bool showHdr = state.ShowHeader && !state.CompactMode && state.H >= 72;
        if (showHdr)
        {
            root.Children.Add(MakeWidgetHeader(
                isEn ? "ACTION BARS" : "AKTIONSLEISTEN",
                isNarrow ? "" : "CD",
                Color.FromRgb(0x38, 0xBD, 0xF8),
                titleFont,
                iconKind: "sword"));
        }

        bool showKeybinds = state.GetOptionBool("showKeybinds", true);
        bool showCooldownNumbers = state.Options is not null && state.Options.ContainsKey("showCooldowns")
            ? state.GetOptionBool("showCooldowns", true)
            : state.GetOptionBool("showCooldownNumbers", true);
        int configuredSlots = Math.Clamp(state.GetOptionInt("slotCount", state.MaxItems > 0 ? state.MaxItems : 6), 2, 12);

        double availableH = Math.Clamp(state.H - (showHdr ? 32 : 12), 34, 140);
        bool multiRow = state.H >= 110;
        double targetRowH = multiRow ? Math.Clamp((availableH - 4) / 2.0, 34, 56) : Math.Clamp(availableH, 34, 64);
        int maxColsByWidth = Math.Clamp((int)Math.Floor((state.W - 14) / Math.Max(36, Math.Min(targetRowH + 4, 54))), 2, 8);
        int cols = multiRow
            ? Math.Clamp(configuredSlots, 2, Math.Min(12, maxColsByWidth * 2))
            : Math.Clamp(Math.Min(configuredSlots, maxColsByWidth), 2, 8);

        var list = (_latestTelemetry.ActionBarCooldowns ?? [])
            .Take(cols)
            .ToList();

        // Fallback 1: Real PlayNC equipped skills from the bound character profile (real CDN icons!)
        if (list.Count == 0 && _detectedCharacter?.Profile is { } prof)
        {
            var profileSkills = (prof.Skills ?? [])
                .Concat(prof.StigmaSkills ?? [])
                .Where(s => !string.IsNullOrWhiteSpace(s.Name))
                .OrderByDescending(s => s.Equipped)
                .ThenByDescending(s => !string.IsNullOrWhiteSpace(s.IconUrl))
                .ThenByDescending(s => s.EffectiveLevel)
                .Take(cols)
                .ToList();

            for (int i = 0; i < profileSkills.Count; i++)
            {
                var ps = profileSkills[i];
                list.Add(new TelemetryActionCooldownDto
                {
                    SkillCode = ps.Id,
                    SkillName = ps.Name,
                    IconUrl = ps.IconUrl,
                    RemainingSeconds = 0,
                    CooldownTotalSeconds = 10,
                    IsReady = true,
                    Hotkey = i < defaultHotkeys.Length ? defaultHotkeys[i] : (i + 1).ToString(CultureInfo.InvariantCulture)
                });
            }
        }

        // Fallback 2: Stylized preview slots ONLY in Edit Mode
        if (list.Count == 0 && editPreview)
        {
            list =
            [
                new TelemetryActionCooldownDto { SkillName = "Aether Strike", Hotkey = "1", RemainingSeconds = 0, CooldownTotalSeconds = 6 },
                new TelemetryActionCooldownDto { SkillName = "Dragon Cleave", Hotkey = "2", RemainingSeconds = 3.4, CooldownTotalSeconds = 8 },
                new TelemetryActionCooldownDto { SkillName = "Soul Breaker", Hotkey = "3", RemainingSeconds = 7.8, CooldownTotalSeconds = 12 },
                new TelemetryActionCooldownDto { SkillName = "Wrath Flame", Hotkey = "4", RemainingSeconds = 0, CooldownTotalSeconds = 10 },
                new TelemetryActionCooldownDto { SkillName = "Iron Shield", Hotkey = "Q", RemainingSeconds = 12.1, CooldownTotalSeconds = 20 },
                new TelemetryActionCooldownDto { SkillName = "Wing Dash", Hotkey = "E", RemainingSeconds = 0, CooldownTotalSeconds = 15 }
            ];
            list = list.Take(cols).ToList();
        }

        if (list.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(
                isEn ? "Cast skills or bind character to populate Action Bar" : "Skills wirken oder Charakter verknüpfen...",
                ReadableFont(state, 10.5, 10.0, 14.0)));
            return root;
        }

        int slotsPerRow = multiRow ? Math.Max(2, (int)Math.Ceiling(list.Count / 2.0)) : Math.Max(1, list.Count);
        double maxSlotW = Math.Floor((state.W - 14 - (slotsPerRow * 4)) / Math.Max(1.0, slotsPerRow));
        double slotSize = Math.Clamp(Math.Min(targetRowH, maxSlotW), 32, 62);

        Panel row = multiRow
            ? new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
            : new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

        for (int i = 0; i < list.Count; i++)
        {
            var sk = list[i];
            string hk = !string.IsNullOrWhiteSpace(sk.Hotkey)
                ? sk.Hotkey
                : (i < defaultHotkeys.Length ? defaultHotkeys[i] : (i + 1).ToString(CultureInfo.InvariantCulture));
            double liveRem = editPreview ? sk.RemainingSeconds : GetLiveCooldownRemainingSeconds(sk);
            var icon = TryGetCachedIcon(sk.IconUrl);
            var slotEl = OverlayVisuals.BuildActionBarSlot(
                icon,
                sk.DisplayName,
                hk,
                liveRem,
                sk.EffectiveTotalSeconds,
                slotSize,
                _accentColor,
                cdFont,
                i,
                showKeybinds,
                showCooldownNumbers);
            if (multiRow)
            {
                slotEl.Margin = new Thickness(2, 2, 2, 2);
            }
            row.Children.Add(slotEl);
        }

        root.Children.Add(row);
        return root;
    }

    private UIElement BuildClassStacksWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        var stackBuff = (_latestTelemetry.ClassStacks ?? [])
            .FirstOrDefault(s => s is not null && (s.RemainingSeconds <= 0 || GetLiveRemainingSeconds(s) > 0.05));
        string name = !string.IsNullOrWhiteSpace(stackBuff?.DisplayName)
            ? stackBuff!.DisplayName
            : editPreview
                ? (isEn ? "Aether Charge" : "Äther-Ladung")
                : (isEn ? "Class Stacks" : "Klassen-Stacks");
        int stacks = stackBuff?.Stacks ?? (editPreview ? 4 : 0);
        int maxStacks = Math.Clamp(stackBuff?.MaxStacks ?? 5, 3, 8);
        double rem = stackBuff is not null ? GetLiveRemainingSeconds(stackBuff) : (editPreview ? 11.4 : 0);
        double dur = Math.Max(rem, stackBuff?.EffectiveDuration ?? (editPreview ? 15.0 : 10.0));
        bool showLabels = state.ShowHeader && state.GetOptionBool("showLabels", true);

        Color stackColor = Color.FromRgb(0xC0, 0x84, 0xFC);
        double titleFont = ReadableFont(state, 10.5, 10.5, 14.5);
        double iconSize = Math.Clamp(state.H - 18, 26, 40);

        var outer = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

        // Left framed Skill / Class Aether Icon
        var skillIcon = TryGetCachedIcon(stackBuff?.EffectiveIconUrl);
        var iconFrame = OverlayVisuals.BuildFramedSkillIcon(skillIcon, "crystal", iconSize, stackColor);
        iconFrame.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(iconFrame, Dock.Left);
        outer.Children.Add(iconFrame);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

        if (showLabels)
        {
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };

            var rightBadges = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            rightBadges.Children.Add(MakeMiniBadge($"{stacks}/{maxStacks}", stackColor, Math.Min(12.0, titleFont)));
            if (rem > 0.05)
            {
                rightBadges.Children.Add(new TextBlock
                {
                    Text = $"{rem:0.0}s",
                    Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                    FontFamily = MonoFont,
                    FontSize = Math.Clamp(titleFont, 10.0, 14.0),
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            DockPanel.SetDock(rightBadges, Dock.Right);
            top.Children.Add(rightBadges);

            top.Children.Add(new TextBlock
            {
                Text = name.ToUpperInvariant(),
                Foreground = GetFrozenBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)),
                FontSize = Math.Clamp(titleFont, 10.0, 14.0),
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
            right.Children.Add(top);
        }

        // Glowing Faceted Aether Crystal Pips
        double pipsAreaW = Math.Max(80, state.W - iconSize - 32);
        double pipW = Math.Clamp((pipsAreaW / maxStacks) - 3, 14, 42);
        double pipH = Math.Clamp(state.H - (showLabels ? 38 : 22), 14, 24);

        var pipRow = new UniformGrid { Columns = maxStacks, Margin = new Thickness(0, 1, 0, 4) };
        for (int i = 0; i < maxStacks; i++)
        {
            bool lit = i < stacks;
            pipRow.Children.Add(OverlayVisuals.BuildCrystalPip(lit, pipW, pipH, stackColor));
        }
        right.Children.Add(pipRow);

        // Remaining-time progress bar underneath
        double timeRatio = rem > 0.05 ? Math.Clamp(rem / Math.Max(0.1, dur), 0.0, 1.0) : (stacks > 0 ? (double)stacks / maxStacks : 0.0);
        right.Children.Add(MakeProgressBar(timeRatio, 4.5, Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0xE8, 0x79, 0xF9)));

        outer.Children.Add(right);
        return outer;
    }

    private UIElement BuildDamageMeterWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        var root = new StackPanel();

        bool isNarrow = state.W < 260;
        bool isMedium = state.W < 340;
        double mult = GetEffectiveFontMultiplier(state);
        double titleFont = ReadableFont(state, 12.0, 10.5, 18.0);
        double bodyFont = ReadableFont(state, 11.0, 10.5, 17.5);
        double subFont = ReadableFont(state, 10.5, 10.5, 15.0);

        bool viewingHistory = _selectedHistoryIndex >= 0 && _selectedHistoryIndex < _combatHistory.Count;
        var histEntry = viewingHistory ? _combatHistory[_selectedHistoryIndex] : null;
        bool isBossKilledHold = !viewingHistory && (
            _latestSnapshot.BossKilledHold
            || (!_latestSnapshot.InCombat && _latestSnapshot.BossMaxHp > 0 && _latestSnapshot.BossHpPercent <= 0.1 && _latestSnapshot.PartyTotalDamage > 0));

        string encounter = viewingHistory
            ? (!string.IsNullOrWhiteSpace(histEntry!.BossName)
                ? histEntry.BossName
                : (!string.IsNullOrWhiteSpace(histEntry.EncounterName) ? histEntry.EncounterName : (isEn ? "Archived Fight" : "Archiv-Kampf")))
            : (string.IsNullOrWhiteSpace(_latestSnapshot.EncounterName)
                ? (isEn ? "Ready" : "Bereit")
                : _latestSnapshot.EncounterName);
        double displayDuration = viewingHistory ? histEntry!.DurationSeconds : _latestSnapshot.DurationSeconds;
        double displayPartyDps = viewingHistory ? histEntry!.PartyDps : _latestSnapshot.PartyDps;
        long displayPartyTotal = viewingHistory ? histEntry!.PartyTotalDamage : _latestSnapshot.PartyTotalDamage;

        if (state.ShowHeader)
        {
            var header = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Color dotColor = viewingHistory
                ? Color.FromRgb(0x38, 0xBD, 0xF8)
                : (isBossKilledHold
                    ? Color.FromRgb(0x34, 0xD3, 0x99)
                    : (_isConnected ? Color.FromRgb(0x4A, 0xDE, 0x80) : Color.FromRgb(0xFA, 0xCC, 0x15)));

            var dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = GetFrozenBrush(dotColor),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0),
                ToolTip = viewingHistory
                    ? (isEn ? "Viewing archived encounter" : "Archivierter Kampf")
                    : _connectionStatusText
            };
            Grid.SetColumn(dot, 0);
            header.Children.Add(dot);

            var title = new TextBlock
            {
                Text = encounter,
                Foreground = GetFrozenBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
                FontSize = titleFont,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            Grid.SetColumn(title, 1);
            header.Children.Add(title);

            if (!isNarrow)
            {
                var rightStrip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                if (isBossKilledHold)
                {
                    rightStrip.Children.Add(new Border
                    {
                        Background = GetFrozenBrush(Color.FromArgb(0x2E, 0x10, 0xB9, 0x81)),
                        BorderBrush = GetFrozenBrush(Color.FromArgb(0xBB, 0x34, 0xD3, 0x99)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(4.5, 1, 4.5, 1),
                        Margin = new Thickness(0, 0, 4, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        ToolTip = isEn ? "Boss killed — DPS held until next boss pull" : "Boss besiegt — DPS gehalten bis zum nächsten Boss",
                        Child = new TextBlock
                        {
                            Text = isEn ? "✓ HELD" : "✓ BESIEGT",
                            Foreground = GetFrozenBrush(Color.FromRgb(0x6E, 0xE7, 0xB7)),
                            FontFamily = MonoFont,
                            FontSize = 8.5,
                            FontWeight = FontWeights.Bold
                        }
                    });
                }

                // Compact clickable Fight History browser controls: ◀ | LIVE / HIST #1/N | ▶
                bool canGoOlder = _combatHistory.Count > 0 && _selectedHistoryIndex < _combatHistory.Count - 1;
                bool canGoNewer = _selectedHistoryIndex >= 0;

                var btnPrev = new Button
                {
                    Style = (Style)FindResource("IconButtonStyle"),
                    Content = "◀",
                    Padding = new Thickness(3.5, 0.5, 3.5, 0.5),
                    FontSize = 8.5,
                    Margin = new Thickness(0, 0, 2, 0),
                    Opacity = canGoOlder ? 1.0 : 0.4,
                    IsEnabled = canGoOlder,
                    ToolTip = isEn ? "Older archived fight" : "Älterer Kampf"
                };
                btnPrev.Click += (_, _) => StepCombatHistory(+1);
                rightStrip.Children.Add(btnPrev);

                string histPillText = viewingHistory
                    ? $"HIST #{_selectedHistoryIndex + 1}/{_combatHistory.Count}"
                    : (_combatHistory.Count > 0 ? $"LIVE · {_combatHistory.Count}" : "LIVE");
                Color pillAccent = viewingHistory ? Color.FromRgb(0xFB, 0xBF, 0x24) : _accentColor;
                var btnPicker = new Button
                {
                    Style = (Style)FindResource("IconButtonStyle"),
                    Background = GetFrozenBrush(Color.FromArgb(0x28, pillAccent.R, pillAccent.G, pillAccent.B)),
                    BorderBrush = GetFrozenBrush(Color.FromArgb(0x78, pillAccent.R, pillAccent.G, pillAccent.B)),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(4.5, 0.5, 4.5, 0.5),
                    Margin = new Thickness(0, 0, 2, 0),
                    ToolTip = isEn ? "Open Fight History list" : "Kampf-Verlauf öffnen",
                    Content = new TextBlock
                    {
                        Text = histPillText,
                        Foreground = GetFrozenBrush(LightenColor(pillAccent, 0.35)),
                        FontFamily = MonoFont,
                        FontSize = 8.5,
                        FontWeight = FontWeights.Bold
                    }
                };
                btnPicker.Click += (_, _) =>
                {
                    if (string.Equals(_inlinePopoverWidgetId, "__dps-history__", StringComparison.OrdinalIgnoreCase))
                    {
                        CloseInlineWidgetPopover();
                    }
                    else
                    {
                        OpenDamageMeterHistoryPopover();
                    }
                };
                rightStrip.Children.Add(btnPicker);

                var btnNext = new Button
                {
                    Style = (Style)FindResource("IconButtonStyle"),
                    Content = "▶",
                    Padding = new Thickness(3.5, 0.5, 3.5, 0.5),
                    FontSize = 8.5,
                    Opacity = canGoNewer ? 1.0 : 0.4,
                    IsEnabled = canGoNewer,
                    ToolTip = isEn ? "Newer fight / Return to Live" : "Neuerer Kampf / Zurück zu Live"
                };
                btnNext.Click += (_, _) => StepCombatHistory(-1);
                rightStrip.Children.Add(btnNext);

                Grid.SetColumn(rightStrip, 2);
                header.Children.Add(rightStrip);
            }

            root.Children.Add(header);
        }

        // Sub-Header Stats: TIME | PARTY DPS | BOSS HP% (or Archived Fight info when browsing history!)
        bool showSubStats = state.H >= 112 && !state.CompactMode;
        if (showSubStats)
        {
            var sub = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            sub.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sub.ColumnDefinitions.Add(new ColumnDefinition { Width = isNarrow ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            if (!isNarrow)
            {
                sub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            var timeStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, isNarrow ? 6 : 10, 0), VerticalAlignment = VerticalAlignment.Center };
            if (!isNarrow)
            {
                timeStack.Children.Add(new TextBlock { Text = "TIME ", Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)), FontSize = 8.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            }
            timeStack.Children.Add(new TextBlock { Text = FormatDuration(displayDuration), Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)), FontFamily = MonoFont, FontSize = subFont, FontWeight = FontWeights.SemiBold });
            Grid.SetColumn(timeStack, 0);
            sub.Children.Add(timeStack);

            var dpsStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, isNarrow ? 0 : 10, 0),
                HorizontalAlignment = isNarrow ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (!isNarrow)
            {
                dpsStack.Children.Add(new TextBlock { Text = "PARTY ", Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)), FontSize = 8.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            }
            dpsStack.Children.Add(new TextBlock { Text = $"{FormatNumber(displayPartyDps)}/s", Foreground = GetFrozenBrush(LightenColor(_accentColor, 0.25)), FontFamily = MonoFont, FontSize = subFont, FontWeight = FontWeights.Bold });
            Grid.SetColumn(dpsStack, 1);
            sub.Children.Add(dpsStack);

            if (!isNarrow && viewingHistory && histEntry is not null)
            {
                string stamp = TryParseUtcTimestamp(histEntry.TimestampUtc, out var utc)
                    ? utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)
                    : "";
                string meta = $"TOT {FormatNumber(displayPartyTotal)}" + (!string.IsNullOrEmpty(stamp) ? $" · {stamp}" : "");
                var histMeta = new TextBlock
                {
                    Text = meta,
                    Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                    FontFamily = MonoFont,
                    FontSize = 9.0,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(histMeta, 2);
                sub.Children.Add(histMeta);
            }
            else
            {
                bool showBossHpOpt = state.Options is not null && state.Options.ContainsKey("showBossBar")
                    ? state.GetOptionBool("showBossBar", true)
                    : state.GetOptionBool("showBossHp", true);
                bool showBossHp = !isNarrow
                    && !viewingHistory
                    && showBossHpOpt
                    && (_latestSnapshot.BossMaxHp > 0 || (_latestSnapshot.InCombat && _latestSnapshot.BossHpPercent < 99.95));

                if (showBossHp)
                {
                    double bossHp = Math.Clamp(_latestSnapshot.BossHpPercent, 0, 100);
                    var bossCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    var bossTop = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
                    bossTop.Children.Add(new TextBlock { Text = "BOSS", Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)), FontSize = 8, FontWeight = FontWeights.Bold });
                    bossTop.Children.Add(new TextBlock { Text = $"{bossHp:0.0}%", Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xA4, 0xAF)), FontFamily = MonoFont, FontSize = 9.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right });
                    bossCol.Children.Add(bossTop);
                    bossCol.Children.Add(MakeProgressBar(bossHp / 100.0, 5, Color.FromRgb(0xF4, 0x3F, 0x5E), Color.FromRgb(0xFB, 0x71, 0x85)));
                    Grid.SetColumn(bossCol, 2);
                    sub.Children.Add(bossCol);
                }
            }

            root.Children.Add(sub);
            root.Children.Add(new Border { Height = 1, Background = GetFrozenBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF)), Margin = new Thickness(0, 0, 0, 3) });
        }

        // Integrated Party Check Strip (shown in Live mode; in History mode show a compact Return-to-Live banner)
        bool showPartyCheck = !viewingHistory && state.GetOptionBool("showPartyCheck", true);
        var partyMembers = showPartyCheck ? GetMergedLivePartyMembers(editPreview) : [];
        bool encounterInCombat = !viewingHistory && (_latestSnapshot.InCombat || _latestTelemetry.InCombat);
        double partyStripReserve = 0;

        if (viewingHistory && state.H >= 104)
        {
            var histBanner = new Border
            {
                Background = GetFrozenBrush(Color.FromArgb(0x20, 0xFB, 0xBF, 0x24)),
                BorderBrush = GetFrozenBrush(Color.FromArgb(0x55, 0xFB, 0xBF, 0x24)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 2.5, 6, 2.5),
                Margin = new Thickness(0, 0, 0, 4)
            };
            var histRow = new DockPanel();
            var backLiveBtn = new Button
            {
                Style = (Style)FindResource("IconButtonStyle"),
                Content = isEn ? "↩ Live" : "↩ Live",
                FontSize = 8.5,
                Padding = new Thickness(5, 1, 5, 1),
                Foreground = GetFrozenBrush(Color.FromRgb(0x6E, 0xE7, 0xB7))
            };
            backLiveBtn.Click += (_, _) => SelectCombatHistoryIndex(-1);
            DockPanel.SetDock(backLiveBtn, Dock.Right);
            histRow.Children.Add(backLiveBtn);

            string instPart = !string.IsNullOrWhiteSpace(histEntry?.InstanceName) ? $"{histEntry.InstanceName} · " : "";
            histRow.Children.Add(new TextBlock
            {
                Text = $"📜 {instPart}{(isEn ? $"History #{_selectedHistoryIndex + 1} of {_combatHistory.Count}" : $"Verlauf #{_selectedHistoryIndex + 1} von {_combatHistory.Count}")}",
                Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                FontSize = Math.Clamp(subFont - 1.2, 8.8, 12.0),
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            histBanner.Child = histRow;
            root.Children.Add(histBanner);
            partyStripReserve = 28;
        }
        else if (showPartyCheck && state.H >= 104)
        {
            var partyStrip = BuildDamageMeterPartyStrip(partyMembers, encounterInCombat, isEn, isNarrow, state.CompactMode, subFont);
            root.Children.Add(partyStrip);
            partyStripReserve = partyMembers.Count > 3 ? 46 : 28;
        }

        // Responsive Column Auto-Reflow: hide secondary columns cleanly when narrow (< 260px) or medium (< 340px)
        bool showTotal = !isNarrow && state.GetOptionBool("showTotal", ov.ShowTotalColumn) && !state.CompactMode;
        bool showCrit = !isNarrow && !isMedium && state.GetOptionBool("showCrit", ov.ShowCritColumn) && !state.CompactMode;
        bool showMulti = showCrit && state.GetOptionBool("showMultiHit", true);
        bool showHps = !isNarrow && !isMedium && state.GetOptionBool("showHps", ov.ShowHpsColumn) && !state.CompactMode;
        bool showClassIcons = state.GetOptionBool("showClassIcons", ov.ShowClassBadge);

        double dpsColW = Math.Round(Math.Clamp(54 * Math.Sqrt(mult), 52, 78));
        double totalColW = showTotal ? Math.Round(Math.Clamp(48 * Math.Sqrt(mult), 46, 68)) : 0;
        double critColW = showCrit ? Math.Round(Math.Clamp(38 * Math.Sqrt(mult), 36, 52)) : 0;
        double multiColW = showMulti ? Math.Round(Math.Clamp(38 * Math.Sqrt(mult), 36, 52)) : 0;
        double hpsColW = showHps ? Math.Round(Math.Clamp(46 * Math.Sqrt(mult), 44, 62)) : 0;

        bool showColHeaders = state.H >= (132 + partyStripReserve) && !state.CompactMode;
        if (showColHeaders)
        {
            var hdr = new Grid { Margin = new Thickness(isNarrow ? 1 : 2, 0, isNarrow ? 1 : 2, 2) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(dpsColW) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(totalColW) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(critColW) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(multiColW) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(hpsColW) });

            AddColHeader(hdr, 0, "#", HorizontalAlignment.Left);
            AddColHeader(hdr, 1, "COMBATANT", HorizontalAlignment.Left);
            AddColHeader(hdr, 2, "DPS", HorizontalAlignment.Right);
            if (showTotal) AddColHeader(hdr, 3, "TOTAL", HorizontalAlignment.Right);
            if (showCrit) AddColHeader(hdr, 4, "CRIT", HorizontalAlignment.Right);
            if (showMulti) AddColHeader(hdr, 5, "MLT", HorizontalAlignment.Right);
            if (showHps) AddColHeader(hdr, 6, "HPS", HorizontalAlignment.Right);
            root.Children.Add(hdr);
        }

        double rowHeight = Math.Round(Math.Clamp(24 * Math.Max(0.95, mult * 0.92), 23, 34));
        double headerReserve = (state.ShowHeader ? 26 : 0) + (showSubStats ? 28 : 0) + partyStripReserve + (showColHeaders ? 16 : 0) + 14;
        int configuredMax = Math.Clamp(state.MaxItems > 0 ? state.MaxItems : ov.MaxRows, 1, 12);
        int visibleRows = ComputeVisibleRows(state.H, showHeader: true, headerReserve: headerReserve, rowHeight: rowHeight + 3, maxConfigured: configuredMax);

        var sourceCombatants = viewingHistory ? histEntry!.Combatants : _latestSnapshot.Combatants;
        var combatants = FilterRealCombatants(sourceCombatants)
            .OrderByDescending(c => c.Dps)
            .ThenByDescending(c => c.TotalDamage)
            .Take(visibleRows)
            .ToList();

        // Pre-combat live roster: even before combat starts (0 DPS), show all live party members cleanly!
        if (!viewingHistory && combatants.Count == 0 && !editPreview && partyMembers.Count > 0)
        {
            combatants = partyMembers
                .Take(visibleRows)
                .Select(m => new CombatantDto
                {
                    Name = m.Name,
                    ClassName = m.ClassName,
                    ClassIconUrl = m.ClassIconUrl,
                    Role = m.Role,
                    IsSelf = m.IsSelf,
                    Dps = m.Dps,
                    TotalDamage = 0
                })
                .ToList();
        }

        if (combatants.Count == 0 && editPreview)
        {
            combatants =
            [
                new CombatantDto { Name = GetActiveCharacterName(editPreview), ClassName = GetActiveCharacterClass(editPreview), IsSelf = true, Dps = 84200, TotalDamage = 5_120_000, CritPercent = 54, MultihitPercent = 31, Hps = 4200 },
                new CombatantDto { Name = "Lyra", ClassName = "Sorcerer", Dps = 76800, TotalDamage = 4_650_000, CritPercent = 48, MultihitPercent = 24 },
                new CombatantDto { Name = "Kratos", ClassName = "Templar", Dps = 41500, TotalDamage = 2_490_000, CritPercent = 37, MultihitPercent = 18 },
                new CombatantDto { Name = "Seraphine", ClassName = "Cleric", Dps = 22400, TotalDamage = 1_340_000, CritPercent = 29, Hps = 46800 },
                new CombatantDto { Name = "Vex", ClassName = "Assassin", Dps = 69100, TotalDamage = 4_140_000, CritPercent = 51, MultihitPercent = 27 }
            ];
            combatants = combatants.Take(visibleRows).ToList();
        }

        if (combatants.Count == 0)
        {
            root.Children.Add(new Border
            {
                Background = GetFrozenBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 10, 8, 10),
                Margin = new Thickness(0, 4, 0, 0),
                Child = new TextBlock
                {
                    Text = isEn ? "Waiting for combat data..." : "Warte auf Kampfdaten...",
                    Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = bodyFont,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center
                }
            });
            return root;
        }

        double maxDps = Math.Max(1.0, combatants[0].Dps);
        string barStyle = (state.GetOptionString("barStyle", ov.BarStyle ?? _activeTheme.BarStyle ?? "gradient")).ToLowerInvariant();
        var partyLookup = new Dictionary<string, TelemetryPartyMemberDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var pm in partyMembers)
        {
            if (!string.IsNullOrWhiteSpace(pm.Name))
            {
                partyLookup[pm.Name] = pm;
            }
        }

        for (int i = 0; i < combatants.Count; i++)
        {
            var c = combatants[i];
            double ratio = c.Dps > 0 ? Math.Clamp(c.Dps / maxDps, 0.0, 1.0) : 0.0;
            var classColor = ResolveClassColor(c.ClassName);
            partyLookup.TryGetValue(c.Name, out var partyInfo);
            root.Children.Add(BuildCombatantRow(
                i + 1, c, partyInfo, encounterInCombat, isEn, ratio, classColor, barStyle, ov,
                showTotal, showCrit, showMulti, showHps, showClassIcons,
                isNarrow, rowHeight, bodyFont, subFont, dpsColW, totalColW, critColW, multiColW, hpsColW));
        }

        return root;
    }

    private UIElement BuildDamageMeterPartyStrip(
        List<TelemetryPartyMemberDto> members,
        bool encounterInCombat,
        bool isEn,
        bool isNarrow,
        bool compactMode,
        double subFont)
    {
        int count = members.Count;
        int groupCap = count > 6 ? count : (count > 4 ? 6 : 4);
        int readyCount = members.Count(m =>
        {
            var (glyph, _, _, _) = GetPartyMemberStatus(m, encounterInCombat);
            return glyph is "✓" or "⚔";
        });

        bool isGroup = count >= 2;
        Color stripAccent = !isGroup
            ? Color.FromRgb(0x64, 0x74, 0x8B)
            : readyCount == count
                ? Color.FromRgb(0x4A, 0xDE, 0x80)
                : Color.FromRgb(0xFA, 0xCC, 0x15);

        var strip = new Border
        {
            Background = GetFrozenBrush(Color.FromArgb(0x1E, 0x0F, 0x17, 0x2A)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0x44, stripAccent.R, stripAccent.G, stripAccent.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(5, 3, 5, 3),
            Margin = new Thickness(0, 0, 0, 4)
        };

        var stack = new StackPanel();
        var topRow = new DockPanel();

        string countLabel = isGroup
            ? $"👥 {(isEn ? "Party" : "Gruppe")} {count}/{groupCap}"
            : (count == 1 ? $"👥 Solo · {members[0].Name}" : "👥 Solo");

        if (isGroup)
        {
            string readySummary = $"{readyCount}/{count} {(readyCount == count ? "✓" : "○")}";
            var readyTb = new TextBlock
            {
                Text = readySummary,
                Foreground = GetFrozenBrush(stripAccent),
                FontFamily = MonoFont,
                FontSize = Math.Clamp(subFont - 1.0, 9.0, 12.5),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };
            DockPanel.SetDock(readyTb, Dock.Right);
            topRow.Children.Add(readyTb);
        }
        else if (count == 1)
        {
            var (glyph, col, lblDe, lblEn) = GetPartyMemberStatus(members[0], encounterInCombat);
            var soloStatus = new TextBlock
            {
                Text = $"{glyph} {(isEn ? lblEn : lblDe)}",
                Foreground = GetFrozenBrush(col),
                FontFamily = MonoFont,
                FontSize = Math.Clamp(subFont - 1.0, 9.0, 12.5),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };
            DockPanel.SetDock(soloStatus, Dock.Right);
            topRow.Children.Add(soloStatus);
        }

        topRow.Children.Add(new TextBlock
        {
            Text = countLabel,
            Foreground = GetFrozenBrush(isGroup ? Color.FromRgb(0xE2, 0xE8, 0xF0) : Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = Math.Clamp(subFont - 1.0, 9.0, 12.5),
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        stack.Children.Add(topRow);

        if (isGroup && !compactMode)
        {
            var chipsWrap = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) };
            double chipFont = Math.Clamp(subFont - 1.2, 8.8, 12.0);
            int maxChips = isNarrow ? 4 : 6;

            foreach (var m in members.Take(maxChips))
            {
                var (glyph, statusColor, lblDe, lblEn) = GetPartyMemberStatus(m, encounterInCombat);
                var clsColor = ResolveClassColor(m.ClassName);

                var chipInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var clsIcon = MakeClassIconElement(m.ClassName, m.ClassIconUrl, 13, clsColor);
                clsIcon.Margin = new Thickness(0, 0, 3, 0);
                chipInner.Children.Add(clsIcon);

                int maxNameLen = isNarrow ? 11 : 16;
                string displayName = m.IsLeader ? $"★{m.Name}" : m.Name;
                if (displayName.Length > maxNameLen)
                {
                    displayName = displayName[..maxNameLen];
                }

                chipInner.Children.Add(new TextBlock
                {
                    Text = displayName,
                    Foreground = GetFrozenBrush(m.IsSelf ? Colors.White : Color.FromRgb(0xCB, 0xD5, 0xE1)),
                    FontSize = chipFont,
                    FontWeight = m.IsSelf ? FontWeights.Bold : FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 3, 0)
                });

                chipInner.Children.Add(new TextBlock
                {
                    Text = glyph,
                    Foreground = GetFrozenBrush(statusColor),
                    FontFamily = MonoFont,
                    FontSize = chipFont,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                });

                chipsWrap.Children.Add(new Border
                {
                    Background = GetFrozenBrush(Color.FromArgb(0x20, statusColor.R, statusColor.G, statusColor.B)),
                    BorderBrush = GetFrozenBrush(Color.FromArgb(0x66, statusColor.R, statusColor.G, statusColor.B)),
                    BorderThickness = new Thickness(0.9),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(3.5, 1, 4, 1),
                    Margin = new Thickness(0, 0, 3, 2),
                    ToolTip = $"{m.Name} ({m.ClassName}) · {(isEn ? lblEn : lblDe)}",
                    Child = chipInner
                });
            }

            stack.Children.Add(chipsWrap);
        }

        strip.Child = stack;
        return strip;
    }

    private UIElement BuildCombatantRow(
        int rank,
        CombatantDto combatant,
        TelemetryPartyMemberDto? partyInfo,
        bool encounterInCombat,
        bool isEn,
        double ratio,
        Color classColor,
        string barStyle,
        OverlaySettingsDto ov,
        bool showTotal,
        bool showCrit,
        bool showMulti,
        bool showHps,
        bool showClassIcons,
        bool isNarrow,
        double rowHeight,
        double bodyFont,
        double secondaryFont,
        double dpsColW,
        double totalColW,
        double critColW,
        double multiColW,
        double hpsColW)
    {
        var rowBorder = new Border
        {
            Height = rowHeight,
            CornerRadius = new CornerRadius(5),
            Margin = new Thickness(0, 1.5, 0, 1.5),
            Background = GetFrozenBrush(combatant.IsSelf
                ? Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)
                : Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
            BorderThickness = combatant.IsSelf ? new Thickness(1) : new Thickness(0),
            BorderBrush = combatant.IsSelf
                ? GetFrozenBrush(Color.FromArgb(0x99, classColor.R, classColor.G, classColor.B))
                : Brushes.Transparent,
            ClipToBounds = true
        };

        var rootGrid = new Grid();
        if (ratio > 0.005)
        {
            var barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0, 1.0 - ratio), GridUnitType.Star) });

            Border fillElement;
            if (barStyle == "minimal")
            {
                fillElement = new Border
                {
                    Height = 3,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    CornerRadius = new CornerRadius(2),
                    Background = GetFrozenBrush(Color.FromArgb(0xE6, classColor.R, classColor.G, classColor.B))
                };
            }
            else if (barStyle == "solid")
            {
                fillElement = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = GetFrozenBrush(Color.FromArgb(0x6E, classColor.R, classColor.G, classColor.B))
                };
            }
            else
            {
                fillElement = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = OverlayVisuals.CreateFrozenLinearGradient(
                        Color.FromArgb(0x88, classColor.R, classColor.G, classColor.B),
                        Color.FromArgb(0x22, classColor.R, classColor.G, classColor.B),
                        0),
                    BorderThickness = new Thickness(2.5, 0, 0, 0),
                    BorderBrush = GetFrozenBrush(classColor)
                };
            }

            Grid.SetColumn(fillElement, 0);
            barGrid.Children.Add(fillElement);
            rootGrid.Children.Add(barGrid);
        }

        var dataGrid = new Grid { Margin = new Thickness(isNarrow ? 3 : 4, 0, isNarrow ? 3 : 4, 0) };
        dataGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        dataGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dataGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(dpsColW) });
        dataGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(totalColW) });
        dataGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(critColW) });
        dataGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(multiColW) });
        dataGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(hpsColW) });

        var rankText = new TextBlock
        {
            Text = rank.ToString(CultureInfo.InvariantCulture),
            Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontFamily = MonoFont,
            FontSize = secondaryFont,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(rankText, 0);
        dataGrid.Children.Add(rankText);

        var namePanel = new DockPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
        if (showClassIcons && !string.IsNullOrWhiteSpace(combatant.ClassName))
        {
            double iconSize = Math.Clamp(rowHeight - 7, 15, 22);
            var iconEl = MakeClassIconElement(combatant.ClassName, combatant.ClassIconUrl, iconSize, classColor);
            DockPanel.SetDock(iconEl, Dock.Left);
            namePanel.Children.Add(iconEl);
        }

        if (ov.ShowSkillIcons && !isNarrow)
        {
            var topSkill = combatant.TopSkills?.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s.IconUrl));
            var skillImg = topSkill is not null ? TryGetCachedIcon(topSkill.IconUrl) : null;
            if (skillImg is not null)
            {
                var skBorder = new Border
                {
                    Width = 14,
                    Height = 14,
                    CornerRadius = new CornerRadius(3),
                    Margin = new Thickness(0, 0, 4, 0),
                    ClipToBounds = true,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new Image { Source = skillImg, Stretch = Stretch.UniformToFill }
                };
                DockPanel.SetDock(skBorder, Dock.Left);
                namePanel.Children.Add(skBorder);
            }
        }

        bool col2ShowsStatus = combatant.Dps <= 0 && combatant.TotalDamage <= 0 && partyInfo is not null;
        if (partyInfo is not null && !col2ShowsStatus)
        {
            var (glyph, statusColor, _, _) = GetPartyMemberStatus(partyInfo, encounterInCombat);
            var statusGlyphTb = new TextBlock
            {
                Text = glyph,
                Foreground = GetFrozenBrush(statusColor),
                FontFamily = MonoFont,
                FontSize = Math.Max(9.5, secondaryFont - 0.5),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 0)
            };
            DockPanel.SetDock(statusGlyphTb, Dock.Right);
            namePanel.Children.Add(statusGlyphTb);
        }

        string rowName = (partyInfo?.IsLeader == true ? "★ " : "") + combatant.Name;
        namePanel.Children.Add(new TextBlock
        {
            Text = rowName,
            Foreground = GetFrozenBrush(combatant.IsSelf ? Colors.White : Color.FromRgb(0xE2, 0xE8, 0xF0)),
            FontSize = bodyFont,
            FontWeight = combatant.IsSelf ? FontWeights.Bold : FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetColumn(namePanel, 1);
        dataGrid.Children.Add(namePanel);

        if (col2ShowsStatus)
        {
            var (glyph, statusColor, lblDe, lblEn) = GetPartyMemberStatus(partyInfo!, encounterInCombat);
            AddRightValue(dataGrid, 2, $"{glyph} {(isEn ? lblEn : lblDe)}", statusColor, secondaryFont, FontWeights.Bold);
        }
        else
        {
            AddRightValue(dataGrid, 2, FormatNumber(combatant.Dps), Colors.White, bodyFont, FontWeights.Bold);
        }
        if (showTotal) AddRightValue(dataGrid, 3, combatant.TotalDamage > 0 ? FormatNumber(combatant.TotalDamage) : "-", Color.FromRgb(0xCB, 0xD5, 0xE1), secondaryFont, FontWeights.Normal);
        if (showCrit)
        {
            AddRightValue(dataGrid, 4, combatant.CritPercent > 0 ? $"{combatant.CritPercent:0}%" : "-", Color.FromRgb(0xFD, 0xE0, 0x47), secondaryFont, FontWeights.Normal);
        }
        if (showMulti)
        {
            AddRightValue(dataGrid, 5, combatant.MultihitPercent > 0 ? $"{combatant.MultihitPercent:0}%" : "-", combatant.MultihitPercent > 0 ? Color.FromRgb(0x38, 0xBD, 0xF8) : Color.FromRgb(0x64, 0x74, 0x8B), secondaryFont, FontWeights.Normal);
        }
        if (showHps)
        {
            AddRightValue(dataGrid, 6, combatant.Hps > 0 ? FormatNumber(combatant.Hps) : "-", combatant.Hps > 0 ? Color.FromRgb(0x4A, 0xDE, 0x80) : Color.FromRgb(0x64, 0x74, 0x8B), secondaryFont, FontWeights.Normal);
        }

        rootGrid.Children.Add(dataGrid);
        rowBorder.Child = rootGrid;
        return rowBorder;
    }

    private UIElement BuildDamageNumbersWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 230;
        double critFont = ReadableFont(state, 13.0, 11.0, 18.0);
        double normalFont = ReadableFont(state, 11.5, 10.5, 16.5);
        double skillFont = ReadableFont(state, 10.5, 10.5, 14.5);

        var root = new StackPanel();
        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(isEn ? "DAMAGE NUMBERS" : "SCHADENSZAHLEN", isNarrow ? "" : "LIVE", Color.FromRgb(0xFB, 0xBF, 0x24), skillFont, iconKind: "bolt"));
        }

        bool critOnly = state.GetOptionBool("critOnly", false);
        bool showSkillName = state.GetOptionBool("showSkillName", true);
        bool showMultiBadge = state.Options is not null && state.Options.ContainsKey("showMultiHit")
            ? state.GetOptionBool("showMultiHit", true)
            : state.GetOptionBool("showMultiHitBadge", true);
        int minDamage = Math.Max(0, state.GetOptionInt("minDamage", 0));

        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: Math.Max(24, critFont + 11), maxConfigured: 8);
        var rawHits = (_latestTelemetry.RecentDamageNumbers ?? []).AsEnumerable();
        if (critOnly) rawHits = rawHits.Where(h => h.IsCrit);
        if (minDamage > 0) rawHits = rawHits.Where(h => h.Amount >= minDamage);
        var hits = rawHits.TakeLast(visibleRows).Reverse().ToList();
        if (hits.Count == 0 && (_latestSnapshot.RecentEvents?.Count ?? 0) > 0)
        {
            var evQuery = _latestSnapshot.RecentEvents!
                .Where(e => !string.Equals(e.Type, "heal", StringComparison.OrdinalIgnoreCase));
            if (critOnly) evQuery = evQuery.Where(e => e.IsCrit);
            if (minDamage > 0) evQuery = evQuery.Where(e => e.Amount >= minDamage);
            hits = evQuery
                .TakeLast(visibleRows)
                .Reverse()
                .Select(e => new TelemetryDamageNumberDto
                {
                    SkillCode = e.SkillCode,
                    Skill = e.Skill,
                    SkillIconUrl = e.SkillIconUrl,
                    Amount = e.Amount,
                    IsCrit = e.IsCrit,
                    IsDouble = e.IsDouble,
                    IsMulti = e.IsMulti
                })
                .ToList();
        }

        if (hits.Count == 0 && editPreview)
        {
            hits =
            [
                new TelemetryDamageNumberDto { Skill = "Dragon Cleave", Amount = 114200, IsCrit = true, IsDouble = true },
                new TelemetryDamageNumberDto { Skill = "Aether Strike", Amount = 74600, IsCrit = true },
                new TelemetryDamageNumberDto { Skill = "Soul Breaker", Amount = 42800, IsMulti = true },
                new TelemetryDamageNumberDto { Skill = "Auto Attack", Amount = 16900 }
            ];
        }

        if (hits.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "Waiting for combat hits..." : "Warte auf Treffer...", skillFont));
            return root;
        }

        double iconSize = Math.Clamp(critFont + 5, 16, 22);
        foreach (var hit in hits.Take(visibleRows))
        {
            Color numColor = hit.IsCrit
                ? Color.FromRgb(0xFD, 0xE0, 0x47)
                : hit.IsDouble
                    ? Color.FromRgb(0xF4, 0x72, 0xB6)
                    : hit.IsMulti
                        ? Color.FromRgb(0x38, 0xBD, 0xF8)
                        : Colors.White;

            var dp = new DockPanel { Margin = new Thickness(0, 1.5, 0, 1.5) };

            var iconBox = OverlayVisuals.BuildFramedSkillIcon(
                TryGetCachedIcon(hit.EffectiveIconUrl),
                OverlayVisuals.InferSkillVectorKind(hit.DisplaySkill),
                iconSize,
                hit.IsCrit ? Color.FromRgb(0xF5, 0x9E, 0x0B) : numColor);
            iconBox.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(iconBox, Dock.Left);
            dp.Children.Add(iconBox);

            var leftCluster = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftCluster.Children.Add(new TextBlock
            {
                Text = FormatNumber(hit.Amount),
                Foreground = GetFrozenBrush(numColor),
                FontFamily = MonoFont,
                FontSize = hit.IsCrit ? critFont : normalFont,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            });

            if (hit.IsCrit && hit.IsDouble)
            {
                leftCluster.Children.Add(MakeMiniBadge("CRIT 2x", Color.FromRgb(0xF5, 0x9E, 0x0B), 9.5));
            }
            else if (hit.IsCrit)
            {
                leftCluster.Children.Add(MakeMiniBadge("CRIT", Color.FromRgb(0xFB, 0xBF, 0x24), 9.5));
            }
            else if (hit.IsDouble)
            {
                leftCluster.Children.Add(MakeMiniBadge("DOUBLE", Color.FromRgb(0xEC, 0x48, 0x99), 9.5));
            }
            else if (hit.IsMulti && showMultiBadge)
            {
                leftCluster.Children.Add(MakeMiniBadge("MULTI", Color.FromRgb(0x38, 0xBD, 0xF8), 9.5));
            }

            DockPanel.SetDock(leftCluster, Dock.Left);
            dp.Children.Add(leftCluster);

            if (!isNarrow && showSkillName)
            {
                dp.Children.Add(new TextBlock
                {
                    Text = hit.DisplaySkill,
                    Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = skillFont,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }

            root.Children.Add(dp);
        }

        return root;
    }

    private UIElement BuildDamageTakenWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double bodyFont = ReadableFont(state, 11.0, 10.5, 16.5);
        double hdrFont = ReadableFont(state, 10.5, 10.5, 15.0);

        var root = new StackPanel();
        long total = _latestTelemetry.DamageTakenTotal;
        double dtps = _latestTelemetry.DamageTakenDps;
        var entries = (_latestTelemetry.DamageTakenRecap?.Count > 0 ? _latestTelemetry.DamageTakenRecap : _latestTelemetry.DeathRecap) ?? [];

        if (total == 0 && entries.Count == 0 && editPreview)
        {
            total = 148200;
            dtps = 4850;
            entries =
            [
                new TelemetryDamageTakenItemDto { Source = "Ludra", Skill = "Abyssal Cleave", Amount = 54200, IsCrit = true },
                new TelemetryDamageTakenItemDto { Source = "Ludra", Skill = "Void Pulse", Amount = 38900 },
                new TelemetryDamageTakenItemDto { Source = "Ketu", Skill = "Eclipse Burn", Amount = 24100 }
            ];
        }

        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(isEn ? "DAMAGE TAKEN" : "ERLITTENER SCHADEN", $"{FormatNumber(dtps)}/s", Color.FromRgb(0xFB, 0x71, 0x85), hdrFont, iconKind: "shield"));
        }

        bool showTotalLine = state.H >= 100;
        if (showTotalLine)
        {
            root.Children.Add(new TextBlock
            {
                Text = $"{(isEn ? "Total" : "Gesamt")}: {FormatNumber(total)}",
                Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xA4, 0xAF)),
                FontFamily = MonoFont,
                FontSize = hdrFont,
                Margin = new Thickness(0, 0, 0, 3)
            });
        }

        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: showTotalLine ? 62 : 42, rowHeight: Math.Max(26, bodyFont + 15), maxConfigured: 6);
        if (entries.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "No incoming damage yet." : "Noch kein erlittener Schaden.", bodyFont));
            return root;
        }

        long maxAmt = Math.Max(1, entries.Select(x => x.Amount).DefaultIfEmpty(1).Max());
        foreach (var e in entries.Take(visibleRows))
        {
            var rowDock = new DockPanel { Margin = new Thickness(0, 1.5, 0, 1.5) };
            var iconBox = OverlayVisuals.BuildFramedSkillIcon(
                TryGetCachedIcon(e.EffectiveIconUrl),
                e.IsCrit ? "flame" : "shield",
                20,
                Color.FromRgb(0xF4, 0x3F, 0x5E));
            iconBox.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(iconBox, Dock.Left);
            rowDock.Children.Add(iconBox);

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var dp = new DockPanel();
            var rightStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (e.IsCrit)
            {
                rightStack.Children.Add(MakeMiniBadge("CRIT", Color.FromRgb(0xEF, 0x44, 0x44), 9.0));
            }
            rightStack.Children.Add(new TextBlock
            {
                Text = $"-{FormatNumber(e.Amount)}",
                Foreground = GetFrozenBrush(e.IsCrit ? Color.FromRgb(0xFD, 0xE0, 0x47) : Color.FromRgb(0xF8, 0x71, 0x71)),
                FontFamily = MonoFont,
                FontSize = bodyFont,
                FontWeight = FontWeights.Bold
            });
            DockPanel.SetDock(rightStack, Dock.Right);
            dp.Children.Add(rightStack);

            dp.Children.Add(new TextBlock
            {
                Text = state.W < 230 ? e.DisplaySkill : $"{e.DisplaySource} · {e.DisplaySkill}",
                Foreground = GetFrozenBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = bodyFont,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 4, 0)
            });
            sp.Children.Add(dp);
            sp.Children.Add(MakeProgressBar((double)e.Amount / maxAmt, 4, Color.FromRgb(0xDC, 0x26, 0x26), Color.FromRgb(0xF8, 0x71, 0x71)));
            rowDock.Children.Add(sp);
            root.Children.Add(rowDock);
        }

        return root;
    }

    private UIElement BuildDeathRecapWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 250;
        double bodyFont = ReadableFont(state, 11.0, 10.5, 16.5);
        double hdrFont = ReadableFont(state, 10.5, 10.5, 15.0);

        var root = new StackPanel();
        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(isEn ? "DEATH RECAP" : "TODESÜBERSICHT", isNarrow ? "" : (isEn ? "LAST HITS" : "LETZTE HITS"), Color.FromRgb(0xEF, 0x44, 0x44), hdrFont, iconKind: "skull"));
        }

        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: Math.Max(27, bodyFont + 16), maxConfigured: 8);
        var recap = (_latestTelemetry.DeathRecap ?? []).TakeLast(visibleRows).Reverse().ToList();
        if (recap.Count == 0 && editPreview)
        {
            recap =
            [
                new TelemetryDamageTakenItemDto { Timestamp = "-0.4s", Source = "Ludra", Skill = "Cataclysm Slam", Amount = 42800, IsCrit = true },
                new TelemetryDamageTakenItemDto { Timestamp = "-1.8s", Source = "Ludra", Skill = "Void Rift", Amount = 26400 },
                new TelemetryDamageTakenItemDto { Timestamp = "-3.1s", Source = "Abyssal Add", Skill = "Shadow Bolt", Amount = 14900 },
                new TelemetryDamageTakenItemDto { Timestamp = "-4.5s", Source = "Ludra", Skill = "Soul Drain", Amount = 11200 }
            ];
        }

        if (recap.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "No lethal hits recorded." : "Keine tödlichen Treffer.", bodyFont));
            return root;
        }

        foreach (var hit in recap.Take(visibleRows))
        {
            var row = new Border
            {
                Background = GetFrozenBrush(Color.FromArgb(0x22, 0xEF, 0x44, 0x44)),
                BorderBrush = GetFrozenBrush(Color.FromArgb(0x55, 0xEF, 0x44, 0x44)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(isNarrow ? 4 : 6, 3, isNarrow ? 4 : 6, 3),
                Margin = new Thickness(0, 1.5, 0, 1.5)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = isNarrow ? new GridLength(0) : new GridLength(38) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconBox = OverlayVisuals.BuildFramedSkillIcon(
                TryGetCachedIcon(hit.EffectiveIconUrl),
                hit.IsCrit ? "skull" : "flame",
                19,
                Color.FromRgb(0xEF, 0x44, 0x44));
            iconBox.Margin = new Thickness(0, 0, 5, 0);
            Grid.SetColumn(iconBox, 0);
            g.Children.Add(iconBox);

            if (!isNarrow)
            {
                var ts = new TextBlock { Text = string.IsNullOrWhiteSpace(hit.Timestamp) ? "-1s" : hit.Timestamp, Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), FontFamily = MonoFont, FontSize = hdrFont, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(ts, 1);
                g.Children.Add(ts);
            }

            var desc = new TextBlock { Text = isNarrow ? hit.DisplaySkill : $"{hit.DisplaySource}: {hit.DisplaySkill}", Foreground = GetFrozenBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)), FontSize = bodyFont, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(desc, 2);
            g.Children.Add(desc);

            var dmgStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            if (hit.IsCrit)
            {
                dmgStack.Children.Add(MakeMiniBadge("CRIT", Color.FromRgb(0xF5, 0x9E, 0x0B), 9.0));
            }
            dmgStack.Children.Add(new TextBlock { Text = $"-{FormatNumber(hit.Amount)}", Foreground = GetFrozenBrush(hit.IsCrit ? Color.FromRgb(0xFD, 0xE0, 0x47) : Color.FromRgb(0xF8, 0x71, 0x71)), FontFamily = MonoFont, FontSize = bodyFont, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(dmgStack, 3);
            g.Children.Add(dmgStack);

            row.Child = g;
            root.Children.Add(row);
        }

        return root;
    }

    private UIElement? BuildLossOfControlWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview, out bool standbyTransparent)
    {
        double mainFont = ReadableFont(state, 12.0, 10.5, 17.5);
        var activeCcs = GetActiveLossOfControlItems();
        var cc = activeCcs.FirstOrDefault();

        // In live Play Mode with NO active CC: stay completely clean & transparent so HUD isn't cluttered!
        if (cc is null && !editPreview)
        {
            standbyTransparent = true;
            return null;
        }

        standbyTransparent = false;
        string ccCategory = cc is not null ? cc.EffectiveCcCategory : "STUN";
        string ccName = cc is not null && !string.IsNullOrWhiteSpace(cc.DisplayName) ? cc.DisplayName : "Shockwave Stun";
        double rem = cc is not null ? GetLiveRemainingSeconds(cc) : 2.4;
        double dur = Math.Max(rem, cc?.EffectiveDuration ?? 3.5);
        double iconSize = Math.Clamp(state.H - 16, 26, 40);

        Color ccAccent = ccCategory switch
        {
            "STUN" or "KNOCKDOWN" or "PARALYZE" => Color.FromRgb(0xEF, 0x44, 0x44),
            "FEAR" or "SLEEP" => Color.FromRgb(0xC0, 0x84, 0xFC),
            "SILENCE" => Color.FromRgb(0x38, 0xBD, 0xF8),
            "ROOT" or "BLIND" => Color.FromRgb(0xF5, 0x9E, 0x0B),
            _ => Color.FromRgb(0xEF, 0x44, 0x44)
        };

        var outer = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var ccIcon = OverlayVisuals.BuildFramedSkillIcon(
            TryGetCachedIcon(cc?.EffectiveIconUrl),
            "chain",
            iconSize,
            ccAccent);
        ccIcon.BorderThickness = new Thickness(1.5);
        ccIcon.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(ccIcon, Dock.Left);
        outer.Children.Add(ccIcon);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };

        var rightCluster = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        if (activeCcs.Count > 1)
        {
            rightCluster.Children.Add(MakeMiniBadge($"+{activeCcs.Count - 1}", Color.FromRgb(0xF5, 0x9E, 0x0B), 9.0));
        }
        rightCluster.Children.Add(new TextBlock
        {
            Text = $"{rem:0.0}s",
            Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
            FontFamily = MonoFont,
            FontSize = mainFont,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });
        DockPanel.SetDock(rightCluster, Dock.Right);
        top.Children.Add(rightCluster);

        var leftCluster = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var catBadge = MakeMiniBadge(ccCategory, ccAccent, 9.5);
        catBadge.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(catBadge, Dock.Left);
        leftCluster.Children.Add(catBadge);

        leftCluster.Children.Add(new TextBlock
        {
            Text = ccName,
            Foreground = GetFrozenBrush(Color.FromRgb(0xFE, 0xCA, 0xCA)),
            FontSize = mainFont,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        top.Children.Add(leftCluster);

        right.Children.Add(top);
        right.Children.Add(MakeProgressBar(rem / Math.Max(0.1, dur), 9, ccAccent, Color.FromRgb(0xF5, 0x9E, 0x0B)));
        outer.Children.Add(right);
        return outer;
    }

    private UIElement BuildPvpHudWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 250;
        double hdrFont = ReadableFont(state, 10.5, 10.5, 15.0);
        double bodyFont = ReadableFont(state, 11.5, 10.5, 16.5);

        var root = new StackPanel();
        var arena = _latestPvp.ActiveArenaMatch ?? _latestPvp.Diagnostics?.ActiveArenaMatch;
        var abyss = _latestPvp.ActiveAbyssSession;

        if (arena is not null && !string.IsNullOrWhiteSpace(arena.OpponentName))
        {
            root.Children.Add(MakeWidgetHeader($"ARENA · {arena.Mode}", "LIVE", Color.FromRgb(0xF4, 0x3F, 0x5E), hdrFont, iconKind: "sword"));
            var oppRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 5) };
            oppRow.Children.Add(MakeClassIconElement(arena.OpponentClass, arena.OpponentClassIconUrl, 20, ResolveClassColor(arena.OpponentClass)));
            oppRow.Children.Add(new TextBlock { Text = $"vs {arena.OpponentName}", Foreground = Brushes.White, FontSize = bodyFont, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(oppRow);

            var grid = new UniformGrid { Columns = 2 };
            grid.Children.Add(MakeKpiTile(isEn ? "DEALT" : "SCHADEN", FormatNumber(arena.DamageDealt), Color.FromRgb(0x4A, 0xDE, 0x80), bodyFont));
            grid.Children.Add(MakeKpiTile(isEn ? "TAKEN" : "ERLITTEN", FormatNumber(arena.DamageTaken), Color.FromRgb(0xFB, 0x71, 0x85), bodyFont));
            root.Children.Add(grid);
            return root;
        }

        var pvpSummary = _latestTelemetry.PvpSummary;
        string zone = !string.IsNullOrWhiteSpace(abyss?.Zone)
            ? abyss!.Zone
            : !string.IsNullOrWhiteSpace(pvpSummary?.Zone)
                ? pvpSummary!.Zone
                : !string.IsNullOrWhiteSpace(_latestPvp.AutoDetect?.CurrentZone)
                    ? _latestPvp.AutoDetect!.CurrentZone
                    : (editPreview ? "Reshanta (Abyss)" : (isEn ? "Abyss PvP Sensor" : "Abyss PvP-Sensor"));

        int kills = abyss?.Kills ?? (pvpSummary?.Kills > 0 ? pvpSummary.Kills : (editPreview ? 7 : 0));
        int deaths = abyss?.Deaths ?? (pvpSummary?.Deaths > 0 ? pvpSummary.Deaths : (editPreview ? 1 : 0));
        long ap = abyss?.EffectiveApGained ?? (pvpSummary?.ApGained > 0 ? pvpSummary.ApGained : (editPreview ? 18450 : 0));
        string opponentServer = ResolveDetectedAbyssOpponentServer(editPreview);
        string badge = (abyss is not null || pvpSummary?.InAbyss == true) ? "LIVE" : (_latestPvp.Diagnostics?.NpcapActive == true ? "ON" : "IDLE");

        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(zone.ToUpperInvariant(), isNarrow ? "" : badge, abyss is not null ? Color.FromRgb(0x4A, 0xDE, 0x80) : Color.FromRgb(0x38, 0xBD, 0xF8), hdrFont, iconKind: "sword"));
        }

        bool showApPerHour = state.GetOptionBool("showApPerHour", true);
        bool showArenaStatus = state.GetOptionBool("showArenaStatus", true);

        long apPerHour = 0;
        if (showApPerHour && ap > 0 && abyss is not null)
        {
            string startedRaw = !string.IsNullOrWhiteSpace(abyss.StartedUtc) ? abyss.StartedUtc : abyss.StartedAtUtc;
            if (TryParseUtcTimestamp(startedRaw, out var startedUtc))
            {
                double elapsedSec = (DateTime.UtcNow - startedUtc).TotalSeconds;
                if (elapsedSec >= 30.0)
                {
                    apPerHour = (long)Math.Round((ap / elapsedSec) * 3600.0);
                }
            }
        }

        var kpi = new UniformGrid { Columns = isNarrow ? 2 : 3, Margin = new Thickness(0, 2, 0, 4) };
        kpi.Children.Add(MakeKpiTile(isNarrow ? "K/D" : "KILLS", isNarrow ? $"{kills}/{deaths}" : kills.ToString(CultureInfo.InvariantCulture), Color.FromRgb(0x4A, 0xDE, 0x80), bodyFont));
        if (!isNarrow)
        {
            kpi.Children.Add(MakeKpiTile("DEATHS", deaths.ToString(CultureInfo.InvariantCulture), Color.FromRgb(0xFB, 0x71, 0x85), bodyFont));
        }
        kpi.Children.Add(MakeKpiTile(apPerHour > 0 ? "AP/H" : "AP", apPerHour > 0 ? FormatNumber(apPerHour) : $"+{FormatNumber(ap)}", Color.FromRgb(0x38, 0xBD, 0xF8), bodyFont));
        root.Children.Add(kpi);

        if (state.H >= 112)
        {
            var oppRow2 = new DockPanel { Margin = new Thickness(0, 1, 0, 0) };
            if (!string.IsNullOrWhiteSpace(opponentServer))
            {
                var oppPill = MakeMiniBadge(
                    isNarrow ? $"⚔ {opponentServer}" : $"{(isEn ? "OPP" : "GEGNER")}: {opponentServer}",
                    Color.FromRgb(0xF4, 0x3F, 0x5E),
                    Math.Min(12.5, hdrFont));
                DockPanel.SetDock(oppPill, Dock.Left);
                oppRow2.Children.Add(oppPill);
            }

            if (!isNarrow && showArenaStatus)
            {
                int wins = _latestPvp.ArenaMatches.Count(m => string.Equals(m.Result, "win", StringComparison.OrdinalIgnoreCase));
                int losses = _latestPvp.ArenaMatches.Count(m => string.Equals(m.Result, "loss", StringComparison.OrdinalIgnoreCase));
                oppRow2.Children.Add(new TextBlock
                {
                    Text = $"Arena {wins}W-{losses}L",
                    Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontFamily = MonoFont,
                    FontSize = hdrFont,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            root.Children.Add(oppRow2);
        }

        return root;
    }

    private string ResolveDetectedAbyssOpponentServer(bool editPreview)
    {
        if (!string.IsNullOrWhiteSpace(_latestPvp.ActiveAbyssSession?.EffectiveOpponentServer))
        {
            return _latestPvp.ActiveAbyssSession.EffectiveOpponentServer;
        }

        if (!string.IsNullOrWhiteSpace(_latestPvp.DetectedOpponentServerName))
        {
            return _latestPvp.DetectedOpponentServerName;
        }

        if (!string.IsNullOrWhiteSpace(_latestPvp.AutoDetect?.EffectiveOpponentServer))
        {
            return _latestPvp.AutoDetect.EffectiveOpponentServer;
        }

        if (!string.IsNullOrWhiteSpace(_latestPvp.Diagnostics?.EffectiveOpponentServer))
        {
            return _latestPvp.Diagnostics.EffectiveOpponentServer;
        }

        if (!string.IsNullOrWhiteSpace(_latestTelemetry.AbyssOpponentServer))
        {
            return _latestTelemetry.AbyssOpponentServer;
        }

        if (_latestTelemetry.TargetPlayer is { IsHostile: true } hostileTarget
            && !string.IsNullOrWhiteSpace(hostileTarget.ServerName))
        {
            return hostileTarget.ServerName;
        }

        return editPreview ? "Siel (Asmo)" : "";
    }

    private UIElement BuildSkillPopupsWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double mainFont = ReadableFont(state, 11.5, 10.5, 16.5);
        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        int maxCards = state.H >= 96 ? 2 : 1;
        var popups = GetActiveSkillPopups().Take(maxCards).ToList();
        if (popups.Count == 0 && editPreview)
        {
            popups =
            [
                new TelemetrySkillPopupDto { Skill = "Theostone: Lightning", Tag = "PROC", Amount = 48600, IsCrit = true },
                new TelemetrySkillPopupDto { Skill = "Aether Burst", Tag = "CRIT", Amount = 82400, IsCrit = true }
            ];
            popups = popups.Take(maxCards).ToList();
        }

        if (popups.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "Waiting for Theostone / burst procs..." : "Warte auf Theostone- / Burst-Procs...", mainFont));
            return root;
        }

        double iconSize = maxCards > 1 ? 26 : Math.Clamp(state.H - 24, 26, 36);
        foreach (var popup in popups)
        {
            Color accent = popup.IsCrit ? Color.FromRgb(0xF5, 0x9E, 0x0B) : Color.FromRgb(0x38, 0xBD, 0xF8);
            var banner = new Border
            {
                Background = OverlayVisuals.CreateFrozenLinearGradient(
                    Color.FromArgb(0x36, accent.R, accent.G, accent.B),
                    Color.FromArgb(0x18, 0x0B, 0x0F, 0x1A),
                    0),
                BorderBrush = GetFrozenBrush(Color.FromArgb(0xB8, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(6, 4, 7, 4),
                Margin = new Thickness(0, 1.5, 0, 1.5)
            };

            var dp = new DockPanel();
            var skIcon = OverlayVisuals.BuildFramedSkillIcon(
                TryGetCachedIcon(popup.IconUrl),
                "bolt",
                iconSize,
                accent);
            skIcon.Margin = new Thickness(0, 0, 7, 0);
            DockPanel.SetDock(skIcon, Dock.Left);
            dp.Children.Add(skIcon);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            string tagText = string.IsNullOrWhiteSpace(popup.Tag) ? (popup.IsCrit ? "CRIT" : "PROC") : popup.Tag.ToUpperInvariant();
            right.Children.Add(MakeMiniBadge(tagText, accent, 9.5));
            if (popup.Amount > 0)
            {
                right.Children.Add(new TextBlock
                {
                    Text = $"+{FormatNumber(popup.Amount)}",
                    Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                    FontFamily = MonoFont,
                    FontSize = mainFont,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            DockPanel.SetDock(right, Dock.Right);
            dp.Children.Add(right);

            dp.Children.Add(new TextBlock
            {
                Text = popup.DisplaySkill,
                Foreground = GetFrozenBrush(Color.FromRgb(0xFE, 0xF3, 0xC7)),
                FontSize = mainFont,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            banner.Child = dp;
            root.Children.Add(banner);
        }

        return root;
    }

    private UIElement BuildTrainingDummyWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double hdrFont = ReadableFont(state, 10.5, 10.5, 15.0);
        double heroFont = ReadableFont(state, 17.0, 13.0, 24.0);
        double subFont = ReadableFont(state, 10.5, 10.5, 15.0);

        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var dummy = _latestTelemetry.TrainingDummy;
        bool active = dummy?.IsActive == true;
        double dps = active ? dummy!.Dps : (editPreview ? 91450 : 0);
        long total = active ? dummy!.TotalDamage : (editPreview ? 5_487_000 : 0);
        double dur = active ? dummy!.DurationSeconds : (editPreview ? 60 : 0);
        double critPct = active ? dummy!.CritPercent : (editPreview ? 52.4 : 0);

        if (state.ShowHeader)
        {
            string dummyHeader = active && !string.IsNullOrWhiteSpace(dummy?.TargetName)
                ? dummy!.TargetName.ToUpperInvariant()
                : (isEn ? "TRAINING DUMMY" : "TRAININGSPUPPE");
            root.Children.Add(MakeWidgetHeader(dummyHeader, state.W < 220 ? "" : (active ? "PARSING" : "READY"), Color.FromRgb(0x4A, 0xDE, 0x80), hdrFont, iconKind: "target"));
        }

        root.Children.Add(new TextBlock
        {
            Text = $"{FormatNumber(dps)} DPS",
            Foreground = GetFrozenBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
            FontFamily = MonoFont,
            FontSize = heroFont,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1, 0, 3)
        });

        if (state.H >= 92)
        {
            var sub = new DockPanel();
            string rightMeta = (state.GetOptionBool("showCritRate", true) && critPct > 0 && state.W >= 220)
                ? $"C:{critPct:0}% · {FormatDuration(dur)}"
                : FormatDuration(dur);
            var durTb = new TextBlock { Text = rightMeta, Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), FontFamily = MonoFont, FontSize = subFont, Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(durTb, Dock.Right);
            sub.Children.Add(durTb);
            sub.Children.Add(new TextBlock { Text = $"{(isEn ? "Total" : "Gesamt")}: {FormatNumber(total)}", Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)), FontFamily = MonoFont, FontSize = subFont, TextTrimming = TextTrimming.CharacterEllipsis });
            root.Children.Add(sub);
        }

        return root;
    }

    // ==================== HEALTH & PARTY WIDGETS (11) ====================

    private UIElement BuildBossHealthWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 260;
        double nameFont = ReadableFont(state, 12.0, 10.5, 17.5);
        double pctFont = ReadableFont(state, 11.5, 10.5, 17.0);

        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var boss = _latestTelemetry.BossHealth;
        long cur = boss?.EffectiveCurrent > 0 ? boss.EffectiveCurrent : _latestSnapshot.BossCurrentHp;
        long max = boss?.EffectiveMax > 0 ? boss.EffectiveMax : _latestSnapshot.BossMaxHp;

        // Clean idle state instead of misleading "100.0%" when no live boss target exists
        if (max <= 0 && !editPreview)
        {
            var idleRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
            var crownIdle = OverlayVisuals.BuildVectorBadgeIcon("crown", 15, Color.FromRgb(0x64, 0x74, 0x8B));
            crownIdle.Margin = new Thickness(0, 0, 6, 0);
            idleRow.Children.Add(crownIdle);
            idleRow.Children.Add(new TextBlock
            {
                Text = isEn ? "No Boss Target" : "Kein Boss-Ziel",
                Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                FontSize = nameFont,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(idleRow);
            root.Children.Add(MakeProgressBar(0, Math.Clamp(state.H - 36, 8, 16), Color.FromRgb(0x47, 0x55, 0x69), Color.FromRgb(0x64, 0x74, 0x8B)));
            return root;
        }

        string name = !string.IsNullOrWhiteSpace(boss?.Name)
            ? boss!.Name
            : (!string.IsNullOrWhiteSpace(_latestSnapshot.EncounterName)
               && !string.Equals(_latestSnapshot.EncounterName, "Bereit", StringComparison.OrdinalIgnoreCase)
               && !string.Equals(_latestSnapshot.EncounterName, "Ready", StringComparison.OrdinalIgnoreCase)
                ? _latestSnapshot.EncounterName
                : "Abyssal Forge: Ludra");

        if (max <= 0 && editPreview)
        {
            cur = 34_200_000;
            max = 50_000_000;
        }

        double pct = boss is not null && boss.EffectiveMax > 0
            ? Math.Clamp(boss.Percent, 0, 100)
            : max > 0 ? Math.Clamp((double)cur / max * 100.0, 0, 100) : 68.4;

        bool showExactHp = state.GetOptionBool("showExactHp", true);
        bool showPhaseMarkers = state.GetOptionBool("showPhaseMarkers", true);

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var valTb = new TextBlock
        {
            Text = (!isNarrow && showExactHp && max > 0) ? $"{FormatNumber(cur)} / {FormatNumber(max)} ({pct:0.0}%)" : $"{pct:0.0}%",
            Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xA4, 0xAF)),
            FontFamily = MonoFont,
            FontSize = pctFont,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(valTb, Dock.Right);
        top.Children.Add(valTb);

        var titleStack = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var crownIcon = OverlayVisuals.BuildVectorBadgeIcon("crown", 16, Color.FromRgb(0xFB, 0xBF, 0x24));
        crownIcon.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(crownIcon, Dock.Left);
        titleStack.Children.Add(crownIcon);
        titleStack.Children.Add(new TextBlock
        {
            Text = name,
            Foreground = GetFrozenBrush(Color.FromRgb(0xFE, 0xCA, 0xCA)),
            FontSize = nameFont,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        top.Children.Add(titleStack);
        root.Children.Add(top);

        double barH = Math.Clamp(state.H - 36, 11, 22);
        var barWrap = new Grid { Height = barH };
        barWrap.Children.Add(MakeProgressBar(pct / 100.0, barH, Color.FromRgb(0xDC, 0x26, 0x26), Color.FromRgb(0xFB, 0x71, 0x85)));
        if (showPhaseMarkers)
        {
            var tickGrid = new UniformGrid { Columns = 4, IsHitTestVisible = false };
            string[] phaseMarks = ["25%", "50%", "75%", ""];
            for (int i = 0; i < 4; i++)
            {
                var cell = new Border
                {
                    BorderBrush = i < 3 ? GetFrozenBrush(Color.FromArgb(0x88, 0x05, 0x08, 0x12)) : Brushes.Transparent,
                    BorderThickness = new Thickness(0, 0, i < 3 ? 1.5 : 0, 0)
                };
                if (i < 3 && barH >= 15 && !isNarrow)
                {
                    cell.Child = new TextBlock
                    {
                        Text = phaseMarks[i],
                        Foreground = GetFrozenBrush(Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)),
                        FontFamily = MonoFont,
                        FontSize = 8.0,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 3, 0)
                    };
                }
                tickGrid.Children.Add(cell);
            }
            barWrap.Children.Add(tickGrid);
        }
        root.Children.Add(barWrap);
        return root;
    }

    private UIElement BuildAuraStripWidget(
        OverlayWidgetStateDto state,
        bool isEn,
        string headerTitle,
        List<TelemetryBuffItemDto>? source,
        bool isDebuff,
        bool editPreview)
    {
        double hdrFont = ReadableFont(state, 10.5, 10.5, 14.5);
        double tileFont = ReadableFont(state, 10.0, 9.5, 13.0);
        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        bool showHdr = state.ShowHeader && !state.CompactMode && state.H >= 64;
        if (showHdr)
        {
            root.Children.Add(MakeWidgetHeader(
                headerTitle,
                (source?.Count ?? 0).ToString(CultureInfo.InvariantCulture),
                isDebuff ? Color.FromRgb(0xF8, 0x71, 0x71) : Color.FromRgb(0x4A, 0xDE, 0x80),
                hdrFont,
                iconKind: isDebuff ? "flame" : "buff"));
        }

        int maxAuras = Math.Clamp(state.MaxItems > 0 ? state.MaxItems : 8, 2, 14);
        var items = (source ?? []).Take(maxAuras).ToList();
        if (items.Count == 0 && editPreview)
        {
            items = isDebuff
                ? [
                    new TelemetryBuffItemDto { Name = "Bleed", RemainingSeconds = 8.2, DurationSeconds = 12.0, Stacks = 2, IsDebuff = true },
                    new TelemetryBuffItemDto { Name = "Armor Break", RemainingSeconds = 11.5, DurationSeconds = 15.0, Stacks = 1, IsDebuff = true },
                    new TelemetryBuffItemDto { Name = "Eclipse Curse", RemainingSeconds = 4.6, DurationSeconds = 10.0, Stacks = 1, IsDebuff = true, Dispellable = true }
                  ]
                : [
                    new TelemetryBuffItemDto { Name = "Fury", RemainingSeconds = 18.4, DurationSeconds = 30.0, Stacks = 3 },
                    new TelemetryBuffItemDto { Name = "Haste", RemainingSeconds = 24.0, DurationSeconds = 30.0, Stacks = 1 },
                    new TelemetryBuffItemDto { Name = "Aegis Shield", RemainingSeconds = 9.2, DurationSeconds = 15.0, Stacks = 1 },
                    new TelemetryBuffItemDto { Name = "Aether", RemainingSeconds = 42.0, DurationSeconds = 60.0, Stacks = 5 }
                  ];
        }

        if (items.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "None active" : "Keine aktiv", hdrFont));
            return root;
        }

        double tileSize = state.CompactMode
            ? 32
            : Math.Clamp(state.H - (showHdr ? 30 : 12), 34, 42);

        var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var aura in items)
        {
            double liveRem = editPreview && (source is null || source.Count == 0)
                ? aura.RemainingSeconds
                : GetLiveRemainingSeconds(aura);
            var icon = TryGetCachedIcon(aura.EffectiveIconUrl);
            wrap.Children.Add(OverlayVisuals.BuildAuraTile(
                icon,
                aura.DisplayName,
                aura.Stacks,
                liveRem,
                Math.Max(liveRem, aura.EffectiveDuration),
                isDebuff || aura.IsDebuff,
                aura.Dispellable,
                tileSize,
                tileFont));
        }

        root.Children.Add(wrap);
        return root;
    }

    private UIElement BuildPartyDebuffsWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double bodyFont = ReadableFont(state, 10.5, 10.5, 16.0);
        var root = new StackPanel();
        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(isEn ? "PARTY DEBUFFS" : "GRUPPEN-DEBUFFS", state.W < 230 ? "" : "DISPEL", Color.FromRgb(0xF4, 0x3F, 0x5E), bodyFont, iconKind: "dispel"));
        }

        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: Math.Max(29, bodyFont + 18), maxConfigured: 8);
        bool hasLiveDebuffs = false;
        var debuffs = (_latestTelemetry.PartyDebuffs ?? [])
            .Where(d => d is not null && GetLiveRemainingSeconds(d) > 0.05)
            .OrderByDescending(d => d.Dispellable)
            .ThenBy(GetLiveRemainingSeconds)
            .Take(visibleRows)
            .ToList();
        hasLiveDebuffs = debuffs.Count > 0;
        if (debuffs.Count == 0 && editPreview)
        {
            debuffs =
            [
                new TelemetryBuffItemDto { MemberName = "Kratos", Name = "Eclipse Curse", RemainingSeconds = 6.4, DurationSeconds = 10.0, Dispellable = true },
                new TelemetryBuffItemDto { MemberName = "Lyra", Name = "Heal Block", RemainingSeconds = 4.1, DurationSeconds = 8.0, Dispellable = true },
                new TelemetryBuffItemDto { MemberName = GetActiveCharacterName(editPreview), Name = "Void Burn", RemainingSeconds = 9.0, DurationSeconds = 12.0, Dispellable = false }
            ];
        }

        if (debuffs.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "Party clean — 0 dispels" : "Gruppe sauber — 0 Dispels", bodyFont));
            return root;
        }

        foreach (var d in debuffs.Take(visibleRows))
        {
            double liveRem = hasLiveDebuffs ? GetLiveRemainingSeconds(d) : d.RemainingSeconds;
            Color accent = d.Dispellable ? Color.FromRgb(0xF5, 0x9E, 0x0B) : Color.FromRgb(0xEF, 0x44, 0x44);
            var row = new Border
            {
                Background = GetFrozenBrush(d.Dispellable ? Color.FromArgb(0x2C, 0xF5, 0x9E, 0x0B) : Color.FromArgb(0x20, 0xEF, 0x44, 0x44)),
                BorderBrush = GetFrozenBrush(Color.FromArgb(d.Dispellable ? (byte)0xB0 : (byte)0x55, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(d.Dispellable ? 1.2 : 1.0),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(5, 3, 5, 3),
                Margin = new Thickness(0, 1.5, 0, 1.5)
            };

            var dp = new DockPanel();
            var iconBox = OverlayVisuals.BuildFramedSkillIcon(
                TryGetCachedIcon(d.EffectiveIconUrl),
                d.Dispellable ? "dispel" : "flame",
                22,
                accent);
            iconBox.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(iconBox, Dock.Left);
            dp.Children.Add(iconBox);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
            if (d.Dispellable && state.W >= 220)
            {
                right.Children.Add(MakeMiniBadge("DISPEL", Color.FromRgb(0xF5, 0x9E, 0x0B), 9.0));
            }
            right.Children.Add(new TextBlock
            {
                Text = $"{liveRem:0.0}s",
                Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                FontFamily = MonoFont,
                FontSize = bodyFont,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(right, Dock.Right);
            dp.Children.Add(right);

            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock
            {
                Text = state.W < 220 ? d.DisplayName : $"{d.MemberName} · {d.DisplayName}",
                Foreground = Brushes.White,
                FontSize = bodyFont,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            mid.Children.Add(MakeProgressBar(
                Math.Clamp(liveRem / Math.Max(0.1, Math.Max(liveRem, d.EffectiveDuration)), 0, 1),
                3,
                accent,
                LightenColor(accent, 0.3)));
            dp.Children.Add(mid);

            row.Child = dp;
            root.Children.Add(row);
        }

        return root;
    }

    private UIElement BuildPartyFramesWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double bodyFont = ReadableFont(state, 11.0, 10.5, 16.5);
        double rowH = Math.Round(Math.Clamp(bodyFont + 14, 24, 34));

        var root = new StackPanel();
        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: rowH + 3, maxConfigured: 6);
        var members = GetMergedLivePartyMembers(editPreview).Take(visibleRows).ToList();
        bool encounterInCombat = _latestSnapshot.InCombat || _latestTelemetry.InCombat;

        if (state.ShowHeader)
        {
            string rightHdr = state.W < 220 ? "" : (members.Count > 0 ? $"{members.Count} HP" : "HP");
            root.Children.Add(MakeWidgetHeader(isEn ? "PARTY FRAMES" : "GRUPPENFENSTER", rightHdr, Color.FromRgb(0x4A, 0xDE, 0x80), ReadableFont(state, 10.5, 10.5, 15.0)));
        }

        if (members.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "No party members detected." : "Keine Gruppenmitglieder erkannt.", bodyFont));
            return root;
        }

        foreach (var m in members.Take(visibleRows))
        {
            var clsColor = ResolveClassColor(m.ClassName);
            var (glyph, statusCol, _, _) = GetPartyMemberStatus(m, encounterInCombat);
            double hp = m.IsDead ? 0 : Math.Clamp(m.HpPercent, 0, 100);
            var bar = new Border
            {
                Height = rowH,
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 1.5, 0, 1.5),
                Background = GetFrozenBrush(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF)),
                BorderBrush = GetFrozenBrush(m.IsSelf ? clsColor : Color.FromArgb(0x30, clsColor.R, clsColor.G, clsColor.B)),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            var g = new Grid();
            var fillColor = hp > 45 ? Color.FromRgb(0x16, 0xA3, 0x4A) : hp > 20 ? Color.FromRgb(0xD9, 0x77, 0x06) : Color.FromRgb(0xDC, 0x26, 0x26);
            if (hp > 0.5)
            {
                var fillGrid = new Grid();
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, hp), GridUnitType.Star) });
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0, 100.0 - hp), GridUnitType.Star) });
                var fill = new Border { Background = GetFrozenBrush(Color.FromArgb(0x55, fillColor.R, fillColor.G, fillColor.B)) };
                Grid.SetColumn(fill, 0);
                fillGrid.Children.Add(fill);
                g.Children.Add(fillGrid);
            }

            var dp = new DockPanel { Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            var icon = MakeClassIconElement(m.ClassName, m.ClassIconUrl, Math.Clamp(rowH - 8, 15, 22), clsColor);
            DockPanel.SetDock(icon, Dock.Left);
            dp.Children.Add(icon);

            var rightCluster = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
            if (m.ActiveDebuffCount > 0)
            {
                rightCluster.Children.Add(MakeMiniBadge($"{m.ActiveDebuffCount}!", Color.FromRgb(0xF5, 0x9E, 0x0B), 8.5));
            }
            rightCluster.Children.Add(new TextBlock { Text = $"{glyph} ", Foreground = GetFrozenBrush(statusCol), FontFamily = MonoFont, FontSize = bodyFont - 0.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            rightCluster.Children.Add(new TextBlock { Text = m.IsDead ? "DEAD" : $"{hp:0}%", Foreground = GetFrozenBrush(m.IsDead ? Color.FromRgb(0xF8, 0x71, 0x71) : Color.FromRgb(0xE2, 0xE8, 0xF0)), FontFamily = MonoFont, FontSize = bodyFont, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(rightCluster, Dock.Right);
            dp.Children.Add(rightCluster);

            dp.Children.Add(new TextBlock { Text = (m.IsLeader ? "★ " : "") + m.Name, Foreground = Brushes.White, FontSize = bodyFont, FontWeight = m.IsSelf ? FontWeights.Bold : FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            g.Children.Add(dp);
            bar.Child = g;
            root.Children.Add(bar);
        }

        return root;
    }

    private UIElement BuildPlayerHealthWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 235;
        double font = ReadableFont(state, 10.5, 10.5, 16.0);

        var hp = _latestTelemetry.PlayerHealth;
        bool hasLiveHp = hp is not null && hp.EffectiveMax > 0;
        long cur = hasLiveHp ? hp!.EffectiveCurrent : (editPreview ? 28450 : 0);
        long max = hasLiveHp ? hp!.EffectiveMax : (editPreview ? 30800 : 0);
        long shield = hasLiveHp ? Math.Max(0, hp!.Shield) : (editPreview ? 4200 : 0);
        double pct = hasLiveHp
            ? Math.Clamp(hp!.Percent > 0 ? hp.Percent : (double)cur / max * 100.0, 0, 100)
            : (editPreview ? 92.4 : 0.0);
        int lowWarnPct = state.GetOptionInt("lowHpWarnPct", 30);
        bool showShield = state.GetOptionBool("showShieldBar", true) && shield > 0;

        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };

        var rightVals = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        if (showShield && !isNarrow)
        {
            rightVals.Children.Add(new TextBlock
            {
                Text = $"+{FormatNumber(shield)} ",
                Foreground = GetFrozenBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                FontFamily = MonoFont,
                FontSize = Math.Max(9.5, font - 0.5),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        rightVals.Children.Add(new TextBlock
        {
            Text = (!hasLiveHp && !editPreview)
                ? "--"
                : (!isNarrow && max > 0 && state.GetOptionBool("showExactNumbers", true)
                    ? $"{FormatNumber(cur)} / {FormatNumber(max)} ({pct:0}%)"
                    : $"{pct:0}%"),
            Foreground = GetFrozenBrush(!hasLiveHp && !editPreview ? Color.FromRgb(0x64, 0x74, 0x8B) : Colors.White),
            FontFamily = MonoFont,
            FontSize = font,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });
        DockPanel.SetDock(rightVals, Dock.Right);
        top.Children.Add(rightVals);

        var leftLbl = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var shieldIcon = OverlayVisuals.BuildVectorBadgeIcon("shield", 14, showShield ? Color.FromRgb(0x38, 0xBD, 0xF8) : Color.FromRgb(0x4A, 0xDE, 0x80));
        shieldIcon.Margin = new Thickness(0, 0, 5, 0);
        DockPanel.SetDock(shieldIcon, Dock.Left);
        leftLbl.Children.Add(shieldIcon);
        leftLbl.Children.Add(new TextBlock
        {
            Text = isEn ? "PLAYER HP" : "SPIELER-HP",
            Foreground = GetFrozenBrush(Color.FromRgb(0x86, 0xEF, 0xAC)),
            FontSize = font,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        top.Children.Add(leftLbl);
        root.Children.Add(top);

        double barH = Math.Clamp(state.H - 28, 9, 18);
        var barHost = new Grid { Height = barH };
        Color barStart = (!hasLiveHp && !editPreview)
            ? Color.FromRgb(0x47, 0x55, 0x69)
            : pct <= lowWarnPct ? Color.FromRgb(0xDC, 0x26, 0x26) : Color.FromRgb(0x16, 0xA3, 0x4A);
        Color barEnd = (!hasLiveHp && !editPreview)
            ? Color.FromRgb(0x64, 0x74, 0x8B)
            : pct <= lowWarnPct ? Color.FromRgb(0xF8, 0x71, 0x71) : Color.FromRgb(0x4A, 0xDE, 0x80);
        barHost.Children.Add(MakeProgressBar(pct / 100.0, barH, barStart, barEnd));

        // Player Shield overlay bar when hp.Shield > 0
        if (showShield)
        {
            double shieldRatio = max > 0 ? Math.Clamp((double)shield / max, 0.04, 1.0) : 0.15;
            var shieldOverlay = new Grid { IsHitTestVisible = false };
            shieldOverlay.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(shieldRatio, GridUnitType.Star) });
            shieldOverlay.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0, 1.0 - shieldRatio), GridUnitType.Star) });
            var shieldFill = new Border
            {
                CornerRadius = new CornerRadius(barH / 2.0),
                Background = OverlayVisuals.CreateFrozenLinearGradient(
                    Color.FromArgb(0xC8, 0x38, 0xBD, 0xF8),
                    Color.FromArgb(0xAA, 0xE0, 0xF2, 0xFE),
                    0),
                BorderBrush = GetFrozenBrush(Color.FromRgb(0x7D, 0xD3, 0xFC)),
                BorderThickness = new Thickness(0.8),
                Height = Math.Max(4, barH * 0.44),
                VerticalAlignment = VerticalAlignment.Top
            };
            Grid.SetColumn(shieldFill, 0);
            shieldOverlay.Children.Add(shieldFill);
            barHost.Children.Add(shieldOverlay);
        }

        root.Children.Add(barHost);
        return root;
    }

    private UIElement BuildPlayerStaminaWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double font = ReadableFont(state, 10.5, 10.5, 16.0);
        var st = _latestTelemetry.PlayerStamina;
        bool hasLive = st is not null && st.EffectiveMax > 0;
        double pct = hasLive
            ? Math.Clamp(st!.Percent > 0 ? st.Percent : (double)st.EffectiveCurrent / st.EffectiveMax * 100.0, 0, 100)
            : (editPreview ? 78.0 : 0.0);
        int lowWarn = state.GetOptionInt("lowStaminaWarnPct", 25);

        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
        var valTb = new TextBlock
        {
            Text = (!hasLive && !editPreview) ? "--" : $"{pct:0}%",
            Foreground = GetFrozenBrush(!hasLive && !editPreview ? Color.FromRgb(0x64, 0x74, 0x8B) : Color.FromRgb(0xFE, 0xF0, 0x8A)),
            FontFamily = MonoFont,
            FontSize = font,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(valTb, Dock.Right);
        top.Children.Add(valTb);

        var leftLbl = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var boltIcon = OverlayVisuals.BuildVectorBadgeIcon("bolt", 14, Color.FromRgb(0xFA, 0xCC, 0x15));
        boltIcon.Margin = new Thickness(0, 0, 5, 0);
        DockPanel.SetDock(boltIcon, Dock.Left);
        leftLbl.Children.Add(boltIcon);
        leftLbl.Children.Add(new TextBlock { Text = isEn ? "STAMINA" : "AUSDAUER", Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)), FontSize = font, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        top.Children.Add(leftLbl);
        root.Children.Add(top);
        Color startCol = (!hasLive && !editPreview) ? Color.FromRgb(0x47, 0x55, 0x69) : pct <= lowWarn ? Color.FromRgb(0xDC, 0x26, 0x26) : Color.FromRgb(0xCA, 0x8A, 0x04);
        Color endCol = (!hasLive && !editPreview) ? Color.FromRgb(0x64, 0x74, 0x8B) : pct <= lowWarn ? Color.FromRgb(0xFB, 0x71, 0x85) : Color.FromRgb(0xFA, 0xCC, 0x15);
        root.Children.Add(MakeProgressBar(pct / 100.0, Math.Clamp(state.H - 26, 7, 16), startCol, endCol));
        return root;
    }

    private UIElement BuildTargetHealthWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double font = ReadableFont(state, 11.0, 10.5, 16.5);
        var tgt = _latestTelemetry.TargetHealth;
        bool hasLiveTarget = (tgt is not null && tgt.EffectiveMax > 0) || _latestSnapshot.BossMaxHp > 0;

        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        if (!hasLiveTarget && !editPreview)
        {
            var idle = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) };
            var tgtIdle = OverlayVisuals.BuildVectorBadgeIcon("target", 14, Color.FromRgb(0x64, 0x74, 0x8B));
            tgtIdle.Margin = new Thickness(0, 0, 5, 0);
            idle.Children.Add(tgtIdle);
            idle.Children.Add(new TextBlock { Text = isEn ? "No Target" : "Kein Ziel", Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)), FontSize = font, FontWeight = FontWeights.SemiBold });
            root.Children.Add(idle);
            root.Children.Add(MakeProgressBar(0, Math.Clamp(state.H - 28, 7, 14), Color.FromRgb(0x47, 0x55, 0x69), Color.FromRgb(0x64, 0x74, 0x8B)));
            return root;
        }

        bool isNarrow = state.W < 250;
        string name = !string.IsNullOrWhiteSpace(tgt?.Name) ? tgt!.Name : (editPreview ? "Archon Centurion" : _latestSnapshot.EncounterName);
        long curHp = tgt is not null && tgt.EffectiveMax > 0 ? tgt.EffectiveCurrent : _latestSnapshot.BossCurrentHp;
        long maxHp = tgt is not null && tgt.EffectiveMax > 0 ? tgt.EffectiveMax : _latestSnapshot.BossMaxHp;
        double pct = tgt is not null && tgt.EffectiveMax > 0
            ? Math.Clamp(tgt.Percent > 0 ? tgt.Percent : (double)curHp / maxHp * 100.0, 0, 100)
            : _latestSnapshot.BossMaxHp > 0 ? Math.Clamp(_latestSnapshot.BossHpPercent, 0, 100) : 74.5;

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
        string hpRightText = (!isNarrow && maxHp > 0 && state.GetOptionBool("showExactHp", true))
            ? $"{FormatNumber(curHp)} / {FormatNumber(maxHp)} ({pct:0.0}%)"
            : $"{pct:0.0}%";
        var pctTb = new TextBlock { Text = hpRightText, Foreground = GetFrozenBrush(Color.FromRgb(0xFB, 0x92, 0x3C)), FontFamily = MonoFont, FontSize = font, FontWeight = FontWeights.Bold, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(pctTb, Dock.Right);
        top.Children.Add(pctTb);

        var leftLbl = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var targetIcon = OverlayVisuals.BuildVectorBadgeIcon("target", 14, Color.FromRgb(0xFB, 0x92, 0x3C));
        targetIcon.Margin = new Thickness(0, 0, 5, 0);
        DockPanel.SetDock(targetIcon, Dock.Left);
        leftLbl.Children.Add(targetIcon);
        leftLbl.Children.Add(new TextBlock { Text = name, Foreground = GetFrozenBrush(Color.FromRgb(0xFE, 0xD7, 0xAA)), FontSize = font, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        top.Children.Add(leftLbl);
        root.Children.Add(top);
        root.Children.Add(MakeProgressBar(pct / 100.0, Math.Clamp(state.H - 28, 8, 18), Color.FromRgb(0xEA, 0x58, 0x0C), Color.FromRgb(0xFB, 0x92, 0x3C)));
        return root;
    }

    private UIElement BuildTargetPlayerWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 245;
        double nameFont = ReadableFont(state, 12.0, 10.5, 17.5);
        double subFont = ReadableFont(state, 10.5, 10.5, 15.0);

        var tp = _latestTelemetry.TargetPlayer;
        if (tp is null || string.IsNullOrWhiteSpace(tp.Name))
        {
            if (!editPreview)
            {
                return MakeEmptyNote(isEn ? "Target a player to inspect..." : "Spieler anvisieren...", subFont);
            }

            tp = new TelemetryTargetPlayerDto
            {
                Name = "Valkyrie",
                ClassName = "Templar",
                CombatPower = 3_420_000,
                GearScore = 1605,
                ServerName = "Ariel",
                IsHostile = true
            };
        }

        bool showCp = state.GetOptionBool("showCp", true);
        bool showGs = state.GetOptionBool("showGs", true);
        bool showClassIcon = state.GetOptionBool("showClassIcon", true);

        var clsColor = ResolveClassColor(tp.ClassName);
        var root = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        if (showClassIcon)
        {
            var icon = MakeClassIconElement(tp.ClassName, tp.ClassIconUrl, isNarrow ? 28 : 34, clsColor);
            icon.Margin = new Thickness(0, 0, 7, 0);
            DockPanel.SetDock(icon, Dock.Left);
            root.Children.Add(icon);
        }

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var row1 = new DockPanel();
        var stanceTb = new TextBlock
        {
            Text = tp.IsHostile ? "HOSTILE" : "ALLY",
            Foreground = GetFrozenBrush(tp.IsHostile ? Color.FromRgb(0xF8, 0x71, 0x71) : Color.FromRgb(0x4A, 0xDE, 0x80)),
            FontFamily = MonoFont,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(5, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(stanceTb, Dock.Right);
        row1.Children.Add(stanceTb);
        row1.Children.Add(new TextBlock { Text = tp.Name, Foreground = Brushes.White, FontSize = nameFont, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
        info.Children.Add(row1);

        if (state.H >= 74)
        {
            info.Children.Add(new TextBlock
            {
                Text = $"{tp.ClassName} · {(string.IsNullOrWhiteSpace(tp.ServerName) ? $"S{tp.ServerId}" : tp.ServerName)}",
                Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = subFont,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 2)
            });
        }

        if (showCp || (showGs && !isNarrow && tp.GearScore > 0))
        {
            var badges = new StackPanel { Orientation = Orientation.Horizontal };
            if (showCp)
            {
                badges.Children.Add(MakeMiniBadge($"CP {FormatNumber(tp.CombatPower)}", Color.FromRgb(0xA7, 0x8B, 0xFA), Math.Min(12.5, subFont)));
            }
            if (showGs && !isNarrow && tp.GearScore > 0)
            {
                badges.Children.Add(MakeMiniBadge($"GS {tp.GearScore:N0}", Color.FromRgb(0x38, 0xBD, 0xF8), Math.Min(12.5, subFont)));
            }
            info.Children.Add(badges);
        }
        root.Children.Add(info);
        return root;
    }

    // ==================== WORLD & TRAVEL WIDGETS (8) ====================

    private UIElement BuildEventAlertsWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double nameFont = ReadableFont(state, 11.5, 10.5, 17.0);
        double cdFont = ReadableFont(state, 13.0, 11.0, 18.0);
        double subFont = ReadableFont(state, 10.5, 10.5, 14.0);

        var nowUtc = DateTime.UtcNow;
        bool favOnly = state.GetOptionBool("favoritesOnly", false);
        int leadMin = Math.Max(2, state.GetOptionInt("leadMinutes", _settings.AlertLeadMinutes));
        var upcoming = TimerScheduleCalculator.GetUpcoming(GetFactionFilteredTimers(), nowUtc, take: 2, favoritesOnly: favOnly);
        var urgent = upcoming.FirstOrDefault();

        if (urgent is null)
        {
            return MakeEmptyNote(isEn ? "No upcoming Shugo / World Boss events" : "Keine anstehenden Events", subFont);
        }

        bool isLive = urgent.IsActive;
        bool isSoon = !isLive && urgent.Remaining.TotalMinutes <= leadMin;
        Color accent = isLive ? Color.FromRgb(0x4A, 0xDE, 0x80) : isSoon ? Color.FromRgb(0xF5, 0x9E, 0x0B) : _accentColor;

        var box = new Border
        {
            Background = GetFrozenBrush(Color.FromArgb(0x28, accent.R, accent.G, accent.B)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0x99, accent.R, accent.G, accent.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(state.W < 250 ? 6 : 9, 5, state.W < 250 ? 6 : 9, 5),
            VerticalAlignment = VerticalAlignment.Center
        };

        var dp = new DockPanel();
        var iconEl = OverlayVisuals.BuildVectorBadgeIcon(isLive ? "bolt" : "clock", 18, LightenColor(accent, 0.25));
        iconEl.Margin = new Thickness(0, 0, 7, 0);
        DockPanel.SetDock(iconEl, Dock.Left);
        dp.Children.Add(iconEl);

        var cd = new TextBlock
        {
            Text = TimerScheduleCalculator.FormatCountdown(urgent.Remaining),
            Foreground = GetFrozenBrush(isLive ? Color.FromRgb(0x86, 0xEF, 0xAC) : Color.FromRgb(0xFD, 0xE0, 0x47)),
            FontFamily = MonoFont,
            FontSize = cdFont,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(cd, Dock.Right);
        dp.Children.Add(cd);

        bool isLiveServer = string.Equals(urgent.Timer.SpawnSource, "live-server", StringComparison.OrdinalIgnoreCase);
        var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var nameRow = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        if (isLiveServer)
        {
            var liveDot = new Ellipse
            {
                Width = 6.5,
                Height = 6.5,
                Fill = GetFrozenBrush(Color.FromRgb(0x4A, 0xDE, 0x80)),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(liveDot, Dock.Left);
            nameRow.Children.Add(liveDot);
        }
        if (isLiveServer && !string.IsNullOrWhiteSpace(urgent.Timer.ServerName) && state.W >= 260)
        {
            var srvBadge = MakeMiniBadge(urgent.Timer.ServerName, Color.FromRgb(0x22, 0xC5, 0x5E), 9.0);
            srvBadge.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(srvBadge, Dock.Right);
            nameRow.Children.Add(srvBadge);
        }
        nameRow.Children.Add(new TextBlock
        {
            Text = urgent.Timer.Name,
            Foreground = Brushes.White,
            FontSize = nameFont,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        mid.Children.Add(nameRow);
        if (state.H >= 60 && state.W >= 230)
        {
            string subLine = !string.IsNullOrWhiteSpace(urgent.Timer.ServerName) && isLiveServer
                ? $"{urgent.Timer.Category} · {urgent.Timer.Zone} · {urgent.Timer.ServerName}"
                : $"{urgent.Timer.Category} · {urgent.Timer.Zone}";
            mid.Children.Add(new TextBlock { Text = subLine, Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)), FontSize = subFont, TextTrimming = TextTrimming.CharacterEllipsis });
        }
        dp.Children.Add(mid);
        box.Child = dp;
        return box;
    }

    private UIElement BuildTimersWidget(OverlayWidgetStateDto state, bool isEn)
    {
        bool isNarrow = state.W < 250;
        double bodyFont = ReadableFont(state, 11.0, 10.5, 16.5);
        double hdrFont = ReadableFont(state, 10.5, 10.5, 15.0);

        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        var root = new StackPanel();
        var nowUtc = DateTime.UtcNow;

        var filteredTimers = GetFactionFilteredTimers();
        bool favOnly = state.GetOptionBool("favoritesOnly", ov.ShowFavoriteTimersOnly);
        bool showFieldBosses = state.GetOptionBool("showFieldBosses", true);
        bool showZone = state.GetOptionBool("showZone", true);
        if (!showFieldBosses)
        {
            filteredTimers = filteredTimers
                .Where(t => TimerScheduleCalculator.ClassifyPopupKind(t.Category) != TimerPopupKind.FieldBoss)
                .ToList();
        }
        bool hasFav = filteredTimers.Any(t => t.Favorite);
        string title = (favOnly && hasFav)
            ? (isEn ? "FAV TIMERS ★" : "FAV-TIMER ★")
            : (isEn ? "SHUGO & BOSS TIMERS" : "SHUGO & BOSS-TIMER");

        string? liveServerHeader = filteredTimers
            .FirstOrDefault(t => string.Equals(t.SpawnSource, "live-server", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(t.ServerName))
            ?.ServerName;
        string rightHdr = isNarrow
            ? ""
            : (!string.IsNullOrWhiteSpace(liveServerHeader) ? $"● {liveServerHeader} · {nowUtc:HH:mm} UTC" : $"{nowUtc:HH:mm:ss} UTC");

        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(title, rightHdr, !string.IsNullOrWhiteSpace(liveServerHeader) ? Color.FromRgb(0x4A, 0xDE, 0x80) : Color.FromRgb(0xF5, 0x9E, 0x0B), hdrFont, iconKind: "clock"));
        }

        double rowH = Math.Max(25, bodyFont + 15);
        int configuredMax = Math.Clamp(state.MaxItems > 0 ? state.MaxItems : 6, 1, 10);
        int take = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: rowH, maxConfigured: configuredMax);

        var upcoming = TimerScheduleCalculator.GetUpcoming(filteredTimers, nowUtc, take: take, favoritesOnly: favOnly);
        if (upcoming.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "Loading timers..." : "Lade Timer...", bodyFont));
            return root;
        }

        foreach (var occ in upcoming)
        {
            var timerColor = ParseHexColor(occ.Timer.Color, _accentColor);
            bool isSoon = !occ.IsActive && occ.Remaining.TotalMinutes <= Math.Max(1, _settings.AlertLeadMinutes);
            bool isLiveServer = string.Equals(occ.Timer.SpawnSource, "live-server", StringComparison.OrdinalIgnoreCase);

            var strip = new Border
            {
                Background = GetFrozenBrush(occ.IsActive ? Color.FromArgb(0x28, 0x4A, 0xDE, 0x80) : Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
                BorderBrush = GetFrozenBrush(occ.IsActive ? Color.FromArgb(0x77, 0x4A, 0xDE, 0x80) : isSoon ? Color.FromArgb(0x66, 0xFA, 0xCC, 0x15) : isLiveServer ? Color.FromArgb(0x45, 0x22, 0xC5, 0x5E) : Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(isNarrow ? 5 : 6, 3, isNarrow ? 5 : 6, 3),
                Margin = new Thickness(0, 1.5, 0, 1.5)
            };

            var dp = new DockPanel();
            var dot = new Ellipse
            {
                Width = 6.5,
                Height = 6.5,
                Fill = GetFrozenBrush(occ.IsActive || isLiveServer ? Color.FromRgb(0x4A, 0xDE, 0x80) : timerColor),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(dot, Dock.Left);
            dp.Children.Add(dot);

            var rightCluster = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            if (isLiveServer && !string.IsNullOrWhiteSpace(occ.Timer.ServerName) && !isNarrow)
            {
                rightCluster.Children.Add(MakeMiniBadge(occ.Timer.ServerName, Color.FromRgb(0x22, 0xC5, 0x5E), 9.0));
            }
            rightCluster.Children.Add(new TextBlock
            {
                Text = occ.IsActive ? $"LIVE {TimerScheduleCalculator.FormatCountdown(occ.Remaining)}" : TimerScheduleCalculator.FormatCountdown(occ.Remaining),
                Foreground = GetFrozenBrush(occ.IsActive ? Color.FromRgb(0x4A, 0xDE, 0x80) : isSoon ? Color.FromRgb(0xFA, 0xCC, 0x15) : LightenColor(_accentColor, 0.3)),
                FontFamily = MonoFont,
                FontSize = bodyFont,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(rightCluster, Dock.Right);
            dp.Children.Add(rightCluster);

            string timerDisplayName = (occ.Timer.Favorite ? "★ " : "") + occ.Timer.Name;
            if (showZone && !isNarrow && state.W >= 320 && !string.IsNullOrWhiteSpace(occ.Timer.Zone))
            {
                timerDisplayName += $" · {occ.Timer.Zone}";
            }

            dp.Children.Add(new TextBlock
            {
                Text = timerDisplayName,
                Foreground = GetFrozenBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = bodyFont,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            strip.Child = dp;
            root.Children.Add(strip);
        }

        return root;
    }

    private UIElement BuildFlightTimeWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double font = ReadableFont(state, 10.5, 10.5, 16.0);
        double maxSec = _latestTelemetry.FlightTimeMaxSeconds > 0
            ? _latestTelemetry.FlightTimeMaxSeconds
            : (_latestTelemetry.FlightPowerMax > 0 ? _latestTelemetry.FlightPowerMax : 120.0);
        double liveSec = _latestTelemetry.FlightTimeSeconds > 0
            ? _latestTelemetry.FlightTimeSeconds
            : _latestTelemetry.FlightPowerCurrent;
        bool hasLiveFlight = liveSec > 0;
        double sec = hasLiveFlight ? liveSec : (editPreview ? 94 : 0);
        double pct = (hasLiveFlight || editPreview) ? Math.Clamp(sec / Math.Max(1.0, maxSec), 0, 1) : 0.0;
        int warnSec = Math.Max(5, state.GetOptionInt("warnSeconds", 20));
        Color barCol = (!hasLiveFlight && !editPreview)
            ? Color.FromRgb(0x64, 0x74, 0x8B)
            : sec <= warnSec
                ? Color.FromRgb(0xEF, 0x44, 0x44)
                : pct < 0.45 ? Color.FromRgb(0xF5, 0x9E, 0x0B) : Color.FromRgb(0x38, 0xBD, 0xF8);

        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
        var timeTb = new TextBlock
        {
            Text = (hasLiveFlight || editPreview) ? FormatDuration(sec) : (isEn ? "Ready" : "Bereit"),
            Foreground = GetFrozenBrush(barCol),
            FontFamily = MonoFont,
            FontSize = font,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(timeTb, Dock.Right);
        top.Children.Add(timeTb);

        var leftLbl = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var wingIcon = OverlayVisuals.BuildVectorBadgeIcon("wing", 15, (hasLiveFlight || editPreview) ? barCol : Color.FromRgb(0x38, 0xBD, 0xF8));
        wingIcon.Margin = new Thickness(0, 0, 5, 0);
        DockPanel.SetDock(wingIcon, Dock.Left);
        leftLbl.Children.Add(wingIcon);
        leftLbl.Children.Add(new TextBlock { Text = isEn ? "FLIGHT TIME" : "FLUGZEIT", Foreground = GetFrozenBrush(Color.FromRgb(0x7D, 0xD3, 0xFC)), FontSize = font, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        top.Children.Add(leftLbl);

        root.Children.Add(top);
        root.Children.Add(MakeProgressBar(pct, Math.Clamp(state.H - 26, 7, 16), barCol, LightenColor(barCol, 0.25)));
        return root;
    }

    private UIElement BuildHiddenCubesWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 235;
        double titleFont = ReadableFont(state, 10.5, 10.5, 14.5);
        double bodyFont = ReadableFont(state, 11.0, 10.5, 15.0);

        var cube = _latestTelemetry.HiddenCubeAlert;
        bool active = cube?.Active == true;
        bool showNearbyVisual = active || editPreview;
        int keys = cube?.KeysRemaining > 0 ? cube.KeysRemaining : (editPreview ? 25 : 0);
        int distMeters = active && cube!.DistanceMeters > 0
            ? cube.DistanceMeters
            : (editPreview ? 32 : 0);

        Color primaryCyan = Color.FromRgb(0x22, 0xD3, 0xEE);
        Color accentViolet = Color.FromRgb(0xA8, 0x55, 0xF7);
        Color goldKey = Color.FromRgb(0xFB, 0xBF, 0x24);

        var card = new Border
        {
            Background = OverlayVisuals.CreateFrozenLinearGradient(
                showNearbyVisual ? Color.FromArgb(0x32, 0x22, 0xD3, 0xEE) : Color.FromArgb(0x18, 0x1E, 0x29, 0x3B),
                showNearbyVisual ? Color.FromArgb(0x24, 0x7C, 0x3A, 0xED) : Color.FromArgb(0x10, 0x0B, 0x0F, 0x1A),
                0),
            BorderBrush = GetFrozenBrush(showNearbyVisual ? Color.FromArgb(0xAA, 0x22, 0xD3, 0xEE) : Color.FromArgb(0x45, 0x64, 0x74, 0x8B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(isNarrow ? 6 : 8, 5, isNarrow ? 6 : 8, 5),
            VerticalAlignment = VerticalAlignment.Center
        };

        var dp = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

        // Left: 3D Isometric Glowing Vector Cube Emblem (with radar rings when nearby!)
        double emblemSize = Math.Clamp(state.H - 22, 34, 54);
        var cubeArt = OverlayVisuals.BuildHiddenCubeEmblem(showNearbyVisual, emblemSize, primaryCyan, accentViolet);
        var cubeWrap = new Border
        {
            Margin = new Thickness(0, 0, isNarrow ? 6 : 9, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = cubeArt
        };
        DockPanel.SetDock(cubeWrap, Dock.Left);
        dp.Children.Add(cubeWrap);

        // Right: Golden Key Vector Badge (Keys Remaining)
        if (state.GetOptionBool("showKeyCount", true))
        {
            var keyBadge = new Border
            {
                Background = OverlayVisuals.CreateFrozenLinearGradient(
                    Color.FromArgb(0x36, 0xF5, 0x9E, 0x0B),
                    Color.FromArgb(0x18, 0x78, 0x35, 0x0F),
                    90),
                BorderBrush = GetFrozenBrush(Color.FromArgb(0xBB, 0xFB, 0xBF, 0x24)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var keyStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var keyRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var keyIcon = OverlayVisuals.BuildKeyEmblem(15);
            keyIcon.Margin = new Thickness(0, 0, 3, 0);
            keyRow.Children.Add(keyIcon);
            keyRow.Children.Add(new TextBlock
            {
                Text = keys > 0 ? keys.ToString(CultureInfo.InvariantCulture) : "--",
                Foreground = GetFrozenBrush(keys > 0 ? Color.FromRgb(0xFE, 0xF0, 0x8A) : Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontFamily = MonoFont,
                FontSize = Math.Clamp(bodyFont + 1, 11.5, 16.0),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            keyStack.Children.Add(keyRow);
            if (!isNarrow && state.H >= 74)
            {
                keyStack.Children.Add(new TextBlock
                {
                    Text = isEn ? "KEYS" : "KEYS",
                    Foreground = GetFrozenBrush(goldKey),
                    FontFamily = MonoFont,
                    FontSize = 7.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            keyBadge.Child = keyStack;
            DockPanel.SetDock(keyBadge, Dock.Right);
            dp.Children.Add(keyBadge);
        }

        // Center: Header + Signal Strength Bars + Zone/Status + Proximity Distance Gauge
        var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

        var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
        int signalBars = !showNearbyVisual ? 1
            : distMeters is > 0 and <= 25 ? 4
            : distMeters is > 0 and <= 60 ? 3
            : distMeters is > 0 and <= 110 ? 2
            : 3;

        var sigPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 0, 1) };
        double[] barHeights = [4, 7, 10, 13];
        for (int i = 0; i < 4; i++)
        {
            sigPanel.Children.Add(new Border
            {
                Width = 3,
                Height = barHeights[i],
                CornerRadius = new CornerRadius(1),
                Margin = new Thickness(0, 0, 1.5, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = GetFrozenBrush(i < signalBars
                    ? (showNearbyVisual ? primaryCyan : Color.FromRgb(0x64, 0x74, 0x8B))
                    : Color.FromArgb(0x32, 0x94, 0xA3, 0xB8))
            });
        }
        DockPanel.SetDock(sigPanel, Dock.Right);
        titleRow.Children.Add(sigPanel);

        titleRow.Children.Add(new TextBlock
        {
            Text = showNearbyVisual
                ? (isEn ? "HIDDEN CUBE NEARBY" : "WÜRFEL IN DER NÄHE")
                : (isEn ? "HIDDEN CUBES" : "VERSTECKTE WÜRFEL"),
            Foreground = GetFrozenBrush(showNearbyVisual ? Color.FromRgb(0x67, 0xE8, 0xF9) : Color.FromRgb(0xCB, 0xD5, 0xE1)),
            FontSize = titleFont,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        center.Children.Add(titleRow);

        string statusLine = active
            ? (!string.IsNullOrWhiteSpace(cube!.DisplayMessage) ? cube.DisplayMessage : $"{(string.IsNullOrWhiteSpace(cube.Zone) ? "Reshanta" : cube.Zone)} · {distMeters}m")
            : (editPreview ? $"Reshanta Upper · {distMeters}m" : (isEn ? "Scanning zone..." : "Scanne Zone..."));

        center.Children.Add(new TextBlock
        {
            Text = statusLine,
            Foreground = GetFrozenBrush(showNearbyVisual ? Color.FromRgb(0xF8, 0xFA, 0xFC) : Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = Math.Max(10.0, bodyFont - 0.5),
            FontWeight = showNearbyVisual ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 0, 4)
        });

        // Proximity distance gauge bar (closer = fuller cyan-to-violet bar)
        double proxRatio = showNearbyVisual
            ? (distMeters > 0 ? Math.Clamp(1.0 - (distMeters / 160.0), 0.18, 1.0) : 0.72)
            : 0.12;
        center.Children.Add(MakeProgressBar(
            proxRatio,
            5,
            showNearbyVisual ? primaryCyan : Color.FromRgb(0x47, 0x55, 0x69),
            showNearbyVisual ? accentViolet : Color.FromRgb(0x64, 0x74, 0x8B)));

        dp.Children.Add(center);
        card.Child = dp;
        return card;
    }

    private UIElement? BuildLootPopupWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview, out bool standbyTransparent)
    {
        double mainFont = ReadableFont(state, 11.5, 10.5, 16.5);
        double subFont = ReadableFont(state, 10.5, 10.5, 14.5);

        // STRICT 10-SECOND FRESHNESS + MIN-RARITY FILTER: yesterday's Abyss loot NEVER stays permanently stuck on screen!
        string minRarity = state.GetOptionString("minRarity", "Rare");
        bool showKinah = state.GetOptionBool("showKinah", true);
        var loot = GetFreshLiveLootPopup(minRarity);

        if (loot is null && editPreview)
        {
            loot = new AbyssLootOverlayDto { ItemName = "Heroic Amplify Stone", Rarity = "Heroic", Quantity = 3, EstimatedKinah = 75000, Source = "Reshanta Boss" };
        }

        if (loot is null)
        {
            standbyTransparent = true;
            return null;
        }

        standbyTransparent = false;

        var rCol = ResolveRarityColor(loot.Rarity);
        var box = new Border
        {
            Background = OverlayVisuals.CreateFrozenLinearGradient(
                Color.FromArgb(0x2E, rCol.R, rCol.G, rCol.B),
                Color.FromArgb(0x18, 0x0B, 0x0F, 0x1A),
                0),
            BorderBrush = GetFrozenBrush(rCol),
            BorderThickness = new Thickness(1.3),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 5, 8, 5),
            VerticalAlignment = VerticalAlignment.Center
        };

        var outer = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

        // Left: Framed Rarity Item Slot (PlayNC icon or faceted rarity crystal/chest vector art)
        double slotSize = Math.Clamp(state.H - 28, 30, 44);
        var itemSlot = OverlayVisuals.BuildRarityItemSlot(TryGetCachedIcon(loot.IconUrl), loot.Rarity, slotSize);
        var slotWrap = new Border { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Child = itemSlot };
        DockPanel.SetDock(slotWrap, Dock.Left);
        outer.Children.Add(slotWrap);

        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var top = new DockPanel();

        if (showKinah)
        {
            var priceWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            var coinIcon = OverlayVisuals.BuildVectorBadgeIcon("coin", 12, Color.FromRgb(0xFB, 0xBF, 0x24));
            coinIcon.Margin = new Thickness(0, 0, 3, 0);
            priceWrap.Children.Add(coinIcon);
            priceWrap.Children.Add(new TextBlock
            {
                Text = $"~{FormatNumber(loot.EstimatedKinah * Math.Max(1, loot.Quantity))}",
                Foreground = GetFrozenBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                FontFamily = MonoFont,
                FontSize = subFont,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(priceWrap, Dock.Right);
            top.Children.Add(priceWrap);
        }

        top.Children.Add(new TextBlock
        {
            Text = $"{loot.ItemName} ×{Math.Max(1, loot.Quantity)}",
            Foreground = GetFrozenBrush(LightenColor(rCol, 0.18)),
            FontSize = mainFont,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        sp.Children.Add(top);

        if (state.H >= 70)
        {
            var subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            subRow.Children.Add(MakeMiniBadge((loot.Rarity ?? "Unique").ToUpperInvariant(), rCol, 9.0));
            subRow.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(loot.Source) ? "Loot Drop" : loot.Source,
                Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontSize = subFont,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            sp.Children.Add(subRow);
        }

        outer.Children.Add(sp);
        box.Child = outer;
        return box;
    }

    private UIElement BuildLootTrackerWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double bodyFont = ReadableFont(state, 10.5, 10.5, 16.0);
        var root = new StackPanel();

        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: Math.Max(24, bodyFont + 13), maxConfigured: 8);
        var allLoot = GetMergedSessionLoot();
        var items = allLoot.Take(visibleRows).ToList();
        bool usingPreview = false;
        if (items.Count == 0 && editPreview)
        {
            usingPreview = true;
            items =
            [
                new AbyssLootOverlayDto { ItemName = "Abyssal Relic Chest", Rarity = "Heroic", Quantity = 2, EstimatedKinah = 120000 },
                new AbyssLootOverlayDto { ItemName = "Manastone: Crit +18", Rarity = "Unique", Quantity = 4, EstimatedKinah = 48000 },
                new AbyssLootOverlayDto { ItemName = "Empyrean Trace", Rarity = "Special", Quantity = 12, EstimatedKinah = 24000 }
            ];
        }

        long totalKinah = usingPreview
            ? items.Sum(x => x.EstimatedKinah * Math.Max(1, x.Quantity))
            : allLoot.Sum(x => x.EstimatedKinah * Math.Max(1, x.Quantity));
        long sessionAp = _latestPvp.ActiveAbyssSession?.EffectiveApGained ?? 0;
        if (sessionAp <= 0 && (_latestTelemetry.PvpSummary?.ApGained ?? 0) > 0)
        {
            sessionAp = _latestTelemetry.PvpSummary!.ApGained;
        }

        bool showKinah = state.GetOptionBool("showKinah", true);
        bool showRarityBadge = state.GetOptionBool("showRarityBadge", true);

        string rightTotal = !showKinah
            ? (sessionAp > 0 ? $"+{FormatNumber(sessionAp)} AP" : $"{allLoot.Count}")
            : (sessionAp > 0 && state.W >= 250
                ? $"{FormatNumber(totalKinah)} K · +{FormatNumber(sessionAp)} AP"
                : $"{FormatNumber(totalKinah)} K");

        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(isEn ? "LOOT TRACKER" : "BEUTE-TRACKER", rightTotal, Color.FromRgb(0xFB, 0xBF, 0x24), bodyFont, iconKind: "coin"));
        }

        if (items.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "No session loot logged yet." : "Noch keine Session-Beute.", bodyFont));
            return root;
        }

        foreach (var it in items.Take(visibleRows))
        {
            var dp = new DockPanel { Margin = new Thickness(0, 1.5, 0, 1.5) };
            if (showRarityBadge)
            {
                var slot = OverlayVisuals.BuildRarityItemSlot(TryGetCachedIcon(it.IconUrl), it.Rarity, 20);
                var slotWrap = new Border { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Child = slot };
                DockPanel.SetDock(slotWrap, Dock.Left);
                dp.Children.Add(slotWrap);
            }

            if (showKinah)
            {
                var valTb = new TextBlock
                {
                    Text = $"{FormatNumber(it.EstimatedKinah * Math.Max(1, it.Quantity))} K",
                    Foreground = GetFrozenBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                    FontFamily = MonoFont,
                    FontSize = bodyFont,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(valTb, Dock.Right);
                dp.Children.Add(valTb);
            }

            dp.Children.Add(new TextBlock
            {
                Text = $"{it.ItemName} ×{Math.Max(1, it.Quantity)}",
                Foreground = GetFrozenBrush(ResolveRarityColor(it.Rarity)),
                FontSize = bodyFont,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(dp);
        }

        return root;
    }

    private UIElement BuildTrackerWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 230;
        bool hideCompleted = state.GetOptionBool("hideCompleted", false);
        double bodyFont = ReadableFont(state, 10.5, 10.5, 16.0);
        var root = new StackPanel();
        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(isEn ? "OBJECTIVE TRACKER" : "ZIEL-TRACKER", isNarrow ? "" : "PINNED", Color.FromRgb(0x38, 0xBD, 0xF8), bodyFont));
        }

        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: Math.Max(20, bodyFont + 9), maxConfigured: 8);
        var taskQuery = (_latestChecklists.Tasks ?? []).AsEnumerable();
        if (hideCompleted)
        {
            taskQuery = taskQuery.Where(t => _latestChecklists.GetTaskProgress(t.Id) < Math.Max(1, t.MaxCount));
        }

        var tasks = taskQuery.Take(visibleRows).ToList();
        if (tasks.Count == 0 && editPreview)
        {
            tasks =
            [
                new ChecklistTaskOverlayDto { Title = isEn ? "Shugo Festival Coins" : "Shugo-Festival-Münzen", Cadence = "daily" },
                new ChecklistTaskOverlayDto { Title = isEn ? "Abyss Supply Requests" : "Abyss Supply-Aufträge", Cadence = "daily" },
                new ChecklistTaskOverlayDto { Title = "Abyssal Forge: Ludra", Cadence = "weekly" }
            ];
        }

        if (tasks.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "No active objectives." : "Keine aktiven Ziele.", bodyFont));
            return root;
        }

        foreach (var t in tasks.Take(visibleRows))
        {
            int doneCount = _latestChecklists.GetTaskProgress(t.Id);
            int maxCount = Math.Max(1, t.MaxCount);
            bool completed = doneCount >= maxCount;
            var dp = new DockPanel { Margin = new Thickness(0, 1.5, 0, 1.5) };
            if (!isNarrow)
            {
                var cadTb = new TextBlock { Text = t.Cadence.ToUpperInvariant(), Foreground = GetFrozenBrush(t.Cadence == "weekly" ? Color.FromRgb(0xC0, 0x84, 0xFC) : Color.FromRgb(0x38, 0xBD, 0xF8)), FontFamily = MonoFont, FontSize = 9.5, FontWeight = FontWeights.Bold, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(cadTb, Dock.Right);
                dp.Children.Add(cadTb);
            }
            string suffix = maxCount > 1 ? $" ({Math.Min(doneCount, maxCount)}/{maxCount})" : "";
            dp.Children.Add(new TextBlock
            {
                Text = (completed ? "☑ " : "▸ ") + t.Title + suffix,
                Foreground = GetFrozenBrush(completed ? Color.FromRgb(0x4A, 0xDE, 0x80) : Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = bodyFont,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            root.Children.Add(dp);
        }

        return root;
    }

    private UIElement BuildTrackerMapWidget(OverlayWidgetStateDto state, bool isEn)
    {
        double hdrFont = ReadableFont(state, 10.5, 10.5, 15.0);
        var artifacts = _latestPvp.EffectiveArtifacts;
        var root = new StackPanel();
        if (state.ShowHeader)
        {
            string rightTag = state.W < 210
                ? ""
                : artifacts.Count > 0 ? $"{artifacts.Count} ART" : "LIVE";
            root.Children.Add(MakeWidgetHeader(isEn ? "RESHANTA RADAR" : "RESHANTA-RADAR", rightTag, Color.FromRgb(0x2D, 0xD4, 0xBF), hdrFont, iconKind: "target"));
        }

        double radarW = Math.Max(110, state.W - (state.W < 260 ? 16 : 22));
        double radarH = Math.Max(80, state.H - (state.ShowHeader ? 42 : 18));
        double cx = radarW / 2.0;
        double cy = radarH / 2.0;
        double minDim = Math.Min(radarW, radarH);

        // Cached frozen radial dark-abyss gradient background (zero per-frame brush allocation!)
        var radarCanvas = new Canvas
        {
            Width = radarW,
            Height = radarH,
            Background = FrozenRadarBgBrush,
            ClipToBounds = true
        };

        // Concentric Abyss radar rings
        foreach (double frac in new[] { 0.16, 0.30, 0.44 })
        {
            double r = minDim * frac;
            var ring = new Ellipse
            {
                Width = r * 2,
                Height = r * 2,
                Stroke = GetFrozenBrush(Color.FromArgb(frac > 0.4 ? (byte)0x52 : (byte)0x30, 0x38, 0xBD, 0xF8)),
                StrokeThickness = frac > 0.4 ? 1.1 : 0.9
            };
            Canvas.SetLeft(ring, cx - r);
            Canvas.SetTop(ring, cy - r);
            radarCanvas.Children.Add(ring);
        }

        // Crosshairs
        radarCanvas.Children.Add(new Line { X1 = cx, Y1 = 12, X2 = cx, Y2 = radarH - 12, Stroke = GetFrozenBrush(Color.FromArgb(0x28, 0x94, 0xA3, 0xB8)), StrokeThickness = 1 });
        radarCanvas.Children.Add(new Line { X1 = 12, Y1 = cy, X2 = radarW - 12, Y2 = cy, Stroke = GetFrozenBrush(Color.FromArgb(0x28, 0x94, 0xA3, 0xB8)), StrokeThickness = 1 });

        // N / E / S / W compass ticks
        double compassFont = ReadableFont(state, 9.0, 8.5, 12.5);
        void AddCompassLabel(string txt, double lx, double ly, Color col)
        {
            var tb = new TextBlock
            {
                Text = txt,
                Foreground = GetFrozenBrush(col),
                FontFamily = MonoFont,
                FontSize = compassFont,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(tb, lx);
            Canvas.SetTop(tb, ly);
            radarCanvas.Children.Add(tb);
        }
        AddCompassLabel("N", cx - 3.5, 1, Color.FromRgb(0x7D, 0xD3, 0xFC));
        AddCompassLabel("S", cx - 3.5, Math.Max(14, radarH - 13), Color.FromRgb(0x64, 0x74, 0x8B));
        AddCompassLabel("W", 3, cy - 6, Color.FromRgb(0x64, 0x74, 0x8B));
        AddCompassLabel("E", Math.Max(16, radarW - 11), cy - 6, Color.FromRgb(0x64, 0x74, 0x8B));

        // Center Self Player Marker (glowing emerald chevron/dot)
        var selfGlow = new Ellipse { Width = 14, Height = 14, Fill = GetFrozenBrush(Color.FromArgb(0x40, 0x4A, 0xDE, 0x80)) };
        Canvas.SetLeft(selfGlow, cx - 7);
        Canvas.SetTop(selfGlow, cy - 7);
        radarCanvas.Children.Add(selfGlow);
        var selfDot = new Ellipse { Width = 7, Height = 7, Fill = GetFrozenBrush(Color.FromRgb(0x4A, 0xDE, 0x80)), Stroke = Brushes.White, StrokeThickness = 1 };
        Canvas.SetLeft(selfDot, cx - 3.5);
        Canvas.SetTop(selfDot, cy - 3.5);
        radarCanvas.Children.Add(selfDot);

        double radarLblFont = ReadableFont(state, 9.0, 8.5, 12.5);

        // Live Abyss Artifact Nodes (Elyos = Cyan, Asmodian = Violet, Balaur = Crimson)
        if (artifacts.Count > 0)
        {
            int count = Math.Min(artifacts.Count, 8);
            for (int i = 0; i < count; i++)
            {
                var art = artifacts[i];
                double angle = ((2.0 * Math.PI * i) / count) - (Math.PI / 2.0) + 0.35;
                double radiusFrac = art.Layer switch { 1 => 0.24, 2 => 0.34, _ => 0.42 };
                double r = minDim * radiusFrac;
                double ax = Math.Clamp(cx + Math.Cos(angle) * r, 14, radarW - 18);
                double ay = Math.Clamp(cy + Math.Sin(angle) * r, 14, radarH - 18);

                string faction = (art.OwnerFaction ?? "").Trim().ToLowerInvariant();
                Color nodeCol = faction.Contains("ely") ? Color.FromRgb(0x38, 0xBD, 0xF8)
                    : faction.Contains("asmo") ? Color.FromRgb(0xC0, 0x84, 0xFC)
                    : faction.Contains("balaur") ? Color.FromRgb(0xF4, 0x3F, 0x5E)
                    : Color.FromRgb(0x94, 0xA3, 0xB8);

                // Glowing diamond artifact node
                var diamond = new Polygon
                {
                    Points = [new Point(5, 0), new Point(10, 5), new Point(5, 10), new Point(0, 5)],
                    Fill = GetFrozenBrush(nodeCol),
                    Stroke = GetFrozenBrush(Colors.White),
                    StrokeThickness = 0.9,
                    ToolTip = $"{art.Name} (L{art.Layer} · {art.OwnerFaction})"
                };
                Canvas.SetLeft(diamond, ax - 5);
                Canvas.SetTop(diamond, ay - 5);
                radarCanvas.Children.Add(diamond);

                if (radarW >= 180)
                {
                    string shortName = string.IsNullOrWhiteSpace(art.Name) ? $"A{art.Layer}" : art.Name.Split(' ')[0];
                    if (shortName.Length > 7) shortName = shortName[..7];
                    var artLbl = new TextBlock
                    {
                        Text = shortName,
                        Foreground = GetFrozenBrush(LightenColor(nodeCol, 0.2)),
                        FontSize = radarLblFont - 0.5,
                        FontWeight = FontWeights.Bold
                    };
                    Canvas.SetLeft(artLbl, Math.Clamp(ax + 7, 12, Math.Max(12, radarW - 44)));
                    Canvas.SetTop(artLbl, Math.Clamp(ay - 6, 10, Math.Max(10, radarH - 14)));
                    radarCanvas.Children.Add(artLbl);
                }
            }
        }

        // Live Server Boss Blips
        var upcoming = TimerScheduleCalculator.GetUpcoming(GetFactionFilteredTimers(), DateTime.UtcNow, take: 3);
        (double Fx, double Fy)[] relCoords = [(0.26, 0.26), (0.74, 0.34), (0.66, 0.74)];
        for (int i = 0; i < Math.Min(3, upcoming.Count); i++)
        {
            var occ = upcoming[i];
            bool isLiveSrv = string.Equals(occ.Timer.SpawnSource, "live-server", StringComparison.OrdinalIgnoreCase);
            var col = occ.IsActive ? Color.FromRgb(0x4A, 0xDE, 0x80) : isLiveSrv ? Color.FromRgb(0x38, 0xBD, 0xF8) : Color.FromRgb(0xF5, 0x9E, 0x0B);
            double bx = radarW * relCoords[i].Fx;
            double by = radarH * relCoords[i].Fy;

            var blipHalo = new Ellipse { Width = 13, Height = 13, Fill = GetFrozenBrush(Color.FromArgb(0x38, col.R, col.G, col.B)) };
            Canvas.SetLeft(blipHalo, bx - 3);
            Canvas.SetTop(blipHalo, by - 3);
            radarCanvas.Children.Add(blipHalo);

            var blip = new Ellipse { Width = 7, Height = 7, Fill = GetFrozenBrush(col), Stroke = Brushes.White, StrokeThickness = 0.8 };
            Canvas.SetLeft(blip, bx);
            Canvas.SetTop(blip, by);
            radarCanvas.Children.Add(blip);

            var lbl = new TextBlock { Text = occ.Timer.Name.Split(' ')[0], Foreground = GetFrozenBrush(col), FontSize = radarLblFont, FontWeight = FontWeights.Bold };
            Canvas.SetLeft(lbl, Math.Min(radarW - 44, bx + 9));
            Canvas.SetTop(lbl, Math.Max(10, by - 3));
            radarCanvas.Children.Add(lbl);
        }

        root.Children.Add(new Border { CornerRadius = new CornerRadius(7), ClipToBounds = true, BorderBrush = GetFrozenBrush(Color.FromArgb(0x55, 0x38, 0xBD, 0xF8)), BorderThickness = new Thickness(1), Child = radarCanvas });
        return root;
    }

    // ==================== STATUS WIDGETS (6 — Black Market Removed!) ====================

    private UIElement BuildChecklistWidget(OverlayWidgetStateDto state, bool isEn)
    {
        double bodyFont = ReadableFont(state, 10.5, 10.5, 15.5);
        var root = new StackPanel();
        int dDone = _latestChecklists.DailyCompleted;
        int dTot = _latestChecklists.DailyTotal;
        int wDone = _latestChecklists.WeeklyCompleted;
        int wTot = _latestChecklists.WeeklyTotal;

        if (dTot == 0 && wTot == 0 && _latestChecklists.Tasks.Count > 0)
        {
            var dailyTasks = _latestChecklists.Tasks.Where(t => string.Equals(t.Cadence, "daily", StringComparison.OrdinalIgnoreCase)).ToList();
            var weeklyTasks = _latestChecklists.Tasks.Where(t => string.Equals(t.Cadence, "weekly", StringComparison.OrdinalIgnoreCase)).ToList();
            dTot = dailyTasks.Count;
            wTot = weeklyTasks.Count;
            dDone = dailyTasks.Count(t => _latestChecklists.GetTaskProgress(t.Id) >= Math.Max(1, t.MaxCount));
            wDone = weeklyTasks.Count(t => _latestChecklists.GetTaskProgress(t.Id) >= Math.Max(1, t.MaxCount));
        }

        if (state.ShowHeader)
        {
            root.Children.Add(MakeWidgetHeader(isEn ? "CHECKLIST" : "CHECKLISTE", state.W < 230 ? "" : GetActiveCharacterName(), Color.FromRgb(0x4A, 0xDE, 0x80), bodyFont));
        }

        var dTop = new DockPanel { Margin = new Thickness(0, 1, 0, 2) };
        var dVal = new TextBlock { Text = $"{dDone}/{dTot}", Foreground = Brushes.White, FontFamily = MonoFont, FontSize = bodyFont, FontWeight = FontWeights.Bold };
        DockPanel.SetDock(dVal, Dock.Right);
        dTop.Children.Add(dVal);
        dTop.Children.Add(new TextBlock { Text = isEn ? "Daily" : "Täglich", Foreground = GetFrozenBrush(Color.FromRgb(0x7D, 0xD3, 0xFC)), FontSize = bodyFont, FontWeight = FontWeights.Bold });
        root.Children.Add(dTop);
        root.Children.Add(MakeProgressBar(dTot > 0 ? (double)dDone / dTot : 0.0, 5, Color.FromRgb(0x02, 0x84, 0xC7), Color.FromRgb(0x38, 0xBD, 0xF8)));

        var wTop = new DockPanel { Margin = new Thickness(0, 4, 0, 2) };
        var wVal = new TextBlock { Text = $"{wDone}/{wTot}", Foreground = Brushes.White, FontFamily = MonoFont, FontSize = bodyFont, FontWeight = FontWeights.Bold };
        DockPanel.SetDock(wVal, Dock.Right);
        wTop.Children.Add(wVal);
        wTop.Children.Add(new TextBlock { Text = isEn ? "Weekly" : "Wöchentlich", Foreground = GetFrozenBrush(Color.FromRgb(0xD8, 0xB4, 0xFE)), FontSize = bodyFont, FontWeight = FontWeights.Bold });
        root.Children.Add(wTop);
        root.Children.Add(MakeProgressBar(wTot > 0 ? (double)wDone / wTot : 0.0, 5, Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0xC0, 0x84, 0xFC)));

        string cadenceFilter = state.GetOptionString("cadenceFilter", "all").ToLowerInvariant();
        bool hideCompleted = state.GetOptionBool("hideCompleted", false);
        int remainingH = state.H - (state.ShowHeader ? 102 : 76);
        int taskRows = Math.Clamp((int)Math.Floor(remainingH / Math.Max(18, bodyFont + 7)), 0, 8);
        var taskList = (_latestChecklists.Tasks ?? []).AsEnumerable();
        if (cadenceFilter is "daily" or "weekly")
        {
            taskList = taskList.Where(t => string.Equals(t.Cadence, cadenceFilter, StringComparison.OrdinalIgnoreCase));
        }
        if (hideCompleted)
        {
            taskList = taskList.Where(t => _latestChecklists.GetTaskProgress(t.Id) < Math.Max(1, t.MaxCount));
        }
        foreach (var t in taskList.Take(taskRows))
        {
            int doneCount = _latestChecklists.GetTaskProgress(t.Id);
            int maxCount = Math.Max(1, t.MaxCount);
            bool completed = doneCount >= maxCount;
            string prefix = completed ? "☑ " : "☐ ";
            string suffix = maxCount > 1 ? $" ({Math.Min(doneCount, maxCount)}/{maxCount})" : "";
            root.Children.Add(new TextBlock
            {
                Text = prefix + t.Title + suffix,
                Foreground = GetFrozenBrush(completed ? Color.FromRgb(0x4A, 0xDE, 0x80) : Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontSize = bodyFont,
                Margin = new Thickness(0, 2.5, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }

        return root;
    }

    private UIElement BuildClockWidget(OverlayWidgetStateDto state)
    {
        double mainFont = ReadableFont(state, 13.0, 10.5, 18.0);
        double subFont = ReadableFont(state, 10.5, 10.5, 14.5);
        bool use24h = state.GetOptionBool("use24Hour", true);
        bool showSeconds = state.GetOptionBool("showSeconds", true);
        bool showUtc = state.GetOptionBool("showUtc", true);
        var now = DateTime.Now;
        var utc = DateTime.UtcNow;
        string timeFormat = use24h
            ? (showSeconds ? "HH:mm:ss" : "HH:mm")
            : (showSeconds ? "hh:mm:ss tt" : "hh:mm tt");
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock
        {
            Text = now.ToString(timeFormat, CultureInfo.InvariantCulture),
            Foreground = Brushes.White,
            FontFamily = MonoFont,
            FontSize = mainFont,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });
        if (showUtc && state.W >= 165)
        {
            sp.Children.Add(new TextBlock
            {
                Text = $"  {utc:HH:mm} UTC",
                Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontFamily = MonoFont,
                FontSize = subFont,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        return sp;
    }

    private UIElement BuildCurrenciesWidget(OverlayWidgetStateDto state, bool isEn)
    {
        double font = ReadableFont(state, 10.5, 10.5, 15.5);

        // 100% REAL LIVE VALUES ONLY — ZERO FAKE HARDCODED NUMBERS!
        long sessionAp = _latestPvp.ActiveAbyssSession?.EffectiveApGained ?? 0;
        if (sessionAp <= 0 && (_latestTelemetry.PvpSummary?.ApGained ?? 0) > 0)
        {
            sessionAp = _latestTelemetry.PvpSummary!.ApGained;
        }

        long sessionLootKinah = GetMergedSessionLoot().Sum(x => x.EstimatedKinah * Math.Max(1, x.Quantity));
        int cp = GetActiveCharacterCp();
        int gs = GetActiveCharacterGs();

        var wp = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        wp.Children.Add(MakeCurrencyChip(
            "coin",
            isEn ? "Loot" : "Kinah",
            sessionLootKinah > 0 ? FormatNumber(sessionLootKinah) : "0",
            Color.FromRgb(0xFB, 0xBF, 0x24),
            font));

        wp.Children.Add(MakeCurrencyChip(
            "ap",
            "AP",
            sessionAp > 0 ? $"+{FormatNumber(sessionAp)}" : "0",
            Color.FromRgb(0xC0, 0x84, 0xFC),
            font));

        if (state.W >= 230)
        {
            string cpLabel = cp > 0 ? "CP" : (gs > 0 ? "iLvl" : "CP");
            string cpValue = cp > 0
                ? FormatNumber(cp)
                : (gs > 0 ? gs.ToString("N0", CultureInfo.InvariantCulture) : "--");
            wp.Children.Add(MakeCurrencyChip(
                "crystal",
                cpLabel,
                cpValue,
                Color.FromRgb(0x38, 0xBD, 0xF8),
                font));
        }

        return wp;
    }

    private UIElement BuildPartyCheckWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        double bodyFont = ReadableFont(state, 10.5, 10.5, 16.0);
        var root = new StackPanel();

        int visibleRows = ComputeVisibleRows(state.H, state.ShowHeader, headerReserve: 46, rowHeight: Math.Max(22, bodyFont + 11), maxConfigured: 6);
        var members = GetMergedLivePartyMembers(editPreview).Take(visibleRows).ToList();
        bool encounterInCombat = _latestSnapshot.InCombat || _latestTelemetry.InCombat;
        int readyCount = members.Count(m =>
        {
            var (glyph, _, _, _) = GetPartyMemberStatus(m, encounterInCombat);
            return glyph is "✓" or "⚔";
        });

        if (state.ShowHeader)
        {
            string rightHdr = state.W < 220
                ? ""
                : members.Count > 0 ? $"{readyCount}/{members.Count} ✓" : "SOLO";
            root.Children.Add(MakeWidgetHeader(isEn ? "PARTY CHECK" : "GRUPPEN-CHECK", rightHdr, Color.FromRgb(0x4A, 0xDE, 0x80), bodyFont));
        }

        if (members.Count == 0)
        {
            root.Children.Add(MakeEmptyNote(isEn ? "No party members detected." : "Keine Gruppenmitglieder erkannt.", bodyFont));
            return root;
        }

        int minCpWarn = state.GetOptionInt("minCpWarn", 0);
        bool showGs = state.GetOptionBool("showGearScore", true);
        foreach (var m in members.Take(visibleRows))
        {
            var (glyph, statusCol, lblDe, lblEn) = GetPartyMemberStatus(m, encounterInCombat);
            var dp = new DockPanel { Margin = new Thickness(0, 1.5, 0, 1.5) };
            var icon = MakeClassIconElement(m.ClassName, m.ClassIconUrl, 16, ResolveClassColor(m.ClassName));
            DockPanel.SetDock(icon, Dock.Left);
            dp.Children.Add(icon);

            bool lowCp = minCpWarn > 0 && m.CombatPower > 0 && m.CombatPower < minCpWarn;
            string cpPart = m.CombatPower > 0 ? $"CP {FormatNumber(m.CombatPower)}" : "";
            string gsPart = showGs && m.GearScore > 0 && state.W >= 260 ? $"GS {m.GearScore:N0}" : "";
            string statusPart = $"{glyph} {(isEn ? lblEn : lblDe)}";
            string statText = state.W < 220
                ? (m.CombatPower > 0 ? $"{FormatNumber(m.CombatPower)} {glyph}" : statusPart)
                : (!string.IsNullOrEmpty(cpPart) && !string.IsNullOrEmpty(gsPart)
                    ? $"{cpPart} · {gsPart} {glyph}"
                    : !string.IsNullOrEmpty(cpPart)
                        ? $"{cpPart} · {glyph}"
                        : statusPart);

            var stat = new TextBlock
            {
                Text = statText,
                Foreground = GetFrozenBrush(lowCp ? Color.FromRgb(0xF5, 0x9E, 0x0B) : statusCol),
                FontFamily = MonoFont,
                FontSize = bodyFont,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(stat, Dock.Right);
            dp.Children.Add(stat);

            dp.Children.Add(new TextBlock
            {
                Text = (m.IsLeader ? "★ " : "") + m.Name,
                Foreground = GetFrozenBrush(m.IsSelf ? Colors.White : Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = bodyFont,
                FontWeight = m.IsSelf ? FontWeights.Bold : FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(dp);
        }

        return root;
    }

    private UIElement BuildPingWidget(OverlayWidgetStateDto state)
    {
        double mainFont = ReadableFont(state, 13.0, 10.5, 18.0);
        double subFont = ReadableFont(state, 10.5, 10.5, 14.0);
        int pingMs = ResolveEffectivePingMs();
        int warnMs = state.Options is not null && state.Options.ContainsKey("warnThresholdMs")
            ? state.GetOptionInt("warnThresholdMs", 70)
            : state.GetOptionInt("warnMs", 70);
        int critMs = Math.Max(warnMs + 10, state.Options is not null && state.Options.ContainsKey("critThresholdMs")
            ? state.GetOptionInt("critThresholdMs", 130)
            : state.GetOptionInt("critMs", 130));
        bool showBars = state.GetOptionBool("showBars", true);
        bool showRegion = state.GetOptionBool("showRegion", true);
        Color pingColor = pingMs switch
        {
            <= 0 => Color.FromRgb(0x94, 0xA3, 0xB8),
            var p when p <= Math.Max(20, warnMs * 0.72) => Color.FromRgb(0x4A, 0xDE, 0x80),
            var p when p <= warnMs => Color.FromRgb(0xFA, 0xCC, 0x15),
            var p when p <= critMs => Color.FromRgb(0xFB, 0x92, 0x3C),
            _ => Color.FromRgb(0xF4, 0x3F, 0x5E)
        };
        int activeBars = pingMs switch
        {
            <= 0 => 1,
            var p when p <= Math.Max(20, warnMs * 0.72) => 4,
            var p when p <= warnMs => 3,
            var p when p <= critMs => 2,
            _ => 1
        };

        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (showBars)
        {
            var bars = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 6, 1) };
            double[] heights = [5, 8, 11, 14];
            for (int i = 0; i < 4; i++)
            {
                bars.Children.Add(new Border
                {
                    Width = 3.5,
                    Height = heights[i],
                    CornerRadius = new CornerRadius(1),
                    Margin = new Thickness(0, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Background = GetFrozenBrush(i < activeBars ? pingColor : Color.FromArgb(0x35, 0x94, 0xA3, 0xB8))
                });
            }
            sp.Children.Add(bars);
        }

        sp.Children.Add(new TextBlock
        {
            Text = pingMs > 0 ? $"{pingMs} ms" : "-- ms",
            Foreground = GetFrozenBrush(pingColor),
            FontFamily = MonoFont,
            FontSize = mainFont,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (showRegion && state.W >= 132)
        {
            string region = (_latestPing?.Region ?? _settings.DefaultRegion ?? "EU").ToUpperInvariant();
            sp.Children.Add(new TextBlock
            {
                Text = $" {region}",
                Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontFamily = MonoFont,
                FontSize = subFont,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 1, 0, 0)
            });
        }
        return sp;
    }

    private UIElement BuildCharacterCardWidget(OverlayWidgetStateDto state, bool isEn, bool editPreview)
    {
        bool isNarrow = state.W < 280;
        double nameFont = ReadableFont(state, 12.0, 10.5, 17.5);
        double subFont = ReadableFont(state, 10.5, 10.5, 15.0);

        string name = GetActiveCharacterName(editPreview);
        string cls = GetActiveCharacterClass(editPreview);
        string rawServer = _detectedCharacter?.ServerName ?? _detectedCharacter?.Profile?.Server ?? _latestSnapshot.DetectedSelfServer;
        if (string.IsNullOrWhiteSpace(rawServer)) rawServer = _settings.DefaultServer ?? "";
        string serverCode = OverlayWidgetCatalog.AbbreviateCode(rawServer, "SRV");

        string abyssOpponent = ResolveDetectedAbyssOpponentServer(editPreview: false);
        string oppCode = !string.IsNullOrWhiteSpace(abyssOpponent)
            ? OverlayWidgetCatalog.AbbreviateCode(abyssOpponent, "")
            : "";

        int level = _detectedCharacter?.Profile?.Level > 0 ? _detectedCharacter.Profile.Level : 0;
        int cp = GetActiveCharacterCp();
        int gs = GetActiveCharacterGs();
        int pingMs = ResolveEffectivePingMs();

        var clsColor = ResolveClassColor(cls);
        var root = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

        // Left: Real PlayNC Character Portrait with mini Class PNG overlay in bottom-right corner!
        double avatarSize = isNarrow ? 34 : Math.Clamp(state.H - 18, 38, 48);
        var portraitBmp = TryGetCachedIcon(_detectedCharacter?.Profile?.ProfileImageUrl, decodeWidth: 96);
        UIElement avatarEl;
        if (portraitBmp is not null)
        {
            var avatarHost = new Grid
            {
                Width = avatarSize,
                Height = avatarSize,
                Margin = new Thickness(0, 0, isNarrow ? 6 : 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var portraitFrame = new Border
            {
                Width = avatarSize,
                Height = avatarSize,
                CornerRadius = new CornerRadius(Math.Max(6, avatarSize * 0.22)),
                BorderBrush = OverlayVisuals.CreateFrozenLinearGradient(LightenColor(clsColor, 0.35), clsColor, 45),
                BorderThickness = new Thickness(1.5),
                Background = GetFrozenBrush(Color.FromRgb(0x0D, 0x13, 0x22)),
                ClipToBounds = true
            };
            var portraitImg = new Image { Source = portraitBmp, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(portraitImg, BitmapScalingMode.HighQuality);
            portraitFrame.Child = portraitImg;
            avatarHost.Children.Add(portraitFrame);

            // Mini Class PNG overlay badge in bottom-right corner
            double miniSize = Math.Clamp(avatarSize * 0.44, 15, 20);
            var classMini = MakeClassIconElement(cls, null, miniSize, clsColor);
            classMini.Margin = new Thickness(0, 0, -2, -2);
            classMini.HorizontalAlignment = HorizontalAlignment.Right;
            classMini.VerticalAlignment = VerticalAlignment.Bottom;
            avatarHost.Children.Add(classMini);

            avatarEl = avatarHost;
        }
        else
        {
            var icon = MakeClassIconElement(cls, null, avatarSize, clsColor);
            icon.Margin = new Thickness(0, 0, isNarrow ? 6 : 9, 0);
            avatarEl = icon;
        }
        DockPanel.SetDock(avatarEl, Dock.Left);
        root.Children.Add(avatarEl);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

        bool showPing = state.GetOptionBool("showPing", true);
        bool showServer = state.GetOptionBool("showServer", true);
        bool showCpGs = state.GetOptionBool("showCpGs", true);

        // Row 1: Character Name · Lv.XX · SRV · vs OPP · Ping
        var top = new DockPanel();
        if (showPing)
        {
            Color pingColor = pingMs <= 0
                ? Color.FromRgb(0x94, 0xA3, 0xB8)
                : pingMs <= 55
                    ? Color.FromRgb(0x4A, 0xDE, 0x80)
                    : pingMs <= 105
                        ? Color.FromRgb(0xFA, 0xCC, 0x15)
                        : Color.FromRgb(0xF4, 0x3F, 0x5E);
            var pingTb = new TextBlock
            {
                Text = pingMs > 0 ? $"{pingMs} ms" : "-- ms",
                Foreground = GetFrozenBrush(pingColor),
                FontFamily = MonoFont,
                FontSize = subFont,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(pingTb, Dock.Right);
            top.Children.Add(pingTb);
        }

        var identity = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var rightTags = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (level > 0)
        {
            rightTags.Children.Add(new TextBlock
            {
                Text = $" · Lv.{level}",
                Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontFamily = MonoFont,
                FontSize = subFont,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 5, 0)
            });
        }
        else
        {
            rightTags.Children.Add(new Border { Width = 5 });
        }

        if (!isNarrow && showServer)
        {
            if (!string.IsNullOrWhiteSpace(rawServer))
            {
                rightTags.Children.Add(MakeMiniBadge(serverCode, clsColor, Math.Min(11.5, subFont)));
            }
            if (!string.IsNullOrWhiteSpace(oppCode))
            {
                rightTags.Children.Add(MakeMiniBadge($"vs {oppCode}", Color.FromRgb(0xF4, 0x3F, 0x5E), Math.Min(11.5, subFont)));
            }
        }
        DockPanel.SetDock(rightTags, Dock.Right);
        identity.Children.Add(rightTags);

        identity.Children.Add(new TextBlock
        {
            Text = name,
            Foreground = Brushes.White,
            FontSize = nameFont,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        top.Children.Add(identity);
        info.Children.Add(top);

        // Row 2: Class · Real live CP · Real live GS (NO fake hardcoded 297.8K / 3,763!)
        var subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
        if (!isNarrow && !string.IsNullOrWhiteSpace(cls))
        {
            subRow.Children.Add(MakeMiniBadge(cls, clsColor, Math.Min(12.0, subFont)));
        }
        if (showCpGs)
        {
            subRow.Children.Add(MakeMiniBadge($"CP {(cp > 0 ? FormatNumber(cp) : "--")}", Color.FromRgb(0xA7, 0x8B, 0xFA), Math.Min(12.0, subFont)));
            if (state.W >= 230)
            {
                subRow.Children.Add(MakeMiniBadge($"GS {(gs > 0 ? gs.ToString("N0", CultureInfo.InvariantCulture) : "--")}", Color.FromRgb(0x38, 0xBD, 0xF8), Math.Min(12.0, subFont)));
            }
        }
        if (subRow.Children.Count > 0)
        {
            info.Children.Add(subRow);
        }

        root.Children.Add(info);
        return root;
    }

    // ==================== SHARED UI ELEMENT HELPERS ====================

    private UIElement MakeWidgetHeader(string title, string rightBadge, Color accent, double fontSize = 10.5, string? iconKind = null)
    {
        var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        if (!string.IsNullOrWhiteSpace(rightBadge))
        {
            var badge = new TextBlock
            {
                Text = rightBadge,
                Foreground = GetFrozenBrush(LightenColor(accent, 0.25)),
                FontFamily = MonoFont,
                FontSize = Math.Clamp(fontSize, 10.5, 14.5),
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(badge, Dock.Right);
            dp.Children.Add(badge);
        }

        var left = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrWhiteSpace(iconKind))
        {
            var vec = OverlayVisuals.BuildVectorBadgeIcon(iconKind, Math.Clamp(fontSize + 3, 12, 16), accent);
            vec.Margin = new Thickness(0, 0, 5, 0);
            DockPanel.SetDock(vec, Dock.Left);
            left.Children.Add(vec);
        }
        else
        {
            var dot = new Ellipse { Width = 6, Height = 6, Fill = GetFrozenBrush(accent), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(dot, Dock.Left);
            left.Children.Add(dot);
        }
        left.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = GetFrozenBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
            FontSize = Math.Clamp(fontSize, 10.5, 15.0),
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        dp.Children.Add(left);

        return dp;
    }

    private static UIElement MakeProgressBar(double ratio, double height, Color start, Color end)
    {
        double clamped = Math.Clamp(ratio, 0.0, 1.0);
        var bg = new Border
        {
            Height = height,
            CornerRadius = new CornerRadius(height / 2.0),
            Background = GetFrozenBrush(Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF)),
            ClipToBounds = true
        };
        if (clamped > 0.005)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(clamped, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0, 1.0 - clamped), GridUnitType.Star) });
            var fill = new Border
            {
                CornerRadius = new CornerRadius(height / 2.0),
                Background = OverlayVisuals.CreateFrozenLinearGradient(start, end, 0)
            };
            Grid.SetColumn(fill, 0);
            g.Children.Add(fill);
            bg.Child = g;
        }
        return bg;
    }

    private static Border MakeMiniBadge(string text, Color color, double fontSize = 10.5) => new()
    {
        Background = GetFrozenBrush(Color.FromArgb(0x28, color.R, color.G, color.B)),
        BorderBrush = GetFrozenBrush(Color.FromArgb(0x88, color.R, color.G, color.B)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(5, 1, 5, 1),
        Margin = new Thickness(0, 0, 4, 0),
        Child = new TextBlock
        {
            Text = text,
            Foreground = GetFrozenBrush(LightenColor(color, 0.35)),
            FontFamily = MonoFont,
            FontSize = Math.Clamp(fontSize, 10.0, 14.0),
            FontWeight = FontWeights.Bold
        }
    };

    private static Border MakeCurrencyChip(string iconKind, string label, string val, Color color, double fontSize = 10.5)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var icon = OverlayVisuals.BuildVectorBadgeIcon(iconKind, Math.Clamp(fontSize + 2.5, 12, 16), color);
        icon.Margin = new Thickness(0, 0, 4, 0);
        sp.Children.Add(icon);
        sp.Children.Add(new TextBlock
        {
            Text = label + " ",
            Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = Math.Clamp(fontSize - 0.5, 10.0, 14.0),
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        sp.Children.Add(new TextBlock
        {
            Text = val,
            Foreground = GetFrozenBrush(LightenColor(color, 0.2)),
            FontFamily = MonoFont,
            FontSize = Math.Clamp(fontSize, 10.5, 16.0),
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });

        return new Border
        {
            Background = GetFrozenBrush(Color.FromArgb(0x22, color.R, color.G, color.B)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0x66, color.R, color.G, color.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2.5, 6, 2.5),
            Margin = new Thickness(2.5, 1, 2.5, 1),
            Child = sp
        };
    }

    private static Border MakeKpiTile(string label, string value, Color color, double valueFontSize = 11.5) => new()
    {
        Background = GetFrozenBrush(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(4, 2.5, 4, 2.5),
        Margin = new Thickness(2, 0, 2, 0),
        Child = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new TextBlock { Text = label, Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), FontSize = 8.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { Text = value, Foreground = GetFrozenBrush(color), FontFamily = MonoFont, FontSize = Math.Clamp(valueFontSize, 10.5, 17.0), FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center }
            }
        }
    };

    private static TextBlock MakeEmptyNote(string text, double fontSize = 10.5) => new()
    {
        Text = text,
        Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
        FontSize = Math.Clamp(fontSize, 10.5, 15.0),
        TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(4)
    };

    private static void AddColHeader(Grid grid, int col, string text, HorizontalAlignment align)
    {
        var tb = new TextBlock { Text = text, Foreground = GetFrozenBrush(Color.FromRgb(0x64, 0x74, 0x8B)), FontSize = 8.5, FontWeight = FontWeights.Bold, HorizontalAlignment = align };
        Grid.SetColumn(tb, col);
        grid.Children.Add(tb);
    }

    private static void AddRightValue(Grid grid, int col, string text, Color color, double size, FontWeight weight)
    {
        var tb = new TextBlock { Text = text, Foreground = GetFrozenBrush(color), FontFamily = MonoFont, FontSize = size, FontWeight = weight, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(tb, col);
        grid.Children.Add(tb);
    }

    private Border MakeClassIconElement(string? className, string? explicitUrl, double size, Color classColor)
    {
        var bmp = TryGetClassIcon(className, explicitUrl);
        var box = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(Math.Max(3, size * 0.2)),
            BorderThickness = new Thickness(1),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0xAA, classColor.R, classColor.G, classColor.B)),
            Background = GetFrozenBrush(Color.FromRgb(0x0D, 0x13, 0x22)),
            Margin = new Thickness(0, 0, 5, 0),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (bmp is not null)
        {
            var img = new Image { Source = bmp, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            box.Child = img;
        }
        else
        {
            box.Child = new TextBlock
            {
                Text = GetClassAbbreviation(string.IsNullOrWhiteSpace(className) ? "A2" : className),
                Foreground = GetFrozenBrush(LightenColor(classColor, 0.35)),
                FontFamily = MonoFont,
                FontSize = Math.Max(8.0, size * 0.42),
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
        return box;
    }

    private string GetActiveCharacterName(bool editPreview = false)
    {
        if (!string.IsNullOrWhiteSpace(_detectedCharacter?.Name)) return _detectedCharacter.Name;
        if (!string.IsNullOrWhiteSpace(_detectedCharacter?.Profile?.Name)) return _detectedCharacter.Profile.Name;
        if (!string.IsNullOrWhiteSpace(_latestSnapshot.DetectedSelfName)) return _latestSnapshot.DetectedSelfName;
        return editPreview ? "AetherHero" : "AetherLog";
    }

    private string GetActiveCharacterClass(bool editPreview = false)
    {
        if (!string.IsNullOrWhiteSpace(_detectedCharacter?.ClassName)) return _detectedCharacter.ClassName;
        if (!string.IsNullOrWhiteSpace(_detectedCharacter?.Profile?.ClassName)) return _detectedCharacter.Profile.ClassName;
        if (!string.IsNullOrWhiteSpace(_latestSnapshot.DetectedSelfClass)) return _latestSnapshot.DetectedSelfClass;
        return editPreview ? "Gladiator" : "";
    }

    private int GetActiveCharacterCp() =>
        _detectedCharacter?.Profile?.CombatPower is > 0 ? _detectedCharacter.Profile.CombatPower
        : _detectedCharacter?.CombatPower is > 0 ? _detectedCharacter.CombatPower
        : _latestSnapshot.DetectedSelfCombatPower;

    private int GetActiveCharacterGs() => _detectedCharacter?.Profile?.ItemLevel ?? 0;

    // ==================== ICON, COLOR & FORMATTING HELPERS (OVERLAY ICON ENGINE v7.3) ====================

    private BitmapImage? TryGetClassIcon(string? className, string? explicitUrl)
    {
        var bmp = _iconLoader.TryGetClassIcon(className, explicitUrl);
        if (bmp is null
            && _activeRenderWidgetId is not null
            && (!string.IsNullOrWhiteSpace(explicitUrl) || !string.IsNullOrWhiteSpace(OverlayWidgetCatalog.GetClassSlug(className))))
        {
            _widgetsAwaitingIcons.Add(_activeRenderWidgetId);
        }
        return bmp;
    }

    private BitmapImage? TryGetCachedIcon(string? rawUrl, int decodeWidth = 64)
    {
        var bmp = _iconLoader.TryGetIcon(rawUrl, decodeWidth);
        if (bmp is null && _activeRenderWidgetId is not null && !string.IsNullOrWhiteSpace(rawUrl))
        {
            _widgetsAwaitingIcons.Add(_activeRenderWidgetId);
        }
        return bmp;
    }

    private static Color ResolveRarityColor(string? rarity) => OverlayVisuals.ResolveRarityColor(rarity);

    private Color ResolveClassColor(string? className)
    {
        if (!string.IsNullOrWhiteSpace(className))
        {
            if (_settings.ClassColors is not null)
            {
                foreach (var kvp in _settings.ClassColors)
                {
                    if (string.Equals(kvp.Key, className, StringComparison.OrdinalIgnoreCase))
                    {
                        return ParseHexColor(kvp.Value, _accentColor);
                    }
                }
            }

            var defaults = UserSettingsDto.CreateDefaultClassColors();
            if (defaults.TryGetValue(className, out var hex))
            {
                return ParseHexColor(hex, _accentColor);
            }
        }

        return _accentColor;
    }

    private static string GetClassAbbreviation(string className)
    {
        return className.Trim().ToLowerInvariant() switch
        {
            "templar" => "TMP",
            "gladiator" => "GLD",
            "assassin" => "ASN",
            "ranger" => "RNG",
            "sorcerer" => "SOR",
            "spiritmaster" or "elementalist" => "SPM",
            "cleric" => "CLR",
            "chanter" => "CHN",
            "brawler" => "BRW",
            var other when other.Length >= 3 => other[..3].ToUpperInvariant(),
            var other => other.ToUpperInvariant()
        };
    }

    private static Color ParseHexColor(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        try
        {
            var cleaned = hex.Trim();
            if (!cleaned.StartsWith('#'))
            {
                cleaned = "#" + cleaned;
            }

            if (ColorConverter.ConvertFromString(cleaned) is Color parsed)
            {
                return parsed;
            }
        }
        catch
        {
            // Fallback on invalid hex
        }

        return fallback;
    }

    private static Color LightenColor(Color c, double factor)
    {
        byte r = (byte)Math.Clamp(c.R + (255 - c.R) * factor, 0, 255);
        byte g = (byte)Math.Clamp(c.G + (255 - c.G) * factor, 0, 255);
        byte b = (byte)Math.Clamp(c.B + (255 - c.B) * factor, 0, 255);
        return Color.FromRgb(r, g, b);
    }

    private static string FormatNumber(double value)
    {
        double abs = Math.Abs(value);
        if (abs >= 1_000_000_000)
        {
            return (value / 1_000_000_000d).ToString("0.00", CultureInfo.InvariantCulture) + "B";
        }

        if (abs >= 1_000_000)
        {
            return (value / 1_000_000d).ToString("0.00", CultureInfo.InvariantCulture) + "M";
        }

        if (abs >= 1_000)
        {
            return (value / 1_000d).ToString("0.0", CultureInfo.InvariantCulture) + "K";
        }

        return Math.Round(value).ToString("0", CultureInfo.InvariantCulture);
    }

    private static string FormatDuration(double totalSeconds)
    {
        if (totalSeconds < 0)
        {
            totalSeconds = 0;
        }

        var ts = TimeSpan.FromSeconds(totalSeconds);
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}"
            : $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    // ==================== v7.14 LIVE ANIMATED BOSS / EVENT SPAWN POP-UP TOAST ENGINE ====================

    private sealed class ActiveTimerPopupEntry
    {
        public required string CycleKey { get; init; }
        public required string TimerId { get; init; }
        public required string Title { get; set; }
        public required string Zone { get; set; }
        public required string ServerName { get; set; }
        public required TimerPopupKind Kind { get; set; }
        public DateTime SpawnUtc { get; set; }
        public int LeadSeconds { get; set; } = 180;
        public int StayAfterSpawnSeconds { get; set; } = 45;
        public bool IsTest { get; init; }
        public bool IsSpawnedVisual { get; set; }
        public DateTime EnteredSpawnGlowUtc { get; set; } = DateTime.MinValue;

        public required Border RootBorder { get; init; }
        public required Border GlowOuterBorder { get; init; }
        public required Border GlowWashOverlay { get; init; }
        public required Border IconHaloBorder { get; init; }
        public required Grid IconHostGrid { get; init; }
        public required Border PhaseBadgeBorder { get; init; }
        public required TextBlock PhaseBadgeText { get; init; }
        public required TextBlock TitleText { get; init; }
        public required TextBlock ZoneText { get; init; }
        public required TextBlock CountdownText { get; init; }
        public required TextBlock CountdownSubText { get; init; }
        public required ColumnDefinition ProgressFillCol { get; init; }
        public required ColumnDefinition ProgressEmptyCol { get; init; }
        public required Border ProgressFillBorder { get; init; }
    }

    private void OnTimerPopupReceived(TimerPopupPayload payload)
    {
        if (_isClosed) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed) return;
            var nowUtc = DateTime.UtcNow;

            // Avoid duplicate double toast when Overlay's own Test button already spawned the local toast
            if (payload.IsTest
                && (nowUtc - _lastLocalTestPopupUtc).TotalSeconds < 2.0
                && _activeTimerPopups.Any(p => p.IsTest))
            {
                return;
            }

            var ov = _settings.Overlay ?? new OverlaySettingsDto();
            var kind = TimerScheduleCalculator.ClassifyPopupKind(
                payload.Category,
                payload.IsFieldBoss,
                payload.IsWorldBoss,
                payload.IsEvent);

            if (!payload.IsTest)
            {
                if (!ov.TimerPopupEnabled || !IsTimerPopupCategoryAllowed(ov, kind))
                {
                    return;
                }

                // Strictly honor per-timer AlertEnabled, Favorite for Field/World Bosses, and Fav-Only for Events
                var matchingTimer = _timers.FirstOrDefault(t =>
                    (!string.IsNullOrWhiteSpace(payload.Id) && string.Equals(t.Id, payload.Id, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(payload.DisplayTitle) && string.Equals(t.Name, payload.DisplayTitle, StringComparison.OrdinalIgnoreCase)));
                bool isBossTimer = kind is TimerPopupKind.FieldBoss or TimerPopupKind.WorldBoss;
                bool favOnly = ov.ShowFavoriteTimersOnly && _timers.Any(t => t.Favorite);
                if (matchingTimer is not null)
                {
                    if (!matchingTimer.AlertEnabled || ((isBossTimer || favOnly) && !matchingTimer.Favorite))
                    {
                        return;
                    }
                }
                else if (isBossTimer && _timers.Count > 0)
                {
                    // Unknown boss payload not present as a favorited timer -> suppress
                    return;
                }
            }

            ShowOrUpdateTimerPopupFromPayload(payload, kind, nowUtc);
        });
    }

    private void TriggerTestSpawnPopup(string? explicitCategory = null)
    {
        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        string categorySlug;
        if (!string.IsNullOrWhiteSpace(explicitCategory))
        {
            categorySlug = explicitCategory.Trim().ToLowerInvariant();
        }
        else
        {
            var enabledCats = new List<string>(3);
            if (ov.TimerPopupFieldBosses) enabledCats.Add("field-boss");
            if (ov.TimerPopupWorldBosses) enabledCats.Add("world-boss");
            if (ov.TimerPopupEvents) enabledCats.Add("event");
            if (enabledCats.Count == 0)
            {
                enabledCats.Add("field-boss");
                enabledCats.Add("world-boss");
                enabledCats.Add("event");
            }

            categorySlug = enabledCats[_testPopupCycleIndex % enabledCats.Count];
            _testPopupCycleIndex++;
        }

        bool isEn = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase);
        var (kind, sampleTitle, sampleZone) = categorySlug switch
        {
            "world-boss" => (TimerPopupKind.WorldBoss, isEn ? "Ereshkigal World Boss" : "Weltboss: Ereshkigal", isEn ? "Reshanta · Upper Abyss" : "Reshanta · Oberer Abyss"),
            "event" => (TimerPopupKind.Event, isEn ? "Shugo Rift Festival" : "Shugo-Rift Event", isEn ? "Atreia · All Channels" : "Atreia · Alle Kanäle"),
            _ => (TimerPopupKind.FieldBoss, isEn ? "Kaisinel's Field Boss" : "Feldboss: Sturm-Balaur", isEn ? "Inggison · Frontier" : "Inggison · Grenzland")
        };

        int staySecs = Math.Clamp(ov.TimerPopupStayAfterSpawnSeconds > 0 ? ov.TimerPopupStayAfterSpawnSeconds : 45, 15, 180);
        var nowUtc = DateTime.UtcNow;
        _lastLocalTestPopupUtc = nowUtc;

        var localPayload = new TimerPopupPayload
        {
            Id = $"test-{categorySlug}",
            Title = sampleTitle,
            Category = kind switch
            {
                TimerPopupKind.FieldBoss => "FieldBoss",
                TimerPopupKind.WorldBoss => "WorldBoss",
                _ => "Events"
            },
            Zone = sampleZone,
            ServerName = _detectedCharacter?.ServerName ?? _settings.DefaultServer ?? "",
            SpawnsAtUtc = nowUtc.AddSeconds(6).ToString("O"),
            RemainingSeconds = 6,
            StayAfterSpawnSeconds = staySecs,
            IsFieldBoss = kind == TimerPopupKind.FieldBoss,
            IsWorldBoss = kind == TimerPopupKind.WorldBoss,
            IsEvent = kind == TimerPopupKind.Event,
            IsTest = true
        };

        ShowOrUpdateTimerPopupFromPayload(localPayload, kind, nowUtc);

        // Also notify server so Web Client & other SSE listeners stay in sync
        _ = _client.TriggerTestTimerPopupAsync(categorySlug);
    }

    private void ShowOrUpdateTimerPopupFromPayload(TimerPopupPayload payload, TimerPopupKind kind, DateTime nowUtc)
    {
        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        DateTime spawnUtc;
        if (!string.IsNullOrWhiteSpace(payload.SpawnsAtUtc)
            && DateTime.TryParse(
                payload.SpawnsAtUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var parsedSpawn))
        {
            spawnUtc = parsedSpawn;
        }
        else
        {
            spawnUtc = nowUtc.AddSeconds(payload.RemainingSeconds);
        }

        int staySec = payload.StayAfterSpawnSeconds > 0
            ? Math.Clamp(payload.StayAfterSpawnSeconds, 10, 180)
            : Math.Clamp(ov.TimerPopupStayAfterSpawnSeconds > 0 ? ov.TimerPopupStayAfterSpawnSeconds : 45, 15, 180);
        int leadSec = payload.IsTest
            ? Math.Max(6, (int)Math.Ceiling(Math.Max(1.0, (spawnUtc - nowUtc).TotalSeconds)))
            : Math.Clamp(ov.TimerPopupLeadSeconds > 0 ? ov.TimerPopupLeadSeconds : 180, 30, 1800);

        if (payload.IsTest)
        {
            // Replace any previous test toast cleanly so repeated clicks restart cleanly
            for (int i = _activeTimerPopups.Count - 1; i >= 0; i--)
            {
                if (_activeTimerPopups[i].IsTest)
                {
                    RemoveTimerPopupAt(i, markDismissed: false);
                }
            }
        }

        string timerId = string.IsNullOrWhiteSpace(payload.Id) ? payload.DisplayTitle : payload.Id;
        string cycleKey = payload.IsTest
            ? $"test:{Guid.NewGuid():N}"
            : $"{timerId}@{spawnUtc:yyyyMMddHHmmss}";

        if (!payload.IsTest && _dismissedTimerPopupCycles.Contains(cycleKey))
        {
            return;
        }

        // Deduplicate live alerts for the same timer within ±20s of the same spawn cycle
        var existing = payload.IsTest
            ? null
            : _activeTimerPopups.FirstOrDefault(p =>
                !p.IsTest
                && (string.Equals(p.CycleKey, cycleKey, StringComparison.OrdinalIgnoreCase)
                    || (string.Equals(p.TimerId, timerId, StringComparison.OrdinalIgnoreCase)
                        && Math.Abs((p.SpawnUtc - spawnUtc).TotalSeconds) <= 20.0)));

        if (existing is not null)
        {
            existing.SpawnUtc = spawnUtc;
            existing.StayAfterSpawnSeconds = staySec;
            if (!string.IsNullOrWhiteSpace(payload.DisplayTitle)) existing.Title = payload.DisplayTitle;
            if (!string.IsNullOrWhiteSpace(payload.Zone)) existing.Zone = payload.Zone;
            UpdateTimerPopupEntryVisual(existing, nowUtc);
            EnsureTimerPopupAnimTimerState();
            SyncTimerPopupHostVisibility();
            return;
        }

        string title = string.IsNullOrWhiteSpace(payload.DisplayTitle) ? "Boss / Event" : payload.DisplayTitle;
        var entry = BuildTimerPopupToastCard(
            cycleKey,
            timerId,
            title,
            payload.Zone ?? "",
            payload.ServerName ?? "",
            kind,
            spawnUtc,
            leadSec,
            staySec,
            payload.IsTest);

        _activeTimerPopups.Add(entry);
        TrimTimerPopupsToMax(maxVisible: 2, nowUtc);
        RebuildTimerPopupToastHostChildren();
        UpdateTimerPopupEntryVisual(entry, nowUtc);
        EnsureTimerPopupAnimTimerState();
        SyncTimerPopupHostVisibility();
    }

    private void UpdateTimerPopupsTick()
    {
        if (_isClosed)
        {
            return;
        }

        var nowUtc = DateTime.UtcNow;
        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        int leadSec = Math.Clamp(ov.TimerPopupLeadSeconds > 0 ? ov.TimerPopupLeadSeconds : 180, 30, 1800);
        int staySec = Math.Clamp(ov.TimerPopupStayAfterSpawnSeconds > 0 ? ov.TimerPopupStayAfterSpawnSeconds : 45, 15, 180);

        bool changedList = false;

        // 1. Scan live timers snapshot if Timer Popups are enabled
        if (ov.TimerPopupEnabled && _timers.Count > 0)
        {
            bool favOnly = ov.ShowFavoriteTimersOnly && _timers.Any(t => t.Favorite);
            string playerFaction = (_detectedCharacter?.Profile?.Faction ?? "").Trim().ToLowerInvariant();

            var candidates = new List<(TimerSpawnWindow Window, TimerPopupKind Kind)>();
            foreach (var timer in _timers)
            {
                if (!timer.AlertEnabled)
                {
                    continue;
                }

                var kind = TimerScheduleCalculator.ClassifyPopupKind(timer.Category);
                bool isBossKind = kind is TimerPopupKind.FieldBoss or TimerPopupKind.WorldBoss;
                if ((isBossKind || favOnly) && !timer.Favorite)
                {
                    continue;
                }

                if (!MatchesPlayerFactionFilter(timer, playerFaction))
                {
                    continue;
                }

                if (!IsTimerPopupCategoryAllowed(ov, kind))
                {
                    continue;
                }

                var window = TimerScheduleCalculator.ComputeSpawnWindow(timer, nowUtc, leadSec, staySec);
                if (window is null || _dismissedTimerPopupCycles.Contains(window.CycleKey))
                {
                    continue;
                }

                candidates.Add((window, kind));
            }

            foreach (var item in candidates.OrderBy(c => c.Window.SecondsUntilSpawn))
            {
                var existing = _activeTimerPopups.FirstOrDefault(p =>
                    !p.IsTest
                    && (string.Equals(p.CycleKey, item.Window.CycleKey, StringComparison.OrdinalIgnoreCase)
                        || (string.Equals(p.TimerId, item.Window.Timer.Id, StringComparison.OrdinalIgnoreCase)
                            && Math.Abs((p.SpawnUtc - item.Window.SpawnUtc).TotalSeconds) <= 20.0)));

                if (existing is not null)
                {
                    existing.SpawnUtc = item.Window.SpawnUtc;
                    existing.LeadSeconds = leadSec;
                    existing.StayAfterSpawnSeconds = staySec;
                    continue;
                }

                var entry = BuildTimerPopupToastCard(
                    item.Window.CycleKey,
                    item.Window.Timer.Id,
                    item.Window.Timer.Name,
                    item.Window.Timer.Zone,
                    item.Window.Timer.ServerName,
                    item.Kind,
                    item.Window.SpawnUtc,
                    leadSec,
                    staySec,
                    isTest: false);

                _activeTimerPopups.Add(entry);
                changedList = true;
            }
        }

        // 2. Remove expired or newly filtered-out popups
        for (int i = _activeTimerPopups.Count - 1; i >= 0; i--)
        {
            var entry = _activeTimerPopups[i];
            double remaining = (entry.SpawnUtc - nowUtc).TotalSeconds;
            int effectiveStay = entry.IsTest ? entry.StayAfterSpawnSeconds : staySec;
            entry.StayAfterSpawnSeconds = effectiveStay;

            bool expired = remaining <= -effectiveStay;
            bool timerTurnedOff = false;
            if (!entry.IsTest && _timers.Count > 0)
            {
                var matchingTimer = _timers.FirstOrDefault(t =>
                    string.Equals(t.Id, entry.TimerId, StringComparison.OrdinalIgnoreCase));
                if (matchingTimer is not null)
                {
                    bool isBossEntry = entry.Kind is TimerPopupKind.FieldBoss or TimerPopupKind.WorldBoss;
                    bool favOnlyNow = ov.ShowFavoriteTimersOnly && _timers.Any(t => t.Favorite);
                    if (!matchingTimer.AlertEnabled || ((isBossEntry || favOnlyNow) && !matchingTimer.Favorite))
                    {
                        timerTurnedOff = true;
                    }
                }
            }
            bool disabledNow = !entry.IsTest && (timerTurnedOff || !ov.TimerPopupEnabled || !IsTimerPopupCategoryAllowed(ov, entry.Kind));
            bool pushedOutOfLead = !entry.IsTest && remaining > leadSec + 5;

            if (expired)
            {
                RemoveTimerPopupAt(i, markDismissed: !entry.IsTest);
                changedList = true;
            }
            else if (disabledNow || pushedOutOfLead)
            {
                RemoveTimerPopupAt(i, markDismissed: false);
                changedList = true;
            }
        }

        if (TrimTimerPopupsToMax(maxVisible: 2, nowUtc))
        {
            changedList = true;
        }

        if (changedList)
        {
            RebuildTimerPopupToastHostChildren();
        }

        // 3. Update countdown text, progress bar, and spawn-glow state in-place (zero visual tree churn!)
        foreach (var entry in _activeTimerPopups)
        {
            UpdateTimerPopupEntryVisual(entry, nowUtc);
        }

        EnsureTimerPopupAnimTimerState();
        SyncTimerPopupHostVisibility();
    }

    private void AnimateActiveTimerPopups()
    {
        if (_isClosed || _activeTimerPopups.Count == 0 || TimerPopupToastHost.Visibility != Visibility.Visible)
        {
            _timerPopupAnimTimer.Stop();
            return;
        }

        var nowUtc = DateTime.UtcNow;
        bool anyNeedsAnim = false;

        foreach (var entry in _activeTimerPopups)
        {
            double remaining = (entry.SpawnUtc - nowUtc).TotalSeconds;
            if (remaining <= 0.0)
            {
                anyNeedsAnim = true;
                double elapsedAfterSpawn = Math.Max(0.0, -remaining);
                double stay = Math.Max(5.0, entry.StayAfterSpawnSeconds);
                double timeLeftBeforeDismiss = Math.Max(0.0, stay - elapsedAfterSpawn);

                // Smooth breathing spawn glow pulse (GPU-composited Opacity only — zero DropShadowEffect!)
                double pulse = 0.5 + 0.5 * Math.Sin(elapsedAfterSpawn * 5.2);
                entry.GlowOuterBorder.Opacity = 0.50 + 0.50 * pulse;
                entry.GlowWashOverlay.Opacity = 0.16 + 0.34 * pulse;
                entry.IconHaloBorder.Opacity = 0.45 + 0.55 * pulse;

                // Smooth fade-out during the final 2.0 seconds before auto-dismiss
                entry.RootBorder.Opacity = timeLeftBeforeDismiss < 2.0
                    ? Math.Clamp(timeLeftBeforeDismiss / 2.0, 0.0, 1.0)
                    : 1.0;
            }
            else
            {
                entry.GlowOuterBorder.Opacity = 0.18;
                entry.GlowWashOverlay.Opacity = 0.0;
                entry.IconHaloBorder.Opacity = 0.32;
                entry.RootBorder.Opacity = 1.0;
            }
        }

        if (!anyNeedsAnim)
        {
            _timerPopupAnimTimer.Stop();
        }
    }

    private void UpdateTimerPopupEntryVisual(ActiveTimerPopupEntry entry, DateTime nowUtc)
    {
        bool isEn = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase);
        double remaining = (entry.SpawnUtc - nowUtc).TotalSeconds;
        var (primary, bright, _, _) = GetTimerPopupPalette(entry.Kind);

        if (remaining <= 0.0)
        {
            double elapsed = Math.Max(0.0, -remaining);
            double stay = Math.Max(5.0, entry.StayAfterSpawnSeconds);
            double leftStay = Math.Max(0.0, stay - elapsed);

            if (!entry.IsSpawnedVisual)
            {
                entry.IsSpawnedVisual = true;
                entry.EnteredSpawnGlowUtc = nowUtc;
                entry.IconHostGrid.Children.Clear();
                entry.IconHostGrid.Children.Add(OverlayVisuals.BuildTimerPopupCategoryIcon(entry.Kind, 38, spawned: true));

                entry.PhaseBadgeText.Text = entry.IsTest ? "SPAWNED · LIVE! · TEST" : "SPAWNED · LIVE!";
                entry.PhaseBadgeText.Foreground = GetFrozenBrush(Color.FromRgb(0x05, 0x2E, 0x16));
                entry.PhaseBadgeBorder.Background = GetFrozenBrush(Color.FromRgb(0x4A, 0xDE, 0x80));
                entry.PhaseBadgeBorder.BorderBrush = GetFrozenBrush(Color.FromRgb(0xBB, 0xF7, 0xD0));

                entry.GlowOuterBorder.BorderBrush = GetFrozenBrush(Color.FromRgb(0x86, 0xEF, 0xAC));
                entry.GlowWashOverlay.Background = OverlayVisuals.CreateFrozenLinearGradient(
                    OverlayVisuals.WithAlpha(bright, 0x55),
                    Color.FromArgb(0x22, 0x4A, 0xDE, 0x80),
                    0);
                entry.ProgressFillBorder.Background = OverlayVisuals.CreateFrozenLinearGradient(
                    Color.FromRgb(0x4A, 0xDE, 0x80),
                    Color.FromRgb(0xFE, 0xF0, 0x8A),
                    0);
            }

            entry.CountdownText.Text = "LIVE!";
            entry.CountdownText.Foreground = GetFrozenBrush(Color.FromRgb(0x86, 0xEF, 0xAC));
            entry.CountdownSubText.Text = isEn ? $"Fades in {Math.Ceiling(leftStay):0}s" : $"Weg in {Math.Ceiling(leftStay):0}s";
            entry.CountdownSubText.Foreground = GetFrozenBrush(Color.FromRgb(0xBB, 0xF7, 0xD0));

            double stayRatio = Math.Clamp(leftStay / stay, 0.0, 1.0);
            entry.ProgressFillCol.Width = new GridLength(stayRatio, GridUnitType.Star);
            entry.ProgressEmptyCol.Width = new GridLength(Math.Max(0.0001, 1.0 - stayRatio), GridUnitType.Star);
        }
        else
        {
            if (entry.IsSpawnedVisual)
            {
                entry.IsSpawnedVisual = false;
                entry.IconHostGrid.Children.Clear();
                entry.IconHostGrid.Children.Add(OverlayVisuals.BuildTimerPopupCategoryIcon(entry.Kind, 38, spawned: false));
                ApplyCountdownPhaseStyling(entry);
            }

            entry.CountdownText.Text = TimerScheduleCalculator.FormatCountdown(TimeSpan.FromSeconds(Math.Ceiling(remaining)));
            entry.CountdownText.Foreground = GetFrozenBrush(
                remaining <= 15.0 ? Color.FromRgb(0xFB, 0x71, 0x85) : Color.FromRgb(0xFD, 0xE0, 0x47));
            entry.CountdownSubText.Text = isEn ? "SPAWN IN" : "SPAWNT IN";
            entry.CountdownSubText.Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8));

            double totalLead = Math.Max(5.0, entry.LeadSeconds);
            double fillRatio = Math.Clamp(1.0 - (remaining / totalLead), 0.04, 1.0);
            entry.ProgressFillCol.Width = new GridLength(fillRatio, GridUnitType.Star);
            entry.ProgressEmptyCol.Width = new GridLength(Math.Max(0.0001, 1.0 - fillRatio), GridUnitType.Star);
        }
    }

    private ActiveTimerPopupEntry BuildTimerPopupToastCard(
        string cycleKey,
        string timerId,
        string title,
        string zone,
        string serverName,
        TimerPopupKind kind,
        DateTime spawnUtc,
        int leadSeconds,
        int stayAfterSpawnSeconds,
        bool isTest)
    {
        var (primary, bright, badgeLabel, bgTint) = GetTimerPopupPalette(kind);

        var rootBorder = new Border
        {
            MinWidth = 344,
            MaxWidth = 430,
            Margin = new Thickness(0, 0, 0, 8),
            CornerRadius = new CornerRadius(11),
            Background = OverlayVisuals.CreateFrozenLinearGradient(
                Color.FromArgb(0xF2, bgTint.R, bgTint.G, bgTint.B),
                Color.FromArgb(0xEE, 0x07, 0x0B, 0x16),
                20),
            BorderBrush = GetFrozenBrush(OverlayVisuals.WithAlpha(primary, 0xCC)),
            BorderThickness = new Thickness(1.5),
            ClipToBounds = true,
            IsHitTestVisible = false
        };

        var outerGrid = new Grid { IsHitTestVisible = false };

        // Subtle luminous wash layer animated during Spawn Glow phase
        var glowWashOverlay = new Border
        {
            Background = OverlayVisuals.CreateFrozenLinearGradient(
                OverlayVisuals.WithAlpha(bright, 0x44),
                Color.FromArgb(0x00, 0x07, 0x0B, 0x16),
                90),
            Opacity = 0.0,
            IsHitTestVisible = false
        };
        outerGrid.Children.Add(glowWashOverlay);

        // Inner luminous rim border animated during Spawn Glow phase (zero DropShadowEffect!)
        var glowOuterBorder = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderBrush = GetFrozenBrush(bright),
            BorderThickness = new Thickness(2.2),
            Opacity = 0.18,
            IsHitTestVisible = false
        };
        outerGrid.Children.Add(glowOuterBorder);

        var cardLayout = new Grid { IsHitTestVisible = false };
        cardLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cardLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });

        var contentDock = new DockPanel
        {
            Margin = new Thickness(11, 8, 12, 8),
            LastChildFill = true,
            IsHitTestVisible = false
        };

        // Left: Framed Vector Icon with Soft Radial Halo
        var iconFrame = new Grid
        {
            Width = 44,
            Height = 44,
            Margin = new Thickness(0, 0, 11, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        var iconHaloBorder = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = OverlayVisuals.CreateFrozenRadialGradient(
                OverlayVisuals.WithAlpha(bright, 0x70),
                OverlayVisuals.WithAlpha(primary, 0x14)),
            BorderBrush = GetFrozenBrush(OverlayVisuals.WithAlpha(bright, 0x99)),
            BorderThickness = new Thickness(1.1),
            Opacity = 0.35,
            IsHitTestVisible = false
        };
        var iconHostGrid = new Grid { IsHitTestVisible = false };
        iconHostGrid.Children.Add(OverlayVisuals.BuildTimerPopupCategoryIcon(kind, 38, spawned: false));
        iconFrame.Children.Add(iconHaloBorder);
        iconFrame.Children.Add(iconHostGrid);
        DockPanel.SetDock(iconFrame, Dock.Left);
        contentDock.Children.Add(iconFrame);

        // Right: Live Ticking Countdown Block
        var rightStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 0, 0),
            MinWidth = 74,
            IsHitTestVisible = false
        };
        var countdownText = new TextBlock
        {
            Text = "00:00",
            Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
            FontFamily = MonoFont,
            FontSize = 18.5,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var countdownSubText = new TextBlock
        {
            Text = "SPAWNT IN",
            Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontFamily = MonoFont,
            FontSize = 8.5,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, -1, 0, 0)
        };
        rightStack.Children.Add(countdownText);
        rightStack.Children.Add(countdownSubText);
        DockPanel.SetDock(rightStack, Dock.Right);
        contentDock.Children.Add(rightStack);

        // Middle: Category / Spawned Badge + Boss/Event Name + Compact Zone
        var midStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        var phaseBadgeText = new TextBlock
        {
            Text = isTest ? $"{badgeLabel} · TEST" : badgeLabel,
            Foreground = GetFrozenBrush(bright),
            FontFamily = MonoFont,
            FontSize = 8.5,
            FontWeight = FontWeights.Bold
        };
        var phaseBadgeBorder = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = GetFrozenBrush(OverlayVisuals.WithAlpha(primary, 0x33)),
            BorderBrush = GetFrozenBrush(OverlayVisuals.WithAlpha(bright, 0x88)),
            BorderThickness = new Thickness(0.9),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 1, 5, 1),
            Margin = new Thickness(0, 0, 0, 3),
            Child = phaseBadgeText
        };
        midStack.Children.Add(phaseBadgeBorder);

        var titleText = new TextBlock
        {
            Text = title,
            Foreground = GetFrozenBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        midStack.Children.Add(titleText);

        string zoneLine = !string.IsNullOrWhiteSpace(zone) && !string.IsNullOrWhiteSpace(serverName)
            ? $"{zone} · {serverName}"
            : (!string.IsNullOrWhiteSpace(zone) ? zone : serverName);
        var zoneText = new TextBlock
        {
            Text = zoneLine,
            Foreground = GetFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = 10.0,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Visibility = string.IsNullOrWhiteSpace(zoneLine) ? Visibility.Collapsed : Visibility.Visible,
            Margin = new Thickness(0, 1, 0, 0)
        };
        midStack.Children.Add(zoneText);

        contentDock.Children.Add(midStack);
        Grid.SetRow(contentDock, 0);
        cardLayout.Children.Add(contentDock);

        // Bottom thin progress / stay-time bar
        var progressTrack = new Grid
        {
            Background = GetFrozenBrush(Color.FromArgb(0x88, 0x05, 0x08, 0x12)),
            IsHitTestVisible = false
        };
        var fillCol = new ColumnDefinition { Width = new GridLength(0.2, GridUnitType.Star) };
        var emptyCol = new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) };
        progressTrack.ColumnDefinitions.Add(fillCol);
        progressTrack.ColumnDefinitions.Add(emptyCol);

        var progressFillBorder = new Border
        {
            Background = OverlayVisuals.CreateFrozenLinearGradient(primary, bright, 0),
            IsHitTestVisible = false
        };
        Grid.SetColumn(progressFillBorder, 0);
        progressTrack.Children.Add(progressFillBorder);

        Grid.SetRow(progressTrack, 1);
        cardLayout.Children.Add(progressTrack);

        outerGrid.Children.Add(cardLayout);
        rootBorder.Child = outerGrid;

        return new ActiveTimerPopupEntry
        {
            CycleKey = cycleKey,
            TimerId = timerId,
            Title = title,
            Zone = zone,
            ServerName = serverName,
            Kind = kind,
            SpawnUtc = spawnUtc,
            LeadSeconds = leadSeconds,
            StayAfterSpawnSeconds = stayAfterSpawnSeconds,
            IsTest = isTest,
            RootBorder = rootBorder,
            GlowOuterBorder = glowOuterBorder,
            GlowWashOverlay = glowWashOverlay,
            IconHaloBorder = iconHaloBorder,
            IconHostGrid = iconHostGrid,
            PhaseBadgeBorder = phaseBadgeBorder,
            PhaseBadgeText = phaseBadgeText,
            TitleText = titleText,
            ZoneText = zoneText,
            CountdownText = countdownText,
            CountdownSubText = countdownSubText,
            ProgressFillCol = fillCol,
            ProgressEmptyCol = emptyCol,
            ProgressFillBorder = progressFillBorder
        };
    }

    private static void ApplyCountdownPhaseStyling(ActiveTimerPopupEntry entry)
    {
        var (primary, bright, badgeLabel, _) = GetTimerPopupPalette(entry.Kind);
        entry.PhaseBadgeText.Text = entry.IsTest ? $"{badgeLabel} · TEST" : badgeLabel;
        entry.PhaseBadgeText.Foreground = GetFrozenBrush(bright);
        entry.PhaseBadgeBorder.Background = GetFrozenBrush(OverlayVisuals.WithAlpha(primary, 0x33));
        entry.PhaseBadgeBorder.BorderBrush = GetFrozenBrush(OverlayVisuals.WithAlpha(bright, 0x88));
        entry.GlowOuterBorder.BorderBrush = GetFrozenBrush(bright);
        entry.GlowWashOverlay.Background = OverlayVisuals.CreateFrozenLinearGradient(
            OverlayVisuals.WithAlpha(bright, 0x44),
            Color.FromArgb(0x00, 0x07, 0x0B, 0x16),
            90);
        entry.ProgressFillBorder.Background = OverlayVisuals.CreateFrozenLinearGradient(primary, bright, 0);
    }

    private static (Color Primary, Color Bright, string BadgeLabel, Color BgTint) GetTimerPopupPalette(TimerPopupKind kind) => kind switch
    {
        TimerPopupKind.FieldBoss => (
            Color.FromRgb(0xEF, 0x44, 0x44),
            Color.FromRgb(0xFB, 0xBF, 0x24),
            "FIELD BOSS",
            Color.FromRgb(0x1D, 0x0B, 0x10)),
        TimerPopupKind.WorldBoss => (
            Color.FromRgb(0xF5, 0x9E, 0x0B),
            Color.FromRgb(0xFE, 0xF0, 0x8A),
            "WORLD BOSS",
            Color.FromRgb(0x1B, 0x14, 0x07)),
        _ => (
            Color.FromRgb(0x38, 0xBD, 0xF8),
            Color.FromRgb(0xC0, 0x84, 0xFC),
            "EVENT",
            Color.FromRgb(0x0C, 0x13, 0x24))
    };

    private static bool IsTimerPopupCategoryAllowed(OverlaySettingsDto ov, TimerPopupKind kind) => kind switch
    {
        TimerPopupKind.FieldBoss => ov.TimerPopupFieldBosses,
        TimerPopupKind.WorldBoss => ov.TimerPopupWorldBosses,
        _ => ov.TimerPopupEvents
    };

    private static bool MatchesPlayerFactionFilter(TimerEventItemDto timer, string playerFactionLower)
    {
        if (string.IsNullOrWhiteSpace(playerFactionLower))
        {
            return true;
        }

        string text = $"{timer.Name} {timer.Zone} {timer.Notes}".ToLowerInvariant();
        bool mentionsElyos = text.Contains("elyos") || text.Contains("elysea");
        bool mentionsAsmo = text.Contains("asmodian") || text.Contains("asmodier") || text.Contains("asmodae");
        if (mentionsElyos && mentionsAsmo)
        {
            return true;
        }

        if (playerFactionLower.Contains("elyos") && mentionsAsmo)
        {
            return false;
        }

        if (playerFactionLower.Contains("asmo") && mentionsElyos)
        {
            return false;
        }

        return true;
    }

    private bool TrimTimerPopupsToMax(int maxVisible, DateTime nowUtc)
    {
        if (_activeTimerPopups.Count <= maxVisible)
        {
            return false;
        }

        var sorted = _activeTimerPopups
            .OrderByDescending(p => p.IsTest)
            .ThenByDescending(p => (p.SpawnUtc - nowUtc).TotalSeconds <= 0.0)
            .ThenBy(p => Math.Abs((p.SpawnUtc - nowUtc).TotalSeconds))
            .ToList();

        _activeTimerPopups.Clear();
        _activeTimerPopups.AddRange(sorted.Take(maxVisible));
        return true;
    }

    private void RemoveTimerPopupAt(int index, bool markDismissed)
    {
        if (index < 0 || index >= _activeTimerPopups.Count)
        {
            return;
        }

        var entry = _activeTimerPopups[index];
        _activeTimerPopups.RemoveAt(index);

        if (markDismissed && !string.IsNullOrWhiteSpace(entry.CycleKey))
        {
            if (_dismissedTimerPopupCycles.Add(entry.CycleKey))
            {
                _dismissedTimerPopupOrder.Enqueue(entry.CycleKey);
                while (_dismissedTimerPopupOrder.Count > 250)
                {
                    var old = _dismissedTimerPopupOrder.Dequeue();
                    _dismissedTimerPopupCycles.Remove(old);
                }
            }
        }
    }

    private void RebuildTimerPopupToastHostChildren()
    {
        TimerPopupToastHost.Children.Clear();
        foreach (var entry in _activeTimerPopups)
        {
            TimerPopupToastHost.Children.Add(entry.RootBorder);
        }
    }

    private void EnsureTimerPopupAnimTimerState()
    {
        if (_isClosed || _activeTimerPopups.Count == 0 || TimerPopupContainer.Visibility != Visibility.Visible || TimerPopupToastHost.Visibility != Visibility.Visible)
        {
            if (_timerPopupAnimTimer.IsEnabled)
            {
                _timerPopupAnimTimer.Stop();
            }
            return;
        }

        var nowUtc = DateTime.UtcNow;
        // Keep _timerPopupAnimTimer strictly STOPPED unless a spawn popup is actively in its spawn-glow phase!
        bool needsAnim = _activeTimerPopups.Any(p => (p.SpawnUtc - nowUtc).TotalSeconds <= 0.0);
        if (needsAnim && !_timerPopupAnimTimer.IsEnabled)
        {
            _timerPopupAnimTimer.Start();
        }
        else if (!needsAnim && _timerPopupAnimTimer.IsEnabled)
        {
            _timerPopupAnimTimer.Stop();
        }
    }

    // ==================== v7.18 MOVABLE & SCALABLE TIMER SPAWN POP-UP ENGINE ====================

    private static bool TryGetOverlayExtDouble(OverlaySettingsDto ov, string key, out double val)
    {
        val = 0;
        if (ov.ExtensionData is null) return false;
        foreach (var kv in ov.ExtensionData)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)
                && kv.Value.ValueKind == JsonValueKind.Number
                && kv.Value.TryGetDouble(out val)
                && double.IsFinite(val))
            {
                return true;
            }
        }
        return false;
    }

    private static void SetOverlayExtDouble(OverlaySettingsDto ov, string camelKey, double value)
    {
        ov.ExtensionData ??= new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        // Remove any differently-cased duplicate key before writing canonical camelCase
        foreach (var existingKey in ov.ExtensionData.Keys.Where(k => string.Equals(k, camelKey, StringComparison.OrdinalIgnoreCase) && !string.Equals(k, camelKey, StringComparison.Ordinal)).ToList())
        {
            ov.ExtensionData.Remove(existingKey);
        }
        ov.ExtensionData[camelKey] = JsonSerializer.SerializeToElement(value);
    }

    private static double GetTimerPopupX(OverlaySettingsDto ov)
    {
        if (TryGetOverlayExtDouble(ov, "timerPopupX", out var x))
        {
            return x < 0 ? -1.0 : Math.Clamp(x, 0.0, 1920.0);
        }
        return -1.0;
    }

    private static double GetTimerPopupY(OverlaySettingsDto ov)
    {
        if (TryGetOverlayExtDouble(ov, "timerPopupY", out var y))
        {
            return Math.Clamp(y, 0.0, 1080.0);
        }
        return DefaultTimerPopupY;
    }

    private static double GetTimerPopupScale(OverlaySettingsDto ov)
    {
        if (TryGetOverlayExtDouble(ov, "timerPopupScale", out var sc) && sc > 0.0)
        {
            return Math.Round(Math.Clamp(sc, MinTimerPopupScale, MaxTimerPopupScale), 2);
        }
        return 1.0;
    }

    private static void SetTimerPopupX(OverlaySettingsDto ov, double x)
    {
        double clean = x < 0 ? -1.0 : Math.Round(Math.Clamp(x, 0.0, 1920.0), 1);
        SetOverlayExtDouble(ov, "timerPopupX", clean);
    }

    private static void SetTimerPopupY(OverlaySettingsDto ov, double y)
    {
        double clean = Math.Round(Math.Clamp(y, 0.0, 1080.0), 1);
        SetOverlayExtDouble(ov, "timerPopupY", clean);
    }

    private static void SetTimerPopupScale(OverlaySettingsDto ov, double scale)
    {
        double clean = Math.Round(Math.Clamp(scale, MinTimerPopupScale, MaxTimerPopupScale), 2);
        SetOverlayExtDouble(ov, "timerPopupScale", clean);
    }

    private static void CopyTimerPopupGeometry(OverlaySettingsDto source, OverlaySettingsDto target)
    {
        SetTimerPopupX(target, GetTimerPopupX(source));
        SetTimerPopupY(target, GetTimerPopupY(source));
        SetTimerPopupScale(target, GetTimerPopupScale(source));
    }

    private void EnsureTimerPopupEditPreviewCard()
    {
        string lang = (_settings.Language ?? "de").Trim().ToLowerInvariant();
        if (_timerPopupPreviewInitialized && string.Equals(_timerPopupPreviewLang, lang, StringComparison.Ordinal))
        {
            return;
        }

        bool isEn = lang.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        var sampleTimer = _timers.FirstOrDefault(t =>
            string.Equals(t.Category, "FieldBoss", StringComparison.OrdinalIgnoreCase)
            || string.Equals(t.Category, "WorldBoss", StringComparison.OrdinalIgnoreCase)
            || string.Equals(t.Category, "Boss", StringComparison.OrdinalIgnoreCase));

        string previewTitle = !string.IsNullOrWhiteSpace(sampleTimer?.Name)
            ? sampleTimer.Name
            : (isEn ? "Field Boss Spawn Preview" : "Feldboss Spawn-Vorschau");
        string previewZone = !string.IsNullOrWhiteSpace(sampleTimer?.Zone)
            ? sampleTimer.Zone
            : (isEn ? "Edit Mode · Drag & Scale" : "Edit-Modus · Ziehen & Skalieren");

        var previewEntry = BuildTimerPopupToastCard(
            cycleKey: "edit-preview",
            timerId: "edit-preview",
            title: previewTitle,
            zone: previewZone,
            serverName: _detectedCharacter?.ServerName ?? _settings.DefaultServer ?? "",
            kind: TimerPopupKind.FieldBoss,
            spawnUtc: DateTime.UtcNow.AddSeconds(165),
            leadSeconds: 180,
            stayAfterSpawnSeconds: 45,
            isTest: false);

        previewEntry.CountdownText.Text = "02:45";
        previewEntry.CountdownSubText.Text = isEn ? "SPAWN IN" : "SPAWNT IN";
        previewEntry.PhaseBadgeText.Text = isEn ? "FIELD BOSS · EDIT PREVIEW" : "FIELD BOSS · VORSCHAU";
        previewEntry.ProgressFillCol.Width = new GridLength(0.68, GridUnitType.Star);
        previewEntry.ProgressEmptyCol.Width = new GridLength(0.32, GridUnitType.Star);

        TimerPopupEditPreviewHost.Child = previewEntry.RootBorder;
        _timerPopupPreviewInitialized = true;
        _timerPopupPreviewLang = lang;
    }

    private (double ScaledWidth, double ScaledHeight) MeasureTimerPopupScaledSize(double scale)
    {
        double baseW = TimerPopupBodyFrame.ActualWidth > 120 ? TimerPopupBodyFrame.ActualWidth : DefaultTimerPopupBaseWidth;
        double headerH = !_isClickThrough ? 28.0 : 0.0;
        double bodyH = TimerPopupBodyFrame.ActualHeight > 40 ? TimerPopupBodyFrame.ActualHeight : DefaultTimerPopupBaseHeight;
        double baseH = bodyH + headerH;
        return (baseW * scale, baseH * scale);
    }

    private void PositionAndScaleTimerPopupContainer()
    {
        if (_isClosed) return;

        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        double scale = GetTimerPopupScale(ov);
        double logicalX = GetTimerPopupX(ov);
        double logicalY = GetTimerPopupY(ov);

        if (Math.Abs(TimerPopupScaleTransform.ScaleX - scale) >= 0.001)
        {
            TimerPopupScaleTransform.ScaleX = scale;
            TimerPopupScaleTransform.ScaleY = scale;
        }

        double canvasW = GetCanvasWidth();
        double canvasH = GetCanvasHeight();
        var (scaledW, scaledH) = MeasureTimerPopupScaledSize(scale);

        double targetX = logicalX < 0
            ? (canvasW - scaledW) / 2.0
            : LogicalToCanvasX((int)Math.Round(logicalX));
        double targetY = LogicalToCanvasY((int)Math.Round(logicalY));

        double maxX = Math.Max(6.0, canvasW - scaledW - 6.0);
        double maxY = Math.Max(6.0, canvasH - scaledH - 6.0);
        targetX = Math.Round(Math.Clamp(targetX, 6.0, maxX), 1);
        targetY = Math.Round(Math.Clamp(targetY, 6.0, maxY), 1);

        double curLeft = Canvas.GetLeft(TimerPopupContainer);
        double curTop = Canvas.GetTop(TimerPopupContainer);
        if (double.IsNaN(curLeft) || Math.Abs(curLeft - targetX) >= 0.5)
        {
            Canvas.SetLeft(TimerPopupContainer, targetX);
        }
        if (double.IsNaN(curTop) || Math.Abs(curTop - targetY) >= 0.5)
        {
            Canvas.SetTop(TimerPopupContainer, targetY);
        }

        int pct = (int)Math.Round(scale * 100);
        string posTag = logicalX < 0
            ? $"Auto · Y:{(int)Math.Round(logicalY)}"
            : $"{(int)Math.Round(logicalX)},{(int)Math.Round(logicalY)}";
        TimerPopupEditMetaText.Text = $"{pct}% · {posTag}";
    }

    private void SyncTimerPopupHostVisibility()
    {
        var ov = _settings.Overlay ?? new OverlaySettingsDto();
        bool isEditMode = !_isClickThrough;
        bool hasVisibleLivePopups = _activeTimerPopups.Any(p => p.IsTest || ov.TimerPopupEnabled);
        bool showEditPreview = isEditMode && ov.TimerPopupEnabled;
        bool allowed = !_isClosed
            && _initialRenderReady
            && !_isOverlayDisabledByUser
            && !_hiddenByGameFocus
            && ov.Enabled
            && Visibility == Visibility.Visible
            && OverlayCanvas.Visibility == Visibility.Visible
            && (hasVisibleLivePopups || showEditPreview);

        var targetContainerVis = allowed ? Visibility.Visible : Visibility.Collapsed;
        if (TimerPopupContainer.Visibility != targetContainerVis)
        {
            TimerPopupContainer.Visibility = targetContainerVis;
        }

        if (TimerPopupContainer.IsHitTestVisible != isEditMode)
        {
            TimerPopupContainer.IsHitTestVisible = isEditMode;
        }

        var editVis = (allowed && isEditMode) ? Visibility.Visible : Visibility.Collapsed;
        if (TimerPopupEditHeader.Visibility != editVis) TimerPopupEditHeader.Visibility = editVis;
        if (TimerPopupDashedFrame.Visibility != editVis) TimerPopupDashedFrame.Visibility = editVis;
        if (TimerPopupDragThumb.Visibility != editVis) TimerPopupDragThumb.Visibility = editVis;
        if (TimerPopupResizeThumb.Visibility != editVis) TimerPopupResizeThumb.Visibility = editVis;

        if (allowed)
        {
            bool hasLive = _activeTimerPopups.Count > 0;
            var liveVis = hasLive ? Visibility.Visible : Visibility.Collapsed;
            var previewVis = (!hasLive && isEditMode) ? Visibility.Visible : Visibility.Collapsed;

            if (previewVis == Visibility.Visible)
            {
                EnsureTimerPopupEditPreviewCard();
            }

            if (TimerPopupToastHost.Visibility != liveVis) TimerPopupToastHost.Visibility = liveVis;
            if (TimerPopupEditPreviewHost.Visibility != previewVis) TimerPopupEditPreviewHost.Visibility = previewVis;

            PositionAndScaleTimerPopupContainer();
        }
        else
        {
            if (TimerPopupToastHost.Visibility != Visibility.Collapsed) TimerPopupToastHost.Visibility = Visibility.Collapsed;
            if (TimerPopupEditPreviewHost.Visibility != Visibility.Collapsed) TimerPopupEditPreviewHost.Visibility = Visibility.Collapsed;
        }

        EnsureTimerPopupAnimTimerState();
    }

    private void ApplyTimerPopupScaleLive(double nextScale, bool persistImmediately)
    {
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        double clamped = Math.Round(Math.Clamp(nextScale, MinTimerPopupScale, MaxTimerPopupScale), 2);
        SetTimerPopupScale(ov, clamped);
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        _isUpdatingDrawerControls = true;
        try
        {
            TimerPopupScaleSlider.Value = clamped;
            TimerPopupScaleValueText.Text = $"{(int)Math.Round(clamped * 100)}%";
        }
        finally
        {
            _isUpdatingDrawerControls = false;
        }

        PositionAndScaleTimerPopupContainer();

        if (persistImmediately)
        {
            PersistTimerPopupSettingsImmediately();
        }
        else
        {
            ScheduleDebouncedSettingsSave();
        }
    }

    private void PersistTimerPopupSettingsImmediately()
    {
        if (_isClosed || !_hasSyncedSettingsFromServer)
        {
            return;
        }

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);

        var patchJson = JsonSerializer.Serialize(new
        {
            timerPopupEnabled = ov.TimerPopupEnabled,
            timerPopupLeadSeconds = ov.TimerPopupLeadSeconds,
            timerPopupStayAfterSpawnSeconds = ov.TimerPopupStayAfterSpawnSeconds,
            timerPopupFieldBosses = ov.TimerPopupFieldBosses,
            timerPopupWorldBosses = ov.TimerPopupWorldBosses,
            timerPopupEvents = ov.TimerPopupEvents,
            timerPopupX = GetTimerPopupX(ov),
            timerPopupY = GetTimerPopupY(ov),
            timerPopupScale = GetTimerPopupScale(ov)
        });
        string settingsJson = OverlayClient.SerializeSettingsSnapshot(_settings);
        string endpointUrl = $"{_client.BaseUrl}/api/overlay/settings";

        _ = Task.Run(async () =>
        {
            bool overlayOk = false;
            try
            {
                using var content = new StringContent(patchJson, Encoding.UTF8, "application/json");
                using var resp = await _overlaySettingsHttp.PutAsync(endpointUrl, content).ConfigureAwait(false);
                overlayOk = resp.IsSuccessStatusCode;
            }
            catch
            {
                overlayOk = false;
            }

            if (!overlayOk)
            {
                await _client.SaveSettingsJsonAsync(settingsJson).ConfigureAwait(false);
            }
        });
    }

    private void TimerPopupDragThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (_isClickThrough) return;
        _isDraggingTimerPopup = true;
        _timerPopupDragStartCanvasPt = Mouse.GetPosition(OverlayCanvas);
        double curLeft = Canvas.GetLeft(TimerPopupContainer);
        double curTop = Canvas.GetTop(TimerPopupContainer);
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        var (scaledW, _) = MeasureTimerPopupScaledSize(GetTimerPopupScale(ov));
        _timerPopupDragStartLeft = double.IsNaN(curLeft) ? Math.Max(6.0, (GetCanvasWidth() - scaledW) / 2.0) : curLeft;
        _timerPopupDragStartTop = double.IsNaN(curTop) ? LogicalToCanvasY((int)DefaultTimerPopupY) : curTop;
        Panel.SetZIndex(TimerPopupContainer, 95000);
    }

    private void TimerPopupDragThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (!_isDraggingTimerPopup || _isClickThrough) return;

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        double scale = GetTimerPopupScale(ov);
        var (scaledW, scaledH) = MeasureTimerPopupScaledSize(scale);
        var curPt = Mouse.GetPosition(OverlayCanvas);

        double rawLeft = _timerPopupDragStartLeft + (curPt.X - _timerPopupDragStartCanvasPt.X);
        double rawTop = _timerPopupDragStartTop + (curPt.Y - _timerPopupDragStartCanvasPt.Y);

        if (ov.SnapToGrid)
        {
            rawLeft = Math.Round(rawLeft / GridSnapSize) * GridSnapSize;
            rawTop = Math.Round(rawTop / GridSnapSize) * GridSnapSize;
        }

        double maxLeft = Math.Max(6.0, GetCanvasWidth() - scaledW - 6.0);
        double maxTop = Math.Max(6.0, GetCanvasHeight() - scaledH - 6.0);
        double clampedLeft = Math.Round(Math.Clamp(rawLeft, 6.0, maxLeft), 1);
        double clampedTop = Math.Round(Math.Clamp(rawTop, 6.0, maxTop), 1);

        Canvas.SetLeft(TimerPopupContainer, clampedLeft);
        Canvas.SetTop(TimerPopupContainer, clampedTop);

        int logicalX = CanvasToLogicalX(clampedLeft);
        int logicalY = CanvasToLogicalY(clampedTop);
        SetTimerPopupX(ov, logicalX);
        SetTimerPopupY(ov, logicalY);
        _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
        TimerPopupEditMetaText.Text = $"{(int)Math.Round(scale * 100)}% · {logicalX},{logicalY}";
    }

    private void TimerPopupDragThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (!_isDraggingTimerPopup) return;
        _isDraggingTimerPopup = false;
        PersistTimerPopupSettingsImmediately();
    }

    private void TimerPopupResizeThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (_isClickThrough) return;
        _isResizingTimerPopup = true;
        _timerPopupResizeStartCanvasPt = Mouse.GetPosition(OverlayCanvas);
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        _timerPopupResizeStartScale = GetTimerPopupScale(ov);
    }

    private void TimerPopupResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (!_isResizingTimerPopup || _isClickThrough) return;

        var curPt = Mouse.GetPosition(OverlayCanvas);
        double dx = curPt.X - _timerPopupResizeStartCanvasPt.X;
        double dy = curPt.Y - _timerPopupResizeStartCanvasPt.Y;
        double scaleDelta = ((dx / DefaultTimerPopupBaseWidth) * 0.72) + ((dy / Math.Max(80.0, DefaultTimerPopupBaseHeight * 1.4)) * 0.28);
        double nextScale = Math.Round(Math.Clamp(_timerPopupResizeStartScale + scaleDelta, MinTimerPopupScale, MaxTimerPopupScale), 2);
        ApplyTimerPopupScaleLive(nextScale, persistImmediately: false);
    }

    private void TimerPopupResizeThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (!_isResizingTimerPopup) return;
        _isResizingTimerPopup = false;
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        double snapped = Math.Round(GetTimerPopupScale(ov) * 20.0) / 20.0;
        ApplyTimerPopupScaleLive(snapped, persistImmediately: true);
    }

    private void TimerPopupContainer_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_isClickThrough) return;
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        double step = e.Delta > 0 ? 0.05 : -0.05;
        ApplyTimerPopupScaleLive(GetTimerPopupScale(ov) + step, persistImmediately: true);
        e.Handled = true;
    }

    private void TimerPopupScaleDown_Click(object sender, RoutedEventArgs e)
    {
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ApplyTimerPopupScaleLive(GetTimerPopupScale(ov) - 0.05, persistImmediately: true);
    }

    private void TimerPopupScaleUp_Click(object sender, RoutedEventArgs e)
    {
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        ApplyTimerPopupScaleLive(GetTimerPopupScale(ov) + 0.05, persistImmediately: true);
    }

    private void TimerPopupScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUpdatingDrawerControls || !IsLoaded) return;
        ApplyTimerPopupScaleLive(e.NewValue, persistImmediately: true);
    }

    private void TimerPopupResetPosButton_Click(object sender, RoutedEventArgs e)
    {
        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        SetTimerPopupX(ov, -1.0);
        SetTimerPopupY(ov, DefaultTimerPopupY);
        ApplyTimerPopupScaleLive(1.0, persistImmediately: true);
    }

    private void TimerPopupGearButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isClickThrough) return;
        if (string.Equals(_inlinePopoverWidgetId, "__timer-popup__", StringComparison.OrdinalIgnoreCase))
        {
            CloseInlineWidgetPopover();
            return;
        }
        OpenTimerPopupInlinePopover();
    }

    private void OpenTimerPopupInlinePopover()
    {
        CloseInlineWidgetPopover();
        if (_isClickThrough) return;

        var ov = _settings.Overlay ?? (_settings.Overlay = new OverlaySettingsDto());
        bool isEn = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase);

        var rootStack = new StackPanel();

        // Header
        var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var closeBtn = new Button
        {
            Style = (Style)FindResource("CloseButtonStyle"),
            Content = "×",
            Width = 20,
            Height = 20,
            FontSize = 12,
            ToolTip = "Close"
        };
        closeBtn.Click += (_, _) => CloseInlineWidgetPopover();
        DockPanel.SetDock(closeBtn, Dock.Right);
        hdr.Children.Add(closeBtn);

        var resetBtn = new Button
        {
            Style = (Style)FindResource("IconButtonStyle"),
            Content = "⌖ Auto",
            FontSize = 9.5,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 4, 0),
            ToolTip = isEn ? "Reset to Top-Center & 100%" : "Auf Top-Center & 100% zurücksetzen"
        };
        resetBtn.Click += (_, _) =>
        {
            SetTimerPopupX(ov, -1.0);
            SetTimerPopupY(ov, DefaultTimerPopupY);
            ApplyTimerPopupScaleLive(1.0, persistImmediately: true);
            OpenTimerPopupInlinePopover();
        };
        DockPanel.SetDock(resetBtn, Dock.Right);
        hdr.Children.Add(resetBtn);

        hdr.Children.Add(new TextBlock
        {
            Text = "🔔 Timer Spawn Pop-up",
            Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });
        rootStack.Children.Add(hdr);

        // Scale Slider (65% - 185%)
        double curScale = GetTimerPopupScale(ov);
        var scaleRow = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var scaleValText = new TextBlock
        {
            Text = $"{(int)Math.Round(curScale * 100)}%",
            Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
            FontFamily = MonoFont,
            FontSize = 10,
            FontWeight = FontWeights.Bold
        };
        DockPanel.SetDock(scaleValText, Dock.Right);
        scaleRow.Children.Add(scaleValText);
        scaleRow.Children.Add(new TextBlock
        {
            Text = isEn ? "Pop-up Scale (65%–185%)" : "Pop-up Größe (65%–185%)",
            Foreground = GetFrozenBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold
        });
        rootStack.Children.Add(scaleRow);

        var scaleSlider = new Slider
        {
            Style = (Style)FindResource("DarkSliderStyle"),
            Minimum = MinTimerPopupScale,
            Maximum = MaxTimerPopupScale,
            TickFrequency = 0.05,
            IsSnapToTickEnabled = true,
            Value = curScale,
            Margin = new Thickness(0, 0, 0, 6)
        };
        scaleSlider.ValueChanged += (_, args) =>
        {
            double nextSc = Math.Round(Math.Clamp(args.NewValue, MinTimerPopupScale, MaxTimerPopupScale), 2);
            scaleValText.Text = $"{(int)Math.Round(nextSc * 100)}%";
            ApplyTimerPopupScaleLive(nextSc, persistImmediately: true);
        };
        rootStack.Children.Add(scaleSlider);

        void ApplyPopupOpt()
        {
            _localEditGraceUntilUtc = DateTime.UtcNow.AddSeconds(3);
            SyncDrawerControlsFromSettings();
            UpdateTimerPopupsTick();
            PersistTimerPopupSettingsImmediately();
        }

        CheckBox MakeOptCheck(string label, bool initial, Action<bool> setter)
        {
            var cb = new CheckBox
            {
                Content = label,
                IsChecked = initial,
                Foreground = GetFrozenBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 10,
                Margin = new Thickness(0, 2, 0, 2)
            };
            cb.Checked += (_, _) => { setter(true); ApplyPopupOpt(); };
            cb.Unchecked += (_, _) => { setter(false); ApplyPopupOpt(); };
            return cb;
        }

        rootStack.Children.Add(MakeOptCheck(isEn ? "Enable Spawn Pop-ups" : "Spawn Pop-ups aktiv", ov.TimerPopupEnabled, v => ov.TimerPopupEnabled = v));
        rootStack.Children.Add(MakeOptCheck("Field Bosses", ov.TimerPopupFieldBosses, v => ov.TimerPopupFieldBosses = v));
        rootStack.Children.Add(MakeOptCheck("World Bosses", ov.TimerPopupWorldBosses, v => ov.TimerPopupWorldBosses = v));
        rootStack.Children.Add(MakeOptCheck("Events", ov.TimerPopupEvents, v => ov.TimerPopupEvents = v));

        var testBtn = new Button
        {
            Style = (Style)FindResource("DoneButtonStyle"),
            Background = GetFrozenBrush(Color.FromRgb(0xD9, 0x77, 0x06)),
            BorderBrush = GetFrozenBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
            Content = "🔔 Test Spawn Popup",
            FontSize = 10,
            Padding = new Thickness(8, 4.5, 8, 4.5),
            Margin = new Thickness(0, 7, 0, 0)
        };
        testBtn.Click += (_, _) => TriggerTestSpawnPopup();
        rootStack.Children.Add(testBtn);

        var popBorder = new Border
        {
            Width = 236,
            Background = GetFrozenBrush(Color.FromArgb(0xF6, 0x0A, 0x0F, 0x1D)),
            BorderBrush = GetFrozenBrush(Color.FromArgb(0xCC, 0xF5, 0x9E, 0x0B)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 9, 10, 9),
            Child = rootStack
        };

        double hostLeft = Canvas.GetLeft(TimerPopupContainer);
        double hostTop = Canvas.GetTop(TimerPopupContainer);
        var (scaledW, scaledH) = MeasureTimerPopupScaledSize(curScale);
        if (double.IsNaN(hostLeft)) hostLeft = 770;
        if (double.IsNaN(hostTop)) hostTop = 24;

        double canvasW = GetCanvasWidth();
        double canvasH = GetCanvasHeight();
        double popLeft = hostLeft + scaledW + 10;
        if (popLeft + 244 > canvasW) popLeft = Math.Max(8, hostLeft - 246);
        double popTop = Math.Clamp(hostTop, 8, Math.Max(8, canvasH - 250));

        Canvas.SetLeft(popBorder, popLeft);
        Canvas.SetTop(popBorder, popTop);
        Panel.SetZIndex(popBorder, 99990);

        OverlayCanvas.Children.Add(popBorder);
        _inlineWidgetPopover = popBorder;
        _inlinePopoverWidgetId = "__timer-popup__";
    }
}
