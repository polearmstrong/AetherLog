using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Live integration with aion2index.com for Global Combat Power Rankings, Fastest Climbers,
/// Character Progression History (merged with local persisted snapshots in data/character-history.json),
/// and Pet/Wings/Genus Insight lookup.
/// </summary>
public sealed class Aion2IndexService
{
    private const string BaseUrl = "https://aion2index.com";
    private const string PlayNcCdnResources = "https://assets.playnccdn.com/static-aion2-gamedata/resources/";
    private const string LocalHistoryFileName = "character-history.json";
    private const string ChromeUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36";

    private static readonly TimeSpan RankingsCacheTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan HistoryCacheTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan GenusCacheTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DirectoryCacheTtl = TimeSpan.FromHours(6);

    private static readonly Regex NextPushRegex = new(
        @"self\.__next_f\.push\(\[1,""(.*?)""\]\)",
        RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex GameServerKeyRegex = new(
        @"gameServerKey=(\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex CharImgPathRegex = new(
        @"/img/p/(\d+)/(\d+)",
        RegexOptions.Compiled);

    private static readonly Regex ClimberHrefRegex = new(
        @"""href"":""/c/([^/""]+)/([^/""]+)/([^""]+)""",
        RegexOptions.Compiled);

    private static readonly Regex ClassIconRegex = new(
        @"class_icon_([a-z]+)\.png",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex GainNumberRegex = new(
        @"""children"":\[""\+"",""([\d,]+)""\]",
        RegexOptions.Compiled);

    private static readonly Regex NumberCellRegex = new(
        @"""children"":""([\d,]+)""",
        RegexOptions.Compiled);

    private static readonly Regex KpiValueRegex = new(
        @"""children"":""([^""]+)""",
        RegexOptions.Compiled);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly Dictionary<string, string> RegionLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["eu"] = "Europe",
        ["nae"] = "NA East",
        ["naw"] = "NA West",
        ["la"] = "Latin America",
        ["as"] = "Asia"
    };

    private readonly ConfigStore _store;
    private readonly HttpClient _http;
    private readonly object _localHistoryLock = new();
    private readonly SemaphoreSlim _directoryLock = new(1, 1);

    private readonly ConcurrentDictionary<string, CacheEntry<object>> _rankingsCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<object>> _historyCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<object>> _genusCache = new(StringComparer.OrdinalIgnoreCase);

    private volatile ServerDirectorySnapshot? _directoryCache;

    public Aion2IndexService(ConfigStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));

        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            AllowAutoRedirect = true
        };
        _http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(18)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(ChromeUserAgent);
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json, text/html;q=0.9, */*;q=0.8");
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
    }

    // ==================== PUBLIC API ====================

    public async Task<object> GetRankingsAsync(
        string? region,
        string? server,
        string? classKey,
        string? faction,
        string? mode,
        int page = 1,
        int limit = 50,
        CancellationToken ct = default)
    {
        var normRegion = NormalizeRegionParam(region);
        var normClass = NormalizeClassQueryParam(classKey);
        var normFaction = NormalizeFactionParam(faction);
        var normMode = NormalizeMode(mode);
        var safePage = Math.Max(1, page);
        var safeLimit = Math.Clamp(limit <= 0 ? 50 : limit, 1, 100);

        var directory = await EnsureServerDirectoryAsync(ct).ConfigureAwait(false);
        var resolvedServer = ResolveServerEntry(directory, normRegion, server);
        var serverIdParam = resolvedServer is not null
            ? resolvedServer.Id.ToString(CultureInfo.InvariantCulture)
            : (int.TryParse(server?.Trim(), out var rawServerId) && rawServerId > 0
                ? rawServerId.ToString(CultureInfo.InvariantCulture)
                : "");

        // If a server was explicitly matched and no region was supplied, align region for accurate upstream filtering
        var effectiveRegion = !string.IsNullOrEmpty(normRegion)
            ? normRegion
            : (resolvedServer?.Region ?? "");

        var cacheKey = $"{normMode}|r={effectiveRegion}|s={serverIdParam}|c={normClass}|f={normFaction}|p={safePage}|l={safeLimit}";
        if (_rankingsCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            return cached.Value;
        }

        object result;
        if (string.Equals(normMode, "climbers", StringComparison.OrdinalIgnoreCase))
        {
            result = await FetchClimbersAsync(
                directory, effectiveRegion, serverIdParam, normClass, normFaction, safePage, safeLimit, ct).ConfigureAwait(false);
        }
        else
        {
            result = await FetchCombatPowerRankingsAsync(
                directory, effectiveRegion, serverIdParam, normClass, normFaction, safePage, safeLimit, ct).ConfigureAwait(false);
        }

        _rankingsCache[cacheKey] = new CacheEntry<object>(DateTime.UtcNow.Add(RankingsCacheTtl), result);
        PruneCacheIfNeeded(_rankingsCache, 180);
        return result;
    }

    public async Task<object> GetCharacterHistoryAsync(
        string? region,
        string? server,
        string? name,
        int days = 30,
        CancellationToken ct = default)
    {
        var cleanName = (name ?? "").Trim();
        var normRegion = NormalizeRegionParam(region);
        if (string.IsNullOrEmpty(normRegion)) normRegion = "eu";

        var directory = await EnsureServerDirectoryAsync(ct).ConfigureAwait(false);
        var resolvedServer = ResolveServerEntry(directory, normRegion, server);
        var serverSlug = resolvedServer?.Slug ?? SlugifyServer(server);
        var serverDisplay = resolvedServer?.Name ?? NormalizeServerDisplay(server);
        var rangeKey = MapDaysToRangeKey(days);

        if (string.IsNullOrEmpty(cleanName) || string.IsNullOrEmpty(serverSlug))
        {
            return new
            {
                available = false,
                source = "aion2index.com",
                region = normRegion,
                server = serverDisplay,
                serverSlug,
                name = cleanName,
                days,
                range = rangeKey,
                warning = "Missing character name or server.",
                kpi = new
                {
                    cpGained = 0,
                    cpStart = 0,
                    cpCurrent = 0,
                    itemLevelDelta = 0,
                    itemLevelStart = 0,
                    itemLevelCurrent = 0,
                    newPieces = 0,
                    newGearCount = 0,
                    newArcanaCount = 0,
                    newPiecesLabel = "",
                    activeDays = 0,
                    totalDays = days > 0 ? days : 30,
                    lastChangeLabel = "",
                    activityStatus = ""
                },
                series = Array.Empty<object>(),
                milestones = Array.Empty<object>(),
                whatChanged = Array.Empty<object>(),
                localSnapshotCount = 0
            };
        }

        var cacheKey = $"hist|{normRegion}|{serverSlug}|{cleanName.ToLowerInvariant()}|{rangeKey}";
        RemoteHistoryPayload? remote = null;
        if (_historyCache.TryGetValue(cacheKey, out var cached) &&
            cached.ExpiresUtc > DateTime.UtcNow &&
            cached.Value is RemoteHistoryPayload cachedRemote)
        {
            remote = cachedRemote;
        }
        else
        {
            remote = await FetchRemoteHistoryAsync(normRegion, serverSlug, cleanName, rangeKey, ct).ConfigureAwait(false);
            if (remote is not null && remote.Available)
            {
                _historyCache[cacheKey] = new CacheEntry<object>(DateTime.UtcNow.Add(HistoryCacheTtl), remote);
                PruneCacheIfNeeded(_historyCache, 120);
            }
        }

        var localSnapshots = GetLocalSnapshots(normRegion, serverSlug, serverDisplay, cleanName);
        return MergeRemoteAndLocalHistory(
            remote,
            localSnapshots,
            normRegion,
            serverDisplay,
            serverSlug,
            cleanName,
            days,
            rangeKey);
    }

    public void RecordLocalSnapshot(CharacterDetailDto detail)
    {
        if (detail is null || string.IsNullOrWhiteSpace(detail.Name))
            return;

        if (!string.IsNullOrWhiteSpace(detail.Id) &&
            detail.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
            return;

        if (detail.CombatPower <= 0 && detail.Equipment.Count == 0 && detail.DaevanionBoards.Count == 0)
            return;

        var normRegion = NormalizeRegionParam(detail.Region);
        if (string.IsNullOrEmpty(normRegion)) normRegion = "eu";
        var serverDisplay = NormalizeServerDisplay(detail.Server);
        var serverSlug = SlugifyServer(detail.Server);
        var charKey = BuildCharacterStorageKey(normRegion, serverSlug, detail.Name);

        var equipItems = new List<LocalEquipmentSnap>();
        foreach (var eq in detail.Equipment ?? Enumerable.Empty<EquipmentSlotDto>())
        {
            if (eq is null || (eq.ItemId <= 0 && string.IsNullOrWhiteSpace(eq.ItemName)))
                continue;
            equipItems.Add(new LocalEquipmentSnap
            {
                SlotPos = eq.SlotPos,
                Slot = eq.Slot ?? "",
                ItemId = eq.ItemId,
                ItemName = eq.ItemName ?? "",
                Rarity = eq.Rarity ?? "Unique",
                EnchantLevel = eq.EnchantLevel,
                ExceedLevel = eq.ExceedLevel,
                IconUrl = eq.IconUrl ?? "",
                IsArcana = false
            });
        }
        foreach (var arc in detail.Arcanas ?? Enumerable.Empty<EquipmentSlotDto>())
        {
            if (arc is null || (arc.ItemId <= 0 && string.IsNullOrWhiteSpace(arc.ItemName)))
                continue;
            equipItems.Add(new LocalEquipmentSnap
            {
                SlotPos = arc.SlotPos,
                Slot = arc.Slot ?? "Arcana",
                ItemId = arc.ItemId,
                ItemName = arc.ItemName ?? "",
                Rarity = arc.Rarity ?? "Unique",
                EnchantLevel = arc.EnchantLevel,
                ExceedLevel = arc.ExceedLevel,
                IconUrl = arc.IconUrl ?? "",
                IsArcana = true
            });
        }

        var boards = (detail.DaevanionBoards ?? new List<DaevanionBoardSummaryDto>())
            .Where(b => b is not null && !string.IsNullOrWhiteSpace(b.Name))
            .Select(b => new LocalBoardSnap
            {
                BoardId = b.Id,
                Name = b.Name,
                OpenNodeCount = b.OpenNodeCount,
                TotalNodeCount = b.TotalNodeCount,
                IconUrl = b.IconUrl ?? ""
            })
            .ToList();

        var snap = new LocalCharacterSnapshot
        {
            TimestampUtc = DateTime.UtcNow.ToString("O"),
            Name = detail.Name.Trim(),
            Server = serverDisplay,
            ServerSlug = serverSlug,
            ServerId = detail.ServerId,
            Region = normRegion,
            ClassName = detail.ClassName ?? "",
            Level = detail.Level,
            CombatPower = detail.CombatPower,
            ItemLevel = detail.ItemLevel,
            ProfileImageUrl = detail.ProfileImageUrl ?? "",
            Equipment = equipItems,
            DaevanionBoards = boards
        };

        lock (_localHistoryLock)
        {
            try
            {
                var doc = _store.Read(LocalHistoryFileName, () => new LocalHistoryFile());
                doc.Characters ??= new Dictionary<string, List<LocalCharacterSnapshot>>(StringComparer.OrdinalIgnoreCase);

                if (!doc.Characters.TryGetValue(charKey, out var list) || list is null)
                {
                    list = new List<LocalCharacterSnapshot>();
                    doc.Characters[charKey] = list;
                }

                var last = list.Count > 0 ? list[^1] : null;
                if (last is not null && !HasMeaningfulSnapshotDelta(last, snap))
                {
                    return;
                }

                list.Add(snap);
                if (list.Count > 180)
                {
                    list.RemoveRange(0, list.Count - 180);
                }

                _store.Write(LocalHistoryFileName, doc);
            }
            catch
            {
                // Local history persistence must never interrupt Armory profile loading.
            }
        }
    }

    public async Task<object> GetGenusInsightAsync(
        string? region,
        string? server,
        string? name,
        CancellationToken ct = default)
    {
        var cleanName = (name ?? "").Trim();
        var normRegion = NormalizeRegionParam(region);
        if (string.IsNullOrEmpty(normRegion)) normRegion = "eu";

        var directory = await EnsureServerDirectoryAsync(ct).ConfigureAwait(false);
        var resolvedServer = ResolveServerEntry(directory, normRegion, server);
        var serverSlug = resolvedServer?.Slug ?? SlugifyServer(server);
        var serverDisplay = resolvedServer?.Name ?? NormalizeServerDisplay(server);

        if (string.IsNullOrEmpty(cleanName) || string.IsNullOrEmpty(serverSlug))
        {
            return new
            {
                available = false,
                source = "aion2index.com",
                region = normRegion,
                server = serverDisplay,
                serverSlug,
                name = cleanName,
                pet = (object?)null,
                wings = (object?)null,
                genusEntries = Array.Empty<object>(),
                rolledStats = Array.Empty<object>(),
                noteDe = "Charaktername oder Server fehlt für die Abfrage.",
                noteEn = "Character name or server is required for lookup."
            };
        }

        var cacheKey = $"genus|{normRegion}|{serverSlug}|{cleanName.ToLowerInvariant()}";
        if (_genusCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            return cached.Value;
        }

        object? petObj = null;
        object? wingsObj = null;
        var genusEntries = new List<object>();
        var rolledStats = new List<object>();
        var pageFound = false;

        try
        {
            var url = $"{BaseUrl}/c/{Uri.EscapeDataString(normRegion)}/{Uri.EscapeDataString(serverSlug)}/{Uri.EscapeDataString(cleanName)}";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                var html = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var rsc = ExtractRscText(html);
                pageFound = rsc.Length > 200;

                // Parse authentic equipped Pet object if present in RSC payload
                var petJson = ExtractJsonObjectContaining(rsc, "\"slot\":\"Pet\"");
                if (petJson is not null)
                {
                    try
                    {
                        using var pDoc = JsonDocument.Parse(petJson);
                        var pRoot = pDoc.RootElement;
                        var pName = GetStr(pRoot, "name");
                        var pGrade = GetStr(pRoot, "grade");
                        var pIcon = ResolveAssetUrl(GetStr(pRoot, "icon"));
                        var pSub = GetStr(pRoot, "subtitle");
                        var pLevel = ParseLevelFromSubtitle(pSub);
                        if (!string.IsNullOrWhiteSpace(pName))
                        {
                            petObj = new
                            {
                                name = pName,
                                level = pLevel,
                                grade = string.IsNullOrWhiteSpace(pGrade) ? "Common" : pGrade,
                                iconUrl = pIcon,
                                subtitle = pSub
                            };
                        }
                    }
                    catch { }
                }

                // Parse authentic equipped Wings object if present in RSC payload
                var wingJson = ExtractJsonObjectContaining(rsc, "\"slot\":\"Wings\"");
                if (wingJson is not null)
                {
                    try
                    {
                        using var wDoc = JsonDocument.Parse(wingJson);
                        var wRoot = wDoc.RootElement;
                        var wName = GetStr(wRoot, "name");
                        var wGrade = GetStr(wRoot, "grade");
                        var wIcon = ResolveAssetUrl(GetStr(wRoot, "icon"));
                        if (!string.IsNullOrWhiteSpace(wName))
                        {
                            wingsObj = new
                            {
                                name = wName,
                                grade = string.IsNullOrWhiteSpace(wGrade) ? "Unique" : wGrade,
                                iconUrl = wIcon
                            };
                        }
                    }
                    catch { }
                }

                // Check if aion2index ever begins exposing Genus Insight / Understanding arrays
                var genusArrayJson = ExtractJsonArrayAfterKey(rsc, "\"genusInsight\":")
                    ?? ExtractJsonArrayAfterKey(rsc, "\"genus\":")
                    ?? ExtractJsonArrayAfterKey(rsc, "\"petUnderstanding\":");
                if (genusArrayJson is not null)
                {
                    try
                    {
                        using var gDoc = JsonDocument.Parse(genusArrayJson);
                        if (gDoc.RootElement.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in gDoc.RootElement.EnumerateArray())
                            {
                                var gName = GetStr(item, "name");
                                if (string.IsNullOrWhiteSpace(gName)) continue;
                                genusEntries.Add(new
                                {
                                    name = gName,
                                    level = GetInt(item, "level"),
                                    maxLevel = GetInt(item, "maxLevel"),
                                    stats = ExtractStringList(item, "stats")
                                });
                            }
                        }
                    }
                    catch { }
                }
            }
        }
        catch
        {
            // Network timeout or character not indexed -> return honest unavailable payload below
        }

        var hasGenusStats = genusEntries.Count > 0 || rolledStats.Count > 0;
        var result = new
        {
            available = hasGenusStats,
            profileIndexed = pageFound,
            source = "aion2index.com",
            region = normRegion,
            server = serverDisplay,
            serverSlug,
            name = cleanName,
            pet = petObj,
            wings = wingsObj,
            genusEntries,
            rolledStats,
            noteDe = hasGenusStats
                ? "Gattungs-Verständnis live von aion2index.com geladen."
                : "PlayNC Armory & aion2index.com stellen aktuell keine individuellen Gattungs-Verständnis-Stufen oder gewürfelten Pet-Werte öffentlich bereit. Ausgerüstetes Pet & Flügel wurden live geprüft.",
            noteEn = hasGenusStats
                ? "Genus Insight loaded live from aion2index.com."
                : "PlayNC Armory & aion2index.com currently do not publish private Genus Insight levels or rolled pet stats. Equipped Pet & Wings were checked live."
        };

        _genusCache[cacheKey] = new CacheEntry<object>(DateTime.UtcNow.Add(GenusCacheTtl), result);
        PruneCacheIfNeeded(_genusCache, 120);
        return result;
    }

    // ==================== RANKINGS IMPLEMENTATION ====================

    private async Task<object> FetchCombatPowerRankingsAsync(
        ServerDirectorySnapshot directory,
        string region,
        string serverIdParam,
        string classParam,
        string factionParam,
        int page,
        int limit,
        CancellationToken ct)
    {
        var qs = new List<string>();
        if (!string.IsNullOrEmpty(region)) qs.Add($"region={Uri.EscapeDataString(region)}");
        if (!string.IsNullOrEmpty(serverIdParam)) qs.Add($"server={Uri.EscapeDataString(serverIdParam)}");
        if (!string.IsNullOrEmpty(classParam)) qs.Add($"class={Uri.EscapeDataString(classParam)}");
        if (!string.IsNullOrEmpty(factionParam)) qs.Add($"race={Uri.EscapeDataString(factionParam)}");
        if (page > 1) qs.Add($"page={page}");

        var url = $"{BaseUrl}/api/rankings" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");
        var nowUtc = DateTime.UtcNow;

        try
        {
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var payload = JsonSerializer.Deserialize<Aion2IndexRankingsResponse>(json, JsonOpts);

            var rawRows = payload?.Rows ?? new List<Aion2IndexRankingRow>();
            var rows = rawRows
                .Take(limit)
                .Select(r => NormalizeRankingRow(r, directory, nowUtc))
                .ToList();

            var filteredTotal = payload?.Total ?? rows.Count;
            var totalRanked = directory.TotalRanked > 0 ? directory.TotalRanked : filteredTotal;
            var serversForRegion = FilterServersForRegion(directory.Servers, region);

            return new
            {
                totalRanked,
                filteredTotal,
                serversCount = directory.Servers.Count > 0 ? directory.Servers.Count : 106,
                regionsCount = directory.RegionsCount > 0 ? directory.RegionsCount : 5,
                topRefresh = "Hourly",
                mode = "power",
                page = payload?.Page ?? page,
                pages = payload?.Pages ?? 1,
                limit,
                source = "aion2index.com",
                fetchedAtUtc = nowUtc.ToString("O"),
                servers = serversForRegion,
                rows
            };
        }
        catch (Exception ex)
        {
            return new
            {
                totalRanked = directory.TotalRanked,
                filteredTotal = 0,
                serversCount = directory.Servers.Count > 0 ? directory.Servers.Count : 106,
                regionsCount = directory.RegionsCount > 0 ? directory.RegionsCount : 5,
                topRefresh = "Hourly",
                mode = "power",
                page,
                pages = 1,
                limit,
                source = "aion2index.com",
                fetchedAtUtc = nowUtc.ToString("O"),
                error = $"Failed to fetch rankings from aion2index.com: {ex.Message}",
                servers = FilterServersForRegion(directory.Servers, region),
                rows = Array.Empty<object>()
            };
        }
    }

    private async Task<object> FetchClimbersAsync(
        ServerDirectorySnapshot directory,
        string region,
        string serverIdParam,
        string classParam,
        string factionParam,
        int page,
        int limit,
        CancellationToken ct)
    {
        var qs = new List<string>();
        if (!string.IsNullOrEmpty(region)) qs.Add($"region={Uri.EscapeDataString(region)}");
        if (!string.IsNullOrEmpty(serverIdParam)) qs.Add($"server={Uri.EscapeDataString(serverIdParam)}");
        if (!string.IsNullOrEmpty(classParam)) qs.Add($"class={Uri.EscapeDataString(classParam)}");
        if (!string.IsNullOrEmpty(factionParam)) qs.Add($"race={Uri.EscapeDataString(factionParam)}");
        if (page > 1) qs.Add($"page={page}");

        var url = $"{BaseUrl}/rankings/climbers" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");
        var nowUtc = DateTime.UtcNow;

        try
        {
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                var html = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var rsc = ExtractRscText(html);
                var parsed = ParseClimbersFromRsc(rsc, directory);
                if (parsed.Count > 0)
                {
                    var sliced = parsed.Take(limit).ToList();
                    return new
                    {
                        totalRanked = directory.TotalRanked > 0 ? directory.TotalRanked : sliced.Count,
                        filteredTotal = parsed.Count,
                        serversCount = directory.Servers.Count > 0 ? directory.Servers.Count : 106,
                        regionsCount = directory.RegionsCount > 0 ? directory.RegionsCount : 5,
                        topRefresh = "Hourly",
                        mode = "climbers",
                        page,
                        pages = 1,
                        limit,
                        source = "aion2index.com",
                        fetchedAtUtc = nowUtc.ToString("O"),
                        servers = FilterServersForRegion(directory.Servers, region),
                        rows = sliced
                    };
                }
            }
        }
        catch
        {
            // Fall through to live /api/rankings sorted by 7-day combat power gain
        }

        // Honest live fallback: fetch top Combat Power rankings and sort by real weekChange descending
        var powerQs = new List<string>();
        if (!string.IsNullOrEmpty(region)) powerQs.Add($"region={Uri.EscapeDataString(region)}");
        if (!string.IsNullOrEmpty(serverIdParam)) powerQs.Add($"server={Uri.EscapeDataString(serverIdParam)}");
        if (!string.IsNullOrEmpty(classParam)) powerQs.Add($"class={Uri.EscapeDataString(classParam)}");
        if (!string.IsNullOrEmpty(factionParam)) powerQs.Add($"race={Uri.EscapeDataString(factionParam)}");
        if (page > 1) powerQs.Add($"page={page}");

        var fallbackUrl = $"{BaseUrl}/api/rankings" + (powerQs.Count > 0 ? "?" + string.Join("&", powerQs) : "");
        try
        {
            using var resp = await _http.GetAsync(fallbackUrl, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var payload = JsonSerializer.Deserialize<Aion2IndexRankingsResponse>(json, JsonOpts);
            var sorted = (payload?.Rows ?? new List<Aion2IndexRankingRow>())
                .OrderByDescending(r => r.WeekChange ?? 0)
                .Take(limit)
                .Select((r, idx) =>
                {
                    r.Rank = ((page - 1) * limit) + idx + 1;
                    return NormalizeRankingRow(r, directory, nowUtc);
                })
                .ToList();

            return new
            {
                totalRanked = directory.TotalRanked > 0 ? directory.TotalRanked : (payload?.Total ?? sorted.Count),
                filteredTotal = payload?.Total ?? sorted.Count,
                serversCount = directory.Servers.Count > 0 ? directory.Servers.Count : 106,
                regionsCount = directory.RegionsCount > 0 ? directory.RegionsCount : 5,
                topRefresh = "Hourly",
                mode = "climbers",
                page,
                pages = payload?.Pages ?? 1,
                limit,
                source = "aion2index.com",
                fetchedAtUtc = nowUtc.ToString("O"),
                servers = FilterServersForRegion(directory.Servers, region),
                rows = sorted
            };
        }
        catch (Exception ex)
        {
            return new
            {
                totalRanked = directory.TotalRanked,
                filteredTotal = 0,
                serversCount = directory.Servers.Count > 0 ? directory.Servers.Count : 106,
                regionsCount = directory.RegionsCount > 0 ? directory.RegionsCount : 5,
                topRefresh = "Hourly",
                mode = "climbers",
                page,
                pages = 1,
                limit,
                source = "aion2index.com",
                fetchedAtUtc = nowUtc.ToString("O"),
                error = $"Failed to fetch fastest climbers: {ex.Message}",
                servers = FilterServersForRegion(directory.Servers, region),
                rows = Array.Empty<object>()
            };
        }
    }

    private static List<object> ParseClimbersFromRsc(string rsc, ServerDirectorySnapshot directory)
    {
        var results = new List<object>();
        if (string.IsNullOrWhiteSpace(rsc))
            return results;

        // Index RSC lines by their hex/decimal chunk id (e.g. "3f:[...]") so $L references resolve cleanly
        var lineMap = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var rawLine in rsc.Split('\n'))
        {
            var colonIdx = rawLine.IndexOf(':');
            if (colonIdx <= 0 || colonIdx > 8) continue;
            var key = rawLine[..colonIdx].Trim();
            if (key.Length > 0 && !lineMap.ContainsKey(key))
            {
                lineMap[key] = rawLine[(colonIdx + 1)..];
            }
        }

        // Find every character link in the climbers table in rank order
        var hrefMatches = ClimberHrefRegex.Matches(rsc);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rank = 0;

        foreach (Match hm in hrefMatches)
        {
            var rowRegion = hm.Groups[1].Value.Trim().ToLowerInvariant();
            var rowServerSlug = hm.Groups[2].Value.Trim().ToLowerInvariant();
            var rowName = Uri.UnescapeDataString(hm.Groups[3].Value.Trim());
            var dedupeKey = $"{rowRegion}/{rowServerSlug}/{rowName}";
            if (!seen.Add(dedupeKey)) continue;

            // Gather surrounding RSC window (and follow $Lxx cell refs from the same <tr>)
            var start = Math.Max(0, hm.Index - 200);
            var end = Math.Min(rsc.Length, hm.Index + 2200);
            var snippet = rsc[start..end];
            var lineEnd = snippet.IndexOf('\n', Math.Min(snippet.Length, hm.Index - start));
            var trLine = lineEnd > 0 ? snippet[..lineEnd] : snippet;

            var expanded = new StringBuilder(trLine);
            foreach (Match lref in Regex.Matches(trLine, @"""\$L([0-9a-f]+)"""))
            {
                var refId = lref.Groups[1].Value;
                if (lineMap.TryGetValue(refId, out var target))
                {
                    expanded.Append(' ').Append(target);
                }
            }
            var rowBlob = expanded.ToString();

            var srvEntry = ResolveServerEntry(directory, rowRegion, rowServerSlug);
            var serverId = srvEntry?.Id ?? 0;
            var serverName = srvEntry?.Name ?? ToTitleCase(rowServerSlug);
            var raceId = srvEntry?.RaceId ?? 0;
            var faction = raceId == 1 ? "Elyos" : raceId == 2 ? "Asmodian" : "";

            // Avatar / serverId from /img/p/{serverId}/{charKey}
            var profileImg = "";
            var imgMatch = CharImgPathRegex.Match(rowBlob);
            if (imgMatch.Success)
            {
                if (serverId == 0 && int.TryParse(imgMatch.Groups[1].Value, out var parsedSrvId))
                    serverId = parsedSrvId;
                profileImg = $"https://profileimg.plaync.com/game_profile_images/aion2global/images?gameServerKey={imgMatch.Groups[1].Value}&charKey={imgMatch.Groups[2].Value}";
                if (raceId == 0 && serverId > 0)
                {
                    raceId = serverId >= 2000 ? 2 : 1;
                    faction = raceId == 1 ? "Elyos" : "Asmodian";
                }
            }

            // Class from class_icon_{slug}.png
            var rawClass = "";
            var clsMatch = ClassIconRegex.Match(rowBlob);
            if (clsMatch.Success)
            {
                rawClass = clsMatch.Groups[1].Value.ToUpperInvariant();
            }
            var className = MapClassKeyToDisplay(rawClass);
            var classKeyNorm = NormalizeClassKeyOutput(rawClass, className);

            // Delta7d from ["+","321,096"]
            var delta7d = 0;
            var gainMatch = GainNumberRegex.Match(rowBlob);
            if (gainMatch.Success)
            {
                delta7d = ParseFormattedInt(gainMatch.Groups[1].Value);
            }

            // Numeric cells: Item Level (~1,000-9,999) and Combat Power (~10,000-999,999)
            var itemLevel = 0;
            var combatPower = 0;
            foreach (Match numMatch in NumberCellRegex.Matches(rowBlob))
            {
                var v = ParseFormattedInt(numMatch.Groups[1].Value);
                if (v >= 1000 && v <= 9999 && itemLevel == 0)
                {
                    itemLevel = v;
                }
                else if (v >= 10000 && combatPower == 0)
                {
                    combatPower = v;
                }
            }

            // Drivers tags (Gear, Daevanion, Level, Arcana, Titles)
            var drivers = new List<string>();
            foreach (var driver in new[] { "Gear", "Daevanion", "Level", "Arcana", "Titles" })
            {
                if (rowBlob.Contains($"\"children\":\"{driver}\"", StringComparison.Ordinal))
                    drivers.Add(driver);
            }

            rank++;
            results.Add(new
            {
                rank,
                id = 0L,
                name = rowName,
                region = rowRegion,
                regionLabel = GetRegionLabel(rowRegion),
                serverId,
                serverName,
                serverSlug = rowServerSlug,
                raceId,
                faction,
                classKey = classKeyNorm,
                className,
                level = 45,
                itemLevel,
                combatPower,
                delta7d,
                profileImage = profileImg,
                lastInfoAt = "",
                updatedAgo = "7d",
                gainDrivers = drivers
            });
        }

        return results;
    }

    private static object NormalizeRankingRow(Aion2IndexRankingRow r, ServerDirectorySnapshot directory, DateTime nowUtc)
    {
        var rowRegion = (r.Region ?? "eu").Trim().ToLowerInvariant();
        var serverSlug = !string.IsNullOrWhiteSpace(r.ServerSlug)
            ? r.ServerSlug.Trim().ToLowerInvariant()
            : SlugifyServer(r.ServerName);

        var serverId = ExtractServerIdFromProfileImage(r.ProfileImage);
        if (serverId == 0)
        {
            var srv = ResolveServerEntry(directory, rowRegion, serverSlug);
            if (srv is not null) serverId = srv.Id;
        }

        var className = MapClassKeyToDisplay(r.ClassKey);
        var classKeyNorm = NormalizeClassKeyOutput(r.ClassKey, className);
        var faction = r.RaceId == 1 ? "Elyos" : r.RaceId == 2 ? "Asmodian" : "";

        return new
        {
            rank = r.Rank,
            id = r.Id,
            name = r.Name ?? "",
            region = rowRegion,
            regionLabel = GetRegionLabel(rowRegion),
            serverId,
            serverName = NormalizeServerDisplay(r.ServerName),
            serverSlug,
            raceId = r.RaceId,
            faction,
            classKey = classKeyNorm,
            className,
            level = r.Level,
            itemLevel = r.ItemLevel,
            combatPower = r.CombatPower,
            delta7d = r.WeekChange ?? 0,
            profileImage = ResolveAssetUrl(r.ProfileImage),
            lastInfoAt = r.LastInfoAt ?? "",
            updatedAgo = FormatRelativeTime(r.LastInfoAt, nowUtc),
            gainDrivers = Array.Empty<string>()
        };
    }

    // ==================== HISTORY PARSING & LOCAL MERGE ====================

    private async Task<RemoteHistoryPayload?> FetchRemoteHistoryAsync(
        string region,
        string serverSlug,
        string name,
        string rangeKey,
        CancellationToken ct)
    {
        var url = $"{BaseUrl}/c/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(serverSlug)}/{Uri.EscapeDataString(name)}/history?range={Uri.EscapeDataString(rangeKey)}";
        try
        {
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return null;

            var html = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var rsc = ExtractRscText(html);
            if (string.IsNullOrWhiteSpace(rsc))
                return null;

            return ParseRemoteHistoryFromRsc(rsc, region, serverSlug, name);
        }
        catch
        {
            return null;
        }
    }

    private static RemoteHistoryPayload? ParseRemoteHistoryFromRsc(
        string rsc,
        string region,
        string serverSlug,
        string name)
    {
        var mainJson = ExtractJsonObjectAfterKey(rsc, "\"main\":");
        if (mainJson is null)
            return null;

        var payload = new RemoteHistoryPayload { Available = true };

        // 1. Parse profile header if present
        var profileJson = ExtractJsonObjectAfterKey(rsc, "\"profile\":");
        if (profileJson is not null)
        {
            try
            {
                using var pDoc = JsonDocument.Parse(profileJson);
                var p = pDoc.RootElement;
                payload.ProfileName = GetStr(p, "name");
                payload.AvatarUrl = ResolveAssetUrl(GetStr(p, "avatar"));
                payload.ClassKey = GetStr(p, "classKey");
                payload.ClassName = MapClassKeyToDisplay(GetStr(p, "className") is { Length: > 0 } cn ? cn : payload.ClassKey);
                payload.Level = GetInt(p, "level");
                payload.CurrentCombatPower = GetInt(p, "combatPower");
                payload.ServerName = NormalizeServerDisplay(GetStr(p, "server"));
            }
            catch { }
        }

        // 2. Parse main CP daily series
        try
        {
            using var mDoc = JsonDocument.Parse(mainJson);
            var m = mDoc.RootElement;
            payload.StartCombatPower = GetInt(m, "start");
            if (m.TryGetProperty("days", out var daysEl) && daysEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in daysEl.EnumerateArray())
                {
                    payload.Series.Add(new HistoryDayPoint
                    {
                        Day = GetStr(d, "day"),
                        State = GetStr(d, "state"),
                        CombatPower = GetInt(d, "best"),
                        Gain = GetInt(d, "gain"),
                        Changes = GetInt(d, "changes"),
                        Pieces = GetInt(d, "pieces"),
                        Source = "aion2index"
                    });
                }
            }
        }
        catch { }

        // 3. Parse callouts / milestones
        var calloutsJson = ExtractJsonArrayAfterKey(rsc, "\"callouts\":");
        if (calloutsJson is not null)
        {
            try
            {
                using var cDoc = JsonDocument.Parse(calloutsJson);
                if (cDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in cDoc.RootElement.EnumerateArray())
                    {
                        var idx = GetInt(c, "index");
                        var dayStr = idx >= 0 && idx < payload.Series.Count ? payload.Series[idx].Day : "";
                        var cpAt = idx >= 0 && idx < payload.Series.Count ? payload.Series[idx].CombatPower : 0;

                        var pieces = new List<HistoryPieceSwap>();
                        if (c.TryGetProperty("pieces", out var pArr) && pArr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var pItem in pArr.EnumerateArray())
                            {
                                pieces.Add(ParsePieceSwapElement(pItem));
                            }
                        }

                        payload.Milestones.Add(new HistoryMilestone
                        {
                            Index = idx,
                            Day = dayStr,
                            CombatPower = cpAt,
                            Gain = GetInt(c, "gain"),
                            Text = GetStr(c, "text"),
                            Short = GetStr(c, "short"),
                            Pieces = pieces
                        });
                    }
                }
            }
            catch { }
        }

        // 4. Parse whatChanged day-by-day entries
        var entriesJson = ExtractJsonArrayAfterKey(rsc, "\"entries\":");
        if (entriesJson is not null)
        {
            try
            {
                using var eDoc = JsonDocument.Parse(entriesJson);
                if (eDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var e in eDoc.RootElement.EnumerateArray())
                    {
                        var entry = new HistoryChangeEntry
                        {
                            Kind = GetStr(e, "kind"),
                            Day = GetStr(e, "day"),
                            From = GetStr(e, "from"),
                            To = GetStr(e, "to"),
                            Gain = GetInt(e, "gain"),
                            Big = GetBool(e, "big"),
                            Swaps = GetInt(e, "swaps"),
                            Note = GetStr(e, "note"),
                            Source = "aion2index"
                        };

                        if (e.TryGetProperty("moments", out var momArr) && momArr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var mom in momArr.EnumerateArray())
                            {
                                var mObj = new HistoryMoment
                                {
                                    At = GetStr(mom, "at"),
                                    Level = mom.TryGetProperty("level", out var lvlEl) && lvlEl.ValueKind == JsonValueKind.Number
                                        ? lvlEl.GetInt32()
                                        : null
                                };

                                if (mom.TryGetProperty("gear", out var gearArr) && gearArr.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (var g in gearArr.EnumerateArray())
                                        mObj.Gear.Add(ParsePieceSwapElement(g));
                                }
                                if (mom.TryGetProperty("arcana", out var arcArr) && arcArr.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (var a in arcArr.EnumerateArray())
                                        mObj.Arcana.Add(ParsePieceSwapElement(a));
                                }
                                if (mom.TryGetProperty("upgrades", out var upArr) && upArr.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (var u in upArr.EnumerateArray())
                                        mObj.Upgrades.Add(ParsePieceSwapElement(u));
                                }
                                if (mom.TryGetProperty("boards", out var bArr) && bArr.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (var b in bArr.EnumerateArray())
                                    {
                                        mObj.Boards.Add(new HistoryBoardDelta
                                        {
                                            Name = GetStr(b, "name"),
                                            IconUrl = ResolveAssetUrl(GetStr(b, "icon")),
                                            From = GetInt(b, "from"),
                                            Open = GetInt(b, "open"),
                                            Total = GetInt(b, "total")
                                        });
                                    }
                                }

                                entry.Moments.Add(mObj);
                            }
                        }

                        payload.WhatChanged.Add(entry);
                    }
                }
            }
            catch { }
        }

        // 5. Parse KPI summary cards from RSC text
        ExtractKpiCardValues(rsc, payload);

        // Compute derived KPI fallbacks if any card wasn't matched directly
        if (payload.Series.Count > 0)
        {
            var latestCp = payload.Series[^1].CombatPower;
            if (payload.CurrentCombatPower <= 0) payload.CurrentCombatPower = latestCp;
            if (payload.CpGained == 0 && payload.StartCombatPower > 0 && latestCp > 0)
                payload.CpGained = latestCp - payload.StartCombatPower;
            if (payload.TotalDays == 0) payload.TotalDays = payload.Series.Count;
            if (payload.ActiveDays == 0)
                payload.ActiveDays = payload.Series.Count(d => string.Equals(d.State, "active", StringComparison.OrdinalIgnoreCase));
        }

        if (payload.NewPieces == 0)
        {
            int gearCnt = 0, arcCnt = 0;
            foreach (var entry in payload.WhatChanged)
            {
                foreach (var mom in entry.Moments)
                {
                    gearCnt += mom.Gear.Count;
                    arcCnt += mom.Arcana.Count;
                }
            }
            payload.NewGearCount = gearCnt;
            payload.NewArcanaCount = arcCnt;
            payload.NewPieces = gearCnt + arcCnt;
        }

        return payload;
    }

    private static void ExtractKpiCardValues(string rsc, RemoteHistoryPayload payload)
    {
        // "Combat power gained" -> "+50,866", "from 251,441"
        if (TryExtractKpiPair(rsc, "Combat power gained", out var cpVal, out var cpSub))
        {
            payload.CpGained = ParseSignedFormattedInt(cpVal);
            if (payload.StartCombatPower <= 0)
            {
                var m = Regex.Match(cpSub, @"[\d,]+");
                if (m.Success) payload.StartCombatPower = ParseFormattedInt(m.Value);
            }
        }

        // "Item level" -> either "+113" ("from 3,753") OR current value "3,866" when no baseline delta exists
        if (TryExtractKpiPair(rsc, "Item level", out var ilVal, out var ilSub))
        {
            var trimmedIl = ilVal.Trim();
            var isSignedDelta = trimmedIl.StartsWith('+') || trimmedIl.StartsWith('-') || trimmedIl.StartsWith('−');
            if (isSignedDelta)
            {
                payload.ItemLevelDelta = ParseSignedFormattedInt(trimmedIl);
                var m = Regex.Match(ilSub, @"[\d,]+");
                if (m.Success)
                {
                    payload.ItemLevelStart = ParseFormattedInt(m.Value);
                    payload.ItemLevelCurrent = payload.ItemLevelStart + payload.ItemLevelDelta;
                }
            }
            else
            {
                var currentIl = ParseFormattedInt(trimmedIl);
                payload.ItemLevelCurrent = currentIl;
                var m = Regex.Match(ilSub, @"from\s+([\d,]+)", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    payload.ItemLevelStart = ParseFormattedInt(m.Groups[1].Value);
                    payload.ItemLevelDelta = currentIl - payload.ItemLevelStart;
                }
                else
                {
                    payload.ItemLevelStart = currentIl;
                    payload.ItemLevelDelta = 0;
                }
            }
        }

        // "New pieces" -> "11", "7 gear, 4 Arcana"
        if (TryExtractKpiPair(rsc, "New pieces", out var npVal, out var npSub))
        {
            payload.NewPieces = ParseFormattedInt(npVal);
            payload.NewPiecesLabel = npSub;
            var gm = Regex.Match(npSub, @"(\d+)\s*gear", RegexOptions.IgnoreCase);
            var am = Regex.Match(npSub, @"(\d+)\s*arcana", RegexOptions.IgnoreCase);
            if (gm.Success) payload.NewGearCount = ParseFormattedInt(gm.Groups[1].Value);
            if (am.Success) payload.NewArcanaCount = ParseFormattedInt(am.Groups[1].Value);
        }

        // "Active days" -> "23 / 31" or "23"
        if (TryExtractKpiPair(rsc, "Active days", out var adVal, out var adSub))
        {
            var nums = Regex.Matches(adVal + " " + adSub, @"\d+");
            if (nums.Count >= 1) payload.ActiveDays = ParseFormattedInt(nums[0].Value);
            if (nums.Count >= 2) payload.TotalDays = ParseFormattedInt(nums[1].Value);
        }

        // "Last change" -> "9 min ago", "Active"
        if (TryExtractKpiPair(rsc, "Last change", out var lcVal, out var lcSub))
        {
            payload.LastChangeLabel = lcVal;
            payload.ActivityStatus = lcSub;
        }
    }

    private static bool TryExtractKpiPair(string rsc, string label, out string value, out string subtitle)
    {
        value = "";
        subtitle = "";
        var marker = $"\"children\":\"{label}\"";
        var idx = rsc.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return false;

        var sliceStart = idx + marker.Length;
        var sliceLen = Math.Min(950, rsc.Length - sliceStart);
        var slice = rsc.Substring(sliceStart, sliceLen);

        var matches = KpiValueRegex.Matches(slice);
        var collected = new List<string>();
        foreach (Match m in matches)
        {
            var txt = m.Groups[1].Value.Trim();
            if (string.IsNullOrEmpty(txt) || txt == "$" || txt.StartsWith("$L", StringComparison.Ordinal))
                continue;
            collected.Add(txt);
            if (collected.Count >= 2) break;
        }

        if (collected.Count == 0) return false;
        value = collected[0];
        subtitle = collected.Count > 1 ? collected[1] : "";
        return true;
    }

    private static HistoryPieceSwap ParsePieceSwapElement(JsonElement el)
    {
        return new HistoryPieceSwap
        {
            At = GetStr(el, "at"),
            SlotPos = GetInt(el, "slotPos"),
            Slot = GetStr(el, "slot"),
            Arcana = GetBool(el, "arcana"),
            Before = el.TryGetProperty("before", out var bEl) && bEl.ValueKind == JsonValueKind.Object
                ? ParsePieceItem(bEl)
                : null,
            After = el.TryGetProperty("after", out var aEl) && aEl.ValueKind == JsonValueKind.Object
                ? ParsePieceItem(aEl)
                : null
        };
    }

    private static HistoryPieceItem ParsePieceItem(JsonElement el)
    {
        return new HistoryPieceItem
        {
            Id = GetInt(el, "id"),
            Name = GetStr(el, "name"),
            Grade = NormalizeGradeName(GetStr(el, "grade")),
            IconUrl = ResolveAssetUrl(GetStr(el, "icon")),
            EnchantLevel = GetInt(el, "enchantLevel"),
            ExceedLevel = GetInt(el, "exceedLevel")
        };
    }

    private object MergeRemoteAndLocalHistory(
        RemoteHistoryPayload? remote,
        List<LocalCharacterSnapshot> localSnapshots,
        string region,
        string serverDisplay,
        string serverSlug,
        string name,
        int days,
        string rangeKey)
    {
        var cutoffUtc = days > 0 && days < 365
            ? DateTime.UtcNow.AddDays(-days)
            : DateTime.MinValue;

        var filteredLocal = localSnapshots
            .Where(s => TryParseUtc(s.TimestampUtc, out var ts) && ts >= cutoffUtc)
            .OrderBy(s => s.TimestampUtc, StringComparer.Ordinal)
            .ToList();

        // Case A: Remote aion2index history exists -> enrich with any newer local snapshots
        if (remote is not null && remote.Available && remote.Series.Count > 0)
        {
            var series = new List<HistoryDayPoint>(remote.Series);
            var whatChanged = new List<HistoryChangeEntry>(remote.WhatChanged);
            var mergedLocal = false;

            if (filteredLocal.Count > 0)
            {
                var latestLocal = filteredLocal[^1];
                var latestLocalDay = latestLocal.TimestampUtc.Length >= 10 ? latestLocal.TimestampUtc[..10] : "";
                var lastRemoteDay = series.Count > 0 ? series[^1].Day : "";

                if (!string.IsNullOrEmpty(latestLocalDay) &&
                    latestLocal.CombatPower > 0 &&
                    string.CompareOrdinal(latestLocalDay, lastRemoteDay) >= 0)
                {
                    if (string.Equals(latestLocalDay, lastRemoteDay, StringComparison.Ordinal))
                    {
                        var tail = series[^1];
                        if (latestLocal.CombatPower > tail.CombatPower)
                        {
                            var extraGain = latestLocal.CombatPower - tail.CombatPower;
                            tail.CombatPower = latestLocal.CombatPower;
                            tail.Gain += extraGain;
                            tail.State = "active";
                            mergedLocal = true;
                        }
                    }
                    else
                    {
                        var prevCp = series[^1].CombatPower;
                        series.Add(new HistoryDayPoint
                        {
                            Day = latestLocalDay,
                            State = "active",
                            CombatPower = latestLocal.CombatPower,
                            Gain = Math.Max(0, latestLocal.CombatPower - prevCp),
                            Changes = 1,
                            Pieces = 0,
                            Source = "local"
                        });
                        mergedLocal = true;
                    }
                }

                // Append local snapshot diff events newer than the latest remote moment
                var lastRemoteAt = FindLatestRemoteMomentUtc(whatChanged);
                var localChanges = BuildLocalChangeEntries(filteredLocal, lastRemoteAt);
                if (localChanges.Count > 0)
                {
                    whatChanged.InsertRange(0, localChanges);
                    mergedLocal = true;
                }
            }

            var currentCp = series[^1].CombatPower > 0 ? series[^1].CombatPower : remote.CurrentCombatPower;
            var cpStart = remote.StartCombatPower > 0 ? remote.StartCombatPower : series[0].CombatPower;
            var cpGained = currentCp > 0 && cpStart > 0 ? currentCp - cpStart : remote.CpGained;
            var activeDays = series.Count(d => string.Equals(d.State, "active", StringComparison.OrdinalIgnoreCase));
            var totalDays = Math.Max(remote.TotalDays, series.Count);

            return new
            {
                available = true,
                source = mergedLocal ? "aion2index.com+local" : "aion2index.com",
                region,
                server = string.IsNullOrWhiteSpace(remote.ServerName) ? serverDisplay : remote.ServerName,
                serverSlug,
                name = string.IsNullOrWhiteSpace(remote.ProfileName) ? name : remote.ProfileName,
                avatarUrl = remote.AvatarUrl,
                className = remote.ClassName,
                level = remote.Level,
                days,
                range = rangeKey,
                kpi = new
                {
                    cpGained,
                    cpStart,
                    cpCurrent = currentCp,
                    itemLevelDelta = remote.ItemLevelDelta,
                    itemLevelStart = remote.ItemLevelStart,
                    itemLevelCurrent = remote.ItemLevelCurrent,
                    newPieces = remote.NewPieces,
                    newGearCount = remote.NewGearCount,
                    newArcanaCount = remote.NewArcanaCount,
                    newPiecesLabel = !string.IsNullOrWhiteSpace(remote.NewPiecesLabel)
                        ? remote.NewPiecesLabel
                        : $"{remote.NewGearCount} gear, {remote.NewArcanaCount} Arcana",
                    activeDays,
                    totalDays,
                    lastChangeLabel = remote.LastChangeLabel,
                    activityStatus = string.IsNullOrWhiteSpace(remote.ActivityStatus) ? "Active" : remote.ActivityStatus
                },
                series = series.Select(d => new
                {
                    day = d.Day,
                    date = d.Day,
                    state = d.State,
                    combatPower = d.CombatPower,
                    best = d.CombatPower,
                    gain = d.Gain,
                    changes = d.Changes,
                    pieces = d.Pieces,
                    source = d.Source
                }).ToList(),
                milestones = remote.Milestones.Select(m => new
                {
                    index = m.Index,
                    day = m.Day,
                    combatPower = m.CombatPower,
                    gain = m.Gain,
                    text = m.Text,
                    shortLabel = m.Short,
                    pieces = m.Pieces
                }).ToList(),
                whatChanged,
                localSnapshotCount = localSnapshots.Count
            };
        }

        // Case B: Offline or unindexed character -> build full history from local persisted snapshots!
        if (filteredLocal.Count > 0)
        {
            return BuildLocalOnlyHistoryResponse(filteredLocal, localSnapshots.Count, region, serverDisplay, serverSlug, name, days, rangeKey);
        }

        // Case C: No remote and no local history yet
        return new
        {
            available = false,
            source = "none",
            region,
            server = serverDisplay,
            serverSlug,
            name,
            days,
            range = rangeKey,
            warning = "No progression history recorded yet for this character. Refresh Armory to start tracking snapshots locally.",
            kpi = new
            {
                cpGained = 0,
                cpStart = 0,
                cpCurrent = 0,
                itemLevelDelta = 0,
                itemLevelStart = 0,
                itemLevelCurrent = 0,
                newPieces = 0,
                newGearCount = 0,
                newArcanaCount = 0,
                newPiecesLabel = "0 gear, 0 Arcana",
                activeDays = 0,
                totalDays = days > 0 ? days : 30,
                lastChangeLabel = "",
                activityStatus = ""
            },
            series = Array.Empty<object>(),
            milestones = Array.Empty<object>(),
            whatChanged = Array.Empty<object>(),
            localSnapshotCount = 0
        };
    }

    private static object BuildLocalOnlyHistoryResponse(
        List<LocalCharacterSnapshot> snaps,
        int totalLocalCount,
        string region,
        string serverDisplay,
        string serverSlug,
        string name,
        int days,
        string rangeKey)
    {
        var first = snaps[0];
        var latest = snaps[^1];

        var byDay = snaps
            .GroupBy(s => s.TimestampUtc.Length >= 10 ? s.TimestampUtc[..10] : DateTime.UtcNow.ToString("yyyy-MM-dd"))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();

        var series = new List<object>();
        var prevBest = first.CombatPower;
        foreach (var grp in byDay)
        {
            var dayBest = grp.Max(x => x.CombatPower);
            var gain = Math.Max(0, dayBest - prevBest);
            series.Add(new
            {
                day = grp.Key,
                date = grp.Key,
                state = "active",
                combatPower = dayBest,
                best = dayBest,
                gain,
                changes = Math.Max(0, grp.Count() - 1),
                pieces = 0,
                source = "local"
            });
            prevBest = dayBest;
        }

        var whatChanged = BuildLocalChangeEntries(snaps, DateTime.MinValue);
        int newGear = 0, newArc = 0;
        foreach (var e in whatChanged)
        {
            foreach (var m in e.Moments)
            {
                newGear += m.Gear.Count;
                newArc += m.Arcana.Count;
            }
        }

        return new
        {
            available = true,
            source = "local-snapshots",
            region,
            server = string.IsNullOrWhiteSpace(latest.Server) ? serverDisplay : latest.Server,
            serverSlug,
            name = string.IsNullOrWhiteSpace(latest.Name) ? name : latest.Name,
            avatarUrl = latest.ProfileImageUrl,
            className = latest.ClassName,
            level = latest.Level,
            days,
            range = rangeKey,
            kpi = new
            {
                cpGained = latest.CombatPower - first.CombatPower,
                cpStart = first.CombatPower,
                cpCurrent = latest.CombatPower,
                itemLevelDelta = latest.ItemLevel - first.ItemLevel,
                itemLevelStart = first.ItemLevel,
                itemLevelCurrent = latest.ItemLevel,
                newPieces = newGear + newArc,
                newGearCount = newGear,
                newArcanaCount = newArc,
                newPiecesLabel = $"{newGear} gear, {newArc} Arcana",
                activeDays = byDay.Count,
                totalDays = Math.Max(byDay.Count, days > 0 ? days : byDay.Count),
                lastChangeLabel = FormatRelativeTime(latest.TimestampUtc, DateTime.UtcNow),
                activityStatus = "Local Snapshot"
            },
            series,
            milestones = Array.Empty<object>(),
            whatChanged,
            localSnapshotCount = totalLocalCount
        };
    }

    private static List<HistoryChangeEntry> BuildLocalChangeEntries(
        List<LocalCharacterSnapshot> snaps,
        DateTime afterUtc)
    {
        var entries = new List<HistoryChangeEntry>();
        if (snaps.Count < 2)
            return entries;

        for (var i = snaps.Count - 1; i >= 1; i--)
        {
            var cur = snaps[i];
            var prev = snaps[i - 1];
            if (!TryParseUtc(cur.TimestampUtc, out var curTs) || curTs <= afterUtc)
                continue;

            var moment = new HistoryMoment
            {
                At = cur.TimestampUtc,
                Level = cur.Level > prev.Level ? cur.Level : null
            };

            // Diff equipment & arcanas (key by invariant SlotPos + compare invariant ItemId so DE/EN switches never emit false swaps)
            static string EquipSnapKey(LocalEquipmentSnap e) =>
                e.SlotPos > 0 ? $"{e.IsArcana}:pos:{e.SlotPos}" : $"{e.IsArcana}:slot:{e.Slot}";

            var prevBySlot = prev.Equipment
                .GroupBy(EquipSnapKey, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var item in cur.Equipment)
            {
                var key = EquipSnapKey(item);
                prevBySlot.TryGetValue(key, out var old);
                var sameItem = old is not null && (
                    (old.ItemId > 0 && item.ItemId > 0)
                        ? old.ItemId == item.ItemId
                        : string.Equals(old.ItemName, item.ItemName, StringComparison.OrdinalIgnoreCase));
                if (!sameItem)
                {
                    var swap = new HistoryPieceSwap
                    {
                        At = cur.TimestampUtc,
                        SlotPos = item.SlotPos,
                        Slot = item.Slot,
                        Arcana = item.IsArcana,
                        Before = old is null ? null : ToHistoryPieceItem(old),
                        After = ToHistoryPieceItem(item)
                    };
                    if (item.IsArcana) moment.Arcana.Add(swap);
                    else moment.Gear.Add(swap);
                }
                else if (old is not null && (old.EnchantLevel != item.EnchantLevel || old.ExceedLevel != item.ExceedLevel))
                {
                    moment.Upgrades.Add(new HistoryPieceSwap
                    {
                        At = cur.TimestampUtc,
                        SlotPos = item.SlotPos,
                        Slot = item.Slot,
                        Arcana = item.IsArcana,
                        Before = ToHistoryPieceItem(old),
                        After = ToHistoryPieceItem(item)
                    });
                }
            }

            // Diff Daevanion boards (key by BoardId when present to stay locale-invariant)
            static string BoardSnapKey(LocalBoardSnap b) =>
                b.BoardId > 0 ? $"id:{b.BoardId}" : b.Name;

            var prevBoards = prev.DaevanionBoards
                .GroupBy(BoardSnapKey, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var b in cur.DaevanionBoards)
            {
                if (prevBoards.TryGetValue(BoardSnapKey(b), out var oldB) && oldB.OpenNodeCount != b.OpenNodeCount)
                {
                    moment.Boards.Add(new HistoryBoardDelta
                    {
                        Name = b.Name,
                        IconUrl = b.IconUrl,
                        From = oldB.OpenNodeCount,
                        Open = b.OpenNodeCount,
                        Total = b.TotalNodeCount
                    });
                }
            }

            var cpGain = cur.CombatPower - prev.CombatPower;
            var hasChanges = moment.Gear.Count > 0 || moment.Arcana.Count > 0 ||
                             moment.Upgrades.Count > 0 || moment.Boards.Count > 0 ||
                             moment.Level.HasValue || cpGain != 0;

            if (!hasChanges) continue;

            var dayKey = cur.TimestampUtc.Length >= 10 ? cur.TimestampUtc[..10] : DateTime.UtcNow.ToString("yyyy-MM-dd");
            entries.Add(new HistoryChangeEntry
            {
                Kind = "day",
                Day = dayKey,
                Gain = cpGain,
                Big = Math.Abs(cpGain) >= 3000 || moment.Gear.Count > 0,
                Swaps = moment.Gear.Count + moment.Arcana.Count,
                Source = "local",
                Moments = new List<HistoryMoment> { moment }
            });
        }

        return entries;
    }

    private List<LocalCharacterSnapshot> GetLocalSnapshots(string region, string serverSlug, string serverDisplay, string name)
    {
        lock (_localHistoryLock)
        {
            try
            {
                var doc = _store.Read(LocalHistoryFileName, () => new LocalHistoryFile());
                if (doc.Characters is null || doc.Characters.Count == 0)
                    return new List<LocalCharacterSnapshot>();

                var primaryKey = BuildCharacterStorageKey(region, serverSlug, name);
                if (doc.Characters.TryGetValue(primaryKey, out var exact) && exact is { Count: > 0 })
                    return exact.ToList();

                // Fallback match by character name + server display/slug
                foreach (var kv in doc.Characters)
                {
                    if (kv.Value is null || kv.Value.Count == 0) continue;
                    var sample = kv.Value[^1];
                    if (string.Equals(sample.Name, name, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrEmpty(serverSlug) ||
                         string.Equals(sample.ServerSlug, serverSlug, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(sample.Server, serverDisplay, StringComparison.OrdinalIgnoreCase)))
                    {
                        return kv.Value.ToList();
                    }
                }
            }
            catch { }

            return new List<LocalCharacterSnapshot>();
        }
    }

    private static bool HasMeaningfulSnapshotDelta(LocalCharacterSnapshot prev, LocalCharacterSnapshot cur)
    {
        if (prev.CombatPower != cur.CombatPower || prev.ItemLevel != cur.ItemLevel || prev.Level != cur.Level)
            return true;

        if (prev.Equipment.Count != cur.Equipment.Count)
            return true;

        static string EquipKey(LocalEquipmentSnap e) =>
            e.SlotPos > 0 ? $"{e.IsArcana}:pos:{e.SlotPos}" : $"{e.IsArcana}:slot:{e.Slot}";

        var prevEquipMap = prev.Equipment
            .GroupBy(EquipKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var e in cur.Equipment)
        {
            var key = EquipKey(e);
            if (!prevEquipMap.TryGetValue(key, out var old) ||
                old.ItemId != e.ItemId ||
                old.EnchantLevel != e.EnchantLevel ||
                old.ExceedLevel != e.ExceedLevel)
            {
                return true;
            }
        }

        static string BoardKey(LocalBoardSnap b) =>
            b.BoardId > 0 ? $"id:{b.BoardId}" : b.Name;

        var prevBoards = prev.DaevanionBoards
            .GroupBy(BoardKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().OpenNodeCount, StringComparer.OrdinalIgnoreCase);

        foreach (var b in cur.DaevanionBoards)
        {
            if (!prevBoards.TryGetValue(BoardKey(b), out var oldOpen) || oldOpen != b.OpenNodeCount)
                return true;
        }

        // Also record a heartbeat snapshot once per new UTC day if >12h have passed
        if (TryParseUtc(prev.TimestampUtc, out var prevTs) &&
            TryParseUtc(cur.TimestampUtc, out var curTs) &&
            curTs.Date > prevTs.Date &&
            (curTs - prevTs).TotalHours >= 12)
        {
            return true;
        }

        return false;
    }

    // ==================== SERVER DIRECTORY ====================

    private async Task<ServerDirectorySnapshot> EnsureServerDirectoryAsync(CancellationToken ct)
    {
        var current = _directoryCache;
        if (current is not null && current.ExpiresUtc > DateTime.UtcNow)
            return current;

        await _directoryLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            current = _directoryCache;
            if (current is not null && current.ExpiresUtc > DateTime.UtcNow)
                return current;

            var fetched = await FetchServerDirectoryAsync(ct).ConfigureAwait(false);
            if (fetched is not null)
            {
                _directoryCache = fetched;
                return fetched;
            }

            if (current is not null)
                return current;

            var fallback = new ServerDirectorySnapshot(DateTime.UtcNow.AddMinutes(10), 0, 5, new List<ServerDirectoryEntry>());
            _directoryCache = fallback;
            return fallback;
        }
        finally
        {
            _directoryLock.Release();
        }
    }

    private async Task<ServerDirectorySnapshot?> FetchServerDirectoryAsync(CancellationToken ct)
    {
        try
        {
            using var resp = await _http.GetAsync($"{BaseUrl}/rankings", ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return null;

            var html = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var rsc = ExtractRscText(html);
            var serversJson = ExtractJsonArrayAfterKey(rsc, "\"servers\":");
            var servers = new List<ServerDirectoryEntry>();

            if (serversJson is not null)
            {
                using var doc = JsonDocument.Parse(serversJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var s in doc.RootElement.EnumerateArray())
                    {
                        var id = GetInt(s, "id");
                        var sName = NormalizeServerDisplay(GetStr(s, "name"));
                        var reg = GetStr(s, "region").ToLowerInvariant();
                        var raceId = GetInt(s, "raceId");
                        if (id <= 0 || string.IsNullOrWhiteSpace(sName)) continue;

                        servers.Add(new ServerDirectoryEntry(
                            id,
                            sName,
                            SlugifyServer(sName),
                            reg,
                            raceId,
                            raceId == 1 ? "Elyos" : raceId == 2 ? "Asmodian" : ""));
                    }
                }
            }

            var totalRanked = 0;
            var totalMatch = Regex.Match(rsc, @"""total"":(\d+)");
            if (totalMatch.Success)
            {
                totalRanked = ParseFormattedInt(totalMatch.Groups[1].Value);
            }

            var regionsCount = servers.Select(s => s.Region).Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            if (regionsCount == 0) regionsCount = 5;

            return new ServerDirectorySnapshot(
                DateTime.UtcNow.Add(DirectoryCacheTtl),
                totalRanked,
                regionsCount,
                servers);
        }
        catch
        {
            return null;
        }
    }

    private static ServerDirectoryEntry? ResolveServerEntry(ServerDirectorySnapshot directory, string region, string? server)
    {
        if (string.IsNullOrWhiteSpace(server) || directory.Servers.Count == 0)
            return null;

        var raw = server.Trim();
        if (string.Equals(raw, "all", StringComparison.OrdinalIgnoreCase))
            return null;

        if (int.TryParse(raw, out var numericId))
        {
            return directory.Servers.FirstOrDefault(s => s.Id == numericId);
        }

        var slug = SlugifyServer(raw);
        IEnumerable<ServerDirectoryEntry> candidates = directory.Servers;
        if (!string.IsNullOrEmpty(region))
        {
            var regional = directory.Servers.Where(s => string.Equals(s.Region, region, StringComparison.OrdinalIgnoreCase)).ToList();
            if (regional.Count > 0) candidates = regional;
        }

        return candidates.FirstOrDefault(s =>
                   string.Equals(s.Slug, slug, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s.Name, raw, StringComparison.OrdinalIgnoreCase))
               ?? directory.Servers.FirstOrDefault(s =>
                   string.Equals(s.Slug, slug, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s.Name, raw, StringComparison.OrdinalIgnoreCase));
    }

    private static List<object> FilterServersForRegion(List<ServerDirectoryEntry> servers, string region)
    {
        var query = string.IsNullOrEmpty(region)
            ? servers
            : servers.Where(s => string.Equals(s.Region, region, StringComparison.OrdinalIgnoreCase));

        return query
            .OrderBy(s => s.Region, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(s => (object)new
            {
                id = s.Id,
                name = s.Name,
                slug = s.Slug,
                region = s.Region,
                regionLabel = GetRegionLabel(s.Region),
                raceId = s.RaceId,
                faction = s.Faction
            })
            .ToList();
    }

    // ==================== PARSING & NORMALIZATION HELPERS ====================

    private static string ExtractRscText(string html)
    {
        if (string.IsNullOrEmpty(html)) return "";
        var sb = new StringBuilder(html.Length / 2);
        foreach (Match m in NextPushRegex.Matches(html))
        {
            var raw = m.Groups[1].Value;
            try
            {
                var decoded = JsonSerializer.Deserialize<string>("\"" + raw + "\"");
                if (!string.IsNullOrEmpty(decoded))
                {
                    sb.Append(decoded).Append('\n');
                    continue;
                }
            }
            catch { }

            sb.Append(raw.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\")).Append('\n');
        }
        return sb.ToString();
    }

    private static string? ExtractJsonObjectAfterKey(string text, string keyToken)
    {
        var idx = text.IndexOf(keyToken, StringComparison.Ordinal);
        if (idx < 0) return null;
        var start = text.IndexOf('{', idx + keyToken.Length);
        if (start < 0 || start - (idx + keyToken.Length) > 12) return null;
        return ExtractBalancedJson(text, start, '{', '}');
    }

    private static string? ExtractJsonArrayAfterKey(string text, string keyToken)
    {
        var idx = text.IndexOf(keyToken, StringComparison.Ordinal);
        if (idx < 0) return null;
        var start = text.IndexOf('[', idx + keyToken.Length);
        if (start < 0 || start - (idx + keyToken.Length) > 12) return null;
        return ExtractBalancedJson(text, start, '[', ']');
    }

    private static string? ExtractJsonObjectContaining(string text, string needle)
    {
        var idx = text.IndexOf(needle, StringComparison.Ordinal);
        if (idx < 0) return null;

        // Walk backward to find enclosing '{'
        var depth = 0;
        var start = -1;
        for (var i = idx; i >= 0; i--)
        {
            var ch = text[i];
            if (ch == '}') depth++;
            else if (ch == '{')
            {
                if (depth == 0)
                {
                    start = i;
                    break;
                }
                depth--;
            }
        }
        if (start < 0) return null;
        return ExtractBalancedJson(text, start, '{', '}');
    }

    private static string? ExtractBalancedJson(string text, int startIdx, char openChar, char closeChar)
    {
        var depth = 0;
        var inString = false;
        var escape = false;

        for (var i = startIdx; i < text.Length; i++)
        {
            var ch = text[i];
            if (inString)
            {
                if (escape) { escape = false; continue; }
                if (ch == '\\') { escape = true; continue; }
                if (ch == '"') inString = false;
                continue;
            }

            if (ch == '"') { inString = true; continue; }
            if (ch == openChar) depth++;
            else if (ch == closeChar)
            {
                depth--;
                if (depth == 0)
                {
                    return text.Substring(startIdx, i - startIdx + 1);
                }
            }
        }
        return null;
    }

    private static string ResolveAssetUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        if (trimmed.StartsWith("/img/g/", StringComparison.OrdinalIgnoreCase))
        {
            var file = trimmed["/img/g/".Length..];
            return PlayNcCdnResources + file;
        }
        if (trimmed.StartsWith("/img/p/", StringComparison.OrdinalIgnoreCase))
        {
            var m = CharImgPathRegex.Match(trimmed);
            if (m.Success)
            {
                return $"https://profileimg.plaync.com/game_profile_images/aion2global/images?gameServerKey={m.Groups[1].Value}&charKey={m.Groups[2].Value}";
            }
            return BaseUrl + trimmed;
        }
        if (trimmed.StartsWith('/'))
            return BaseUrl + trimmed;
        return trimmed;
    }

    private static int ExtractServerIdFromProfileImage(string? profileImage)
    {
        if (string.IsNullOrWhiteSpace(profileImage)) return 0;
        var m = GameServerKeyRegex.Match(profileImage);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var id))
            return id;
        var m2 = CharImgPathRegex.Match(profileImage);
        if (m2.Success && int.TryParse(m2.Groups[1].Value, out var id2))
            return id2;
        return 0;
    }

