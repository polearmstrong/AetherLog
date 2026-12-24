using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Aion2Companion.Server.Services;

public sealed record LiveServerBossSnapshot(
    Dictionary<int, DateTime> Spawns,
    DateTime? ObservedAtUtc,
    Dictionary<int, DateTime> ObservedByBoss,
    DateTime? GeneratedAtUtc,
    string Region,
    int ServerId)
{
    public bool HasData => Spawns.Count > 0;
}

public sealed record LiveTimerRefreshResult(
    bool Ok,
    string Region,
    int ServerCount,
    int BossEntriesCount,
    string? GeneratedAtUtc,
    bool ShugoSchedulesLoaded,
    string RefreshedAtUtc,
    string? Error = null);

/// <summary>
/// Fetches and caches live per-server Aion 2 Field Boss spawn timestamps from NotMeter-Cache
/// (exact Unix millisecond targetAt per serverId &amp; bossCode) and official Global/KR/TW
/// regional event/world-boss schedules from shugo.gg/timers.json.
/// </summary>
public class LiveBossTimerService
{
    private const string ShugoTimersUrl = "https://shugo.gg/timers.json";
    private static readonly TimeSpan RegionCacheTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StaleGraceTtl = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ErrorRetryCooldown = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ShugoCacheTtl = TimeSpan.FromMinutes(30);

    private static readonly Dictionary<string, string> NotMeterUrlsByRegion = new(StringComparer.OrdinalIgnoreCase)
    {
        ["eu"] = "https://raw.githubusercontent.com/Not4You-Dev/NotMeter-Cache/main/presence/notmeter-field-boss-public-ww-eu.json",
        ["nae"] = "https://raw.githubusercontent.com/Not4You-Dev/NotMeter-Cache/main/presence/notmeter-field-boss-public-ww-nae.json",
        ["naw"] = "https://raw.githubusercontent.com/Not4You-Dev/NotMeter-Cache/main/presence/notmeter-field-boss-public-ww-naw.json",
        ["la"] = "https://raw.githubusercontent.com/Not4You-Dev/NotMeter-Cache/main/presence/notmeter-field-boss-public-ww-la.json",
        ["as"] = "https://raw.githubusercontent.com/Not4You-Dev/NotMeter-Cache/main/presence/notmeter-field-boss-public-ww-as.json",
        ["tw"] = "https://raw.githubusercontent.com/Not4You-Dev/NotMeter-Cache/main/presence/notmeter-field-boss-public-tw.json",
        ["kr"] = "https://raw.githubusercontent.com/Not4You-Dev/NotMeter-Cache/main/presence/notmeter-field-boss-public.json"
    };

