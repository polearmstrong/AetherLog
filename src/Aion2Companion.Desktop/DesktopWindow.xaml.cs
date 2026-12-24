using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Aion2Companion.Server;
using Microsoft.Web.WebView2.Core;

namespace Aion2Companion.Desktop;

public partial class DesktopWindow : Window
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;

    private readonly string _baseUrl;
    private readonly Action<string>? _webMessageCommandHandler;
    private bool _initialNavigationDone;
    private bool _initialNavigationRetried;
    private bool _webViewInitialized;
    private bool _isClosed;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public DesktopWindow(string baseUrl, Action<string>? webMessageCommandHandler = null)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _webMessageCommandHandler = webMessageCommandHandler;

        InitializeComponent();
        var shortVer = string.Join(".", AetherLogServerHost.AppVersion.Split('.').Take(2));
        var editionTag = AetherLogServerHost.IsAdminEdition ? " Admin" : "";
        Title = $"AetherLog{editionTag} v{shortVer} — Aion 2 Companion";
        LoadingTitleText.Text = $"AetherLog{editionTag} v{shortVer}";
        Icon = AppIconFactory.CreateWpfIcon();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnWindowClosed;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _isClosed = true;
        try
        {
            if (WebView?.CoreWebView2 is { } core)
            {
                core.NavigationCompleted -= OnNavigationCompleted;
                core.NewWindowRequested -= OnNewWindowRequested;
                core.WebMessageReceived -= OnWebMessageReceived;
                core.ProcessFailed -= OnWebViewProcessFailed;
            }
            WebView?.Dispose();
        }
        catch
        {
            // Ignore WebView2 disposal errors during shutdown
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ApplyNativeDarkTitleBar();
    }

    private void ApplyNativeDarkTitleBar()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int useDark = 1;
            if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int)) != 0)
            {
                _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeLegacy, ref useDark, sizeof(int));
            }

            // Blend Windows 11 title bar seamlessly with #0A0C16 (COLORREF = 0x00BBGGRR)
            int captionColor = 0x00160C0A;
            _ = DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionColor, sizeof(int));

            // Subtle dark-violet border accent (#2E2546 -> 0x0046252E)
            int borderColor = 0x0046252E;
            _ = DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref borderColor, sizeof(int));
        }
        catch
        {
            // Non-fatal on older Windows versions
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_webViewInitialized || _isClosed)
        {
            return;
        }
        _webViewInitialized = true;

        try
        {
            LoadingStatusText.Text = "Initialisiere native Oberfläche...";

            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AetherLog",
                "WebView2");
            Directory.CreateDirectory(userDataFolder);

            bool versionChanged = ClearStaleCacheIfVersionChanged(userDataFolder, AetherLogServerHost.AppVersion);

            var envOptions = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var environment = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: userDataFolder,
                options: envOptions);

            if (_isClosed)
            {
                return;
            }

            await WebView.EnsureCoreWebView2Async(environment);

            if (_isClosed)
            {
                return;
            }

            var core = WebView.CoreWebView2;
            if (versionChanged)
            {
                try
                {
                    await core.Profile.ClearBrowsingDataAsync(
                        CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage);
                }
                catch
                {
                    // Non-fatal: disk cache directories were already cleared before environment startup
                }

                if (_isClosed)
                {
                    return;
                }

                WriteVersionMarker(userDataFolder, AetherLogServerHost.AppVersion);
            }

            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPinchZoomEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = true;
            core.Settings.IsBuiltInErrorPageEnabled = false;

            core.NavigationCompleted += OnNavigationCompleted;
            core.NewWindowRequested += OnNewWindowRequested;
            core.WebMessageReceived += OnWebMessageReceived;
            core.ProcessFailed += OnWebViewProcessFailed;

            LoadingStatusText.Text = $"Verbinde mit {_baseUrl}...";
            WebView.Source = new Uri(_baseUrl + "/");
        }
        catch (Exception ex)
        {
            if (_isClosed)
            {
                return;
            }

            LoadingOverlay.Visibility = Visibility.Collapsed;
            FallbackOverlay.Visibility = Visibility.Visible;
            FallbackErrorText.Text =
                $"Die lokale AetherLog-Engine läuft auf {_baseUrl}, aber Microsoft Edge WebView2 konnte nicht gestartet werden.\n\nDetails: {ex.Message}";
        }
    }

    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!_initialNavigationDone)
        {
            if (!e.IsSuccess
                && !_initialNavigationRetried
                && !_isClosed
                && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
            {
                _initialNavigationRetried = true;
                await Task.Delay(400);
                if (!_isClosed)
                {
                    try { WebView?.Reload(); } catch { }
                }
                return;
            }

            _initialNavigationDone = true;
            LoadingOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private void OnWebViewProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (_isClosed)
        {
            return;
        }

        if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
            or CoreWebView2ProcessFailedKind.RenderProcessExited)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_isClosed)
                {
                    return;
                }

                try
                {
                    WebView?.Reload();
                }
                catch
                {
                    // Ignore reload failure if WebView is being disposed
                }
            });
        }
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (string.IsNullOrWhiteSpace(e.Uri))
        {
            return;
        }

        try
        {
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var targetUri) &&
                (targetUri.Scheme == Uri.UriSchemeHttp || targetUri.Scheme == Uri.UriSchemeHttps))
            {
                // Never spawn a separate browser popup for the overlay — route to the single native HUD
                if (targetUri.IsLoopback &&
                    targetUri.AbsolutePath.Contains("overlay", StringComparison.OrdinalIgnoreCase))
                {
                    _webMessageCommandHandler?.Invoke("toggle-edit");
                    return;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = targetUri.ToString(),
                    UseShellExecute = true
                });
            }
        }
        catch
        {
            // Ignore shell launch errors for external links
        }
    }

    private static bool ClearStaleCacheIfVersionChanged(string userDataFolder, string currentVersion)
    {
        try
        {
            var versionFile = Path.Combine(userDataFolder, "version.txt");
            var previousVersion = File.Exists(versionFile)
                ? File.ReadAllText(versionFile).Trim()
                : "";

            if (string.Equals(previousVersion, currentVersion, StringComparison.Ordinal))
            {
                return false;
            }

            var staleCacheDirs = new[]
            {
                Path.Combine(userDataFolder, "EBWebView", "Default", "Cache"),
                Path.Combine(userDataFolder, "EBWebView", "Default", "Code Cache"),
                Path.Combine(userDataFolder, "EBWebView", "Default", "GPUCache"),
                Path.Combine(userDataFolder, "EBWebView", "Default", "Service Worker", "CacheStorage")
            };

            foreach (var dir in staleCacheDirs)
            {
                try
                {
                    if (Directory.Exists(dir))
                    {
                        Directory.Delete(dir, recursive: true);
                    }
                }
                catch
                {
                    // Ignore locked or already-removed cache entries
                }
            }

            return true;
        }
        catch
        {
            // Force cache clear and rewrite version.txt if marker file is unreadable
            return true;
        }
    }

    private static void WriteVersionMarker(string userDataFolder, string currentVersion)
    {
        try
        {
            File.WriteAllText(Path.Combine(userDataFolder, "version.txt"), currentVersion);
        }
        catch
        {
            // Non-fatal if marker cannot be written
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_webMessageCommandHandler is null)
        {
            return;
        }

        try
        {
            var rawJson = e.WebMessageAsJson;
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return;
            }

            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind == JsonValueKind.String)
            {
                var cmd = doc.RootElement.GetString();
                if (!string.IsNullOrWhiteSpace(cmd))
                {
                    _webMessageCommandHandler(cmd);
                }
                return;
            }

            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("type", out var typeProp))
            {
                var type = typeProp.GetString();
                if (string.IsNullOrWhiteSpace(type))
                {
                    return;
                }

                if (type.StartsWith("overlay:", StringComparison.OrdinalIgnoreCase))
                {
                    type = type["overlay:".Length..];
                }

                if (string.Equals(type, "command", StringComparison.OrdinalIgnoreCase) &&
                    doc.RootElement.TryGetProperty("command", out var cmdProp) &&
                    cmdProp.ValueKind == JsonValueKind.String)
                {
                    var nestedCmd = cmdProp.GetString();
                    if (!string.IsNullOrWhiteSpace(nestedCmd))
                    {
                        _webMessageCommandHandler(nestedCmd);
                    }
                    return;
                }

                if (string.Equals(type, "set-lock", StringComparison.OrdinalIgnoreCase) &&
                    doc.RootElement.TryGetProperty("clickThrough", out var lockProp) &&
                    (lockProp.ValueKind == JsonValueKind.True || lockProp.ValueKind == JsonValueKind.False))
                {
                    _webMessageCommandHandler($"set-lock:{(lockProp.GetBoolean() ? "true" : "false")}");
                }
                else if (string.Equals(type, "set-enabled", StringComparison.OrdinalIgnoreCase) &&
                    doc.RootElement.TryGetProperty("enabled", out var enabledProp) &&
                    (enabledProp.ValueKind == JsonValueKind.True || enabledProp.ValueKind == JsonValueKind.False))
                {
                    _webMessageCommandHandler($"set-enabled:{(enabledProp.GetBoolean() ? "true" : "false")}");
                }
                else
                {
                    _webMessageCommandHandler(type);
                }
            }
        }
        catch
        {
            // Ignore malformed messages from page scripts
        }
    }

    public void RestoreAndFocus()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        bool wasTopmost = Topmost;
        Topmost = true;
        Topmost = wasTopmost;
        Focus();
    }

    public void MinimizeToTray()
    {
        Hide();
    }

    private void OpenInBrowserButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _baseUrl + "/",
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore launch failures
        }
    }

    private void DownloadWebView2Button_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://developer.microsoft.com/en-us/microsoft-edge/webview2/",
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore launch failures
        }
    }
}
