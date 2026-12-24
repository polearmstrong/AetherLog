using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Evaluates Aion 2 character Soul Binding rolls, enchants, amplification (exceed),
/// Manastones/Soulstones, Theostones, and Arcana 4+2 setups into a 0-100 Soul Binding Rate score
/// using authentic Aion 2 rarity tiers (Common -> Rare -> Special -> Unique -> Heroic),
/// strict per-slot valid Soul Binding stat pools verified against live PlayNC Armory data,
/// and full bilingual DE/EN canonical stat normalization across all 9 classes.
/// </summary>
public sealed class SoulResonanceService
{
    private readonly ConfigStore? _store;

    private sealed record ClassMetaProfile(
        string ClassName,
        string PrimaryStat,
        string PrimaryCanonKey,
        string SecondaryCanonKey,
        string Role,
        string Archetype, // "dps_str" | "dps_agi" | "dps_int" | "tank" | "healer" | "hybrid"
        string[] PvePriority,
        string[] PvpPriority,
        Dictionary<string, double> PveWeights,
        Dictionary<string, double> PvpWeights,
        Dictionary<string, double> CanonicalPveWeights,
        Dictionary<string, double> CanonicalPvpWeights,
        string[] WeaponIdealPve,
        string[] WeaponIdealPvp,
        string[] ManastonesPve,
        string[] ManastonesPvp,
        string[] BestArcanaSetsPve,
        string[] BestArcanaSetsPvp,
        string[] TargetArcanaSkillsPve,
        string[] TargetArcanaSkillsPvp,
        string RecommendedTheostonePve,
        string RecommendedTheostonePvp);

    private static readonly string[] CanonicalArcanaSlots =
    {
        "Chalice", "Parchment", "Compass", "Bell", "Mirror", "Scales"
    };

