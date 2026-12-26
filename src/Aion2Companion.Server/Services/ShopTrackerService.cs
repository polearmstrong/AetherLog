using System.Globalization;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

public sealed class ShopTrackerCategoryCompleteRequest
{
    public string? CharacterId { get; set; }
    public string Category { get; set; } = ""; // energy | nightmare | abyss | shugo | supply | custom | all
    public bool? Completed { get; set; } // true = mark all Sold Out / Done, false = reset category to 0
    public string? Cadence { get; set; } // optional: daily | weekly | all
    public string? Lang { get; set; }
}

/// <summary>
/// Tracks 100% authentic Aion 2 in-game Shop limits, Odyle/Odella Energy crafting quotas,
/// Nightmare/Abyss/Shugo exchanges, and Daily/Weekly key &amp; supply limits.
/// Persisted in data/shop-tracker.json with per-character &amp; server-shared scoping and
/// automatic resets at official Global 07:00 UTC Daily and Wednesday 07:00 UTC Weekly.
/// </summary>
public sealed class ShopTrackerService
{
    private const string FileName = "shop-tracker.json";

    public const string PlayNcCdnResourcesBase = "https://assets.playnccdn.com/static-aion2-gamedata/resources/";
    private const string CustomCategoryIconFile = "Icon_Currency_Box_Normal_Legend_01.png";

    public const string SyncTransparencyTooltipDe =
        "Live Npcap erfasst neue Käufe, Substanzumwandlungen & Dungeon-Clears automatisch solange AetherLog läuft. " +
        "PlayNC sendet beim bloßen Öffnen bereits ausverkaufter In-Game-Shops keine TCP-Bestandsdaten — " +
        "bereits vorher gekaufte Artikel kannst du mit 1 Klick als Ausverkauft/Erledigt abhaken " +
        "(Auto-Reset täglich 07:00 UTC / wöchentlich Mi 07:00 UTC).";

    public const string SyncTransparencyTooltipEn =
        "Live Npcap automatically tracks new purchases, Substance Morphs & dungeon clears while AetherLog is running. " +
        "PlayNC does not send TCP stock packets when opening already-sold-out in-game shops — " +
        "check off earlier purchases in 1 click as Sold Out / Done " +
        "(auto-resets Daily at 07:00 UTC / Weekly Wed 07:00 UTC).";

