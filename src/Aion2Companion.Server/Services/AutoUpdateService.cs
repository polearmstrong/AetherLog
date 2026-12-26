using System.Diagnostics;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Checks GitHub Releases (polearmstrong/AetherLog) for newer versions, verifies SHA-256 checksums,
/// downloads the Inno Setup Windows installer, and performs seamless silent in-place auto-updates
/// while preserving local data/ files and never interrupting active Aion 2 combat.
/// </summary>
public sealed class AutoUpdateService : IDisposable
{
    public const string GitHubOwner = "polearmstrong";
    public const string GitHubRepo = "AetherLog";
    private const string LatestReleaseApiUrl = $"https://api.github.com/repos/{GitHubOwner}/{GitHubRepo}/releases/latest";
    private const string ReleasesPageUrl = $"https://github.com/{GitHubOwner}/{GitHubRepo}/releases";

    private readonly ConfigStore _store;
    private readonly CombatEngineService _combat;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _opGate = new(1, 1);
    private readonly object _stateLock = new();
    private readonly CancellationTokenSource _bgCts = new();
    private readonly bool _isPortableInstall;

    private UpdateStatusDto _status;
    private string? _downloadedFilePath;
    private string? _expectedSha256;
    private string? _sha256AssetUrl;
    private bool _installTriggered;
    private bool _disposed;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public event Action<UpdateStatusDto>? StatusChanged;

    public AutoUpdateService(ConfigStore store, CombatEngineService combat)
    {
        _store = store;
        _combat = combat;
        _isPortableInstall = DetectIsPortableInstall();

        _http = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AetherLog", AetherLogServerHost.AppVersion));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        var settings = _store.GetSettings();
        _status = new UpdateStatusDto
        {
            CurrentVersion = AetherLogServerHost.AppVersion,
            LatestVersion = AetherLogServerHost.AppVersion,
            ReleaseUrl = ReleasesPageUrl,
            State = "idle",
            IsPortableInstall = _isPortableInstall,
            AutoCheckUpdates = settings.AutoCheckUpdates,
            AutoInstallUpdates = settings.AutoInstallUpdates,
            OnboardingCompleted = settings.OnboardingCompleted
        };

        _store.SettingsChanged += OnSettingsChanged;
    }

