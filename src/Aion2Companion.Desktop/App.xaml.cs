using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Aion2Companion.Server;
using Aion2Companion.Server.Models;
using Aion2Companion.Server.Services;
using Microsoft.Extensions.DependencyInjection;
using DrawingColor = System.Drawing.Color;
using DrawingFont = System.Drawing.Font;
using DrawingFontStyle = System.Drawing.FontStyle;
using DrawingIcon = System.Drawing.Icon;
using OverlayWindow = Aion2Companion.Overlay.MainWindow;
using WinForms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;

namespace Aion2Companion.Desktop;

public partial class App : WpfApplication
{
    private const string SingleInstanceMutexName = @"Global\AetherLog_Aion2Companion_SingleInstance";
    private const string ActivateEventName = @"Global\AetherLog_Aion2Companion_ActivateEvent";
    private const int DefaultPreferredPort = 5219;

    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWaitHandle;

    private AetherLogHostHandle? _serverHost;
    private CancellationTokenSource? _serverCts;
    private DesktopWindow? _desktopWindow;
    private OverlayWindow? _overlayWindow;

    private WinForms.NotifyIcon? _trayIcon;
    private DrawingIcon? _trayDrawingIcon;
    private DrawingFont? _trayMenuFont;
    private DrawingFont? _trayMenuBoldFont;
    private WinForms.ToolStripMenuItem? _openMenuItem;
    private WinForms.ToolStripMenuItem? _overlayEditMenuItem;
    private WinForms.ToolStripMenuItem? _overlayVisibilityMenuItem;
    private WinForms.ToolStripMenuItem? _overlayLockMenuItem;

