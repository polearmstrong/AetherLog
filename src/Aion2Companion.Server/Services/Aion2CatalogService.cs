using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

public sealed record MobCatalogEntry(string Name, bool IsBoss, bool IsDummy);
public sealed record Aion2ItemCatalogEntry(string NameEn, string NameDe, int Grade, string IconName);

public class Aion2CatalogService
{
    public const string CdnResourcesBase = "https://assets.playnccdn.com/static-aion2-gamedata/resources/";
    private const string DefaultTheostoneIcon = "Item/ETC/Icon_Item_Usable_Godstone_WP_r_011";
    private const string AionDpsItemNamesUrl = "https://aiondps.com/api/data/file?path=aion2/items/item_names.json";
    private const string AionDpsItemIconsUrl = "https://aiondps.com/api/data/file?path=aion2/items/item_icons.json";
    private const string GithubItemInfoUrl = "https://raw.githubusercontent.com/SkeeveAN/Aion-DPS-Meter/main/Backend/src/data/aion2/item_info.json";
    private const string GithubItemIconsUrl = "https://raw.githubusercontent.com/SkeeveAN/Aion-DPS-Meter/main/Backend/src/data/aion2/item_icons.json";
    private const string ItemNamesCacheFile = "item_names_cache.json";
    private const string ItemIconsCacheFile = "item_icons_cache.json";

    private readonly Dictionary<int, string> _skills = new();
    private readonly Dictionary<string, int> _skillNameToCode = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, string> _skillIconOverrides = new();
    private readonly Dictionary<int, MobCatalogEntry> _mobs = new();
    private readonly Dictionary<int, (string Name, bool IsBoss, bool IsDummy)> _mobsTuple = new();
    private readonly HashSet<int> _healingSkillIds = new();
    private readonly HashSet<int> _dotSkillIds = new();
    private readonly ConcurrentDictionary<uint, Aion2ItemCatalogEntry> _items = new();
    private readonly ConcurrentDictionary<uint, string> _itemIcons = new();
    private readonly string _assetsDirectory;
    private readonly string _cacheDirectory;
    private int _itemCatalogRefreshStarted;

    // Curated fallback codes for Simulator & common English/German skill names so icons always resolve
    private static readonly Dictionary<string, int> FallbackSkillCodesByName = new(StringComparer.OrdinalIgnoreCase)
    {
        // Sorcerer (15xx)
        ["Aether Meteor"] = 15150000,
        ["Glacial Shard"] = 15020000,
        ["Flame Fusion"] = 15060000,
        ["Storm Strike"] = 15110000,
        ["Arcane Combustion"] = 15080000,
        ["Boon of Quickness"] = 15210000,
        ["Vaizel's Wisdom"] = 15250000,
        // Assassin (13xx)
        ["Shadow Ambush"] = 13040000,
        ["Fang Strike"] = 13010000,
        ["Whirlwind Slash"] = 13090000,
        ["Bloodburst"] = 13140000,
        // Brawler / Fighter (19xx)
        ["Fist of Azphel"] = 19150000,
        ["Seismic Uppercut"] = 19060000,
        ["Meteor Knuckle"] = 19110000,
        ["Aether Gauntlet Slam"] = 19030000,
        // Spiritmaster / Elementalist (16xx)
        ["Spirit Ruin"] = 16120000,
        ["Infernal Blight"] = 16080000,
        ["Vacuum Choke"] = 16040000,
        // Gladiator (11xx)
        ["Cleave of Zikel"] = 11060000,
        ["Ferocious Strike"] = 11010000,
        ["Body Smash"] = 11090000,
        // Ranger (14xx)
        ["Focused Shots"] = 14080000,
        ["Heart Shot"] = 14120000,
        ["Gale Arrow"] = 14030000,
        ["Snipe"] = 14150000,
        // Templar (12xx)
        ["Punishment of Light"] = 12060000,
        ["Provoking Severe Blow"] = 12020000,
        ["Shield Bash"] = 12040000,
        ["Empyrean Armor"] = 12190000,
        // Chanter (18xx)
        ["Soul Crush"] = 18060000,
        ["Mountain Crash"] = 18040000,
        ["Recovery Spell"] = 18110000,
        ["Word of Life"] = 18150000,
        ["Mantra of Victory"] = 18190000,
        // Cleric (17xx)
        ["Radiant Recovery"] = 17050000,
        ["Ripple of Healing"] = 17110000,
        ["Splendor of Rebirth"] = 17140000,
        ["Divine Spark"] = 17020000,
        ["Aegis of Ariel"] = 17200000
    };

    public int SkillsCount => _skills.Count;
    public int MobsCount => _mobs.Count;
    public int ItemsCount => _items.Count;
    public int BossesCount { get; private set; }
    public int TrackedFieldBossesCount => OfficialFieldAndAbyssBosses.Count;
    public int SkillIconsCount => _skillIconOverrides.Count;
    public string AssetsDirectory => _assetsDirectory;

    // Official Aion 2 PC_Summon NPC codes from NpcData table (verified from A2Tools player_summon_npcs.json)
    private static readonly HashSet<int> OfficialPlayerSummonNpcCodes = new()
    {
        2920011, 2920012, 2920015, 2920016, 2920017, 2920018, 2920067,
        2920083, 2920084, 2920085, 2920086, 2920087, 2920088,
        2920101, 2920102, 2920103, 2920104, 2920105, 2920106, 2920107, 2920108, 2920109, 2920110, 2920111, 2920112, 2920113, 2920114, 2920115,
        2920121, 2920122, 2920123, 2920124, 2920125, 2920126, 2920127, 2920128, 2920129, 2920130, 2920131, 2920132, 2920133, 2920134, 2920135,
        2920141, 2920142, 2920143, 2920144, 2920145, 2920146, 2920147, 2920148, 2920149, 2920150, 2920151, 2920152, 2920153, 2920154, 2920155,
        2920161, 2920162, 2920163, 2920164, 2920165, 2920166, 2920167, 2920168, 2920169, 2920170, 2920171, 2920172, 2920173, 2920174, 2920175,
        2920181, 2920182, 2920183, 2920184, 2920185, 2920186, 2920187, 2920188, 2920189, 2920190, 2920191, 2920192, 2920193, 2920194, 2920195,
        2920202, 2920295, 2920296, 2920310, 2920492, 2920503, 2920551,
        2920620, 2920621, 2920622, 2920623, 2920624, 2920625, 2920626, 2920627, 2920628, 2920629, 2920630,
        2920637, 2920638, 2920639, 2920640, 2920641, 2920642, 2920643, 2920644, 2920645, 2920646, 2920647, 2920648, 2920649, 2920650,
        2920651, 2920652, 2920653, 2920654, 2920655, 2920656, 2920657, 2920658, 2920659, 2920660, 2920661, 2920662,
        2920713, 2920734, 2920735, 2920736, 2920737, 2920738, 2920739, 2920740, 2920741, 2920744,
        2920781, 2920782, 2920783, 2920784, 2920807,
        2920826, 2920827, 2920828, 2920829, 2920830, 2920831, 2920832, 2920833, 2920834, 2920835,
        2920865, 2920866, 2920867, 2920868, 2920869, 2920870, 2920871, 2920872, 2920873, 2920874,
        2921162, 2921163, 2921164, 2921165, 2921166,
        2921342, 2921343, 2921344, 2921345, 2921346, 2921347, 2921377, 2921378, 2921387, 2921395, 2921396, 2921397, 2921398, 2921399
    };

    private static readonly string[] DummyMobNameTokens =
    {
        "scarecrow", "training dummy", "punching bag", "(specimen)",
        "dummy", "strohpuppe", "trainingspuppe", "zielpuppe", "übungs"
    };

