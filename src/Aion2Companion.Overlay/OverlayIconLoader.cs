using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace Aion2Companion.Overlay;

/// <summary>
/// Bulletproof async asset and PlayNC CDN icon engine for the native WPF HUD.
/// - Zero-latency local file loading for official Class PNGs and local /assets/ files
/// - Proper HttpClient with desktop browser User-Agent & PlayNC Referer (prevents silent CDN rejections)
/// - Local disk cache (%LocalAppData%\AetherLog\icon-cache\ with SHA-256 filenames)
/// - Thread-safe frozen BitmapImage in-memory LRU cache (cap 300)
/// - CRITICAL: TryGetIcon NEVER returns an un-decoded/downloading blank image; returns null while
///   fetching asynchronously and triggers a coalesced (180ms burst window) OnIconReady callback once decoded.
/// </summary>
public sealed class OverlayIconLoader : IDisposable
{
    private const int LruCapacity = 300;
    private const int MaxDownloadBytes = 2 * 1024 * 1024; // 2 MB cap
    private const int CallbackCoalesceWindowMs = 180;
    private const int CallbackMaxBurstDelayMs = 360;
    private const long FailedUrlRetryTtlMs = 60_000;

    private readonly string _apiBaseUrl;
    private readonly Action _onIconReady;
    private readonly string _diskCacheDir;
    private readonly HttpClient _httpClient;
    private readonly CancellationTokenSource _cts = new();

    private readonly object _lock = new();
    private readonly object _notifyLock = new();
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _lruMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<CacheEntry> _lruList = new();
    private readonly HashSet<string> _inFlight = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _failedUrls = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string?> _localClassPathCache = new(StringComparer.OrdinalIgnoreCase);

    private readonly System.Threading.Timer _debounceTimer;
    private bool _pendingNotify;
    private long _burstStartTickMs;
    private bool _disposed;

    private sealed record CacheEntry(string Key, BitmapImage Image);

    public OverlayIconLoader(string apiBaseUrl, Action onIconReady)
    {
        _apiBaseUrl = (apiBaseUrl ?? "http://127.0.0.1:5219").Trim().TrimEnd('/');
        _onIconReady = onIconReady;

        _diskCacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AetherLog",
            "icon-cache");

        try
        {
            Directory.CreateDirectory(_diskCacheDir);
        }
        catch
        {
            // Non-fatal; memory cache still operates cleanly
        }

        var handler = new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
            MaxConnectionsPerServer = 8
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(5)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        _httpClient.DefaultRequestHeaders.Referrer = new Uri("https://aion2.plaync.com/");
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("image/webp,image/apng,image/png,image/*,*/*;q=0.8");