    private static string NormalizeRegionParam(string? region)
    {
        var r = (region ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(r) || r == "all" || r == "global") return "";
        return r switch
        {
            "naev" or "na-east" or "na_east" or "naeast" => "nae",
            "na-west" or "na_west" or "nawest" => "naw",
            "sa" or "latam" or "latin-america" => "la",
            "asia" => "as",
            "europe" => "eu",
            "eu" or "nae" or "naw" or "la" or "as" => r,
            _ => r
        };
    }

    private static string NormalizeClassQueryParam(string? classKey)
    {
        var c = (classKey ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(c) || c == "all") return "";
        return c switch
        {
            "templar" or "templer" or "12" => "templar",
            "gladiator" or "gladi" or "11" => "gladiator",
            "assassin" or "assassine" or "13" => "assassin",
            "ranger" or "jäger" or "jaeger" or "14" => "ranger",
            "sorcerer" or "zauberer" or "15" => "sorcerer",
            "spiritmaster" or "elementalist" or "beschwörer" or "beschwoerer" or "16" => "spiritmaster",
            "cleric" or "kleriker" or "17" => "cleric",
            "chanter" or "kantor" or "18" => "chanter",
            "brawler" or "fighter" or "raufbold" or "19" => "brawler",
            _ => c
        };
    }