    private sealed class ShopTrackerPersistedState
    {
        public string LastDailyResetUtc { get; set; } = "";
        public string LastWeeklyResetUtc { get; set; } = "";
        // Key format: "char:{charKey}:{itemId}" or "server:{region}:{serverKey}:{itemId}"
        public Dictionary<string, int> Progress { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        // Optional user overrides for built-in item limits (itemId -> maxCount)
        public Dictionary<string, int> MaxCountOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        // Optional user-added custom shop items
        public List<ShopTrackerCustomRecord> CustomItems { get; set; } = new();
        // Key -> "isoUtc|sourceLabel" for live Npcap auto-tracked entries
        public Dictionary<string, string> AutoTrackMeta { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        // Idempotent event IDs already backfilled via SeedFromTodaysActivity so re-running never double-counts
        public List<string> SeededEventIds { get; set; } = new();
    }

    private sealed class ShopTrackerCustomRecord
    {
        public string Id { get; set; } = "";
        public string Category { get; set; } = "custom";
        public string NameDe { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string ShopName { get; set; } = "";
        public string Currency { get; set; } = "";
        public string Cadence { get; set; } = "weekly"; // daily | weekly
        public string Scope { get; set; } = "character"; // character | server
        public int MaxCount { get; set; } = 1;
        public string Notes { get; set; } = "";
    }

    private sealed record CategoryMeta(string Id, string LabelDe, string LabelEn, string IconFile);

    private sealed record BuiltInShopTemplate(
        string Id,
        string Category,
        string Cadence,
        string Scope,
        int MaxCount,
        string NameEn,
        string NameDe,
        string ShopEn,
        string ShopDe,
        string CurrencyEn,
        string CurrencyDe,
        string NotesEn,
        string NotesDe,
        string IconFile);

    private static readonly CategoryMeta[] BuiltInCategories =
    {
        new("energy", "Odyle / Odella-Energie & Crafting", "Odyle / Odella Energy & Crafting", "Icon_Item_Odenergy_A_001.png"),
        new("nightmare", "Nightmare Shop", "Nightmare Shop", "Icon_Item_Dungeon_Reward_Tickt_A_02.png"),
        new("abyss", "Abyss Trade Shop", "Abyss Trade Shop", "Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_003.png"),
        new("shugo", "Shugo Festival & Schlüssel", "Shugo Festival & Keys", "Icon_Item_Usable_Candy_ShugoPD_02.png"),
        new("supply", "Befehle, Versorgung & Legion", "Commands, Supply & Legion", "Icon_Item_QuestScroll_A_001.png")
    };

    private static readonly BuiltInShopTemplate[] BuiltInTemplates =
    {
        // ==================== ENERGY (Odyle / Odella Energy & Crafting) ====================
        new(
            Id: "shop-energy-morph-char",
            Category: "energy",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 4,
            NameEn: "Odyle Energy — Substance Morph (Character)",
            NameDe: "Odyle-Energie — Substanzumwandlung (Charakter)",
            ShopEn: "Substance Morph (Alt+H)",
            ShopDe: "Substanzumwandlung (Alt+H)",
            CurrencyEn: "Crafting Materials",
            CurrencyDe: "Herstellungsmaterial",
            NotesEn: "Weekly character-bound Substance Morph craft limit (4 per char).",
            NotesDe: "Wöchentliches Charakter-Limit für Substanzumwandlung (4 pro Char).",
            IconFile: "Icon_Recipe_Conversion_001.png"),
        new(
            Id: "shop-energy-morph-server",
            Category: "energy",
            Cadence: "weekly",
            Scope: "server",
            MaxCount: 16,
            NameEn: "Odyle Energy — Substance Morph (Server Shared)",
            NameDe: "Odyle-Energie — Substanzumwandlung (Serverweit)",
            ShopEn: "Substance Morph (Alt+H)",
            ShopDe: "Substanzumwandlung (Alt+H)",
            CurrencyEn: "Crafting Materials",
            CurrencyDe: "Herstellungsmaterial",
            NotesEn: "Shared weekly Substance Morph quota across all characters on the same server (16 per server).",
            NotesDe: "Serverweit geteiltes Substanzumwandlungs-Kontingent für alle Charaktere auf demselben Server (16 pro Server).",
            IconFile: "Icon_Item_Gather_Od_A_u_001.png"),
        new(
            Id: "shop-energy-wind-breeze",
            Category: "energy",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 4,
            NameEn: "Odyle Energy — Wind Breeze / Sub Shop",
            NameDe: "Odyle-Energie — Windbrise- / Abo-Shop",
            ShopEn: "Special / Membership Shop",
            ShopDe: "Spezial- / Abo-Shop",
            CurrencyEn: "Kinah",
            CurrencyDe: "Kinah",
            NotesEn: "Weekly Kinah purchase in the Special / Membership Shop (4 per char).",
            NotesDe: "Wöchentlicher Kinah-Kauf im Spezial- / Abo-Shop (4 pro Char).",
            IconFile: "Icon_Item_Odenergy_A_001.png"),
        new(
            Id: "shop-energy-daily-cap",
            Category: "energy",
            Cadence: "daily",
            Scope: "character",
            MaxCount: 1,
            NameEn: "Daily Odyle Energy Cap Check",
            NameDe: "Täglicher Odyle-Energie-Cap-Check",
            ShopEn: "Expedition / Conquest Dungeons",
            ShopDe: "Expeditions- / Eroberungs-Dungeons",
            CurrencyEn: "Odyle Energy",
            CurrencyDe: "Odyle-Energie",
            NotesEn: "Spend Odyle Energy in Expedition / Conquest dungeons before hitting the 560/840 cap!",
            NotesDe: "Odyle-Energie in Expeditions- / Eroberungs-Dungeons vor dem 560/840-Cap verbrauchen!",
            IconFile: "Icon_Item_Odenergy_A_001.png"),

        // ==================== NIGHTMARE SHOP ====================
        new(
            Id: "shop-nightmare-stigma",
            Category: "nightmare",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 5,
            NameEn: "Stigma Shards (Bound)",
            NameDe: "Stigma-Scherben (Gebunden)",
            ShopEn: "Nightmare Trade Shop",
            ShopDe: "Nightmare-Tauschshop",
            CurrencyEn: "Phantasmal Fragments",
            CurrencyDe: "Phantasma-Fragmente",
            NotesEn: "Weekly Nightmare Trade Shop quota for bound Stigma Shards (5 per char).",
            NotesDe: "Wöchentliches Nightmare-Shop-Kontingent für gebundene Stigma-Scherben (5 pro Char).",
            IconFile: "Icon_StigmaShard.png"),
        new(
            Id: "shop-nightmare-daevanion",
            Category: "nightmare",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 5,
            NameEn: "Daevanion Crystals",
            NameDe: "Daevanion-Kristalle",
            ShopEn: "Nightmare Trade Shop",
            ShopDe: "Nightmare-Tauschshop",
            CurrencyEn: "Phantasmal Fragments",
            CurrencyDe: "Phantasma-Fragmente",
            NotesEn: "Weekly Daevanion Crystals for Empyrean Lord Daevanion boards (5 per char).",
            NotesDe: "Wöchentliche Daevanion-Kristalle für Empyrean-Lord-Daevanion-Boards (5 pro Char).",
            IconFile: "Icon_Item_Usable_Potion_Skillpoint_007.png"),
        new(
            Id: "shop-nightmare-soul-codex",
            Category: "nightmare",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 5,
            NameEn: "Soul Codex Entries",
            NameDe: "Seelenkodex-Einträge",
            ShopEn: "Nightmare Trade Shop",
            ShopDe: "Nightmare-Tauschshop",
            CurrencyEn: "Phantasmal Fragments",
            CurrencyDe: "Phantasma-Fragmente",
            NotesEn: "Weekly Soul Codex entries from Nightmare Trade Shop (5 per char).",
            NotesDe: "Wöchentliche Seelenkodex-Einträge aus dem Nightmare-Tauschshop (5 pro Char).",
            IconFile: "Icon_Arcana_Parchment_u_PveSet2.png"),
        new(
            Id: "shop-nightmare-attempts",
            Category: "nightmare",
            Cadence: "daily",
            Scope: "character",
            MaxCount: 2,
            NameEn: "Daily Nightmare Boss Attempts",
            NameDe: "Tägliche Nightmare-Boss-Versuche",
            ShopEn: "Nightmare Solo Ladder",
            ShopDe: "Nightmare-Solo-Rangliste",
            CurrencyEn: "Nightmare Entries",
            CurrencyDe: "Nightmare-Eintritte",
            NotesEn: "2 daily attempts added (max stack 14) — clear regularly to avoid capping.",
            NotesDe: "2 tägliche Versuche (max. 14 stapelbar) — regelmäßig abschließen.",
            IconFile: "Icon_Item_Dungeon_Reward_Tickt_A_02.png"),

        // ==================== ABYSS TRADE SHOP ====================
        new(
            Id: "shop-abyss-stigma",
            Category: "abyss",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 5,
            NameEn: "Stigma Shards (Abyss)",
            NameDe: "Stigma-Scherben (Abyss)",
            ShopEn: "Abyss Trade Shop",
            ShopDe: "Abyss-Tauschshop",
            CurrencyEn: "Abyss Points",
            CurrencyDe: "Abyss-Punkte (AP)",
            NotesEn: "Weekly Abyss Trade Shop quota for Stigma Shards (5 per char).",
            NotesDe: "Wöchentliches Abyss-Tauschshop-Kontingent für Stigma-Scherben (5 pro Char).",
            IconFile: "Icon_StigmaShard.png"),
        new(
            Id: "shop-abyss-potential",
            Category: "abyss",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 5,
            NameEn: "Potential Stones (Unique)",
            NameDe: "Potenzialsteine (Einzigartig)",
            ShopEn: "Abyss Trade Shop",
            ShopDe: "Abyss-Tauschshop",
            CurrencyEn: "Abyss Points",
            CurrencyDe: "Abyss-Punkte (AP)",
            NotesEn: "Weekly Unique Potential Stones exchanged for Abyss Points (5 per char).",
            NotesDe: "Wöchentliche Einzigartige Potenzialsteine gegen Abyss-Punkte (5 pro Char).",
            IconFile: "Icon_Item_Usable_Enchant_Surpass_A_004.png"),
        new(
            Id: "shop-abyss-manastones",
            Category: "abyss",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 10,
            NameEn: "Lesser Abyssal Manastones",
            NameDe: "Geringe Abyss-Manasteine",
            ShopEn: "Abyss Trade Shop",
            ShopDe: "Abyss-Tauschshop",
            CurrencyEn: "Abyss Points",
            CurrencyDe: "Abyss-Punkte (AP)",
            NotesEn: "Weekly Lesser Abyssal Manastones for weapons & armor (10 per char).",
            NotesDe: "Wöchentliche Geringe Abyss-Manasteine für Waffen & Rüstung (10 pro Char).",
            IconFile: "Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_001.png"),
        new(
            Id: "shop-abyss-soulstones",
            Category: "abyss",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 10,
            NameEn: "Lesser Abyssal Soulstones",
            NameDe: "Geringe Abyss-Seelensteine",
            ShopEn: "Abyss Trade Shop",
            ShopDe: "Abyss-Tauschshop",
            CurrencyEn: "Abyss Points",
            CurrencyDe: "Abyss-Punkte (AP)",
            NotesEn: "Weekly Lesser Abyssal Soulstones for accessories (10 per char).",
            NotesDe: "Wöchentliche Geringe Abyss-Seelensteine für Accessoires (10 pro Char).",
            IconFile: "Icon_Item_Usable_Enchant_SoulStone_Abyss_A_r_001.png"),

        // ==================== SHUGO FESTIVAL & KEYS ====================
        new(
            Id: "shop-shugo-stigma",
            Category: "shugo",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 3,
            NameEn: "Stigma Shards (Shugo Exchange)",
            NameDe: "Stigma-Scherben (Shugo-Tausch)",
            ShopEn: "Shugo Festival Shop",
            ShopDe: "Shugo-Festival-Shop",
            CurrencyEn: "Centuryroot Tokens",
            CurrencyDe: "Jahrhundertwurzel-Marken",
            NotesEn: "Weekly Shugo Festival exchange for Stigma Shards (3 per char).",
            NotesDe: "Wöchentlicher Shugo-Festival-Tausch für Stigma-Scherben (3 pro Char).",
            IconFile: "Icon_StigmaShard.png"),
        new(
            Id: "shop-shugo-soul-crystals",
            Category: "shugo",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 5,
            NameEn: "Soul Crystals (Bound)",
            NameDe: "Seelenkristalle (Gebunden)",
            ShopEn: "Shugo Festival Shop",
            ShopDe: "Shugo-Festival-Shop",
            CurrencyEn: "Centuryroot Tokens",
            CurrencyDe: "Jahrhundertwurzel-Marken",
            NotesEn: "Weekly bound Soul Crystals from Shugo Festival Shop (5 per char).",
            NotesDe: "Wöchentliche gebundene Seelenkristalle aus dem Shugo-Festival-Shop (5 pro Char).",
            IconFile: "Icon_Item_Soulcrystal_All.png"),
        new(
            Id: "shop-shugo-keys",
            Category: "shugo",
            Cadence: "daily",
            Scope: "character",
            MaxCount: 2,
            NameEn: "Shugo Festival Keys",
            NameDe: "Shugo-Festival-Schlüssel",
            ShopEn: "Shugo Festival Instance",
            ShopDe: "Shugo-Festival-Instanz",
            CurrencyEn: "Festival Keys",
            CurrencyDe: "Festival-Schlüssel",
            NotesEn: "Spend daily Shugo Festival Instance keys (2 per char).",
            NotesDe: "Tägliche Shugo-Festival-Instanz-Schlüssel nutzen (2 pro Char).",
            IconFile: "Icon_Item_Currency_Drop_Junk_A_r_076.png"),
        new(
            Id: "shop-shugo-dim-keys",
            Category: "shugo",
            Cadence: "daily",
            Scope: "character",
            MaxCount: 2,
            NameEn: "Dimensional Invasion Keys",
            NameDe: "Dimensionsinfiltrations-Schlüssel",
            ShopEn: "Dimensional Invasion",
            ShopDe: "Dimensionsinvasion",
            CurrencyEn: "Invasion Keys",
            CurrencyDe: "Invasions-Schlüssel",
            NotesEn: "Spend daily Dimensional Invasion keys (2 per char).",
            NotesDe: "Tägliche Schlüssel für die Dimensionsinvasion nutzen (2 pro Char).",
            IconFile: "Icon_Item_Dungeon_Reward_Tickt_A_01.png"),

        // ==================== SUPPLY (Commands, Supply & Legion) ====================
        new(
            Id: "shop-supply-command-scrolls",
            Category: "supply",
            Cadence: "weekly",
            Scope: "character",
            MaxCount: 20,
            NameEn: "Home Territory & Abyss Command Scrolls",
            NameDe: "Heimatgebiets- & Abyss-Befehlsrollen",
            ShopEn: "Command & Supply Merchant",
            ShopDe: "Befehls- & Versorgungshändler",
            CurrencyEn: "Kinah",
            CurrencyDe: "Kinah",
            NotesEn: "Weekly Kinah Command Scrolls for Home Territory & Abyss orders (20 per char).",
            NotesDe: "Wöchentliche Befehlsrollen gegen Kinah für Gebiets- & Abyss-Aufträge (20 pro Char).",
            IconFile: "Icon_Item_QuestScroll_A_001.png"),
        new(
            Id: "shop-supply-duty-missions",
            Category: "supply",
            Cadence: "daily",
            Scope: "character",
            MaxCount: 5,
            NameEn: "Daily Duty Missions",
            NameDe: "Tägliche Dienstmissionen",
            ShopEn: "Duty Board",
            ShopDe: "Dienst-Anschlagtafel",
            CurrencyEn: "Daily Quota",
            CurrencyDe: "Tageskontingent",
            NotesEn: "Complete 5 daily Duty Board missions before 07:00 UTC reset.",
            NotesDe: "5 tägliche Dienstmissionen vor dem 07:00-UTC-Reset abschließen.",
            IconFile: "Icon_Item_QuestScroll_Christmas_Event_A_c_001.png"),
        new(
            Id: "shop-supply-requests",
            Category: "supply",
            Cadence: "daily",
            Scope: "character",
            MaxCount: 3,
            NameEn: "Daily Supply Requests",
            NameDe: "Tägliche Versorgungsaufträge",
            ShopEn: "Abyss / Territory Supply",
            ShopDe: "Abyss- / Gebietsversorgung",
            CurrencyEn: "Daily Quota",
            CurrencyDe: "Tageskontingent",
            NotesEn: "Complete 3 daily Abyss / Territory Supply requests.",
            NotesDe: "3 tägliche Abyss- / Gebiets-Versorgungsaufträge erledigen.",
            IconFile: "Icon_Currency_Box_AchievementGroup_step_4.png")
    };

    private static readonly Dictionary<string, BuiltInShopTemplate> BuiltInById =
        BuiltInTemplates.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> CategoryIconUrlMap = BuildCategoryIconUrlMap();
    private static readonly Dictionary<string, string> BuiltInItemIconUrlMap =
        BuiltInTemplates.ToDictionary(
            t => t.Id,
            t => PlayNcCdnResourcesBase + t.IconFile,
            StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, string> BuildCategoryIconUrlMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cat in BuiltInCategories)
            map[cat.Id] = PlayNcCdnResourcesBase + cat.IconFile;
        map["custom"] = PlayNcCdnResourcesBase + CustomCategoryIconFile;
        return map;
    }

    public static string ResolveCategoryIconUrl(string? categoryId)
    {
        if (!string.IsNullOrWhiteSpace(categoryId) &&
            CategoryIconUrlMap.TryGetValue(categoryId.Trim(), out var url))
        {
            return url;
        }
        return PlayNcCdnResourcesBase + CustomCategoryIconFile;
    }

    public static string ResolveItemIconUrl(string? itemId, string? category = null)
    {
        if (!string.IsNullOrWhiteSpace(itemId) &&
            BuiltInItemIconUrlMap.TryGetValue(itemId.Trim(), out var url))
        {
            return url;
        }
        return ResolveCategoryIconUrl(category);
    }

    public static IReadOnlyDictionary<string, string> GetCategoryIconUrls() => CategoryIconUrlMap;

    public static IReadOnlyDictionary<string, string> GetBuiltInItemIconUrls() => BuiltInItemIconUrlMap;

    private readonly ConfigStore _store;
    private readonly CharacterSyncService _me;
    private readonly AccountRosterService _roster;
    private CombatEngineService? _combat;
    private PvpTrackerService? _pvp;
    private readonly object _autoDedupeLock = new();
    private readonly object _seedSyncLock = new();
    private readonly Dictionary<string, long> _recentAutoEventsMs = new(StringComparer.OrdinalIgnoreCase);
    private long _lastShugoActivityMs;
    private string _lastActivityFingerprint = "";
    private long _lastSeedProbeMs;
    private bool _isReseeding;

    public event Action<ShopTrackerResponseDto>? ShopTrackerUpdated;

    private sealed record CharacterContext(
        string CharacterId,
        string CharacterKey,
        string CharacterName,
        string ServerName,
        int ServerId,
        string Region);

    public ShopTrackerService(
        ConfigStore store,
        CharacterSyncService me,
        AccountRosterService roster,
        CombatEngineService? combat = null,
        PvpTrackerService? pvp = null)
    {
        _store = store;
        _me = me;
        _roster = roster;
        _combat = combat;
        _pvp = pvp;
    }

    public static (string De, string En) GetLiveSyncTransparencyTooltip() =>
        (SyncTransparencyTooltipDe, SyncTransparencyTooltipEn);

    public string GetSyncTransparencyTooltip(string? lang = null) =>
        ResolveIsDe(lang) ? SyncTransparencyTooltipDe : SyncTransparencyTooltipEn;

    public ShopTrackerResponseDto GetSnapshot(string? characterId = null, string? lang = null)
    {
        // Safely re-run idempotent activity backfill if new combat encounters, PvP sessions,
        // or Abyss loot arrived since the last snapshot read.
        TryReseedFromFreshActivity();

        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(characterId);
        var isDe = ResolveIsDe(lang);

        var state = _store.Read(FileName, () => CreateDefaultState(nowUtc, ctx.Region));
        if (NeedsAutoReset(state, nowUtc, ctx.Region))
        {
            state = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), s =>
            {
                EnsureAutoResetLocked(s, nowUtc, ctx.Region);
                return s;
            });
        }

