using System.Globalization;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Tracks 100% authentic Aion 2 in-game Shop limits, Odyle/Odella Energy crafting quotas,
/// Nightmare/Abyss/Shugo exchanges, and Daily/Weekly key &amp; supply limits.
/// Persisted in data/shop-tracker.json with per-character &amp; server-shared scoping and
/// automatic resets at official Global 07:00 UTC Daily and Wednesday 07:00 UTC Weekly.
/// </summary>
public sealed class ShopTrackerService
{
    private const string FileName = "shop-tracker.json";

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

    private sealed record CategoryMeta(string Id, string LabelDe, string LabelEn);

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
        string NotesDe);

    private static readonly CategoryMeta[] BuiltInCategories =
    {
        new("energy", "Odyle / Odella-Energie & Crafting", "Odyle / Odella Energy & Crafting"),
        new("nightmare", "Nightmare Shop", "Nightmare Shop"),
        new("abyss", "Abyss Trade Shop", "Abyss Trade Shop"),
        new("shugo", "Shugo Festival & Schlüssel", "Shugo Festival & Keys"),
        new("supply", "Befehle, Versorgung & Legion", "Commands, Supply & Legion")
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
            NotesDe: "Wöchentliches Charakter-Limit für Substanzumwandlung (4 pro Char)."),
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
            NotesDe: "Serverweit geteiltes Substanzumwandlungs-Kontingent für alle Charaktere auf demselben Server (16 pro Server)."),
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
            NotesDe: "Wöchentlicher Kinah-Kauf im Spezial- / Abo-Shop (4 pro Char)."),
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
            NotesDe: "Odyle-Energie in Expeditions- / Eroberungs-Dungeons vor dem 560/840-Cap verbrauchen!"),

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
            NotesDe: "Wöchentliches Nightmare-Shop-Kontingent für gebundene Stigma-Scherben (5 pro Char)."),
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
            NotesDe: "Wöchentliche Daevanion-Kristalle für Empyrean-Lord-Daevanion-Boards (5 pro Char)."),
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
            NotesDe: "Wöchentliche Seelenkodex-Einträge aus dem Nightmare-Tauschshop (5 pro Char)."),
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
            NotesDe: "2 tägliche Versuche (max. 14 stapelbar) — regelmäßig abschließen."),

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
            NotesDe: "Wöchentliches Abyss-Tauschshop-Kontingent für Stigma-Scherben (5 pro Char)."),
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
            NotesDe: "Wöchentliche Einzigartige Potenzialsteine gegen Abyss-Punkte (5 pro Char)."),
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
            NotesDe: "Wöchentliche Geringe Abyss-Manasteine für Waffen & Rüstung (10 pro Char)."),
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
            NotesDe: "Wöchentliche Geringe Abyss-Seelensteine für Accessoires (10 pro Char)."),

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
            NotesDe: "Wöchentlicher Shugo-Festival-Tausch für Stigma-Scherben (3 pro Char)."),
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
            NotesDe: "Wöchentliche gebundene Seelenkristalle aus dem Shugo-Festival-Shop (5 pro Char)."),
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
            NotesDe: "Tägliche Shugo-Festival-Instanz-Schlüssel nutzen (2 pro Char)."),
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
            NotesDe: "Tägliche Schlüssel für die Dimensionsinvasion nutzen (2 pro Char)."),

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
            NotesDe: "Wöchentliche Befehlsrollen gegen Kinah für Gebiets- & Abyss-Aufträge (20 pro Char)."),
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
            NotesDe: "5 tägliche Dienstmissionen vor dem 07:00-UTC-Reset abschließen."),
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
            NotesDe: "3 tägliche Abyss- / Gebiets-Versorgungsaufträge erledigen.")
    };

    private static readonly Dictionary<string, BuiltInShopTemplate> BuiltInById =
        BuiltInTemplates.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

    private readonly ConfigStore _store;
    private readonly CharacterSyncService _me;
    private readonly AccountRosterService _roster;
    private readonly object _autoDedupeLock = new();
    private readonly Dictionary<string, long> _recentAutoEventsMs = new(StringComparer.OrdinalIgnoreCase);
    private long _lastShugoActivityMs;

    public event Action<ShopTrackerResponseDto>? ShopTrackerUpdated;

    private sealed record CharacterContext(
        string CharacterId,
        string CharacterKey,
        string CharacterName,
        string ServerName,
        int ServerId,
        string Region);

    public ShopTrackerService(ConfigStore store, CharacterSyncService me, AccountRosterService roster)
    {
        _store = store;
        _me = me;
        _roster = roster;
    }

    public ShopTrackerResponseDto GetSnapshot(string? characterId = null, string? lang = null)
    {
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
    /// </summary>
    public ShopTrackerResponseDto? RecordAutoItemAcquired(int itemId, string? itemName, long quantity, bool isInAbyss)
    {
        var cleanName = (itemName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanName) || cleanName.StartsWith("Item #", StringComparison.OrdinalIgnoreCase))
            return null;

        long nowMs = Environment.TickCount64;
        string dedupeKey = $"item:{itemId}:{quantity}:{cleanName.ToLowerInvariant()}";
        lock (_autoDedupeLock)
        {
            if (_recentAutoEventsMs.TryGetValue(dedupeKey, out var prevMs) && (nowMs - prevMs) < 2500)
                return null;
            _recentAutoEventsMs[dedupeKey] = nowMs;
            if (_recentAutoEventsMs.Count > 128)
                _recentAutoEventsMs.Clear();
        }

        var lower = cleanName.ToLowerInvariant();
        var targets = new List<(string ItemId, int Delta)>();
        int qty = (int)Math.Clamp(quantity <= 0 ? 1 : quantity, 1, 20);

        // Require "energy"/"energie" so raw gathering ore ("Odyle", "Pure Odyle") never falsely counts as Odyle Energy!
        bool isOdyleEnergy =
            ((lower.Contains("odyle") || lower.Contains("odella") || lower.Contains("odele")) &&
             (lower.Contains("energy") || lower.Contains("energie"))) ||
            lower.Contains("오드 에너지") ||
            lower.Contains("오델라 에너지");

        if (isOdyleEnergy)
        {
            // Auto-track Odyle Energy Substance Morph (char quota first, then server-shared spillover)
            targets.Add(("shop-energy-morph-char", qty));
        }
        else if (lower.Contains("stigma shard") || lower.Contains("stigmascherbe") || lower.Contains("stigma-scherbe") || lower.Contains("스티그마 샤드") || lower.Contains("스티그마 조각"))
        {
            bool recentShugo = (nowMs - Interlocked.Read(ref _lastShugoActivityMs)) < 15 * 60_000;
            if (isInAbyss)
                targets.Add(("shop-abyss-stigma", 1));
            else if (recentShugo)
                targets.Add(("shop-shugo-stigma", 1));
            else
                targets.Add(("shop-nightmare-stigma", 1));
        }
        else if (lower.Contains("daevanion crystal") || lower.Contains("daevanion-kristall") || lower.Contains("daevanion kristall") || lower.Contains("데바니온 결정"))
        {
            targets.Add(("shop-nightmare-daevanion", 1));
        }
        else if (lower.Contains("soul codex") || lower.Contains("seelenkodex") || lower.Contains("코덱스"))
        {
            targets.Add(("shop-nightmare-soul-codex", 1));
        }
        else if (lower.Contains("potential stone") || lower.Contains("potenzialstein") || lower.Contains("잠재력"))
        {
            targets.Add(("shop-abyss-potential", 1));
        }
        else if ((lower.Contains("abyss") || lower.Contains("abyssal")) && (lower.Contains("manastone") || lower.Contains("manastein") || lower.Contains("마석")))
        {
            targets.Add(("shop-abyss-manastones", 1));
        }
        else if ((lower.Contains("abyss") || lower.Contains("abyssal")) && (lower.Contains("soulstone") || lower.Contains("seelenstein") || lower.Contains("영혼석")))
        {
            targets.Add(("shop-abyss-soulstones", 1));
        }
        else if (lower.Contains("soul crystal") || lower.Contains("seelenkristall") || lower.Contains("영혼 결정"))
        {
            targets.Add(("shop-shugo-soul-crystals", 1));
        }
        else if (lower.Contains("shugo") && (lower.Contains("key") || lower.Contains("schlüssel") || lower.Contains("열쇠")))
        {
            targets.Add(("shop-shugo-keys", 1));
        }
        else if (lower.Contains("dimensional") && (lower.Contains("key") || lower.Contains("schlüssel") || lower.Contains("열쇠")))
        {
            targets.Add(("shop-shugo-dimensional-keys", 1));
        }
        else if (lower.Contains("command scroll") || lower.Contains("befehlsrolle") || lower.Contains("지령서"))
        {
            targets.Add(("shop-supply-commands", 1));
        }

        if (targets.Count == 0)
            return null;

        return ApplyAutoIncrement(targets, $"Live Npcap: {cleanName}");
    }

    /// <summary>
    /// Automatically increments daily/weekly activity quotas when live Aion 2 combat/dungeon/event
    /// completions are observed passively via Npcap.
    /// </summary>
    public ShopTrackerResponseDto? RecordAutoActivity(string activityType, string? detailLabel = null)
    {
        var act = (activityType ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(act))
            return null;

        long nowMs = Environment.TickCount64;
        string dedupeKey = $"act:{act}:{(detailLabel ?? "").Trim().ToLowerInvariant()}";
        lock (_autoDedupeLock)
        {
            if (_recentAutoEventsMs.TryGetValue(dedupeKey, out var prevMs) && (nowMs - prevMs) < 15_000)
                return null;
            _recentAutoEventsMs[dedupeKey] = nowMs;
        }

        var targets = new List<(string ItemId, int Delta)>();
        switch (act)
        {
            case "expedition":
            case "conquest":
            case "transcendence":
                targets.Add(("shop-energy-daily-cap", 1));
                break;
            case "nightmare":
                targets.Add(("shop-nightmare-attempts", 1));
                break;
            case "shugo":
                Interlocked.Exchange(ref _lastShugoActivityMs, nowMs);
                targets.Add(("shop-shugo-keys", 1));
                break;
            case "dimensional":
                targets.Add(("shop-shugo-dimensional-keys", 1));
                break;
            case "supply":
                targets.Add(("shop-supply-daily", 1));
                break;
            case "duty":
                targets.Add(("shop-supply-duty", 1));
                break;
            default:
                return null;
        }

        var src = string.IsNullOrWhiteSpace(detailLabel) ? $"Live Npcap: {act}" : $"Live Npcap: {detailLabel.Trim()}";
        return ApplyAutoIncrement(targets, src);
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
        CustomItems = new List<ShopTrackerCustomRecord>()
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
                    IsCustom = true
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