    private static string MapClassKeyToDisplay(string? raw)
    {
        var c = (raw ?? "").Trim().ToLowerInvariant();
        return c switch
        {
            "templar" or "templer" => "Templar",
            "gladiator" => "Gladiator",
            "assassin" or "assassine" => "Assassin",
            "ranger" => "Ranger",
            "sorcerer" => "Sorcerer",
            "elementalist" or "spiritmaster" => "Spiritmaster",
            "cleric" => "Cleric",
            "chanter" => "Chanter",
            "fighter" or "brawler" => "Brawler",
            "" => "",
            _ => ToTitleCase(c)
        };
    }

    private static string NormalizeClassKeyOutput(string? raw, string display)
    {
        if (!string.IsNullOrWhiteSpace(display))
            return display.ToUpperInvariant();
        return (raw ?? "").Trim().ToUpperInvariant();
    }

    private static string NormalizeFactionParam(string? faction)
    {
        var f = (faction ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(f) || f == "all") return "";
        return f switch
        {
            "1" or "elyos" => "elyos",
            "2" or "asmodian" or "asmodier" or "asmo" => "asmodian",
            _ => ""
        };
    }

    private static string NormalizeMode(string? mode)
    {
        var m = (mode ?? "").Trim().ToLowerInvariant();
        return m is "climbers" or "fastest" or "fastestclimbers" or "fastest-climbers"
            ? "climbers"
            : "power";
    }

