using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Models
{

public sealed class WikiSearchHitDto
{
    public long PageId { get; set; }
    public string Title { get; set; } = "";
    public string Snippet { get; set; } = "";
    public string Url { get; set; } = "";
    public int WordCount { get; set; }
    public string Timestamp { get; set; } = "";
    public string Category { get; set; } = "Aion 2 Wiki";
    public bool IsLive { get; set; } = true;
}

public sealed class WikiSearchResponseDto
{
    public string Source { get; set; } = "fandom-live"; // fandom-live | local-fallback
    public string Query { get; set; } = "";
    public int TotalHits { get; set; }
    public List<WikiSearchHitDto> Results { get; set; } = new();
}

public sealed class WikiPageSectionDto
{
    public string Index { get; set; } = "";
    public int Level { get; set; } = 2;
    public string Heading { get; set; } = "";
    public string Anchor { get; set; } = "";
    public string Content { get; set; } = "";
}

public sealed class WikiPageDetailDto
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string Summary { get; set; } = "";
    public string ContentText { get; set; } = "";
    public List<WikiPageSectionDto> Sections { get; set; } = new();
    public string ImageUrl { get; set; } = "";
    public List<string> Images { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<string> RelatedLinks { get; set; } = new();
    public string Source { get; set; } = "fandom-live"; // fandom-live | local-fallback
    public string FetchedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public sealed class LiveDictItemDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string RawCategory { get; set; } = "";
    public string Rarity { get; set; } = "Unique"; // Heroic (normalized from Epic!) | Unique | Special | Rare | Common
    public string IconUrl { get; set; } = "";
    public bool Tradable { get; set; }
    public List<string> Stats { get; set; } = new();
    public string Source { get; set; } = "plaync-dict";
}

public sealed class LiveItemSearchResponseDto
{
    public string Source { get; set; } = "plaync-dict"; // plaync-dict | local-fallback
    public string Query { get; set; } = "";
    public string EffectiveKeyword { get; set; } = "";
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 30;
    public int TotalCount { get; set; }
    public List<LiveDictItemDto> Items { get; set; } = new();
}

}

namespace Aion2Companion.Server.Services
{

public sealed class DatabaseCatalogService
{
    private const string Cdn = Aion2CatalogService.CdnResourcesBase;
    private const string FandomApiBase = "https://aion2.fandom.com/api.php";
    private const string FandomWikiBase = "https://aion2.fandom.com/wiki/";
    private const string PlayNcDictItemUrl = "https://tw.ncsoft.com/aion2_tw/v2.0/dict/search/item";
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36";

    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);
    private static readonly Regex HtmlTagRegex = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex MultiWhitespaceRegex = new("\\s+", RegexOptions.Compiled);
    private static readonly Regex ExtractHeadingRegex = new(@"^(={2,4})\s*(.+?)\s*\1\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly HashSet<string> FeaturedWikiTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Abyss",
        "Abyss Bosses",
        "Abyssal Forge: Ludra",
        "Achievements",
        "Arcana",
        "Classes",
        "Daevanion",
        "Titles"
    };

