using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Multi-source server-wide Instance DPS Rankings service (AetherLog v7.20.0).
/// Aggregates real live parses from AbyssLogs API (AbyssLogs / NotMeter) and local
/// AetherLog archived boss kills with transparent DPS meter attribution and PlayNC boss portraits.
/// Zero fabricated parses.
/// </summary>
public sealed class InstanceDpsRankingService : IDisposable
{
    private const string AbyssLogsBaseUrl = "https://api.abysslogs.com/v1";
    private const string AbyssLogsSiteUrl = "https://abysslogs.com";
    private const string UserAgentHeader = "AetherLog/7.20";

    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(3);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly Dictionary<string, string> CanonicalClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gladiator"] = "Gladiator",
        ["templar"] = "Templar",
        ["templer"] = "Templar",
        ["assassin"] = "Assassin",
        ["assassine"] = "Assassin",
        ["ranger"] = "Ranger",
        ["jäger"] = "Ranger",
        ["sorcerer"] = "Sorcerer",
        ["zauberer"] = "Sorcerer",
        ["spiritmaster"] = "Spiritmaster",
        ["elementalist"] = "Spiritmaster",
        ["beschwörer"] = "Spiritmaster",
        ["cleric"] = "Cleric",
        ["kleriker"] = "Cleric",
        ["chanter"] = "Chanter",
        ["kantor"] = "Chanter",
        ["brawler"] = "Brawler",
        ["fighter"] = "Brawler",
        ["raufbold"] = "Brawler"
    };

    private readonly ConfigStore _store;
    private readonly Aion2CatalogService _catalog;
    private readonly HttpClient _http;
    private bool _disposed;

    private readonly ConcurrentDictionary<string, CacheEntry<CatalogSnapshot>> _catalogCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<RemoteRankingsSnapshot>> _remoteCache = new(StringComparer.OrdinalIgnoreCase);

    public InstanceDpsRankingService(ConfigStore store, Aion2CatalogService catalog)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            AllowAutoRedirect = true
        };
        _http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en");
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgentHeader);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _http.Dispose();
    }

    // ==================== PUBLIC API ====================

    public async Task<object> GetCatalogAsync(string? region, CancellationToken ct = default)
    {
        var reg = MapAbyssLogsRegion(region);
        var snap = await GetOrLoadCatalogAsync(reg, ct);

        return new
        {
            ok = true,
            region = reg,
            armoryRegion = MapArmoryRegion(reg),
            abyssLogsOnline = snap.AbyssLogsOnline,
            dungeons = snap.Dungeons,
            bosses = snap.Bosses,
            categories = snap.Categories,
            dungeonsCount = snap.Dungeons.Count,
            bossesCount = snap.Bosses.Count,
            fetchedAtUtc = snap.FetchedAtUtc.ToString("O"),
            error = snap.Error
        };
    }

    public async Task<object> GetRankingsAsync(
        string? region,
        int? dungeonId,
        int? bossMobCode,
        string? className,
        string? meter,
        int minDurationSeconds = 10,
        int limit = 50,
        CancellationToken ct = default)
    {
        var reg = MapAbyssLogsRegion(region);
        var effectiveMinDuration = Math.Max(0, minDurationSeconds);
        var effectiveLimit = Math.Clamp(limit <= 0 ? 50 : limit, 1, 200);
        var normalizedClass = NormalizeClassName(className);
        var meterFilter = NormalizeMeterFilter(meter);

        var catalogSnap = await GetOrLoadCatalogAsync(reg, ct);

        var includeAbyssLogs = meterFilter is "" or "abysslogs";
        var includeAetherLog = meterFilter is "" or "aetherlog";

        RemoteRankingsSnapshot remoteSnap;
        if (includeAbyssLogs)
        {
            remoteSnap = await GetOrLoadRemoteRankingsAsync(
                reg,
                dungeonId,
                bossMobCode,
                normalizedClass,
                effectiveMinDuration,
                effectiveLimit,
                catalogSnap,
                ct);
        }
        else
        {
            remoteSnap = new RemoteRankingsSnapshot(
                AbyssLogsOnline: catalogSnap.AbyssLogsOnline,
                AbyssLogsTotal: 0,
                Entries: Array.Empty<DpsRankingRow>(),
                FetchedAtUtc: DateTimeOffset.UtcNow,
                Error: null);
        }

        var localEntries = includeAetherLog
            ? ExtractLocalAetherLogParses(reg, dungeonId, bossMobCode, normalizedClass, effectiveMinDuration, meterFilter == "aetherlog", catalogSnap)
            : new List<DpsRankingRow>();

        var combined = new List<DpsRankingRow>(remoteSnap.Entries.Count + localEntries.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(DpsRankingRow row)
        {
            if (row.Dps <= 0 || string.IsNullOrWhiteSpace(row.PlayerName))
                return;
            if (row.CombatDuration < effectiveMinDuration)
                return;
            if (!string.IsNullOrEmpty(normalizedClass) &&
                !string.Equals(NormalizeClassName(row.ClassName), normalizedClass, StringComparison.OrdinalIgnoreCase))
                return;

            var dedupKey = string.Create(
                CultureInfo.InvariantCulture,
                $"{row.Meter}|{row.PlayerName.Trim()}|{row.BossMobCode}|{row.BossName.Trim()}|{Math.Round(row.Dps)}|{Math.Round(row.CombatDuration, 1)}");

            if (seen.Add(dedupKey))
                combined.Add(row);
        }

        foreach (var r in remoteSnap.Entries) TryAdd(r);
        foreach (var l in localEntries) TryAdd(l);

        combined.Sort((a, b) =>
        {
            int cmp = b.Dps.CompareTo(a.Dps);
            if (cmp != 0) return cmp;
            return b.TotalDamage.CompareTo(a.TotalDamage);
        });

        int totalMatched = combined.Count;
        int abyssCount = combined.Count(x => string.Equals(x.Meter, "AbyssLogs", StringComparison.OrdinalIgnoreCase));
        int aetherCount = combined.Count(x => string.Equals(x.Meter, "AetherLog", StringComparison.OrdinalIgnoreCase));

        var sliced = combined.Take(effectiveLimit).ToList();
        var ranked = new List<object>(sliced.Count);

        for (int i = 0; i < sliced.Count; i++)
        {
            var e = sliced[i];
            var portraitLookupName = !string.IsNullOrWhiteSpace(e.BossName) ? e.BossName : e.DungeonName;
            var bossIconUrl = !string.IsNullOrWhiteSpace(e.BossIconUrl)
                ? e.BossIconUrl
                : _catalog.ResolveBossOrNpcIconUrl(e.BossMobCode, portraitLookupName);

            ranked.Add(new
            {
                rank = i + 1,
                region = e.Region,
                armoryRegion = MapArmoryRegion(e.Region),
                playerName = e.PlayerName,
                serverName = e.ServerName,
                className = e.ClassName,
                classHint = e.ClassName,
                gearScore = e.GearScore,
                combatPower = e.CombatPower,
                dps = Math.Round(e.Dps, 1),
                totalDamage = e.TotalDamage,
                combatDuration = Math.Round(e.CombatDuration, 2),
                encounterId = e.EncounterId,
                encounterUrl = e.EncounterUrl,
                verified = e.Verified,
                createdAt = e.CreatedAt,
                bossMobCode = e.BossMobCode,
                bossName = e.BossName,
                bossIconUrl,
                dungeonId = e.DungeonId,
                dungeonName = e.DungeonName,
                dungeonTier = e.DungeonTier,
                category = e.Category,
                recorderName = e.RecorderName,
                meter = e.Meter,
                meterBadge = e.MeterBadge,
                source = e.Source,
                sourceUrl = e.SourceUrl
            });
        }

        var sources = new object[]
        {
            new
            {
                id = "abysslogs",
                name = "AbyssLogs API",
                meters = "AbyssLogs / NotMeter",
                status = remoteSnap.AbyssLogsOnline ? "live" : "offline",
                count = abyssCount,
                totalIndexed = remoteSnap.AbyssLogsTotal,
                url = AbyssLogsSiteUrl
            },
            new
            {
                id = "aetherlog",
                name = "AetherLog Local Logs",
                meters = "AetherLog",
                status = "live",
                count = aetherCount,
                totalIndexed = aetherCount,
                url = ""
            }
        };

        return new
        {
            ok = true,
            region = reg,
            armoryRegion = MapArmoryRegion(reg),
            dungeonId,
            bossMobCode,
            className = normalizedClass,
            meter = string.IsNullOrEmpty(meterFilter) ? "all" : meterFilter,
            minDurationSeconds = effectiveMinDuration,
            limit = effectiveLimit,
            total = totalMatched,
            abyssLogsTotal = remoteSnap.AbyssLogsTotal,
            entries = ranked,
            sources,
            fetchedAtUtc = DateTimeOffset.UtcNow.ToString("O"),
            error = remoteSnap.Error
        };
    }

    // ==================== CATALOG LOADING ====================

    private async Task<CatalogSnapshot> GetOrLoadCatalogAsync(string reg, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        if (_catalogCache.TryGetValue(reg, out var cached) && cached.ExpiresAtUtc > now)
            return cached.Value;

        var dungeonsTask = FetchJsonAsync<List<AbyssDungeonRaw>>($"{AbyssLogsBaseUrl}/dungeons?region={Uri.EscapeDataString(reg)}", ct);
        var bossesTask = FetchJsonAsync<List<AbyssBossRaw>>($"{AbyssLogsBaseUrl}/bosses?region={Uri.EscapeDataString(reg)}", ct);

        await Task.WhenAll(dungeonsTask, bossesTask);

        var dungeonsRes = dungeonsTask.Result;
        var bossesRes = bossesTask.Result;
        bool online = dungeonsRes.Ok || bossesRes.Ok;

        var rawDungeons = dungeonsRes.Data ?? new List<AbyssDungeonRaw>();
        var rawBosses = bossesRes.Data ?? new List<AbyssBossRaw>();

        var dungeonById = new Dictionary<int, AbyssDungeonRaw>();
        foreach (var d in rawDungeons)
        {
            if (d.Id > 0)
                dungeonById[d.Id] = d;
        }

        var bossesByDungeon = new Dictionary<int, List<AbyssBossRaw>>();
        var bossByMobCode = new Dictionary<int, CatalogBossDto>();
        var enrichedBosses = new List<CatalogBossDto>(rawBosses.Count);

        foreach (var b in rawBosses)
        {
            if (b.MobCode <= 0 || string.IsNullOrWhiteSpace(b.Name))
                continue;

            dungeonById.TryGetValue(b.DungeonId, out var parentDungeon);
            var dungeonName = parentDungeon?.Name ?? "";
            var dungeonDisplay = !string.IsNullOrWhiteSpace(parentDungeon?.Display)
                ? parentDungeon!.Display
                : (!string.IsNullOrWhiteSpace(dungeonName) && !string.IsNullOrWhiteSpace(b.Tier)
                    ? $"{dungeonName} ({b.Tier})"
                    : dungeonName);

            var category = !string.IsNullOrWhiteSpace(b.Category) ? b.Category : (parentDungeon?.Category ?? "");
            var tier = !string.IsNullOrWhiteSpace(b.Tier) ? b.Tier : (parentDungeon?.Tier ?? "");
            var iconUrl = _catalog.ResolveBossOrNpcIconUrl(b.MobCode, b.Name);

            var dto = new CatalogBossDto(
                MobCode: b.MobCode,
                Name: b.Name.Trim(),
                Category: category.Trim(),
                Tier: tier.Trim(),
                DungeonId: b.DungeonId,
                DungeonName: dungeonName.Trim(),
                DungeonDisplay: dungeonDisplay.Trim(),
                BossIconUrl: iconUrl);

            enrichedBosses.Add(dto);
            bossByMobCode[b.MobCode] = dto;

            if (b.DungeonId > 0)
            {
                if (!bossesByDungeon.TryGetValue(b.DungeonId, out var list))
                {
                    list = new List<AbyssBossRaw>();
                    bossesByDungeon[b.DungeonId] = list;
                }
                list.Add(b);
            }
        }

        var enrichedDungeons = new List<CatalogDungeonDto>(rawDungeons.Count);
        var enrichedDungeonById = new Dictionary<int, CatalogDungeonDto>();

        foreach (var d in rawDungeons)
        {
            if (d.Id <= 0 || string.IsNullOrWhiteSpace(d.Name))
                continue;

            bossesByDungeon.TryGetValue(d.Id, out var dBosses);
            var primaryBoss = dBosses is { Count: > 0 } ? dBosses[0] : null;
            var iconUrl = _catalog.ResolveBossOrNpcIconUrl(
                primaryBoss?.MobCode ?? 0,
                primaryBoss?.Name ?? d.Name);

            var display = !string.IsNullOrWhiteSpace(d.Display)
                ? d.Display.Trim()
                : (!string.IsNullOrWhiteSpace(d.Tier) ? $"{d.Name.Trim()} ({d.Tier.Trim()})" : d.Name.Trim());

            var dto = new CatalogDungeonDto(
                Id: d.Id,
                Name: d.Name.Trim(),
                Tier: (d.Tier ?? "").Trim(),
                Category: (d.Category ?? "").Trim(),
                Display: display,
                BossCount: dBosses?.Count ?? 0,
                PrimaryBossMobCode: primaryBoss?.MobCode ?? 0,
                PrimaryBossName: primaryBoss?.Name?.Trim() ?? "",
                BossIconUrl: iconUrl);

            enrichedDungeons.Add(dto);
            enrichedDungeonById[d.Id] = dto;
        }

        enrichedDungeons.Sort((a, b) =>
        {
            int catCmp = string.Compare(a.Category, b.Category, StringComparison.OrdinalIgnoreCase);
            if (catCmp != 0) return catCmp;
            return string.Compare(a.Display, b.Display, StringComparison.OrdinalIgnoreCase);
        });

        var categories = enrichedDungeons
            .Select(d => d.Category)
            .Concat(enrichedBosses.Select(b => b.Category))
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var snap = new CatalogSnapshot(
            AbyssLogsOnline: online,
            Dungeons: enrichedDungeons,
            Bosses: enrichedBosses,
            Categories: categories,
            DungeonById: enrichedDungeonById,
            BossByMobCode: bossByMobCode,
            FetchedAtUtc: now,
            Error: online ? null : (dungeonsRes.Error ?? bossesRes.Error ?? "AbyssLogs API offline"));

        // Cache live snapshots for full 3 min; short 30s backoff if offline so recovery is fast
        _catalogCache[reg] = new CacheEntry<CatalogSnapshot>(snap, now.Add(online ? CacheTtl : TimeSpan.FromSeconds(30)));
        return snap;
    }

    // ==================== ABYSSLOGS LEADERBOARDS & ENCOUNTERS ====================

    private async Task<RemoteRankingsSnapshot> GetOrLoadRemoteRankingsAsync(
        string reg,
        int? dungeonId,
        int? bossMobCode,
        string normalizedClass,
        int minDurationSeconds,
        int limit,
        CatalogSnapshot catalogSnap,
        CancellationToken ct)
    {
        var cacheKey = string.Create(
            CultureInfo.InvariantCulture,
            $"{reg}|{dungeonId?.ToString(CultureInfo.InvariantCulture) ?? ""}|{bossMobCode?.ToString(CultureInfo.InvariantCulture) ?? ""}|{normalizedClass}|{minDurationSeconds}|{limit}");

        var now = DateTimeOffset.UtcNow;
        if (_remoteCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresAtUtc > now)
            return cached.Value;

        PruneExpiredCache(_remoteCache, now);

        var rows = new List<DpsRankingRow>();
        bool anyOnline = false;
        long totalIndexed = 0;
        string? lastError = null;

        int fetchLimit = Math.Clamp(limit * 2, 50, 100);

        if (bossMobCode.HasValue && bossMobCode.Value > 0)
        {
            // Specific Boss leaderboard
            var lbUrl = BuildLeaderboardUrl(reg, bossMobCode.Value, normalizedClass, fetchLimit);
            var lbRes = await FetchJsonAsync<AbyssLeaderboardResponse>(lbUrl, ct);
            if (lbRes.Ok && lbRes.Data is not null)
            {
                anyOnline = true;
                totalIndexed = lbRes.Data.Total;
                AppendLeaderboardEntries(rows, lbRes.Data.Entries, reg, bossMobCode.Value, dungeonId, catalogSnap);
            }
            else
            {
                lastError = lbRes.Error;
            }

            int validAfterDur = rows.Count(r => r.CombatDuration >= minDurationSeconds);
            if (validAfterDur < Math.Min(15, limit))
            {
                var encUrl = $"{AbyssLogsBaseUrl}/encounters?region={Uri.EscapeDataString(reg)}&boss={bossMobCode.Value}&limit=30";
                var encRes = await FetchJsonAsync<AbyssEncountersResponse>(encUrl, ct);
                if (encRes.Ok && encRes.Data?.Encounters is not null)
                {
                    anyOnline = true;
                    AppendEncounterEntries(rows, encRes.Data.Encounters, reg, bossMobCode, dungeonId, normalizedClass, minDurationSeconds, catalogSnap);
                }
            }
        }
        else if (dungeonId.HasValue && dungeonId.Value > 0)
        {
            // Specific Dungeon: query up to 3 bosses in that dungeon + dungeon encounters in parallel
            var dungeonBosses = catalogSnap.Bosses
                .Where(b => b.DungeonId == dungeonId.Value)
                .Take(3)
                .ToList();

            var lbTasks = dungeonBosses
                .Select(b => (Boss: b, Task: FetchJsonAsync<AbyssLeaderboardResponse>(
                    BuildLeaderboardUrl(reg, b.MobCode, normalizedClass, Math.Clamp(limit, 30, 60)), ct)))
                .ToList();

            var encTask = FetchJsonAsync<AbyssEncountersResponse>(
                $"{AbyssLogsBaseUrl}/encounters?region={Uri.EscapeDataString(reg)}&dungeon={dungeonId.Value}&limit=30", ct);

            await Task.WhenAll(lbTasks.Select(x => (Task)x.Task).Append(encTask));

            foreach (var item in lbTasks)
            {
                var res = item.Task.Result;
                if (res.Ok && res.Data is not null)
                {
                    anyOnline = true;
                    totalIndexed += res.Data.Total;
                    AppendLeaderboardEntries(rows, res.Data.Entries, reg, item.Boss.MobCode, dungeonId, catalogSnap);
                }
                else
                {
                    lastError ??= res.Error;
                }
            }

            var encRes = encTask.Result;
            if (encRes.Ok && encRes.Data?.Encounters is not null)
            {
                anyOnline = true;
                AppendEncounterEntries(rows, encRes.Data.Encounters, reg, null, dungeonId, normalizedClass, minDurationSeconds, catalogSnap);
            }
        }
        else
        {
            // All Instances: fetch global leaderboard + recent verified boss encounters in parallel
            var lbTask = FetchJsonAsync<AbyssLeaderboardResponse>(
                BuildLeaderboardUrl(reg, null, normalizedClass, 100), ct);
            var encTask = FetchJsonAsync<AbyssEncountersResponse>(
                $"{AbyssLogsBaseUrl}/encounters?region={Uri.EscapeDataString(reg)}&limit=40", ct);

            await Task.WhenAll(lbTask, encTask);

            var lbRes = lbTask.Result;
            if (lbRes.Ok && lbRes.Data is not null)
            {
                anyOnline = true;
                totalIndexed = lbRes.Data.Total;
                AppendLeaderboardEntries(rows, lbRes.Data.Entries, reg, null, null, catalogSnap);
            }
            else
            {
                lastError = lbRes.Error;
            }

            var encRes = encTask.Result;
            var hotBossCodes = new List<int>();
            if (encRes.Ok && encRes.Data?.Encounters is not null)
            {
                anyOnline = true;
                AppendEncounterEntries(rows, encRes.Data.Encounters, reg, null, null, normalizedClass, minDurationSeconds, catalogSnap);

                hotBossCodes = encRes.Data.Encounters
                    .Where(e => e.BossMobCode > 0)
                    .GroupBy(e => e.BossMobCode)
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key)
                    .Take(3)
                    .ToList();
            }

            // When minDurationSeconds > 0, unfiltered global leaderboard is mostly <5s burst hits.
            // Enrich with server-wide top parses from the hottest currently-cleared bosses so the
            // All-Instances board always reflects genuine top server DPS with real CP/GS & boss names!
            int validLeaderboardRows = rows.Count(r => r.CombatDuration >= minDurationSeconds && r.CombatPower > 0);
            if (minDurationSeconds > 0 && validLeaderboardRows < Math.Min(25, limit) && hotBossCodes.Count > 0)
            {
                var featuredTasks = hotBossCodes
                    .Select(mob => (Mob: mob, Task: FetchJsonAsync<AbyssLeaderboardResponse>(
                        BuildLeaderboardUrl(reg, mob, normalizedClass, 30), ct)))
                    .ToList();

                await Task.WhenAll(featuredTasks.Select(x => x.Task));

                foreach (var item in featuredTasks)
                {
                    var res = item.Task.Result;
                    if (res.Ok && res.Data is not null)
                    {
                        anyOnline = true;
                        AppendLeaderboardEntries(rows, res.Data.Entries, reg, item.Mob, null, catalogSnap);
                    }
                }
            }
        }

        var snapshot = new RemoteRankingsSnapshot(
            AbyssLogsOnline: anyOnline,
            AbyssLogsTotal: totalIndexed,
            Entries: rows,
            FetchedAtUtc: now,
            Error: anyOnline ? null : (lastError ?? "AbyssLogs API unavailable"));

        _remoteCache[cacheKey] = new CacheEntry<RemoteRankingsSnapshot>(
            snapshot,
            now.Add(anyOnline ? CacheTtl : TimeSpan.FromSeconds(30)));

        return snapshot;
    }

    private static string BuildLeaderboardUrl(string reg, int? bossMobCode, string normalizedClass, int limit)
    {
        var url = $"{AbyssLogsBaseUrl}/leaderboards?region={Uri.EscapeDataString(reg)}&limit={limit}";
        if (bossMobCode.HasValue && bossMobCode.Value > 0)
            url += $"&boss={bossMobCode.Value.ToString(CultureInfo.InvariantCulture)}";
        if (!string.IsNullOrEmpty(normalizedClass))
            url += $"&class={Uri.EscapeDataString(normalizedClass)}";
        return url;
    }

    private static void AppendLeaderboardEntries(
        List<DpsRankingRow> target,
        List<AbyssLeaderboardEntryRaw>? entries,
        string reg,
        int? fallbackBossMobCode,
        int? fallbackDungeonId,
        CatalogSnapshot catalogSnap)
    {
        if (entries is null || entries.Count == 0)
            return;

        CatalogBossDto? fallbackBoss = null;
        if (fallbackBossMobCode.HasValue && fallbackBossMobCode.Value > 0)
            catalogSnap.BossByMobCode.TryGetValue(fallbackBossMobCode.Value, out fallbackBoss);

        CatalogDungeonDto? fallbackDungeon = null;
        if (fallbackDungeonId.HasValue && fallbackDungeonId.Value > 0)
            catalogSnap.DungeonById.TryGetValue(fallbackDungeonId.Value, out fallbackDungeon);
        else if (fallbackBoss is not null && fallbackBoss.DungeonId > 0)
            catalogSnap.DungeonById.TryGetValue(fallbackBoss.DungeonId, out fallbackDungeon);

        foreach (var item in entries)
        {
            if (string.IsNullOrWhiteSpace(item.PlayerName) || item.Dps <= 0)
                continue;

            int mobCode = item.BossMobCode > 0 ? item.BossMobCode : (fallbackBossMobCode ?? 0);
            catalogSnap.BossByMobCode.TryGetValue(mobCode, out var catBoss);
            catBoss ??= fallbackBoss;

            int dId = item.DungeonId > 0 ? item.DungeonId : (catBoss?.DungeonId ?? fallbackDungeonId ?? 0);
            catalogSnap.DungeonById.TryGetValue(dId, out var catDungeon);
            catDungeon ??= fallbackDungeon;

            var bossName = !string.IsNullOrWhiteSpace(item.BossName)
                ? item.BossName.Trim()
                : (catBoss?.Name ?? "");
            var dungeonName = !string.IsNullOrWhiteSpace(item.DungeonName)
                ? item.DungeonName.Trim()
                : (catDungeon?.Name ?? catBoss?.DungeonName ?? "");
            var dungeonTier = !string.IsNullOrWhiteSpace(item.DungeonTier)
                ? item.DungeonTier.Trim()
                : (catBoss?.Tier ?? catDungeon?.Tier ?? "");
            var category = !string.IsNullOrWhiteSpace(item.Category)
                ? item.Category.Trim()
                : (catBoss?.Category ?? catDungeon?.Category ?? "");

            var encId = (item.EncounterId ?? "").Trim();
            var encUrl = !string.IsNullOrEmpty(encId) ? $"{AbyssLogsSiteUrl}/encounter/{Uri.EscapeDataString(encId)}" : "";

            target.Add(new DpsRankingRow(
                Region: !string.IsNullOrWhiteSpace(item.Region) ? item.Region.Trim().ToLowerInvariant() : reg,
                PlayerName: item.PlayerName.Trim(),
                ServerName: (item.ServerName ?? "").Trim(),
                ClassName: NormalizeClassName(item.ClassHint),
                GearScore: item.GearScore,
                CombatPower: item.CombatPower,
                Dps: item.Dps,
                TotalDamage: item.TotalDamage,
                CombatDuration: item.CombatDuration,
                EncounterId: encId,
                EncounterUrl: encUrl,
                Verified: item.Verified,
                CreatedAt: (item.CreatedAt ?? "").Trim(),
                BossMobCode: mobCode,
                BossName: bossName,
                BossIconUrl: catBoss?.BossIconUrl ?? "",
                DungeonId: dId,
                DungeonName: dungeonName,
                DungeonTier: dungeonTier,
                Category: category,
                RecorderName: "",
                Meter: "AbyssLogs",
                MeterBadge: "AbyssLogs / NotMeter",
                Source: "abysslogs",
                SourceUrl: AbyssLogsSiteUrl));
        }
    }

    private static void AppendEncounterEntries(
        List<DpsRankingRow> target,
        List<AbyssEncounterRaw> encounters,
        string reg,
        int? filterBossMobCode,
        int? filterDungeonId,
        string normalizedClass,
        int minDurationSeconds,
        CatalogSnapshot catalogSnap)
    {
        foreach (var enc in encounters)
        {
            if (enc is null || !enc.HasBoss)
                continue;

            if (filterDungeonId.HasValue && filterDungeonId.Value > 0 && enc.DungeonId != filterDungeonId.Value)
                continue;
            if (filterBossMobCode.HasValue && filterBossMobCode.Value > 0 && enc.BossMobCode != filterBossMobCode.Value)
                continue;

            var encId = (enc.Id ?? "").Trim();
            var encUrl = !string.IsNullOrEmpty(encId) ? $"{AbyssLogsSiteUrl}/encounter/{Uri.EscapeDataString(encId)}" : "";
            var encRegion = !string.IsNullOrWhiteSpace(enc.Region) ? enc.Region.Trim().ToLowerInvariant() : reg;

            catalogSnap.BossByMobCode.TryGetValue(enc.BossMobCode, out var catBoss);

            if (enc.Segments is { Count: > 0 })
            {
                foreach (var seg in enc.Segments)
                {
                    if (seg is null || !seg.HasBoss || seg.TopPlayer is null)
                        continue;
                    if (seg.Duration < minDurationSeconds || seg.TopPlayer.Dps <= 0)
                        continue;
                    if (string.IsNullOrWhiteSpace(seg.TopPlayer.Name))
                        continue;

                    var playerClass = NormalizeClassName(seg.TopPlayer.Class);
                    if (!string.IsNullOrEmpty(normalizedClass) &&
                        !string.Equals(playerClass, normalizedClass, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var segBossName = !string.IsNullOrWhiteSpace(seg.Label) ? seg.Label.Trim() : (enc.BossName ?? "").Trim();
                    int segMobCode = string.Equals(segBossName, enc.BossName, StringComparison.OrdinalIgnoreCase)
                        ? enc.BossMobCode
                        : 0;

                    target.Add(new DpsRankingRow(
                        Region: encRegion,
                        PlayerName: seg.TopPlayer.Name.Trim(),
                        ServerName: "",
                        ClassName: playerClass,
                        GearScore: 0,
                        CombatPower: 0,
                        Dps: seg.TopPlayer.Dps,
                        TotalDamage: seg.TopPlayer.TotalDamage,
                        CombatDuration: seg.Duration,
                        EncounterId: encId,
                        EncounterUrl: encUrl,
                        Verified: seg.BossKilled,
                        CreatedAt: (enc.CreatedAt ?? "").Trim(),
                        BossMobCode: segMobCode > 0 ? segMobCode : enc.BossMobCode,
                        BossName: segBossName,
                        BossIconUrl: segMobCode > 0 ? (catBoss?.BossIconUrl ?? "") : "",
                        DungeonId: enc.DungeonId,
                        DungeonName: (enc.DungeonName ?? "").Trim(),
                        DungeonTier: (enc.DungeonTier ?? "").Trim(),
                        Category: (enc.DungeonCategory ?? "").Trim(),
                        RecorderName: (enc.RecorderName ?? "").Trim(),
                        Meter: "AbyssLogs",
                        MeterBadge: "AbyssLogs / NotMeter",
                        Source: "abysslogs",
                        SourceUrl: AbyssLogsSiteUrl));
                }
            }
            else if (enc.TopPlayer is not null && enc.TopPlayer.Dps > 0 && !string.IsNullOrWhiteSpace(enc.TopPlayer.Name))
            {
                double estDuration = enc.TopPlayer.Dps > 0 ? enc.TopPlayer.TotalDamage / enc.TopPlayer.Dps : 0;
                if (estDuration < minDurationSeconds)
                    continue;

                var playerClass = NormalizeClassName(enc.TopPlayer.Class);
                if (!string.IsNullOrEmpty(normalizedClass) &&
                    !string.Equals(playerClass, normalizedClass, StringComparison.OrdinalIgnoreCase))
                    continue;

                target.Add(new DpsRankingRow(
                    Region: encRegion,
                    PlayerName: enc.TopPlayer.Name.Trim(),
                    ServerName: "",
                    ClassName: playerClass,
                    GearScore: 0,
                    CombatPower: 0,
                    Dps: enc.TopPlayer.Dps,
                    TotalDamage: enc.TopPlayer.TotalDamage,
                    CombatDuration: estDuration,
                    EncounterId: encId,
                    EncounterUrl: encUrl,
                    Verified: true,
                    CreatedAt: (enc.CreatedAt ?? "").Trim(),
                    BossMobCode: enc.BossMobCode,
                    BossName: (enc.BossName ?? "").Trim(),
                    BossIconUrl: catBoss?.BossIconUrl ?? "",
                    DungeonId: enc.DungeonId,
                    DungeonName: (enc.DungeonName ?? "").Trim(),
                    DungeonTier: (enc.DungeonTier ?? "").Trim(),
                    Category: (enc.DungeonCategory ?? "").Trim(),
                    RecorderName: (enc.RecorderName ?? "").Trim(),
                    Meter: "AbyssLogs",
                    MeterBadge: "AbyssLogs / NotMeter",
                    Source: "abysslogs",
                    SourceUrl: AbyssLogsSiteUrl));
            }
        }
    }

    // ==================== LOCAL AETHERLOG ARCHIVED BOSS CLEARS ====================

    private List<DpsRankingRow> ExtractLocalAetherLogParses(
        string requestedRegion,
        int? dungeonId,
        int? bossMobCode,
        string normalizedClass,
        int minDurationSeconds,
        bool explicitAetherLogOnly,
        CatalogSnapshot catalogSnap)
    {
        var results = new List<DpsRankingRow>();

        List<EncounterSummaryDto> history;
        UserSettings settings;
        try
        {
            history = _store.GetCombatHistory();
            settings = _store.GetSettings();
        }
        catch
        {
            return results;
        }

        if (history is null || history.Count == 0)
            return results;

        var userRegion = MapAbyssLogsRegion(settings?.DefaultRegion);
        if (!explicitAetherLogOnly && !string.Equals(userRegion, requestedRegion, StringComparison.OrdinalIgnoreCase))
            return results;

        CatalogBossDto? filterBoss = null;
        if (bossMobCode.HasValue && bossMobCode.Value > 0)
            catalogSnap.BossByMobCode.TryGetValue(bossMobCode.Value, out filterBoss);

        CatalogDungeonDto? filterDungeon = null;
        if (dungeonId.HasValue && dungeonId.Value > 0)
            catalogSnap.DungeonById.TryGetValue(dungeonId.Value, out filterDungeon);

        var defaultServer = (settings?.DefaultServer ?? "").Trim();

        foreach (var enc in history)
        {
            if (enc is null || enc.IsDummy || enc.DurationSeconds < minDurationSeconds || enc.PartyTotalDamage <= 0)
                continue;

            var bossName = !string.IsNullOrWhiteSpace(enc.BossName)
                ? enc.BossName.Trim()
                : (!string.IsNullOrWhiteSpace(enc.EncounterName) ? enc.EncounterName.Trim() : enc.InstanceName.Trim());
            var instanceName = !string.IsNullOrWhiteSpace(enc.InstanceName)
                ? enc.InstanceName.Trim()
                : enc.EncounterName.Trim();

            if (string.IsNullOrWhiteSpace(bossName) && string.IsNullOrWhiteSpace(instanceName))
                continue;

            // Match catalog boss/dungeon by name if available
            CatalogBossDto? matchedBoss = catalogSnap.Bosses.FirstOrDefault(b =>
                !string.IsNullOrWhiteSpace(bossName) &&
                (string.Equals(b.Name, bossName, StringComparison.OrdinalIgnoreCase) ||
                 bossName.Contains(b.Name, StringComparison.OrdinalIgnoreCase) ||
                 b.Name.Contains(bossName, StringComparison.OrdinalIgnoreCase)));

            CatalogDungeonDto? matchedDungeon = null;
            if (matchedBoss is not null && matchedBoss.DungeonId > 0)
                catalogSnap.DungeonById.TryGetValue(matchedBoss.DungeonId, out matchedDungeon);
            matchedDungeon ??= catalogSnap.Dungeons.FirstOrDefault(d =>
                !string.IsNullOrWhiteSpace(instanceName) &&
                (string.Equals(d.Name, instanceName, StringComparison.OrdinalIgnoreCase) ||
                 instanceName.Contains(d.Name, StringComparison.OrdinalIgnoreCase)));

            if (bossMobCode.HasValue && bossMobCode.Value > 0)
            {
                bool matchesBoss = (matchedBoss?.MobCode == bossMobCode.Value) ||
                    (filterBoss is not null &&
                     !string.IsNullOrWhiteSpace(bossName) &&
                     (bossName.Contains(filterBoss.Name, StringComparison.OrdinalIgnoreCase) ||
                      filterBoss.Name.Contains(bossName, StringComparison.OrdinalIgnoreCase)));
                if (!matchesBoss)
                    continue;
            }

            if (dungeonId.HasValue && dungeonId.Value > 0)
            {
                bool matchesDungeon = (matchedDungeon?.Id == dungeonId.Value) ||
                    (matchedBoss?.DungeonId == dungeonId.Value) ||
                    (filterDungeon is not null &&
                     !string.IsNullOrWhiteSpace(instanceName) &&
                     (instanceName.Contains(filterDungeon.Name, StringComparison.OrdinalIgnoreCase) ||
                      filterDungeon.Name.Contains(instanceName, StringComparison.OrdinalIgnoreCase)));
                if (!matchesDungeon)
                    continue;
            }

            var bossIconUrl = !string.IsNullOrWhiteSpace(enc.BossIconUrl)
                ? enc.BossIconUrl.Trim()
                : _catalog.ResolveBossOrNpcIconUrl(matchedBoss?.MobCode ?? 0, bossName);

            bool extractedFromCombatants = false;
            if (enc.Combatants is { Count: > 0 })
            {
                foreach (var c in enc.Combatants)
                {
                    if (c is null || string.IsNullOrWhiteSpace(c.Name) || c.Dps <= 0)
                        continue;

                    var cClass = NormalizeClassName(c.ClassName);
                    if (!string.IsNullOrEmpty(normalizedClass) &&
                        !string.Equals(cClass, normalizedClass, StringComparison.OrdinalIgnoreCase))
                        continue;

                    extractedFromCombatants = true;
                    results.Add(new DpsRankingRow(
                        Region: userRegion,
                        PlayerName: c.Name.Trim(),
                        ServerName: defaultServer,
                        ClassName: cClass,
                        GearScore: 0,
                        CombatPower: 0,
                        Dps: c.Dps,
                        TotalDamage: c.TotalDamage > 0 ? c.TotalDamage : (long)Math.Round(c.Dps * enc.DurationSeconds),
                        CombatDuration: enc.DurationSeconds,
                        EncounterId: enc.Id ?? "",
                        EncounterUrl: "",
                        Verified: true,
                        CreatedAt: enc.TimestampUtc ?? "",
                        BossMobCode: matchedBoss?.MobCode ?? 0,
                        BossName: bossName,
                        BossIconUrl: bossIconUrl,
                        DungeonId: matchedDungeon?.Id ?? matchedBoss?.DungeonId ?? 0,
                        DungeonName: instanceName,
                        DungeonTier: matchedBoss?.Tier ?? matchedDungeon?.Tier ?? "",
                        Category: matchedBoss?.Category ?? matchedDungeon?.Category ?? "Dungeon",
                        RecorderName: "AetherLog",
                        Meter: "AetherLog",
                        MeterBadge: "AetherLog (Local)",
                        Source: "aetherlog",
                        SourceUrl: ""));
                }
            }

            if (!extractedFromCombatants && !string.IsNullOrWhiteSpace(enc.TopPlayerName) && enc.TopPlayerDps > 0)
            {
                var topClass = NormalizeClassName(enc.TopPlayerClass);
                if (!string.IsNullOrEmpty(normalizedClass) &&
                    !string.Equals(topClass, normalizedClass, StringComparison.OrdinalIgnoreCase))
                    continue;

                results.Add(new DpsRankingRow(
                    Region: userRegion,
                    PlayerName: enc.TopPlayerName.Trim(),
                    ServerName: defaultServer,
                    ClassName: topClass,
                    GearScore: 0,
                    CombatPower: 0,
                    Dps: enc.TopPlayerDps,
                    TotalDamage: (long)Math.Round(enc.TopPlayerDps * enc.DurationSeconds),
                    CombatDuration: enc.DurationSeconds,
                    EncounterId: enc.Id ?? "",
                    EncounterUrl: "",
                    Verified: true,
                    CreatedAt: enc.TimestampUtc ?? "",
                    BossMobCode: matchedBoss?.MobCode ?? 0,
                    BossName: bossName,
                    BossIconUrl: bossIconUrl,
                    DungeonId: matchedDungeon?.Id ?? matchedBoss?.DungeonId ?? 0,
                    DungeonName: instanceName,
                    DungeonTier: matchedBoss?.Tier ?? matchedDungeon?.Tier ?? "",
                    Category: matchedBoss?.Category ?? matchedDungeon?.Category ?? "Dungeon",
                    RecorderName: "AetherLog",
                    Meter: "AetherLog",
                    MeterBadge: "AetherLog (Local)",
                    Source: "aetherlog",
                    SourceUrl: ""));
            }
        }

        return results;
    }

    // ==================== HTTP & MAPPING HELPERS ====================

    private async Task<FetchResult<T>> FetchJsonAsync<T>(string url, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!res.IsSuccessStatusCode)
                return new FetchResult<T>(false, default, $"HTTP {(int)res.StatusCode}");

            await using var stream = await res.Content.ReadAsStreamAsync(ct);
            var data = await JsonSerializer.DeserializeAsync<T>(stream, JsonOpts, ct);
            return new FetchResult<T>(true, data, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new FetchResult<T>(false, default, ex.Message);
        }
    }

    private static string MapAbyssLogsRegion(string? region)
    {
        var r = (region ?? "").Trim().ToLowerInvariant();
        return r switch
        {
            "eu" or "europe" => "eu",
            "nae" or "naw" or "naev" or "na" or "na-east" or "na-west" or "na_east" or "na_west" => "na",
            "as" or "asia" => "asia",
            "kr" or "korea" => "kr",
            "tw" or "taiwan" => "tw",
            "la" or "sa" or "latam" or "latin-america" or "south-america" => "sa",
            _ => "eu"
        };
    }

    private static string MapArmoryRegion(string? abyssRegion)
    {
        var r = (abyssRegion ?? "").Trim().ToLowerInvariant();
        return r switch
        {
            "na" => "nae",
            "asia" => "as",
            "sa" => "la",
            "kr" => "kr",
            "tw" => "tw",
            _ => "eu"
        };
    }

    private static string NormalizeClassName(string? raw)
    {
        var clean = (raw ?? "").Trim();
        if (string.IsNullOrEmpty(clean) || string.Equals(clean, "all", StringComparison.OrdinalIgnoreCase))
            return "";
        return CanonicalClasses.TryGetValue(clean, out var canonical) ? canonical : clean;
    }

    private static string NormalizeMeterFilter(string? meter)
    {
        var m = (meter ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(m) || m == "all")
            return "";
        if (m.Contains("abyss") || m.Contains("notmeter"))
            return "abysslogs";
        if (m.Contains("aether") || m.Contains("local"))
            return "aetherlog";
        return m;
    }

    private static void PruneExpiredCache<T>(ConcurrentDictionary<string, CacheEntry<T>> cache, DateTimeOffset now)
    {
        if (cache.Count < 80) return;
        foreach (var kv in cache)
        {
            if (kv.Value.ExpiresAtUtc <= now)
                cache.TryRemove(kv.Key, out _);
        }
    }

    // ==================== INTERNAL MODELS ====================

    private sealed record CacheEntry<T>(T Value, DateTimeOffset ExpiresAtUtc);
    private sealed record FetchResult<T>(bool Ok, T? Data, string? Error);

    private sealed record CatalogDungeonDto(
        int Id,
        string Name,
        string Tier,
        string Category,
        string Display,
        int BossCount,
        int PrimaryBossMobCode,
        string PrimaryBossName,
        string BossIconUrl);

    private sealed record CatalogBossDto(
        int MobCode,
        string Name,
        string Category,
        string Tier,
        int DungeonId,
        string DungeonName,
        string DungeonDisplay,
        string BossIconUrl);

    private sealed record CatalogSnapshot(
        bool AbyssLogsOnline,
        List<CatalogDungeonDto> Dungeons,
        List<CatalogBossDto> Bosses,
        List<string> Categories,
        Dictionary<int, CatalogDungeonDto> DungeonById,
        Dictionary<int, CatalogBossDto> BossByMobCode,
        DateTimeOffset FetchedAtUtc,
        string? Error);

    private sealed record RemoteRankingsSnapshot(
        bool AbyssLogsOnline,
        long AbyssLogsTotal,
        IReadOnlyList<DpsRankingRow> Entries,
        DateTimeOffset FetchedAtUtc,
        string? Error);

    private sealed record DpsRankingRow(
        string Region,
        string PlayerName,
        string ServerName,
        string ClassName,
        int GearScore,
        int CombatPower,
        double Dps,
        long TotalDamage,
        double CombatDuration,
        string EncounterId,
        string EncounterUrl,
        bool Verified,
        string CreatedAt,
        int BossMobCode,
        string BossName,
        string BossIconUrl,
        int DungeonId,
        string DungeonName,
        string DungeonTier,
        string Category,
        string RecorderName,
        string Meter,
        string MeterBadge,
        string Source,
        string SourceUrl);

    private sealed class AbyssDungeonRaw
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Tier { get; set; } = "";
        public string Category { get; set; } = "";
        public string Display { get; set; } = "";
    }

    private sealed class AbyssBossRaw
    {
        public int MobCode { get; set; }
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string Tier { get; set; } = "";
        public int DungeonId { get; set; }
    }

    private sealed class AbyssLeaderboardResponse
    {
        public List<AbyssLeaderboardEntryRaw> Entries { get; set; } = new();
        public long Total { get; set; }
        public int Page { get; set; }
        public int Limit { get; set; }
    }

    private sealed class AbyssLeaderboardEntryRaw
    {
        public int Rank { get; set; }
        public string Region { get; set; } = "";
        public string PlayerName { get; set; } = "";
        public string ServerName { get; set; } = "";
        public string ClassHint { get; set; } = "";
        public int GearScore { get; set; }
        public int CombatPower { get; set; }
        public double Dps { get; set; }
        public long TotalDamage { get; set; }
        public double CombatDuration { get; set; }
        public string EncounterId { get; set; } = "";
        public bool Verified { get; set; }
        public string CreatedAt { get; set; } = "";
        public int BossMobCode { get; set; }
        public string BossName { get; set; } = "";
        public int DungeonId { get; set; }
        public string DungeonName { get; set; } = "";
        public string DungeonTier { get; set; } = "";
        public string Category { get; set; } = "";
    }

    private sealed class AbyssEncountersResponse
    {
        public List<AbyssEncounterRaw> Encounters { get; set; } = new();
    }

    private sealed class AbyssEncounterRaw
    {
        public string Id { get; set; } = "";
        public int BossMobCode { get; set; }
        public string BossName { get; set; } = "";
        public string CreatedAt { get; set; } = "";
        public long TotalDamage { get; set; }
        public bool HasBoss { get; set; }
        public string Region { get; set; } = "";
        public string RecorderName { get; set; } = "";
        public int DungeonId { get; set; }
        public string DungeonName { get; set; } = "";
        public string DungeonTier { get; set; } = "";
        public string DungeonCategory { get; set; } = "";
        public AbyssTopPlayerRaw? TopPlayer { get; set; }
        public List<AbyssSegmentRaw> Segments { get; set; } = new();
    }

    private sealed class AbyssSegmentRaw
    {
        public string SegmentId { get; set; } = "";
        public string Label { get; set; } = "";
        public double Duration { get; set; }
        public long TotalDamage { get; set; }
        public bool HasBoss { get; set; }
        public bool BossKilled { get; set; }
        public AbyssTopPlayerRaw? TopPlayer { get; set; }
    }

    private sealed class AbyssTopPlayerRaw
    {
        public string Name { get; set; } = "";
        public string Class { get; set; } = "";
        public long TotalDamage { get; set; }
        public double Dps { get; set; }
    }
}
