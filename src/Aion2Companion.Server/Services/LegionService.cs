using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Models
{
    public sealed class FavoriteLegionEntry
    {
        public string Key { get; set; } = "";
        public string LegionName { get; set; } = "";
        public string Region { get; set; } = "eu";
        public int ServerId { get; set; }
        public string ServerName { get; set; } = "";
        public string Faction { get; set; } = "";
        public int MemberCount { get; set; }
        public int AvgCombatPower { get; set; }
        public string AddedUtc { get; set; } = DateTime.UtcNow.ToString("O");
    }
}

namespace Aion2Companion.Server.Services
{

/// <summary>
/// Persistent, location-bound multi-source Legion Discovery &amp; Database backed by:
///   - data/legions.json (verified Legion rosters)
///   - data/server-characters.json (persistent per-server character directory keyed by region:serverId:name)
///   - data/favorite-legions.json (user-pinned favorite Legions)
///   - PlayNC Armory live paginated search + lightweight authoritative /api/character/info verification (Source = "Armory")
///   - Live S2C 0x3645 spotted players + priority in-game G-window social roster capture
/// </summary>
public sealed class LegionService : IDisposable
{
    private const string FileName = "legions.json";
    private const string ServerIndexFileName = "server-characters.json";
    private const string FavoritesFileName = "favorite-legions.json";
    private const string ChromeUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36";
    private const string ProfileImgHost = "https://profileimg.plaync.com";

    private const int HarvesterQueueCapacity = 500;
    private const int SocialQueueCapacity = 300;
    private const int HarvesterCooldownMinutes = 30;
    private const int SocialCooldownMinutes = 5;
    private const int HarvesterMinIntervalMs = 500;
    private const int SocialHarvesterMinIntervalMs = 280;
    private const int SocialMaxBatchNames = 200;
    private const int BatchMaxNames = 100;
    private const int ConcurrentPlayNcLookups = 3;
    private const int DiscoveryConcurrency = 1;
    private const int BaseInfoDispatchSpacingMs = 750;
    private const int MaxInfoDispatchSpacingMs = 2400;
    private const int SustainedRateLimitAbortThreshold = 15;
    private const int SearchPageSize = 50;
    private const int MaxPagesPerKeyword = 3;
    private const int MaxSearchSweepCandidates = 320;
    private const int MaxDeepSweepVerifyPerRun = 320;
    private const int MaxQuickSweepVerifyPerRun = 140;
    private const int DiscoveryTimeoutMinutes = 6;
    private const int ServerIndexFreshHours = 24;
    private const int ServerIndexFlushBatchThreshold = 15;
    private const string VerifiedArmorySource = "Armory";
    private const string KiskSource = "kisk.app";
    private const int KiskGetLegionTimeoutSeconds = 5;
    private const int KiskDiscoveryTimeoutSeconds = 6;
    private const int KiskFullRosterSkipSweepThreshold = 15;
    private const int BgScanCooldownMinutes = 15;

    private static readonly Lazy<Dictionary<string, int>> CatalogServerIdByRegionAndName = new(BuildCatalogServerIdMap);

    private static readonly Regex HtmlTagRegex = new("<.*?>", RegexOptions.Compiled);
    private static readonly char[] NameDelimiters = { '\r', '\n', ',', ';', '\t' };

    private static readonly HashSet<string> SimulatorDemoNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Vaeloria", "Kaelen", "Drakon", "Lyra", "Kratos", "Seraphine", "Vex",
        "Unknown", "Unknown Opponent", "Arena Opponent", "Enemy", "Enemy Player",
        "Main", "You", "Self", "Player", "Target", "Boss", "Dummy", "Training Scarecrow"
    };

    // Broad high-yield rotating 2-letter sweep prefixes (PlayNC Global Search v2 requires 2+ chars for dense pagination)
    private static readonly string[] HighYieldSweepPrefixes =
    {
        "ka", "ar", "el", "ma", "da", "re", "li", "an", "al", "se", "ki", "no", "ra", "va", "sh", "ak",
        "sa", "ta", "mi", "ne", "le", "lu", "de", "ca", "ch", "dr", "kr", "ba", "be", "br", "fa", "ga",
        "gr", "ha", "he", "in", "ja", "ke", "ko", "la", "lo", "me", "mo", "na", "ni", "or", "pa", "pe",
        "pr", "ri", "ro", "si", "sk", "so", "st", "te", "th", "ti", "to", "tr", "ve", "vi", "wa", "wi",
        "xa", "za", "ze", "zy", "as", "at", "av", "ay", "az", "bi", "bl", "bo", "cr", "cy", "di", "do",
        "dy", "ed", "em", "en", "er", "es", "ev", "ex", "fe", "fi", "fl", "fr", "ge", "go", "hi", "hy",
        "il", "ir", "is", "iz", "je", "jo", "ju", "ky", "ly", "my", "ny", "ol", "om", "os", "po", "py",
        "qu", "ru", "ry", "sc", "sl", "sn", "sp", "su", "sy", "ty", "ul", "un", "ur", "vo", "vy", "wo",
        "wy", "xe", "xi", "ya", "yo", "yu", "zi", "zo"
    };

    private sealed class LegionDbRecord
    {
        public string LegionName { get; set; } = "";
        public int ServerId { get; set; }
        public string ServerName { get; set; } = "";
        public string Region { get; set; } = "eu";
        public string Faction { get; set; } = "";
        public string LastUpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public List<LegionMemberDto> Members { get; set; } = new();
    }

    private sealed record SpottedPlayerWorkItem(string Name, int ServerId, string Region, bool IsPrioritySocial);

    private sealed class DiscoveryCandidate
    {
        public string Name { get; set; } = "";
        public string? CharacterId { get; set; }
        public int Priority { get; set; }
        public int Level { get; set; }
        public int CombatPower { get; set; }
        public bool IsExistingMember { get; set; }
    }

    private sealed record PaginatedSearchResult(
        bool Ok,
        bool RateLimited,
        int Page,
        int EndPage,
        List<CharacterSummaryDto> Results);

    private sealed record LightweightInfoResult(
        CharacterDetailDto? Detail,
        bool RateLimited,
        bool NotFound);

    private sealed class LegionDiscoveryState
    {
        public readonly object Sync = new();
        public string Key { get; init; } = "";
        public string LegionName { get; set; } = "";
        public int ServerId { get; set; }
        public string ServerName { get; set; } = "";
        public string Region { get; set; } = "eu";
        public string Faction { get; set; } = "";
        public bool Running { get; set; }
        public string Stage { get; set; } = "idle";
        public string Message { get; set; } = "";
        public int CheckedCount { get; set; }
        public int TotalCandidates { get; set; }
        public int FoundCount { get; set; }
        public int NewMembersAdded { get; set; }
        public string LastCheckedName { get; set; } = "";
        public string StartedAtUtc { get; set; } = "";
        public string? CompletedAtUtc { get; set; }
        public Task? RunningTask { get; set; }
        public CancellationTokenSource? JobCts { get; set; }
        public bool ManuallyStopped { get; set; }

        public LegionDiscoveryStatusDto ToDto(LegionRosterDto? roster)
        {
            lock (Sync)
            {
                return new LegionDiscoveryStatusDto
                {
                    LegionName = LegionName,
                    ServerId = ServerId,
                    ServerName = ServerName,
                    Region = Region,
                    Faction = Faction,
                    Running = Running,
                    Stage = Stage,
                    Message = Message,
                    CheckedCount = CheckedCount,
                    TotalCandidates = TotalCandidates,
                    FoundCount = roster is not null ? Math.Max(FoundCount, roster.MemberCount) : FoundCount,
                    NewMembersAdded = NewMembersAdded,
                    LastCheckedName = LastCheckedName,
                    StartedAtUtc = StartedAtUtc,
                    CompletedAtUtc = CompletedAtUtc,
                    Roster = roster
                };
            }
        }
    }

    private readonly ConfigStore _store;
    private readonly PlayNcArmoryService _armory;
    private readonly AccountRosterService _roster;
    private readonly CharacterSyncService _me;
    private readonly CombatEngineService _combat;
    private readonly KiskApiService? _kisk;
    private readonly HttpClient _http;

    private readonly Channel<SpottedPlayerWorkItem> _harvesterChannel;
    private readonly Channel<SpottedPlayerWorkItem> _socialHarvesterChannel;
    private readonly ConcurrentDictionary<string, DateTime> _spottedCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTime> _socialCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTime> _bgScanCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, DateTime>> _recentSpottedByServer = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, LegionDiscoveryState> _discoveryJobs = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _harvesterCts = new();
    private readonly Task _harvesterTask;
    private readonly object _dbLock = new();
    private readonly object _favoritesLock = new();
    private readonly object _indexLock = new();
    private readonly object _rateLimitLock = new();
    private readonly object _discoveryLock = new();
    private Dictionary<string, ServerCharacterIndexEntry>? _serverIndexCache;
    private int _dirtyServerIndexUpdates;
    private long _lastServerIndexFlushTickMs;
    private long _infoRateLimitUntilTickMs;
    private long _searchRateLimitUntilTickMs;
    private long _nextInfoDispatchTickMs;
    private int _adaptiveInfoSpacingMs = BaseInfoDispatchSpacingMs;
    private int _consecutiveInfoOk;
    private int _sweepRotation;
    private int _disposed;

    public LegionService(
        ConfigStore store,
        PlayNcArmoryService armory,
        AccountRosterService roster,
        CharacterSyncService me,
        CombatEngineService combat,
        KiskApiService? kisk = null)
    {
        _store = store;
        _armory = armory;
        _roster = roster;
        _me = me;
        _combat = combat;
        _kisk = kisk;

        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", ChromeUserAgent);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        _harvesterChannel = Channel.CreateBounded<SpottedPlayerWorkItem>(new BoundedChannelOptions(HarvesterQueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        _socialHarvesterChannel = Channel.CreateBounded<SpottedPlayerWorkItem>(new BoundedChannelOptions(SocialQueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        _harvesterTask = Task.Run(() => RunHarvesterLoopAsync(_harvesterCts.Token));
    }

    // ==================== FAVORITE LEGIONS PERSISTENCE ====================

    public List<FavoriteLegionEntry> GetFavoriteLegions()
    {
        List<FavoriteLegionEntry> favorites;
        lock (_favoritesLock)
        {
            favorites = _store.Read(FavoritesFileName, () => new List<FavoriteLegionEntry>())
                .Where(f => f is not null && !string.IsNullOrWhiteSpace(f.LegionName))
                .Select(NormalizeFavoriteEntry)
                .ToList();
        }

        // Enrich MemberCount / AvgCombatPower / ServerName / Faction from persisted legions.json when available
        Dictionary<string, LegionDbRecord>? dbSnapshot = null;
        lock (_dbLock)
        {
            try { dbSnapshot = _store.Read(FileName, CreateEmptyDb); } catch { }
        }

        if (dbSnapshot is { Count: > 0 })
        {
            foreach (var fav in favorites)
            {
                if (dbSnapshot.TryGetValue(fav.Key, out var rec) && rec is not null)
                {
                    ApplyLiveStatsToFavorite(fav, rec);
                    continue;
                }

                var fallbackRec = dbSnapshot.Values.FirstOrDefault(r =>
                    r is not null &&
                    string.Equals((r.LegionName ?? "").Trim(), fav.LegionName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(PlayNcArmoryService.NormalizeRegion(r.Region), fav.Region, StringComparison.OrdinalIgnoreCase) &&
                    (fav.ServerId <= 0 || r.ServerId == fav.ServerId));

                if (fallbackRec is not null)
                    ApplyLiveStatsToFavorite(fav, fallbackRec);
            }
        }

        return favorites
            .OrderByDescending(f => f.AddedUtc, StringComparer.Ordinal)
            .ThenBy(f => f.LegionName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public (bool IsFavorite, List<FavoriteLegionEntry> Favorites) ToggleFavoriteLegion(FavoriteLegionEntry entry)
    {
        if (entry is null || string.IsNullOrWhiteSpace(entry.LegionName))
            return (false, GetFavoriteLegions());

        var normalized = NormalizeFavoriteEntry(entry);
        bool isFavorite;

        lock (_favoritesLock)
        {
            var list = _store.Read(FavoritesFileName, () => new List<FavoriteLegionEntry>())
                .Where(f => f is not null && !string.IsNullOrWhiteSpace(f.LegionName))
                .Select(NormalizeFavoriteEntry)
                .ToList();

            var existingIdx = list.FindIndex(f =>
                string.Equals(f.Key, normalized.Key, StringComparison.OrdinalIgnoreCase) ||
                (string.Equals(f.LegionName, normalized.LegionName, StringComparison.OrdinalIgnoreCase) &&
                 string.Equals(f.Region, normalized.Region, StringComparison.OrdinalIgnoreCase) &&
                 (f.ServerId == normalized.ServerId ||
                  (!string.IsNullOrWhiteSpace(f.ServerName) &&
                   string.Equals(f.ServerName, normalized.ServerName, StringComparison.OrdinalIgnoreCase)))));

            if (existingIdx >= 0)
            {
                list.RemoveAt(existingIdx);
                isFavorite = false;
            }
            else
            {
                normalized.AddedUtc = string.IsNullOrWhiteSpace(normalized.AddedUtc)
                    ? DateTime.UtcNow.ToString("O")
                    : normalized.AddedUtc;
                list.Insert(0, normalized);
                isFavorite = true;
            }

            _store.Write(FavoritesFileName, list);
        }

        return (isFavorite, GetFavoriteLegions());
    }

    public List<FavoriteLegionEntry> RemoveFavoriteLegion(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return GetFavoriteLegions();

        var rawKey = key.Trim();
        string unescapedKey;
        try { unescapedKey = Uri.UnescapeDataString(rawKey).Trim(); }
        catch { unescapedKey = rawKey; }

        lock (_favoritesLock)
        {
            var list = _store.Read(FavoritesFileName, () => new List<FavoriteLegionEntry>())
                .Where(f => f is not null && !string.IsNullOrWhiteSpace(f.LegionName))
                .Select(NormalizeFavoriteEntry)
                .ToList();

            var removed = list.RemoveAll(f =>
                string.Equals(f.Key, rawKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f.Key, unescapedKey, StringComparison.OrdinalIgnoreCase));

            if (removed == 0)
            {
                list.RemoveAll(f =>
                    string.Equals(f.LegionName, unescapedKey, StringComparison.OrdinalIgnoreCase));
            }

            _store.Write(FavoritesFileName, list);
        }

        return GetFavoriteLegions();
    }

    private FavoriteLegionEntry NormalizeFavoriteEntry(FavoriteLegionEntry source)
    {
        var cleanLegion = (source.LegionName ?? "").Trim();
        var effectiveServerId = source.ServerId;
        var normRegion = !string.IsNullOrWhiteSpace(source.Region)
            ? PlayNcArmoryService.NormalizeRegion(source.Region)
            : (effectiveServerId > 0 ? ResolveRegion(null, effectiveServerId) : PlayNcArmoryService.NormalizeRegion(_store.GetSettings().DefaultRegion));

        if (effectiveServerId <= 0 && !string.IsNullOrWhiteSpace(source.ServerName))
        {
            effectiveServerId = ResolveServerIdFromCatalog(source.ServerName, normRegion);
        }
        if (effectiveServerId > 0)
        {
            var inferred = PlayNcArmoryService.InferRegionFromServerId(effectiveServerId);
            if (!string.IsNullOrWhiteSpace(inferred))
                normRegion = inferred;
        }

        var serverName = !string.IsNullOrWhiteSpace(source.ServerName)
            ? PlayNcArmoryService.NormalizeServerName(source.ServerName)
            : (effectiveServerId > 0 ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(effectiveServerId)) : "");

        var faction = !string.IsNullOrWhiteSpace(source.Faction)
            ? NormalizeFaction(source.Faction)
            : (effectiveServerId > 0 ? Aion2CatalogService.ResolveServerFaction(effectiveServerId) : "");

        var key = !string.IsNullOrWhiteSpace(source.Key) && source.Key.Contains(':')
            ? source.Key.Trim().ToLowerInvariant()
            : BuildLegionKey(normRegion, effectiveServerId, cleanLegion);

        return new FavoriteLegionEntry
        {
            Key = key,
            LegionName = cleanLegion,
            Region = normRegion,
            ServerId = effectiveServerId,
            ServerName = serverName,
            Faction = faction,
            MemberCount = Math.Max(0, source.MemberCount),
            AvgCombatPower = Math.Max(0, source.AvgCombatPower),
            AddedUtc = string.IsNullOrWhiteSpace(source.AddedUtc) ? DateTime.UtcNow.ToString("O") : source.AddedUtc
        };
    }

    private static void ApplyLiveStatsToFavorite(FavoriteLegionEntry fav, LegionDbRecord rec)
    {
        if (rec.ServerId > 0 && fav.ServerId <= 0)
            fav.ServerId = rec.ServerId;
        if (!string.IsNullOrWhiteSpace(rec.ServerName) && string.IsNullOrWhiteSpace(fav.ServerName))
            fav.ServerName = PlayNcArmoryService.NormalizeServerName(rec.ServerName);
        if (!string.IsNullOrWhiteSpace(rec.Faction) && string.IsNullOrWhiteSpace(fav.Faction))
            fav.Faction = NormalizeFaction(rec.Faction);

        var members = rec.Members ?? new List<LegionMemberDto>();
        if (members.Count > 0)
        {
            fav.MemberCount = members.Count;
            var cps = members.Where(m => m is not null && m.CombatPower > 0).Select(m => m.CombatPower).ToList();
            if (cps.Count > 0)
                fav.AvgCombatPower = (int)Math.Round(cps.Average());
        }
    }

    // ==================== PUBLIC API ====================

    public async Task<LegionRosterDto> GetLegionAsync(
        string legionName,
        int serverId,
        string? region,
        CancellationToken ct = default)
    {
        var cleanLegion = (legionName ?? "").Trim();
        var (resolvedServerId, resolvedRegion) = ResolveContext(cleanLegion, serverId, region);

        if (string.IsNullOrWhiteSpace(cleanLegion))
        {
            return BuildEmptyRoster("", resolvedServerId, resolvedRegion);
        }

        // 1. Immediately seed from ALL local sources + persistent server-characters.json index
        SeedFromAllLocalSources(cleanLegion, resolvedServerId, resolvedRegion);
        SeedFromServerIndex(cleanLegion, resolvedServerId, resolvedRegion);

        // 2. Instant full roster fetch from kisk.app (<400ms live, <1ms cached) + quick own-account alt seed in parallel
        var kiskTask = ImportFromKiskAsync(
            cleanLegion,
            resolvedServerId,
            resolvedRegion,
            serverNameHint: null,
            timeout: TimeSpan.FromSeconds(KiskGetLegionTimeoutSeconds),
            ct: ct);

        var altTask = Task.Run(async () =>
        {
            try
            {
                using var altCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                altCts.CancelAfter(TimeSpan.FromSeconds(3));
                await SeedMissingAccountRosterAltsAsync(resolvedServerId, resolvedRegion, altCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // Return roster immediately if PlayNC alt lookup timed out
            }
            catch
            {
                // Best-effort alt seeding
            }
        }, ct);

        await Task.WhenAll(kiskTask, altTask);

        return BuildRosterDto(cleanLegion, resolvedServerId, resolvedRegion);
    }

    /// <summary>
    /// Silent, non-blocking background legion scan triggered when opening a character's Armory.
    /// Guarded by a 15-minute per-legion cooldown and the user's AutoScanLegionOnArmory toggle.
    /// Immediately imports the full roster from kisk.app (&lt;400ms) and starts rate-limit-safe PlayNC member enrichment
    /// (StartDiscovery if not already running) so every member's real PlayNC characterId, portrait, and CP are cached.
    /// </summary>
    public void EnsureBackgroundScanForCharacter(string? legionName, int serverId, string? region, string? faction = null)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;

        var cleanLegion = (legionName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanLegion))
            return;

        if (!_store.GetSettings().AutoScanLegionOnArmory)
            return;

        var (resolvedServerId, resolvedRegion) = ResolveContext(cleanLegion, serverId, region);
        var key = BuildLegionKey(resolvedRegion, resolvedServerId, cleanLegion);

        // Skip if a discovery job for this legion is already running
        if (_discoveryJobs.TryGetValue(key, out var existingJob))
        {
            lock (existingJob.Sync)
            {
                if (existingJob.Running)
                    return;
            }
        }

        // 15-minute per-legion cooldown so inspecting members of the same guild repeatedly never hammers PlayNC
        var nowUtc = DateTime.UtcNow;
        if (_bgScanCooldowns.TryGetValue(key, out var lastScanUtc) &&
            (nowUtc - lastScanUtc).TotalMinutes < BgScanCooldownMinutes)
        {
            return;
        }

        _bgScanCooldowns[key] = nowUtc;
        if (_bgScanCooldowns.Count > 500)
        {
            PruneExpiredCooldowns(_bgScanCooldowns, BgScanCooldownMinutes, nowUtc);
        }

        var resolvedFaction = NormalizeFaction(faction);
        if (string.IsNullOrWhiteSpace(resolvedFaction) && resolvedServerId > 0)
            resolvedFaction = Aion2CatalogService.ResolveServerFaction(resolvedServerId);

        _ = Task.Run(async () =>
        {
            try
            {
                if (Volatile.Read(ref _disposed) != 0 || _harvesterCts.IsCancellationRequested)
                    return;

                // 1. Seed local caches + persistent server-characters.json index (0 PlayNC calls)
                SeedFromAllLocalSources(cleanLegion, resolvedServerId, resolvedRegion);
                SeedFromServerIndex(cleanLegion, resolvedServerId, resolvedRegion);

                // 2. Immediately import the full legion roster from kisk.app (<400ms live, <1ms cached, 0 PlayNC calls)
                var kiskResult = await ImportFromKiskAsync(
                    cleanLegion,
                    resolvedServerId,
                    resolvedRegion,
                    serverNameHint: null,
                    timeout: TimeSpan.FromSeconds(KiskGetLegionTimeoutSeconds),
                    ct: _harvesterCts.Token).ConfigureAwait(false);

                if (Volatile.Read(ref _disposed) != 0 || _harvesterCts.IsCancellationRequested)
                    return;

                // Stop here whenever kisk.app returned >= 1 member OR local DB already has >= 5 members
                // to guarantee zero automatic PlayNC 429 storms during foreground Armory browsing!
                int kiskMemberCount = kiskResult.MemberNames?.Count ?? 0;
                var localMembers = GetExistingLegionMembersSnapshot(cleanLegion, resolvedServerId, resolvedRegion);
                if (kiskMemberCount >= 1 || localMembers.Count >= 5)
                    return;

                // Respect toggle if user disabled auto-scan while kisk.app import was in flight
                if (!_store.GetSettings().AutoScanLegionOnArmory)
                    return;

                // 3. Fallback ONLY when kisk.app returned 0 AND local has < 5 members
                StartDiscovery(new DiscoverLegionRequest
                {
                    LegionName = cleanLegion,
                    ServerId = resolvedServerId,
                    Region = resolvedRegion,
                    Faction = resolvedFaction,
                    DeepScan = false
                });
            }
            catch
            {
                // Silent fire-and-forget scan must never throw unobserved exceptions
            }
        }, CancellationToken.None);
    }

    /// <summary>
    /// Persists a freshly resolved PlayNC characterId into both server-characters.json and legions.json
    /// so subsequent legion member clicks never suffer HTTP 404 or redundant PlayNC searches.
    /// </summary>
    public void CacheResolvedCharacterId(string name, string characterId, int serverId, string region, string? legionName = null)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;

        var cleanName = (name ?? "").Trim();
        var cleanId = PlayNcArmoryService.SafeUnescape(characterId);
        if (!IsValidRealPlayerName(cleanName) || !PlayNcArmoryService.IsLikelyPlayNcCharacterId(cleanId))
            return;

        var cleanLegion = (legionName ?? "").Trim();
        var effectiveServerId = serverId;
        if (effectiveServerId <= 0)
        {
            var resolved = ResolveContext(cleanLegion, 0, region);
            effectiveServerId = resolved.ServerId;
        }
        if (effectiveServerId <= 0)
            return;

        var effectiveRegion = ResolveRegion(region, effectiveServerId);
        var serverName = PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(effectiveServerId));
        var faction = Aion2CatalogService.ResolveServerFaction(effectiveServerId);
        var nowIso = DateTime.UtcNow.ToString("O");