    /// <summary>
    /// Ground-truth Aion 2 Soul Binding stat pools per equipment slot (verified directly against
    /// PlayNC Armory subStats &amp; Aion 2 global slot pool rules).
    /// AetherLog will NEVER recommend a stat for a slot unless its canonical key is in SlotValidPools[slotKind].
    /// </summary>
    private static readonly Dictionary<string, HashSet<string>> SlotValidPools =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["MainHand"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "combat_speed", "weapon_damage_boost", "damage_boost", "multi_hit_chance",
                "critical_hit", "attack", "accuracy", "might", "precision", "intelligence",
                "willpower", "constitution", "dexterity", "status_effect_chance",
                "cooldown_reduction", "healing_boost", "block", "back_attack", "front_attack"
            },
            ["SubHand"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "combat_speed", "weapon_damage_boost", "damage_boost", "multi_hit_chance",
                "critical_hit", "attack", "accuracy", "might", "precision", "intelligence",
                "willpower", "constitution", "dexterity", "status_effect_chance",
                "cooldown_reduction", "healing_boost", "block", "back_attack", "front_attack"
            },
            ["Helmet"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "double_chance", "attack_increase", "attack", "critical_hit", "critical_damage_boost",
                "damage_tolerance", "critical_damage_tolerance", "weapon_damage_tolerance",
                "defense_increase", "hp_increase", "endurance", "double_resist", "perfect_resist",
                "status_effect_resist", "incoming_heal", "healing_boost", "defense", "hp"
            },
            ["Shoulder"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "double_chance", "critical_damage_boost", "attack", "attack_increase", "critical_hit",
                "damage_tolerance", "critical_damage_tolerance", "weapon_damage_tolerance",
                "defense_increase", "hp_increase", "endurance", "double_resist",
                "status_effect_resist", "incoming_heal", "defense", "hp"
            },
            ["Torso"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "damage_boost", "perfect_chance", "attack", "attack_increase", "critical_hit",
                "defense_increase", "damage_tolerance", "weapon_damage_tolerance",
                "hp_increase", "endurance", "perfect_resist", "status_effect_resist",
                "incoming_heal", "healing_boost", "block", "defense", "hp"
            },
            ["Pants"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "attack_increase", "perfect_chance", "critical_hit", "attack",
                "damage_tolerance", "endurance", "defense_increase", "hp_increase",
                "perfect_resist", "critical_damage_tolerance", "weapon_damage_tolerance",
                "status_effect_resist", "defense", "hp"
            },
            ["Gloves"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "combat_speed", "perfect_chance", "attack", "accuracy", "critical_hit",
                "attack_increase", "perfect_resist", "damage_tolerance", "defense_increase",
                "status_effect_resist", "defense", "hp"
            },
            ["Boots"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "move_speed", "perfect_chance", "attack", "attack_increase", "critical_hit",
                "perfect_resist", "evasion", "damage_tolerance", "defense_increase",
                "hp_increase", "status_effect_resist", "defense", "hp"
            },
            ["Cape"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "double_chance", "attack_increase", "attack", "critical_damage_boost", "critical_hit",
                "critical_damage_tolerance", "damage_tolerance", "weapon_damage_tolerance",
                "double_resist", "endurance", "defense_increase", "hp_increase",
                "status_effect_resist", "defense", "hp"
            },
            ["Necklace"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "combat_speed", "attack", "critical_hit", "accuracy",
                "might", "precision", "intelligence", "willpower", "constitution", "dexterity",
                "hp", "defense", "block", "evasion", "critical_hit_resist", "healing_boost"
            },
            ["Earring"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "move_speed", "attack", "critical_hit", "accuracy",
                "might", "precision", "intelligence", "willpower", "constitution", "dexterity",
                "hp", "defense", "block", "evasion", "critical_hit_resist", "healing_boost"
            },
            ["Ring"] = new(StringComparer.OrdinalIgnoreCase)
            {
                // Rings roll base stats + Active Skill levels — NEVER Damage Boost, Boss Damage Boost, Weapon Damage Boost, or Multi-Hit!
                "attack", "critical_hit", "accuracy",
                "might", "precision", "intelligence", "willpower", "constitution", "dexterity",
                "hp", "defense", "block", "evasion", "critical_hit_resist"
            },
            ["Bracelet"] = new(StringComparer.OrdinalIgnoreCase)
            {
                // Bracelets roll exclusively from the 10 Empyrean Lord stats!
                "lord_destruction", "lord_wisdom", "lord_time", "lord_death", "lord_illusion",
                "lord_freedom", "lord_justice", "lord_life", "lord_destiny", "lord_space"
            },
            ["Belt"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "hp", "hp_increase", "defense", "defense_increase", "damage_tolerance",
                "endurance", "constitution", "status_effect_resist", "critical_hit_resist"
            },
            ["Amulet"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "attack", "critical_hit", "accuracy", "damage_tolerance", "hp", "defense"
            },
            ["Rune"] = new(StringComparer.OrdinalIgnoreCase)
        };

    private static readonly Dictionary<string, ClassMetaProfile> Profiles = BuildProfiles();

    public SoulResonanceService(ConfigStore? store = null)
    {
        _store = store;
    }

    // ==================== BILINGUAL DE <-> EN CANONICAL STAT NORMALIZER ====================

    /// <summary>
    /// Maps any PlayNC subStat ID, German label, or English label to a canonical stat key
    /// so DE and EN rolls are scored identically and never trigger cross-language duplicate rerolls
    /// (e.g. Kampftempo == Combat Speed -> "combat_speed", HardHit == Double Chance -> "double_chance",
    /// AGI == Precision -> "precision", distinct from DEX == Dexterity -> "dexterity").
    /// </summary>
    public static string CanonicalizeStat(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";

        var s = raw.Trim().ToLowerInvariant();
        // Strip numeric suffixes / percentages for clean matching (keep hyphenated words like "multi-hit", "status-effekt")
        int signIdx = s.IndexOfAny(new[] { '+', '-' });
        if (signIdx > 0 && signIdx + 1 < s.Length && char.IsDigit(s[signIdx + 1]))
            s = s[..signIdx].Trim();

        // 1. Direct PlayNC subStat IDs (100% unambiguous)
        switch (s)
        {
            case "str": return "might";
            case "dex": return "dexterity";
            case "agi": return "precision";
            case "int": return "intelligence";
            case "wis": return "willpower";
            case "con": return "constitution";

            // Empyrean Lord stats (Bracelets & Arcana main stats)
            case "destruction": return "lord_destruction";
            case "death": return "lord_death";
            case "wisdom": return "lord_wisdom";
            case "time": return "lord_time";
            case "illusion": return "lord_illusion";
            case "freedom": return "lord_freedom";
            case "justice": return "lord_justice";
            case "life": return "lord_life";
            case "destiny": return "lord_destiny";
            case "space": return "lord_space";

            // Combat / Weapon / Armor subStat IDs from live PlayNC API
            case "combatspeed":
            case "attackspeed":
            case "castspeed": return "combat_speed";
            case "movespeed": return "move_speed";
            case "amplifyweapondamage":
            case "weapondamageboost":
            case "weapondamage": return "weapon_damage_boost";
            case "amplifyalldamage":
            case "damageboost": return "damage_boost";
            case "amplifycriticaldamage":
            case "criticaldamageboost":
            case "critdamage": return "critical_damage_boost";
            case "decreasecriticaldamage":
            case "criticaldamagetolerance":
            case "criticaldamageresist": return "critical_damage_tolerance";
            case "decreaseweapondamage":
            case "weapondamagetolerance":
            case "weapondamageresist": return "weapon_damage_tolerance";
            case "decreasedamage":
            case "damagetolerance":
            case "damageresist": return "damage_tolerance";
            case "weaponfixingdamage":
            case "attack": return "attack";
            case "damageratio":
            case "attackincrease": return "attack_increase";
            case "defenseratio":
            case "defenseincrease": return "defense_increase";
            case "hpratio":
            case "hpincrease": return "hp_increase";
            case "hardhit":
            case "doublechance": return "double_chance";
            case "hardhitresist":
            case "doubleresist": return "double_resist";
            case "perfect":
            case "perfectchance": return "perfect_chance";
            case "perfectresist": return "perfect_resist";
            case "ironwall":
            case "endurance": return "endurance";
            case "ironwallpenetration":
            case "endurancepenetration": return "endurance_penetration";
            case "amplifyhphealget":
            case "incomingheal": return "incoming_heal";
            case "amplifyhphealgive":
            case "healingboost": return "healing_boost";
            case "additionalhitrate":
            case "multihitchance":
            case "multihit": return "multi_hit_chance";
            case "abnormalaccuracy":
            case "statuseffectchance": return "status_effect_chance";
            case "abnormalresist":
            case "statuseffectresist": return "status_effect_resist";
            case "weaponaccuracy":
            case "accuracy": return "accuracy";
            case "critical":
            case "criticalhit":
            case "critrate": return "critical_hit";
            case "criticalhitresist":
            case "critresist":
            case "criticalresist": return "critical_hit_resist";
            case "amplifybackattack":
            case "backattack":
            case "backattackdamage": return "back_attack";
            case "amplifyfrontattack":
            case "frontattack":
            case "frontattackdamage": return "front_attack";
            case "cooldowndecrease":
            case "cooldownreduction": return "cooldown_reduction";
            case "skilldamage":
            case "magicboost": return "skill_damage";
            case "pvpdamagetolerance":
            case "pvpdamageresist": return "pvp_damage_tolerance";
            case "pvpdamage":
            case "pvpdamageboost":
            case "pvpattack": return "pvp_damage";
            case "bossdamagetolerance":
            case "bossdamageresist": return "boss_damage_tolerance";
            case "bossdamage":
            case "bossdamageboost": return "boss_damage";
            case "pvedamagetolerance":
            case "pvedamageresist": return "pve_damage_tolerance";
            case "pvedamage":
            case "pvedamageboost":
            case "pveattack": return "pve_damage";
            case "block": return "block";
            case "evasion": return "evasion";
            case "defense": return "defense";
            case "hpmax": return "hp";
            case "mpmax": return "mp";
        }

        // 2. Empyrean Lord bilingual labels (Bracelets: "Destruction [Zikel]", "Zerstörung [Zikel]", etc.)
        if (ContainsAny(s, "zikel", "zerstörung", "destruction"))
            return "lord_destruction";
        if (ContainsAny(s, "triniel", "tod [", "death [") || s == "tod" || s == "death")
            return "lord_death";
        if (ContainsAny(s, "lumiel", "weisheit", "wisdom"))
            return "lord_wisdom";
        if (ContainsAny(s, "siel", "zeit [", "time [") || s == "zeit" || s == "time")
            return "lord_time";
        if (ContainsAny(s, "kaisinel", "illusion"))
            return "lord_illusion";
        if (ContainsAny(s, "vaizel", "freiheit", "freedom"))
            return "lord_freedom";
        if (ContainsAny(s, "nezekan", "gerechtigkeit", "justice"))
            return "lord_justice";
        if (ContainsAny(s, "yustiel", "leben [", "life [") || s == "leben" || s == "life")
            return "lord_life";
        if (ContainsAny(s, "marchutan", "schicksal", "destiny"))
            return "lord_destiny";
        if (ContainsAny(s, "israphel", "raum [", "space [") || s == "raum" || s == "space")
            return "lord_space";

        // 3. Most-specific bilingual compound rules BEFORE general keywords
        if (ContainsAny(s, "pvp-schadensresistenz", "pvp schadensresistenz", "pvp-schadenstoleranz", "pvp schadenstoleranz", "pvp damage tolerance", "pvp damage resist"))
            return "pvp_damage_tolerance";
        if (ContainsAny(s, "pvp-schaden", "pvp schaden", "pvp-angriff", "pvp damage", "pvp attack"))
            return "pvp_damage";

        if (ContainsAny(s, "boss-schadensresistenz", "boss schadensresistenz", "boss-schadenstoleranz", "boss schadenstoleranz", "boss damage tolerance", "boss damage resist"))
            return "boss_damage_tolerance";
        if (ContainsAny(s, "boss-schaden", "boss schaden", "boss-schadensverstärkung", "boss damage"))
            return "boss_damage";

        if (ContainsAny(s, "pve-schadensresistenz", "pve schadensresistenz", "pve-schadenstoleranz", "pve schadenstoleranz", "pve damage tolerance"))
            return "pve_damage_tolerance";
        if (ContainsAny(s, "pve-schaden", "pve schaden", "pve-angriff", "pve damage", "pve attack"))
            return "pve_damage";

        if (ContainsAny(s, "waffenschadensresistenz", "waffenschadenstoleranz", "weapon damage tolerance", "weapon damage resist"))
            return "weapon_damage_tolerance";
        if (ContainsAny(s, "waffenschaden", "waffenschadensverstärkung", "waffenschadensboost", "weapon damage"))
            return "weapon_damage_boost";

        if (ContainsAny(s, "kritische schadensresistenz", "krit. schadensresistenz", "kritische schadenstoleranz", "critical damage tolerance", "critical damage resist"))
            return "critical_damage_tolerance";
        if (ContainsAny(s, "kritischer schaden", "krit. schadensverstärkung", "kritische schadensverstärkung", "critical damage boost", "critical damage"))
            return "critical_damage_boost";

        if (ContainsAny(s, "doppelresistenz", "doppeltreffer-resistenz", "double resist", "hard hit resist"))
            return "double_resist";
        if (ContainsAny(s, "doppelchance", "doppeltreffer", "double chance", "hard hit"))
            return "double_chance";

        if (ContainsAny(s, "perfekt-resistenz", "perfektionsresistenz", "perfect resist"))
            return "perfect_resist";
        if (ContainsAny(s, "perfekt-chance", "perfektchance", "perfektion", "perfect chance"))
            return "perfect_chance";

        if (ContainsAny(s, "ausdauerdurchdringung", "endurance penetration"))
            return "endurance_penetration";
        if (ContainsAny(s, "standhaftigkeit", "ausdauer", "endurance", "iron wall"))
            return "endurance";

        if (ContainsAny(s, "schadenstoleranz", "schadensresistenz", "schadensminderung", "damage tolerance"))
            return "damage_tolerance";

        if (ContainsAny(s, "fertigkeitsschaden", "skill-schaden", "skill damage", "magieschaden", "magic boost", "magic damage"))
            return "skill_damage";

        if (ContainsAny(s, "schadensverstärkung", "schadensboost", "schadenserhöhung", "damage boost"))
            return "damage_boost";

        if (ContainsAny(s, "kampftempo", "angriffstempo", "kampfgeschwindigkeit", "angriffsgeschwindigkeit", "zaubertempo", "zaubergeschwindigkeit", "combat speed", "combat / cast speed", "attack speed", "cast speed"))
            return "combat_speed";

        if (ContainsAny(s, "bewegungstempo", "bewegungsgeschwindigkeit", "move speed"))
            return "move_speed";

        if (ContainsAny(s, "mehrfachtreffer", "zusatztreffer", "multi-hit", "multihit"))
            return "multi_hit_chance";

        if (ContainsAny(s, "kritische trefferresistenz", "krit. trefferresistenz", "kritische resistenz", "critical hit resist", "crit resist"))
            return "critical_hit_resist";

        if (ContainsAny(s, "kritischer treffer", "kritische treffer", "kritisch", "critical hit", "critical", "crit rate"))
            return "critical_hit";

        if (ContainsAny(s, "status-effekt-resistenz", "statuseffekt-resistenz", "status-effekt resistenz", "statuseffekt resistenz", "status effect resist", "status resist"))
            return "status_effect_resist";

        if (ContainsAny(s, "status-effekt", "statuseffekt", "status effect"))
            return "status_effect_chance";

        if (ContainsAny(s, "rückenangriff", "rückangriff", "back attack"))
            return "back_attack";

        if (ContainsAny(s, "frontangriff", "frontalangriff", "front attack"))
            return "front_attack";

        if (ContainsAny(s, "abklingzeit", "cooldown"))
            return "cooldown_reduction";

        if (ContainsAny(s, "eingehende heilung", "erhaltene heilung", "incoming heal"))
            return "incoming_heal";

        if (ContainsAny(s, "heilungsverstärkung", "heilungsboost", "heilung", "healing"))
            return "healing_boost";

        if (ContainsAny(s, "angriffserhöhung", "angriffserhoehung", "attack increase"))
            return "attack_increase";

        if (ContainsAny(s, "verteidigungserhöhung", "verteidigungserhoehung", "defense increase"))
            return "defense_increase";

        if (ContainsAny(s, "lp-erhöhung", "tp-erhöhung", "hp increase"))
            return "hp_increase";

        if (ContainsAny(s, "genauigkeit", "treffsicherheit", "accuracy"))
            return "accuracy";

        if (ContainsAny(s, "precision", "präzision") || s == "agi" || s.StartsWith("agi "))
            return "precision";

        if (ContainsAny(s, "stärke", "might") || s == "str" || s.StartsWith("str "))
            return "might";

        if (ContainsAny(s, "geschick", "dexterity") || s == "dex" || s.StartsWith("dex "))
            return "dexterity";

        if (ContainsAny(s, "intelligenz", "intelligence") || s == "int" || s.StartsWith("int "))
            return "intelligence";

        if (ContainsAny(s, "willenskraft", "willpower") || s == "wis" || s.StartsWith("wis "))
            return "willpower";

        if (ContainsAny(s, "konstitution", "constitution") || s == "con" || s.StartsWith("con "))
            return "constitution";

        if (ContainsAny(s, "blocken", "block"))
            return "block";

        if (ContainsAny(s, "ausweichen", "evasion"))
            return "evasion";

        if (ContainsAny(s, "verteidigung", "abwehr", "defense"))
            return "defense";

        if (ContainsAny(s, "lebenspunkte", "trefferpunkte", "lebens", "max. tp", "max tp", "max hp") || s == "hp" || s.StartsWith("hp "))
            return "hp";

        if (ContainsAny(s, "mana", "stamina", "regen", "max. mp", "max mp") || s == "mp" || s.StartsWith("mp "))
            return "mp";

        if (ContainsAny(s, "angriff", "attack"))
            return "attack";

        return s;
    }

    private static bool ContainsAny(string haystack, params string[] needles)
    {
        foreach (var n in needles)
        {
            if (haystack.Contains(n, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static string LocalizeIdealLabel(string englishLabel, bool isDe)
    {
        if (!isDe) return englishLabel;
        return CanonicalizeStat(englishLabel) switch
        {
            "combat_speed" => "Kampftempo",
            "weapon_damage_boost" => "Waffenschaden",
            "damage_boost" => "Schadensverstärkung",
            "multi_hit_chance" => "Mehrfachtreffer",
            "double_chance" => "Doppelchance",
            "double_resist" => "Doppelresistenz",
            "perfect_chance" => "Perfekt-Chance",
            "perfect_resist" => "Perfekt-Resistenz",
            "critical_damage_boost" => "Krit. Schadensverstärkung",
            "critical_damage_tolerance" => "Krit. Schadenstoleranz",
            "weapon_damage_tolerance" => "Waffenschadenstoleranz",
            "critical_hit" => "Kritischer Treffer",
            "critical_hit_resist" => "Kritische Trefferresistenz",
            "attack" => "Angriff",
            "attack_increase" => "Angriffserhöhung (%)",
            "defense_increase" => "Verteidigungserhöhung (%)",
            "hp_increase" => "LP-Erhöhung (%)",
            "might" => "Stärke (STR)",
            "precision" => "Präzision (AGI)",
            "dexterity" => "Geschick (DEX)",
            "intelligence" => "Intelligenz (INT)",
            "willpower" => "Willenskraft (WIS)",
            "constitution" => "Konstitution (CON)",
            "endurance" => "Ausdauer (Endurance)",
            "incoming_heal" => "Eingehende Heilung",
            "damage_tolerance" => "Schadenstoleranz",
            "status_effect_chance" => "Status-Effekt-Chance",
            "status_effect_resist" => "Status-Effekt-Resistenz",
            "back_attack" => "Rückenangriff-Schaden",
            "front_attack" => "Frontangriff-Schaden",
            "accuracy" => "Genauigkeit",
            "cooldown_reduction" => "Abklingzeitverringerung",
            "healing_boost" => "Heilungsverstärkung",
            "block" => "Blocken",
            "defense" => "Verteidigung",
            "evasion" => "Ausweichen",
            "move_speed" => "Bewegungstempo",
            "hp" => "LP (HP)",
            "lord_destruction" => "Zerstörung [Zikel]",
            "lord_wisdom" => "Weisheit [Lumiel]",
            "lord_time" => "Zeit [Siel]",
            "lord_death" => "Tod [Triniel]",
            "lord_illusion" => "Illusion [Kaisinel]",
            "lord_freedom" => "Freiheit [Vaizel]",
            "lord_justice" => "Gerechtigkeit [Nezekan]",
            "lord_life" => "Leben [Yustiel]",
            "lord_destiny" => "Schicksal [Marchutan]",
            "lord_space" => "Raum [Israphel]",
            _ => englishLabel
        };
    }

    private bool ResolveIsDe(string? langOverride)
    {
        var effective = !string.IsNullOrWhiteSpace(langOverride)
            ? langOverride
            : (_store?.GetSettings().Language ?? "en");
        return effective.Trim().StartsWith("de", StringComparison.OrdinalIgnoreCase);
    }

    // ==================== MAIN EVALUATION ====================

    public SoulResonanceReportDto Evaluate(CharacterDetailDto character, string mode = "pve", string? lang = null)
    {
        character ??= new CharacterDetailDto();
        var equipmentList = character.Equipment ?? new List<EquipmentSlotDto>();
        var arcanaList = character.Arcanas ?? new List<EquipmentSlotDto>();

        var normalizedMode = NormalizeMode(mode);
        var cls = NormalizeClassName(character.ClassName);
        var profile = Profiles.GetValueOrDefault(cls) ?? Profiles["Gladiator"];
        var isPvp = normalizedMode == "pvp";
        var isDe = ResolveIsDe(lang);
        var weights = isPvp ? profile.PvpWeights : profile.PveWeights;
        var canonicalWeights = isPvp ? profile.CanonicalPvpWeights : profile.CanonicalPveWeights;

        var pieces = new List<PieceResonanceDto>();
        double weightedScoreSum = 0;
        double totalWeight = 0;
        double weightedPotentialSum = 0;

        foreach (var eq in equipmentList)
        {
            if (eq is null) continue;
            eq.BonusStats ??= new List<string>();
            eq.SubStats ??= new List<ItemSubStatDto>();
            eq.SubSkills ??= new List<ArcanaSkillBonusDto>();
            eq.MainStats ??= new List<ItemStatLineDto>();
            eq.Manastones ??= new List<string>();

            var isClashRune = IsClashRune(eq);
            var slotKind = ClassifySlot(eq.Slot ?? "", eq.SlotPos, eq.ItemName);
            var slotWeight = GetSlotImpactWeight(slotKind);
            var isFixedProgressionItem = !isClashRune && IsFixedProgressionSlot(eq, slotKind);
            var maxEnchant = ResolveMaxEnchantLevel(eq, slotKind, isClashRune, isFixedProgressionItem);

            PieceResonanceDto pieceDto;
            int score;
            int potential;

            if (isClashRune)
            {
                var (runeScore, runePotential, runeUpgradeType, runeRec, runeImpact) =
                    EvaluateClashRune(eq, slotWeight, maxEnchant, isDe);
                score = runeScore;
                potential = runePotential;

                pieceDto = new PieceResonanceDto
                {
                    Slot = eq.Slot ?? "",
                    SlotPos = eq.SlotPos,
                    ItemName = eq.ItemName ?? "",
                    Rarity = eq.Rarity ?? "Unique",
                    IconUrl = eq.IconUrl ?? "",
                    EnchantLevel = eq.EnchantLevel,
                    ExceedLevel = eq.ExceedLevel,
                    Score = runeScore,
                    Tier = ResolveTier(runeScore),
                    Stars = ResolveStars(runeScore),
                    CurrentLines = new List<string>
                    {
                        isDe
                            ? "Nur verstärkbar (+Enchant, nicht umrollbar)"
                            : "Enchant-only Rune (not rerollable)"
                    },
                    IdealLines = new List<string>
                    {
                        isDe
                            ? $"Verstärkungsziel: +10 / +{maxEnchant} (Nur Enchant)"
                            : $"Enchant Target: +10 / +{maxEnchant} (Enchant Only)"
                    },
                    Recommendation = runeRec,
                    IsRerollable = false,
                    UpgradeType = runeUpgradeType,
                    PriorityImpact = runeImpact,
                    MaxEnchantLevel = maxEnchant,
                    SoulBindRate = 0
                };
            }
            else if (isFixedProgressionItem)
            {
                var (fixedScore, fixedPotential, fixedUpgradeType, fixedRec, fixedImpact) =
                    EvaluateFixedProgressionPiece(eq, slotKind, slotWeight, maxEnchant, isDe);
                score = fixedScore;
                potential = fixedPotential;

                var fixedLines = eq.MainStats
                    .Where(ms => ms is not null && !string.IsNullOrWhiteSpace(ms.Name) && !ms.IsExceed)
                    .Take(4)
                    .Select(ms =>
                    {
                        var extra = !string.IsNullOrWhiteSpace(ms.Extra) && ms.Extra != "0" && ms.Extra != "0%"
                            ? $" (+{ms.Extra})"
                            : "";
                        return $"{ms.Name} {ms.Value}{extra}";
                    })
                    .ToList();

                if (fixedLines.Count == 0)
                {
                    fixedLines.Add(isDe
                        ? "Festes Quest-Item (Nur Verstärkung / Stoffumwandlung)"
                        : "Fixed progression item (Enchant / Substance Morph only)");
                }

                pieceDto = new PieceResonanceDto
                {
                    Slot = eq.Slot ?? "",
                    SlotPos = eq.SlotPos,
                    ItemName = eq.ItemName ?? "",
                    Rarity = eq.Rarity ?? "Unique",
                    IconUrl = eq.IconUrl ?? "",
                    EnchantLevel = eq.EnchantLevel,
                    ExceedLevel = eq.ExceedLevel,
                    Score = fixedScore,
                    Tier = ResolveTier(fixedScore),
                    Stars = ResolveStars(fixedScore),
                    CurrentLines = fixedLines,
                    IdealLines = new List<string>
                    {
                        isDe
                            ? $"Feste Werte — Verstärkungsziel: +{maxEnchant} (Kein Soul-Binding-Reroll)"
                            : $"Fixed Stats — Enchant Target: +{maxEnchant} (Not Rerollable)"
                    },
                    Recommendation = fixedRec,
                    IsRerollable = false,
                    UpgradeType = fixedUpgradeType,
                    PriorityImpact = fixedImpact,
                    MaxEnchantLevel = maxEnchant,
                    SoulBindRate = eq.SoulBindRate
                };
            }
            else
            {
                var idealLinesEn = GetIdealLines(profile, slotKind, isPvp);
                var idealLinesLocalized = idealLinesEn.Select(l => LocalizeIdealLabel(l, isDe)).ToArray();

                var eval = EvaluatePiece(
                    eq, profile, weights, canonicalWeights, slotKind, slotWeight, maxEnchant, idealLinesEn, isPvp, isDe);
                score = eval.Score;
                potential = eval.Potential;

                var currentDisplayLines = new List<string>();
                if (eq.BonusStats.Count > 0)
                    currentDisplayLines.AddRange(eq.BonusStats);
                else if (eq.SubStats.Count > 0)
                {
                    foreach (var st in eq.SubStats.Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Name)))
                    {
                        currentDisplayLines.Add(string.IsNullOrWhiteSpace(st.Value)
                            ? st.Name
                            : $"{st.Name} {(st.Value.StartsWith('+') || st.Value.StartsWith('-') ? "" : "+")}{st.Value}");
                    }
                }

                foreach (var sk in eq.SubSkills.Where(s => s is not null && !string.IsNullOrWhiteSpace(s.SkillName)))
                {
                    currentDisplayLines.Add($"{sk.SkillName} +{sk.BonusLevel}");
                }

                if (currentDisplayLines.Count == 0)
                {
                    currentDisplayLines.Add(isDe
                        ? "Keine Soul-Binding-Daten geladen"
                        : "No Soul Binding lines loaded");
                }

                pieceDto = new PieceResonanceDto
                {
                    Slot = eq.Slot ?? "",
                    SlotPos = eq.SlotPos,
                    ItemName = eq.ItemName ?? "",
                    Rarity = eq.Rarity ?? "Unique",
                    IconUrl = eq.IconUrl ?? "",
                    EnchantLevel = eq.EnchantLevel,
                    ExceedLevel = eq.ExceedLevel,
                    Score = eval.Score,
                    Tier = ResolveTier(eval.Score),
                    Stars = ResolveStars(eval.Score),
                    CurrentLines = currentDisplayLines,
                    IdealLines = idealLinesLocalized.ToList(),
                    Recommendation = eval.Recommendation,
                    IsRerollable = true,
                    UpgradeType = eval.UpgradeType,
                    PriorityImpact = eval.PriorityImpact,
                    MaxEnchantLevel = maxEnchant,
                    SoulBindRate = eval.EffectiveBindRate
                };
            }

            pieces.Add(pieceDto);

            weightedScoreSum += score * slotWeight;
            weightedPotentialSum += potential * slotWeight;
            totalWeight += slotWeight;
        }

        int overallScore = totalWeight > 0
            ? (int)Math.Clamp(Math.Round(weightedScoreSum / totalWeight), 0, 100)
            : 0;

        int potentialScore = totalWeight > 0
            ? (int)Math.Clamp(Math.Round(weightedPotentialSum / totalWeight), overallScore, 100)
            : Math.Min(100, overallScore + 15);

        // Sort Aion 2 Index upgrade priority by highest CP/DPS PriorityImpact (Clash Runes & fixed items weighted lowest)
        var upgradePriority = pieces
            .OrderByDescending(p => p.PriorityImpact)
            .ThenByDescending(p => p.IsRerollable ? 1 : 0)
            .ThenBy(p => p.Score)
            .Take(6)
            .ToList();

        var arcanaAdvice = EvaluateArcanas(arcanaList, profile, isPvp, isDe);
        var rerollGuide = BuildRerollGuide(profile, isPvp, character, isDe);

        return new SoulResonanceReportDto
        {
            Mode = normalizedMode,
            ClassName = cls,
            OverallScore = overallScore,
            PotentialScore = potentialScore,
            Tier = ResolveTier(overallScore),
            Pieces = pieces,
            UpgradePriority = upgradePriority,
            ArcanaAdvice = arcanaAdvice,
            StatRerollGuide = rerollGuide
        };
    }

    public object GetClassMetaGuide(string className, string mode = "pve", int level = 45, string? lang = null)
    {
        var normalizedMode = NormalizeMode(mode);
        var cls = NormalizeClassName(className);
        var profile = Profiles.GetValueOrDefault(cls) ?? Profiles["Gladiator"];
        var isPvp = normalizedMode == "pvp";
        var isDe = ResolveIsDe(lang);
        var clampedLevel = Math.Clamp(level, 1, 65);
        var availableSkillPoints = Math.Max(0, clampedLevel * 4 + 20);

        var stones = isPvp ? profile.ManastonesPvp : profile.ManastonesPve;
        var slotRerolls = new[]
        {
            new
            {
                slot = isDe ? "Hauptwaffe & Nebenhand (Guard)" : "Main Weapon & Guard",
                idealLines = GetIdealLines(profile, "MainHand", isPvp).Select(x => LocalizeIdealLabel(x, isDe)).ToArray(),
                manastones = stones
            },
            new
            {
                slot = isDe ? "Helm / Schultern / Umhang" : "Helmet / Shoulders / Cape",
                idealLines = GetIdealLines(profile, "Shoulder", isPvp).Select(x => LocalizeIdealLabel(x, isDe)).ToArray(),
                manastones = stones
            },
            new
            {
                slot = isDe ? "Brust / Hose / Handschuhe / Stiefel" : "Torso / Pants / Gloves / Boots",
                idealLines = new[]
                {
                    LocalizeIdealLabel(GetIdealLines(profile, "Torso", isPvp).FirstOrDefault() ?? "Damage Boost", isDe),
                    LocalizeIdealLabel(GetIdealLines(profile, "Gloves", isPvp).FirstOrDefault() ?? "Combat Speed", isDe),
                    LocalizeIdealLabel(GetIdealLines(profile, "Pants", isPvp).Skip(1).FirstOrDefault() ?? "Perfect Chance", isDe),
                    LocalizeIdealLabel(GetIdealLines(profile, "Boots", isPvp).FirstOrDefault() ?? "Move Speed", isDe)
                }.Distinct().ToArray(),
                manastones = stones
            },
            new
            {
                slot = isDe ? "Halskette / Ohrringe / Ringe" : "Necklace / Earrings / Rings",
                idealLines = GetIdealLines(profile, "Necklace", isPvp)
                    .Concat(GetIdealLines(profile, "Ring", isPvp))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(5)
                    .Select(x => LocalizeIdealLabel(x, isDe))
                    .ToArray(),
                manastones = new[] { stones[0], isPvp ? "Critical Hit / Accuracy Soulstone" : "Attack / Crit Damage Soulstone" }
            },
            new
            {
                slot = isDe ? "Armbänder (Empyrean-Lord-Stats)" : "Bracelets (Empyrean Lord Stats)",
                idealLines = GetIdealLines(profile, "Bracelet", isPvp).Select(x => LocalizeIdealLabel(x, isDe)).ToArray(),
                manastones = new[] { stones[0], isPvp ? "Critical Hit Resist / Accuracy Soulstone" : "Attack / Critical Hit Soulstone" }
            }
        };

        return new
        {
            className = cls,
            mode = normalizedMode,
            level = clampedLevel,
            availableSkillPoints,
            role = profile.Role,
            primaryStat = profile.PrimaryStat,
            recommendedTheostone = isPvp ? profile.RecommendedTheostonePvp : profile.RecommendedTheostonePve,
            statPriority = (isPvp ? profile.PvpPriority : profile.PvePriority).Select(x => LocalizeIdealLabel(x, isDe)).ToArray(),
            slotRerolls,
            bestArcanaSets = isPvp ? profile.BestArcanaSetsPvp : profile.BestArcanaSetsPve,
            targetArcanaSkills = isPvp ? profile.TargetArcanaSkillsPvp : profile.TargetArcanaSkillsPve
        };
    }

    // ==================== PIECE SCORING (AION 2 INDEX ALIGNED) ====================

    private readonly record struct PieceEvaluationResult(
        int Score,
        int Potential,
        string UpgradeType,
        string Recommendation,
        double PriorityImpact,
        int EffectiveBindRate);

    private static bool IsFixedProgressionSlot(EquipmentSlotDto eq, string slotKind)
    {
        if (slotKind is not ("Belt" or "Amulet"))
            return false;

        // Noble Belt (slotPos 17) and Revelation / Fierce Battle Amulet (slotPos 22) have fixed mainStats and zero Soul Binding subStats
        bool hasSubStats = (eq.SubStats is { Count: > 0 }) || (eq.BonusStats is { Count: > 0 });
        if (!hasSubStats)
            return true;

        var name = (eq.ItemName ?? "").Trim();
        return name.Contains("Noble Belt", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Revelation Amulet", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Fierce Battle Amulet", StringComparison.OrdinalIgnoreCase);
    }

    private static int ResolveMaxEnchantLevel(EquipmentSlotDto eq, string slotKind, bool isClashRune, bool isFixedProgressionItem)
    {
        if (isClashRune)
            return eq.EnchantLevel > 15 ? 20 : 15;

        if (isFixedProgressionItem)
            return eq.EnchantLevel > 10 ? 15 : 10;

        if (string.Equals(eq.Rarity, "Heroic", StringComparison.OrdinalIgnoreCase) || eq.EnchantLevel > 15)
            return 20;

        return 15;
    }

    private static (int Score, int Potential, string UpgradeType, string Recommendation, double PriorityImpact) EvaluateClashRune(
        EquipmentSlotDto eq,
        double slotWeight,
        int maxEnchant,
        bool isDe)
    {
        int clampedEnchant = Math.Clamp(eq.EnchantLevel, 0, 20);
        // Score Clash Runes strictly on Enchant Level (0..15/20) + Rarity — NEVER on Soul Binding lines!
        double enchantPts = clampedEnchant <= 15
            ? (clampedEnchant / 15.0) * 58.0
            : 58.0 + ((clampedEnchant - 15) / 5.0) * 5.0;

        double rarityPts = (eq.Rarity ?? "").ToLowerInvariant() switch
        {
            "heroic" => 20.0,
            "unique" => 17.0,
            "special" or "legend" => 14.0,
            "rare" => 10.0,
            _ => 6.0
        };

        // Base ownership floor (22) + Enchant (0..63) + Rarity (6..20)
        int score = (int)Math.Clamp(Math.Round(22.0 + enchantPts + rarityPts), 0, 100);
        int potential = (int)Math.Clamp(Math.Round(22.0 + 58.0 + rarityPts), score, 100);

        bool isHighlyEnchanted = clampedEnchant >= 15;
        string upgradeType = isHighlyEnchanted ? "Optimal" : "EnchantOnly";

        // Lower Aion 2 Index priority weight (0.45 * 0.70 enchant-only scaling) so Clash Runes never top weapons/accessories
        double priorityImpact = isHighlyEnchanted
            ? 0.0
            : Math.Round((100 - score) * slotWeight * 0.70, 1);

        string recommendation;
        if (isHighlyEnchanted)
        {
            recommendation = isDe
                ? $"Optimal — Clash Rune ist maximal verstärkt (+{clampedEnchant})."
                : $"Optimal — Clash Rune is highly enchanted (+{clampedEnchant}).";
        }
        else if (clampedEnchant < 10)
        {
            recommendation = isDe
                ? $"Nur verstärkbar (+{clampedEnchant} → +10 / +{maxEnchant}): Mit übrigen Verstärkungssteinen nach Hauptwaffe & Accessoires verbessern."
                : $"Enchant Only (+{clampedEnchant} → +10 / +{maxEnchant}): Enhance with spare Enchant Stones after Main Weapon & Accessories.";
        }
        else
        {
            recommendation = isDe
                ? $"Nur verstärkbar (+{clampedEnchant} → +{maxEnchant}): Solide Runenstufe — nach Kernausrüstung schrittweise auf +{maxEnchant} verstärken."
                : $"Enchant Only (+{clampedEnchant} → +{maxEnchant}): Solid Rune level — push toward +{maxEnchant} after core gear upgrades.";
        }

        return (score, potential, upgradeType, recommendation, priorityImpact);
    }

    private static (int Score, int Potential, string UpgradeType, string Recommendation, double PriorityImpact) EvaluateFixedProgressionPiece(
        EquipmentSlotDto eq,
        string slotKind,
        double slotWeight,
        int maxEnchant,
        bool isDe)
    {
        int clampedEnchant = Math.Clamp(eq.EnchantLevel, 0, Math.Max(10, maxEnchant));
        double enchantRatio = Math.Min(1.0, clampedEnchant / (double)Math.Max(1, maxEnchant));
        double enchantPts = enchantRatio * 56.0;

        double rarityPts = (eq.Rarity ?? "").ToLowerInvariant() switch
        {
            "heroic" => 22.0,
            "unique" => 19.0,
            "special" or "legend" => 15.0,
            "rare" => 11.0,
            _ => 7.0
        };

        // Base ownership (22) + Enchant (0..56) + Rarity (7..22) = up to 100
        int score = (int)Math.Clamp(Math.Round(22.0 + enchantPts + rarityPts), 0, 100);
        int potential = (int)Math.Clamp(Math.Round(22.0 + 56.0 + Math.Max(rarityPts, 19.0)), score, 100);

        bool isMaxed = clampedEnchant >= maxEnchant;
        string upgradeType = isMaxed ? "Optimal" : "EnchantOnly";
        double priorityImpact = isMaxed ? 0.0 : Math.Round((100 - score) * slotWeight * 0.65, 1);

        var slotLabel = slotKind == "Belt"
            ? (isDe ? "Gürtel" : "Belt")
            : (isDe ? "Amulett" : "Amulet");

        string recommendation = isMaxed
            ? (isDe
                ? $"Optimal — Festes {slotLabel}-Quest-Item auf +{clampedEnchant} (kein Soul-Binding-Reroll möglich; über Stoffumwandlung auf höhere Seltenheit aufwerten)."
                : $"Optimal — Fixed progression {slotLabel} at +{clampedEnchant} (not Soul-Bind rerollable; upgrade tier via Substance Morph).")
            : (isDe
                ? $"Festes {slotLabel}-Item (nicht umrollbar): Enchant +{clampedEnchant} → +{maxEnchant} pushen und Seltenheit über Stoffumwandlung aufwerten."
                : $"Fixed {slotLabel} item (not rerollable): Push Enchant +{clampedEnchant} → +{maxEnchant} and upgrade tier via Substance Morph.");

        return (score, potential, upgradeType, recommendation, priorityImpact);
    }

    private static PieceEvaluationResult EvaluatePiece(
        EquipmentSlotDto eq,
        ClassMetaProfile profile,
        Dictionary<string, double> weights,
        Dictionary<string, double> canonicalWeights,
        string slotKind,
        double slotWeight,
        int maxEnchant,
        string[] idealLinesEn,
        bool isPvp,
        bool isDe)
    {
        // 1. Enchant score (0..18) + Exceed / Amplification (0..12)
        double enchantPts = Math.Min(maxEnchant, Math.Max(0, eq.EnchantLevel)) / (double)Math.Max(1, maxEnchant) * 18.0;
        double exceedPts = Math.Min(5, Math.Max(0, eq.ExceedLevel)) / 5.0 * 12.0;

        // 2. Rarity score (0..8)
        double rarityPts = (eq.Rarity ?? "").ToLowerInvariant() switch
        {
            "heroic" => 8.0,
            "unique" => 6.4,
            "special" or "legend" => 4.6,
            "rare" => 2.8,
            _ => 1.5
        };

        // 3. Soul Bind Rate score (0..7)
        // Note: PlayNC often returns soulBindRate=0 on Heroic/some items even when fully bound with subStats.
        bool hasAnySubData = eq.SubStats.Count > 0 || eq.BonusStats.Count > 0 || eq.SubSkills.Count > 0;
        int effectiveBindRate = eq.SoulBindRate > 0
            ? Math.Clamp(eq.SoulBindRate, 0, 100)
            : (hasAnySubData ? 92 : 50);
        double bindPts = (effectiveBindRate / 100.0) * 7.0;

        // 4. Manastones / Soulstones & Theostone bonus (0..5)
        double socketPts = 0;
        if (eq.Manastones.Count >= 4) socketPts += 3.0;
        else if (eq.Manastones.Count >= 2) socketPts += 2.0;
        else if (eq.Manastones.Count == 1) socketPts += 1.0;

        bool isMainHand = slotKind == "MainHand";
        if (isMainHand)
            socketPts += !string.IsNullOrWhiteSpace(eq.TheostoneName) ? 2.0 : 0.0;
        else
            socketPts += eq.Manastones.Count > 0 ? 2.0 : 0.5;
        socketPts = Math.Min(5.0, socketPts);

        // 5. Soul Binding subStats line evaluation (0..50)
        var idealCanonSet = idealLinesEn.Select(CanonicalizeStat).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scoredLines = new List<(string Line, string CanonicalId, double Weight)>();

        if (eq.SubStats is { Count: > 0 })
        {
            foreach (var st in eq.SubStats)
            {
                if (st is null || string.IsNullOrWhiteSpace(st.Name)) continue;
                var displayLine = string.IsNullOrWhiteSpace(st.Value)
                    ? st.Name
                    : $"{st.Name} {(st.Value.StartsWith('+') || st.Value.StartsWith('-') ? "" : "+")}{st.Value}";

                var canon = !string.IsNullOrWhiteSpace(st.Id) ? CanonicalizeStat(st.Id) : CanonicalizeStat(st.Name);
                if (string.IsNullOrWhiteSpace(canon) ||
                    (!string.IsNullOrWhiteSpace(st.Id) && canon.Equals(st.Id.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    canon = CanonicalizeStat(st.Name);
                }

                double w = ScoreStatLine(displayLine, canon, slotKind, idealCanonSet, weights, canonicalWeights, profile, isPvp);
                scoredLines.Add((displayLine, canon, w));
            }
        }
        else
        {
            var realSubStats = eq.BonusStats
                .Where(s => !string.IsNullOrWhiteSpace(s) &&
                            !s.StartsWith("Amplify", StringComparison.OrdinalIgnoreCase) &&
                            !s.StartsWith("Soul Bound", StringComparison.OrdinalIgnoreCase) &&
                            !s.StartsWith("Soulstone Slot", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var line in realSubStats)
            {
                var canon = CanonicalizeStat(line);
                double w = ScoreStatLine(line, canon, slotKind, idealCanonSet, weights, canonicalWeights, profile, isPvp);
                scoredLines.Add((line, canon, w));
            }
        }

        // Account for rolled Skill Level lines (Active Skills on Rings; Passive Skills on Armor/Necklace/Earrings)
        int skillLineCount = eq.SubSkills.Count(s => s is not null && !string.IsNullOrWhiteSpace(s.SkillName));
        int totalSoulLines = scoredLines.Count + skillLineCount;

        double subStatPts;
        if (scoredLines.Count > 0)
        {
            double avgWeight = scoredLines.Average(x => x.Weight);
            // Skill lines are valuable Soul Binding lines on Rings/Earrings/Necklace/Armor (typically 0.86 avg quality)
            double combinedAvg = skillLineCount > 0
                ? ((avgWeight * scoredLines.Count) + (0.86 * skillLineCount)) / totalSoulLines
                : avgWeight;
            double countFactor = Math.Min(1.0, totalSoulLines / 4.0);
            subStatPts = (combinedAvg * 44.0) + (countFactor * 6.0);
        }
        else if (skillLineCount > 0)
        {
            double countFactor = Math.Min(1.0, skillLineCount / 3.0);
            subStatPts = (0.85 * 44.0) + (countFactor * 6.0);
        }
        else
        {
            subStatPts = 24.0;
        }

        int finalScore = (int)Math.Clamp(Math.Round(enchantPts + exceedPts + rarityPts + bindPts + socketPts + subStatPts), 0, 100);
        double potentialRaw = 18.0 + Math.Max(exceedPts, 9.6) + rarityPts + 7.0 + 5.0 + Math.Max(subStatPts, 45.0);
        int potentialScore = (int)Math.Clamp(Math.Round(potentialRaw), finalScore, 100);

        // Determine Aion 2 Index primary UpgradeType: SoulBindReroll | EnchantOnly | Exceed | Socket | Optimal
        bool hasWeakRerollLine = scoredLines.Any(l => l.Weight < 0.56 && !idealCanonSet.Contains(l.CanonicalId));
        bool missingMainTheostone = isMainHand && string.IsNullOrWhiteSpace(eq.TheostoneName);

        double rerollGap = (50.0 - subStatPts) + (7.0 - bindPts);
        double enchantGap = 18.0 - enchantPts;
        double exceedGap = eq.EnchantLevel >= maxEnchant ? (12.0 - exceedPts) : 0.0;
        double socketGap = 5.0 - socketPts;

        string upgradeType;
        if (finalScore >= 90 && !hasWeakRerollLine && eq.EnchantLevel >= maxEnchant && !missingMainTheostone)
        {
            upgradeType = "Optimal";
        }
        else if (missingMainTheostone)
        {
            upgradeType = "Socket";
        }
        else if (hasWeakRerollLine || (rerollGap >= Math.Max(enchantGap, exceedGap) && rerollGap >= 11.0))
        {
            upgradeType = "SoulBindReroll";
        }
        else if (eq.EnchantLevel < maxEnchant && enchantGap >= exceedGap && enchantGap >= 3.0)
        {
            upgradeType = "EnchantOnly";
        }
        else if (eq.EnchantLevel >= maxEnchant && eq.ExceedLevel < 5 && exceedGap >= 3.5)
        {
            upgradeType = "Exceed";
        }
        else if (socketGap >= 2.0)
        {
            upgradeType = "Socket";
        }
        else if (finalScore >= 86)
        {
            upgradeType = "Optimal";
        }
        else
        {
            upgradeType = "SoulBindReroll";
        }

        // Compute Aion 2 Index CP/DPS gain weighting
        double rawImpact = (100 - finalScore) * slotWeight;
        if (missingMainTheostone)
            rawImpact += 14.0;
        if (upgradeType == "SoulBindReroll" && slotKind is "MainHand" or "SubHand" or "Necklace" or "Earring" or "Ring")
            rawImpact *= 1.12;
        else if (upgradeType == "Optimal")
            rawImpact *= 0.25;

        double priorityImpact = Math.Round(rawImpact, 1);

        string recommendation = BuildPieceRecommendation(
            eq, slotKind, scoredLines, idealLinesEn, profile, effectiveBindRate, finalScore, maxEnchant, upgradeType, isPvp, isDe);
        return new PieceEvaluationResult(finalScore, potentialScore, upgradeType, recommendation, priorityImpact, effectiveBindRate);
    }

    private static double ScoreStatLine(
        string line,
        string canonicalId,
        string slotKind,
        HashSet<string> idealCanonSet,
        Dictionary<string, double> weights,
        Dictionary<string, double> canonicalWeights,
        ClassMetaProfile profile,
        bool isPvp)
    {
        // 0. If this line is literally one of the slot's BiS ideal stats, guarantee strong weighting!
        if (!string.IsNullOrWhiteSpace(canonicalId) && idealCanonSet.Contains(canonicalId))
        {
            if (canonicalWeights.TryGetValue(canonicalId, out var wIdeal))
                return Math.Max(0.86, wIdeal);
            return 0.90;
        }

        // 1. Canonical match against class weights
        if (!string.IsNullOrWhiteSpace(canonicalId) &&
            canonicalWeights.TryGetValue(canonicalId, out var canonWeight))
        {
            return canonWeight;
        }

        // 2. Bracelet Empyrean Lord stat scoring (never penalize Lord stats as unknown!)
        if (slotKind == "Bracelet" || canonicalId.StartsWith("lord_", StringComparison.Ordinal))
        {
            return ScoreEmpyreanLordStat(canonicalId, profile, isPvp);
        }

        // 3. Fallback substring match against raw keywords
        var lower = line.ToLowerInvariant();
        double bestMatch = -1;
        foreach (var (keyword, weight) in weights)
        {
            if (lower.Contains(keyword))
            {
                if (weight > bestMatch)
                    bestMatch = weight;
            }
        }
        if (bestMatch >= 0)
            return bestMatch;

        // 4. Off-class primary stats are low value (NOTE: Precision/AGI is NEVER off-class for DPS — it gives Crit + Accuracy!)
        if (IsOffClassPrimaryStat(canonicalId, profile))
            return 0.14;

        // 5. Slot-contextual generic / defensive / utility lines
        return canonicalId switch
        {
            "double_chance" => 1.00,
            "perfect_chance" => profile.Archetype is "tank" or "healer" ? 0.65 : 0.92,
            "critical_damage_boost" => profile.Archetype is "tank" or "healer" ? 0.52 : 0.92,
            "attack_increase" => profile.Archetype is "tank" or "healer" ? 0.58 : 0.94,
            "attack" => profile.Archetype is "tank" or "healer" ? 0.62 : 0.88,
            "precision" => profile.Archetype is "tank" or "healer" ? 0.52 : 0.86,
            "move_speed" => slotKind is "Boots" or "Earring" ? (isPvp ? 0.92 : 0.82) : 0.62,
            "damage_tolerance" or "weapon_damage_tolerance" => isPvp || profile.Archetype is "tank" or "healer" ? 0.86 : 0.44,
            "critical_damage_tolerance" => isPvp || profile.Archetype is "tank" or "healer" ? 0.84 : 0.36,
            "double_resist" or "perfect_resist" => isPvp || profile.Archetype == "tank" ? 0.80 : 0.34,
            "endurance" => isPvp || profile.Archetype == "tank" ? 0.82 : 0.38,
            "defense_increase" or "defense" => profile.Archetype == "tank" ? 0.88 : (isPvp ? 0.56 : 0.32),
            "hp_increase" or "hp" => isPvp || profile.Archetype is "tank" or "healer" ? 0.82 : 0.42,
            "incoming_heal" => profile.Archetype == "tank" ? 0.78 : (isPvp ? 0.52 : 0.28),
            "block" or "evasion" => profile.Archetype == "tank" ? 0.90 : (isPvp ? 0.54 : 0.30),
            "dexterity" => isPvp || profile.Archetype == "tank" ? 0.58 : 0.30,
            "constitution" => isPvp || profile.Archetype is "tank" or "healer" ? 0.78 : 0.36,
            "mp" => profile.Archetype == "healer" ? 0.68 : 0.20,
            _ => 0.42
        };
    }

    private static double ScoreEmpyreanLordStat(string canonicalId, ClassMetaProfile profile, bool isPvp)
    {
        // Real PlayNC Empyrean Lord effects (verified directly from my-character.json):
        // Destruction [Zikel]: Attack +% + Perfect Resist
        // Wisdom [Lumiel]: MP Cost -% + Double Chance
        // Time [Siel]: Combat Speed +% + Double Resist
        // Death [Triniel]: Critical Hit +% + Restoration Penetration
        // Illusion [Kaisinel]: Cooldown -% + Endurance Penetration
        // Freedom [Vaizel]: Accuracy +% + Evasion +%
        // Justice [Nezekan]: Defense +% + Perfect Chance
        // Life [Yustiel]: HP +% + Restoration
        // Destiny [Marchutan]: MP +% + Endurance
        // Space [Israphel]: Move Speed +% + Block +%
        if (profile.Archetype == "tank")
        {
            return canonicalId switch
            {
                "lord_time" => 0.95,
                "lord_justice" => 0.94,
                "lord_life" => 0.92,
                "lord_illusion" => 0.90,
                "lord_destiny" => 0.84,
                "lord_space" => 0.84,
                "lord_destruction" => 0.78,
                "lord_freedom" => 0.72,
                "lord_wisdom" => 0.68,
                "lord_death" => 0.64,
                _ => 0.60
            };
        }

        if (profile.Archetype == "healer")
        {
            return canonicalId switch
            {
                "lord_time" => 0.98,
                "lord_illusion" => 0.96,
                "lord_life" => 0.94,
                "lord_wisdom" => 0.88,
                "lord_destiny" => 0.84,
                "lord_justice" => 0.80,
                "lord_space" => 0.74,
                "lord_freedom" => 0.68,
                "lord_destruction" => 0.56,
                "lord_death" => 0.54,
                _ => 0.55
            };
        }

        // DPS & Hybrid (Gladiator, Assassin, Ranger, Sorcerer, Spiritmaster, Chanter, Brawler)
        if (isPvp)
        {
            return canonicalId switch
            {
                "lord_time" => 1.00,
                "lord_destruction" => 0.96,
                "lord_illusion" => 0.94,
                "lord_wisdom" => 0.92,
                "lord_freedom" => 0.90,
                "lord_death" => 0.88,
                "lord_life" => 0.78,
                "lord_justice" => 0.74,
                "lord_space" => 0.76,
                "lord_destiny" => 0.66,
                _ => 0.60
            };
        }

        return canonicalId switch
        {
            "lord_destruction" => 1.00,
            "lord_wisdom" => 0.98,
            "lord_time" => 0.98,
            "lord_death" => 0.92,
            "lord_illusion" => 0.90,
            "lord_justice" => 0.78, // Perfect Chance!
            "lord_freedom" => 0.72,
            "lord_space" => 0.60,
            "lord_life" => 0.54,
            "lord_destiny" => 0.50,
            _ => 0.55
        };
    }

    private static bool IsOffClassPrimaryStat(string canonicalId, ClassMetaProfile profile)
    {
        // In Aion 2:
        // STR (Might) = Attack +0.1% (used by Physical classes: Gladiator, Templar, Assassin, Ranger, Chanter, Brawler)
        // INT (Intelligence) = Magic Attack (used by Magic classes: Sorcerer, Spiritmaster)
        // WIS (Willpower) = Healing / Magic support (used by Cleric, Chanter, Spiritmaster)
        // AGI (Precision) = Accuracy + Crit Hit (UNIVERSALLY GOOD for all DPS classes — NEVER off-class!)
        // DEX (Dexterity) = Evasion + Block + Crit Resist (defensive, handled cleanly above)
        // CON (Constitution) = HP +0.1% (defensive, handled cleanly above)
        return canonicalId switch
        {
            "might" => profile.Archetype is "dps_int" or "healer",
            "intelligence" => profile.Archetype is "dps_str" or "dps_agi" or "tank" or "hybrid",
            "willpower" => profile.Archetype is "dps_str" or "dps_agi" or "tank",
            _ => false
        };
    }

    private static string BuildPieceRecommendation(
        EquipmentSlotDto eq,
        string slotKind,
        List<(string Line, string CanonicalId, double Weight)> scoredLines,
        string[] idealLinesEn,
        ClassMetaProfile profile,
        int bindRate,
        int score,
        int maxEnchant,
        string upgradeType,
        bool isPvp,
        bool isDe)
    {
        var tips = new List<string>();
        var modeLabel = isPvp ? "PvP" : "PvE";
        var validPool = SlotValidPools.GetValueOrDefault(slotKind);
        var idealCanonSet = idealLinesEn.Select(CanonicalizeStat).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Guard: only ever recommend stats that are provably inside this slot's valid Aion 2 pool!
        bool IsValidForSlot(string targetEn)
        {
            if (validPool is null || validPool.Count == 0) return false;
            return validPool.Contains(CanonicalizeStat(targetEn));
        }

        if (scoredLines.Count == 0)
        {
            var topTargets = string.Join(", ", idealLinesEn.Where(IsValidForSlot).Take(3).Select(x => LocalizeIdealLabel(x, isDe)));
            if (!string.IsNullOrWhiteSpace(topTargets))
            {
                tips.Add(isDe
                    ? $"Deep-Sync oder Soul Binding prüfen — Ziel-Lines ({modeLabel}): {topTargets}."
                    : $"Run Deep Sync or check Soul Binding — target lines ({modeLabel}): {topTargets}.");
            }
        }
        else
        {
            var presentCanonIds = scoredLines
                .Select(l => l.CanonicalId)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Pick weakest line that is NOT already one of the slot's canonical ideal stats
            var rerollCandidate = scoredLines
                .Where(l => l.Weight < 0.56 && !idealCanonSet.Contains(l.CanonicalId))
                .OrderBy(l => l.Weight)
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(rerollCandidate.Line))
            {
                // Find the highest-priority VALID slot stat NOT already present on this piece
                var missingTargetEn = idealLinesEn.FirstOrDefault(target =>
                {
                    var targetCanon = CanonicalizeStat(target);
                    return IsValidForSlot(target) &&
                           !string.Equals(targetCanon, rerollCandidate.CanonicalId, StringComparison.OrdinalIgnoreCase) &&
                           !presentCanonIds.Contains(targetCanon);
                });

                if (missingTargetEn is not null)
                {
                    var localizedTarget = LocalizeIdealLabel(missingTargetEn, isDe);
                    tips.Add(isDe
                        ? $"Soul Binding Sync '{rerollCandidate.Line}' → Ziel: {localizedTarget} ({modeLabel})."
                        : $"Soul Binding Sync '{rerollCandidate.Line}' → Target: {localizedTarget} ({modeLabel}).");
                }
                else
                {
                    tips.Add(isDe
                        ? $"Alle Kern-Zielwerte ({modeLabel}) bereits vorhanden — schwache Zeile '{rerollCandidate.Line}' auf höheren Roll optimieren."
                        : $"All core target stats ({modeLabel}) are already present — optimize weak line '{rerollCandidate.Line}' for a higher roll.");
                }
            }
            else if (score >= 78)
            {
                tips.Add(isDe
                    ? $"Starke Soul-Binding-Lines ({modeLabel}) — behalten."
                    : $"Strong Soul Binding rolls ({modeLabel}) — keep as-is.");
            }
            else
            {
                var missingForBis = idealLinesEn
                    .Where(t => IsValidForSlot(t) && !presentCanonIds.Contains(CanonicalizeStat(t)))
                    .Take(2)
                    .Select(t => LocalizeIdealLabel(t, isDe))
                    .ToList();

                if (missingForBis.Count > 0)
                {
                    tips.Add(isDe
                        ? $"Solide Lines; für BiS optimiere auf {string.Join(" & ", missingForBis)}."
                        : $"Solid rolls; for BiS optimize toward {string.Join(" & ", missingForBis)}.");
                }
                else
                {
                    tips.Add(isDe
                        ? $"Sehr gute Stat-Kombination ({modeLabel}) — Werte über Soul Binding maximieren."
                        : $"Great stat combination ({modeLabel}) — maximize roll values via Soul Binding.");
                }
            }
        }

        if (eq.EnchantLevel < maxEnchant)
        {
            tips.Add(isDe
                ? $"Enchant +{eq.EnchantLevel} → +{maxEnchant} pushen."
                : $"Push Enchant +{eq.EnchantLevel} → +{maxEnchant}.");
        }
        else if (eq.ExceedLevel < 3 && (slotKind is "MainHand" or "SubHand" or "Helmet" or "Shoulder" or "Torso" or "Pants" or "Gloves" or "Boots" or "Cape"))
        {
            tips.Add(isDe
                ? $"Amplify/Exceed +{eq.ExceedLevel} → +3/+5 ausbauen."
                : $"Upgrade Amplify/Exceed +{eq.ExceedLevel} → +3/+5.");
        }

        if (bindRate < 85 && eq.SoulBindRate > 0)
        {
            tips.Add(isDe
                ? $"Soul Binding Rate {bindRate}% → auf 100% synchronisieren."
                : $"Sync Soul Binding Rate {bindRate}% → 100%.");
        }

        if (slotKind == "MainHand" && string.IsNullOrWhiteSpace(eq.TheostoneName))
        {
            var theo = isPvp ? profile.RecommendedTheostonePvp : profile.RecommendedTheostonePve;
            tips.Add(isDe
                ? $"Theostone fehlt → empfohlen: {theo}."
                : $"Missing Theostone → recommended: {theo}.");
        }
        else if (upgradeType == "Socket" && eq.Manastones.Count < 2)
        {
            var stones = isPvp ? profile.ManastonesPvp : profile.ManastonesPve;
            tips.Add(isDe
                ? $"Manastone-Sockel auffüllen → {string.Join(" / ", stones.Take(2))}."
                : $"Fill Manastone sockets → {string.Join(" / ", stones.Take(2))}.");
        }

        return string.Join(" ", tips);
    }

    // ==================== ARCANA EVALUATION ====================

    private static List<string> EvaluateArcanas(
        List<EquipmentSlotDto> arcanas,
        ClassMetaProfile profile,
        bool isPvp,
        bool isDe)
    {
        var advice = new List<string>();
        var modeLabel = isPvp ? "PvP" : "PvE";
        var targetSets = isPvp ? profile.BestArcanaSetsPvp : profile.BestArcanaSetsPve;
        var targetSkills = isPvp ? profile.TargetArcanaSkillsPvp : profile.TargetArcanaSkillsPve;

        if (arcanas is null || arcanas.Count == 0)
        {
            advice.Add(isDe
                ? $"Keine Arcanas ausgerüstet (0/6 Slots: {string.Join(", ", CanonicalArcanaSlots)}). Empfohlenes {modeLabel}-Setup: {targetSets[0]}."
                : $"No Arcanas equipped (0/6 slots: {string.Join(", ", CanonicalArcanaSlots)}). Recommended {modeLabel} setup: {targetSets[0]}.");
            advice.Add(isDe
                ? $"Ziel-Arcana-Skills für {profile.ClassName} ({modeLabel}): {string.Join(", ", targetSkills.Take(4))}."
                : $"Target Arcana skills for {profile.ClassName} ({modeLabel}): {string.Join(", ", targetSkills.Take(4))}.");
            return advice;
        }

        // Check missing slots out of 6
        var equippedPositions = arcanas.Where(a => a is not null).Select(a => a.SlotPos).ToHashSet();
        var missingSlotNames = new List<string>();
        for (int i = 0; i < CanonicalArcanaSlots.Length; i++)
        {
            int pos = 41 + i;
            if (!equippedPositions.Contains(pos) &&
                !arcanas.Any(a => a is not null && string.Equals(a.Slot, CanonicalArcanaSlots[i], StringComparison.OrdinalIgnoreCase)))
            {
                missingSlotNames.Add(CanonicalArcanaSlots[i]);
            }
        }

        if (missingSlotNames.Count > 0)
        {
            advice.Add(isDe
                ? $"Fehlende Arcana-Slots ({arcanas.Count}/6): {string.Join(", ", missingSlotNames)} — sofort füllen für 4+2 Set-Bonus!"
                : $"Missing Arcana slots ({arcanas.Count}/6): {string.Join(", ", missingSlotNames)} — fill immediately for the 4+2 set bonus!");
        }

        // Analyze Set Bonus Progress (4+2 meta)
        var setGroups = arcanas
            .Where(a => a is not null && !string.IsNullOrWhiteSpace(a.SetName))
            .GroupBy(a => a.SetName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new
            {
                Name = g.Key,
                Count = Math.Max(g.Count(), g.Max(x => x.SetEquippedCount)),
                Bonuses = g.SelectMany(x => x.SetBonuses ?? Enumerable.Empty<string>()).Distinct().ToList()
            })
            .OrderByDescending(g => g.Count)
            .ToList();

        if (setGroups.Count > 0)
        {
            var summary = string.Join(" + ", setGroups.Select(g => $"{g.Name} ({g.Count}pc)"));
            bool hasFourTwo = setGroups.Any(g => g.Count >= 4) && setGroups.Count(g => g.Count >= 2) >= 2;
            if (hasFourTwo)
            {
                advice.Add(isDe
                    ? $"Aktives 4+2 Arcana-Set: {summary} — optimale Set-Struktur aktiv! ({modeLabel} BiS-Ziel: {targetSets[0]})."
                    : $"Active 4+2 Arcana set: {summary} — optimal set structure active! ({modeLabel} BiS target: {targetSets[0]}).");
            }
            else if (setGroups.Any(g => g.Count >= 4))
            {
                advice.Add(isDe
                    ? $"Aktives Set: {summary} — 4er-Bonus aktiv! Ergänze die restlichen 2 Slots auf ein passendes 2er-Set für vollen 4+2 Bonus."
                    : $"Active set: {summary} — 4-piece bonus active! Complete the remaining 2 slots with a matching 2-piece set for full 4+2 value.");
            }
            else
            {
                advice.Add(isDe
                    ? $"Set-Fortschritt: {summary} — noch kein 4er-Set aktiv! Priorisiere 4 Teile von {targetSets[0]}."
                    : $"Set progress: {summary} — no 4-piece bonus active yet! Prioritize 4 pieces of {targetSets[0]}.");
            }
        }
        else
        {
            var inferredGroups = arcanas
                .Where(a => a is not null && !string.IsNullOrWhiteSpace(a.ItemName))
                .Select(a =>
                {
                    var idx = a.ItemName.IndexOf(" of ", StringComparison.OrdinalIgnoreCase);
                    return idx > 0 ? a.ItemName[(idx + 4)..].Trim() : a.ItemName;
                })
                .GroupBy(s => s, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .ToList();

            var inferredSummary = string.Join(" + ", inferredGroups.Select(g => $"{g.Key} ({g.Count()}pc)"));
            advice.Add(isDe
                ? $"Erkannte Arcana-Verteilung ({arcanas.Count}/6): {inferredSummary}. Ziel-Setup ({modeLabel}): {targetSets[0]}."
                : $"Detected Arcana distribution ({arcanas.Count}/6): {inferredSummary}. Target setup ({modeLabel}): {targetSets[0]}.");
        }

        // Check enchant levels (+5 target)
        var lowEnchants = arcanas.Where(a => a.EnchantLevel < 5).ToList();
        if (lowEnchants.Count > 0)
        {
            advice.Add(isDe
                ? $"Arcana-Enhancement ausbaufähig: {string.Join(", ", lowEnchants.Take(3).Select(a => $"{a.Slot} (+{a.EnchantLevel})"))} auf +5 bringen."
                : $"Arcana enhancement can be improved: upgrade {string.Join(", ", lowEnchants.Take(3).Select(a => $"{a.Slot} (+{a.EnchantLevel})"))} to +5.");
        }
        else
        {
            advice.Add(isDe
                ? "Alle ausgerüsteten Arcanas sind auf +5 maximal verstärkt."
                : "All equipped Arcanas are maximized at +5 enhancement.");
        }

        // Check rolled SubSkills against class target skills
        var allSubSkills = arcanas
            .Where(a => a?.SubSkills is not null)
            .SelectMany(a => a.SubSkills)
            .Where(s => s is not null && !string.IsNullOrWhiteSpace(s.SkillName))
            .ToList();
        if (allSubSkills.Count > 0)
        {
            var totalsBySkill = allSubSkills
                .GroupBy(s => s.SkillName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.BonusLevel), StringComparer.OrdinalIgnoreCase);

            var matchedTargets = targetSkills
                .Where(ts => totalsBySkill.Keys.Any(k => k.Contains(ts, StringComparison.OrdinalIgnoreCase)))
                .Select(ts =>
                {
                    var match = totalsBySkill.First(kv => kv.Key.Contains(ts, StringComparison.OrdinalIgnoreCase));
                    return $"{match.Key} (+{match.Value})";
                })
                .ToList();

            var missingTargets = targetSkills
                .Where(ts => !totalsBySkill.Keys.Any(k => k.Contains(ts, StringComparison.OrdinalIgnoreCase)))
                .Take(3)
                .ToList();

            if (matchedTargets.Count > 0)
            {
                advice.Add(isDe
                    ? $"Treffer bei Ziel-Arcana-Skills: {string.Join(", ", matchedTargets)}."
                    : $"Matched target Arcana skills: {string.Join(", ", matchedTargets)}.");
            }

            if (missingTargets.Count > 0)
            {
                advice.Add(isDe
                    ? $"Nächste Arcana-Skill-Ziele für {profile.ClassName} ({modeLabel}): {string.Join(", ", missingTargets)}."
                    : $"Next Arcana skill targets for {profile.ClassName} ({modeLabel}): {string.Join(", ", missingTargets)}.");
            }
        }
        else
        {
            advice.Add(isDe
                ? $"Ziel-Arcana-Skills ({profile.ClassName} {modeLabel}): {string.Join(", ", targetSkills.Take(4))}."
                : $"Target Arcana skills ({profile.ClassName} {modeLabel}): {string.Join(", ", targetSkills.Take(4))}.");
        }

        return advice;
    }

    private static List<string> BuildRerollGuide(ClassMetaProfile profile, bool isPvp, CharacterDetailDto character, bool isDe)
    {
        var prio = (isPvp ? profile.PvpPriority : profile.PvePriority).Select(x => LocalizeIdealLabel(x, isDe));
        var stones = isPvp ? profile.ManastonesPvp : profile.ManastonesPve;
        var theo = isPvp ? profile.RecommendedTheostonePvp : profile.RecommendedTheostonePve;
        var weaponIdeals = GetIdealLines(profile, "MainHand", isPvp).Take(4).Select(x => LocalizeIdealLabel(x, isDe));
        var ringIdeals = GetIdealLines(profile, "Ring", isPvp).Take(4).Select(x => LocalizeIdealLabel(x, isDe));
        var braceletIdeals = GetIdealLines(profile, "Bracelet", isPvp).Take(4).Select(x => LocalizeIdealLabel(x, isDe));
        var modeLabel = isPvp ? "PvP" : "PvE";

        if (isDe)
        {
            return new List<string>
            {
                $"Stat-Priorität ({profile.ClassName} · {modeLabel}): {string.Join(" > ", prio)}.",
                $"Waffe & Guard: {string.Join(", ", weaponIdeals)} (einzige Slots mit Waffenschaden & Mehrfachtreffer!).",
                $"Helm / Schultern / Umhang: Doppelchance (Double Chance) immer behalten! Brust: Schadensverstärkung & Perfekt-Chance. Handschuhe: Kampftempo. Stiefel: Bewegungstempo.",
                $"Ringe & Schmuck: {string.Join(", ", ringIdeals)} + aktive/passive Skill-Stufen (kein Boss- oder Waffenschaden auf Ringen!).",
                $"Armbänder (Empyrean-Lord-Stats): {string.Join(", ", braceletIdeals)}.",
                $"Gürtel (Noble Belt), Amulett (Revelation Amulet) & Clash Runes sind nicht umrollbar (nur +Enchant / Stoffumwandlung).",
                $"Manastones ({modeLabel}): {string.Join(" / ", stones)} · Theostone: {theo}.",
                character.ItemLevel > 0
                    ? $"Aktuelles Item Level: {character.ItemLevel:N0} · Combat Power: {character.CombatPower:N0} — erst Wunsch-Lines per Sync sichern, danach Bind Rate auf 100% ziehen."
                    : "Erst Wunsch-Lines per Soul Binding Sync sichern, danach Bind Rate auf 100% und Exceed +3/+5 ausbauen."
            };
        }

        return new List<string>
        {
            $"Stat Priority ({profile.ClassName} · {modeLabel}): {string.Join(" > ", prio)}.",
            $"Weapon & Guard: {string.Join(", ", weaponIdeals)} (exclusive Soul Binding slots for Weapon Damage Boost & Multi-Hit!).",
            $"Helmet / Shoulders / Cape: Always lock Double Chance! Torso: Damage Boost & Perfect Chance. Gloves: Combat Speed. Boots: Move Speed.",
            $"Rings & Jewelry: {string.Join(", ", ringIdeals)} + Active/Passive Skill levels (Rings never roll Weapon or Boss Damage Boost!).",
            $"Bracelets (Empyrean Lord Stats): {string.Join(", ", braceletIdeals)}.",
            $"Noble Belt, Revelation Amulet & Clash Runes are fixed / Enchant-Only (not Soul-Bind rerollable).",
            $"Manastones ({modeLabel}): {string.Join(" / ", stones)} · Theostone: {theo}.",
            character.ItemLevel > 0
                ? $"Current Item Level: {character.ItemLevel:N0} · Combat Power: {character.CombatPower:N0} — lock target lines via Sync first, then push Bind Rate to 100%."
                : "Lock target lines via Soul Binding Sync first, then push Bind Rate to 100% and Exceed +3/+5."
        };
    }

    // ==================== AUTHENTIC AION 2 RARITY TIERS & SLOT CLASSIFICATION ====================

    private static string NormalizeMode(string? mode) =>
        string.Equals(mode?.Trim(), "pvp", StringComparison.OrdinalIgnoreCase) ? "pvp" : "pve";

    public static string ResolveTier(int score) => score switch
    {
        >= 90 => "Heroic",
        >= 75 => "Unique",
        >= 60 => "Special",
        >= 40 => "Rare",
        _ => "Common"
    };

    public static int ResolveStars(int score) => score switch
    {
        >= 90 => 5,
        >= 75 => 4,
        >= 60 => 3,
        >= 40 => 2,
        _ => 1
    };

    public static bool IsClashRune(EquipmentSlotDto eq)
    {
        if (eq.SlotPos is 23 or 24)
            return true;

        var s = (eq.Slot ?? "").Trim().ToLowerInvariant();
        if (s is "rune1" or "rune2" || s.Contains("rune"))
            return true;

        var name = (eq.ItemName ?? "").Trim().ToLowerInvariant();
        if (name.Contains("clash rune") || name.Contains("kampfrune"))
            return true;

        // Avoid false positives on weapons like "Runeblade" in slotPos 1/2
        if (eq.SlotPos is not (1 or 2) &&
            (name.Equals("rune", StringComparison.Ordinal) ||
             name.StartsWith("rune ", StringComparison.Ordinal) ||
             name.EndsWith(" rune", StringComparison.Ordinal) ||
             name.Contains(" rune ", StringComparison.Ordinal) ||
             (eq.SlotPos >= 20 && name.Contains("rune", StringComparison.Ordinal))))
        {
            return true;
        }

        return false;
    }

    private static string ClassifySlot(string slot, int slotPos, string? itemName = null)
    {
        var s = (slot ?? "").Trim().ToLowerInvariant();
        var n = (itemName ?? "").Trim().ToLowerInvariant();

        // 1. Clash Runes (slotPos 23, 24)
        if (slotPos is 23 or 24 || s is "rune1" or "rune2" || s.Contains("rune") ||
            n.Contains("clash rune") || n.Contains("kampfrune") ||
            (slotPos >= 20 && n.Contains("rune")))
        {
            return "Rune";
        }

        // 2. Exact PlayNC SlotPos & slot name mapping (verified against live PlayNC my-character.json!)
        if (slotPos == 1 || s.Contains("main") || s.Contains("hauptwaffe") || (s.Contains("weapon") && !s.Contains("sub")))
            return "MainHand";
        if (slotPos == 2 || s.Contains("sub") || s.Contains("off") || s.Contains("guard") || s.Contains("shield") || s.Contains("nebenhand") || s.Contains("schild"))
            return "SubHand";
        if (slotPos == 3 || s.Contains("helm") || s.Contains("head") || s.Contains("kopf"))
            return "Helmet";
        if (slotPos == 4 || s.Contains("shoulder") || s.Contains("pauldron") || s.Contains("schulter"))
            return "Shoulder";
        if (slotPos == 5 || s.Contains("torso") || s.Contains("chest") || s.Contains("top") || s.Contains("brust") || s.Contains("breastplate"))
            return "Torso";
        if (slotPos == 6 || s.Contains("pant") || s.Contains("leg") || s.Contains("greave") || s.Contains("hose") || s.Contains("bein"))
            return "Pants";
        if (slotPos == 7 || s.Contains("glove") || s.Contains("hand") || s.Contains("gauntlet"))
            return "Gloves";
        if (slotPos == 8 || s.Contains("boot") || s.Contains("shoe") || s.Contains("feet") || s.Contains("stiefel") || s.Contains("schuh"))
            return "Boots";
        if (slotPos == 10 || s.Contains("neck") || s.Contains("halskette"))
            return "Necklace";
        if (slotPos is 11 or 12 || s.Contains("ear") || s.Contains("ohrring"))
            return "Earring";
        if (slotPos is 13 or 14 || s.Contains("ring"))
            return "Ring";
        if (slotPos is 15 or 16 || s.Contains("brace") || s.Contains("armband"))
            return "Bracelet";
        if (slotPos == 17 || s.Contains("belt") || s.Contains("gürtel") || s.Contains("waist"))
            return "Belt";
        if (slotPos == 19 || s.Contains("cape") || s.Contains("cloak") || s.Contains("umhang") || n.Contains("cloak") || n.Contains("cape"))
            return "Cape";
        if (slotPos == 22 || s.Contains("amulet") || s.Contains("amulett") || s.Contains("talisman") || s.Contains("charm") || n.Contains("amulet"))
            return "Amulet";

        return "Torso";
    }

    private static double GetSlotImpactWeight(string slotKind) => slotKind switch
    {
        "MainHand" => 1.60,
        "SubHand" => 1.30,
        "Necklace" => 1.20,
        "Ring" => 1.18,
        "Earring" => 1.15,
        "Bracelet" => 1.12,
        "Helmet" => 1.05,
        "Shoulder" => 1.05,
        "Cape" => 1.05,
        "Torso" => 1.00,
        "Gloves" => 0.98,
        "Pants" => 0.95,
        "Boots" => 0.92,
        "Belt" => 0.72,
        "Amulet" => 0.75,
        "Rune" => 0.45,
        _ => 0.95
    };

    private static string PrimaryStatDisplay(string canonKey) => canonKey switch
    {
        "might" => "Might",
        "precision" => "Precision",
        "intelligence" => "Intelligence",
        "willpower" => "Willpower",
        "constitution" => "Constitution",
        _ => "Might"
    };

    /// <summary>
    /// Returns slot-specific, class-appropriate BiS Soul Binding ideal lines guaranteed to belong
    /// to that slot's authentic Aion 2 stat pool (SlotValidPools[slotKind]).
    /// </summary>
    private static string[] GetIdealLines(ClassMetaProfile profile, string slotKind, bool isPvp)
    {
        var prim = PrimaryStatDisplay(profile.PrimaryCanonKey);
        var sec = PrimaryStatDisplay(profile.SecondaryCanonKey);
        bool isTank = profile.Archetype == "tank";
        bool isHealer = profile.Archetype == "healer";

        string[] raw = slotKind switch
        {
            "MainHand" or "SubHand" => isPvp ? profile.WeaponIdealPvp : profile.WeaponIdealPve,

            "Helmet" => isTank
                ? (isPvp ? new[] { "Damage Tolerance", "Status Effect Resist", "Endurance", "Double Chance" }
                         : new[] { "Damage Tolerance", "Defense increase", "HP increase", "Double Chance" })
                : isHealer
                    ? (isPvp ? new[] { "Damage Tolerance", "Status Effect Resist", "HP increase", "Critical Damage Tolerance" }
                             : new[] { "Healing Boost", "HP increase", "Damage Tolerance", "Attack increase" })
                    : (isPvp ? new[] { "Double Chance", "Attack increase", "Damage Tolerance", "Status Effect Resist" }
                             : new[] { "Double Chance", "Attack increase", "Attack", "Critical Hit" }),

            "Shoulder" => isTank
                ? (isPvp ? new[] { "Critical Damage Tolerance", "Damage Tolerance", "Status Effect Resist", "Double Chance" }
                         : new[] { "Damage Tolerance", "Defense increase", "HP increase", "Double Chance" })
                : isHealer
                    ? (isPvp ? new[] { "Critical Damage Tolerance", "Damage Tolerance", "Status Effect Resist", "HP increase" }
                             : new[] { "HP increase", "Damage Tolerance", "Defense increase", "Attack increase" })
                    : (isPvp ? new[] { "Double Chance", "Critical Damage Boost", "Critical Damage Tolerance", "Attack" }
                             : new[] { "Double Chance", "Critical Damage Boost", "Attack", "Attack increase" }),

            "Cape" => isTank
                ? (isPvp ? new[] { "Critical Damage Tolerance", "Damage Tolerance", "Double Resist", "Endurance" }
                         : new[] { "Damage Tolerance", "Defense increase", "HP increase", "Double Chance" })
                : isHealer
                    ? (isPvp ? new[] { "Critical Damage Tolerance", "Damage Tolerance", "Status Effect Resist", "HP increase" }
                             : new[] { "HP increase", "Damage Tolerance", "Double Chance", "Attack increase" })
                    : (isPvp ? new[] { "Double Chance", "Attack increase", "Critical Damage Tolerance", "Attack" }
                             : new[] { "Double Chance", "Attack increase", "Attack", "Critical Damage Boost" }),

            "Torso" => isTank
                ? (isPvp ? new[] { "Damage Tolerance", "Defense increase", "Status Effect Resist", "HP increase" }
                         : new[] { "Damage Tolerance", "Defense increase", "HP increase", "Block" })
                : isHealer
                    ? (isPvp ? new[] { "Damage Tolerance", "Status Effect Resist", "HP increase", "Defense increase" }
                             : new[] { "Healing Boost", "HP increase", "Damage Tolerance", "Defense increase" })
                    : (isPvp ? new[] { "Damage Boost", "Damage Tolerance", "Perfect Chance", "HP increase" }
                             : new[] { "Damage Boost", "Perfect Chance", "Attack", "Attack increase" }),

            "Pants" => isTank
                ? (isPvp ? new[] { "Damage Tolerance", "Endurance", "Status Effect Resist", "HP increase" }
                         : new[] { "Damage Tolerance", "Defense increase", "Endurance", "HP increase" })
                : isHealer
                    ? (isPvp ? new[] { "Damage Tolerance", "Status Effect Resist", "HP increase", "Endurance" }
                             : new[] { "HP increase", "Damage Tolerance", "Defense increase", "Attack increase" })
                    : (isPvp ? new[] { "Attack increase", "Damage Tolerance", "Perfect Chance", "Endurance" }
                             : new[] { "Attack increase", "Perfect Chance", "Critical Hit", "Attack" }),

            "Gloves" => isTank
                ? (isPvp ? new[] { "Combat Speed", "Accuracy", "Damage Tolerance", "Status Effect Resist" }
                         : new[] { "Combat Speed", "Accuracy", "Damage Tolerance", "Defense increase" })
                : isHealer
                    ? (isPvp ? new[] { "Combat Speed", "Status Effect Resist", "Damage Tolerance", "Perfect Resist" }
                             : new[] { "Combat Speed", "Damage Tolerance", "Defense increase", "Attack" })
                    : (isPvp ? new[] { "Combat Speed", "Accuracy", "Perfect Chance", "Attack" }
                             : new[] { "Combat Speed", "Perfect Chance", "Attack", "Accuracy" }),

            "Boots" => isTank
                ? (isPvp ? new[] { "Move Speed", "Damage Tolerance", "Status Effect Resist", "Perfect Resist" }
                         : new[] { "Move Speed", "Damage Tolerance", "Defense increase", "HP increase" })
                : isHealer
                    ? (isPvp ? new[] { "Move Speed", "Status Effect Resist", "Damage Tolerance", "HP increase" }
                             : new[] { "Move Speed", "HP increase", "Damage Tolerance", "Defense increase" })
                    : (isPvp ? new[] { "Move Speed", "Perfect Chance", "Attack", "Perfect Resist" }
                             : new[] { "Move Speed", "Perfect Chance", "Attack", "Attack increase" }),

            "Necklace" => isTank
                ? (isPvp ? new[] { "Combat Speed", "Accuracy", "HP", "Critical Hit Resist", prim }
                         : new[] { "Combat Speed", "HP", "Block", prim, "Accuracy" })
                : isHealer
                    ? (isPvp ? new[] { "Combat Speed", "HP", "Critical Hit Resist", "Willpower", "Healing Boost" }
                             : new[] { "Combat Speed", "Healing Boost", "Willpower", "HP" })
                    : (isPvp ? new[] { "Combat Speed", "Attack", "Accuracy", "Critical Hit", prim }
                             : new[] { "Combat Speed", "Attack", prim, "Critical Hit", sec }),

            "Earring" => isTank
                ? (isPvp ? new[] { "Move Speed", "HP", "Critical Hit Resist", "Accuracy", prim }
                         : new[] { "Move Speed", "HP", "Block", prim, "Accuracy" })
                : isHealer
                    ? (isPvp ? new[] { "Move Speed", "HP", "Critical Hit Resist", "Willpower", "Healing Boost" }
                             : new[] { "Move Speed", "Healing Boost", "Willpower", "HP" })
                    : (isPvp ? new[] { "Move Speed", "Attack", "Accuracy", "Critical Hit", prim }
                             : new[] { "Attack", "Critical Hit", prim, "Move Speed", sec, "Accuracy" }),

            "Ring" => isTank
                ? (isPvp ? new[] { "Attack", "Accuracy", "HP", "Critical Hit Resist", prim }
                         : new[] { "Attack", "Accuracy", "Block", "Constitution", "Might" })
                : isHealer
                    ? (isPvp ? new[] { "HP", "Critical Hit Resist", "Willpower", "Defense", "Attack" }
                             : new[] { "Willpower", "HP", "Critical Hit", "Attack", "Defense" })
                    : (isPvp ? new[] { "Attack", "Accuracy", "Critical Hit", prim, sec }
                             : new[] { "Attack", "Critical Hit", prim, sec, "Accuracy" }),

            "Bracelet" => isTank
                ? new[] { "Time [Siel]", "Justice [Nezekan]", "Life [Yustiel]", "Illusion [Kaisinel]", "Destruction [Zikel]" }
                : isHealer
                    ? new[] { "Time [Siel]", "Illusion [Kaisinel]", "Life [Yustiel]", "Wisdom [Lumiel]", "Destiny [Marchutan]" }
                    : (isPvp
                        ? new[] { "Time [Siel]", "Destruction [Zikel]", "Illusion [Kaisinel]", "Wisdom [Lumiel]", "Freedom [Vaizel]", "Death [Triniel]" }
                        : new[] { "Destruction [Zikel]", "Wisdom [Lumiel]", "Time [Siel]", "Death [Triniel]", "Illusion [Kaisinel]" }),

            "Belt" => new[] { "HP", "Defense", "Damage Tolerance", "Constitution" },
            "Amulet" => new[] { "Attack", "Critical Hit", "Accuracy", "Damage Tolerance" },
            "Rune" => Array.Empty<string>(),
            _ => new[] { "Attack", "Critical Hit", prim }
        };

        // Final strict whitelist enforcement against SlotValidPools[slotKind]
        if (!SlotValidPools.TryGetValue(slotKind, out var pool) || pool.Count == 0)
            return Array.Empty<string>();

        return raw
            .Where(x => !string.IsNullOrWhiteSpace(x) && pool.Contains(CanonicalizeStat(x)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string NormalizeClassName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Gladiator";
        return raw.Trim().ToLowerInvariant() switch
        {
            "gladiator" or "검성" => "Gladiator",
            "templar" or "templer" or "수호성" => "Templar",
            "assassin" or "assassine" or "살성" => "Assassin",
            "ranger" or "jäger" or "궁성" => "Ranger",
            "sorcerer" or "zauberer" or "마도성" => "Sorcerer",
            "spiritmaster" or "elementalist" or "beschwörer" or "정령성" => "Spiritmaster",
            "cleric" or "kleriker" or "치유성" => "Cleric",
            "chanter" or "kantor" or "호법성" => "Chanter",
            "brawler" or "fighter" or "kämpfer" or "raufbold" or "권성" => "Brawler",
            _ => "Gladiator"
        };
    }

    // ==================== ALL 9 AION 2 CLASS META PROFILES ====================

    private static ClassMetaProfile MakeProfile(
        string className,
        string primaryStat,
        string primaryCanonKey,
        string secondaryCanonKey,
        string role,
        string archetype,
        string[] pvePriority,
        string[] pvpPriority,
        Dictionary<string, double> pveWeightsRaw,
        Dictionary<string, double> pvpWeightsRaw,
        string[] weaponIdealPve,
        string[] weaponIdealPvp,
        string[] manastonesPve,
        string[] manastonesPvp,
        string[] bestArcanaSetsPve,
        string[] bestArcanaSetsPvp,
        string[] targetArcanaSkillsPve,
        string[] targetArcanaSkillsPvp,
        string recommendedTheostonePve,
        string recommendedTheostonePvp)
    {
        var pveW = new Dictionary<string, double>(pveWeightsRaw, StringComparer.OrdinalIgnoreCase);
        var pvpW = new Dictionary<string, double>(pvpWeightsRaw, StringComparer.OrdinalIgnoreCase);
        return new ClassMetaProfile(
            className,
            primaryStat,
            primaryCanonKey,
            secondaryCanonKey,
            role,
            archetype,
            pvePriority,
            pvpPriority,
            pveW,
            pvpW,
            BuildCanonicalWeightMap(pveW),
            BuildCanonicalWeightMap(pvpW),
            weaponIdealPve,
            weaponIdealPvp,
            manastonesPve,
            manastonesPvp,
            bestArcanaSetsPve,
            bestArcanaSetsPvp,
            targetArcanaSkillsPve,
            targetArcanaSkillsPvp,
            recommendedTheostonePve,
            recommendedTheostonePvp);
    }

    private static Dictionary<string, double> BuildCanonicalWeightMap(Dictionary<string, double> raw)
    {
        var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in raw)
        {
            var canon = CanonicalizeStat(k);
            if (string.IsNullOrWhiteSpace(canon)) continue;
            if (!map.TryGetValue(canon, out var existing) || v > existing)
                map[canon] = v;
        }
        return map;
    }

    private static Dictionary<string, ClassMetaProfile> BuildProfiles()
    {
        var list = new[]
        {
            MakeProfile(
                className: "Gladiator",
                primaryStat: "Might (STR)",
                primaryCanonKey: "might",
                secondaryCanonKey: "precision",
                role: "Melee Bruiser / AoE DPS",
                archetype: "dps_str",
                pvePriority: new[] { "Combat Speed", "Double Chance", "Weapon Damage Boost", "Damage Boost", "Critical Hit", "Might", "Precision" },
                pvpPriority: new[] { "Combat Speed", "Double Chance", "Weapon Damage Boost", "Status Effect Chance", "Accuracy", "Damage Tolerance" },
                pveWeightsRaw: new()
                {
                    ["double chance"] = 1.00, ["combat speed"] = 0.98, ["weapon damage"] = 0.98,
                    ["damage boost"] = 0.95, ["attack increase"] = 0.94, ["critical damage boost"] = 0.94,
                    ["perfect chance"] = 0.92, ["multi-hit"] = 0.92, ["critical hit"] = 0.90,
                    ["might"] = 0.90, ["attack"] = 0.88, ["precision"] = 0.86,
                    ["front attack"] = 0.78, ["back attack"] = 0.78, ["accuracy"] = 0.74,
                    ["cooldown"] = 0.76, ["status effect chance"] = 0.48
                },
                pvpWeightsRaw: new()
                {
                    ["combat speed"] = 1.00, ["double chance"] = 0.98, ["weapon damage"] = 0.96,
                    ["damage boost"] = 0.92, ["status effect chance"] = 0.90, ["accuracy"] = 0.88,
                    ["critical hit"] = 0.88, ["attack increase"] = 0.88, ["might"] = 0.86,
                    ["attack"] = 0.86, ["precision"] = 0.84, ["multi-hit"] = 0.84,
                    ["damage tolerance"] = 0.84, ["status effect resist"] = 0.84,
                    ["critical damage tolerance"] = 0.82, ["critical hit resist"] = 0.80,
                    ["endurance"] = 0.78, ["hp increase"] = 0.76, ["hp"] = 0.72
                },
                weaponIdealPve: new[] { "Combat Speed", "Weapon Damage Boost", "Damage Boost", "Multi-Hit Chance", "Might" },
                weaponIdealPvp: new[] { "Combat Speed", "Weapon Damage Boost", "Status Effect Chance", "Damage Boost", "Multi-Hit Chance" },
                manastonesPve: new[] { "Attack", "Critical Hit", "Front/Back Attack Damage", "Accuracy" },
                manastonesPvp: new[] { "Critical Hit", "Accuracy", "Attack", "HP / Crit Resist" },
                bestArcanaSetsPve: new[] { "4x Punishing Overture + 2x Magic Armor / Destruction", "4x Punishing Overture + 2x Sanctuary Resolve" },
                bestArcanaSetsPvp: new[] { "4x Abyssal Conqueror + 2x Unyielding Bastion", "4x Punishing Overture + 2x Magic Armor" },
                targetArcanaSkillsPve: new[] { "Rending Blow", "Impact Hit", "Destructive Impulse", "Overhead Slam", "Ruinous Blow" },
                targetArcanaSkillsPvp: new[] { "Rending Blow", "Aerial Snare", "Survival Willpower", "Rush Strike", "Experienced Counterstrike" },
                recommendedTheostonePve: "Direct Damage / Bleed or Burn Proc Theostone",
                recommendedTheostonePvp: "Theostone: Blind / Seal / Paralyze"
            ),
            MakeProfile(
                className: "Templar",
                primaryStat: "Constitution / Might",
                primaryCanonKey: "constitution",
                secondaryCanonKey: "might",
                role: "Main Tank / Frontline Disruptor",
                archetype: "tank",
                pvePriority: new[] { "Damage Tolerance", "Block", "Defense increase", "HP increase", "Combat Speed", "Endurance" },
                pvpPriority: new[] { "Status Effect Resist", "Damage Tolerance", "Critical Damage Tolerance", "HP increase", "Combat Speed", "Status Effect Chance" },
                pveWeightsRaw: new()
                {
                    ["damage tolerance"] = 0.98, ["weapon damage tolerance"] = 0.96, ["block"] = 0.96,
                    ["defense increase"] = 0.94, ["hp increase"] = 0.94, ["hp"] = 0.92,
                    ["defense"] = 0.90, ["constitution"] = 0.90, ["endurance"] = 0.88,
                    ["critical hit resist"] = 0.88, ["critical damage tolerance"] = 0.86,
                    ["combat speed"] = 0.86, ["might"] = 0.80, ["weapon damage"] = 0.80,
                    ["damage boost"] = 0.76, ["double chance"] = 0.80, ["incoming heal"] = 0.80,
                    ["cooldown"] = 0.84, ["accuracy"] = 0.72, ["attack"] = 0.72
                },
                pvpWeightsRaw: new()
                {
                    ["status effect resist"] = 1.00, ["damage tolerance"] = 0.98, ["critical damage tolerance"] = 0.95,
                    ["hp increase"] = 0.94, ["hp"] = 0.92, ["block"] = 0.92,
                    ["critical hit resist"] = 0.92, ["endurance"] = 0.90, ["combat speed"] = 0.88,
                    ["status effect chance"] = 0.88, ["accuracy"] = 0.82, ["constitution"] = 0.86,
                    ["defense increase"] = 0.86, ["defense"] = 0.82, ["might"] = 0.78
                },
                weaponIdealPve: new[] { "Combat Speed", "Block", "Weapon Damage Boost", "Damage Boost", "Accuracy" },
                weaponIdealPvp: new[] { "Combat Speed", "Status Effect Chance", "Accuracy", "Weapon Damage Boost", "Block" },
                manastonesPve: new[] { "HP", "Block", "Defense", "Critical Hit Resist" },
                manastonesPvp: new[] { "HP", "Critical Hit Resist", "Status Effect Resist", "Accuracy" },
                bestArcanaSetsPve: new[] { "4x Bastion of Nezekan + 2x Punishing Overture", "4x Guardian Aegis + 2x Magic Armor" },
                bestArcanaSetsPvp: new[] { "4x Unyielding Bastion + 2x Abyssal Conqueror" },
                targetArcanaSkillsPve: new[] { "Empyrean Armor", "Shield Bash", "Provoking Roar", "Bodyguard", "Iron Skin" },
                targetArcanaSkillsPvp: new[] { "Inquisitor's Blow", "Doom Lure", "Empyrean Armor", "Barricade of Steel" },
                recommendedTheostonePve: "Shield / Damage Reduction or Aggro Proc Theostone",
                recommendedTheostonePvp: "Paralyze / Snare / Silence Theostone"
            ),
            MakeProfile(
                className: "Assassin",
                primaryStat: "Precision (AGI) / Might",
                primaryCanonKey: "precision",
                secondaryCanonKey: "might",
                role: "Melee Burst / Back-Attack Assassin",
                archetype: "dps_agi",
                pvePriority: new[] { "Double Chance", "Combat Speed", "Critical Hit", "Weapon Damage Boost", "Multi-Hit Chance", "Back Attack Damage" },
                pvpPriority: new[] { "Combat Speed", "Double Chance", "Critical Hit", "Accuracy", "Status Effect Chance", "Weapon Damage Boost" },
                pveWeightsRaw: new()
                {
                    ["double chance"] = 1.00, ["back attack"] = 0.98, ["combat speed"] = 0.98,
                    ["critical hit"] = 0.96, ["critical damage boost"] = 0.96, ["weapon damage"] = 0.95,
                    ["multi-hit"] = 0.95, ["damage boost"] = 0.94, ["attack increase"] = 0.94,
                    ["perfect chance"] = 0.92, ["precision"] = 0.92, ["might"] = 0.88,
                    ["attack"] = 0.88, ["accuracy"] = 0.76, ["cooldown"] = 0.74
                },
                pvpWeightsRaw: new()
                {
                    ["combat speed"] = 1.00, ["double chance"] = 0.98, ["critical hit"] = 0.96,
                    ["accuracy"] = 0.94, ["weapon damage"] = 0.92, ["status effect chance"] = 0.90,
                    ["back attack"] = 0.90, ["multi-hit"] = 0.88, ["damage boost"] = 0.88,
                    ["critical damage boost"] = 0.88, ["precision"] = 0.88, ["might"] = 0.84,
                    ["attack"] = 0.86, ["evasion"] = 0.76, ["status effect resist"] = 0.78
                },
                weaponIdealPve: new[] { "Combat Speed", "Weapon Damage Boost", "Multi-Hit Chance", "Damage Boost", "Back Attack Damage" },
                weaponIdealPvp: new[] { "Combat Speed", "Weapon Damage Boost", "Status Effect Chance", "Accuracy", "Critical Hit" },
                manastonesPve: new[] { "Back Attack Damage", "Critical Hit", "Attack", "Accuracy" },
                manastonesPvp: new[] { "Critical Hit", "Accuracy", "Attack", "Evasion" },
                bestArcanaSetsPve: new[] { "4x Punishing Overture + 2x Shadow Strike", "4x Punishing Overture + 2x Lethal Precision" },
                bestArcanaSetsPvp: new[] { "4x Abyssal Conqueror + 2x Shadow Strike" },
                targetArcanaSkillsPve: new[] { "Shadow Ambush", "Venomous Strike", "Fang Strike", "Deadly Focus", "Flurry" },
                targetArcanaSkillsPvp: new[] { "Shadow Walk", "Ambush", "Signet Silence", "Apply Lethal Venom", "Flash of Speed" },
                recommendedTheostonePve: "High-Proc Poison / Bleed Damage Theostone",
                recommendedTheostonePvp: "Silence / Paralyze Theostone"
            ),
            MakeProfile(
                className: "Ranger",
                primaryStat: "Precision (AGI) / Might",
                primaryCanonKey: "precision",
                secondaryCanonKey: "might",
                role: "Ranged Physical Sustained & Burst DPS",
                archetype: "dps_agi",
                pvePriority: new[] { "Double Chance", "Combat Speed", "Weapon Damage Boost", "Critical Hit", "Multi-Hit Chance", "Damage Boost" },
                pvpPriority: new[] { "Combat Speed", "Double Chance", "Critical Hit", "Accuracy", "Move Speed", "Status Effect Chance" },
                pveWeightsRaw: new()
                {
                    ["double chance"] = 1.00, ["weapon damage"] = 0.98, ["combat speed"] = 0.96,
                    ["critical hit"] = 0.96, ["critical damage boost"] = 0.95, ["multi-hit"] = 0.94,
                    ["damage boost"] = 0.94, ["attack increase"] = 0.94, ["perfect chance"] = 0.92,
                    ["precision"] = 0.92, ["might"] = 0.88, ["attack"] = 0.88,
                    ["back attack"] = 0.80, ["accuracy"] = 0.76
                },
                pvpWeightsRaw: new()
                {
                    ["combat speed"] = 0.98, ["double chance"] = 0.98, ["critical hit"] = 0.96,
                    ["accuracy"] = 0.94, ["weapon damage"] = 0.92, ["move speed"] = 0.92,
                    ["status effect chance"] = 0.88, ["multi-hit"] = 0.88, ["damage boost"] = 0.88,
                    ["precision"] = 0.88, ["might"] = 0.84, ["attack"] = 0.86, ["evasion"] = 0.76
                },
                weaponIdealPve: new[] { "Combat Speed", "Weapon Damage Boost", "Damage Boost", "Multi-Hit Chance", "Critical Hit" },
                weaponIdealPvp: new[] { "Combat Speed", "Weapon Damage Boost", "Accuracy", "Status Effect Chance", "Critical Hit" },
                manastonesPve: new[] { "Critical Hit", "Attack", "Accuracy" },
                manastonesPvp: new[] { "Critical Hit", "Accuracy", "Attack" },
                bestArcanaSetsPve: new[] { "4x Punishing Overture + 2x Gale Precision" },
                bestArcanaSetsPvp: new[] { "4x Abyssal Conqueror + 2x Gale Precision" },
                targetArcanaSkillsPve: new[] { "Focused Shots", "Gale Arrow", "Heart Shot", "Agonizing Arrow", "Bestial Fury" },
                targetArcanaSkillsPvp: new[] { "Silence Arrow", "Sleep Arrow", "Focused Shots", "Nature's Resolve" },
                recommendedTheostonePve: "Direct Damage / Crit Proc Theostone",
                recommendedTheostonePvp: "Silence / Root / Paralyze Theostone"
            ),
            MakeProfile(
                className: "Sorcerer",
                primaryStat: "Intelligence (INT)",
                primaryCanonKey: "intelligence",
                secondaryCanonKey: "precision",
                role: "Ranged Magic Burst / AoE Cannon",
                archetype: "dps_int",
                pvePriority: new[] { "Combat Speed", "Double Chance", "Weapon Damage Boost", "Damage Boost", "Critical Hit", "Intelligence" },
                pvpPriority: new[] { "Combat Speed", "Double Chance", "Status Effect Chance", "Accuracy", "Critical Hit", "Damage Tolerance" },
                pveWeightsRaw: new()
                {
                    ["combat speed"] = 1.00, ["double chance"] = 1.00, ["damage boost"] = 0.98,
                    ["weapon damage"] = 0.96, ["critical damage boost"] = 0.94, ["attack increase"] = 0.94,
                    ["critical hit"] = 0.94, ["perfect chance"] = 0.92, ["multi-hit"] = 0.90,
                    ["intelligence"] = 0.92, ["precision"] = 0.86, ["attack"] = 0.88,
                    ["cooldown"] = 0.86, ["accuracy"] = 0.74
                },
                pvpWeightsRaw: new()
                {
                    ["combat speed"] = 1.00, ["double chance"] = 0.96, ["status effect chance"] = 0.95,
                    ["accuracy"] = 0.94, ["weapon damage"] = 0.92, ["critical hit"] = 0.90,
                    ["damage boost"] = 0.90, ["intelligence"] = 0.88, ["precision"] = 0.84,
                    ["cooldown"] = 0.86, ["damage tolerance"] = 0.82, ["hp increase"] = 0.78, ["hp"] = 0.76
                },
                weaponIdealPve: new[] { "Combat Speed", "Weapon Damage Boost", "Damage Boost", "Multi-Hit Chance", "Intelligence" },
                weaponIdealPvp: new[] { "Combat Speed", "Status Effect Chance", "Accuracy", "Weapon Damage Boost", "Damage Boost" },
                manastonesPve: new[] { "Attack", "Critical Hit", "Accuracy" },
                manastonesPvp: new[] { "Accuracy", "Attack", "HP / Crit Resist" },
                bestArcanaSetsPve: new[] { "4x Punishing Overture + 2x Arcane Surge", "4x Punishing Overture + 2x Magic Armor" },
                bestArcanaSetsPvp: new[] { "4x Abyssal Conqueror + 2x Arcane Surge" },
                targetArcanaSkillsPve: new[] { "Aether Meteor", "Flame Fusion", "Glacial Shard", "Storm Strike", "Vaizel's Wisdom" },
                targetArcanaSkillsPvp: new[] { "Illusion Storm", "Boon of Quickness", "Wintry Armor", "Sleep Storm" },
                recommendedTheostonePve: "Elemental Burst Damage Theostone",
                recommendedTheostonePvp: "Silence / Paralyze Theostone"
            ),
            MakeProfile(
                className: "Spiritmaster",
                primaryStat: "Intelligence / Willpower",
                primaryCanonKey: "intelligence",
                secondaryCanonKey: "precision",
                role: "DoT / Debuffer / Summoner",
                archetype: "dps_int",
                pvePriority: new[] { "Combat Speed", "Double Chance", "Damage Boost", "Weapon Damage Boost", "Intelligence", "Cooldown Reduction" },
                pvpPriority: new[] { "Status Effect Chance", "Combat Speed", "Accuracy", "Cooldown Reduction", "Damage Tolerance", "Status Effect Resist" },
                pveWeightsRaw: new()
                {
                    ["double chance"] = 0.98, ["damage boost"] = 0.98, ["combat speed"] = 0.98,
                    ["weapon damage"] = 0.94, ["attack increase"] = 0.94, ["perfect chance"] = 0.90,
                    ["cooldown"] = 0.92, ["intelligence"] = 0.92, ["critical hit"] = 0.88,
                    ["critical damage boost"] = 0.88, ["multi-hit"] = 0.88, ["attack"] = 0.88,
                    ["precision"] = 0.84, ["status effect chance"] = 0.82, ["accuracy"] = 0.78, ["willpower"] = 0.74
                },
                pvpWeightsRaw: new()
                {
                    ["status effect chance"] = 1.00, ["accuracy"] = 0.96, ["combat speed"] = 0.96,
                    ["cooldown"] = 0.92, ["damage tolerance"] = 0.88, ["status effect resist"] = 0.88,
                    ["hp increase"] = 0.84, ["hp"] = 0.84, ["intelligence"] = 0.84, ["damage boost"] = 0.86
                },
                weaponIdealPve: new[] { "Combat Speed", "Weapon Damage Boost", "Damage Boost", "Cooldown Reduction", "Intelligence" },
                weaponIdealPvp: new[] { "Status Effect Chance", "Combat Speed", "Accuracy", "Damage Boost", "Cooldown Reduction" },
                manastonesPve: new[] { "Attack", "Accuracy", "Critical Hit" },
                manastonesPvp: new[] { "Accuracy", "HP", "Critical Hit Resist" },
                bestArcanaSetsPve: new[] { "4x Punishing Overture + 2x Elemental Resonance" },
                bestArcanaSetsPvp: new[] { "4x Abyssal Conqueror + 2x Magic Armor" },
                targetArcanaSkillsPve: new[] { "Spirit Ruin", "Infernal Blight", "Sympathetic Mind", "Erosion", "Sandblaster" },
                targetArcanaSkillsPvp: new[] { "Fear Shriek", "Withered Veil", "Spirit Substitution", "Dispel Magic" },
                recommendedTheostonePve: "DoT / Elemental Proc Theostone",
                recommendedTheostonePvp: "Silence / Blind Theostone"
            ),
            MakeProfile(
                className: "Cleric",
                primaryStat: "Willpower (WIS)",
                primaryCanonKey: "willpower",
                secondaryCanonKey: "constitution",
                role: "Main Healer / Cleanse & Shield Support",
                archetype: "healer",
                pvePriority: new[] { "Healing Boost", "Combat Speed", "Cooldown Reduction", "Willpower", "HP increase", "Damage Tolerance" },
                pvpPriority: new[] { "Status Effect Resist", "Damage Tolerance", "HP increase", "Healing Boost", "Critical Damage Tolerance", "Combat Speed" },
                pveWeightsRaw: new()
                {
                    ["healing"] = 1.00, ["combat speed"] = 0.98, ["cooldown"] = 0.95,
                    ["willpower"] = 0.92, ["hp increase"] = 0.90, ["hp"] = 0.88,
                    ["damage tolerance"] = 0.88, ["defense increase"] = 0.82, ["defense"] = 0.78,
                    ["mp"] = 0.72, ["damage boost"] = 0.65, ["critical hit"] = 0.68, ["attack"] = 0.64
                },
                pvpWeightsRaw: new()
                {
                    ["status effect resist"] = 1.00, ["damage tolerance"] = 0.98, ["hp increase"] = 0.96,
                    ["hp"] = 0.94, ["critical hit resist"] = 0.94, ["critical damage tolerance"] = 0.94,
                    ["healing"] = 0.94, ["combat speed"] = 0.92, ["cooldown"] = 0.90,
                    ["willpower"] = 0.86, ["defense increase"] = 0.86, ["defense"] = 0.84
                },
                weaponIdealPve: new[] { "Combat Speed", "Healing Boost", "Cooldown Reduction", "Willpower" },
                weaponIdealPvp: new[] { "Combat Speed", "Healing Boost", "Cooldown Reduction", "Willpower" },
                manastonesPve: new[] { "HP", "Healing Boost", "Defense / MP" },
                manastonesPvp: new[] { "HP", "Critical Hit Resist", "Status Effect Resist" },
                bestArcanaSetsPve: new[] { "4x Grace of Ariel + 2x Magic Armor", "4x Sanctuary Grace + 2x Bastion" },
                bestArcanaSetsPvp: new[] { "4x Unyielding Bastion + 2x Grace of Ariel" },
                targetArcanaSkillsPve: new[] { "Radiant Recovery", "Ripple of Purification", "Splendor of Rebirth", "Benevolence", "Noble Grace" },
                targetArcanaSkillsPvp: new[] { "Saving Grace", "Aegis of Ariel", "Ripple of Healing", "Flash of Recovery" },
                recommendedTheostonePve: "MP Recovery / Shield Proc Theostone",
                recommendedTheostonePvp: "Paralyze / Defensive Proc Theostone"
            ),
            MakeProfile(
                className: "Chanter",
                primaryStat: "Might / Willpower",
                primaryCanonKey: "might",
                secondaryCanonKey: "willpower",
                role: "Party Buffer / Hybrid Melee Support",
                archetype: "hybrid",
                pvePriority: new[] { "Combat Speed", "Double Chance", "Cooldown Reduction", "Damage Boost", "Weapon Damage Boost", "Critical Hit" },
                pvpPriority: new[] { "Combat Speed", "Damage Tolerance", "Status Effect Resist", "HP increase", "Status Effect Chance", "Accuracy" },
                pveWeightsRaw: new()
                {
                    ["combat speed"] = 1.00, ["double chance"] = 0.96, ["cooldown"] = 0.96,
                    ["weapon damage"] = 0.94, ["damage boost"] = 0.94, ["attack increase"] = 0.92,
                    ["perfect chance"] = 0.88, ["critical hit"] = 0.88, ["critical damage boost"] = 0.88,
                    ["multi-hit"] = 0.86, ["healing"] = 0.86, ["might"] = 0.86,
                    ["precision"] = 0.84, ["willpower"] = 0.82, ["attack"] = 0.86, ["hp"] = 0.76
                },
                pvpWeightsRaw: new()
                {
                    ["combat speed"] = 0.98, ["damage tolerance"] = 0.95, ["status effect resist"] = 0.94,
                    ["hp increase"] = 0.92, ["hp"] = 0.90, ["critical hit resist"] = 0.90,
                    ["critical damage tolerance"] = 0.90, ["status effect chance"] = 0.88,
                    ["cooldown"] = 0.88, ["healing"] = 0.84, ["accuracy"] = 0.84
                },
                weaponIdealPve: new[] { "Combat Speed", "Weapon Damage Boost", "Damage Boost", "Cooldown Reduction", "Multi-Hit Chance" },
                weaponIdealPvp: new[] { "Combat Speed", "Status Effect Chance", "Weapon Damage Boost", "Accuracy", "Cooldown Reduction" },
                manastonesPve: new[] { "Attack", "Critical Hit", "HP" },
                manastonesPvp: new[] { "HP", "Critical Hit Resist", "Accuracy / Attack" },
                bestArcanaSetsPve: new[] { "4x Punishing Overture + 2x Grace of Ariel", "4x Symphony of Wind + 2x Punishing Overture" },
                bestArcanaSetsPvp: new[] { "4x Unyielding Bastion + 2x Abyssal Conqueror" },
                targetArcanaSkillsPve: new[] { "Word of Quickness", "Mantra of Victory", "Blessing of Wind", "Soul Crush", "Mountain Crash" },
                targetArcanaSkillsPvp: new[] { "Word of Protection", "Protective Ward", "Soul Crush", "Word of Inspiration" },
                recommendedTheostonePve: "Attack / Crit Damage Proc Theostone",
                recommendedTheostonePvp: "Paralyze / Stun Theostone"
            ),
            MakeProfile(
                className: "Brawler",
                primaryStat: "Might (STR)",
                primaryCanonKey: "might",
                secondaryCanonKey: "precision",
                role: "Combo Fighter / High-Tempo Melee DPS",
                archetype: "dps_str",
                pvePriority: new[] { "Combat Speed", "Double Chance", "Multi-Hit Chance", "Weapon Damage Boost", "Critical Hit", "Damage Boost" },
                pvpPriority: new[] { "Combat Speed", "Double Chance", "Status Effect Chance", "Critical Hit", "Accuracy", "Damage Tolerance" },
                pveWeightsRaw: new()
                {
                    ["combat speed"] = 1.00, ["double chance"] = 1.00, ["multi-hit"] = 0.98,
                    ["weapon damage"] = 0.96, ["damage boost"] = 0.96, ["attack increase"] = 0.94,
                    ["critical damage boost"] = 0.94, ["perfect chance"] = 0.92, ["critical hit"] = 0.94,
                    ["might"] = 0.90, ["precision"] = 0.88, ["attack"] = 0.88,
                    ["front attack"] = 0.82, ["back attack"] = 0.82, ["accuracy"] = 0.74
                },
                pvpWeightsRaw: new()
                {
                    ["combat speed"] = 1.00, ["double chance"] = 0.96, ["status effect chance"] = 0.94,
                    ["critical hit"] = 0.92, ["multi-hit"] = 0.90, ["weapon damage"] = 0.90,
                    ["accuracy"] = 0.90, ["damage tolerance"] = 0.84, ["status effect resist"] = 0.84,
                    ["hp increase"] = 0.80, ["hp"] = 0.80, ["might"] = 0.86, ["precision"] = 0.84
                },
                weaponIdealPve: new[] { "Combat Speed", "Multi-Hit Chance", "Weapon Damage Boost", "Damage Boost", "Might" },
                weaponIdealPvp: new[] { "Combat Speed", "Status Effect Chance", "Weapon Damage Boost", "Accuracy", "Multi-Hit Chance" },
                manastonesPve: new[] { "Critical Hit", "Attack", "Accuracy" },
                manastonesPvp: new[] { "Critical Hit", "Accuracy", "HP / Attack" },
                bestArcanaSetsPve: new[] { "4x Punishing Overture + 2x Destruction", "4x Punishing Overture + 2x Magic Armor" },
                bestArcanaSetsPvp: new[] { "4x Abyssal Conqueror + 2x Unyielding Bastion" },
                targetArcanaSkillsPve: new[] { "Fist of Azphel", "Meteor Knuckle", "Seismic Uppercut", "Guard Crush", "Adrenaline Surge" },
                targetArcanaSkillsPvp: new[] { "Ironbreaker Dash", "Guard Crush", "Fist of Azphel", "Unbreakable Stance" },
                recommendedTheostonePve: "Multi-Hit / Direct Damage Proc Theostone",
                recommendedTheostonePvp: "Paralyze / Stun Theostone"
            )
        };

        return list.ToDictionary(p => p.ClassName, StringComparer.OrdinalIgnoreCase);
    }
}