        return BuildResponse(state, ctx, isDe, nowUtc);
    }

    /// <summary>
    /// Instant 1-click "Mark Sold Out / ✓ Done" (or uncheck to 0) for a single shop/limit item.
    /// </summary>
    public ShopTrackerResponseDto MarkItemComplete(
        string itemId,
        bool completed = true,
        string? characterId = null,
        string? lang = null)
    {
        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(characterId);
        var isDe = ResolveIsDe(lang);
        var cleanId = (itemId ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanId))
            return GetSnapshot(characterId, lang);

        var updated = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), state =>
        {
            EnsureAutoResetLocked(state, nowUtc, ctx.Region);
            var meta = FindItemMeta(state, cleanId);
            if (meta is null)
                return state;

            var progressKey = BuildProgressKey(ctx, cleanId, meta.Value.Scope);
            if (completed)
            {
                state.Progress[progressKey] = meta.Value.MaxCount;
            }
            else
            {
                state.Progress.Remove(progressKey);
                state.AutoTrackMeta?.Remove(progressKey);
            }
            return state;
        });

        var resp = BuildResponse(updated, ctx, isDe, nowUtc);
        try { ShopTrackerUpdated?.Invoke(resp); } catch { }
        return resp;
    }

    /// <summary>
    /// Instant 1-click "Mark Sold Out / ✓ Done" (or reset to 0) for an entire shop category
    /// (energy | nightmare | abyss | shugo | supply | custom | all).
    /// </summary>
    public ShopTrackerResponseDto MarkCategoryComplete(
        ShopTrackerCategoryCompleteRequest? req,
        string? lang = null)
    {
        req ??= new ShopTrackerCategoryCompleteRequest();
        var effLang = !string.IsNullOrWhiteSpace(lang) ? lang : req.Lang;
        return MarkCategoryComplete(
            category: req.Category,
            completed: req.Completed ?? true,
            characterId: req.CharacterId,
            lang: effLang,
            cadence: req.Cadence);
    }

    /// <summary>
    /// Instant 1-click "Mark Sold Out / ✓ Done" (or reset to 0) for an entire shop category
    /// (energy | nightmare | abyss | shugo | supply | custom | all).
    /// </summary>
    public ShopTrackerResponseDto MarkCategoryComplete(
        string category,
        bool completed = true,
        string? characterId = null,
        string? lang = null,
        string? cadence = null)
    {
        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(characterId);
        var isDe = ResolveIsDe(lang);
        var catNorm = (category ?? "").Trim().ToLowerInvariant();
        var cadenceNorm = (cadence ?? "all").Trim().ToLowerInvariant();
        bool matchAllCategories = string.IsNullOrWhiteSpace(catNorm) || catNorm == "all";
        bool matchAllCadence = cadenceNorm is not ("daily" or "weekly");

        var updated = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), state =>
        {
            EnsureAutoResetLocked(state, nowUtc, ctx.Region);

            foreach (var tmpl in BuiltInTemplates)
            {
                if (!matchAllCategories && !string.Equals(tmpl.Category, catNorm, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!matchAllCadence && !string.Equals(tmpl.Cadence, cadenceNorm, StringComparison.OrdinalIgnoreCase))
                    continue;

                int maxCount = state.MaxCountOverrides.TryGetValue(tmpl.Id, out var ov) && ov > 0
                    ? ov
                    : tmpl.MaxCount;
                var key = BuildProgressKey(ctx, tmpl.Id, tmpl.Scope);
                if (completed)
                {
                    state.Progress[key] = maxCount;
                }
                else
                {
                    state.Progress.Remove(key);
                    state.AutoTrackMeta?.Remove(key);
                }
            }

            if (state.CustomItems is { Count: > 0 })
            {
                foreach (var c in state.CustomItems)
                {
                    if (string.IsNullOrWhiteSpace(c.Id))
                        continue;
                    var cCat = NormalizeCategory(c.Category);
                    var cCad = string.Equals(c.Cadence, "daily", StringComparison.OrdinalIgnoreCase) ? "daily" : "weekly";
                    if (!matchAllCategories && !string.Equals(cCat, catNorm, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!matchAllCadence && !string.Equals(cCad, cadenceNorm, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var scope = string.Equals(c.Scope, "server", StringComparison.OrdinalIgnoreCase) ? "server" : "character";
                    var key = BuildProgressKey(ctx, c.Id, scope);
                    if (completed)
                    {
                        state.Progress[key] = Math.Max(1, c.MaxCount);
                    }
                    else
                    {
                        state.Progress.Remove(key);
                        state.AutoTrackMeta?.Remove(key);
                    }
                }
            }

            return state;
        });

        var resp = BuildResponse(updated, ctx, isDe, nowUtc);
        try { ShopTrackerUpdated?.Invoke(resp); } catch { }
        return resp;
    }

    private void TryReseedFromFreshActivity()
    {
        var combat = _combat;
        var pvp = _pvp;
        if (combat is null && pvp is null)
            return;

        long nowMs = Environment.TickCount64;
        string fingerprint;
        lock (_seedSyncLock)
        {
            if (_isReseeding)
                return;
            if ((nowMs - _lastSeedProbeMs) < 1500 && !string.IsNullOrEmpty(_lastActivityFingerprint))
                return;
            _lastSeedProbeMs = nowMs;
        }

        try
        {
            fingerprint = ComputeActivityFingerprint(combat, pvp);
        }
        catch
        {
            return;
        }

        lock (_seedSyncLock)
        {
            if (_isReseeding || string.Equals(_lastActivityFingerprint, fingerprint, StringComparison.Ordinal))
                return;
            _isReseeding = true;
            _lastActivityFingerprint = fingerprint;
        }

        try
        {
            SeedFromTodaysActivity(combat!, pvp!);
        }
        catch
        {
            // Keep snapshot resilient even if history files are mid-write
        }
        finally
        {
            lock (_seedSyncLock)
            {
                _isReseeding = false;
            }
        }
    }

    private static string ComputeActivityFingerprint(CombatEngineService? combat, PvpTrackerService? pvp)
    {
        int histCount = 0;
        string latestHistTs = "";
        if (combat is not null)
        {
            var hist = combat.GetHistory();
            if (hist is { Count: > 0 })
            {
                histCount = hist.Count;
                latestHistTs = hist[0]?.TimestampUtc ?? hist[^1]?.TimestampUtc ?? "";
            }
        }

        int sessCount = 0;
        int arenaCount = 0;
        int lootCount = 0;
        string latestLootTs = "";
        if (pvp is not null)
        {
            var ps = pvp.GetState();
            if (ps is not null)
            {
                sessCount = (ps.AbyssSessions?.Count ?? 0) + (ps.ActiveAbyssSession is not null ? 1 : 0);
                arenaCount = ps.ArenaMatches?.Count ?? 0;
            }
            var ls = pvp.GetAbyssLootSummary();
            if (ls?.RecentLoot is { Count: > 0 })
            {
                lootCount = ls.RecentLoot.Count;
                latestLootTs = ls.RecentLoot[0]?.TimestampUtc ?? ls.RecentLoot[^1]?.TimestampUtc ?? "";
            }
        }

        return $"{histCount}|{latestHistTs}|{sessCount}|{arenaCount}|{lootCount}|{latestLootTs}";
    }

    public ShopTrackerResponseDto UpdateItem(ShopTrackerUpdateRequest? req, string? lang = null)
    {
        req ??= new ShopTrackerUpdateRequest();
        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(req.CharacterId);
        var isDe = ResolveIsDe(lang);

        var updated = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), state =>
        {
            EnsureAutoResetLocked(state, nowUtc, ctx.Region);
            var itemId = (req.ItemId ?? "").Trim();
            if (string.IsNullOrWhiteSpace(itemId))
                return state;

            var meta = FindItemMeta(state, itemId);
            if (meta is null)
                return state;

            int maxCount = meta.Value.MaxCount;
            if (req.MaxCount is > 0)
            {
                maxCount = Math.Clamp(req.MaxCount.Value, 1, 999);
                if (meta.Value.IsCustom)
                {
                    var custom = state.CustomItems.FirstOrDefault(c =>
                        string.Equals(c.Id, itemId, StringComparison.OrdinalIgnoreCase));
                    if (custom is not null)
                        custom.MaxCount = maxCount;
                }
                else
                {
                    state.MaxCountOverrides[itemId] = maxCount;
                }
            }

            var progressKey = BuildProgressKey(ctx, itemId, meta.Value.Scope);
            state.Progress.TryGetValue(progressKey, out var current);

            int next;
            if (req.SetCount.HasValue)
            {
                next = Math.Clamp(req.SetCount.Value, 0, maxCount);
            }
            else if (req.Delta.HasValue)
            {
                next = Math.Clamp(current + req.Delta.Value, 0, maxCount);
            }
            else if (req.MaxCount is > 0)
            {
                next = Math.Clamp(current, 0, maxCount);
            }
            else
            {
                next = current >= maxCount ? 0 : current + 1;
            }

            if (next <= 0)
            {
                state.Progress.Remove(progressKey);
                state.AutoTrackMeta?.Remove(progressKey);
            }
            else
            {
                state.Progress[progressKey] = next;
            }

            return state;
        });

        var resp = BuildResponse(updated, ctx, isDe, nowUtc);
        try { ShopTrackerUpdated?.Invoke(resp); } catch { }
        return resp;
    }

    /// <summary>
    /// Automatically increments matching Shop / Odyle Energy / Crafting limits whenever
    /// passive Npcap 0x561E / 0x561B item-acquisition packets fire in Aion 2.
    /// Accepts verified Aion 2 itemIds directly even if name lookup is partial or localized (DE/EN/KR).
    /// </summary>
    public ShopTrackerResponseDto? RecordAutoItemAcquired(int itemId, string? itemName, long quantity, bool isInAbyss)
    {
        var cleanName = (itemName ?? "").Trim();
        var knownCategory = Aion2CatalogService.ClassifyKnownTrackedItemId(itemId);
        bool hasUsableName = !string.IsNullOrWhiteSpace(cleanName) &&
                             !cleanName.StartsWith("Item #", StringComparison.OrdinalIgnoreCase);
        if (!hasUsableName && knownCategory is null)
            return null;

        long nowMs = Environment.TickCount64;
        string dedupeKey = $"item:{itemId}:{quantity}:{(hasUsableName ? cleanName.ToLowerInvariant() : knownCategory)}";
        lock (_autoDedupeLock)
        {
            if (_recentAutoEventsMs.TryGetValue(dedupeKey, out var prevMs) && (nowMs - prevMs) < 2500)
                return null;
            _recentAutoEventsMs[dedupeKey] = nowMs;
            if (_recentAutoEventsMs.Count > 256)
                _recentAutoEventsMs.Clear();
        }

        bool recentShugo = (nowMs - Interlocked.Read(ref _lastShugoActivityMs)) < 15 * 60_000;
        var targets = MatchShopTargetsForItem(
            itemId,
            hasUsableName ? cleanName : "",
            quantity,
            isInAbyss,
            recentShugo,
            out bool markShugoActivity);

        if (markShugoActivity)
            Interlocked.Exchange(ref _lastShugoActivityMs, nowMs);

        if (targets.Count == 0)
            return null;

        var label = hasUsableName ? cleanName : $"{knownCategory} (#{itemId})";
        return ApplyAutoIncrement(targets, $"Live Npcap: {label}");
    }

    private static List<(string ItemId, int Delta)> MatchShopTargetsForItem(
        int itemId,
        string cleanName,
        long quantity,
        bool isInAbyss,
        bool recentShugo,
        out bool markShugoActivity)
    {
        markShugoActivity = false;
        var targets = new List<(string ItemId, int Delta)>();
        int qty = (int)Math.Clamp(quantity <= 0 ? 1 : quantity, 1, 20);
        var lower = (cleanName ?? "").Trim().ToLowerInvariant();
        var knownCat = Aion2CatalogService.ClassifyKnownTrackedItemId(itemId);

        // 1. Direct verified Aion 2 item ID classification (works regardless of client language or partial name)
        if (knownCat is not null)
        {
            switch (knownCat)
            {
                case "odyle-energy":
                    targets.Add(("shop-energy-morph-char", qty));
                    return targets;
                case "stigma-shard":
                    targets.Add((isInAbyss ? "shop-abyss-stigma" : recentShugo ? "shop-shugo-stigma" : "shop-nightmare-stigma", 1));
                    return targets;
                case "daevanion-crystal":
                    targets.Add(("shop-nightmare-daevanion", 1));
                    return targets;
                case "soul-codex":
                    targets.Add(("shop-nightmare-soul-codex", 1));
                    return targets;
                case "potential-stone":
                    targets.Add(("shop-abyss-potential", 1));
                    return targets;
                case "abyss-manastone":
                    targets.Add(("shop-abyss-manastones", 1));
                    return targets;
                case "abyss-soulstone":
                    targets.Add(("shop-abyss-soulstones", 1));
                    return targets;
                case "soul-crystal":
                    targets.Add(("shop-shugo-soul-crystals", 1));
                    return targets;
                case "shugo-key":
                case "centuryroot-token":
                    markShugoActivity = true;
                    targets.Add(("shop-shugo-keys", 1));
                    return targets;
                case "dimensional-key":
                    targets.Add(("shop-shugo-dim-keys", 1));
                    return targets;
                case "command-scroll":
                    targets.Add(("shop-supply-command-scrolls", 1));
                    return targets;
                case "phantasmal-fragment":
                    targets.Add(("shop-nightmare-attempts", 1));
                    return targets;
                case "hidden-cube-key":
                case "duty-mission":
                    targets.Add(("shop-supply-duty-missions", 1));
                    return targets;
                case "amplify-stone":
                    if (isInAbyss)
                        targets.Add(("shop-supply-requests", 1));
                    return targets;
            }
        }

        if (string.IsNullOrWhiteSpace(lower))
            return targets;

        // 2. Comprehensive DE/EN/KR keyword matching (verified against official Aion 2 item_names.json)
        // Require "energy"/"energie" (or DE "odenergie"/"oduenergie") so raw gathering ore
        // ("Odyle", "Pure Odyle", "Od", "Feines Od", "Reines Od") NEVER falsely counts as Odyle Energy!
        bool isOdyleEnergy =
            ((lower.Contains("odyle") || lower.Contains("odella") || lower.Contains("odele") || lower.Contains("obyle")) &&
             (lower.Contains("energy") || lower.Contains("energie"))) ||
            lower.Contains("odenergie") ||
            lower.Contains("oduenergie") ||
            lower.Contains("오드 에너지") ||
            lower.Contains("오델라 에너지");

        if (isOdyleEnergy)
        {
            // Auto-track Odyle Energy Substance Morph (char quota first, then server-shared spillover)
            targets.Add(("shop-energy-morph-char", qty));
        }
        else if (lower.Contains("stigma shard") || lower.Contains("stigmasplitter") || lower.Contains("stigma-splitter") ||
                 lower.Contains("stigmascherbe") || lower.Contains("stigma-scherbe") ||
                 lower.Contains("스티그마 샤드") || lower.Contains("스티그마 조각"))
        {
            if (isInAbyss)
                targets.Add(("shop-abyss-stigma", 1));
            else if (recentShugo)
                targets.Add(("shop-shugo-stigma", 1));
            else
                targets.Add(("shop-nightmare-stigma", 1));
        }
        else if (lower.Contains("daevanion crystal") || lower.Contains("daevanion-kristall") ||
                 lower.Contains("daevanion kristall") || lower.Contains("데바니온 결정"))
        {
            targets.Add(("shop-nightmare-daevanion", 1));
        }
        else if (lower.Contains("soul codex") || lower.Contains("seelenkodex") ||
                 lower.Contains("buch der seele") || lower.Contains("코덱스"))
        {
            targets.Add(("shop-nightmare-soul-codex", 1));
        }
        else if (lower.Contains("potential stone") || lower.Contains("potenzialstein") ||
                 lower.Contains("potenzial-verstärkungsstein") || lower.Contains("potenzialverstärkungsstein") ||
                 lower.Contains("잠재력"))
        {
            targets.Add(("shop-abyss-potential", 1));
        }
        else if ((lower.Contains("abyss") || lower.Contains("abyssal") || lower.Contains("abgrund")) &&
                 (lower.Contains("manastone") || lower.Contains("manastein") || lower.Contains("마석")))
        {
            targets.Add(("shop-abyss-manastones", 1));
        }
        else if ((lower.Contains("abyss") || lower.Contains("abyssal") || lower.Contains("abgrund")) &&
                 (lower.Contains("soulstone") || lower.Contains("seelenstein") || lower.Contains("영혼석")))
        {
            targets.Add(("shop-abyss-soulstones", 1));
        }
        else if (lower.Contains("soul crystal") || lower.Contains("seelenkristall") || lower.Contains("영혼 결정"))
        {
            targets.Add(("shop-shugo-soul-crystals", 1));
        }
        else if (((lower.Contains("shugo") || lower.Contains("shugofesta")) &&
                  (lower.Contains("key") || lower.Contains("schlüssel") || lower.Contains("열쇠"))) ||
                 lower.Contains("centuryroot") || lower.Contains("ginsengmarke") || lower.Contains("jahrhundertwurzel"))
        {
            markShugoActivity = true;
            targets.Add(("shop-shugo-keys", 1));
        }
        else if ((lower.Contains("dimensional") || lower.Contains("dimensionale") ||
                  lower.Contains("dimensionsinvasion") || lower.Contains("dimensionsinfiltration")) &&
                 (lower.Contains("key") || lower.Contains("schlüssel") || lower.Contains("열쇠") ||
                  lower.Contains("merit chest") || lower.Contains("ehrentruhe")))
        {
            targets.Add(("shop-shugo-dim-keys", 1));
        }
        else if (lower.Contains("command scroll") || lower.Contains("befehlsrolle") ||
                 lower.Contains("root command") || lower.Contains("abyss command") ||
                 lower.Contains("base command") || lower.Contains("abyss-schriftrolle") ||
                 lower.Contains("westwurzel") || lower.Contains("ostwurzel") ||
                 lower.Contains("지령서"))
        {
            targets.Add(("shop-supply-command-scrolls", 1));
        }
        else if (lower.Contains("phantasmal fragment") || lower.Contains("phantomfragment") ||
                 lower.Contains("phantasma-fragment") || lower.Contains("nightmare dungeon challenge ticket") ||
                 lower.Contains("albtraum-dungeon"))
        {
            targets.Add(("shop-nightmare-attempts", 1));
        }
        else if (lower.Contains("abyss supply") || lower.Contains("supply request") ||
                 lower.Contains("versorgungsauftrag") ||
                 (isInAbyss && (lower.Contains("amplify stone") || lower.Contains("zenitstein"))))
        {
            targets.Add(("shop-supply-requests", 1));
        }
        else if (lower.Contains("hidden cube") || lower.Contains("versteckter kubus") ||
                 lower.Contains("versteckter würfel") || lower.Contains("cube key") ||
                 lower.Contains("duty mission") || lower.Contains("duty quest") ||
                 lower.Contains("dienstmission") || lower.Contains("pflicht-quest"))
        {
            targets.Add(("shop-supply-duty-missions", 1));
        }

        return targets;
    }

    /// <summary>
    /// Automatically increments daily/weekly activity quotas when live Aion 2 combat/dungeon/event
    /// completions are observed passively via Npcap.
    /// </summary>
    public ShopTrackerResponseDto? RecordAutoActivity(string activityType, string? detailLabel = null)
    {
        var act = NormalizeActivityType(activityType);
        if (string.IsNullOrWhiteSpace(act))
            return null;

        long nowMs = Environment.TickCount64;
        string dedupeKey = $"act:{act}:{(detailLabel ?? "").Trim().ToLowerInvariant()}";
        long cooldownMs = act is "abyss" ? 120_000 : 15_000;
        lock (_autoDedupeLock)
        {
            if (_recentAutoEventsMs.TryGetValue(dedupeKey, out var prevMs) && (nowMs - prevMs) < cooldownMs)
                return null;
            _recentAutoEventsMs[dedupeKey] = nowMs;
            if (_recentAutoEventsMs.Count > 256)
                _recentAutoEventsMs.Clear();
        }

        var targets = MapActivityToShopTargets(act, out bool markShugoActivity);
        if (markShugoActivity)
            Interlocked.Exchange(ref _lastShugoActivityMs, nowMs);

        if (targets.Count == 0)
            return null;

        var src = string.IsNullOrWhiteSpace(detailLabel) ? $"Live Npcap: {act}" : $"Live Npcap: {detailLabel.Trim()}";
        return ApplyAutoIncrement(targets, src);
    }

    /// <summary>
    /// Idempotent backfill that inspects today's &amp; this week's already-recorded real encounters
    /// (combat-history.json) and PvP sessions / Arena matches / Abyss loot (pvp.json) and updates
    /// matching daily/weekly shop &amp; activity quotas without ever double-counting.
    /// </summary>
    public int SeedFromTodaysActivity(CombatEngineService? combat, PvpTrackerService? pvp)
    {
        if (combat is not null) _combat ??= combat;
        if (pvp is not null) _pvp ??= pvp;

        if (combat is null && pvp is null)
            return 0;

        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(null);
        var isDe = ResolveIsDe(null);
        var dailyBoundary = TimerChecklistService.ComputeLastDailyBoundaryUtc(nowUtc, ctx.Region);
        var weeklyBoundary = TimerChecklistService.ComputeLastWeeklyBoundaryUtc(nowUtc, ctx.Region);

        var candidateEvents = new List<(string EventKey, string ItemId, int Delta, DateTime OccurredUtc, string SourceLabel)>();

        // 1. Real archived combat encounters from combat-history.json
        if (combat is not null)
        {
            List<EncounterSummaryDto>? history = null;
            try { history = combat.GetHistory(); } catch { }

            if (history is { Count: > 0 })
            {
                foreach (var enc in history)
                {
                    if (enc is null || enc.IsDummy ||
                        string.Equals(enc.Mode, "simulator", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!TryParseUtcTimestamp(enc.TimestampUtc, out var encUtc) || encUtc < weeklyBoundary)
                        continue;

                    var combined = $"{enc.EncounterName} {enc.InstanceName} {enc.BossName}".Trim();
                    var act = Aion2CatalogService.ClassifyActivityFromName(combined);
                    if (string.IsNullOrWhiteSpace(act))
                        continue;

                    var targets = MapActivityToShopTargets(act, out _);
                    if (targets.Count == 0)
                        continue;

                    var label = !string.IsNullOrWhiteSpace(enc.BossName) ? enc.BossName : enc.EncounterName;
                    var encKeyBase = string.IsNullOrWhiteSpace(enc.Id) ? $"{encUtc.Ticks}:{act}" : enc.Id.Trim();
                    foreach (var (targetId, delta) in targets)
                    {
                        candidateEvents.Add(($"enc:{encKeyBase}:{targetId}", targetId, delta, encUtc, $"Live Backfill: {label}"));
                    }
                }
            }
        }

        // 2. PvP Abyss sessions, Arena of Solitude matches & Abyss loot from pvp.json
        if (pvp is not null)
        {
            PvpStateDto? pvpState = null;
            AbyssLootSummaryDto? lootSummary = null;
            try { pvpState = pvp.GetState(); } catch { }
            try { lootSummary = pvp.GetAbyssLootSummary(); } catch { }

            if (pvpState is not null)
            {
                var allSessions = new List<PvpAbyssSessionDto>();
                if (pvpState.ActiveAbyssSession is not null)
                    allSessions.Add(pvpState.ActiveAbyssSession);
                if (pvpState.AbyssSessions is { Count: > 0 })
                    allSessions.AddRange(pvpState.AbyssSessions);

                var seenSessionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var sess in allSessions)
                {
                    if (sess is null || string.IsNullOrWhiteSpace(sess.Id) || !seenSessionIds.Add(sess.Id))
                        continue;
                    if (!TryParseUtcTimestamp(sess.StartedUtc, out var sessUtc) || sessUtc < dailyBoundary)
                        continue;

                    var zone = string.IsNullOrWhiteSpace(sess.Zone) ? "Abyss" : sess.Zone.Trim();
                    candidateEvents.Add(($"abyss:{sess.Id}:shop-supply-requests", "shop-supply-requests", 1, sessUtc, $"Live Backfill: {zone}"));
                }

                if (pvpState.ArenaMatches is { Count: > 0 })
                {
                    foreach (var match in pvpState.ArenaMatches)
                    {
                        if (match is null || string.IsNullOrWhiteSpace(match.Id))
                            continue;
                        if (!TryParseUtcTimestamp(match.TimestampUtc, out var matchUtc) || matchUtc < dailyBoundary)
                            continue;

                        var opp = string.IsNullOrWhiteSpace(match.OpponentName) ? "Arena" : $"Arena vs {match.OpponentName.Trim()}";
                        candidateEvents.Add(($"arena:{match.Id}:shop-supply-duty-missions", "shop-supply-duty-missions", 1, matchUtc, $"Live Backfill: {opp}"));
                    }
                }
            }

            if (lootSummary?.RecentLoot is { Count: > 0 })
            {
                foreach (var loot in lootSummary.RecentLoot)
                {
                    if (loot is null || string.IsNullOrWhiteSpace(loot.ItemName))
                        continue;
                    if (!TryParseUtcTimestamp(loot.TimestampUtc, out var lootUtc) || lootUtc < weeklyBoundary)
                        continue;

                    var targets = MatchShopTargetsForItem(0, loot.ItemName, loot.Quantity, isInAbyss: true, recentShugo: false, out _);
                    if (targets.Count == 0)
                        continue;

                    var lootId = string.IsNullOrWhiteSpace(loot.Id) ? $"{lootUtc.Ticks}:{loot.ItemName}" : loot.Id.Trim();
                    foreach (var (targetId, delta) in targets)
                    {
                        candidateEvents.Add(($"abyssloot:{lootId}:{targetId}", targetId, delta, lootUtc, $"Live Backfill: {loot.ItemName.Trim()}"));
                    }
                }
            }
        }

        if (candidateEvents.Count == 0)
            return 0;

        int seededCount = 0;
        var updated = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), state =>
        {
            EnsureAutoResetLocked(state, nowUtc, ctx.Region);
            state.AutoTrackMeta ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            state.SeededEventIds ??= new List<string>();
            var seededSet = new HashSet<string>(state.SeededEventIds, StringComparer.OrdinalIgnoreCase);

            foreach (var ev in candidateEvents)
            {
                if (seededSet.Contains(ev.EventKey))
                    continue;

                var targetId = ev.ItemId;
                var meta = FindItemMeta(state, targetId);
                if (meta is null)
                    continue;

                // Enforce cadence boundary (daily items only seed from today; weekly items seed from this week)
                bool isDaily = BuiltInById.TryGetValue(targetId, out var tmpl)
                    ? string.Equals(tmpl.Cadence, "daily", StringComparison.OrdinalIgnoreCase)
                    : string.Equals(
                        state.CustomItems.FirstOrDefault(c => string.Equals(c.Id, targetId, StringComparison.OrdinalIgnoreCase))?.Cadence,
                        "daily",
                        StringComparison.OrdinalIgnoreCase);

                if (isDaily && ev.OccurredUtc < dailyBoundary)
                    continue;
                if (!isDaily && ev.OccurredUtc < weeklyBoundary)
                    continue;

                // Mark as seeded so we never re-evaluate or double-count this event even if already maxed
                seededSet.Add(ev.EventKey);
                state.SeededEventIds.Add(ev.EventKey);

                var progressKey = BuildProgressKey(ctx, targetId, meta.Value.Scope);
                state.Progress.TryGetValue(progressKey, out var cur);

                // Spill Odyle Energy Substance Morph from char quota (4) into server-shared quota (16)
                if (string.Equals(targetId, "shop-energy-morph-char", StringComparison.OrdinalIgnoreCase) && cur >= meta.Value.MaxCount)
                {
                    targetId = "shop-energy-morph-server";
                    meta = FindItemMeta(state, targetId);
                    if (meta is null) continue;
                    progressKey = BuildProgressKey(ctx, targetId, meta.Value.Scope);
                    state.Progress.TryGetValue(progressKey, out cur);
                }

                if (cur >= meta.Value.MaxCount)
                    continue;

                var next = Math.Clamp(cur + Math.Max(1, ev.Delta), 0, meta.Value.MaxCount);
                if (next != cur)
                {
                    state.Progress[progressKey] = next;
                    state.AutoTrackMeta[progressKey] = $"{ev.OccurredUtc:O}|{ev.SourceLabel}";
                    seededCount++;
                }
            }

            if (state.SeededEventIds.Count > 500)
                state.SeededEventIds = state.SeededEventIds.Skip(state.SeededEventIds.Count - 400).ToList();

            return state;
        });

        if (seededCount > 0)
        {
            var resp = BuildResponse(updated, ctx, isDe, nowUtc);
            try { ShopTrackerUpdated?.Invoke(resp); } catch { }
        }

        return seededCount;
    }

    private static string? NormalizeActivityType(string? raw)
    {
        var act = (raw ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(act))
            return null;

        return act switch
        {
            "expedition" or "conquest" or "transcendence" or "sanctuary" or "nightmare"
                or "shugo" or "dimensional" or "supply" or "duty" or "abyss" or "arena" or "fieldboss" => act,
            _ => Aion2CatalogService.ClassifyActivityFromName(act)
        };
    }

    private static List<(string ItemId, int Delta)> MapActivityToShopTargets(string act, out bool markShugoActivity)
    {
        markShugoActivity = false;
        var targets = new List<(string ItemId, int Delta)>();
        switch (act)
        {
            case "expedition":
            case "conquest":
            case "transcendence":
            case "sanctuary":
                targets.Add(("shop-energy-daily-cap", 1));
                break;
            case "nightmare":
                targets.Add(("shop-nightmare-attempts", 1));
                break;
            case "shugo":
                markShugoActivity = true;
                targets.Add(("shop-shugo-keys", 1));
                break;
            case "dimensional":
                targets.Add(("shop-shugo-dim-keys", 1));
                break;
            case "supply":
            case "abyss":
                targets.Add(("shop-supply-requests", 1));
                break;
            case "duty":
            case "fieldboss":
            case "arena":
                targets.Add(("shop-supply-duty-missions", 1));
                break;
        }
        return targets;
    }

    private static bool TryParseUtcTimestamp(string? raw, out DateTime utc)
    {
        const DateTimeStyles styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
        if (!string.IsNullOrWhiteSpace(raw) &&
            DateTime.TryParse(raw, CultureInfo.InvariantCulture, styles, out utc))
        {
            return true;
        }
        utc = default;
        return false;
    }

    private ShopTrackerResponseDto? ApplyAutoIncrement(List<(string ItemId, int Delta)> targets, string sourceLabel)
    {
        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(null);
        var isDe = ResolveIsDe(null);
        bool changed = false;

        var updated = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), state =>
        {
            EnsureAutoResetLocked(state, nowUtc, ctx.Region);
            state.AutoTrackMeta ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (rawItemId, delta) in targets)
            {
                var targetId = rawItemId;
                var meta = FindItemMeta(state, targetId);
                if (meta is null) continue;

                var progressKey = BuildProgressKey(ctx, targetId, meta.Value.Scope);
                state.Progress.TryGetValue(progressKey, out var cur);

                // Spill Odyle Energy Substance Morph from character quota (4) into server-shared quota (16) automatically
                if (string.Equals(targetId, "shop-energy-morph-char", StringComparison.OrdinalIgnoreCase) && cur >= meta.Value.MaxCount)
                {
                    targetId = "shop-energy-morph-server";
                    meta = FindItemMeta(state, targetId);
                    if (meta is null) continue;
                    progressKey = BuildProgressKey(ctx, targetId, meta.Value.Scope);
                    state.Progress.TryGetValue(progressKey, out cur);
                }

                if (cur >= meta.Value.MaxCount)
                    continue;

                var next = Math.Clamp(cur + Math.Max(1, delta), 0, meta.Value.MaxCount);
                if (next != cur)
                {
                    state.Progress[progressKey] = next;
                    state.AutoTrackMeta[progressKey] = $"{nowUtc:O}|{sourceLabel}";
                    changed = true;
                }
            }

            return state;
        });

        if (!changed)
            return null;

        var resp = BuildResponse(updated, ctx, isDe, nowUtc);
        try { ShopTrackerUpdated?.Invoke(resp); } catch { }
        return resp;
    }

    public ShopTrackerResponseDto ResetProgress(ShopTrackerResetRequest? req, string? lang = null)
    {
        req ??= new ShopTrackerResetRequest();
        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(req.CharacterId);
        var isDe = ResolveIsDe(lang);
        var cadence = (req.Cadence ?? "all").Trim().ToLowerInvariant();

        var updated = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), state =>
        {
            EnsureAutoResetLocked(state, nowUtc, ctx.Region);

            var matchingIds = GetItemIdsByCadence(state, cadence);
            var charPrefix = $"char:{ctx.CharacterKey}:";
            var serverPrefix = $"server:{BuildServerScopeKey(ctx)}:";

            var keysToRemove = state.Progress.Keys
                .Where(k =>
                {
                    if (k.StartsWith(charPrefix, StringComparison.OrdinalIgnoreCase))
                        return matchingIds.Contains(k[charPrefix.Length..]);
                    if (k.StartsWith(serverPrefix, StringComparison.OrdinalIgnoreCase))
                        return matchingIds.Contains(k[serverPrefix.Length..]);
                    return false;
                })
                .ToList();

            foreach (var k in keysToRemove)
            {
                state.Progress.Remove(k);
                state.AutoTrackMeta?.Remove(k);
            }

            return state;
        });

        var resp = BuildResponse(updated, ctx, isDe, nowUtc);
        try { ShopTrackerUpdated?.Invoke(resp); } catch { }
        return resp;
    }

    public ShopTrackerResponseDto UpsertOrDeleteCustomItem(ShopTrackerCustomItemRequest? req, string? lang = null)
    {
        req ??= new ShopTrackerCustomItemRequest();
        var nowUtc = DateTime.UtcNow;
        var ctx = ResolveCharacterContext(req.CharacterId);
        var isDe = ResolveIsDe(lang);
        var action = (req.Action ?? "upsert").Trim().ToLowerInvariant();
        var itemId = !string.IsNullOrWhiteSpace(req.Id) ? req.Id.Trim() : (req.ItemId ?? "").Trim();

        var updated = _store.Update(FileName, () => CreateDefaultState(nowUtc, ctx.Region), state =>
        {
            EnsureAutoResetLocked(state, nowUtc, ctx.Region);

            if (action is "delete" or "remove")
            {
                if (!string.IsNullOrWhiteSpace(itemId))
                {
                    state.CustomItems.RemoveAll(c => string.Equals(c.Id, itemId, StringComparison.OrdinalIgnoreCase));
                    state.MaxCountOverrides.Remove(itemId);
                    var staleKeys = state.Progress.Keys
                        .Where(k => k.EndsWith($":{itemId}", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    foreach (var k in staleKeys)
                        state.Progress.Remove(k);
                }
                return state;
            }

            if (action == "reset-limit")
            {
                if (!string.IsNullOrWhiteSpace(itemId))
                    state.MaxCountOverrides.Remove(itemId);
                return state;
            }

            // Built-in item limit adjustment via /api/shop-tracker/custom
            if (!string.IsNullOrWhiteSpace(itemId) && BuiltInById.ContainsKey(itemId))
            {
                if (req.MaxCount is > 0)
                {
                    var clampedMax = Math.Clamp(req.MaxCount.Value, 1, 999);
                    state.MaxCountOverrides[itemId] = clampedMax;
                    foreach (var key in state.Progress.Keys
                        .Where(k => k.EndsWith($":{itemId}", StringComparison.OrdinalIgnoreCase))
                        .ToList())
                    {
                        if (state.Progress[key] > clampedMax)
                            state.Progress[key] = clampedMax;
                    }
                }
                return state;
            }

            var nameDe = !string.IsNullOrWhiteSpace(req.NameDe) ? req.NameDe.Trim() : (req.Name ?? "").Trim();
            var nameEn = !string.IsNullOrWhiteSpace(req.NameEn) ? req.NameEn.Trim() : (req.Name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(nameDe) && string.IsNullOrWhiteSpace(nameEn))
                return state;

            if (string.IsNullOrWhiteSpace(nameDe)) nameDe = nameEn;
            if (string.IsNullOrWhiteSpace(nameEn)) nameEn = nameDe;

            var effId = string.IsNullOrWhiteSpace(itemId)
                ? "shop-custom-" + Guid.NewGuid().ToString("N")[..8]
                : itemId;
            var effCategory = NormalizeCategory(req.Category);
            var effCadence = string.Equals(req.Cadence, "daily", StringComparison.OrdinalIgnoreCase) ? "daily" : "weekly";
            var effScope = string.Equals(req.Scope, "server", StringComparison.OrdinalIgnoreCase) ? "server" : "character";
            var effMax = Math.Clamp(req.MaxCount ?? 1, 1, 999);

            var existing = state.CustomItems.FirstOrDefault(c =>
                string.Equals(c.Id, effId, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                existing.Category = effCategory;
                existing.NameDe = nameDe;
                existing.NameEn = nameEn;
                existing.ShopName = (req.ShopName ?? existing.ShopName).Trim();
                existing.Currency = (req.Currency ?? existing.Currency).Trim();
                existing.Cadence = effCadence;
                existing.Scope = effScope;
                existing.MaxCount = effMax;
                existing.Notes = (req.Notes ?? existing.Notes).Trim();
            }
            else
            {
                state.CustomItems.Add(new ShopTrackerCustomRecord
                {
                    Id = effId,
                    Category = effCategory,
                    NameDe = nameDe,
                    NameEn = nameEn,
                    ShopName = string.IsNullOrWhiteSpace(req.ShopName) ? (isDe ? "Eigener Shop" : "Custom Shop") : req.ShopName.Trim(),
                    Currency = (req.Currency ?? "").Trim(),
                    Cadence = effCadence,
                    Scope = effScope,
                    MaxCount = effMax,
                    Notes = (req.Notes ?? "").Trim()
                });
            }

            return state;
        });

        var resp = BuildResponse(updated, ctx, isDe, nowUtc);
        try { ShopTrackerUpdated?.Invoke(resp); } catch { }
        return resp;
    }

    // ==================== INTERNAL HELPERS ====================

    private bool ResolveIsDe(string? lang)
    {
        var eff = string.IsNullOrWhiteSpace(lang) ? _store.GetSettings().Language : lang;
        return !(eff ?? "de").Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
    }

    private CharacterContext ResolveCharacterContext(string? requestedCharId)
    {
        var settings = _store.GetSettings();
        var current = _me.GetCurrent();
        var roster = _roster.GetRoster();
        var defaultRegion = PlayNcArmoryService.NormalizeRegion(settings.DefaultRegion);
        var defaultServer = PlayNcArmoryService.NormalizeServerName(settings.DefaultServer);

        if (!string.IsNullOrWhiteSpace(requestedCharId))
        {
            var needle = requestedCharId.Trim();
            var match = roster.FirstOrDefault(c =>
                string.Equals(c.Id, needle, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.Name, needle, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                var srvName = PlayNcArmoryService.NormalizeServerName(match.ServerName);
                var reg = PlayNcArmoryService.NormalizeRegion(string.IsNullOrWhiteSpace(match.Region) ? defaultRegion : match.Region);
                return new CharacterContext(
                    CharacterId: match.Id,
                    CharacterKey: BuildCharacterKey(match.Id, match.Name, match.ServerId, srvName),
                    CharacterName: match.Name,
                    ServerName: string.IsNullOrWhiteSpace(srvName) ? defaultServer : srvName,
                    ServerId: match.ServerId,
                    Region: reg);
            }

            if (!string.IsNullOrWhiteSpace(current.Name) &&
                (string.Equals(current.Profile?.Id, needle, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(current.Name, needle, StringComparison.OrdinalIgnoreCase)))
            {
                var cid = !string.IsNullOrWhiteSpace(current.Profile?.Id) ? current.Profile.Id : current.Name;
                var srvName = PlayNcArmoryService.NormalizeServerName(current.ServerName);
                var reg = PlayNcArmoryService.NormalizeRegion(string.IsNullOrWhiteSpace(current.Region) ? defaultRegion : current.Region);
                return new CharacterContext(
                    CharacterId: cid,
                    CharacterKey: BuildCharacterKey(cid, current.Name, current.ServerId, srvName),
                    CharacterName: current.Name,
                    ServerName: string.IsNullOrWhiteSpace(srvName) ? defaultServer : srvName,
                    ServerId: current.ServerId,
                    Region: reg);
            }

            return new CharacterContext(
                CharacterId: needle,
                CharacterKey: NormalizeKeyToken(needle),
                CharacterName: needle,
                ServerName: !string.IsNullOrWhiteSpace(current.ServerName) ? PlayNcArmoryService.NormalizeServerName(current.ServerName) : defaultServer,
                ServerId: current.ServerId,
                Region: PlayNcArmoryService.NormalizeRegion(!string.IsNullOrWhiteSpace(current.Region) ? current.Region : defaultRegion));
        }

        if (!string.IsNullOrWhiteSpace(current.Name))
        {
            var cid = !string.IsNullOrWhiteSpace(current.Profile?.Id) ? current.Profile.Id : current.Name;
            var srvName = PlayNcArmoryService.NormalizeServerName(current.ServerName);
            var reg = PlayNcArmoryService.NormalizeRegion(string.IsNullOrWhiteSpace(current.Region) ? defaultRegion : current.Region);
            return new CharacterContext(
                CharacterId: cid,
                CharacterKey: BuildCharacterKey(cid, current.Name, current.ServerId, srvName),
                CharacterName: current.Name,
                ServerName: string.IsNullOrWhiteSpace(srvName) ? defaultServer : srvName,
                ServerId: current.ServerId,
                Region: reg);
        }

        var active = _roster.GetActive();
        if (active is not null)
        {
            var srvName = PlayNcArmoryService.NormalizeServerName(active.ServerName);
            var reg = PlayNcArmoryService.NormalizeRegion(string.IsNullOrWhiteSpace(active.Region) ? defaultRegion : active.Region);
            return new CharacterContext(
                CharacterId: active.Id,
                CharacterKey: BuildCharacterKey(active.Id, active.Name, active.ServerId, srvName),
                CharacterName: active.Name,
                ServerName: string.IsNullOrWhiteSpace(srvName) ? defaultServer : srvName,
                ServerId: active.ServerId,
                Region: reg);
        }

        return new CharacterContext(
            CharacterId: "default",
            CharacterKey: "default",
            CharacterName: "Main",
            ServerName: string.IsNullOrWhiteSpace(defaultServer) ? "Lumiel" : defaultServer,
            ServerId: 0,
            Region: defaultRegion);
    }

    private static string BuildCharacterKey(string? id, string? name, int serverId, string? serverName)
    {
        var cleanId = (id ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(cleanId) &&
            !cleanId.StartsWith("pkt-", StringComparison.OrdinalIgnoreCase) &&
            !cleanId.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
        {
            return cleanId;
        }

        var nameTok = NormalizeKeyToken(name);
        var srvTok = serverId > 0 ? serverId.ToString(CultureInfo.InvariantCulture) : NormalizeKeyToken(serverName);
        return string.IsNullOrWhiteSpace(srvTok) ? nameTok : $"{nameTok}@{srvTok}";
    }

    private static string BuildServerScopeKey(CharacterContext ctx)
    {
        var reg = PlayNcArmoryService.NormalizeRegion(ctx.Region);
        if (ctx.ServerId > 0)
            return $"{reg}:{ctx.ServerId}";
        var srv = NormalizeKeyToken(ctx.ServerName);
        return string.IsNullOrWhiteSpace(srv) ? $"{reg}:default" : $"{reg}:{srv}";
    }

    private static string BuildProgressKey(CharacterContext ctx, string itemId, string scope) =>
        string.Equals(scope, "server", StringComparison.OrdinalIgnoreCase)
            ? $"server:{BuildServerScopeKey(ctx)}:{itemId}"
            : $"char:{ctx.CharacterKey}:{itemId}";

    private static string NormalizeKeyToken(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "default";
        var filtered = new string(raw.Trim().ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
        return string.IsNullOrWhiteSpace(filtered) ? "default" : filtered;
    }

    private static string NormalizeCategory(string? raw)
    {
        var c = (raw ?? "").Trim().ToLowerInvariant();
        return c is "energy" or "nightmare" or "abyss" or "shugo" or "supply" or "custom" ? c : "custom";
    }

    private static ShopTrackerPersistedState CreateDefaultState(DateTime nowUtc, string? region) => new()
    {
        LastDailyResetUtc = TimerChecklistService.ComputeLastDailyBoundaryUtc(nowUtc, region).ToString("O"),
        LastWeeklyResetUtc = TimerChecklistService.ComputeLastWeeklyBoundaryUtc(nowUtc, region).ToString("O"),
        Progress = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
        MaxCountOverrides = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
        CustomItems = new List<ShopTrackerCustomRecord>(),
        AutoTrackMeta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        SeededEventIds = new List<string>()
    };

    private static bool NeedsAutoReset(ShopTrackerPersistedState state, DateTime nowUtc, string? region)
    {
        if (state.Progress is null || state.MaxCountOverrides is null || state.CustomItems is null)
            return true;

        var lastDailyBoundary = TimerChecklistService.ComputeLastDailyBoundaryUtc(nowUtc, region);
        var lastWeeklyBoundary = TimerChecklistService.ComputeLastWeeklyBoundaryUtc(nowUtc, region);

        const DateTimeStyles styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

        if (string.IsNullOrWhiteSpace(state.LastDailyResetUtc) ||
            !DateTime.TryParse(state.LastDailyResetUtc, CultureInfo.InvariantCulture, styles, out var lastDaily) ||
            lastDaily < lastDailyBoundary)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(state.LastWeeklyResetUtc) ||
            !DateTime.TryParse(state.LastWeeklyResetUtc, CultureInfo.InvariantCulture, styles, out var lastWeekly) ||
            lastWeekly < lastWeeklyBoundary)
        {
            return true;
        }

        return false;
    }

    private static void EnsureAutoResetLocked(ShopTrackerPersistedState state, DateTime nowUtc, string? region)
    {
        state.Progress ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        state.MaxCountOverrides ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        state.CustomItems ??= new List<ShopTrackerCustomRecord>();
        state.AutoTrackMeta ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        state.SeededEventIds ??= new List<string>();

        var lastDailyBoundary = TimerChecklistService.ComputeLastDailyBoundaryUtc(nowUtc, region);
        var lastWeeklyBoundary = TimerChecklistService.ComputeLastWeeklyBoundaryUtc(nowUtc, region);

        const DateTimeStyles styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

        if (string.IsNullOrWhiteSpace(state.LastDailyResetUtc))
        {
            state.LastDailyResetUtc = lastDailyBoundary.ToString("O");
        }
        else if (!DateTime.TryParse(state.LastDailyResetUtc, CultureInfo.InvariantCulture, styles, out var lastDaily) ||
                 lastDaily < lastDailyBoundary)
        {
            ClearCadenceProgressLocked(state, "daily");
            state.LastDailyResetUtc = lastDailyBoundary.ToString("O");
        }

        if (string.IsNullOrWhiteSpace(state.LastWeeklyResetUtc))
        {
            state.LastWeeklyResetUtc = lastWeeklyBoundary.ToString("O");
        }
        else if (!DateTime.TryParse(state.LastWeeklyResetUtc, CultureInfo.InvariantCulture, styles, out var lastWeekly) ||
                 lastWeekly < lastWeeklyBoundary)
        {
            ClearCadenceProgressLocked(state, "weekly");
            state.LastWeeklyResetUtc = lastWeeklyBoundary.ToString("O");
        }
    }

    private static void ClearCadenceProgressLocked(ShopTrackerPersistedState state, string cadence)
    {
        var ids = GetItemIdsByCadence(state, cadence);
        var keysToRemove = state.Progress.Keys
            .Where(k =>
            {
                var idx = k.LastIndexOf(':');
                return idx >= 0 && ids.Contains(k[(idx + 1)..]);
            })
            .ToList();

        foreach (var k in keysToRemove)
        {
            state.Progress.Remove(k);
            state.AutoTrackMeta?.Remove(k);
        }
    }

    private static HashSet<string> GetItemIdsByCadence(ShopTrackerPersistedState state, string cadence)
    {
        var all = cadence is not ("daily" or "weekly");
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var t in BuiltInTemplates)
        {
            if (all || string.Equals(t.Cadence, cadence, StringComparison.OrdinalIgnoreCase))
                set.Add(t.Id);
        }

        if (state.CustomItems is not null)
        {
            foreach (var c in state.CustomItems)
            {
                if (string.IsNullOrWhiteSpace(c.Id)) continue;
                if (all || string.Equals(c.Cadence, cadence, StringComparison.OrdinalIgnoreCase))
                    set.Add(c.Id);
            }
        }

        return set;
    }

    private static (string Scope, int MaxCount, bool IsCustom)? FindItemMeta(ShopTrackerPersistedState state, string itemId)
    {
        if (BuiltInById.TryGetValue(itemId, out var tmpl))
        {
            int max = state.MaxCountOverrides.TryGetValue(itemId, out var ov) && ov > 0
                ? ov
                : tmpl.MaxCount;
            return (tmpl.Scope, max, false);
        }

        var custom = state.CustomItems.FirstOrDefault(c =>
            string.Equals(c.Id, itemId, StringComparison.OrdinalIgnoreCase));
        if (custom is not null)
        {
            return (string.Equals(custom.Scope, "server", StringComparison.OrdinalIgnoreCase) ? "server" : "character",
                Math.Max(1, custom.MaxCount),
                true);
        }

        return null;
    }

    private static string ResolveCategoryLabel(string categoryId, bool isDe)
    {
        foreach (var c in BuiltInCategories)
        {
            if (string.Equals(c.Id, categoryId, StringComparison.OrdinalIgnoreCase))
                return isDe ? c.LabelDe : c.LabelEn;
        }
        return isDe ? "Eigene Limits" : "Custom Limits";
    }

    private static ShopTrackerResponseDto BuildResponse(
        ShopTrackerPersistedState state,
        CharacterContext ctx,
        bool isDe,
        DateTime nowUtc)
    {
        var items = new List<ShopTrackerItemDto>(BuiltInTemplates.Length + (state.CustomItems?.Count ?? 0));

        foreach (var tmpl in BuiltInTemplates)
        {
            int maxCount = state.MaxCountOverrides.TryGetValue(tmpl.Id, out var ov) && ov > 0
                ? ov
                : tmpl.MaxCount;
            var key = BuildProgressKey(ctx, tmpl.Id, tmpl.Scope);
            state.Progress.TryGetValue(key, out var rawCount);
            int current = Math.Clamp(rawCount, 0, maxCount);
            ParseAutoMeta(state.AutoTrackMeta, key, out var lastAutoUtc, out var autoSrc);

            items.Add(new ShopTrackerItemDto
            {
                Id = tmpl.Id,
                Category = tmpl.Category,
                CategoryLabel = ResolveCategoryLabel(tmpl.Category, isDe),
                Name = isDe ? tmpl.NameDe : tmpl.NameEn,
                NameDe = tmpl.NameDe,
                NameEn = tmpl.NameEn,
                ShopName = isDe ? tmpl.ShopDe : tmpl.ShopEn,
                Currency = isDe ? tmpl.CurrencyDe : tmpl.CurrencyEn,
                Cadence = tmpl.Cadence,
                Scope = tmpl.Scope,
                CurrentCount = current,
                MaxCount = maxCount,
                RemainingCount = Math.Max(0, maxCount - current),
                Completed = current >= maxCount,
                Notes = isDe ? tmpl.NotesDe : tmpl.NotesEn,
                IsCustom = false,
                AutoTracked = !string.IsNullOrWhiteSpace(lastAutoUtc),
                LastAutoTrackedUtc = lastAutoUtc,
                AutoTrackSource = autoSrc
            });
        }

        if (state.CustomItems is { Count: > 0 })
        {
            foreach (var c in state.CustomItems)
            {
                if (string.IsNullOrWhiteSpace(c.Id)) continue;
                var cat = NormalizeCategory(c.Category);
                var scope = string.Equals(c.Scope, "server", StringComparison.OrdinalIgnoreCase) ? "server" : "character";
                var cadence = string.Equals(c.Cadence, "daily", StringComparison.OrdinalIgnoreCase) ? "daily" : "weekly";
                var maxCount = Math.Max(1, c.MaxCount);
                var key = BuildProgressKey(ctx, c.Id, scope);
                state.Progress.TryGetValue(key, out var rawCount);
                int current = Math.Clamp(rawCount, 0, maxCount);
                ParseAutoMeta(state.AutoTrackMeta, key, out var lastAutoUtc, out var autoSrc);

                items.Add(new ShopTrackerItemDto
                {
                    Id = c.Id,
                    Category = cat,
                    CategoryLabel = ResolveCategoryLabel(cat, isDe),
                    Name = isDe
                        ? (!string.IsNullOrWhiteSpace(c.NameDe) ? c.NameDe : c.NameEn)
                        : (!string.IsNullOrWhiteSpace(c.NameEn) ? c.NameEn : c.NameDe),
                    NameDe = c.NameDe,
                    NameEn = c.NameEn,
                    ShopName = c.ShopName,
                    Currency = c.Currency,
                    Cadence = cadence,
                    Scope = scope,
                    CurrentCount = current,
                    MaxCount = maxCount,
                    RemainingCount = Math.Max(0, maxCount - current),
                    Completed = current >= maxCount,
                    Notes = c.Notes,
                    IsCustom = true,
                    AutoTracked = !string.IsNullOrWhiteSpace(lastAutoUtc),
                    LastAutoTrackedUtc = lastAutoUtc,
                    AutoTrackSource = autoSrc
                });
            }
        }

        var categories = new List<ShopTrackerCategorySummaryDto>(BuiltInCategories.Length + 1);
        foreach (var c in BuiltInCategories)
        {
            var catItems = items.Where(i => string.Equals(i.Category, c.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            int done = catItems.Count(i => i.Completed);
            categories.Add(new ShopTrackerCategorySummaryDto
            {
                Id = c.Id,
                Label = isDe ? c.LabelDe : c.LabelEn,
                LabelDe = c.LabelDe,
                LabelEn = c.LabelEn,
                TotalItems = catItems.Count,
                CompletedItems = done,
                OpenItems = Math.Max(0, catItems.Count - done)
            });
        }

        var customCatItems = items.Where(i => string.Equals(i.Category, "custom", StringComparison.OrdinalIgnoreCase)).ToList();
        if (customCatItems.Count > 0)
        {
            int done = customCatItems.Count(i => i.Completed);
            categories.Add(new ShopTrackerCategorySummaryDto
            {
                Id = "custom",
                Label = isDe ? "Eigene Limits" : "Custom Limits",
                LabelDe = "Eigene Limits",
                LabelEn = "Custom Limits",
                TotalItems = customCatItems.Count,
                CompletedItems = done,
                OpenItems = Math.Max(0, customCatItems.Count - done)
            });
        }

        int totalItems = items.Count;
        int completedItems = items.Count(i => i.Completed);
        int openItems = Math.Max(0, totalItems - completedItems);
        int dailyOpen = items.Count(i => !i.Completed && string.Equals(i.Cadence, "daily", StringComparison.OrdinalIgnoreCase));
        int weeklyOpen = items.Count(i => !i.Completed && string.Equals(i.Cadence, "weekly", StringComparison.OrdinalIgnoreCase));

        return new ShopTrackerResponseDto
        {
            Language = isDe ? "de" : "en",
            CharacterId = ctx.CharacterId,
            CharacterName = ctx.CharacterName,
            ServerName = ctx.ServerName,
            ServerId = ctx.ServerId,
            Region = ctx.Region,
            LastDailyResetUtc = state.LastDailyResetUtc,
            LastWeeklyResetUtc = state.LastWeeklyResetUtc,
            NextDailyResetUtc = TimerChecklistService.ComputeNextDailyResetUtc(nowUtc, ctx.Region).ToString("O"),
            NextWeeklyResetUtc = TimerChecklistService.ComputeNextWeeklyResetUtc(nowUtc, ctx.Region).ToString("O"),
            TotalItems = totalItems,
            CompletedItems = completedItems,
            OpenItems = openItems,
            DailyOpen = dailyOpen,
            WeeklyOpen = weeklyOpen,
            Categories = categories,
            Items = items
        };
    }

    private static void ParseAutoMeta(Dictionary<string, string>? meta, string key, out string utc, out string source)
    {
        utc = "";
        source = "";
        if (meta is null || !meta.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
            return;
        var sep = raw.IndexOf('|');
        if (sep < 0)
        {
            utc = raw;
            return;
        }
        utc = raw[..sep];
        source = raw[(sep + 1)..];
    }
}
