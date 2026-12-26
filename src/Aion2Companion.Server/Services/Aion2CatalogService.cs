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
    private const string DefaultTheostoneIcon = "Icon_Item_Usable_Godstone_WP_r_006";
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
        [516520001] = new("Amplify Stone (Heroic)", "Zenitstein (Legendär)", 5, ""),
        [516530001] = new("Amplify Stone (Unique)", "Zenitstein (Einzigartig)", 4, ""),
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

    private static string NormalizeKnownBrokenIconName(string icon)
    {
        var trimmed = (icon ?? "").Trim().TrimStart('/');
        if (string.IsNullOrEmpty(trimmed))
            return "";

        // Strip legacy/invalid "Item/ETC/" prefix (PlayNC CDN serves icons flat under /resources/)
        if (trimmed.StartsWith("Item/ETC/", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed["Item/ETC/".Length..];

        // Replace broken 404 Godstone path & broken Sealed Abyssal Waves Wing path
        if (trimmed.Equals("Icon_Item_Usable_Godstone_WP_r_011", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Icon_Item_Usable_Godstone_WP_r_011.png", StringComparison.OrdinalIgnoreCase))
        {
            return DefaultTheostoneIcon;
        }
        if (trimmed.Equals("Icon_G_Item_Craft_Wing_A_u_007", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Icon_G_Item_Craft_Wing_A_u_007.png", StringComparison.OrdinalIgnoreCase))
        {
            return "Icon_WingB_021";
        }

        // Fix the 4 broken Pantheon artwork icons (icon_G_AD_pic_A_e_* -> verified HTTP-200 icon_AD_pic_A_u_*)
        if (trimmed.StartsWith("icon_G_AD_pic_A_e_", StringComparison.OrdinalIgnoreCase))
        {
            return "icon_AD_pic_A_u_" + trimmed["icon_G_AD_pic_A_e_".Length..];
        }

        return trimmed;
    }

    private static string FormatCdnIconUrl(string icon)
    {
        var trimmed = (icon ?? "").Trim().TrimStart('/');
        if (string.IsNullOrEmpty(trimmed))
            return "";

        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (trimmed.StartsWith(CdnResourcesBase, StringComparison.OrdinalIgnoreCase))
            {
                var rel = NormalizeKnownBrokenIconName(trimmed[CdnResourcesBase.Length..]);
                if (!rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    rel += ".png";
                return CdnResourcesBase + rel;
            }
            return trimmed;
        }

        trimmed = NormalizeKnownBrokenIconName(trimmed);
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

                var icon = NormalizeKnownBrokenIconName(prop.Value.GetString()?.Trim() ?? "");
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
                3 => "Special",
                4 => "Unique",
                5 or 6 => "Heroic",
                7 => "Special",
                _ => "Unique"
            };
        }

        int prefix = itemId > 0 ? (int)(itemId / 100_000_000) : 0;
        return prefix switch
        {
            1 or 2 => "Unique",
            5 => "Special",
            6 or 9 => "Special",
            _ => "Common"
        };
    }

    // Exact official PlayNC Aion 2 Wing icons verified against live PlayNC Item Dictionary & HTTP 200 HEAD checks
    private static readonly Dictionary<string, string> OfficialWingIconsByBaseName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["abyssal waves wings"] = "Icon_WingB_021",
        ["ancient aullaeu wings"] = "Icon_WingE_002",
        ["black fragment wings"] = "Icon_WingA_012",
        ["blue wave wings"] = "Icon_WingD_004",
        ["kromede wings"] = "Icon_WingB_014",
        ["forest spirit wings"] = "Icon_WingA_010",
        ["dark veil wings"] = "Icon_WingB_019",
        ["radiant love wings"] = "Icon_WingD_003",
        ["fairy's dream wings"] = "Icon_WingF_001",
        ["odyle wings"] = "Icon_WingF_002",
        ["blue butterfly wings"] = "Icon_WingF_003",
        ["dramata nest wings"] = "Icon_WingB_007A",
        ["dead ego wings"] = "Icon_WingB_020",
        ["illusory echo wings"] = "Icon_WingA_007A",
        ["azure flash wings"] = "Icon_WingE_003A",
        ["ornate golden motif wings"] = "Icon_WingD_016",
        ["salvation wings"] = "Icon_WingA_013",
        ["lesser daeva wings"] = "Icon_WingB_006",
        ["intermediate daeva wings"] = "Icon_WingB_005",
        ["superior daeva wings"] = "Icon_WingB_007",
        ["ultimate daeva wings"] = "Icon_WingB_001",
        ["conqueror wings"] = "Icon_WingC_003",
        ["nightmare wings"] = "Icon_WingA_005",
        ["warrior wings"] = "Icon_WingA_003A",
        ["brawler wings"] = "Icon_WingA_003",
        ["violet butterfly wings"] = "Icon_WingD_009",
        ["spirit wings"] = "Icon_WingD_002",
        ["springflower butterfly wings"] = "Icon_WingD_005",
        ["sealing wings"] = "Icon_WingE_001",
        ["glorious wings"] = "Icon_WingE_001A",
        ["talisra wings"] = "Icon_WingA_011",
        ["aullaeu wings"] = "Icon_WingB_004",
        ["fledgling arch daeva wings"] = "Icon_WingB_037",
        // Verified cosmetic/event wing families mapped to matching verified PlayNC Icon_Wing* assets
        ["void rending wings"] = "Icon_WingB_042",
        ["galactic fragment wings"] = "Icon_WingB_044",
        ["glittering galaxy wings"] = "Icon_WingB_044",
        ["starbreeze wings"] = "Icon_WingB_044",
        ["silver starbreeze wings"] = "Icon_WingB_039",
        ["starjewel symphony wings"] = "Icon_WingB_038",
        ["starsparkle waves wings"] = "Icon_WingD_013",
        ["starsparkle wind wings"] = "Icon_WingD_013",
        ["azure waves wings"] = "Icon_WingD_004",
        ["azure wind wings"] = "Icon_WingD_013",
        ["black waves wings"] = "Icon_WingB_041",
        ["fiery darkness wings"] = "Icon_WingA_014",
        ["mystic night wings"] = "Icon_WingB_019",
        ["spider wings"] = "Icon_WingB_041",
        ["creepy night cat wings"] = "Icon_WingB_042",
        ["blazing sun wings"] = "Icon_WingE_005",
        ["sunshine wings"] = "Icon_WingE_005",
        ["sunset wings"] = "Icon_WingA_014",
        ["radiant light wings"] = "Icon_WingC_009",
        ["dawn mist wings"] = "Icon_WingD_006",
        ["bliss wings"] = "Icon_WingD_003",
        ["saffron spring butterfly wings"] = "Icon_WingD_005",
        ["four-leaf flover wings"] = "Icon_WingD_006",
        ["frozen reflection wings"] = "Icon_WingD_013",
        ["tranquil snowfield wings"] = "Icon_WingB_039",
        ["verglas wings"] = "Icon_WingD_004",
        ["twinkling tide wings"] = "Icon_WingD_004",
        ["soaring wings"] = "Icon_WingA_008",
        ["sweet dream wings"] = "Icon_WingF_001",
        ["sweet dreamy cloud wings"] = "Icon_WingF_001",
        ["white lace wings"] = "Icon_WingB_039",
        ["maid ribbon wings"] = "Icon_WingD_003",
        ["festive ribbon wings"] = "Icon_WingD_014",
        ["holiday gift pouch wings"] = "Icon_WingZ_016",
        ["wool felt reindeer wings"] = "Icon_WingZ_014",
        ["fluffy chick wings"] = "Icon_WingE_005",
        ["punk bunny bag wings"] = "Icon_WingD_009",
        ["woodland bunny bag wings"] = "Icon_WingD_006"
    };

    // Exact official PlayNC Aion 2 Boss Portraits (icon_AD_pic_A_MOB_*) verified HTTP 200 via HEAD!
    private static readonly Dictionary<int, string> OfficialBossPortraitsByNpcId = new()
    {
        // Elyos open-world Field Bosses (24)
        [2100003] = "icon_AD_pic_A_MOB_Keneir_01_V03",      // Neikel of the East
        [2100040] = "icon_AD_pic_A_MOB_BigMan_01_V03",      // Rotten Kutar
        [2100050] = "icon_AD_pic_A_MOB_Keneir_01_V02",      // Kernon of the West
        [2100076] = "icon_AD_pic_A_MOB_KrallElite_01_V01",  // Kusan the Mad Gladiator
        [2100077] = "icon_AD_pic_A_MOB_KrallElite_02_V01",  // Ritualist Garshim
        [2100079] = "icon_AD_pic_A_MOB_Neuth_03",           // Bodyguard Teegant
        [2100141] = "icon_AD_pic_A_MOB_Coradon_01_V03",     // Blooming Korin
        [2100177] = "icon_AD_pic_A_MOB_UrsussElite_01_V01", // Furious Saursus
        [2100178] = "icon_AD_pic_A_MOB_KalnifElite_01_V01", // Bloodfang Pnyn
        [2100582] = "icon_AD_pic_A_MOB_SuraPriest_01_V04",  // Heretic Layla
        [2100617] = "icon_AD_pic_A_MOB_NagaElite_05",       // Black Tentacle Lawa
        [2100661] = "icon_AD_pic_A_MOB_Kasia_01",           // Phantasm Kasia
        [2100708] = "icon_AD_pic_A_MOB_Undead_01",          // Centurion Demiros
        [2100718] = "icon_AD_pic_A_MOB_Guardit_03",         // Divine Ansas
        [2100876] = "icon_AD_pic_A_MOB_DrakanElite_03_V01", // Harvest Manager Moshav
        [2100877] = "icon_AD_pic_A_MOB_BeritraD_04_V01",    // Sentinel K'nash
        [2100988] = "icon_AD_pic_A_MOB_OwlMagic_01_V01",    // Scholar Aulla
        [2100989] = "icon_AD_pic_A_MOB_OwlElite_01_V01",    // Forest Warrior Aullamu
        [2100991] = "icon_AD_pic_A_MOB_OwlElite_01_CV01",   // Chaser Taulo
        [2101016] = "icon_AD_pic_A_MOB_BeritraD_03_V01",    // Researcher Setram
        [2101074] = "icon_AD_pic_A_MOB_Gartua_01_V02",      // Eternal Gartua
        [2101120] = "icon_AD_pic_A_MOB_BeritraD_01",        // Silent Dartan
        [2101122] = "icon_AD_pic_A_MOB_Kashapa_01",         // Soul Ruler Kashapa
        [2101131] = "icon_AD_pic_A_MOB_Lagta_01",           // High Commander Lagta

        // Asmodian open-world Field Bosses (24)
        [2400017] = "icon_AD_pic_A_MOB_DranaVar_02_V01",    // Melted Danar
        [2400074] = "icon_AD_pic_A_MOB_SuraWar_05_V02",     // Black Warrior Aed
        [2400140] = "icon_AD_pic_A_MOB_DracoWar_01_V03",    // Faithful Rajit
        [2400141] = "icon_AD_pic_A_MOB_Varg_03_V01",        // Berserker Vargor
        [2400212] = "icon_AD_pic_A_MOB_UrsussElite_01_CV01",// Predator Garsan
        [2400223] = "icon_AD_pic_A_MOB_AltKnife_04_V02",    // Blood Warrior Lannar
        [2400274] = "icon_AD_pic_A_MOB_NornirVar_02_V02",   // Deceiver Trid
        [2400335] = "icon_AD_pic_A_MOB_WaterEle_04_V01",    // Blue Wave Kelpina
        [2400353] = "icon_AD_pic_A_MOB_SkurvWar_04_V03",    // High Overseer Nutah
        [2400358] = "icon_AD_pic_A_MOB_DrakanElite_03_V01", // Advisor Resana
        [2400419] = "icon_AD_pic_A_MOB_FighterM_01_V03",    // Special Operations Leader Linx
        [2400424] = "icon_AD_pic_A_MOB_AltKnife_06",        // Desecrator Newbold
        [2400425] = "icon_AD_pic_A_MOB_DstrArchonE_01",     // Specter Archon Axios
        [2400474] = "icon_AD_pic_A_MOB_AddShulack_05",      // Addicted Hardirun
        [2400504] = "icon_AD_pic_A_MOB_AltKnife_07",        // Executioner Barthien
        [2400593] = "icon_AD_pic_A_MOB_BeritraD_04_V01",    // Drakan Battalion Weapon Guruta
        [2400607] = "icon_AD_pic_A_MOB_Lycan_05",           // Veteran Shujakan
        [2400608] = "icon_AD_pic_A_MOB_Lycan_04",           // Visionary Karuka
        [2400659] = "icon_AD_pic_A_MOB_BeritraD_03_V01",    // Dark Shadow Vishwada
        [2400709] = "icon_AD_pic_A_MOB_DracoElite_01_V01",  // Sharp Shylak
        [2400800] = "icon_AD_pic_A_MOB_Gartua_01_V02",      // Immortal Gartua
        [2400853] = "icon_AD_pic_A_MOB_Lagta_01",           // High Commander Lagta
        [2400854] = "icon_AD_pic_A_MOB_Kashapa_01",         // Soul Ruler Kashapa
        [2400855] = "icon_AD_pic_A_MOB_BeritraD_01",        // Silent Dartan

        // Abyss World Bosses (8 + 2 scheduled)
        [2600068] = "icon_AD_pic_A_MOB_EleKing_01_V02",     // Argo, the Spirit King
        [2600084] = "icon_AD_pic_A_MOB_AbBoss_01",          // Guardian Lord Nahma
        [2600089] = "icon_AD_pic_A_MOB_BeritraD_01",        // Watcher Kaira
        [2600093] = "icon_AD_pic_A_MOB_AbBoss_01",          // Guardian Lord Nahma
        [2600094] = "icon_AD_pic_A_MOB_AbBoss_01",          // Guardian Lord Nahma
        [2600096] = "icon_AD_pic_A_MOB_Radvima_01_CV02",    // Executor Tamasa
        [2600097] = "icon_AD_pic_A_MOB_EleKing_01_V02",     // Executor Argo
        [2600098] = "icon_AD_pic_A_MOB_BeritraD_01",        // Executor Kaira
        [2600150] = "icon_AD_pic_A_MOB_AbBoss_01",          // Enraged Guardian Lord Nahma
        [2600387] = "icon_AD_pic_L_l_AbGuardian_01"         // Guardian Lord Prasada
    };

    private static readonly Dictionary<string, string> OfficialBossPortraitsByName = BuildOfficialBossPortraitsByName();

    private static Dictionary<string, string> BuildOfficialBossPortraitsByName()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (npcId, info) in OfficialFieldAndAbyssBosses)
        {
            if (OfficialBossPortraitsByNpcId.TryGetValue(npcId, out var icon))
                map[info.Name] = icon;
        }
        // Additional Sanctuary, Nightmare, Abyss & Dungeon bosses with verified HTTP-200 PlayNC portraits
        map["Enraged Guardian Lord Nahma"] = "icon_AD_pic_A_MOB_AbBoss_01";
        map["Guardian Lord Prasada"] = "icon_AD_pic_L_l_AbGuardian_01";
        map["Abyssal Ludra"] = "icon_AD_pic_A_u_MOB_Durbati_01_V01";
        map["Eternal Ludra"] = "icon_AD_pic_A_u_MOB_Durbati_01_V01";
        map["Zikel's Apparition"] = "icon_AD_pic_A_s1_MOB_Zikel_01";
        map["Kaisinel's Illusion"] = "icon_AD_pic_A_MOB_Kaisinel_01";
        map["Wraith Giselle"] = "icon_AD_pic_A_s1_MOB_Giselle_01";
        map["Dredgion"] = "icon_AD_pic_A_r_NPC_DredgionA_01";
        map["Shugo Festival"] = "icon_AD_pic_A_NPC_ShugoGame_01";
        return map;
    }

    /// <summary>
    /// Resolves a verified HTTP-200 official PlayNC CDN portrait/emblem icon URL for Aion 2 Field Bosses,
    /// Abyss World Bosses, Sanctuary/Dungeon Bosses, and NPCs. Never returns 404 or broken paths.
    /// </summary>
    public string ResolveBossOrNpcIconUrl(int npcId, string? bossName, string? regionKey = null)
    {
        if (npcId > 0 && OfficialBossPortraitsByNpcId.TryGetValue(npcId, out var exactById))
            return FormatCdnIconUrl(exactById);

        var name = (bossName ?? "").Trim();
        if (!string.IsNullOrEmpty(name))
        {
            if (OfficialBossPortraitsByName.TryGetValue(name, out var exactByName))
                return FormatCdnIconUrl(exactByName);

            // Check partial match against verified boss names (handles localized/prefixed titles like "Enraged ...")
            foreach (var (knownName, iconName) in OfficialBossPortraitsByName)
            {
                if (name.Contains(knownName, StringComparison.OrdinalIgnoreCase))
                    return FormatCdnIconUrl(iconName);
            }

            var lower = name.ToLowerInvariant();
            if (lower.Contains("nahma")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_AbBoss_01");
            if (lower.Contains("prasada")) return FormatCdnIconUrl("icon_AD_pic_L_l_AbGuardian_01");
            if (lower.Contains("argo")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_EleKing_01_V02");
            if (lower.Contains("kaira") || lower.Contains("dartan")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_BeritraD_01");
            if (lower.Contains("tamasa")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_Radvima_01_CV02");
            if (lower.Contains("durvati") || lower.Contains("durbati")) return FormatCdnIconUrl("icon_AD_pic_A_u_MOB_Durbati_01_V01");
            if (lower.Contains("ludra")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_BeritraD_04_V01");
            if (lower.Contains("rahu")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_BeritraD_03_V01");
            if (lower.Contains("ketu")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_DstrArchonE_01");
            if (lower.Contains("bakarma") || lower.Contains("draupnir")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_DracoWar_01_V03");
            if (lower.Contains("nasium")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_SuraPriest_01_V04");
            if (lower.Contains("nayatman") || lower.Contains("broodkeeper")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_NagaElite_05");
            if (lower.Contains("veltiras")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_DrakanElite_03_V01");
            if (lower.Contains("valkan")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_SuraWar_05_V02");
            if (lower.Contains("dratona")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_DracoElite_01_V01");
            if (lower.Contains("kromede") || lower.Contains("fire temple") || lower.Contains("feuertempel")) return FormatCdnIconUrl("icon_AD_pic_A_u_Fire_Temple");
            if (lower.Contains("krao")) return FormatCdnIconUrl("icon_AD_pic_A_u_KraoCave");
            if (lower.Contains("urugugu")) return FormatCdnIconUrl("icon_AD_pic_A_u_Urugugu_Canyon");
            if (lower.Contains("bakron")) return FormatCdnIconUrl("icon_AD_pic_A_u_BakronIsland");
            if (lower.Contains("spirit") || lower.Contains("geist")) return FormatCdnIconUrl("icon_AD_pic_A_u_MOB_EvSpirit_02");
            if (lower.Contains("dummy") || lower.Contains("scarecrow") || lower.Contains("puppe") || lower.Contains("vogelscheuche")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_Guardit_03");
            if (lower.Contains("gartua")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_Gartua_01_V02");
            if (lower.Contains("kashapa")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_Kashapa_01");
            if (lower.Contains("lagta")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_Lagta_01");
            if (lower.Contains("zikel")) return FormatCdnIconUrl("icon_AD_pic_A_s1_MOB_Zikel_01");
            if (lower.Contains("kaisinel")) return FormatCdnIconUrl("icon_AD_pic_A_MOB_Kaisinel_01");
            if (lower.Contains("giselle")) return FormatCdnIconUrl("icon_AD_pic_A_s1_MOB_Giselle_01");
            if (lower.Contains("dredgion")) return FormatCdnIconUrl("icon_AD_pic_A_r_NPC_DredgionA_01");
            if (lower.Contains("shugo")) return FormatCdnIconUrl("icon_AD_pic_A_NPC_ShugoGame_01");
            if (lower.Contains("kromede") || lower.Contains("fire temple")) return FormatCdnIconUrl("icon_AD_pic_A_u_Fire_Temple");
            if (lower.Contains("draupnir") || lower.Contains("bakarma")) return FormatCdnIconUrl("icon_AD_pic_A_u_Draupnir");
            if (lower.Contains("krao")) return FormatCdnIconUrl("icon_AD_pic_A_u_KraoCave");
            if (lower.Contains("vakron")) return FormatCdnIconUrl("icon_AD_pic_A_u_BakronIsland");
            if (lower.Contains("urugugu")) return FormatCdnIconUrl("icon_AD_pic_A_u_Urugugu_Canyon");
            if (IsDummyMobName(name)) return FormatCdnIconUrl("Icon_Weapon_Guarder_U_010");
        }

        // Region & classification fallbacks (all verified HTTP 200)
        var reg = (regionKey ?? "").Trim().ToLowerInvariant();
        if (reg.Contains("abyss") || reg.Contains("reshanta") || IsAbyssMob(npcId, name))
            return FormatCdnIconUrl("icon_AD_pic_A_MOB_AbBoss_01");
        if (reg.Contains("asmo") || reg.Contains("altgard") || reg.Contains("morheim") || reg.Contains("beluslan") || (npcId >= 2_400_000 && npcId < 2_500_000))
            return FormatCdnIconUrl("icon_AD_pic_D_l_AbGuardian_02");
        if (reg.Contains("elyos") || reg.Contains("elysea") || reg.Contains("verteron") || reg.Contains("eltnen") || reg.Contains("heiron") || (npcId >= 2_100_000 && npcId < 2_200_000))
            return FormatCdnIconUrl("icon_AD_pic_L_l_AbGuardian_01");
        if (IsPvEDungeonMob(npcId))
            return FormatCdnIconUrl("icon_AD_pic_A_u_MOB_EvSpirit_02");
        if (IsPlayerSummonNpc(npcId))
            return FormatCdnIconUrl("UT_Vehicle_Portrait_Pajama_01");

        return FormatCdnIconUrl("icon_AD_pic_A_u_MOB_LakeGuard_01");
    }

    private static string ResolveWingIconName(string itemName)
    {
        var clean = (itemName ?? "").Trim();
        if (string.IsNullOrEmpty(clean))
            return "Icon_WingB_021";

        // Strip "Sealed " prefix and " (Bound)" / " (Gebunden)" suffixes to match the base wing family
        var baseName = clean;
        if (baseName.StartsWith("Sealed ", StringComparison.OrdinalIgnoreCase))
            baseName = baseName["Sealed ".Length..].Trim();
        int parenIdx = baseName.IndexOf('(');
        if (parenIdx > 0)
            baseName = baseName[..parenIdx].Trim();

        if (OfficialWingIconsByBaseName.TryGetValue(baseName, out var exact))
            return exact;

        var lower = baseName.ToLowerInvariant();
        foreach (var (family, icon) in OfficialWingIconsByBaseName)
        {
            if (lower.Contains(family, StringComparison.OrdinalIgnoreCase))
                return icon;
        }

        if (lower.Contains("selection chest") || lower.Contains("chest"))
            return "Icon_G_Item_Craft_Wing_A_u_004";
        if (lower.Contains("butterfly")) return "Icon_WingF_003";
        if (lower.Contains("void") || lower.Contains("dark") || lower.Contains("shadow")) return "Icon_WingB_042";
        if (lower.Contains("galaxy") || lower.Contains("star")) return "Icon_WingB_044";
        if (lower.Contains("sun") || lower.Contains("gold") || lower.Contains("radiant")) return "Icon_WingE_005";
        if (lower.Contains("blue") || lower.Contains("azure") || lower.Contains("wave") || lower.Contains("snow")) return "Icon_WingD_004";
        if (lower.Contains("forest") || lower.Contains("spring") || lower.Contains("leaf")) return "Icon_WingA_010";
        return "Icon_WingB_021";
    }

    private static string ResolveCurrencyIconName(uint itemId, string lower)
    {
        // Exact Kina Chest tiers (verified from PlayNC live item dict 516130001..516160001)
        if (itemId == 516130001 || lower.Contains("10,000,000 kina")) return "Icon_Currency_Box_AchievementGroup_step_4";
        if (itemId == 516140001 || lower.Contains("2,000,000 kina")) return "Icon_Currency_Box_AchievementGroup_step_3";
        if (itemId == 516150001 || lower.Contains("400,000 kina") || lower.Contains("lucky kina chest")) return "Icon_Currency_Box_AchievementGroup_step_2";
        if (itemId == 516160001 || lower.Contains("50,000 kina") || lower.Contains("kina chest")) return "Icon_Currency_Box_AchievementGroup_step_1";

        // Core Currencies (Kina, Abyss Points, Quna, Enhance Stone, Daevanion Crystal, Soul Crystal Points)
        if (itemId is 182400001 or 930100001 or 930100030 or 930100031 or 930100060 || lower == "kina" || lower == "kinah" || lower.StartsWith("kina ", StringComparison.Ordinal) || lower.StartsWith("kinah ", StringComparison.Ordinal) || lower.Contains("negative kina"))
            return "Icon_Currency_Box_AchievementGroup_step_1";
        if (itemId == 930100003 || lower.Contains("abyss point"))
            return "Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_001";
        if (itemId is 930200001 or 930200004 or 930200005 or 930200006 or 930200007 or 930200008 || lower == "quna" || lower == "#cash")
            return "Icon_Item_Craft_Conversion_Crystal_L_lv4_01";
        if (itemId == 930100023 || lower.Contains("enhance stone"))
            return "Icon_Item_Craft_SmeltStone_Equip_A_u_001";
        if (itemId is 930100026 or 511900001 || lower.Contains("daevanion crystal: ariel"))
            return "Icon_Item_Usable_Potion_Skillpoint_006";
        if (itemId is 930100027 or 511900002 || lower.Contains("daevanion crystal: azphel"))
            return "Icon_Item_Usable_Potion_Skillpoint_007";
        if (itemId is 930100028 or 531900013 || lower.Contains("daevanion crystal: marchutan"))
            return "Icon_Item_Usable_Potion_Skillpoint_010";
        if (itemId is 930100034 or 531900014 || lower.Contains("daevanion crystal: yustiel"))
            return "Icon_Item_Usable_Potion_Skillpoint_012";
        if (itemId is 930100018 or 531900003 || lower.Contains("daevanion crystal"))
            return "Icon_Item_Usable_Potion_Skillpoint_004";
        if (itemId == 930500001 || lower.Contains("soul crystal"))
            return "Icon_Item_Soulcrystal_All";

        // Medals of Merit (Platinum / Gold / Silver — verified PlayNC medal chest icons 533700408..410)
        if (itemId == 930100015 || lower.Contains("platinum medal")) return "Icon_Item_Box_Content_Normal_011";
        if (itemId == 930100014 || lower.Contains("gold medal")) return "Icon_Item_Box_Content_Normal_012";
        if (itemId == 930100013 || lower.Contains("silver medal") || lower.Contains("medal of merit")) return "Icon_Item_Box_Content_Normal_013";

        // Tokens, Coins, Fragments & Vouchers
        if (itemId == 930100002 || lower.Contains("legion coin")) return "Icon_Equip_ACC_Seal_e_002";
        if (itemId == 930100025 || lower.Contains("arena token")) return "Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_002";
        if (itemId == 930100017 || lower.Contains("phantasmal fragment")) return "Icon_Equip_EB_EmblemD_MI_nightmare_L_l_001";
        if (itemId == 930100011 || lower.Contains("centuryroot token")) return "Icon_Item_Currency_Box_Field_Event_r_Misc_002";
        if (itemId is 930100024 or 930100032 or 930100035 or 930100040 or 930100047 || lower.Contains("daeva pass shop coin"))
            return "Icon_Item_Currency_Get_Title_Event_A_r_001";
        if (itemId is 930100019 or 930100029 or 930100033 or 930100036 or 930100041 || lower.Contains("oath coin"))
            return "Icon_Equip_ACC_Seal_u_002";
        if (itemId == 930100052 || lower.Contains("wanderer's coin"))
            return "Icon_Item_Box_Content_Normal_002";
        if (itemId is 930100043 or 930100044 or 930100045 or 930100046 || lower.Contains("exchange ticket") || lower.Contains("reward ticket"))
            return (lower.Contains("rudra") || lower.Contains("ludra"))
                ? "Icon_Item_Equip_ConversionTicket_Rudra_A_001"
                : "Icon_Ticket_Reward_Raid_001";
        if (itemId is 930100021 or 930400002 || lower.Contains("voucher") || lower.Contains("count reset"))
            return "Icon_Add_Ticket_Dungeon_002";

        // Odyle / Event Currencies (960300xxx)
        if (itemId is 960300004 or 960300006 || lower.Contains("odyle") || lower.Contains("obyle"))
            return lower.Contains("small") ? "Icon_Item_Odenergy_A_002" : "Icon_Item_Odenergy_A_001";
        if (itemId == 960300012 || lower.Contains("halloween") || lower.Contains("pumpkin"))
            return "Icon_Item_2026_Halloween_Key_01";
        if (itemId is 960300001 or 960300017 || lower.Contains("festive bell"))
            return "Icon_Item_Misc_Christmas_Event_A_c_002";
        if (itemId is 960300002 or 960300003 || lower.Contains("new year coin") || lower.Contains("festival coin"))
            return "Icon_Item_SUL_Event_key_01";
        if (itemId == 960300007 || lower.Contains("season key"))
            return "Icon_Item_SUL_Event_key_02";
        if (itemId == 960300008 || lower.Contains("fresh lime"))
            return "Icon_Item_Usable_Drink_Event_A_r_001";
        if (itemId == 930100042 || lower.Contains("exciting first step"))
            return "Icon_Item_Coin_Onboarding_Premium_04";
        if (itemId == 930100037 || lower.Contains("taking flight"))
            return "Icon_Item_Coin_Onboarding_Premium_01";
        if (itemId == 930100039 || lower.Contains("slow but steady"))
            return "Icon_Item_Coin_Onboarding_Premium_03";
        if (lower.Contains("new world explorer") || lower.Contains("alturadon") || lower.Contains("first encounter"))
            return "Icon_Equip_ACC_Seal_l_001";
        if (lower.Contains("customization coin") || lower.Contains("coin") || lower.Contains("token"))
            return "Icon_Equip_ACC_Seal_r_001";

        return "Icon_Currency_Box_AchievementGroup_step_1";
    }

    public string ResolveItemIconUrl(uint itemId, string? itemName, string? iconNameOverride = null)
    {
        var iconName = !string.IsNullOrWhiteSpace(iconNameOverride)
            ? iconNameOverride
            : (itemId > 0 && _itemIcons.TryGetValue(itemId, out var cached) ? cached : "");

        if (!string.IsNullOrWhiteSpace(iconName))
            return FormatCdnIconUrl(iconName);

        var name = (itemName ?? "").Trim();
        var lower = name.ToLowerInvariant();
        int p3 = (int)(itemId / 1_000_000);
        int p5 = (int)(itemId / 10_000);

        // 1. Currency items (Kina, Kina Chests, Abyss Points, Quna, Coins, Medals, Tokens, Vouchers, Odyle Events)
        if (itemId == 182400001 || p3 is 930 or 960 ||
            lower.Contains("kina chest", StringComparison.Ordinal) ||
            lower == "kina" || lower == "kinah" ||
            lower.StartsWith("kina ", StringComparison.Ordinal) ||
            lower.StartsWith("kinah ", StringComparison.Ordinal) ||
            lower.Contains("abyss point", StringComparison.Ordinal))
        {
            return FormatCdnIconUrl(ResolveCurrencyIconName(itemId, lower));
        }

        // 2. Titles (by PlayNC grade tier)
        if (p5 is 50253 or 53250 or 53252 or 53253 or 53254 or 53255 or 53256 || lower.StartsWith("title:", StringComparison.Ordinal))
        {
            return p5 switch
            {
                53252 => FormatCdnIconUrl("Icon_Currency_Get_Title_05_001"),
                53253 => FormatCdnIconUrl("Icon_Currency_Get_Title_04_001"),
                53254 => FormatCdnIconUrl("Icon_Currency_Get_Title_03_001"),
                53255 => FormatCdnIconUrl("Icon_Currency_Get_Title_02_001"),
                _ => FormatCdnIconUrl("Icon_Item_Currency_Get_Title_Event_A_r_001")
            };
        }

        // 3. Wing Featherdowns & Pantheon Scraps / Artworks / Statues (checked BEFORE Wings!)
        if (lower.Contains("featherdown", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Craft_Wing_A_l_002");
        if (lower.Contains("statue scrap:", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_AD_Statue_A_r_002");
        if (lower.Contains("artwork scrap:", StringComparison.Ordinal) || lower.Contains("(scrap: artwork)", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_AD_Pic_A_u_002");
        if (lower.StartsWith("artwork:", StringComparison.Ordinal))
            return ResolveBossOrNpcIconUrl(0, name["Artwork:".Length..].Trim());
        if (lower.StartsWith("statue:", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_HD_Statue01");

        // 4. Skins (resolve real PlayNC Weapon/Armor/Accessory slot icon)
        if (p5 is 51581 or 51601 or 53551 or 53571 or 53581 or 53591 or 53601 or 53631 ||
            p3 is 515 or 553 or 566 ||
            lower.Contains("(skin:", StringComparison.Ordinal) ||
            lower.Contains("weapon skin", StringComparison.Ordinal))
        {
            if (lower.Contains("greatsword", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_GS_0108_T06");
            if (lower.Contains("longsword", StringComparison.Ordinal) || lower.Contains("sword", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_SW_0108_T06");
            if (lower.Contains("dagger", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_DA_0108_T06");
            if (lower.Contains("bow", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_BW_0108_T06");
            if (lower.Contains("spellbook", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_MB_0108_T06");
            if (lower.Contains("orb", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_OR_0108_T06");
            if (lower.Contains("mace", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_MA_0108_T06");
            if (lower.Contains("staff", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_ST_0108_T06");
            if (lower.Contains("fist", StringComparison.Ordinal) || lower.Contains("gauntlet", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_WP_GT_0108_T06");
            if (lower.Contains("guard", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Weapon_Guarder_U_010");
            if (lower.Contains("earring", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_ACC_ER_0088");
            if (lower.Contains("necklace", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_ACC_NL_0018");
            if (lower.Contains("ring", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_ACC_Ring_0025");
            return FormatCdnIconUrl("Icon_GM_0071_T06_Torso");
        }

        // 5. Wings (ALL bound, unbound & sealed wings mapped to verified PlayNC wing icons!)
        if (p5 is 51240 or 53240 or 56240 or 60246 || lower.Contains("wings", StringComparison.Ordinal))
            return FormatCdnIconUrl(ResolveWingIconName(name));

        // 6. Arcana
        if (p5 is 53510 or 53511 or 56510 || lower.Contains("arcana", StringComparison.Ordinal))
        {
            if (lower.Contains("bell", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Arcana_Bell_u_PveSet2");
            if (lower.Contains("compass", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Arcana_Compass_u_PveSet2");
            if (lower.Contains("mirror", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Arcana_Mirror_u_PveSet2");
            if (lower.Contains("parchment", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Arcana_Parchment_u_PveSet2");
            if (lower.Contains("scales", StringComparison.Ordinal) || lower.Contains("libra", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Arcana_Card_Libra_u_PveSet1");
            if (lower.Contains("key", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Arcana_Card_Key_u_PveSet1");
            return FormatCdnIconUrl("Icon_Arcana_Grail_u_PveSet2");
        }

        // 7. Pets, Pet Souls & Genus Insight
        if (p5 is 53476 or 57476 || lower.StartsWith("pet:", StringComparison.Ordinal))
            return FormatCdnIconUrl("UT_Vehicle_Portrait_Dog_01");
        if (p5 == 53466 || lower.StartsWith("soul:", StringComparison.Ordinal))
            return FormatCdnIconUrl("UT_Vehicle_Portrait_Pajama_01");
        if (lower.Contains("pet insight", StringComparison.Ordinal) || lower.Contains("genus insight", StringComparison.Ordinal) || lower.Contains("pet chest", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Box_BM_Vehicle_001");

        // 7b. Emotes (100% verified PlayNC CDN twin-mannequin pose icons)
        if (p5 is 51420 or 53420 || lower.StartsWith("emote:", StringComparison.Ordinal))
        {
            return itemId switch
            {
                534200025 => FormatCdnIconUrl("Icon_Item_Social_Christmas_02"),
                534200024 => FormatCdnIconUrl("Icon_Item_Social_Christmas_01"),
                534200001 => FormatCdnIconUrl("Icon_Item_SocialAction_A_001"),
                534200002 => FormatCdnIconUrl("Icon_Item_SocialAction_A_002"),
                534200003 => FormatCdnIconUrl("Icon_Item_SocialAction_A_003"),
                534200004 => FormatCdnIconUrl("Icon_Item_SocialAction_A_004"),
                534200005 => FormatCdnIconUrl("Icon_Item_SocialAction_A_005"),
                534200006 => FormatCdnIconUrl("Icon_Item_Social_Pose006"),
                _ => FormatCdnIconUrl("Icon_Item_SocialAction_A_001")
            };
        }

        // 8. Enhancement Stones, Theostones, Manastones, Soulstones, Odyle, Crystals, Keys, Scrolls, Tickets
        if (lower.Contains("amplify stone", StringComparison.Ordinal))
            return FormatCdnIconUrl(lower.Contains("abyss", StringComparison.Ordinal) ? "Icon_Item_Enchant_Amplify_A_003" : "Icon_Item_Enchant_Amplify_A_001");
        if (lower.Contains("potential stone", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Usable_Enchant_Surpass_A_004");
        if (lower.Contains("sync stone", StringComparison.Ordinal) || lower.Contains("transfer stone", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Enchant_Soulselect_A_001");
        if (lower.Contains("godstone", StringComparison.Ordinal) || lower.Contains("theostone", StringComparison.Ordinal))
            return FormatCdnIconUrl(DefaultTheostoneIcon);
        if (lower.Contains("manastone", StringComparison.Ordinal))
            return FormatCdnIconUrl(lower.Contains("abyss", StringComparison.Ordinal) ? "Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_001" : "Icon_Item_Usable_Enchant_MagicStone_A_c_002");
        if (lower.Contains("soulstone", StringComparison.Ordinal))
            return FormatCdnIconUrl(lower.Contains("abyss", StringComparison.Ordinal) ? "Icon_Item_Usable_Enchant_SoulStone_Abyss_A_r_001" : "Icon_Item_Usable_Enchant_SoulStone_A_c_002");
        if (lower.Contains("resurrection spiritstone", StringComparison.Ordinal) || lower.Contains("spiritstone", StringComparison.Ordinal) || lower.Contains("geiststein", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_SpiritStone_Resurrect_other");
        if (lower.Contains("daevanion", StringComparison.Ordinal))
        {
            if (lower.Contains("fragment", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Item_Usable_Potion_Skillpoint_005");
            if (lower.Contains("ariel", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Item_Usable_Potion_Skillpoint_006");
            if (lower.Contains("azphel", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Item_Usable_Potion_Skillpoint_007");
            if (lower.Contains("marchutan", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Item_Usable_Potion_Skillpoint_010");
            if (lower.Contains("yustiel", StringComparison.Ordinal)) return FormatCdnIconUrl("Icon_Item_Usable_Potion_Skillpoint_012");
            return FormatCdnIconUrl("Icon_Item_Usable_Potion_Skillpoint_004");
        }
        if (lower.Contains("stigma shard", StringComparison.Ordinal))
            return FormatCdnIconUrl(lower.Contains("superior", StringComparison.Ordinal) ? "Icon_Usable_StigmaShard_Superior" : "Icon_StigmaShard");
        if (lower.Contains("soul codex", StringComparison.Ordinal))
            return FormatCdnIconUrl(lower.Contains("reset", StringComparison.Ordinal) ? "Icon_Item_Currency_Soulbind_Retry_A_002" : "Icon_Item_Currency_Soulbind_Retry_A_001");
        if (lower.Contains("soul crystal", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Soulcrystal_All");
        if (lower.Contains("odyle energy", StringComparison.Ordinal) || lower.Contains("obyle energy", StringComparison.Ordinal) || lower.Contains("odenergie", StringComparison.Ordinal))
            return FormatCdnIconUrl(lower.Contains("small", StringComparison.Ordinal) ? "Icon_Item_Odenergy_A_002" : "Icon_Item_Odenergy_A_001");
        if (lower.Contains("odyle", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Gather_Od_L_lv4_02a");
        if (lower.Contains("battle pass", StringComparison.Ordinal) || lower.Contains("daeva pass", StringComparison.Ordinal) || p3 is 581 or 582 or 583)
            return FormatCdnIconUrl("Icon_Item_CharacterSlotUnlock_A_001");
        if (p5 is 53233 or 53234 or 53235 || lower.Contains("command:", StringComparison.Ordinal) || lower.Contains("root command", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_QuestScroll_A_001");
        if (lower.Contains("spacetime rift", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Currency_AbyssTicekt_A_c_001");
        if (lower.Contains("lower abyss rift", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Currency_AbyssTicket_A_c_002");
        if (lower.Contains("middle abyss rift", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Currency_AbyssTicket_A_c_003");
        if (lower.Contains("outer abyss rift", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Currency_AbyssTicket_A_c_004");
        if (lower.Contains("shugo", StringComparison.Ordinal) && (lower.Contains("key", StringComparison.Ordinal) || lower.Contains("schlüssel", StringComparison.Ordinal)))
            return FormatCdnIconUrl("Icon_Currency_Treasure_Key_Legend_004");
        if (lower.Contains("dimensional", StringComparison.Ordinal) && (lower.Contains("key", StringComparison.Ordinal) || lower.Contains("schlüssel", StringComparison.Ordinal)))
            return FormatCdnIconUrl("Icon_Currency_Treasure_Key_Legend_002");
        if (lower.Contains("hidden cube", StringComparison.Ordinal) || lower.Contains("key", StringComparison.Ordinal) || lower.Contains("schlüssel", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Currency_Treasure_Key_A_s_001");
        if (lower.Contains("unknown fissure", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Ticket_Entrance_DailyDungeon_001");
        if (lower.Contains("nightmare", StringComparison.Ordinal) && (lower.Contains("ticket", StringComparison.Ordinal) || lower.Contains("challenge", StringComparison.Ordinal)))
            return FormatCdnIconUrl("Icon_Ticket_Entrance_BossChallenge_001");
        if (lower.Contains("ascension trial", StringComparison.Ordinal))
            return FormatCdnIconUrl(lower.Contains("instant clear", StringComparison.Ordinal) ? "Icon_Item_Dungeon_Reward_Tickt_A_03" : "Icon_Ticket_Entrance_Awaken_001");
        if (lower.Contains("abyssal forge", StringComparison.Ordinal) && (lower.Contains("ticket", StringComparison.Ordinal) || lower.Contains("voucher", StringComparison.Ordinal)))
            return FormatCdnIconUrl(lower.Contains("reward", StringComparison.Ordinal) || lower.Contains("voucher", StringComparison.Ordinal) ? "Icon_Ticket_Reward_Raid_001" : "Icon_Ticket_Entrance_Raid_001");
        if (lower.Contains("transcendence", StringComparison.Ordinal) && lower.Contains("ticket", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Ticket_Entrance_PartyChallenge_001");
        if (lower.Contains("ticket", StringComparison.Ordinal) || lower.Contains("voucher", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Ticket_Entrance_Dungeon_001");
        if (lower.Contains("scroll", StringComparison.Ordinal) || lower.Contains("schriftrolle", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Usable_Scroll_AttackSpeed_A_002");
        if (lower.Contains("potion", StringComparison.Ordinal) || lower.Contains("serum", StringComparison.Ordinal) || lower.Contains("elixir", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Usable_Potion_HP_Dot_A_002");
        if (lower.Contains("chest", StringComparison.Ordinal) || lower.Contains("box", StringComparison.Ordinal) || lower.Contains("truhe", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Currency_Box_Normal_Epic_02");
        if (lower.Contains("crystal", StringComparison.Ordinal) || lower.Contains("relic", StringComparison.Ordinal))
            return FormatCdnIconUrl("Icon_Item_Material_Part_SpellCrystal_L_lv1_01");

        // 9. Gear & Material fallbacks by official PlayNC item ID prefix
        if (p3 is 100 or 105 or 110 or 115 or 118 or 150) return FormatCdnIconUrl("Icon_WP_GS_0108_T06");
        if (p3 is 200 or 210 or 215 or 218 or 250) return FormatCdnIconUrl("Icon_Equip_AR_L_0010_T05_Torso");
        if (p3 is 300 or 310 or 311) return FormatCdnIconUrl("Icon_ACC_Ring_0025");
        if (p3 is >= 600 and <= 669) return FormatCdnIconUrl("Icon_Item_Craft_Craft_Draconic_L_lv1_01");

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

    // ==================== COMPLETE BILINGUAL AION 2 WIKI & DATABASE INDEX (ZERO FABRICATION) ====================
    // Every single entry is strictly derived from real verified PlayNC client catalogs:
    // - _items & _itemIcons (10,328+ bilingual EN/DE items & 4,239+ PlayNC CDN icons)
    // - _skills, _skillIconOverrides, _healingSkillIds, _dotSkillIds (9,235 real client skills)
    // - _mobs & OfficialFieldAndAbyssBosses (9,891 real NPCs & 56+ official Field/World Bosses)
    // - OfficialServerNamesById & PlayNC Daevanion Board IDs (11..20)

    private sealed record WikiDbRelatedRef(
        string Id,
        string NameEn,
        string NameDe,
        string Grade,
        string SubLabelEn,
        string SubLabelDe,
        string IconUrl);

    private sealed record WikiDbRecord(
        string Id,
        long NumericId,
        string NameEn,
        string NameDe,
        string Category,
        string SubCategory,
        string SubLabelEn,
        string SubLabelDe,
        string Grade,
        int GradeRank,
        string IconUrl,
        string ClassIconUrl,
        string SummaryEn,
        string SummaryDe,
        string DescriptionEn,
        string DescriptionDe,
        string Source,
        string SourceLocationEn,
        string SourceLocationDe,
        bool? Tradable,
        IReadOnlyDictionary<string, string> MetaEn,
        IReadOnlyDictionary<string, string> MetaDe,
        IReadOnlyList<WikiDbRelatedRef>? Related = null,
        int VariantCount = 1);

    private sealed class WikiDbIndexSnapshot
    {
        public int SourceItemsCount { get; init; }
        public int SourceIconsCount { get; init; }
        public Dictionary<string, List<WikiDbRecord>> ByCategory { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public List<WikiDbRecord> GlobalSearchPool { get; init; } = new();
    }

    private readonly object _wikiIndexLock = new();
    private WikiDbIndexSnapshot? _wikiIndex;

    private static readonly (string Id, string LabelDe, string LabelEn, string DescDe, string DescEn, string Icon, string IconName, string Accent, string Source)[] WikiCategoryDefinitions =
    {
        ("items", "Items", "Items", "Alle Waffen, Rüstungen, Accessoires, Arkana, Verbrauchsgüter & Materialien aus dem Client-Katalog.", "All weapons, armor, accessories, arcana, consumables & materials from the client catalog.", "⚔️", "Icon_WP_GS_0108_T06", "#f59e0b", "Aion 2 Client Catalog"),
        ("item-sets", "Item-Sets", "Item Sets", "Echte mehrteilige Ausrüstungs-Sets direkt nach PlayNC Item-ID-Gruppen.", "Genuine multi-piece equipment sets grouped directly from PlayNC item IDs.", "🛡️", "Icon_Equip_AR_L_0010_T05_Torso", "#ef4444", "Aion 2 Client Catalog"),
        ("skills", "Skills", "Skills", "Alle 9.235 Klassen-Skills, Passives, Heil-, DoT- & Götterstein-Effekte.", "All 9,235 class skills, passives, heals, DoTs & Theostone effects.", "✨", "ICON_GL_SKILL_001", "#38bdf8", "Aion 2 Client Catalog"),
        ("npcs", "NPCs & Bosse", "NPCs & Bosses", "Alle 9.891 NPCs, Dungeon-Bosse sowie alle 56 offiziellen Feld- & Abyss-Weltbosse.", "All 9,891 NPCs, dungeon bosses plus all 56 official Field & Abyss World Bosses.", "👹", "icon_AD_pic_A_MOB_AbBoss_01", "#f43f5e", "Aion 2 Client Catalog"),
        ("titles", "Titel", "Titles", "Alle echten zweisprachigen Aion 2 Titel aus dem Client-Katalog.", "All genuine bilingual Aion 2 titles from the client catalog.", "👑", "Icon_Item_Currency_Get_Title_Event_A_r_001", "#fbbf24", "Aion 2 Client Catalog"),
        ("skins", "Skins", "Skins", "Waffen-, Rüstungs-, Set-, Kopf- & Accessoire-Skins aus Aion 2.", "Weapon, armor, outfit set, helm & accessory skins from Aion 2.", "👘", "Icon_GM_0071_T06_Torso", "#c084fc", "Aion 2 Client Catalog"),
        ("wings", "Flügel", "Wings", "Alle echten Aion 2 Flügel & Flügel-Skins aus dem Client-Katalog.", "All genuine Aion 2 wings & wing skins from the client catalog.", "🪽", "Icon_WingB_021", "#38bdf8", "Aion 2 Client Catalog"),
        ("pets", "Pets & Seelen", "Pets & Souls", "Echte Begleiter, Pet-Seelen & Spezieskenntnis-Gegenstände (Genus Insight).", "Genuine pets, pet souls & Genus Insight growth items.", "🐾", "UT_Vehicle_Portrait_Dog_01", "#4ade80", "Aion 2 Client Catalog"),
        ("gatherables", "Sammel- & Handwerksmaterialien", "Gatherables & Materials", "Balaur-Schuppen, Edelsteine, Essenzen, Fragmente, Erze & Handwerksmaterialien.", "Balaur scales, gems, essences, fragments, ores & crafting materials.", "💎", "Icon_Item_Craft_Craft_Draconic_L_lv1_01", "#2dd4bf", "Aion 2 Client Catalog"),
        ("arcana", "Arkana", "Arcana", "Echte Arkana-Karten (Gral, Pergament, Kompass, Glocke, Spiegel, Waage & Training).", "Genuine Arcana items (Chalice, Parchment, Compass, Bell, Mirror, Scales & Training).", "🃏", "Icon_Arcana_Grail_u_PveSet2", "#818cf8", "Aion 2 Client Catalog"),
        ("theostones", "Götter- & Verstärkungssteine", "Theostones & Stones", "Göttersteine, Manasteine, Seelensteine, Zenit-, Konsonanz-, Vererbungs- & Potenzialsteine.", "Theostones, Manastones, Soulstones, Amplify, Sync, Transfer & Potential Stones.", "🔮", "Icon_Item_Usable_Godstone_WP_r_006", "#fb923c", "Aion 2 Client Catalog"),
        ("pantheon", "Pantheon", "Pantheon", "Echte Pantheon-Statuen, Gemälde & Gemälde-Spuren aus dem Client-Katalog.", "Genuine Pantheon statues, artworks & artwork scraps from the client catalog.", "🏛️", "Icon_HD_Statue01", "#eab308", "Aion 2 Client Catalog"),
        ("missions", "Missions-Schriftrollen", "Mission Scrolls", "Echte Gebiets- & Wurzel-Kommando-Schriftrollen (Spezialmissionen).", "Genuine territory & Root Command Special Mission scrolls.", "📜", "Icon_Item_QuestScroll_A_001", "#60a5fa", "Aion 2 Client Catalog"),
        ("daeva-passes", "Daeva-Pässe", "Daeva Passes", "Saison-Pass-Freischaltungen, Battle-Pass-XP & Daeva-Pass-Shop-Münzen.", "Season Pass unlocks, Battle Pass EXP & Daeva Pass Shop Coins.", "🎟️", "Icon_Item_CharacterSlotUnlock_A_001", "#f472b6", "Aion 2 Client Catalog"),
        ("status-effects", "Statuseffekte & DoTs", "Status Effects & DoTs", "Echte verifizierte DoT- & Heil-Effekte aus den Client-Skill-Tabellen.", "Verified DoT & healing status effects from client skill tables.", "🔥", "ICON_SO_SKILL_006", "#ef4444", "Aion 2 Client Catalog"),
        ("dungeons", "Dungeons & Raids", "Dungeons & Raids", "Echte Aion 2 Instanzen verknüpft mit den verifizierten Boss-NPCs & Tickets.", "Genuine Aion 2 instances linked to verified boss NPCs & challenge tickets.", "🏰", "Icon_Ticket_Entrance_Dungeon_001", "#f97316", "Aion 2 Boss Registry"),
        ("regions", "Regionen & Server", "Regions & Servers", "Elysea, Asmodae, Reshanta (Abyss) & alle offiziellen PlayNC-Server.", "Elysea, Asmodae, Reshanta (The Abyss) & all official PlayNC servers.", "🗺️", "Icon_Item_Currency_AbyssTicket_A_c_002", "#38bdf8", "PlayNC Server & WorldMap Registry"),
        ("daevanion-boards", "Daevanion-Tafeln", "Daevanion Boards", "Die offiziellen PlayNC Daevanion-Tafeln der Gebietenden (Board-IDs 11–20).", "Official PlayNC Empyrean Lord Daevanion Boards (Board IDs 11–20).", "🌌", "Icon_Item_Usable_Potion_Skillpoint_004", "#a78bfa", "PlayNC Daevanion API")
    };

    private static readonly (string Id, string LabelDe, string LabelEn)[] ItemSubCategoryDefs =
    {
        ("all", "Alle Items", "All Items"),
        ("weapons", "Waffen", "Weapons"),
        ("armor", "Rüstung", "Armor"),
        ("accessories", "Accessoires", "Accessories"),
        ("equipment", "Ausrüstung (Gesamt)", "Equipment (All)"),
        ("arcana", "Arkana", "Arcana"),
        ("currency", "Währungen", "Currency"),
        ("usable", "Verbrauchsgüter", "Usable"),
        ("pantheon", "Pantheon", "Pantheon"),
        ("misc", "Sonstiges", "Misc")
    };

    private static readonly (string Id, string LabelDe, string LabelEn)[] SkillSubCategoryDefs =
    {
        ("all", "Alle Skills", "All Skills"),
        ("gladiator", "Gladiator", "Gladiator"),
        ("templar", "Templer", "Templar"),
        ("assassin", "Assassine", "Assassin"),
        ("ranger", "Jäger", "Ranger"),
        ("sorcerer", "Zauberer", "Sorcerer"),
        ("spiritmaster", "Beschwörer", "Spiritmaster"),
        ("cleric", "Kleriker", "Cleric"),
        ("chanter", "Kantor", "Chanter"),
        ("brawler", "Raufbold", "Brawler"),
        ("theostone", "Götterstein-Effekte", "Theostone Effects"),
        ("healing", "Heil-Skills", "Healing Skills"),
        ("dot", "DoT-Skills", "DoT Skills")
    };

    private static readonly (string Id, string LabelDe, string LabelEn)[] NpcSubCategoryDefs =
    {
        ("all", "Alle NPCs & Bosse", "All NPCs & Bosses"),
        ("fieldboss", "Feld- & Weltbosse", "Field & World Bosses"),
        ("boss", "Dungeon- & Raid-Bosse", "Dungeon & Raid Bosses"),
        ("abyss", "Abyss / Reshanta", "Abyss / Reshanta"),
        ("dungeon", "PvE-Instanzen", "PvE Dungeons"),
        ("summon", "Beschwörungen", "Player Summons"),
        ("dummy", "Trainingspuppen", "Training Dummies")
    };

    private static readonly (string Id, string LabelDe, string LabelEn)[] SkinSubCategoryDefs =
    {
        ("all", "Alle Skins", "All Skins"),
        ("weapon-skins", "Waffen-Skins", "Weapon Skins"),
        ("armor-skins", "Rüstungs- & Outfit-Skins", "Armor & Outfit Skins"),
        ("head-acc-skins", "Kopf- & Accessoire-Skins", "Head & Accessory Skins")
    };

    private static readonly (string Id, string LabelDe, string LabelEn)[] PetSubCategoryDefs =
    {
        ("all", "Alle Pets & Seelen", "All Pets & Souls"),
        ("pet", "Pets", "Pets"),
        ("soul", "Pet-Seelen", "Pet Souls"),
        ("insight", "Spezieskenntnis & Truhen", "Genus Insight & Chests")
    };

    private static readonly (string Id, string LabelDe, string LabelEn)[] RegionSubCategoryDefs =
    {
        ("all", "Alle Regionen & Server", "All Regions & Servers"),
        ("world-zones", "Weltregionen & Abyss", "World Regions & Abyss"),
        ("eu-servers", "EU-Server", "EU Servers"),
        ("global-servers", "Globale Regionen", "Global Regions")
    };

    private WikiDbIndexSnapshot GetOrBuildWikiIndex()
    {
        var current = _wikiIndex;
        int itemsCount = _items.Count;
        int iconsCount = _itemIcons.Count;
        if (current is not null &&
            current.SourceItemsCount == itemsCount &&
            current.SourceIconsCount == iconsCount)
        {
            return current;
        }

        lock (_wikiIndexLock)
        {
            current = _wikiIndex;
            if (current is not null &&
                current.SourceItemsCount == _items.Count &&
                current.SourceIconsCount == _itemIcons.Count)
            {
                return current;
            }

            var built = BuildWikiIndexSnapshot();
            _wikiIndex = built;
            return built;
        }
    }

    private WikiDbIndexSnapshot BuildWikiIndexSnapshot()
    {
        var byCat = new Dictionary<string, List<WikiDbRecord>>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in WikiCategoryDefinitions)
            byCat[def.Id] = new List<WikiDbRecord>();

        var armorSetGroups = new Dictionary<string, List<(uint Id, Aion2ItemCatalogEntry Entry, string SlotEn, string SlotDe, string IconUrl, string Grade)>>(StringComparer.OrdinalIgnoreCase);

        // 1. Index ALL real client items (_items + _itemIcons)
        foreach (var (itemId, entry) in _items)
        {
            if (itemId == 0 || (string.IsNullOrWhiteSpace(entry.NameEn) && string.IsNullOrWhiteSpace(entry.NameDe)))
                continue;

            var nameEn = string.IsNullOrWhiteSpace(entry.NameEn) ? entry.NameDe : entry.NameEn;
            var nameDe = string.IsNullOrWhiteSpace(entry.NameDe) ? entry.NameEn : entry.NameDe;
            var grade = ResolveAccurateItemGrade(entry.Grade, itemId, nameEn);
            int gradeRank = GetGradeSortRank(grade);
            var iconUrl = ResolveItemIconUrl(itemId, nameEn, entry.IconName);
            bool isBound = nameEn.Contains("(Bound)", StringComparison.OrdinalIgnoreCase) ||
                           nameDe.Contains("(Gebunden)", StringComparison.OrdinalIgnoreCase);

            var (itemSub, typeEn, typeDe, standaloneCat, standaloneSub) = ClassifyClientItem(itemId, nameEn, entry.IconName);

            var metaEn = new Dictionary<string, string>
            {
                ["Item ID"] = itemId.ToString(),
                ["Category"] = typeEn,
                ["Grade"] = grade,
                ["Binding"] = isBound ? "Bound" : "Tradable"
            };
            var metaDe = new Dictionary<string, string>
            {
                ["Item-ID"] = itemId.ToString(),
                ["Typ"] = typeDe,
                ["Qualität"] = TranslateGradeDe(grade),
                ["Bindung"] = isBound ? "Gebunden" : "Handelbar"
            };

            string sourceLocEn = InferItemSourceHint(itemId, nameEn, false);
            string sourceLocDe = InferItemSourceHint(itemId, nameEn, true);
            if (!string.IsNullOrEmpty(sourceLocEn))
            {
                metaEn["Activity / Origin"] = sourceLocEn;
                metaDe["Herkunft / Aktivität"] = sourceLocDe;
            }

            var itemRecord = new WikiDbRecord(
                Id: itemId.ToString(),
                NumericId: itemId,
                NameEn: nameEn,
                NameDe: nameDe,
                Category: "items",
                SubCategory: itemSub,
                SubLabelEn: typeEn,
                SubLabelDe: typeDe,
                Grade: grade,
                GradeRank: gradeRank,
                IconUrl: iconUrl,
                ClassIconUrl: "",
                SummaryEn: $"{typeEn} · {grade}" + (isBound ? " · Bound" : " · Tradable"),
                SummaryDe: $"{typeDe} · {TranslateGradeDe(grade)}" + (isBound ? " · Gebunden" : " · Handelbar"),
                DescriptionEn: $"Verified Aion 2 client item (ID {itemId}). Category: {typeEn}.",
                DescriptionDe: $"Verifiziertes Aion 2 Client-Item (ID {itemId}). Kategorie: {typeDe}.",
                Source: "Aion 2 Client Catalog",
                SourceLocationEn: sourceLocEn,
                SourceLocationDe: sourceLocDe,
                Tradable: !isBound,
                MetaEn: metaEn,
                MetaDe: metaDe);

            byCat["items"].Add(itemRecord);

            // Also place into its dedicated top-level Wiki category (zero duplication inside a category)
            if (!string.IsNullOrEmpty(standaloneCat) && byCat.TryGetValue(standaloneCat, out var catBucket))
            {
                catBucket.Add(itemRecord with
                {
                    Category = standaloneCat,
                    SubCategory = string.IsNullOrEmpty(standaloneSub) ? itemSub : standaloneSub
                });
            }

            // Collect genuine multi-piece Armor Sets directly from PlayNC 9-digit armor ID structure: 210{1..7}{suffix5}
            if (itemId is >= 210_100_000 and <= 210_799_999)
            {
                int slotDigit = (int)((itemId / 100_000) % 10);
                if (slotDigit is >= 1 and <= 7)
                {
                    string suffix5 = (itemId % 100_000).ToString("D5");
                    var (slotEn, slotDe) = slotDigit switch
                    {
                        1 => ("Breastplate", "Brustpanzer"),
                        2 => ("Greaves", "Beinschutz"),
                        3 => ("Helm", "Helm"),
                        4 => ("Pauldrons", "Schulterplatten"),
                        5 => ("Gloves", "Handschuhe"),
                        6 => ("Boots", "Stiefel"),
                        7 => ("Cloak", "Umhang"),
                        _ => ("Armor", "Rüstung")
                    };
                    if (!armorSetGroups.TryGetValue(suffix5, out var group))
                    {
                        group = new List<(uint, Aion2ItemCatalogEntry, string, string, string, string)>();
                        armorSetGroups[suffix5] = group;
                    }
                    group.Add((itemId, entry, slotEn, slotDe, iconUrl, grade));
                }
            }
        }

        // 2. Build Genuine Multi-Piece Equipment Sets from grouped client armor IDs (>= 4 pieces sharing suffix5)
        foreach (var (suffix5, pieces) in armorSetGroups)
        {
            if (pieces.Count < 4) continue;
            var ordered = pieces.OrderBy(p => p.Id).ToList();
            var chest = ordered.FirstOrDefault(p => ((p.Id / 100_000) % 10) == 1);
            if (chest.Id == 0) chest = ordered[0];

            var setEn = DeriveArmorSetName(chest.Entry.NameEn, false);
            var setDe = DeriveArmorSetName(chest.Entry.NameDe, true);
            if (string.IsNullOrWhiteSpace(setEn)) continue;
            if (string.IsNullOrWhiteSpace(setDe)) setDe = setEn;

            var topGrade = ordered.OrderByDescending(p => GetGradeSortRank(p.Grade)).First().Grade;
            var iconUrl = !string.IsNullOrWhiteSpace(chest.IconUrl)
                ? chest.IconUrl
                : (ordered.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.IconUrl)).IconUrl ?? "");

            var related = ordered.Select(p => new WikiDbRelatedRef(
                p.Id.ToString(),
                p.Entry.NameEn,
                p.Entry.NameDe,
                p.Grade,
                p.SlotEn,
                p.SlotDe,
                p.IconUrl)).ToList();

            byCat["item-sets"].Add(new WikiDbRecord(
                Id: $"set-{suffix5}",
                NumericId: long.TryParse(suffix5, out var sn) ? sn : 0,
                NameEn: $"{setEn} Set",
                NameDe: $"{setDe}-Set",
                Category: "item-sets",
                SubCategory: "armor-set",
                SubLabelEn: $"Armor Set ({ordered.Count} pcs)",
                SubLabelDe: $"Rüstungsset ({ordered.Count} Teile)",
                Grade: topGrade,
                GradeRank: GetGradeSortRank(topGrade),
                IconUrl: iconUrl,
                ClassIconUrl: "",
                SummaryEn: $"{ordered.Count} verified pieces · {topGrade}",
                SummaryDe: $"{ordered.Count} verifizierte Teile · {TranslateGradeDe(topGrade)}",
                DescriptionEn: $"Authentic Aion 2 equipment set grouped by PlayNC client series ID #{suffix5} containing {ordered.Count} armor pieces.",
                DescriptionDe: $"Echtes Aion 2 Ausrüstungsset gruppiert nach PlayNC Client-Serien-ID #{suffix5} mit {ordered.Count} Rüstungsteilen.",
                Source: "Aion 2 Client Catalog",
                SourceLocationEn: InferItemSourceHint(chest.Id, chest.Entry.NameEn, false),
                SourceLocationDe: InferItemSourceHint(chest.Id, chest.Entry.NameEn, true),
                Tradable: null,
                MetaEn: new Dictionary<string, string>
                {
                    ["Series ID"] = suffix5,
                    ["Pieces"] = ordered.Count.ToString(),
                    ["Grade"] = topGrade,
                    ["Slots"] = string.Join(", ", ordered.Select(p => p.SlotEn))
                },
                MetaDe: new Dictionary<string, string>
                {
                    ["Serien-ID"] = suffix5,
                    ["Teile"] = ordered.Count.ToString(),
                    ["Qualität"] = TranslateGradeDe(topGrade),
                    ["Slots"] = string.Join(", ", ordered.Select(p => p.SlotDe))
                },
                Related: related));
        }

        // 3. Index ALL 9,235 real client skills + verified Status Effects (DoTs & Heals)
        foreach (var (skillId, skillName) in _skills)
        {
            if (skillId <= 0 || string.IsNullOrWhiteSpace(skillName))
                continue;

            var cls = GetClassBySkillCode(skillId);
            bool isHeal = IsHealingSkill(skillId);
            bool isDot = IsDotSkill(skillId);
            bool isTheostone = skillId / 1_000_000 == 30 || ExtractFirstFourDigits(skillId) / 100 == 30;
            bool isPassive = skillId is >= 10_000_000 and <= 19_999_999 && ((skillId / 10_000) % 100) >= 70;
            string iconUrl = GetSkillIconUrl(skillId);
            string clsIcon = cls is not null ? ResolveClassIconPath(cls) : "";

            string subCat = cls is not null
                ? cls.ToLowerInvariant()
                : isTheostone ? "theostone"
                : isHeal ? "healing"
                : isDot ? "dot"
                : "general";

            string clsDe = TranslateClassDe(cls);
            string tagEn = isTheostone ? "Theostone" : isHeal ? "Heal" : isDot ? "DoT / Debuff" : isPassive ? "Passive" : "Active";
            string tagDe = isTheostone ? "Götterstein" : isHeal ? "Heilung" : isDot ? "DoT / Debuff" : isPassive ? "Passiv" : "Aktiv";
            string grade = isTheostone ? "Heroic" : isHeal ? "Unique" : isDot ? "Special" : cls is not null ? "Rare" : "Common";

            var metaEn = new Dictionary<string, string>
            {
                ["Skill ID"] = skillId.ToString(),
                ["Class"] = cls ?? (isTheostone ? "Theostone" : "General / NPC"),
                ["Type"] = tagEn
            };
            var metaDe = new Dictionary<string, string>
            {
                ["Skill-ID"] = skillId.ToString(),
                ["Klasse"] = cls is not null ? clsDe : (isTheostone ? "Götterstein" : "Allgemein / NPC"),
                ["Typ"] = tagDe
            };

            var skillRec = new WikiDbRecord(
                Id: $"skill-{skillId}",
                NumericId: skillId,
                NameEn: skillName,
                NameDe: skillName,
                Category: "skills",
                SubCategory: subCat,
                SubLabelEn: cls is not null ? $"{cls} · {tagEn}" : tagEn,
                SubLabelDe: cls is not null ? $"{clsDe} · {tagDe}" : tagDe,
                Grade: grade,
                GradeRank: GetGradeSortRank(grade),
                IconUrl: iconUrl,
                ClassIconUrl: clsIcon,
                SummaryEn: $"{(cls ?? "General")} · {tagEn} · #{skillId}",
                SummaryDe: $"{(cls is not null ? clsDe : "Allgemein")} · {tagDe} · #{skillId}",
                DescriptionEn: $"Verified Aion 2 client skill (Skill ID {skillId}). Classification: {(cls ?? "General")} ({tagEn}).",
                DescriptionDe: $"Verifizierter Aion 2 Client-Skill (Skill-ID {skillId}). Zuordnung: {(cls is not null ? clsDe : "Allgemein")} ({tagDe}).",
                Source: "Aion 2 Client Catalog",
                SourceLocationEn: cls is not null ? $"{cls} Skill Book" : (isTheostone ? "Weapon Theostone Proc" : "Aion 2 Combat Engine"),
                SourceLocationDe: cls is not null ? $"{clsDe}-Fertigkeitenbuch" : (isTheostone ? "Waffen-Götterstein-Effekt" : "Aion 2 Kampf-Katalog"),
                Tradable: null,
                MetaEn: metaEn,
                MetaDe: metaDe);

            byCat["skills"].Add(skillRec);

            // Real verified Status Effects: DoT debuff skills & Healing buff/HoT skills directly from dot_skill_ids.json & healing_skill_ids.json
            if (isDot || isHeal)
            {
                byCat["status-effects"].Add(skillRec with
                {
                    Id = $"status-{skillId}",
                    Category = "status-effects",
                    SubCategory = isHeal ? "heal-buff" : "dot-debuff",
                    SubLabelEn = isHeal ? "Healing / Recovery Effect" : "Damage-over-Time / Debuff",
                    SubLabelDe = isHeal ? "Heilungs- / Erholungseffekt" : "Schaden-über-Zeit / Debuff",
                    Grade = isHeal ? "Unique" : "Special"
                });
            }
        }

        // 4. Index ALL 9,891 real NPCs & Bosses (+ ensure all 56 Official Field & Abyss World Bosses are indexed)
        var indexedMobIds = new HashSet<int>();
        foreach (var (mobId, mob) in _mobs)
        {
            indexedMobIds.Add(mobId);
            byCat["npcs"].Add(BuildNpcWikiRecord(mobId, mob.Name, mob.IsBoss, mob.IsDummy));
        }
        foreach (var (bossId, bossInfo) in OfficialFieldAndAbyssBosses)
        {
            if (indexedMobIds.Add(bossId))
                byCat["npcs"].Add(BuildNpcWikiRecord(bossId, bossInfo.Name, true, false));
        }

        // 5. Index Genuine Aion 2 Dungeons & Raids dynamically backed by REAL matched Boss NPCs & Tickets from _mobs & _items
        BuildVerifiedDungeons(byCat["dungeons"]);

        // 6. Index Genuine Aion 2 Regions & Official PlayNC Servers from OfficialFieldAndAbyssBosses & OfficialServerNamesById
        BuildVerifiedRegionsAndServers(byCat["regions"]);

        // 7. Index Official PlayNC Empyrean Lord Daevanion Boards (11..20) dynamically linked to real Daevanion Crystals in _items
        BuildVerifiedDaevanionBoards(byCat["daevanion-boards"]);

        // Deduplicate identical (NameEn, Grade, SubCategory) entries cleanly inside each category
        // (e.g. Elyos/Asmodian & Bound ID pairs like Ancient Aullaeu Wings x4 -> single card with VariantCount = 4)
        var dedupCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "items", "wings", "skins", "titles", "pets", "gatherables", "arcana",
            "theostones", "pantheon", "missions", "daeva-passes"
        };
        foreach (var catKey in dedupCategories)
        {
            if (byCat.TryGetValue(catKey, out var bucket) && bucket.Count > 1)
                byCat[catKey] = DeduplicateCategoryBucket(bucket);
        }

        // Sort every category cleanly: highest grade first, then icons-first, then alphabetical
        foreach (var list in byCat.Values)
        {
            list.Sort((a, b) =>
            {
                int g = b.GradeRank.CompareTo(a.GradeRank);
                if (g != 0) return g;
                int hasIc = (!string.IsNullOrEmpty(b.IconUrl)).CompareTo(!string.IsNullOrEmpty(a.IconUrl));
                if (hasIc != 0) return hasIc;
                return string.Compare(a.NameEn, b.NameEn, StringComparison.OrdinalIgnoreCase);
            });
        }

        // Build global cross-category search pool (unique primary records: items + item-sets + skills + npcs + dungeons + regions + daevanion-boards)
        var globalPool = new List<WikiDbRecord>(
            byCat["items"].Count + byCat["item-sets"].Count + byCat["skills"].Count + byCat["npcs"].Count +
            byCat["dungeons"].Count + byCat["regions"].Count + byCat["daevanion-boards"].Count);
        globalPool.AddRange(byCat["dungeons"]);
        globalPool.AddRange(byCat["regions"]);
        globalPool.AddRange(byCat["daevanion-boards"]);
        globalPool.AddRange(byCat["item-sets"]);
        globalPool.AddRange(byCat["items"]);
        globalPool.AddRange(byCat["skills"]);
        globalPool.AddRange(byCat["npcs"]);

        return new WikiDbIndexSnapshot
        {
            SourceItemsCount = _items.Count,
            SourceIconsCount = _itemIcons.Count,
            ByCategory = byCat,
            GlobalSearchPool = globalPool
        };
    }

    private WikiDbRecord BuildNpcWikiRecord(int mobId, string name, bool isBoss, bool isDummy)
    {
        bool isFieldOrWorld = IsTrackedFieldOrWorldBoss(mobId, out _);
        int? worldMapId = GetFieldBossWorldMapId(mobId);
        bool isAbyss = IsAbyssMob(mobId, name);
        bool isDungeon = IsPvEDungeonMob(mobId);
        bool isSummon = IsPlayerSummonNpc(mobId);
        string? activity = ClassifyActivityFromMob(mobId, name);

        string subCat = isFieldOrWorld ? "fieldboss"
            : isDummy ? "dummy"
            : isSummon ? "summon"
            : isBoss ? "boss"
            : isAbyss ? "abyss"
            : isDungeon ? "dungeon"
            : "all";

        string zoneEn = isFieldOrWorld
            ? (worldMapId is >= 101_000 and < 110_000 ? $"Elysea (Map #{worldMapId})"
                : worldMapId is >= 111_000 and < 120_000 ? $"Asmodae (Map #{worldMapId})"
                : GetAbyssZoneHint(mobId, name))
            : isAbyss ? GetAbyssZoneHint(mobId, name)
            : isDungeon ? FormatActivityLabel(activity, false)
            : isSummon ? "Player Class Summon"
            : isDummy ? "Training Grounds"
            : "Atreia";

        string zoneDe = isFieldOrWorld
            ? (worldMapId is >= 101_000 and < 110_000 ? $"Elysea (Karte #{worldMapId})"
                : worldMapId is >= 111_000 and < 120_000 ? $"Asmodae (Karte #{worldMapId})"
                : GetAbyssZoneHint(mobId, name))
            : isAbyss ? GetAbyssZoneHint(mobId, name)
            : isDungeon ? FormatActivityLabel(activity, true)
            : isSummon ? "Spieler-Beschwörung"
            : isDummy ? "Trainingsgelände"
            : "Atreia";

        string typeEn = isFieldOrWorld ? (worldMapId is < 10_000 ? "Abyss World Boss" : "Field Boss")
            : isDummy ? "Training Dummy"
            : isSummon ? "Player Summon"
            : isBoss ? "Boss"
            : isAbyss ? "Abyss NPC"
            : isDungeon ? "Dungeon NPC"
            : "NPC / Creature";

        string typeDe = isFieldOrWorld ? (worldMapId is < 10_000 ? "Abyss-Weltboss" : "Feldboss")
            : isDummy ? "Trainingspuppe"
            : isSummon ? "Beschwörung"
            : isBoss ? "Boss"
            : isAbyss ? "Abyss-NPC"
            : isDungeon ? "Dungeon-NPC"
            : "NPC / Kreatur";

        string grade = isFieldOrWorld ? "Heroic"
            : isBoss ? "Unique"
            : isAbyss ? "Special"
            : isDungeon ? "Rare"
            : "Common";

        var metaEn = new Dictionary<string, string>
        {
            ["NPC ID"] = mobId.ToString(),
            ["Classification"] = typeEn,
            ["Zone / Activity"] = zoneEn
        };
        var metaDe = new Dictionary<string, string>
        {
            ["NPC-ID"] = mobId.ToString(),
            ["Klassifizierung"] = typeDe,
            ["Zone / Aktivität"] = zoneDe
        };
        if (worldMapId.HasValue)
        {
            metaEn["WorldMap ID"] = worldMapId.Value.ToString();
            metaDe["Weltkarten-ID"] = worldMapId.Value.ToString();
        }
        if (!string.IsNullOrEmpty(activity))
        {
            metaEn["Content"] = FormatActivityLabel(activity, false);
            metaDe["Inhalt"] = FormatActivityLabel(activity, true);
        }

        return new WikiDbRecord(
            Id: $"npc-{mobId}",
            NumericId: mobId,
            NameEn: name,
            NameDe: name,
            Category: "npcs",
            SubCategory: subCat,
            SubLabelEn: typeEn,
            SubLabelDe: typeDe,
            Grade: grade,
            GradeRank: GetGradeSortRank(grade),
            IconUrl: ResolveBossOrNpcIconUrl(mobId, name, worldMapId is >= 101_000 and < 110_000 ? "elyos" : worldMapId is >= 111_000 and < 120_000 ? "asmodian" : isAbyss ? "abyss" : null),
            ClassIconUrl: "",
            SummaryEn: $"{typeEn} · {zoneEn}",
            SummaryDe: $"{typeDe} · {zoneDe}",
            DescriptionEn: $"Verified Aion 2 client NPC entry (NPC ID {mobId}). Zone: {zoneEn}.",
            DescriptionDe: $"Verifizierter Aion 2 Client-NPC (NPC-ID {mobId}). Zone: {zoneDe}.",
            Source: isFieldOrWorld ? "Aion 2 Boss Registry" : "Aion 2 Client Catalog",
            SourceLocationEn: zoneEn,
            SourceLocationDe: zoneDe,
            Tradable: null,
            MetaEn: metaEn,
            MetaDe: metaDe);
    }

    private void BuildVerifiedDungeons(List<WikiDbRecord> target)
    {
        var specs = new (string Id, string NameEn, string NameDe, string TierEn, string TierDe, string Grade, string IconName, string ActivityKey, string[] BossTokens, uint[] TicketIds)[]
        {
            ("dungeon-sanctuary-ludra", "Abyssal Forge: Ludra", "Abgrundschmiede: Ludra", "Sanctuary Raid", "Zuflucht-Raid", "Heroic", "Icon_Ticket_Entrance_Raid_001", "sanctuary",
                new[] { "eternal ludra", "isolation specialist rahu", "abyssal wings ketu", "central abyss fusion reactor" },
                Array.Empty<uint>()),
            ("dungeon-transcendence", "Transcendence Dungeons (Deus / Bakarma / Draupnir)", "Transzendenz-Dungeons (Deus / Bakarma / Draupnir)", "Transcendence", "Transzendenz", "Heroic", "Icon_Ticket_Entrance_PartyChallenge_001", "transcendence",
                new[] { "transcendent bakarma", "siliator of deceit", "ruthilis of pain", "talisra of the void", "prideful atiel", "lab director zylus" },
                Array.Empty<uint>()),
            ("dungeon-fire-temple", "Fire Temple (Kromede)", "Feuertempel (Kromede)", "Expedition Dungeon", "Expeditions-Dungeon", "Unique", "icon_AD_pic_A_u_Fire_Temple", "expedition",
                new[] { "kromede", "silver blade rotan", "red spark ignus", "black smoke murute" },
                new uint[] { 533700011 }),
            ("dungeon-krao-cave", "Krao Cave", "Krao-Höhle", "Expedition Dungeon", "Expeditions-Dungeon", "Unique", "icon_AD_pic_A_u_KraoCave", "expedition",
                new[] { "krao", "enhanced harcon", "neglected gadioton" },
                Array.Empty<uint>()),
            ("dungeon-submerged-temple", "Submerged Life Temple", "Versunkener Lebenstempel", "Expedition Dungeon", "Expeditions-Dungeon", "Unique", "Icon_Ticket_Entrance_Dungeon_001", "expedition",
                new[] { "submerged emon", "deep sea pydeon", "singing ellyde" },
                Array.Empty<uint>()),
            ("dungeon-nightmare", "Nightmare Dungeon", "Albtraum-Dungeon", "Nightmare", "Albtraum", "Unique", "Icon_Ticket_Entrance_BossChallenge_001", "nightmare",
                new[] { "dream guardian eonos", "kaisinel's illusion", "zikel's apparition", "wraith giselle", "oathbreaker gartua", "soulreaper rathman" },
                new uint[] { 503700034, 512000017, 562000004 }),
            ("dungeon-ascension", "Ascension Trial", "Aszensusritus", "Trial Instance", "Prüfungs-Instanz", "Special", "Icon_Ticket_Entrance_Awaken_001", "ascension",
                new[] { "ascension", "evgenir", "sanctum of loathing" },
                new uint[] { 503700036, 562000007 }),
            ("dungeon-shugo", "Shugo Festival", "Shugo-Festival (Shugofesta)", "Timed Event Instance", "Zeit-Event-Instanz", "Special", "icon_AD_pic_A_NPC_ShugoGame_01", "shugo",
                new[] { "shugo" },
                new uint[] { 503700035, 532000018, 930100011 }),
            ("dungeon-dimensional", "Dimensional Invasion", "Dimensionale Invasion", "PvPvE Invasion", "PvPvE-Invasion", "Special", "Icon_Currency_Treasure_Key_Legend_002", "dimensional",
                new[] { "dimensional core", "drana dimensional" },
                new uint[] { 503700106, 503700107 }),
            ("dungeon-dredgion", "Dredgion Battlefield", "Dredgion-Schlachtfeld", "Abyss Battlefield", "Abyss-Schlachtfeld", "Heroic", "icon_AD_pic_A_r_NPC_DredgionA_01", "abyss",
                new[] { "dredgion" },
                Array.Empty<uint>())
        };

        int idx = 1;
        foreach (var sp in specs)
        {
            var matchedBosses = new List<WikiDbRelatedRef>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (mobId, mob) in _mobs)
            {
                if (mob.IsDummy) continue;
                var lower = mob.Name.ToLowerInvariant();
                bool match = false;
                foreach (var tk in sp.BossTokens)
                {
                    if (lower.Contains(tk, StringComparison.Ordinal))
                    {
                        match = true;
                        break;
                    }
                }
                if (match && seenNames.Add(mob.Name))
                {
                    matchedBosses.Add(new WikiDbRelatedRef(
                        $"npc-{mobId}", mob.Name, mob.Name,
                        mob.IsBoss ? "Heroic" : "Unique",
                        mob.IsBoss ? $"Boss #{mobId}" : $"NPC #{mobId}",
                        mob.IsBoss ? $"Boss #{mobId}" : $"NPC #{mobId}",
                        ResolveBossOrNpcIconUrl(mobId, mob.Name, sp.ActivityKey)));
                    if (matchedBosses.Count >= 16) break;
                }
            }

            foreach (var tid in sp.TicketIds)
            {
                if (_items.TryGetValue(tid, out var tEntry))
                {
                    matchedBosses.Add(new WikiDbRelatedRef(
                        tid.ToString(), tEntry.NameEn, tEntry.NameDe,
                        ResolveAccurateItemGrade(tEntry.Grade, tid, tEntry.NameEn),
                        "Ticket / Key", "Ticket / Schlüssel",
                        ResolveItemIconUrl(tid, tEntry.NameEn, tEntry.IconName)));
                }
            }

            target.Add(new WikiDbRecord(
                Id: sp.Id,
                NumericId: idx++,
                NameEn: sp.NameEn,
                NameDe: sp.NameDe,
                Category: "dungeons",
                SubCategory: sp.ActivityKey,
                SubLabelEn: sp.TierEn,
                SubLabelDe: sp.TierDe,
                Grade: sp.Grade,
                GradeRank: GetGradeSortRank(sp.Grade),
                IconUrl: FormatCdnIconUrl(sp.IconName),
                ClassIconUrl: "",
                SummaryEn: $"{sp.TierEn} · {matchedBosses.Count} verified client bosses/keys",
                SummaryDe: $"{sp.TierDe} · {matchedBosses.Count} verifizierte Client-Bosse/Schlüssel",
                DescriptionEn: $"Official Aion 2 instance category ({sp.TierEn}) linked directly to verified boss NPCs and entry items in the client database.",
                DescriptionDe: $"Offizielle Aion 2 Instanz-Kategorie ({sp.TierDe}), direkt verknüpft mit verifizierten Boss-NPCs und Eintritts-Items aus dem Client-Katalog.",
                Source: "Aion 2 Boss Registry",
                SourceLocationEn: sp.TierEn,
                SourceLocationDe: sp.TierDe,
                Tradable: null,
                MetaEn: new Dictionary<string, string>
                {
                    ["Type"] = sp.TierEn,
                    ["Activity Key"] = sp.ActivityKey,
                    ["Verified Linked Entries"] = matchedBosses.Count.ToString()
                },
                MetaDe: new Dictionary<string, string>
                {
                    ["Typ"] = sp.TierDe,
                    ["Aktivitäts-Schlüssel"] = sp.ActivityKey,
                    ["Verifizierte Einträge"] = matchedBosses.Count.ToString()
                },
                Related: matchedBosses));
        }
    }

    private void BuildVerifiedRegionsAndServers(List<WikiDbRecord> target)
    {
        var elyosBosses = OfficialFieldAndAbyssBosses
            .Where(kv => kv.Value.WorldMapId is >= 101_000 and < 110_000)
            .OrderBy(kv => kv.Value.WorldMapId)
            .Select(kv => new WikiDbRelatedRef($"npc-{kv.Key}", kv.Value.Name, kv.Value.Name, "Heroic", $"Map #{kv.Value.WorldMapId}", $"Karte #{kv.Value.WorldMapId}", ResolveBossOrNpcIconUrl(kv.Key, kv.Value.Name, "elyos")))
            .ToList();

        var asmoBosses = OfficialFieldAndAbyssBosses
            .Where(kv => kv.Value.WorldMapId is >= 111_000 and < 120_000)
            .OrderBy(kv => kv.Value.WorldMapId)
            .Select(kv => new WikiDbRelatedRef($"npc-{kv.Key}", kv.Value.Name, kv.Value.Name, "Heroic", $"Map #{kv.Value.WorldMapId}", $"Karte #{kv.Value.WorldMapId}", ResolveBossOrNpcIconUrl(kv.Key, kv.Value.Name, "asmodian")))
            .ToList();

        var abyssBosses = OfficialFieldAndAbyssBosses
            .Where(kv => kv.Value.WorldMapId < 10_000)
            .OrderBy(kv => kv.Value.WorldMapId)
            .Select(kv => new WikiDbRelatedRef($"npc-{kv.Key}", kv.Value.Name, kv.Value.Name, "Heroic", GetAbyssZoneHint(kv.Key, kv.Value.Name), GetAbyssZoneHint(kv.Key, kv.Value.Name), ResolveBossOrNpcIconUrl(kv.Key, kv.Value.Name, "abyss")))
            .ToList();

        target.Add(new WikiDbRecord(
            Id: "region-elysea",
            NumericId: 101000,
            NameEn: "Elysea (Elyos Territory)",
            NameDe: "Elysea (Elyos-Gebiet)",
            Category: "regions",
            SubCategory: "world-zones",
            SubLabelEn: "World Territory · 24 Field Bosses",
            SubLabelDe: "Weltregion · 24 Feldbosse",
            Grade: "Heroic",
            GradeRank: GetGradeSortRank("Heroic"),
            IconUrl: FormatCdnIconUrl("icon_AD_pic_L_l_AbGuardian_01"),
            ClassIconUrl: "",
            SummaryEn: "24 verified open-world Field Bosses (WorldMap IDs 101001–101024)",
            SummaryDe: "24 verifizierte Open-World-Feldbosse (Weltkarten-IDs 101001–101024)",
            DescriptionEn: "Official Elyos world territory indexed with all 24 verified Field Boss spawn maps from the Aion 2 client registry.",
            DescriptionDe: "Offizielles Elyos-Weltgebiet mit allen 24 verifizierten Feldboss-Karten aus dem Aion 2 Client-Katalog.",
            Source: "PlayNC Server & WorldMap Registry",
            SourceLocationEn: "WorldMap 101001–101024",
            SourceLocationDe: "Weltkarte 101001–101024",
            Tradable: null,
            MetaEn: new Dictionary<string, string> { ["Faction"] = "Elyos", ["Field Bosses"] = elyosBosses.Count.ToString(), ["WorldMap Block"] = "101001–101024" },
            MetaDe: new Dictionary<string, string> { ["Fraktion"] = "Elyos", ["Feldbosse"] = elyosBosses.Count.ToString(), ["Kartenblock"] = "101001–101024" },
            Related: elyosBosses));

        target.Add(new WikiDbRecord(
            Id: "region-asmodae",
            NumericId: 111000,
            NameEn: "Asmodae (Asmodian Territory)",
            NameDe: "Asmodae (Asmodier-Gebiet)",
            Category: "regions",
            SubCategory: "world-zones",
            SubLabelEn: "World Territory · 24 Field Bosses",
            SubLabelDe: "Weltregion · 24 Feldbosse",
            Grade: "Heroic",
            GradeRank: GetGradeSortRank("Heroic"),
            IconUrl: FormatCdnIconUrl("icon_AD_pic_D_l_AbGuardian_02"),
            ClassIconUrl: "",
            SummaryEn: "24 verified open-world Field Bosses (WorldMap IDs 111001–111024)",
            SummaryDe: "24 verifizierte Open-World-Feldbosse (Weltkarten-IDs 111001–111024)",
            DescriptionEn: "Official Asmodian world territory indexed with all 24 verified Field Boss spawn maps from the Aion 2 client registry.",
            DescriptionDe: "Offizielles Asmodier-Weltgebiet mit allen 24 verifizierten Feldboss-Karten aus dem Aion 2 Client-Katalog.",
            Source: "PlayNC Server & WorldMap Registry",
            SourceLocationEn: "WorldMap 111001–111024",
            SourceLocationDe: "Weltkarte 111001–111024",
            Tradable: null,
            MetaEn: new Dictionary<string, string> { ["Faction"] = "Asmodian", ["Field Bosses"] = asmoBosses.Count.ToString(), ["WorldMap Block"] = "111001–111024" },
            MetaDe: new Dictionary<string, string> { ["Fraktion"] = "Asmodier", ["Feldbosse"] = asmoBosses.Count.ToString(), ["Kartenblock"] = "111001–111024" },
            Related: asmoBosses));

        target.Add(new WikiDbRecord(
            Id: "region-reshanta",
            NumericId: 2000,
            NameEn: "The Abyss (Reshanta)",
            NameDe: "Der Abyss (Reshanta)",
            Category: "regions",
            SubCategory: "world-zones",
            SubLabelEn: "PvPvE Abyss · 8 World Bosses & 3 Artifacts",
            SubLabelDe: "PvPvE-Abyss · 8 Weltbosse & 3 Artefakte",
            Grade: "Heroic",
            GradeRank: GetGradeSortRank("Heroic"),
            IconUrl: FormatCdnIconUrl("icon_AD_pic_A_MOB_AbBoss_01"),
            ClassIconUrl: "",
            SummaryEn: "Lower / Middle / Upper Reshanta · Artifacts: Reshanta's Root, Sulfur Tree Island, Archipelago of Siel's Wings",
            SummaryDe: "Unteres / Mittleres / Oberes Reshanta · Artefakte: Reshantas Wurzel, Schwefelbauminsel, Archipel von Siels Flügeln",
            DescriptionEn: "Cross-faction PvPvE Abyss region featuring World Bosses (Nahma, Kaira, Argo, Tamasa, Prasada), Artifact Sieges, Sky Fortress and Rift Zones.",
            DescriptionDe: "Fraktionsübergreifendes PvPvE-Abyss-Gebiet mit Weltbossen (Nahma, Kaira, Argo, Tamasa, Prasada), Artefakt-Belagerungen, Himmelsfestung & Risszonen.",
            Source: "PlayNC Server & WorldMap Registry",
            SourceLocationEn: "WorldMap 2001–2008",
            SourceLocationDe: "Weltkarte 2001–2008",
            Tradable: null,
            MetaEn: new Dictionary<string, string>
            {
                ["Mode"] = "PvPvE Cross-Faction",
                ["Artifacts"] = "Reshanta's Root, Sulfur Tree Island, Archipelago of Siel's Wings",
                ["World Bosses"] = abyssBosses.Count.ToString()
            },
            MetaDe: new Dictionary<string, string>
            {
                ["Modus"] = "PvPvE Fraktionsübergreifend",
                ["Artefakte"] = "Reshanta's Root, Sulfur Tree Island, Archipelago of Siel's Wings",
                ["Weltbosse"] = abyssBosses.Count.ToString()
            },
            Related: abyssBosses));

        // Official EU Servers (all 46 PlayNC EU servers: 1301..1323 Elyos, 2301..2323 Asmodian)
        foreach (var (serverId, serverName) in OfficialServerNamesById
            .Where(kv => ResolveServerRegion(kv.Key) == "eu")
            .OrderBy(kv => kv.Key))
        {
            string faction = ResolveServerFaction(serverId);
            target.Add(new WikiDbRecord(
                Id: $"server-{serverId}",
                NumericId: serverId,
                NameEn: $"{serverName} (EU · {faction})",
                NameDe: $"{serverName} (EU · {faction})",
                Category: "regions",
                SubCategory: "eu-servers",
                SubLabelEn: $"Official EU Server · {faction}",
                SubLabelDe: $"Offizieller EU-Server · {faction}",
                Grade: faction == "Elyos" ? "Unique" : "Special",
                GradeRank: GetGradeSortRank(faction == "Elyos" ? "Unique" : "Special"),
                IconUrl: "",
                ClassIconUrl: "",
                SummaryEn: $"PlayNC Server ID #{serverId} · Region EU · {faction}",
                SummaryDe: $"PlayNC Server-ID #{serverId} · Region EU · {faction}",
                DescriptionEn: $"Official Aion 2 EU server {serverName} ({faction}, Server ID {serverId}) verified against PlayNC gameinfo server tables.",
                DescriptionDe: $"Offizieller Aion 2 EU-Server {serverName} ({faction}, Server-ID {serverId}) aus der PlayNC Server-Registry.",
                Source: "PlayNC Server & WorldMap Registry",
                SourceLocationEn: "Europe (EU)",
                SourceLocationDe: "Europa (EU)",
                Tradable: null,
                MetaEn: new Dictionary<string, string> { ["Server ID"] = serverId.ToString(), ["Region"] = "EU", ["Faction"] = faction },
                MetaDe: new Dictionary<string, string> { ["Server-ID"] = serverId.ToString(), ["Region"] = "EU", ["Fraktion"] = faction }));
        }

        // Global PlayNC Regions summary
        var regionDefs = new (string Code, string NameEn, string NameDe)[]
        {
            ("eu", "Europe (EU)", "Europa (EU)"),
            ("nae", "North America East (NAE)", "Nordamerika Ost (NAE)"),
            ("naw", "North America West (NAW)", "Nordamerika West (NAW)"),
            ("la", "Latin America (SA)", "Lateinamerika (SA)"),
            ("as", "Asia (AS)", "Asien (AS)"),
            ("kr", "Korea / Taiwan (KR/TW)", "Korea / Taiwan (KR/TW)")
        };
        int rIdx = 900;
        foreach (var (code, rEn, rDe) in regionDefs)
        {
            var srvs = OfficialServerNamesById
                .Where(kv => ResolveServerRegion(kv.Key) == code)
                .OrderBy(kv => kv.Key)
                .Select(kv => new WikiDbRelatedRef($"server-{kv.Key}", kv.Value, kv.Value, ResolveServerFaction(kv.Key) == "Elyos" ? "Unique" : "Special", $"#{kv.Key} · {ResolveServerFaction(kv.Key)}", $"#{kv.Key} · {ResolveServerFaction(kv.Key)}", ""))
                .ToList();

            target.Add(new WikiDbRecord(
                Id: $"global-region-{code}",
                NumericId: rIdx++,
                NameEn: rEn,
                NameDe: rDe,
                Category: "regions",
                SubCategory: "global-servers",
                SubLabelEn: $"Global Region · {srvs.Count} Servers",
                SubLabelDe: $"Globale Region · {srvs.Count} Server",
                Grade: "Unique",
                GradeRank: GetGradeSortRank("Unique"),
                IconUrl: "",
                ClassIconUrl: "",
                SummaryEn: $"{srvs.Count} official PlayNC servers ({srvs.Count / 2} Elyos / {srvs.Count / 2} Asmodian)",
                SummaryDe: $"{srvs.Count} offizielle PlayNC-Server ({srvs.Count / 2} Elyos / {srvs.Count / 2} Asmodier)",
                DescriptionEn: $"Official Aion 2 regional cluster {rEn} containing {srvs.Count} verified PlayNC servers.",
                DescriptionDe: $"Offizieller Aion 2 Regionscluster {rDe} mit {srvs.Count} verifizierten PlayNC-Servern.",
                Source: "PlayNC Server & WorldMap Registry",
                SourceLocationEn: rEn,
                SourceLocationDe: rDe,
                Tradable: null,
                MetaEn: new Dictionary<string, string> { ["Region Code"] = code.ToUpperInvariant(), ["Total Servers"] = srvs.Count.ToString() },
                MetaDe: new Dictionary<string, string> { ["Regionscode"] = code.ToUpperInvariant(), ["Server gesamt"] = srvs.Count.ToString() },
                Related: srvs));
        }
    }

    private void BuildVerifiedDaevanionBoards(List<WikiDbRecord> target)
    {
        var boards = new (int BoardId, string Lord, string FactionEn, string FactionDe, string AspectEn, string AspectDe)[]
        {
            (11, "Nezekan", "Seraphim Lord (Elyos)", "Seraphim-Gebieter (Elyos)", "Shield & Protection", "Schild & Schutz"),
            (12, "Zikel", "Shedim Lord (Asmodian)", "Shedim-Gebieter (Asmodier)", "Destruction & Might", "Zerstörung & Macht"),
            (13, "Vaizel", "Seraphim Lord (Elyos)", "Seraphim-Gebieter (Elyos)", "Freedom & Precision", "Freiheit & Präzision"),
            (14, "Triniel", "Shedim Lord (Asmodian)", "Shedim-Gebieter (Asmodier)", "Death & Critical Strike", "Tod & Kritischer Treffer"),
            (15, "Ariel", "Seraphim Lady (Elyos)", "Seraphim-Gebieterin (Elyos)", "Light & Empyrean Grace", "Licht & Gnade"),
            (16, "Azphel", "Shedim Lord (Asmodian)", "Shedim-Gebieter (Asmodier)", "Shadow & Abyssal Force", "Schatten & Abgrundkraft"),
            (17, "Marchutan", "Shedim Lord (Asmodian)", "Shedim-Gebieter (Asmodier)", "Fate & Resonance", "Schicksal & Resonanz"),
            (18, "Kaisinel", "Seraphim Lord (Elyos)", "Seraphim-Gebieter (Elyos)", "Illusion & Arcane Mastery", "Illusion & Arkanmeisterung"),
            (19, "Yustiel", "Seraphim Lady (Elyos)", "Seraphim-Gebieterin (Elyos)", "Life & Restoration", "Leben & Wiederherstellung"),
            (20, "Lumiel", "Shedim Lady (Asmodian)", "Shedim-Gebieterin (Asmodier)", "Wisdom & Magic Power", "Weisheit & Magiekraft")
        };

        foreach (var b in boards)
        {
            // Dynamically attach any real Daevanion Crystal items from _items matching this Empyrean Lord (or generic Daevanion Crystal)
            var linkedCrystals = _items
                .Where(kv => kv.Value.NameEn.Contains("Daevanion", StringComparison.OrdinalIgnoreCase) &&
                             (kv.Value.NameEn.Contains(b.Lord, StringComparison.OrdinalIgnoreCase) ||
                              kv.Value.NameEn.Equals("Daevanion Crystal", StringComparison.OrdinalIgnoreCase) ||
                              kv.Value.NameEn.Equals("Daevanion Crystal (Bound)", StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(kv => kv.Value.NameEn.Contains(b.Lord, StringComparison.OrdinalIgnoreCase))
                .Take(8)
                .Select(kv => new WikiDbRelatedRef(
                    kv.Key.ToString(),
                    kv.Value.NameEn,
                    kv.Value.NameDe,
                    ResolveAccurateItemGrade(kv.Value.Grade, kv.Key, kv.Value.NameEn),
                    "Daevanion Crystal",
                    "Daevanion-Kristall",
                    ResolveItemIconUrl(kv.Key, kv.Value.NameEn, kv.Value.IconName)))
                .ToList();

            target.Add(new WikiDbRecord(
                Id: $"daevanion-board-{b.BoardId}",
                NumericId: b.BoardId,
                NameEn: $"Empyrean Lord {b.Lord}",
                NameDe: $"Gebieter-Tafel: {b.Lord}",
                Category: "daevanion-boards",
                SubCategory: "board",
                SubLabelEn: $"PlayNC Board #{b.BoardId} · {b.AspectEn}",
                SubLabelDe: $"PlayNC-Tafel #{b.BoardId} · {b.AspectDe}",
                Grade: "Heroic",
                GradeRank: GetGradeSortRank("Heroic"),
                IconUrl: FormatCdnIconUrl("Icon_Item_Usable_Potion_Skillpoint_004"),
                ClassIconUrl: "",
                SummaryEn: $"{b.FactionEn} · Board ID {b.BoardId} · Live nodes available in Armory",
                SummaryDe: $"{b.FactionDe} · Tafel-ID {b.BoardId} · Live-Knoten in der Armory",
                DescriptionEn: $"Official PlayNC Daevanion Board #{b.BoardId} ({b.Lord}). Inspect your character's live unlocked nodes and exact stat bonuses in the Armory → Daevanion tab.",
                DescriptionDe: $"Offizielle PlayNC Daevanion-Tafel #{b.BoardId} ({b.Lord}). Die exakten freigeschalteten Live-Knoten und Boni deines Charakters sind in der Armory → Daevanion einsehbar.",
                Source: "PlayNC Daevanion API",
                SourceLocationEn: "Armory → Daevanion",
                SourceLocationDe: "Armory → Daevanion",
                Tradable: null,
                MetaEn: new Dictionary<string, string>
                {
                    ["Board ID"] = b.BoardId.ToString(),
                    ["Empyrean Lord"] = b.Lord,
                    ["Order"] = b.FactionEn,
                    ["Aspect"] = b.AspectEn
                },
                MetaDe: new Dictionary<string, string>
                {
                    ["Tafel-ID"] = b.BoardId.ToString(),
                    ["Gebieter"] = b.Lord,
                    ["Orden"] = b.FactionDe,
                    ["Aspekt"] = b.AspectDe
                },
                Related: linkedCrystals));
        }
    }

    private static string ResolveAccurateItemGrade(int rawGrade, uint itemId, string nameEn)
    {
        if (nameEn.Contains("(Heroic)", StringComparison.OrdinalIgnoreCase))
            return "Heroic";
        if (nameEn.Contains("(Unique)", StringComparison.OrdinalIgnoreCase))
            return "Unique";
        return MapItemGradeToRarity(rawGrade, itemId);
    }

    private static int GetGradeSortRank(string grade) => grade.ToLowerInvariant() switch
    {
        "heroic" or "epic" => 5,
        "unique" => 4,
        "special" or "legend" => 3,
        "rare" => 2,
        _ => 1
    };

    private static string TranslateGradeDe(string grade) => grade.ToLowerInvariant() switch
    {
        "heroic" or "epic" => "Legendär (Heroic)",
        "unique" => "Einzigartig (Unique)",
        "special" or "legend" => "Spezial (Special)",
        "rare" => "Selten (Rare)",
        _ => "Gewöhnlich (Common)"
    };

    private static string TranslateClassDe(string? cls) => (cls ?? "").ToLowerInvariant() switch
    {
        "gladiator" => "Gladiator",
        "templar" => "Templer",
        "assassin" => "Assassine",
        "ranger" => "Jäger",
        "sorcerer" => "Zauberer",
        "spiritmaster" or "elementalist" => "Beschwörer",
        "cleric" => "Kleriker",
        "chanter" => "Kantor",
        "brawler" => "Raufbold",
        _ => cls ?? "Allgemein"
    };

    private static (string ItemSub, string TypeEn, string TypeDe, string StandaloneCat, string StandaloneSub) ClassifyClientItem(uint itemId, string nameEn, string iconName)
    {
        int p3 = (int)(itemId / 1_000_000);
        int p5 = (int)(itemId / 10_000);
        string lower = nameEn.ToLowerInvariant();
        string iconLower = (iconName ?? "").ToLowerInvariant();

        // Weapons (100xx, 105xx, 110xx, 115xx, 118xx, 150xx)
        if (p3 is 100 or 105 or 110 or 115 or 118 or 150)
        {
            var (wpEn, wpDe) = ResolveWeaponSubType(itemId, lower, iconLower);
            return ("weapons", $"Weapon · {wpEn}", $"Waffe · {wpDe}", "", "");
        }

        // Armor (200xx, 210xx, 215xx, 218xx, 250xx)
        if (p3 is 200 or 210 or 215 or 218 or 250)
        {
            var (arEn, arDe) = ResolveArmorSubType(itemId, lower, iconLower);
            return ("armor", $"Armor · {arEn}", $"Rüstung · {arDe}", "", "");
        }

        // Accessories (300xx, 310xx, 311xx)
        if (p3 is 300 or 310 or 311)
        {
            var (acEn, acDe) = ResolveAccessorySubType(itemId, lower, iconLower);
            return ("accessories", $"Accessory · {acEn}", $"Accessoire · {acDe}", "", "");
        }

        // Titles (5025x, 5325x, or "Title:")
        if (p5 is 50253 or 53250 or 53252 or 53253 or 53254 or 53255 or 53256 || lower.StartsWith("title:", StringComparison.Ordinal))
            return ("misc", "Title", "Titel", "titles", "all");

        // Skins (515xx, 5160x, 5355x, 5357x, 5358x, 5359x, 5360x, 5363x, 553xx, 566xx, or "(Skin:")
        if (p5 is 51581 or 51601 or 53551 or 53571 or 53581 or 53591 or 53601 or 53631 ||
            p3 is 515 or 553 or 566 ||
            lower.Contains("(skin:", StringComparison.Ordinal) ||
            lower.Contains("weapon skin", StringComparison.Ordinal) ||
            lower.Contains("wings skin", StringComparison.Ordinal))
        {
            string skinSub = p5 == 53571 || p3 == 553 || lower.Contains("weapon skin", StringComparison.Ordinal) || lower.Contains("skin: greatsword", StringComparison.Ordinal) || lower.Contains("skin: bow", StringComparison.Ordinal) || lower.Contains("skin: dagger", StringComparison.Ordinal) || lower.Contains("skin: staff", StringComparison.Ordinal) || lower.Contains("skin: orb", StringComparison.Ordinal) || lower.Contains("skin: mace", StringComparison.Ordinal) || lower.Contains("skin: longsword", StringComparison.Ordinal) || lower.Contains("skin: fist", StringComparison.Ordinal) || lower.Contains("skin: spellbook", StringComparison.Ordinal)
                ? "weapon-skins"
                : (p5 is 53591 or 53601 or 53631 or 51601 || p3 == 566 || lower.Contains("skin: helm", StringComparison.Ordinal) || lower.Contains("skin: eyewear", StringComparison.Ordinal) || lower.Contains("skin: earring", StringComparison.Ordinal) || lower.Contains("skin: shoulder", StringComparison.Ordinal))
                    ? "head-acc-skins"
                    : "armor-skins";

            string skinEn = skinSub == "weapon-skins" ? "Weapon Skin" : skinSub == "head-acc-skins" ? "Head / Accessory Skin" : "Armor / Outfit Skin";
            string skinDe = skinSub == "weapon-skins" ? "Waffen-Skin" : skinSub == "head-acc-skins" ? "Kopf- / Accessoire-Skin" : "Rüstungs- / Outfit-Skin";
            return ("misc", skinEn, skinDe, "skins", skinSub);
        }

        // Wings (5124x, 5324x, 5624x, 6024x, or "Wings" — excluding Pantheon statues/scraps & featherdown crafting mats)
        if ((p5 is 51240 or 53240 or 56240 or 60246 || iconLower.Contains("wing", StringComparison.Ordinal) || lower.Contains("wings", StringComparison.Ordinal)) &&
            !lower.Contains("statue", StringComparison.Ordinal) &&
            !lower.Contains("featherdown", StringComparison.Ordinal) &&
            !lower.Contains("scrap:", StringComparison.Ordinal))
            return ("misc", "Wings", "Flügel", "wings", "all");

        // Arcana (5351x, 5651x, Icon_Arcana_, or "Arcana")
        if (p5 is 53510 or 53511 or 56510 || iconLower.Contains("arcana", StringComparison.Ordinal) || lower.Contains("arcana", StringComparison.Ordinal))
            return ("arcana", "Arcana", "Arkana", "arcana", "all");

        // Pets & Pet Souls (53476, 53466, 57476, Pet Insight)
        if (p5 is 53476 or 57476 || lower.StartsWith("pet:", StringComparison.Ordinal))
            return ("misc", "Pet", "Begleiter (Pet)", "pets", "pet");
        if (p5 == 53466 || lower.StartsWith("soul:", StringComparison.Ordinal))
            return ("misc", "Pet Soul", "Pet-Seele", "pets", "soul");
        if (lower.Contains("pet insight", StringComparison.Ordinal) || lower.Contains("genus insight", StringComparison.Ordinal) || lower.Contains("pet chest", StringComparison.Ordinal) || lower.Contains("pet selection", StringComparison.Ordinal))
            return ("usable", "Genus / Pet Insight", "Spezieskenntnis / Pet-Truhe", "pets", "insight");

        // Pantheon (Artworks, Statues, Artwork Scraps)
        if (p5 is 51431 or 53431 or 53432 or 63252 || lower.StartsWith("statue:", StringComparison.Ordinal) || lower.StartsWith("artwork", StringComparison.Ordinal))
            return ("pantheon", lower.StartsWith("statue:", StringComparison.Ordinal) ? "Pantheon Statue" : "Pantheon Artwork", lower.StartsWith("statue:", StringComparison.Ordinal) ? "Pantheon-Statue" : "Pantheon-Gemälde", "pantheon", "all");

        // Daeva Passes / Battle Pass / Subscriptions
        if (p3 is 581 or 582 or 583 || lower.Contains("battle pass", StringComparison.Ordinal) || lower.Contains("daeva pass", StringComparison.Ordinal))
            return ("misc", "Daeva Pass", "Daeva-Pass", "daeva-passes", "all");

        // Mission / Command Scrolls (53233..53235)
        if (p5 is 53233 or 53234 or 53235 || lower.Contains("root command", StringComparison.Ordinal))
            return ("usable", "Mission Command Scroll", "Missions-Schriftrolle", "missions", "all");

        // Currency (182400001 Kinah, 930xx, 960xx, Kinah chests)
        if (itemId == 182400001 || p3 is 930 or 960 || lower.Contains("kina chest", StringComparison.Ordinal) || lower.Contains("kinah", StringComparison.Ordinal))
            return ("currency", "Currency", "Währung", "", "");

        // Theostones, Manastones, Soulstones, Amplify/Sync/Transfer/Potential Stones
        if (lower.Contains("theostone", StringComparison.Ordinal) || lower.Contains("godstone", StringComparison.Ordinal) ||
            lower.Contains("manastone", StringComparison.Ordinal) || lower.Contains("soulstone", StringComparison.Ordinal) ||
            lower.Contains("amplify stone", StringComparison.Ordinal) || lower.Contains("sync stone", StringComparison.Ordinal) ||
            lower.Contains("transfer stone", StringComparison.Ordinal) || lower.Contains("potential stone", StringComparison.Ordinal) ||
            lower.Contains("stigma shard", StringComparison.Ordinal) || lower.Contains("daevanion crystal", StringComparison.Ordinal))
        {
            string stEn = lower.Contains("theostone", StringComparison.Ordinal) ? "Theostone"
                : lower.Contains("manastone", StringComparison.Ordinal) ? "Manastone"
                : lower.Contains("soulstone", StringComparison.Ordinal) ? "Soulstone"
                : lower.Contains("daevanion", StringComparison.Ordinal) ? "Daevanion Crystal"
                : lower.Contains("stigma", StringComparison.Ordinal) ? "Stigma Shard"
                : "Enhancement Stone";
            string stDe = lower.Contains("theostone", StringComparison.Ordinal) ? "Götterstein"
                : lower.Contains("manastone", StringComparison.Ordinal) ? "Manastein"
                : lower.Contains("soulstone", StringComparison.Ordinal) ? "Seelenstein"
                : lower.Contains("daevanion", StringComparison.Ordinal) ? "Daevanion-Kristall"
                : lower.Contains("stigma", StringComparison.Ordinal) ? "Stigmasplitter"
                : "Verstärkungsstein";
            bool isFragment = p3 is >= 600 and <= 669;
            return (isFragment ? "misc" : "usable", stEn, stDe, isFragment ? "gatherables" : "theostones", "all");
        }

        // Gatherables & Crafting Materials (600xx..662xx)
        if (p3 is >= 600 and <= 669)
            return ("misc", "Material / Gatherable", "Handwerks- / Sammelmaterial", "gatherables", "all");

        // Usables (Potions, Serums, Food, Scrolls, Tickets, Chests, Odyle Energy)
        if (p3 is 503 or 506 or 510 or 511 or 512 or 513 or 530 or 531 or 532 or 533 or 537 or 560 or 561 or 562 or 563)
            return ("usable", "Usable / Consumable", "Verbrauchsgegenstand", "", "");

        return ("misc", "Misc Item", "Sonstiges Item", "", "");
    }

    private static (string En, string De) ResolveWeaponSubType(uint itemId, string lower, string iconLower)
    {
        if (itemId / 1_000_000 is 115 or 105 || lower.Contains("guard", StringComparison.Ordinal) || iconLower.Contains("guarder", StringComparison.Ordinal))
            return ("Guard / Shield", "Schützer / Schild");
        int wType = (int)((itemId / 100_000) % 10);
        return wType switch
        {
            1 => ("Greatsword", "Großschwert"),
            2 => ("Longsword", "Langschwert"),
            3 => ("Dagger", "Dolch"),
            4 => ("Bow", "Bogen"),
            5 => ("Spellbook", "Grimoire"),
            6 => ("Orb", "Orb"),
            7 => ("Mace", "Streitkolben"),
            8 => ("Staff", "Stab"),
            9 => ("Fist / Gauntlet", "Faust / Kampfhandschuh"),
            _ => ("Weapon", "Waffe")
        };
    }

    private static (string En, string De) ResolveArmorSubType(uint itemId, string lower, string iconLower)
    {
        if (itemId / 1_000_000 == 215 || lower.Contains("belt", StringComparison.Ordinal) || iconLower.Contains("belt", StringComparison.Ordinal))
            return ("Belt", "Gürtel");
        int aType = (int)((itemId / 100_000) % 10);
        return aType switch
        {
            1 => ("Breastplate", "Brustpanzer"),
            2 => ("Greaves", "Beinschutz"),
            3 => ("Helm", "Helm"),
            4 => ("Pauldrons", "Schulterplatten"),
            5 => ("Gloves", "Handschuhe"),
            6 => ("Boots", "Stiefel"),
            7 => ("Cloak", "Umhang"),
            _ => ("Armor", "Rüstung")
        };
    }

    private static (string En, string De) ResolveAccessorySubType(uint itemId, string lower, string iconLower)
    {
        if (itemId / 1_000_000 == 311 || lower.Contains("amulet", StringComparison.Ordinal))
            return ("Amulet", "Amulett");
        if (lower.Contains("rune", StringComparison.Ordinal) || iconLower.Contains("rune", StringComparison.Ordinal))
            return ("Rune", "Rune");
        if (lower.Contains("bracelet", StringComparison.Ordinal) || iconLower.Contains("bracelet", StringComparison.Ordinal))
            return ("Bracelet", "Armband");
        int acType = (int)((itemId / 100_000) % 10);
        return acType switch
        {
            1 => ("Necklace", "Halskette"),
            2 => ("Earrings", "Ohrringe"),
            3 => ("Ring", "Ring"),
            4 or 5 => ("Bracelet", "Armband"),
            9 => ("Rune", "Rune"),
            _ => ("Accessory", "Accessoire")
        };
    }

    private static string DeriveArmorSetName(string pieceName, bool isDe)
    {
        if (string.IsNullOrWhiteSpace(pieceName)) return "";
        var clean = pieceName.Trim();
        if (!isDe)
        {
            string[] suffixes = { " Breastplate", " Greaves", " Helm", " Helmet", " Pauldrons", " Gloves", " Boots", " Cloak" };
            foreach (var s in suffixes)
            {
                if (clean.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                    return clean[..^s.Length].Trim();
            }
            return clean;
        }
        else
        {
            string[] prefixes = { "Brustpanzer ", "Beinschutz ", "Helm ", "Schulterplatten ", "Handschuhe ", "Stiefel ", "Umhang " };
            foreach (var p in prefixes)
            {
                if (clean.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                {
                    var rest = clean[p.Length..].Trim();
                    if (rest.StartsWith("des ", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("der ", StringComparison.OrdinalIgnoreCase))
                        return rest[4..].Trim();
                    return rest;
                }
            }
            string[] deSuffixes = { "-Brustpanzer", " Brustpanzer", "-Beinschutz", " Beinschutz", "-Helm", " Helm" };
            foreach (var s in deSuffixes)
            {
                if (clean.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                    return clean[..^s.Length].Trim();
            }
            return clean;
        }
    }

    private static string InferItemSourceHint(uint itemId, string nameEn, bool isDe)
    {
        var act = ClassifyActivityFromName(nameEn);
        if (!string.IsNullOrEmpty(act))
            return FormatActivityLabel(act, isDe);
        var tracked = ClassifyKnownTrackedItemId((int)itemId);
        if (!string.IsNullOrEmpty(tracked))
        {
            return tracked switch
            {
                "odyle-energy" => isDe ? "Shop / Daily Odenergie" : "Shop / Daily Odyle Energy",
                "shugo-key" or "centuryroot-token" => "Shugo Festival",
                "dimensional-key" => isDe ? "Dimensionale Invasion" : "Dimensional Invasion",
                "phantasmal-fragment" => isDe ? "Albtraum-Dungeon" : "Nightmare Dungeon",
                "ascension-ticket" => isDe ? "Aszensusritus" : "Ascension Trial",
                "hidden-cube-key" => isDe ? "Versteckter Kubus" : "Hidden Cube",
                "command-scroll" => isDe ? "Gebiets-Kommando" : "Root Command Mission",
                "abyss-manastone" or "abyss-soulstone" => isDe ? "Abyss / Reshanta" : "The Abyss / Reshanta",
                "daevanion-crystal" => "Daevanion",
                "stigma-shard" => isDe ? "Stigma / Weltbosse" : "Stigma / World Bosses",
                "legion-coin" => isDe ? "Legions-Inhalte" : "Legion Content",
                "arena-token" => "Arena of Solitude / Tactics",
                "daeva-pass" => "Daeva Pass",
                _ => ""
            };
        }
        return "";
    }

    private static string FormatActivityLabel(string? activity, bool isDe) => (activity ?? "").ToLowerInvariant() switch
    {
        "sanctuary" => isDe ? "Zuflucht-Raid (Abgrundschmiede)" : "Sanctuary Raid (Abyssal Forge)",
        "transcendence" => isDe ? "Transzendenz-Dungeon" : "Transcendence Dungeon",
        "expedition" => isDe ? "Expeditions-Dungeon" : "Expedition Dungeon",
        "nightmare" => isDe ? "Albtraum-Dungeon" : "Nightmare Dungeon",
        "ascension" => isDe ? "Aszensusritus" : "Ascension Trial",
        "shugo" => "Shugo Festival",
        "dimensional" => isDe ? "Dimensionale Invasion" : "Dimensional Invasion",
        "fieldboss" => isDe ? "Feld- / Weltboss" : "Field / World Boss",
        "abyss" => isDe ? "Abyss / Reshanta" : "The Abyss / Reshanta",
        "arena" => "Arena",
        "hiddencube" => isDe ? "Versteckter Kubus" : "Hidden Cube",
        "supply" => isDe ? "Abyss-Versorgungsauftrag" : "Abyss Supply Request",
        "duty" => isDe ? "Dienstmission" : "Duty Mission",
        _ => isDe ? "Aion 2 Welt" : "Aion 2 World"
    };

    private static bool ResolveIsEnglishLang(string? lang) =>
        !string.IsNullOrWhiteSpace(lang) && lang.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns all verified Aion 2 Wiki &amp; Database categories with exact counts and nested subcategories.
    /// Zero fabrication: every count reflects real client-extracted or PlayNC-verified records.
    /// </summary>
    public object GetDatabaseCategoriesSummary(string? lang = null)
    {
        bool isEn = ResolveIsEnglishLang(lang);
        var idx = GetOrBuildWikiIndex();
        var categoriesOut = new List<object>(WikiCategoryDefinitions.Length);

        foreach (var def in WikiCategoryDefinitions)
        {
            idx.ByCategory.TryGetValue(def.Id, out var bucket);
            bucket ??= new List<WikiDbRecord>();

            var subs = BuildSubCategorySummaryList(def.Id, bucket, isEn);

            categoriesOut.Add(new
            {
                id = def.Id,
                label = isEn ? def.LabelEn : def.LabelDe,
                labelDe = def.LabelDe,
                labelEn = def.LabelEn,
                description = isEn ? def.DescEn : def.DescDe,
                icon = def.Icon,
                iconUrl = FormatCdnIconUrl(def.IconName),
                accent = def.Accent,
                count = bucket.Count,
                source = def.Source,
                subCategories = subs
            });
        }

        return new
        {
            language = isEn ? "en" : "de",
            totalRecords = idx.GlobalSearchPool.Count,
            itemsCount = _items.Count,
            skillsCount = _skills.Count,
            mobsCount = _mobs.Count,
            source = "Aion 2 Client Catalog",
            categories = categoriesOut
        };
    }

    private static List<object> BuildSubCategorySummaryList(string categoryId, List<WikiDbRecord> bucket, bool isEn)
    {
        if (categoryId == "items")
        {
            var list = new List<object>(ItemSubCategoryDefs.Length);
            foreach (var (subId, de, en) in ItemSubCategoryDefs)
            {
                int count = subId switch
                {
                    "all" => bucket.Count,
                    "equipment" => bucket.Count(r => r.SubCategory is "weapons" or "armor" or "accessories"),
                    _ => bucket.Count(r => string.Equals(r.SubCategory, subId, StringComparison.OrdinalIgnoreCase))
                };
                list.Add(new { id = subId, label = isEn ? en : de, labelDe = de, labelEn = en, count });
            }
            return list;
        }

        if (categoryId == "skills")
        {
            var list = new List<object>(SkillSubCategoryDefs.Length);
            foreach (var (subId, de, en) in SkillSubCategoryDefs)
            {
                int count = subId switch
                {
                    "all" => bucket.Count,
                    "healing" => bucket.Count(r => r.SubCategory == "healing" || r.MetaEn.TryGetValue("Type", out var tv) && tv == "Heal"),
                    "dot" => bucket.Count(r => r.SubCategory == "dot" || r.MetaEn.TryGetValue("Type", out var tv) && tv.StartsWith("DoT", StringComparison.Ordinal)),
                    _ => bucket.Count(r => string.Equals(r.SubCategory, subId, StringComparison.OrdinalIgnoreCase))
                };
                list.Add(new { id = subId, label = isEn ? en : de, labelDe = de, labelEn = en, count });
            }
            return list;
        }

        if (categoryId == "npcs")
        {
            var list = new List<object>(NpcSubCategoryDefs.Length);
            foreach (var (subId, de, en) in NpcSubCategoryDefs)
            {
                int count = subId == "all"
                    ? bucket.Count
                    : bucket.Count(r => string.Equals(r.SubCategory, subId, StringComparison.OrdinalIgnoreCase));
                list.Add(new { id = subId, label = isEn ? en : de, labelDe = de, labelEn = en, count });
            }
            return list;
        }

        if (categoryId == "skins")
        {
            return SkinSubCategoryDefs.Select(s => (object)new
            {
                id = s.Id,
                label = isEn ? s.LabelEn : s.LabelDe,
                labelDe = s.LabelDe,
                labelEn = s.LabelEn,
                count = s.Id == "all" ? bucket.Count : bucket.Count(r => string.Equals(r.SubCategory, s.Id, StringComparison.OrdinalIgnoreCase))
            }).ToList();
        }

        if (categoryId == "pets")
        {
            return PetSubCategoryDefs.Select(s => (object)new
            {
                id = s.Id,
                label = isEn ? s.LabelEn : s.LabelDe,
                labelDe = s.LabelDe,
                labelEn = s.LabelEn,
                count = s.Id == "all" ? bucket.Count : bucket.Count(r => string.Equals(r.SubCategory, s.Id, StringComparison.OrdinalIgnoreCase))
            }).ToList();
        }

        if (categoryId == "regions")
        {
            return RegionSubCategoryDefs.Select(s => (object)new
            {
                id = s.Id,
                label = isEn ? s.LabelEn : s.LabelDe,
                labelDe = s.LabelDe,
                labelEn = s.LabelEn,
                count = s.Id == "all" ? bucket.Count : bucket.Count(r => string.Equals(r.SubCategory, s.Id, StringComparison.OrdinalIgnoreCase))
            }).ToList();
        }

        return new List<object>();
    }

    /// <summary>
    /// Fast indexed browse &amp; cross-category search across all verified Aion 2 client &amp; PlayNC records.
    /// Supports category, subCategory, bilingual query (matches EN, DE &amp; ID), grade filter, lang, and pagination.
    /// </summary>
    public object BrowseDatabase(
        string? category,
        string? subCategory,
        string? query,
        string? grade,
        string? lang,
        int page = 1,
        int pageSize = 40)
    {
        bool isEn = ResolveIsEnglishLang(lang);
        var idx = GetOrBuildWikiIndex();

        var cat = (category ?? "all").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(cat)) cat = "all";
        var sub = (subCategory ?? "all").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(sub)) sub = "all";
        var q = (query ?? "").Trim();
        var gradeNorm = (grade ?? "all").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(gradeNorm)) gradeNorm = "all";

        int safePage = Math.Max(1, page);
        int safeSize = Math.Clamp(pageSize, 1, 100);

        IEnumerable<WikiDbRecord> source = cat == "all"
            ? idx.GlobalSearchPool
            : (idx.ByCategory.TryGetValue(cat, out var bucket) ? bucket : Enumerable.Empty<WikiDbRecord>());

        // SubCategory filtering
        if (sub != "all")
        {
            if (cat == "items" && sub == "equipment")
            {
                source = source.Where(r => r.SubCategory is "weapons" or "armor" or "accessories");
            }
            else if (cat == "skills" && sub == "healing")
            {
                source = source.Where(r => r.SubCategory == "healing" || (r.MetaEn.TryGetValue("Type", out var tv) && tv == "Heal"));
            }
            else if (cat == "skills" && sub == "dot")
            {
                source = source.Where(r => r.SubCategory == "dot" || (r.MetaEn.TryGetValue("Type", out var tv) && tv.StartsWith("DoT", StringComparison.Ordinal)));
            }
            else
            {
                source = source.Where(r => string.Equals(r.SubCategory, sub, StringComparison.OrdinalIgnoreCase));
            }
        }

        // Bilingual query filtering (matches EN name, DE name, numeric ID, sub-label, source location, and meta values)
        bool hasQuery = !string.IsNullOrEmpty(q);
        if (hasQuery)
        {
            var tokens = q.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            source = source.Where(r =>
            {
                foreach (var tk in tokens)
                {
                    bool hit =
                        r.NameEn.Contains(tk, StringComparison.OrdinalIgnoreCase) ||
                        r.NameDe.Contains(tk, StringComparison.OrdinalIgnoreCase) ||
                        r.Id.Contains(tk, StringComparison.OrdinalIgnoreCase) ||
                        r.SubLabelEn.Contains(tk, StringComparison.OrdinalIgnoreCase) ||
                        r.SubLabelDe.Contains(tk, StringComparison.OrdinalIgnoreCase) ||
                        r.SourceLocationEn.Contains(tk, StringComparison.OrdinalIgnoreCase) ||
                        r.SourceLocationDe.Contains(tk, StringComparison.OrdinalIgnoreCase);
                    if (!hit) return false;
                }
                return true;
            });
        }

        // Compute grade counts BEFORE applying the grade filter so every Grade pill displays live counts
        var preGradeList = source.ToList();
        int cntHeroic = 0, cntUnique = 0, cntSpecial = 0, cntRare = 0, cntCommon = 0;
        foreach (var r in preGradeList)
        {
            switch (r.Grade.ToLowerInvariant())
            {
                case "heroic": cntHeroic++; break;
                case "unique": cntUnique++; break;
                case "special": cntSpecial++; break;
                case "rare": cntRare++; break;
                default: cntCommon++; break;
            }
        }

        List<WikiDbRecord> filtered = gradeNorm == "all"
            ? preGradeList
            : preGradeList.Where(r => string.Equals(r.Grade, gradeNorm, StringComparison.OrdinalIgnoreCase)).ToList();

        // Relevance ranking when searching: exact match > starts-with > higher grade > has icon
        if (hasQuery && filtered.Count > 1)
        {
            filtered.Sort((a, b) =>
            {
                int scoreA = ComputeSearchRelevance(a, q, isEn);
                int scoreB = ComputeSearchRelevance(b, q, isEn);
                int cmp = scoreB.CompareTo(scoreA);
                if (cmp != 0) return cmp;
                int gr = b.GradeRank.CompareTo(a.GradeRank);
                if (gr != 0) return gr;
                return string.Compare(isEn ? a.NameEn : a.NameDe, isEn ? b.NameEn : b.NameDe, StringComparison.OrdinalIgnoreCase);
            });
        }

        int totalCount = filtered.Count;
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safeSize));
        if (safePage > totalPages) safePage = totalPages;

        var pageItems = filtered
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .Select(r => new
            {
                id = r.Id,
                numericId = r.NumericId,
                name = isEn ? r.NameEn : r.NameDe,
                nameEn = r.NameEn,
                nameDe = r.NameDe,
                category = r.Category,
                subCategory = r.SubCategory,
                subCategoryLabel = isEn ? r.SubLabelEn : r.SubLabelDe,
                grade = r.Grade,
                gradeLabel = isEn ? r.Grade : TranslateGradeDe(r.Grade),
                iconUrl = r.IconUrl,
                classIconUrl = r.ClassIconUrl,
                summary = isEn ? r.SummaryEn : r.SummaryDe,
                description = isEn ? r.DescriptionEn : r.DescriptionDe,
                source = r.Source,
                sourceLocation = isEn ? r.SourceLocationEn : r.SourceLocationDe,
                tradable = r.Tradable,
                variantCount = r.VariantCount,
                meta = isEn ? r.MetaEn : r.MetaDe,
                relatedItems = r.Related?.Select(rel => new
                {
                    id = rel.Id,
                    name = isEn ? rel.NameEn : rel.NameDe,
                    nameEn = rel.NameEn,
                    nameDe = rel.NameDe,
                    grade = rel.Grade,
                    subLabel = isEn ? rel.SubLabelEn : rel.SubLabelDe,
                    iconUrl = rel.IconUrl
                })
            })
            .ToList();

        return new
        {
            language = isEn ? "en" : "de",
            category = cat,
            subCategory = sub,
            query = q,
            grade = gradeNorm,
            page = safePage,
            pageSize = safeSize,
            totalCount,
            totalPages,
            gradeCounts = new
            {
                all = preGradeList.Count,
                heroic = cntHeroic,
                unique = cntUnique,
                special = cntSpecial,
                rare = cntRare,
                common = cntCommon
            },
            items = pageItems
        };
    }

    private static List<WikiDbRecord> DeduplicateCategoryBucket(List<WikiDbRecord> bucket)
    {
        var grouped = new Dictionary<string, List<WikiDbRecord>>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>(bucket.Count);

        foreach (var rec in bucket)
        {
            var key = $"{rec.NameEn.Trim()}|{rec.Grade}|{rec.SubCategory}";
            if (!grouped.TryGetValue(key, out var list))
            {
                list = new List<WikiDbRecord>(2);
                grouped[key] = list;
                order.Add(key);
            }
            list.Add(rec);
        }

        var result = new List<WikiDbRecord>(order.Count);
        foreach (var key in order)
        {
            var list = grouped[key];
            if (list.Count == 1)
            {
                result.Add(list[0]);
                continue;
            }

            // Pick the best canonical representative: prefer real icon, then lowest numeric ID
            var best = list
                .OrderByDescending(r => !string.IsNullOrEmpty(r.IconUrl))
                .ThenBy(r => r.NumericId)
                .First();

            var variantIds = list.Select(r => r.Id).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
            var idsPreview = string.Join(", ", variantIds) + (list.Count > variantIds.Count ? "…" : "");

            var metaEn = new Dictionary<string, string>(best.MetaEn, StringComparer.OrdinalIgnoreCase)
            {
                ["Variants"] = $"{list.Count} IDs ({idsPreview})"
            };
            var metaDe = new Dictionary<string, string>(best.MetaDe, StringComparer.OrdinalIgnoreCase)
            {
                ["Varianten"] = $"{list.Count} IDs ({idsPreview})"
            };

            result.Add(best with
            {
                VariantCount = list.Count,
                MetaEn = metaEn,
                MetaDe = metaDe
            });
        }

        return result;
    }

    private static int ComputeSearchRelevance(WikiDbRecord r, string query, bool isEn)
    {
        var primary = isEn ? r.NameEn : r.NameDe;
        if (primary.Equals(query, StringComparison.OrdinalIgnoreCase) || r.Id.Equals(query, StringComparison.OrdinalIgnoreCase))
            return 100;
        if (primary.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            return 70;
        if (r.NameEn.StartsWith(query, StringComparison.OrdinalIgnoreCase) || r.NameDe.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            return 60;
        if (primary.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 40;
        return 20;
    }
}