        _debounceTimer = new System.Threading.Timer(OnDebounceTimerTick, null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>
    /// Zero-latency class PNG loader: checks all 19 verified local class assets first,
    /// then falls back to an explicit URL or backend /assets/classes/{slug}.png.
    /// </summary>
    public BitmapImage? TryGetClassIcon(string? className, string? explicitUrl)
    {
        if (_disposed)
        {
            return null;
        }

        string slug = OverlayWidgetCatalog.GetClassSlug(className);
        if (!string.IsNullOrWhiteSpace(slug))
        {
            string? localPath = ResolveLocalClassAssetPath(slug);
            if (!string.IsNullOrWhiteSpace(localPath))
            {
                var localBmp = TryLoadLocalFileSync(localPath, decodeWidth: 64);
                if (localBmp is not null)
                {
                    return localBmp;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(explicitUrl))
        {
            var direct = TryGetIcon(explicitUrl, decodeWidth: 64);
            if (direct is not null)
            {
                return direct;
            }
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            return null;
        }

        return TryGetIcon($"/assets/classes/{slug}.png", decodeWidth: 64);
    }

    /// <summary>
    /// Returns a fully decoded, frozen BitmapImage immediately if present in memory or local disk cache.
    /// Otherwise starts a deduplicated background fetch and returns null so the caller displays a crisp
    /// vector fallback emblem until OnIconReady fires.
    /// </summary>
    public BitmapImage? TryGetIcon(string? rawUrl, int decodeWidth = 64)
    {
        if (_disposed || string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        string trimmed = rawUrl.Trim();
        if (IsBlockedUrl(trimmed))
        {
            return null;
        }

        // Fast-path local relative /assets/... files directly from wwwroot on disk if present
        if (trimmed.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("assets/", StringComparison.OrdinalIgnoreCase))
        {
            string rel = trimmed.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string? localAsset = ResolveLocalWwwrootAsset(rel);
            if (!string.IsNullOrWhiteSpace(localAsset))
            {
                var localBmp = TryLoadLocalFileSync(localAsset, decodeWidth);
                if (localBmp is not null)
                {
                    return localBmp;
                }
            }
        }

        string resolvedUrl = ResolveAbsoluteUrl(trimmed);
        if (string.IsNullOrWhiteSpace(resolvedUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(resolvedUrl, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Scheme == Uri.UriSchemeFile)
        {
            return TryLoadLocalFileSync(uri.LocalPath, decodeWidth);
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        string cacheKey = BuildMemoryKey(resolvedUrl, decodeWidth);

        lock (_lock)
        {
            if (TryGetFromLruLocked(cacheKey, out var cached))
            {
                return cached;
            }

            if (IsRecentlyFailedLocked(resolvedUrl))
            {
                return null;
            }
        }

        // Check local disk cache synchronously (fast SSD read -> zero blank flicker on restart)
        string diskPath = GetDiskCachePath(resolvedUrl);
        if (File.Exists(diskPath))
        {
            var diskBmp = TryLoadDiskCacheFile(diskPath, decodeWidth);
            if (diskBmp is not null)
            {
                PutInLru(cacheKey, diskBmp);
                return diskBmp;
            }

            TryDeleteFileQuietly(diskPath);
        }

        // Not in memory or disk -> start deduplicated background download and return null for vector fallback
        bool shouldStart;
        lock (_lock)
        {
            shouldStart = !IsRecentlyFailedLocked(resolvedUrl) && _inFlight.Add(cacheKey);
        }

        if (shouldStart && !_cts.IsCancellationRequested)
        {
            _ = Task.Run(() => FetchAndDecodeAsync(resolvedUrl, cacheKey, diskPath, decodeWidth, _cts.Token), CancellationToken.None);
        }

        return null;
    }

    private async Task FetchAndDecodeAsync(
        string url,
        string cacheKey,
        string diskPath,
        int decodeWidth,
        CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                MarkFailed(url);
                return;
            }

            if (resp.Content.Headers.ContentLength is > MaxDownloadBytes)
            {
                MarkFailed(url);
                return;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            byte[]? bytes = await ReadBoundedBytesAsync(stream, MaxDownloadBytes, ct).ConfigureAwait(false);
            if (bytes is null || bytes.Length < 16)
            {
                MarkFailed(url);
                return;
            }

            var bmp = DecodeFrozenBitmap(bytes, decodeWidth);
            if (bmp is null)
            {
                MarkFailed(url);
                return;
            }

            TryWriteDiskCacheAtomic(diskPath, bytes);
            PutInLru(cacheKey, bmp);
            ScheduleDebouncedCallback();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutdown in progress
        }
        catch
        {
            MarkFailed(url);
        }
        finally
        {
            lock (_lock)
            {
                _inFlight.Remove(cacheKey);
            }
        }
    }

    private BitmapImage? TryLoadLocalFileSync(string fullPath, int decodeWidth)
    {
        string cacheKey = BuildMemoryKey("file:" + fullPath, decodeWidth);

        lock (_lock)
        {
            if (TryGetFromLruLocked(cacheKey, out var cached))
            {
                return cached;
            }

            if (IsRecentlyFailedLocked(fullPath))
            {
                return null;
            }
        }

        try
        {
            var info = new FileInfo(fullPath);
            if (!info.Exists || info.Length < 16 || info.Length > MaxDownloadBytes)
            {
                MarkFailed(fullPath);
                return null;
            }

            byte[] bytes = File.ReadAllBytes(fullPath);
            var bmp = DecodeFrozenBitmap(bytes, decodeWidth);
            if (bmp is null)
            {
                MarkFailed(fullPath);
                return null;
            }

            PutInLru(cacheKey, bmp);
            return bmp;
        }
        catch
        {
            MarkFailed(fullPath);
            return null;
        }
    }

    private static BitmapImage? TryLoadDiskCacheFile(string diskPath, int decodeWidth)
    {
        try
        {
            var info = new FileInfo(diskPath);
            if (!info.Exists || info.Length < 16 || info.Length > MaxDownloadBytes)
            {
                return null;
            }

            byte[] bytes = File.ReadAllBytes(diskPath);
            return DecodeFrozenBitmap(bytes, decodeWidth);
        }
        catch
        {
            return null;
        }
    }

    private static BitmapImage? DecodeFrozenBitmap(byte[] bytes, int decodeWidth)
    {
        if (bytes.Length < 16 || bytes.Length > MaxDownloadBytes)
        {
            return null;
        }

        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.StreamSource = ms;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (decodeWidth > 0)
            {
                bmp.DecodePixelWidth = decodeWidth;
            }
            bmp.EndInit();

            if (bmp.CanFreeze)
            {
                bmp.Freeze();
            }

            // Never return an unfrozen BitmapImage across threads (WPF throws cross-thread InvalidOperationException)
            if (!bmp.IsFrozen)
            {
                return null;
            }

            return bmp.PixelWidth > 0 && bmp.PixelHeight > 0 ? bmp : null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadBoundedBytesAsync(Stream stream, int maxBytes, CancellationToken ct)
    {
        using var ms = new MemoryStream(8192);
        byte[] buffer = new byte[16384];
        int total = 0;

        while (true)
        {
            int read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read <= 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                return null;
            }

            ms.Write(buffer, 0, read);
        }

        return ms.ToArray();
    }

    private void TryWriteDiskCacheAtomic(string diskPath, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(_diskCacheDir);
            string tmpPath = diskPath + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
            File.WriteAllBytes(tmpPath, bytes);
            File.Move(tmpPath, diskPath, overwrite: true);
        }
        catch
        {
            // Non-fatal if disk cache write fails
        }
    }

    private static void TryDeleteFileQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    private bool TryGetFromLruLocked(string key, out BitmapImage image)
    {
        if (_lruMap.TryGetValue(key, out var node))
        {
            if (node != _lruList.First)
            {
                _lruList.Remove(node);
                _lruList.AddFirst(node);
            }

            image = node.Value.Image;
            return true;
        }

        image = null!;
        return false;
    }

    private void PutInLru(string key, BitmapImage image)
    {
        lock (_lock)
        {
            if (_lruMap.TryGetValue(key, out var existing))
            {
                _lruList.Remove(existing);
                _lruMap.Remove(key);
            }

            var node = new LinkedListNode<CacheEntry>(new CacheEntry(key, image));
            _lruList.AddFirst(node);
            _lruMap[key] = node;

            while (_lruList.Count > LruCapacity && _lruList.Last is { } oldest)
            {
                _lruList.RemoveLast();
                _lruMap.Remove(oldest.Value.Key);
            }
        }
    }

    private bool IsRecentlyFailedLocked(string key)
    {
        if (!_failedUrls.TryGetValue(key, out long failedAtMs))
        {
            return false;
        }

        if ((Environment.TickCount64 - failedAtMs) < FailedUrlRetryTtlMs)
        {
            return true;
        }

        _failedUrls.Remove(key);
        return false;
    }

    private void MarkFailed(string key)
    {
        lock (_lock)
        {
            if (_failedUrls.Count > 1000)
            {
                _failedUrls.Clear();
            }

            _failedUrls[key] = Environment.TickCount64;
        }
    }

    private void ScheduleDebouncedCallback()
    {
        lock (_notifyLock)
        {
            if (_disposed)
            {
                return;
            }

            long now = Environment.TickCount64;
            int dueTimeMs;
            if (!_pendingNotify)
            {
                _pendingNotify = true;
                _burstStartTickMs = now;
                dueTimeMs = CallbackCoalesceWindowMs;
            }
            else
            {
                // Coalesce burst of icon completions into ONE callback within the 180ms window,
                // capped at 360ms max burst delay so continuous icon streams never starve.
                long elapsed = Math.Max(0, now - _burstStartTickMs);
                long remainingCap = CallbackMaxBurstDelayMs - elapsed;
                if (remainingCap <= 0)
                {
                    return;
                }

                dueTimeMs = (int)Math.Min(CallbackCoalesceWindowMs, remainingCap);
            }

            try
            {
                _debounceTimer.Change(dueTimeMs, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
                // Timer disposed during shutdown
            }
        }
    }

    private void OnDebounceTimerTick(object? state)
    {
        lock (_notifyLock)
        {
            if (_disposed || !_pendingNotify)
            {
                return;
            }

            _pendingNotify = false;
            _burstStartTickMs = 0;
        }

        try
        {
            _onIconReady();
        }
        catch
        {
            // Keep background timer resilient
        }
    }

    private string? ResolveLocalClassAssetPath(string slug)
    {
        lock (_lock)
        {
            if (_localClassPathCache.TryGetValue(slug, out var cached))
            {
                return cached;
            }
        }

        string rel = Path.Combine("assets", "classes", $"{slug}.png");
        string? resolved = ResolveLocalWwwrootAsset(rel);

        lock (_lock)
        {
            _localClassPathCache[slug] = resolved;
        }

        return resolved;
    }

    private static string? ResolveLocalWwwrootAsset(string relativeAssetPath)
    {
        string[] roots =
        [
            Path.Combine(AppContext.BaseDirectory, "wwwroot", relativeAssetPath),
            Path.Combine(AppContext.BaseDirectory, relativeAssetPath),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Aion2Companion.Server", "wwwroot", relativeAssetPath))
        ];

        foreach (var candidate in roots)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private string ResolveAbsoluteUrl(string trimmed)
    {
        if (trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return "https:" + trimmed;
        }

        if (trimmed.StartsWith('/'))
        {
            return _apiBaseUrl + trimmed;
        }

        if (trimmed.StartsWith("assets/", StringComparison.OrdinalIgnoreCase))
        {
            return _apiBaseUrl + "/" + trimmed;
        }

        return trimmed;
    }

    private string GetDiskCachePath(string url)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(url));
        string hex = Convert.ToHexString(hash).ToLowerInvariant();
        return Path.Combine(_diskCacheDir, hex + ".bin");
    }

    private static string BuildMemoryKey(string url, int decodeWidth) => $"{decodeWidth}:{url}";

    private static bool IsBlockedUrl(string url)
    {
        return url.Contains("UT_FWindow_Daevanion_Node_", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("about:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        lock (_notifyLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _pendingNotify = false;
            try { _debounceTimer.Dispose(); } catch { }
        }

        try { _cts.Cancel(); } catch { }
        _httpClient.Dispose();
        _cts.Dispose();
    }
}