    private static bool DetectIsPortableInstall()
    {
        try
        {
            var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (File.Exists(Path.Combine(baseDir, "unins000.exe")))
                return false;

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                var defaultInstallDir = Path.Combine(localAppData, "Programs", "AetherLog");
                if (string.Equals(
                        Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar),
                        Path.GetFullPath(defaultInstallDir).TrimEnd(Path.DirectorySeparatorChar),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }
        catch
        {
            return true;
        }
    }

    private void OnSettingsChanged(UserSettings updated)
    {
        UpdateStatusDto snap;
        lock (_stateLock)
        {
            _status.AutoCheckUpdates = updated.AutoCheckUpdates;
            _status.AutoInstallUpdates = updated.AutoInstallUpdates;
            _status.OnboardingCompleted = updated.OnboardingCompleted;
            snap = CloneStatusLocked();
        }
        NotifyStatus(snap);
    }

    public void StartBackgroundChecker()
    {
        _ = Task.Run(() => RunBackgroundLoopAsync(_bgCts.Token), CancellationToken.None);
    }

    public UpdateStatusDto GetStatus()
    {
        lock (_stateLock)
        {
            var s = _store.GetSettings();
            _status.IsPortableInstall = _isPortableInstall;
            _status.AutoCheckUpdates = s.AutoCheckUpdates;
            _status.AutoInstallUpdates = s.AutoInstallUpdates;
            _status.OnboardingCompleted = s.OnboardingCompleted;
            return CloneStatusLocked();
        }
    }

    private async Task RunBackgroundLoopAsync(CancellationToken ct)
    {
        try
        {
            // Wait briefly so desktop UI & overlay finish startup cleanly without stealing focus
            await Task.Delay(TimeSpan.FromSeconds(8), ct).ConfigureAwait(false);

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var settings = _store.GetSettings();
                    if (settings.AutoCheckUpdates)
                    {
                        var checkResult = await CheckForUpdatesAsync(ct).ConfigureAwait(false);
                        if (checkResult.UpdateAvailable && !string.IsNullOrWhiteSpace(checkResult.DownloadUrl))
                        {
                            // Always pre-download & SHA-256 verify silently in the background when auto-install is enabled
                            if (settings.AutoInstallUpdates)
                            {
                                var dlResult = await DownloadUpdateAsync(ct).ConfigureAwait(false);
                                if (dlResult.State == "ready")
                                {
                                    if (CanSilentAutoInstallRightNow())
                                    {
                                        // Install silently with background relaunch (ShowActivated=false, never steals focus)
                                        await InstallUpdateAsync(ct, silentRelaunch: true, relaunchAfterInstall: true).ConfigureAwait(false);
                                        return;
                                    }

                                    // Aion 2 is running/focused or combat is active -> NEVER kick the player out of the game!
                                    // Stage silently for exit install and show non-intrusive in-client notice only.
                                    MutateStatus(s =>
                                    {
                                        s.SilentInstallPending = true;
                                        s.DeferredReason = IsAion2ActiveOrForeground() ? "game-active" : "on-exit";
                                    });
                                }
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch
                {
                    // Non-fatal background check error
                }

                // Re-check every 30 minutes so updates roll out quietly in the background
                await Task.Delay(TimeSpan.FromMinutes(30), ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
    }

    private bool IsAion2ActiveOrForeground()
    {
        try
        {
            var combatSnap = _combat.GetSnapshot();
            if (combatSnap.InCombat && !string.Equals(combatSnap.Mode, "simulator", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Check if the foreground window belongs to Aion 2 or any fullscreen game launcher
            var fg = GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                _ = GetWindowThreadProcessId(fg, out uint fgPid);
                if (fgPid > 0)
                {
                    try
                    {
                        using var fgProc = Process.GetProcessById((int)fgPid);
                        var name = fgProc.ProcessName ?? "";
                        if (IsAion2ProcessName(name))
                        {
                            return true;
                        }
                    }
                    catch { }
                }
            }

            // Also defer immediate restart whenever Aion 2 game client is running at all
            foreach (var procName in new[] { "Aion2", "AION2", "Aion2-Win64-Shipping", "Aion2Client" })
            {
                var procs = Process.GetProcessesByName(procName);
                try
                {
                    if (procs.Length > 0) return true;
                }
                finally
                {
                    foreach (var p in procs) p.Dispose();
                }
            }
        }
        catch
        {
            // Conservative fallback
        }
        return false;
    }

    private static bool IsAion2ProcessName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return name.Contains("Aion2", StringComparison.OrdinalIgnoreCase)
            || name.Equals("PURPLE", StringComparison.OrdinalIgnoreCase);
    }

    private bool CanSilentAutoInstallRightNow()
    {
        try
        {
            // Never interrupt active Aion 2 gameplay or steal focus from a running game tab
            if (IsAion2ActiveOrForeground())
            {
                return false;
            }

            // Only auto-install when running from a packaged desktop executable (avoid killing `dotnet run` dev hosts)
            var procPath = Environment.ProcessPath ?? "";
            if (!procPath.EndsWith("AetherLog.exe", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Called on normal Desktop app shutdown: if an update was already downloaded and verified in the background
    /// while Aion 2 was running, silently apply it in-place without relaunching or popping any window.
    /// </summary>
    public bool TryApplyStagedUpdateOnShutdown()
    {
        try
        {
            var settings = _store.GetSettings();
            if (!settings.AutoInstallUpdates) return false;

            string? stagedFile;
            lock (_stateLock)
            {
                if (_installTriggered) return false;
                if (!_status.UpdateAvailable || _status.State != "ready") return false;
                stagedFile = _downloadedFilePath;
            }

            if (string.IsNullOrWhiteSpace(stagedFile) || !File.Exists(stagedFile)) return false;

            var procPath = Environment.ProcessPath ?? "";
            if (!procPath.EndsWith("AetherLog.exe", StringComparison.OrdinalIgnoreCase)) return false;

            _installTriggered = true;
            var currentInstallDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return LaunchDetachedSilentUpdater(stagedFile, currentInstallDir, relaunchAfterInstall: false, silentRelaunch: true);
        }
        catch
        {
            return false;
        }
    }

    public async Task<UpdateStatusDto> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        await _opGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            MutateStatus(s =>
            {
                s.State = "checking";
                s.Error = "";
                s.LastError = "";
            });

            using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            using var resp = await _http.SendAsync(req, timeoutCts.Token).ConfigureAwait(false);

            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return MutateStatus(s =>
                {
                    s.State = "up-to-date";
                    s.UpdateAvailable = false;
                    s.LatestVersion = s.CurrentVersion;
                    s.LastCheckedUtc = DateTime.UtcNow.ToString("O");
                    s.Error = "";
                    s.LastError = "";
                });
            }

            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tagName = root.TryGetProperty("tag_name", out var tagEl) ? (tagEl.GetString() ?? "").Trim() : "";
            var releaseUrl = root.TryGetProperty("html_url", out var urlEl) ? (urlEl.GetString() ?? ReleasesPageUrl) : ReleasesPageUrl;
            var releaseNotes = root.TryGetProperty("body", out var bodyEl) ? (bodyEl.GetString() ?? "").Trim() : "";
            var publishedAt = root.TryGetProperty("published_at", out var pubEl) ? (pubEl.GetString() ?? "") : "";

            string installerName = "";
            string installerUrl = "";
            long installerSize = 0;
            string portableName = "";
            string portableUrl = "";
            long portableSize = 0;
            string shaUrl = "";

            if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsEl.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? "") : "";
                    var dl = asset.TryGetProperty("browser_download_url", out var dEl) ? (dEl.GetString() ?? "") : "";
                    long size = asset.TryGetProperty("size", out var szEl) && szEl.TryGetInt64(out var parsedSz) ? parsedSz : 0;

                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(dl))
                        continue;

                    if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        shaUrl = dl;
                        continue;
                    }

                    // Inno Setup x64 .exe installer (prefer explicit -setup.exe over generic .exe)
                    if (name.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        installerName = name;
                        installerUrl = dl;
                        installerSize = size;
                    }
                    else if (string.IsNullOrWhiteSpace(installerUrl) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        installerName = name;
                        installerUrl = dl;
                        installerSize = size;
                    }
                    else if (name.Contains("standalone", StringComparison.OrdinalIgnoreCase) &&
                             name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        portableName = name;
                        portableUrl = dl;
                        portableSize = size;
                    }
                    else if (string.IsNullOrWhiteSpace(portableUrl) && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        portableName = name;
                        portableUrl = dl;
                        portableSize = size;
                    }
                }
            }

            // Choose the optimal patch asset for the current installation type:
            // - Inno install -> prefer Inno Setup .exe installer (fallback to portable .zip)
            // - Portable ZIP install -> prefer standalone .zip for clean in-place PowerShell self-update (fallback to .exe installer)
            string bestAssetName;
            string bestAssetUrl;
            long bestAssetSize;
            bool bestIsInstaller;

            if (_isPortableInstall && !string.IsNullOrWhiteSpace(portableUrl))
            {
                bestAssetName = portableName;
                bestAssetUrl = portableUrl;
                bestAssetSize = portableSize;
                bestIsInstaller = false;
            }
            else if (!string.IsNullOrWhiteSpace(installerUrl))
            {
                bestAssetName = installerName;
                bestAssetUrl = installerUrl;
                bestAssetSize = installerSize;
                bestIsInstaller = true;
            }
            else
            {
                bestAssetName = portableName;
                bestAssetUrl = portableUrl;
                bestAssetSize = portableSize;
                bestIsInstaller = false;
            }

            var latestClean = NormalizeVersionText(tagName);
            var currentClean = NormalizeVersionText(AetherLogServerHost.AppVersion);
            bool isNewer = IsVersionNewer(latestClean, currentClean);

            _sha256AssetUrl = shaUrl;
            if (!isNewer)
            {
                _downloadedFilePath = null;
                _expectedSha256 = null;
            }

            return MutateStatus(s =>
            {
                s.CurrentVersion = currentClean;
                s.LatestVersion = string.IsNullOrWhiteSpace(latestClean) ? currentClean : latestClean;
                s.ReleaseTag = tagName;
                s.ReleaseUrl = releaseUrl;
                s.ReleaseNotes = releaseNotes.Length > 8000 ? releaseNotes[..8000] : releaseNotes;
                s.PublishedAtUtc = publishedAt;
                s.AssetName = bestAssetName;
                s.InstallerAssetName = installerName;
                s.PortableAssetName = portableName;
                s.DownloadUrl = bestAssetUrl;
                s.AssetSizeBytes = bestAssetSize;
                s.IsInstallerAsset = bestIsInstaller;
                s.IsPortableInstall = _isPortableInstall;
                s.UpdateAvailable = isNewer && !string.IsNullOrWhiteSpace(bestAssetUrl);
                s.LastCheckedUtc = DateTime.UtcNow.ToString("O");
                s.Error = "";
                s.LastError = "";

                if (!s.UpdateAvailable)
                {
                    s.State = "up-to-date";
                    s.DownloadProgress = 0;
                    s.Sha256Verified = false;
                }
                else if (!string.IsNullOrWhiteSpace(_downloadedFilePath) && File.Exists(_downloadedFilePath) &&
                         string.Equals(Path.GetFileName(_downloadedFilePath), bestAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    s.State = "ready";
                    s.DownloadProgress = 100;
                }
                else
                {
                    s.State = "available";
                    s.DownloadProgress = 0;
                    s.Sha256Verified = false;
                }
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return MutateStatus(s =>
            {
                s.State = "error";
                s.Error = ex.Message;
                s.LastError = ex.Message;
                s.LastCheckedUtc = DateTime.UtcNow.ToString("O");
            });
        }
        finally
        {
            _opGate.Release();
        }
    }

    public async Task<UpdateStatusDto> DownloadUpdateAsync(CancellationToken ct = default)
    {
        var currentSnap = GetStatus();
        if (!currentSnap.UpdateAvailable || string.IsNullOrWhiteSpace(currentSnap.DownloadUrl))
        {
            currentSnap = await CheckForUpdatesAsync(ct).ConfigureAwait(false);
            if (!currentSnap.UpdateAvailable || string.IsNullOrWhiteSpace(currentSnap.DownloadUrl))
            {
                return currentSnap;
            }
        }

        await _opGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var snap = CloneStatusLocked();
            if (string.IsNullOrWhiteSpace(snap.DownloadUrl) || string.IsNullOrWhiteSpace(snap.AssetName))
            {
                return MutateStatus(s =>
                {
                    s.State = "error";
                    s.Error = "No downloadable release asset found.";
                    s.LastError = s.Error;
                });
            }

            var updateDir = Path.Combine(Path.GetTempPath(), "AetherLog-Update");
            Directory.CreateDirectory(updateDir);
            var targetPath = Path.Combine(updateDir, Path.GetFileName(snap.AssetName));
            var tmpPath = targetPath + ".part";

            // Fetch expected SHA-256 from SHA256SUMS.txt if available
            _expectedSha256 = await TryFetchExpectedSha256Async(_sha256AssetUrl, snap.AssetName, ct).ConfigureAwait(false);

            // Reuse already downloaded & verified file if present
            if (File.Exists(targetPath) && await VerifyFileHashAsync(targetPath, _expectedSha256, ct).ConfigureAwait(false))
            {
                _downloadedFilePath = targetPath;
                return MutateStatus(s =>
                {
                    s.State = "ready";
                    s.DownloadProgress = 100;
                    s.Sha256Verified = !string.IsNullOrWhiteSpace(_expectedSha256);
                    s.Error = "";
                    s.LastError = "";
                });
            }

            MutateStatus(s =>
            {
                s.State = "downloading";
                s.DownloadProgress = 0;
                s.Sha256Verified = false;
                s.Error = "";
                s.LastError = "";
            });

            using (var resp = await _http.GetAsync(snap.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                var totalBytes = resp.Content.Headers.ContentLength ?? snap.AssetSizeBytes;
                await using var netStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var fileStream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

                var buffer = new byte[81920];
                long downloaded = 0;
                int lastReportedPct = -1;

                while (true)
                {
                    int read = await netStream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false);
                    if (read <= 0) break;
                    await fileStream.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    downloaded += read;

                    if (totalBytes > 0)
                    {
                        int pct = (int)Math.Clamp(Math.Round(downloaded * 100.0 / totalBytes), 0, 99);
                        if (pct >= lastReportedPct + 2)
                        {
                            lastReportedPct = pct;
                            MutateStatus(s => s.DownloadProgress = pct);
                        }
                    }
                }
            }

            // Verify SHA-256 integrity before accepting the downloaded binary
            bool hashOk = await VerifyFileHashAsync(tmpPath, _expectedSha256, ct).ConfigureAwait(false);
            if (!hashOk)
            {
                try { File.Delete(tmpPath); } catch { }
                return MutateStatus(s =>
                {
                    s.State = "error";
                    s.DownloadProgress = 0;
                    s.Sha256Verified = false;
                    s.Error = "SHA-256 checksum verification failed! Download aborted for safety.";
                    s.LastError = s.Error;
                });
            }

            File.Move(tmpPath, targetPath, overwrite: true);
            _downloadedFilePath = targetPath;

            return MutateStatus(s =>
            {
                s.State = "ready";
                s.DownloadProgress = 100;
                s.Sha256Verified = !string.IsNullOrWhiteSpace(_expectedSha256);
                s.Error = "";
                s.LastError = "";
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return MutateStatus(s =>
            {
                s.State = "error";
                s.Error = ex.Message;
                s.LastError = ex.Message;
            });
        }
        finally
        {
            _opGate.Release();
        }
    }

    public async Task<UpdateStatusDto> InstallUpdateAsync(
        CancellationToken ct = default,
        bool silentRelaunch = false,
        bool relaunchAfterInstall = true)
    {
        var snap = GetStatus();
        if (string.IsNullOrWhiteSpace(_downloadedFilePath) || !File.Exists(_downloadedFilePath))
        {
            snap = await DownloadUpdateAsync(ct).ConfigureAwait(false);
            if (snap.State != "ready" || string.IsNullOrWhiteSpace(_downloadedFilePath) || !File.Exists(_downloadedFilePath))
            {
                return snap;
            }
        }

        await _opGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var filePath = _downloadedFilePath!;
            if (!File.Exists(filePath))
            {
                return MutateStatus(s =>
                {
                    s.State = "error";
                    s.Error = "Downloaded update file not found.";
                    s.LastError = s.Error;
                });
            }

            // Always re-verify SHA-256 right before launching installer/updater
            if (!string.IsNullOrWhiteSpace(_expectedSha256))
            {
                bool verified = await VerifyFileHashAsync(filePath, _expectedSha256, ct).ConfigureAwait(false);
                if (!verified)
                {
                    try { File.Delete(filePath); } catch { }
                    _downloadedFilePath = null;
                    return MutateStatus(s =>
                    {
                        s.State = "error";
                        s.Sha256Verified = false;
                        s.Error = "SHA-256 checksum verification failed before install! Aborted for safety.";
                        s.LastError = s.Error;
                    });
                }
            }

            MutateStatus(s =>
            {
                s.State = "installing";
                s.SilentInstallPending = false;
                s.DeferredReason = "";
                s.Error = "";
                s.LastError = "";
            });

            _installTriggered = true;
            var currentInstallDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            // If Aion 2 is running even during a manual install click, still use --silent-update-relaunch so we never yank focus from the game!
            bool useSilentRelaunch = silentRelaunch || IsAion2ActiveOrForeground();

            bool launched = LaunchDetachedSilentUpdater(filePath, currentInstallDir, relaunchAfterInstall, useSilentRelaunch);
            if (!launched)
            {
                _installTriggered = false;
                return MutateStatus(s =>
                {
                    s.State = "error";
                    s.Error = "Failed to launch silent updater process.";
                    s.LastError = s.Error;
                });
            }

            // Gracefully shut down current desktop + overlay instance after returning HTTP 200 so updater can replace files cleanly
            _ = Task.Run(async () =>
            {
                await Task.Delay(500).ConfigureAwait(false);
                try
                {
                    AetherLogServerHost.DesktopOverlayCommandHandler?.Invoke("shutdown");
                }
                catch { }
            });

            return GetStatus();
        }
        catch (Exception ex)
        {
            _installTriggered = false;
            return MutateStatus(s =>
            {
                s.State = "error";
                s.Error = ex.Message;
                s.LastError = ex.Message;
            });
        }
        finally
        {
            _opGate.Release();
        }
    }

    private static bool LaunchDetachedSilentUpdater(string filePath, string currentInstallDir, bool relaunchAfterInstall, bool silentRelaunch)
    {
        var updateDir = Path.Combine(Path.GetTempPath(), "AetherLog-Update");
        Directory.CreateDirectory(updateDir);
        var currentPid = Environment.ProcessId;
        var escapedDir = currentInstallDir.Replace("'", "''");
        var escapedFile = filePath.Replace("'", "''");
        var relaunchArgs = silentRelaunch ? "--silent-update-relaunch --wait-mutex" : "--wait-mutex";
        var relaunchSnippet = relaunchAfterInstall
            ? $@"
$exe = Join-Path '{escapedDir}' 'AetherLog.exe'
if (Test-Path $exe) {{
  Start-Process -FilePath $exe -ArgumentList '{relaunchArgs}' -WorkingDirectory '{escapedDir}'
}}"
            : "";

        if (filePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            // Detached completely hidden PowerShell helper: waits for AetherLog exit, runs Inno Setup silently, then relaunches non-intrusively
            var scriptPath = Path.Combine(updateDir, "apply-installer-update.ps1");
            var psScript = $@"
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {currentPid}
for ($i = 0; $i -lt 80; $i++) {{
  if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) {{ break }}
  Start-Sleep -Milliseconds 250
}}
Start-Sleep -Milliseconds 300
$installerArgs = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS /DIR=""{currentInstallDir}""'
$proc = Start-Process -FilePath '{escapedFile}' -ArgumentList $installerArgs -WindowStyle Hidden -PassThru
if ($proc) {{ $proc.WaitForExit() }}
Start-Sleep -Milliseconds 350
{relaunchSnippet}
";
            File.WriteAllText(scriptPath, psScript);
            var psProc = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            return psProc is not null;
        }
        else if (filePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            // Portable ZIP self-update: hidden PowerShell updater waits for PID exit, extracts (preserving data/), and optionally relaunches silently
            var scriptPath = Path.Combine(updateDir, "apply-portable-update.ps1");
            var psScript = $@"
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {currentPid}
for ($i = 0; $i -lt 80; $i++) {{
  if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) {{ break }}
  Start-Sleep -Milliseconds 250
}}
Start-Sleep -Milliseconds 400
$extractTmp = Join-Path $env:TEMP ('AetherLog-Extract-' + [Guid]::NewGuid().ToString('N'))
Expand-Archive -Path '{escapedFile}' -DestinationPath $extractTmp -Force
$srcRoot = Join-Path $extractTmp 'AetherLog'
if (-not (Test-Path $srcRoot)) {{ $srcRoot = $extractTmp }}
$items = Get-ChildItem -Path $srcRoot -Force | Where-Object {{ $_.Name -ne 'data' }}
foreach ($item in $items) {{
  for ($retry = 0; $retry -lt 5; $retry++) {{
    try {{
      Copy-Item -Path $item.FullName -Destination '{escapedDir}' -Recurse -Force -ErrorAction Stop
      break
    }} catch {{
      Start-Sleep -Milliseconds 400
    }}
  }}
}}
Remove-Item -Path $extractTmp -Recurse -Force -ErrorAction SilentlyContinue
{relaunchSnippet}
";
            File.WriteAllText(scriptPath, psScript);
            var psProc = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            return psProc is not null;
        }

        return false;
    }

    private async Task<string?> TryFetchExpectedSha256Async(string? shaUrl, string assetName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(shaUrl) || string.IsNullOrWhiteSpace(assetName))
            return null;

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            var content = await _http.GetStringAsync(shaUrl, timeoutCts.Token).ConfigureAwait(false);
            foreach (var rawLine in content.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line)) continue;
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 &&
                    parts[0].Length == 64 &&
                    string.Equals(parts[^1].TrimStart('*'), assetName, StringComparison.OrdinalIgnoreCase))
                {
                    return parts[0].ToLowerInvariant();
                }
            }
        }
        catch
        {
            // Non-fatal if SHA256SUMS.txt unavailable
        }
        return null;
    }

    private static async Task<bool> VerifyFileHashAsync(string filePath, string? expectedSha256, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256))
            return true;

        await using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hashBytes = await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false);
        var actual = Convert.ToHexString(hashBytes).ToLowerInvariant();
        return string.Equals(actual, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeVersionText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "0.0.0";
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[1..];
        return trimmed;
    }

    public static bool IsVersionNewer(string latestRaw, string currentRaw)
    {
        var latest = ParseNumericVersion(latestRaw);
        var current = ParseNumericVersion(currentRaw);
        return latest > current;
    }

    private static Version ParseNumericVersion(string raw)
    {
        var clean = NormalizeVersionText(raw);
        var dashIdx = clean.IndexOf('-');
        if (dashIdx >= 0) clean = clean[..dashIdx];
        var parts = clean.Split('.', StringSplitOptions.RemoveEmptyEntries);
        int major = parts.Length > 0 && int.TryParse(parts[0], out var a) ? a : 0;
        int minor = parts.Length > 1 && int.TryParse(parts[1], out var b) ? b : 0;
        int patch = parts.Length > 2 && int.TryParse(parts[2], out var c) ? c : 0;
        int rev = parts.Length > 3 && int.TryParse(parts[3], out var d) ? d : 0;
        return new Version(major, minor, patch, rev);
    }

    private UpdateStatusDto MutateStatus(Action<UpdateStatusDto> mutator)
    {
        UpdateStatusDto snap;
        lock (_stateLock)
        {
            mutator(_status);
            var s = _store.GetSettings();
            _status.IsPortableInstall = _isPortableInstall;
            _status.AutoCheckUpdates = s.AutoCheckUpdates;
            _status.AutoInstallUpdates = s.AutoInstallUpdates;
            _status.OnboardingCompleted = s.OnboardingCompleted;
            snap = CloneStatusLocked();
        }
        NotifyStatus(snap);
        return snap;
    }

    private UpdateStatusDto CloneStatusLocked() => new()
    {
        CurrentVersion = _status.CurrentVersion,
        LatestVersion = _status.LatestVersion,
        ReleaseTag = _status.ReleaseTag,
        ReleaseUrl = _status.ReleaseUrl,
        ReleaseNotes = _status.ReleaseNotes,
        PublishedAtUtc = _status.PublishedAtUtc,
        AssetName = _status.AssetName,
        InstallerAssetName = _status.InstallerAssetName,
        PortableAssetName = _status.PortableAssetName,
        DownloadUrl = _status.DownloadUrl,
        AssetSizeBytes = _status.AssetSizeBytes,
        IsInstallerAsset = _status.IsInstallerAsset,
        IsPortableInstall = _status.IsPortableInstall,
        UpdateAvailable = _status.UpdateAvailable,
        State = _status.State,
        DownloadProgress = _status.DownloadProgress,
        Sha256Verified = _status.Sha256Verified,
        AutoCheckUpdates = _status.AutoCheckUpdates,
        AutoInstallUpdates = _status.AutoInstallUpdates,
        SilentInstallPending = _status.SilentInstallPending,
        DeferredReason = _status.DeferredReason,
        OnboardingCompleted = _status.OnboardingCompleted,
        LastCheckedUtc = _status.LastCheckedUtc,
        Error = _status.Error,
        LastError = _status.LastError
    };

    private void NotifyStatus(UpdateStatusDto snap)
    {
        try { StatusChanged?.Invoke(snap); } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _store.SettingsChanged -= OnSettingsChanged;
        try { _bgCts.Cancel(); } catch { }
        _bgCts.Dispose();
        _http.Dispose();
        _opGate.Dispose();
    }
}
