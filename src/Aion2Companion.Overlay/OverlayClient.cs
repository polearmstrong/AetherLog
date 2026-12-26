using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Aion2Companion.Overlay;

public sealed class OverlayClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly HttpClient _restClient;
    private readonly HttpClient _sseClient;
    private CancellationTokenSource? _cts;
    private Task? _sseTask;
    private Task? _pollTask;
    private Task? _telemetryPollTask;
    private bool _disposed;
    private volatile bool _fetchChecklists;
    private volatile bool _fetchPvp;
    private volatile string _pingRegion = "eu";
    private volatile int _updateRateMs = 100;
    private long _lastSseTelemetryTickMs;
    private long _lastSseActivityTickMs;
    private long _lastLocalSaveTickMs;
    private const int SseStaleTimeoutSeconds = 15;

    private string? _lastSettingsJson;
    private string? _lastWidgetLayoutJson;
    private string? _lastTimersJson;
    private string? _lastChecklistsJson;
    private string? _lastPvpJson;
    private string? _lastLayoutsJson;
    private string? _lastCharacterJson;
    private string? _lastPingJson;
    private string? _lastHistoryJson;
    private int _lastSnapshotInCombat;
    private int _lastSnapshotBossHold;

    public string BaseUrl { get; }

    public bool FetchChecklists
    {
        get => _fetchChecklists;
        set => _fetchChecklists = value;
    }

    public bool FetchPvp
    {
        get => _fetchPvp;
        set => _fetchPvp = value;
    }

    public string PingRegion
    {
        get => _pingRegion;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "eu" : value.Trim().ToLowerInvariant();
            if (!string.Equals(_pingRegion, normalized, StringComparison.Ordinal))
            {
                _pingRegion = normalized;
                Volatile.Write(ref _lastPingJson, null);
            }
        }
    }

    public int UpdateRateMs
    {
        get => _updateRateMs;
        set => _updateRateMs = Math.Clamp(value, 50, 1000);
    }

    public event Action<CombatSnapshotDto>? SnapshotReceived;
    public event Action<List<OverlayEncounterHistoryDto>>? HistoryUpdated;
    public event Action<LiveTelemetryDto>? TelemetryUpdated;
    public event Action<PvpOverlayStateDto>? PvpUpdated;
    public event Action<AbyssLootOverlayDto>? AbyssLootReceived;
    public event Action<UserSettingsDto>? SettingsUpdated;
    public event Action<UserSettingsDto>? SettingsPushed;
    public event Action<OverlayWidgetLayoutFromServerDto>? WidgetLayoutUpdated;
    public event Action<List<TimerEventItemDto>>? TimersUpdated;
    public event Action<TimerPopupPayload>? TimerPopupReceived;
    public event Action<ChecklistOverlayStateDto>? ChecklistsUpdated;
    public event Action<List<OverlayLayoutPresetDto>>? LayoutsUpdated;
    public event Action<LivePingSnapshotDto>? PingUpdated;
    public event Action<DetectedCharacterOverlayDto>? CharacterUpdated;
    public event Action<bool, string>? ConnectionStatusChanged;

    public OverlayClient(string? baseUrl = null)
    {
        var resolved = baseUrl
            ?? Environment.GetEnvironmentVariable("AION2_API_URL")
            ?? "http://127.0.0.1:5219";

        BaseUrl = resolved.Trim().TrimEnd('/');

        _restClient = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl + "/"),
            Timeout = TimeSpan.FromSeconds(5)
        };
        _restClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        _sseClient = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl + "/"),
            Timeout = Timeout.InfiniteTimeSpan
        };
        _sseClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
    }

    public bool IsWithinLocalSaveGrace(long windowMs = 2500)
    {
        long lastSave = Interlocked.Read(ref _lastLocalSaveTickMs);
        if (lastSave == 0)
        {
            return false;
        }

        long elapsed = Environment.TickCount64 - lastSave;
        return elapsed >= 0 && elapsed < Math.Max(0, windowMs);
    }

    public void ResetPollCaches()
    {
        Volatile.Write(ref _lastSettingsJson, null);
        Volatile.Write(ref _lastWidgetLayoutJson, null);
        Volatile.Write(ref _lastTimersJson, null);
        Volatile.Write(ref _lastChecklistsJson, null);
        Volatile.Write(ref _lastPvpJson, null);
        Volatile.Write(ref _lastLayoutsJson, null);
        Volatile.Write(ref _lastCharacterJson, null);
        Volatile.Write(ref _lastPingJson, null);
        Volatile.Write(ref _lastHistoryJson, null);
    }

    public async Task ForceRefreshAsync(CancellationToken ct = default)
    {
        if (_disposed)
        {
            return;
        }

        ResetPollCaches();

        var tasks = new List<Task>(9)
        {
            PollSettingsAsync(ct, force: true),
            PollWidgetLayoutAsync(ct, force: true),
            PollTimersAsync(ct, force: true),
            PollLayoutsAsync(ct, force: true),
            PollCharacterAsync(ct, force: true),
            PollLivePingAsync(ct, force: true),
            PollCombatHistoryAsync(ct, force: true)
        };

        if (_fetchPvp)
        {
            tasks.Add(PollPvpAsync(ct, force: true));
        }

        if (_fetchChecklists)
        {
            tasks.Add(PollChecklistsAsync(ct, force: true));
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    public void Start()
    {
        if (_disposed || _cts is not null)
        {
            return;
        }

        ResetPollCaches();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _sseTask = Task.Run(() => RunSseLoopAsync(token), CancellationToken.None);
        _pollTask = Task.Run(() => RunPollingLoopAsync(token), CancellationToken.None);
        _telemetryPollTask = Task.Run(() => RunTelemetryLoopAsync(token), CancellationToken.None);
    }

    public void Stop()
    {
        if (_cts is null)
        {
            return;
        }

        try
        {
            _cts.Cancel();
        }
        catch
        {
            // Ignore cancellation errors on shutdown
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
        }
    }

    public static string SerializeSettingsSnapshot(UserSettingsDto settings) =>
        JsonSerializer.Serialize(settings, JsonOptions);

    public async Task<bool> SaveSettingsJsonAsync(string json, CancellationToken ct = default)
    {
        if (_disposed || string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _restClient.PutAsync("api/settings", content, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                Interlocked.Exchange(ref _lastLocalSaveTickMs, Environment.TickCount64);
                Volatile.Write(ref _lastSettingsJson, json);
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public Task<bool> SaveSettingsAsync(UserSettingsDto settings, CancellationToken ct = default)
    {
        if (_disposed)
        {
            return Task.FromResult(false);
        }

        try
        {
            var json = SerializeSettingsSnapshot(settings);
            return SaveSettingsJsonAsync(json, ct);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    public async Task<bool> UpdateSingleWidgetAsync(OverlayWidgetStateDto widget, CancellationToken ct = default)
    {
        if (_disposed || string.IsNullOrWhiteSpace(widget.Id) || OverlayWidgetCatalog.IsRemovedWidgetId(widget.Id))
        {
            return false;
        }

        try
        {
            var def = OverlayWidgetCatalog.GetDefinition(widget.Id);
            int baseW = widget.BaseW > 0 ? widget.BaseW : (def?.DefaultW ?? widget.W);
            int baseH = widget.BaseH > 0 ? widget.BaseH : (def?.DefaultH ?? widget.H);
            int minW = def?.MinW ?? 80;
            int maxW = def?.MaxW ?? 1400;
            int minH = def?.MinH ?? 24;
            int maxH = def?.MaxH ?? 1000;
            int actualW = Math.Clamp(widget.W > 0 ? widget.W : baseW, minW, maxW);
            int actualH = Math.Clamp(widget.H > 0 ? widget.H : baseH, minH, maxH);
            double scale = Math.Round(Math.Clamp(widget.Scale <= 0 ? 1.0 : widget.Scale, 0.50, 2.00), 2);
            double fontScale = Math.Round(Math.Clamp(widget.FontScale <= 0 ? 1.0 : widget.FontScale, 0.65, 1.80), 2);

            var payload = new
            {
                id = widget.Id,
                category = widget.Category,
                label = widget.Label,
                enabled = widget.Enabled,
                x = Math.Clamp(widget.X, 0, 1920),
                y = Math.Clamp(widget.Y, 0, 1080),
                w = actualW,
                h = actualH,
                baseW,
                baseH,
                scale,
                opacity = Math.Round(Math.Clamp(widget.Opacity <= 0 ? 1.0 : widget.Opacity, 0.25, 1.0), 2),
                showHeader = widget.ShowHeader,
                showBackground = widget.ShowBackground,
                compactMode = widget.CompactMode,
                fontScale,
                maxItems = Math.Clamp(widget.MaxItems <= 0 ? 6 : widget.MaxItems, 1, 20),
                options = widget.Options ?? new Dictionary<string, string>()
            };

            var json = JsonSerializer.Serialize(payload, JsonOptions);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var url = $"api/overlay/widgets/{Uri.EscapeDataString(widget.Id)}";
            using var response = await _restClient.PutAsync(url, content, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                Interlocked.Exchange(ref _lastLocalSaveTickMs, Environment.TickCount64);
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public static string SerializeWidgetsSnapshot(OverlaySettingsDto overlay)
    {
        var widgetList = (overlay.Widgets ?? new Dictionary<string, OverlayWidgetStateDto>())
            .Values
            .Where(w => !string.IsNullOrWhiteSpace(w.Id) && !OverlayWidgetCatalog.IsRemovedWidgetId(w.Id))
            .Select(w =>
            {
                var def = OverlayWidgetCatalog.GetDefinition(w.Id);
                int baseW = w.BaseW > 0 ? w.BaseW : (def?.DefaultW ?? w.W);
                int baseH = w.BaseH > 0 ? w.BaseH : (def?.DefaultH ?? w.H);
                int minW = def?.MinW ?? 80;
                int maxW = def?.MaxW ?? 1400;
                int minH = def?.MinH ?? 24;
                int maxH = def?.MaxH ?? 1000;
                int actualW = Math.Clamp(w.W > 0 ? w.W : baseW, minW, maxW);
                int actualH = Math.Clamp(w.H > 0 ? w.H : baseH, minH, maxH);
                double scale = Math.Round(Math.Clamp(w.Scale <= 0 ? 1.0 : w.Scale, 0.50, 2.00), 2);
                double fontScale = Math.Round(Math.Clamp(w.FontScale <= 0 ? 1.0 : w.FontScale, 0.65, 1.80), 2);
                return new
                {
                    id = w.Id,
                    enabled = w.Enabled,
                    x = Math.Clamp(w.X, 0, 1920),
                    y = Math.Clamp(w.Y, 0, 1080),
                    w = actualW,
                    h = actualH,
                    baseW,
                    baseH,
                    scale,
                    opacity = Math.Round(Math.Clamp(w.Opacity <= 0 ? 1.0 : w.Opacity, 0.25, 1.0), 2),
                    showHeader = w.ShowHeader,
                    showBackground = w.ShowBackground,
                    compactMode = w.CompactMode,
                    fontScale,
                    maxItems = Math.Clamp(w.MaxItems <= 0 ? 6 : w.MaxItems, 1, 20),
                    monitorIndex = overlay.MonitorIndex,
                    options = w.Options ?? new Dictionary<string, string>()
                };
            })
            .ToList();

        var payload = new
        {
            stylePreset = overlay.StylePreset ?? "Default",
            uiScale = overlay.Scale,
            opacity = overlay.Opacity,
            updateRateMs = overlay.UpdateRateMs,
            snapToGrid = overlay.SnapToGrid,
            showGameButton = overlay.ShowGameButton,
            gameButtonHotkey = overlay.HotkeyControls ?? "Alt+E",
            activeMonitor = overlay.MonitorIndex,
            widgets = widgetList
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    public async Task<bool> SaveWidgetsJsonAsync(string json, CancellationToken ct = default)
    {
        if (_disposed || string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _restClient.PutAsync("api/overlay/widgets", content, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                Interlocked.Exchange(ref _lastLocalSaveTickMs, Environment.TickCount64);
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public Task<bool> SaveWidgetsAsync(OverlaySettingsDto overlay, CancellationToken ct = default)
    {
        if (_disposed)
        {
            return Task.FromResult(false);
        }

        try
        {
            var json = SerializeWidgetsSnapshot(overlay);
            return SaveWidgetsJsonAsync(json, ct);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    public async Task<bool> ResetCombatAsync(CancellationToken ct = default)
    {
        if (_disposed)
        {
            return false;
        }
        try
        {
            using var content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var response = await _restClient.PostAsync("api/combat/reset", content, ct).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TriggerTestTimerPopupAsync(string? category = null, CancellationToken ct = default)
    {
        if (_disposed)
        {
            return false;
        }

        try
        {
            var payload = new
            {
                category = string.IsNullOrWhiteSpace(category) ? "field-boss" : category.Trim().ToLowerInvariant()
            };
            var json = JsonSerializer.Serialize(payload, JsonOptions);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _restClient.PostAsync("api/timers/test-popup", content, ct).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> ActivateLayoutAsync(string layoutId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(layoutId))
        {
            return false;
        }

        try
        {
            string url = $"api/overlay/layouts/{Uri.EscapeDataString(layoutId)}/activate";
            using var content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var response = await _restClient.PostAsync(url, content, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                await PollSettingsAsync(ct, force: true).ConfigureAwait(false);
                await PollWidgetLayoutAsync(ct, force: true).ConfigureAwait(false);
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public async Task<List<OverlayEncounterHistoryDto>> GetCombatHistoryAsync(CancellationToken ct = default)
    {
        if (_disposed)
        {
            return [];
        }

        try
        {
            using var response = await _restClient.GetAsync("api/combat/history", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var history = JsonSerializer.Deserialize<List<OverlayEncounterHistoryDto>>(json, JsonOptions) ?? [];
            Volatile.Write(ref _lastHistoryJson, json);
            HistoryUpdated?.Invoke(history);
            return history;
        }
        catch
        {
            return [];
        }
    }

    public Task RefreshCombatHistoryAsync(CancellationToken ct = default) => PollCombatHistoryAsync(ct, force: true);

    public Task RefreshLayoutsAsync(CancellationToken ct = default) => PollLayoutsAsync(ct);

    public Task RefreshPingAsync(CancellationToken ct = default) => PollLivePingAsync(ct);

    public Task RefreshChecklistsAsync(CancellationToken ct = default) => PollChecklistsAsync(ct);

    public Task RefreshPvpAsync(CancellationToken ct = default) => PollPvpAsync(ct);

    public Task RefreshWidgetLayoutAsync(CancellationToken ct = default) => PollWidgetLayoutAsync(ct);

    private async Task RunSseLoopAsync(CancellationToken ct)
    {
        int[] backoffStepsMs = [500, 1000, 2000, 3000, 5000];
        int reconnectAttempt = 0;

        while (!ct.IsCancellationRequested)
        {
            CancellationTokenSource? streamWatchdogCts = null;
            try
            {
                await FetchInitialCombatStateAsync(ct).ConfigureAwait(false);
                await PollTelemetryAsync(ct).ConfigureAwait(false);
                _ = Task.Run(() => PollCombatHistoryAsync(ct, force: true), CancellationToken.None);

                using var request = new HttpRequestMessage(HttpMethod.Get, "api/combat/stream");
                request.Headers.Accept.Clear();
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
                request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };

                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                connectCts.CancelAfter(TimeSpan.FromSeconds(8));

                using var response = await _sseClient
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, connectCts.Token)
                    .ConfigureAwait(false);

                response.EnsureSuccessStatusCode();

                reconnectAttempt = 0;
                Interlocked.Exchange(ref _lastSseActivityTickMs, Environment.TickCount64);
                ConnectionStatusChanged?.Invoke(true, "Connected");

                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(stream, Encoding.UTF8);

                // Dedicated 15-second stale-SSE watchdog: if no bytes/heartbeats arrive within 15s,
                // forcibly abort the stream so ReadLineAsync NEVER hangs silently on a half-open socket.
                streamWatchdogCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var watchdogToken = streamWatchdogCts.Token;
                var watchdogTask = Task.Run(async () =>
                {
                    while (!watchdogToken.IsCancellationRequested)
                    {
                        try
                        {
                            await Task.Delay(TimeSpan.FromSeconds(3), watchdogToken).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }

                        long lastAct = Interlocked.Read(ref _lastSseActivityTickMs);
                        if (lastAct > 0 && (Environment.TickCount64 - lastAct) > SseStaleTimeoutSeconds * 1000L)
                        {
                            try { streamWatchdogCts.Cancel(); } catch { }
                            try { stream.Dispose(); } catch { }
                            break;
                        }
                    }
                }, CancellationToken.None);

                var dataBuilder = new StringBuilder();
                string currentEvent = "snapshot";

                try
                {
                    while (!watchdogToken.IsCancellationRequested)
                    {
                        using var readCts = CancellationTokenSource.CreateLinkedTokenSource(watchdogToken);
                        readCts.CancelAfter(TimeSpan.FromSeconds(SseStaleTimeoutSeconds));
                        var line = await reader.ReadLineAsync(readCts.Token).ConfigureAwait(false);
                        if (line is null)
                        {
                            break;
                        }

                        Interlocked.Exchange(ref _lastSseActivityTickMs, Environment.TickCount64);

                        if (line.Length == 0)
                        {
                            FlushSseEvent(ref currentEvent, dataBuilder, ct);
                            continue;
                        }

                        if (line.StartsWith(':'))
                        {
                            // Heartbeat comment keeps the stream alive and resets the 15s watchdog
                            continue;
                        }

                        if (line.StartsWith("event:", StringComparison.Ordinal))
                        {
                            currentEvent = line[6..].Trim().ToLowerInvariant();
                            continue;
                        }

                        if (line.StartsWith("data:", StringComparison.Ordinal))
                        {
                            var payload = line.Length > 5 && line[5] == ' '
                                ? line[6..]
                                : line[5..];

                            if (dataBuilder.Length > 0)
                            {
                                dataBuilder.Append('\n');
                            }

                            dataBuilder.Append(payload);
                        }
                    }

                    FlushSseEvent(ref currentEvent, dataBuilder, ct);
                }
                finally
                {
                    try { streamWatchdogCts.Cancel(); } catch { }
                    try { await watchdogTask.ConfigureAwait(false); } catch { }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                // Fall through to reconnect
            }
            finally
            {
                streamWatchdogCts?.Dispose();
            }

            if (ct.IsCancellationRequested)
            {
                break;
            }

            ConnectionStatusChanged?.Invoke(false, "Reconnecting...");

            int delayMs = backoffStepsMs[Math.Min(reconnectAttempt, backoffStepsMs.Length - 1)];
            reconnectAttempt++;

            try
            {
                await Task.Delay(delayMs, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void FlushSseEvent(ref string currentEvent, StringBuilder dataBuilder, CancellationToken ct)
    {
        var eventName = currentEvent;
        currentEvent = "snapshot";

        if (dataBuilder.Length == 0)
        {
            return;
        }

        var json = dataBuilder.ToString().Trim();
        dataBuilder.Clear();

        if (string.IsNullOrEmpty(json))
        {
            return;
        }

        try
        {
            switch (eventName)
            {
                case "settings":
                {
                    if (string.Equals(json, Volatile.Read(ref _lastSettingsJson), StringComparison.Ordinal))
                    {
                        return;
                    }

                    var settings = JsonSerializer.Deserialize<UserSettingsDto>(json, JsonOptions);
                    if (settings is not null)
                    {
                        Volatile.Write(ref _lastSettingsJson, json);
                        if (SettingsPushed is not null)
                        {
                            SettingsPushed.Invoke(settings);
                        }
                        else
                        {
                            SettingsUpdated?.Invoke(settings);
                        }
                    }
                    return;
                }
                case "my-character":
                {
                    if (string.Equals(json, Volatile.Read(ref _lastCharacterJson), StringComparison.Ordinal))
                    {
                        return;
                    }

                    var character = JsonSerializer.Deserialize<DetectedCharacterOverlayDto>(json, JsonOptions);
                    if (character is not null)
                    {
                        Volatile.Write(ref _lastCharacterJson, json);
                        CharacterUpdated?.Invoke(character);
                    }
                    return;
                }
                case "telemetry":
                {
                    var telemetry = JsonSerializer.Deserialize<LiveTelemetryDto>(json, JsonOptions);
                    if (telemetry is not null)
                    {
                        Interlocked.Exchange(ref _lastSseTelemetryTickMs, Environment.TickCount64);
                        TelemetryUpdated?.Invoke(telemetry);
                    }
                    return;
                }
                case "pvp":
                {
                    if (string.Equals(json, Volatile.Read(ref _lastPvpJson), StringComparison.Ordinal))
                    {
                        return;
                    }

                    var pvp = JsonSerializer.Deserialize<PvpOverlayStateDto>(json, JsonOptions);
                    if (pvp is not null)
                    {
                        Volatile.Write(ref _lastPvpJson, json);
                        PvpUpdated?.Invoke(pvp);
                    }
                    return;
                }
                case "abyss-loot":
                {
                    var loot = JsonSerializer.Deserialize<AbyssLootOverlayDto>(json, JsonOptions);
                    if (loot is not null)
                    {
                        AbyssLootReceived?.Invoke(loot);
                    }
                    return;
                }
                case "timers":
                {
                    if (string.Equals(json, Volatile.Read(ref _lastTimersJson), StringComparison.Ordinal))
                    {
                        return;
                    }

                    var timers = JsonSerializer.Deserialize<List<TimerEventItemDto>>(json, JsonOptions);
                    if (timers is not null)
                    {
                        Volatile.Write(ref _lastTimersJson, json);
                        TimersUpdated?.Invoke(timers);
                    }
                    return;
                }
                case "timer-popup":
                {
                    var popup = JsonSerializer.Deserialize<TimerPopupPayload>(json, JsonOptions);
                    if (popup is not null)
                    {
                        TimerPopupReceived?.Invoke(popup);
                    }
                    return;
                }
                case "boss-killed":
                {
                    // Refresh live timers & archived fight history immediately when a Boss dies via Npcap
                    if (!_disposed && !ct.IsCancellationRequested)
                    {
                        _ = Task.Run(() => PollTimersAsync(ct), CancellationToken.None);
                        _ = Task.Run(() => PollCombatHistoryAsync(ct, force: true), CancellationToken.None);
                    }
                    return;
                }
                case "snapshot":
                case "message":
                case "":
                {
                    var snapshot = JsonSerializer.Deserialize<CombatSnapshotDto>(json, JsonOptions);
                    if (snapshot is not null)
                    {
                        NotifySnapshotAndCheckHistoryRefresh(snapshot, ct);
                    }
                    return;
                }
                default:
                    // Ignore unknown/future SSE event types so they never overwrite combat snapshots
                    return;
            }
        }
        catch
        {
            // Ignore malformed or heartbeat payloads
        }
    }

    private async Task RunTelemetryLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            int intervalMs = Math.Clamp(_updateRateMs, 150, 1000);
            try
            {
                // If SSE already pushed telemetry within the last 2s, avoid redundant REST polling.
                // When SSE is stale or reconnecting, fall back to polling BOTH telemetry and combat state!
                long sinceSse = Environment.TickCount64 - Interlocked.Read(ref _lastSseTelemetryTickMs);
                if (sinceSse > Math.Max(2000, intervalMs * 4))
                {
                    await PollTelemetryAsync(ct).ConfigureAwait(false);
                    if (sinceSse > 4000)
                    {
                        await FetchInitialCombatStateAsync(ct).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                // Non-fatal
            }

            try
            {
                await Task.Delay(Math.Max(500, intervalMs), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task FetchInitialCombatStateAsync(CancellationToken ct)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/combat/state", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var snapshot = JsonSerializer.Deserialize<CombatSnapshotDto>(json, JsonOptions);
            if (snapshot is not null)
            {
                NotifySnapshotAndCheckHistoryRefresh(snapshot, ct);
            }
        }
        catch
        {
            // Non-fatal; SSE stream will retry
        }
    }

    private async Task PollTelemetryAsync(CancellationToken ct)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/combat/telemetry", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var telemetry = JsonSerializer.Deserialize<LiveTelemetryDto>(json, JsonOptions);
            if (telemetry is not null)
            {
                TelemetryUpdated?.Invoke(telemetry);
            }
        }
        catch
        {
            // Endpoint may be warming up
        }
    }

    private async Task RunPollingLoopAsync(CancellationToken ct)
    {
        int cycle = 0;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var tasks = new List<Task>(10)
                {
                    PollSettingsAsync(ct),
                    PollTimersAsync(ct)
                };

                if (cycle % 2 == 0)
                {
                    tasks.Add(PollWidgetLayoutAsync(ct));
                    if (_fetchPvp)
                    {
                        tasks.Add(PollPvpAsync(ct));
                    }
                }

                if (cycle % 3 == 0)
                {
                    tasks.Add(PollLayoutsAsync(ct));
                    tasks.Add(PollCharacterAsync(ct));
                    if (_fetchChecklists)
                    {
                        tasks.Add(PollChecklistsAsync(ct));
                    }
                }

                if (cycle % 4 == 0)
                {
                    tasks.Add(PollCombatHistoryAsync(ct));
                }

                if (cycle % 5 == 0)
                {
                    tasks.Add(PollLivePingAsync(ct));
                }

                await Task.WhenAll(tasks).ConfigureAwait(false);
                cycle++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                // Non-fatal; retry on next poll cycle
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task PollSettingsAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/settings", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastSettingsJson), StringComparison.Ordinal))
            {
                return;
            }

            var settings = JsonSerializer.Deserialize<UserSettingsDto>(json, JsonOptions);
            if (settings is not null)
            {
                Volatile.Write(ref _lastSettingsJson, json);
                SettingsUpdated?.Invoke(settings);
            }
        }
        catch
        {
            // Backend may be offline or restarting
        }
    }

    private async Task PollWidgetLayoutAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/overlay/widgets", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastWidgetLayoutJson), StringComparison.Ordinal))
            {
                return;
            }

            var envelope = JsonSerializer.Deserialize<OverlayWidgetCatalogEnvelopeDto>(json, JsonOptions);
            if (envelope?.Layout is not null)
            {
                Volatile.Write(ref _lastWidgetLayoutJson, json);
                WidgetLayoutUpdated?.Invoke(envelope.Layout);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private async Task PollTimersAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/timers", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastTimersJson), StringComparison.Ordinal))
            {
                return;
            }

            var timers = JsonSerializer.Deserialize<List<TimerEventItemDto>>(json, JsonOptions);
            if (timers is not null)
            {
                Volatile.Write(ref _lastTimersJson, json);
                TimersUpdated?.Invoke(timers);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private async Task PollChecklistsAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/checklists", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastChecklistsJson), StringComparison.Ordinal))
            {
                return;
            }

            var checklists = JsonSerializer.Deserialize<ChecklistOverlayStateDto>(json, JsonOptions);
            if (checklists is not null)
            {
                Volatile.Write(ref _lastChecklistsJson, json);
                ChecklistsUpdated?.Invoke(checklists);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private async Task PollPvpAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/pvp/state", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastPvpJson), StringComparison.Ordinal))
            {
                return;
            }

            var pvp = JsonSerializer.Deserialize<PvpOverlayStateDto>(json, JsonOptions);
            if (pvp is not null)
            {
                Volatile.Write(ref _lastPvpJson, json);
                PvpUpdated?.Invoke(pvp);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private async Task PollLayoutsAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/overlay/layouts", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastLayoutsJson), StringComparison.Ordinal))
            {
                return;
            }

            var layouts = JsonSerializer.Deserialize<List<OverlayLayoutPresetDto>>(json, JsonOptions);
            if (layouts is not null)
            {
                Volatile.Write(ref _lastLayoutsJson, json);
                LayoutsUpdated?.Invoke(layouts);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private async Task PollLivePingAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            var region = Uri.EscapeDataString(_pingRegion);
            using var response = await _restClient.GetAsync($"api/servers/ping?region={region}", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastPingJson), StringComparison.Ordinal))
            {
                return;
            }

            var ping = JsonSerializer.Deserialize<LivePingSnapshotDto>(json, JsonOptions);
            if (ping is not null)
            {
                Volatile.Write(ref _lastPingJson, json);
                PingUpdated?.Invoke(ping);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private void NotifySnapshotAndCheckHistoryRefresh(CombatSnapshotDto snapshot, CancellationToken ct)
    {
        int nextInCombat = snapshot.InCombat ? 1 : 0;
        int prevInCombat = Interlocked.Exchange(ref _lastSnapshotInCombat, nextInCombat);
        int nextBossHold = snapshot.BossKilledHold ? 1 : 0;
        int prevBossHold = Interlocked.Exchange(ref _lastSnapshotBossHold, nextBossHold);

        SnapshotReceived?.Invoke(snapshot);

        // Whenever combat ends (true -> false) or BossKilledHold engages (false -> true), refresh archived fight history!
        if (((prevInCombat == 1 && nextInCombat == 0) || (prevBossHold == 0 && nextBossHold == 1))
            && !_disposed
            && !ct.IsCancellationRequested)
        {
            _ = Task.Run(() => PollCombatHistoryAsync(ct, force: true), CancellationToken.None);
        }
    }

    private async Task PollCombatHistoryAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/combat/history", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastHistoryJson), StringComparison.Ordinal))
            {
                return;
            }

            var history = JsonSerializer.Deserialize<List<OverlayEncounterHistoryDto>>(json, JsonOptions);
            if (history is not null)
            {
                Volatile.Write(ref _lastHistoryJson, json);
                HistoryUpdated?.Invoke(history);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private async Task PollCharacterAsync(CancellationToken ct, bool force = false)
    {
        try
        {
            using var response = await _restClient.GetAsync("api/character/me", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!force && string.Equals(json, Volatile.Read(ref _lastCharacterJson), StringComparison.Ordinal))
            {
                return;
            }

            var me = JsonSerializer.Deserialize<DetectedCharacterOverlayDto>(json, JsonOptions);
            if (me is not null)
            {
                Volatile.Write(ref _lastCharacterJson, json);
                CharacterUpdated?.Invoke(me);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        _restClient.Dispose();
        _sseClient.Dispose();
    }
}
