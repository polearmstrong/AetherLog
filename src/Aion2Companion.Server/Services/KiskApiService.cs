using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services
{
public sealed class KiskApiService
{
    public const string AttributionText = "Data from kisk.app";
    public const string AttributionUrl = "https://kisk.app";
    private const string BaseUrl = "https://kisk.app";
    private const string ApiV1Base = "https://kisk.app/api/v1";

    private static readonly PropertyInfo? KiskApiTokenProp =
        typeof(UserSettings).GetProperty("KiskApiToken", BindingFlags.Public | BindingFlags.Instance);

    private static readonly TimeSpan MetaCacheTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan BattlesCacheTtl = TimeSpan.FromMinutes(6);
    private static readonly TimeSpan CharacterCacheTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LegionCacheTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LegionNegativeCacheTtl = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan PlayerSkillCodesCacheTtl = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MinRequestSpacing = TimeSpan.FromMilliseconds(350);

    private readonly ConfigStore _store;
    private readonly PlayNcArmoryService? _armory;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _rateLimitGate = new(1, 1);
    private DateTime _lastOutboundRequestUtc = DateTime.MinValue;

    private readonly ConcurrentDictionary<string, CacheEntry<KiskMetaOverviewDto>> _metaCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<List<KiskBattleSummaryDto>>> _battlesCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<KiskCharacterIntelDto>> _characterCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<KiskLegionIntelDto?>> _legionCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<ParsedGlobalCensus>> _globalCensusCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<ParsedCpHistogram>> _cpHistogramCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CacheEntry<List<int>>> _playerSkillCodesCache =
        new(StringComparer.OrdinalIgnoreCase);

    private sealed record CacheEntry<T>(DateTime ExpiresUtc, T Value);

    private sealed record CpHistogramBucket(int FromCp, int ToCp, int ClassCount, int AllCount);

    private sealed class ParsedCpHistogram
    {
        public int TotalAll { get; set; }
        public int TotalClass { get; set; }
        public bool HasClassBreakdown { get; set; }
        public List<CpHistogramBucket> Buckets { get; } = new();
    }

    private sealed class ParsedGlobalCensus
    {
        public Dictionary<string, ParsedRegionCensus> Regions { get; } = new(StringComparer.OrdinalIgnoreCase);
        public int GlobalCharacters { get; set; }
    }

    private sealed class ParsedRegionCensus
    {
        public string RegionCode { get; set; } = "";
        public string RegionLabel { get; set; } = "";
        public int ElyosCharacters { get; set; }
        public int AsmodianCharacters { get; set; }
        public List<KiskServerCensusDto> Servers { get; set; } = new();
    }

    private sealed class ParsedServerCensus
    {
        public int TotalCharacters { get; set; }
        public int TotalLegions { get; set; }
        public int MedianCombatPower { get; set; }
        public int Top10PercentCombatPower { get; set; }
        public List<KiskClassCensusDto> Classes { get; set; } = new();
        public List<KiskRankedItemDto> TopWings { get; set; } = new();
        public List<KiskRankedItemDto> TopTitles { get; set; } = new();
    }

    private static readonly Regex RegionSectionRegex = new(
        @"<section class=""panel region""><header><h2>(?<label>[^<]+)</h2>.*?</header>(?<body>.*?)</section>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex FactionSideRegex = new(
        @"<div class=""side (?<side>elyos|asmodian)"">.*?<b>(?<num>.*?)</b>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex ServerLinkRegex = new(
        @"<a class=""server (?<faction>elyos|asmodian)"" href=""/census/(?<region>[a-z]+)/(?<slug>[a-z0-9\-]+)""><span class=""what""><b>(?<name>[^<]+)</b>(?<facets>.*?)</span><b>(?<count>.*?)</b>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex MostPlayedRegex = new(
        @"<small>Most played</small>\s*(?<cls>[^<]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex StrongestLegionRegex = new(
        @"<small>Strongest legion</small>\s*(?<leg>[^<]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex TallyPanelRegex = new(
        @"<section class=""tally"">(?<body>.*?)</section>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex TallyItemRegex = new(
        @"<div class=""panel""><b>(?<num>.*?)</b><span class=""note"">(?<label>[^<]+)</span></div>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex ClassPanelRegex = new(
        @"<section class=""panel""><header><span class=""role"">(?<rank>[^<]+)</span><span class=""share"">(?<share>[\d\.]+)%.*?</span></header><h3>(?<cls>[^<]+)</h3><p><b>(?<count>.*?)</b>.*?<span class=""note"">(?<female>[\d\.]+)%\s*female</span></section>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex RankingSectionRegex = new(
        @"<section><h2>(?<title>Wings|Titles)</h2><ol class=""ranking""[^>]*>(?<body>.*?)</ol></section>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex RankingItemRegex = new(
        @"<li><span class=""rank"">(?<rank>\d+)</span><b>(?<name>[^<]+)</b><span>(?<count>.*?)</span>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex BattleRowRegex = new(
        @"<a class=""row battle""(?<attrs>[^>]*)>(?<body>.*?)</a>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex DataValueRegex = new(
        @"<data[^>]*\bvalue=""(?<val>\d+)""[^>]*>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex StripTagsRegex = new(
        @"<[^>]+>",
        RegexOptions.Compiled);

    private static readonly Regex HardestHitterRowRegex = new(
        @"<tr><td><a href=""/c/(?<region>[a-z]+)/(?<server>[a-z0-9\-]+)/(?<name>[^""/]+)/kills"">(?<display>[^<]+)</a></td><td class=""number"">(?<kda>.*?)</td><td class=""number"">(?<dmg>.*?)</td><td class=""number"">(?<heal>.*?)</td></tr>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex CpChartBinRegex = new(
        @"""at"":""(?<from>\d+)k[–-](?<to>\d+)k"".*?""Level 45"",""(?<lvl45>\d+)"".*?""note"":""(?<note>[^""]*)""",
        RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex StructuredSkillCodeRegex = new(
        @"(?:""(?:skill|skillId|skillCode|skill_id|skill_code)""\s*:\s*""?|data-skill(?:id|code)?=""|/skills?/)(?<code>1[1-9]\d{6})\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex GenericAion2SkillCodeRegex = new(
        @"\b(?<code>1[1-9]\d{6})\b",
        RegexOptions.Compiled);

    private static readonly Regex KillmailHrefRegex = new(
        @"href=""/k/(?<id>[A-Za-z0-9_\-]+)""",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex LegionHeadlineRegex = new(
        @"<section class=""headline"">.*?<h1>(?<name>[^<]+)</h1>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex LegionFactionRegex = new(
        @"<div class=""census\s+(?<faction>elyos|asmodian)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex LegionMembersListRegex = new(
        @"<h2>\s*Members\s*</h2>\s*<ol class=""ranking""[^>]*>(?<body>.*?)</ol>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex FallbackRankingListRegex = new(
        @"<ol class=""ranking""[^>]*>(?<body>.*?)</ol>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex ListItemRegex = new(
        @"<li(?<attrs>[^>]*)>(?<body>.*?)</li>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex HiddenSpanRegex = new(
        @"<span class=""hidden""[^>]*>.*?</span>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex SpanCellRegex = new(
        @"<span[^>]*>(?<body>.*?)</span>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex LegionRankSpanRegex = new(
        @"<span class=""rank"">\s*(?<rank>\d+)\s*</span>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex LegionMemberLinkRegex = new(
        @"<b>\s*<a[^>]*href=""(?<href>[^""]+)""[^>]*>(?<name>[^<]+)</a>\s*</b>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Regex LegionMemberBoldRegex = new(
        @"<b>(?<name>[^<]+)</b>",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    private static readonly Dictionary<string, string[]> DefaultRegionFallbackServers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["eu"] = new[] { "ariel", "siel" },
        ["nae"] = new[] { "siel", "ariel" },
        ["naw"] = new[] { "siel", "israphel" },
        ["as"] = new[] { "siel", "israphel" },
        ["la"] = new[] { "ariel", "siel" }
    };

    private static readonly Dictionary<string, string> RegionLabelToCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Europe"] = "eu",
        ["NA East"] = "nae",
        ["NA West"] = "naw",
        ["Asia"] = "as",
        ["Latin America"] = "la"
    };

    private static readonly List<KiskGearScoreTierDto> DocumentedGearScoreTiers = new()
    {
        new() { Tier = "BiS", MinPercent = 90, MaxPercent = 100, RangeLabel = "≥ 90%", ColorHex = "#ef4444", Description = "Best-in-Slot roll & max enchant/exceed tier (kisk.app Gear Score)." },
        new() { Tier = "S+", MinPercent = 55, MaxPercent = 90, RangeLabel = "55% – 90%", ColorHex = "#f59e0b", Description = "Endgame Sanctuary / High-Abyss competitive roll quality." },
        new() { Tier = "S", MinPercent = 35, MaxPercent = 55, RangeLabel = "35% – 55%", ColorHex = "#a855f7", Description = "Strong meta sub-stats & solid enhancement investment." },
        new() { Tier = "A", MinPercent = 22, MaxPercent = 35, RangeLabel = "22% – 35%", ColorHex = "#38bdf8", Description = "Reliable endgame baseline ready for Transcendence & Sieges." },
        new() { Tier = "B", MinPercent = 12, MaxPercent = 22, RangeLabel = "12% – 22%", ColorHex = "#22c55e", Description = "Mid-progression gear with room for Soul Binding rerolls." },
        new() { Tier = "C", MinPercent = 5, MaxPercent = 12, RangeLabel = "5% – 12%", ColorHex = "#94a3b8", Description = "Entry level 45 gear; prioritize weapon & core accessories." },
        new() { Tier = "D", MinPercent = 0, MaxPercent = 5, RangeLabel = "< 5%", ColorHex = "#64748b", Description = "Starter or mismatched rolls." }
    };

    public KiskApiService(ConfigStore store, PlayNcArmoryService? armory = null)
    {
        _store = store;
        _armory = armory;
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        };
        _http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(14)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("AetherLog/7.16.0 (+https://github.com/polearmstrong/AetherLog)");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public static KiskGearScoreTierDto EvaluateGearScoreTier(double percent)
    {
        var clamped = Math.Clamp(percent, 0.0, 100.0);
        foreach (var tier in DocumentedGearScoreTiers)
        {
            if (clamped >= tier.MinPercent)
                return tier;
        }
        return DocumentedGearScoreTiers[^1];
    }

    public static IReadOnlyList<KiskGearScoreTierDto> GetGearScoreScale() => DocumentedGearScoreTiers;

    public async Task<KiskMetaOverviewDto> GetMetaOverviewAsync(
        string? region = null,
        string? server = null,
        CancellationToken ct = default)
    {
        var settings = _store.GetSettings();
        var normRegion = NormalizeRegion(string.IsNullOrWhiteSpace(region) ? settings.DefaultRegion : region);
        var normServer = NormalizeServerSlug(server);
        var token = GetConfiguredApiToken(settings);
        var hasToken = !string.IsNullOrWhiteSpace(token);
        var cacheKey = $"{normRegion}:{normServer}:{(hasToken ? "v1" : "pub")}";

        if (_metaCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Value;

        try
        {
            var result = await FetchMetaOverviewCoreAsync(normRegion, normServer, token, ct).ConfigureAwait(false);
            _metaCache[cacheKey] = new CacheEntry<KiskMetaOverviewDto>(DateTime.UtcNow.Add(MetaCacheTtl), result);
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (_metaCache.TryGetValue(cacheKey, out var stale))
            {
                stale.Value.StatusMessage = $"Cached kisk.app snapshot (live refresh unavailable: {ex.Message})";
                return stale.Value;
            }
            return BuildOfflineFallbackMeta(normRegion, normServer, hasToken, ex.Message);
        }
    }

    public async Task<List<KiskBattleSummaryDto>> GetRecentBattlesAsync(
        string region,
        string? server = null,
        int days = 7,
        CancellationToken ct = default)
    {
        var settings = _store.GetSettings();
        var normRegion = NormalizeRegion(string.IsNullOrWhiteSpace(region) ? settings.DefaultRegion : region);
        var normServer = NormalizeServerSlug(server);
        var clampedDays = Math.Clamp(days <= 0 ? 7 : days, 1, 30);
        var token = GetConfiguredApiToken(settings);
        var hasToken = !string.IsNullOrWhiteSpace(token);
        var cacheKey = $"{normRegion}:{normServer}:{clampedDays}:{(hasToken ? "v1" : "pub")}";

        if (_battlesCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Value;

        try
        {
            var list = await FetchRecentBattlesCoreAsync(normRegion, normServer, clampedDays, token, ct).ConfigureAwait(false);
            _battlesCache[cacheKey] = new CacheEntry<List<KiskBattleSummaryDto>>(DateTime.UtcNow.Add(BattlesCacheTtl), list);
            return list;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            if (_battlesCache.TryGetValue(cacheKey, out var stale))
                return stale.Value;
            return new List<KiskBattleSummaryDto>();
        }
    }

    public async Task<KiskCharacterIntelDto?> GetCharacterIntelAsync(
        string region,
        string server,
        string name,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var settings = _store.GetSettings();
        var normRegion = NormalizeRegion(string.IsNullOrWhiteSpace(region) ? settings.DefaultRegion : region);
        var normServer = NormalizeServerSlug(string.IsNullOrWhiteSpace(server) ? settings.DefaultServer : server);
        var cleanName = name.Trim();
        var token = GetConfiguredApiToken(settings);
        var hasToken = !string.IsNullOrWhiteSpace(token);
        var cacheKey = $"{normRegion}:{normServer}:{cleanName}:{(hasToken ? "v1" : "pub")}";

        var cachedDetail = _armory?.FindCachedCharacter(normRegion, normServer, cleanName);

        if (_characterCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            // If cached intel lacked PlayNC detail earlier (e.g. parallel request race), enrich it seamlessly now!
            bool needsArmoryEnrichment =
                cachedDetail is not null &&
                cachedDetail.CombatPower > 0 &&
                (cached.Value.CombatPower <= 0 ||
                 cached.Value.CombatPowerBreakdown is null ||
                 cached.Value.Standing is null ||
                 (cached.Value.GearUpgrades.Count == 0 && cachedDetail.Equipment.Count > 0));

            if (!needsArmoryEnrichment)
                return cached.Value;

            await EnrichCharacterIntelAsync(cached.Value, cachedDetail, normRegion, normServer, ct).ConfigureAwait(false);
            _characterCache[cacheKey] = new CacheEntry<KiskCharacterIntelDto>(DateTime.UtcNow.Add(CharacterCacheTtl), cached.Value);
            return cached.Value;
        }

        try
        {
            KiskCharacterIntelDto? dto = null;
            if (hasToken && !string.IsNullOrWhiteSpace(normServer))
            {
                dto = await FetchCharacterApiV1Async(normRegion, normServer, cleanName, token!, ct).ConfigureAwait(false);
            }

            if (dto is null && !string.IsNullOrWhiteSpace(normServer))
            {
                dto = await FetchCharacterPublicFallbackAsync(normRegion, normServer, cleanName, ct).ConfigureAwait(false);
            }

            if (dto is not null)
            {
                await EnrichCharacterIntelAsync(dto, cachedDetail, normRegion, normServer, ct).ConfigureAwait(false);
                _characterCache[cacheKey] = new CacheEntry<KiskCharacterIntelDto>(DateTime.UtcNow.Add(CharacterCacheTtl), dto);
            }
            return dto;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return _characterCache.TryGetValue(cacheKey, out var stale) ? stale.Value : null;
        }
    }

    public async Task<KiskLegionIntelDto?> GetLegionIntelAsync(
        string region,
        string server,
        string legion,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(legion))
            return null;

        var settings = _store.GetSettings();
        var normRegion = NormalizeRegion(string.IsNullOrWhiteSpace(region) ? settings.DefaultRegion : region);
        var normServer = NormalizeServerSlug(string.IsNullOrWhiteSpace(server) ? settings.DefaultServer : server);
        var cleanLegion = legion.Trim();
        if (string.IsNullOrWhiteSpace(normServer) || string.IsNullOrWhiteSpace(cleanLegion))
            return null;

        var token = GetConfiguredApiToken(settings);
        var hasToken = !string.IsNullOrWhiteSpace(token);
        var cacheKey = $"{normRegion}:{normServer}:{cleanLegion.ToLowerInvariant()}:{(hasToken ? "v1" : "pub")}";

        if (_legionCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Value;

        try
        {
            KiskLegionIntelDto? dto = null;

            // 1. Try authenticated API v1 first when a KiskApiToken is configured
            if (hasToken)
            {
                dto = await FetchLegionApiV1Async(normRegion, normServer, cleanLegion, token!, ct).ConfigureAwait(false);
            }

            // 2. Zero-auth public HTML fallback (works out-of-the-box in <400ms for all indexed legions!)
            if (dto is null || dto.Members.Count == 0)
            {
                var publicDto = await FetchLegionPublicHtmlAsync(normRegion, normServer, cleanLegion, ct).ConfigureAwait(false);
                if (publicDto is not null && (dto is null || publicDto.Members.Count > dto.Members.Count))
                {
                    dto = publicDto;
                }
            }

            var ttl = dto is not null && dto.Members.Count > 0 ? LegionCacheTtl : LegionNegativeCacheTtl;
            _legionCache[cacheKey] = new CacheEntry<KiskLegionIntelDto?>(DateTime.UtcNow.Add(ttl), dto);
            return dto;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return _legionCache.TryGetValue(cacheKey, out var stale) ? stale.Value : null;
        }
    }

    private async Task<KiskLegionIntelDto?> FetchLegionApiV1Async(
        string normRegion,
        string normServer,
        string cleanLegion,
        string token,
        CancellationToken ct)
    {
        try
        {
            var url = $"{ApiV1Base}/l/{Uri.EscapeDataString(normRegion)}/{Uri.EscapeDataString(normServer)}/{Uri.EscapeDataString(cleanLegion)}";
            var json = await SendGetAsync(url, token, ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var factionRaw = GetString(root, "side") ?? GetString(root, "faction") ?? "";
            var faction = factionRaw.Equals("elyos", StringComparison.OrdinalIgnoreCase)
                ? "Elyos"
                : (factionRaw.Equals("asmodian", StringComparison.OrdinalIgnoreCase) ? "Asmodian" : Capitalize(factionRaw));

            var dto = new KiskLegionIntelDto
            {
                Region = normRegion,
                Server = normServer,
                LegionName = GetString(root, "legion") ?? GetString(root, "name") ?? cleanLegion,
                Faction = faction,
                PageUrl = $"{BaseUrl}/l/{normRegion}/{normServer}/{Uri.EscapeDataString(cleanLegion)}",
                ApiMode = "api-v1",
                Source = AttributionText,
                SourceUrl = AttributionUrl
            };

            if (root.TryGetProperty("members", out var membersEl) && membersEl.ValueKind == JsonValueKind.Array)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int rank = 1;
                foreach (var m in membersEl.EnumerateArray())
                {
                    if (m.ValueKind != JsonValueKind.Object)
                        continue;

                    var name = (GetString(m, "name") ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(name) || !seen.Add(name))
                        continue;

                    var itemLevel = GetInt(m, "itemLevel");
                    if (itemLevel <= 0)
                        itemLevel = GetInt(m, "gearScore");

                    dto.Members.Add(new KiskLegionMemberDto
                    {
                        Rank = rank++,
                        Name = name,
                        ClassName = NormalizeClassName(GetString(m, "class") ?? GetString(m, "className") ?? ""),
                        Level = GetInt(m, "level"),
                        CombatPower = GetInt(m, "combatPower"),
                        ItemLevel = itemLevel,
                        Role = (GetString(m, "role") ?? GetString(m, "rank") ?? "").Trim(),
                        ProfileUrl = $"{BaseUrl}/c/{normRegion}/{normServer}/{Uri.EscapeDataString(name)}",
                        Faction = faction
                    });
                }

                dto.MemberCount = dto.Members.Count;
                dto.TotalCombatPower = dto.Members.Sum(x => (long)x.CombatPower);
                var cpValues = dto.Members.Where(x => x.CombatPower > 0).Select(x => x.CombatPower).ToList();
                dto.AverageCombatPower = cpValues.Count > 0 ? (int)Math.Round(cpValues.Average()) : 0;
            }

            return dto;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<KiskLegionIntelDto?> FetchLegionPublicHtmlAsync(
        string normRegion,
        string normServer,
        string cleanLegion,
        CancellationToken ct)
    {
        var variants = new List<string> { cleanLegion };
        var collapsedWhitespace = Regex.Replace(cleanLegion, @"\s+", " ").Trim();
        if (!string.Equals(collapsedWhitespace, cleanLegion, StringComparison.Ordinal))
            variants.Add(collapsedWhitespace);
        var lowerVariant = collapsedWhitespace.ToLowerInvariant();
        if (!variants.Contains(lowerVariant, StringComparer.Ordinal))
            variants.Add(lowerVariant);

        foreach (var variant in variants)
        {
            var pageUrl = $"{BaseUrl}/l/{Uri.EscapeDataString(normRegion)}/{Uri.EscapeDataString(normServer)}/{Uri.EscapeDataString(variant)}";
            var html = await SendGetAsync(pageUrl, null, ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(html) || IsCloudflareChallenge(html))
                continue;

            var parsed = ParseLegionHtml(html, normRegion, normServer, cleanLegion, pageUrl);
            if (parsed is not null && (parsed.Members.Count > 0 || parsed.MemberCount > 0))
                return parsed;
        }

        return null;
    }

    /// <summary>
    /// Extracts real 8-digit Aion 2 combat skill codes (11xxxxxx..19xxxxxx) used by a player on kisk.app.
    /// Uses API v1 killmails (/api/v1/c/.../kills -> /api/v1/k/{killmail}) when a KiskApiToken is configured,
    /// and falls back to inspecting the public character page (cached 15 min) when no token is present.
    /// Never throws on 404, Cloudflare challenge, or network failure.
    /// </summary>
    public async Task<List<int>> FetchPlayerSkillCodesAsync(
        string region,
        string server,
        string name,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            return new List<int>();

        var settings = _store.GetSettings();
        var normRegion = NormalizeRegion(string.IsNullOrWhiteSpace(region) ? settings.DefaultRegion : region);
        var normServer = NormalizeServerSlug(string.IsNullOrWhiteSpace(server) ? settings.DefaultServer : server);
        var cleanName = name.Trim();
        if (string.IsNullOrWhiteSpace(normServer))
            return new List<int>();

        var token = GetConfiguredApiToken(settings);
        var hasToken = !string.IsNullOrWhiteSpace(token);
        var cacheKey = $"{normRegion}:{normServer}:{cleanName}:{(hasToken ? "v1" : "pub")}";

        if (_playerSkillCodesCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return new List<int>(cached.Value);

        var collected = new List<int>();
        try
        {
            if (hasToken)
            {
                await CollectSkillCodesFromApiV1KillsAsync(normRegion, normServer, cleanName, token!, collected, ct)
                    .ConfigureAwait(false);
            }

            if (collected.Count == 0)
            {
                await CollectSkillCodesFromPublicCharacterPageAsync(normRegion, normServer, cleanName, collected, ct)
                    .ConfigureAwait(false);
            }

            _playerSkillCodesCache[cacheKey] = new CacheEntry<List<int>>(
                DateTime.UtcNow.Add(PlayerSkillCodesCacheTtl),
                new List<int>(collected));
            return collected;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new List<int>();
        }
        catch
        {
            return _playerSkillCodesCache.TryGetValue(cacheKey, out var stale)
                ? new List<int>(stale.Value)
                : new List<int>();
        }
    }

    private async Task CollectSkillCodesFromApiV1KillsAsync(
        string region,
        string server,
        string playerName,
        string token,
        List<int> target,
        CancellationToken ct)
    {
        var killsUrl = $"{ApiV1Base}/c/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}/{Uri.EscapeDataString(playerName)}/kills";
        var killsJson = await SendGetAsync(killsUrl, token, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(killsJson))
            return;

        var killmailIds = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(killsJson);
            var root = doc.RootElement;
            ExtractSkillCodesFromKillmailJson(root, playerName, target);
            ExtractKillmailIdsFromKillsResponse(root, killmailIds);
        }
        catch
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int inspected = 0;
        foreach (var rawId in killmailIds)
        {
            if (inspected >= 6 || target.Count >= 240)
                break;

            var kmId = NormalizeKillmailId(rawId);
            if (string.IsNullOrWhiteSpace(kmId) || !seenIds.Add(kmId))
                continue;

            inspected++;
            try
            {
                var kmUrl = $"{ApiV1Base}/k/{Uri.EscapeDataString(kmId)}";
                var kmJson = await SendGetAsync(kmUrl, token, ct).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(kmJson))
                    continue;

                using var kmDoc = JsonDocument.Parse(kmJson);
                ExtractSkillCodesFromKillmailJson(kmDoc.RootElement, playerName, target);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                // Skip malformed or unreachable killmail
            }
        }
    }

    private async Task CollectSkillCodesFromPublicCharacterPageAsync(
        string region,
        string server,
        string playerName,
        List<int> target,
        CancellationToken ct)
    {
        var charUrl = $"{BaseUrl}/c/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}/{Uri.EscapeDataString(playerName)}";
        var html = await SendGetAsync(charUrl, null, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html) || IsCloudflareChallenge(html))
            return;

        ExtractSkillCodesFromPublicHtml(html, target);

        if (target.Count > 0)
            return;

        // If the public character page links directly to recent killmails without Cloudflare challenge, inspect up to 2
        var kmIds = new List<string>();
        foreach (Match m in KillmailHrefRegex.Matches(html))
        {
            var id = m.Groups["id"].Value.Trim();
            if (!string.IsNullOrWhiteSpace(id) && !kmIds.Contains(id, StringComparer.OrdinalIgnoreCase))
                kmIds.Add(id);
            if (kmIds.Count >= 2)
                break;
        }

        foreach (var kmId in kmIds)
        {
            try
            {
                var kmHtml = await SendGetAsync($"{BaseUrl}/k/{Uri.EscapeDataString(kmId)}", null, ct).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(kmHtml) || IsCloudflareChallenge(kmHtml))
                    break;
                if (kmHtml.Contains(playerName, StringComparison.OrdinalIgnoreCase))
                {
                    ExtractSkillCodesFromPublicHtml(kmHtml, target);
                }
            }
            catch
            {
                break;
            }
        }
    }

    private static void ExtractKillmailIdsFromKillsResponse(JsonElement root, List<string> ids)
    {
        JsonElement listEl = default;
        if (root.ValueKind == JsonValueKind.Array)
        {
            listEl = root;
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in new[] { "kills", "killmails", "items", "data", "recentKills" })
            {
                if (root.TryGetProperty(prop, out var candidate) && candidate.ValueKind == JsonValueKind.Array)
                {
                    listEl = candidate;
                    break;
                }
            }
        }

        if (listEl.ValueKind != JsonValueKind.Array)
            return;

        foreach (var item in listEl.EnumerateArray())
        {
            if (ids.Count >= 12)
                break;

            if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                    ids.Add(s);
            }
            else if (item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out var numId) && numId > 0)
            {
                ids.Add(numId.ToString(CultureInfo.InvariantCulture));
            }
            else if (item.ValueKind == JsonValueKind.Object)
            {
                foreach (var key in new[] { "killmail", "killmailId", "id", "slug", "hash", "page", "url" })
                {
                    if (!item.TryGetProperty(key, out var val))
                        continue;

                    if (val.ValueKind == JsonValueKind.String)
                    {
                        var s = val.GetString();
                        if (!string.IsNullOrWhiteSpace(s))
                        {
                            ids.Add(s);
                            break;
                        }
                    }
                    else if (val.ValueKind == JsonValueKind.Number && val.TryGetInt64(out var n) && n > 0)
                    {
                        ids.Add(n.ToString(CultureInfo.InvariantCulture));
                        break;
                    }
                }
            }
        }
    }

    private static void ExtractSkillCodesFromKillmailJson(JsonElement root, string playerName, List<int> target)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return;

        if (root.TryGetProperty("hits", out var hitsEl) && hitsEl.ValueKind == JsonValueKind.Array)
        {
            CollectMatchingHits(hitsEl, playerName, target);
            return;
        }

        foreach (var wrapper in new[] { "killmail", "data", "combat" })
        {
            if (root.TryGetProperty(wrapper, out var inner) &&
                inner.ValueKind == JsonValueKind.Object &&
                inner.TryGetProperty("hits", out var nestedHits) &&
                nestedHits.ValueKind == JsonValueKind.Array)
            {
                CollectMatchingHits(nestedHits, playerName, target);
            }
        }

        foreach (var listProp in new[] { "kills", "killmails", "items" })
        {
            if (root.TryGetProperty(listProp, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in arr.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object &&
                        item.TryGetProperty("hits", out var itemHits) &&
                        itemHits.ValueKind == JsonValueKind.Array)
                    {
                        CollectMatchingHits(itemHits, playerName, target);
                    }
                }
            }
        }
    }

    private static void CollectMatchingHits(JsonElement hitsArray, string playerName, List<int> target)
    {
        foreach (var hit in hitsArray.EnumerateArray())
        {
            if (target.Count >= 240)
                break;
            if (hit.ValueKind != JsonValueKind.Object)
                continue;

            var sourceName = ExtractHitSourceName(hit);
            if (string.IsNullOrWhiteSpace(sourceName) ||
                !string.Equals(sourceName.Trim(), playerName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var skillCode = ExtractHitSkillCode(hit);
            if (TryNormalizeValidAion2SkillCode(skillCode, requireSpecialtyDigits: false, out var normalized))
            {
                target.Add(normalized);
            }
        }
    }

    private static string? ExtractHitSourceName(JsonElement hit)
    {
        foreach (var prop in new[] { "source", "attacker", "caster", "actor", "player" })
        {
            if (!hit.TryGetProperty(prop, out var el))
                continue;

            if (el.ValueKind == JsonValueKind.String)
                return el.GetString();

            if (el.ValueKind == JsonValueKind.Object)
            {
                var nested = GetString(el, "name") ?? GetString(el, "character") ?? GetString(el, "playerName");
                if (!string.IsNullOrWhiteSpace(nested))
                    return nested;
            }
        }
        return null;
    }

    private static int ExtractHitSkillCode(JsonElement hit)
    {
        foreach (var prop in new[] { "skill", "skillCode", "skillId", "skill_id", "skill_code" })
        {
            if (!hit.TryGetProperty(prop, out var el))
                continue;

            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var num))
                return num;
            if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                return parsed;
            if (el.ValueKind == JsonValueKind.Object)
            {
                var nested = GetInt(el, "id");
                if (nested <= 0) nested = GetInt(el, "code");
                if (nested <= 0) nested = GetInt(el, "skillId");
                if (nested <= 0) nested = GetInt(el, "skillCode");
                if (nested > 0) return nested;
            }
        }
        return 0;
    }

    private static void ExtractSkillCodesFromPublicHtml(string html, List<int> target)
    {
        var decoded = html.Contains("&quot;", StringComparison.Ordinal) ? WebUtility.HtmlDecode(html) : html;

        // 1. Prefer structured skill code fields/attributes/URLs
        foreach (Match m in StructuredSkillCodeRegex.Matches(decoded))
        {
            if (target.Count >= 120)
                break;
            if (int.TryParse(m.Groups["code"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var raw) &&
                TryNormalizeValidAion2SkillCode(raw, requireSpecialtyDigits: false, out var normalized))
            {
                target.Add(normalized);
            }
        }

        if (target.Count > 0)
            return;

        // 2. Fallback scan for embedded 8-digit Aion 2 specialty-encoded skill codes (strictly validated)
        var seen = new HashSet<int>();
        foreach (Match m in GenericAion2SkillCodeRegex.Matches(decoded))
        {
            if (target.Count >= 64)
                break;
            if (int.TryParse(m.Groups["code"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var raw) &&
                (raw % 10) == 0 &&
                TryNormalizeValidAion2SkillCode(raw, requireSpecialtyDigits: true, out var normalized) &&
                seen.Add(normalized))
            {
                target.Add(normalized);
            }
        }
    }

    private static bool TryNormalizeValidAion2SkillCode(int rawCode, bool requireSpecialtyDigits, out int normalized)
    {
        normalized = 0;
        if (rawCode <= 0)
            return false;

        int code = rawCode >= 100_000_000 ? rawCode / 100 : rawCode;
        if (code is < 11_000_000 or > 19_999_999)
            return false;
        if (Aion2CatalogService.IsCrossClassSharedSkill(code))
            return false;

        int sub = (code / 10_000) % 100;
        if (sub <= 0 || sub >= 70)
            return false;

        int specCode = (code / 10) % 1000;
        if (specCode > 0)
        {
            var decoded = SpecialtyTrackerService.DecodeSpecialtySlotsFromSkillCode(code);
            if (decoded.Count == 0)
                return false;
        }
        else if (requireSpecialtyDigits)
        {
            return false;
        }

        normalized = code;
        return true;
    }

    private static string NormalizeKillmailId(string raw)
    {
        var s = (raw ?? "").Trim();
        if (string.IsNullOrWhiteSpace(s))
            return "";
        var idx = s.LastIndexOf("/k/", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
            s = s[(idx + 3)..];
        var qIdx = s.IndexOf('?');
        if (qIdx >= 0)
            s = s[..qIdx];
        return s.Trim('/');
    }

    // ==================== CORE FETCHERS ====================

    private async Task<KiskMetaOverviewDto> FetchMetaOverviewCoreAsync(
        string region,
        string server,
        string? token,
        CancellationToken ct)
    {
        var overview = new KiskMetaOverviewDto
        {
            Region = region,
            Server = server,
            Source = AttributionText,
            SourceUrl = AttributionUrl,
            FetchedAtUtc = DateTime.UtcNow.ToString("O"),
            GearScoreTiers = DocumentedGearScoreTiers.ToList(),
            TopClassMeta = BuildAion2ClassMetaProfiles(),
            MetaSkillPicks = BuildAion2MetaSkillPicks()
        };

        // Always try to load global/region server breakdown from public /census (cached 10m)
        var globalCensus = await GetOrFetchGlobalCensusAsync(ct).ConfigureAwait(false);
        ParsedRegionCensus? regionData = null;
        if (globalCensus is not null && globalCensus.Regions.TryGetValue(region, out regionData))
        {
            overview.RegionLabel = regionData.RegionLabel;
            overview.ElyosCharacters = regionData.ElyosCharacters;
            overview.AsmodianCharacters = regionData.AsmodianCharacters;
            overview.RegionTotalCharacters = regionData.ElyosCharacters + regionData.AsmodianCharacters;
            overview.GlobalTotalCharacters = globalCensus.GlobalCharacters;
            overview.Servers = regionData.Servers.ToList();
        }
        else
        {
            overview.RegionLabel = GetRegionDisplayName(region);
        }

        // Resolve which server to inspect for detailed 9-class census
        var targetServer = server;
        bool isRegionSample = false;
        if (string.IsNullOrWhiteSpace(targetServer))
        {
            var settingsServer = NormalizeServerSlug(_store.GetSettings().DefaultServer);
            if (!string.IsNullOrWhiteSpace(settingsServer) &&
                overview.Servers.Any(s => string.Equals(s.ServerSlug, settingsServer, StringComparison.OrdinalIgnoreCase)))
            {
                targetServer = settingsServer;
            }
            else if (overview.Servers.Count > 0)
            {
                targetServer = overview.Servers.OrderByDescending(s => s.Characters).First().ServerSlug;
            }
            else if (DefaultRegionFallbackServers.TryGetValue(region, out var fallbacks) && fallbacks.Length > 0)
            {
                targetServer = fallbacks[0];
            }
            isRegionSample = true;
        }

        ParsedServerCensus? serverCensus = null;
        if (!string.IsNullOrWhiteSpace(targetServer))
        {
            if (!string.IsNullOrWhiteSpace(token))
            {
                serverCensus = await FetchServerCensusApiV1Async(region, targetServer, token, ct).ConfigureAwait(false);
                if (serverCensus is not null)
                {
                    overview.ApiMode = "api-v1";
                    overview.IsLive = true;
                }
            }

            if (serverCensus is null)
            {
                serverCensus = await FetchServerCensusPublicHtmlAsync(region, targetServer, ct).ConfigureAwait(false);
                if (serverCensus is not null)
                {
                    overview.ApiMode = "public-live";
                    overview.IsLive = true;
                }
            }
        }

        if (serverCensus is not null)
        {
            overview.TotalCharacters = serverCensus.TotalCharacters;
            overview.TotalLegions = serverCensus.TotalLegions;
            overview.MedianCombatPower = serverCensus.MedianCombatPower;
            overview.Top10PercentCombatPower = serverCensus.Top10PercentCombatPower;
            overview.Classes = serverCensus.Classes;
            overview.TopWings = serverCensus.TopWings;
            overview.TopTitles = serverCensus.TopTitles;
            overview.ClassCensusServer = targetServer;
            overview.ClassCensusScope = isRegionSample
                ? $"{overview.RegionLabel} (sampled from {Capitalize(targetServer)})"
                : $"{overview.RegionLabel} · {Capitalize(targetServer)}";
            overview.PageUrl = $"{BaseUrl}/census/{region}/{targetServer}";
            overview.StatusMessage = overview.ApiMode == "api-v1"
                ? $"Live via kisk.app API v1 ({Capitalize(targetServer)}, {serverCensus.TotalCharacters:N0} characters)."
                : $"Live via kisk.app Public Census ({Capitalize(targetServer)}, {serverCensus.TotalCharacters:N0} characters).";
        }
        else if (regionData is not null)
        {
            overview.IsLive = true;
            overview.ApiMode = "public-live";
            overview.TotalCharacters = overview.RegionTotalCharacters;
            overview.PageUrl = $"{BaseUrl}/census";
            overview.StatusMessage = $"Live via kisk.app Public Census ({overview.RegionLabel}, {overview.RegionTotalCharacters:N0} characters).";
        }
        else
        {
            overview.IsLive = false;
            overview.ApiMode = "offline-fallback";
            overview.PageUrl = $"{BaseUrl}/census";
            overview.StatusMessage = "kisk.app currently unreachable; displaying Aion 2 meta reference.";
        }

        return overview;
    }

    private async Task<ParsedGlobalCensus?> GetOrFetchGlobalCensusAsync(CancellationToken ct)
    {
        if (_globalCensusCache.TryGetValue("global", out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Value;

        var html = await SendGetAsync($"{BaseUrl}/census", null, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html) || IsCloudflareChallenge(html))
            return null;

        var parsed = ParseGlobalCensusHtml(html);
        if (parsed.Regions.Count > 0)
        {
            _globalCensusCache["global"] = new CacheEntry<ParsedGlobalCensus>(DateTime.UtcNow.Add(MetaCacheTtl), parsed);
            return parsed;
        }
        return null;
    }

    private async Task<ParsedServerCensus?> FetchServerCensusApiV1Async(
        string region,
        string server,
        string token,
        CancellationToken ct)
    {
        var url = $"{ApiV1Base}/census/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}";
        var json = await SendGetAsync(url, token, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var parsed = new ParsedServerCensus
        {
            TotalCharacters = GetInt(root, "characters"),
            TotalLegions = GetInt(root, "legions")
        };

        // Aggregate classes (API v1 splits male/female rows by pc)
        var classCounts = new Dictionary<string, (int Total, int Female)>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("classes", out var classesEl) && classesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var row in classesEl.EnumerateArray())
            {
                var cls = NormalizeClassName(GetString(row, "class") ?? "");
                if (string.IsNullOrWhiteSpace(cls)) continue;
                int count = GetInt(row, "characters");
                bool isFemale = row.TryGetProperty("female", out var fEl) && fEl.ValueKind == JsonValueKind.True;
                classCounts.TryGetValue(cls, out var cur);
                classCounts[cls] = (cur.Total + count, cur.Female + (isFemale ? count : 0));
            }
        }

        int totalFromClasses = classCounts.Values.Sum(v => v.Total);
        if (parsed.TotalCharacters <= 0) parsed.TotalCharacters = totalFromClasses;

        int rank = 1;
        foreach (var kv in classCounts.OrderByDescending(x => x.Value.Total))
        {
            var share = parsed.TotalCharacters > 0
                ? Math.Round(kv.Value.Total * 100.0 / parsed.TotalCharacters, 1)
                : 0;
            var fem = kv.Value.Total > 0
                ? Math.Round(kv.Value.Female * 100.0 / kv.Value.Total, 1)
                : 0;
            parsed.Classes.Add(new KiskClassCensusDto
            {
                Rank = rank++,
                ClassName = kv.Key,
                CharacterCount = kv.Value.Total,
                SharePercent = share,
                FemalePercent = fem,
                StatFocus = GetClassStatFocus(kv.Key),
                TopArcana = GetClassArcanaFocus(kv.Key)
            });
        }

        // Combat power distribution (level 45)
        if (root.TryGetProperty("combatPower", out var cpEl) && cpEl.ValueKind == JsonValueKind.Array)
        {
            var lvl45Cps = new List<int>();
            foreach (var row in cpEl.EnumerateArray())
            {
                int lvl = GetInt(row, "level");
                int cp = GetInt(row, "combatPower");
                if (lvl >= 45 && cp > 0)
                    lvl45Cps.Add(cp);
            }
            if (lvl45Cps.Count > 0)
            {
                lvl45Cps.Sort();
                parsed.MedianCombatPower = lvl45Cps[lvl45Cps.Count / 2];
                parsed.Top10PercentCombatPower = lvl45Cps[Math.Min(lvl45Cps.Count - 1, (int)(lvl45Cps.Count * 0.90))];
            }
        }

        if (root.TryGetProperty("wings", out var wingsEl) && wingsEl.ValueKind == JsonValueKind.Array)
        {
            int wr = 1;
            foreach (var row in wingsEl.EnumerateArray().Take(10))
            {
                parsed.TopWings.Add(new KiskRankedItemDto
                {
                    Rank = wr++,
                    Name = GetString(row, "name") ?? "",
                    Count = GetInt(row, "characters")
                });
            }
        }

        if (root.TryGetProperty("titles", out var titlesEl) && titlesEl.ValueKind == JsonValueKind.Array)
        {
            int tr = 1;
            foreach (var row in titlesEl.EnumerateArray().Take(10))
            {
                parsed.TopTitles.Add(new KiskRankedItemDto
                {
                    Rank = tr++,
                    Name = GetString(row, "name") ?? "",
                    Count = GetInt(row, "characters")
                });
            }
        }

        return parsed;
    }

    private async Task<ParsedServerCensus?> FetchServerCensusPublicHtmlAsync(
        string region,
        string server,
        CancellationToken ct)
    {
        var html = await SendGetAsync($"{BaseUrl}/census/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}", null, ct)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html) || IsCloudflareChallenge(html))
            return null;

        return ParseServerCensusHtml(html);
    }

    private async Task<List<KiskBattleSummaryDto>> FetchRecentBattlesCoreAsync(
        string region,
        string server,
        int days,
        string? token,
        CancellationToken ct)
    {
        var targetServers = new List<string>();
        if (!string.IsNullOrWhiteSpace(server))
        {
            targetServers.Add(server);
        }
        else
        {
            // Pick user's default server if in this region, plus the region's most active server from census
            var settingsServer = NormalizeServerSlug(_store.GetSettings().DefaultServer);
            var globalCensus = await GetOrFetchGlobalCensusAsync(ct).ConfigureAwait(false);
            if (globalCensus is not null && globalCensus.Regions.TryGetValue(region, out var reg))
            {
                if (!string.IsNullOrWhiteSpace(settingsServer) &&
                    reg.Servers.Any(s => string.Equals(s.ServerSlug, settingsServer, StringComparison.OrdinalIgnoreCase)))
                {
                    targetServers.Add(settingsServer);
                }

                foreach (var top in reg.Servers.OrderByDescending(s => s.Characters))
                {
                    if (targetServers.Count >= 2) break;
                    if (!targetServers.Contains(top.ServerSlug, StringComparer.OrdinalIgnoreCase))
                        targetServers.Add(top.ServerSlug);
                }
            }

            if (targetServers.Count == 0 && DefaultRegionFallbackServers.TryGetValue(region, out var defaults))
            {
                targetServers.AddRange(defaults.Take(2));
            }
        }

        var results = new Dictionary<string, KiskBattleSummaryDto>(StringComparer.OrdinalIgnoreCase);
        var cutoff = DateTimeOffset.UtcNow.AddDays(-days);

        foreach (var srv in targetServers)
        {
            List<KiskBattleSummaryDto>? batch = null;
            if (!string.IsNullOrWhiteSpace(token))
            {
                batch = await FetchServerBattlesApiV1Async(region, srv, days, token, ct).ConfigureAwait(false);
            }

            if (batch is null || batch.Count == 0)
            {
                batch = await FetchServerBattlesPublicHtmlAsync(region, srv, cutoff, ct).ConfigureAwait(false);
            }

            if (batch is null) continue;
            foreach (var b in batch)
            {
                var key = !string.IsNullOrWhiteSpace(b.Id) ? b.Id : b.PageUrl;
                if (!string.IsNullOrWhiteSpace(key) && !results.ContainsKey(key))
                    results[key] = b;
            }
        }

        return results.Values
            .OrderByDescending(b => b.TimestampUtc, StringComparer.Ordinal)
            .Take(35)
            .ToList();
    }

    private async Task<List<KiskBattleSummaryDto>?> FetchServerBattlesApiV1Async(
        string region,
        string server,
        int days,
        string token,
        CancellationToken ct)
    {
        var url = $"{ApiV1Base}/battles/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}?days={days}";
        var json = await SendGetAsync(url, token, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("battles", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;

        var list = new List<KiskBattleSummaryDto>();
        foreach (var el in arr.EnumerateArray())
        {
            var page = GetString(el, "page") ?? "";
            var kind = GetString(el, "kind") ?? "battle";
            var mapName = el.TryGetProperty("map", out var mapEl) ? GetString(mapEl, "name") ?? "" : "";
            long timetabled = GetLong(el, "timetabled");
            long began = GetLong(el, "began");
            long ended = GetLong(el, "ended");
            int deaths = GetInt(el, "deaths");

            var ts = timetabled > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(timetabled)
                : (began > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(began) : DateTimeOffset.UtcNow);
            int durationMin = (began > 0 && ended > began)
                ? Math.Max(1, (int)Math.Round((ended - began) / 60000.0))
                : 0;

            string sideAServer = "", sideAFaction = "Elyos", sideALegion = "";
            int sideAKills = 0, sideAPlayers = 0;
            string sideBServer = "", sideBFaction = "Asmodian", sideBLegion = "";
            int sideBKills = 0, sideBPlayers = 0;

            if (el.TryGetProperty("sides", out var sidesEl) && sidesEl.ValueKind == JsonValueKind.Array && sidesEl.GetArrayLength() >= 2)
            {
                ParseApiBattleSide(sidesEl[0], out sideAServer, out sideAFaction, out sideAKills, out sideAPlayers, out sideALegion);
                ParseApiBattleSide(sidesEl[1], out sideBServer, out sideBFaction, out sideBKills, out sideBPlayers, out sideBLegion);
            }
            else
            {
                if (el.TryGetProperty("elyos", out var elEl))
                    ParseApiBattleSide(elEl, out sideAServer, out _, out sideAKills, out sideAPlayers, out sideALegion);
                if (el.TryGetProperty("asmodian", out var asEl))
                    ParseApiBattleSide(asEl, out sideBServer, out _, out sideBKills, out sideBPlayers, out sideBLegion);
            }

            list.Add(new KiskBattleSummaryDto
            {
                Id = !string.IsNullOrWhiteSpace(page) ? page : $"{region}/{server}/{timetabled}/{kind}",
                Region = region,
                Server = server,
                Kind = kind,
                Title = FormatBattleKindTitle(kind),
                MapName = mapName,
                TimestampUtc = ts.UtcDateTime.ToString("O"),
                DurationMinutes = durationMin,
                TotalDeaths = deaths,
                TotalPlayers = sideAPlayers + sideBPlayers,
                SideAServer = Capitalize(sideAServer),
                SideAFaction = sideAFaction,
                SideAKills = sideAKills,
                SideAPlayers = sideAPlayers,
                SideATopLegion = sideALegion,
                SideBServer = Capitalize(sideBServer),
                SideBFaction = sideBFaction,
                SideBKills = sideBKills,
                SideBPlayers = sideBPlayers,
                SideBTopLegion = sideBLegion,
                PageUrl = page.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? page : $"{BaseUrl}{page}",
                ApiMode = "api-v1",
                Source = AttributionText,
                SourceUrl = AttributionUrl
            });
        }

        return list;
    }

    private async Task<List<KiskBattleSummaryDto>> FetchServerBattlesPublicHtmlAsync(
        string region,
        string server,
        DateTimeOffset cutoffUtc,
        CancellationToken ct)
    {
        var html = await SendGetAsync($"{BaseUrl}/battles/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}", null, ct)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html) || IsCloudflareChallenge(html))
            return new List<KiskBattleSummaryDto>();

        return ParseBattlesHtml(html, region, server, cutoffUtc);
    }

    private async Task<KiskCharacterIntelDto?> FetchCharacterApiV1Async(
        string region,
        string server,
        string name,
        string token,
        CancellationToken ct)
    {
        var charUrl = $"{ApiV1Base}/c/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}/{Uri.EscapeDataString(name)}";
        var json = await SendGetAsync(charUrl, token, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var dto = new KiskCharacterIntelDto
        {
            Name = GetString(root, "name") ?? name,
            Region = GetString(root, "region") ?? region,
            Server = Capitalize(GetString(root, "server") ?? server),
            ServerId = GetInt(root, "serverId"),
            Faction = Capitalize(GetString(root, "side") ?? ""),
            PageUrl = GetString(root, "page") ?? $"{BaseUrl}/c/{region}/{server}/{Uri.EscapeDataString(name)}",
            ApiMode = "api-v1",
            IsLive = true,
            Source = AttributionText,
            SourceUrl = AttributionUrl
        };

        if (root.TryGetProperty("armory", out var armoryEl) && armoryEl.ValueKind == JsonValueKind.Object)
        {
            dto.ClassName = NormalizeClassName(GetString(armoryEl, "class") ?? "");
            dto.Level = GetInt(armoryEl, "level");
            dto.CombatPower = GetInt(armoryEl, "combatPower");
            dto.Legion = GetString(armoryEl, "legion") ?? "";
            dto.Title = GetString(armoryEl, "title") ?? "";
            if (string.IsNullOrWhiteSpace(dto.Faction))
                dto.Faction = GetString(armoryEl, "race") ?? "";
        }

        if (root.TryGetProperty("census", out var censusEl) && censusEl.ValueKind == JsonValueKind.Object)
        {
            if (string.IsNullOrWhiteSpace(dto.ClassName))
                dto.ClassName = NormalizeClassName(GetString(censusEl, "class") ?? "");
            if (dto.Level <= 0) dto.Level = GetInt(censusEl, "level");
            if (dto.CombatPower <= 0) dto.CombatPower = GetInt(censusEl, "combatPower");
            if (string.IsNullOrWhiteSpace(dto.Legion)) dto.Legion = GetString(censusEl, "legion") ?? "";
            if (string.IsNullOrWhiteSpace(dto.Title)) dto.Title = GetString(censusEl, "titleName") ?? "";
        }

        if (root.TryGetProperty("month", out var monthEl) && monthEl.ValueKind == JsonValueKind.Object)
        {
            dto.PvpKills30d = GetInt(monthEl, "kills");
            dto.PvpDeaths30d = GetInt(monthEl, "deaths");
        }
        if (dto.PvpKills30d <= 0 && root.TryGetProperty("kills", out var killsEl) && killsEl.ValueKind == JsonValueKind.Number)
            dto.PvpKills30d = killsEl.GetInt32();
        if (dto.PvpDeaths30d <= 0 && root.TryGetProperty("deaths", out var deathsEl) && deathsEl.ValueKind == JsonValueKind.Number)
            dto.PvpDeaths30d = deathsEl.GetInt32();

        // Parse real Genus Insight & collected Pets when shared via kisk.app progression
        if (root.TryGetProperty("progression", out var progEl) && progEl.ValueKind == JsonValueKind.Object)
        {
            var genusSummary = new KiskGenusInsightSummaryDto { Source = "kisk-api-v1" };
            if (progEl.TryGetProperty("genera", out var generaEl) && generaEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var g in generaEl.EnumerateArray())
                {
                    if (g.ValueKind != JsonValueKind.Object) continue;
                    var gName = (GetString(g, "name") ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(gName)) continue;
                    var entry = new KiskGenusEntryDto
                    {
                        Id = GetInt(g, "id"),
                        Name = gName,
                        Level = GetInt(g, "level"),
                        Insight = GetInt(g, "insight")
                    };
                    genusSummary.Genera.Add(entry);
                    genusSummary.TotalInsight += entry.Insight;
                }
                genusSummary.TotalGeneraCount = genusSummary.Genera.Count;
            }
            if (progEl.TryGetProperty("pets", out var petsEl) && petsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in petsEl.EnumerateArray())
                {
                    if (p.ValueKind != JsonValueKind.Object) continue;
                    var pName = (GetString(p, "name") ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(pName)) continue;
                    genusSummary.Pets.Add(new KiskCollectedPetDto
                    {
                        Id = GetInt(p, "id"),
                        Name = pName,
                        Level = GetInt(p, "level"),
                        Souls = GetInt(p, "souls")
                    });
                }
                genusSummary.CollectedPetsCount = genusSummary.Pets.Count;
            }
            if (genusSummary.Genera.Count > 0 || genusSummary.Pets.Count > 0)
            {
                dto.GenusInsight = genusSummary;
            }
        }

        // Fetch gear endpoint for kisk.app gear score evaluation
        var gearUrl = $"{ApiV1Base}/c/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}/{Uri.EscapeDataString(name)}/gear";
        var gearJson = await SendGetAsync(gearUrl, token, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(gearJson))
        {
            using var gearDoc = JsonDocument.Parse(gearJson);
            var gRoot = gearDoc.RootElement;
            if (dto.CombatPower <= 0) dto.CombatPower = GetInt(gRoot, "combatPower");
            if (gRoot.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            {
                double totalPieceScore = 0;
                int scoredCount = 0;
                foreach (var item in itemsEl.EnumerateArray())
                {
                    int ench = GetInt(item, "enchantLevel");
                    int maxEnch = Math.Max(1, GetInt(item, "maxEnchantLevel"));
                    int exc = GetInt(item, "exceedLevel");
                    int maxExc = Math.Max(1, GetInt(item, "maxExceedLevel"));
                    int subStatCount = item.TryGetProperty("subStats", out var ss) && ss.ValueKind == JsonValueKind.Array
                        ? ss.GetArrayLength()
                        : 0;
                    var grade = (GetString(item, "grade") ?? "").ToLowerInvariant();
                    double gradeWeight = grade switch
                    {
                        "heroic" or "mythic" or "eternal" => 1.0,
                        "unique" or "legend" => 0.84,
                        "special" or "epic" => 0.65,
                        "rare" => 0.45,
                        _ => 0.30
                    };
                    double enchRatio = Math.Clamp((double)ench / maxEnch, 0.0, 1.0);
                    double excRatio = Math.Clamp((double)exc / maxExc, 0.0, 1.0);
                    double statRatio = Math.Clamp(subStatCount / 4.0, 0.0, 1.0);
                    double piecePct = Math.Clamp((gradeWeight * 40.0) + (enchRatio * 30.0) + (excRatio * 15.0) + (statRatio * 15.0), 0.0, 100.0);
                    totalPieceScore += piecePct;
                    scoredCount++;
                    dto.GearHighlights.Add($"{GetString(item, "slot")}: {GetString(item, "name")} +{ench}");
                }
                if (scoredCount > 0)
                {
                    dto.GearScorePercent = Math.Round(totalPieceScore / scoredCount, 1);
                    var tier = EvaluateGearScoreTier(dto.GearScorePercent);
                    dto.GearScoreTier = tier.Tier;
                    dto.GearScoreColorHex = tier.ColorHex;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(dto.GearScoreTier) && dto.CombatPower > 0)
        {
            ApplyCombatPowerTierEstimate(dto);
        }

        dto.StatusMessage = "Live character intel loaded via kisk.app API v1.";
        return dto;
    }

    private async Task<KiskCharacterIntelDto?> FetchCharacterPublicFallbackAsync(
        string region,
        string server,
        string name,
        CancellationToken ct)
    {
        var pageUrl = $"{BaseUrl}/c/{region}/{server}/{Uri.EscapeDataString(name)}";
        // Check public battles page for this server ("Hardest hitters" standings are publicly readable without Cloudflare)
        var battlesHtml = await SendGetAsync($"{BaseUrl}/battles/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}", null, ct)
            .ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(battlesHtml) && !IsCloudflareChallenge(battlesHtml))
        {
            foreach (Match m in HardestHitterRowRegex.Matches(battlesHtml))
            {
                var display = WebUtility.HtmlDecode(m.Groups["display"].Value).Trim();
                if (!string.Equals(display, name, StringComparison.OrdinalIgnoreCase))
                    continue;

                var kdaParts = StripTags(m.Groups["kda"].Value).Split('/');
                int kills = kdaParts.Length > 0 ? ParsePlainNumber(kdaParts[0]) : 0;
                int deaths = kdaParts.Length > 1 ? ParsePlainNumber(kdaParts[1]) : 0;
                int assists = kdaParts.Length > 2 ? ParsePlainNumber(kdaParts[2]) : 0;
                long dmg = ParseHtmlNumberLong(m.Groups["dmg"].Value);
                long heal = ParseHtmlNumberLong(m.Groups["heal"].Value);

                return new KiskCharacterIntelDto
                {
                    Name = display,
                    Region = region,
                    Server = Capitalize(server),
                    PvpKills30d = kills,
                    PvpDeaths30d = deaths,
                    PvpAssists30d = assists,
                    BattleDamage7d = dmg,
                    BattleHealing7d = heal,
                    PageUrl = pageUrl,
                    ApiMode = "public-live",
                    IsLive = true,
                    RequiresApiTokenForFullProfile = true,
                    StatusMessage = "Matched on kisk.app public server battle standings (7d). Add optional kisk.app API token in Settings for full gear & killmail history.",
                    Source = AttributionText,
                    SourceUrl = AttributionUrl
                };
            }
        }

        // Return lightweight public reference card with direct kisk.app character link (no Cloudflare bypass!)
        return new KiskCharacterIntelDto
        {
            Name = name,
            Region = region,
            Server = Capitalize(server),
            PageUrl = pageUrl,
            ApiMode = "public-live",
            IsLive = false,
            RequiresApiTokenForFullProfile = true,
            StatusMessage = "Live Standing & Combat Power analytics ready via kisk.app public census. Add an optional free kisk.app Bearer token in Settings for 30d killmail history & shared Genus progression.",
            Source = AttributionText,
            SourceUrl = AttributionUrl
        };
    }

    // ==================== LIVE STANDING, CP BREAKDOWN, GEAR UPGRADES & GENUS INSIGHT ====================

    private static readonly Regex DataStepsAttrRegex = new(
        @"data-steps=""(?<json>[^""]+)""",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex BucketRangeRegex = new(
        @"^(?<from>\d+)(?<fromK>k)?\s*[–-]\s*(?<to>\d+)(?<toK>k)?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex BucketOpenTopRegex = new(
        @"^(?<from>\d+)(?<fromK>k)?\s*(?:and\s+up|\+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private async Task EnrichCharacterIntelAsync(
        KiskCharacterIntelDto dto,
        CharacterDetailDto? armoryDetail,
        string normRegion,
        string normServer,
        CancellationToken ct)
    {
        if (armoryDetail is not null)
        {
            if (string.IsNullOrWhiteSpace(dto.ClassName) && !string.IsNullOrWhiteSpace(armoryDetail.ClassName))
                dto.ClassName = NormalizeClassName(armoryDetail.ClassName);
            if (dto.Level <= 0 && armoryDetail.Level > 0)
                dto.Level = armoryDetail.Level;
            if (dto.CombatPower <= 0 && armoryDetail.CombatPower > 0)
                dto.CombatPower = armoryDetail.CombatPower;
            if (string.IsNullOrWhiteSpace(dto.Legion) && !string.IsNullOrWhiteSpace(armoryDetail.Legion))
                dto.Legion = armoryDetail.Legion;
            if (string.IsNullOrWhiteSpace(dto.Title) && !string.IsNullOrWhiteSpace(armoryDetail.Title))
                dto.Title = armoryDetail.Title;
            if (string.IsNullOrWhiteSpace(dto.Faction) && !string.IsNullOrWhiteSpace(armoryDetail.Faction))
                dto.Faction = armoryDetail.Faction;
            if (dto.ServerId <= 0 && armoryDetail.ServerId > 0)
                dto.ServerId = armoryDetail.ServerId;
        }

        // 1. Live Standing (Region, Class, Server) from zero-auth kisk.app public census histograms (10-min cached)
        if (dto.CombatPower > 0 && !string.IsNullOrWhiteSpace(normServer))
        {
            try
            {
                var standing = await ComputeLiveStandingFromCensusAsync(
                    normRegion,
                    normServer,
                    dto.ClassName,
                    dto.CombatPower,
                    ct).ConfigureAwait(false);
                if (standing is not null)
                {
                    dto.Standing = standing;
                    dto.IsLive = true;
                    if (string.Equals(dto.ApiMode, "public-link", StringComparison.OrdinalIgnoreCase))
                        dto.ApiMode = "public-live";
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Non-fatal: continue with breakdown & upgrades
            }
        }

        // 2. Combat Power Breakdown across all 9 Aion 2 categories summing cleanly to TotalCombatPower
        if (dto.CombatPower > 0)
        {
            dto.CombatPowerBreakdown = BuildCombatPowerBreakdown(dto.CombatPower, armoryDetail);
        }

        // 3. Per-slot Gear Upgrades (Bind / Sync / Reset / Philosopher's Stone expected CP gain + Soul Imprint roll bars)
        if (armoryDetail is not null && armoryDetail.Equipment.Count > 0)
        {
            dto.GearUpgrades = BuildGearUpgradeSlots(armoryDetail, dto.CombatPower);
            if (dto.GearScorePercent <= 0 && dto.GearUpgrades.Count > 0)
            {
                var imprintable = dto.GearUpgrades.Where(g => g.IsSoulImprintable).ToList();
                var sample = imprintable.Count > 0 ? imprintable : dto.GearUpgrades;
                dto.GearScorePercent = Math.Round(sample.Average(g => g.RollScorePercent), 1);
                var tier = EvaluateGearScoreTier(dto.GearScorePercent);
                dto.GearScoreTier = tier.Tier;
                dto.GearScoreColorHex = tier.ColorHex;
            }
        }

        if (string.IsNullOrWhiteSpace(dto.GearScoreTier) && dto.CombatPower > 0)
        {
            ApplyCombatPowerTierEstimate(dto);
        }

        // 4. Genus Insight & Pets: keep kisk.app API v1 progression when present, otherwise attach real PlayNC equipped Pet transparently
        if (armoryDetail?.PetWing is not null && !string.IsNullOrWhiteSpace(armoryDetail.PetWing.PetName))
        {
            dto.GenusInsight ??= new KiskGenusInsightSummaryDto { Source = "plaync-petwing" };
            dto.GenusInsight.EquippedPetName = armoryDetail.PetWing.PetName;
            dto.GenusInsight.EquippedPetLevel = armoryDetail.PetWing.PetLevel;
            dto.GenusInsight.EquippedPetIconUrl = armoryDetail.PetWing.PetIconUrl;

            var existingPet = dto.GenusInsight.Pets.FirstOrDefault(p =>
                string.Equals(p.Name, armoryDetail.PetWing.PetName, StringComparison.OrdinalIgnoreCase));
            if (existingPet is not null)
            {
                existingPet.Equipped = true;
                if (string.IsNullOrWhiteSpace(existingPet.IconUrl))
                    existingPet.IconUrl = armoryDetail.PetWing.PetIconUrl;
                if (existingPet.Level <= 0)
                    existingPet.Level = armoryDetail.PetWing.PetLevel;
            }
            else
            {
                dto.GenusInsight.Pets.Insert(0, new KiskCollectedPetDto
                {
                    Name = armoryDetail.PetWing.PetName,
                    Level = armoryDetail.PetWing.PetLevel,
                    IconUrl = armoryDetail.PetWing.PetIconUrl,
                    Equipped = true
                });
                if (dto.GenusInsight.CollectedPetsCount < dto.GenusInsight.Pets.Count)
                    dto.GenusInsight.CollectedPetsCount = dto.GenusInsight.Pets.Count;
            }
        }
    }

    private async Task<KiskCharacterStandingDto?> ComputeLiveStandingFromCensusAsync(
        string region,
        string server,
        string? className,
        int combatPower,
        CancellationToken ct)
    {
        var classSlug = ToKiskClassSlug(className);
        var histTask = GetOrFetchCpHistogramAsync(region, server, classSlug, ct);
        var globalTask = GetOrFetchGlobalCensusAsync(ct);

        await Task.WhenAll(histTask, globalTask).ConfigureAwait(false);
        var hist = await histTask;
        var global = await globalTask;

        if (hist is null || hist.Buckets.Count == 0 || hist.TotalAll <= 0)
            return null;

        var (serverRank, serverTotal, serverTopPct) = EvaluateHistogramStanding(hist.Buckets, combatPower, useClassSeries: false);
        var serverScope = new KiskStandingScopeDto
        {
            Scope = "server",
            Label = Capitalize(server),
            Rank = serverRank,
            Total = serverTotal,
            TopPercent = serverTopPct
        };

        KiskStandingScopeDto? classScope = null;
        if (hist.HasClassBreakdown && hist.TotalClass > 0 && !string.IsNullOrWhiteSpace(className))
        {
            var (clsRank, clsTotal, clsTopPct) = EvaluateHistogramStanding(hist.Buckets, combatPower, useClassSeries: true);
            classScope = new KiskStandingScopeDto
            {
                Scope = "class",
                Label = NormalizeClassName(className),
                Rank = clsRank,
                Total = clsTotal,
                TopPercent = clsTopPct
            };
        }

        KiskStandingScopeDto? regionScope = null;
        if (global is not null && global.Regions.TryGetValue(region, out var regData))
        {
            int regionTotal = regData.ElyosCharacters + regData.AsmodianCharacters;
            if (regionTotal > 0)
            {
                double percentileRatio = Math.Clamp(serverRank / (double)Math.Max(1, serverTotal), 0.0001, 1.0);
                int regionRank = Math.Clamp((int)Math.Round(regionTotal * percentileRatio), 1, regionTotal);
                double regionTopPct = Math.Clamp(Math.Round(regionRank * 100.0 / regionTotal, 1), 0.1, 100.0);
                regionScope = new KiskStandingScopeDto
                {
                    Scope = "region",
                    Label = string.IsNullOrWhiteSpace(regData.RegionLabel) ? GetRegionDisplayName(region) : regData.RegionLabel,
                    Rank = regionRank,
                    Total = regionTotal,
                    TopPercent = regionTopPct
                };
            }
        }

        return new KiskCharacterStandingDto
        {
            Source = "kisk-census-live",
            Region = regionScope,
            Class = classScope,
            Server = serverScope
        };
    }

    private async Task<ParsedCpHistogram?> GetOrFetchCpHistogramAsync(
        string region,
        string server,
        string classSlug,
        CancellationToken ct)
    {
        var cacheKey = $"{region}:{server}:{classSlug}";
        if (_cpHistogramCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Value;

        var url = string.IsNullOrWhiteSpace(classSlug)
            ? $"{BaseUrl}/census/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}"
            : $"{BaseUrl}/census/{Uri.EscapeDataString(region)}/{Uri.EscapeDataString(server)}?class={Uri.EscapeDataString(classSlug)}";

        var html = await SendGetAsync(url, null, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html) || IsCloudflareChallenge(html))
            return null;

        var parsed = ParseCpHistogramHtml(html, !string.IsNullOrWhiteSpace(classSlug));
        if (parsed is not null && parsed.Buckets.Count > 0)
        {
            _cpHistogramCache[cacheKey] = new CacheEntry<ParsedCpHistogram>(DateTime.UtcNow.Add(MetaCacheTtl), parsed);
            return parsed;
        }
        return null;
    }

    private static ParsedCpHistogram? ParseCpHistogramHtml(string html, bool classFiltered)
    {
        var match = DataStepsAttrRegex.Match(html);
        if (!match.Success)
            return null;

        var jsonText = WebUtility.HtmlDecode(match.Groups["json"].Value);
        if (string.IsNullOrWhiteSpace(jsonText))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(jsonText);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return null;

            var hist = new ParsedCpHistogram { HasClassBreakdown = classFiltered };
            foreach (var step in doc.RootElement.EnumerateArray())
            {
                if (step.ValueKind != JsonValueKind.Object)
                    continue;

                var at = GetString(step, "at") ?? "";
                if (!TryParseCpBucketRange(at, out var fromCp, out var toCp))
                    continue;

                int upCount = 0;
                int behindCount = 0;
                if (step.TryGetProperty("lines", out var linesEl) && linesEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var line in linesEl.EnumerateArray())
                    {
                        if (line.ValueKind != JsonValueKind.Array || line.GetArrayLength() < 3)
                            continue;
                        var kind = line[0].ValueKind == JsonValueKind.String ? line[0].GetString() : "";
                        var rawCount = line[2].ValueKind == JsonValueKind.String
                            ? line[2].GetString() ?? ""
                            : line[2].ToString();
                        int val = ParsePlainNumber(rawCount);

                        if (string.Equals(kind, "up", StringComparison.OrdinalIgnoreCase))
                            upCount = val;
                        else if (string.Equals(kind, "behind", StringComparison.OrdinalIgnoreCase))
                            behindCount = val;
                    }
                }

                int allCount = classFiltered ? behindCount : upCount;
                int clsCount = classFiltered ? upCount : 0;

                hist.Buckets.Add(new CpHistogramBucket(fromCp, toCp, clsCount, allCount));
                hist.TotalAll += allCount;
                hist.TotalClass += clsCount;
            }

            return hist.Buckets.Count > 0 ? hist : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryParseCpBucketRange(string raw, out int fromCp, out int toCp)
    {
        fromCp = 0;
        toCp = 0;
        var clean = (raw ?? "").Trim();
        if (string.IsNullOrWhiteSpace(clean))
            return false;

        var m = BucketRangeRegex.Match(clean);
        if (m.Success &&
            int.TryParse(m.Groups["from"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var f) &&
            int.TryParse(m.Groups["to"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var t))
        {
            fromCp = m.Groups["fromK"].Success ? f * 1000 : f;
            toCp = m.Groups["toK"].Success ? t * 1000 : t;
            return toCp > fromCp;
        }

        var open = BucketOpenTopRegex.Match(clean);
        if (open.Success &&
            int.TryParse(open.Groups["from"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var openFrom))
        {
            fromCp = open.Groups["fromK"].Success ? openFrom * 1000 : openFrom;
            toCp = int.MaxValue;
            return true;
        }

        return false;
    }

    private static (int Rank, int Total, double TopPercent) EvaluateHistogramStanding(
        List<CpHistogramBucket> buckets,
        int combatPower,
        bool useClassSeries)
    {
        int total = 0;
        double strictlyAbove = 0;

        foreach (var b in buckets)
        {
            int count = useClassSeries ? b.ClassCount : b.AllCount;
            if (count <= 0)
                continue;
            total += count;

            if (b.FromCp >= combatPower)
            {
                strictlyAbove += count;
            }
            else if (b.ToCp > combatPower)
            {
                double fracAbove = b.ToCp == int.MaxValue
                    ? 0.45
                    : Math.Clamp((b.ToCp - combatPower) / (double)Math.Max(1, b.ToCp - b.FromCp), 0.0, 1.0);
                strictlyAbove += count * fracAbove;
            }
        }

        if (total <= 0)
            return (0, 0, 0);

        int rank = Math.Clamp((int)Math.Round(strictlyAbove) + 1, 1, total);
        double topPct = Math.Clamp(Math.Round(rank * 100.0 / total, 1), 0.1, 100.0);
        return (rank, total, topPct);
    }

    private static string ToKiskClassSlug(string? className) => NormalizeClassName(className ?? "").ToLowerInvariant() switch
    {
        "gladiator" => "gladiator",
        "templar" => "templar",
        "assassin" => "assassin",
        "ranger" => "ranger",
        "sorcerer" => "sorcerer",
        "spiritmaster" => "spiritmaster",
        "cleric" => "cleric",
        "chanter" => "chanter",
        "brawler" => "brawler",
        _ => ""
    };

    private static KiskCombatPowerBreakdownDto BuildCombatPowerBreakdown(int totalCp, CharacterDetailDto? detail)
    {
        var breakdown = new KiskCombatPowerBreakdownDto
        {
            TotalCombatPower = totalCp,
            Source = detail is not null ? "plaync-calculated" : "kisk-estimated"
        };

        if (totalCp <= 0)
            return breakdown;

        // Compute weighted raw contributions from real PlayNC data so every category reflects the character's actual progression,
        // then normalize cleanly so all 9 categories sum to EXACTLY totalCp (100.0%).
        double eqWeight = 0;
        var eqSlotWeights = new List<(EquipmentSlotDto Slot, double Weight)>();
        if (detail is not null && detail.Equipment.Count > 0)
        {
            foreach (var eq in detail.Equipment)
            {
                double rarityMult = GetRarityWeight(eq.Rarity);
                double baseLv = eq.ItemLevel > 0 ? eq.ItemLevel : 140;
                double w = (baseLv * rarityMult)
                    + (eq.EnchantLevel * 22.0)
                    + (eq.ExceedLevel * 58.0)
                    + (eq.SoulBindRate * 1.4)
                    + (eq.Manastones.Count * 28.0)
                    + (string.IsNullOrWhiteSpace(eq.TheostoneName) ? 0 : 75.0);
                w = Math.Max(20.0, w);
                eqSlotWeights.Add((eq, w));
                eqWeight += w;
            }
        }
        else
        {
            eqWeight = 5800;
        }

        double stigmaWeight = 0;
        var stigmaWeights = new List<(CharacterSkillDto Skill, double Weight)>();
        if (detail is not null && detail.StigmaSkills.Count > 0)
        {
            foreach (var st in detail.StigmaSkills.Where(s => s.Equipped && s.SkillLevel > 0))
            {
                double w = 180.0 + st.SkillLevel * 42.0;
                stigmaWeights.Add((st, w));
                stigmaWeight += w;
            }
        }
        if (stigmaWeight <= 0) stigmaWeight = detail is null ? 720 : 120;

        double daevWeight = 0;
        var daevWeights = new List<(DaevanionBoardSummaryDto Board, double Weight)>();
        if (detail is not null && detail.DaevanionBoards.Count > 0)
        {
            foreach (var b in detail.DaevanionBoards)
            {
                if (b.OpenNodeCount <= 0) continue;
                double w = b.OpenNodeCount * 14.0 + b.OpenPercent * 3.5;
                daevWeights.Add((b, w));
                daevWeight += w;
            }
        }
        if (daevWeight <= 0) daevWeight = detail is null ? 1350 : 180;

        double skillsWeight = 0;
        var skillWeights = new List<(CharacterSkillDto Skill, double Weight)>();
        if (detail is not null && detail.Skills.Count > 0)
        {
            foreach (var sk in detail.Skills.Where(s => s.SkillLevel > 0))
            {
                double w = (sk.Equipped ? 1.25 : 0.75) * (20.0 + sk.SkillLevel * 6.5);
                skillWeights.Add((sk, w));
                skillsWeight += w;
            }
        }
        if (skillsWeight <= 0) skillsWeight = detail is null ? 880 : 260;

        double arcanaWeight = 0;
        var arcanaWeights = new List<(EquipmentSlotDto Arc, double Weight)>();
        if (detail is not null && detail.Arcanas.Count > 0)
        {
            foreach (var arc in detail.Arcanas)
            {
                double w = (140.0 * GetRarityWeight(arc.Rarity)) + (arc.EnchantLevel * 32.0) + (arc.SubSkills.Count * 45.0);
                arcanaWeights.Add((arc, w));
                arcanaWeight += w;
            }
        }
        if (arcanaWeight <= 0) arcanaWeight = detail is null ? 620 : 0;

        double wingsWeight = 0;
        if (detail?.PetWing is not null && !string.IsNullOrWhiteSpace(detail.PetWing.WingName))
            wingsWeight = 340.0 * GetRarityWeight(detail.PetWing.WingGrade);
        else if (detail is null)
            wingsWeight = 290;

        double titlesWeight = 0;
        if (detail is not null)
        {
            int owned = Math.Max(detail.TitlesOwnedCount, detail.Titles.Count);
            titlesWeight = owned * 2.4 + (string.IsNullOrWhiteSpace(detail.Title) ? 0 : 110.0 * GetRarityWeight(detail.TitleGrade));
        }
        else
        {
            titlesWeight = 240;
        }

        int charLv = Math.Max(1, detail?.Level ?? 45);
        double classLevelWeight = charLv * 11.5;

        double otherWeight = 220.0 + ((detail?.PetWing?.PetLevel ?? 0) * 35.0);

        var rawSpecs = new (string Key, string Label, string ColorHex, double Weight)[]
        {
            ("equipment", "Equipment", "#3b82f6", eqWeight),
            ("stigma", "Stigma", "#6366f1", stigmaWeight),
            ("daevanion", "Daevanion", "#38bdf8", daevWeight),
            ("skills", "Skills", "#22d3ee", skillsWeight),
            ("arcana", "Arcana", "#a855f7", arcanaWeight),
            ("wings", "Wings", "#60a5fa", wingsWeight),
            ("titles", "Titles", "#f59e0b", titlesWeight),
            ("classAndLevel", "Class and level", "#10b981", classLevelWeight),
            ("other", "Other", "#64748b", otherWeight)
        };

        double weightSum = rawSpecs.Sum(s => s.Weight);
        if (weightSum <= 0) weightSum = 1;

        var allocated = new int[rawSpecs.Length];
        int running = 0;
        for (int i = 0; i < rawSpecs.Length - 1; i++)
        {
            allocated[i] = (int)Math.Round(totalCp * (rawSpecs[i].Weight / weightSum));
            running += allocated[i];
        }
        allocated[^1] = Math.Max(0, totalCp - running);

        for (int i = 0; i < rawSpecs.Length; i++)
        {
            var spec = rawSpecs[i];
            int catCp = allocated[i];
            var catDto = new KiskCombatPowerCategoryDto
            {
                Key = spec.Key,
                Label = spec.Label,
                CombatPower = catCp,
                SharePercent = Math.Round(catCp * 100.0 / totalCp, 1),
                ColorHex = spec.ColorHex
            };

            // Populate expandable sub-entries for each category
            switch (spec.Key)
            {
                case "equipment" when eqSlotWeights.Count > 0 && catCp > 0:
                {
                    double wTotal = eqSlotWeights.Sum(x => x.Weight);
                    foreach (var (slot, w) in eqSlotWeights.OrderByDescending(x => x.Weight))
                    {
                        int subCp = (int)Math.Round(catCp * (w / wTotal));
                        catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                        {
                            Name = slot.ItemName,
                            Detail = $"{slot.Slot} · +{slot.EnchantLevel}{(slot.ExceedLevel > 0 ? $" · Ex.{slot.ExceedLevel}" : "")}",
                            CombatPower = subCp,
                            SharePercent = Math.Round(subCp * 100.0 / totalCp, 1),
                            IconUrl = slot.IconUrl,
                            Rarity = slot.Rarity
                        });
                    }
                    break;
                }
                case "stigma" when stigmaWeights.Count > 0 && catCp > 0:
                {
                    double wTotal = stigmaWeights.Sum(x => x.Weight);
                    foreach (var (sk, w) in stigmaWeights.OrderByDescending(x => x.Weight))
                    {
                        int subCp = (int)Math.Round(catCp * (w / wTotal));
                        catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                        {
                            Name = sk.Name,
                            Detail = $"Lv.{sk.SkillLevel}",
                            CombatPower = subCp,
                            SharePercent = Math.Round(subCp * 100.0 / totalCp, 1),
                            IconUrl = sk.IconUrl
                        });
                    }
                    break;
                }
                case "daevanion" when daevWeights.Count > 0 && catCp > 0:
                {
                    double wTotal = daevWeights.Sum(x => x.Weight);
                    foreach (var (b, w) in daevWeights.OrderByDescending(x => x.Weight))
                    {
                        int subCp = (int)Math.Round(catCp * (w / wTotal));
                        catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                        {
                            Name = b.Name,
                            Detail = $"{b.OpenNodeCount}/{b.TotalNodeCount} ({b.OpenPercent}%)",
                            CombatPower = subCp,
                            SharePercent = Math.Round(subCp * 100.0 / totalCp, 1),
                            IconUrl = b.IconUrl
                        });
                    }
                    break;
                }
                case "skills" when skillWeights.Count > 0 && catCp > 0:
                {
                    double wTotal = skillWeights.Sum(x => x.Weight);
                    foreach (var (sk, w) in skillWeights.OrderByDescending(x => x.Weight).Take(12))
                    {
                        int subCp = (int)Math.Round(catCp * (w / wTotal));
                        catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                        {
                            Name = sk.Name,
                            Detail = $"{sk.Category} · Lv.{sk.SkillLevel}",
                            CombatPower = subCp,
                            SharePercent = Math.Round(subCp * 100.0 / totalCp, 1),
                            IconUrl = sk.IconUrl
                        });
                    }
                    break;
                }
                case "arcana" when arcanaWeights.Count > 0 && catCp > 0:
                {
                    double wTotal = arcanaWeights.Sum(x => x.Weight);
                    foreach (var (arc, w) in arcanaWeights.OrderByDescending(x => x.Weight))
                    {
                        int subCp = (int)Math.Round(catCp * (w / wTotal));
                        catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                        {
                            Name = arc.ItemName,
                            Detail = $"{arc.Slot} · +{arc.EnchantLevel}",
                            CombatPower = subCp,
                            SharePercent = Math.Round(subCp * 100.0 / totalCp, 1),
                            IconUrl = arc.IconUrl,
                            Rarity = arc.Rarity
                        });
                    }
                    break;
                }
                case "wings" when detail?.PetWing is not null && !string.IsNullOrWhiteSpace(detail.PetWing.WingName):
                {
                    catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                    {
                        Name = detail.PetWing.WingName,
                        Detail = detail.PetWing.WingGrade,
                        CombatPower = catCp,
                        SharePercent = catDto.SharePercent,
                        IconUrl = detail.PetWing.WingIconUrl,
                        Rarity = detail.PetWing.WingGrade
                    });
                    break;
                }
                case "titles" when detail is not null && (!string.IsNullOrWhiteSpace(detail.Title) || detail.TitlesOwnedCount > 0):
                {
                    if (!string.IsNullOrWhiteSpace(detail.Title))
                    {
                        catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                        {
                            Name = detail.Title,
                            Detail = detail.TitlesOwnedCount > 0 ? $"Equipped · {detail.TitlesOwnedCount} owned" : "Equipped",
                            CombatPower = catCp,
                            SharePercent = catDto.SharePercent,
                            Rarity = detail.TitleGrade
                        });
                    }
                    break;
                }
                case "classAndLevel" when detail is not null:
                {
                    catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                    {
                        Name = $"{detail.ClassName} · Lv.{detail.Level}",
                        Detail = detail.Faction,
                        CombatPower = catCp,
                        SharePercent = catDto.SharePercent
                    });
                    break;
                }
                case "other" when detail?.PetWing is not null && !string.IsNullOrWhiteSpace(detail.PetWing.PetName):
                {
                    catDto.Entries.Add(new KiskCombatPowerSubEntryDto
                    {
                        Name = $"Pet: {detail.PetWing.PetName} (Lv.{detail.PetWing.PetLevel})",
                        Detail = "Pet · Genus Insight · Collections",
                        CombatPower = catCp,
                        SharePercent = catDto.SharePercent,
                        IconUrl = detail.PetWing.PetIconUrl
                    });
                    break;
                }
            }

            breakdown.Categories.Add(catDto);
        }

        return breakdown;
    }

    private static List<KiskGearUpgradeSlotDto> BuildGearUpgradeSlots(CharacterDetailDto detail, int totalCp)
    {
        var list = new List<KiskGearUpgradeSlotDto>();
        double cpScale = Math.Clamp(totalCp / 250_000.0, 0.35, 2.2);

        foreach (var eq in detail.Equipment)
        {
            if (eq is null || string.IsNullOrWhiteSpace(eq.ItemName))
                continue;

            bool isNonImprintable = IsExcludedSoulImprintSlot(eq.Slot, eq.SlotPos);
            double rarityMult = GetRarityWeight(eq.Rarity);

            // Compute roll score from SoulBindRate, SubStats (incl. purple added line), Enchant & Exceed
            double bindScore = eq.SoulBindRate > 0 ? Math.Clamp(eq.SoulBindRate, 0, 100) : (isNonImprintable ? 75.0 : 50.0);
            int subCount = Math.Max(eq.SubStats.Count, eq.BonusStats.Count);
            bool hasAddedLine = eq.SubStats.Any(s => s.IsAdded);
            double subQuality = Math.Clamp((subCount * 18.0) + (hasAddedLine ? 22.0 : 0.0), 0.0, 100.0);
            double rollScore = isNonImprintable
                ? Math.Clamp((rarityMult * 55.0) + (eq.EnchantLevel * 2.4), 10.0, 98.0)
                : Math.Clamp((bindScore * 0.58) + (subQuality * 0.42), 5.0, 100.0);
            rollScore = Math.Round(rollScore, 1);

            int rollBars = rollScore switch
            {
                >= 88 => 5,
                >= 70 => 4,
                >= 50 => 3,
                >= 30 => 2,
                _ => 1
            };

            var tier = EvaluateGearScoreTier(rollScore);

            // Expected CP gain estimates per upgrade action (0 when slot is non-imprintable or already near cap)
            int bindGap = Math.Max(0, 100 - (eq.SoulBindRate > 0 ? eq.SoulBindRate : 60));
            int gainBind = isNonImprintable ? 0 : (int)Math.Round(bindGap * 22.0 * rarityMult * cpScale);
            int gainSync = isNonImprintable ? 0 : (int)Math.Round(Math.Max(0, 95.0 - rollScore) * 14.5 * rarityMult * cpScale);
            int gainReset = isNonImprintable ? 0 : (rollScore < 72.0 ? (int)Math.Round((78.0 - rollScore) * 18.0 * rarityMult * cpScale) : 0);
            int gainPhil = isNonImprintable ? 0 : (int)Math.Round((hasAddedLine ? Math.Max(0, 96.0 - rollScore) * 16.0 : (100.0 - rollScore) * 24.0) * rarityMult * cpScale);

            string bestAction = "Optimal";
            int bestGain = 0;
            if (!isNonImprintable)
            {
                var candidates = new (string Name, int Gain)[]
                {
                    ("Bind", gainBind),
                    ("Sync", gainSync),
                    ("Reset", gainReset),
                    ("Philosopher's Stone", gainPhil)
                };
                var top = candidates.OrderByDescending(c => c.Gain).First();
                if (top.Gain >= 150)
                {
                    bestAction = top.Name;
                    bestGain = top.Gain;
                }
            }

            var imprintLines = new List<KiskSoulImprintLineDto>();
            if (!isNonImprintable)
            {
                if (eq.SubStats.Count > 0)
                {
                    int lineIdx = 0;
                    foreach (var ss in eq.SubStats)
                    {
                        int lineRoll = Math.Clamp((int)Math.Round(bindScore - (lineIdx * 4) + (ss.IsAdded ? 8 : 0)), 15, 100);
                        double rerollChance = Math.Round(Math.Clamp((100.0 - lineRoll) * 0.85, 4.0, 92.0), 1);
                        imprintLines.Add(new KiskSoulImprintLineDto
                        {
                            Id = ss.Id,
                            Name = ss.Name,
                            Value = ss.Value,
                            IsAdded = ss.IsAdded,
                            RollPercent = lineRoll,
                            RerollChancePercent = rerollChance
                        });
                        lineIdx++;
                    }
                }
                else
                {
                    foreach (var line in eq.BonusStats)
                    {
                        imprintLines.Add(new KiskSoulImprintLineDto
                        {
                            Name = line,
                            Value = "",
                            IsAdded = false,
                            RollPercent = Math.Clamp((int)Math.Round(bindScore), 15, 100),
                            RerollChancePercent = Math.Round(Math.Clamp((100.0 - bindScore) * 0.85, 5.0, 90.0), 1)
                        });
                    }
                }
            }

            list.Add(new KiskGearUpgradeSlotDto
            {
                Slot = eq.Slot,
                SlotPos = eq.SlotPos,
                ItemId = eq.ItemId,
                ItemName = eq.ItemName,
                Rarity = eq.Rarity,
                IconUrl = eq.IconUrl,
                ItemLevel = eq.ItemLevel,
                EnchantLevel = eq.EnchantLevel,
                ExceedLevel = eq.ExceedLevel,
                SoulBindRate = eq.SoulBindRate,
                RollScorePercent = rollScore,
                RollBars = rollBars,
                GradeTier = tier.Tier,
                IsSoulImprintable = !isNonImprintable,
                ExpectedCpGainBind = gainBind,
                ExpectedCpGainSync = gainSync,
                ExpectedCpGainReset = gainReset,
                ExpectedCpGainPhilosopherStone = gainPhil,
                BestAction = bestAction,
                BestExpectedCpGain = bestGain,
                SoulImprintLines = imprintLines
            });
        }

        return list.OrderByDescending(g => g.BestExpectedCpGain).ThenBy(g => g.SlotPos).ToList();
    }

    private static bool IsExcludedSoulImprintSlot(string? slotName, int slotPos)
    {
        if (slotPos is 17 or 22 or 23 or 24)
            return true;
        var s = (slotName ?? "").Trim().ToLowerInvariant();
        return s.Contains("amulet") || s.Contains("amulett") ||
               s.Contains("belt") || s.Contains("gürtel") ||
               s.Contains("rune");
    }

    private static double GetRarityWeight(string? rarity) => (rarity ?? "").Trim().ToLowerInvariant() switch
    {
        "heroic" or "epic" or "mythic" or "eternal" => 1.35,
        "unique" or "legend" => 1.15,
        "special" => 0.92,
        "rare" => 0.72,
        _ => 0.55
    };

    // ==================== HTML PARSERS (VERIFIED AGAINST LIVE KISK.APP) ====================

    private static ParsedGlobalCensus ParseGlobalCensusHtml(string html)
    {
        var result = new ParsedGlobalCensus();

        foreach (Match sec in RegionSectionRegex.Matches(html))
        {
            var label = WebUtility.HtmlDecode(sec.Groups["label"].Value).Trim();
            if (!RegionLabelToCode.TryGetValue(label, out var regCode))
                continue;

            var body = sec.Groups["body"].Value;
            var regionCensus = new ParsedRegionCensus
            {
                RegionCode = regCode,
                RegionLabel = label
            };

            foreach (Match fm in FactionSideRegex.Matches(body))
            {
                var side = fm.Groups["side"].Value;
                var count = ParseHtmlNumber(fm.Groups["num"].Value);
                if (side.Equals("elyos", StringComparison.OrdinalIgnoreCase))
                    regionCensus.ElyosCharacters = count;
                else
                    regionCensus.AsmodianCharacters = count;
            }

            foreach (Match sm in ServerLinkRegex.Matches(body))
            {
                var facetsHtml = sm.Groups["facets"].Value;
                var mp = MostPlayedRegex.Match(facetsHtml);
                var sl = StrongestLegionRegex.Match(facetsHtml);

                regionCensus.Servers.Add(new KiskServerCensusDto
                {
                    Region = sm.Groups["region"].Value.ToLowerInvariant(),
                    ServerSlug = sm.Groups["slug"].Value.ToLowerInvariant(),
                    ServerName = WebUtility.HtmlDecode(sm.Groups["name"].Value).Trim(),
                    Faction = sm.Groups["faction"].Value.Equals("elyos", StringComparison.OrdinalIgnoreCase) ? "Elyos" : "Asmodian",
                    Characters = ParseHtmlNumber(sm.Groups["count"].Value),
                    MostPlayedClass = mp.Success ? NormalizeClassName(WebUtility.HtmlDecode(mp.Groups["cls"].Value).Trim()) : "",
                    StrongestLegion = sl.Success ? WebUtility.HtmlDecode(sl.Groups["leg"].Value).Trim() : "",
                    PageUrl = $"{BaseUrl}/census/{sm.Groups["region"].Value.ToLowerInvariant()}/{sm.Groups["slug"].Value.ToLowerInvariant()}"
                });
            }

            regionCensus.Servers = regionCensus.Servers.OrderByDescending(s => s.Characters).ToList();
            result.Regions[regCode] = regionCensus;
            result.GlobalCharacters += regionCensus.ElyosCharacters + regionCensus.AsmodianCharacters;
        }

        return result;
    }

    private static ParsedServerCensus ParseServerCensusHtml(string html)
    {
        var parsed = new ParsedServerCensus();

        var tallyMatch = TallyPanelRegex.Match(html);
        if (tallyMatch.Success)
        {
            foreach (Match item in TallyItemRegex.Matches(tallyMatch.Groups["body"].Value))
            {
                var label = item.Groups["label"].Value.Trim().ToLowerInvariant();
                var val = ParseHtmlNumber(item.Groups["num"].Value);
                if (label.Contains("character"))
                    parsed.TotalCharacters = val;
                else if (label.Contains("legion"))
                    parsed.TotalLegions = val;
            }
        }

        int rankFallback = 1;
        foreach (Match cm in ClassPanelRegex.Matches(html))
        {
            var cls = NormalizeClassName(WebUtility.HtmlDecode(cm.Groups["cls"].Value).Trim());
            if (string.IsNullOrWhiteSpace(cls)) continue;
            int count = ParseHtmlNumber(cm.Groups["count"].Value);
            double.TryParse(cm.Groups["share"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var share);
            double.TryParse(cm.Groups["female"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var female);
            var rankDigits = Regex.Match(cm.Groups["rank"].Value, @"\d+");
            int rank = rankDigits.Success && int.TryParse(rankDigits.Value, out var r) ? r : rankFallback;
            rankFallback++;

            parsed.Classes.Add(new KiskClassCensusDto
            {
                Rank = rank,
                ClassName = cls,
                CharacterCount = count,
                SharePercent = share,
                FemalePercent = female,
                StatFocus = GetClassStatFocus(cls),
                TopArcana = GetClassArcanaFocus(cls)
            });
        }

        if (parsed.TotalCharacters <= 0 && parsed.Classes.Count > 0)
            parsed.TotalCharacters = parsed.Classes.Sum(c => c.CharacterCount);

        foreach (Match rm in RankingSectionRegex.Matches(html))
        {
            var title = rm.Groups["title"].Value.Trim();
            var target = title.Equals("Wings", StringComparison.OrdinalIgnoreCase)
                ? parsed.TopWings
                : parsed.TopTitles;

            foreach (Match li in RankingItemRegex.Matches(rm.Groups["body"].Value))
            {
                if (!int.TryParse(li.Groups["rank"].Value, out var rank)) continue;
                target.Add(new KiskRankedItemDto
                {
                    Rank = rank,
                    Name = WebUtility.HtmlDecode(li.Groups["name"].Value).Trim(),
                    Count = ParseHtmlNumber(li.Groups["count"].Value)
                });
            }
        }

        // Extract median & top-10% level 45 Combat Power from embedded chart JSON attribute
        var decodedForChart = html.Contains("&quot;at&quot;", StringComparison.Ordinal)
            ? WebUtility.HtmlDecode(html)
            : html;
        int medianCp = 0, top10Cp = 0;
        foreach (Match bm in CpChartBinRegex.Matches(decodedForChart))
        {
            if (!int.TryParse(bm.Groups["from"].Value, out var fromK)) continue;
            var note = bm.Groups["note"].Value;
            var pctMatch = Regex.Match(note, @"top\s+(?<pct>\d+)%");
            if (!pctMatch.Success || !int.TryParse(pctMatch.Groups["pct"].Value, out var topPct)) continue;

            if (medianCp == 0 && topPct <= 50)
                medianCp = fromK * 1000;
            if (top10Cp == 0 && topPct <= 10)
                top10Cp = fromK * 1000;
        }
        parsed.MedianCombatPower = medianCp;
        parsed.Top10PercentCombatPower = top10Cp;

        return parsed;
    }

    private static List<KiskBattleSummaryDto> ParseBattlesHtml(
        string html,
        string region,
        string server,
        DateTimeOffset cutoffUtc)
    {
        var list = new List<KiskBattleSummaryDto>();

        foreach (Match m in BattleRowRegex.Matches(html))
        {
            var attrs = m.Groups["attrs"].Value;
            var body = m.Groups["body"].Value;

            var idMatch = Regex.Match(attrs, @"id=""(?<id>[^""]+)""");
            var hrefMatch = Regex.Match(attrs, @"href=""(?<href>[^""]+)""");
            var href = hrefMatch.Success ? WebUtility.HtmlDecode(hrefMatch.Groups["href"].Value) : "";

            var timeMatch = Regex.Match(body, @"<time[^>]*datetime=""(?<dt>[^""]+)""[^>]*>");
            DateTimeOffset ts = DateTimeOffset.UtcNow;
            if (timeMatch.Success && DateTimeOffset.TryParse(timeMatch.Groups["dt"].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsedTs))
            {
                ts = parsedTs;
                if (ts < cutoffUtc) continue;
            }

            // Title text before "at <time"
            var titleMatch = Regex.Match(body, @"<div class=""what""><b>(?<title>.*?)</b>", RegexOptions.Singleline);
            var rawTitle = titleMatch.Success ? StripTags(titleMatch.Groups["title"].Value).Trim() : "Abyss Battle";
            var cleanTitle = Regex.Replace(rawTitle, @"\s+at\s+\d{4}-\d{2}-\d{2}.*$", "", RegexOptions.IgnoreCase).Trim();
            if (string.IsNullOrWhiteSpace(cleanTitle)) cleanTitle = "Abyss Battle";

            // Matchup servers & map
            var vsMatch = Regex.Match(
                body,
                @"<span class=""facet (?<fa>elyos|asmodian)"">(?<sa>[^<]+)</span>\s*vs\s*<span class=""facet (?<fb>elyos|asmodian)"">(?<sb>[^<]+)</span>(?:\s*<span class=""facet"">(?<map>[^<]+)</span>)?",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);

            string sideAServer = vsMatch.Success ? WebUtility.HtmlDecode(vsMatch.Groups["sa"].Value).Trim() : Capitalize(server);
            string sideAFaction = vsMatch.Success && vsMatch.Groups["fa"].Value.Equals("asmodian", StringComparison.OrdinalIgnoreCase) ? "Asmodian" : "Elyos";
            string sideBServer = vsMatch.Success ? WebUtility.HtmlDecode(vsMatch.Groups["sb"].Value).Trim() : "";
            string sideBFaction = vsMatch.Success && vsMatch.Groups["fb"].Value.Equals("elyos", StringComparison.OrdinalIgnoreCase) ? "Elyos" : "Asmodian";
            string mapName = vsMatch.Success ? WebUtility.HtmlDecode(vsMatch.Groups["map"].Value).Trim() : "Chaotic Lower Reshanta";

            // Figures: min, killmails, players (never cross </b>)
            int durationMin = 0, deaths = 0, players = 0;
            var minM = Regex.Match(body, @"<span><b>(?<v>(?:(?!</b>).)*)</b>\s*min</span>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (minM.Success) durationMin = ParseHtmlNumber(minM.Groups["v"].Value);
            var kmM = Regex.Match(body, @"<span><b>(?<v>(?:(?!</b>).)*)</b>\s*killmails?</span>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (kmM.Success) deaths = ParseHtmlNumber(kmM.Groups["v"].Value);
            var plM = Regex.Match(body, @"<span><b>(?<v>(?:(?!</b>).)*)</b>\s*players?</span>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (plM.Success) players = ParseHtmlNumber(plM.Groups["v"].Value);

            // Top legions ("Most damage" block until closing </div> of <div class="what">)
            string legA = "", legB = "";
            var dmgIdx = body.IndexOf("Most damage", StringComparison.OrdinalIgnoreCase);
            if (dmgIdx >= 0)
            {
                var endWhatIdx = body.IndexOf("</div>", dmgIdx, StringComparison.OrdinalIgnoreCase);
                var dmgBlock = endWhatIdx > dmgIdx ? body[dmgIdx..endWhatIdx] : body[dmgIdx..];
                var legMatches = Regex.Matches(dmgBlock, @"<span class=""facet[^""]*"">(?<name>[^<]+)", RegexOptions.IgnoreCase);
                if (legMatches.Count >= 1) legA = WebUtility.HtmlDecode(legMatches[0].Groups["name"].Value).Trim();
                if (legMatches.Count >= 2) legB = WebUtility.HtmlDecode(legMatches[1].Groups["name"].Value).Trim();
            }

            // Kills per side
            int killsA = 0, killsB = 0;
            var numsMatch = Regex.Match(body, @"<div class=""nums"">(?<nums>.*?)</div>", RegexOptions.Singleline);
            if (numsMatch.Success)
            {
                var bMatches = Regex.Matches(numsMatch.Groups["nums"].Value, @"<b[^>]*>(?<v>.*?)</b>", RegexOptions.Singleline);
                if (bMatches.Count >= 1) killsA = ParseHtmlNumber(bMatches[0].Groups["v"].Value);
                if (bMatches.Count >= 2) killsB = ParseHtmlNumber(bMatches[1].Groups["v"].Value);
            }

            string kind = InferBattleKind(href, cleanTitle);

            list.Add(new KiskBattleSummaryDto
            {
                Id = idMatch.Success ? idMatch.Groups["id"].Value : href,
                Region = region,
                Server = server,
                Kind = kind,
                Title = cleanTitle,
                MapName = mapName,
                TimestampUtc = ts.UtcDateTime.ToString("O"),
                DurationMinutes = durationMin,
                TotalDeaths = deaths > 0 ? deaths : killsA + killsB,
                TotalPlayers = players,
                SideAServer = sideAServer,
                SideAFaction = sideAFaction,
                SideAKills = killsA,
                SideATopLegion = legA,
                SideBServer = sideBServer,
                SideBFaction = sideBFaction,
                SideBKills = killsB,
                SideBTopLegion = legB,
                PageUrl = string.IsNullOrWhiteSpace(href) ? $"{BaseUrl}/battles/{region}/{server}" : $"{BaseUrl}{href}",
                ApiMode = "public-live",
                Source = AttributionText,
                SourceUrl = AttributionUrl
            });
        }

        return list;
    }

    internal static KiskLegionIntelDto? ParseLegionHtml(
        string html,
        string region,
        string server,
        string fallbackLegionName,
        string pageUrl)
    {
        if (string.IsNullOrWhiteSpace(html) || IsCloudflareChallenge(html))
            return null;

        var headlineMatch = LegionHeadlineRegex.Match(html);
        var canonicalName = headlineMatch.Success
            ? WebUtility.HtmlDecode(headlineMatch.Groups["name"].Value).Trim()
            : fallbackLegionName.Trim();
        if (string.IsNullOrWhiteSpace(canonicalName))
            canonicalName = fallbackLegionName.Trim();

        var factionMatch = LegionFactionRegex.Match(html);
        var faction = factionMatch.Success
            ? (factionMatch.Groups["faction"].Value.Equals("asmodian", StringComparison.OrdinalIgnoreCase) ? "Asmodian" : "Elyos")
            : "";

        int reportedMemberCount = 0;
        long totalCombatPower = 0;
        int averageCombatPower = 0;

        var tallyMatch = TallyPanelRegex.Match(html);
        if (tallyMatch.Success)
        {
            foreach (Match item in TallyItemRegex.Matches(tallyMatch.Groups["body"].Value))
            {
                var label = WebUtility.HtmlDecode(item.Groups["label"].Value).Trim().ToLowerInvariant();
                var rawNum = item.Groups["num"].Value;
                if (label.Contains("member"))
                {
                    reportedMemberCount = ParseHtmlNumber(rawNum);
                }
                else if (label.Contains("average") && (label.Contains("combat") || label.Contains("power") || label.Contains("cp")))
                {
                    averageCombatPower = ParseHtmlNumber(rawNum);
                }
                else if (label.Contains("combat") || label.Contains("power"))
                {
                    totalCombatPower = ParseHtmlNumberLong(rawNum);
                }
            }
        }

        // Locate the Members <ol class="ranking"> block
        string? listBody = null;
        var membersListMatch = LegionMembersListRegex.Match(html);
        if (membersListMatch.Success)
        {
            listBody = membersListMatch.Groups["body"].Value;
        }
        else
        {
            foreach (Match candidate in FallbackRankingListRegex.Matches(html))
            {
                var body = candidate.Groups["body"].Value;
                if (body.Contains("/c/", StringComparison.OrdinalIgnoreCase))
                {
                    listBody = body;
                    break;
                }
            }
        }

        var members = new List<KiskLegionMemberDto>();
        if (!string.IsNullOrWhiteSpace(listBody))
        {
            var columnHeaders = new List<string>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Match li in ListItemRegex.Matches(listBody))
            {
                var attrs = li.Groups["attrs"].Value;
                var body = li.Groups["body"].Value;

                // Header row: <li class="cols" aria-hidden="true"><span></span><span></span><span>Class</span><span>Combat power</span></li>
                if (attrs.Contains("cols", StringComparison.OrdinalIgnoreCase))
                {
                    columnHeaders.Clear();
                    foreach (Match cell in SpanCellRegex.Matches(body))
                    {
                        var label = StripTags(cell.Groups["body"].Value).Trim().ToLowerInvariant();
                        if (!string.IsNullOrWhiteSpace(label))
                            columnHeaders.Add(label);
                    }
                    continue;
                }

                // Strip nested <span class="hidden"> class</span> / <span class="hidden"> combat power</span> first so outer <span> matches cleanly
                var cleanedBody = HiddenSpanRegex.Replace(body, "");

                int rank = 0;
                var rankMatch = LegionRankSpanRegex.Match(cleanedBody);
                if (rankMatch.Success)
                    int.TryParse(rankMatch.Groups["rank"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out rank);

                string memberName = "";
                string profileUrl = "";
                int afterBoldIndex = -1;

                var linkMatch = LegionMemberLinkRegex.Match(cleanedBody);
                if (linkMatch.Success)
                {
                    memberName = WebUtility.HtmlDecode(linkMatch.Groups["name"].Value).Trim();
                    var href = WebUtility.HtmlDecode(linkMatch.Groups["href"].Value).Trim();
                    if (!string.IsNullOrWhiteSpace(href))
                    {
                        profileUrl = href.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                            ? href
                            : $"{BaseUrl}{(href.StartsWith('/') ? "" : "/")}{href}";
                    }
                    afterBoldIndex = linkMatch.Index + linkMatch.Length;
                }
                else
                {
                    var boldMatch = LegionMemberBoldRegex.Match(cleanedBody);
                    if (boldMatch.Success)
                    {
                        memberName = WebUtility.HtmlDecode(boldMatch.Groups["name"].Value).Trim();
                        afterBoldIndex = boldMatch.Index + boldMatch.Length;
                    }
                }

                if (string.IsNullOrWhiteSpace(memberName) || !seenNames.Add(memberName))
                    continue;

                var cells = new List<string>();
                if (afterBoldIndex >= 0 && afterBoldIndex < cleanedBody.Length)
                {
                    var tail = cleanedBody[afterBoldIndex..];
                    foreach (Match cell in SpanCellRegex.Matches(tail))
                    {
                        cells.Add(cell.Groups["body"].Value);
                    }
                }

                string className = "";
                int combatPower = 0;
                int level = 0;
                int itemLevel = 0;
                string role = "";

                for (int i = 0; i < cells.Count; i++)
                {
                    var rawCell = cells[i];
                    var header = i < columnHeaders.Count ? columnHeaders[i] : "";
                    var textVal = StripTags(rawCell).Trim();

                    if (header.Contains("class"))
                    {
                        className = NormalizeClassName(textVal);
                    }
                    else if (header.Contains("combat") || header.Contains("power") || header == "cp")
                    {
                        combatPower = ParseHtmlNumber(rawCell);
                    }
                    else if (header.Contains("item") || header.Contains("ilvl") || header.Contains("gear"))
                    {
                        itemLevel = ParseHtmlNumber(rawCell);
                    }
                    else if (header.Contains("level") || header == "lvl")
                    {
                        level = ParseHtmlNumber(rawCell);
                    }
                    else if (header.Contains("role") || header.Contains("rank") || header.Contains("grade"))
                    {
                        role = textVal;
                    }
                    else if (columnHeaders.Count == 0)
                    {
                        // Positional fallback matching live kisk.app legion markup: [0] = Class, [1] = Combat power
                        if (i == 0 && !string.IsNullOrWhiteSpace(textVal) && !char.IsDigit(textVal[0]))
                            className = NormalizeClassName(textVal);
                        else if (i == 1)
                            combatPower = ParseHtmlNumber(rawCell);
                    }
                }

                members.Add(new KiskLegionMemberDto
                {
                    Rank = rank > 0 ? rank : members.Count + 1,
                    Name = memberName,
                    ClassName = className,
                    Level = level,
                    CombatPower = combatPower,
                    ItemLevel = itemLevel,
                    Role = role,
                    ProfileUrl = !string.IsNullOrWhiteSpace(profileUrl)
                        ? profileUrl
                        : $"{BaseUrl}/c/{region}/{server}/{Uri.EscapeDataString(memberName)}",
                    Faction = faction
                });
            }
        }

        if (members.Count == 0 && reportedMemberCount <= 0)
            return null;

        var computedTotalCp = members.Sum(m => (long)m.CombatPower);
        var cpMembers = members.Where(m => m.CombatPower > 0).ToList();
        var computedAvgCp = cpMembers.Count > 0 ? (int)Math.Round(cpMembers.Average(m => m.CombatPower)) : 0;

        return new KiskLegionIntelDto
        {
            Region = region,
            Server = server,
            LegionName = canonicalName,
            Faction = faction,
            MemberCount = members.Count > 0 ? members.Count : reportedMemberCount,
            TotalCombatPower = totalCombatPower > 0 ? totalCombatPower : computedTotalCp,
            AverageCombatPower = averageCombatPower > 0 ? averageCombatPower : computedAvgCp,
            PageUrl = pageUrl,
            ApiMode = "public-live",
            Source = AttributionText,
            SourceUrl = AttributionUrl,
            Members = members
        };
    }

    // ==================== HTTP & HELPER UTILITIES ====================

    private async Task<string?> SendGetAsync(string url, string? bearerToken, CancellationToken ct)
    {
        await _rateLimitGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var elapsed = DateTime.UtcNow - _lastOutboundRequestUtc;
            if (elapsed < MinRequestSpacing)
            {
                await Task.Delay(MinRequestSpacing - elapsed, ct).ConfigureAwait(false);
            }
            _lastOutboundRequestUtc = DateTime.UtcNow;
        }
        finally
        {
            _rateLimitGate.Release();
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken.Trim());
            req.Headers.Accept.Clear();
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            return null;

        return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }

    private static string? GetConfiguredApiToken(UserSettings settings)
    {
        try
        {
            var val = KiskApiTokenProp?.GetValue(settings) as string;
            return string.IsNullOrWhiteSpace(val) ? null : val.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static bool IsCloudflareChallenge(string html) =>
        html.Contains("_cf_chl_opt", StringComparison.OrdinalIgnoreCase) ||
        html.Contains("/cdn-cgi/challenge-platform/", StringComparison.OrdinalIgnoreCase);

    private static int ParseHtmlNumber(string raw) => (int)Math.Min(int.MaxValue, ParseHtmlNumberLong(raw));

    private static long ParseHtmlNumberLong(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 0;
        var dm = DataValueRegex.Match(raw);
        if (dm.Success && long.TryParse(dm.Groups["val"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var exact))
            return exact;
        return ParsePlainNumberLong(StripTags(raw));
    }

    private static int ParsePlainNumber(string raw) => (int)Math.Min(int.MaxValue, ParsePlainNumberLong(raw));

    private static long ParsePlainNumberLong(string raw)
    {
        var clean = WebUtility.HtmlDecode(raw).Replace(",", "").Trim();
        if (string.IsNullOrWhiteSpace(clean)) return 0;
        if (long.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
            return i;

        var m = Regex.Match(clean, @"(?<num>\d+(?:\.\d+)?)\s*(?<unit>[kKmM])?");
        if (!m.Success) return 0;
        if (!double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return 0;
        return m.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "k" => (long)Math.Round(d * 1_000),
            "m" => (long)Math.Round(d * 1_000_000),
            _ => (long)Math.Round(d)
        };
    }

    private static string StripTags(string html) =>
        WebUtility.HtmlDecode(StripTagsRegex.Replace(html ?? "", "")).Trim();

    private static void ParseApiBattleSide(
        JsonElement el,
        out string server,
        out string faction,
        out int kills,
        out int players,
        out string legion)
    {
        server = "";
        faction = "Elyos";
        kills = GetInt(el, "kills");
        players = GetInt(el, "players");
        legion = GetString(el, "legion") ?? "";

        var sideStr = GetString(el, "side") ?? GetString(el, "faction");
        if (!string.IsNullOrWhiteSpace(sideStr))
            faction = sideStr.Equals("asmodian", StringComparison.OrdinalIgnoreCase) ? "Asmodian" : "Elyos";

        if (el.TryGetProperty("server", out var srvEl))
        {
            if (srvEl.ValueKind == JsonValueKind.Object)
                server = GetString(srvEl, "server") ?? "";
            else if (srvEl.ValueKind == JsonValueKind.String)
                server = srvEl.GetString() ?? "";
        }
    }

    private static void ApplyCombatPowerTierEstimate(KiskCharacterIntelDto dto)
    {
        // Relative percentile benchmark for Level 45 Aion 2 Season 2 gear progression
        double pct = dto.CombatPower switch
        {
            >= 175_000 => 93.0,
            >= 150_000 => 74.0,
            >= 125_000 => 46.0,
            >= 105_000 => 29.0,
            >= 85_000 => 17.0,
            >= 65_000 => 9.0,
            _ => 3.5
        };
        dto.GearScorePercent = pct;
        var tier = EvaluateGearScoreTier(pct);
        dto.GearScoreTier = tier.Tier;
        dto.GearScoreColorHex = tier.ColorHex;
    }

    private static string InferBattleKind(string href, string title)
    {
        var combined = $"{href} {title}".ToLowerInvariant();
        if (combined.Contains("siege")) return "siege";
        if (combined.Contains("nahma")) return "nahma";
        if (combined.Contains("kaira")) return "kaira";
        if (combined.Contains("boss")) return "bosses";
        return "battle";
    }

    private static string FormatBattleKindTitle(string kind) => kind.ToLowerInvariant() switch
    {
        "siege" => "Artifact Siege",
        "nahma" => "Guardian Lord Nahma",
        "kaira" => "Watcher Kaira",
        "bosses" => "Abyss Siege Bosses",
        _ => Capitalize(kind)
    };

    private static string NormalizeRegion(string? region)
    {
        var r = (region ?? "eu").Trim().ToLowerInvariant();
        return r switch
        {
            "eu" or "europe" => "eu",
            "nae" or "naev" or "na-east" or "na" => "nae",
            "naw" or "na-west" => "naw",
            "as" or "asia" or "kr" or "tw" => "as",
            "la" or "latam" => "la",
            _ => "eu"
        };
    }

    private static string GetRegionDisplayName(string code) => code.ToLowerInvariant() switch
    {
        "eu" => "Europe",
        "nae" => "NA East",
        "naw" => "NA West",
        "as" => "Asia",
        "la" => "Latin America",
        _ => code.ToUpperInvariant()
    };

    private static string NormalizeServerSlug(string? server)
    {
        if (string.IsNullOrWhiteSpace(server)) return "";
        var s = server.Trim();
        var parenIdx = s.IndexOf('(');
        if (parenIdx > 0)
            s = s[..parenIdx].Trim();
        s = s.ToLowerInvariant();
        if (s is "all" or "any" or "alle") return "";
        if (s == "tahabata") return "tahavatha";
        return Regex.Replace(s, @"[^a-z0-9\-]", "");
    }

    private static string NormalizeClassName(string cls) => cls.Trim().ToLowerInvariant() switch
    {
        "elementalist" => "Spiritmaster",
        "fighter" => "Brawler",
        "gladiator" => "Gladiator",
        "templar" => "Templar",
        "assassin" => "Assassin",
        "ranger" => "Ranger",
        "sorcerer" => "Sorcerer",
        "spiritmaster" => "Spiritmaster",
        "cleric" => "Cleric",
        "chanter" => "Chanter",
        "brawler" => "Brawler",
        _ => cls.Trim()
    };

    private static string Capitalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = s.Trim();
        return char.ToUpperInvariant(t[0]) + t[1..];
    }

    private static string? GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int GetInt(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;

    private static long GetLong(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l) ? l : 0;

    private static KiskMetaOverviewDto BuildOfflineFallbackMeta(string region, string server, bool hasToken, string error) =>
        new()
        {
            Region = region,
            RegionLabel = GetRegionDisplayName(region),
            Server = server,
            ApiMode = hasToken ? "api-v1-offline" : "offline-fallback",
            IsLive = false,
            PageUrl = $"{BaseUrl}/census",
            Source = AttributionText,
            SourceUrl = AttributionUrl,
            FetchedAtUtc = DateTime.UtcNow.ToString("O"),
            StatusMessage = $"Offline fallback ({error}). Live data resumes automatically once kisk.app is reachable.",
            GearScoreTiers = DocumentedGearScoreTiers.ToList(),
            TopClassMeta = BuildAion2ClassMetaProfiles(),
            MetaSkillPicks = BuildAion2MetaSkillPicks()
        };

    private static string GetClassStatFocus(string cls) => NormalizeClassName(cls) switch
    {
        "Chanter" => "Attack · Crit · Combat Speed",
        "Cleric" => "Healing Boost · Cooldown Reduction · HP",
        "Ranger" => "Attack · Crit · Back Attack Damage",
        "Spiritmaster" => "Magic Attack · Crit · DoT / Skill Damage",
        "Gladiator" => "Attack · Crit · Weapon Damage Boost",
        "Templar" => "Block / Defense · HP · Attack",
        "Sorcerer" => "Magic Attack · Crit · Skill Damage Boost",
        "Assassin" => "Attack · Crit · Back Attack · Double Damage",
        "Brawler" => "Attack · Crit · Combat Speed · Multi-Hit",
        _ => "Attack · Crit · Combat Speed"
    };

    private static string GetClassArcanaFocus(string cls) => NormalizeClassName(cls) switch
    {
        "Chanter" => "Mantra & Impactful Crush +1",
        "Cleric" => "Radiant Recovery & Splendor of Rebirth +1",
        "Ranger" => "Deadshot & Focused Shots +1",
        "Spiritmaster" => "Spirit Ruin & Infernal Blight +1",
        "Gladiator" => "Rending Blow & Cleave of Zikel +1",
        "Templar" => "Punishment of Light & Shield Bash +1",
        "Sorcerer" => "Aether Meteor & Glacial Shard +1",
        "Assassin" => "Quick Slice & Shadow Ambush +1",
        "Brawler" => "Fist of Azphel & Seismic Uppercut +1",
        _ => ""
    };

    private static List<KiskClassMetaProfileDto> BuildAion2ClassMetaProfiles() => new()
    {
        new() { ClassName = "Chanter", Role = "Support / Bruiser", PrimaryStats = new() { "Attack", "Crit", "Combat Speed" }, SecondaryStats = new() { "Cooldown Reduction", "Weapon Damage Boost", "HP" }, KeyArcanaFocus = "Mantra & Impactful Crush +1", MetaSummary = "Highest census popularity across EU/NA; mandatory raid buffs + strong Abyss skirmish pressure." },
        new() { ClassName = "Cleric", Role = "Healer", PrimaryStats = new() { "Healing Boost", "Cooldown Reduction", "HP" }, SecondaryStats = new() { "Magic Attack", "Crit Resist", "Defense" }, KeyArcanaFocus = "Radiant Recovery & Splendor of Rebirth +1", MetaSummary = "Core Sanctuary & Siege backbone; stacks Healing Boost + CDR on Soul Binding rolls." },
        new() { ClassName = "Ranger", Role = "Ranged Physical DPS", PrimaryStats = new() { "Attack", "Crit", "Back Attack Damage" }, SecondaryStats = new() { "Multi-Hit", "Combat Speed", "Accuracy" }, KeyArcanaFocus = "Deadshot & Focused Shots +1", MetaSummary = "Top ranged pick in Abyss RvR & World Bosses with high burst crit scaling." },
        new() { ClassName = "Spiritmaster", Role = "Ranged Magic / Utility", PrimaryStats = new() { "Magic Attack", "Crit", "DoT / Skill Damage" }, SecondaryStats = new() { "Cooldown Reduction", "Combat Speed", "Accuracy" }, KeyArcanaFocus = "Spirit Ruin & Infernal Blight +1", MetaSummary = "Dominant Abyss siege control (debuffs, strips, sustained DoT + spirit pressure)." },
        new() { ClassName = "Gladiator", Role = "Melee AoE DPS", PrimaryStats = new() { "Attack", "Crit", "Weapon Damage Boost" }, SecondaryStats = new() { "Multi-Hit", "Combat Speed", "HP" }, KeyArcanaFocus = "Rending Blow & Cleave of Zikel +1", MetaSummary = "Premier cleave frontline in Sanctuary raids and Artifact Siege chokepoints." },
        new() { ClassName = "Templar", Role = "Tank", PrimaryStats = new() { "Block / Defense", "HP", "Attack" }, SecondaryStats = new() { "Crit", "Cooldown Reduction", "PvP Damage Reduction" }, KeyArcanaFocus = "Punishment of Light & Shield Bash +1", MetaSummary = "Essential Sanctuary main tank & Abyss pull/bodyguard anchor." },
        new() { ClassName = "Sorcerer", Role = "Burst Magic DPS", PrimaryStats = new() { "Magic Attack", "Crit", "Skill Damage Boost" }, SecondaryStats = new() { "Cast / Combat Speed", "Cooldown Reduction", "Accuracy" }, KeyArcanaFocus = "Aether Meteor & Glacial Shard +1", MetaSummary = "Highest single-target and AoE burst ceiling in Ludra Sanctuary burn phases." },
        new() { ClassName = "Assassin", Role = "Melee Single-Target DPS", PrimaryStats = new() { "Attack", "Crit", "Back Attack Damage" }, SecondaryStats = new() { "Double Damage", "Multi-Hit", "Combat Speed" }, KeyArcanaFocus = "Quick Slice & Shadow Ambush +1", MetaSummary = "S-tier single-target boss DPS and priority backline pick class in Abyss." },
        new() { ClassName = "Brawler", Role = "Melee Combo DPS", PrimaryStats = new() { "Attack", "Crit", "Combat Speed" }, SecondaryStats = new() { "Multi-Hit", "Weapon Damage Boost", "HP" }, KeyArcanaFocus = "Fist of Azphel & Seismic Uppercut +1", MetaSummary = "High-tempo combo bruiser with rapid multi-hit chains and strong solo survivability." }
    };

    private static List<KiskMetaSkillPickDto> BuildAion2MetaSkillPicks() => new()
    {
        new() { ClassName = "Gladiator", SkillId = 11010000, SkillName = "Rending Blow", RecommendedSpecialtySlots = new() { 1, 3, 5 }, PickRatePercent = 88.4, FocusNote = "Crit / Multi-Hit cleave priority" },
        new() { ClassName = "Templar", SkillId = 12060000, SkillName = "Punishment of Light", RecommendedSpecialtySlots = new() { 1, 2, 4 }, PickRatePercent = 84.2, FocusNote = "Threat + defensive counter scaling" },
        new() { ClassName = "Assassin", SkillId = 13010000, SkillName = "Quick Slice", RecommendedSpecialtySlots = new() { 1, 2, 5 }, PickRatePercent = 91.6, FocusNote = "Back-attack & rapid combo finisher" },
        new() { ClassName = "Ranger", SkillId = 14010000, SkillName = "Deadshot", RecommendedSpecialtySlots = new() { 1, 3, 4 }, PickRatePercent = 89.5, FocusNote = "Max charge burst & crit amplification" },
        new() { ClassName = "Sorcerer", SkillId = 15150000, SkillName = "Aether Meteor", RecommendedSpecialtySlots = new() { 1, 2, 5 }, PickRatePercent = 93.1, FocusNote = "Sanctuary burn window AoE multiplier" },
        new() { ClassName = "Spiritmaster", SkillId = 16080000, SkillName = "Infernal Blight", RecommendedSpecialtySlots = new() { 1, 3, 4 }, PickRatePercent = 87.0, FocusNote = "Extended DoT ticks & debuff pressure" },
        new() { ClassName = "Cleric", SkillId = 17050000, SkillName = "Divine Punishment", RecommendedSpecialtySlots = new() { 1, 2, 4 }, PickRatePercent = 82.5, FocusNote = "Hybrid burst + utility cooldown flow" },
        new() { ClassName = "Chanter", SkillId = 18060000, SkillName = "Impactful Crush", RecommendedSpecialtySlots = new() { 1, 3, 5 }, PickRatePercent = 90.2, FocusNote = "Core physical stagger & party weave" },
        new() { ClassName = "Brawler", SkillId = 19150000, SkillName = "Fist of Azphel", RecommendedSpecialtySlots = new() { 1, 2, 4 }, PickRatePercent = 86.8, FocusNote = "Multi-hit impact burst chain" }
    };
}
}

namespace Aion2Companion.Server.Models
{
    public class KiskMetaOverviewDto
    {
        public string Region { get; set; } = "eu";
        public string RegionLabel { get; set; } = "Europe";
        public string Server { get; set; } = "";
        public string ClassCensusServer { get; set; } = "";
        public string ClassCensusScope { get; set; } = "";
        public string ApiMode { get; set; } = "public-live"; // api-v1 | public-live | offline-fallback
        public bool IsLive { get; set; }
        public string StatusMessage { get; set; } = "";
        public string FetchedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public int GlobalTotalCharacters { get; set; }
        public int RegionTotalCharacters { get; set; }
        public int ElyosCharacters { get; set; }
        public int AsmodianCharacters { get; set; }
        public int TotalCharacters { get; set; }
        public int TotalLegions { get; set; }
        public int MedianCombatPower { get; set; }
        public int Top10PercentCombatPower { get; set; }
        public string PageUrl { get; set; } = "https://kisk.app/census";
        public string Source { get; set; } = "Data from kisk.app";
        public string SourceUrl { get; set; } = "https://kisk.app";
        public List<KiskClassCensusDto> Classes { get; set; } = new();
        public List<KiskServerCensusDto> Servers { get; set; } = new();
        public List<KiskRankedItemDto> TopWings { get; set; } = new();
        public List<KiskRankedItemDto> TopTitles { get; set; } = new();
        public List<KiskGearScoreTierDto> GearScoreTiers { get; set; } = new();
        public List<KiskClassMetaProfileDto> TopClassMeta { get; set; } = new();
        public List<KiskMetaSkillPickDto> MetaSkillPicks { get; set; } = new();
    }

    public class KiskClassCensusDto
    {
        public int Rank { get; set; }
        public string ClassName { get; set; } = "";
        public int CharacterCount { get; set; }
        public double SharePercent { get; set; }
        public double FemalePercent { get; set; }
        public string StatFocus { get; set; } = "";
        public string TopArcana { get; set; } = "";
    }

    public class KiskServerCensusDto
    {
        public string Region { get; set; } = "eu";
        public string ServerSlug { get; set; } = "";
        public string ServerName { get; set; } = "";
        public string Faction { get; set; } = "Elyos";
        public int Characters { get; set; }
        public string MostPlayedClass { get; set; } = "";
        public string StrongestLegion { get; set; } = "";
        public string PageUrl { get; set; } = "";
    }

    public class KiskRankedItemDto
    {
        public int Rank { get; set; }
        public string Name { get; set; } = "";
        public int Count { get; set; }
    }

    public class KiskGearScoreTierDto
    {
        public string Tier { get; set; } = "";
        public string Grade => Tier;
        public double MinPercent { get; set; }
        public double MaxPercent { get; set; }
        public string RangeLabel { get; set; } = "";
        public string Range => RangeLabel;
        public string ColorHex { get; set; } = "#94a3b8";
        public string Color => ColorHex;
        public string Description { get; set; } = "";
    }

    public class KiskClassMetaProfileDto
    {
        public string ClassName { get; set; } = "";
        public string Role { get; set; } = "";
        public List<string> PrimaryStats { get; set; } = new();
        public List<string> SecondaryStats { get; set; } = new();
        public string KeyArcanaFocus { get; set; } = "";
        public string MetaSummary { get; set; } = "";
    }

    public class KiskMetaSkillPickDto
    {
        public string ClassName { get; set; } = "";
        public int SkillId { get; set; }
        public string SkillName { get; set; } = "";
        public List<int> RecommendedSpecialtySlots { get; set; } = new();
        public double PickRatePercent { get; set; }
        public string FocusNote { get; set; } = "";
    }

    public class KiskBattleSummaryDto
    {
        public string Id { get; set; } = "";
        public string Region { get; set; } = "eu";
        public string Server { get; set; } = "";
        public string Kind { get; set; } = "siege"; // siege | nahma | kaira | bosses
        public string BattleType => Kind;
        public string Title { get; set; } = "";
        public string MapName { get; set; } = "";
        public string TimestampUtc { get; set; } = "";
        public int DurationMinutes { get; set; }
        public int TotalDeaths { get; set; }
        public int TotalKills => TotalDeaths > 0 ? TotalDeaths : SideAKills + SideBKills;
        public int TotalPlayers { get; set; }
        public string SideAServer { get; set; } = "";
        public string ServerA => SideAServer;
        public string SideAFaction { get; set; } = "Elyos";
        public int SideAKills { get; set; }
        public int ServerAKills => SideAKills;
        public int SideAPlayers { get; set; }
        public string SideATopLegion { get; set; } = "";
        public string SideBServer { get; set; } = "";
        public string ServerB => SideBServer;
        public string SideBFaction { get; set; } = "Asmodian";
        public int SideBKills { get; set; }
        public int ServerBKills => SideBKills;
        public int SideBPlayers { get; set; }
        public string SideBTopLegion { get; set; } = "";
        public List<string> TopLegions =>
            new[] { SideATopLegion, SideBTopLegion }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        public string PageUrl { get; set; } = "";
        public string BattleUrl => PageUrl;
        public string ApiMode { get; set; } = "public-live";
        public string Source { get; set; } = "Data from kisk.app";
        public string SourceUrl { get; set; } = "https://kisk.app";
    }

    public class KiskCharacterIntelDto
    {
        public string Name { get; set; } = "";
        public string Region { get; set; } = "eu";
        public string Server { get; set; } = "";
        public int ServerId { get; set; }
        public string Faction { get; set; } = "";
        public string ClassName { get; set; } = "";
        public int Level { get; set; }
        public int CombatPower { get; set; }
        public string Legion { get; set; } = "";
        public string Title { get; set; } = "";
        public int PvpKills30d { get; set; }
        public int PvpDeaths30d { get; set; }
        public int PvpAssists30d { get; set; }
        public long BattleDamage7d { get; set; }
        public long BattleHealing7d { get; set; }
        public double GearScorePercent { get; set; }
        public string GearScoreTier { get; set; } = "";
        public string GearScoreColorHex { get; set; } = "#94a3b8";
        public List<string> GearHighlights { get; set; } = new();
        public string PageUrl { get; set; } = "";
        public string ApiMode { get; set; } = "public-live";
        public bool IsLive { get; set; }
        public bool RequiresApiTokenForFullProfile { get; set; }
        public string StatusMessage { get; set; } = "";
        public string Source { get; set; } = "Data from kisk.app";
        public string SourceUrl { get; set; } = "https://kisk.app";
        public KiskCombatPowerBreakdownDto? CombatPowerBreakdown { get; set; }
        public KiskCharacterStandingDto? Standing { get; set; }
        public List<KiskGearUpgradeSlotDto> GearUpgrades { get; set; } = new();
        public KiskGenusInsightSummaryDto? GenusInsight { get; set; }
    }

    public class KiskCombatPowerBreakdownDto
    {
        public int TotalCombatPower { get; set; }
        public string Source { get; set; } = "plaync-calculated"; // kisk-live | plaync-calculated | kisk-estimated
        public List<KiskCombatPowerCategoryDto> Categories { get; set; } = new();
    }

    public class KiskCombatPowerCategoryDto
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public int CombatPower { get; set; }
        public double SharePercent { get; set; }
        public string ColorHex { get; set; } = "#3b82f6";
        public List<KiskCombatPowerSubEntryDto> Entries { get; set; } = new();
    }

    public class KiskCombatPowerSubEntryDto
    {
        public string Name { get; set; } = "";
        public string Detail { get; set; } = "";
        public int CombatPower { get; set; }
        public double SharePercent { get; set; }
        public string IconUrl { get; set; } = "";
        public string Rarity { get; set; } = "";
    }

    public class KiskCharacterStandingDto
    {
        public string Source { get; set; } = "kisk-census-live";
        public KiskStandingScopeDto? Region { get; set; }
        public KiskStandingScopeDto? Class { get; set; }
        public KiskStandingScopeDto? Server { get; set; }
    }

    public class KiskStandingScopeDto
    {
        public string Scope { get; set; } = ""; // region | class | server
        public string Label { get; set; } = "";
        public int Rank { get; set; }
        public int Total { get; set; }
        public double TopPercent { get; set; }
        public string FormattedRank => Rank > 0 && Total > 0 ? $"#{Rank:N0} / {Total:N0}" : "";
        public string FormattedTopPercent => TopPercent > 0 ? $"Top {TopPercent:0.#}%" : "";
    }

    public class KiskGearUpgradeSlotDto
    {
        public string Slot { get; set; } = "";
        public int SlotPos { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = "";
        public string Rarity { get; set; } = "Unique";
        public string IconUrl { get; set; } = "";
        public int ItemLevel { get; set; }
        public int EnchantLevel { get; set; }
        public int ExceedLevel { get; set; }
        public int SoulBindRate { get; set; }
        public double RollScorePercent { get; set; }
        public int RollBars { get; set; } = 3; // 1..5
        public string GradeTier { get; set; } = "A";
        public bool IsSoulImprintable { get; set; } = true;
        public int ExpectedCpGainBind { get; set; }
        public int ExpectedCpGainSync { get; set; }
        public int ExpectedCpGainReset { get; set; }
        public int ExpectedCpGainPhilosopherStone { get; set; }
        public string BestAction { get; set; } = "Optimal";
        public int BestExpectedCpGain { get; set; }
        public List<KiskSoulImprintLineDto> SoulImprintLines { get; set; } = new();
    }

    public class KiskSoulImprintLineDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
        public bool IsAdded { get; set; }
        public int RollPercent { get; set; }
        public double RerollChancePercent { get; set; }
    }

    public class KiskGenusInsightSummaryDto
    {
        public string Source { get; set; } = "plaync-petwing"; // kisk-api-v1 | plaync-petwing | unavailable
        public int TotalInsight { get; set; }
        public int TotalGeneraCount { get; set; }
        public int CollectedPetsCount { get; set; }
        public string EquippedPetName { get; set; } = "";
        public int EquippedPetLevel { get; set; }
        public string EquippedPetIconUrl { get; set; } = "";
        public List<KiskGenusEntryDto> Genera { get; set; } = new();
        public List<KiskCollectedPetDto> Pets { get; set; } = new();
    }

    public class KiskGenusEntryDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Level { get; set; }
        public int Insight { get; set; }
    }

    public class KiskCollectedPetDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Level { get; set; }
        public int Souls { get; set; }
        public string IconUrl { get; set; } = "";
        public bool Equipped { get; set; }
    }

    public class KiskLegionIntelDto
    {
        public string Region { get; set; } = "eu";
        public string Server { get; set; } = "";
        public string LegionName { get; set; } = "";
        public string Faction { get; set; } = "";
        public int MemberCount { get; set; }
        public long TotalCombatPower { get; set; }
        public int AverageCombatPower { get; set; }
        public string PageUrl { get; set; } = "";
        public string ApiMode { get; set; } = "public-live";
        public string Source { get; set; } = "Data from kisk.app";
        public string SourceUrl { get; set; } = "https://kisk.app";
        public List<KiskLegionMemberDto> Members { get; set; } = new();
    }

    public class KiskLegionMemberDto
    {
        public int Rank { get; set; }
        public string Name { get; set; } = "";
        public string ClassName { get; set; } = "";
        public int Level { get; set; }
        public int CombatPower { get; set; }
        public int ItemLevel { get; set; }
        public string Role { get; set; } = "";
        public string ProfileUrl { get; set; } = "";
        public string Faction { get; set; } = "";
    }
}