    private static string MapDaysToRangeKey(int days)
    {
        if (days <= 0 || days >= 365) return "all";
        if (days <= 7) return "7";
        if (days <= 30) return "30";
        return "90";
    }

    private static string SlugifyServer(string? server)
    {
        if (string.IsNullOrWhiteSpace(server)) return "";
        var clean = server.Trim().ToLowerInvariant();
        if (clean == "tahabata") clean = "tahavatha"; // aion2index uses PlayNC slug "tahavatha"
        return Regex.Replace(clean, @"[^a-z0-9]+", "-").Trim('-');
    }

    private static string NormalizeServerDisplay(string? server)
    {
        if (string.IsNullOrWhiteSpace(server)) return "";
        var s = server.Trim();
        if (string.Equals(s, "tahavatha", StringComparison.OrdinalIgnoreCase))
            return "Tahabata";
        return s;
    }

    private static string NormalizeGradeName(string? grade)
    {
        var g = (grade ?? "").Trim();
        if (string.Equals(g, "Epic", StringComparison.OrdinalIgnoreCase)) return "Heroic";
        return string.IsNullOrEmpty(g) ? "Unique" : g;
    }

    private static string GetRegionLabel(string region) =>
        RegionLabels.TryGetValue(region, out var label) ? label : region.ToUpperInvariant();