        // 1. Persist into server-characters.json immediately
        var idxKey = BuildServerCharacterKey(effectiveRegion, effectiveServerId, cleanName);
        lock (_indexLock)
        {
            var map = LoadServerIndexLocked();
            if (map.TryGetValue(idxKey, out var existing) && existing is not null)
            {
                bool changed = false;
                if (!string.Equals(existing.CharacterId, cleanId, StringComparison.Ordinal))
                {
                    existing.CharacterId = cleanId;
                    changed = true;
                }
                if (!string.IsNullOrWhiteSpace(cleanLegion) &&
                    !string.Equals(existing.LegionName, cleanLegion, StringComparison.OrdinalIgnoreCase))
                {
                    existing.LegionName = cleanLegion;
                    existing.UpdatedUtc = nowIso;
                    changed = true;
                }
                if (string.IsNullOrWhiteSpace(existing.ServerName) && !string.IsNullOrWhiteSpace(serverName))
                {
                    existing.ServerName = serverName;
                    changed = true;
                }
                if (string.IsNullOrWhiteSpace(existing.Faction) && !string.IsNullOrWhiteSpace(faction))
                {
                    existing.Faction = faction;
                    changed = true;
                }

                if (changed)
                {
                    _store.Write(ServerIndexFileName, map);
                    _dirtyServerIndexUpdates = 0;
                    _lastServerIndexFlushTickMs = Environment.TickCount64;
                }
            }
            else
            {
                map[idxKey] = new ServerCharacterIndexEntry
                {
                    CharacterId = cleanId,
                    Name = cleanName,
                    LegionName = cleanLegion,
                    ServerId = effectiveServerId,
                    ServerName = serverName,
                    Faction = faction,
                    Region = effectiveRegion,
                    UpdatedUtc = !string.IsNullOrWhiteSpace(cleanLegion) ? nowIso : DateTime.MinValue.ToString("O")
                };
                _store.Write(ServerIndexFileName, map);
                _dirtyServerIndexUpdates = 0;
                _lastServerIndexFlushTickMs = Environment.TickCount64;
            }
        }

        // 2. Backfill matching member rows in legions.json (avoid unnecessary writes if already up to date)
        lock (_dbLock)
        {
            var db = _store.Read(FileName, CreateEmptyDb);
            bool mutated = false;

            foreach (var rec in db.Values)
            {
                if (rec?.Members is null || rec.Members.Count == 0)
                    continue;
                if (rec.ServerId > 0 && rec.ServerId != effectiveServerId)
                    continue;
                if (!string.Equals(PlayNcArmoryService.NormalizeRegion(rec.Region), effectiveRegion, StringComparison.OrdinalIgnoreCase))
                    continue;

                bool isTargetLegion = !string.IsNullOrWhiteSpace(cleanLegion) &&
                    string.Equals((rec.LegionName ?? "").Trim(), cleanLegion, StringComparison.OrdinalIgnoreCase);

                foreach (var m in rec.Members)
                {
                    if (m is null || !string.Equals(m.Name?.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!IsRealPlayNcId(m.CharacterId) || (isTargetLegion && !string.Equals(SafeUnescape(m.CharacterId), cleanId, StringComparison.Ordinal)))
                    {
                        m.CharacterId = cleanId;
                        m.Source = NormalizeMemberSource(m.Source, cleanId);
                        m.UpdatedUtc = nowIso;
                        rec.LastUpdatedUtc = nowIso;
                        mutated = true;
                    }
                }
            }

            if (mutated)
            {
                _store.Write(FileName, db);
            }
        }
    }

    public LegionDiscoveryStatusDto StartDiscovery(DiscoverLegionRequest? req)
    {
        var isDe = IsDe();
        var cleanLegion = (req?.LegionName ?? "").Trim();
        var (resolvedServerId, resolvedRegion) = ResolveContext(cleanLegion, req?.ServerId ?? 0, req?.Region);
        var resolvedFaction = NormalizeFaction(req?.Faction);
        if (string.IsNullOrWhiteSpace(resolvedFaction) && resolvedServerId > 0)
            resolvedFaction = Aion2CatalogService.ResolveServerFaction(resolvedServerId);

        var resolvedServerName = resolvedServerId > 0
            ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(resolvedServerId))
            : "";

        if (string.IsNullOrWhiteSpace(cleanLegion))
        {
            return new LegionDiscoveryStatusDto
            {
                LegionName = "",
                ServerId = resolvedServerId,
                ServerName = resolvedServerName,
                Region = resolvedRegion,
                Faction = resolvedFaction,
                Running = false,
                Stage = "error",
                Message = isDe ? "Legionsname ist erforderlich." : "Legion name is required.",
                Roster = BuildEmptyRoster("", resolvedServerId, resolvedRegion)
            };
        }

        // Seed immediately from all local sources + persistent server index before spawning background job
        SeedFromAllLocalSources(cleanLegion, resolvedServerId, resolvedRegion);
        SeedFromServerIndex(cleanLegion, resolvedServerId, resolvedRegion);

        var key = BuildLegionKey(resolvedRegion, resolvedServerId, cleanLegion);
        var deepScan = req?.DeepScan ?? true;
        LegionDiscoveryState state;
        LegionRosterDto initialRoster;
        CancellationTokenSource jobCts;

        // Atomically reuse an already running job or register a new one (prevents duplicate concurrent discovery jobs)
        lock (_discoveryLock)
        {
            if (_discoveryJobs.TryGetValue(key, out var existing))
            {
                lock (existing.Sync)
                {
                    if (existing.Running)
                    {
                        var liveRoster = BuildRosterDto(existing.LegionName, existing.ServerId, existing.Region);
                        return existing.ToDto(liveRoster);
                    }
                }
            }

            initialRoster = BuildRosterDto(cleanLegion, resolvedServerId, resolvedRegion);
            if (string.IsNullOrWhiteSpace(resolvedServerName))
                resolvedServerName = initialRoster.ServerName;
            if (string.IsNullOrWhiteSpace(resolvedFaction))
                resolvedFaction = initialRoster.Faction;

            var nowIso = DateTime.UtcNow.ToString("O");
            state = new LegionDiscoveryState
            {
                Key = key,
                LegionName = cleanLegion,
                ServerId = resolvedServerId,
                ServerName = resolvedServerName,
                Region = resolvedRegion,
                Faction = resolvedFaction,
                Running = true,
                Stage = "harvesting",
                Message = isDe
                    ? $"Lade Legionsliste für {cleanLegion} ({resolvedServerName} · {resolvedRegion.ToUpperInvariant()})…"
                    : $"Loading legion roster for {cleanLegion} ({resolvedServerName} · {resolvedRegion.ToUpperInvariant()})…",
                CheckedCount = 0,
                TotalCandidates = 0,
                FoundCount = initialRoster.MemberCount,
                NewMembersAdded = 0,
                LastCheckedName = "",
                StartedAtUtc = nowIso,
                CompletedAtUtc = null
            };

            jobCts = CancellationTokenSource.CreateLinkedTokenSource(_harvesterCts.Token);
            state.JobCts = jobCts;
            _discoveryJobs[key] = state;
            state.RunningTask = Task.Run(() => RunDiscoveryJobAsync(state, deepScan, jobCts.Token));
        }