    // Curated pure Aion 2 fallback item entries (currencies, Abyss drops, pet souls, materials, gear, shop quotas)
    // verified against official Aion 2 client item_names.json — ZERO Aion 1 items!
    private static readonly Dictionary<uint, Aion2ItemCatalogEntry> BuiltinAion2Items = new()
    {
        [182400001] = new("Kinah", "Kinah", 1, ""),
        [930100001] = new("Kinah (Bound)", "Kinah (Gebunden)", 1, ""),
        [930100002] = new("Legion Coin", "Legionsmünze", 3, ""),
        [930100003] = new("Abyss Points", "Abysspunkte", 3, ""),
        [930100011] = new("Centuryroot Token", "Ginsengmarke", 3, ""),
        [930100017] = new("Phantasmal Fragment", "Phantomfragment", 3, ""),
        [930100018] = new("Daevanion Crystal", "Daevanion-Kristall", 3, ""),
        [930100024] = new("Daeva Pass Shop Coin", "Daeva-Pass-Shop-Münze", 3, ""),
        [930100025] = new("Arena Token", "Arenamarke", 3, ""),
        [930100026] = new("Daevanion Crystal: Ariel", "Daevanion-Kristall: Ariel", 4, ""),
        [930100027] = new("Daevanion Crystal: Azphel", "Daevanion-Kristall: Azphel", 4, ""),
        [930100028] = new("Daevanion Crystal: Marchutan", "Daevanion-Kristall: Marchutan", 4, ""),
        [930100034] = new("Daevanion Crystal: Yustiel", "Daevanion-Kristall: Yustiel", 4, ""),
        [503700031] = new("Odyle Energy (Bound)", "Odenergie (Gebunden)", 3, ""),
        [503700032] = new("Small Odyle Energy (Bound)", "Kleine Odenergie (Gebunden)", 2, ""),
        [503700034] = new("Nightmare Dungeon Challenge Ticket (Bound)", "Herausforderungsticket: Albtraum-Dungeon (Gebunden)", 3, ""),
        [503700035] = new("Shugo Festival Reward Key (Bound)", "Belohnungsschlüssel für Shugofesta (Gebunden)", 3, ""),
        [503700036] = new("Ascension Trial Challenge Ticket (Bound)", "Herausforderungsticket: Aszensusritus (Gebunden)", 3, ""),
        [503700106] = new("Dimensional Invasion Reward Key (Bound)", "Dimensionale Invasion: Belohnungsschlüssel (Gebunden)", 3, ""),
        [503700107] = new("Dimensional Invasion Reward Key (Bound)", "Dimensionale Invasion: Belohnungsschlüssel (Gebunden)", 3, ""),
        [503700112] = new("Soul Codex Chest (Bound)", "Unterstützungstruhe: Buch der Seele (Gebunden)", 3, ""),
        [511351001] = new("Lesser Abyssal Manastone", "Geringer Manastein des Abgrunds", 2, ""),
        [511900001] = new("Daevanion Crystal: Ariel", "Daevanion-Kristall: Ariel", 4, ""),
        [511900002] = new("Daevanion Crystal: Azphel", "Daevanion-Kristall: Azphel", 4, ""),
        [512000014] = new("Odyle Energy", "Odenergie", 3, ""),
        [512000015] = new("Small Odyle Energy", "Kleine Odenergie", 2, ""),
        [512000017] = new("Nightmare Dungeon Challenge Ticket", "Herausforderungsticket: Albtraum-Dungeon", 3, ""),
        [513551001] = new("Lesser Abyssal Soulstone", "Geringer Seelenstein des Abgrunds", 2, ""),
        [516520001] = new("Amplify Stone (Heroic)", "Zenitstein (Legendär)", 4, ""),
        [516530001] = new("Amplify Stone (Unique)", "Zenitstein (Einzigartig)", 3, ""),
        [531351001] = new("Lesser Abyssal Manastone (Bound)", "Geringer Manastein des Abgrunds (Gebunden)", 2, ""),
        [531900003] = new("Daevanion Crystal (Bound)", "Daevanion-Kristall (Gebunden)", 3, ""),
        [531900009] = new("Soul Crystal (Bound)", "Seelenkristall (Gebunden)", 3, ""),
        [531900010] = new("Stigma Shard (Bound)", "Stigmasplitter (Gebunden)", 3, ""),
        [531900027] = new("Superior Stigma Shard (Bound)", "Hochwertiger Stigmasplitter (Gebunden)", 4, ""),
        [532000014] = new("Odyle Energy (Bound)", "Odenergie (Gebunden)", 3, ""),
        [532000018] = new("Shugo Festival Reward Key (Bound)", "Belohnungsschlüssel für Shugofesta (Gebunden)", 3, ""),
        [537030001] = new("Potential Stone: Abyss (Unique) (Bound)", "Potenzial-Verstärkungsstein: Abyss (Einzigartig) (Gebunden)", 3, ""),
        [561351001] = new("Lesser Abyssal Manastone (Bound)", "Geringer Manastein des Abgrunds (Gebunden)", 2, ""),
        [561900001] = new("Soul Crystal (Bound)", "Seelenkristall (Gebunden)", 3, ""),
        [562000001] = new("Odyle Energy (Bound)", "Odenergie (Gebunden)", 3, ""),
        [562000004] = new("Nightmare Dungeon Challenge Ticket (Bound)", "Herausforderungsticket: Albtraum-Dungeon (Gebunden)", 3, ""),
        [562000005] = new("Shugo Festival Reward Key (Bound)", "Belohnungsschlüssel für Shugofesta (Gebunden)", 3, ""),
        [562000007] = new("Ascension Trial Challenge Ticket (Bound)", "Herausforderungsticket: Aszensusritus (Gebunden)", 3, ""),
        [600900001] = new("Key: Hidden Cube (7 Days) (Bound)", "Schlüssel: Versteckter Kubus (7 Tage) (Gebunden)", 3, ""),
        [610900001] = new("Key: Hidden Cube", "Schlüssel: Versteckter Kubus", 3, ""),
        [630900003] = new("Key: Hidden Cube (Bound)", "Schlüssel: Versteckter Kubus (Gebunden)", 3, ""),
        [534660012] = new("Soul: Swarm (Bound)", "Seele: Schwarm (Gebunden)", 1, ""),
        [534660029] = new("Soul: Klaw Scout (Bound)", "Seele: Aufklärer (Klaw) (Gebunden)", 1, ""),
        [534660099] = new("Soul: Modified Karnif (Bound)", "Seele: Modifizierter Karnif (Gebunden)", 1, ""),
        [532760001] = new("Resurrection Spiritstone (Bound)", "Geiststein der Wiederbelebung (Gebunden)", 1, ""),
        [610530011] = new("Raw Leather", "Rohleder", 1, ""),
        [610530014] = new("Spiritstone", "Geiststein", 1, ""),
        [610531001] = new("Fresh Raw Meat", "Frisches Rohfleisch", 1, ""),
        [630840002] = new("Silentium (Bound)", "Silentium (Gebunden)", 7, ""),
        [110760025] = new("Earth Mace", "Streitkolben der Erde", 1, "Icon_WP_MA_0001_T03"),
        [210360025] = new("Earth Helm", "Helm der Erde", 1, ""),
        [210760025] = new("Earth Cloak", "Umhang der Erde", 1, "")
    };

    // Exact 56 official Aion 2 Field & Abyss Boss NPC codes (verified from A2Tools-DPS-Meter field_bosses.rs):
    // 24 Elyos open-world Field Bosses (2100003..2101131), 24 Asmodian open-world Field Bosses (2400017..2400855),
    // and 8 Abyss World Bosses (2600068..2600098).
    private static readonly Dictionary<int, (string Name, int WorldMapId)> OfficialFieldAndAbyssBosses = new()
    {
        // Elyos open-world Field Bosses (24)
        [2100003] = ("Neikel of the East", 101001),
        [2100040] = ("Rotten Kutar", 101002),
        [2100050] = ("Kernon of the West", 101003),
        [2100076] = ("Kusan the Mad Gladiator", 101004),
        [2100077] = ("Ritualist Garshim", 101005),
        [2100079] = ("Bodyguard Teegant", 101006),
        [2100141] = ("Blooming Korin", 101007),
        [2100177] = ("Furious Saursus", 101008),
        [2100178] = ("Bloodfang Pnyn", 101009),
        [2100582] = ("Heretic Layla", 101010),
        [2100617] = ("Black Tentacle Lawa", 101011),
        [2100661] = ("Phantasm Kasia", 101012),
        [2100708] = ("Centurion Demiros", 101013),
        [2100718] = ("Divine Ansas", 101014),
        [2100876] = ("Harvest Manager Moshav", 101015),
        [2100877] = ("Sentinel K'nash", 101016),
        [2100988] = ("Scholar Aulla", 101017),
        [2100989] = ("Forest Warrior Aullamu", 101018),
        [2100991] = ("Chaser Taulo", 101019),
        [2101016] = ("Researcher Setram", 101020),
        [2101074] = ("Eternal Gartua", 101021),
        [2101120] = ("Silent Dartan", 101022),
        [2101122] = ("Soul Ruler Kashapa", 101023),
        [2101131] = ("High Commander Lagta", 101024),

        // Asmodian open-world Field Bosses (24)
        [2400017] = ("Melted Danar", 111001),
        [2400074] = ("Black Warrior Aed", 111002),
        [2400140] = ("Faithful Rajit", 111003),
        [2400141] = ("Berserker Vargor", 111004),
        [2400212] = ("Predator Garsan", 111005),
        [2400223] = ("Blood Warrior Lannar", 111006),
        [2400274] = ("Deceiver Trid", 111007),
        [2400335] = ("Blue Wave Kelpina", 111008),
        [2400353] = ("High Overseer Nutah", 111009),
        [2400358] = ("Advisor Resana", 111010),
        [2400419] = ("Special Operations Leader Linx", 111011),
        [2400424] = ("Desecrator Newbold", 111012),
        [2400425] = ("Specter Archon Axios", 111013),
        [2400474] = ("Addicted Hardirun", 111014),
        [2400504] = ("Executioner Barthien", 111015),
        [2400593] = ("Drakan Battalion Weapon Guruta", 111016),
        [2400607] = ("Veteran Shujakan", 111017),
        [2400608] = ("Visionary Karuka", 111018),
        [2400659] = ("Dark Shadow Vishwada", 111019),
        [2400709] = ("Sharp Shylak", 111020),
        [2400800] = ("Immortal Gartua", 111021),
        [2400853] = ("High Commander Lagta", 111022),
        [2400854] = ("Soul Ruler Kashapa", 111023),
        [2400855] = ("Silent Dartan", 111024),

        // Abyss World Bosses (8)
        [2600068] = ("Argo, the Spirit King", 2001),
        [2600084] = ("Guardian Lord Nahma", 2003),
        [2600089] = ("Watcher Kaira", 2002),
        [2600093] = ("Guardian Lord Nahma", 2004),
        [2600094] = ("Guardian Lord Nahma", 2005),
        [2600096] = ("Executor Tamasa", 2006),
        [2600097] = ("Executor Argo", 2007),
        [2600098] = ("Executor Kaira", 2008)
    };

    public IReadOnlyDictionary<int, string> AllSkills => _skills;
    public IReadOnlyDictionary<int, (string Name, bool IsBoss, bool IsDummy)> AllMobs => _mobsTuple;