    private static string BuildCharacterStorageKey(string region, string serverSlug, string name) =>
        $"{region.ToLowerInvariant()}|{serverSlug.ToLowerInvariant()}|{name.Trim().ToLowerInvariant()}";

    private static string FormatRelativeTime(string? isoUtc, DateTime nowUtc)
    {
        if (!TryParseUtc(isoUtc, out var ts)) return "";
        var diff = nowUtc - ts;
        if (diff.TotalSeconds < 60) return "just now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
        return $"{(int)diff.TotalDays}d ago";
    }

    private static bool TryParseUtc(string? raw, out DateTime utc)
    {
        utc = DateTime.MinValue;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
        {
            utc = dto.UtcDateTime;
            return true;
        }
        return false;
    }

    private static DateTime FindLatestRemoteMomentUtc(List<HistoryChangeEntry> entries)
    {
        var max = DateTime.MinValue;
        foreach (var e in entries)
        {
            foreach (var m in e.Moments)
            {
                if (TryParseUtc(m.At, out var ts) && ts > max) max = ts;
            }
        }
        return max;
    }

    private static HistoryPieceItem ToHistoryPieceItem(LocalEquipmentSnap snap) => new()
    {
        Id = snap.ItemId,
        Name = snap.ItemName,
        Grade = snap.Rarity,
        IconUrl = snap.IconUrl,
        EnchantLevel = snap.EnchantLevel,
        ExceedLevel = snap.ExceedLevel
    };