    private static readonly Dictionary<string, string> IanaToWindowsTimeZone = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Europe/Berlin"] = "W. Europe Standard Time",
        ["America/New_York"] = "Eastern Standard Time",
        ["America/Los_Angeles"] = "Pacific Standard Time",
        ["America/Sao_Paulo"] = "E. South America Standard Time",
        ["Asia/Seoul"] = "Korea Standard Time",
        ["Asia/Taipei"] = "Taipei Standard Time",
        ["UTC"] = "UTC"
    };

    private static readonly Dictionary<string, string[]> ShugoEventIdToTimerIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["shugo-festival"] = new[] { "tmr-shugo" },
        ["rift"] = new[] { "tmr-spacetime" },
        ["dimensional-invasion"] = new[] { "tmr-dim-inv" },
        ["battlefield"] = new[] { "tmr-arena" },
        ["artifact-siege"] = new[] { "tmr-siege" },
        ["daily-reset"] = new[] { "tmr-daily-reset" },
        ["weekly-reset"] = new[] { "tmr-weekly-reset" },
        ["watcher-kaira"] = new[] { "tmr-kaira" },
        ["guardian-nahma"] = new[] { "tmr-nahma", "tmr-wb-enraged-nahma" },
        ["argo-spirit-king"] = new[] { "tmr-wb-argo" },
        ["siege-bosses"] = new[] { "tmr-wb-executor-tamasa", "tmr-wb-executor-argo", "tmr-wb-executor-kaira" }
    };

    private sealed class RegionBossCacheEntry
    {
        public string Region { get; init; } = "eu";
        public DateTime FetchedAtUtc { get; init; }
        public DateTime ExpiresAtUtc { get; init; }
        public DateTime? GeneratedAtUtc { get; init; }
        public Dictionary<int, LiveServerBossSnapshot> Servers { get; init; } = new();
        public int TotalBossEntries { get; init; }
    }

    private sealed class ShugoScheduleEntry
    {
        public string Type { get; init; } = ""; // hourly | daily | weekly
        public int Minute { get; init; }
        public List<DayOfWeek> Days { get; init; } = new();
        public List<(int Hour, int Minute)> Times { get; init; } = new();
        public List<int> Durations { get; init; } = new();
        public int DefaultDurationMinutes { get; init; }
        public string? TimeZoneOverride { get; init; }
    }

    private sealed class ShugoTimersCache
    {
        public DateTime FetchedAtUtc { get; init; }
        public DateTime ExpiresAtUtc { get; init; }
        public Dictionary<string, string> RegionTimeZones { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        // eventId -> (shugoRegionKey -> schedule)
        public Dictionary<string, Dictionary<string, ShugoScheduleEntry>> Events { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, RegionBossCacheEntry> _regionCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _regionLocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTime> _regionErrorUntil = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _backgroundRefreshing = new(StringComparer.OrdinalIgnoreCase);

    private readonly SemaphoreSlim _shugoLock = new(1, 1);
    private volatile ShugoTimersCache? _shugoCache;
    private DateTime _shugoErrorUntilUtc = DateTime.MinValue;
    private int _shugoBackgroundRefreshing;

    public LiveBossTimerService()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "AetherLog/7.3");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public static string NormalizeRegion(string? region)
    {
        var r = (region ?? "eu").Trim().ToLowerInvariant();
        return r switch
        {
            "eu" or "europe" => "eu",
            "nae" or "na" or "naev" or "na-east" => "nae",
            "naw" or "na-west" => "naw",
            "la" or "sa" or "latam" => "la",
            "as" or "asia" => "as",
            "tw" or "taiwan" => "tw",
            "kr" or "korea" => "kr",
            _ => "eu"
        };
    }

    public static bool IsGlobalRegion(string? region)
    {
        var reg = NormalizeRegion(region);
        return reg is not ("kr" or "tw");
    }

    public static string ResolveShugoRegionKey(string? region) => NormalizeRegion(region) switch
    {
        "eu" => "global-eu",
        "nae" => "global-nae",
        "naw" => "global-naw",
        "la" => "global-sa",
        "as" => "global-as",
        "kr" => "kr",
        "tw" => "tw",
        _ => "global-eu"
    };

    public static string ResolveDefaultTimeZoneId(string? region) => NormalizeRegion(region) switch
    {
        "eu" => "Europe/Berlin",
        "nae" => "America/New_York",
        "naw" => "America/Los_Angeles",
        "la" => "America/Sao_Paulo",
        "as" => "Asia/Seoul",
        "kr" => "Asia/Seoul",
        "tw" => "Asia/Taipei",
        _ => "Europe/Berlin"
    };

    public static TimeZoneInfo ResolveTimeZone(string? tzId)
    {
        if (string.IsNullOrWhiteSpace(tzId))
            return TimeZoneInfo.Utc;

        var clean = tzId.Trim();
        if (TimeZoneInfo.TryFindSystemTimeZoneById(clean, out var direct))
            return direct;

        if (IanaToWindowsTimeZone.TryGetValue(clean, out var winId) &&
            TimeZoneInfo.TryFindSystemTimeZoneById(winId, out var mapped))
        {
            return mapped;
        }

        return TimeZoneInfo.Utc;
    }

    // ==================== LIVE PER-SERVER BOSS SPAWNS (NOTMETER-CACHE) ====================

    public async Task<LiveServerBossSnapshot> GetServerBossSpawnsAsync(
        string? region,
        int serverId,
        CancellationToken ct = default)
    {
        var reg = NormalizeRegion(region);
        if (serverId <= 0)
            return EmptySnapshot(reg, serverId);

        var entry = await GetOrRefreshRegionAsync(reg, forceRefresh: false, ct);
        if (entry is not null && entry.Servers.TryGetValue(serverId, out var serverSnap))
        {
            return CloneSnapshot(serverSnap);
        }

        return EmptySnapshot(reg, serverId);
    }

    /// <summary>
    /// Non-blocking cache lookup for synchronous callers (e.g. GetTimers(lang)).
    /// Returns cached per-server live spawns immediately if available and triggers a background refresh if stale or missing.
    /// </summary>
    public LiveServerBossSnapshot? TryGetCachedServerBossSpawns(string? region, int serverId)
    {
        var reg = NormalizeRegion(region);
        if (serverId <= 0)
            return null;

        var now = DateTime.UtcNow;
        if (_regionCache.TryGetValue(reg, out var entry))
        {
            if (entry.ExpiresAtUtc <= now)
                TriggerBackgroundRegionRefresh(reg);

            if ((now - entry.FetchedAtUtc) <= StaleGraceTtl &&
                entry.Servers.TryGetValue(serverId, out var snap))
            {
                return CloneSnapshot(snap);
            }
            return null;
        }

        TriggerBackgroundRegionRefresh(reg);
        return null;
    }

    public async Task<LiveTimerRefreshResult> ForceRefreshAsync(string? region = null, CancellationToken ct = default)
    {
        var reg = NormalizeRegion(region);
        _regionErrorUntil.TryRemove(reg, out _);
        _shugoErrorUntilUtc = DateTime.MinValue;

        var bossTask = GetOrRefreshRegionAsync(reg, forceRefresh: true, ct);
        var shugoTask = GetOrRefreshShugoSchedulesAsync(forceRefresh: true, ct);

        await Task.WhenAll(bossTask, shugoTask);
        var bossEntry = await bossTask;
        var shugoEntry = await shugoTask;

        if (bossEntry is null)
        {
            return new LiveTimerRefreshResult(
                Ok: false,
                Region: reg,
                ServerCount: 0,
                BossEntriesCount: 0,
                GeneratedAtUtc: null,
                ShugoSchedulesLoaded: shugoEntry is not null,
                RefreshedAtUtc: DateTime.UtcNow.ToString("O"),
                Error: $"Failed to fetch live boss timers for region '{reg}'.");
        }

        return new LiveTimerRefreshResult(
            Ok: true,
            Region: reg,
            ServerCount: bossEntry.Servers.Count,
            BossEntriesCount: bossEntry.TotalBossEntries,
            GeneratedAtUtc: bossEntry.GeneratedAtUtc?.ToString("O"),
            ShugoSchedulesLoaded: shugoEntry is not null,
            RefreshedAtUtc: DateTime.UtcNow.ToString("O"));
    }

    private void TriggerBackgroundRegionRefresh(string reg)
    {
        if (_regionErrorUntil.TryGetValue(reg, out var retryAt) && retryAt > DateTime.UtcNow)
            return;

        if (!_backgroundRefreshing.TryAdd(reg, 1))
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await GetOrRefreshRegionAsync(reg, forceRefresh: false, CancellationToken.None);
            }
            catch
            {
                // Non-fatal background refresh
            }
            finally
            {
                _backgroundRefreshing.TryRemove(reg, out _);
            }
        });
    }

    private async Task<RegionBossCacheEntry?> GetOrRefreshRegionAsync(
        string reg,
        bool forceRefresh,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (!forceRefresh && _regionCache.TryGetValue(reg, out var cached))
        {
            if (cached.ExpiresAtUtc > now)
                return cached;

            // Serve stale-while-revalidate if within grace window and another refresh is already in flight
            if ((now - cached.FetchedAtUtc) <= StaleGraceTtl &&
                _regionErrorUntil.TryGetValue(reg, out var retryAt) && retryAt > now)
            {
                return cached;
            }
        }

        if (!forceRefresh && _regionErrorUntil.TryGetValue(reg, out var errUntil) && errUntil > now)
        {
            return _regionCache.TryGetValue(reg, out var fallbackCached) &&
                   (now - fallbackCached.FetchedAtUtc) <= StaleGraceTtl
                ? fallbackCached
                : null;
        }

        var gate = _regionLocks.GetOrAdd(reg, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            now = DateTime.UtcNow;
            if (!forceRefresh && _regionCache.TryGetValue(reg, out var recheck) && recheck.ExpiresAtUtc > now)
                return recheck;

            if (!NotMeterUrlsByRegion.TryGetValue(reg, out var url))
                url = NotMeterUrlsByRegion["eu"];

            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _regionErrorUntil[reg] = DateTime.UtcNow.Add(ErrorRetryCooldown);
                return _regionCache.TryGetValue(reg, out var stale) &&
                       (DateTime.UtcNow - stale.FetchedAtUtc) <= StaleGraceTtl
                    ? stale
                    : null;
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var parsed = ParseNotMeterRegionJson(reg, json);
            if (parsed is not null)
            {
                _regionCache[reg] = parsed;
                _regionErrorUntil.TryRemove(reg, out _);
                return parsed;
            }

            _regionErrorUntil[reg] = DateTime.UtcNow.Add(ErrorRetryCooldown);
            return _regionCache.TryGetValue(reg, out var prev) ? prev : null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            _regionErrorUntil[reg] = DateTime.UtcNow.Add(ErrorRetryCooldown);
            return _regionCache.TryGetValue(reg, out var prev) &&
                   (DateTime.UtcNow - prev.FetchedAtUtc) <= StaleGraceTtl
                ? prev
                : null;
        }
        finally
        {
            gate.Release();
        }
    }

    private static RegionBossCacheEntry? ParseNotMeterRegionJson(string region, string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            DateTime? generatedAtUtc = null;
            if (root.TryGetProperty("generatedAt", out var genEl) && TryReadUnixTimestampUtc(genEl, assumeMilliseconds: false, out var genDt))
            {
                generatedAtUtc = genDt;
            }

            var serversMap = new Dictionary<int, LiveServerBossSnapshot>();
            int totalEntries = 0;

            if (root.TryGetProperty("servers", out var serversEl) && serversEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var srvEl in serversEl.EnumerateArray())
                {
                    if (srvEl.ValueKind != JsonValueKind.Object)
                        continue;

                    if (!TryReadInt32(srvEl, "serverId", out var serverId) || serverId <= 0)
                        continue;

                    var spawns = new Dictionary<int, DateTime>();
                    var observedByBoss = new Dictionary<int, DateTime>();
                    DateTime? latestObservedUtc = null;

                    if (srvEl.TryGetProperty("maps", out var mapsEl) && mapsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var mapEl in mapsEl.EnumerateArray())
                        {
                            if (mapEl.ValueKind != JsonValueKind.Object)
                                continue;

                            DateTime? mapObservedUtc = null;
                            if (mapEl.TryGetProperty("observedAt", out var mapObsEl) &&
                                TryReadUnixTimestampUtc(mapObsEl, assumeMilliseconds: false, out var moDt))
                            {
                                mapObservedUtc = moDt;
                                if (latestObservedUtc is null || moDt > latestObservedUtc.Value)
                                    latestObservedUtc = moDt;
                            }

                            if (!mapEl.TryGetProperty("entries", out var entriesEl) || entriesEl.ValueKind != JsonValueKind.Array)
                                continue;

                            foreach (var entryEl in entriesEl.EnumerateArray())
                            {
                                if (entryEl.ValueKind != JsonValueKind.Object)
                                    continue;

                                if (!TryReadInt32(entryEl, "bossCode", out var bossCode) || bossCode <= 0)
                                    continue;

                                if (!entryEl.TryGetProperty("targetAt", out var targetEl) ||
                                    !TryReadUnixTimestampUtc(targetEl, assumeMilliseconds: true, out var targetUtc))
                                    continue;

                                DateTime? entryObsUtc = mapObservedUtc ?? generatedAtUtc;
                                if (entryEl.TryGetProperty("observedAtMs", out var obsMsEl) &&
                                    TryReadUnixTimestampUtc(obsMsEl, assumeMilliseconds: true, out var obsMsDt))
                                {
                                    entryObsUtc = obsMsDt;
                                }

                                if (entryObsUtc.HasValue && (latestObservedUtc is null || entryObsUtc.Value > latestObservedUtc.Value))
                                    latestObservedUtc = entryObsUtc.Value;

                                if (spawns.ContainsKey(bossCode))
                                {
                                    var prevObs = observedByBoss.TryGetValue(bossCode, out var po) ? po : DateTime.MinValue;
                                    var curObs = entryObsUtc ?? DateTime.MinValue;
                                    if (curObs < prevObs)
                                        continue;
                                }

                                spawns[bossCode] = targetUtc;
                                if (entryObsUtc.HasValue)
                                    observedByBoss[bossCode] = entryObsUtc.Value;
                            }
                        }
                    }

                    totalEntries += spawns.Count;
                    serversMap[serverId] = new LiveServerBossSnapshot(
                        Spawns: spawns,
                        ObservedAtUtc: latestObservedUtc ?? generatedAtUtc,
                        ObservedByBoss: observedByBoss,
                        GeneratedAtUtc: generatedAtUtc,
                        Region: region,
                        ServerId: serverId);
                }
            }

            var fetchedAt = DateTime.UtcNow;
            return new RegionBossCacheEntry
            {
                Region = region,
                FetchedAtUtc = fetchedAt,
                ExpiresAtUtc = fetchedAt.Add(RegionCacheTtl),
                GeneratedAtUtc = generatedAtUtc,
                Servers = serversMap,
                TotalBossEntries = totalEntries
            };
        }
        catch
        {
            return null;
        }
    }

    // ==================== SHUGO.GG REGIONAL EVENT & WORLD BOSS SCHEDULES ====================

    public async Task<Dictionary<string, DateTime>> GetRegionalEventNextSpawnsAsync(
        string? region,
        DateTime nowUtc,
        CancellationToken ct = default)
    {
        var cache = await GetOrRefreshShugoSchedulesAsync(forceRefresh: false, ct);
        return ComputeRegionalEventNextSpawns(region, nowUtc, cache);
    }

    public Dictionary<string, DateTime> TryGetCachedRegionalEventNextSpawns(string? region, DateTime nowUtc)
    {
        var cache = _shugoCache;
        if (cache is null || cache.ExpiresAtUtc <= nowUtc)
            TriggerBackgroundShugoRefresh();

        return ComputeRegionalEventNextSpawns(region, nowUtc, cache);
    }

    private void TriggerBackgroundShugoRefresh()
    {
        if (_shugoErrorUntilUtc > DateTime.UtcNow)
            return;

        if (Interlocked.CompareExchange(ref _shugoBackgroundRefreshing, 1, 0) != 0)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await GetOrRefreshShugoSchedulesAsync(forceRefresh: false, CancellationToken.None);
            }
            catch
            {
                // Non-fatal background refresh
            }
            finally
            {
                Interlocked.Exchange(ref _shugoBackgroundRefreshing, 0);
            }
        });
    }

    private async Task<ShugoTimersCache?> GetOrRefreshShugoSchedulesAsync(bool forceRefresh, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var current = _shugoCache;
        if (!forceRefresh && current is not null && current.ExpiresAtUtc > now)
            return current;

        if (!forceRefresh && _shugoErrorUntilUtc > now)
            return current;

        await _shugoLock.WaitAsync(ct);
        try
        {
            now = DateTime.UtcNow;
            if (!forceRefresh && _shugoCache is not null && _shugoCache.ExpiresAtUtc > now)
                return _shugoCache;

            using var resp = await _http.GetAsync(ShugoTimersUrl, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _shugoErrorUntilUtc = DateTime.UtcNow.Add(ErrorRetryCooldown);
                return _shugoCache;
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var parsed = ParseShugoTimersJson(json);
            if (parsed is not null)
            {
                _shugoCache = parsed;
                _shugoErrorUntilUtc = DateTime.MinValue;
                return parsed;
            }

            _shugoErrorUntilUtc = DateTime.UtcNow.Add(ErrorRetryCooldown);
            return _shugoCache;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            _shugoErrorUntilUtc = DateTime.UtcNow.Add(ErrorRetryCooldown);
            return _shugoCache;
        }
        finally
        {
            _shugoLock.Release();
        }
    }

    private static ShugoTimersCache? ParseShugoTimersJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var regionTimeZones = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("regions", out var regionsEl) && regionsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var regEl in regionsEl.EnumerateArray())
                {
                    if (regEl.ValueKind != JsonValueKind.Object) continue;
                    var id = GetString(regEl, "id");
                    var tz = GetString(regEl, "timeZone");
                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(tz))
                        regionTimeZones[id] = tz;
                }
            }

            var eventsMap = new Dictionary<string, Dictionary<string, ShugoScheduleEntry>>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("events", out var eventsEl) && eventsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var evEl in eventsEl.EnumerateArray())
                {
                    if (evEl.ValueKind != JsonValueKind.Object) continue;
                    var eventId = GetString(evEl, "id");
                    if (string.IsNullOrWhiteSpace(eventId)) continue;

                    TryReadInt32(evEl, "durationMinutes", out var defaultDuration);

                    if (!evEl.TryGetProperty("schedules", out var schedsEl) || schedsEl.ValueKind != JsonValueKind.Object)
                        continue;

                    var byRegion = new Dictionary<string, ShugoScheduleEntry>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in schedsEl.EnumerateObject())
                    {
                        if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                        var type = (GetString(prop.Value, "type") ?? "").Trim().ToLowerInvariant();
                        TryReadInt32(prop.Value, "minute", out var minute);
                        var daysRaw = GetString(prop.Value, "days");
                        var timesRaw = GetString(prop.Value, "times");
                        var durationsRaw = GetString(prop.Value, "durations");
                        var tzOverride = GetString(prop.Value, "timeZone");

                        byRegion[prop.Name] = new ShugoScheduleEntry
                        {
                            Type = type,
                            Minute = Math.Clamp(minute, 0, 59),
                            Days = ParseDays(daysRaw),
                            Times = ParseTimes(timesRaw),
                            Durations = ParseDurations(durationsRaw),
                            DefaultDurationMinutes = Math.Max(0, defaultDuration),
                            TimeZoneOverride = tzOverride
                        };
                    }

                    if (byRegion.Count > 0)
                        eventsMap[eventId] = byRegion;
                }
            }

            var now = DateTime.UtcNow;
            return new ShugoTimersCache
            {
                FetchedAtUtc = now,
                ExpiresAtUtc = now.Add(ShugoCacheTtl),
                RegionTimeZones = regionTimeZones,
                Events = eventsMap
            };
        }
        catch
        {
            return null;
        }
    }

    private static Dictionary<string, DateTime> ComputeRegionalEventNextSpawns(
        string? region,
        DateTime nowUtc,
        ShugoTimersCache? cache)
    {
        var result = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var normRegion = NormalizeRegion(region);
        var shugoRegionKey = ResolveShugoRegionKey(normRegion);
        var defaultTzId = cache is not null && cache.RegionTimeZones.TryGetValue(shugoRegionKey, out var liveTz)
            ? liveTz
            : ResolveDefaultTimeZoneId(normRegion);

        if (cache is not null && cache.Events.Count > 0)
        {
            foreach (var (shugoId, timerIds) in ShugoEventIdToTimerIds)
            {
                if (!cache.Events.TryGetValue(shugoId, out var byRegion))
                    continue;
                if (!byRegion.TryGetValue(shugoRegionKey, out var sched))
                    continue;

                var tz = ResolveTimeZone(!string.IsNullOrWhiteSpace(sched.TimeZoneOverride) ? sched.TimeZoneOverride : defaultTzId);
                var nextUtc = ComputeNextOccurrenceUtc(sched, tz, nowUtc);
                if (nextUtc.HasValue)
                {
                    foreach (var timerId in timerIds)
                        result[timerId] = nextUtc.Value;
                }
            }
        }

        // Built-in fallback for Global Daily/Weekly Reset (07:00 UTC = 16:00 KST) when shugo.gg is offline
        if (!result.ContainsKey("tmr-daily-reset"))
        {
            result["tmr-daily-reset"] = TimerChecklistService.ComputeNextDailyResetUtc(nowUtc, normRegion);
        }
        if (!result.ContainsKey("tmr-weekly-reset"))
        {
            result["tmr-weekly-reset"] = TimerChecklistService.ComputeNextWeeklyResetUtc(nowUtc, normRegion);
        }

        return result;
    }

    private static DateTime? ComputeNextOccurrenceUtc(ShugoScheduleEntry sched, TimeZoneInfo tz, DateTime nowUtc)
    {
        if (sched.Type == "hourly")
        {
            var baseHour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
            var candidates = new[]
            {
                baseHour.AddHours(-1).AddMinutes(sched.Minute),
                baseHour.AddMinutes(sched.Minute),
                baseHour.AddHours(1).AddMinutes(sched.Minute)
            };
            var dur = sched.DefaultDurationMinutes;
            foreach (var c in candidates)
            {
                if (dur > 0 && nowUtc >= c && nowUtc < c.AddMinutes(dur))
                    return c;
            }
            return candidates.FirstOrDefault(c => c > nowUtc);
        }

        if (sched.Times.Count == 0)
            return null;

        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), tz);
        var localToday = nowLocal.Date;

        int dayStart = -1;
        int dayEnd = sched.Type == "weekly" ? 8 : 2;

        DateTime? bestActive = null;
        DateTime? bestFuture = null;

        // For grouped weekly timers (e.g. 21:00 / 21:05 / 21:10), use Group 1 (index 0) as the canonical start time
        int timeLimit = sched.Type == "weekly" && sched.Times.Count > 1 && sched.Durations.Count == 0
            ? 1
            : sched.Times.Count;

        for (int d = dayStart; d <= dayEnd; d++)
        {
            var dayDate = localToday.AddDays(d);
            if (sched.Type == "weekly" && sched.Days.Count > 0 && !sched.Days.Contains(dayDate.DayOfWeek))
                continue;

            for (int ti = 0; ti < timeLimit; ti++)
            {
                var (hour, minute) = sched.Times[ti];
                var dur = ti < sched.Durations.Count ? sched.Durations[ti] : sched.DefaultDurationMinutes;
                var occUtc = ConvertLocalToUtcSafe(dayDate.AddHours(hour).AddMinutes(minute), tz);

                if (dur > 0 && nowUtc >= occUtc && nowUtc < occUtc.AddMinutes(dur))
                {
                    if (bestActive is null || occUtc < bestActive.Value)
                        bestActive = occUtc;
                }
                else if (occUtc > nowUtc)
                {
                    if (bestFuture is null || occUtc < bestFuture.Value)
                        bestFuture = occUtc;
                }
            }
        }

        return bestActive ?? bestFuture;
    }

    private static DateTime ConvertLocalToUtcSafe(DateTime unspecifiedLocal, TimeZoneInfo tz)
    {
        var local = DateTime.SpecifyKind(unspecifiedLocal, DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(local))
            local = local.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }

    private static List<DayOfWeek> ParseDays(string? raw)
    {
        var list = new List<DayOfWeek>();
        if (string.IsNullOrWhiteSpace(raw)) return list;
        foreach (var tok in raw.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            switch (tok.Trim().ToLowerInvariant())
            {
                case "sun" or "sunday": list.Add(DayOfWeek.Sunday); break;
                case "mon" or "monday": list.Add(DayOfWeek.Monday); break;
                case "tue" or "tuesday": list.Add(DayOfWeek.Tuesday); break;
                case "wed" or "wednesday": list.Add(DayOfWeek.Wednesday); break;
                case "thu" or "thursday": list.Add(DayOfWeek.Thursday); break;
                case "fri" or "friday": list.Add(DayOfWeek.Friday); break;
                case "sat" or "saturday": list.Add(DayOfWeek.Saturday); break;
            }
        }
        return list;
    }

    private static List<(int Hour, int Minute)> ParseTimes(string? raw)
    {
        var list = new List<(int, int)>();
        if (string.IsNullOrWhiteSpace(raw)) return list;
        foreach (var tok in raw.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = tok.Trim().Split(':');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var h) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) &&
                h is >= 0 and <= 23 && m is >= 0 and <= 59)
            {
                list.Add((h, m));
            }
        }
        return list;
    }

    private static List<int> ParseDurations(string? raw)
    {
        var list = new List<int>();
        if (string.IsNullOrWhiteSpace(raw)) return list;
        foreach (var tok in raw.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(tok.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) && d >= 0)
                list.Add(d);
        }
        return list;
    }

    private static LiveServerBossSnapshot EmptySnapshot(string region, int serverId) => new(
        Spawns: new Dictionary<int, DateTime>(),
        ObservedAtUtc: null,
        ObservedByBoss: new Dictionary<int, DateTime>(),
        GeneratedAtUtc: null,
        Region: region,
        ServerId: serverId);

    private static LiveServerBossSnapshot CloneSnapshot(LiveServerBossSnapshot src) => new(
        Spawns: new Dictionary<int, DateTime>(src.Spawns),
        ObservedAtUtc: src.ObservedAtUtc,
        ObservedByBoss: new Dictionary<int, DateTime>(src.ObservedByBoss),
        GeneratedAtUtc: src.GeneratedAtUtc,
        Region: src.Region,
        ServerId: src.ServerId);

    private static bool TryReadInt32(JsonElement obj, string propName, out int value)
    {
        value = 0;
        if (!obj.TryGetProperty(propName, out var el))
            return false;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value))
            return true;
        if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            return true;
        return false;
    }

    private static bool TryReadUnixTimestampUtc(JsonElement el, bool assumeMilliseconds, out DateTime utc)
    {
        utc = default;
        long raw = 0;
        if (el.ValueKind == JsonValueKind.Number)
        {
            if (!el.TryGetInt64(out raw))
            {
                if (el.TryGetDouble(out var d))
                    raw = (long)Math.Round(d);
                else
                    return false;
            }
        }
        else if (el.ValueKind == JsonValueKind.String)
        {
            if (!long.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out raw))
                return false;
        }
        else
        {
            return false;
        }

        if (raw <= 0)
            return false;

        try
        {
            // Distinguish Unix seconds (~1.7e9) from Unix milliseconds (~1.7e12)
            bool isMs = assumeMilliseconds ? raw >= 100_000_000_000L : raw >= 100_000_000_000L;
            utc = isMs
                ? DateTimeOffset.FromUnixTimeMilliseconds(raw).UtcDateTime
                : DateTimeOffset.FromUnixTimeSeconds(raw).UtcDateTime;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? GetString(JsonElement obj, string propName)
    {
        if (obj.TryGetProperty(propName, out var el) && el.ValueKind == JsonValueKind.String)
            return el.GetString();
        return null;
    }
}