    public Aion2CatalogService(string? contentRoot = null)
    {
        _assetsDirectory = ResolveAssetsDirectory(contentRoot);
        _cacheDirectory = ResolveCacheDirectory(contentRoot);
        LoadAll();
        SeedBuiltinItems();
        LoadCachedItemsFromDisk();
        StartBackgroundItemCatalogSync();
    }

    private static string ResolveCacheDirectory(string? contentRoot)
    {
        if (!string.IsNullOrWhiteSpace(contentRoot))
        {
            var dataDir = Path.Combine(contentRoot, "data", "cache");
            try { Directory.CreateDirectory(dataDir); return dataDir; } catch { }
        }
        var local = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AetherLog", "cache");
        try { Directory.CreateDirectory(local); } catch { }
        return local;
    }

    private static string ResolveAssetsDirectory(string? contentRoot)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(contentRoot))
            candidates.Add(Path.Combine(contentRoot, "Assets", "aion2"));

        candidates.Add(Path.Combine(AppContext.BaseDirectory, "Assets", "aion2"));
        candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "Assets", "aion2"));

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && dir is not null; i++, dir = dir.Parent)
        {
            candidates.Add(Path.Combine(dir.FullName, "Assets", "aion2"));
            candidates.Add(Path.Combine(dir.FullName, "src", "Aion2Companion.Server", "Assets", "aion2"));
        }

        foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Directory.Exists(path) && File.Exists(Path.Combine(path, "skills.json")))
                return path;
        }

        return Path.Combine(AppContext.BaseDirectory, "Assets", "aion2");
    }

    private void LoadAll()
    {
        if (!Directory.Exists(_assetsDirectory))
            return;

        LoadSkillIconOverrides(Path.Combine(_assetsDirectory, "skill_icons.json"));
        LoadSkills(Path.Combine(_assetsDirectory, "skills.json"));
        LoadMobs(Path.Combine(_assetsDirectory, "mobs.json"));
        LoadIntSet(Path.Combine(_assetsDirectory, "healing_skill_ids.json"), _healingSkillIds);
        LoadIntSet(Path.Combine(_assetsDirectory, "dot_skill_ids.json"), _dotSkillIds);
    }

    private void LoadSkillIconOverrides(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            if (raw is null) return;
            foreach (var (k, v) in raw)
            {
                if (int.TryParse(k, out var prefix4) && !string.IsNullOrWhiteSpace(v))
                    _skillIconOverrides[prefix4] = v.Trim();
            }
        }
        catch
        {
            // Keep service resilient if override JSON is unavailable
        }
    }

    private void LoadSkills(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            if (raw is null) return;
            foreach (var (k, v) in raw)
            {
                if (int.TryParse(k, out var id) && !string.IsNullOrWhiteSpace(v))
                {
                    var trimmed = v.Trim();
                    _skills[id] = trimmed;

                    // Prefer 8-digit player class skills (11xxxxxx..19xxxxxx) or Theostones (30xxxxxx) for reverse name lookup
                    if (!_skillNameToCode.TryGetValue(trimmed, out var existingId))
                    {
                        _skillNameToCode[trimmed] = id;
                    }
                    else
                    {
                        bool existingIsPlayer = existingId is >= 11_000_000 and <= 19_999_999;
                        bool currentIsPlayer = id is >= 11_000_000 and <= 19_999_999;
                        if (!existingIsPlayer && currentIsPlayer)
                            _skillNameToCode[trimmed] = id;
                    }
                }
            }
        }
        catch
        {
            // Keep service resilient if asset JSON is unavailable
        }
    }

    private void LoadMobs(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
            int bosses = 0;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (!int.TryParse(prop.Name, out var id)) continue;
                var obj = prop.Value;
                if (obj.ValueKind != JsonValueKind.Object) continue;

                var name = obj.TryGetProperty("name", out var nEl) && nEl.ValueKind == JsonValueKind.String
                    ? nEl.GetString()?.Trim() ?? ""
                    : "";
                if (string.IsNullOrWhiteSpace(name)) continue;

                var isDummy = (obj.TryGetProperty("isDummy", out var dEl) && dEl.ValueKind == JsonValueKind.True)
                              || IsDummyMobName(name);
                var isBoss = !isDummy && obj.TryGetProperty("isBoss", out var bEl) && bEl.ValueKind == JsonValueKind.True;
                if (isBoss) bosses++;

                _mobs[id] = new MobCatalogEntry(name, isBoss, isDummy);
                _mobsTuple[id] = (name, isBoss, isDummy);
            }
            BossesCount = bosses;
        }
        catch
        {
            // Keep service resilient
        }
    }

    private static void LoadIntSet(string path, HashSet<int> target)
    {
        if (!File.Exists(path)) return;
        try
        {
            var list = JsonSerializer.Deserialize<List<int>>(File.ReadAllText(path));
            if (list is null) return;
            foreach (var id in list)
                target.Add(id);
        }
        catch
        {
            // Keep service resilient
        }
    }

    public bool HasSkill(int skillCode)
    {
        if (skillCode <= 0) return false;
        if (_skills.ContainsKey(skillCode)) return true;
        var base100 = (skillCode / 100) * 100;
        if (base100 != skillCode && _skills.ContainsKey(base100)) return true;
        var base10k = (skillCode / 10000) * 10000;
        return base10k > 0 && _skills.ContainsKey(base10k);
    }

    public string GetSkillName(int skillCode)
    {
        if (skillCode <= 0)
            return "Unknown Skill";

        if (_skills.TryGetValue(skillCode, out var exact))
            return exact;

        var base100 = (skillCode / 100) * 100;
        if (base100 != skillCode && _skills.TryGetValue(base100, out var b100))
            return b100;

        var base10k = (skillCode / 10000) * 10000;
        if (base10k > 0 && _skills.TryGetValue(base10k, out var b10k))
            return b10k;

        return $"Skill #{skillCode}";
    }

    /// <summary>
    /// Resolves the official PlayNC Aion 2 CDN icon URL for a skillCode:
    /// 1) 4-digit override map from Assets/aion2/skill_icons.json
    /// 2) Theostone 30xxxx prefix
    /// 3) 8-digit class prefix rule (11=GL, 12=TE, 13=AS, 14=RA, 15=SO, 16=EL, 17=CL, 18=CH, 19=GT)
    ///    with passive branch when digits 2..3 >= 70.
    /// </summary>
    public string GetSkillIconUrl(int skillCode)
    {
        if (skillCode <= 0)
            return "";

        // Compute first 4 digits for override lookup
        int prefix4 = ExtractFirstFourDigits(skillCode);
        if (prefix4 > 0 && _skillIconOverrides.TryGetValue(prefix4, out var overrideIcon) && !string.IsNullOrWhiteSpace(overrideIcon))
        {
            return FormatCdnIconUrl(overrideIcon);
        }

        // Theostone prefix (30xxxxxx or 30xxxx)
        if (skillCode / 1_000_000 == 30 || prefix4 / 100 == 30)
        {
            return FormatCdnIconUrl(DefaultTheostoneIcon);
        }

        // 8-digit class prefix rule
        if (skillCode is >= 10_000_000 and <= 99_999_999)
        {
            int clsNum = skillCode / 1_000_000;
            int sub = (skillCode / 10_000) % 100;
            string? cls = clsNum switch
            {
                10 => "EL",
                11 => "GL",
                12 => "TE",
                13 => "AS",
                14 => "RA",
                15 => "SO",
                16 => "EL",
                17 => "CL",
                18 => "CH",
                19 => "GT",
                _ => null
            };

            if (cls is not null)
            {
                string iconName = sub >= 70
                    ? $"ICON_{cls}_SKILL_Passive_{Math.Max(1, sub - 70):D3}"
                    : $"ICON_{cls}_SKILL_{Math.Max(1, sub):D3}";
                return FormatCdnIconUrl(iconName);
            }
        }

        // Generic combat fallback
        return FormatCdnIconUrl("ICON_CO_SKILL_001");
    }

    public int GetSkillCodeByName(string skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName))
            return 0;

        var clean = skillName.Trim();
        if (_skillNameToCode.TryGetValue(clean, out var exactCode))
            return exactCode;

        if (FallbackSkillCodesByName.TryGetValue(clean, out var fallbackCode))
            return fallbackCode;

        // Try partial match on loaded skills (prefer class skills)
        foreach (var kv in _skillNameToCode)
        {
            if (kv.Key.Contains(clean, StringComparison.OrdinalIgnoreCase) ||
                clean.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
            {
                if (kv.Value >= 11_000_000)
                    return kv.Value;
            }
        }

        return 0;
    }

    public string GetSkillIconUrlByName(string skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName))
            return "";

        var code = GetSkillCodeByName(skillName);
        if (code > 0)
            return GetSkillIconUrl(code);

        return FormatCdnIconUrl("ICON_CO_SKILL_001");
    }

    private static int ExtractFirstFourDigits(int code)
    {
        if (code < 1000) return code;
        int n = code;
        while (n >= 10000)
            n /= 10;
        return n;
    }

    private static string FormatCdnIconUrl(string icon)
    {
        var trimmed = icon.Trim().TrimStart('/');
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        if (!trimmed.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            trimmed += ".png";

        return CdnResourcesBase + trimmed;
    }

    public static bool IsDummyMobName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var lower = name.Trim().ToLowerInvariant();
        foreach (var token in DummyMobNameTokens)
        {
            if (lower.Contains(token, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    public bool IsPlayerSummonNpc(int mobCode) => OfficialPlayerSummonNpcCodes.Contains(mobCode);

    /// <summary>
    /// Returns true for known player summon/pet/turret damage skills (e.g. Cleric Divine Aura 17153452,
    /// Spiritmaster Spirit Attack 1607165) that fire from a separate summon entity rather than the player directly.
    /// </summary>
    public bool IsKnownSummonSkill(int skillCode)
    {
        if (skillCode <= 0) return false;
        // Cleric Divine Aura / Summon Energy turret (1715xxxx)
        if (skillCode / 10_000 == 1715) return true;
        // Spiritmaster spirit auto-attacks / spirit skills (1607xxx, 10xxxxxx, 100510..103500)
        if (skillCode is (>= 1_600_000 and <= 1_699_999) or (>= 100_510 and <= 103_500) or (>= 109_300 and <= 109_362))
            return true;
        return false;
    }

    /// <summary>
    /// Returns true for party-shared buff/proc skills that fire under EVERY party member's actorId
    /// (e.g. Predation 113400xx in Gladiator's 11 range, Earth's Blessing 174000xx in Cleric's 17 range)
    /// and therefore MUST NEVER be used to infer a player's class!
    /// </summary>
    public static bool IsCrossClassSharedSkill(int skillCode)
    {
        int prefix6 = skillCode / 100;
        int suffix2 = skillCode % 100;
        return prefix6 switch
        {
            113_400 => suffix2 is 27 or 28 or 57 or 58,             // Predation (party proc)
            174_000 => suffix2 is 27 or 28 or 37 or 38 or 47 or 48, // Earth's Blessing (party proc — caused Gladiator -> Cleric!)
            _ => false
        };
    }

    public string? GetClassBySkillCode(int skillCode)
    {
        if (skillCode <= 0 || IsCrossClassSharedSkill(skillCode))
            return null;

        // Spiritmaster specific 6-digit spirit/PC skills & 7-digit spirit attacks (1607xxx)
        if (skillCode is (>= 100_510 and <= 103_500) or (>= 109_300 and <= 109_362) or (>= 1_600_000 and <= 1_699_999))
            return "Spiritmaster";

        if (skillCode is < 10_000_000 or > 19_999_999)
            return null;

        int prefix = skillCode / 1_000_000;
        int sub = (skillCode / 10_000) % 100;

        // Exclude generic mob skills (sub == 00) for ALL classes except Spiritmaster command range
        if (sub == 0)
        {
            if (prefix == 16)
            {
                int cmdRange = (skillCode / 100) % 100;
                if (cmdRange is >= 11 and <= 13)
                    return "Spiritmaster";
            }
            return null;
        }

        // Strict Spiritmaster whitelist (prevents mob skills in 16xxxxxx range from misclassifying NPCs)
        if (prefix == 16)
        {
            bool isPcRange = sub is (>= 1 and <= 8) or 14 or 15 or 17 or 19
                or (>= 21 and <= 26) or 30 or 31 or 32 or 34 or 35 or 36 or 37
                or (>= 70 and <= 76) or 80;
            return isPcRange ? "Spiritmaster" : null;
        }

        return prefix switch
        {
            11 => "Gladiator",
            12 => "Templar",
            13 => "Assassin",
            14 => "Ranger",
            15 => "Sorcerer",
            16 => "Spiritmaster",
            17 => "Cleric",
            18 => "Chanter",
            19 => "Brawler",
            _ => null
        };
    }

    public bool IsHealingSkill(int skillCode)
    {
        if (skillCode <= 0) return false;
        if (_healingSkillIds.Contains(skillCode)) return true;
        var base10k = (skillCode / 10000) * 10000;
        return base10k > 0 && _healingSkillIds.Contains(base10k);
    }

    public bool IsDotDamageSkill(int skillCode)
    {
        if (skillCode <= 0)
            return false;

        if (_dotSkillIds.Contains(skillCode))
            return true;

        // 9-10 digit raw effect codes from 0x3805 divide cleanly by 100 to match catalog IDs
        if (skillCode >= 100_000_000 && _dotSkillIds.Contains(skillCode / 100))
            return true;

        return false;
    }

    public bool IsDotSkill(int skillCode) => IsDotDamageSkill(skillCode);

    public string GetClassIconPath(string? className) => ResolveClassIconPath(className);

    public static string ResolveClassIconPath(string? className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return "";

        var norm = className.Trim().ToLowerInvariant();
        string? slug = norm switch
        {
            "gladiator" or "gl" or "11" => "gladiator",
            "templar" or "templer" or "te" or "12" => "templar",
            "assassin" or "assassine" or "as" or "13" => "assassin",
            "ranger" or "jäger" or "jager" or "ra" or "14" => "ranger",
            "sorcerer" or "zauberer" or "so" or "15" => "sorcerer",
            "spiritmaster" or "elementalist" or "beschwörer" or "beschworer" or "sm" or "el" or "10" or "16" => "spiritmaster",
            "cleric" or "kleriker" or "cl" or "17" => "cleric",
            "chanter" or "kantor" or "ch" or "18" => "chanter",
            "brawler" or "fighter" or "raufbold" or "gt" or "19" => "brawler",
            _ => null
        };

        if (slug is null)
        {
            if (norm.Contains("glad")) slug = "gladiator";
            else if (norm.Contains("temp")) slug = "templar";
            else if (norm.Contains("assas")) slug = "assassin";
            else if (norm.Contains("rang") || norm.Contains("jäger")) slug = "ranger";
            else if (norm.Contains("sorc") || norm.Contains("zaub")) slug = "sorcerer";
            else if (norm.Contains("spirit") || norm.Contains("element") || norm.Contains("beschw")) slug = "spiritmaster";
            else if (norm.Contains("cler") || norm.Contains("kler")) slug = "cleric";
            else if (norm.Contains("chant") || norm.Contains("kant")) slug = "chanter";
            else if (norm.Contains("brawl") || norm.Contains("fight")) slug = "brawler";
        }

        return slug is not null ? $"/assets/classes/{slug}.png" : "";
    }

    // ==================== COMPLETE AION 2 SERVER ID CATALOG ====================

    private static readonly Dictionary<int, string> OfficialServerNamesById = BuildOfficialServerNames();

    private static Dictionary<int, string> BuildOfficialServerNames()
    {
        string[] elyosNames =
        {
            "Siel",         // x01
            "Nezekan",      // x02
            "Vaizel",       // x03
            "Kaisinel",     // x04
            "Yustiel",      // x05
            "Ariel",        // x06
            "Fregion",      // x07
            "Meslamtaeda",  // x08
            "Hithanya",     // x09
            "Nania",        // x10
            "Tahabata",     // x11 (PlayNC "Tahavatha" -> normalized "Tahabata")
            "Luteros",      // x12
            "Phernos",      // x13
            "Daminu",       // x14
            "Kasaka",       // x15
            "Bakarma",      // x16
            "Tsenka",       // x17
            "Kochi",        // x18
            "Ishtar",       // x19
            "Tiamat",       // x20
            "Gauss",        // x21
            "Lamuatan",     // x22
            "Nathara"       // x23
        };

        string[] asmodianNames =
        {
            "Israphel",     // x01
            "Zikel",        // x02
            "Triniel",      // x03
            "Lumiel",       // x04
            "Marchutan",    // x05
            "Azphel",       // x06
            "Ereshkigal",   // x07
            "Beritra",      // x08
            "Nemon",        // x09
            "Hadala",       // x10
            "Ludra",        // x11
            "Ulgorn",       // x12
            "Munin",        // x13
            "Odar",         // x14
            "Zemurru",      // x15
            "Kromede",      // x16
            "Quai",         // x17
            "Baba",         // x18
            "Fafnir",       // x19
            "Indnath",      // x20
            "Agnita",       // x21
            "Atiel",        // x22
            "Tassin"        // x23
        };

        var map = new Dictionary<int, string>(200);

        // Region digit -> server count per faction verified against live PlayNC gameinfo/servers API:
        // 0 = KR/TW (23), 1 = NAE (9), 2 = NAW (5), 3 = EU (all 23+23 = 46 servers), 4 = LA (6), 5 = AS (10)
        (int RegionDigit, int Count)[] regions =
        {
            (0, 23),
            (1, 9),
            (2, 5),
            (3, 23),
            (4, 6),
            (5, 10)
        };

        foreach (var (regionDigit, count) in regions)
        {
            int elyosBase = 1000 + regionDigit * 100;
            int asmoBase = 2000 + regionDigit * 100;
            for (int i = 0; i < count; i++)
            {
                map[elyosBase + i + 1] = elyosNames[i];
                map[asmoBase + i + 1] = asmodianNames[i];
            }
        }

        return map;
    }

    public string ServerIdToName(int serverId) => ResolveServerName(serverId);

    public bool TryGetServerName(int serverId, out string serverName)
    {
        if (OfficialServerNamesById.TryGetValue(serverId, out var name))
        {
            serverName = name;
            return true;
        }
        serverName = "";
        return false;
    }

    public bool IsExactKnownServerId(int serverId) => OfficialServerNamesById.ContainsKey(serverId);

    public bool IsKnownServerId(int serverId) => IsKnownServerIdStatic(serverId);

    public bool HasMob(int mobCode) =>
        mobCode > 0 && (_mobs.ContainsKey(mobCode) || IsTrackedFieldOrWorldBoss(mobCode, out _));

    public bool IsTrackedFieldOrWorldBoss(int mobCode, out string bossName)
    {
        if (OfficialFieldAndAbyssBosses.TryGetValue(mobCode, out var entry))
        {
            bossName = entry.Name;
            return true;
        }
        // Additional scheduled Abyss World Bosses tracked in TimerChecklistService
        if (mobCode == 2600150) { bossName = "Enraged Guardian Lord Nahma"; return true; }
        if (mobCode == 2600387) { bossName = "Guardian Lord Prasada"; return true; }
        bossName = "";
        return false;
    }

    public int? GetFieldBossWorldMapId(int mobCode) =>
        OfficialFieldAndAbyssBosses.TryGetValue(mobCode, out var entry) ? entry.WorldMapId : null;

    public static string ResolveAbyssArtifactName(uint artifactId) => (artifactId % 1000) switch
    {
        1 => "Reshanta's Root",
        2 => "Sulfur Tree Island",
        3 => "Archipelago of Siel's Wings",
        _ => $"Abyss Artifact #{artifactId}"
    };

    public static string ResolveAbyssArtifactOwner(byte ownerCode) => ownerCode switch
    {
        0 => "None",
        1 => "Elyos",
        2 => "Asmodian",
        _ => $"Unknown ({ownerCode})"
    };

    /// <summary>
    /// Returns true for PvE Expedition / Sanctuary / Transcendence dungeon mob ID blocks
    /// (Submerged Life Temple, Krao Cave, Kromede, Abyssal Forge Sanctuary, Bakarma, Fire Temple)
    /// so dungeon mobs with "Abyss"/"Abyssal" in their names never trigger open-world Abyss PvP.
    /// </summary>
    public bool IsPvEDungeonMob(int mobCode) => mobCode is >= 2_300_000 and <= 2_369_999;

    // ==================== AUTHENTIC AION 2 ACTIVITY & SHOP ITEM CLASSIFICATION ====================

    private static readonly HashSet<string> OfficialFieldAndAbyssBossNamesLower = BuildFieldBossNameSet();

    private static HashSet<string> BuildFieldBossNameSet()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in OfficialFieldAndAbyssBosses.Values)
            set.Add(entry.Name.ToLowerInvariant());
        set.Add("enraged guardian lord nahma");
        set.Add("guardian lord prasada");
        return set;
    }

    private static readonly string[] SanctuaryActivityKeywords =
    {
        "eternal ludra", "ludra", "isolation specialist rahu", "rahu",
        "abyssal wings ketu", "ketu", "abyssal forge", "sanctuary",
        "central abyss fusion reactor", "auxiliary abyss fusion reactor",
        "zuflucht", "abgrundschmiede"
    };

    private static readonly string[] NightmareActivityKeywords =
    {
        "nightmare", "albtraum", "phantasmal", "phantom",
        "dream guardian eonos", "high priestess's illusion", "kaisinel's illusion",
        "zikel's apparition", "sealed sura", "aultross", "wraith giselle",
        "oathbreaker gartua", "enraged reda", "soulreaper rathman",
        "corrupted deios", "power-possessed kianah", "obsessive lithla"
    };

    private static readonly string[] ShugoActivityKeywords =
    {
        "shugo", "shugofesta", "centuryroot", "ginsengmarke"
    };

    private static readonly string[] DimensionalActivityKeywords =
    {
        "dimensional", "dimensionale", "dimensionsinvasion", "dimensionsinfiltration",
        "dimensional core", "drana dimensional"
    };

    private static readonly string[] AscensionActivityKeywords =
    {
        "ascension", "aszensus", "aszensusritus", "sanctum of loathing",
        "nightmare altar", "evgenir's trial"
    };

    private static readonly string[] TranscendenceActivityKeywords =
    {
        "transcendence", "transzendenz", "deus research", "sunken temple",
        "draupnir", "bakarma", "transcendent bakarma", "afflicted bakarma",
        "siliator of deceit", "ruthilis of pain", "talisra of the void",
        "prideful atiel", "nazmun", "gelcos", "grandios",
        "executor of the magical sword", "lab director zylus", "overseer gromkas",
        "multiverse veltiras", "solemn valkan", "glassvein", "nazarak",
        "nathara", "terminator bargott", "arcana"
    };

    private static readonly string[] ExpeditionActivityKeywords =
    {
        "expedition", "conquest", "eroberung", "submerged", "tidebound",
        "submerged emon", "deep sea pydeon", "singing ellyde", "krao",
        "enhanced harcon", "neglected gadioton", "kromede", "fire temple",
        "silver blade rotan", "red spark ignus", "black smoke murute",
        "rotar", "robstino", "manager nasium", "broodkeeper nayatman",
        "decaying durvati", "ultimate berk", "awakened alturadon",
        "wise baumnute", "expanding xyrepe", "guardian captain raur",
        "judge urahum", "divine auldor", "askran", "incomplete braunt",
        "mad klominster", "kapu", "dhakan", "gargaum",
        "ferocious horn nuakum", "necromancer duanka", "watchdog kwapo",
        "vakron", "thamon", "tiere", "shining mau totem",
        "predator saraswati", "basilus the false", "black blood blatt",
        "deltras", "devouring klawfly", "forbidden hexbeast griosa",
        "iscariel", "kaldrix", "triton the returned", "willful turgen"
    };

    private static readonly string[] HiddenCubeActivityKeywords =
    {
        "hidden cube", "versteckter kubus", "versteckter würfel",
        "secret cube", "treasure cube", "schatzwürfel", "schatzkubus", "relic cube"
    };

    /// <summary>
    /// Classifies an authentic Aion 2 encounter, boss, mob, or zone name into a canonical live-tracking
    /// activity type: "sanctuary", "nightmare", "shugo", "dimensional", "ascension", "transcendence",
    /// "expedition", "fieldboss", "arena", "abyss", "hiddencube", "supply", or "duty".
    /// Training Dummies / Specimens always return null.
    /// </summary>
    public static string? ClassifyActivityFromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var trimmed = name.Trim();
        if (IsDummyMobName(trimmed))
            return null;

        var lower = trimmed.ToLowerInvariant();
        if (lower is "bereit" or "aion 2 live" or "unknown" or "unknown target" or "???" or "atreia live encounter" or "training grounds" ||
            lower.Contains("training grounds", StringComparison.Ordinal) ||
            lower.Contains("stagger test", StringComparison.Ordinal))
        {
            return null;
        }

        if (ContainsAnyToken(lower, HiddenCubeActivityKeywords))
            return "hiddencube";
        if (ContainsAnyToken(lower, SanctuaryActivityKeywords))
            return "sanctuary";
        if (ContainsAnyToken(lower, DimensionalActivityKeywords))
            return "dimensional";
        if (ContainsAnyToken(lower, ShugoActivityKeywords))
            return "shugo";
        if (ContainsAnyToken(lower, AscensionActivityKeywords))
            return "ascension";
        if (ContainsAnyToken(lower, NightmareActivityKeywords))
            return "nightmare";
        if (ContainsAnyToken(lower, TranscendenceActivityKeywords))
            return "transcendence";
        if (ContainsAnyToken(lower, ExpeditionActivityKeywords))
            return "expedition";

        // Exact check against all 56 official Aion 2 Field & Abyss World Bosses
        if (lower.Contains("field boss", StringComparison.Ordinal) ||
            lower.Contains("fieldboss", StringComparison.Ordinal) ||
            lower.Contains("world boss", StringComparison.Ordinal) ||
            lower.Contains("worldboss", StringComparison.Ordinal))
        {
            return "fieldboss";
        }
        foreach (var bossName in OfficialFieldAndAbyssBossNamesLower)
        {
            if (lower.Contains(bossName, StringComparison.Ordinal))
                return "fieldboss";
        }

        if (lower.Contains("arena of solitude", StringComparison.Ordinal) ||
            lower.Contains("arena of tactics", StringComparison.Ordinal) ||
            lower.Contains("solitude", StringComparison.Ordinal))
        {
            return "arena";
        }

        if (lower.Contains("abyss supply", StringComparison.Ordinal) ||
            lower.Contains("supply request", StringComparison.Ordinal) ||
            lower.Contains("versorgungsauftrag", StringComparison.Ordinal))
        {
            return "supply";
        }

        if (lower.Contains("duty mission", StringComparison.Ordinal) ||
            lower.Contains("dienstmission", StringComparison.Ordinal) ||
            lower.Contains("pflicht-quest", StringComparison.Ordinal) ||
            lower.Contains("root command", StringComparison.Ordinal))
        {
            return "duty";
        }

        if (ContainsAnyToken(lower, AbyssMobKeywords) ||
            lower.Contains("high commander nahid", StringComparison.Ordinal) ||
            lower.Contains("division commander radbima", StringComparison.Ordinal) ||
            lower.Contains("quartermaster general advir", StringComparison.Ordinal) ||
            lower.Contains("resource warden kabira", StringComparison.Ordinal) ||
            lower.Contains("beritra invasion", StringComparison.Ordinal))
        {
            return "abyss";
        }

        return null;
    }

    /// <summary>
    /// Classifies an Aion 2 mob by both its official NPC code and resolved name,
    /// falling back to verified dungeon/Abyss mob ID blocks when names are localized or partial.
    /// </summary>
    public string? ClassifyActivityFromMob(int mobCode, string? mobName = null)
    {
        if (mobCode > 0 && _mobs.TryGetValue(mobCode, out var catalogMob))
        {
            if (catalogMob.IsDummy)
                return null;
            if (string.IsNullOrWhiteSpace(mobName))
                mobName = catalogMob.Name;
        }

        if (IsDummyMobName(mobName))
            return null;

        if (mobCode > 0 && IsTrackedFieldOrWorldBoss(mobCode, out _))
            return "fieldboss";

        var byName = ClassifyActivityFromName(mobName);
        if (!string.IsNullOrEmpty(byName))
            return byName;

        // Verified authentic Aion 2 mob ID blocks from client mobs.json:
        // 2340000..2359999 = Transcendence high-tier bosses (Atiel/Nazmun/Gelcos/Siliator/Ruthilis/Talisra)
        // 2300000..2339999 = Expedition Conquest / Krao / Submerged / Kromede / Deus dungeons
        // 2370000..2370999 = Dredgion / Resource Base Abyss battlefield
        // 2600000..2699999 = Reshanta / Abyss open-world & Dimensional Cores
        if (mobCode is >= 2_340_000 and <= 2_359_999)
            return "transcendence";
        if (mobCode is >= 2_300_000 and <= 2_339_999)
            return "expedition";
        if (mobCode is >= 2_370_000 and <= 2_370_999 or >= 2_600_000 and <= 2_699_999)
            return "abyss";

        return null;
    }

    /// <summary>
    /// Classifies verified Aion 2 item IDs directly into canonical tracking categories so live Npcap
    /// item packets work even when the item name catalog is still warming up or localized in DE/EN/KR.
    /// </summary>
    public static string? ClassifyKnownTrackedItemId(int itemId)
    {
        if (itemId <= 0)
            return null;

        // Verified Odyle Energy item IDs (NEVER raw Odyle ore 610610013..610610016 / 630610001..630610004!)
        if (itemId is 503700031 or 503700032 or 503700119 or 503700120 or 503700125 or 503700126 or 503700127
            or 512000014 or 512000015 or 532000001 or 532000014 or 532000015
            or 562000001 or 562000002 or 562000020 or 562000021 or 562000037 or 562000038
            or 562000054 or 562000055 or 562000071 or 562000072 or 562000095 or 562000096
            or 562000121 or 562000122 or 562000142 or 562000143 or 562000178 or 562000179
            or 562000195 or 562000196 or 562000198 or 960300004)
            return "odyle-energy";

        // Stigma Shards (Bound / Superior)
        if (itemId is 531900010 or 531900026 or 531900027)
            return "stigma-shard";

        // Daevanion Crystals
        if (itemId is 511900001 or 511900002 or 531900003
            or 930100018 or 930100026 or 930100027 or 930100028 or 930100034)
            return "daevanion-crystal";

        // Soul Codex
        if (itemId == 503700112)
            return "soul-codex";

        // Potential Stones (Weapon/Armor/Accessory/Abyss)
        if (itemId is (>= 537000001 and <= 537000030) or 537020001 or 537030001)
            return "potential-stone";

        // Abyssal Manastones (Lesser / Intermediate / Superior, tradable & bound)
        if (itemId is (>= 511351001 and <= 511351003)
            or (>= 531351001 and <= 531351003)
            or (>= 561351001 and <= 561351003))
            return "abyss-manastone";

        // Abyssal Soulstones (Lesser / Intermediate / Superior, tradable & bound)
        if (itemId is (>= 513551001 and <= 513551003)
            or (>= 533551001 and <= 533551003)
            or (>= 563551001 and <= 563551003))
            return "abyss-soulstone";

        // Soul Crystals & Soul Crystal Points
        if (itemId is (>= 531900004 and <= 531900009) or 561900001 or 930500001)
            return "soul-crystal";

        // Shugo Festival Reward Keys
        if (itemId is 503700035 or 503700123 or 532000018 or 532000021
            or 562000005 or 562000024 or 562000041 or 562000058 or 562000075
            or 562000099 or 562000125 or 562000146 or 562000182)
            return "shugo-key";

        // Centuryroot Tokens (Shugo Festival currency)
        if (itemId == 930100011)
            return "centuryroot-token";

        // Dimensional Invasion Reward Keys & Merit Chests
        if (itemId is 503700106 or 503700107 or (>= 533700303 and <= 533700310))
            return "dimensional-key";

        // Home Territory & Abyss Command Scrolls (53233xxxx..53235xxxx)
        if (itemId is (>= 532330001 and <= 532359999))
            return "command-scroll";

        // Phantasmal Fragments & Nightmare Challenge Tickets
        if (itemId is 930100017 or 503700034 or 503700122 or 512000017
            or 532000017 or 532000023 or 562000004 or 562000023 or 562000040)
            return "phantasmal-fragment";

        // Ascension Trial Challenge Tickets
        if (itemId is 503700036 or 503700124 or 562000007 or 562000017 or 562000034)
            return "ascension-ticket";

        // Hidden Cube Keys
        if (itemId is (>= 600900001 and <= 600900010) or 610900001 or 630900003)
            return "hidden-cube-key";

        // Legion Coins
        if (itemId == 930100002)
            return "legion-coin";

        // Daeva Pass Shop Coins
        if (itemId is 930100024 or 930100032 or 930100035 or 930100040 or 930100047)
            return "daeva-pass";

        // Arena Tokens
        if (itemId == 930100025)
            return "arena-token";

        // Duty Quest Reset / Duty items
        if (itemId == 930400002)
            return "duty-mission";

        // Amplify Stones (Heroic / Unique)
        if (itemId is 516520001 or 516530001 or 536520001 or 536530001)
            return "amplify-stone";

        return null;
    }

    private static bool ContainsAnyToken(string lowerText, string[] tokens)
    {
        foreach (var token in tokens)
        {
            if (lowerText.Contains(token, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    public int TryResolveServerIdByName(string? serverName, string? region = null)
    {
        if (string.IsNullOrWhiteSpace(serverName))
            return 0;

        var needle = serverName.Trim();
        var normRegion = (region ?? "").Trim().ToLowerInvariant();
        int fallbackId = 0;

        foreach (var (id, name) in OfficialServerNamesById)
        {
            if (!string.Equals(name, needle, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!string.IsNullOrEmpty(normRegion))
            {
                var srvRegion = ResolveServerRegion(id);
                if (string.Equals(srvRegion, normRegion, StringComparison.OrdinalIgnoreCase))
                    return id;
            }

            if (fallbackId == 0)
                fallbackId = id;
        }

        return fallbackId;
    }

    public string ServerIdToRegion(int serverId) => ResolveServerRegion(serverId);

    public string ServerIdToFaction(int serverId) => ResolveServerFaction(serverId);

    public static string ResolveServerName(int serverId) =>
        OfficialServerNamesById.TryGetValue(serverId, out var name) ? name : "";

    public static bool IsKnownServerIdStatic(int serverId)
    {
        if (OfficialServerNamesById.ContainsKey(serverId))
            return true;

        // Valid Aion 2 regional server ID blocks:
        // EU: 1301..1323, 2301..2323 (exact 46 servers covered above)
        // KR/TW: 1001..1099, 2001..2099
        // NAE: 1101..1199, 2101..2199
        // NAW: 1201..1299, 2201..2299
        // LA: 1401..1499, 2401..2499
        // AS: 1501..1599, 2501..2599
        return serverId is
            (>= 1001 and <= 1099) or
            (>= 1101 and <= 1199) or
            (>= 1201 and <= 1299) or
            (>= 1301 and <= 1323) or
            (>= 1401 and <= 1499) or
            (>= 1501 and <= 1599) or
            (>= 2001 and <= 2099) or
            (>= 2101 and <= 2199) or
            (>= 2201 and <= 2299) or
            (>= 2301 and <= 2323) or
            (>= 2401 and <= 2499) or
            (>= 2501 and <= 2599);
    }

    public static string ResolveServerRegion(int serverId)
    {
        if (serverId <= 0) return "";
        int faction = serverId / 1000;
        if (faction is not (1 or 2)) return "";
        return ((serverId / 100) % 10) switch
        {
            0 => "kr",
            1 => "nae",
            2 => "naw",
            3 => "eu",
            4 => "la",
            5 => "as",
            _ => ""
        };
    }

    public static string ResolveServerFaction(int serverId)
    {
        if (serverId <= 0) return "";
        return (serverId / 1000) switch
        {
            1 => "Elyos",
            2 => "Asmodian",
            _ => ""
        };
    }

    private static readonly string[] AbyssMobKeywords =
    {
        "abyss", "reshanta", "ereshanta", "fortress", "artifact",
        "dimensional core", "elyos core", "asmodian core",
        "dredgion", "kysis", "miren", "krotan", "dukysas", "latesran",
        "roah", "sulfur", "siel", "asteria",
        "skyway guardian", "fragment guardian", "guardian general",
        "guardian lord", "rift guardian", "rift zone", "32nd division",
        "takshaka", "chandala", "makarah", "unavarun",
        "watcher kaira", "executor kaira", "executor tamasa", "executor argo",
        "argo, the spirit king", "aether spire", "deity general",
        "ereshkigal", "sky fortress", "siege cannon",
        "undying guard", "renegade daeva", "soulless daeva", "corrupted daeva"
    };

    private static readonly string[] NonAbyssExclusionKeywords =
    {
        "punching bag", "training dummy", "dummy", "(specimen)",
        "eternal ludra", "ludra", "isolation specialist rahu", "rahu",
        "abyssal wings ketu", "ketu",
        "central abyss fusion reactor", "auxiliary abyss fusion reactor",
        "abyssal forge", "forge security turret", "enhanced security turret",
        "abyssal drakan", "abyssal beast",
        "odyle-eating abyss insectoid", "abyss insectoid egg",
        "abyssal moss crab", "abyssal lupyllini"
    };

    public bool IsAbyssMob(int mobCode, string? mobName = null)
    {
        if (mobCode > 0 && _mobs.TryGetValue(mobCode, out var catalogMob))
        {
            if (catalogMob.IsDummy)
                return false;
            if (string.IsNullOrWhiteSpace(mobName))
                mobName = catalogMob.Name;
        }

        // PvE Expedition / Sanctuary / Transcendence dungeon mob blocks are never open-world Abyss PvP
        if (IsPvEDungeonMob(mobCode))
            return false;

        // Open-world Elysea (101xxx) & Asmodae (111xxx) Field Bosses are never Abyss PvP mobs
        if (OfficialFieldAndAbyssBosses.TryGetValue(mobCode, out var fieldBoss) && fieldBoss.WorldMapId >= 100_000)
            return false;

        var name = (mobName ?? "").Trim();
        if (!string.IsNullOrEmpty(name))
        {
            var lower = name.ToLowerInvariant();
            foreach (var excluded in NonAbyssExclusionKeywords)
            {
                if (lower.Contains(excluded))
                    return false;
            }
        }

        // Authentic Aion 2 Abyss / Reshanta / Siege / Fortress / Core / Turret / Dredgion mob ID blocks:
        // - 2090401..2090414: Elyos/Asmodian Cores & Outer/Inner Turrets
        // - 2110609..2110699: Sky Fortress mobs
        // - 2370000..2370999: Dredgion Battlefield mobs (Forge turrets excluded above)
        // - 2600000..2699999: ALL Reshanta / Lower & Middle & Upper Abyss / Abyss Rift / Skyway Guardians / 32nd Division
        // - 2921550, 2921586: Siege Cannons
        if (mobCode is (>= 2_090_401 and <= 2_090_414)
            or (>= 2_110_609 and <= 2_110_699)
            or (>= 2_370_000 and <= 2_370_999)
            or (>= 2_600_000 and <= 2_699_999)
            or 2_921_550
            or 2_921_586)
            return true;

        if (!string.IsNullOrEmpty(name))
        {
            var lower = name.ToLowerInvariant();
            foreach (var kw in AbyssMobKeywords)
            {
                if (lower.Contains(kw))
                    return true;
            }
        }

        return false;
    }

    public string GetAbyssZoneHint(int mobCode, string? mobName = null)
    {
        var name = (mobName ?? "").ToLowerInvariant();
        if (name.Contains("nahma") || name.Contains("prasada") || name.Contains("aether spire"))
            return "Middle Reshanta (Aether Spire)";
        if (name.Contains("kaira") || name.Contains("tamasa") || name.Contains("argo"))
            return "Chaotic Lower Reshanta";
        if (name.Contains("dredgion") || mobCode is >= 2_370_000 and <= 2_370_999)
            return "Dredgion Battlefield";
        if (name.Contains("sky fortress") || mobCode is >= 2_110_609 and <= 2_110_699)
            return "Sky Fortress (Abyss)";
        if (name.Contains("core") || name.Contains("turret") || name.Contains("siege cannon") || mobCode is >= 2_090_401 and <= 2_090_414)
            return "Abyss Fortress / Core Siege";
        if (name.Contains("krotan") || name.Contains("dukysas") || name.Contains("latesran") || name.Contains("skyway guardian"))
            return "Reshanta (Abyss Skyway)";
        if (name.Contains("artifact") || name.Contains("fortress") || name.Contains("kysis") || name.Contains("miren"))
            return "Artifact Siege Zone";
        if (mobCode is >= 2_670_000 and <= 2_679_999 || name.Contains("rift guardian") || name.Contains("rift zone") || name.Contains("32nd division") || name.Contains("takshaka"))
            return "Upper Reshanta (Abyss Rift)";
        if (name.Contains("sulfur") || name.Contains("roah") || name.Contains("asteria") || name.Contains("chandala") || name.Contains("makarah") || name.Contains("unavarun"))
            return "Reshanta (Lower Abyss)";
        return "Reshanta (Abyss)";
    }

    public (string Name, bool IsBoss, bool IsDummy) GetMobInfo(int mobCode)
    {
        if (mobCode <= 0)
            return ("Unknown Target", false, false);

        if (IsTrackedFieldOrWorldBoss(mobCode, out var trackedBossName))
        {
            if (_mobs.TryGetValue(mobCode, out var mobEntry) && !string.IsNullOrWhiteSpace(mobEntry.Name))
                return (mobEntry.Name, !mobEntry.IsDummy, mobEntry.IsDummy);
            return (trackedBossName, true, false);
        }

        if (_mobs.TryGetValue(mobCode, out var mob))
        {
            bool dummy = mob.IsDummy || IsDummyMobName(mob.Name);
            return (mob.Name, !dummy && mob.IsBoss, dummy);
        }

        return ($"Mob #{mobCode}", false, false);
    }

    // ==================== PURE AION 2 ITEM CATALOG (LOOT & ICON RESOLUTION) ====================

    private void SeedBuiltinItems()
    {
        foreach (var (id, entry) in BuiltinAion2Items)
        {
            _items[id] = entry;
            if (!string.IsNullOrWhiteSpace(entry.IconName))
                _itemIcons[id] = entry.IconName;
        }
    }

    private void LoadCachedItemsFromDisk()
    {
        string[] searchDirs = { _assetsDirectory, _cacheDirectory };
        foreach (var dir in searchDirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                continue;

            var namesFile = File.Exists(Path.Combine(dir, "item_names.json"))
                ? Path.Combine(dir, "item_names.json")
                : Path.Combine(dir, ItemNamesCacheFile);
            if (File.Exists(namesFile))
                TryParseItemNamesJson(File.ReadAllText(namesFile));

            var iconsFile = File.Exists(Path.Combine(dir, "item_icons.json"))
                ? Path.Combine(dir, "item_icons.json")
                : Path.Combine(dir, ItemIconsCacheFile);
            if (File.Exists(iconsFile))
                TryParseItemIconsJson(File.ReadAllText(iconsFile));
        }
    }

    private void StartBackgroundItemCatalogSync()
    {
        if (Interlocked.Exchange(ref _itemCatalogRefreshStarted, 1) != 0)
            return;

        string namesCachePath = Path.Combine(_cacheDirectory, ItemNamesCacheFile);
        string iconsCachePath = Path.Combine(_cacheDirectory, ItemIconsCacheFile);

        bool namesFresh = File.Exists(namesCachePath) &&
                          new FileInfo(namesCachePath).Length > 100_000 &&
                          (DateTime.UtcNow - File.GetLastWriteTimeUtc(namesCachePath)).TotalDays < 7.0;
        bool iconsFresh = File.Exists(iconsCachePath) &&
                          new FileInfo(iconsCachePath).Length > 10_000 &&
                          (DateTime.UtcNow - File.GetLastWriteTimeUtc(iconsCachePath)).TotalDays < 7.0;

        if (namesFresh && iconsFresh && _items.Count > 500)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
                http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "AetherLog/7.5");
                http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                if (!iconsFresh || _itemIcons.Count < 100)
                {
                    string? iconsJson = await TryDownloadJsonAsync(http, AionDpsItemIconsUrl)
                                     ?? await TryDownloadJsonAsync(http, GithubItemIconsUrl);
                    if (!string.IsNullOrWhiteSpace(iconsJson) && TryParseItemIconsJson(iconsJson) > 0)
                    {
                        TryWriteAtomic(iconsCachePath, iconsJson);
                    }
                }

                if (!namesFresh || _items.Count < 500)
                {
                    string? namesJson = await TryDownloadJsonAsync(http, AionDpsItemNamesUrl);
                    if (!string.IsNullOrWhiteSpace(namesJson) && TryParseItemNamesJson(namesJson) > 0)
                    {
                        TryWriteAtomic(namesCachePath, namesJson);
                    }
                    else
                    {
                        string? infoJson = await TryDownloadJsonAsync(http, GithubItemInfoUrl);
                        if (!string.IsNullOrWhiteSpace(infoJson) && TryParseItemInfoJson(infoJson) > 0)
                        {
                            TryWriteAtomic(namesCachePath, infoJson);
                        }
                    }
                }
            }
            catch
            {
                // Best-effort non-blocking item catalog sync; curated fallbacks remain active
            }
        });
    }

    private static async Task<string?> TryDownloadJsonAsync(HttpClient http, string url)
    {
        try
        {
            using var resp = await http.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;
            var body = await resp.Content.ReadAsStringAsync();
            return !string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith('{') ? body : null;
        }
        catch
        {
            return null;
        }
    }

    private static void TryWriteAtomic(string path, string content)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, content);
            File.Move(tmp, path, overwrite: true);
        }
        catch { }
    }

    private int TryParseItemNamesJson(string json)
    {
        int loaded = 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return 0;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (!uint.TryParse(prop.Name, out var id) || id == 0)
                    continue;
                if (prop.Value.ValueKind != JsonValueKind.Array)
                    continue;

                var arr = prop.Value;
                int len = arr.GetArrayLength();
                if (len < 2) continue;

                // Format 1: item_names.json -> [grade, en, de, fr, es, ru, pt, ja, ko]
                if (arr[0].ValueKind == JsonValueKind.Number)
                {
                    int grade = arr[0].GetInt32();
                    string en = arr[1].ValueKind == JsonValueKind.String ? (arr[1].GetString()?.Trim() ?? "") : "";
                    string de = len >= 3 && arr[2].ValueKind == JsonValueKind.String ? (arr[2].GetString()?.Trim() ?? "") : "";
                    if (string.IsNullOrWhiteSpace(en) && string.IsNullOrWhiteSpace(de))
                        continue;
                    if (string.IsNullOrWhiteSpace(en)) en = de;
                    if (string.IsNullOrWhiteSpace(de)) de = en;

                    string icon = _itemIcons.TryGetValue(id, out var ic) ? ic : "";
                    _items[id] = new Aion2ItemCatalogEntry(en, de, grade, icon);
                    loaded++;
                }
                // Format 2: item_info.json -> [name, slot, grade, tier, itemLevel]
                else if (arr[0].ValueKind == JsonValueKind.String && len >= 3)
                {
                    string en = arr[0].GetString()?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(en)) continue;
                    int grade = arr[2].ValueKind == JsonValueKind.Number ? arr[2].GetInt32() : 0;
                    string icon = _itemIcons.TryGetValue(id, out var ic) ? ic : "";
                    _items.TryAdd(id, new Aion2ItemCatalogEntry(en, en, grade, icon));
                    loaded++;
                }
            }
        }
        catch { }
        return loaded;
    }

    private int TryParseItemInfoJson(string json) => TryParseItemNamesJson(json);

    private int TryParseItemIconsJson(string json)
    {
        int loaded = 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return 0;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (!uint.TryParse(prop.Name, out var id) || id == 0)
                    continue;
                if (prop.Value.ValueKind != JsonValueKind.String)
                    continue;

                var icon = prop.Value.GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(icon)) continue;

                _itemIcons[id] = icon;
                if (_items.TryGetValue(id, out var existing) && string.IsNullOrWhiteSpace(existing.IconName))
                    _items[id] = existing with { IconName = icon };
                loaded++;
            }
        }
        catch { }
        return loaded;
    }

    public bool TryResolveItem(
        uint itemId,
        out string itemName,
        out string rarity,
        out string iconUrl,
        string? language = null)
    {
        if (itemId > 0 && _items.TryGetValue(itemId, out var entry))
        {
            bool isDe = !string.IsNullOrWhiteSpace(language) &&
                        language.Trim().StartsWith("de", StringComparison.OrdinalIgnoreCase);
            itemName = isDe && !string.IsNullOrWhiteSpace(entry.NameDe) ? entry.NameDe : entry.NameEn;
            rarity = MapItemGradeToRarity(entry.Grade, itemId);
            iconUrl = ResolveItemIconUrl(itemId, itemName, entry.IconName);
            return true;
        }

        itemName = "";
        rarity = MapItemGradeToRarity(0, itemId);
        iconUrl = ResolveItemIconUrl(itemId, "", null);
        return false;
    }

    public (string Name, string Rarity, string IconUrl, bool Known) GetItemInfo(uint itemId, string? language = null)
    {
        if (TryResolveItem(itemId, out var name, out var rarity, out var iconUrl, language))
            return (name, rarity, iconUrl, true);

        bool isDe = !string.IsNullOrWhiteSpace(language) &&
                    language.Trim().StartsWith("de", StringComparison.OrdinalIgnoreCase);
        string fallbackName = ClassifyUnknownItemFallbackName(itemId, isDe);
        return (fallbackName, rarity, iconUrl, false);
    }

    public static string MapItemGradeToRarity(int grade, uint itemId)
    {
        if (grade > 0)
        {
            return grade switch
            {
                1 => "Common",
                2 => "Rare",
                3 => "Unique",
                4 => "Heroic",
                5 or 6 => "Heroic",
                7 => "Special",
                _ => "Unique"
            };
        }

        int prefix = itemId > 0 ? (int)(itemId / 100_000_000) : 0;
        return prefix switch
        {
            1 or 2 => "Heroic",
            5 => "Unique",
            6 or 9 => "Special",
            _ => "Unique"
        };
    }

    public string ResolveItemIconUrl(uint itemId, string? itemName, string? iconNameOverride = null)
    {
        var iconName = !string.IsNullOrWhiteSpace(iconNameOverride)
            ? iconNameOverride
            : (itemId > 0 && _itemIcons.TryGetValue(itemId, out var cached) ? cached : "");

        if (!string.IsNullOrWhiteSpace(iconName))
            return FormatCdnIconUrl(iconName);

        var lower = (itemName ?? "").ToLowerInvariant();
        if (lower.Contains("godstone") || lower.Contains("theostone") ||
            lower.Contains("manastone") || lower.Contains("spiritstone") ||
            lower.Contains("geiststein") || lower.Contains("crystal") ||
            lower.Contains("relic"))
        {
            return FormatCdnIconUrl(DefaultTheostoneIcon);
        }

        return "";
    }

    private static string ClassifyUnknownItemFallbackName(uint itemId, bool isDe)
    {
        if (itemId == 0)
            return isDe ? "Unbekanntes Item" : "Unknown Item";

        int prefix3 = (int)(itemId / 1_000_000);
        if (prefix3 == 534)
            return isDe ? $"Begleiter-Seele (#{itemId})" : $"Pet Soul (#{itemId})";
        if (prefix3 is >= 500 and <= 539)
            return isDe ? $"Verbrauchsgegenstand (#{itemId})" : $"Consumable (#{itemId})";
        if (prefix3 is >= 610 and <= 639)
            return isDe ? $"Handwerksmaterial (#{itemId})" : $"Crafting Material (#{itemId})";
        if (prefix3 == 930)
            return isDe ? $"Währung (#{itemId})" : $"Currency (#{itemId})";

        int prefix1 = (int)(itemId / 100_000_000);
        return prefix1 switch
        {
            1 => isDe ? $"Waffe (#{itemId})" : $"Weapon (#{itemId})",
            2 => isDe ? $"Rüstung / Accessoire (#{itemId})" : $"Armor / Accessory (#{itemId})",
            5 => isDe ? $"Seele / Stein (#{itemId})" : $"Soul / Stone (#{itemId})",
            6 => isDe ? $"Material (#{itemId})" : $"Material (#{itemId})",
            9 => isDe ? $"Abyss-Währung (#{itemId})" : $"Abyss Currency (#{itemId})",
            _ => $"Item #{itemId}"
        };
    }

    public List<GameDataEntryDto> SearchCatalog(string? query, string? category, int limit = 80)
    {
        limit = Math.Clamp(limit, 1, 200);
        var results = new List<GameDataEntryDto>(Math.Min(limit, 100));
        var cat = (category ?? "all").Trim().ToLowerInvariant();
        var q = (query ?? "").Trim();
        var hasQuery = !string.IsNullOrEmpty(q);

        bool includeSkills = cat is "all" or "skill";
        bool includeBosses = cat is "all" or "boss";

        if (includeBosses && results.Count < limit)
        {
            var seenBosses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var mobQuery = _mobs
                .Where(kv =>
                {
                    if (!hasQuery && !kv.Value.IsBoss) return false;
                    if (cat == "boss" && !kv.Value.IsBoss && !hasQuery) return false;
                    if (!hasQuery) return true;
                    return kv.Value.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           kv.Key.ToString().Contains(q, StringComparison.OrdinalIgnoreCase);
                })
                .OrderByDescending(kv => kv.Value.IsBoss)
                .ThenBy(kv => kv.Value.Name, StringComparer.OrdinalIgnoreCase);

            foreach (var (mobId, mob) in mobQuery)
            {
                if (results.Count >= limit) break;
                if (!seenBosses.Add(mob.Name)) continue;

                results.Add(new GameDataEntryDto
                {
                    Id = $"cat-mob-{mobId}",
                    Name = mob.Name,
                    Category = "boss",
                    SubCategory = mob.IsBoss ? "Aion 2 Boss" : mob.IsDummy ? "Training Dummy" : "Aion 2 Mob",
                    Rarity = mob.IsBoss ? "Heroic" : "Unique",
                    Description = mob.IsBoss
                        ? $"Echter Aion 2 Boss aus der Client-Datenbank (Mob-ID {mobId})."
                        : $"Aion 2 NPC / Gegner aus der Client-Datenbank (Mob-ID {mobId}).",
                    Stats = new Dictionary<string, string>
                    {
                        ["MobId"] = mobId.ToString(),
                        ["Type"] = mob.IsBoss ? "Boss" : mob.IsDummy ? "Dummy" : "Mob"
                    },
                    Source = "catalog"
                });
            }
        }

        if (includeSkills && results.Count < limit)
        {
            var seenSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (skillId, skillName) in _skills)
            {
                if (results.Count >= limit) break;
                var cls = GetClassBySkillCode(skillId);
                if (hasQuery)
                {
                    bool matches = skillName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                   (cls is not null && cls.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                                   skillId.ToString().Contains(q, StringComparison.OrdinalIgnoreCase);
                    if (!matches) continue;
                }
                else
                {
                    if (cls is null) continue;
                }

                var dedupeKey = $"{cls ?? "General"}:{skillName}";
                if (!seenSkills.Add(dedupeKey)) continue;

                var isHeal = IsHealingSkill(skillId);
                var isDot = IsDotSkill(skillId);
                results.Add(new GameDataEntryDto
                {
                    Id = $"cat-skl-{skillId}",
                    Name = skillName,
                    Category = "skill",
                    SubCategory = cls ?? "General",
                    Rarity = isHeal ? "Heroic" : "Unique",
                    Description = $"Echter Aion 2 Skill (ID {skillId})" +
                                  (isHeal ? " · Heil-Skill" : isDot ? " · DoT-Effekt" : ""),
                    Stats = new Dictionary<string, string>
                    {
                        ["SkillId"] = skillId.ToString(),
                        ["Class"] = cls ?? "General",
                        ["Tag"] = isHeal ? "Heal" : isDot ? "DoT" : "Active",
                        ["IconUrl"] = GetSkillIconUrl(skillId)
                    },
                    Source = "catalog"
                });
            }
        }

        return results;
    }
}