    private static int ParseLevelFromSubtitle(string? subtitle)
    {
        if (string.IsNullOrWhiteSpace(subtitle)) return 0;
        var m = Regex.Match(subtitle, @"Lv\.?\s*(\d+)", RegexOptions.IgnoreCase);
        return m.Success && int.TryParse(m.Groups[1].Value, out var lvl) ? lvl : 0;
    }

    private static int ParseFormattedInt(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 0;
        var digits = raw.Replace(",", "").Replace(".", "").Replace(" ", "").Trim();
        return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val) ? val : 0;
    }

    private static int ParseSignedFormattedInt(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 0;
        var cleaned = raw.Replace(",", "").Replace(" ", "").Replace("−", "-").Trim();
        return int.TryParse(cleaned, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var val) ? val : 0;
    }

    private static string GetStr(JsonElement el, string prop)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(prop, out var v)) return "";
        return v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "") : v.ToString();
    }

    private static int GetInt(JsonElement el, string prop)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(prop, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)) return n;
        if (v.ValueKind == JsonValueKind.String) return ParseFormattedInt(v.GetString());
        return 0;
    }

    private static bool GetBool(JsonElement el, string prop)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(prop, out var v)) return false;
        return v.ValueKind == JsonValueKind.True;
    }

    private static List<string> ExtractStringList(JsonElement el, string prop)
    {
        var list = new List<string>();
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(prop, out var v) || v.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var item in v.EnumerateArray())
        {
            var s = item.ValueKind == JsonValueKind.String ? item.GetString() : item.ToString();
            if (!string.IsNullOrWhiteSpace(s)) list.Add(s!);
        }
        return list;
    }

    private static string ToTitleCase(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();
    }

    private static void PruneCacheIfNeeded<T>(ConcurrentDictionary<string, CacheEntry<T>> cache, int maxEntries)
    {
        if (cache.Count <= maxEntries) return;
        var now = DateTime.UtcNow;
        foreach (var kv in cache)
        {
            if (kv.Value.ExpiresUtc <= now)
                cache.TryRemove(kv.Key, out _);
        }
    }

    // ==================== INTERNAL MODELS ====================

    private sealed record CacheEntry<T>(DateTime ExpiresUtc, T Value);

    private sealed record ServerDirectoryEntry(
        int Id,
        string Name,
        string Slug,
        string Region,
        int RaceId,
        string Faction);

    private sealed record ServerDirectorySnapshot(
        DateTime ExpiresUtc,
        int TotalRanked,
        int RegionsCount,
        List<ServerDirectoryEntry> Servers);

    private sealed class Aion2IndexRankingsResponse
    {
        public List<Aion2IndexRankingRow> Rows { get; set; } = new();
        public int Total { get; set; }
        public int Page { get; set; } = 1;
        public int Pages { get; set; } = 1;
    }

    private sealed class Aion2IndexRankingRow
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Region { get; set; }
        public string? ServerName { get; set; }
        public string? ServerSlug { get; set; }
        public int RaceId { get; set; }
        public string? ClassKey { get; set; }
        public string? ProfileImage { get; set; }
        public int Level { get; set; }
        public int CombatPower { get; set; }
        public int ItemLevel { get; set; }
        public int Rank { get; set; }
        public int? WeekChange { get; set; }
        public string? LastInfoAt { get; set; }
    }

    private sealed class RemoteHistoryPayload
    {
        public bool Available { get; set; }
        public string ProfileName { get; set; } = "";
        public string AvatarUrl { get; set; } = "";
        public string ClassKey { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string ServerName { get; set; } = "";
        public int Level { get; set; }
        public int StartCombatPower { get; set; }
        public int CurrentCombatPower { get; set; }
        public int CpGained { get; set; }
        public int ItemLevelDelta { get; set; }
        public int ItemLevelStart { get; set; }
        public int ItemLevelCurrent { get; set; }
        public int NewPieces { get; set; }
        public int NewGearCount { get; set; }
        public int NewArcanaCount { get; set; }
        public string NewPiecesLabel { get; set; } = "";
        public int ActiveDays { get; set; }
        public int TotalDays { get; set; }
        public string LastChangeLabel { get; set; } = "";
        public string ActivityStatus { get; set; } = "";
        public List<HistoryDayPoint> Series { get; set; } = new();
        public List<HistoryMilestone> Milestones { get; set; } = new();
        public List<HistoryChangeEntry> WhatChanged { get; set; } = new();
    }

    private sealed class HistoryDayPoint
    {
        public string Day { get; set; } = "";
        public string State { get; set; } = "active";
        public int CombatPower { get; set; }
        public int Gain { get; set; }
        public int Changes { get; set; }
        public int Pieces { get; set; }
        public string Source { get; set; } = "aion2index";
    }

    private sealed class HistoryMilestone
    {
        public int Index { get; set; }
        public string Day { get; set; } = "";
        public int CombatPower { get; set; }
        public int Gain { get; set; }
        public string Text { get; set; } = "";
        public string Short { get; set; } = "";
        public List<HistoryPieceSwap> Pieces { get; set; } = new();
    }

    private sealed class HistoryChangeEntry
    {
        public string Kind { get; set; } = "day";
        public string Day { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public int Gain { get; set; }
        public bool Big { get; set; }
        public int Swaps { get; set; }
        public string Note { get; set; } = "";
        public string Source { get; set; } = "aion2index";
        public List<HistoryMoment> Moments { get; set; } = new();
    }

    private sealed class HistoryMoment
    {
        public string At { get; set; } = "";
        public int? Level { get; set; }
        public List<HistoryPieceSwap> Gear { get; set; } = new();
        public List<HistoryPieceSwap> Arcana { get; set; } = new();
        public List<HistoryPieceSwap> Upgrades { get; set; } = new();
        public List<HistoryBoardDelta> Boards { get; set; } = new();
    }

    private sealed class HistoryPieceSwap
    {
        public string At { get; set; } = "";
        public int SlotPos { get; set; }
        public string Slot { get; set; } = "";
        public bool Arcana { get; set; }
        public HistoryPieceItem? Before { get; set; }
        public HistoryPieceItem? After { get; set; }
    }

    private sealed class HistoryPieceItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Grade { get; set; } = "Unique";
        public string IconUrl { get; set; } = "";
        public int EnchantLevel { get; set; }
        public int ExceedLevel { get; set; }
    }

    private sealed class HistoryBoardDelta
    {
        public string Name { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public int From { get; set; }
        public int Open { get; set; }
        public int Total { get; set; }
    }

    private sealed class LocalHistoryFile
    {
        public Dictionary<string, List<LocalCharacterSnapshot>> Characters { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class LocalCharacterSnapshot
    {
        public string TimestampUtc { get; set; } = "";
        public string Name { get; set; } = "";
        public string Server { get; set; } = "";
        public string ServerSlug { get; set; } = "";
        public int ServerId { get; set; }
        public string Region { get; set; } = "eu";
        public string ClassName { get; set; } = "";
        public int Level { get; set; }
        public int CombatPower { get; set; }
        public int ItemLevel { get; set; }
        public string ProfileImageUrl { get; set; } = "";
        public List<LocalEquipmentSnap> Equipment { get; set; } = new();
        public List<LocalBoardSnap> DaevanionBoards { get; set; } = new();
    }

    private sealed class LocalEquipmentSnap
    {
        public int SlotPos { get; set; }
        public string Slot { get; set; } = "";
        public int ItemId { get; set; }
        public string ItemName { get; set; } = "";
        public string Rarity { get; set; } = "Unique";
        public int EnchantLevel { get; set; }
        public int ExceedLevel { get; set; }
        public string IconUrl { get; set; } = "";
        public bool IsArcana { get; set; }
    }

    private sealed class LocalBoardSnap
    {
        public int BoardId { get; set; }
        public string Name { get; set; } = "";
        public int OpenNodeCount { get; set; }
        public int TotalNodeCount { get; set; }
        public string IconUrl { get; set; } = "";
    }
}