    private static readonly Dictionary<string, string> EnglishToKoreanDictKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["greatsword"] = "대검",
        ["sword"] = "장검",
        ["dagger"] = "단검",
        ["bow"] = "활",
        ["longbow"] = "활",
        ["orb"] = "보주",
        ["spellbook"] = "법서",
        ["mace"] = "전곤",
        ["staff"] = "법봉",
        ["polearm"] = "미늘창",
        ["gauntlet"] = "권갑",
        ["cestus"] = "권갑",
        ["ring"] = "반지",
        ["earring"] = "귀걸이",
        ["necklace"] = "목걸이",
        ["bracelet"] = "팔찌",
        ["pants"] = "하의",
        ["greaves"] = "하의",
        ["armor"] = "상의",
        ["torso"] = "상의",
        ["wing"] = "날개",
        ["wings"] = "날개",
        ["theostone"] = "신석",
        ["godstone"] = "신석",
        ["ludra"] = "루드라",
        ["tahabata"] = "타하바타",
        ["zikel"] = "지켈",
        ["nezekan"] = "네자칸",
        ["kaira"] = "카이라",
        ["nahma"] = "나흐마"
    };

    private static readonly Dictionary<string, string> KoreanCategoryMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["대검"] = "Greatsword",
        ["장검"] = "Sword",
        ["단검"] = "Dagger",
        ["활"] = "Longbow",
        ["보주"] = "Orb",
        ["법서"] = "Spellbook",
        ["전곤"] = "Mace",
        ["법봉"] = "Staff",
        ["미늘창"] = "Polearm",
        ["권갑"] = "Gauntlets",
        ["방패"] = "Shield",
        ["상의"] = "Chest Armor",
        ["하의"] = "Leg Armor",
        ["어깨"] = "Shoulders",
        ["장갑"] = "Gloves",
        ["신발"] = "Boots",
        ["투구"] = "Helmet",
        ["망토"] = "Cloak",
        ["반지"] = "Ring",
        ["귀걸이"] = "Earring",
        ["목걸이"] = "Necklace",
        ["팔찌"] = "Bracelet",
        ["허리띠"] = "Belt",
        ["날개"] = "Wings",
        ["신석"] = "Theostone",
        ["마석"] = "Manastone",
        ["영석"] = "Soulstone",
        ["소모품"] = "Consumable",
        ["재료"] = "Material",
        ["기타"] = "Misc"
    };

    private static readonly (string Id, string LabelDe, string LabelEn, string Icon)[] CategoryDefs =
    {
        ("items", "Items", "Items", "⚔️"),
        ("sets", "Item-Sets", "Gear Sets", "🛡️"),
        ("recipes", "Rezepte & Handwerk", "Crafting & Recipes", "🧪"),
        ("quests", "Quests", "Quests", "📜"),
        ("achievements", "Erfolge", "Achievements", "🏆"),
        ("regions", "Regionen", "Regions", "🗺️"),
        ("dungeons", "Dungeons", "Dungeons", "🏰"),
        ("supply-requests", "Abyss Supply", "Abyss Supply", "📦"),
        ("titles", "Titel", "Titles", "👑"),
        ("daeva-pass", "Daeva Pass", "Daeva Pass", "🎟️"),
        ("npcs", "NPCs & Bosse", "NPCs & Bosses", "👹"),
        ("wings", "Flügel", "Wings", "🪽"),
        ("skins", "Skins", "Skins", "👘"),
        ("pets", "Pets", "Pets", "🐾"),
        ("collectibles", "Sammlungen", "Collectibles", "💎"),
        ("skills", "Skills", "Skills", "✨"),
        ("status-effects", "Statuseffekte", "Status Effects", "🔥"),
        ("daevanion", "Daevanion", "Daevanion", "🌌"),
        ("arcanas", "Arcanas", "Arcanas", "🃏")
    };

    private readonly Aion2CatalogService _catalog;
    private readonly ConfigStore? _store;
    private readonly HttpClient _http;
    private readonly Dictionary<string, List<BilingualEntrySeed>> _curated;
    private readonly List<BilingualWikiSeed> _wiki;

    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, WikiSearchResponseDto Data)> _wikiSearchCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, WikiPageDetailDto Data)> _wikiPageCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, LiveItemSearchResponseDto Data)> _liveItemCache = new(StringComparer.OrdinalIgnoreCase);

    public DatabaseCatalogService(Aion2CatalogService catalog, ConfigStore? store = null)
    {
        _catalog = catalog;
        _store = store;
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        _curated = BuildCuratedCategories();
        _wiki = BuildWikiArticles();
    }

    // ==================== LIVE AION 2 FANDOM WIKI API ====================

    public async Task<WikiSearchResponseDto> SearchWikiAsync(
        string? query,
        int limit = 25,
        CancellationToken ct = default)
    {
        var q = (query ?? "").Trim();
        int cap = Math.Clamp(limit, 1, 100);
        var cacheKey = $"{q.ToLowerInvariant()}|{cap}";

        if (_wikiSearchCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Data;

        try
        {
            var results = new List<WikiSearchHitDto>(cap);
            int totalHits = 0;

            if (string.IsNullOrEmpty(q))
            {
                // Fetch broad allpages index so real Aion 2 Wiki articles (Abyss, Abyss Bosses, Ludra, Arcana, Classes, Daevanion, Titles, Achievements) appear immediately
                var url = $"{FandomApiBase}?action=query&list=allpages&aplimit=100&apfilterredir=nonredirects&format=json";
                using var resp = await _http.GetAsync(url, ct);
                if (resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync(ct);
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("query", out var qEl) &&
                        qEl.TryGetProperty("allpages", out var pagesEl) &&
                        pagesEl.ValueKind == JsonValueKind.Array)
                    {
                        var rawPages = new List<WikiSearchHitDto>();
                        foreach (var item in pagesEl.EnumerateArray())
                        {
                            var title = GetStr(item, "title") ?? "";
                            if (string.IsNullOrWhiteSpace(title) || title.Contains('/') ||
                                title.Equals("AION2 Wiki", StringComparison.OrdinalIgnoreCase))
                                continue;

                            rawPages.Add(new WikiSearchHitDto
                            {
                                PageId = GetLong(item, "pageid"),
                                Title = title,
                                Snippet = FeaturedWikiTitles.Contains(title)
                                    ? $"Featured Aion 2 Wiki reference article: {title}"
                                    : $"Live Aion 2 Wiki article: {title}",
                                Url = BuildWikiUrl(title),
                                Category = ClassifyWikiTitle(title),
                                IsLive = true
                            });
                        }

                        totalHits = rawPages.Count;
                        // Prioritize key Aion 2 reference articles first, then alphabetical
                        results = rawPages
                            .OrderByDescending(p => FeaturedWikiTitles.Contains(p.Title))
                            .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
                            .Take(cap)
                            .ToList();
                    }
                }
            }
            else
            {
                var url = $"{FandomApiBase}?action=query&list=search&srsearch={Uri.EscapeDataString(q)}&srlimit={cap}&srnamespace=0&format=json";
                using var resp = await _http.GetAsync(url, ct);
                if (resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync(ct);
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("query", out var qEl))
                    {
                        if (qEl.TryGetProperty("searchinfo", out var siEl))
                            totalHits = (int)GetLong(siEl, "totalhits");

                        if (qEl.TryGetProperty("search", out var arr) && arr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in arr.EnumerateArray())
                            {
                                var title = GetStr(item, "title") ?? "";
                                if (string.IsNullOrWhiteSpace(title) || title.Contains('/')) continue;

                                var snippet = StripHtml(GetStr(item, "snippet") ?? "");
                                results.Add(new WikiSearchHitDto
                                {
                                    PageId = GetLong(item, "pageid"),
                                    Title = title,
                                    Snippet = snippet,
                                    Url = BuildWikiUrl(title),
                                    WordCount = (int)GetLong(item, "wordcount"),
                                    Timestamp = GetStr(item, "timestamp") ?? "",
                                    Category = ClassifyWikiTitle(title),
                                    IsLive = true
                                });
                            }
                        }
                    }
                }
            }

            if (results.Count > 0)
            {
                var dto = new WikiSearchResponseDto
                {
                    Source = "fandom-live",
                    Query = q,
                    TotalHits = Math.Max(totalHits, results.Count),
                    Results = results
                };
                _wikiSearchCache[cacheKey] = (DateTime.UtcNow.Add(CacheTtl), dto);
                return dto;
            }
        }
        catch
        {
            // Fall through gracefully to local curated fallback
        }

        // Local fallback when offline or zero external hits
        var local = GetWikiArticles(q)
            .Take(cap)
            .Select((a, idx) => new WikiSearchHitDto
            {
                PageId = -(idx + 1),
                Title = a.Title,
                Snippet = a.Summary,
                Url = BuildWikiUrl(a.Title),
                Category = a.Category,
                IsLive = false
            })
            .ToList();

        return new WikiSearchResponseDto
        {
            Source = "local-fallback",
            Query = q,
            TotalHits = local.Count,
            Results = local
        };
    }

    public async Task<WikiPageDetailDto?> GetWikiPageAsync(string title, CancellationToken ct = default)
    {
        var cleanTitle = (title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanTitle))
            return null;

        var cacheKey = cleanTitle.ToLowerInvariant();
        if (_wikiPageCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Data;

        try
        {
            var encoded = Uri.EscapeDataString(cleanTitle);
            var parseUrl = $"{FandomApiBase}?action=parse&page={encoded}&prop=text|sections|images|categories|links&redirects=1&format=json";
            var extractUrl = $"{FandomApiBase}?action=query&prop=extracts|pageimages&exintro=false&explaintext=true&piprop=original&redirects=1&titles={encoded}&format=json";

            var parseTask = SafeGetStringAsync(parseUrl, ct);
            var extractTask = SafeGetStringAsync(extractUrl, ct);
            await Task.WhenAll(parseTask, extractTask);

            var parseJson = parseTask.Result;
            var extractJson = extractTask.Result;

            var detail = new WikiPageDetailDto
            {
                Title = cleanTitle,
                Url = BuildWikiUrl(cleanTitle),
                Source = "fandom-live",
                FetchedAtUtc = DateTime.UtcNow.ToString("O")
            };

            bool foundLive = false;
            var sectionMeta = new List<(string Index, int Level, string Heading, string Anchor)>();
            string? fallbackHtmlText = null;

            if (!string.IsNullOrWhiteSpace(parseJson))
            {
                using var doc = JsonDocument.Parse(parseJson);
                if (doc.RootElement.TryGetProperty("parse", out var parseEl) && parseEl.ValueKind == JsonValueKind.Object)
                {
                    foundLive = true;
                    var resolvedTitle = GetStr(parseEl, "title");
                    if (!string.IsNullOrWhiteSpace(resolvedTitle))
                    {
                        detail.Title = resolvedTitle;
                        detail.Url = BuildWikiUrl(resolvedTitle);
                    }

                    if (parseEl.TryGetProperty("sections", out var secArr) && secArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var sec in secArr.EnumerateArray())
                        {
                            var line = StripHtml(GetStr(sec, "line") ?? "");
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            int level = int.TryParse(GetStr(sec, "level"), out var lv) ? lv : 2;
                            sectionMeta.Add((
                                GetStr(sec, "index") ?? "",
                                level,
                                line,
                                GetStr(sec, "anchor") ?? line.Replace(' ', '_')
                            ));
                        }
                    }

                    if (parseEl.TryGetProperty("categories", out var catArr) && catArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var cat in catArr.EnumerateArray())
                        {
                            var rawCat = GetStr(cat, "*") ?? GetStr(cat, "category") ?? "";
                            rawCat = rawCat.Replace('_', ' ').Trim();
                            if (string.IsNullOrWhiteSpace(rawCat) ||
                                rawCat.Contains("stub", StringComparison.OrdinalIgnoreCase) ||
                                rawCat.Contains("template", StringComparison.OrdinalIgnoreCase) ||
                                rawCat.Contains("article", StringComparison.OrdinalIgnoreCase) && rawCat.Contains("need", StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (!detail.Categories.Contains(rawCat, StringComparer.OrdinalIgnoreCase))
                                detail.Categories.Add(rawCat);
                        }
                    }

                    if (parseEl.TryGetProperty("images", out var imgArr) && imgArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var img in imgArr.EnumerateArray())
                        {
                            if (img.ValueKind != JsonValueKind.String) continue;
                            var imgName = img.GetString()?.Trim() ?? "";
                            if (!string.IsNullOrWhiteSpace(imgName) && detail.Images.Count < 12)
                                detail.Images.Add(imgName);
                        }
                    }

                    if (parseEl.TryGetProperty("links", out var linkArr) && linkArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var lnk in linkArr.EnumerateArray())
                        {
                            if (lnk.ValueKind != JsonValueKind.Object) continue;
                            long ns = GetLong(lnk, "ns");
                            if (ns != 0) continue;
                            bool exists = lnk.TryGetProperty("exists", out _);
                            if (!exists) continue;
                            var target = GetStr(lnk, "*") ?? GetStr(lnk, "title") ?? "";
                            if (string.IsNullOrWhiteSpace(target) || target.Contains('/') ||
                                target.Equals(detail.Title, StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (!detail.RelatedLinks.Contains(target, StringComparer.OrdinalIgnoreCase))
                                detail.RelatedLinks.Add(target);
                            if (detail.RelatedLinks.Count >= 24) break;
                        }
                    }

                    if (parseEl.TryGetProperty("text", out var textObj) &&
                        textObj.ValueKind == JsonValueKind.Object &&
                        textObj.TryGetProperty("*", out var htmlEl) &&
                        htmlEl.ValueKind == JsonValueKind.String)
                    {
                        var rawHtml = htmlEl.GetString() ?? "";
                        fallbackHtmlText = StripWikiHtmlToText(rawHtml);
                        if (string.IsNullOrWhiteSpace(detail.ImageUrl))
                        {
                            var imgMatch = Regex.Match(rawHtml, "<img[^>]+(?:data-src|src)=\"(https://static\\.wikia\\.nocookie\\.net/[^\"]+)\"", RegexOptions.IgnoreCase);
                            if (imgMatch.Success)
                                detail.ImageUrl = WebUtility.HtmlDecode(imgMatch.Groups[1].Value);
                        }
                    }
                }
            }

            string extractText = "";
            if (!string.IsNullOrWhiteSpace(extractJson))
            {
                using var doc = JsonDocument.Parse(extractJson);
                if (doc.RootElement.TryGetProperty("query", out var qEl) &&
                    qEl.TryGetProperty("pages", out var pagesEl) &&
                    pagesEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in pagesEl.EnumerateObject())
                    {
                        if (prop.Name == "-1") continue;
                        var pageObj = prop.Value;
                        if (pageObj.ValueKind != JsonValueKind.Object) continue;

                        foundLive = true;
                        var resolvedTitle = GetStr(pageObj, "title");
                        if (!string.IsNullOrWhiteSpace(resolvedTitle))
                        {
                            detail.Title = resolvedTitle;
                            detail.Url = BuildWikiUrl(resolvedTitle);
                        }

                        extractText = (GetStr(pageObj, "extract") ?? "").Trim();

                        if (pageObj.TryGetProperty("original", out var origEl) && origEl.ValueKind == JsonValueKind.Object)
                        {
                            var imgUrl = GetStr(origEl, "source");
                            if (!string.IsNullOrWhiteSpace(imgUrl))
                                detail.ImageUrl = imgUrl;
                        }
                        break;
                    }
                }
            }

            if (foundLive)
            {
                var sourceText = !string.IsNullOrWhiteSpace(extractText) ? extractText : (fallbackHtmlText ?? "");
                detail.ContentText = sourceText;
                ParseExtractIntoSummaryAndSections(sourceText, sectionMeta, detail);

                _wikiPageCache[cacheKey] = (DateTime.UtcNow.Add(CacheTtl), detail);
                _wikiPageCache[detail.Title.ToLowerInvariant()] = (DateTime.UtcNow.Add(CacheTtl), detail);
                return detail;
            }
        }
        catch
        {
            // Fall back to curated local wiki articles below
        }

        // Fallback to local curated guide if matching
        var localMatch = GetWikiArticles(null)
            .FirstOrDefault(a =>
                a.Title.Equals(cleanTitle, StringComparison.OrdinalIgnoreCase) ||
                a.Title.Contains(cleanTitle, StringComparison.OrdinalIgnoreCase) ||
                a.Id.Equals(cleanTitle, StringComparison.OrdinalIgnoreCase));

        if (localMatch is not null)
        {
            return new WikiPageDetailDto
            {
                Title = localMatch.Title,
                Url = BuildWikiUrl(localMatch.Title),
                Summary = localMatch.Summary,
                ContentText = string.Join("\n\n", localMatch.Steps),
                Sections = localMatch.Steps.Select((s, idx) => new WikiPageSectionDto
                {
                    Index = (idx + 1).ToString(),
                    Level = 2,
                    Heading = $"Step {idx + 1}",
                    Anchor = $"step-{idx + 1}",
                    Content = s
                }).ToList(),
                Categories = new List<string> { localMatch.Category },
                RelatedLinks = localMatch.Tags,
                Source = "local-fallback",
                FetchedAtUtc = DateTime.UtcNow.ToString("O")
            };
        }

        return null;
    }

    // ==================== LIVE PLAYNC ITEM DICTIONARY API ====================

    public async Task<LiveItemSearchResponseDto> SearchLiveItemsAsync(
        string? query,
        int page = 1,
        int size = 30,
        CancellationToken ct = default)
    {
        var rawQuery = (query ?? "").Trim();
        int safePage = Math.Max(1, page);
        int safeSize = Math.Clamp(size, 1, 50);

        var mappedKeyword = rawQuery;
        if (!string.IsNullOrEmpty(rawQuery) &&
            EnglishToKoreanDictKeywords.TryGetValue(rawQuery, out var koMapped))
        {
            mappedKeyword = koMapped;
        }

        var cacheKey = $"{rawQuery.ToLowerInvariant()}|{mappedKeyword}|{safePage}|{safeSize}";
        if (_liveItemCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Data;

        try
        {
            var items = await FetchPlayNcDictPageAsync(mappedKeyword, safePage, safeSize, ct);

            // If user searched a multi-word English phrase (e.g. "Ludra Greatsword"), retry with any mapped Korean token
            if (items.Items.Count == 0 && !string.IsNullOrEmpty(rawQuery) && mappedKeyword == rawQuery)
            {
                foreach (var token in rawQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (EnglishToKoreanDictKeywords.TryGetValue(token, out var tokenKo))
                    {
                        mappedKeyword = tokenKo;
                        items = await FetchPlayNcDictPageAsync(tokenKo, safePage, safeSize, ct);
                        if (items.Items.Count > 0) break;
                    }
                }
            }

            if (items.Items.Count > 0 || string.IsNullOrEmpty(rawQuery))
            {
                var response = new LiveItemSearchResponseDto
                {
                    Source = "plaync-dict",
                    Query = rawQuery,
                    EffectiveKeyword = mappedKeyword,
                    Page = safePage,
                    Size = safeSize,
                    TotalCount = items.TotalCount,
                    Items = items.Items
                };
                _liveItemCache[cacheKey] = (DateTime.UtcNow.Add(CacheTtl), response);
                return response;
            }
        }
        catch
        {
            // Fall through to local curated items fallback
        }

        // Local fallback if API unreachable or no Korean match
        var localEntries = GetEntries("items", rawQuery, safeSize);
        var fallbackItems = localEntries.Select((e, idx) => new LiveDictItemDto
        {
            Id = 900_000 + idx,
            Name = e.Name,
            Category = e.SubCategory,
            RawCategory = e.SubCategory,
            Rarity = NormalizeRarity(e.Rarity),
            IconUrl = e.IconUrl,
            Tradable = e.Meta.TryGetValue("Tradable", out var tr) && tr.Equals("Yes", StringComparison.OrdinalIgnoreCase),
            Stats = e.Meta.Select(kv => $"{kv.Key}: {kv.Value}").ToList(),
            Source = "local-fallback"
        }).ToList();

        return new LiveItemSearchResponseDto
        {
            Source = "local-fallback",
            Query = rawQuery,
            EffectiveKeyword = mappedKeyword,
            Page = safePage,
            Size = safeSize,
            TotalCount = fallbackItems.Count,
            Items = fallbackItems
        };
    }

    private async Task<(List<LiveDictItemDto> Items, int TotalCount)> FetchPlayNcDictPageAsync(
        string keyword,
        int page,
        int size,
        CancellationToken ct)
    {
        var url = $"{PlayNcDictItemUrl}?searchKeyword={Uri.EscapeDataString(keyword)}&page={page}&size={size}";
        using var resp = await _http.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode)
            return (new List<LiveDictItemDto>(), 0);

        var body = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        var list = new List<LiveDictItemDto>(size);
        int totalCount = 0;

        if (root.TryGetProperty("pagination", out var pagEl) && pagEl.ValueKind == JsonValueKind.Object)
            totalCount = (int)GetLong(pagEl, "total");

        if (root.TryGetProperty("contents", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var name = GetStr(item, "name") ?? "";
                if (string.IsNullOrWhiteSpace(name)) continue;

                var rawCat = GetStr(item, "categoryName") ?? "";
                var friendlyCat = KoreanCategoryMap.TryGetValue(rawCat, out var mapped) ? mapped : rawCat;
                var iconUrl = NormalizePlayNcIcon(GetStr(item, "image"));

                var stats = new List<string>();
                if (item.TryGetProperty("options", out var optArr) && optArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var o in optArr.EnumerateArray())
                    {
                        if (o.ValueKind == JsonValueKind.String)
                        {
                            var val = o.GetString()?.Trim();
                            if (!string.IsNullOrWhiteSpace(val)) stats.Add(val);
                        }
                    }
                }

                list.Add(new LiveDictItemDto
                {
                    Id = GetLong(item, "id"),
                    Name = name,
                    Category = friendlyCat,
                    RawCategory = rawCat,
                    Rarity = NormalizeRarity(GetStr(item, "grade")),
                    IconUrl = iconUrl,
                    Tradable = item.TryGetProperty("tradable", out var trEl) && trEl.ValueKind == JsonValueKind.True,
                    Stats = stats,
                    Source = "plaync-dict"
                });
            }
        }

        return (list, Math.Max(totalCount, list.Count));
    }

    // ==================== LOCAL 19-CATEGORY DATABASE & CURATED GUIDES ====================

    public List<DatabaseCategorySummaryDto> GetCategories()
    {
        var list = new List<DatabaseCategorySummaryDto>(CategoryDefs.Length);
        foreach (var (id, de, en, icon) in CategoryDefs)
        {
            int count = id switch
            {
                "skills" => _catalog.SkillsCount,
                "npcs" => _catalog.MobsCount,
                _ => _curated.TryGetValue(id, out var items) ? items.Count : 0
            };

            list.Add(new DatabaseCategorySummaryDto
            {
                Id = id,
                LabelDe = de,
                LabelEn = en,
                Icon = icon,
                Count = count
            });
        }
        return list;
    }

    public List<DatabaseEntryDto> GetEntries(string category, string? query, int limit = 80, string? lang = null)
    {
        var isEn = ResolveIsEnglish(lang);
        var cat = (category ?? "items").Trim().ToLowerInvariant();
        int cap = Math.Clamp(limit, 1, 200);
        var q = (query ?? "").Trim();
        bool hasQuery = !string.IsNullOrEmpty(q);

        if (cat == "skills")
            return QuerySkills(q, hasQuery, cap, isEn);

        if (cat == "npcs")
            return QueryNpcs(q, hasQuery, cap, isEn);

        if (!_curated.TryGetValue(cat, out var seeds))
            return new List<DatabaseEntryDto>();

        var localized = seeds.Select(s => s.ToDto(isEn));

        if (!hasQuery)
            return localized.Take(cap).ToList();

        return localized
            .Where(e =>
                e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.SubCategory.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.LocationOrSource.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.Rarity.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.Meta.Any(kv => kv.Key.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                 kv.Value.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .Take(cap)
            .ToList();
    }

    public List<WikiArticleDto> GetWikiArticles(string? query, string? lang = null)
    {
        var isEn = ResolveIsEnglish(lang);
        var localized = _wiki.Select(w => w.ToDto(isEn)).ToList();

        var q = (query ?? "").Trim();
        if (string.IsNullOrEmpty(q))
            return localized;

        return localized
            .Where(a =>
                a.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.Category.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.Summary.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                a.Steps.Any(s => s.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private List<DatabaseEntryDto> QuerySkills(string q, bool hasQuery, int cap, bool isEn)
    {
        var results = new List<DatabaseEntryDto>(cap);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (skillId, skillName) in _catalog.AllSkills)
        {
            if (results.Count >= cap) break;
            var cls = _catalog.GetClassBySkillCode(skillId);
            bool isTheostone = skillId / 1_000_000 == 30;

            if (hasQuery)
            {
                bool matches = skillName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                               (cls is not null && cls.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                               (isTheostone && "theostone".Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                               skillId.ToString().Contains(q, StringComparison.OrdinalIgnoreCase);
                if (!matches) continue;
            }
            else
            {
                if (cls is null && !isTheostone) continue;
            }

            var subCat = isTheostone ? "Theostone Proc" : (cls ?? "General");
            if (!seen.Add($"{subCat}:{skillName}")) continue;

            bool isHeal = _catalog.IsHealingSkill(skillId);
            bool isDot = _catalog.IsDotSkill(skillId);
            int subDigits = skillId >= 10_000_000 ? (skillId / 10_000) % 100 : 0;
            bool isPassive = cls is not null && subDigits >= 70;

            var iconUrl = isTheostone
                ? $"{Cdn}Icon_Item_Usable_Godstone_WP_r_006.png"
                : _catalog.GetSkillIconUrl(skillId);

            string desc = isTheostone
                ? (isEn ? $"Weapon Theostone proc effect (Skill ID {skillId})." : $"Waffen-Theostone Proc-Effekt (Skill-ID {skillId}).")
                : (isEn
                    ? $"Official Aion 2 {(isPassive ? "Passive" : "Active")} skill for {subCat} (ID {skillId})."
                    : $"Offizieller Aion 2 {(isPassive ? "Passiv-" : "Aktiv-")}Skill für {subCat} (ID {skillId}).");

            results.Add(new DatabaseEntryDto
            {
                Id = $"skl-{skillId}",
                Category = "skills",
                Name = skillName,
                SubCategory = subCat,
                Rarity = isTheostone || isHeal ? "Heroic" : isPassive ? "Special" : "Unique",
                IconUrl = iconUrl,
                Description = desc,
                LocationOrSource = isTheostone
                    ? (isEn ? "Theostone Weapon Socket" : "Theostone-Waffensockel")
                    : (isEn ? $"{subCat} Skill Book / Stigma" : $"{subCat} Skillbuch / Stigma"),
                Meta = new Dictionary<string, string>
                {
                    ["SkillId"] = skillId.ToString(),
                    ["Class"] = subCat,
                    ["Type"] = isTheostone ? "Theostone" : isHeal ? "Heal" : isDot ? "DoT" : isPassive ? "Passive" : "Active"
                }
            });
        }

        return results;
    }

    private List<DatabaseEntryDto> QueryNpcs(string q, bool hasQuery, int cap, bool isEn)
    {
        var results = new List<DatabaseEntryDto>(cap);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var queryable = _catalog.AllMobs
            .Where(kv =>
            {
                if (!hasQuery) return kv.Value.IsBoss || kv.Value.IsDummy;
                return kv.Value.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       kv.Key.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       (kv.Value.IsBoss && "boss".Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                       (kv.Value.IsDummy && "dummy".Contains(q, StringComparison.OrdinalIgnoreCase));
            })
            .OrderByDescending(kv => kv.Value.IsBoss)
            .ThenBy(kv => kv.Value.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var (mobId, mob) in queryable)
        {
            if (results.Count >= cap) break;
            var fixedName = FixSpelling(mob.Name);
            if (!seen.Add(fixedName)) continue;

            string desc = mob.IsBoss
                ? (isEn ? $"Verified Aion 2 boss from game client catalog (Mob ID {mobId})." : $"Verifizierter Aion 2 Boss aus der Client-Datenbank (Mob-ID {mobId}).")
                : mob.IsDummy
                    ? (isEn ? $"Training Dummy for DPS benchmarking and rotation testing (Mob ID {mobId})." : $"Trainingspuppe für DPS-Tests und Rotationsvergleiche (Mob-ID {mobId}).")
                    : (isEn ? $"Atreia NPC / Creature (Mob ID {mobId})." : $"Atreia NPC / Gegner (Mob-ID {mobId}).");

            results.Add(new DatabaseEntryDto
            {
                Id = $"npc-{mobId}",
                Category = "npcs",
                Name = fixedName,
                SubCategory = mob.IsBoss ? "Boss" : mob.IsDummy ? "Training Dummy" : "NPC / Monster",
                Rarity = mob.IsBoss ? "Heroic" : mob.IsDummy ? "Rare" : "Unique",
                IconUrl = _catalog.ResolveBossOrNpcIconUrl(mobId, fixedName),
                Description = desc,
                LocationOrSource = mob.IsBoss ? "Sanctuary / World / Dungeon" : "Atreia Open World",
                Meta = new Dictionary<string, string>
                {
                    ["MobId"] = mobId.ToString(),
                    ["Rank"] = mob.IsBoss ? "Boss" : mob.IsDummy ? "Dummy" : "Normal"
                }
            });
        }

        return results;
    }

    // ==================== HELPERS ====================

    private bool ResolveIsEnglish(string? lang)
    {
        var effective = !string.IsNullOrWhiteSpace(lang)
            ? lang.Trim()
            : (_store?.GetSettings().Language ?? "de");
        return effective.StartsWith("en", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string?> SafeGetStringAsync(string url, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadAsStringAsync(ct);
        }
        catch
        {
            return null;
        }
    }

    private static void ParseExtractIntoSummaryAndSections(
        string text,
        List<(string Index, int Level, string Heading, string Anchor)> sectionMeta,
        WikiPageDetailDto detail)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            detail.Summary = $"Aion 2 Wiki page for {detail.Title}.";
            return;
        }

        var normalized = text.Replace("\r\n", "\n").Trim();
        var matches = ExtractHeadingRegex.Matches(normalized);

        if (matches.Count == 0)
        {
            var paragraphs = normalized
                .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToList();

            detail.Summary = paragraphs.FirstOrDefault() ?? normalized;
            if (paragraphs.Count > 1)
            {
                detail.Sections.Add(new WikiPageSectionDto
                {
                    Index = "1",
                    Level = 2,
                    Heading = "Overview",
                    Anchor = "overview",
                    Content = string.Join("\n\n", paragraphs.Skip(1))
                });
            }
            return;
        }

        // Intro is everything before first heading
        var intro = normalized[..matches[0].Index].Trim();
        detail.Summary = !string.IsNullOrWhiteSpace(intro)
            ? intro
            : $"Aion 2 Wiki reference for {detail.Title}.";

        for (int i = 0; i < matches.Count; i++)
        {
            var m = matches[i];
            var eqCount = m.Groups[1].Value.Length;
            var heading = m.Groups[2].Value.Trim();
            int start = m.Index + m.Length;
            int end = (i + 1 < matches.Count) ? matches[i + 1].Index : normalized.Length;
            var content = normalized[start..end].Trim();

            var meta = sectionMeta.FirstOrDefault(s =>
                s.Heading.Equals(heading, StringComparison.OrdinalIgnoreCase));

            detail.Sections.Add(new WikiPageSectionDto
            {
                Index = !string.IsNullOrWhiteSpace(meta.Index) ? meta.Index : (i + 1).ToString(),
                Level = meta.Level > 0 ? meta.Level : eqCount,
                Heading = heading,
                Anchor = !string.IsNullOrWhiteSpace(meta.Anchor) ? meta.Anchor : heading.Replace(' ', '_'),
                Content = content
            });
        }
    }

    private static string StripWikiHtmlToText(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        // Remove script, style, table of contents, edit links, and navboxes
        var clean = Regex.Replace(html, "<(script|style|noscript)[^>]*>.*?</\\1>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        clean = Regex.Replace(clean, "<span[^>]*class=\"[^\"]*mw-editsection[^\"]*\"[^>]*>.*?</span>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        clean = Regex.Replace(clean, "<div[^>]*id=\"toc\"[^>]*>.*?</div>\\s*</div>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        // Convert h2/h3/h4 headings into MediaWiki heading markers so ParseExtractIntoSummaryAndSections splits cleanly
        clean = Regex.Replace(clean, "<h([2-4])[^>]*>(.*?)</h\\1>", m =>
        {
            int lvl = int.TryParse(m.Groups[1].Value, out var n) ? n : 2;
            var eq = new string('=', lvl);
            var inner = StripHtml(m.Groups[2].Value).Replace("[]", "").Trim();
            return string.IsNullOrWhiteSpace(inner) ? "\n" : $"\n\n{eq} {inner} {eq}\n\n";
        }, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        clean = Regex.Replace(clean, "<li[^>]*>", "\n• ", RegexOptions.IgnoreCase);
        clean = Regex.Replace(clean, "</(p|div|li|tr|br)>", "\n", RegexOptions.IgnoreCase);
        clean = Regex.Replace(clean, "<br\\s*/?>", "\n", RegexOptions.IgnoreCase);
        clean = HtmlTagRegex.Replace(clean, " ");
        clean = WebUtility.HtmlDecode(clean);
        var lines = clean
            .Split('\n')
            .Select(l => MultiWhitespaceRegex.Replace(l, " ").Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l) && l != "Contents");
        return string.Join("\n\n", lines);
    }

    private static string StripHtml(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var noTags = HtmlTagRegex.Replace(raw, "");
        return MultiWhitespaceRegex.Replace(WebUtility.HtmlDecode(noTags), " ").Trim();
    }

    private static string BuildWikiUrl(string title) =>
        FandomWikiBase + Uri.EscapeDataString((title ?? "").Trim().Replace(' ', '_'));

    private static string ClassifyWikiTitle(string title)
    {
        var t = (title ?? "").ToLowerInvariant();
        if (t.Contains("abyss") || t.Contains("siege") || t.Contains("pvp") || t.Contains("arena")) return "Abyss & PvP";
        if (t.Contains("boss") || t.Contains("ludra") || t.Contains("tahabata") || t.Contains("dungeon") || t.Contains("sanctuary")) return "Dungeons & Bosses";
        if (t.Contains("class") || t.Contains("gladiator") || t.Contains("templar") || t.Contains("sorcerer") || t.Contains("cleric") || t.Contains("assassin") || t.Contains("ranger") || t.Contains("chanter") || t.Contains("spiritmaster") || t.Contains("brawler")) return "Classes";
        if (t.Contains("daevanion") || t.Contains("arcana") || t.Contains("stigma") || t.Contains("soul")) return "Progression";
        if (t.Contains("title") || t.Contains("achievement") || t.Contains("pet") || t.Contains("wing")) return "Collections";
        return "Aion 2 Wiki";
    }

    private static string NormalizeRarity(string? raw)
    {
        var r = (raw ?? "Unique").Trim();
        if (r.Equals("Epic", StringComparison.OrdinalIgnoreCase) || r.Equals("Heroic", StringComparison.OrdinalIgnoreCase))
            return "Heroic";
        if (r.Equals("Unique", StringComparison.OrdinalIgnoreCase))
            return "Unique";
        if (r.Equals("Special", StringComparison.OrdinalIgnoreCase) || r.Equals("Legend", StringComparison.OrdinalIgnoreCase))
            return "Special";
        if (r.Equals("Rare", StringComparison.OrdinalIgnoreCase))
            return "Rare";
        return "Common";
    }

    private static string NormalizePlayNcIcon(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return $"{Cdn}Icon_WP_GS_0108_T06.png";
        var s = raw.Trim();
        if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return s;
        return Cdn + s.TrimStart('/');
    }

    private static string FixSpelling(string name) =>
        (name ?? "").Replace("Tahavatha", "Tahabata", StringComparison.OrdinalIgnoreCase);

    private static string? GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long GetLong(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n)) return n;
        if (v.ValueKind == JsonValueKind.String && long.TryParse(v.GetString(), out var s)) return s;
        return 0;
    }

    // ==================== CURATED AUTHENTIC AION 2 CATEGORIES (100% EN/DE + VERIFIED ICONS) ====================

    private sealed record BilingualEntrySeed(
        string Id,
        string Category,
        string Name,
        string SubCategory,
        string Rarity,
        string IconUrl,
        string DescriptionEn,
        string DescriptionDe,
        string SourceEn,
        string SourceDe,
        Dictionary<string, string> Meta)
    {
        public DatabaseEntryDto ToDto(bool isEn) => new()
        {
            Id = Id,
            Category = Category,
            Name = Name,
            SubCategory = SubCategory,
            Rarity = Rarity,
            IconUrl = IconUrl,
            Description = isEn ? DescriptionEn : DescriptionDe,
            LocationOrSource = isEn ? SourceEn : SourceDe,
            Meta = new Dictionary<string, string>(Meta, StringComparer.OrdinalIgnoreCase)
        };
    }

    private sealed record BilingualWikiSeed(
        string Id,
        string TitleEn,
        string TitleDe,
        string Category,
        string SummaryEn,
        string SummaryDe,
        List<string> StepsEn,
        List<string> StepsDe,
        List<string> Tags)
    {
        public WikiArticleDto ToDto(bool isEn) => new()
        {
            Id = Id,
            Title = isEn ? TitleEn : TitleDe,
            Category = Category,
            Summary = isEn ? SummaryEn : SummaryDe,
            Steps = isEn ? StepsEn : StepsDe,
            Tags = Tags
        };
    }

    private static BilingualEntrySeed Seed(
        string id,
        string category,
        string name,
        string subCategory,
        string rarity,
        string iconUrl,
        string descEn,
        string descDe,
        string srcEn,
        string srcDe,
        params (string Key, string Value)[] meta)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in meta) dict[k] = v;
        return new BilingualEntrySeed(id, category, name, subCategory, rarity, iconUrl, descEn, descDe, srcEn, srcDe, dict);
    }

    private static Dictionary<string, List<BilingualEntrySeed>> BuildCuratedCategories()
    {
        return new Dictionary<string, List<BilingualEntrySeed>>(StringComparer.OrdinalIgnoreCase)
        {
            ["items"] = new()
            {
                Seed("itm-ebony-dragon-gs", "items", "Splendent Ebony Dragon Lord's Greatsword", "Weapon (Greatsword)", "Heroic", $"{Cdn}Icon_WP_GS_0110_T05.png",
                    "Top-tier Heroic greatsword with Exceed +5 scaling, high Attack & Critical Hit, 4 Manastone sockets and a Theostone slot.",
                    "Top-Tier Heroic-Zweihandschwert mit Exceed +5 Skalierung, hohem Angriff & Krit, 4 Manastone-Sockeln und Theostone-Slot.",
                    "Abyssal Forge / Dragon Lord Crafting", "Abyssal Forge / Drachenlord-Handwerk",
                    ("ItemLevel", "102 (+57)"), ("MaxEnhance", "+15 / Exceed +5"), ("Class", "Gladiator / Templar")),
                Seed("itm-ludra-gs", "items", "Ludra's Abyssal Greatsword", "Weapon (Greatsword)", "Heroic", $"{Cdn}Icon_WP_GS_0108_T06.png",
                    "Sanctuary endgame greatsword dropped in Abyssal Forge: Ludra with strong Boss Damage & Soul Binding potential.",
                    "Endgame-Zweihandschwert aus Abyssal Forge: Ludra mit starkem Boss-Schaden & Soul-Binding-Potential.",
                    "Abyssal Forge: Ludra (10-Player Sanctuary)", "Abyssal Forge: Ludra (10-Spieler Sanctuary)",
                    ("ItemLevel", "102"), ("MaxEnhance", "+15 / Exceed +5"), ("Class", "Gladiator / Templar")),
                Seed("itm-ludra-orb", "items", "Ludra's Abyssal Orb", "Weapon (Orb)", "Heroic", $"{Cdn}Icon_WP_OR_0108_T06.png",
                    "Heroic caster orb featuring high Magic Attack, Combat Speed and Soul Binding synergy for Sorcerer & Spiritmaster.",
                    "Heroic-Kugel mit hohem Magieangriff, Kampfgeschwindigkeit und Soul-Binding-Synergie für Sorcerer & Spiritmaster.",
                    "Abyssal Forge: Ludra (10-Player Sanctuary)", "Abyssal Forge: Ludra (10-Spieler Sanctuary)",
                    ("ItemLevel", "102"), ("MaxEnhance", "+15 / Exceed +5"), ("Class", "Sorcerer / Spiritmaster")),
                Seed("itm-nahma-mace", "items", "Nahma's Radiant Warhammer", "Weapon (Mace)", "Heroic", $"{Cdn}Icon_WP_MA_0108_T06.png",
                    "World Boss healing mace with strong Healing Boost and shield throughput for Cleric & Chanter.",
                    "World-Boss-Streitkolben mit starkem Heilungsbonus und Gruppen-Schild-Synergie für Cleric & Chanter.",
                    "Guardian Lord Nahma (Middle Reshanta)", "Guardian Lord Nahma (Mittleres Reshanta)",
                    ("ItemLevel", "98"), ("MaxEnhance", "+15 / Exceed +4"), ("Class", "Cleric / Chanter")),
                Seed("itm-ludra-cestus", "items", "Ludra's Forged Gauntlets", "Weapon (Gauntlets)", "Heroic", $"{Cdn}Icon_WP_GT_0108_T06.png",
                    "Sanctuary Brawler gauntlets tuned for fast burst combos and multi-hit scaling.",
                    "Sanctuary-Brawler-Handschuhe für schnelle Burst-Kombos und Multi-Hit-Skalierung.",
                    "Abyssal Forge: Ludra", "Abyssal Forge: Ludra",
                    ("ItemLevel", "102"), ("MaxEnhance", "+15 / Exceed +5"), ("Class", "Brawler")),
                Seed("itm-submerged-bow", "items", "Submerged Temple Longbow", "Weapon (Bow)", "Unique", $"{Cdn}Icon_WP_BW_0108_T06.png",
                    "Transcendence longbow with high Critical Hit and Multi-Hit Chance.",
                    "Transcendence-Langbogen mit hoher Krit- und Multi-Hit-Chance.",
                    "Submerged Life Temple (Conquest / Transcendence)", "Submerged Life Temple (Conquest / Transcendence)",
                    ("ItemLevel", "92"), ("MaxEnhance", "+15"), ("Class", "Ranger")),
                Seed("itm-tahabata-dagger", "items", "Tahabata's Flame Dagger", "Weapon (Dagger)", "Heroic", $"{Cdn}Icon_WP_DA_0108_T06.png",
                    "Iconic fire-forged Heroic dagger prized for high attack speed and back-attack critical strikes.",
                    "Legendärer feuergeschmiedeter Heroic-Dolch für hohe Angriffsgeschwindigkeit und Back-Attack-Krits.",
                    "Tahabata Raid / Endgame Drop", "Tahabata Raid / Endgame-Drop",
                    ("ItemLevel", "100"), ("MaxEnhance", "+15 / Exceed +5"), ("Class", "Assassin")),
                Seed("itm-amplify-stone", "items", "Amplify Stone (Heroic)", "Enhancement Material", "Heroic", $"{Cdn}Icon_Item_Enchant_Amplify_A_001.png",
                    "Required for Exceed / Amplification ranks beyond +15 on Heroic weapons and armor.",
                    "Material für Exceed / Amplification-Stufen nach +15 auf Heroic-Waffen und -Rüstungen.",
                    "Abyssal Forge / World Boss / Black Market", "Abyssal Forge / World Boss / Schwarzmarkt",
                    ("Usage", "Post-+15 Exceed"), ("Tradable", "Yes")),
                Seed("itm-nua-scheme", "items", "Theostone: Nua's Scheme", "Weapon Theostone", "Heroic", $"{Cdn}Icon_Item_Usable_Godstone_WP_r_006.png",
                    "Endgame Heroic weapon Theostone that triggers powerful elemental burst procs on attack.",
                    "Endgame Heroic-Waffen-Theostone mit starkem Elementar-Burst-Proc bei Angriffen.",
                    "Shugo Black Market / Abyssal Forge", "Shugo-Schwarzmarkt / Abyssal Forge",
                    ("Slot", "Weapon Theostone"), ("Tier", "Heroic")),
                Seed("itm-abyss-ring", "items", "Guardian Commander's Abyss Ring", "Accessory (Ring)", "Heroic", $"{Cdn}Icon_ACC_Ring_0025.png",
                    "PvPvE Heroic ring with Attack Power, PvP Damage Boost and accessory Soulstone sockets.",
                    "PvPvE Heroic-Ring mit Angriffskraft, PvP-Schadensverstärkung und Accessoire-Soulstone-Sockeln.",
                    "Abyss Point Quartermaster / Reshanta", "Abyss-Quartiermeister / Reshanta",
                    ("Slot", "Ring"), ("Sockets", "Abyssal Soulstone"))
            },
            ["sets"] = new()
            {
                Seed("set-ludra-plate", "sets", "Abyssal Forge Vanguard (Plate)", "Sanctuary Raid Set (5pc)", "Heroic", $"{Cdn}Icon_Equip_AR_L_Zikel_01_Torso.png",
                    "2pc: +180 Attack Power · 4pc: +8% Boss Damage · 5pc: Forgefire proc on Critical Hits.",
                    "2pc: +180 Angriffskraft · 4pc: +8% Boss-Schaden · 5pc: Schmiedefeuer-Proc bei kritischen Treffern.",
                    "Abyssal Forge: Ludra", "Abyssal Forge: Ludra",
                    ("ArmorType", "Plate"), ("Pieces", "5"), ("Mode", "PvE BiS")),
                Seed("set-ludra-cloth", "sets", "Abyssal Forge Arcanist (Cloth)", "Sanctuary Raid Set (5pc)", "Heroic", $"{Cdn}Icon_GM_0079_T06_Torso.png",
                    "2pc: +6% Combat Speed · 4pc: +9% Skill Crit Damage · 5pc: Aether Echo restores 12% MP.",
                    "2pc: +6% Kampfgeschwindigkeit · 4pc: +9% Skill-Kritschaden · 5pc: Aether-Echo stellt 12% MP wieder her.",
                    "Abyssal Forge: Ludra", "Abyssal Forge: Ludra",
                    ("ArmorType", "Cloth"), ("Pieces", "5"), ("Mode", "PvE BiS")),
                Seed("set-reshanta-conqueror", "sets", "Guardian / Archon Commander (Abyss PvP)", "Abyss PvP Set (5pc)", "Heroic", $"{Cdn}Icon_WP_GS_Moon_01.png",
                    "2pc: +6% PvP Damage Boost · 4pc: +8% PvP Defense & CC Resist · 5pc: +12% Abyss Movement Speed.",
                    "2pc: +6% PvP-Schaden · 4pc: +8% PvP-Verteidigung & CC-Resistenz · 5pc: +12% Tempo im Abyss.",
                    "Abyss Point Quartermaster / Artifact Siege", "Abyss-Quartiermeister / Artifact Siege",
                    ("ArmorType", "All Classes"), ("Pieces", "5"), ("Mode", "PvP BiS")),
                Seed("set-transcendence-warden", "sets", "Tidebound Transcendence Set", "Dungeon Set (4pc)", "Unique", $"{Cdn}Icon_GM_0071_T06_Torso.png",
                    "2pc: +140 Accuracy · 4pc: +5% PvE Damage & +1,200 Max HP. Ideal progression bridge into Ludra.",
                    "2pc: +140 Präzision · 4pc: +5% PvE-Schaden & +1.200 Max HP. Ideales Übergangsset vor Ludra.",
                    "Submerged Life Temple / Draupnir Cave", "Submerged Life Temple / Draupnir-Höhle",
                    ("ArmorType", "All Classes"), ("Pieces", "4"), ("Mode", "Progression")),
                Seed("set-punishing-overture", "sets", "Punishing Overture (Arcana 4pc)", "Arcana Set Bonus", "Heroic", $"{Cdn}Icon_Currency_Get_Title_05_001.png",
                    "4pc Arcana Set: +8% Critical Damage and +1 level to core class burst skills.",
                    "4pc Arcana-Set: +8% Kritischer Schaden und +1 Stufe auf Kern-Burst-Skills.",
                    "Sanctuary / Transcendence / Field Boss", "Sanctuary / Transcendence / Field Boss",
                    ("Type", "Arcana 4+2"), ("Bonus", "+8% Crit Dmg"))
            },
            ["recipes"] = new()
            {
                Seed("rec-superior-food", "recipes", "Empyrean Roast Platter (Heroic)", "Cooking Lv.45", "Heroic", $"{Cdn}Icon_Currency_Box_Normal_Epic_02.png",
                    "30m Raid Food: +110 Attack Power, +75 Critical Hit, +1,400 Max HP.",
                    "30-Min Raid-Food: +110 Angriffskraft, +75 Kritischer Treffer, +1.400 Max HP.",
                    "Sanctum / Pandaemonium Culinary Master", "Sanctum / Pandaemonium Kochmeister",
                    ("Profession", "Cooking"), ("Duration", "30m")),
                Seed("rec-combat-scroll", "recipes", "Greater Scroll of Combat Speed", "Alchemy Lv.40", "Unique", $"{Cdn}Icon_Item_Usable_Scroll_AttackSpeed_A_002.png",
                    "Increases Attack & Cast Speed by +12% for 15 minutes.",
                    "Erhöht Angriffs- & Zaubergeschwindigkeit 15 Minuten lang um +12%.",
                    "Alchemy Guild / Supply Requests", "Alchemie-Gilde / Supply Requests",
                    ("Profession", "Alchemy"), ("Duration", "15m")),
                Seed("rec-amplify-craft", "recipes", "Refined Amplify Crystal", "Smithing Lv.45", "Heroic", $"{Cdn}Icon_Item_Enchant_Amplify_A_004.png",
                    "Transmutes 10x Abyssal Ore + 4x Empyrean Essence into 1x Heroic Amplify Stone.",
                    "Wandelt 10x Abyssal Ore + 4x Empyrean Essence in 1x Heroic Amplify Stone um.",
                    "Blacksmithing Master / Field Boss Drop", "Schmiedemeister / Field-Boss-Drop",
                    ("Profession", "Smithing"), ("Output", "Amplify Stone")),
                Seed("rec-healing-serum", "recipes", "Abyssal Recovery Serum", "Alchemy Lv.45", "Unique", $"{Cdn}Icon_Item_Usable_Potion_HP_Dot_A_002.png",
                    "Instantly restores 8,500 HP & 3,200 MP (30s cooldown).",
                    "Stellt sofort 8.500 HP & 3.200 MP wieder her (30s Abklingzeit).",
                    "Alchemy Master", "Alchemie-Meister",
                    ("Profession", "Alchemy"), ("Cooldown", "30s")),
                Seed("rec-manastone-synth", "recipes", "Superior Manastone Synthesis", "Handicrafting Lv.45", "Unique", $"{Cdn}Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_003.png",
                    "Combines 3x Intermediate Manastones into 1x selectable Superior Manastone.",
                    "Kombiniert 3x Mittlere Manastones zu 1x Superior Manastone nach Wahl.",
                    "Handicrafting Guild", "Handwerksgilde",
                    ("Profession", "Handicrafting"), ("SuccessRate", "100%"))
            },
            ["quests"] = new()
            {
                Seed("qst-campaign-sanctuary", "quests", "Echoes of the Abyssal Forge", "Campaign Quest (Lv.45)", "Heroic", $"{Cdn}Icon_WP_GS_0108_T06.png",
                    "Unlocks entry into the 10-player Sanctuary Raid 'Abyssal Forge: Ludra'.",
                    "Schaltet den Zugang zum 10-Spieler Sanctuary Raid 'Abyssal Forge: Ludra' frei.",
                    "Reshanta Command Post", "Reshanta Kommandoposten",
                    ("Type", "Campaign"), ("Reward", "Sanctuary Attunement + 2x Amplify Stone")),
                Seed("qst-duty-daily", "quests", "Atreian Duty Missions (5/Day)", "Daily Quest", "Unique", $"{Cdn}Icon_Currency_Box_Normal_Epic_02.png",
                    "Primary daily source of Kinah, Empyrean Traces, and Soul Binding Codices.",
                    "Wichtigste tägliche Quelle für Kinah, Empyrean Traces und Soul-Binding-Codizes.",
                    "Duty Board (Sanctum / Pandaemonium)", "Duty Board (Sanctum / Pandaemonium)",
                    ("Cadence", "Daily (5x)"), ("Reward", "Empyrean Traces + Soul Codex")),
                Seed("qst-daevanion-awaken", "quests", "Trial of the Six Empyrean Lords", "Progression Quest", "Heroic", $"{Cdn}Icon_Currency_Get_Title_05_001.png",
                    "Unlocks all 6 Empyrean Lord Daevanion boards (Nezekan, Zikel, Vaizel, Triniel, Azphel, Ariel).",
                    "Öffnet alle 6 Daevanion-Boards (Nezekan, Zikel, Vaizel, Triniel, Azphel, Ariel).",
                    "Hall of Destiny", "Halle des Schicksals",
                    ("Type", "System Unlock"), ("Reward", "6 Daevanion Boards + 20 Traces")),
                Seed("qst-arcana-attune", "quests", "Whispers of the Six Arcanas", "System Unlock Quest", "Unique", $"{Cdn}Icon_ACC_ER_Sun_08.png",
                    "Unlocks all 6 Arcana slots (Chalice, Parchment, Compass, Bell, Mirror, Scales).",
                    "Schaltet alle 6 Arcana-Slots (Chalice, Parchment, Compass, Bell, Mirror, Scales) frei.",
                    "Arcana Scholar", "Arcana-Gelehrter",
                    ("Type", "System Unlock"), ("Reward", "Starter Arcana Set")),
                Seed("qst-abyss-weekly", "quests", "Balaur Stronghold Suppression", "Weekly Abyss Quest", "Heroic", $"{Cdn}Icon_WP_GS_Moon_01.png",
                    "Defeat Balaur commanders and secure artifacts in Lower/Middle Reshanta.",
                    "Besiege Balaur-Kommandanten und sichere Artefakte in Lower/Middle Reshanta.",
                    "Reshanta Fortress", "Reshanta Festung",
                    ("Cadence", "Weekly"), ("Reward", "45,000 AP + Abyssal Medals"))
            },
            ["achievements"] = new()
            {
                Seed("ach-ludra-slayer", "achievements", "Sovereign of the Forge", "Sanctuary Raid", "Heroic", $"{Cdn}Icon_Currency_Get_Title_05_001.png",
                    "Defeat Ludra in the 10-player Sanctuary Raid without a full party wipe.",
                    "Besiege Ludra im 10-Spieler Sanctuary Raid ohne Gruppen-Wipe.",
                    "Abyssal Forge: Ludra", "Abyssal Forge: Ludra",
                    ("Points", "500"), ("Reward", "Title 'Forgebreaker' (+45 ATK)")),
                Seed("ach-soulbind-master", "achievements", "100% Soul Binding Mastery", "Gear Mastery", "Heroic", $"{Cdn}Icon_Item_Enchant_Soulselect_A_001.png",
                    "Reach 100.0% Soul Binding Rate across your weapon and core Heroic armor pieces.",
                    "Erreiche 100,0% Soul Binding Rate auf Hauptwaffe und Heroic-Kernrüstung.",
                    "Character Progression", "Charakter-Fortschritt",
                    ("Points", "300"), ("Reward", "5x Soul Codex")),
                Seed("ach-transcend-10", "achievements", "Beyond Mortal Limits", "Transcendence", "Unique", $"{Cdn}Icon_WP_OR_SF_01.png",
                    "Clear any Transcendence Dungeon at Stage 10 within the par timer.",
                    "Schließe einen Transcendence Dungeon auf Stufe 10 innerhalb des Zeitlimits ab.",
                    "Transcendence Dungeons", "Transcendence Dungeons",
                    ("Points", "350"), ("Reward", "Heroic Arcana Selector")),
                Seed("ach-arena-gladiator", "achievements", "Undefeated of Solitude", "PvP Arena", "Heroic", "/assets/classes/gladiator.png",
                    "Win 50 ranked matches in the Arena of Solitude.",
                    "Gewinne 50 gewertete Matches in der Arena of Solitude.",
                    "Arena of Solitude", "Arena of Solitude",
                    ("Points", "400"), ("Reward", "Title 'Solitude Champion' (+35 PvP ATK)")),
                Seed("ach-daevanion-master", "achievements", "Vessel of the Empyrean", "Daevanion", "Unique", $"{Cdn}Icon_ACC_ER_0088.png",
                    "Unlock 600 cumulative Daevanion nodes across all Empyrean Lord boards.",
                    "Schalte insgesamt 600 Daevanion-Knoten über alle Boards frei.",
                    "Daevanion System", "Daevanion-System",
                    ("Points", "250"), ("Reward", "+2% All Stats Permanent"))
            },
            ["regions"] = new()
            {
                Seed("reg-reshanta", "regions", "Reshanta (Lower / Middle / Upper Abyss)", "PvPvE Endgame Zone", "Heroic", $"{Cdn}Icon_WingB_021.png",
                    "Central aerial combat & siege zone with Artifact Sieges, Watcher Kaira, Guardian Lord Nahma, and Field Bosses.",
                    "Zentrale Luftkampf- & Belagerungszone mit Artifact Sieges, Watcher Kaira, Guardian Lord Nahma und Fieldbossen.",
                    "Abyss Portal", "Abyss-Portal",
                    ("Level", "45+"), ("PvP", "Open PvPvE")),
                Seed("reg-verteron", "regions", "Verteron & Poeta", "Elyos Territory", "Rare", $"{Cdn}Icon_WingB_005.png",
                    "Core Elyos region with Verteron Field Boss, gathering nodes, and Expedition entrances.",
                    "Elyos-Kernregion mit Verteron Field Boss, Handwerks-Quellen und Expedition-Zugängen.",
                    "Elysea", "Elysea",
                    ("Level", "1-35"), ("Faction", "Elyos")),
                Seed("reg-altgard", "regions", "Altgard & Ishalgen", "Asmodian Territory", "Rare", $"{Cdn}Icon_WingB_010.png",
                    "Core Asmodian territory surrounding Altgard Fortress with Field Bosses and supply routes.",
                    "Asmodian-Kernregion rund um die Festung Altgard mit Fieldbossen und Supply-Routen.",
                    "Asmodae", "Asmodae",
                    ("Level", "1-35"), ("Faction", "Asmodian")),
                Seed("reg-eltnen", "regions", "Eltnen Desert", "Mid-High Zone (Elyos)", "Unique", $"{Cdn}Icon_WingB_015.png",
                    "Desert frontier featuring Spacetime Rifts, Eltnen Field Boss, and access to Submerged Life Temple.",
                    "Wüstenregion mit Spacetime Rifts, Eltnen Field Boss und Zugang zum Submerged Life Temple.",
                    "Elysea", "Elysea",
                    ("Level", "35-45"), ("Rifts", "Active")),
                Seed("reg-morheim", "regions", "Morheim Ice Fortress", "Mid-High Zone (Asmodian)", "Unique", $"{Cdn}Icon_WingB_020.png",
                    "Frozen Asmodian stronghold with Morheim Field Boss, Rift invasions, and Krao Cave entrance.",
                    "Eisige Asmodian-Front mit Morheim Field Boss, Rift-Invasionen und Krao-Cave-Zugang.",
                    "Asmodae", "Asmodae",
                    ("Level", "35-45"), ("Rifts", "Active"))
            },
            ["dungeons"] = new()
            {
                Seed("dng-ludra", "dungeons", "Abyssal Forge: Ludra", "10-Player Sanctuary Raid", "Heroic", $"{Cdn}Icon_WP_GS_0108_T06.png",
                    "Three-boss endgame Sanctuary Raid (Rahu -> Ketu -> Ludra). Drops Heroic weapons, armor, Amplify Stones, and Arcana sets.",
                    "Dreistufiger Endgame-Raid (Rahu -> Ketu -> Ludra). Droppt Heroic-Waffen, Rüstungen, Amplify Stones und Arcana-Sets.",
                    "Weekly Lockout (Wed 15:00 UTC)", "Wöchentlicher Reset (Mi 15:00 UTC)",
                    ("PartySize", "10"), ("Bosses", "Rahu, Ketu, Ludra"), ("RecommendedCP", "18,000+")),
                Seed("dng-submerged", "dungeons", "Submerged Life Temple", "4-Player Expedition / Transcendence", "Unique", $"{Cdn}Icon_WP_BW_0108_T06.png",
                    "Available in Exploration, Conquest, and Transcendence tiers. Primary source of Unique gear & Soul Codex.",
                    "Verfügbar in Exploration, Conquest und Transcendence. Top-Quelle für Unique-Ausrüstung & Soul Codex.",
                    "Daily Conquest / Weekly Transcendence", "Tägl. Conquest / Wöchentl. Transcendence",
                    ("PartySize", "4"), ("FinalBoss", "Tidebound Warden"), ("RecommendedCP", "11,500+")),
                Seed("dng-draupnir", "dungeons", "Draupnir Cave (Transcendence)", "4-Player Transcendence", "Heroic", $"{Cdn}Icon_WP_DA_0108_T06.png",
                    "Scaling Transcendence stages culminating in Commander Bakarma. Drops Heroic accessories & Potential Stones.",
                    "Skalierende Transcendence-Stufen mit Commander Bakarma als Endboss. Droppt Heroic-Accessoires & Potential Stones.",
                    "Weekly Transcendence", "Wöchentliche Transcendence",
                    ("PartySize", "4"), ("FinalBoss", "Commander Bakarma"), ("RecommendedCP", "14,000+")),
                Seed("dng-krao", "dungeons", "Krao Cave", "4-Player Expedition Conquest", "Unique", $"{Cdn}Icon_WP_GT_0108_T06.png",
                    "Fast daily Conquest clear for Manastones, Kinah, and crafting materials.",
                    "Schneller täglicher Conquest-Run für Manastones, Kinah und Handwerksmaterialien.",
                    "Daily Conquest", "Täglicher Conquest",
                    ("PartySize", "4"), ("Duration", "~8 min"), ("RecommendedCP", "9,500+")),
                Seed("dng-nightmare", "dungeons", "Nightmare Challenge", "Solo / 4-Player Boss Rush", "Heroic", $"{Cdn}Icon_WP_OR_0108_T06.png",
                    "Weekly boss rush awarding Stigma Shards, Abyssal Soulstones, and leaderboard rewards.",
                    "Wöchentliche Boss-Herausforderung für Stigma Shards, Abyssal Soulstones und Ranglisten-Belohnungen.",
                    "Weekly (3 Entries)", "Wöchentlich (3 Einträge)",
                    ("PartySize", "1-4"), ("Rewards", "Stigma Shards + Soulstones"))
            },
            ["supply-requests"] = new()
            {
                Seed("sup-regular-ore", "supply-requests", "Regular Supply: Abyssal Ore Delivery", "Regular Supply (Daily)", "Unique", $"{Cdn}Icon_Currency_Box_Normal_Epic_02.png",
                    "Deliver 20x Abyssal Ore to the faction quartermaster for Kinah & Potential Stones.",
                    "Liefere 20x Abyssal Ore an den Fraktions-Quartiermeister für Kinah & Potential Stones.",
                    "Sanctum / Pandaemonium Supply Officer", "Sanctum / Pandaemonium Versorgungsoffizier",
                    ("Type", "Regular"), ("Reward", "280,000 Kinah + 2x Potential Stone")),
                Seed("sup-emergency-forge", "supply-requests", "Emergency Supply: Forge Reinforcement", "Emergency Supply", "Heroic", $"{Cdn}Icon_Item_Enchant_Amplify_A_003.png",
                    "Time-limited emergency request with elevated chance for Heroic Amplify Stones.",
                    "Zeitlich begrenzter Notfall-Auftrag mit erhöhter Chance auf Heroic Amplify Stones.",
                    "Reshanta Forward Base", "Reshanta Vorposten",
                    ("Type", "Emergency"), ("Reward", "1x Amplify Stone + 500,000 Kinah")),
                Seed("sup-alchemy-elixir", "supply-requests", "Regular Supply: Combat Elixirs", "Regular Supply (Daily)", "Unique", $"{Cdn}Icon_Item_Usable_Potion_HP_Dot_A_002.png",
                    "Provide 10x Recovery Serums for Empyrean Traces & crafting XP.",
                    "Stelle 10x Recovery Serums bereit für Empyrean Traces & Handwerks-EP.",
                    "Supply Board", "Versorgungsbrett",
                    ("Type", "Regular"), ("Reward", "6x Empyrean Trace")),
                Seed("sup-emergency-rift", "supply-requests", "Emergency Supply: Spacetime Shards", "Emergency Supply", "Heroic", $"{Cdn}Icon_ACC_ER_Sun_08.png",
                    "Appears following Spacetime Rifts with high Soul Codex & Abyss Point payouts.",
                    "Erscheint nach Spacetime Rifts — sehr hohe Belohnung an Soul-Codex-Seiten & AP.",
                    "Rift Quartermaster", "Rift-Quartiermeister",
                    ("Type", "Emergency"), ("Reward", "2x Soul Codex + 4,500 AP"))
            },
            ["titles"] = new()
            {
                Seed("tit-forgebreaker", "titles", "Forgebreaker", "Attack Title", "Heroic", $"{Cdn}Icon_Currency_Get_Title_05_001.png",
                    "Equip: +45 Attack Power, +3% Boss Damage · Own: +15 Attack Power.",
                    "Ausgerüstet: +45 Angriffskraft, +3% Boss-Schaden · Besitz: +15 Angriffskraft.",
                    "Abyssal Forge: Ludra Clear", "Abyssal Forge: Ludra Abschluss",
                    ("Category", "Attack"), ("BestFor", "All DPS")),
                Seed("tit-empyrean-vanguard", "titles", "Empyrean Vanguard", "Attack Title", "Unique", $"{Cdn}Icon_Currency_Get_Title_05_001.png",
                    "Equip: +32 Critical Hit, +2% Combat Speed · Own: +10 Critical Hit.",
                    "Ausgerüstet: +32 Kritischer Treffer, +2% Kampfgeschwindigkeit · Besitz: +10 Krit.",
                    "Daeva Pass / Expedition Mastery", "Daeva Pass / Expedition-Meisterschaft",
                    ("Category", "Attack"), ("BestFor", "Melee / Ranger")),
                Seed("tit-bastion-light", "titles", "Bastion of Nezekan", "Defense Title", "Heroic", "/assets/classes/templar.png",
                    "Equip: +650 Max HP, +4% Damage Reduction · Own: +180 Max HP.",
                    "Ausgerüstet: +650 Max HP, +4% Schadensreduktion · Besitz: +180 Max HP.",
                    "World Bosses / Artifact Siege", "World Bosse / Artifact Siege",
                    ("Category", "Defense"), ("BestFor", "Templar / Cleric")),
                Seed("tit-solitude-champ", "titles", "Champion of Solitude", "Attack Title", "Heroic", "/assets/classes/assassin.png",
                    "Equip: +40 PvP Attack, +120 Accuracy · Own: +15 PvP Attack.",
                    "Ausgerüstet: +40 PvP-Angriff, +120 Präzision · Besitz: +15 PvP-Angriff.",
                    "Arena of Solitude Season Rank", "Arena of Solitude Saisonrang",
                    ("Category", "Attack"), ("BestFor", "PvP / Abyss")),
                Seed("tit-shugo-tycoon", "titles", "Shugo Gold Tycoon", "Etc Title", "Unique", $"{Cdn}Icon_Currency_Box_Normal_Epic_02.png",
                    "Equip: +5% Kinah Drop, +10% City Move Speed · Own: +2% Gathering Speed.",
                    "Ausgerüstet: +5% Kinah-Drop, +10% Stadt-Bewegungstempo · Besitz: +2% Sammeltempo.",
                    "Shugo Festival Events", "Shugo-Festival-Events",
                    ("Category", "Etc"), ("BestFor", "Farming"))
            },
            ["daeva-pass"] = new()
            {
                Seed("dp-tier-10", "daeva-pass", "Daeva Pass Lv.10 — Stigma Shard Chest", "Season Milestone", "Unique", $"{Cdn}Icon_Currency_Box_Normal_Epic_02.png",
                    "Contains 15x Stigma Shards to upgrade active DP & Stigma skills.",
                    "Enthält 15x Stigma Shards zum Aufwerten deiner DP- & Stigma-Skills.",
                    "Daeva Pass Level 10", "Daeva Pass Stufe 10",
                    ("Track", "Free & Premium"), ("Reward", "15x Stigma Shards")),
                Seed("dp-tier-25", "daeva-pass", "Daeva Pass Lv.25 — Heroic Arcana Selector", "Season Milestone", "Heroic", $"{Cdn}Icon_Currency_Get_Title_05_001.png",
                    "Choose any Heroic Arcana card from the current seasonal pool.",
                    "Wähle eine beliebige Heroic-Arcana-Karte aus dem aktuellen Saison-Pool.",
                    "Daeva Pass Level 25", "Daeva Pass Stufe 25",
                    ("Track", "Premium"), ("Reward", "1x Heroic Arcana")),
                Seed("dp-tier-40", "daeva-pass", "Daeva Pass Lv.40 — Ascension Daeva Wings", "Season Milestone", "Unique", $"{Cdn}Icon_WingB_015.png",
                    "Authentic Daeva Pass wings granting +16 Flight Speed, +24 Attack & +15s Flight Time.",
                    "Authentische Daeva-Pass-Flügel mit +16 Flugtempo, +24 Angriff & +15s Flugzeit.",
                    "Daeva Pass Level 40", "Daeva Pass Stufe 40",
                    ("Track", "Premium"), ("Reward", "Unique Wings")),
                Seed("dp-tier-50", "daeva-pass", "Daeva Pass Lv.50 — Slumber Spirit Pet & Costume", "Final Season Reward", "Heroic", $"{Cdn}UT_Vehicle_Portrait_Pajama_02.png",
                    "Final seasonal milestone awarding the Slumber Spirit Aether companion and Wardrobe rewards.",
                    "Abschluss-Meilenstein mit dem Slumber Spirit Aether-Begleiter und Garderoben-Belohnungen.",
                    "Daeva Pass Level 50", "Daeva Pass Stufe 50",
                    ("Track", "Premium"), ("Reward", "Aether Pet + Wardrobe"))
            },
            ["wings"] = new()
            {
                Seed("db-wing-abyssal-waves", "wings", "Abyssal Waves Wings", "Heroic Wings", "Heroic", $"{Cdn}Icon_WingB_021.png",
                    "Flight Speed +22, Attack +58, Critical Hit +42, Max HP +380.",
                    "Fluggeschwindigkeit +22, Angriff +58, Kritischer Treffer +42, Max HP +380.",
                    "Shugo Black Market / Abyssal Forge", "Shugo-Schwarzmarkt / Abyssal Forge",
                    ("FlightSpeed", "+22"), ("CombatStat", "+58 ATK / +42 Crit")),
                Seed("db-wing-lumiel", "wings", "Wings of Lumiel's Radiance", "Heroic Wings", "Heroic", $"{Cdn}Icon_WingB_025.png",
                    "Flight Speed +20, Boss Damage +3.5%, Max HP +450.",
                    "Fluggeschwindigkeit +20, Boss-Schaden +3,5%, Max HP +450.",
                    "Shugo Black Market Only", "Nur Shugo-Schwarzmarkt",
                    ("FlightSpeed", "+20"), ("CombatStat", "+3.5% Boss Dmg")),
                Seed("db-wing-reshanta", "wings", "Reshanta Vanguard Wings", "Unique Wings", "Unique", $"{Cdn}Icon_WingB_010.png",
                    "Flight Speed +18, PvP Damage Boost +3%, Accuracy +140.",
                    "Fluggeschwindigkeit +18, PvP-Schadensverstärkung +3%, Präzision +140.",
                    "Shugo Black Market / Abyss Vendor", "Shugo-Schwarzmarkt / Abyss-Händler",
                    ("FlightSpeed", "+18"), ("CombatStat", "+3% PvP Dmg")),
                Seed("db-wing-ascension", "wings", "Ascension Daeva Wings", "Unique Wings", "Unique", $"{Cdn}Icon_WingB_015.png",
                    "Flight Speed +16, Attack +24, Flight Time +15s.",
                    "Fluggeschwindigkeit +16, Angriff +24, Flugzeit +15s.",
                    "Daeva Pass Lv.40", "Daeva Pass Stufe 40",
                    ("FlightSpeed", "+16"), ("CombatStat", "+24 ATK"))
            },
            ["skins"] = new()
            {
                Seed("db-skin-judicator", "skins", "Judicator of Truth", "Heroic Outfit", "Heroic", $"{Cdn}Icon_Equip_AR_L_Zikel_01_Torso.png",
                    "Black Market Heroic costume unlocking permanent Attack Power & Critical Hit wardrobe collection bonuses (2.3% roll).",
                    "Heroic-Kostüm aus dem Schwarzmarkt für permanente Angriffs- & Krit-Garderoben-Boni (2,3%-Roll).",
                    "Shugo Black Market (2.3%)", "Shugo-Schwarzmarkt (2,3%)",
                    ("DropRate", "2.3%"), ("CollectionBonus", "+ATK / +Crit")),
                Seed("db-skin-journey", "skins", "Journey Progress", "Heroic Outfit", "Heroic", $"{Cdn}Icon_GM_0079_T06_Torso.png",
                    "Ultra-rare 0.45% Black Market exclusive outfit granting Damage Boost & Max HP collection bonuses.",
                    "Extrem seltenes 0,45% Schwarzmarkt-Outfit mit Schadensverstärkung & Max HP Sammlungsbonus.",
                    "Shugo Black Market Only (0.45%)", "Nur Shugo-Schwarzmarkt (0,45%)",
                    ("DropRate", "0.45%"), ("CollectionBonus", "+Damage Boost")),
                Seed("db-skin-eclipse", "skins", "Eclipse Form (Weapon Skin)", "Weapon Skin", "Heroic", $"{Cdn}Icon_WP_GS_Moon_01.png",
                    "Signature Eclipse Form weapon skin adding permanent Weapon Wardrobe stats (4.8% roll).",
                    "Beliebter Eclipse-Form-Waffen-Skin mit permanenten Waffen-Garderoben-Werten (4,8%-Roll).",
                    "Shugo Black Market (4.8%)", "Shugo-Schwarzmarkt (4,8%)",
                    ("DropRate", "4.8%"), ("Slot", "Weapon Skin")),
                Seed("db-skin-unwavering", "skins", "Unwavering Will", "Unique Outfit", "Unique", $"{Cdn}Icon_Equip_AR_L_Zikel_01_Pants.png",
                    "Black Market Unique armor skin providing Defense & Max HP wardrobe collection progress (14% roll).",
                    "Unique-Rüstungsskin aus dem Schwarzmarkt für Verteidigungs- & HP-Garderoben-Fortschritt (14%-Roll).",
                    "Shugo Black Market (14%)", "Shugo-Schwarzmarkt (14%)",
                    ("DropRate", "14%"), ("CollectionBonus", "+DEF / +HP")),
                Seed("db-skin-shugo-parade", "skins", "Shugo Festival Parade Outfit", "Event Outfit", "Rare", $"{Cdn}Icon_GM_0071_T06_Torso.png",
                    "Festive Shugo Parade appearance obtainable with Shugo Festival event coins or Style Shop.",
                    "Festliches Shugo-Parade-Outfit über Shugo-Festival-Münzen oder Style Shop erhältlich.",
                    "Shugo Festival / Style Shop", "Shugo-Festival / Style Shop",
                    ("Type", "Cosmetic"), ("Event", "Shugo Festival"))
            },
            ["pets"] = new()
            {
                Seed("db-pet-moon", "pets", "Moon", "Pet (Aether)", "Unique", $"{Cdn}UT_Vehicle_Portrait_Pajama_01.png",
                    "Aether family companion with auto-loot & utility support; auto-syncs with your PlayNC profile.",
                    "Begleiter der Aether-Familie mit Auto-Loot & Komfort-Funktion; synchronisiert automatisch mit deinem PlayNC-Profil.",
                    "PlayNC Profile / Companion System", "PlayNC Profil / Begleiter-System",
                    ("Family", "Aether"), ("Level", "LV 1")),
                Seed("db-pet-ashen-lupine", "pets", "Pet: Ashen Lupine", "Pet (Fera)", "Heroic", $"{Cdn}UT_Vehicle_Portrait_Dog_01.png",
                    "Black Market exclusive Fera family pet (LV 1, 20/25 progress, 1.5% roll) boosting offensive collection tiers.",
                    "Schwarzmarkt-exklusives Fera-Pet (LV 1, 20/25 Fortschritt, 1,5%-Roll) für offensive Sammlungsstufen.",
                    "Shugo Black Market Only (1.5%)", "Nur Shugo-Schwarzmarkt (1,5%)",
                    ("Family", "Fera"), ("Level", "LV 1 (20/25)"), ("DropRate", "1.5%")),
                Seed("db-pet-venomous-arachna", "pets", "Pet: Venomous Arachna", "Pet (Fera)", "Heroic", $"{Cdn}UT_Vehicle_Portrait_Spider_01.png",
                    "Black Market exclusive Fera family pet (LV 2, 50/75 progress, 1.5% roll) prized for Boss & Crit Damage milestones.",
                    "Schwarzmarkt-exklusives Fera-Pet (LV 2, 50/75 Fortschritt, 1,5%-Roll) für Boss- & Kritschaden-Meilensteine.",
                    "Shugo Black Market Only (1.5%)", "Nur Shugo-Schwarzmarkt (1,5%)",
                    ("Family", "Fera"), ("Level", "LV 2 (50/75)"), ("DropRate", "1.5%")),
                Seed("db-pet-kuru-overseer", "pets", "Pet: Kuru Overseer", "Pet (Cogni)", "Unique", $"{Cdn}UT_Vehicle_Portrait_Kuru_01.png",
                    "Cogni family pet (LV 2, 12/75 progress, 1.5% roll) granting Accuracy & Skill Cooldown collection progress.",
                    "Cogni-Pet (LV 2, 12/75 Fortschritt, 1,5%-Roll) für Präzisions- & Abklingzeit-Sammlungsfortschritt.",
                    "Shugo Black Market (1.5%)", "Shugo-Schwarzmarkt (1,5%)",
                    ("Family", "Cogni"), ("Level", "LV 2 (12/75)"), ("DropRate", "1.5%"))
            },
            ["collectibles"] = new()
            {
                Seed("col-monoliths", "collectibles", "Atreian Aether Monoliths (120/120)", "World Exploration", "Heroic", $"{Cdn}Icon_Currency_Box_Normal_Epic_02.png",
                    "Grants permanent +180 Attack Power, +1,200 Max HP, and +15 Empyrean Traces upon completion.",
                    "Gewährt permanent +180 Angriffskraft, +1.200 Max HP und +15 Empyrean Traces bei Komplettierung.",
                    "All Regions (Verteron / Altgard / Eltnen / Morheim / Reshanta)", "Alle Regionen (Verteron / Altgard / Eltnen / Morheim / Reshanta)",
                    ("TotalCount", "120"), ("AccountWide", "Yes")),
                Seed("col-wardrobe", "collectibles", "Wardrobe Codex Milestones", "Skin Collection", "Heroic", $"{Cdn}Icon_Equip_AR_L_Zikel_01_Torso.png",
                    "Every 5th unlocked costume & weapon skin tier awards permanent Critical Hit, Accuracy, and Attack stats.",
                    "Jede 5. freigeschaltete Kostüm- & Waffen-Skin-Stufe gewährt permanente Krit-, Präzisions- & Angriffswerte.",
                    "Wardrobe Menu", "Garderoben-Menü",
                    ("Bonus", "Up to +160 ATK"), ("AccountWide", "Yes")),
                Seed("col-pet-families", "collectibles", "Pet Family Collections (Fera / Cogni / Aether)", "Pet Collection", "Heroic", $"{Cdn}UT_Vehicle_Portrait_Dog_01.png",
                    "Level up Fera, Cogni, and Aether pet families (25 / 75 / 150 thresholds) for permanent account-wide combat stats.",
                    "Erhöhe Fera-, Cogni- und Aether-Pet-Familien (25 / 75 / 150 Stufen) für permanente accountweite Kampfwerte.",
                    "Shugo Black Market & Pet Menu", "Shugo-Schwarzmarkt & Pet-Menü",
                    ("Families", "Fera, Cogni, Aether"), ("AccountWide", "Yes")),
                Seed("col-feather-relics", "collectibles", "Lost Empyrean Feathers", "Hidden Relics", "Special", $"{Cdn}Icon_WingB_025.png",
                    "Increases Flight Time (+15s) and gliding speed across Reshanta sky islands.",
                    "Erhöht Flugdauer (+15s) und Gleitgeschwindigkeit auf den Himmelsinseln von Reshanta.",
                    "Reshanta Sky Islands", "Reshanta Himmelsinseln",
                    ("TotalCount", "48"), ("AccountWide", "Yes"))
            },
            ["status-effects"] = new()
            {
                Seed("st-stumble", "status-effects", "Stumble / Knockdown", "Hard Crowd Control", "Heroic", "/assets/classes/gladiator.png",
                    "Knocks target prone, enabling devastating follow-up chains (e.g. Gladiator Crashing Blow).",
                    "Wirft das Ziel zu Boden; ermöglicht verheerende Follow-Up-Ketten (z. B. Gladiator Crashing Blow).",
                    "Gladiator / Templar / Brawler", "Gladiator / Templar / Brawler",
                    ("Category", "Hard CC"), ("Counter", "Remove Shock")),
                Seed("st-armor-shred", "status-effects", "Armor Break (-18% Phys Def)", "Raid Debuff", "Unique", "/assets/classes/brawler.png",
                    "Reduces boss physical defense by 18% for 12s. Essential during Ludra burn phases.",
                    "Reduziert physische Verteidigung von Bossen 12s lang um 18%. Essenziell für Ludra Burn-Phasen.",
                    "Gladiator / Brawler", "Gladiator / Brawler",
                    ("Category", "Debuff"), ("Stackable", "No")),
                Seed("st-bleed", "status-effects", "Deep Bleed (DoT)", "Damage over Time", "Unique", "/assets/classes/assassin.png",
                    "Deals ticking bleed damage every 2 seconds and empowers execution skills.",
                    "Verursacht alle 2 Sekunden Blutungsschaden und verstärkt Exekutions-Skills.",
                    "Assassin / Gladiator / Ranger", "Assassin / Gladiator / Ranger",
                    ("Category", "DoT"), ("TickRate", "2.0s")),
                Seed("st-eclipse", "status-effects", "Ketu's Eclipse Curse", "Sanctuary Raid Debuff", "Heroic", "/assets/classes/spiritmaster.png",
                    "Cuts incoming healing by 50% and detonates after 6s unless dispelled by Cleric/Chanter.",
                    "Reduziert erhaltene Heilung um 50% und explodiert nach 6s ohne Dispel durch Cleric/Chanter.",
                    "Abyssal Forge: Ketu", "Abyssal Forge: Ketu",
                    ("Category", "Raid Mechanic"), ("Dispellable", "Yes")),
                Seed("st-aegis-shield", "status-effects", "Aegis of Ariel (Barrier)", "Party Buff", "Heroic", "/assets/classes/cleric.png",
                    "Absorbs up to 18,000 damage for the entire party and grants knockback immunity.",
                    "Absorbiert bis zu 18.000 Schaden für die gesamte Gruppe und gewährt Rückstoß-Immunität.",
                    "Cleric", "Cleric",
                    ("Category", "Buff"), ("Duration", "8s")),
                Seed("st-quickness", "status-effects", "Word of Quickness", "Party Burst Buff", "Heroic", "/assets/classes/chanter.png",
                    "Boosts party Attack & Cast Speed by +25% for 15 seconds.",
                    "Erhöht Angriffs- & Zaubergeschwindigkeit der Gruppe 15s lang um +25%.",
                    "Chanter", "Chanter",
                    ("Category", "Raid Buff"), ("Cooldown", "120s"))
            },
            ["daevanion"] = new()
            {
                Seed("dv-board-11", "daevanion", "Board 11 — Nezekan (Shield & Fortitude)", "Empyrean Lord Board (225 Nodes)", "Heroic", "/assets/classes/templar.png",
                    "Focuses on Max HP, Damage Reduction, Block, and defensive synergy. Core board for Tanks & Supports.",
                    "Fokus auf Max HP, Schadensreduktion, Blocken und Heilungs-Synergie. Kern-Board für Tanks & Support.",
                    "Daevanion Menu (Board ID 11)", "Daevanion-Menü (Board ID 11)",
                    ("BoardId", "11"), ("Nodes", "225"), ("Focus", "Defense / HP")),
                Seed("dv-board-12", "daevanion", "Board 12 — Zikel (Destruction & Ferocity)", "Empyrean Lord Board (225 Nodes)", "Heroic", "/assets/classes/gladiator.png",
                    "Priority #1 board for physical DPS (Gladiator, Assassin, Ranger, Brawler): Attack, Crit & Skill levels.",
                    "Prioritäts-Board #1 für physische DPS (Gladiator, Assassin, Ranger, Brawler): Angriff, Krit & Skill-Stufen.",
                    "Daevanion Menu (Board ID 12)", "Daevanion-Menü (Board ID 12)",
                    ("BoardId", "12"), ("Nodes", "225"), ("Focus", "Physical DPS / Crit")),
                Seed("dv-board-13", "daevanion", "Board 13 — Vaizel (Wisdom & Swiftness)", "Empyrean Lord Board (225 Nodes)", "Heroic", "/assets/classes/sorcerer.png",
                    "Priority #1 board for magic classes (Sorcerer, Spiritmaster): Combat Speed, Magic Boost & CDR.",
                    "Prioritäts-Board #1 für Magie-Klassen (Sorcerer, Spiritmaster): Zaubertempo, Magie-Boost & CDR.",
                    "Daevanion Menu (Board ID 13)", "Daevanion-Menü (Board ID 13)",
                    ("BoardId", "13"), ("Nodes", "225"), ("Focus", "Magic DPS / Combat Speed")),
                Seed("dv-board-14", "daevanion", "Board 14 — Triniel (Precision & Lethality)", "Empyrean Lord Board (225 Nodes)", "Heroic", "/assets/classes/assassin.png",
                    "High Accuracy, Critical Damage, and Penetration tailored for high Transcendence & Ludra.",
                    "Hohe Präzision, Kritschaden und Durchschlag für hohe Transcendence-Stufen & Ludra.",
                    "Daevanion Menu (Board ID 14)", "Daevanion-Menü (Board ID 14)",
                    ("BoardId", "14"), ("Nodes", "225"), ("Focus", "Crit Damage / Accuracy")),
                Seed("dv-board-15", "daevanion", "Board 15 — Azphel (Dominion & Abyss)", "Empyrean Lord Board (225 Nodes)", "Heroic", "/assets/classes/brawler.png",
                    "PvP Damage Boost, CC Resistance, and burst multipliers for Abyss & Arena of Solitude.",
                    "PvP-Schaden, CC-Resistenz und Burst-Multiplikatoren für Abyss & Arena of Solitude.",
                    "Daevanion Menu (Board ID 15)", "Daevanion-Menü (Board ID 15)",
                    ("BoardId", "15"), ("Nodes", "225"), ("Focus", "PvP / Burst")),
                Seed("dv-board-16", "daevanion", "Board 16 — Ariel (Radiance & Grace)", "Empyrean Lord Board (225 Nodes)", "Heroic", "/assets/classes/cleric.png",
                    "Aether regeneration, Healing Boost, Boss Damage, and party utility nodes.",
                    "Aether-Regeneration, Heilungsbonus, Boss-Schaden und Gruppen-Utility.",
                    "Daevanion Menu (Board ID 16)", "Daevanion-Menü (Board ID 16)",
                    ("BoardId", "16"), ("Nodes", "225"), ("Focus", "Healing / Boss Utility"))
            },
            ["arcanas"] = new()
            {
                Seed("arc-chalice", "arcanas", "Slot 41 — Chalice", "Arcana Slot 1", "Heroic", $"{Cdn}Icon_Arcana_Grail_u_PveSet2.png",
                    "Primary slot for offensive core skill levels (+1 to +3) and Attack Power.",
                    "Hauptslot für offensive Kern-Skill-Stufen (+1 bis +3) und Angriffskraft.",
                    "Abyssal Forge / Transcendence", "Abyssal Forge / Transcendence",
                    ("SlotPos", "41"), ("MetaSet", "Punishing Overture (4pc)")),
                Seed("arc-parchment", "arcanas", "Slot 42 — Parchment", "Arcana Slot 2", "Heroic", $"{Cdn}Icon_Arcana_Parchment_u_PveSet2.png",
                    "Rolls Combat Speed alongside Stigma & passive skill level bonuses.",
                    "Rollt Kampfgeschwindigkeit sowie Stigma- & Passiv-Skill-Stufen.",
                    "Abyssal Forge / Field Boss", "Abyssal Forge / Field Boss",
                    ("SlotPos", "42"), ("MetaSet", "Punishing Overture (4pc)")),
                Seed("arc-compass", "arcanas", "Slot 43 — Compass", "Arcana Slot 3", "Heroic", $"{Cdn}Icon_Arcana_Compass_u_PveSet2.png",
                    "Focuses on Critical Hit, Accuracy, and Boss Damage lines.",
                    "Fokus auf Kritischer Treffer, Präzision und Boss-Schaden.",
                    "Transcendence Dungeons", "Transcendence Dungeons",
                    ("SlotPos", "43"), ("MetaSet", "Punishing Overture (4pc)")),
                Seed("arc-bell", "arcanas", "Slot 44 — Bell", "Arcana Slot 4", "Heroic", $"{Cdn}Icon_Arcana_Bell_u_PveSet2.png",
                    "Typically completes the 4pc Punishing Overture set bonus for maximum DPS.",
                    "Vervollständigt typischerweise den 4er-Setbonus für maximalen DPS.",
                    "Sanctuary / Nightmare", "Sanctuary / Nightmare",
                    ("SlotPos", "44"), ("MetaSet", "Punishing Overture (4pc)")),
                Seed("arc-mirror", "arcanas", "Slot 45 — Mirror", "Arcana Slot 5", "Unique", $"{Cdn}Icon_Arcana_Mirror_u_PveSet2.png",
                    "Part of the flexible 2pc combination (+5% Attack Power or +6% PvP Attack).",
                    "Teil der flexiblen 2er-Set-Kombination (+5% Angriffskraft oder +6% PvP-Angriff).",
                    "Expedition Conquest / Black Market", "Expedition Conquest / Schwarzmarkt",
                    ("SlotPos", "45"), ("MetaSet", "2pc Flex (Sovereign / Tempest)")),
                Seed("arc-scales", "arcanas", "Slot 46 — Scales", "Arcana Slot 6", "Unique", $"{Cdn}Icon_Arcana_Card_Libra_u_PveSet1.png",
                    "Second flexible 2pc slot ideal for capping Accuracy or Max HP.",
                    "Zweiter Slot für den 2er-Setbonus; ideal für fehlende Präzision oder Max HP.",
                    "Expedition Conquest / Black Market", "Expedition Conquest / Schwarzmarkt",
                    ("SlotPos", "46"), ("MetaSet", "2pc Flex (Sovereign / Tempest)"))
            }
        };
    }

    private static List<BilingualWikiSeed> BuildWikiArticles() => new()
    {
        new(
            Id: "wiki-soul-binding",
            TitleEn: "Soul Binding Rate — Reroll Priority & Tier Guide",
            TitleDe: "Soul Binding Rate — Reroll-Priorität & Tier-Guide",
            Category: "Gearing & Stats",
            SummaryEn: "How Soul Binding Rate (0–100%) works, how gear tiers map to Aion 2 rarities, and which slots to reroll first.",
            SummaryDe: "Wie Soul Binding Rate (0–100%) funktioniert, wie Tiers den Aion-2-Seltenheiten entsprechen und welche Slots du zuerst rollst.",
            StepsEn: new()
            {
                "Each piece of gear rolls up to 4 Soul Binding sub-stats (Attack, Critical Hit, Damage Boost, Multi-Hit Chance, Combat Speed, Accuracy).",
                "AetherLog grades every equipped piece separately for PvE and PvP using authentic Aion 2 rarity tiers: Common -> Rare -> Special -> Unique -> Heroic.",
                "Always prioritize Weapon -> Gloves -> Shoulders -> Accessories first, where offensive stats scale the strongest.",
                "Use Soul Codex from Duty Missions & Sealed Dungeons to reroll low-scoring pieces shown in your Upgrade Priority queue."
            },
            StepsDe: new()
            {
                "Jedes Ausrüstungsteil rollt bis zu 4 Soul-Binding-Substats (Angriff, Kritischer Treffer, Schadensverstärkung, Multi-Hit-Chance, Kampfgeschwindigkeit, Präzision).",
                "AetherLog bewertet jedes Teil getrennt für PvE & PvP in authentischen Aion-2-Stufen: Common -> Rare -> Special -> Unique -> Heroic.",
                "Priorisiere immer Waffe -> Handschuhe -> Schultern -> Accessoires: dort skalieren offensive Stats am stärksten.",
                "Nutze Soul Codex aus Duty Missions & Sealed Dungeons, um schwache Stücke aus deiner Upgrade-Priority-Liste gezielt neu zu rollen."
            },
            Tags: new() { "soul binding", "soul binding rate", "reroll", "gearing", "stats", "armory" }),

        new(
            Id: "wiki-arcanas",
            TitleEn: "Arcana System: The 6 Slots & 4+2 Meta Sets",
            TitleDe: "Arcana-System: Die 6 Slots & 4+2 Meta-Sets",
            Category: "Character Progression",
            SummaryEn: "Complete breakdown of Chalice, Parchment, Compass, Bell, Mirror, and Scales plus rolled skill level bonuses.",
            SummaryDe: "Alles über Chalice, Parchment, Compass, Bell, Mirror und Scales sowie gerollte Skill-Level-Boni.",
            StepsEn: new()
            {
                "Arcanas occupy equipment slots 41–46 (Chalice, Parchment, Compass, Bell, Mirror, Scales).",
                "Endgame DPS targets a 4+2 set combination (4x Punishing Overture for +8% Crit Damage + 2x offensive flex set).",
                "Prioritize rolled core skill level bonuses (+1/+2/+3 on your main rotation skills) alongside Heroic rarity.",
                "Compare your live equipped Arcanas directly in the Armory and Pre-Builder views."
            },
            StepsDe: new()
            {
                "Arcanas belegen die Slots 41–46 (Chalice, Parchment, Compass, Bell, Mirror, Scales).",
                "Das Standard-Endgame-Ziel ist eine 4+2-Kombination (4x Punishing Overture für +8% Kritschaden + 2x Offensiv-Set).",
                "Achte neben der Seltenheit (Heroic = Rot) vor allem auf gerollte Kern-Skill-Stufen (+1/+2/+3).",
                "Vergleiche deine aktiven Arcanas direkt im Armory-Tab und im Pre-Builder."
            },
            Tags: new() { "arcana", "punishing overture", "set bonus", "chalice", "slots" }),

        new(
            Id: "wiki-daevanion",
            TitleEn: "Daevanion Boards (Nezekan, Zikel, Vaizel, Triniel, Azphel, Ariel)",
            TitleDe: "Daevanion-Boards (Nezekan, Zikel, Vaizel, Triniel, Azphel, Ariel)",
            Category: "Character Progression",
            SummaryEn: "Efficient 15x15 node pathing across all 6 Empyrean Lord boards without wasting Empyrean Traces.",
            SummaryDe: "Effiziente Pfadplanung auf dem 15x15-Raster ohne Empyrean Traces zu verschwenden.",
            StepsEn: new()
            {
                "Each Empyrean Lord board features a 15x15 constellation grid (225 nodes) with Common, Rare, Special, Unique, and Heroic key nodes.",
                "Physical DPS (Gladiator, Assassin, Ranger, Brawler): Prioritize Zikel (Board 12) -> Triniel (Board 14) -> Azphel (Board 15).",
                "Magic DPS (Sorcerer, Spiritmaster): Prioritize Vaizel (Board 13) -> Triniel (Board 14) -> Ariel (Board 16).",
                "Tanks & Healers (Templar, Cleric, Chanter): Prioritize Nezekan (Board 11) & Ariel (Board 16) for HP, shields, and Healing Boost.",
                "Preview your path on AetherLog's interactive visual Daevanion Board before spending Kinah or Traces in-game."
            },
            StepsDe: new()
            {
                "Jedes Empyrean-Lord-Board besitzt ein 15x15-Raster (225 Knoten) mit Common-, Rare-, Special-, Unique- und Heroic-Schlüsselknoten.",
                "Physische DPS (Gladiator, Assassin, Ranger, Brawler): Starte mit Zikel (Board 12) -> Triniel (Board 14) -> Azphel (Board 15).",
                "Magische DPS (Sorcerer, Spiritmaster): Starte mit Vaizel (Board 13) -> Triniel (Board 14) -> Ariel (Board 16).",
                "Tanks & Heiler (Templar, Cleric, Chanter): Priorisiere Nezekan (Board 11) & Ariel (Board 16) für HP, Schilde und Heilungsbonus.",
                "Teste deinen Pfad vorab im visuellen AetherLog Daevanion-Board ohne In-Game Kinah oder Traces zu verschwenden."
            },
            Tags: new() { "daevanion", "boards", "nodes", "empyrean trace", "zikel", "vaizel", "nezekan" }),

        new(
            Id: "wiki-sanctuary-ludra",
            TitleEn: "Abyssal Forge: Ludra (10-Player Sanctuary Raid Guide)",
            TitleDe: "Abyssal Forge: Ludra (10-Spieler Sanctuary Raid Guide)",
            Category: "Dungeons & Bosses",
            SummaryEn: "Concise boss tactics for Rahu, Ketu, and final boss Ludra including party bursts and dispel timings.",
            SummaryDe: "Kompakter Boss-Leitfaden für Rahu, Ketu und Endboss Ludra inkl. Party-Setup und Burst-Fenstern.",
            StepsEn: new()
            {
                "Boss 1 — Rahu: Execute clean tank swaps at 4 stacks of Rift debuff and focus summoned Rift Crystals immediately.",
                "Boss 2 — Ketu: Clerics and Chanters must dispel 'Eclipse Curse' within 4 seconds before the raid-wide blast.",
                "Boss 3 — Ludra: Watch for Forgefire waves at 75%, 50%, and 25% HP. Hold Word of Quickness / Boon of Quickness for the post-50% stagger burn.",
                "Review skill-by-skill damage & Theostone proc shares in AetherLog's Live DPS Meter after every pull."
            },
            StepsDe: new()
            {
                "Boss 1 — Rahu: Halte koordinierte Tank-Swaps bei 4 Stacks Riss-Debuff ein und vernichte beschworene Rift-Kristalle sofort.",
                "Boss 2 — Ketu: Cleric & Chanter müssen 'Eclipse Curse' innerhalb von 4 Sekunden dispellen, bevor der Gruppen-AoE detoniert.",
                "Boss 3 — Ludra: Schmiedefeuer-Wellen bei 75%, 50% und 25% HP. Spare Word of Quickness / Boon of Quickness für die Stagger-Phase nach 50%.",
                "Werte Skill-Anteile und Theostone-Procs nach jedem Pull im AetherLog Live-DPS-Meter aus."
            },
            Tags: new() { "ludra", "rahu", "ketu", "sanctuary", "raid", "boss" }),

        new(
            Id: "wiki-pvp-abyss",
            TitleEn: "Abyss PvP, Artifact Siege & Arena of Solitude",
            TitleDe: "Abyss PvP, Artifact Siege & Arena of Solitude",
            Category: "Abyss & PvP",
            SummaryEn: "Maximize Abyss Points (AP), track enemy/mob kills automatically, and dominate 1v1 Arena matchups.",
            SummaryDe: "Maximiere Abyss Points (AP), logge Gegner- & Mob-Kills automatisch und dominiere 1v1-Arena-Matchups.",
            StepsEn: new()
            {
                "Artifact Siege runs every Thursday & Saturday at 19:00 UTC across Lower, Middle, and Upper Reshanta — pin it in Timers for voice alerts.",
                "AetherLog automatically starts and stops Abyss Sessions on entry/exit, tracking Enemy Kills, Mob Kills, AP, and Loot.",
                "Log Arena of Solitude matches by opponent class to spot your weakest matchups and tune PvP Soul Binding stats.",
                "Equip PvP Defense, Accuracy, and CC Resistance pieces before entering Chaotic Lower Reshanta."
            },
            StepsDe: new()
            {
                "Artifact Siege findet jeden Donnerstag & Samstag um 19:00 UTC in Lower, Middle und Upper Reshanta statt — aktiviere Sprach-Alerts im Timer-Tab.",
                "AetherLog startet und beendet Abyss-Sessions automatisch beim Betreten/Verlassen und loggt Gegner-Kills, Mob-Kills, AP und Beute.",
                "Logge Arena-of-Solitude-Matches nach Gegnerklasse, um deine schwächsten Matchups gezielt zu verbessern.",
                "Wechsle vor Chaotic Lower Reshanta auf PvP-Verteidigung, Präzision und CC-Resistenz."
            },
            Tags: new() { "pvp", "abyss", "reshanta", "siege", "arena", "solitude", "ap" }),

        new(
            Id: "wiki-black-market",
            TitleEn: "Shugo Black Market: Pets, Skins, Wings & Theostones Guide",
            TitleDe: "Shugo-Schwarzmarkt: Pets, Skins, Flügel & Theostones Guide",
            Category: "Collections",
            SummaryEn: "How to spot high-value Black Market exclusives (Fera/Cogni pets, rare outfits, Heroic Theostones) and avoid wasting Kinah.",
            SummaryDe: "So erkennst du wertvolle Schwarzmarkt-Exklusives (Fera/Cogni-Pets, seltene Skins, Heroic-Theostones) ohne Kinah zu verschwenden.",
            StepsEn: new()
            {
                "Always prioritize Black Market Only Fera pets (Ashen Lupine, Venomous Arachna) when discounted by 30–50% to push Fera collection levels.",
                "Heroic Theostones (Nua's Scheme, Aulos's Wrath, Ulgorn's Flame, Bolvig's Shadow) provide massive direct DPS upgrades.",
                "Ultra-rare outfits like Journey Progress (0.45%) and Judicator of Truth (2.3%) unlock permanent account-wide Wardrobe stats.",
                "Use AetherLog's Inventory & Black Market Advisor: unowned recommended cards glow gold/cyan while synced PlayNC items show as Owned."
            },
            StepsDe: new()
            {
                "Priorisiere immer Schwarzmarkt-exklusive Fera-Pets (Ashen Lupine, Venomous Arachna) bei 30–50% Rabatt für Fera-Sammlungsstufen.",
                "Heroic-Theostones (Nua's Scheme, Aulos's Wrath, Ulgorn's Flame, Bolvig's Shadow) liefern direkte DPS-Sprünge.",
                "Sehr seltene Outfits wie Journey Progress (0,45%) und Judicator of Truth (2,3%) schalten permanente Garderoben-Stats frei.",
                "Nutze den AetherLog Schwarzmarkt-Advisor: fehlende empfohlene Karten leuchten golden/cyan, während PlayNC-synchronisierte Items als Besessen markiert sind."
            },
            Tags: new() { "black market", "shugo", "pets", "fera", "cogni", "skins", "wings", "theostone" })
    };
}

}