        return state.ToDto(initialRoster);
    }

    public LegionDiscoveryStatusDto StopDiscovery(string legionName, int serverId, string? region)
    {
        var isDe = IsDe();
        var cleanLegion = (legionName ?? "").Trim();
        var (resolvedServerId, resolvedRegion) = ResolveContext(cleanLegion, serverId, region);
        var key = BuildLegionKey(resolvedRegion, resolvedServerId, cleanLegion);

        LegionDiscoveryState? state = null;
        if (!string.IsNullOrWhiteSpace(cleanLegion))
        {
            if (!_discoveryJobs.TryGetValue(key, out state))
            {
                state = _discoveryJobs.Values.FirstOrDefault(j =>
                    string.Equals(j.LegionName, cleanLegion, StringComparison.OrdinalIgnoreCase) &&
                    (serverId <= 0 || j.ServerId == resolvedServerId) &&
                    (string.IsNullOrWhiteSpace(region) || string.Equals(j.Region, resolvedRegion, StringComparison.OrdinalIgnoreCase)));
            }
        }
        else
        {
            state = _discoveryJobs.Values.FirstOrDefault(j => j.Running);
        }

        if (state is not null)
        {
            CancellationTokenSource? ctsToCancel;
            lock (state.Sync)
            {
                state.ManuallyStopped = true;
                ctsToCancel = state.JobCts;
                if (state.Running)
                {
                    state.Running = false;
                    state.Stage = "stopped";
                    state.CompletedAtUtc = DateTime.UtcNow.ToString("O");
                    state.Message = isDe
                        ? $"Scan gestoppt — {state.FoundCount} Mitglieder in {state.LegionName} gespeichert."
                        : $"Scan stopped — {state.FoundCount} members saved in {state.LegionName}.";
                }
            }

            try { ctsToCancel?.Cancel(); } catch { }

            var stoppedRoster = BuildRosterDto(state.LegionName, state.ServerId, state.Region);
            return state.ToDto(stoppedRoster);
        }

        var roster = string.IsNullOrWhiteSpace(cleanLegion)
            ? BuildEmptyRoster("", resolvedServerId, resolvedRegion)
            : BuildRosterDto(cleanLegion, resolvedServerId, resolvedRegion);

        return new LegionDiscoveryStatusDto
        {
            LegionName = cleanLegion,
            ServerId = roster.ServerId,
            ServerName = roster.ServerName,
            Region = roster.Region,
            Faction = roster.Faction,
            Running = false,
            Stage = "stopped",
            Message = isDe ? "Kein aktiver Legions-Scan aktiv." : "No active Legion scan running.",
            FoundCount = roster.MemberCount,
            CompletedAtUtc = DateTime.UtcNow.ToString("O"),
            Roster = roster
        };
    }

    public LegionDiscoveryStatusDto GetDiscoveryStatus(string legionName, int serverId, string? region)
    {
        var cleanLegion = (legionName ?? "").Trim();
        var (resolvedServerId, resolvedRegion) = ResolveContext(cleanLegion, serverId, region);
        var key = BuildLegionKey(resolvedRegion, resolvedServerId, cleanLegion);

        LegionDiscoveryState? state = null;
        if (!string.IsNullOrWhiteSpace(cleanLegion))
        {
            if (!_discoveryJobs.TryGetValue(key, out state) && serverId <= 0)
            {
                state = _discoveryJobs.Values.FirstOrDefault(j =>
                    string.Equals(j.LegionName, cleanLegion, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(j.Region, resolvedRegion, StringComparison.OrdinalIgnoreCase));
            }
        }

        var roster = string.IsNullOrWhiteSpace(cleanLegion)
            ? BuildEmptyRoster("", resolvedServerId, resolvedRegion)
            : BuildRosterDto(cleanLegion, state?.ServerId > 0 ? state.ServerId : resolvedServerId, state?.Region ?? resolvedRegion);

        if (state is not null)
        {
            return state.ToDto(roster);
        }

        return new LegionDiscoveryStatusDto
        {
            LegionName = cleanLegion,
            ServerId = roster.ServerId,
            ServerName = roster.ServerName,
            Region = roster.Region,
            Faction = roster.Faction,
            Running = false,
            Stage = "idle",
            Message = "",
            CheckedCount = 0,
            TotalCandidates = 0,
            FoundCount = roster.MemberCount,
            NewMembersAdded = 0,
            LastCheckedName = "",
            StartedAtUtc = "",
            CompletedAtUtc = null,
            Roster = roster
        };
    }

    public void EnqueueSpottedPlayer(string name, int serverId, string? region)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;

        var cleanName = (name ?? "").Trim();
        if (!IsValidRealPlayerName(cleanName))
            return;

        var effectiveServerId = serverId > 0 ? serverId : _me.GetCurrent().ServerId;
        if (effectiveServerId <= 0)
            return;

        var normRegion = ResolveRegion(region, effectiveServerId);
        TrackRecentSpottedPlayer(normRegion, effectiveServerId, cleanName);

        var cooldownKey = $"{normRegion}:{effectiveServerId}:{cleanName.ToLowerInvariant()}";
        var nowUtc = DateTime.UtcNow;

        if (_spottedCooldowns.TryGetValue(cooldownKey, out var lastSeen) &&
            (nowUtc - lastSeen).TotalMinutes < HarvesterCooldownMinutes)
        {
            return;
        }

        _spottedCooldowns[cooldownKey] = nowUtc;

        if (_spottedCooldowns.Count > 2000)
        {
            PruneExpiredCooldowns(_spottedCooldowns, HarvesterCooldownMinutes, nowUtc);
        }

        _harvesterChannel.Writer.TryWrite(new SpottedPlayerWorkItem(cleanName, effectiveServerId, normRegion, IsPrioritySocial: false));
    }

    /// <summary>
    /// Enqueues ALL names captured from in-game S2C social / Legion window (G) frames into the
    /// priority PlayNC verifier (250ms spacing, up to 80 names) and verifies each against PlayNC Armory.
    /// </summary>
    public void EnqueueSocialRosterCandidates(IReadOnlyList<string> candidateNames, int serverId, string region)
    {
        if (Volatile.Read(ref _disposed) != 0 || candidateNames is null || candidateNames.Count == 0)
            return;

        var effectiveServerId = serverId > 0 ? serverId : _me.GetCurrent().ServerId;
        if (effectiveServerId <= 0)
            return;

        var normRegion = ResolveRegion(region, effectiveServerId);
        var nowUtc = DateTime.UtcNow;
        var seenBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int accepted = 0;

        foreach (var raw in candidateNames)
        {
            var cleanName = (raw ?? "").Trim();
            if (!IsValidRealPlayerName(cleanName))
                continue;

            if (!seenBatch.Add(cleanName))
                continue;

            TrackRecentSpottedPlayer(normRegion, effectiveServerId, cleanName);

            var cooldownKey = $"{normRegion}:{effectiveServerId}:{cleanName.ToLowerInvariant()}";
            if (_socialCooldowns.TryGetValue(cooldownKey, out var lastChecked) &&
                (nowUtc - lastChecked).TotalMinutes < SocialCooldownMinutes)
            {
                continue;
            }

            _socialCooldowns[cooldownKey] = nowUtc;
            _socialHarvesterChannel.Writer.TryWrite(new SpottedPlayerWorkItem(cleanName, effectiveServerId, normRegion, IsPrioritySocial: true));

            accepted++;
            if (accepted >= SocialMaxBatchNames)
                break;
        }

        if (_socialCooldowns.Count > 2000)
        {
            PruneExpiredCooldowns(_socialCooldowns, SocialCooldownMinutes, nowUtc);
        }
    }

    public void RecordCharacterProfile(CharacterDetailDto? detail)
    {
        if (detail is null)
            return;

        RecordCharacterProfile(detail, source: VerifiedArmorySource, overwriteSource: false);
    }

    public void RecordCharacterProfile(CharacterDetailDto? detail, string source, bool overwriteSource)
    {
        if (detail is null || string.IsNullOrWhiteSpace(detail.Name))
            return;

        if (IsDemoId(detail.Id) || !IsValidRealPlayerName(detail.Name))
            return;

        var serverId = detail.ServerId > 0
            ? detail.ServerId
            : ResolveServerIdFallback(detail.Server, detail.Region);
        if (serverId <= 0)
            return;

        var normRegion = ResolveRegion(detail.Region, serverId);
        var cleanLegion = (detail.Legion ?? "").Trim();

        // Always persist into data/server-characters.json (even if the character has no Legion!)
        UpsertServerIndexFromDetail(detail, serverId, normRegion);

        var normalizedSource = NormalizeMemberSource(source, detail.Id);
        var memberDto = ToMemberDto(detail, serverId, normRegion, normalizedSource);

        lock (_dbLock)
        {
            _store.Update(FileName, CreateEmptyDb, db =>
            {
                UpsertCharacterInDb(db, memberDto, cleanLegion, overwriteSource, pruneOldLegions: true);
                return db;
            });
        }
    }

    public async Task<AddLegionMemberResultDto> AddMemberAsync(
        AddLegionMemberRequest req,
        CancellationToken ct = default)
    {
        var isDe = IsDe();
        var cleanLegion = (req?.LegionName ?? "").Trim();
        var cleanCharName = (req?.CharacterName ?? "").Trim();
        var (serverId, normRegion) = ResolveContext(cleanLegion, req?.ServerId ?? 0, req?.Region);

        if (string.IsNullOrWhiteSpace(cleanLegion) || string.IsNullOrWhiteSpace(cleanCharName))
        {
            return new AddLegionMemberResultDto
            {
                Added = false,
                MatchedLegion = "",
                Message = isDe
                    ? "Legionsname und Charaktername sind erforderlich."
                    : "Legion name and character name are required.",
                Roster = BuildRosterDto(cleanLegion, serverId, normRegion)
            };
        }

        SeedFromAllLocalSources(cleanLegion, serverId, normRegion);
        SeedFromServerIndex(cleanLegion, serverId, normRegion);

        var detail = await ResolveCharacterByNameAsync(cleanCharName, serverId, normRegion, forceRefresh: true, ct);
        if (detail is null)
        {
            return new AddLegionMemberResultDto
            {
                Added = false,
                MatchedLegion = "",
                Message = isDe
                    ? $"Charakter '{cleanCharName}' wurde auf diesem Server in der PlayNC Armory nicht gefunden."
                    : $"Character '{cleanCharName}' was not found on this server in PlayNC Armory.",
                Roster = BuildRosterDto(cleanLegion, serverId, normRegion)
            };
        }

        var actualLegion = (detail.Legion ?? "").Trim();
        var effectiveServerId = detail.ServerId > 0 ? detail.ServerId : serverId;
        var effectiveRegion = ResolveRegion(detail.Region, effectiveServerId);
        var memberDto = ToMemberDto(detail, effectiveServerId, effectiveRegion, VerifiedArmorySource);

        UpsertServerIndexFromDetail(detail, effectiveServerId, effectiveRegion);

        if (!string.Equals(actualLegion, cleanLegion, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(actualLegion))
            {
                RecordCharacterProfile(detail, VerifiedArmorySource, overwriteSource: false);
            }

            var legionLabel = string.IsNullOrWhiteSpace(actualLegion)
                ? (isDe ? "keiner Legion" : "no Legion")
                : $"'{actualLegion}'";

            return new AddLegionMemberResultDto
            {
                Added = false,
                MatchedLegion = actualLegion,
                Message = isDe
                    ? $"{detail.Name} gehört aktuell zu {legionLabel}, nicht zu '{cleanLegion}'."
                    : $"{detail.Name} currently belongs to {legionLabel}, not '{cleanLegion}'.",
                Member = memberDto,
                Roster = BuildRosterDto(cleanLegion, serverId, normRegion)
            };
        }

        RecordCharacterProfile(detail, VerifiedArmorySource, overwriteSource: true);

        return new AddLegionMemberResultDto
        {
            Added = true,
            MatchedLegion = actualLegion,
            Message = isDe
                ? $"{detail.Name} wurde zur Legion '{cleanLegion}' hinzugefügt."
                : $"{detail.Name} was added to Legion '{cleanLegion}'.",
            Member = memberDto,
            Roster = BuildRosterDto(cleanLegion, effectiveServerId, effectiveRegion)
        };
    }

    public async Task<BatchImportLegionResultDto> BatchImportMembersAsync(
        BatchImportLegionRequest req,
        CancellationToken ct = default)
    {
        var cleanLegion = (req?.LegionName ?? "").Trim();
        var (serverId, normRegion) = ResolveContext(cleanLegion, req?.ServerId ?? 0, req?.Region);

        var parsedNames = ParseAndDeduplicateNames(req?.Names, BatchMaxNames);
        if (string.IsNullOrWhiteSpace(cleanLegion) || parsedNames.Count == 0)
        {
            return new BatchImportLegionResultDto
            {
                RequestedCount = parsedNames.Count,
                AddedCount = 0,
                SkippedOtherLegionCount = 0,
                NotFoundNames = new List<string>(),
                WrongLegionNames = new List<string>(),
                Roster = BuildRosterDto(cleanLegion, serverId, normRegion)
            };
        }

        SeedFromAllLocalSources(cleanLegion, serverId, normRegion);
        SeedFromServerIndex(cleanLegion, serverId, normRegion);

        var notFoundBag = new ConcurrentBag<string>();
        var wrongLegionBag = new ConcurrentBag<string>();
        var matchedProfiles = new ConcurrentBag<CharacterDetailDto>();
        var otherLegionProfiles = new ConcurrentBag<CharacterDetailDto>();
        var allResolvedProfiles = new ConcurrentBag<CharacterDetailDto>();

        using var sem = new SemaphoreSlim(ConcurrentPlayNcLookups, ConcurrentPlayNcLookups);
        var tasks = parsedNames.Select(async candidateName =>
        {
            await sem.WaitAsync(ct);
            try
            {
                var detail = await ResolveCharacterByNameAsync(candidateName, serverId, normRegion, forceRefresh: true, ct);
                if (detail is null)
                {
                    notFoundBag.Add(candidateName);
                    return;
                }

                allResolvedProfiles.Add(detail);

                var actualLegion = (detail.Legion ?? "").Trim();
                if (string.Equals(actualLegion, cleanLegion, StringComparison.OrdinalIgnoreCase))
                {
                    matchedProfiles.Add(detail);
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(actualLegion))
                        otherLegionProfiles.Add(detail);

                    var label = string.IsNullOrWhiteSpace(actualLegion)
                        ? $"{detail.Name} (No Legion)"
                        : $"{detail.Name} ({actualLegion})";
                    wrongLegionBag.Add(label);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                notFoundBag.Add(candidateName);
            }
            finally
            {
                sem.Release();
            }
        }).ToList();

        await Task.WhenAll(tasks);

        var allResolved = allResolvedProfiles.ToList();
        if (allResolved.Count > 0)
        {
            UpsertServerIndexBatch(allResolved, serverId, normRegion);
        }

        var matchedList = matchedProfiles.ToList();
        var otherList = otherLegionProfiles.ToList();

        if (matchedList.Count > 0 || otherList.Count > 0)
        {
            lock (_dbLock)
            {
                _store.Update(FileName, CreateEmptyDb, db =>
                {
                    foreach (var detail in matchedList)
                    {
                        var effServer = detail.ServerId > 0 ? detail.ServerId : serverId;
                        var effRegion = ResolveRegion(detail.Region, effServer);
                        var dto = ToMemberDto(detail, effServer, effRegion, VerifiedArmorySource);
                        UpsertCharacterInDb(db, dto, cleanLegion, overwriteSource: true, pruneOldLegions: true);
                    }

                    foreach (var detail in otherList)
                    {
                        var effServer = detail.ServerId > 0 ? detail.ServerId : serverId;
                        var effRegion = ResolveRegion(detail.Region, effServer);
                        var dto = ToMemberDto(detail, effServer, effRegion, VerifiedArmorySource);
                        UpsertCharacterInDb(db, dto, (detail.Legion ?? "").Trim(), overwriteSource: false, pruneOldLegions: true);
                    }

                    return db;
                });
            }
        }

        var notFound = notFoundBag.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        var wrongLegion = wrongLegionBag.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

        return new BatchImportLegionResultDto
        {
            RequestedCount = parsedNames.Count,
            AddedCount = matchedList.Count,
            SkippedOtherLegionCount = wrongLegion.Count,
            NotFoundNames = notFound,
            WrongLegionNames = wrongLegion,
            Roster = BuildRosterDto(cleanLegion, serverId, normRegion)
        };
    }

    public async Task<LegionRosterDto> RefreshLegionAsync(
        string legionName,
        int serverId,
        string? region,
        CancellationToken ct = default)
    {
        var cleanLegion = (legionName ?? "").Trim();
        var (resolvedServerId, resolvedRegion) = ResolveContext(cleanLegion, serverId, region);
        if (string.IsNullOrWhiteSpace(cleanLegion))
            return BuildEmptyRoster("", resolvedServerId, resolvedRegion);

        StartDiscovery(new DiscoverLegionRequest
        {
            LegionName = cleanLegion,
            ServerId = resolvedServerId,
            Region = resolvedRegion,
            DeepScan = true
        });

        var key = BuildLegionKey(resolvedRegion, resolvedServerId, cleanLegion);
        if (_discoveryJobs.TryGetValue(key, out var state))
        {
            Task? taskToAwait;
            lock (state.Sync)
            {
                taskToAwait = state.RunningTask;
            }

            if (taskToAwait is not null)
            {
                await taskToAwait.WaitAsync(ct);
            }
        }

        return BuildRosterDto(cleanLegion, resolvedServerId, resolvedRegion);
    }

    // ==================== LOCATION-BOUND MULTI-SOURCE DISCOVERY ENGINE ====================

    private async Task RunDiscoveryJobAsync(LegionDiscoveryState state, bool deepScan, CancellationToken ct)
    {
        var isDe = IsDe();
        var targetLegion = state.LegionName;
        var targetRegion = state.Region;
        var targetServerId = state.ServerId;
        var targetServerName = state.ServerName;
        var targetFaction = state.Faction;

        // Per-job wall-clock safety timeout so StartDiscovery / RefreshLegionAsync can never hang indefinitely
        using var jobTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        jobTimeoutCts.CancelAfter(TimeSpan.FromMinutes(DiscoveryTimeoutMinutes));
        var jobCt = jobTimeoutCts.Token;
        bool hitRateLimitCeiling = false;
        bool timedOut = false;

        try
        {
            // 0a. Normalize exact Location via PlayNcArmoryService.GetServersAsync(region) (bounded 4s so discovery never stalls)
            if (targetServerId <= 0 || string.IsNullOrWhiteSpace(targetServerName) || string.IsNullOrWhiteSpace(targetFaction))
            {
                try
                {
                    using var srvCts = CancellationTokenSource.CreateLinkedTokenSource(jobCt);
                    srvCts.CancelAfter(TimeSpan.FromSeconds(4));
                    var servers = await _armory.GetServersAsync(targetRegion, srvCts.Token);
                    ServerStatusDto? matchedServer = null;
                    if (targetServerId > 0)
                    {
                        var sidText = targetServerId.ToString();
                        matchedServer = servers.FirstOrDefault(s => string.Equals(s.Id, sidText, StringComparison.OrdinalIgnoreCase));
                    }
                    else if (!string.IsNullOrWhiteSpace(targetServerName))
                    {
                        matchedServer = servers.FirstOrDefault(s =>
                            string.Equals(PlayNcArmoryService.NormalizeServerName(s.Name), targetServerName, StringComparison.OrdinalIgnoreCase));
                    }

                    if (matchedServer is not null)
                    {
                        if (int.TryParse(matchedServer.Id, out var parsedSid) && parsedSid > 0)
                            targetServerId = parsedSid;
                        if (!string.IsNullOrWhiteSpace(matchedServer.Name))
                            targetServerName = PlayNcArmoryService.NormalizeServerName(matchedServer.Name);
                        if (!string.IsNullOrWhiteSpace(matchedServer.Faction))
                            targetFaction = NormalizeFaction(matchedServer.Faction);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    // Keep catalog-resolved server metadata if GetServersAsync fails transiently
                }
            }

            if (string.IsNullOrWhiteSpace(targetServerName) && targetServerId > 0)
                targetServerName = PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(targetServerId));
            if (string.IsNullOrWhiteSpace(targetFaction) && targetServerId > 0)
                targetFaction = Aion2CatalogService.ResolveServerFaction(targetServerId);

            // Capture baseline existing members BEFORE instant kisk.app import so NewMembersAdded reflects newly discovered players
            var initialMemberKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var newlyAddedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var existingMembers = GetExistingLegionMembersSnapshot(targetLegion, targetServerId, targetRegion);
            foreach (var m in existingMembers)
            {
                if (!string.IsNullOrWhiteSpace(m.Name))
                    initialMemberKeys.Add(m.Name.Trim());
            }

            // 0b. Instant kisk.app Legion Roster Fetch FIRST so FoundCount jumps to all indexed members in <0.5s!
            int kiskImportedCount = 0;
            var kiskImportedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_kisk is not null && !jobCt.IsCancellationRequested)
            {
                lock (state.Sync)
                {
                    state.ServerId = targetServerId;
                    state.ServerName = targetServerName;
                    state.Faction = targetFaction;
                    state.Stage = "harvesting";
                    state.Message = isDe
                        ? $"Lade vollständige Legionsliste von kisk.app für {targetLegion}…"
                        : $"Fetching instant roster from kisk.app for {targetLegion}…";
                }

                var kiskResult = await ImportFromKiskAsync(
                    targetLegion,
                    targetServerId,
                    targetRegion,
                    serverNameHint: targetServerName,
                    timeout: TimeSpan.FromSeconds(KiskDiscoveryTimeoutSeconds),
                    ct: jobCt);

                if (kiskResult.Intel is not null && kiskResult.MemberNames.Count > 0)
                {
                    kiskImportedCount = kiskResult.MemberNames.Count;
                    foreach (var kmName in kiskResult.MemberNames)
                    {
                        kiskImportedNames.Add(kmName);
                        if (!initialMemberKeys.Contains(kmName))
                            newlyAddedKeys.Add(kmName);
                    }

                    if (string.IsNullOrWhiteSpace(targetFaction) && !string.IsNullOrWhiteSpace(kiskResult.Intel.Faction))
                        targetFaction = NormalizeFaction(kiskResult.Intel.Faction);

                    // Reload snapshot so newly imported kisk.app members immediately enter Stage 2 enrichment!
                    existingMembers = GetExistingLegionMembersSnapshot(targetLegion, targetServerId, targetRegion);

                    lock (state.Sync)
                    {
                        state.Faction = targetFaction;
                        state.FoundCount = Math.Max(state.FoundCount, existingMembers.Count);
                        state.NewMembersAdded = newlyAddedKeys.Count;
                        state.Message = isDe
                            ? $"kisk.app: {existingMembers.Count} Mitglieder in {targetLegion} geladen — reiche PlayNC Armory-Details nach…"
                            : $"kisk.app: loaded {existingMembers.Count} members in {targetLegion} — enriching with PlayNC Armory…";
                    }
                }
            }

            bool kiskProvidedFullRoster = kiskImportedCount >= KiskFullRosterSkipSweepThreshold;

            lock (state.Sync)
            {
                state.ServerId = targetServerId;
                state.ServerName = targetServerName;
                state.Faction = targetFaction;
                state.Stage = "harvesting";
                if (kiskImportedCount == 0)
                {
                    state.Message = isDe
                        ? $"Sammle Kandidaten auf {targetServerName} ({targetRegion.ToUpperInvariant()} · {targetFaction})…"
                        : $"Harvesting candidates on {targetServerName} ({targetRegion.ToUpperInvariant()} · {targetFaction})…";
                }
            }

            // ==================== STAGE 1: HARVEST ALL LOCATION-MATCHED CANDIDATES ====================
            var candidates = new Dictionary<string, DiscoveryCandidate>(StringComparer.OrdinalIgnoreCase);

            void AddCandidate(string? name, string? charId, int priority, bool isExistingMember = false, int level = 0, int combatPower = 0)
            {
                var clean = (name ?? "").Trim();
                if (!IsValidRealPlayerName(clean))
                    return;

                var realId = IsRealPlayNcId(charId) ? charId!.Trim() : null;
                if (candidates.TryGetValue(clean, out var existingCand))
                {
                    if (priority < existingCand.Priority)
                        existingCand.Priority = priority;
                    if (isExistingMember)
                        existingCand.IsExistingMember = true;
                    if (level > existingCand.Level)
                        existingCand.Level = level;
                    if (combatPower > existingCand.CombatPower)
                        existingCand.CombatPower = combatPower;
                    if (string.IsNullOrWhiteSpace(existingCand.CharacterId) && !string.IsNullOrWhiteSpace(realId))
                        existingCand.CharacterId = realId;
                    return;
                }

                candidates[clean] = new DiscoveryCandidate
                {
                    Name = clean,
                    CharacterId = realId,
                    Priority = priority,
                    Level = level,
                    CombatPower = combatPower,
                    IsExistingMember = isExistingMember
                };
            }

            // 1.1 Existing members of this Legion in legions.json (prioritize unenriched kisk.app imports first!)
            foreach (var m in existingMembers)
            {
                bool needsPlayNcEnrichment = !IsRealPlayNcId(m.CharacterId) || string.IsNullOrWhiteSpace(m.ProfileImageUrl);
                int memberPriority = needsPlayNcEnrichment ? 0 : 1;
                AddCandidate(m.Name, m.CharacterId, priority: memberPriority, isExistingMember: true, level: m.Level, combatPower: m.CombatPower);
            }

            // 1.2 Persistent server-characters.json index on the same (Region, ServerId)
            var indexSnapshot = ReadServerIndexSnapshot();
            var staleThresholdUtc = DateTime.UtcNow.AddHours(-ServerIndexFreshHours);
            var freshNonMatchingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in indexSnapshot.Values)
            {
                if (entry is null || entry.ServerId != targetServerId)
                    continue;
                if (!string.Equals(PlayNcArmoryService.NormalizeRegion(entry.Region), targetRegion, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.IsNullOrWhiteSpace(targetFaction) &&
                    !string.IsNullOrWhiteSpace(entry.Faction) &&
                    !string.Equals(NormalizeFaction(entry.Faction), targetFaction, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Reuse cached PlayNC CharacterId for already-queued kisk.app/existing members to save 1 search HTTP call per member!
                var cleanEntryName = (entry.Name ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(cleanEntryName) &&
                    IsRealPlayNcId(entry.CharacterId) &&
                    candidates.TryGetValue(cleanEntryName, out var knownCand) &&
                    string.IsNullOrWhiteSpace(knownCand.CharacterId))
                {
                    knownCand.CharacterId = entry.CharacterId.Trim();
                }

                var entryLegion = (entry.LegionName ?? "").Trim();
                bool hasUpdated = DateTime.TryParse(entry.UpdatedUtc, out var updatedUtc);
                bool isNeverVerified = !hasUpdated || updatedUtc.Year <= 1900;
                bool isFresh = hasUpdated && !isNeverVerified && updatedUtc.ToUniversalTime() >= staleThresholdUtc;

                if (string.Equals(entryLegion, targetLegion, StringComparison.OrdinalIgnoreCase))
                {
                    AddCandidate(entry.Name, entry.CharacterId, priority: 1, level: entry.Level, combatPower: entry.CombatPower);
                }
                else if (isNeverVerified)
                {
                    // Prioritize ALL unverified Lv.40+ / high-CP (or unknown level 0) characters on this server FIRST!
                    if (entry.Level == 0 || entry.Level >= 40)
                        AddCandidate(entry.Name, entry.CharacterId, priority: 5, level: entry.Level, combatPower: entry.CombatPower);
                    else if (entry.Level >= 15)
                        AddCandidate(entry.Name, entry.CharacterId, priority: 8, level: entry.Level, combatPower: entry.CombatPower);
                }
                else if (!isFresh)
                {
                    if (entry.Level == 0 || entry.Level >= 40)
                        AddCandidate(entry.Name, entry.CharacterId, priority: 7, level: entry.Level, combatPower: entry.CombatPower);
                }
                else if (!string.IsNullOrWhiteSpace(cleanEntryName))
                {
                    freshNonMatchingNames.Add(cleanEntryName);
                }
            }

            // 1.3 AccountRoster, Pinned Characters, CharacterSyncService, and cached Armory profiles on same (Region, ServerId)
            try
            {
                var current = _me.GetCurrent();
                if (current.ServerId == targetServerId &&
                    string.Equals(ResolveRegion(current.Region, current.ServerId), targetRegion, StringComparison.OrdinalIgnoreCase))
                {
                    AddCandidate(current.Name, current.Profile?.Id, priority: 2, level: current.Profile?.Level ?? 45, combatPower: current.CombatPower);
                }
            }
            catch { }

            try
            {
                foreach (var entry in _roster.GetRoster())
                {
                    if (entry is null || entry.ServerId != targetServerId) continue;
                    if (!string.Equals(ResolveRegion(entry.Region, entry.ServerId), targetRegion, StringComparison.OrdinalIgnoreCase))
                        continue;
                    AddCandidate(entry.Name, entry.Id, priority: 2, level: entry.Level, combatPower: entry.CombatPower);
                }
            }
            catch { }

            try
            {
                foreach (var pin in _store.GetPinnedCharacters())
                {
                    if (pin is null || pin.ServerId != targetServerId || IsDemoId(pin.Id)) continue;
                    if (!string.Equals(ResolveRegion(pin.Region, pin.ServerId), targetRegion, StringComparison.OrdinalIgnoreCase))
                        continue;
                    AddCandidate(pin.Name, pin.Id, priority: 2, level: pin.Level, combatPower: pin.CombatPower);
                }
            }
            catch { }

            try
            {
                foreach (var cached in _armory.GetCachedCharacters())
                {
                    if (cached is null || cached.ServerId != targetServerId || IsDemoId(cached.Id)) continue;
                    if (!string.Equals(ResolveRegion(cached.Region, cached.ServerId), targetRegion, StringComparison.OrdinalIgnoreCase))
                        continue;
                    AddCandidate(cached.Name, cached.Id, priority: 2, level: cached.Level, combatPower: cached.CombatPower);
                }
            }
            catch { }

            // 1.4 All queued/recently captured S2C in-game spotted players (0x3645 + G-window social candidates) on that server
            var serverSpottedKey = BuildServerKey(targetRegion, targetServerId);
            if (_recentSpottedByServer.TryGetValue(serverSpottedKey, out var recentNames))
            {
                foreach (var kv in recentNames)
                {
                    if (!freshNonMatchingNames.Contains(kv.Key))
                        AddCandidate(kv.Key, null, priority: 3, level: 45);
                }
            }

            // 1.5 Real player names from live combat snapshot, combat-history.json, community-logs.json, and pvp.json
            HarvestFromCombatAndPvpLogs(targetServerName, freshNonMatchingNames, name => AddCandidate(name, null, priority: 4, level: 45));

            // 1.6 Live Paginated PlayNC Armory Search Sweep on that exact (Region, ServerId, Faction)
            // Skip slow 2-letter server sweeps when kisk.app already returned a full roster (15+ members),
            // focusing PlayNC rate-limit budget directly on enriching every member's portrait, exact CP, and verified guild status!
            if (targetServerId > 0 && !jobCt.IsCancellationRequested && !kiskProvidedFullRoster)
            {
                bool supplementalOnly = kiskImportedCount > 0;
                lock (state.Sync)
                {
                    state.Message = isDe
                        ? $"Durchsuche PlayNC Armory auf {targetServerName} ({targetFaction})…"
                        : $"Searching PlayNC Armory on {targetServerName} ({targetFaction})…";
                }

                var searchKeywords = BuildSearchKeywords(targetLegion, existingMembers, deepScan && !supplementalOnly);
                if (supplementalOnly && searchKeywords.Count > 10)
                    searchKeywords = searchKeywords.Take(10).ToList();

                var searchSummaries = new List<CharacterSummaryDto>();
                int sweepAdded = 0;
                int maxSweepCandidates = supplementalOnly ? 60 : MaxSearchSweepCandidates;
                int consecutiveSearch429 = 0;
                int maxPages = supplementalOnly ? 1 : (deepScan ? MaxPagesPerKeyword : 2);

                foreach (var kw in searchKeywords)
                {
                    if (jobCt.IsCancellationRequested || sweepAdded >= maxSweepCandidates || consecutiveSearch429 >= 4)
                        break;

                    for (int page = 1; page <= maxPages; page++)
                    {
                        if (jobCt.IsCancellationRequested || sweepAdded >= maxSweepCandidates || consecutiveSearch429 >= 4)
                            break;

                        PaginatedSearchResult? pageResp;
                        try
                        {
                            pageResp = await SearchPageWithRetryAsync(kw, targetRegion, targetServerId, page, SearchPageSize, jobCt);
                        }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                        {
                            timedOut = true;
                            break;
                        }

                        if (pageResp is null)
                            break;

                        if (pageResp.RateLimited)
                        {
                            consecutiveSearch429++;
                            break;
                        }

                        consecutiveSearch429 = 0;

                        if (!pageResp.Ok || pageResp.Results.Count == 0)
                            break;

                        foreach (var hit in pageResp.Results)
                        {
                            if (hit is null || !IsRealPlayNcId(hit.Id) || !IsValidRealPlayerName(hit.Name))
                                continue;
                            if (hit.ServerId != targetServerId)
                                continue;
                            if (!string.IsNullOrWhiteSpace(targetFaction) &&
                                !string.IsNullOrWhiteSpace(hit.Faction) &&
                                !string.Equals(NormalizeFaction(hit.Faction), targetFaction, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            searchSummaries.Add(hit);

                            var hitName = hit.Name.Trim();
                            if (candidates.TryGetValue(hitName, out var existingCand))
                            {
                                if (string.IsNullOrWhiteSpace(existingCand.CharacterId))
                                    existingCand.CharacterId = hit.Id;
                                if (hit.Level > existingCand.Level)
                                    existingCand.Level = hit.Level;
                                if (hit.CombatPower > existingCand.CombatPower)
                                    existingCand.CombatPower = hit.CombatPower;
                                continue;
                            }

                            if (freshNonMatchingNames.Contains(hitName))
                                continue;

                            // Skip Level 1-9 mules in random search sweeps so we focus rate-limit budget on real Legion members!
                            if (hit.Level is > 0 and < 10)
                                continue;

                            int candPriority = hit.Level >= 40 || hit.Level == 0 ? 6 : 8;
                            AddCandidate(hitName, hit.Id, priority: candPriority, level: hit.Level, combatPower: hit.CombatPower);
                            sweepAdded++;
                            if (sweepAdded >= maxSweepCandidates)
                                break;
                        }

                        if (page >= pageResp.EndPage || pageResp.Results.Count < SearchPageSize)
                            break;

                        await Task.Delay(120, jobCt);
                    }

                    if (timedOut)
                        break;

                    await Task.Delay(90, jobCt);
                }

                if (searchSummaries.Count > 0)
                {
                    UpsertServerIndexFromSummaries(searchSummaries, targetServerId, targetRegion, flushImmediately: true);
                }
            }

            // ==================== STAGE 2: AUTHORITATIVE PLAYNC ARMORY VERIFICATION ====================
            // Always verify 100% of high-signal candidates (priority 0..4: existing, roster, pinned, spotted 0x3645, G-window, combat logs),
            // plus ALL unverified Lv.45/high-CP server-characters.json & fresh PlayNC search-sweep candidates up to the per-run budget.
            var highSignalCandidates = candidates.Values
                .Where(c => c.Priority <= 4)
                .OrderBy(c => c.Priority)
                .ThenByDescending(c => c.Level)
                .ThenByDescending(c => c.CombatPower)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int sweepBudget = kiskProvidedFullRoster
                ? 0
                : (kiskImportedCount > 0 ? 60 : (deepScan ? MaxDeepSweepVerifyPerRun : MaxQuickSweepVerifyPerRun));
            var sweepCandidates = sweepBudget > 0
                ? candidates.Values
                    .Where(c => c.Priority >= 5)
                    .OrderBy(c => c.Priority)
                    .ThenByDescending(c => c.Level)
                    .ThenByDescending(c => c.CombatPower)
                    .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                    .Take(sweepBudget)
                    .ToList()
                : new List<DiscoveryCandidate>();

            var orderedCandidates = new List<DiscoveryCandidate>(highSignalCandidates.Count + sweepCandidates.Count);
            orderedCandidates.AddRange(highSignalCandidates);
            orderedCandidates.AddRange(sweepCandidates);

            lock (state.Sync)
            {
                state.Stage = "scanning-armory";
                state.TotalCandidates = orderedCandidates.Count;
                state.CheckedCount = 0;
                state.Message = isDe
                    ? $"Prüfe {orderedCandidates.Count} Kandidaten über die PlayNC Armory (0/{orderedCandidates.Count})…"
                    : $"Verifying {orderedCandidates.Count} candidates via PlayNC Armory (0/{orderedCandidates.Count})…";
            }

            var verifiedExMembers = new ConcurrentBag<CharacterDetailDto>();
            var checkedCount = 0;
            var consecutiveHardRateLimits = 0;

            using var sem = new SemaphoreSlim(DiscoveryConcurrency, DiscoveryConcurrency);
            var verifyTasks = orderedCandidates.Select(async cand =>
            {
                await sem.WaitAsync(ct);
                bool actuallyChecked = false;
                try
                {
                    if (jobCt.IsCancellationRequested || Volatile.Read(ref consecutiveHardRateLimits) >= SustainedRateLimitAbortThreshold)
                    {
                        if (jobTimeoutCts.IsCancellationRequested && !ct.IsCancellationRequested)
                            timedOut = true;
                        if (Volatile.Read(ref consecutiveHardRateLimits) >= SustainedRateLimitAbortThreshold)
                            hitRateLimitCeiling = true;
                        return;
                    }

                    actuallyChecked = true;
                    CharacterDetailDto? detail = null;
                    bool gotRateLimited = false;

                    if (IsRealPlayNcId(cand.CharacterId))
                    {
                        var infoRes = await FetchCharacterInfoLightweightAsync(
                            cand.CharacterId!,
                            targetRegion,
                            targetServerId,
                            forceRefresh: cand.IsExistingMember,
                            jobCt);
                        detail = infoRes.Detail;
                        gotRateLimited = infoRes.RateLimited;

                        // Only fall back to name search if the stored CharacterId was not found (NEVER amplify a 429 storm!)
                        if (detail is null && !gotRateLimited && infoRes.NotFound)
                        {
                            var resolved = await ResolveCharacterByNameLightweightAsync(
                                cand.Name,
                                targetServerId,
                                targetRegion,
                                forceRefresh: cand.IsExistingMember,
                                jobCt);
                            detail = resolved.Detail;
                            gotRateLimited = resolved.RateLimited;
                        }
                    }
                    else
                    {
                        var resolved = await ResolveCharacterByNameLightweightAsync(
                            cand.Name,
                            targetServerId,
                            targetRegion,
                            forceRefresh: cand.IsExistingMember,
                            jobCt);
                        detail = resolved.Detail;
                        gotRateLimited = resolved.RateLimited;
                    }

                    if (gotRateLimited)
                    {
                        var streak = Interlocked.Increment(ref consecutiveHardRateLimits);
                        if (streak >= SustainedRateLimitAbortThreshold)
                            hitRateLimitCeiling = true;
                        return;
                    }

                    if (detail is not null && !IsDemoId(detail.Id))
                    {
                        Interlocked.Exchange(ref consecutiveHardRateLimits, 0);
                        var effServerId = detail.ServerId > 0 ? detail.ServerId : targetServerId;
                        var effRegion = ResolveRegion(detail.Region, effServerId);
                        var detailLegion = (detail.Legion ?? "").Trim();

                        // Update persistent server-characters.json cache (batched disk flush to avoid 1MB write per char)
                        UpsertServerIndexFromDetail(detail, effServerId, effRegion, flushImmediately: false);

                        if (effServerId == targetServerId &&
                            string.Equals(detailLegion, targetLegion, StringComparison.OrdinalIgnoreCase))
                        {
                            var memberDto = ToMemberDto(detail, effServerId, effRegion, VerifiedArmorySource);
                            int liveMemberCount = 0;

                            // Persist newly discovered Legion member IMMEDIATELY to legions.json!
                            lock (_dbLock)
                            {
                                _store.Update(FileName, CreateEmptyDb, db =>
                                {
                                    UpsertCharacterInDb(db, memberDto, targetLegion, overwriteSource: true, pruneOldLegions: true);
                                    var key = BuildLegionKey(effRegion, effServerId, targetLegion);
                                    if (db.TryGetValue(key, out var rec) && rec.Members is not null)
                                        liveMemberCount = rec.Members.Count;
                                    return db;
                                });
                            }

                            lock (state.Sync)
                            {
                                var memberName = (detail.Name ?? cand.Name).Trim();
                                if (!initialMemberKeys.Contains(memberName) && newlyAddedKeys.Add(memberName))
                                {
                                    state.NewMembersAdded = newlyAddedKeys.Count;
                                }
                                if (liveMemberCount > 0)
                                    state.FoundCount = liveMemberCount;
                            }
                        }
                        else
                        {
                            if (cand.IsExistingMember)
                            {
                                verifiedExMembers.Add(detail);
                            }
                            else if (!string.IsNullOrWhiteSpace(detailLegion))
                            {
                                // Record into their real Legion so inspecting THAT Legion later is instant
                                var otherDto = ToMemberDto(detail, effServerId, effRegion, VerifiedArmorySource);
                                lock (_dbLock)
                                {
                                    _store.Update(FileName, CreateEmptyDb, db =>
                                    {
                                        UpsertCharacterInDb(db, otherDto, detailLegion, overwriteSource: false, pruneOldLegions: true);
                                        return db;
                                    });
                                }
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    timedOut = true;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    // Individual transient PlayNC lookup error is non-fatal
                }
                finally
                {
                    if (actuallyChecked)
                    {
                        var done = Interlocked.Increment(ref checkedCount);
                        lock (state.Sync)
                        {
                            state.CheckedCount = done;
                            state.LastCheckedName = cand.Name;
                            state.Message = isDe
                                ? $"Prüfe PlayNC Armory ({done}/{orderedCandidates.Count}): {cand.Name}…"
                                : $"Checking PlayNC Armory ({done}/{orderedCandidates.Count}): {cand.Name}…";
                        }
                    }
                    sem.Release();
                }
            }).ToList();

            await Task.WhenAll(verifyTasks);
            FlushServerIndexToDisk(force: true);

            // ==================== STAGE 3: PRUNE EX-MEMBERS & FINALIZE ====================
            lock (state.Sync)
            {
                state.Stage = "refreshing";
                state.Message = isDe
                    ? "Bereinige ausgetretene Mitglieder & aktualisiere Liste…"
                    : "Pruning ex-members & finalizing roster…";
            }

            var exList = verifiedExMembers.ToList();
            var legionKey = BuildLegionKey(targetRegion, targetServerId, targetLegion);

            lock (_dbLock)
            {
                _store.Update(FileName, CreateEmptyDb, db =>
                {
                    foreach (var exDetail in exList)
                    {
                        var effSrv = exDetail.ServerId > 0 ? exDetail.ServerId : targetServerId;
                        var effReg = ResolveRegion(exDetail.Region, effSrv);
                        var newLegion = (exDetail.Legion ?? "").Trim();
                        var dto = ToMemberDto(exDetail, effSrv, effReg, VerifiedArmorySource);
                        UpsertCharacterInDb(db, dto, newLegion, overwriteSource: false, pruneOldLegions: true);
                    }

                    if (db.TryGetValue(legionKey, out var bucket) && bucket is not null)
                    {
                        bucket.LastUpdatedUtc = DateTime.UtcNow.ToString("O");
                        if (!string.IsNullOrWhiteSpace(targetServerName))
                            bucket.ServerName = targetServerName;
                        if (!string.IsNullOrWhiteSpace(targetFaction))
                            bucket.Faction = targetFaction;

                        if (bucket.Members is not null)
                        {
                            bucket.Members.RemoveAll(m => m is null || IsDemoId(m.CharacterId) || !IsValidRealPlayerName(m.Name));
                            foreach (var m in bucket.Members)
                            {
                                m.Source = NormalizeMemberSource(m.Source, m.CharacterId);
                            }
                        }
                    }

                    return db;
                });
            }

            var finalRoster = BuildRosterDto(targetLegion, targetServerId, targetRegion);
            var completedUtc = DateTime.UtcNow.ToString("O");

            lock (state.Sync)
            {
                state.Running = false;
                state.Stage = "completed";
                state.FoundCount = finalRoster.MemberCount;
                state.CompletedAtUtc = completedUtc;
                if (hitRateLimitCeiling)
                {
                    state.Message = isDe
                        ? $"PlayNC Rate-Limit erreicht — {finalRoster.MemberCount} Mitglieder in {targetLegion} gespeichert (+{state.NewMembersAdded} neu). Kurz warten & erneut scannen für weitere Mitglieder."
                        : $"PlayNC rate limit reached — saved {finalRoster.MemberCount} members in {targetLegion} (+{state.NewMembersAdded} new). Retry shortly to scan remaining characters.";
                }
                else if (timedOut)
                {
                    state.Message = isDe
                        ? $"Scan-Durchgang abgeschlossen: {finalRoster.MemberCount} Mitglieder in {targetLegion} (+{state.NewMembersAdded} neu). Erneut scannen für den nächsten Server-Batch."
                        : $"Scan batch complete: {finalRoster.MemberCount} members in {targetLegion} (+{state.NewMembersAdded} new). Run Discover again for the next server batch.";
                }
                else
                {
                    state.Message = isDe
                        ? $"Armory-Abgleich abgeschlossen: {finalRoster.MemberCount} Mitglieder in {targetLegion} (+{state.NewMembersAdded} neu)."
                        : $"Armory discovery complete: {finalRoster.MemberCount} members in {targetLegion} (+{state.NewMembersAdded} new).";
                }
            }
        }
        catch (OperationCanceledException)
        {
            FlushServerIndexToDisk(force: true);
            lock (state.Sync)
            {
                state.Running = false;
                state.Stage = state.ManuallyStopped ? "stopped" : "completed";
                state.CompletedAtUtc = DateTime.UtcNow.ToString("O");
                state.Message = state.ManuallyStopped
                    ? (isDe
                        ? $"Scan gestoppt — {state.FoundCount} Mitglieder in {targetLegion} gespeichert."
                        : $"Scan stopped — {state.FoundCount} members saved in {targetLegion}.")
                    : (isDe ? "Abgleich abgebrochen." : "Discovery cancelled.");
            }
        }
        catch (Exception ex)
        {
            FlushServerIndexToDisk(force: true);
            lock (state.Sync)
            {
                state.Running = false;
                state.Stage = "error";
                state.CompletedAtUtc = DateTime.UtcNow.ToString("O");
                state.Message = isDe
                    ? $"Fehler bei der Armory-Suche: {ex.Message}"
                    : $"Armory discovery error: {ex.Message}";
            }
        }
        finally
        {
            CancellationTokenSource? ctsToDispose;
            lock (state.Sync)
            {
                ctsToDispose = state.JobCts;
                state.JobCts = null;
            }
            try { ctsToDispose?.Dispose(); } catch { }
        }
    }

    private List<string> BuildSearchKeywords(string legionName, List<LegionMemberDto> existingMembers, bool deepScan)
    {
        var keywords = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddKw(string? kw)
        {
            var clean = (kw ?? "").Trim();
            if (clean.Length < 1) return;
            if (seen.Add(clean))
                keywords.Add(clean);
        }

        // 1. Legion name itself (and 3-char prefix if long) to catch members with legion tag in name
        AddKw(legionName);
        var cleanLegion = (legionName ?? "").Trim();
        if (cleanLegion.Length >= 3)
            AddKw(cleanLegion[..3]);

        // 2. 2-letter prefixes & shared 3-letter suffixes from known member names (e.g. "Ak", "iae", "dy", "al")
        int memberPrefixes = 0;
        var suffixCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in existingMembers)
        {
            var name = (m.Name ?? "").Trim();
            if (name.Length >= 2 && memberPrefixes < 14)
            {
                var pfx = name[..2];
                if (seen.Add(pfx))
                {
                    keywords.Add(pfx);
                    memberPrefixes++;
                }
            }
            if (name.Length >= 4)
            {
                var sfx = name[^3..];
                suffixCounts[sfx] = suffixCounts.TryGetValue(sfx, out var c) ? c + 1 : 1;
            }
        }

        foreach (var kv in suffixCounts.Where(kv => kv.Value >= 2).OrderByDescending(kv => kv.Value).Take(4))
        {
            AddKw(kv.Key);
        }

        // 3. Rotating broad high-yield 2-letter server sweep prefixes (always run a rotating batch so small Legions never stall at ~20 candidates!)
        var rotation = Interlocked.Increment(ref _sweepRotation) - 1;
        int batchSize = deepScan ? 24 : 10;
        int offset = (rotation * batchSize) % HighYieldSweepPrefixes.Length;
        for (int i = 0; i < Math.Min(batchSize, HighYieldSweepPrefixes.Length); i++)
        {
            AddKw(HighYieldSweepPrefixes[(offset + i) % HighYieldSweepPrefixes.Length]);
        }

        return keywords;
    }

    private void HarvestFromCombatAndPvpLogs(
        string targetServerName,
        HashSet<string> freshNonMatchingNames,
        Action<string> addCandidate)
    {
        // 0. Live current encounter combatants from CombatEngineService
        try
        {
            var liveSnap = _combat.GetSnapshot();
            if (liveSnap?.Combatants is not null &&
                !string.Equals(liveSnap.Mode, "simulator", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var c in liveSnap.Combatants)
                {
                    if (c is null || IsDemoId(c.Id) || !IsValidRealPlayerName(c.Name)) continue;
                    var clean = c.Name.Trim();
                    if (!freshNonMatchingNames.Contains(clean))
                        addCandidate(clean);
                }
            }
        }
        catch { }

        // A. combat-history.json
        try
        {
            foreach (var enc in _store.GetCombatHistory())
            {
                if (enc is null || enc.Combatants is null) continue;
                if (string.Equals(enc.Mode, "simulator", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrWhiteSpace(enc.Id) && enc.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase)) continue;

                foreach (var c in enc.Combatants)
                {
                    if (c is null || IsDemoId(c.Id) || !IsValidRealPlayerName(c.Name)) continue;
                    var clean = c.Name.Trim();
                    if (!freshNonMatchingNames.Contains(clean))
                        addCandidate(clean);
                }
            }
        }
        catch { }

        // B. community-logs.json (read only if present)
        try
        {
            var communityPath = Path.Combine(_store.DataDirectory, "community-logs.json");
            if (File.Exists(communityPath))
            {
                var logs = _store.Read("community-logs.json", () => new List<EncounterSummaryDto>());
                foreach (var enc in logs)
                {
                    if (enc is null || enc.Combatants is null) continue;
                    if (string.Equals(enc.Mode, "simulator", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(enc.Mode, "baseline", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (!string.IsNullOrWhiteSpace(enc.Id) &&
                        (enc.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase) ||
                         enc.Id.StartsWith("base-", StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    foreach (var c in enc.Combatants)
                    {
                        if (c is null || IsDemoId(c.Id) || !IsValidRealPlayerName(c.Name)) continue;
                        var clean = c.Name.Trim();
                        if (!freshNonMatchingNames.Contains(clean))
                            addCandidate(clean);
                    }
                }
            }
        }
        catch { }

        // C. pvp.json (EnemyKills, ArenaMatches, ActiveAbyssSession, AbyssSessions, plus defensive SpottedEnemyPlayers)
        try
        {
            var pvpPath = Path.Combine(_store.DataDirectory, "pvp.json");
            if (File.Exists(pvpPath))
            {
                var pvp = _store.Read("pvp.json", () => new PvpExtendedStateDto());
                var sessions = new List<AbyssSessionDetailDto>();
                if (pvp.ActiveAbyssSession is not null)
                    sessions.Add(pvp.ActiveAbyssSession);
                if (pvp.AbyssSessions is not null)
                    sessions.AddRange(pvp.AbyssSessions);

                foreach (var sess in sessions)
                {
                    if (sess is null) continue;
                    if (IsValidRealPlayerName(sess.CharacterName) && !freshNonMatchingNames.Contains(sess.CharacterName.Trim()))
                        addCandidate(sess.CharacterName.Trim());

                    if (sess.EnemyKills is not null)
                    {
                        foreach (var kill in sess.EnemyKills)
                        {
                            if (kill is null || !IsValidRealPlayerName(kill.TargetName)) continue;
                            // Only include kills matching the target server (or unspecified server)
                            if (!string.IsNullOrWhiteSpace(kill.Server) &&
                                !string.IsNullOrWhiteSpace(targetServerName) &&
                                !string.Equals(PlayNcArmoryService.NormalizeServerName(kill.Server), targetServerName, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            var clean = kill.TargetName.Trim();
                            if (!freshNonMatchingNames.Contains(clean))
                                addCandidate(clean);
                        }
                    }
                }

                if (pvp.ArenaMatches is not null)
                {
                    foreach (var match in pvp.ArenaMatches)
                    {
                        if (match is null) continue;
                        if (IsValidRealPlayerName(match.CharacterName) && !freshNonMatchingNames.Contains(match.CharacterName.Trim()))
                            addCandidate(match.CharacterName.Trim());
                        if (IsValidRealPlayerName(match.OpponentName) && !freshNonMatchingNames.Contains(match.OpponentName.Trim()))
                            addCandidate(match.OpponentName.Trim());
                    }
                }

                // Defensive extraction if pvp.json contains a spottedEnemyPlayers array
                try
                {
                    var rawJson = File.ReadAllText(pvpPath);
                    if (!string.IsNullOrWhiteSpace(rawJson) &&
                        rawJson.Contains("spottedEnemyPlayers", StringComparison.OrdinalIgnoreCase))
                    {
                        using var doc = JsonDocument.Parse(rawJson);
                        if (doc.RootElement.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var prop in doc.RootElement.EnumerateObject())
                            {
                                if (!string.Equals(prop.Name, "spottedEnemyPlayers", StringComparison.OrdinalIgnoreCase) ||
                                    prop.Value.ValueKind != JsonValueKind.Array)
                                {
                                    continue;
                                }

                                foreach (var el in prop.Value.EnumerateArray())
                                {
                                    if (el.ValueKind == JsonValueKind.String)
                                    {
                                        var n = (el.GetString() ?? "").Trim();
                                        if (IsValidRealPlayerName(n) && !freshNonMatchingNames.Contains(n))
                                            addCandidate(n);
                                    }
                                    else if (el.ValueKind == JsonValueKind.Object)
                                    {
                                        string? n = null;
                                        string? srv = null;
                                        foreach (var p in el.EnumerateObject())
                                        {
                                            if (p.Value.ValueKind != JsonValueKind.String) continue;
                                            if (string.Equals(p.Name, "name", StringComparison.OrdinalIgnoreCase) ||
                                                string.Equals(p.Name, "playerName", StringComparison.OrdinalIgnoreCase))
                                                n = p.Value.GetString();
                                            else if (string.Equals(p.Name, "server", StringComparison.OrdinalIgnoreCase) ||
                                                     string.Equals(p.Name, "serverName", StringComparison.OrdinalIgnoreCase))
                                                srv = p.Value.GetString();
                                        }

                                        if (!string.IsNullOrWhiteSpace(srv) &&
                                            !string.IsNullOrWhiteSpace(targetServerName) &&
                                            !string.Equals(PlayNcArmoryService.NormalizeServerName(srv), targetServerName, StringComparison.OrdinalIgnoreCase))
                                        {
                                            continue;
                                        }

                                        if (IsValidRealPlayerName(n) && !freshNonMatchingNames.Contains(n!.Trim()))
                                            addCandidate(n.Trim());
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
            }
        }
        catch { }
    }

    // ==================== PERSISTENT SERVER CHARACTER INDEX (data/server-characters.json) ====================

    private static Dictionary<string, ServerCharacterIndexEntry> CreateEmptyServerIndex() =>
        new(StringComparer.OrdinalIgnoreCase);

    private static string BuildServerCharacterKey(string region, int serverId, string name) =>
        $"{PlayNcArmoryService.NormalizeRegion(region)}:{serverId}:{name.Trim().ToLowerInvariant()}";

    private static string BuildServerKey(string region, int serverId) =>
        $"{PlayNcArmoryService.NormalizeRegion(region)}:{serverId}";

    private Dictionary<string, ServerCharacterIndexEntry> LoadServerIndexLocked()
    {
        if (_serverIndexCache is null)
        {
            var loaded = _store.Read(ServerIndexFileName, CreateEmptyServerIndex);
            _serverIndexCache = new Dictionary<string, ServerCharacterIndexEntry>(loaded, StringComparer.OrdinalIgnoreCase);
        }
        return _serverIndexCache;
    }

    private Dictionary<string, ServerCharacterIndexEntry> ReadServerIndexSnapshot()
    {
        lock (_indexLock)
        {
            var map = LoadServerIndexLocked();
            return new Dictionary<string, ServerCharacterIndexEntry>(map, StringComparer.OrdinalIgnoreCase);
        }
    }

    private void UpsertServerIndexFromDetail(
        CharacterDetailDto detail,
        int fallbackServerId = 0,
        string? fallbackRegion = null,
        bool flushImmediately = true)
    {
        if (detail is null || IsDemoId(detail.Id) || !IsValidRealPlayerName(detail.Name))
            return;

        var serverId = detail.ServerId > 0 ? detail.ServerId : fallbackServerId;
        if (serverId <= 0)
            return;

        var region = ResolveRegion(!string.IsNullOrWhiteSpace(detail.Region) ? detail.Region : fallbackRegion, serverId);
        var entry = ToServerIndexEntry(detail, serverId, region);
        var key = BuildServerCharacterKey(region, serverId, entry.Name);

        lock (_indexLock)
        {
            var map = LoadServerIndexLocked();
            map[key] = entry;
            _dirtyServerIndexUpdates++;
            var nowTick = Environment.TickCount64;
            if (flushImmediately ||
                _dirtyServerIndexUpdates >= ServerIndexFlushBatchThreshold ||
                (nowTick - _lastServerIndexFlushTickMs) >= 4000)
            {
                _store.Write(ServerIndexFileName, map);
                _dirtyServerIndexUpdates = 0;
                _lastServerIndexFlushTickMs = nowTick;
            }
        }
    }

    private void FlushServerIndexToDisk(bool force = false)
    {
        lock (_indexLock)
        {
            if (_serverIndexCache is null)
                return;
            if (!force && _dirtyServerIndexUpdates <= 0)
                return;

            _store.Write(ServerIndexFileName, _serverIndexCache);
            _dirtyServerIndexUpdates = 0;
            _lastServerIndexFlushTickMs = Environment.TickCount64;
        }
    }

    private void UpsertServerIndexBatch(IEnumerable<CharacterDetailDto> details, int fallbackServerId, string? fallbackRegion)
    {
        var entries = new List<(string Key, ServerCharacterIndexEntry Entry)>();
        foreach (var detail in details)
        {
            if (detail is null || IsDemoId(detail.Id) || !IsValidRealPlayerName(detail.Name))
                continue;
            var serverId = detail.ServerId > 0 ? detail.ServerId : fallbackServerId;
            if (serverId <= 0)
                continue;
            var region = ResolveRegion(!string.IsNullOrWhiteSpace(detail.Region) ? detail.Region : fallbackRegion, serverId);
            var entry = ToServerIndexEntry(detail, serverId, region);
            entries.Add((BuildServerCharacterKey(region, serverId, entry.Name), entry));
        }

        if (entries.Count == 0)
            return;

        lock (_indexLock)
        {
            var map = LoadServerIndexLocked();
            foreach (var (key, entry) in entries)
            {
                map[key] = entry;
            }
            _store.Write(ServerIndexFileName, map);
            _dirtyServerIndexUpdates = 0;
            _lastServerIndexFlushTickMs = Environment.TickCount64;
        }
    }

    private void UpsertServerIndexFromSummaries(
        IEnumerable<CharacterSummaryDto> summaries,
        int fallbackServerId,
        string? fallbackRegion,
        bool flushImmediately = true)
    {
        var list = summaries.ToList();
        if (list.Count == 0)
            return;

        lock (_indexLock)
        {
            var map = LoadServerIndexLocked();
            bool mutated = false;

            foreach (var s in list)
            {
                if (s is null || IsDemoId(s.Id) || !IsValidRealPlayerName(s.Name))
                    continue;
                var serverId = s.ServerId > 0 ? s.ServerId : fallbackServerId;
                if (serverId <= 0)
                    continue;

                var region = ResolveRegion(!string.IsNullOrWhiteSpace(s.Region) ? s.Region : fallbackRegion, serverId);
                var key = BuildServerCharacterKey(region, serverId, s.Name);
                map.TryGetValue(key, out var existing);

                var srvName = !string.IsNullOrWhiteSpace(s.Server)
                    ? PlayNcArmoryService.NormalizeServerName(s.Server)
                    : (!string.IsNullOrWhiteSpace(existing?.ServerName)
                        ? existing.ServerName
                        : PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId)));

                var faction = !string.IsNullOrWhiteSpace(s.Faction)
                    ? NormalizeFaction(s.Faction)
                    : (!string.IsNullOrWhiteSpace(existing?.Faction)
                        ? existing.Faction
                        : Aion2CatalogService.ResolveServerFaction(serverId));

                var className = !string.IsNullOrWhiteSpace(s.ClassName) ? s.ClassName : (existing?.ClassName ?? "");

                // Preserve existing authoritative LegionName / ItemLevel / UpdatedUtc when search summary doesn't carry them
                map[key] = new ServerCharacterIndexEntry
                {
                    CharacterId = IsRealPlayNcId(s.Id) ? (s.Id ?? "") : (existing?.CharacterId ?? s.Id ?? ""),
                    Name = s.Name.Trim(),
                    LegionName = existing is not null && !string.IsNullOrWhiteSpace(existing.LegionName)
                        ? existing.LegionName
                        : (s.Legion ?? "").Trim(),
                    ClassName = className,
                    ClassIconUrl = Aion2CatalogService.ResolveClassIconPath(className),
                    Level = s.Level > 0 ? s.Level : (existing?.Level ?? 0),
                    CombatPower = s.CombatPower > 0 ? s.CombatPower : (existing?.CombatPower ?? 0),
                    ItemLevel = existing?.ItemLevel ?? 0,
                    Faction = faction,
                    ServerId = serverId,
                    ServerName = srvName,
                    Region = region,
                    ProfileImageUrl = !string.IsNullOrWhiteSpace(s.ProfileImageUrl) ? s.ProfileImageUrl : (existing?.ProfileImageUrl ?? ""),
                    // Keep old UpdatedUtc (or epoch for brand-new search summaries) so Discovery knows full Armory detail hasn't verified Legion yet!
                    UpdatedUtc = existing?.UpdatedUtc ?? DateTime.MinValue.ToString("O")
                };
                mutated = true;
            }

            if (mutated)
            {
                _dirtyServerIndexUpdates++;
                if (flushImmediately)
                {
                    _store.Write(ServerIndexFileName, map);
                    _dirtyServerIndexUpdates = 0;
                    _lastServerIndexFlushTickMs = Environment.TickCount64;
                }
            }
        }
    }

    private void SeedFromServerIndex(string targetLegion, int targetServerId, string targetRegion)
    {
        if (string.IsNullOrWhiteSpace(targetLegion) || targetServerId <= 0)
            return;

        var matched = new List<LegionMemberDto>();
        var snapshot = ReadServerIndexSnapshot();

        foreach (var entry in snapshot.Values)
        {
            if (entry is null || entry.ServerId != targetServerId)
                continue;
            if (!string.Equals(PlayNcArmoryService.NormalizeRegion(entry.Region), targetRegion, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.Equals((entry.LegionName ?? "").Trim(), targetLegion, StringComparison.OrdinalIgnoreCase))
                continue;
            var cleanEntryName = (entry.Name ?? "").Trim();
            if (!IsValidRealPlayerName(cleanEntryName))
                continue;

            matched.Add(new LegionMemberDto
            {
                CharacterId = entry.CharacterId ?? "",
                Name = cleanEntryName,
                ClassName = entry.ClassName,
                ClassIconUrl = !string.IsNullOrWhiteSpace(entry.ClassIconUrl)
                    ? entry.ClassIconUrl
                    : Aion2CatalogService.ResolveClassIconPath(entry.ClassName),
                Level = entry.Level,
                CombatPower = entry.CombatPower,
                ItemLevel = entry.ItemLevel,
                Faction = !string.IsNullOrWhiteSpace(entry.Faction)
                    ? entry.Faction
                    : Aion2CatalogService.ResolveServerFaction(targetServerId),
                ServerId = entry.ServerId,
                ServerName = !string.IsNullOrWhiteSpace(entry.ServerName)
                    ? entry.ServerName
                    : PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(targetServerId)),
                Region = targetRegion,
                ProfileImageUrl = entry.ProfileImageUrl,
                Source = VerifiedArmorySource,
                UpdatedUtc = !string.IsNullOrWhiteSpace(entry.UpdatedUtc) ? entry.UpdatedUtc : DateTime.UtcNow.ToString("O")
            });
        }

        if (matched.Count == 0)
            return;

        lock (_dbLock)
        {
            _store.Update(FileName, CreateEmptyDb, db =>
            {
                foreach (var member in matched)
                {
                    UpsertCharacterInDb(db, member, targetLegion, overwriteSource: false, pruneOldLegions: false);
                }
                return db;
            });
        }
    }

    private static ServerCharacterIndexEntry ToServerIndexEntry(CharacterDetailDto detail, int serverId, string region)
    {
        var srvName = !string.IsNullOrWhiteSpace(detail.Server)
            ? PlayNcArmoryService.NormalizeServerName(detail.Server)
            : (serverId > 0 ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId)) : "");

        var faction = !string.IsNullOrWhiteSpace(detail.Faction)
            ? NormalizeFaction(detail.Faction)
            : (serverId > 0 ? Aion2CatalogService.ResolveServerFaction(serverId) : "");

        return new ServerCharacterIndexEntry
        {
            CharacterId = detail.Id ?? "",
            Name = (detail.Name ?? "").Trim(),
            LegionName = (detail.Legion ?? "").Trim(),
            ClassName = detail.ClassName ?? "",
            ClassIconUrl = Aion2CatalogService.ResolveClassIconPath(detail.ClassName),
            Level = detail.Level,
            CombatPower = detail.CombatPower,
            ItemLevel = detail.ItemLevel,
            Faction = faction,
            ServerId = serverId,
            ServerName = srvName,
            Region = region,
            ProfileImageUrl = detail.ProfileImageUrl ?? "",
            UpdatedUtc = DateTime.UtcNow.ToString("O")
        };
    }

    // ==================== BACKGROUND S2C + PRIORITY SOCIAL HARVESTER ====================

    private async Task RunHarvesterLoopAsync(CancellationToken ct)
    {
        long lastRequestTickMs = 0;

        try
        {
            var socialReader = _socialHarvesterChannel.Reader;
            var normalReader = _harvesterChannel.Reader;

            while (!ct.IsCancellationRequested)
            {
                SpottedPlayerWorkItem? item = null;

                // Always prioritize G-window social roster captures ahead of general 0x3645 passersby
                if (socialReader.TryRead(out var socialItem))
                {
                    item = socialItem;
                }
                else if (normalReader.TryRead(out var normalItem))
                {
                    item = normalItem;
                }
                else
                {
                    var waitSocial = socialReader.WaitToReadAsync(ct).AsTask();
                    var waitNormal = normalReader.WaitToReadAsync(ct).AsTask();
                    var completed = await Task.WhenAny(waitSocial, waitNormal);
                    if (completed.IsCanceled)
                        break;

                    if (socialReader.TryRead(out var s2))
                        item = s2;
                    else if (normalReader.TryRead(out var n2))
                        item = n2;
                    else
                        continue;
                }

                if (item is null)
                    continue;

                try
                {
                    var minSpacingMs = item.IsPrioritySocial ? SocialHarvesterMinIntervalMs : HarvesterMinIntervalMs;
                    var elapsedMs = Environment.TickCount64 - lastRequestTickMs;
                    if (lastRequestTickMs > 0 && elapsedMs < minSpacingMs)
                    {
                        var waitMs = (int)(minSpacingMs - elapsedMs);
                        if (waitMs > 0)
                            await Task.Delay(waitMs, ct);
                    }

                    lastRequestTickMs = Environment.TickCount64;

                    // Check persistent server-characters.json first:
                    // - Skip non-priority passersby already verified within 6h
                    // - Reuse cached CharacterId to avoid redundant search HTTP call!
                    string? cachedCharId = null;
                    bool alreadyFresh = false;
                    lock (_indexLock)
                    {
                        var map = LoadServerIndexLocked();
                        var idxKey = BuildServerCharacterKey(item.Region, item.ServerId, item.Name);
                        if (map.TryGetValue(idxKey, out var existingEntry) && existingEntry is not null)
                        {
                            if (IsRealPlayNcId(existingEntry.CharacterId))
                                cachedCharId = existingEntry.CharacterId;
                            if (!item.IsPrioritySocial &&
                                DateTime.TryParse(existingEntry.UpdatedUtc, out var upd) &&
                                upd.Year > 1900 &&
                                (DateTime.UtcNow - upd.ToUniversalTime()).TotalHours < 6)
                            {
                                alreadyFresh = true;
                            }
                        }
                    }

                    if (alreadyFresh)
                        continue;

                    CharacterDetailDto? detail = null;
                    if (!string.IsNullOrWhiteSpace(cachedCharId))
                    {
                        var infoRes = await FetchCharacterInfoLightweightAsync(
                            cachedCharId,
                            item.Region,
                            item.ServerId,
                            forceRefresh: item.IsPrioritySocial,
                            ct);
                        detail = infoRes.Detail;
                        if (detail is null && !infoRes.RateLimited && infoRes.NotFound)
                        {
                            detail = (await ResolveCharacterByNameLightweightAsync(item.Name, item.ServerId, item.Region, forceRefresh: false, ct)).Detail;
                        }
                    }
                    else
                    {
                        detail = (await ResolveCharacterByNameLightweightAsync(item.Name, item.ServerId, item.Region, forceRefresh: false, ct)).Detail;
                    }

                    if (detail is not null && !IsDemoId(detail.Id))
                    {
                        UpsertServerIndexFromDetail(detail, item.ServerId, item.Region, flushImmediately: false);
                        if (!string.IsNullOrWhiteSpace(detail.Legion))
                        {
                            RecordCharacterProfile(detail, source: VerifiedArmorySource, overwriteSource: true);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Non-fatal background harvest error; continue with next spotted player
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
    }

    private void TrackRecentSpottedPlayer(string region, int serverId, string cleanName)
    {
        var key = BuildServerKey(region, serverId);
        var bag = _recentSpottedByServer.GetOrAdd(key, _ => new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase));
        bag[cleanName] = DateTime.UtcNow;

        if (bag.Count > 400)
        {
            var cutoff = DateTime.UtcNow.AddHours(-6);
            foreach (var kv in bag)
            {
                if (kv.Value < cutoff)
                    bag.TryRemove(kv.Key, out _);
            }
        }
    }

    private static void PruneExpiredCooldowns(ConcurrentDictionary<string, DateTime> map, int cooldownMinutes, DateTime nowUtc)
    {
        foreach (var kv in map)
        {
            if ((nowUtc - kv.Value).TotalMinutes >= cooldownMinutes)
            {
                map.TryRemove(kv.Key, out _);
            }
        }
    }

    private async Task<(KiskLegionIntelDto? Intel, int UpsertedCount, List<string> MemberNames)> ImportFromKiskAsync(
        string cleanLegion,
        int resolvedServerId,
        string resolvedRegion,
        string? serverNameHint,
        TimeSpan timeout,
        CancellationToken ct)
    {
        if (_kisk is null || string.IsNullOrWhiteSpace(cleanLegion))
            return (null, 0, new List<string>());

        var serverSlug = ResolveKiskServerName(cleanLegion, resolvedServerId, resolvedRegion, serverNameHint);
        if (string.IsNullOrWhiteSpace(serverSlug))
            return (null, 0, new List<string>());

        KiskLegionIntelDto? intel;
        try
        {
            using var kiskCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            kiskCts.CancelAfter(timeout);
            intel = await _kisk.GetLegionIntelAsync(resolvedRegion, serverSlug, cleanLegion, kiskCts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return (null, 0, new List<string>());
        }

        if (intel is null || intel.Members is null || intel.Members.Count == 0)
            return (intel, 0, new List<string>());

        var effectiveServerId = resolvedServerId > 0
            ? resolvedServerId
            : ResolveServerIdFallback(serverSlug, resolvedRegion);
        var effectiveRegion = ResolveRegion(resolvedRegion, effectiveServerId);
        var displayServerName = !string.IsNullOrWhiteSpace(serverNameHint)
            ? PlayNcArmoryService.NormalizeServerName(serverNameHint)
            : (effectiveServerId > 0
                ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(effectiveServerId))
                : PlayNcArmoryService.NormalizeServerName(serverSlug));
        var displayFaction = !string.IsNullOrWhiteSpace(intel.Faction)
            ? NormalizeFaction(intel.Faction)
            : (effectiveServerId > 0 ? Aion2CatalogService.ResolveServerFaction(effectiveServerId) : "");
        var canonicalLegionName = !string.IsNullOrWhiteSpace(intel.LegionName)
            ? intel.LegionName.Trim()
            : cleanLegion;
        var nowIso = DateTime.UtcNow.ToString("O");

        var incomingMembers = new List<LegionMemberDto>(intel.Members.Count);
        var memberNames = new List<string>(intel.Members.Count);
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var serverIndexSnapshot = ReadServerIndexSnapshot();

        foreach (var km in intel.Members)
        {
            if (km is null)
                continue;
            var cleanName = (km.Name ?? "").Trim();
            if (!IsValidRealPlayerName(cleanName) || !seenNames.Add(cleanName))
                continue;

            var normClass = NormalizeClassName(km.ClassName);
            var memberFaction = !string.IsNullOrWhiteSpace(km.Faction)
                ? NormalizeFaction(km.Faction)
                : displayFaction;

            // Cross-fill already-known PlayNC CharacterId & portrait from server-characters.json immediately
            var knownCharId = "";
            var knownPortrait = "";
            if (effectiveServerId > 0 &&
                serverIndexSnapshot.TryGetValue(BuildServerCharacterKey(effectiveRegion, effectiveServerId, cleanName), out var idxEntry) &&
                idxEntry is not null)
            {
                if (IsRealPlayNcId(idxEntry.CharacterId))
                    knownCharId = SafeUnescape(idxEntry.CharacterId);
                if (!string.IsNullOrWhiteSpace(idxEntry.ProfileImageUrl))
                    knownPortrait = idxEntry.ProfileImageUrl;
                if (string.IsNullOrWhiteSpace(normClass) && !string.IsNullOrWhiteSpace(idxEntry.ClassName))
                    normClass = NormalizeClassName(idxEntry.ClassName);
            }

            incomingMembers.Add(new LegionMemberDto
            {
                CharacterId = knownCharId,
                Name = cleanName,
                ClassName = normClass,
                ClassIconUrl = Aion2CatalogService.ResolveClassIconPath(normClass),
                Level = km.Level,
                CombatPower = km.CombatPower,
                ItemLevel = km.ItemLevel,
                Faction = memberFaction,
                ServerId = effectiveServerId,
                ServerName = displayServerName,
                Region = effectiveRegion,
                ProfileImageUrl = knownPortrait,
                Source = NormalizeMemberSource(KiskSource, knownCharId),
                UpdatedUtc = nowIso
            });
            memberNames.Add(cleanName);
        }

        if (incomingMembers.Count == 0)
            return (intel, 0, memberNames);

        lock (_dbLock)
        {
            _store.Update(FileName, CreateEmptyDb, db =>
            {
                foreach (var member in incomingMembers)
                {
                    UpsertCharacterInDb(db, member, canonicalLegionName, overwriteSource: false, pruneOldLegions: false);
                }

                var canonicalKey = BuildLegionKey(effectiveRegion, effectiveServerId, canonicalLegionName);
                if (TryFindLegionRecord(db, canonicalKey, canonicalLegionName, effectiveServerId, effectiveRegion, out _, out var bucket) &&
                    bucket is not null)
                {
                    if (!string.IsNullOrWhiteSpace(intel.LegionName))
                        bucket.LegionName = canonicalLegionName;
                    if (!string.IsNullOrWhiteSpace(displayServerName) && string.IsNullOrWhiteSpace(bucket.ServerName))
                        bucket.ServerName = displayServerName;
                    if (!string.IsNullOrWhiteSpace(displayFaction) && string.IsNullOrWhiteSpace(bucket.Faction))
                        bucket.Faction = displayFaction;
                }

                return db;
            });
        }

        return (intel, incomingMembers.Count, memberNames);
    }

    private string ResolveKiskServerName(string cleanLegion, int serverId, string region, string? serverNameHint)
    {
        if (!string.IsNullOrWhiteSpace(serverNameHint))
            return serverNameHint.Trim();

        if (serverId > 0)
        {
            var fromCatalog = Aion2CatalogService.ResolveServerName(serverId);
            if (!string.IsNullOrWhiteSpace(fromCatalog))
                return fromCatalog.Trim();
        }

        var key = BuildLegionKey(region, serverId, cleanLegion);
        lock (_dbLock)
        {
            var db = _store.Read(FileName, CreateEmptyDb);
            if (TryFindLegionRecord(db, key, cleanLegion, serverId, region, out _, out var rec) &&
                !string.IsNullOrWhiteSpace(rec?.ServerName))
            {
                return rec.ServerName.Trim();
            }
        }

        try
        {
            var current = _me.GetCurrent();
            if (!string.IsNullOrWhiteSpace(current.ServerName))
                return current.ServerName.Trim();
            if (current.ServerId > 0)
            {
                var activeCatalog = Aion2CatalogService.ResolveServerName(current.ServerId);
                if (!string.IsNullOrWhiteSpace(activeCatalog))
                    return activeCatalog.Trim();
            }
        }
        catch { }

        var defaultSrv = _store.GetSettings().DefaultServer;
        return !string.IsNullOrWhiteSpace(defaultSrv) ? defaultSrv.Trim() : "";
    }

    // ==================== LOCAL MULTI-SOURCE SEEDING ====================

    private void SeedFromAllLocalSources(string targetLegion, int targetServerId, string targetRegion)
    {
        var candidates = new List<(LegionMemberDto Member, string LegionName)>();

        // 1. Active synced character (CharacterSyncService)
        try
        {
            var current = _me.GetCurrent();
            if (current.Profile is not null && !string.IsNullOrWhiteSpace(current.Profile.Legion))
            {
                var p = current.Profile;
                var srv = p.ServerId > 0 ? p.ServerId : current.ServerId;
                if (srv > 0 && !IsDemoId(p.Id))
                {
                    var reg = ResolveRegion(p.Region, srv);
                    UpsertServerIndexFromDetail(p, srv, reg);
                    candidates.Add((ToMemberDto(p, srv, reg, VerifiedArmorySource), p.Legion.Trim()));
                }
            }
        }
        catch { }

        // 2. PlayNcArmoryService in-memory cached profiles (highest fidelity: includes ItemLevel & Legion)
        try
        {
            foreach (var p in _armory.GetCachedCharacters())
            {
                if (p is null || string.IsNullOrWhiteSpace(p.Name) || IsDemoId(p.Id))
                    continue;
                var srv = p.ServerId > 0 ? p.ServerId : ResolveServerIdFallback(p.Server, p.Region);
                if (srv <= 0)
                    continue;
                var reg = ResolveRegion(p.Region, srv);
                UpsertServerIndexFromDetail(p, srv, reg);
                if (!string.IsNullOrWhiteSpace(p.Legion))
                    candidates.Add((ToMemberDto(p, srv, reg, VerifiedArmorySource), p.Legion.Trim()));
            }
        }
        catch { }

        // 3. ConfigStore pinned characters (auto-populated for all synced account characters & Armory pins)
        try
        {
            foreach (var pin in _store.GetPinnedCharacters())
            {
                if (pin is null || string.IsNullOrWhiteSpace(pin.Name) || string.IsNullOrWhiteSpace(pin.Legion) || IsDemoId(pin.Id))
                    continue;
                var srv = pin.ServerId > 0 ? pin.ServerId : ResolveServerIdFallback(pin.Server, pin.Region);
                if (srv <= 0)
                    continue;
                var reg = ResolveRegion(pin.Region, srv);
                candidates.Add((ToMemberDto(pin, srv, reg, VerifiedArmorySource), pin.Legion.Trim()));
            }
        }
        catch { }

        // 4. Enrich ItemLevel / CP / ProfileImageUrl from AccountRosterService for any matching members
        Dictionary<string, AccountCharacterEntry> rosterById = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, AccountCharacterEntry> rosterByNameServer = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var entry in _roster.GetRoster())
            {
                if (!string.IsNullOrWhiteSpace(entry.Id) && !IsDemoId(entry.Id))
                    rosterById[entry.Id] = entry;
                if (!string.IsNullOrWhiteSpace(entry.Name) && entry.ServerId > 0)
                    rosterByNameServer[$"{entry.ServerId}:{entry.Name.Trim().ToLowerInvariant()}"] = entry;
            }
        }
        catch { }

        foreach (var (member, _) in candidates)
        {
            AccountCharacterEntry? r = null;
            if (!string.IsNullOrWhiteSpace(member.CharacterId))
                rosterById.TryGetValue(member.CharacterId, out r);
            if (r is null && member.ServerId > 0)
                rosterByNameServer.TryGetValue($"{member.ServerId}:{member.Name.ToLowerInvariant()}", out r);

            if (r is not null)
            {
                if (member.ItemLevel <= 0 && r.ItemLevel > 0) member.ItemLevel = r.ItemLevel;
                if (member.CombatPower <= 0 && r.CombatPower > 0) member.CombatPower = r.CombatPower;
                if (member.Level <= 0 && r.Level > 0) member.Level = r.Level;
                if (string.IsNullOrWhiteSpace(member.ProfileImageUrl) && !string.IsNullOrWhiteSpace(r.ProfileImageUrl))
                    member.ProfileImageUrl = r.ProfileImageUrl;
                if (string.IsNullOrWhiteSpace(member.ClassName) && !string.IsNullOrWhiteSpace(r.ClassName))
                {
                    member.ClassName = r.ClassName;
                    member.ClassIconUrl = Aion2CatalogService.ResolveClassIconPath(r.ClassName);
                }
            }
        }

        if (candidates.Count == 0)
            return;

        lock (_dbLock)
        {
            _store.Update(FileName, CreateEmptyDb, db =>
            {
                foreach (var (member, legName) in candidates)
                {
                    if (string.IsNullOrWhiteSpace(legName))
                        continue;

                    UpsertCharacterInDb(db, member, legName, overwriteSource: false, pruneOldLegions: false);
                }
                return db;
            });
        }
    }

    private async Task SeedMissingAccountRosterAltsAsync(int serverId, string region, CancellationToken ct)
    {
        if (serverId <= 0)
            return;

        List<AccountCharacterEntry> missing;
        try
        {
            var knownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            lock (_dbLock)
            {
                var db = _store.Read(FileName, CreateEmptyDb);
                foreach (var rec in db.Values)
                {
                    if (rec.Members is null) continue;
                    foreach (var m in rec.Members)
                    {
                        if (!string.IsNullOrWhiteSpace(m.CharacterId))
                            knownIds.Add(m.CharacterId);
                    }
                }
            }

            missing = _roster.GetRoster()
                .Where(c =>
                    c.ServerId == serverId &&
                    IsRealPlayNcId(c.Id) &&
                    !knownIds.Contains(c.Id))
                .Take(3)
                .ToList();
        }
        catch
        {
            return;
        }

        if (missing.Count == 0)
            return;

        foreach (var alt in missing)
        {
            try
            {
                var detail = await GetCharacterWithRetryAsync(
                    alt.Id,
                    ResolveRegion(alt.Region, alt.ServerId),
                    alt.ServerId,
                    forceRefresh: false,
                    ct);

                if (detail is not null)
                {
                    UpsertServerIndexFromDetail(detail, alt.ServerId, ResolveRegion(alt.Region, alt.ServerId));
                    if (!string.IsNullOrWhiteSpace(detail.Legion))
                    {
                        RecordCharacterProfile(detail, VerifiedArmorySource, overwriteSource: false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Best-effort alt seeding
            }
        }
    }

    // ==================== PLAYNC RESOLUTION HELPERS (LIGHTWEIGHT /INFO + PAGINATED SEARCH + ADAPTIVE 429 BACKOFF) ====================

    private (string SearchBase, string InfoBase, string LangParam, bool IsGlobal, bool PreferLive) ResolvePlayNcEndpoints(string region)
    {
        var settings = _store.GetSettings();
        var preferLive = settings.ArmoryEndpoints?.PreferLiveApi ?? true;
        var normReg = PlayNcArmoryService.NormalizeRegion(region);
        var isDe = IsDe();

        if (normReg == "kr")
        {
            return (
                "https://aion2.plaync.com/api/search/character",
                "https://aion2.plaync.com/api/character/info",
                "ko-KR",
                false,
                preferLive);
        }

        if (normReg == "tw")
        {
            return (
                "https://tw.ncsoft.com/aion2/api/search/character",
                "https://tw.ncsoft.com/aion2/api/character/info",
                "zh",
                false,
                preferLive);
        }

        var searchBase = string.IsNullOrWhiteSpace(settings.ArmoryEndpoints?.SearchBaseUrl)
            ? "https://api-search.plaync.com/aion2global/search/v2/character"
            : settings.ArmoryEndpoints.SearchBaseUrl.TrimEnd('/');
        var infoBase = string.IsNullOrWhiteSpace(settings.ArmoryEndpoints?.InfoBaseUrl)
            ? "https://aion2.plaync.com/api/character/info"
            : settings.ArmoryEndpoints.InfoBaseUrl.TrimEnd('/');

        return (searchBase, infoBase, isDe ? "de-DE" : "en-US", true, preferLive);
    }

    private async Task WaitInfoRateLimitSlotAsync(CancellationToken ct)
    {
        while (true)
        {
            int waitMs;
            bool yieldedToForeground;
            lock (_rateLimitLock)
            {
                var now = Environment.TickCount64;
                var foregroundBusyUntil = PlayNcArmoryService.ForegroundBusyUntilTickMs;
                var earliest = Math.Max(now, Math.Max(_infoRateLimitUntilTickMs, _nextInfoDispatchTickMs));
                earliest = Math.Max(earliest, foregroundBusyUntil);
                waitMs = (int)Math.Max(0, earliest - now);
                yieldedToForeground = foregroundBusyUntil > now && earliest == foregroundBusyUntil;
                if (!yieldedToForeground)
                    _nextInfoDispatchTickMs = earliest + _adaptiveInfoSpacingMs;
            }

            if (waitMs <= 0)
                return;

            await Task.Delay(waitMs, ct);
            if (!yieldedToForeground)
                return;
        }
    }

    private async Task WaitSearchRateLimitSlotAsync(CancellationToken ct)
    {
        while (true)
        {
            int waitMs;
            bool yieldedToForeground;
            lock (_rateLimitLock)
            {
                var now = Environment.TickCount64;
                var foregroundBusyUntil = PlayNcArmoryService.ForegroundBusyUntilTickMs;
                var earliest = Math.Max(now, _searchRateLimitUntilTickMs);
                earliest = Math.Max(earliest, foregroundBusyUntil);
                waitMs = (int)Math.Max(0, earliest - now);
                yieldedToForeground = foregroundBusyUntil > now && earliest == foregroundBusyUntil;
            }

            if (waitMs <= 0)
                return;

            await Task.Delay(waitMs, ct);
            if (!yieldedToForeground)
                return;
        }
    }

    private int RecordInfoRateLimit(HttpResponseMessage? resp, int attempt)
    {
        int backoffMs = attempt switch
        {
            0 => 1500,
            1 => 3500,
            2 => 7000,
            _ => 11000
        };

        if (resp?.Headers.RetryAfter?.Delta is TimeSpan delta && delta.TotalMilliseconds > 0)
        {
            backoffMs = Math.Clamp((int)delta.TotalMilliseconds + 250, 1000, 15000);
        }

        lock (_rateLimitLock)
        {
            _consecutiveInfoOk = 0;
            _adaptiveInfoSpacingMs = Math.Min(MaxInfoDispatchSpacingMs, _adaptiveInfoSpacingMs + 140);
            var until = Environment.TickCount64 + backoffMs;
            if (until > _infoRateLimitUntilTickMs)
                _infoRateLimitUntilTickMs = until;
        }

        return backoffMs;
    }

    private void RecordInfoSuccess()
    {
        lock (_rateLimitLock)
        {
            _consecutiveInfoOk++;
            if (_consecutiveInfoOk >= 6 && _adaptiveInfoSpacingMs > BaseInfoDispatchSpacingMs)
            {
                _adaptiveInfoSpacingMs = Math.Max(BaseInfoDispatchSpacingMs, _adaptiveInfoSpacingMs - 40);
                _consecutiveInfoOk = 0;
            }
        }
    }

    private async Task<PaginatedSearchResult?> SearchPageWithRetryAsync(
        string keyword,
        string region,
        int serverId,
        int page,
        int size,
        CancellationToken ct)
    {
        var kw = (keyword ?? "").Trim();
        if (string.IsNullOrWhiteSpace(kw))
            return null;

        var normReg = PlayNcArmoryService.NormalizeRegion(region);
        var ep = ResolvePlayNcEndpoints(normReg);
        if (!ep.PreferLive)
            return null;

        var queryParts = new List<string>
        {
            $"keyword={Uri.EscapeDataString(kw)}"
        };
        if (ep.IsGlobal)
        {
            queryParts.Add($"region={Uri.EscapeDataString(normReg)}");
            queryParts.Add($"localeInfo={Uri.EscapeDataString(ep.LangParam)}");
        }
        else
        {
            queryParts.Add($"lang={Uri.EscapeDataString(ep.LangParam)}");
        }
        queryParts.Add($"page={Math.Max(1, page)}");
        queryParts.Add($"size={Math.Clamp(size, 10, 50)}");
        if (serverId > 0)
            queryParts.Add($"serverId={serverId}");

        var url = $"{ep.SearchBase}?{string.Join('&', queryParts)}";

        for (int attempt = 0; attempt < 3; attempt++)
        {
            await WaitSearchRateLimitSlotAsync(ct);
            try
            {
                using var resp = await _http.GetAsync(url, ct);
                if (resp.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    int waitMs = attempt == 0 ? 1200 : 3000;
                    if (resp.Headers.RetryAfter?.Delta is TimeSpan d && d.TotalMilliseconds > 0)
                        waitMs = Math.Clamp((int)d.TotalMilliseconds + 200, 800, 10000);
                    lock (_rateLimitLock)
                    {
                        var until = Environment.TickCount64 + waitMs;
                        if (until > _searchRateLimitUntilTickMs)
                            _searchRateLimitUntilTickMs = until;
                    }
                    if (attempt < 2)
                        continue;
                    return new PaginatedSearchResult(false, true, page, page, new List<CharacterSummaryDto>());
                }

                if (!resp.IsSuccessStatusCode)
                    break;

                var body = await resp.Content.ReadAsStringAsync(ct);
                return ParsePlayNcSearchPage(body, normReg, page);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                if (attempt < 2)
                    await Task.Delay(350 * (attempt + 1), ct);
            }
        }

        // Fallback to PlayNcArmoryService.SearchAsync on page 1 if direct search failed for non-429 reason
        if (page == 1)
        {
            var fallback = await SearchWithRetryAsync(kw, normReg, serverId, ct);
            if (fallback is not null && fallback.Source == "plaync" && fallback.Results is not null)
            {
                return new PaginatedSearchResult(true, false, 1, 1, fallback.Results);
            }
        }

        return null;
    }

    private async Task<LightweightInfoResult> FetchCharacterInfoLightweightAsync(
        string characterId,
        string region,
        int serverId,
        bool forceRefresh,
        CancellationToken ct)
    {
        if (!IsRealPlayNcId(characterId))
            return new LightweightInfoResult(null, false, true);

        var normReg = PlayNcArmoryService.NormalizeRegion(region);
        var unescapedId = SafeUnescape(characterId);

        // Reuse fresh in-memory PlayNcArmoryService cache if not force-refreshing
        if (!forceRefresh)
        {
            var cached = _armory.GetCachedCharacters().FirstOrDefault(c =>
                c is not null &&
                !IsDemoId(c.Id) &&
                string.Equals(SafeUnescape(c.Id), unescapedId, StringComparison.OrdinalIgnoreCase) &&
                (serverId <= 0 || c.ServerId == serverId));
            if (cached is not null)
                return new LightweightInfoResult(cached, false, false);
        }

        var ep = ResolvePlayNcEndpoints(normReg);
        if (!ep.PreferLive)
            return new LightweightInfoResult(null, false, false);

        var commonParams = new List<string>
        {
            $"lang={Uri.EscapeDataString(ep.LangParam)}",
            $"characterId={Uri.EscapeDataString(unescapedId)}"
        };
        if (serverId > 0)
            commonParams.Add($"serverId={serverId}");
        if (ep.IsGlobal)
            commonParams.Add($"region={Uri.EscapeDataString(normReg)}");

        var url = $"{ep.InfoBase}?{string.Join('&', commonParams)}";

        for (int attempt = 0; attempt < 4; attempt++)
        {
            await WaitInfoRateLimitSlotAsync(ct);
            try
            {
                using var resp = await _http.GetAsync(url, ct);
                if (resp.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    RecordInfoRateLimit(resp, attempt);
                    if (attempt < 3)
                        continue;
                    return new LightweightInfoResult(null, true, false);
                }

                if (resp.StatusCode == HttpStatusCode.NotFound)
                {
                    RecordInfoSuccess();
                    return new LightweightInfoResult(null, false, true);
                }

                if (!resp.IsSuccessStatusCode)
                {
                    if ((int)resp.StatusCode >= 500 && attempt < 2)
                    {
                        await Task.Delay(500 * (attempt + 1), ct);
                        continue;
                    }
                    return new LightweightInfoResult(null, false, false);
                }

                RecordInfoSuccess();
                var json = await resp.Content.ReadAsStringAsync(ct);
                var detail = ParsePlayNcLightweightInfo(json, unescapedId, normReg, serverId);
                return new LightweightInfoResult(detail, false, detail is null);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                if (attempt < 2)
                    await Task.Delay(400 * (attempt + 1), ct);
            }
        }

        return new LightweightInfoResult(null, false, false);
    }

    private async Task<LightweightInfoResult> ResolveCharacterByNameLightweightAsync(
        string characterName,
        int serverId,
        string region,
        bool forceRefresh,
        CancellationToken ct)
    {
        var cleanName = (characterName ?? "").Trim();
        if (!IsValidRealPlayerName(cleanName))
            return new LightweightInfoResult(null, false, true);

        var pageRes = await SearchPageWithRetryAsync(cleanName, region, serverId, page: 1, size: 20, ct);
        if (pageRes is null)
            return new LightweightInfoResult(null, false, false);
        if (pageRes.RateLimited)
            return new LightweightInfoResult(null, true, false);
        if (!pageRes.Ok || pageRes.Results.Count == 0)
            return new LightweightInfoResult(null, false, true);

        if (serverId > 0)
        {
            var sameServerHits = pageRes.Results.Where(r => r.ServerId == serverId).ToList();
            if (sameServerHits.Count > 0)
                UpsertServerIndexFromSummaries(sameServerHits, serverId, region, flushImmediately: false);
        }

        CharacterSummaryDto? best = serverId > 0
            ? pageRes.Results.FirstOrDefault(r =>
                string.Equals(r.Name?.Trim(), cleanName, StringComparison.OrdinalIgnoreCase) &&
                r.ServerId == serverId)
            : pageRes.Results.FirstOrDefault(r =>
                string.Equals(r.Name?.Trim(), cleanName, StringComparison.OrdinalIgnoreCase));

        if (best is null || !IsRealPlayNcId(best.Id))
            return new LightweightInfoResult(null, false, true);

        var targetServerId = best.ServerId > 0 ? best.ServerId : serverId;
        var targetRegion = ResolveRegion(!string.IsNullOrWhiteSpace(best.Region) ? best.Region : region, targetServerId);

        var infoRes = await FetchCharacterInfoLightweightAsync(best.Id, targetRegion, targetServerId, forceRefresh, ct);
        if (infoRes.Detail is not null)
        {
            UpsertServerIndexFromDetail(infoRes.Detail, targetServerId, targetRegion, flushImmediately: false);
        }

        return infoRes;
    }

    private static PaginatedSearchResult ParsePlayNcSearchPage(string json, string region, int requestedPage)
    {
        var list = new List<CharacterSummaryDto>();
        int endPage = requestedPage;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            JsonElement arr = default;

            if (root.ValueKind == JsonValueKind.Array)
            {
                arr = root;
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("pagination", out var pag) && pag.ValueKind == JsonValueKind.Object)
                {
                    var ep = GetJsonInt(pag, requestedPage, "endPage", "totalPages");
                    if (ep > 0) endPage = ep;
                }

                foreach (var prop in new[] { "list", "results", "characters", "items", "data", "contents" })
                {
                    if (root.TryGetProperty(prop, out var candidate))
                    {
                        if (candidate.ValueKind == JsonValueKind.Array)
                        {
                            arr = candidate;
                            break;
                        }
                        if (candidate.ValueKind == JsonValueKind.Object &&
                            candidate.TryGetProperty("list", out var nested) &&
                            nested.ValueKind == JsonValueKind.Array)
                        {
                            arr = nested;
                            break;
                        }
                    }
                }
            }

            if (arr.ValueKind != JsonValueKind.Array)
                return new PaginatedSearchResult(true, false, requestedPage, endPage, list);

            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var rawName = GetJsonStr(item, "name", "characterName", "charName") ?? "";
                var cleanName = HtmlTagRegex.Replace(rawName, "").Trim();
                if (!IsValidRealPlayerName(cleanName)) continue;

                var rawCid = GetJsonStr(item, "characterId", "id", "charId") ?? "";
                var cid = SafeUnescape(rawCid);
                if (!IsRealPlayNcId(cid)) continue;

                var pcId = GetJsonInt(item, 0, "pcId", "classId");
                var rawClass = GetJsonStr(item, "className", "jobName") ?? ResolveClassNameByPcId(pcId);
                var rawRace = GetJsonInt(item, 0, "race", "raceId");
                var faction = rawRace switch
                {
                    1 => "Elyos",
                    2 => "Asmodian",
                    _ => NormalizeFaction(GetJsonStr(item, "raceName", "faction"))
                };

                list.Add(new CharacterSummaryDto
                {
                    Id = cid,
                    Name = cleanName,
                    Server = PlayNcArmoryService.NormalizeServerName(GetJsonStr(item, "serverName", "server")),
                    ServerId = GetJsonInt(item, 0, "serverId"),
                    Region = PlayNcArmoryService.NormalizeRegion(GetJsonStr(item, "region") ?? region),
                    Faction = faction,
                    ClassName = rawClass,
                    Level = GetJsonInt(item, 0, "level", "characterLevel"),
                    CombatPower = GetJsonInt(item, 0, "combatPower", "power", "itemLevel"),
                    Legion = GetJsonStr(item, "regionName", "guildName", "legion", "legionName") ?? "",
                    ProfileImageUrl = NormalizeProfileImageUrl(GetJsonStr(item, "profileImageUrl", "profileImage"))
                });
            }
        }
        catch
        {
            return new PaginatedSearchResult(false, false, requestedPage, requestedPage, list);
        }

        return new PaginatedSearchResult(true, false, requestedPage, endPage, list);
    }

    private static CharacterDetailDto? ParsePlayNcLightweightInfo(
        string json,
        string fallbackId,
        string region,
        int fallbackServerId)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            JsonElement profile = root;
            if (root.TryGetProperty("profile", out var profEl) && profEl.ValueKind == JsonValueKind.Object)
            {
                profile = profEl;
            }
            else if (root.TryGetProperty("data", out var dataEl) && dataEl.ValueKind == JsonValueKind.Object)
            {
                root = dataEl;
                if (dataEl.TryGetProperty("profile", out var p2) && p2.ValueKind == JsonValueKind.Object)
                    profile = p2;
            }

            var rawName = GetJsonStr(profile, "characterName", "name");
            if (string.IsNullOrWhiteSpace(rawName))
                return null;

            var cleanName = HtmlTagRegex.Replace(rawName, "").Trim();
            if (!IsValidRealPlayerName(cleanName))
                return null;

            var serverId = GetJsonInt(profile, fallbackServerId, "serverId");
            var pcId = GetJsonInt(profile, 0, "pcId", "classId");
            var className = GetJsonStr(profile, "className", "jobName");
            if (string.IsNullOrWhiteSpace(className))
                className = ResolveClassNameByPcId(pcId);

            var rawRace = GetJsonInt(profile, 0, "race", "raceId");
            var faction = rawRace switch
            {
                1 => "Elyos",
                2 => "Asmodian",
                _ => NormalizeFaction(GetJsonStr(profile, "raceName", "race", "faction"))
            };
            if (string.IsNullOrWhiteSpace(faction) && serverId > 0)
                faction = Aion2CatalogService.ResolveServerFaction(serverId);

            int itemLevel = GetJsonInt(profile, 0, "itemLevel");
            if (root.TryGetProperty("stat", out var statObj) &&
                statObj.ValueKind == JsonValueKind.Object &&
                statObj.TryGetProperty("statList", out var statList) &&
                statList.ValueKind == JsonValueKind.Array)
            {
                foreach (var st in statList.EnumerateArray())
                {
                    if (st.ValueKind != JsonValueKind.Object) continue;
                    var statType = GetJsonStr(st, "type") ?? "";
                    if (string.Equals(statType, "ItemLevel", StringComparison.OrdinalIgnoreCase))
                    {
                        var val = GetJsonInt(st, 0, "value");
                        if (val > 0) itemLevel = val;
                        break;
                    }
                }
            }

            return new CharacterDetailDto
            {
                Id = SafeUnescape(GetJsonStr(profile, "characterId") ?? fallbackId),
                Name = cleanName,
                Server = PlayNcArmoryService.NormalizeServerName(GetJsonStr(profile, "serverName", "server")),
                ServerId = serverId,
                Region = PlayNcArmoryService.NormalizeRegion(GetJsonStr(profile, "region") ?? region),
                Faction = faction,
                ClassName = NormalizeClassName(className),
                Level = GetJsonInt(profile, 1, "characterLevel", "level"),
                CombatPower = GetJsonInt(profile, 0, "combatPower", "power"),
                ItemLevel = itemLevel,
                // On PlayNC, profile.regionName holds the Legion name
                Legion = (GetJsonStr(profile, "regionName", "guildName", "legionName", "legion") ?? "").Trim(),
                ProfileImageUrl = NormalizeProfileImageUrl(GetJsonStr(profile, "profileImage", "profileImageUrl")),
                LastUpdatedUtc = DateTime.UtcNow.ToString("O")
            };
        }
        catch
        {
            return null;
        }
    }

    private static string SafeUnescape(string? raw) =>
        PlayNcArmoryService.SafeUnescape(raw);

    private static string NormalizeProfileImageUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return trimmed;
        if (trimmed.StartsWith('/'))
            return ProfileImgHost + trimmed;
        return ProfileImgHost + "/" + trimmed;
    }

    private static string ResolveClassNameByPcId(int pcId) => pcId switch
    {
        >= 5 and <= 8 => "Gladiator",
        >= 9 and <= 12 => "Templar",
        >= 13 and <= 16 => "Ranger",
        >= 17 and <= 20 => "Assassin",
        >= 21 and <= 24 => "Spiritmaster",
        >= 25 and <= 28 => "Sorcerer",
        >= 29 and <= 32 => "Cleric",
        >= 33 and <= 36 => "Chanter",
        >= 45 and <= 48 => "Brawler",
        _ => ""
    };

    private static string NormalizeClassName(string? raw)
    {
        var s = (raw ?? "").Trim();
        if (string.IsNullOrWhiteSpace(s)) return "";
        return s.ToLowerInvariant() switch
        {
            "elementalist" or "beschwörer" or "beschworer" => "Spiritmaster",
            "fighter" or "raufbold" => "Brawler",
            "templer" => "Templar",
            "assassine" => "Assassin",
            "jäger" or "jager" => "Ranger",
            "zauberer" => "Sorcerer",
            "kleriker" => "Cleric",
            "kantor" => "Chanter",
            _ => s
        };
    }

    private static string? GetJsonStr(JsonElement el, params string[] names)
    {
        foreach (var n in names)
        {
            if (el.TryGetProperty(n, out var p))
            {
                if (p.ValueKind == JsonValueKind.String)
                {
                    var v = p.GetString();
                    if (!string.IsNullOrWhiteSpace(v)) return v;
                }
                else if (p.ValueKind == JsonValueKind.Number)
                {
                    return p.GetRawText();
                }
            }
        }
        return null;
    }

    private static int GetJsonInt(JsonElement el, int fallback, params string[] names)
    {
        foreach (var n in names)
        {
            if (!el.TryGetProperty(n, out var p)) continue;
            if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var iv))
                return iv;
            if (p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out var sv))
                return sv;
        }
        return fallback;
    }

    private async Task<ArmorySearchResponse?> SearchWithRetryAsync(
        string keyword,
        string region,
        int serverId,
        CancellationToken ct)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            await WaitSearchRateLimitSlotAsync(ct);
            var resp = await _armory.SearchAsync(
                keyword,
                region,
                serverId > 0 ? serverId.ToString() : null,
                liveParam: true,
                ct: ct);

            if (resp.Source == "plaync")
                return resp;

            if (IsRateLimitedWarning(resp.Warning) && attempt < 2)
            {
                await Task.Delay(attempt == 0 ? 1200 : 2800, ct);
                continue;
            }

            return resp;
        }

        return null;
    }

    private async Task<CharacterDetailDto?> GetCharacterWithRetryAsync(
        string characterId,
        string region,
        int serverId,
        bool forceRefresh,
        CancellationToken ct)
    {
        var light = await FetchCharacterInfoLightweightAsync(characterId, region, serverId, forceRefresh, ct);
        return light.Detail;
    }

    private async Task<CharacterDetailDto?> ResolveCharacterByNameAsync(
        string characterName,
        int serverId,
        string region,
        bool forceRefresh,
        CancellationToken ct)
    {
        var light = await ResolveCharacterByNameLightweightAsync(characterName, serverId, region, forceRefresh, ct);
        return light.Detail;
    }

    private static bool IsRateLimitedWarning(string? warning) =>
        !string.IsNullOrWhiteSpace(warning) &&
        (warning.Contains("429", StringComparison.OrdinalIgnoreCase) ||
         warning.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase));

    // ==================== DB MUTATION & DTO PROJECTION ====================

    private static Dictionary<string, LegionDbRecord> CreateEmptyDb() =>
        new(StringComparer.OrdinalIgnoreCase);

    private static string BuildLegionKey(string region, int serverId, string legionName) =>
        $"{PlayNcArmoryService.NormalizeRegion(region)}:{serverId}:{legionName.Trim().ToLowerInvariant()}";

    private List<LegionMemberDto> GetExistingLegionMembersSnapshot(string legionName, int serverId, string region)
    {
        var normRegion = PlayNcArmoryService.NormalizeRegion(region);
        var cleanLegion = (legionName ?? "").Trim();
        var key = BuildLegionKey(normRegion, serverId, cleanLegion);
        lock (_dbLock)
        {
            var db = _store.Read(FileName, CreateEmptyDb);
            if (TryFindLegionRecord(db, key, cleanLegion, serverId, normRegion, out _, out var rec) && rec?.Members is not null)
                return rec.Members.Where(m => m is not null).Select(CloneMember).ToList();
            return new List<LegionMemberDto>();
        }
    }

    private static bool TryFindLegionRecord(
        Dictionary<string, LegionDbRecord> db,
        string exactKey,
        string cleanLegion,
        int serverId,
        string normRegion,
        out string matchedKey,
        out LegionDbRecord? record)
    {
        if (db.TryGetValue(exactKey, out record) && record is not null)
        {
            matchedKey = exactKey;
            return true;
        }

        // Handle case-sensitive dictionaries produced by System.Text.Json deserialization
        foreach (var kv in db)
        {
            if (kv.Value is null) continue;
            if (string.Equals(kv.Key, exactKey, StringComparison.OrdinalIgnoreCase))
            {
                matchedKey = kv.Key;
                record = kv.Value;
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(cleanLegion))
        {
            foreach (var kv in db)
            {
                var r = kv.Value;
                if (r is null) continue;
                if (!string.Equals((r.LegionName ?? "").Trim(), cleanLegion, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.Equals(PlayNcArmoryService.NormalizeRegion(r.Region), normRegion, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (serverId <= 0 || r.ServerId == serverId || r.ServerId <= 0)
                {
                    matchedKey = kv.Key;
                    record = r;
                    return true;
                }
            }
        }

        matchedKey = exactKey;
        record = null;
        return false;
    }

    private static void UpsertCharacterInDb(
        Dictionary<string, LegionDbRecord> db,
        LegionMemberDto incoming,
        string targetLegionName,
        bool overwriteSource,
        bool pruneOldLegions)
    {
        var normRegion = PlayNcArmoryService.NormalizeRegion(incoming.Region);
        var serverId = incoming.ServerId;
        var cleanLegion = (targetLegionName ?? "").Trim();
        var targetKey = !string.IsNullOrWhiteSpace(cleanLegion)
            ? BuildLegionKey(normRegion, serverId, cleanLegion)
            : "";

        // Remove from any old Legion bucket on the same region/server when character switched or left guilds
        if (pruneOldLegions)
        {
            var keysToClean = new List<string>();
            foreach (var kv in db)
            {
                if (string.Equals(kv.Key, targetKey, StringComparison.OrdinalIgnoreCase))
                    continue;

                var rec = kv.Value;
                if (rec?.Members is null || rec.Members.Count == 0)
                    continue;

                if (rec.ServerId != serverId && serverId > 0)
                    continue;

                var removed = rec.Members.RemoveAll(m => m is null || IsSameMember(m, incoming));
                if (removed > 0)
                {
                    rec.LastUpdatedUtc = DateTime.UtcNow.ToString("O");
                    if (rec.Members.Count == 0)
                        keysToClean.Add(kv.Key);
                }
            }

            foreach (var emptyKey in keysToClean)
                db.Remove(emptyKey);
        }

        if (string.IsNullOrWhiteSpace(cleanLegion))
            return;

        if (!TryFindLegionRecord(db, targetKey, cleanLegion, serverId, normRegion, out var existingKey, out var bucket) || bucket is null)
        {
            bucket = new LegionDbRecord
            {
                LegionName = cleanLegion,
                ServerId = serverId,
                ServerName = incoming.ServerName,
                Region = normRegion,
                Faction = incoming.Faction,
                LastUpdatedUtc = DateTime.UtcNow.ToString("O"),
                Members = new List<LegionMemberDto>()
            };
            db[targetKey] = bucket;
        }
        else
        {
            // Normalize legacy cased or serverId=0 bucket keys into the canonical lowercase key
            if (!string.Equals(existingKey, targetKey, StringComparison.Ordinal))
            {
                db.Remove(existingKey);
                db[targetKey] = bucket;
            }
            if (bucket.ServerId <= 0 && serverId > 0)
                bucket.ServerId = serverId;
            if (string.IsNullOrWhiteSpace(bucket.LegionName))
                bucket.LegionName = cleanLegion;
            if (string.IsNullOrWhiteSpace(bucket.ServerName) && !string.IsNullOrWhiteSpace(incoming.ServerName))
                bucket.ServerName = incoming.ServerName;
            if (string.IsNullOrWhiteSpace(bucket.Faction) && !string.IsNullOrWhiteSpace(incoming.Faction))
                bucket.Faction = incoming.Faction;
            bucket.Members ??= new List<LegionMemberDto>();
        }

        var idx = bucket.Members.FindIndex(m => m is not null && IsSameMember(m, incoming));
        if (idx >= 0)
        {
            var existing = bucket.Members[idx];
            var merged = MergeMember(existing, incoming, overwriteSource);
            bucket.Members[idx] = merged;

            // Deduplicate any legacy duplicate rows matching the same member
            for (int j = bucket.Members.Count - 1; j > idx; j--)
            {
                var dup = bucket.Members[j];
                if (dup is null || IsSameMember(dup, merged))
                {
                    if (dup is not null)
                        bucket.Members[idx] = MergeMember(bucket.Members[idx], dup, overwriteSource: false);
                    bucket.Members.RemoveAt(j);
                }
            }
        }
        else
        {
            bucket.Members.Add(CloneMember(incoming));
        }

        bucket.LastUpdatedUtc = DateTime.UtcNow.ToString("O");
    }

    private static bool IsSameMember(LegionMemberDto a, LegionMemberDto b)
    {
        if (IsRealPlayNcId(a.CharacterId) && IsRealPlayNcId(b.CharacterId) &&
            string.Equals(SafeUnescape(a.CharacterId), SafeUnescape(b.CharacterId), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(a.Name?.Trim(), b.Name?.Trim(), StringComparison.OrdinalIgnoreCase) &&
               (a.ServerId == b.ServerId || a.ServerId <= 0 || b.ServerId <= 0);
    }

    private static LegionMemberDto MergeMember(LegionMemberDto existing, LegionMemberDto incoming, bool overwriteSource)
    {
        bool incomingIsVerifiedArmory = overwriteSource || IsRealPlayNcId(incoming.CharacterId);
        bool existingIsVerifiedArmory = IsRealPlayNcId(existing.CharacterId);

        // Preserve richer PlayNC Armory data when merging non-authoritative sources (e.g. kisk.app)
        if (!incomingIsVerifiedArmory && existingIsVerifiedArmory)
        {
            var preservedClass = !string.IsNullOrWhiteSpace(existing.ClassName) ? existing.ClassName : incoming.ClassName;
            var preservedIcon = !string.IsNullOrWhiteSpace(existing.ClassIconUrl)
                ? existing.ClassIconUrl
                : (!string.IsNullOrWhiteSpace(incoming.ClassIconUrl)
                    ? incoming.ClassIconUrl
                    : Aion2CatalogService.ResolveClassIconPath(preservedClass));

            return new LegionMemberDto
            {
                CharacterId = existing.CharacterId,
                Name = !string.IsNullOrWhiteSpace(existing.Name) ? existing.Name : incoming.Name,
                ClassName = preservedClass,
                ClassIconUrl = preservedIcon,
                Level = Math.Max(existing.Level, incoming.Level),
                CombatPower = Math.Max(existing.CombatPower, incoming.CombatPower),
                ItemLevel = Math.Max(existing.ItemLevel, incoming.ItemLevel),
                Faction = !string.IsNullOrWhiteSpace(existing.Faction) ? existing.Faction : incoming.Faction,
                ServerId = existing.ServerId > 0 ? existing.ServerId : incoming.ServerId,
                ServerName = !string.IsNullOrWhiteSpace(existing.ServerName) ? existing.ServerName : incoming.ServerName,
                Region = !string.IsNullOrWhiteSpace(existing.Region) ? existing.Region : incoming.Region,
                ProfileImageUrl = !string.IsNullOrWhiteSpace(existing.ProfileImageUrl) ? existing.ProfileImageUrl : incoming.ProfileImageUrl,
                Source = NormalizeMemberSource(existing.Source, existing.CharacterId),
                UpdatedUtc = !string.IsNullOrWhiteSpace(existing.UpdatedUtc) ? existing.UpdatedUtc : DateTime.UtcNow.ToString("O")
            };
        }

        var className = !string.IsNullOrWhiteSpace(incoming.ClassName) ? incoming.ClassName : existing.ClassName;
        var classIcon = !string.IsNullOrWhiteSpace(incoming.ClassIconUrl)
            ? incoming.ClassIconUrl
            : (!string.IsNullOrWhiteSpace(existing.ClassIconUrl)
                ? existing.ClassIconUrl
                : Aion2CatalogService.ResolveClassIconPath(className));

        var resolvedId = IsRealPlayNcId(incoming.CharacterId)
            ? incoming.CharacterId
            : (!string.IsNullOrWhiteSpace(existing.CharacterId) ? existing.CharacterId : incoming.CharacterId);

        var rawSource = overwriteSource && !string.IsNullOrWhiteSpace(incoming.Source)
            ? incoming.Source
            : (!string.IsNullOrWhiteSpace(existing.Source) ? existing.Source : incoming.Source);

        return new LegionMemberDto
        {
            CharacterId = resolvedId,
            Name = !string.IsNullOrWhiteSpace(incoming.Name) ? incoming.Name : existing.Name,
            ClassName = className,
            ClassIconUrl = classIcon,
            Level = incoming.Level > 0 ? incoming.Level : existing.Level,
            CombatPower = incomingIsVerifiedArmory
                ? (incoming.CombatPower > 0 ? incoming.CombatPower : existing.CombatPower)
                : Math.Max(existing.CombatPower, incoming.CombatPower),
            ItemLevel = incoming.ItemLevel > 0 ? incoming.ItemLevel : existing.ItemLevel,
            Faction = !string.IsNullOrWhiteSpace(incoming.Faction) ? incoming.Faction : existing.Faction,
            ServerId = incoming.ServerId > 0 ? incoming.ServerId : existing.ServerId,
            ServerName = !string.IsNullOrWhiteSpace(incoming.ServerName) ? incoming.ServerName : existing.ServerName,
            Region = !string.IsNullOrWhiteSpace(incoming.Region) ? incoming.Region : existing.Region,
            ProfileImageUrl = !string.IsNullOrWhiteSpace(incoming.ProfileImageUrl) ? incoming.ProfileImageUrl : existing.ProfileImageUrl,
            Source = NormalizeMemberSource(rawSource, resolvedId),
            UpdatedUtc = DateTime.UtcNow.ToString("O")
        };
    }

    private static LegionMemberDto CloneMember(LegionMemberDto m) => new()
    {
        CharacterId = m.CharacterId,
        Name = m.Name,
        ClassName = m.ClassName,
        ClassIconUrl = !string.IsNullOrWhiteSpace(m.ClassIconUrl)
            ? m.ClassIconUrl
            : Aion2CatalogService.ResolveClassIconPath(m.ClassName),
        Level = m.Level,
        CombatPower = m.CombatPower,
        ItemLevel = m.ItemLevel,
        Faction = m.Faction,
        ServerId = m.ServerId,
        ServerName = m.ServerName,
        Region = m.Region,
        ProfileImageUrl = m.ProfileImageUrl,
        Source = NormalizeMemberSource(m.Source, m.CharacterId),
        UpdatedUtc = m.UpdatedUtc
    };

    private static string NormalizeMemberSource(string? source, string? characterId)
    {
        if (IsRealPlayNcId(characterId))
            return VerifiedArmorySource;

        var s = (source ?? "").Trim();
        if (string.IsNullOrWhiteSpace(s) ||
            string.Equals(s, "armory", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "armory-inspect", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "account-roster", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "pinned", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "manual-add", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "batch-import", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, "npcap-live", StringComparison.OrdinalIgnoreCase))
        {
            return VerifiedArmorySource;
        }

        return s;
    }

    private LegionRosterDto BuildRosterDto(string legionName, int serverId, string region)
    {
        var normRegion = PlayNcArmoryService.NormalizeRegion(region);
        var cleanLegion = (legionName ?? "").Trim();
        var key = BuildLegionKey(normRegion, serverId, cleanLegion);

        LegionDbRecord? record = null;
        lock (_dbLock)
        {
            var db = _store.Read(FileName, CreateEmptyDb);
            TryFindLegionRecord(db, key, cleanLegion, serverId, normRegion, out _, out record);
        }

        var members = (record?.Members ?? new List<LegionMemberDto>())
            .Where(m => m is not null && !IsDemoId(m.CharacterId) && IsValidRealPlayerName(m.Name))
            .Select(CloneMember)
            .GroupBy(m => m.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g
                .OrderByDescending(m => IsRealPlayNcId(m.CharacterId))
                .ThenByDescending(m => m.CombatPower)
                .ThenByDescending(m => m.ItemLevel)
                .ThenByDescending(m => m.Level)
                .First())
            .OrderByDescending(m => m.CombatPower)
            .ThenByDescending(m => m.ItemLevel)
            .ThenByDescending(m => m.Level)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var effectiveServerId = serverId > 0 ? serverId : (record?.ServerId ?? 0);

        // Always cross-fill missing PlayNC CharacterId / portrait from persistent server-characters.json
        // so members imported via kisk.app immediately inherit any already-known real PlayNC CharacterId!
        if (members.Any(m => !IsRealPlayNcId(m.CharacterId) || string.IsNullOrWhiteSpace(m.ProfileImageUrl)))
        {
            var indexSnapshot = ReadServerIndexSnapshot();
            if (indexSnapshot.Count > 0)
            {
                foreach (var m in members)
                {
                    var memberServerId = m.ServerId > 0 ? m.ServerId : effectiveServerId;
                    if (memberServerId <= 0 || string.IsNullOrWhiteSpace(m.Name))
                        continue;

                    var idxKey = BuildServerCharacterKey(normRegion, memberServerId, m.Name);
                    if (!indexSnapshot.TryGetValue(idxKey, out var idxEntry) || idxEntry is null)
                        continue;

                    if (!IsRealPlayNcId(m.CharacterId) && IsRealPlayNcId(idxEntry.CharacterId))
                    {
                        m.CharacterId = SafeUnescape(idxEntry.CharacterId);
                        m.Source = NormalizeMemberSource(m.Source, m.CharacterId);
                    }
                    if (string.IsNullOrWhiteSpace(m.ProfileImageUrl) && !string.IsNullOrWhiteSpace(idxEntry.ProfileImageUrl))
                    {
                        m.ProfileImageUrl = idxEntry.ProfileImageUrl;
                    }
                    if (string.IsNullOrWhiteSpace(m.ClassName) && !string.IsNullOrWhiteSpace(idxEntry.ClassName))
                    {
                        m.ClassName = NormalizeClassName(idxEntry.ClassName);
                        m.ClassIconUrl = Aion2CatalogService.ResolveClassIconPath(m.ClassName);
                    }
                }
            }
        }

        var serverName = !string.IsNullOrWhiteSpace(record?.ServerName)
            ? PlayNcArmoryService.NormalizeServerName(record.ServerName)
            : (effectiveServerId > 0
                ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(effectiveServerId))
                : "");

        var faction = members.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Faction))?.Faction;
        if (string.IsNullOrWhiteSpace(faction) && !string.IsNullOrWhiteSpace(record?.Faction))
            faction = record.Faction;
        if (string.IsNullOrWhiteSpace(faction) && effectiveServerId > 0)
            faction = Aion2CatalogService.ResolveServerFaction(effectiveServerId);

        var cpValues = members.Where(m => m.CombatPower > 0).Select(m => m.CombatPower).ToList();
        var ilvlValues = members.Where(m => m.ItemLevel > 0).Select(m => m.ItemLevel).ToList();

        var classBreakdown = members
            .Where(m => !string.IsNullOrWhiteSpace(m.ClassName))
            .GroupBy(m => m.ClassName.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.First().ClassName.Trim(), g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var autoHarvestActive = IsNpcapCaptureActive();
        var hasKiskMembers = members.Any(m => string.Equals(m.Source, KiskSource, StringComparison.OrdinalIgnoreCase));
        var rosterSource = (autoHarvestActive, hasKiskMembers) switch
        {
            (true, true) => "local-db+kisk.app+npcap+plaync",
            (false, true) => "local-db+kisk.app+plaync",
            (true, false) => "local-db+npcap+plaync",
            (false, false) => "local-db+plaync"
        };

        return new LegionRosterDto
        {
            LegionName = !string.IsNullOrWhiteSpace(record?.LegionName) ? record.LegionName : cleanLegion,
            ServerId = effectiveServerId,
            ServerName = serverName,
            Region = normRegion,
            Faction = faction ?? "",
            MemberCount = members.Count,
            AverageCombatPower = cpValues.Count > 0 ? (int)Math.Round(cpValues.Average()) : 0,
            AverageItemLevel = ilvlValues.Count > 0 ? (int)Math.Round(ilvlValues.Average()) : 0,
            ClassBreakdown = classBreakdown,
            Source = rosterSource,
            AutoHarvestActive = autoHarvestActive,
            LastUpdatedUtc = !string.IsNullOrWhiteSpace(record?.LastUpdatedUtc)
                ? record.LastUpdatedUtc
                : DateTime.UtcNow.ToString("O"),
            Members = members
        };
    }

    private LegionRosterDto BuildEmptyRoster(string legionName, int serverId, string region) => new()
    {
        LegionName = legionName,
        ServerId = serverId,
        ServerName = serverId > 0 ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId)) : "",
        Region = PlayNcArmoryService.NormalizeRegion(region),
        Faction = serverId > 0 ? Aion2CatalogService.ResolveServerFaction(serverId) : "",
        MemberCount = 0,
        AverageCombatPower = 0,
        AverageItemLevel = 0,
        ClassBreakdown = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
        Source = IsNpcapCaptureActive() ? "local-db+npcap+plaync" : "local-db+plaync",
        AutoHarvestActive = IsNpcapCaptureActive(),
        LastUpdatedUtc = DateTime.UtcNow.ToString("O"),
        Members = new List<LegionMemberDto>()
    };

    private bool IsNpcapCaptureActive()
    {
        try
        {
            var snap = _combat.GetSnapshot();
            return snap.Active && string.Equals(snap.Mode, "npcap", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    // ==================== CONTEXT & MAPPING HELPERS ====================

    private (int ServerId, string Region) ResolveContext(string legionName, int serverId, string? region)
    {
        var effectiveServerId = serverId;
        var requestedRegion = !string.IsNullOrWhiteSpace(region)
            ? PlayNcArmoryService.NormalizeRegion(region)
            : "";

        if (effectiveServerId <= 0)
        {
            var current = _me.GetCurrent();
            if (!string.IsNullOrWhiteSpace(legionName) &&
                current.Profile is not null &&
                string.Equals(current.Profile.Legion?.Trim(), legionName, StringComparison.OrdinalIgnoreCase) &&
                current.ServerId > 0 &&
                (string.IsNullOrWhiteSpace(requestedRegion) ||
                 string.Equals(ResolveRegion(current.Region, current.ServerId), requestedRegion, StringComparison.OrdinalIgnoreCase)))
            {
                effectiveServerId = current.ServerId;
            }

            if (effectiveServerId <= 0 && !string.IsNullOrWhiteSpace(legionName))
            {
                lock (_dbLock)
                {
                    var db = _store.Read(FileName, CreateEmptyDb);
                    var dbMatch = db.Values.FirstOrDefault(r =>
                        r is not null &&
                        r.ServerId > 0 &&
                        string.Equals((r.LegionName ?? "").Trim(), legionName, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrWhiteSpace(requestedRegion) ||
                         string.Equals(PlayNcArmoryService.NormalizeRegion(r.Region), requestedRegion, StringComparison.OrdinalIgnoreCase)));
                    if (dbMatch is not null)
                        effectiveServerId = dbMatch.ServerId;
                }
            }

            if (effectiveServerId <= 0 && !string.IsNullOrWhiteSpace(legionName))
            {
                var cachedMatch = _armory.GetCachedCharacters().FirstOrDefault(c =>
                    c is not null &&
                    c.ServerId > 0 &&
                    string.Equals(c.Legion?.Trim(), legionName, StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrWhiteSpace(requestedRegion) ||
                     string.Equals(ResolveRegion(c.Region, c.ServerId), requestedRegion, StringComparison.OrdinalIgnoreCase)));
                if (cachedMatch is not null)
                    effectiveServerId = cachedMatch.ServerId;
            }

            if (effectiveServerId <= 0 && !string.IsNullOrWhiteSpace(legionName))
            {
                var indexMatch = ReadServerIndexSnapshot().Values.FirstOrDefault(e =>
                    e is not null &&
                    e.ServerId > 0 &&
                    string.Equals(e.LegionName?.Trim(), legionName, StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrWhiteSpace(requestedRegion) ||
                     string.Equals(PlayNcArmoryService.NormalizeRegion(e.Region), requestedRegion, StringComparison.OrdinalIgnoreCase)));
                if (indexMatch is not null)
                    effectiveServerId = indexMatch.ServerId;
            }

            if (effectiveServerId <= 0 && current.ServerId > 0)
                effectiveServerId = current.ServerId;

            if (effectiveServerId <= 0)
            {
                var settings = _store.GetSettings();
                var fallbackRegion = !string.IsNullOrWhiteSpace(requestedRegion)
                    ? requestedRegion
                    : PlayNcArmoryService.NormalizeRegion(settings.DefaultRegion);
                effectiveServerId = ResolveServerIdFromCatalog(settings.DefaultServer, fallbackRegion);
            }
        }

        var effectiveRegion = ResolveRegion(region, effectiveServerId);
        return (effectiveServerId, effectiveRegion);
    }

    private string ResolveRegion(string? region, int serverId)
    {
        if (!string.IsNullOrWhiteSpace(region))
            return PlayNcArmoryService.NormalizeRegion(region);

        var defaultReg = PlayNcArmoryService.NormalizeRegion(_store.GetSettings().DefaultRegion);
        if (serverId > 0)
        {
            var inferred = Aion2CatalogService.ResolveServerRegion(serverId);
            if (!string.IsNullOrWhiteSpace(inferred))
            {
                if (string.Equals(inferred, "kr", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(defaultReg, "tw", StringComparison.OrdinalIgnoreCase))
                {
                    return "tw";
                }
                return PlayNcArmoryService.NormalizeRegion(inferred);
            }
        }

        var activeReg = _me.GetCurrent().Region;
        return !string.IsNullOrWhiteSpace(activeReg)
            ? PlayNcArmoryService.NormalizeRegion(activeReg)
            : defaultReg;
    }

    private int ResolveServerIdFallback(string? serverName, string? region)
    {
        if (!string.IsNullOrWhiteSpace(serverName))
        {
            var normRegion = !string.IsNullOrWhiteSpace(region)
                ? PlayNcArmoryService.NormalizeRegion(region)
                : PlayNcArmoryService.NormalizeRegion(_store.GetSettings().DefaultRegion);

            var catalogId = ResolveServerIdFromCatalog(serverName, normRegion);
            if (catalogId > 0)
                return catalogId;

            var clean = PlayNcArmoryService.NormalizeServerName(serverName);
            var active = _me.GetCurrent();
            if (active.ServerId > 0 && string.Equals(active.ServerName, clean, StringComparison.OrdinalIgnoreCase))
                return active.ServerId;
        }

        var current = _me.GetCurrent();
        return current.ServerId > 0 ? current.ServerId : 0;
    }

    private static int ResolveServerIdFromCatalog(string? serverName, string? region)
    {
        if (string.IsNullOrWhiteSpace(serverName))
            return 0;

        var clean = PlayNcArmoryService.NormalizeServerName(serverName);
        var parenIdx = clean.IndexOf('(');
        if (parenIdx > 0)
            clean = clean[..parenIdx].Trim();
        if (string.IsNullOrWhiteSpace(clean))
            return 0;

        var normRegion = PlayNcArmoryService.NormalizeRegion(region);
        var map = CatalogServerIdByRegionAndName.Value;
        if (map.TryGetValue($"{normRegion}:{clean.ToLowerInvariant()}", out var exactId))
            return exactId;
        if (string.Equals(normRegion, "tw", StringComparison.OrdinalIgnoreCase) &&
            map.TryGetValue($"kr:{clean.ToLowerInvariant()}", out var twId))
            return twId;

        return 0;
    }

    private static Dictionary<string, int> BuildCatalogServerIdMap()
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int[][] ranges =
        {
            new[] { 1001, 1599 },
            new[] { 2001, 2599 }
        };

        foreach (var range in ranges)
        {
            for (int id = range[0]; id <= range[1]; id++)
            {
                var name = Aion2CatalogService.ResolveServerName(id);
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                var reg = Aion2CatalogService.ResolveServerRegion(id);
                if (string.IsNullOrWhiteSpace(reg))
                    continue;

                var norm = PlayNcArmoryService.NormalizeServerName(name).Trim().ToLowerInvariant();
                var key = $"{reg}:{norm}";
                map.TryAdd(key, id);

                var rawLower = name.Trim().ToLowerInvariant();
                if (rawLower != norm)
                    map.TryAdd($"{reg}:{rawLower}", id);
            }
        }

        return map;
    }

    private static string NormalizeFaction(string? raw)
    {
        var f = (raw ?? "").Trim();
        if (string.IsNullOrWhiteSpace(f))
            return "";
        if (f.StartsWith("asmo", StringComparison.OrdinalIgnoreCase) || f == "2")
            return "Asmodian";
        if (f.StartsWith("ely", StringComparison.OrdinalIgnoreCase) || f == "1")
            return "Elyos";
        return f;
    }

    private static LegionMemberDto ToMemberDto(CharacterDetailDto detail, int serverId, string region, string source)
    {
        var srvName = !string.IsNullOrWhiteSpace(detail.Server)
            ? PlayNcArmoryService.NormalizeServerName(detail.Server)
            : (serverId > 0 ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId)) : "");

        var faction = !string.IsNullOrWhiteSpace(detail.Faction)
            ? NormalizeFaction(detail.Faction)
            : (serverId > 0 ? Aion2CatalogService.ResolveServerFaction(serverId) : "");

        return new LegionMemberDto
        {
            CharacterId = detail.Id ?? "",
            Name = (detail.Name ?? "").Trim(),
            ClassName = detail.ClassName ?? "",
            ClassIconUrl = Aion2CatalogService.ResolveClassIconPath(detail.ClassName),
            Level = detail.Level,
            CombatPower = detail.CombatPower,
            ItemLevel = detail.ItemLevel,
            Faction = faction,
            ServerId = serverId,
            ServerName = srvName,
            Region = region,
            ProfileImageUrl = detail.ProfileImageUrl ?? "",
            Source = NormalizeMemberSource(source, detail.Id),
            UpdatedUtc = DateTime.UtcNow.ToString("O")
        };
    }

    private static LegionMemberDto ToMemberDto(CharacterSummaryDto summary, int serverId, string region, string source)
    {
        var srvName = !string.IsNullOrWhiteSpace(summary.Server)
            ? PlayNcArmoryService.NormalizeServerName(summary.Server)
            : (serverId > 0 ? PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId)) : "");

        var faction = !string.IsNullOrWhiteSpace(summary.Faction)
            ? NormalizeFaction(summary.Faction)
            : (serverId > 0 ? Aion2CatalogService.ResolveServerFaction(serverId) : "");

        return new LegionMemberDto
        {
            CharacterId = summary.Id ?? "",
            Name = (summary.Name ?? "").Trim(),
            ClassName = summary.ClassName ?? "",
            ClassIconUrl = Aion2CatalogService.ResolveClassIconPath(summary.ClassName),
            Level = summary.Level,
            CombatPower = summary.CombatPower,
            ItemLevel = 0,
            Faction = faction,
            ServerId = serverId,
            ServerName = srvName,
            Region = region,
            ProfileImageUrl = summary.ProfileImageUrl ?? "",
            Source = NormalizeMemberSource(source, summary.Id),
            UpdatedUtc = DateTime.UtcNow.ToString("O")
        };
    }

    private static List<string> ParseAndDeduplicateNames(IEnumerable<string>? rawNames, int cap)
    {
        var result = new List<string>();
        if (rawNames is null)
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in rawNames)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var parts = raw.Split(NameDelimiters, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts)
            {
                var cleaned = part.Trim().Trim('"', '\'');
                if (cleaned.StartsWith("•", StringComparison.Ordinal) ||
                    cleaned.StartsWith("- ", StringComparison.Ordinal) ||
                    cleaned.StartsWith("* ", StringComparison.Ordinal))
                {
                    cleaned = cleaned[1..].Trim();
                }

                if (!IsValidRealPlayerName(cleaned))
                    continue;

                if (seen.Add(cleaned))
                {
                    result.Add(cleaned);
                    if (result.Count >= cap)
                        return result;
                }
            }
        }

        return result;
    }

    private static bool IsValidRealPlayerName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        var clean = name.Trim();
        if (clean.Length < 2 || clean.Length > 48)
            return false;

        if (SimulatorDemoNames.Contains(clean))
            return false;

        if (clean.Contains('#') ||
            clean.Contains(' ') ||
            clean.StartsWith("Player #", StringComparison.OrdinalIgnoreCase) ||
            clean.StartsWith("Entity ", StringComparison.OrdinalIgnoreCase) ||
            clean.StartsWith("Mob ", StringComparison.OrdinalIgnoreCase) ||
            clean.StartsWith("[", StringComparison.Ordinal))
        {
            return false;
        }

        bool hasLetter = false;
        foreach (var ch in clean)
        {
            if (char.IsLetter(ch))
            {
                hasLetter = true;
                break;
            }
        }

        return hasLetter;
    }

    private static bool IsDemoId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase);

    private static bool IsRealPlayNcId(string? id) =>
        PlayNcArmoryService.IsLikelyPlayNcCharacterId(id);

    private bool IsDe() =>
        !((_store.GetSettings().Language ?? "de").Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase));

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        try { _harvesterChannel.Writer.TryComplete(); } catch { }
        try { _socialHarvesterChannel.Writer.TryComplete(); } catch { }
        try { _harvesterCts.Cancel(); } catch { }
        try { _harvesterTask.Wait(TimeSpan.FromSeconds(1)); } catch { }
        try { FlushServerIndexToDisk(force: true); } catch { }
        try { _harvesterCts.Dispose(); } catch { }
        try { _http.Dispose(); } catch { }
    }
}

}