    private string _lastServerCommand = "";
    private long _lastServerCommandTickMs;
    private int _isShuttingDown;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) => args.SetObserved();

        // 1. Single-instance guard: supports --wait-mutex handoff during UAC elevation restart
        bool waitMutex = e.Args.Any(a => string.Equals(a, "--wait-mutex", StringComparison.OrdinalIgnoreCase));
        if (!TryAcquireSingleInstanceMutex(waitMutex))
        {
            SignalExistingInstance();
            Shutdown(0);
            return;
        }

        // If handed off from a non-elevated instance, briefly wait for port 5219 to finish closing
        if (waitMutex)
        {
            await WaitForPortReleaseAsync(DefaultPreferredPort, TimeSpan.FromSeconds(3));
        }

        RegisterActivationListener();

        // 2. Start in-process ASP.NET Core backend server (auto-fallback port if 5219 is busy)
        try
        {
            await StartEmbeddedServerAsync(e.Args);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"AetherLog konnte den lokalen Server nicht starten:\n\n{ex.Message}",
                "AetherLog — Startfehler",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            await ShutdownAppAsync();
            return;
        }

        // 3. Wire in-process overlay command handler (0ms dispatch to WPF OverlayWindow)
        AetherLogServerHost.DesktopOverlayCommandHandler = HandleOverlayCommandFromServer;
        if (_serverHost is not null)
        {
            _serverHost.Store.SettingsChanged += OnServerSettingsChanged;
        }

        // 4. Create unified Windows System Tray icon & dark context menu
        InitializeSystemTray();

        // 5. Start the ONE borderless transparent game-attached HUD in background Play Mode
        //    (ClickThrough = true, ShowInTaskbar = false, ShowActivated = false — zero extra window/taskbar clutter)
        StartOverlayInPlayMode();

        // 6. Open native Desktop Window (respect --silent-update-relaunch / --background so we NEVER steal focus from a game!)
        bool silentRelaunch = e.Args.Any(a =>
            string.Equals(a, "--silent-update-relaunch", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase));

        _desktopWindow = new DesktopWindow(_serverHost!.BaseUrl, HandleWebMessageCommand);
        MainWindow = _desktopWindow;
        _desktopWindow.Closed += OnDesktopWindowClosed;
        _desktopWindow.IsVisibleChanged += OnDesktopVisibilityOrStateChanged;
        _desktopWindow.StateChanged += OnDesktopVisibilityOrStateChanged;
        if (silentRelaunch)
        {
            // Never activate or jump in front of Aion 2 / active foreground window on silent auto-update relaunch
            _desktopWindow.ShowActivated = false;
            _desktopWindow.WindowState = WindowState.Minimized;
        }
        _desktopWindow.Show();

        UpdateTrayMenuState();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Keep desktop & overlay session resilient against transient UI glitches
        e.Handled = true;
    }

    private bool TryAcquireSingleInstanceMutex(bool waitForHandoff)
    {
        try
        {
            _singleInstanceMutex = new Mutex(initiallyOwned: false, SingleInstanceMutexName);
            bool acquired = _singleInstanceMutex.WaitOne(
                waitForHandoff ? TimeSpan.FromSeconds(8) : TimeSpan.Zero,
                exitContext: false);

            if (acquired)
            {
                _ownsSingleInstanceMutex = true;
                return true;
            }
        }
        catch (AbandonedMutexException)
        {
            // Previous owner exited abruptly; we now own the mutex cleanly
            _ownsSingleInstanceMutex = true;
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            // An elevated instance already owns the Global mutex
        }
        catch
        {
            // Fall through to cleanup
        }

        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;
        _ownsSingleInstanceMutex = false;
        return false;
    }

    private static async Task WaitForPortReleaseAsync(int port, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (IsTcpPortAvailable(port))
            {
                return;
            }

            await Task.Delay(100);
        }
    }

    private static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private void RegisterActivationListener()
    {
        try
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            _activateWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _activateEvent,
                (_, _) => Dispatcher.BeginInvoke(ShowAndFocusDesktopWindow),
                state: null,
                millisecondsTimeOutInterval: Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch
        {
            // Non-fatal if named event cannot be registered
        }
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var existingEvent = EventWaitHandle.OpenExisting(ActivateEventName);
            existingEvent.Set();
        }
        catch
        {
            // Existing instance might still be starting up
        }
    }

    private async Task StartEmbeddedServerAsync(string[] args)
    {
        _serverCts = new CancellationTokenSource();

        int chosenPort = IsTcpPortAvailable(DefaultPreferredPort)
            ? DefaultPreferredPort
            : GetEphemeralFreePort();

        try
        {
            _serverHost = AetherLogServerHost.CreateApp(
                args,
                contentRoot: AppContext.BaseDirectory,
                preferredPort: chosenPort);

            await _serverHost.App.StartAsync(_serverCts.Token);
        }
        catch when (chosenPort == DefaultPreferredPort)
        {
            // Port 5219 raced and became occupied; retry seamlessly on a free ephemeral port
            if (_serverHost is not null)
            {
                await _serverHost.App.DisposeAsync();
                _serverHost = null;
            }

            int fallbackPort = GetEphemeralFreePort();
            _serverHost = AetherLogServerHost.CreateApp(
                args,
                contentRoot: AppContext.BaseDirectory,
                preferredPort: fallbackPort);

            await _serverHost.App.StartAsync(_serverCts.Token);
        }
    }

    private static bool IsTcpPortAvailable(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static int GetEphemeralFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private void InitializeSystemTray()
    {
        _trayDrawingIcon = AppIconFactory.CreateTrayIcon(32);
        _trayMenuFont = new DrawingFont("Segoe UI", 9.5f, DrawingFontStyle.Regular);
        _trayMenuBoldFont = new DrawingFont("Segoe UI", 9.5f, DrawingFontStyle.Bold);

        var menu = new WinForms.ContextMenuStrip
        {
            Renderer = new DarkTrayMenuRenderer(),
            ShowImageMargin = false,
            BackColor = DrawingColor.FromArgb(0x11, 0x15, 0x28),
            ForeColor = DrawingColor.FromArgb(0xE2, 0xE8, 0xF0),
            Font = _trayMenuFont
        };

        _openMenuItem = new WinForms.ToolStripMenuItem("Hide AetherLog")
        {
            Font = _trayMenuBoldFont
        };
        _openMenuItem.Click += (_, _) => Dispatcher.BeginInvoke(ToggleDesktopWindowVisibility);

        _overlayEditMenuItem = new WinForms.ToolStripMenuItem("Overlay Edit Mode (Alt+E)");
        _overlayEditMenuItem.Click += (_, _) => Dispatcher.BeginInvoke(ToggleOverlayEditMode);

        _overlayVisibilityMenuItem = new WinForms.ToolStripMenuItem("Hide Overlay (Ctrl+Shift+O)");
        _overlayVisibilityMenuItem.Click += (_, _) => Dispatcher.BeginInvoke(ToggleOverlayVisibility);

        _overlayLockMenuItem = new WinForms.ToolStripMenuItem("Unlock Overlay");
        _overlayLockMenuItem.Click += (_, _) => Dispatcher.BeginInvoke(ToggleOverlayLockFromTray);

        var exitItem = new WinForms.ToolStripMenuItem("Quit");
        exitItem.Click += (_, _) => Dispatcher.BeginInvoke(() => _ = ShutdownAppAsync());

        menu.Items.Add(_openMenuItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_overlayEditMenuItem);
        menu.Items.Add(_overlayVisibilityMenuItem);
        menu.Items.Add(_overlayLockMenuItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = _trayDrawingIcon,
            Text = AetherLogServerHost.IsAdminEdition
                ? $"AetherLog Admin v{AetherLogServerHost.AppVersion} — Aion 2 Companion"
                : $"AetherLog v{AetherLogServerHost.AppVersion} — Aion 2 Companion",
            ContextMenuStrip = menu,
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(ShowAndFocusDesktopWindow);
    }

    private void ToggleDesktopWindowVisibility()
    {
        if (_desktopWindow is null)
        {
            return;
        }

        if (_desktopWindow.IsVisible && _desktopWindow.WindowState != WindowState.Minimized)
        {
            MinimizeDesktopToTray();
        }
        else
        {
            ShowAndFocusDesktopWindow();
        }
    }

    private void OnDesktopVisibilityOrStateChanged(object? sender, EventArgs e)
    {
        UpdateTrayMenuState();
    }

    private void OnDesktopVisibilityOrStateChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        UpdateTrayMenuState();
    }

    private void ShowAndFocusDesktopWindow()
    {
        if (_desktopWindow is null)
        {
            return;
        }

        _desktopWindow.RestoreAndFocus();
        UpdateTrayMenuState();
    }

    private void MinimizeDesktopToTray()
    {
        _desktopWindow?.MinimizeToTray();
        UpdateTrayMenuState();
    }

    private void HandleWebMessageCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        if (string.Equals(command, "minimize-to-tray", StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.BeginInvoke(MinimizeDesktopToTray);
            return;
        }

        if (string.Equals(command, "focus-window", StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.BeginInvoke(ShowAndFocusDesktopWindow);
            return;
        }

        // Deduplicate WebView2 echoes of overlay commands that were ALREADY executed via REST
        // (/api/overlay/command -> HandleOverlayCommandFromServer) milliseconds earlier!
        string family = GetOverlayCommandFamily(command);
        if (!string.IsNullOrEmpty(family))
        {
            long elapsed = Environment.TickCount64 - Volatile.Read(ref _lastServerCommandTickMs);
            if (elapsed is >= 0 and < 750 && string.Equals(_lastServerCommand, family, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        HandleOverlayCommandCore(command, fromServerRest: false);
    }

    private void HandleOverlayCommandFromServer(string command)
    {
        HandleOverlayCommandCore(command, fromServerRest: true);
    }

    private static string GetOverlayCommandFamily(string command)
    {
        var cmd = command.Trim().ToLowerInvariant();
        if (cmd is "edit-mode" or "toggle-edit") return "edit";
        if (cmd is "toggle-visibility" or "show" or "hide" or "launch" || cmd.StartsWith("set-enabled:", StringComparison.Ordinal)) return "visibility";
        if (cmd is "toggle-lock" or "lock" or "unlock" || cmd.StartsWith("set-lock:", StringComparison.Ordinal)) return "lock";
        if (cmd == "reset-position") return "reset-position";
        return "";
    }

    private void HandleOverlayCommandCore(string command, bool fromServerRest)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        if (fromServerRest)
        {
            string family = GetOverlayCommandFamily(command);
            if (!string.IsNullOrEmpty(family))
            {
                _lastServerCommand = family;
                Volatile.Write(ref _lastServerCommandTickMs, Environment.TickCount64);
            }
        }

        Dispatcher.BeginInvoke(() =>
        {
            var cmd = command.Trim();

            if (cmd.Equals("shutdown", StringComparison.OrdinalIgnoreCase))
            {
                _ = ShutdownAppAsync();
                return;
            }

            if (cmd.Equals("elevate", StringComparison.OrdinalIgnoreCase))
            {
                _ = RestartElevatedAsync();
                return;
            }

            if (cmd.Equals("launch", StringComparison.OrdinalIgnoreCase)
                || cmd.Equals("show", StringComparison.OrdinalIgnoreCase))
            {
                LaunchOrShowOverlay();
                return;
            }

            if (cmd.Equals("hide", StringComparison.OrdinalIgnoreCase))
            {
                SetOverlayEnabled(false);
                return;
            }

            if (cmd.StartsWith("set-enabled:", StringComparison.OrdinalIgnoreCase))
            {
                var arg = cmd["set-enabled:".Length..].Trim();
                if (bool.TryParse(arg, out bool enabledVal))
                {
                    SetOverlayEnabled(enabledVal);
                }
                return;
            }

            if (cmd.Equals("toggle-edit", StringComparison.OrdinalIgnoreCase)
                || cmd.Equals("edit-mode", StringComparison.OrdinalIgnoreCase))
            {
                ToggleOverlayEditMode();
                return;
            }

            if (cmd.Equals("toggle-visibility", StringComparison.OrdinalIgnoreCase))
            {
                ToggleOverlayVisibility();
                return;
            }

            if (cmd.Equals("reset-position", StringComparison.OrdinalIgnoreCase))
            {
                ResetOverlayPosition();
                return;
            }

            if (cmd.Equals("lock", StringComparison.OrdinalIgnoreCase))
            {
                ApplyOverlayLock(true);
                return;
            }

            if (cmd.Equals("unlock", StringComparison.OrdinalIgnoreCase))
            {
                ApplyOverlayLock(false);
                return;
            }

            if (cmd.Equals("toggle-lock", StringComparison.OrdinalIgnoreCase))
            {
                // Backend REST endpoint already flipped & saved ClickThrough in ConfigStore;
                // sync the in-process overlay immediately to that authoritative value so we never double-flip.
                bool targetLocked = _serverHost?.Store.GetSettings().Overlay.ClickThrough
                    ?? !(_overlayWindow?.IsClickThrough ?? true);
                ApplyOverlayLock(targetLocked);
                return;
            }

            if (cmd.StartsWith("set-lock:", StringComparison.OrdinalIgnoreCase))
            {
                var arg = cmd["set-lock:".Length..].Trim();
                if (bool.TryParse(arg, out bool enabled))
                {
                    ApplyOverlayLock(enabled);
                }
            }
        });
    }

    private async Task RestartElevatedAsync()
    {
        if (IsRunningAsAdministrator())
        {
            ShowAndFocusDesktopWindow();
            return;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "--wait-mutex",
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true,
                Verb = "runas"
            };

            using var elevatedProc = Process.Start(psi);
            if (elevatedProc is null)
            {
                return;
            }
        }
        catch
        {
            // User cancelled the UAC prompt or elevation failed; keep current instance running
            return;
        }

        // Elevated instance started with --wait-mutex; shut down cleanly so it acquires the mutex & port 5219
        await ShutdownAppAsync();
    }

    private void StartOverlayInPlayMode()
    {
        bool overlayEnabled = true;
        if (_serverHost is not null)
        {
            var settings = _serverHost.Store.GetSettings();
            overlayEnabled = settings.Overlay.Enabled;
            if (!settings.Overlay.ClickThrough)
            {
                settings.Overlay.ClickThrough = true;
                _serverHost.Store.SaveSettings(settings);
            }
        }

        var overlay = EnsureOverlayWindow(showImmediately: overlayEnabled);
        if (!overlayEnabled)
        {
            // Ensure HWND is created so global hotkeys (Ctrl+Shift+O, Alt+E, Ctrl+Shift+L) remain active even while hidden
            _ = new WindowInteropHelper(overlay).EnsureHandle();
            if (overlay.IsOverlayEnabled || overlay.IsVisible)
            {
                overlay.SetOverlayEnabledExternal(false, persist: false);
            }
        }

        // OverlayWindow initializes in Play Mode (IsClickThrough == true); skip redundant startup call that would cause extra Win32/persist churn
        if (!overlay.IsClickThrough)
        {
            overlay.SetClickThroughExternal(true);
        }

        UpdateTrayMenuState();
    }

    private OverlayWindow EnsureOverlayWindow(bool showImmediately)
    {
        if (_overlayWindow is null)
        {
            _overlayWindow = new OverlayWindow(_serverHost?.BaseUrl, enableStandaloneTray: false)
            {
                ShowInTaskbar = false,
                ShowActivated = false
            };
            _overlayWindow.ClickThroughChanged += OnOverlayClickThroughChanged;
            _overlayWindow.OverlayEnabledChanged += OnOverlayEnabledChanged;
            _overlayWindow.GameFocusHiddenChanged += OnOverlayGameFocusHiddenChanged;
            _overlayWindow.IsVisibleChanged += OnOverlayVisibilityChanged;
            _overlayWindow.Closed += OnOverlayWindowClosed;
        }
        else if (_overlayWindow.ShowInTaskbar)
        {
            _overlayWindow.ShowInTaskbar = false;
        }

        if (showImmediately && _overlayWindow.Visibility != Visibility.Visible)
        {
            _overlayWindow.Show();
        }

        return _overlayWindow;
    }

    private void LaunchOrShowOverlay()
    {
        SetOverlayEnabled(true);
    }

    private void SetOverlayEnabled(bool enabled)
    {
        if (enabled)
        {
            var overlay = EnsureOverlayWindow(showImmediately: true);
            if (!overlay.IsOverlayEnabled)
            {
                overlay.SetOverlayEnabledExternal(true, persist: false);
            }
        }
        else if (_overlayWindow is not null)
        {
            if (_overlayWindow.IsOverlayEnabled)
            {
                _overlayWindow.SetOverlayEnabledExternal(false, persist: false);
            }
        }

        if (_serverHost is not null)
        {
            var settings = _serverHost.Store.GetSettings();
            if (settings.Overlay.Enabled != enabled)
            {
                settings.Overlay.Enabled = enabled;
                _serverHost.Store.SaveSettings(settings);
            }
        }

        UpdateTrayMenuState();
    }

    private void ToggleOverlayEditMode()
    {
        var overlay = EnsureOverlayWindow(showImmediately: true);
        if (!overlay.IsOverlayEnabled)
        {
            overlay.SetOverlayEnabledExternal(true, persist: false);
        }

        if (_serverHost is not null)
        {
            var settings = _serverHost.Store.GetSettings();
            if (!settings.Overlay.Enabled)
            {
                settings.Overlay.Enabled = true;
                _serverHost.Store.SaveSettings(settings);
            }
        }

        overlay.ToggleControlsDrawerExternal();
        UpdateTrayMenuState();
    }

    private void ToggleOverlayVisibility()
    {
        bool currentlyEnabled = _overlayWindow is not null
            ? _overlayWindow.IsOverlayEnabled
            : (_serverHost?.Store.GetSettings().Overlay.Enabled ?? false);
        SetOverlayEnabled(!currentlyEnabled);
    }

    private void ToggleOverlayLockFromTray()
    {
        var overlay = EnsureOverlayWindow(showImmediately: false);
        bool nextLocked = !overlay.IsClickThrough;
        if (!nextLocked)
        {
            SetOverlayEnabled(true);
        }

        if (_serverHost is not null)
        {
            var settings = _serverHost.Store.GetSettings();
            if (settings.Overlay.ClickThrough != nextLocked)
            {
                settings.Overlay.ClickThrough = nextLocked;
                _serverHost.Store.SaveSettings(settings);
            }
        }

        overlay.SetClickThroughExternal(nextLocked);
        UpdateTrayMenuState();
    }

    private void ApplyOverlayLock(bool enabled)
    {
        if (!enabled)
        {
            SetOverlayEnabled(true);
        }

        var overlay = _overlayWindow ?? (!enabled ? EnsureOverlayWindow(showImmediately: true) : null);
        if (overlay is null)
        {
            UpdateTrayMenuState();
            return;
        }

        if (overlay.IsClickThrough != enabled)
        {
            overlay.SetClickThroughExternal(enabled);
        }

        UpdateTrayMenuState();
    }

    private void ResetOverlayPosition()
    {
        SetOverlayEnabled(true);
        var overlay = EnsureOverlayWindow(showImmediately: true);
        overlay.ResetPositionExternal();
        UpdateTrayMenuState();
    }

    private void OnOverlayClickThroughChanged(bool isClickThrough)
    {
        Dispatcher.BeginInvoke(UpdateTrayMenuState);
    }

    private void OnOverlayEnabledChanged(bool enabled)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_serverHost is not null)
            {
                var settings = _serverHost.Store.GetSettings();
                if (settings.Overlay.Enabled != enabled)
                {
                    settings.Overlay.Enabled = enabled;
                    _serverHost.Store.SaveSettings(settings);
                }
            }

            UpdateTrayMenuState();
        });
    }

    private void OnServerSettingsChanged(UserSettings updated)
    {
        if (Volatile.Read(ref _isShuttingDown) != 0 || updated?.Overlay is null)
        {
            return;
        }

        bool targetEnabled = updated.Overlay.Enabled;
        bool targetOnlyInGame = updated.Overlay.OnlyShowInGame;
        Dispatcher.BeginInvoke(() =>
        {
            if (Volatile.Read(ref _isShuttingDown) != 0)
            {
                return;
            }

            if (_overlayWindow is not null)
            {
                // Only touch the overlay window when Enabled or OnlyShowInGame actually transitioned — never poke it on widget drag/resize/settings saves
                bool changedAny = false;
                if (_overlayWindow.IsOverlayEnabled != targetEnabled)
                {
                    _overlayWindow.SetOverlayEnabledExternal(targetEnabled, persist: false);
                    changedAny = true;
                }

                if (_overlayWindow.OnlyShowInGameEnabled != targetOnlyInGame)
                {
                    _overlayWindow.SetOnlyShowInGameExternal(targetOnlyInGame);
                    changedAny = true;
                }

                if (changedAny)
                {
                    UpdateTrayMenuState();
                }
            }
            else if (targetEnabled)
            {
                var overlay = EnsureOverlayWindow(showImmediately: true);
                if (!overlay.IsOverlayEnabled)
                {
                    overlay.SetOverlayEnabledExternal(true, persist: false);
                }
                if (overlay.OnlyShowInGameEnabled != targetOnlyInGame)
                {
                    overlay.SetOnlyShowInGameExternal(targetOnlyInGame);
                }
                UpdateTrayMenuState();
            }
        });
    }

    private void OnOverlayGameFocusHiddenChanged(bool hiddenByGameFocus)
    {
        Dispatcher.BeginInvoke(UpdateTrayMenuState);
    }

    private void OnOverlayVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Never treat temporary Game-Only Alt-Tab hide as user disabling the overlay
        Dispatcher.BeginInvoke(UpdateTrayMenuState);
    }

    private void OnOverlayWindowClosed(object? sender, EventArgs e)
    {
        if (_overlayWindow is not null)
        {
            _overlayWindow.ClickThroughChanged -= OnOverlayClickThroughChanged;
            _overlayWindow.OverlayEnabledChanged -= OnOverlayEnabledChanged;
            _overlayWindow.GameFocusHiddenChanged -= OnOverlayGameFocusHiddenChanged;
            _overlayWindow.IsVisibleChanged -= OnOverlayVisibilityChanged;
            _overlayWindow.Closed -= OnOverlayWindowClosed;
            _overlayWindow = null;
        }

        UpdateTrayMenuState();
    }

    private void UpdateTrayMenuState()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(UpdateTrayMenuState);
            return;
        }

        if (_trayIcon is null)
        {
            return;
        }

        bool desktopVisible = _desktopWindow?.IsVisible == true
            && _desktopWindow.WindowState != WindowState.Minimized;
        bool overlayEnabled = _overlayWindow is not null
            ? _overlayWindow.IsOverlayEnabled
            : (_serverHost?.Store.GetSettings().Overlay.Enabled ?? false);
        bool hiddenByGameFocus = _overlayWindow?.IsHiddenByGameFocus == true;
        bool isLocked = _overlayWindow?.IsClickThrough
            ?? _serverHost?.Store.GetSettings().Overlay.ClickThrough
            ?? true;

        if (_openMenuItem is not null)
        {
            _openMenuItem.Text = desktopVisible ? "Hide AetherLog" : "Show AetherLog";
        }

        if (_overlayEditMenuItem is not null)
        {
            _overlayEditMenuItem.Checked = overlayEnabled && (_overlayWindow?.IsEditModeOpen == true);
        }

        if (_overlayVisibilityMenuItem is not null)
        {
            _overlayVisibilityMenuItem.Text = overlayEnabled
                ? (hiddenByGameFocus
                    ? "Hide Overlay (Auto-Hidden · Waiting for Aion 2)"
                    : "Hide Overlay (Ctrl+Shift+O)")
                : "Show Overlay (Ctrl+Shift+O)";
            _overlayVisibilityMenuItem.Checked = overlayEnabled;
        }

        if (_overlayLockMenuItem is not null)
        {
            _overlayLockMenuItem.Text = isLocked
                ? "Unlock Overlay"
                : "Lock Overlay";
            _overlayLockMenuItem.Checked = isLocked;
        }
    }

    private async void OnDesktopWindowClosed(object? sender, EventArgs e)
    {
        await ShutdownAppAsync();
    }

    private async Task ShutdownAppAsync()
    {
        if (Interlocked.Exchange(ref _isShuttingDown, 1) != 0)
        {
            return;
        }

        try
        {
            AetherLogServerHost.DesktopOverlayCommandHandler = null;

            if (_serverHost is not null)
            {
                _serverHost.Store.SettingsChanged -= OnServerSettingsChanged;
            }

            if (_overlayWindow is not null)
            {
                var overlay = _overlayWindow;
                _overlayWindow = null;
                overlay.ClickThroughChanged -= OnOverlayClickThroughChanged;
                overlay.OverlayEnabledChanged -= OnOverlayEnabledChanged;
                overlay.GameFocusHiddenChanged -= OnOverlayGameFocusHiddenChanged;
                overlay.IsVisibleChanged -= OnOverlayVisibilityChanged;
                overlay.Closed -= OnOverlayWindowClosed;
                try { overlay.Close(); } catch { }
            }

            if (_desktopWindow is not null)
            {
                var window = _desktopWindow;
                _desktopWindow = null;
                window.Closed -= OnDesktopWindowClosed;
                window.IsVisibleChanged -= OnDesktopVisibilityOrStateChanged;
                window.StateChanged -= OnDesktopVisibilityOrStateChanged;
                try { window.Close(); } catch { }
            }

            if (_trayIcon is not null)
            {
                _trayIcon.Visible = false;
                _trayIcon.ContextMenuStrip?.Dispose();
                _trayIcon.Dispose();
                _trayIcon = null;
            }

            _trayDrawingIcon?.Dispose();
            _trayDrawingIcon = null;
            _trayMenuFont?.Dispose();
            _trayMenuFont = null;
            _trayMenuBoldFont?.Dispose();
            _trayMenuBoldFont = null;

            _activateWaitHandle?.Unregister(null);
            _activateWaitHandle = null;
            _activateEvent?.Dispose();
            _activateEvent = null;

            try { _serverCts?.Cancel(); } catch { }

            if (_serverHost is not null)
            {
                try
                {
                    // If a silent background update was staged while Aion 2 was running, apply it quietly on exit (no popups, no relaunch steal)
                    var updater = _serverHost.App.Services.GetService<AutoUpdateService>();
                    updater?.TryApplyStagedUpdateOnShutdown();
                }
                catch
                {
                    // Non-fatal on shutdown
                }

                try
                {
                    _serverHost.App.Lifetime.StopApplication();
                    using var stopCts = new CancellationTokenSource(TimeSpan.FromSeconds(2.5));
                    await _serverHost.App.StopAsync(stopCts.Token);
                }
                catch
                {
                    // Ignore timeout/cancellation during shutdown
                }

                try
                {
                    await _serverHost.App.DisposeAsync();
                }
                catch
                {
                    // Ignore disposal errors during shutdown
                }

                _serverHost = null;
            }

            _serverCts?.Dispose();
            _serverCts = null;

            if (_singleInstanceMutex is not null)
            {
                if (_ownsSingleInstanceMutex)
                {
                    try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                    _ownsSingleInstanceMutex = false;
                }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
        }
        finally
        {
            if (!Dispatcher.HasShutdownStarted)
            {
                Shutdown(0);
            }
        }
    }

    private sealed class DarkTrayMenuRenderer : WinForms.ToolStripProfessionalRenderer
    {
        public DarkTrayMenuRenderer() : base(new DarkTrayColorTable()) { }

        protected override void OnRenderItemText(WinForms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected
                ? DrawingColor.White
                : DrawingColor.FromArgb(0xE2, 0xE8, 0xF0);
            base.OnRenderItemText(e);
        }
    }

    private sealed class DarkTrayColorTable : WinForms.ProfessionalColorTable
    {
        public override DrawingColor MenuBorder => DrawingColor.FromArgb(0x3B, 0x2D, 0x6B);
        public override DrawingColor MenuItemBorder => DrawingColor.FromArgb(0x7C, 0x3A, 0xED);
        public override DrawingColor MenuItemSelected => DrawingColor.FromArgb(0x28, 0x1E, 0x4E);
        public override DrawingColor MenuItemSelectedGradientBegin => DrawingColor.FromArgb(0x28, 0x1E, 0x4E);
        public override DrawingColor MenuItemSelectedGradientEnd => DrawingColor.FromArgb(0x28, 0x1E, 0x4E);
        public override DrawingColor ToolStripDropDownBackground => DrawingColor.FromArgb(0x11, 0x15, 0x28);
        public override DrawingColor ImageMarginGradientBegin => DrawingColor.FromArgb(0x11, 0x15, 0x28);
        public override DrawingColor ImageMarginGradientMiddle => DrawingColor.FromArgb(0x11, 0x15, 0x28);
        public override DrawingColor ImageMarginGradientEnd => DrawingColor.FromArgb(0x11, 0x15, 0x28);
        public override DrawingColor SeparatorDark => DrawingColor.FromArgb(0x26, 0x2B, 0x45);
        public override DrawingColor SeparatorLight => DrawingColor.FromArgb(0x26, 0x2B, 0x45);
        public override DrawingColor CheckBackground => DrawingColor.FromArgb(0x4C, 0x1D, 0x95);
        public override DrawingColor CheckSelectedBackground => DrawingColor.FromArgb(0x6D, 0x28, 0xD9);
    }
}
