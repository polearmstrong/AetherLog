using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Models
{
    public sealed class TimerDropItemDto
    {
        public uint ItemId { get; set; }
        public string Name { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string NameDe { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string Grade { get; set; } = "Unique";
    }

    public sealed class EnrichedTimerEventItem : TimerEventItem
    {
        public int Level { get; set; }
        public string MapSpot { get; set; } = "";
        public string Region { get; set; } = "";
        public string RegionKey { get; set; } = "";
        public string Faction { get; set; } = "Shared";
        public string Coords { get; set; } = "";
        public int OpenDurationMinutes { get; set; }
        public string? LastObservedUtc { get; set; }
        public string BossIconUrl { get; set; } = "";
        public string PortraitIconUrl { get; set; } = "";
        public List<string> DropIcons { get; set; } = new();
        public List<string> DropNames { get; set; } = new();
        public List<TimerDropItemDto> Drops { get; set; } = new();
    }

    public sealed class ChecklistMatrixItemDto
    {
        public string Id { get; set; } = "";
        public string TaskId { get; set; } = "";
        public string Group { get; set; } = ""; // Entries | Keys | AbyssCorridors
        public string Title { get; set; } = "";
        public string TitleEn { get; set; } = "";
        public string TitleDe { get; set; } = "";
        public string Cadence { get; set; } = "daily"; // daily | weekly
        public string RegenHint { get; set; } = "";
        public string RegenHintEn { get; set; } = "";
        public string RegenHintDe { get; set; } = "";
        public int MaxCount { get; set; } = 1;
        public string IconUrl { get; set; } = "";
        public string RewardHint { get; set; } = "";
        public string RewardHintEn { get; set; } = "";
        public string RewardHintDe { get; set; } = "";
    }

    public sealed class ChecklistCategorySummaryDto
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public string LabelEn { get; set; } = "";
        public string LabelDe { get; set; } = "";
        public int DailyCount { get; set; }
        public int WeeklyCount { get; set; }
    }

    public sealed class ChecklistResponseDto : ChecklistState
    {
        public string Language { get; set; } = "de";
        public string NextDailyResetUtc { get; set; } = "";
        public string NextWeeklyResetUtc { get; set; } = "";
        public int DailyCompleted { get; set; }
        public int DailyTotal { get; set; }
        public int WeeklyCompleted { get; set; }
        public int WeeklyTotal { get; set; }
        public int DailyTicksCompleted { get; set; }
        public int DailyTicksTotal { get; set; }
        public int WeeklyTicksCompleted { get; set; }
        public int WeeklyTicksTotal { get; set; }
        public List<ChecklistCategorySummaryDto> Categories { get; set; } = new();
        public List<ChecklistMatrixItemDto> Entries { get; set; } = new();
        public List<ChecklistMatrixItemDto> Keys { get; set; } = new();
        public List<ChecklistMatrixItemDto> AbyssCorridors { get; set; } = new();
    }
}

namespace Aion2Companion.Server.Services
{
    public class TimerChecklistService
    {
        private const string ChecklistsFileName = "checklists.json";
        private const string ChecklistsSeededFileName = "checklists-seeded.json";

        private sealed class ChecklistSeededState
        {
            public List<string> EventIds { get; set; } = new();
        }

        private static readonly HashSet<string> LegacyDemoIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "char-vaeloria", "char-kaelen", "char-drakon", "demo-vaeloria", "demo-kaelen", "demo-drakon"
        };

        private static readonly HashSet<string> LegacyDemoNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Vaeloria", "Kaelen", "Drakon"
        };

        // Old v1/v2/v6 sparse or retired task IDs that auto-migrate into the authentic Aion 2 Endgame Checklist
        private static readonly Dictionary<string, string?> LegacyTaskMigrationMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["tsk-duty"] = "tsk-daily-duty",
            ["tsk-daily-crafting"] = "tsk-daily-duty",
            ["tsk-daily-blackmarket"] = "tsk-daily-odyle",
            ["tsk-supply"] = "tsk-daily-supply",
            ["tsk-conquest"] = "tsk-daily-expedition",
            ["tsk-shugo"] = "tsk-daily-shugo",
            ["tsk-daeva-pass"] = "tsk-daily-daevapass",
            ["tsk-transcend"] = "tsk-daily-transcendence",
            ["tsk-nightmare"] = "tsk-daily-nightmare",
            ["tsk-ludra"] = "tsk-weekly-ludra",
            ["tsk-siege"] = "tsk-weekly-siege",
            ["tsk-abyss-cap"] = "tsk-weekly-siege"
        };

        private sealed record TimerLocalizationEntry(
            string NameEn,
            string NameDe,
            string ZoneEn,
            string ZoneDe,
            string NotesEn,
            string NotesDe);

        private static readonly Dictionary<string, TimerLocalizationEntry> TimerLocalizationById =
            new(StringComparer.OrdinalIgnoreCase)
            {
                // ==================== EVENTS ====================
                ["tmr-shugo"] = new(
                    "Shugo Festival",
                    "Shugo Festival",
                    "Sanctum / Pandaemonium Plaza",
                    "Sanctum / Pandaemonium Plaza",
                    "Hourly (:00, 15m) — Shugo Coins, Kinah & Daevanion materials.",
                    "Stündlich (:00, 15 Min.) — Shugo-Münzen, Kinah & Daevanion-Materialien."),
                ["tmr-spacetime"] = new(
                    "Spacetime Rift",
                    "Spacetime Rift",
                    "Cross-Faction Rift Border",
                    "Cross-Faction Rift-Grenze",
                    "Every 3h (30m) — Cross-Faction Rift Border PvPvE portals, Rift Bosses & bonus rewards.",
                    "Alle 3 Std. (30 Min.) — Fraktionsübergreifende PvPvE-Portale, Riss-Bosse & Bonus-Belohnungen."),
                ["tmr-abyss-supply"] = new(
                    "Abyss Supply Requests (Regular & Emergency)",
                    "Abyss-Versorgungsaufträge (Regulär & Notfall)",
                    "Reshanta / The Abyss",
                    "Reshanta / Abyss",
                    "Every 4h — Regular & Emergency Abyss Supply deliveries for Amplify Stones & Abyss Points.",
                    "Alle 4 Std. — Reguläre & Notfall-Versorgungsaufträge im Abyss für Amplify Stones & AP."),
                ["tmr-siege"] = new(
                    "Artifact Siege",
                    "Artifact Siege (Artefakt-Belagerung)",
                    "Reshanta Artifacts (Lower / Middle / Upper)",
                    "Reshanta-Artefakte (Unterer / Mittlerer / Oberer Abyss)",
                    "Thu & Sat 21:30 Server Time (UTC) — Capture Reshanta Artifacts & Fortress Buffs.",
                    "Do & Sa 21:30 Serverzeit (UTC) — Eroberung der Reshanta-Artefakte & Festungs-Buffs."),
                ["tmr-dim-inv"] = new(
                    "Dimensional Invasion",
                    "Dimensional Invasion",
                    "Chaotic Lower Reshanta / Rift Zones",
                    "Chaotic Lower Reshanta / Rift-Zonen",
                    "Hourly (:30, 20m) — Dimensional Core invasion waves for Abyss Points, Manastones & Empyrean Traces.",
                    "Stündlich (:30, 20 Min.) — Dimensionskern-Invasionswellen für Abyss-Punkte, Manastones & Empyrean Traces."),
                ["tmr-arena"] = new(
                    "Battlefield (Arena of Tactics)",
                    "Schlachtfeld (Arena of Tactics)",
                    "Kaisinel / Marchutan Arena",
                    "Kaisinel / Marchutan Arena",
                    "Daily 18:00 UTC (2h) — Ranked 10v10 Battlefield & Arena of Tactics window for PvP Potential & Medals.",
                    "Täglich 18:00 UTC (2 Std.) — Gewertetes 10v10 Schlachtfeld- & Arena-Fenster für PvP-Potential & Medaillen."),
                ["tmr-daily-reset"] = new(
                    "Daily Reset",
                    "Täglicher Reset (Daily Reset)",
                    "Global (EU / NA)",
                    "Global (EU / NA)",
                    "Daily 07:00 UTC (08:00 CET / 09:00 CEST) — Resets Expedition Entries, Supply Requests, Transcendence & Daeva Pass.",
                    "Täglich 07:00 UTC (08:00 MEZ / 09:00 MESZ) — Reset für Expeditionen, Versorgungsaufträge, Transcendence & Daeva Pass."),
                ["tmr-weekly-reset"] = new(
                    "Weekly Reset",
                    "Wöchentlicher Reset (Weekly Reset)",
                    "Global (EU / NA)",
                    "Global (EU / NA)",
                    "Wednesday 07:00 UTC (08:00 CET / 09:00 CEST) — Resets Abyssal Forge: Ludra lockout, Arena, Hidden Cubes & Exchanges.",
                    "Mittwoch 07:00 UTC (08:00 MEZ / 09:00 MESZ) — Reset für Abyssal Forge: Ludra, Arena, Hidden Cubes & Tausch-Kontingente."),

                // ==================== WORLD & ABYSS BOSSES (8) ====================
                ["tmr-kaira"] = new(
                    "Watcher Kaira",
                    "Watcher Kaira",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Every 3h (6 rotating spawns in Lower Reshanta) — Drops Heroic Weapons, Amplify Stones & Soulstones.",
                    "Alle 3 Std. (6 rotierende Spawns in Lower Reshanta) — Droppt Heroic-Waffen, Amplify Stones & Soulstones."),
                ["tmr-nahma"] = new(
                    "Guardian Lord Nahma",
                    "Guardian Lord Nahma",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Fri & Sun 21:00 UTC — Premier PvPvE Abyss World Boss at Middle Reshanta. Drops Heroic Gear & Stigma Shards.",
                    "Fr & So 21:00 UTC — Haupt-PvPvE-Worldboss im Mittleren Reshanta. Droppt Heroic-Gear & Stigma Shards."),
                ["tmr-wb-enraged-nahma"] = new(
                    "Enraged Guardian Lord Nahma",
                    "Enraged Guardian Lord Nahma",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Weekend Surge (Sat & Sun 22:00 UTC) — Awakened Nahma World Boss with top-tier Heroic loot & Amplify Stones.",
                    "Wochenend-Surge (Sa & So 22:00 UTC) — Erwachter Nahma-Worldboss mit Top-Heroic-Loot & Amplify Stones."),
                ["tmr-wb-prasada"] = new(
                    "Guardian Lord Prasada",
                    "Guardian Lord Prasada",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Tue / Thu / Sat 20:00 UTC — Upper Abyss World Boss. Drops Heroic Armor, Abyssal Soulstones & Empyrean Traces.",
                    "Di / Do / Sa 20:00 UTC — Worldboss im Oberen Abyss. Droppt Heroic-Rüstung, Abyssal Soulstones & Empyrean Traces."),
                ["tmr-wb-argo"] = new(
                    "Argo, the Spirit King",
                    "Argo, the Spirit King",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Every 6h (35m) — Elemental Abyss World Boss. Drops Heroic Spellbooks/Orbs, Soulstones & Spirit Essences.",
                    "Alle 6 Std. (35 Min.) — Elementar-Worldboss im Abyss. Droppt Heroic-Waffen, Soulstones & Geisteressenzen."),
                ["tmr-wb-executor-tamasa"] = new(
                    "Executor Tamasa",
                    "Executor Tamasa",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Thu & Sat 21:30 UTC — Abyss Artifact Siege Executor Boss (Tamasa). Drops Siege Medals, Heroic Gear & AP.",
                    "Do & Sa 21:30 UTC — Abyss-Artefakt-Siege-Boss (Executor Tamasa). Droppt Medaillen, Heroic-Gear & AP."),
                ["tmr-wb-executor-argo"] = new(
                    "Executor Argo",
                    "Executor Argo",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Thu & Sat 21:30 UTC — Abyss Artifact Siege Executor Boss (Argo). Drops Siege Medals, Soulstones & AP.",
                    "Do & Sa 21:30 UTC — Abyss-Artefakt-Siege-Boss (Executor Argo). Droppt Medaillen, Soulstones & AP."),
                ["tmr-wb-executor-kaira"] = new(
                    "Executor Kaira",
                    "Executor Kaira",
                    "The Abyss (Reshanta)",
                    "Der Abyss (Reshanta)",
                    "Thu & Sat 21:30 UTC — Abyss Artifact Siege Executor Boss (Kaira). Drops Siege Medals, Amplify Stones & AP.",
                    "Do & Sa 21:30 UTC — Abyss-Artefakt-Siege-Boss (Executor Kaira). Droppt Medaillen, Amplify Stones & AP."),
                ["tmr-wb-mid-siege-bosses"] = new(
                    "Middle Reshanta Siege Bosses",
                    "Mittleres Reshanta Belagerungsbosse",
                    "Middle Reshanta Fortresses",
                    "Festungen im Mittleren Reshanta",
                    "Thu & Sat 21:30 UTC — Middle Reshanta Artifact Siege Commanders & Guardian Bosses. Drops Heroic Gear, Medals & AP.",
                    "Do & Sa 21:30 UTC — Belagerungs-Kommandanten & Wächterbosse im Mittleren Reshanta. Droppt Heroic-Gear, Medaillen & AP.")
            };

        private sealed record BossDropTemplate(
            uint ItemId,
            string NameEn,
            string NameDe,
            string IconName,
            string Grade);

        private sealed record BossMetadataEntry(
            int Level,
            string RegionKey,
            string RegionEn,
            string RegionDe,
            string Faction,
            string MapSpotEn,
            string MapSpotDe,
            string Coords,
            BossDropTemplate[] Drops);

        private static BossDropTemplate Drop(uint itemId, string nameEn, string nameDe, string iconName, string grade) =>
            new(itemId, nameEn, nameDe, iconName, grade);

        private static readonly BossDropTemplate DropManastone =
            Drop(511360003, "Superior Manastone", "Überlegener Manastein", "Icon_Item_Usable_Enchant_MagicStone_A_c_002", "Unique");
        private static readonly BossDropTemplate DropSoulstone =
            Drop(513560003, "Abyssal Soulstone", "Abgrund-Seelenstein", "Icon_Item_Usable_Enchant_SoulStone_A_c_002", "Heroic");
        private static readonly BossDropTemplate DropArcanaPve =
            Drop(535113001, "Arcana of the Grail", "Arkana des Grals", "Icon_Arcana_Grail_u_PveSet2", "Unique");
        private static readonly BossDropTemplate DropArcanaDef =
            Drop(535113002, "Arcana of the Aegis", "Arkana der Ägis", "Icon_Arcana_Grail_u_DefenceSet2", "Unique");
        private static readonly BossDropTemplate DropTheostone =
            Drop(300000011, "Heroic Theostone", "Heroischer Theostein", "Icon_Item_Usable_Godstone_WP_r_006", "Heroic");
        private static readonly BossDropTemplate DropAbyssClaymore =
            Drop(110130060, "Abyssal Claymore", "Zweihandschwert des Abgrunds", "Icon_Equip_WP_L_GS_0086_T06", "Heroic");
        private static readonly BossDropTemplate DropAbyssSword =
            Drop(110230060, "Abyssal Longsword", "Langschwert des Abgrunds", "Icon_WP_SW_0086_T06", "Heroic");
        private static readonly BossDropTemplate DropCrystal =
            Drop(531900003, "Daevanion Crystal", "Daevanion-Kristall", "Icon_Item_Usable_Potion_Skillpoint_004", "Heroic");
        private static readonly BossDropTemplate DropDraconicSoul =
            Drop(0, "Draconic Soul Fragment", "Drakonisches Seelenfragment", "Icon_Item_Craft_Drop_Draconic_Soul_All_A_u_001a", "Unique");
        private static readonly BossDropTemplate DropBracelet =
            Drop(310430046, "Ascended Bracelet", "Armband des Aufstiegs", "Icon_Acc_Bracelet_R_027", "Unique");
        private static readonly BossDropTemplate DropShugoMedal =
            Drop(532500007, "Siege Merit Emblem", "Belagerungs-Verdienstabzeichen", "Icon_Item_Currency_Get_Title_Event_A_r_001", "Special");

        private static BossMetadataEntry BossMeta(
            int level,
            string regionKey,
            string regionEn,
            string regionDe,
            string faction,
            string spotEn,
            string spotDe,
            string coords,
            params BossDropTemplate[] drops) =>
            new(level, regionKey, regionEn, regionDe, faction, spotEn, spotDe, coords, drops);

        private static readonly Dictionary<int, BossMetadataEntry> BossMetadataByMobCode = new()
        {
            // ==================== ABYSS & WORLD BOSSES (8) ====================
            [2600089] = BossMeta(62, "lower-reshanta", "Lower Reshanta", "Unteres Reshanta", "Shared",
                "Lower Reshanta · Outer Aether Spire", "Unteres Reshanta · Äußere Ätherspitze", "X: 1,842 · Y: 2,315",
                Drop(210130063, "Kaira's Chestplate", "Kairas Brustplatte", "Icon_Equip_AR_L_0012_T04_Torso", "Heroic"),
                Drop(210230062, "Kaira's Greaves", "Kairas Beinschienen", "Icon_Equip_AR_L_0012_T04_Pants", "Heroic"),
                Drop(210330062, "Kaira's Helm", "Kairas Helm", "Icon_Equip_AR_L_0012_T04_Helmet", "Heroic"),
                DropAbyssClaymore, DropSoulstone),
            [2600084] = BossMeta(63, "middle-reshanta", "Middle Reshanta", "Mittleres Reshanta", "Shared",
                "Middle Reshanta · Sulfur Fortress Core", "Mittleres Reshanta · Schwefelfestungs-Kern", "X: 2,110 · Y: 1,980",
                Drop(210130039, "Nahma's Breastplate", "Nahmas Brustpanzer", "Icon_GM_0045_T05_Torso", "Heroic"),
                Drop(210230039, "Nahma's Legplates", "Nahmas Beinplatten", "Icon_GM_0045_T05_Pants", "Heroic"),
                Drop(210330039, "Nahma's Crown", "Nahmas Krone", "Icon_GM_0045_T05_Helmet", "Heroic"),
                Drop(210430039, "Nahma's Spaulders", "Nahmas Schulterschutz", "Icon_GM_0045_T05_Shoulder", "Heroic"),
                DropTheostone),
            [2600150] = BossMeta(65, "middle-reshanta", "Middle Reshanta", "Mittleres Reshanta", "Shared",
                "Middle Reshanta · Awakened Abyssal Sanctum", "Mittleres Reshanta · Erwachtes Abgrund-Sanktum", "X: 2,140 · Y: 1,965",
                Drop(210130039, "Enraged Nahma's Hauberk", "Wütender Nahmas Panzer", "Icon_GM_0045_T05_Torso", "Heroic"),
                Drop(210530039, "Enraged Nahma's Gauntlets", "Wütender Nahmas Handschuhe", "Icon_GM_0045_T05_Gloves", "Heroic"),
                DropAbyssClaymore, DropTheostone, DropCrystal),
            [2600387] = BossMeta(64, "middle-reshanta", "Middle Reshanta", "Mittleres Reshanta", "Shared",
                "Middle Reshanta · Siel's Wings Citadel", "Mittleres Reshanta · Zitadelle von Siels Flügeln", "X: 2,480 · Y: 1,620",
                DropAbyssClaymore, DropAbyssSword, DropBracelet, DropSoulstone, DropCrystal),
            [2600068] = BossMeta(62, "lower-reshanta", "Lower Reshanta", "Unteres Reshanta", "Shared",
                "Lower Reshanta · Spirit Shrine Island", "Unteres Reshanta · Insel des Geisterschreins", "X: 1,520 · Y: 2,640",
                Drop(110430033, "Argo's Spirit Longbow", "Argos Geister-Langbogen", "Icon_WP_BW_0056_T06", "Heroic"),
                Drop(110430035, "Argo's Gale Bow", "Argos Sturmbogen", "Icon_WP_BW_0031_T06", "Heroic"),
                Drop(110430037, "Argo's Tempest Bow", "Argos Orkanbogen", "Icon_WP_BW_0041_T06", "Heroic"),
                DropArcanaPve, DropSoulstone),
            [2600096] = BossMeta(63, "middle-reshanta", "Middle Reshanta", "Mittleres Reshanta", "Shared",
                "Middle Reshanta · West Artifact Spire", "Mittleres Reshanta · West-Artefaktspitze", "X: 1,920 · Y: 1,840",
                DropAbyssClaymore, DropShugoMedal, DropSoulstone, DropTheostone, DropArcanaDef),
            [2600097] = BossMeta(63, "middle-reshanta", "Middle Reshanta", "Mittleres Reshanta", "Shared",
                "Middle Reshanta · East Artifact Spire", "Mittleres Reshanta · Ost-Artefaktspitze", "X: 2,310 · Y: 1,890",
                Drop(110430033, "Executor Argo's Bow", "Vollstrecker Argos Bogen", "Icon_WP_BW_0056_T06", "Heroic"),
                DropShugoMedal, DropSoulstone, DropArcanaPve, DropCrystal),
            [2600098] = BossMeta(63, "lower-reshanta", "Lower Reshanta", "Unteres Reshanta", "Shared",
                "Lower Reshanta · South Artifact Spire", "Unteres Reshanta · Süd-Artefaktspitze", "X: 1,780 · Y: 2,420",
                Drop(210130063, "Executor Kaira's Armor", "Vollstrecker Kairas Rüstung", "Icon_Equip_AR_L_0012_T04_Torso", "Heroic"),
                DropShugoMedal, DropTheostone, DropSoulstone, DropArcanaDef),

            // ==================== ELYOS FIELD BOSSES (24: Verteron / Eltnen / Heiron) ====================
            [2100003] = BossMeta(46, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Eastern Pilgrim Coast", "Verteron · Östliche Pilgerküste", "X: 1,640 · Y: 1,120",
                Drop(210150056, "Neikel's Jerkin", "Neikels Wams", "Icon_GM_0107_T03_Torso", "Unique"),
                Drop(210250056, "Neikel's Breeches", "Neikels Hose", "Icon_GM_0107_T03_Pants", "Unique"),
                Drop(210350056, "Neikel's Hood", "Neikels Kapuze", "Icon_GM_0107_T03_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2100040] = BossMeta(47, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Tursin Marsh Basin", "Verteron · Tursin-Sumpfbecken", "X: 1,385 · Y: 1,410",
                Drop(210150057, "Kutar's Cuirass", "Kutars Kürass", "Icon_GM_0088_T03_Torso", "Unique"),
                Drop(210250057, "Kutar's Greaves", "Kutars Beinschienen", "Icon_GM_0088_T03_Pants", "Unique"),
                Drop(210350057, "Kutar's Helm", "Kutars Helm", "Icon_GM_0088_T03_Helmet", "Unique"),
                DropManastone, DropArcanaDef),
            [2100050] = BossMeta(48, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Western Watchtower Ridge", "Verteron · Westlicher Wachturmgrat", "X: 980 · Y: 1,260",
                Drop(210150046, "Kernon's Tunic", "Kernons Tunika", "Icon_GM_0100_T02_Torso", "Unique"),
                Drop(210250046, "Kernon's Leggings", "Kernons Beinlinge", "Icon_GM_0100_T02_Pants", "Unique"),
                Drop(210350046, "Kernon's Circlet", "Kernons Reif", "Icon_GM_0100_T02_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2100076] = BossMeta(49, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Krall Arena Ruins", "Verteron · Krall-Arenaruinen", "X: 1,890 · Y: 1,540",
                Drop(210140054, "Kusan's Plate", "Kusans Platte", "Icon_GM_0122_T01_Torso", "Unique"),
                Drop(210240054, "Kusan's Chausses", "Kusans Beinpanzer", "Icon_GM_0122_T01_Pants", "Unique"),
                Drop(210340054, "Kusan's Visor", "Kusans Visier", "Icon_GM_0122_T01_Helmet", "Unique"),
                DropManastone, DropSoulstone),
            [2100077] = BossMeta(50, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Dukaki Ritual Grounds", "Verteron · Dukaki-Ritualplatz", "X: 1,720 · Y: 1,680",
                Drop(210140055, "Garshim's Vestments", "Garshims Gewand", "Icon_GM_DebGuard_03_Torso", "Unique"),
                Drop(210240055, "Garshim's Trousers", "Garshims Beinkleid", "Icon_GM_DebGuard_03_Pants", "Unique"),
                Drop(210340055, "Garshim's Mask", "Garshims Maske", "Icon_GM_DebGuard_03_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2100079] = BossMeta(50, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Citadel Gatehouse", "Verteron · Zitadellen-Torhaus", "X: 1,510 · Y: 1,790",
                Drop(210150059, "Teegant's Hauberk", "Teegants Kettenhemd", "Icon_GM_0089_T02_Torso", "Unique"),
                Drop(210250059, "Teegant's Greaves", "Teegants Beinschienen", "Icon_GM_0089_T02_Pants", "Unique"),
                Drop(210350059, "Teegant's Helm", "Teegants Helm", "Icon_GM_0089_T02_Helmet", "Unique"),
                DropManastone, DropArcanaDef),
            [2100141] = BossMeta(51, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Tolbas Blossom Grove", "Verteron · Tolbas-Blütenhain", "X: 1,190 · Y: 1,620",
                Drop(210150058, "Korin's Blossom Coat", "Korins Blütenmantel", "Icon_GM_0092_T01_Torso", "Unique"),
                Drop(210250058, "Korin's Legwraps", "Korins Beinwickel", "Icon_GM_0092_T01_Pants", "Unique"),
                Drop(210350058, "Korin's Crown", "Korins Krone", "Icon_GM_0092_T01_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2100177] = BossMeta(52, "verteron", "Verteron", "Verteron", "Elyos",
                "Verteron · Cantas Ravine", "Verteron · Cantas-Schlucht", "X: 2,010 · Y: 1,850",
                Drop(210140057, "Saursus' Scale Mail", "Saursus' Schuppenpanzer", "Icon_GM_0098_T02_Torso", "Unique"),
                Drop(210240057, "Saursus' Greaves", "Saursus' Beinschienen", "Icon_GM_0098_T02_Pants", "Unique"),
                Drop(210340057, "Saursus' Crest", "Saursus' Helm", "Icon_GM_0098_T02_Helmet", "Unique"),
                DropManastone, DropSoulstone),

            [2100178] = BossMeta(53, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Manduri Blood Gorge", "Eltnen · Manduri-Blutschlucht", "X: 1,280 · Y: 1,920",
                Drop(210140056, "Pnyn's Bloodfang Coat", "Pnyns Blutzahn-Rüstung", "Icon_GM_0094_T03_Torso", "Unique"),
                Drop(210240056, "Pnyn's Legguards", "Pnyns Beinschutz", "Icon_GM_0094_T03_Pants", "Unique"),
                Drop(210340056, "Pnyn's Hood", "Pnyns Kapuze", "Icon_GM_0094_T03_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2100582] = BossMeta(54, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Kyola Temple Courtyard", "Eltnen · Kyola-Tempelhof", "X: 1,760 · Y: 2,040",
                Drop(210140069, "Layla's Heretic Robe", "Laylas Ketzerrobe", "Icon_GM_0054_T03_Torso", "Unique"),
                Drop(210240069, "Layla's Trousers", "Laylas Beinkleid", "Icon_GM_0054_T03_Pants", "Unique"),
                Drop(210340069, "Layla's Diadem", "Laylas Diadem", "Icon_GM_0054_T03_Helmet", "Unique"),
                DropManastone, DropArcanaDef),
            [2100617] = BossMeta(55, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Eracus Subterranean Oasis", "Eltnen · Eracus-Oase", "X: 1,940 · Y: 1,380",
                Drop(210140070, "Lawa's Tentacle Armor", "Lawas Tentakelrüstung", "Icon_Equip_AR_L_0023_T04_Torso", "Unique"),
                Drop(210240070, "Lawa's Greaves", "Lawas Beinschienen", "Icon_Equip_AR_L_0023_T04_Pants", "Unique"),
                Drop(210340070, "Lawa's Helm", "Lawas Helm", "Icon_Equip_AR_L_0023_T04_Helmet", "Unique"),
                DropSoulstone, DropArcanaPve),
            [2100661] = BossMeta(55, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Mystic Dunes Altar", "Eltnen · Altar der Mystischen Dünen", "X: 2,210 · Y: 1,760",
                Drop(210140083, "Kasia's Phantasm Vest", "Kasias Trugbild-Weste", "Icon_GM_0137_T03_Torso", "Unique"),
                Drop(210240083, "Kasia's Leggings", "Kasias Beinlinge", "Icon_GM_0137_T03_Pants", "Unique"),
                Drop(210340083, "Kasia's Veil", "Kasias Schleier", "Icon_GM_0137_T03_Helmet", "Unique"),
                DropSoulstone, DropArcanaDef),
            [2100708] = BossMeta(56, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Kaiden Garrison Outpost", "Eltnen · Kaiden-Garnisonsaußenposten", "X: 2,380 · Y: 1,510",
                Drop(210140071, "Demiros' Centurion Plate", "Demiros' Zenturio-Platte", "Icon_Equip_AR_L_Ulgorn_01_Torso", "Unique"),
                Drop(210240071, "Demiros' Legplates", "Demiros' Beinplatten", "Icon_Equip_AR_L_Ulgorn_01_Pants", "Unique"),
                Drop(210340071, "Demiros' Helm", "Demiros' Helm", "Icon_GM_Ulgorn_01_Helmet", "Unique"),
                DropBracelet, DropSoulstone),
            [2100718] = BossMeta(56, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Golden Bough Sanctum", "Eltnen · Sanktum des Goldenen Zweigs", "X: 1,620 · Y: 2,290",
                Drop(210140072, "Ansas' Divine Cuirass", "Ansas' Göttlicher Kürass", "Icon_Equip_AR_L_0021_T03_Torso", "Unique"),
                Drop(210240072, "Ansas' Greaves", "Ansas' Beinschienen", "Icon_Equip_AR_L_0021_T03_Pants", "Unique"),
                Drop(210340072, "Ansas' Halo", "Ansas' Heiligenschein", "Icon_Equip_AR_L_0021_T03_Helmet", "Unique"),
                DropArcanaPve, DropSoulstone),
            [2100876] = BossMeta(57, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Sataloca's Harvest Field", "Eltnen · Satalocas Erntefeld", "X: 1,140 · Y: 2,180",
                Drop(210140073, "Moshav's Warden Plate", "Moshavs Hüterplatte", "Icon_GM_0093_T04_Torso", "Unique"),
                Drop(210240073, "Moshav's Greaves", "Moshavs Beinschienen", "Icon_GM_0093_T04_Pants", "Unique"),
                Drop(210340073, "Moshav's Helm", "Moshavs Helm", "Icon_GM_0093_T04_Helmet", "Unique"),
                DropManastone, DropSoulstone),
            [2100877] = BossMeta(57, "eltnen", "Eltnen", "Eltnen", "Elyos",
                "Eltnen · Kuriullu Sentinel Peak", "Eltnen · Kuriullu-Wächtergipfel", "X: 2,490 · Y: 2,050",
                DropAbyssSword, DropBracelet, DropSoulstone, DropManastone, DropArcanaDef),

            [2100988] = BossMeta(58, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Arbolu's Scholar Spire", "Heiron · Arbolus Gelehrtenturm", "X: 1,420 · Y: 2,340",
                Drop(210140058, "Aulla's Scholar Robe", "Aullas Gelehrtenrobe", "Icon_GM_0164_T03_Torso", "Unique"),
                Drop(210240058, "Aulla's Leggings", "Aullas Beinlinge", "Icon_GM_0164_T03_Pants", "Unique"),
                Drop(210140068, "Aulla's Mantle", "Aullas Mantel", "Icon_Equip_AR_L_0014_T03_Torso", "Unique"),
                DropArcanaPve, DropSoulstone),
            [2100989] = BossMeta(59, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Lepharist Forest Clearing", "Heiron · Lepharisten-Waldlichtung", "X: 1,710 · Y: 2,480",
                Drop(210140068, "Aullamu's Forest Armor", "Aullamus Waldrüstung", "Icon_Equip_AR_L_0014_T03_Torso", "Unique"),
                Drop(210240058, "Aullamu's Greaves", "Aullamus Beinschienen", "Icon_GM_0164_T03_Pants", "Unique"),
                DropBracelet, DropSoulstone, DropArcanaDef),
            [2100991] = BossMeta(59, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Jeiaparan Chaser Trail", "Heiron · Jeiaparan-Jägerpfad", "X: 2,080 · Y: 2,190",
                Drop(210140067, "Taulo's Chaser Coat", "Taulos Jägermantel", "Icon_GM_0146_T03_Torso", "Unique"),
                Drop(210240067, "Taulo's Trousers", "Taulos Hose", "Icon_GM_0146_T03_Pants", "Unique"),
                Drop(210340067, "Taulo's Hood", "Taulos Kapuze", "Icon_GM_0146_T03_Helmet", "Unique"),
                DropSoulstone, DropArcanaPve),
            [2101016] = BossMeta(60, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Secret Research Lab Ruins", "Heiron · Geheime Forschungslabor-Ruinen", "X: 2,340 · Y: 2,410",
                Drop(210140082, "Setram's Research Plate", "Setrams Forscherplatte", "Icon_GM_DebGuard_01_Torso", "Heroic"),
                Drop(210240082, "Setram's Legguards", "Setrams Beinschutz", "Icon_GM_DebGuard_01_Pants", "Heroic"),
                Drop(210340082, "Setram's Helm", "Setrams Helm", "Icon_GM_DebGuard_01_Helmet", "Heroic"),
                DropTheostone, DropSoulstone),
            [2101074] = BossMeta(62, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Storm Circle Citadel", "Heiron · Sturmkreis-Zitadelle", "X: 2,610 · Y: 2,520",
                Drop(210130061, "Gartua's Eternal Plate", "Gartuas Ewige Platte", "Icon_GM_0007_T05_Torso", "Heroic"),
                Drop(210230060, "Gartua's Eternal Greaves", "Gartuas Ewige Beinschienen", "Icon_GM_0007_T05_Pants", "Heroic"),
                Drop(210330060, "Gartua's Eternal Helm", "Gartuas Ewiger Helm", "Icon_GM_0007_T05_Helmet", "Heroic"),
                DropAbyssClaymore, DropTheostone),
            [2101120] = BossMeta(61, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Indratu Silent Canyon", "Heiron · Stiller Indratu-Canyon", "X: 2,450 · Y: 2,670",
                Drop(210130060, "Dartan's Silent Hauberk", "Dartans Stiller Panzer", "Icon_GM_0041_T04_Torso", "Heroic"),
                Drop(210230059, "Dartan's Silent Greaves", "Dartans Stille Beinschienen", "Icon_GM_0041_T04_Pants", "Heroic"),
                Drop(210330059, "Dartan's Silent Mask", "Dartans Stille Maske", "Icon_GM_0041_T04_Helmet", "Heroic"),
                DropSoulstone, DropDraconicSoul),
            [2101122] = BossMeta(61, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Kishar Soul Sanctuary", "Heiron · Kishar-Seelensanktum", "X: 1,920 · Y: 2,740",
                Drop(210130073, "Kashapa's Soul Cuirass", "Kashapas Seelenkürass", "Icon_Equip_AR_L_0068_T05_Torso", "Heroic"),
                Drop(210230072, "Kashapa's Soul Greaves", "Kashapas Seelenbeinschienen", "Icon_Equip_AR_L_0068_T05_Pants", "Heroic"),
                Drop(210330072, "Kashapa's Soul Crown", "Kashapas Seelenkrone", "Icon_Equip_AR_L_0068_T05_Helmet", "Heroic"),
                DropArcanaPve, DropTheostone),
            [2101131] = BossMeta(62, "heiron", "Heiron", "Heiron", "Elyos",
                "Heiron · Bakarma Command Bastion", "Heiron · Bakarma-Kommandobastion", "X: 2,790 · Y: 2,810",
                Drop(210130074, "Lagta's Commander Plate", "Lagtas Kommandantenplatte", "Icon_GM_0062_T06_Torso", "Heroic"),
                Drop(210230073, "Lagta's Commander Greaves", "Lagtas Beinschienen", "Icon_GM_0062_T06_Pants", "Heroic"),
                Drop(210330073, "Lagta's Commander Helm", "Lagtas Kommandantenhelm", "Icon_GM_0062_T06_Helmet", "Heroic"),
                DropAbyssClaymore, DropCrystal),

            // ==================== ASMODIAN FIELD BOSSES (24: Altgard / Morheim) ====================
            [2400017] = BossMeta(46, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Basfelt Frozen Crater", "Altgard · Gefrorener Basfelt-Krater", "X: 1,180 · Y: 1,320",
                Drop(210150051, "Danar's Molten Plate", "Danars Geschmolzene Platte", "Icon_GM_0101_T01_Torso", "Unique"),
                Drop(210250051, "Danar's Greaves", "Danars Beinschienen", "Icon_GM_0101_T01_Pants", "Unique"),
                Drop(210350051, "Danar's Helm", "Danars Helm", "Icon_GM_0101_T01_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2400074] = BossMeta(47, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Mosbear Obsidian Ridge", "Altgard · Mosbär-Obsidiangrat", "X: 1,410 · Y: 1,190",
                Drop(210150067, "Aed's Obsidian Hauberk", "Aeds Obsidianpanzer", "Icon_GM_0110_T01_Torso", "Unique"),
                Drop(210250067, "Aed's Legguards", "Aeds Beinschutz", "Icon_GM_0110_T01_Pants", "Unique"),
                Drop(210350067, "Aed's Warhelm", "Aeds Kriegshelm", "Icon_GM_0110_T01_Helmet", "Unique"),
                DropManastone, DropArcanaDef),
            [2400140] = BossMeta(48, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Impetusium Shrine", "Altgard · Impetusium-Schrein", "X: 1,690 · Y: 1,460",
                Drop(210150068, "Rajit's Faithful Tunic", "Rajits Treue-Tunika", "Icon_GM_0105_T03_Torso", "Unique"),
                Drop(210250068, "Rajit's Breeches", "Rajits Beinlinge", "Icon_GM_0105_T03_Pants", "Unique"),
                Drop(210350068, "Rajit's Hood", "Rajits Kapuze", "Icon_GM_0105_T03_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2400141] = BossMeta(49, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Black Claw Outpost", "Altgard · Schwarzklauen-Außenposten", "X: 1,860 · Y: 1,610",
                Drop(210150069, "Vargor's Berserker Mail", "Vargors Berserkerrüstung", "Icon_GM_0156_T02_Torso", "Unique"),
                Drop(210250069, "Vargor's Greaves", "Vargors Beinschienen", "Icon_GM_0156_T02_Pants", "Unique"),
                Drop(210350069, "Vargor's Horned Helm", "Vargors Hörnerhelm", "Icon_GM_0156_T02_Helmet", "Unique"),
                DropManastone, DropSoulstone),
            [2400212] = BossMeta(50, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Zemurru's Hunting Ground", "Altgard · Zemurrus Jagdgrund", "X: 1,290 · Y: 1,750",
                Drop(210140060, "Garsan's Predator Coat", "Garsans Raubtiermantel", "Icon_GM_0106_T04_Torso", "Unique"),
                Drop(210240060, "Garsan's Leggings", "Garsans Hose", "Icon_GM_0106_T04_Pants", "Unique"),
                Drop(210340060, "Garsan's Visage", "Garsans Visier", "Icon_GM_0106_T04_Helmet", "Unique"),
                DropManastone, DropArcanaPve),
            [2400223] = BossMeta(51, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Mahisha's Blood Hollow", "Altgard · Mahishas Blutsenke", "X: 1,540 · Y: 1,880",
                Drop(210150070, "Lannar's Bloodplate", "Lannars Blutplatte", "Icon_GM_0065_T03_Torso", "Unique"),
                Drop(210250070, "Lannar's Greaves", "Lannars Beinschienen", "Icon_GM_0065_T03_Pants", "Unique"),
                Drop(210350070, "Lannar's Helm", "Lannars Helm", "Icon_GM_0065_T03_Helmet", "Unique"),
                DropManastone, DropArcanaDef),
            [2400274] = BossMeta(52, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · MuMu Mirage Bluff", "Altgard · MuMu-Trugbildklippe", "X: 1,070 · Y: 1,920",
                Drop(210140061, "Trid's Deceiver Jerkin", "Trids Täuschungs-Wams", "Icon_GM_0095_T02_Torso", "Unique"),
                Drop(210240061, "Trid's Leggings", "Trids Beinlinge", "Icon_GM_0095_T02_Pants", "Unique"),
                Drop(210340061, "Trid's Cowl", "Trids Kapuze", "Icon_GM_0095_T02_Helmet", "Unique"),
                DropManastone, DropSoulstone),
            [2400335] = BossMeta(53, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Ice Lake Shore", "Altgard · Eisseeküste", "X: 1,980 · Y: 1,780",
                Drop(210140062, "Kelpina's Tide Robe", "Kelpinas Gezeitenrobe", "Icon_GM_0097_T03_Torso", "Unique"),
                Drop(210240062, "Kelpina's Trousers", "Kelpinas Hose", "Icon_GM_0097_T03_Pants", "Unique"),
                Drop(210340062, "Kelpina's Circlet", "Kelpinas Reif", "Icon_GM_0097_T03_Helmet", "Unique"),
                DropArcanaPve, DropSoulstone),
            [2400353] = BossMeta(53, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Watchtower Command Post", "Altgard · Wachturm-Kommandoposten", "X: 2,140 · Y: 1,590",
                Drop(210140063, "Nutah's Overseer Plate", "Nutahs Aufseherplatte", "Icon_GM_0036_T04_Torso", "Unique"),
                Drop(210240063, "Nutah's Greaves", "Nutahs Beinschienen", "Icon_GM_0036_T04_Pants", "Unique"),
                Drop(210340063, "Nutah's Helm", "Nutahs Helm", "Icon_GM_0036_T04_Helmet", "Unique"),
                DropManastone, DropSoulstone),
            [2400358] = BossMeta(54, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Spire of Shadows", "Altgard · Schatten-Turmspitze", "X: 2,260 · Y: 1,830",
                Drop(210140074, "Resana's Advisor Mantle", "Resanas Beratermantel", "Icon_Equip_AR_L_0017_T02_Torso", "Unique"),
                Drop(210240074, "Resana's Legwraps", "Resanas Beinwickel", "Icon_Equip_AR_L_0017_T02_Pants", "Unique"),
                Drop(210340074, "Resana's Crown", "Resanas Krone", "Icon_Equip_AR_L_0017_T02_Helmet", "Unique"),
                DropArcanaDef, DropSoulstone),
            [2400419] = BossMeta(54, "altgard", "Altgard", "Altgard", "Asmodian",
                "Altgard · Shadow Ops Encampment", "Altgard · Geheimoperationslager", "X: 1,790 · Y: 2,110",
                Drop(210140075, "Linx's Spec-Ops Vest", "Linx' Einsatzweste", "Icon_GM_DebGuard_02_Torso", "Unique"),
                Drop(210240075, "Linx's Legguards", "Linx' Beinschutz", "Icon_GM_DebGuard_02_Pants", "Unique"),
                Drop(210340075, "Linx's Mask", "Linx' Maske", "Icon_GM_DebGuard_02_Helmet", "Unique"),
                DropBracelet, DropSoulstone),

            [2400424] = BossMeta(55, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Desert Garrison Ruins", "Morheim · Wüstengarnisons-Ruinen", "X: 1,340 · Y: 2,190",
                Drop(210140076, "Newbold's Desecrator Plate", "Newbolds Schänderplatte", "Icon_Equip_AR_L_0013_T03_Torso", "Heroic"),
                Drop(210240076, "Newbold's Greaves", "Newbolds Beinschienen", "Icon_Equip_AR_L_0013_T03_Pants", "Heroic"),
                Drop(210340076, "Newbold's Helm", "Newbolds Helm", "Icon_Equip_AR_L_0013_T03_Helmet", "Heroic"),
                DropSoulstone, DropArcanaPve),
            [2400425] = BossMeta(56, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Salt Desert Archon Spire", "Morheim · Salzwüsten-Archonspitze", "X: 1,620 · Y: 2,310",
                Drop(210140077, "Axios' Specter Cuirass", "Axios' Gespensterkürass", "Icon_GM_0109_T04_Torso", "Heroic"),
                Drop(210240077, "Axios' Greaves", "Axios' Beinschienen", "Icon_GM_0109_T04_Pants", "Heroic"),
                Drop(210340077, "Axios' Crown", "Axios' Krone", "Icon_GM_0109_T04_Helmet", "Heroic"),
                DropTheostone, DropArcanaDef),
            [2400474] = BossMeta(56, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Alsig Village Ravine", "Morheim · Alsig-Dorfschlucht", "X: 1,910 · Y: 2,060",
                Drop(210140078, "Hardirun's Coat", "Hardiruns Mantel", "Icon_GM_0056_T03_Torso", "Unique"),
                Drop(210240078, "Hardirun's Breeches", "Hardiruns Hose", "Icon_GM_0056_T03_Pants", "Unique"),
                Drop(210340078, "Hardirun's Cap", "Hardiruns Kappe", "Icon_GM_0056_T03_Helmet", "Unique"),
                DropManastone, DropSoulstone),
            [2400504] = BossMeta(57, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Halabam Execution Grounds", "Morheim · Halabam-Richtplatz", "X: 2,140 · Y: 2,240",
                Drop(210140079, "Barthien's Executioner Mail", "Barthiens Henkerrüstung", "Icon_Equip_AR_L_0002_T04_Torso", "Heroic"),
                Drop(210240079, "Barthien's Greaves", "Barthiens Beinschienen", "Icon_Equip_AR_L_0002_T04_Pants", "Heroic"),
                Drop(210340079, "Barthien's Hood", "Barthiens Kapuze", "Icon_Equip_AR_L_0002_T04_Helmet", "Heroic"),
                DropAbyssSword, DropSoulstone),
            [2400593] = BossMeta(58, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Mist Mane Drakan Ridge", "Morheim · Nebelmähnen-Drakangrat", "X: 2,360 · Y: 2,120",
                Drop(210140080, "Guruta's Drakan Plate", "Gurutas Drakanplatte", "Icon_Equip_AR_L_0015_T03_Torso", "Heroic"),
                Drop(210240080, "Guruta's Legplates", "Gurutas Beinplatten", "Icon_Equip_AR_L_0015_T03_Pants", "Heroic"),
                Drop(210340080, "Guruta's Helm", "Gurutas Helm", "Icon_Equip_AR_L_0015_T03_Helmet", "Heroic"),
                DropDraconicSoul, DropSoulstone),
            [2400607] = BossMeta(59, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Frost Eyrie Summit", "Morheim · Frosthorst-Gipfel", "X: 1,780 · Y: 2,540",
                Drop(210140086, "Shujakan's Veteran Plate", "Shujakans Veteranenplatte", "Icon_GM_0031_T05_Torso", "Heroic"),
                Drop(210240086, "Shujakan's Greaves", "Shujakans Beinschienen", "Icon_GM_0031_T05_Pants", "Heroic"),
                Drop(210340086, "Shujakan's Helm", "Shujakans Helm", "Icon_GM_0031_T05_Helmet", "Heroic"),
                DropBracelet, DropSoulstone),
            [2400608] = BossMeta(59, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Musphel Volcanic Altar", "Morheim · Musphel-Vulkanaltar", "X: 2,040 · Y: 2,610",
                Drop(210140087, "Karuka's Visionary Robe", "Karukas Seherrobe", "Icon_GM_0035_T05_Torso", "Heroic"),
                Drop(210240087, "Karuka's Leggings", "Karukas Beinlinge", "Icon_GM_0035_T05_Pants", "Heroic"),
                Drop(210340087, "Karuka's Diadem", "Karukas Diadem", "Icon_GM_0035_T05_Helmet", "Heroic"),
                DropArcanaPve, DropTheostone),
            [2400659] = BossMeta(60, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Patema Shadow Cavern", "Morheim · Patema-Schattenhöhle", "X: 2,290 · Y: 2,480",
                Drop(210140088, "Vishwada's Shadow Coat", "Vishwadas Schattenmantel", "Icon_Equip_AR_L_0006_T05_Torso", "Heroic"),
                Drop(210240088, "Vishwada's Trousers", "Vishwadas Hose", "Icon_Equip_AR_L_0006_T05_Pants", "Heroic"),
                Drop(210340088, "Vishwada's Mask", "Vishwadas Maske", "Icon_Equip_AR_L_0006_T05_Helmet", "Heroic"),
                DropSoulstone, DropArcanaDef),
            [2400709] = BossMeta(60, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Silver Mane Glacier", "Morheim · Silbermähnen-Gletscher", "X: 2,520 · Y: 2,360",
                Drop(210140089, "Shylak's Razor Vest", "Shylaks Klingenweste", "Icon_GM_0113_T04_Torso", "Heroic"),
                Drop(210240089, "Shylak's Greaves", "Shylaks Beinschienen", "Icon_GM_0113_T04_Pants", "Heroic"),
                Drop(210340089, "Shylak's Helm", "Shylaks Helm", "Icon_GM_0113_T04_Helmet", "Heroic"),
                DropAbyssSword, DropSoulstone),
            [2400800] = BossMeta(62, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Frozen Abyssal Spire", "Morheim · Gefrorene Abgrundspitze", "X: 2,680 · Y: 2,620",
                Drop(210130101, "Gartua's Immortal Plate", "Gartuas Unsterbliche Platte", "Icon_GM_0007_T05_Torso", "Heroic"),
                Drop(210230100, "Gartua's Immortal Greaves", "Gartuas Beinschienen", "Icon_GM_0007_T05_Pants", "Heroic"),
                Drop(210330060, "Gartua's Immortal Helm", "Gartuas Helm", "Icon_GM_0007_T05_Helmet", "Heroic"),
                DropAbyssClaymore, DropTheostone),
            [2400853] = BossMeta(62, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Ice Fortress Citadel", "Morheim · Eisfestungs-Zitadelle", "X: 2,810 · Y: 2,740",
                Drop(210130105, "Lagta's Commander Plate", "Lagtas Kommandantenplatte", "Icon_GM_0062_T06_Torso", "Heroic"),
                Drop(210230104, "Lagta's Commander Greaves", "Lagtas Beinschienen", "Icon_GM_0062_T06_Pants", "Heroic"),
                Drop(210330073, "Lagta's Commander Helm", "Lagtas Kommandantenhelm", "Icon_GM_0062_T06_Helmet", "Heroic"),
                DropAbyssClaymore, DropCrystal),
            [2400854] = BossMeta(61, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Soul Rift Sanctuary", "Morheim · Seelenriss-Sanktum", "X: 2,410 · Y: 2,790",
                Drop(210130104, "Kashapa's Soul Cuirass", "Kashapas Seelenkürass", "Icon_Equip_AR_L_0068_T05_Torso", "Heroic"),
                Drop(210230103, "Kashapa's Soul Greaves", "Kashapas Seelenbeinschienen", "Icon_Equip_AR_L_0068_T05_Pants", "Heroic"),
                Drop(210330072, "Kashapa's Soul Crown", "Kashapas Seelenkrone", "Icon_Equip_AR_L_0068_T05_Helmet", "Heroic"),
                DropArcanaPve, DropTheostone),
            [2400855] = BossMeta(61, "morheim", "Morheim", "Morheim", "Asmodian",
                "Morheim · Silent Glacier Gorge", "Morheim · Stille Gletscherschlucht", "X: 2,190 · Y: 2,850",
                Drop(210130100, "Dartan's Silent Hauberk", "Dartans Stiller Panzer", "Icon_GM_0041_T04_Torso", "Heroic"),
                Drop(210230099, "Dartan's Silent Greaves", "Dartans Stille Beinschienen", "Icon_GM_0041_T04_Pants", "Heroic"),
                Drop(210330059, "Dartan's Silent Mask", "Dartans Stille Maske", "Icon_GM_0041_T04_Helmet", "Heroic"),
                DropSoulstone, DropDraconicSoul)
        };

        // Verified HTTP-200 PlayNC CDN authentic portrait icons for World Bosses, Field Bosses without helmet drops & Events
        private static readonly Dictionary<int, string> BossPortraitIconByMobCode = new()
        {
            // World & Abyss Bosses
            [2600089] = "Icon_Equip_AR_L_0012_T04_Helmet",         // Watcher Kaira
            [2600084] = "Icon_GM_0045_T05_Helmet",                 // Guardian Lord Nahma
            [2600093] = "Icon_GM_0045_T05_Helmet",                 // Guardian Lord Nahma (variant)
            [2600094] = "Icon_GM_0045_T05_Helmet",                 // Guardian Lord Nahma (variant)
            [2600150] = "icon_AD_pic_A_u_Fire_Temple",             // Enraged Guardian Lord Nahma
            [2600387] = "Icon_GM_0060_T06_Helmet",                 // Guardian Lord Prasada
            [2600068] = "Icon_GM_0050_T05_Helmet",                 // Argo, the Spirit King
            [2600096] = "Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_001", // Executor Tamasa
            [2600097] = "Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_002", // Executor Argo
            [2600098] = "Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_003", // Executor Kaira
            // Field Bosses whose drop list has no dedicated helmet item
            [2100877] = "Icon_GM_0044_T06_Helmet",                 // Sentinel K'nash
            [2100988] = "Icon_GM_0164_T03_Helmet",                 // Scholar Aulla
            [2100989] = "Icon_Equip_AR_L_0014_T03_Helmet"          // Forest Warrior Aullamu
        };

        private static readonly Dictionary<string, string> EventPortraitIconById = new(StringComparer.OrdinalIgnoreCase)
        {
            ["tmr-shugo"] = "icon_AD_pic_A_NPC_ShugoGame_01",
            ["tmr-siege"] = "Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_003",
            ["tmr-spacetime"] = "Icon_Item_Currency_AbyssTicekt_A_c_001",
            ["tmr-dim-inv"] = "Icon_Currency_Treasure_Key_Legend_002",
            ["tmr-arena"] = "ICON_GL_SKILL_006",
            ["tmr-daily-reset"] = "Icon_Arcana_Card_Hourglass_u_PveSet1",
            ["tmr-weekly-reset"] = "Icon_Arcana_Card_Compass_u_PveSet1",
            ["tmr-abyss-supply"] = "Icon_Currency_Box_Normal_Epic_02",
            ["tmr-wb-mid-siege-bosses"] = "icon_AD_pic_A_MOB_AbBoss_01",
            ["tmr-kaira"] = "icon_AD_pic_A_MOB_AbBoss_01",
            ["tmr-nahma"] = "icon_AD_pic_A_MOB_AbBoss_01",
            ["tmr-wb-enraged-nahma"] = "icon_AD_pic_A_u_Fire_Temple",
            ["tmr-wb-prasada"] = "icon_AD_pic_A_MOB_AbBoss_01",
            ["tmr-wb-argo"] = "icon_AD_pic_A_u_MOB_EvSpirit_02",
            ["tmr-wb-executor-tamasa"] = "icon_AD_pic_L_l_AbGuardian_01",
            ["tmr-wb-executor-argo"] = "icon_AD_pic_A_u_MOB_EvSpirit_02",
            ["tmr-wb-executor-kaira"] = "icon_AD_pic_D_l_AbGuardian_02"
        };

        private sealed record EndgameTaskTemplate(
            string Id,
            string Cadence,
            string CategoryId,
            int MaxCount,
            string TitleEn,
            string TitleDe,
            string NotesEn,
            string NotesDe,
            string RewardEn,
            string RewardDe);

        private static readonly (string Id, string LabelEn, string LabelDe)[] CanonicalCategories =
        {
            ("Entries", "Entries", "Eintritte"),
            ("Keys", "Keys", "Schlüssel"),
            ("Abyss Corridors", "Abyss Corridors", "Abyss-Korridore"),
            ("Dungeons & Raids", "Dungeons & Raids", "Dungeons & Raids"),
            ("Abyss & PvP", "Abyss & PvP", "Abyss & PvP"),
            ("Events & Bosses", "Events & Bosses", "Events & Bosse"),
            ("Daeva Pass", "Daeva Pass", "Daeva Pass"),
            ("Crafting & Economy", "Crafting & Economy", "Handwerk & Wirtschaft")
        };

        private sealed record MatrixChecklistDefinition(
            string Id,
            string TaskId,
            string Group,
            string Cadence,
            int MaxCount,
            string TitleEn,
            string TitleDe,
            string RegenEn,
            string RegenDe,
            string IconName,
            string RewardEn,
            string RewardDe);

        private static readonly MatrixChecklistDefinition[] MatrixDefinitions =
        {
            // Entries (100% authentic PlayNC CDN Aion 2 entrance tickets verified against official client item IDs)
            new("ent-nightmare", "tsk-daily-nightmare", "Entries", "daily", 14,
                "Nightmare Attempt Count", "Albtraum-Versuche",
                "+2 daily", "+2 täglich",
                "Icon_Ticket_Entrance_BossChallenge_001",
                "Phantasmal Fragments · Soul Codex", "Phantomfragmente · Seelenkodex"),
            new("ent-unknown-fissure", "tsk-weekly-unknown-fissure", "Entries", "weekly", 14,
                "Unknown Fissure Entry Count", "Unbekannter Riss (Eintritte)",
                "+14 weekly", "+14 wöchentlich",
                "Icon_Ticket_Entrance_DailyDungeon_001",
                "Soul Codex · Manastones · Heroic Gear", "Seelenkodex · Manasteine · Heroic-Gear"),
            new("ent-ascension-trial", "tsk-weekly-ascension", "Entries", "weekly", 3,
                "Ascension Trial Entry Count", "Aufstiegsprüfung (Eintritte)",
                "+3 weekly", "+3 wöchentlich",
                "Icon_Ticket_Entrance_Awaken_001",
                "Enhance Stones · Amplify Fragments", "Verstärkungssteine · Amplify-Fragmente"),

            // Keys (100% authentic PlayNC CDN Aion 2 reward keys)
            new("key-shugo-festival", "tsk-daily-shugo", "Keys", "daily", 21,
                "Shugo Festival Reward Key", "Shugo-Festival Belohnungsschlüssel",
                "+2 daily", "+2 täglich",
                "Icon_Currency_Treasure_Key_Legend_004",
                "Centuryroot Tokens · Daevanion Crystals", "Ginsengmarken · Daevanion-Kristalle"),
            new("key-dim-invasion", "tsk-daily-dim-key", "Keys", "daily", 7,
                "Dimensional Invasion Reward Key", "Dimensions-Invasion Belohnungsschlüssel",
                "+1 daily", "+1 täglich",
                "Icon_Currency_Treasure_Key_Legend_002",
                "Abyss Points · Empyrean Traces", "Abyss-Punkte · Empyrean Traces"),

            // Abyss Corridors (100% authentic PlayNC CDN Abyss Rift Stones & Spacetime Rift icons)
            new("cor-reshanta-root", "tsk-weekly-corridor-root", "Abyss Corridors", "weekly", 1,
                "Reshanta's Root", "Reshantas Wurzel",
                "Weekly reset", "Wöchentlicher Reset",
                "Icon_Item_Currency_AbyssTicket_A_c_002",
                "Abyss Points · Artifact Buff · Loot Chest", "Abyss-Punkte · Artefakt-Buff · Beutetruhe"),
            new("cor-sulfur-tree", "tsk-weekly-corridor-sulfur", "Abyss Corridors", "weekly", 1,
                "Sulfur Tree Island", "Schwefelbauminsel",
                "Weekly reset", "Wöchentlicher Reset",
                "Icon_Item_Currency_AbyssTicket_A_c_003",
                "Abyss Points · Sulfur Chest · Amplify Stones", "Abyss-Punkte · Schwefeltruhe · Amplify Stones"),
            new("cor-siels-wings", "tsk-weekly-corridor-siel", "Abyss Corridors", "weekly", 1,
                "Archipelago of Siel's Wings", "Archipel von Siels Flügeln",
                "Weekly reset", "Wöchentlicher Reset",
                "Icon_Item_Currency_AbyssTicekt_A_c_001",
                "Abyss Points · Wing Fragments · Manastones", "Abyss-Punkte · Flügelfragmente · Manasteine"),
            new("cor-corroded-heart", "tsk-weekly-corridor-heart", "Abyss Corridors", "weekly", 1,
                "Corroded Heart", "Korrumpiertes Herz",
                "Weekly reset", "Wöchentlicher Reset",
                "Icon_Item_Currency_AbyssTicket_A_c_004",
                "Abyss Points · Corroded Relics · Soulstones", "Abyss-Punkte · Korrumpierte Relikte · Seelensteine")
        };

        private static readonly EndgameTaskTemplate[] DefaultEndgameTemplates =
        {
            // ==================== DAILY TASKS (Reset 07:00 UTC Global / 08:00 CET / 09:00 CEST) ====================
            new(
                Id: "tsk-daily-odyle",
                Cadence: "daily",
                CategoryId: "Dungeons & Raids",
                MaxCount: 1,
                TitleEn: "Odyle Energy Cap Check (560 / 840)",
                TitleDe: "Odyle-Energie Cap-Check (560 / 840)",
                NotesEn: "Regenerates 15 Energy every 3h (cap 560 Free / 840 Quai). Spend on Expedition Conquest & Transcendence reward cubes before overflowing.",
                NotesDe: "Regeneriert 15 Energie alle 3 Std. (Cap 560 Free / 840 Quai). Vor dem Cap in Expeditions-Conquest & Transcendence-Würfeln ausgeben.",
                RewardEn: "Dungeon Reward Cubes · Heroic/Unique Gear",
                RewardDe: "Dungeon-Belohnungswürfel · Heroic/Unique-Gear"),
            new(
                Id: "tsk-daily-expedition",
                Cadence: "daily",
                CategoryId: "Dungeons & Raids",
                MaxCount: 3,
                TitleEn: "Expedition Dungeons (Conquest)",
                TitleDe: "Expeditions-Dungeons (Conquest)",
                NotesEn: "Clear Expedition Conquest tiers (Submerged Life Temple / Krao Cave) and spend Odyle Energy on end cubes.",
                NotesDe: "Expeditions-Conquest-Stufen (Submerged Life Temple / Krao Cave) laufen und Odyle-Energie für Endwürfel nutzen.",
                RewardEn: "Heroic/Unique Gear · Kinah · Soul Codex",
                RewardDe: "Heroic-/Unique-Gear · Kinah · Soul Codex"),
            new(
                Id: "tsk-daily-transcendence",
                Cadence: "daily",
                CategoryId: "Dungeons & Raids",
                MaxCount: 2,
                TitleEn: "Transcendence Dungeons (Arcana)",
                TitleDe: "Transcendence-Dungeons (Arcana)",
                NotesEn: "Clear Transcendence dungeon tiers (Deus Research Base / Sunken Temple of Life) for Arcana, Amplify Fragments & Theostones.",
                NotesDe: "Transcendence-Stufen (Deus Research Base / Sunken Temple of Life) für Arcanas, Amplify-Fragmente & Theostones abschließen.",
                RewardEn: "Arcana Cards · Amplify Fragments · Theostones",
                RewardDe: "Arcana-Karten · Amplify-Fragmente · Theostones"),
            new(
                Id: "tsk-daily-nightmare",
                Cadence: "daily",
                CategoryId: "Entries",
                MaxCount: 14,
                TitleEn: "Nightmare Attempt Count (+2 daily / 14)",
                TitleDe: "Albtraum-Versuche (+2 täglich / 14)",
                NotesEn: "Regenerates +2 Nightmare solo boss attempts daily (bankable up to 14) for Phantasmal Fragments, Soul Codex & Daevanion mats.",
                NotesDe: "Regeneriert +2 Solo-Albtraum-Versuche täglich (bis 14 ansparbar) für Phantomfragmente, Seelenkodex & Daevanion-Material.",
                RewardEn: "Phantasmal Fragments · Soul Codex · Daevanion",
                RewardDe: "Phantomfragmente · Seelenkodex · Daevanion"),
            new(
                Id: "tsk-weekly-unknown-fissure",
                Cadence: "weekly",
                CategoryId: "Entries",
                MaxCount: 14,
                TitleEn: "Unknown Fissure Entry Count (+14 weekly / 14)",
                TitleDe: "Unbekannter Riss Eintritte (+14 wöchentlich / 14)",
                NotesEn: "14 weekly Unknown Fissure entries — clear dimensional rift pockets for Soul Codex, Manastones & Heroic gear.",
                NotesDe: "14 wöchentliche Eintritte in den Unbekannten Riss — Dimensionsspalten für Seelenkodex, Manasteine & Heroic-Gear abschließen.",
                RewardEn: "Soul Codex · Manastones · Heroic Gear",
                RewardDe: "Seelenkodex · Manasteine · Heroic-Gear"),
            new(
                Id: "tsk-daily-dim-key",
                Cadence: "daily",
                CategoryId: "Keys",
                MaxCount: 7,
                TitleEn: "Dimensional Invasion Reward Key (+1 daily / 7)",
                TitleDe: "Dimensions-Invasion Belohnungsschlüssel (+1 täglich / 7)",
                NotesEn: "+1 daily Dimensional Invasion Reward Key (cap 7) — open Dimensional Core reward chests for AP & Empyrean Traces.",
                NotesDe: "+1 täglicher Belohnungsschlüssel für Dimensions-Invasionen (Cap 7) — Truhen für Abyss-Punkte & Empyrean Traces öffnen.",
                RewardEn: "Abyss Points · Empyrean Traces · Soulstones",
                RewardDe: "Abyss-Punkte · Empyrean Traces · Seelensteine"),
            new(
                Id: "tsk-weekly-corridor-root",
                Cadence: "weekly",
                CategoryId: "Abyss Corridors",
                MaxCount: 1,
                TitleEn: "Abyss Corridor: Reshanta's Root",
                TitleDe: "Abyss-Korridor: Reshantas Wurzel",
                NotesEn: "Clear weekly Abyss Corridor at Reshanta's Root for AP, Artifact buffs & Abyssal loot chests.",
                NotesDe: "Wöchentlichen Abyss-Korridor an Reshantas Wurzel für AP, Artefakt-Buffs & Beutetruhen abschließen.",
                RewardEn: "Abyss Points · Artifact Buff · Loot Chest",
                RewardDe: "Abyss-Punkte · Artefakt-Buff · Beutetruhe"),
            new(
                Id: "tsk-weekly-corridor-sulfur",
                Cadence: "weekly",
                CategoryId: "Abyss Corridors",
                MaxCount: 1,
                TitleEn: "Abyss Corridor: Sulfur Tree Island",
                TitleDe: "Abyss-Korridor: Schwefelbauminsel",
                NotesEn: "Clear weekly Abyss Corridor at Sulfur Tree Island for AP, Sulfur chests & Amplify Stones.",
                NotesDe: "Wöchentlichen Abyss-Korridor auf der Schwefelbauminsel für AP, Schwefeltruhen & Amplify Stones abschließen.",
                RewardEn: "Abyss Points · Sulfur Chest · Amplify Stones",
                RewardDe: "Abyss-Punkte · Schwefeltruhe · Amplify Stones"),
            new(
                Id: "tsk-weekly-corridor-siel",
                Cadence: "weekly",
                CategoryId: "Abyss Corridors",
                MaxCount: 1,
                TitleEn: "Abyss Corridor: Archipelago of Siel's Wings",
                TitleDe: "Abyss-Korridor: Archipel von Siels Flügeln",
                NotesEn: "Clear weekly Abyss Corridor at Archipelago of Siel's Wings for AP, Wing Fragments & Manastones.",
                NotesDe: "Wöchentlichen Abyss-Korridor im Archipel von Siels Flügeln für AP, Flügelfragmente & Manasteine abschließen.",
                RewardEn: "Abyss Points · Wing Fragments · Manastones",
                RewardDe: "Abyss-Punkte · Flügelfragmente · Manasteine"),
            new(
                Id: "tsk-weekly-corridor-heart",
                Cadence: "weekly",
                CategoryId: "Abyss Corridors",
                MaxCount: 1,
                TitleEn: "Abyss Corridor: Corroded Heart",
                TitleDe: "Abyss-Korridor: Korrumpiertes Herz",
                NotesEn: "Clear weekly Abyss Corridor at Corroded Heart for AP, Corroded Relics & Abyssal Soulstones.",
                NotesDe: "Wöchentlichen Abyss-Korridor im Korrumpierten Herz für AP, Korrumpierte Relikte & Abgrund-Seelensteine abschließen.",
                RewardEn: "Abyss Points · Corroded Relics · Soulstones",
                RewardDe: "Abyss-Punkte · Korrumpierte Relikte · Seelensteine"),
            new(
                Id: "tsk-daily-duty",
                Cadence: "daily",
                CategoryId: "Crafting & Economy",
                MaxCount: 5,
                TitleEn: "Daily Duty Missions & Root Commands",
                TitleDe: "Tägliche Duty-Missionen & Root Commands",
                NotesEn: "Finish 5 daily Duty Missions (refresh for Hidden Cube Keys, Ascension Trial & Nightmare tickets) and Reshanta Root Commands.",
                NotesDe: "5 tägliche Duty-Missionen (auf Hidden-Cube-Schlüssel, Ascension- & Nightmare-Tickets rollen) sowie Root Commands im Abyss erledigen.",
                RewardEn: "Cube Keys · Trial Tickets · Kinah",
                RewardDe: "Würfelschlüssel · Trial-Tickets · Kinah"),
            new(
                Id: "tsk-daily-shugo",
                Cadence: "daily",
                CategoryId: "Keys",
                MaxCount: 21,
                TitleEn: "Shugo Festival Reward Key (+2 daily / 21)",
                TitleDe: "Shugo-Festival Belohnungsschlüssel (+2 täglich / 21)",
                NotesEn: "Hourly Shugo Festival (:00) — +2 daily Reward Keys (cap 12 Free / 21 Membership) for Centuryroot Tokens & Daevanion Crystals.",
                NotesDe: "Stündliches Shugo-Festival (:00) — +2 tägliche Belohnungsschlüssel (Cap 12 / 21 Abo) für Ginsengmarken & Daevanion-Kristalle.",
                RewardEn: "Centuryroot Tokens · Daevanion Crystals · Kinah",
                RewardDe: "Ginsengmarken · Daevanion-Kristalle · Kinah"),
            new(
                Id: "tsk-daily-supply",
                Cadence: "daily",
                CategoryId: "Abyss & PvP",
                MaxCount: 4,
                TitleEn: "Abyss Supply Requests (Regular & Emergency)",
                TitleDe: "Abyss-Versorgungsaufträge (Regulär & Notfall)",
                NotesEn: "Complete Regular & Emergency Abyss Supply deliveries in Reshanta for Amplify Stones, Potential & Abyss Points.",
                NotesDe: "Reguläre & Notfall-Versorgungsaufträge in Reshanta für Amplify Stones, Potential & Abyss-Punkte abschließen.",
                RewardEn: "Amplify Stones · Abyss Points · Potential",
                RewardDe: "Amplify Stones · Abyss-Punkte · Potential"),
            new(
                Id: "tsk-daily-fieldboss",
                Cadence: "daily",
                CategoryId: "Events & Bosses",
                MaxCount: 2,
                TitleEn: "Field Boss Bounty Hunt",
                TitleDe: "Fieldboss-Kopfgeldjagd",
                NotesEn: "Defeat Verteron / Altgard / Reshanta Field Bosses for Heroic Gear, Manastones & Arcana Cards.",
                NotesDe: "Fieldbosse in Verteron / Altgard / Reshanta für Heroic-Gear, Manastones & Arcana-Karten besiegen.",
                RewardEn: "Heroic Gear · Manastones · Arcana",
                RewardDe: "Heroic-Gear · Manastones · Arcana"),
            new(
                Id: "tsk-daily-daevapass",
                Cadence: "daily",
                CategoryId: "Daeva Pass",
                MaxCount: 5,
                TitleEn: "Daeva Pass & Daily Attendance",
                TitleDe: "Daeva-Pass & Tägliche Anmeldung",
                NotesEn: "Claim daily Attendance & complete daily Daeva Pass objectives for Stigma Shards, Enhancement Stones & Kinah.",
                NotesDe: "Tägliche Anmeldung abholen & Daeva-Pass-Ziele für Stigma Shards, Verstärkungssteine & Kinah abschließen.",
                RewardEn: "Pass XP · Stigma Shards · Enhance Stones",
                RewardDe: "Pass-EP · Stigma Shards · Verstärkungssteine"),

            // ==================== WEEKLY TASKS (Reset Wednesday 07:00 UTC Global / 08:00 CET / 09:00 CEST) ====================
            new(
                Id: "tsk-weekly-ludra",
                Cadence: "weekly",
                CategoryId: "Dungeons & Raids",
                MaxCount: 1,
                TitleEn: "Sanctuary Raid — Abyssal Forge: Ludra",
                TitleDe: "Sanctuary-Raid — Abyssal Forge: Ludra",
                NotesEn: "Weekly 10-player Sanctuary Raid lockout (Rahu → Ketu → Ludra; 4 attempts / 1 final clear per week).",
                NotesDe: "Wöchentlicher 10-Spieler Sanctuary-Raid-Lockout (Rahu → Ketu → Ludra; 4 Versuche / 1 Endboss-Kill pro Woche).",
                RewardEn: "Heroic Weapons/Armor · Amplify Stones",
                RewardDe: "Heroic-Waffen/Rüstung · Amplify Stones"),
            new(
                Id: "tsk-weekly-ascension",
                Cadence: "weekly",
                CategoryId: "Entries",
                MaxCount: 3,
                TitleEn: "Ascension Trial Entry Count (+3 weekly / 3)",
                TitleDe: "Aufstiegsprüfung Eintritte (+3 wöchentlich / 3)",
                NotesEn: "Clear 3 weekly solo Ascension Trial entries (Nightmare Altar / Sanctum of Loathing) for Enhance & Amplify Stone Fragments.",
                NotesDe: "3 wöchentliche Solo-Aufstiegsprüfungen (Nightmare Altar / Sanctum of Loathing) für Verstärkungs- & Amplify-Fragmente abschließen.",
                RewardEn: "Enhance Stones · Amplify Fragments · Titles",
                RewardDe: "Verstärkungssteine · Amplify-Fragmente · Titel"),
            new(
                Id: "tsk-weekly-siege",
                Cadence: "weekly",
                CategoryId: "Abyss & PvP",
                MaxCount: 2,
                TitleEn: "Abyss Time (7h), Artifact Siege & Weekly AP",
                TitleDe: "Abyss-Zeit (7 Std.), Artefakt-Siege & Wochen-AP",
                NotesEn: "Participate in Thu/Sat Artifact Sieges, spend weekly 7h Abyss time / Corridors & finish weekly AP quests.",
                NotesDe: "An Do/Sa Artefakt-Belagerungen teilnehmen, 7 Std. wöchentliche Abyss-Zeit / Korridore nutzen & AP-Quests abschließen.",
                RewardEn: "Abyss Points · Siege Medals · Empyrean Traces",
                RewardDe: "Abyss-Punkte · Belagerungsmedaillen · Traces"),
            new(
                Id: "tsk-weekly-arena",
                Cadence: "weekly",
                CategoryId: "Abyss & PvP",
                MaxCount: 5,
                TitleEn: "Arena of Solitude Weekly Matches",
                TitleDe: "Arena of Solitude Wochenmatches",
                NotesEn: "Complete weekly ranked Arena of Solitude duels for PvP Potential, Arena Medals & Season Rating.",
                NotesDe: "Wöchentliche gewertete Arena-of-Solitude-Duelle für PvP-Potential, Arena-Medaillen & Saisonwertung spielen.",
                RewardEn: "PvP Potential · Arena Medals · Rating",
                RewardDe: "PvP-Potential · Arena-Medaillen · Wertung"),
            new(
                Id: "tsk-weekly-cube",
                Cadence: "weekly",
                CategoryId: "Events & Bosses",
                MaxCount: 3,
                TitleEn: "Hidden Cube Keys (Open World)",
                TitleDe: "Versteckte Würfel (Hidden Cubes)",
                NotesEn: "Open Hidden Cubes across Verteron, Altgard & Reshanta with Hidden Cube Keys for Soul Crystals, Pet mats & rare wings.",
                NotesDe: "Hidden Cubes in Verteron, Altgard & Reshanta mit Schlüsseln für Seelenkristalle, Pet-Material & seltene Flügel öffnen.",
                RewardEn: "Soul Crystals · Pet Growth · Rare Wings",
                RewardDe: "Seelenkristalle · Pet-Material · Seltene Flügel"),
            new(
                Id: "tsk-weekly-daevapass",
                Cadence: "weekly",
                CategoryId: "Daeva Pass",
                MaxCount: 3,
                TitleEn: "Weekly Daeva Pass Milestones",
                TitleDe: "Wöchentliche Daeva-Pass-Meilensteine",
                NotesEn: "Complete weekly Daeva Pass track goals for Heroic Selection Chests & Stigma Shards.",
                NotesDe: "Wöchentliche Daeva-Pass-Meilensteine für Heroic-Auswahltruhen & Stigma Shards abschließen.",
                RewardEn: "Heroic Chests · Stigma Shards · Pass XP",
                RewardDe: "Heroic-Truhen · Stigma Shards · Pass-EP"),
            new(
                Id: "tsk-weekly-exchange",
                Cadence: "weekly",
                CategoryId: "Crafting & Economy",
                MaxCount: 2,
                TitleEn: "Weekly Shop Quotas & Substance Morph",
                TitleDe: "Wöchentliche Shop-Limits & Stoffumwandlung",
                NotesEn: "Buy weekly Abyss / Nightmare / Command Shop limits (Amplify Stones, Manastones, Soul Codex) & complete weekly Substance Morph crafts.",
                NotesDe: "Wöchentliche Abyss-/Nightmare-/Command-Shop-Limits (Amplify Stones, Manastones, Soul Codex) & Stoffumwandlung abschließen.",
                RewardEn: "Amplify Stones · Soul Codex · Manastones",
                RewardDe: "Amplify Stones · Soul Codex · Manastones"),
            new(
                Id: "tsk-weekly-legion",
                Cadence: "weekly",
                CategoryId: "Crafting & Economy",
                MaxCount: 3,
                TitleEn: "Legion Weekly Contribution",
                TitleDe: "Legions-Wochenbeitrag",
                NotesEn: "Complete weekly Legion donations, Legion missions & Legion Coin vendor exchanges.",
                NotesDe: "Wöchentliche Legionsspenden, Legionsmissionen & Legionsmünzen-Tausch abschließen.",
                RewardEn: "Legion Coins · Buff Scrolls · Kinah",
                RewardDe: "Legionsmünzen · Buff-Rollen · Kinah")
        };

        private static readonly Dictionary<string, EndgameTaskTemplate> TemplateById =
            DefaultEndgameTemplates.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

        private readonly ConfigStore _store;
        private readonly Aion2CatalogService? _catalog;
        private readonly object _activeServerLock = new();
        private readonly object _autoDedupeLock = new();
        private readonly Dictionary<string, long> _recentAutoEventsMs = new(StringComparer.OrdinalIgnoreCase);
        private string _activeRegion = "";
        private int _activeServerId;
        private string _activeServerName = "";

        public LiveBossTimerService? LiveTimerSync { get; set; }

        public event Action<TimerEventItem>? BossKillSynced;
        public event Action<ChecklistResponseDto>? ChecklistsChanged;

        public TimerChecklistService(ConfigStore store, LiveBossTimerService? liveTimerSync = null, Aion2CatalogService? catalog = null)
        {
            _store = store;
            LiveTimerSync = liveTimerSync;
            _catalog = catalog;
        }

        public void SetActiveServerContext(string? region, int serverId, string? serverName)
        {
            var normRegion = !string.IsNullOrWhiteSpace(region)
                ? LiveBossTimerService.NormalizeRegion(region)
                : (serverId > 0 ? Aion2CatalogService.ResolveServerRegion(serverId) : "");
            var normName = PlayNcArmoryService.NormalizeServerName(serverName);

            if (serverId <= 0 && !string.IsNullOrWhiteSpace(normName))
                serverId = ResolveServerIdStatic(normName, normRegion);

            if (serverId > 0 && string.IsNullOrWhiteSpace(normName))
                normName = PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId));

            if (serverId > 0 && string.IsNullOrWhiteSpace(normRegion))
                normRegion = Aion2CatalogService.ResolveServerRegion(serverId);

            lock (_activeServerLock)
            {
                if (!string.IsNullOrWhiteSpace(normRegion))
                    _activeRegion = LiveBossTimerService.NormalizeRegion(normRegion);
                if (serverId > 0)
                    _activeServerId = serverId;
                if (!string.IsNullOrWhiteSpace(normName))
                    _activeServerName = normName;
            }
        }

        private (string Region, int ServerId, string ServerName) ResolveEffectiveServerContext(
            string? regionOverride,
            int serverIdOverride,
            string? serverNameOverride)
        {
            string storedRegion;
            int storedServerId;
            string storedServerName;
            lock (_activeServerLock)
            {
                storedRegion = _activeRegion;
                storedServerId = _activeServerId;
                storedServerName = _activeServerName;
            }

            var settings = _store.GetSettings();
            var region = !string.IsNullOrWhiteSpace(regionOverride)
                ? LiveBossTimerService.NormalizeRegion(regionOverride)
                : (serverIdOverride > 0 && !string.IsNullOrWhiteSpace(Aion2CatalogService.ResolveServerRegion(serverIdOverride))
                    ? LiveBossTimerService.NormalizeRegion(Aion2CatalogService.ResolveServerRegion(serverIdOverride))
                    : (!string.IsNullOrWhiteSpace(storedRegion)
                        ? storedRegion
                        : LiveBossTimerService.NormalizeRegion(settings.DefaultRegion)));

            var serverId = serverIdOverride > 0 ? serverIdOverride : storedServerId;
            var serverName = !string.IsNullOrWhiteSpace(serverNameOverride)
                ? PlayNcArmoryService.NormalizeServerName(serverNameOverride)
                : storedServerName;

            if (serverIdOverride > 0 && string.IsNullOrWhiteSpace(serverNameOverride))
            {
                var resolved = PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverIdOverride));
                if (!string.IsNullOrWhiteSpace(resolved))
                    serverName = resolved;
            }

            if (serverId <= 0 && !string.IsNullOrWhiteSpace(serverName))
                serverId = ResolveServerIdStatic(serverName, region);

            if (serverId <= 0 && string.IsNullOrWhiteSpace(serverName))
            {
                serverName = PlayNcArmoryService.NormalizeServerName(settings.DefaultServer);
                if (!string.IsNullOrWhiteSpace(serverName))
                    serverId = ResolveServerIdStatic(serverName, region);
            }

            if (serverId > 0 && string.IsNullOrWhiteSpace(serverName))
                serverName = PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId));

            return (region, serverId, serverName ?? "");
        }

        private static int ResolveServerIdStatic(string? serverName, string? region)
        {
            if (string.IsNullOrWhiteSpace(serverName))
                return 0;

            var needle = PlayNcArmoryService.NormalizeServerName(serverName);
            var normRegion = string.IsNullOrWhiteSpace(region) ? "" : LiveBossTimerService.NormalizeRegion(region);

            int[] regionDigits = normRegion switch
            {
                "kr" or "tw" => new[] { 0, 3, 1, 2, 4, 5 },
                "nae" => new[] { 1, 3, 2, 4, 5, 0 },
                "naw" => new[] { 2, 1, 3, 4, 5, 0 },
                "eu" => new[] { 3, 1, 2, 4, 5, 0 },
                "la" => new[] { 4, 3, 1, 2, 5, 0 },
                "as" => new[] { 5, 3, 1, 2, 4, 0 },
                _ => new[] { 3, 1, 2, 4, 5, 0 }
            };

            foreach (var regDigit in regionDigits)
            {
                for (int faction = 1; faction <= 2; faction++)
                {
                    int baseId = faction * 1000 + regDigit * 100;
                    for (int idx = 1; idx <= 25; idx++)
                    {
                        var candidate = Aion2CatalogService.ResolveServerName(baseId + idx);
                        if (!string.IsNullOrWhiteSpace(candidate) &&
                            string.Equals(candidate, needle, StringComparison.OrdinalIgnoreCase))
                        {
                            return baseId + idx;
                        }
                    }
                }
            }

            return 0;
        }

        private string ResolveActiveRegion()
        {
            lock (_activeServerLock)
            {
                if (!string.IsNullOrWhiteSpace(_activeRegion))
                    return _activeRegion;
            }
            return LiveBossTimerService.NormalizeRegion(_store.GetSettings().DefaultRegion);
        }

        private bool ResolveIsDe(string? langOverride)
        {
            var effective = !string.IsNullOrWhiteSpace(langOverride)
                ? langOverride
                : (_store.GetSettings().Language ?? "de");
            return effective.Trim().StartsWith("de", StringComparison.OrdinalIgnoreCase);
        }

        // ==================== TIMERS ====================

        public async Task<List<EnrichedTimerEventItem>> GetTimersForServerAsync(
            string? lang,
            string? region,
            int serverId,
            string? serverName,
            CancellationToken ct = default)
        {
            var (effRegion, effServerId, effServerName) = ResolveEffectiveServerContext(region, serverId, serverName);
            if (effServerId > 0)
                SetActiveServerContext(effRegion, effServerId, effServerName);

            var nowUtc = DateTime.UtcNow;
            LiveServerBossSnapshot? liveSnapshot = null;
            Dictionary<string, DateTime>? regionalEvents = null;

            if (LiveTimerSync is not null)
            {
                var eventTask = LiveTimerSync.GetRegionalEventNextSpawnsAsync(effRegion, nowUtc, ct);
                if (effServerId > 0)
                {
                    var bossTask = LiveTimerSync.GetServerBossSpawnsAsync(effRegion, effServerId, ct);
                    liveSnapshot = await bossTask;
                }
                regionalEvents = await eventTask;
            }

            return BuildLocalizedTimers(lang, effRegion, effServerId, effServerName, liveSnapshot, regionalEvents, nowUtc);
        }

        public List<EnrichedTimerEventItem> GetTimers(string? lang = null)
        {
            var (effRegion, effServerId, effServerName) = ResolveEffectiveServerContext(null, 0, null);
            var nowUtc = DateTime.UtcNow;
            var liveSnapshot = LiveTimerSync is not null && effServerId > 0
                ? LiveTimerSync.TryGetCachedServerBossSpawns(effRegion, effServerId)
                : null;
            var regionalEvents = LiveTimerSync?.TryGetCachedRegionalEventNextSpawns(effRegion, nowUtc);

            return BuildLocalizedTimers(lang, effRegion, effServerId, effServerName, liveSnapshot, regionalEvents, nowUtc);
        }

        private static string FormatCdnIconUrl(string? iconName)
        {
            if (string.IsNullOrWhiteSpace(iconName)) return "";
            var trimmed = iconName.Trim().TrimStart('/');
            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return trimmed;
            if (!trimmed.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                trimmed += ".png";
            return Aion2CatalogService.CdnResourcesBase + trimmed;
        }

        private string ResolveBossOrEventPortraitUrl(EnrichedTimerEventItem item, BossMetadataEntry? meta)
        {
            var cat = NormalizeTimerCategory(item.Category);
            bool isBoss = item.MobCode > 0 ||
                string.Equals(cat, "FieldBoss", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cat, "WorldBoss", StringComparison.OrdinalIgnoreCase);

            // Priority 1: Authentic real in-game PlayNC Boss Portrait artwork (icon_AD_pic_A_MOB_*.png) via Aion2CatalogService
            if (isBoss && _catalog is not null)
            {
                var catalogBossIcon = _catalog.ResolveBossOrNpcIconUrl(item.MobCode, item.Name, meta?.RegionKey ?? item.RegionKey);
                if (!string.IsNullOrWhiteSpace(catalogBossIcon))
                    return FormatCdnIconUrl(catalogBossIcon);
            }

            if (item.MobCode > 0 && BossPortraitIconByMobCode.TryGetValue(item.MobCode, out var explicitMobIcon))
                return FormatCdnIconUrl(explicitMobIcon);

            if (!string.IsNullOrWhiteSpace(item.Id) && EventPortraitIconById.TryGetValue(item.Id, out var explicitEventIcon))
                return FormatCdnIconUrl(explicitEventIcon);

            if (meta is not null && meta.Drops is { Length: > 0 })
            {
                var headDrop = meta.Drops.FirstOrDefault(d =>
                    d.IconName.Contains("Helmet", StringComparison.OrdinalIgnoreCase) ||
                    d.NameEn.Contains("Helm", StringComparison.OrdinalIgnoreCase) ||
                    d.NameEn.Contains("Crown", StringComparison.OrdinalIgnoreCase) ||
                    d.NameEn.Contains("Mask", StringComparison.OrdinalIgnoreCase));
                if (headDrop is not null && !string.IsNullOrWhiteSpace(headDrop.IconName))
                    return FormatCdnIconUrl(headDrop.IconName);
            }

            if (string.Equals(cat, "WorldBoss", StringComparison.OrdinalIgnoreCase))
                return FormatCdnIconUrl("icon_AD_pic_A_MOB_AbBoss_01");
            if (string.Equals(cat, "FieldBoss", StringComparison.OrdinalIgnoreCase))
                return FormatCdnIconUrl(string.Equals(item.Faction, "Elyos", StringComparison.OrdinalIgnoreCase)
                    ? "icon_AD_pic_L_l_AbGuardian_01"
                    : "icon_AD_pic_D_l_AbGuardian_02");
            return FormatCdnIconUrl("Icon_Arcana_Card_Bell_u_PveSet1");
        }

        private void ApplyEnrichedBossAndEventMetadata(
            EnrichedTimerEventItem copy,
            bool isDe,
            DateTime? liveObservedUtc)
        {
            copy.OpenDurationMinutes = Math.Max(1, copy.DurationMinutes);
            if (liveObservedUtc.HasValue)
                copy.LastObservedUtc = liveObservedUtc.Value.ToString("O");
            else if (!string.IsNullOrWhiteSpace(copy.LastKilledUtc))
                copy.LastObservedUtc = copy.LastKilledUtc;

            if (copy.MobCode > 0 && BossMetadataByMobCode.TryGetValue(copy.MobCode, out var meta))
            {
                copy.Level = meta.Level;
                copy.RegionKey = meta.RegionKey;
                copy.Region = isDe ? meta.RegionDe : meta.RegionEn;
                copy.Faction = meta.Faction;
                copy.MapSpot = isDe ? meta.MapSpotDe : meta.MapSpotEn;
                copy.Coords = meta.Coords;
                copy.Zone = copy.MapSpot;
                var portraitUrl = ResolveBossOrEventPortraitUrl(copy, meta);
                copy.BossIconUrl = portraitUrl;
                copy.PortraitIconUrl = portraitUrl;

                var langTag = isDe ? "de" : "en";
                foreach (var drop in meta.Drops.Take(5))
                {
                    string nameEn = drop.NameEn;
                    string nameDe = drop.NameDe;
                    string iconUrl = FormatCdnIconUrl(drop.IconName);
                    string grade = drop.Grade;

                    if (_catalog is not null && drop.ItemId > 0 &&
                        _catalog.TryResolveItem(drop.ItemId, out var catName, out var catRarity, out var catIcon, langTag))
                    {
                        if (!string.IsNullOrWhiteSpace(catName) && !catName.StartsWith("Item #", StringComparison.OrdinalIgnoreCase))
                        {
                            if (isDe) nameDe = catName; else nameEn = catName;
                        }
                        if (!string.IsNullOrWhiteSpace(catIcon) &&
                            !catIcon.Contains("Icon_Item_Usable_Godstone_WP_r_011", StringComparison.OrdinalIgnoreCase))
                            iconUrl = catIcon;
                        if (!string.IsNullOrWhiteSpace(catRarity))
                            grade = catRarity;
                    }

                    var localizedName = isDe ? nameDe : nameEn;
                    copy.DropIcons.Add(iconUrl);
                    copy.DropNames.Add(localizedName);
                    copy.Drops.Add(new TimerDropItemDto
                    {
                        ItemId = drop.ItemId,
                        Name = localizedName,
                        NameEn = nameEn,
                        NameDe = nameDe,
                        IconUrl = iconUrl,
                        Grade = grade
                    });
                }
                return;
            }

            var fallbackPortraitUrl = ResolveBossOrEventPortraitUrl(copy, null);
            copy.BossIconUrl = fallbackPortraitUrl;
            copy.PortraitIconUrl = fallbackPortraitUrl;

            // Safe fallback defaults for custom timers or scheduled Events
            var hay = $"{copy.Zone} {copy.Name} {copy.Notes}".ToLowerInvariant();
            if (copy.MobCode is >= 2400000 and < 2500000 || hay.Contains("altgard") || hay.Contains("morheim") || hay.Contains("asmodian"))
            {
                bool isMorheim = hay.Contains("morheim") || copy.IntervalHours >= 8;
                copy.Level = copy.IntervalHours >= 11 ? 62 : (copy.IntervalHours >= 8 ? 60 : 54);
                copy.RegionKey = isMorheim ? "morheim" : "altgard";
                copy.Region = isMorheim ? "Morheim" : "Altgard";
                copy.Faction = "Asmodian";
                copy.MapSpot = string.IsNullOrWhiteSpace(copy.Zone) ? copy.Region : copy.Zone;
                copy.Coords = "X: 1,850 · Y: 2,050";
            }
            else if (copy.MobCode is >= 2100000 and < 2200000 || hay.Contains("verteron") || hay.Contains("eltnen") || hay.Contains("heiron") || hay.Contains("elyos"))
            {
                bool isHeiron = hay.Contains("heiron") || copy.IntervalHours >= 8;
                copy.Level = copy.IntervalHours >= 11 ? 62 : (copy.IntervalHours >= 8 ? 60 : 54);
                copy.RegionKey = isHeiron ? "heiron" : "verteron";
                copy.Region = isHeiron ? "Heiron" : "Verteron";
                copy.Faction = "Elyos";
                copy.MapSpot = string.IsNullOrWhiteSpace(copy.Zone) ? copy.Region : copy.Zone;
                copy.Coords = "X: 1,720 · Y: 1,880";
            }
            else if (hay.Contains("middle reshanta") || hay.Contains("mittler") || string.Equals(copy.Id, "tmr-wb-mid-siege-bosses", StringComparison.OrdinalIgnoreCase))
            {
                copy.Level = string.Equals(copy.Category, "Events", StringComparison.OrdinalIgnoreCase) ? 0 : 63;
                copy.RegionKey = "middle-reshanta";
                copy.Region = isDe ? "Mittleres Reshanta" : "Middle Reshanta";
                copy.Faction = "Shared";
                copy.MapSpot = string.IsNullOrWhiteSpace(copy.Zone) ? copy.Region : copy.Zone;
                copy.Coords = "X: 2,120 · Y: 1,940";
            }
            else if (hay.Contains("reshanta") || hay.Contains("abyss") || string.Equals(copy.Category, "WorldBoss", StringComparison.OrdinalIgnoreCase))
            {
                copy.Level = string.Equals(copy.Category, "Events", StringComparison.OrdinalIgnoreCase) ? 0 : 62;
                copy.RegionKey = "lower-reshanta";
                copy.Region = isDe ? "Unteres Reshanta" : "Lower Reshanta";
                copy.Faction = "Shared";
                copy.MapSpot = string.IsNullOrWhiteSpace(copy.Zone) ? copy.Region : copy.Zone;
                copy.Coords = "X: 1,810 · Y: 2,290";
            }
            else
            {
                copy.Level = 0;
                copy.RegionKey = "global";
                copy.Region = "Global";
                copy.Faction = "Shared";
                copy.MapSpot = string.IsNullOrWhiteSpace(copy.Zone) ? "Global" : copy.Zone;
            }

            if (copy.Drops.Count == 0 &&
                (string.Equals(copy.Category, "FieldBoss", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(copy.Category, "WorldBoss", StringComparison.OrdinalIgnoreCase)))
            {
                var fallbackDrops = new[] { DropAbyssClaymore, DropSoulstone, DropManastone, DropArcanaPve };
                foreach (var d in fallbackDrops)
                {
                    var iconUrl = FormatCdnIconUrl(d.IconName);
                    var nm = isDe ? d.NameDe : d.NameEn;
                    copy.DropIcons.Add(iconUrl);
                    copy.DropNames.Add(nm);
                    copy.Drops.Add(new TimerDropItemDto
                    {
                        ItemId = d.ItemId,
                        Name = nm,
                        NameEn = d.NameEn,
                        NameDe = d.NameDe,
                        IconUrl = iconUrl,
                        Grade = d.Grade
                    });
                }
            }
        }

        private List<EnrichedTimerEventItem> BuildLocalizedTimers(
            string? lang,
            string effectiveRegion,
            int effectiveServerId,
            string effectiveServerName,
            LiveServerBossSnapshot? liveSnapshot,
            Dictionary<string, DateTime>? regionalEvents,
            DateTime nowUtc)
        {
            var isDe = ResolveIsDe(lang);
            var raw = _store.GetTimers();
            var result = new List<EnrichedTimerEventItem>(raw.Count + 1);

            const System.Globalization.DateTimeStyles utcParseStyles =
                System.Globalization.DateTimeStyles.AssumeUniversal |
                System.Globalization.DateTimeStyles.AdjustToUniversal;

            var minValidLiveUtc = nowUtc.AddMinutes(-20);
            var maxValidLiveUtc = nowUtc.AddHours(12);

            foreach (var t in raw)
            {
                var copy = new EnrichedTimerEventItem
                {
                    Id = t.Id,
                    Name = LocalizeTimerNameFallback(t.Name, isDe),
                    Category = NormalizeTimerCategory(t.Category),
                    Zone = LocalizeZone(t.Zone, isDe),
                    ScheduleType = t.ScheduleType,
                    MinuteOfHour = Math.Clamp(t.MinuteOfHour, 0, 59),
                    IntervalHours = Math.Clamp(t.IntervalHours, 1, 48),
                    AnchorHourUtc = ((t.AnchorHourUtc % 24) + 24) % 24,
                    DaysOfWeek = t.DaysOfWeek is not null ? new List<int>(t.DaysOfWeek) : new List<int>(),
                    DurationMinutes = Math.Max(1, t.DurationMinutes),
                    AlertEnabled = t.AlertEnabled,
                    Favorite = t.Favorite,
                    Color = t.Color,
                    Notes = t.Notes,
                    MobCode = t.MobCode,
                    LastKilledUtc = t.LastKilledUtc,
                    NextSpawnUtc = null,
                    SpawnSource = "schedule",
                    ServerId = effectiveServerId,
                    ServerName = effectiveServerName
                };

                if (TimerLocalizationById.TryGetValue(t.Id, out var loc))
                {
                    var nameIsBuiltIn = string.IsNullOrWhiteSpace(t.Name)
                        || string.Equals(t.Name, loc.NameEn, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(t.Name, loc.NameDe, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(t.Name, "Arena of Tactics (10v10)", StringComparison.OrdinalIgnoreCase)
                        || (!isDe && ContainsGermanTokens(t.Name));
                    if (nameIsBuiltIn)
                        copy.Name = isDe ? loc.NameDe : loc.NameEn;

                    var zoneIsBuiltIn = string.IsNullOrWhiteSpace(t.Zone)
                        || string.Equals(t.Zone, loc.ZoneEn, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(t.Zone, loc.ZoneDe, StringComparison.OrdinalIgnoreCase)
                        || (!isDe && ContainsGermanTokens(t.Zone));
                    if (zoneIsBuiltIn)
                        copy.Zone = isDe ? loc.ZoneDe : loc.ZoneEn;

                    var notesAreBuiltIn = string.IsNullOrWhiteSpace(t.Notes)
                        || string.Equals(t.Notes, loc.NotesEn, StringComparison.Ordinal)
                        || string.Equals(t.Notes, loc.NotesDe, StringComparison.Ordinal)
                        || t.Notes.Contains("—")
                        || (!isDe && ContainsGermanTokens(t.Notes));
                    if (notesAreBuiltIn)
                        copy.Notes = isDe ? loc.NotesDe : loc.NotesEn;
                }
                else if (copy.MobCode > 0 && string.Equals(copy.Category, "FieldBoss", StringComparison.OrdinalIgnoreCase))
                {
                    var notesAreBuiltIn = string.IsNullOrWhiteSpace(t.Notes)
                        || t.Notes.Contains("respawn on death", StringComparison.OrdinalIgnoreCase)
                        || t.Notes.Contains("Respawn ab Tod", StringComparison.OrdinalIgnoreCase);
                    if (notesAreBuiltIn)
                        copy.Notes = BuildFieldBossLocalizedNotes(copy, isDe);
                }

                // Live per-server spawn resolution:
                // 1. Field/Abyss Boss with MobCode > 0 -> Live NotMeter targetAt (unless local Npcap LastKilledUtc is strictly newer!)
                // 2. Otherwise local Npcap LastKilledUtc if within valid respawn window
                // 3. Otherwise regional shugo.gg schedule (EU/NA/SA/AS/KR/TW)
                DateTime? resolvedObservedUtc = null;
                if (copy.MobCode > 0)
                {
                    DateTime localKillUtc = default;
                    bool hasLocalKill = !string.IsNullOrWhiteSpace(copy.LastKilledUtc) &&
                        DateTime.TryParse(copy.LastKilledUtc, System.Globalization.CultureInfo.InvariantCulture, utcParseStyles, out localKillUtc);
                    var localNextUtc = hasLocalKill ? localKillUtc.AddHours(copy.IntervalHours) : DateTime.MinValue;
                    bool localNextValid = hasLocalKill && localNextUtc > minValidLiveUtc && localNextUtc < maxValidLiveUtc;

                    if (liveSnapshot is not null &&
                        liveSnapshot.Spawns.TryGetValue(copy.MobCode, out var liveTargetUtc) &&
                        liveTargetUtc > minValidLiveUtc &&
                        liveTargetUtc < maxValidLiveUtc)
                    {
                        DateTime? liveObservedUtc = liveSnapshot.ObservedByBoss.TryGetValue(copy.MobCode, out var bossObs)
                            ? bossObs
                            : liveSnapshot.ObservedAtUtc;
                        resolvedObservedUtc = liveObservedUtc;

                        bool localKillStrictlyNewer = hasLocalKill && localNextValid &&
                            (!liveObservedUtc.HasValue || localKillUtc > liveObservedUtc.Value);

                        if (localKillStrictlyNewer)
                        {
                            copy.NextSpawnUtc = localNextUtc.ToString("O");
                            copy.SpawnSource = "npcap-kill";
                            resolvedObservedUtc = localKillUtc;
                        }
                        else
                        {
                            copy.NextSpawnUtc = liveTargetUtc.ToString("O");
                            copy.SpawnSource = "live-server";
                        }
                    }
                    else if (localNextValid)
                    {
                        copy.NextSpawnUtc = localNextUtc.ToString("O");
                        copy.SpawnSource = "npcap-kill";
                        resolvedObservedUtc = localKillUtc;
                    }
                    else if (regionalEvents is not null && regionalEvents.TryGetValue(copy.Id, out var regBossNextUtc))
                    {
                        copy.NextSpawnUtc = regBossNextUtc.ToString("O");
                        copy.SpawnSource = "schedule";
                    }
                }
                else if (regionalEvents is not null && regionalEvents.TryGetValue(copy.Id, out var regEventNextUtc))
                {
                    copy.NextSpawnUtc = regEventNextUtc.ToString("O");
                    copy.SpawnSource = "schedule";
                }
                else if (string.Equals(copy.Id, "tmr-daily-reset", StringComparison.OrdinalIgnoreCase))
                {
                    copy.NextSpawnUtc = ComputeNextDailyResetUtc(nowUtc, effectiveRegion).ToString("O");
                    copy.SpawnSource = "schedule";
                }
                else if (string.Equals(copy.Id, "tmr-weekly-reset", StringComparison.OrdinalIgnoreCase))
                {
                    copy.NextSpawnUtc = ComputeNextWeeklyResetUtc(nowUtc, effectiveRegion).ToString("O");
                    copy.SpawnSource = "schedule";
                }

                ApplyEnrichedBossAndEventMetadata(copy, isDe, resolvedObservedUtc);
                result.Add(copy);
            }

            // Ensure Middle Reshanta Siege Bosses event exists for Event Alerts parity without mutating timers.json
            if (!result.Any(x => string.Equals(x.Id, "tmr-wb-mid-siege-bosses", StringComparison.OrdinalIgnoreCase)))
            {
                var siegeRef = result.FirstOrDefault(x => string.Equals(x.Id, "tmr-siege", StringComparison.OrdinalIgnoreCase));
                var midLoc = TimerLocalizationById["tmr-wb-mid-siege-bosses"];
                var midSiege = new EnrichedTimerEventItem
                {
                    Id = "tmr-wb-mid-siege-bosses",
                    Name = isDe ? midLoc.NameDe : midLoc.NameEn,
                    Category = "Events",
                    Zone = isDe ? midLoc.ZoneDe : midLoc.ZoneEn,
                    ScheduleType = "weekly_utc",
                    AnchorHourUtc = siegeRef?.AnchorHourUtc ?? 21,
                    MinuteOfHour = siegeRef?.MinuteOfHour ?? 30,
                    DaysOfWeek = siegeRef?.DaysOfWeek is { Count: > 0 } ? new List<int>(siegeRef.DaysOfWeek) : new List<int> { 4, 6 },
                    DurationMinutes = 45,
                    AlertEnabled = false,
                    Favorite = false,
                    Color = "#f43f5e",
                    Notes = isDe ? midLoc.NotesDe : midLoc.NotesEn,
                    NextSpawnUtc = siegeRef?.NextSpawnUtc,
                    SpawnSource = "schedule",
                    ServerId = effectiveServerId,
                    ServerName = effectiveServerName
                };
                ApplyEnrichedBossAndEventMetadata(midSiege, isDe, null);
                result.Add(midSiege);
            }

            return result;
        }

        private static string BuildFieldBossLocalizedNotes(TimerEventItem item, bool isDe)
        {
            var h = Math.Clamp(item.IntervalHours, 1, 48);
            var zone = string.IsNullOrWhiteSpace(item.Zone) ? "Field" : item.Zone;
            if (isDe)
            {
                if (h >= 11)
                    return $"{h} Std. Respawn ab Tod — Endgame-Fieldboss in {zone} (ID {item.MobCode}). Droppt Heroic-Gear, Amplify Stones & Theostones. Auto-Sync per Npcap.";
                if (h >= 8)
                    return $"{h} Std. Respawn ab Tod — Großer Fieldboss in {zone} (ID {item.MobCode}). Droppt Heroic-Waffen/Schmuck, Soulstones & Soul Codex. Auto-Sync per Npcap.";
                return $"~{h} Std. Respawn ab Tod — Offizieller Fieldboss in {zone} (ID {item.MobCode}). Droppt Unique/Heroic-Gear, Manastones & Arcana-Karten. Auto-Sync per Npcap.";
            }

            if (h >= 11)
                return $"{h}h respawn on death — Endgame {zone} Field Boss (ID {item.MobCode}). Drops Heroic Gear, Amplify Stones & Theostones. Auto-syncs live via Npcap.";
            if (h >= 8)
                return $"{h}h respawn on death — Major {zone} Field Boss (ID {item.MobCode}). Drops Heroic Weapons/Jewelry, Soulstones & Soul Codex. Auto-syncs live via Npcap.";
            return $"~{h}h respawn on death — Official {zone} Field Boss (ID {item.MobCode}). Drops Unique/Heroic Gear, Manastones & Arcana Cards. Auto-syncs live via Npcap.";
        }

        private static bool ContainsGermanTokens(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            return value.Contains('ä') || value.Contains('ö') || value.Contains('ü') || value.Contains('ß')
                || value.Contains('Ä') || value.Contains('Ö') || value.Contains('Ü')
                || value.Contains("Alle ", StringComparison.OrdinalIgnoreCase)
                || value.Contains("Jede ", StringComparison.OrdinalIgnoreCase)
                || value.Contains("Std.", StringComparison.OrdinalIgnoreCase)
                || value.Contains("Fieldboss", StringComparison.OrdinalIgnoreCase)
                || value.Contains("Regulär", StringComparison.OrdinalIgnoreCase)
                || value.Contains("Notfall", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeTimerCategory(string? category)
        {
            var raw = (category ?? string.Empty).Trim();
            if (string.Equals(raw, "WorldBoss", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "World Boss", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "Boss", StringComparison.OrdinalIgnoreCase))
                return "WorldBoss";

            if (string.Equals(raw, "FieldBoss", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "Field Boss", StringComparison.OrdinalIgnoreCase))
                return "FieldBoss";

            if (string.Equals(raw, "Events", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "Event", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "Siege", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "Reset", StringComparison.OrdinalIgnoreCase))
                return "Events";

            return string.IsNullOrWhiteSpace(raw) ? "Events" : raw;
        }

        private static string LocalizeTimerNameFallback(string name, bool isDe)
        {
            if (string.IsNullOrWhiteSpace(name) || isDe)
                return name;

            return name
                .Replace("Regulär & Notfall", "Regular & Emergency", StringComparison.OrdinalIgnoreCase)
                .Replace("Abyss-Versorgungsaufträge", "Abyss Supply Requests", StringComparison.OrdinalIgnoreCase)
                .Replace("Täglicher Reset (Daily Reset)", "Daily Reset", StringComparison.OrdinalIgnoreCase)
                .Replace("Wöchentlicher Reset (Weekly Reset)", "Weekly Reset", StringComparison.OrdinalIgnoreCase)
                .Replace("Täglicher Reset", "Daily Reset", StringComparison.OrdinalIgnoreCase)
                .Replace("Wöchentlicher Reset", "Weekly Reset", StringComparison.OrdinalIgnoreCase)
                .Replace("Artifact Siege (Artefakt-Belagerung)", "Artifact Siege", StringComparison.OrdinalIgnoreCase)
                .Replace("Artefakt-Belagerung", "Artifact Siege", StringComparison.OrdinalIgnoreCase)
                .Replace("Rift-Zonen", "Rift Zones", StringComparison.OrdinalIgnoreCase);
        }

        private static string LocalizeZone(string zone, bool isDe)
        {
            if (string.IsNullOrWhiteSpace(zone) || isDe)
                return zone;

            return zone
                .Replace("Rift-Zonen", "Rift Zones", StringComparison.OrdinalIgnoreCase)
                .Replace("Cross-Faction Rift-Grenze", "Cross-Faction Rift Border", StringComparison.OrdinalIgnoreCase)
                .Replace("Reshanta-Artefakte", "Reshanta Artifacts", StringComparison.OrdinalIgnoreCase)
                .Replace("Unterer / Mittlerer / Oberer Abyss", "Lower / Middle / Upper", StringComparison.OrdinalIgnoreCase)
                .Replace("Der Abyss (Reshanta)", "The Abyss (Reshanta)", StringComparison.OrdinalIgnoreCase)
                .Replace("Der Abyss", "The Abyss", StringComparison.OrdinalIgnoreCase)
                .Replace("Fraktionsinsel", "Faction Island", StringComparison.OrdinalIgnoreCase)
                .Replace("Oberer Abyss", "Upper Abyss", StringComparison.OrdinalIgnoreCase)
                .Replace("Unterer Abyss", "Lower Abyss", StringComparison.OrdinalIgnoreCase);
        }

        public TimerEventItem CreateTimer(TimerEventItem item)
        {
            if (string.IsNullOrWhiteSpace(item.Id))
                item.Id = "tmr-" + Guid.NewGuid().ToString("N")[..8];
            item.Category = NormalizeTimerCategory(item.Category);
            item.ScheduleType = string.IsNullOrWhiteSpace(item.ScheduleType) ? "hourly" : item.ScheduleType.Trim();
            item.DaysOfWeek = (item.DaysOfWeek ?? new List<int>())
                .Where(d => d is >= 0 and <= 6)
                .Distinct()
                .OrderBy(d => d)
                .ToList();
            item.MinuteOfHour = Math.Clamp(item.MinuteOfHour, 0, 59);
            item.AnchorHourUtc = ((item.AnchorHourUtc % 24) + 24) % 24;
            item.IntervalHours = Math.Clamp(item.IntervalHours, 1, 48);
            if (item.DurationMinutes < 1) item.DurationMinutes = 10;

            _store.Update("timers.json", ConfigStore.CreateDefaultTimers, list =>
            {
                list.Add(item);
                return list;
            });
            return item;
        }

        public TimerEventItem? UpdateTimer(string id, TimerEventItem updated)
        {
            TimerEventItem? saved = null;
            _store.Update("timers.json", ConfigStore.CreateDefaultTimers, list =>
            {
                var idx = list.FindIndex(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    var existing = list[idx];
                    updated.Id = existing.Id;
                    if (updated.MobCode <= 0 && existing.MobCode > 0)
                        updated.MobCode = existing.MobCode;
                    // Preserve live Npcap boss kill timestamp when edit payload omits lastKilledUtc (null),
                    // while still allowing an explicit empty string "" to clear it.
                    if (updated.LastKilledUtc is null && !string.IsNullOrWhiteSpace(existing.LastKilledUtc))
                        updated.LastKilledUtc = existing.LastKilledUtc;
                    updated.ScheduleType = string.IsNullOrWhiteSpace(updated.ScheduleType)
                        ? existing.ScheduleType
                        : updated.ScheduleType.Trim();
                    updated.Category = NormalizeTimerCategory(updated.Category);
                    updated.DaysOfWeek = (updated.DaysOfWeek ?? new List<int>())
                        .Where(d => d is >= 0 and <= 6)
                        .Distinct()
                        .OrderBy(d => d)
                        .ToList();
                    updated.MinuteOfHour = Math.Clamp(updated.MinuteOfHour, 0, 59);
                    updated.AnchorHourUtc = ((updated.AnchorHourUtc % 24) + 24) % 24;
                    updated.IntervalHours = Math.Clamp(updated.IntervalHours, 1, 48);
                    if (updated.DurationMinutes < 1) updated.DurationMinutes = 10;
                    list[idx] = updated;
                    saved = updated;
                }
                else if (string.Equals(id, "tmr-wb-mid-siege-bosses", StringComparison.OrdinalIgnoreCase))
                {
                    updated.Id = "tmr-wb-mid-siege-bosses";
                    updated.Category = NormalizeTimerCategory(updated.Category);
                    updated.ScheduleType = string.IsNullOrWhiteSpace(updated.ScheduleType) ? "weekly_utc" : updated.ScheduleType.Trim();
                    updated.DaysOfWeek = (updated.DaysOfWeek ?? new List<int> { 4, 6 })
                        .Where(d => d is >= 0 and <= 6)
                        .Distinct()
                        .OrderBy(d => d)
                        .ToList();
                    if (updated.DaysOfWeek.Count == 0) updated.DaysOfWeek = new List<int> { 4, 6 };
                    updated.MinuteOfHour = Math.Clamp(updated.MinuteOfHour, 0, 59);
                    updated.AnchorHourUtc = ((updated.AnchorHourUtc % 24) + 24) % 24;
                    updated.IntervalHours = Math.Clamp(updated.IntervalHours, 1, 48);
                    if (updated.DurationMinutes < 1) updated.DurationMinutes = 45;
                    list.Add(updated);
                    saved = updated;
                }
                return list;
            });
            return saved;
        }

        /// <summary>
        /// Auto-syncs an individual Field or Abyss Boss respawn timer when a live Npcap kill (0x8D04 / RemainHp == 0) is observed.
        /// Records LastKilledUtc and aligns interval_hours AnchorHourUtc/MinuteOfHour to the next respawn timestamp.
        /// </summary>
        public TimerEventItem? MarkBossKilledByCode(int mobCode, string? bossName = null)
        {
            if (mobCode <= 0 && string.IsNullOrWhiteSpace(bossName))
                return null;

            // Ensure v6 migration has run before updating timers.json
            _ = _store.GetTimers();

            TimerEventItem? synced = null;
            var nowUtc = DateTime.UtcNow;
            var cleanBossName = (bossName ?? string.Empty).Trim();

            _store.Update("timers.json", ConfigStore.CreateDefaultTimers, list =>
            {
                TimerEventItem? target = null;
                if (mobCode > 0)
                    target = list.FirstOrDefault(t => t.MobCode == mobCode);

                if (target is null && !string.IsNullOrWhiteSpace(cleanBossName))
                {
                    target = list.FirstOrDefault(t =>
                        string.Equals(t.Name, cleanBossName, StringComparison.OrdinalIgnoreCase))
                        ?? list.FirstOrDefault(t =>
                            t.Name.StartsWith(cleanBossName, StringComparison.OrdinalIgnoreCase));
                }

                if (target is null)
                    return list;

                target.LastKilledUtc = nowUtc.ToString("O");
                if (string.Equals(target.ScheduleType, "interval_hours", StringComparison.OrdinalIgnoreCase))
                {
                    var intervalH = Math.Clamp(target.IntervalHours, 1, 48);
                    var nextRespawnUtc = nowUtc.AddHours(intervalH);
                    target.AnchorHourUtc = nextRespawnUtc.Hour;
                    target.MinuteOfHour = nextRespawnUtc.Minute;
                }

                synced = target;
                return list;
            });

            if (synced is not null)
                BossKillSynced?.Invoke(synced);

            return synced;
        }

        public bool DeleteTimer(string id)
        {
            var deleted = false;
            _store.Update("timers.json", ConfigStore.CreateDefaultTimers, list =>
            {
                var removed = list.RemoveAll(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
                deleted = removed > 0;
                return list;
            });
            return deleted;
        }

        // ==================== CHECKLISTS (ENDGAME DAILY/WEEKLY + AUTO-RESET + CHARACTER SYNC) ====================

        public ChecklistResponseDto GetChecklistsResponse(string? lang = null) => GetChecklists(lang);

        public ChecklistResponseDto GetChecklists(string? lang = null)
        {
            var isDe = ResolveIsDe(lang);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var state = _store.Read(ChecklistsFileName, CreateDefaultEndgameChecklists);

            if (NeedsMigrationOrReset(state, nowUtc, region))
            {
                state = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, cur =>
                {
                    SanitizeMigrateAndAutoResetLocked(cur, nowUtc, region);
                    return cur;
                });
            }

            return BuildChecklistResponse(state, isDe, nowUtc, region);
        }

        /// <summary>
        /// Ensures the active synced PlayNC character and any account alts
        /// automatically exists in the checklist profiles, switches ActiveCharacterId to it,
        /// migrates old tasks/resets cleanly, and purges any demo characters (Vaeloria, Kaelen, Drakon).
        /// </summary>
        public ChecklistResponseDto SyncForActiveCharacter(
            string? charId,
            string charName,
            string? className,
            string? server)
        {
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var cleanName = (charName ?? string.Empty).Trim();
            var cleanClass = string.IsNullOrWhiteSpace(className) ? "Gladiator" : className.Trim();
            var cleanServer = PlayNcArmoryService.NormalizeServerName(
                string.IsNullOrWhiteSpace(server) ? "Lumiel" : server);

            if (!string.IsNullOrWhiteSpace(server))
            {
                var inferredId = ResolveServerIdStatic(cleanServer, ResolveActiveRegion());
                SetActiveServerContext(null, inferredId, cleanServer);
            }

            var region = ResolveActiveRegion();
            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);

                if (string.IsNullOrWhiteSpace(cleanName) || LegacyDemoNames.Contains(cleanName))
                    return state;

                var existing = (!string.IsNullOrWhiteSpace(charId)
                        ? state.Characters.FirstOrDefault(c => string.Equals(c.Id, charId, StringComparison.OrdinalIgnoreCase))
                        : null)
                    ?? state.Characters.FirstOrDefault(c =>
                        string.Equals(c.Name, cleanName, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(c.Server, cleanServer, StringComparison.OrdinalIgnoreCase))
                    ?? state.Characters.FirstOrDefault(c =>
                        string.Equals(c.Name, cleanName, StringComparison.OrdinalIgnoreCase));

                if (existing is not null)
                {
                    existing.Name = cleanName;
                    if (!string.IsNullOrWhiteSpace(className))
                        existing.ClassName = cleanClass;
                    if (!string.IsNullOrWhiteSpace(server))
                        existing.Server = cleanServer;
                    state.ActiveCharacterId = existing.Id;
                    return state;
                }

                var resolvedId = !string.IsNullOrWhiteSpace(charId) && !charId.StartsWith("demo-", StringComparison.OrdinalIgnoreCase)
                    ? charId.Trim()
                    : BuildCharacterSlugId(cleanName, cleanServer);

                var created = new ChecklistCharacter
                {
                    Id = resolvedId,
                    Name = cleanName,
                    ClassName = cleanClass,
                    Server = cleanServer
                };

                state.Characters.Insert(0, created);
                state.ActiveCharacterId = created.Id;
                return state;
            });

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        public ChecklistResponseDto SetActiveCharacter(string charId)
        {
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                var target = state.Characters.FirstOrDefault(c =>
                    string.Equals(c.Id, charId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Name, charId, StringComparison.OrdinalIgnoreCase));
                if (target is not null)
                    state.ActiveCharacterId = target.Id;
                return state;
            });
            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        public ChecklistResponseDto AddCharacter(ChecklistCharacter? character)
        {
            character ??= new ChecklistCharacter();
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            if (string.IsNullOrWhiteSpace(character.Id))
                character.Id = "char-" + Guid.NewGuid().ToString("N")[..8];
            if (string.IsNullOrWhiteSpace(character.Name))
                character.Name = isDe ? "Neuer Charakter" : "New Character";
            if (string.IsNullOrWhiteSpace(character.ClassName))
                character.ClassName = "Gladiator";
            character.Server = PlayNcArmoryService.NormalizeServerName(
                string.IsNullOrWhiteSpace(character.Server) ? "Lumiel" : character.Server);

            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                if (LegacyDemoIds.Contains(character.Id) || LegacyDemoNames.Contains(character.Name) ||
                    character.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
                {
                    return state;
                }
                var existing = state.Characters.FirstOrDefault(c =>
                    string.Equals(c.Name, character.Name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(c.Server, character.Server, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    existing.ClassName = character.ClassName;
                    if (string.IsNullOrWhiteSpace(state.ActiveCharacterId))
                        state.ActiveCharacterId = existing.Id;
                    return state;
                }

                state.Characters.Add(character);
                if (string.IsNullOrWhiteSpace(state.ActiveCharacterId))
                    state.ActiveCharacterId = character.Id;
                return state;
            });

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        public ChecklistResponseDto EnsureCharacter(string name, string className, string server)
        {
            if (string.IsNullOrWhiteSpace(name))
                return GetChecklists();

            return SyncForActiveCharacter(null, name, className, server);
        }

        public ChecklistResponseDto DeleteCharacter(string charId)
        {
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                state.Characters.RemoveAll(c => string.Equals(c.Id, charId, StringComparison.OrdinalIgnoreCase));
                var prefix = charId + ":";
                var keysToRemove = state.Progress.Keys
                    .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var k in keysToRemove)
                    state.Progress.Remove(k);

                if (string.Equals(state.ActiveCharacterId, charId, StringComparison.OrdinalIgnoreCase))
                    state.ActiveCharacterId = state.Characters.FirstOrDefault()?.Id ?? "";

                return state;
            });

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        public ChecklistResponseDto AddTask(ChecklistTask? task)
        {
            task ??= new ChecklistTask();
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            if (string.IsNullOrWhiteSpace(task.Id))
                task.Id = "tsk-" + Guid.NewGuid().ToString("N")[..8];
            if (string.IsNullOrWhiteSpace(task.Title))
                task.Title = isDe ? "Neue Aufgabe" : "New Task";
            if (task.MaxCount < 1)
                task.MaxCount = 1;
            task.Cadence = string.Equals(task.Cadence, "weekly", StringComparison.OrdinalIgnoreCase)
                ? "weekly"
                : "daily";
            task.Category = NormalizeCategoryId(task.Category);

            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                state.Tasks.Add(task);
                return state;
            });

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        public ChecklistResponseDto? UpdateTask(string taskId, ChecklistTask? updated)
        {
            if (updated is null) return null;
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var found = false;
            var result = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                var idx = state.Tasks.FindIndex(t => string.Equals(t.Id, taskId, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    updated.Id = state.Tasks[idx].Id;
                    if (updated.MaxCount < 1) updated.MaxCount = 1;
                    updated.Cadence = string.Equals(updated.Cadence, "weekly", StringComparison.OrdinalIgnoreCase)
                        ? "weekly"
                        : "daily";
                    updated.Category = NormalizeCategoryId(updated.Category);
                    state.Tasks[idx] = updated;
                    found = true;
                }
                return state;
            });
            return found ? BuildChecklistResponse(result, isDe, nowUtc, region) : null;
        }

        public ChecklistResponseDto DeleteTask(string taskId)
        {
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                state.Tasks.RemoveAll(t => string.Equals(t.Id, taskId, StringComparison.OrdinalIgnoreCase));
                var suffix = ":" + taskId;
                var keysToRemove = state.Progress.Keys
                    .Where(k => k.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var k in keysToRemove)
                    state.Progress.Remove(k);
                return state;
            });

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        public ChecklistResponseDto ToggleProgress(ToggleChecklistRequest? req)
        {
            req ??= new ToggleChecklistRequest();
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                if (string.IsNullOrWhiteSpace(req.TaskId))
                    return state;

                var task = state.Tasks.FirstOrDefault(t =>
                    string.Equals(t.Id, req.TaskId, StringComparison.OrdinalIgnoreCase));
                var maxCount = Math.Max(1, task?.MaxCount ?? 1);
                var charId = string.IsNullOrWhiteSpace(req.CharacterId) ? state.ActiveCharacterId : req.CharacterId;
                if (string.IsNullOrWhiteSpace(charId))
                    charId = state.Characters.FirstOrDefault()?.Id ?? "";
                if (string.IsNullOrWhiteSpace(charId))
                    return state;

                var key = $"{charId}:{req.TaskId}";
                state.Progress.TryGetValue(key, out var current);

                int next;
                if (req.SetCount.HasValue)
                {
                    next = Math.Clamp(req.SetCount.Value, 0, maxCount);
                }
                else
                {
                    next = current >= maxCount ? 0 : current + 1;
                }

                if (next <= 0)
                    state.Progress.Remove(key);
                else
                    state.Progress[key] = next;

                return state;
            });

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        public ChecklistResponseDto ResetProgress(string? cadence)
        {
            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var filter = (cadence ?? "all").Trim().ToLowerInvariant();
            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                if (filter is "daily" or "weekly")
                {
                    ClearCadenceProgressLocked(state, filter);
                    if (filter == "daily")
                        state.LastDailyResetUtc = ComputeLastDailyBoundaryUtc(nowUtc, region).ToString("O");
                    else
                        state.LastWeeklyResetUtc = ComputeLastWeeklyBoundaryUtc(nowUtc, region).ToString("O");
                }
                else
                {
                    state.Progress.Clear();
                    state.LastDailyResetUtc = ComputeLastDailyBoundaryUtc(nowUtc, region).ToString("O");
                    state.LastWeeklyResetUtc = ComputeLastWeeklyBoundaryUtc(nowUtc, region).ToString("O");
                }
                return state;
            });

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        // ==================== LIVE 1:1 AUTO-TRACKING & IDEMPOTENT BACKFILL ====================

        /// <summary>
        /// Automatically increments a checklist task up to its MaxCount when live in-game activity is observed.
        /// Thread-safe, deduplicated, and auto-binds the synced active character from my-character.json if needed.
        /// </summary>
        public ChecklistResponseDto? RecordAutoProgress(
            string taskId,
            int delta = 1,
            string? detailLabel = null,
            string? characterId = null)
        {
            var cleanTaskId = (taskId ?? "").Trim();
            if (string.IsNullOrWhiteSpace(cleanTaskId))
                return null;

            long nowMs = Environment.TickCount64;
            string dedupeKey = $"task:{cleanTaskId.ToLowerInvariant()}:{(detailLabel ?? "").Trim().ToLowerInvariant()}";
            lock (_autoDedupeLock)
            {
                if (_recentAutoEventsMs.TryGetValue(dedupeKey, out var prevMs) && (nowMs - prevMs) < 15_000)
                    return null;
                _recentAutoEventsMs[dedupeKey] = nowMs;
                if (_recentAutoEventsMs.Count > 256)
                    _recentAutoEventsMs.Clear();
            }

            return ApplyAutoTaskIncrements(new List<(string TaskId, int Delta)> { (cleanTaskId, Math.Max(1, delta)) }, characterId);
        }

        /// <summary>
        /// Alias for RecordActivity so callers can use symmetric RecordAutoActivity naming with ShopTrackerService.
        /// </summary>
        public ChecklistResponseDto? RecordAutoActivity(string activityType, string? detailLabel = null) =>
            RecordActivity(activityType, detailLabel);

        /// <summary>
        /// Maps live observed Aion 2 activities (Expedition, Conquest, Transcendence, Nightmare, Sanctuary Raid,
        /// Ascension Trials, Shugo Festival, Dimensional Invasion, Field Boss, Abyss, Arena, Hidden Cube,
        /// Supply, Duty, Legion, Daeva Pass, Exchange) directly onto verified endgame checklist tasks.
        /// </summary>
        public ChecklistResponseDto? RecordActivity(string activityType, string? detailLabel = null)
        {
            var act = NormalizeChecklistActivityType(activityType);
            if (string.IsNullOrWhiteSpace(act))
                return null;

            long nowMs = Environment.TickCount64;
            string dedupeKey = $"act:{act}:{(detailLabel ?? "").Trim().ToLowerInvariant()}";
            long cooldownMs = act is "abyss" or "hiddencube" ? 120_000 : 15_000;
            lock (_autoDedupeLock)
            {
                if (_recentAutoEventsMs.TryGetValue(dedupeKey, out var prevMs) && (nowMs - prevMs) < cooldownMs)
                    return null;
                _recentAutoEventsMs[dedupeKey] = nowMs;
                if (_recentAutoEventsMs.Count > 256)
                    _recentAutoEventsMs.Clear();
            }

            var taskIds = MapActivityToChecklistTaskIds(act);
            if (taskIds.Count == 0)
                return null;

            var increments = taskIds.Select(id => (id, 1)).ToList();
            return ApplyAutoTaskIncrements(increments, null);
        }

        /// <summary>
        /// Maps live Npcap loot &amp; item acquisitions (by verified itemId and DE/EN/KR names)
        /// directly onto matching Daily/Weekly checklist tasks.
        /// </summary>
        public ChecklistResponseDto? RecordLoot(int itemId, string? itemName, long quantity, bool isInAbyss)
        {
            var cleanName = (itemName ?? "").Trim();
            var knownCat = Aion2CatalogService.ClassifyKnownTrackedItemId(itemId);
            bool hasUsableName = !string.IsNullOrWhiteSpace(cleanName) &&
                                 !cleanName.StartsWith("Item #", StringComparison.OrdinalIgnoreCase);
            if (!hasUsableName && knownCat is null)
                return null;

            long nowMs = Environment.TickCount64;
            string dedupeKey = $"loot:{itemId}:{quantity}:{(hasUsableName ? cleanName.ToLowerInvariant() : knownCat)}";
            lock (_autoDedupeLock)
            {
                if (_recentAutoEventsMs.TryGetValue(dedupeKey, out var prevMs) && (nowMs - prevMs) < 2500)
                    return null;
                _recentAutoEventsMs[dedupeKey] = nowMs;
                if (_recentAutoEventsMs.Count > 256)
                    _recentAutoEventsMs.Clear();
            }

            var taskIds = MatchChecklistTaskIdsForLoot(itemId, hasUsableName ? cleanName : "", isInAbyss);
            if (taskIds.Count == 0)
                return null;

            var increments = taskIds.Select(id => (id, 1)).ToList();
            return ApplyAutoTaskIncrements(increments, null);
        }

        /// <summary>
        /// Idempotent startup/refresh backfill that inspects today's &amp; this week's already-recorded
        /// real encounters (combat-history.json), Abyss sessions, Arena matches, and Abyss loot (pvp.json)
        /// so Checklists and Overlay ZIEL-TRACKER immediately show accurate 1:1 progress without double-counting.
        /// </summary>
        public int SeedFromTodaysActivity(CombatEngineService combat, PvpTrackerService pvp)
        {
            if (combat is null && pvp is null)
                return 0;

            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            var dailyBoundary = ComputeLastDailyBoundaryUtc(nowUtc, region);
            var weeklyBoundary = ComputeLastWeeklyBoundaryUtc(nowUtc, region);

            var candidates = new List<(string EventKey, string TaskId, DateTime OccurredUtc)>();

            // 1. Real archived combat encounters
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

                        var taskIds = MapActivityToChecklistTaskIds(act);
                        if (taskIds.Count == 0)
                            continue;

                        var encKeyBase = string.IsNullOrWhiteSpace(enc.Id) ? $"{encUtc.Ticks}:{act}" : enc.Id.Trim();
                        foreach (var taskId in taskIds)
                        {
                            candidates.Add(($"enc:{encKeyBase}:{taskId}", taskId, encUtc));
                        }
                    }
                }
            }

            // 2. PvP Abyss sessions, Arena matches & Abyss loot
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
                        if (!TryParseUtcTimestamp(sess.StartedUtc, out var sessUtc) || sessUtc < weeklyBoundary)
                            continue;

                        candidates.Add(($"abyss:{sess.Id}:tsk-weekly-siege", "tsk-weekly-siege", sessUtc));
                    }

                    if (pvpState.ArenaMatches is { Count: > 0 })
                    {
                        foreach (var match in pvpState.ArenaMatches)
                        {
                            if (match is null || string.IsNullOrWhiteSpace(match.Id))
                                continue;
                            if (!TryParseUtcTimestamp(match.TimestampUtc, out var matchUtc) || matchUtc < weeklyBoundary)
                                continue;

                            candidates.Add(($"arena:{match.Id}:tsk-weekly-arena", "tsk-weekly-arena", matchUtc));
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

                        var taskIds = MatchChecklistTaskIdsForLoot(0, loot.ItemName, isInAbyss: true);
                        if (taskIds.Count == 0)
                            continue;

                        var lootKey = string.IsNullOrWhiteSpace(loot.Id) ? $"{lootUtc.Ticks}:{loot.ItemName}" : loot.Id.Trim();
                        foreach (var taskId in taskIds)
                        {
                            candidates.Add(($"abyssloot:{lootKey}:{taskId}", taskId, lootUtc));
                        }
                    }
                }
            }

            if (candidates.Count == 0)
                return 0;

            var seededState = _store.Read(ChecklistsSeededFileName, () => new ChecklistSeededState());
            seededState.EventIds ??= new List<string>();
            var alreadySeeded = new HashSet<string>(seededState.EventIds, StringComparer.OrdinalIgnoreCase);
            var newlySeededIds = new List<string>();
            int seededCount = 0;

            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                var charId = EnsureActiveCharacterForAutoTrackLocked(state, null);
                if (string.IsNullOrWhiteSpace(charId))
                    return state;

                foreach (var (eventKey, taskId, occurredUtc) in candidates)
                {
                    if (alreadySeeded.Contains(eventKey))
                        continue;

                    var task = state.Tasks.FirstOrDefault(t => string.Equals(t.Id, taskId, StringComparison.OrdinalIgnoreCase));
                    if (task is null)
                        continue;

                    bool isDaily = !string.Equals(task.Cadence, "weekly", StringComparison.OrdinalIgnoreCase);
                    if (isDaily && occurredUtc < dailyBoundary)
                        continue;
                    if (!isDaily && occurredUtc < weeklyBoundary)
                        continue;

                    alreadySeeded.Add(eventKey);
                    newlySeededIds.Add(eventKey);

                    var key = $"{charId}:{task.Id}";
                    state.Progress.TryGetValue(key, out var cur);
                    int maxCount = Math.Max(1, task.MaxCount);
                    if (cur >= maxCount)
                        continue;

                    state.Progress[key] = Math.Clamp(cur + 1, 0, maxCount);
                    seededCount++;
                }

                return state;
            });

            if (newlySeededIds.Count > 0)
            {
                _store.Update(ChecklistsSeededFileName, () => new ChecklistSeededState(), s =>
                {
                    s.EventIds ??= new List<string>();
                    var set = new HashSet<string>(s.EventIds, StringComparer.OrdinalIgnoreCase);
                    foreach (var id in newlySeededIds)
                    {
                        if (set.Add(id))
                            s.EventIds.Add(id);
                    }
                    if (s.EventIds.Count > 600)
                        s.EventIds = s.EventIds.Skip(s.EventIds.Count - 500).ToList();
                    return s;
                });
            }

            if (seededCount > 0)
            {
                var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
                try { ChecklistsChanged?.Invoke(response); } catch { }
            }

            return seededCount;
        }

        private ChecklistResponseDto? ApplyAutoTaskIncrements(List<(string TaskId, int Delta)> increments, string? requestedCharId)
        {
            if (increments.Count == 0)
                return null;

            var isDe = ResolveIsDe(null);
            var nowUtc = DateTime.UtcNow;
            var region = ResolveActiveRegion();
            bool changed = false;

            var updated = _store.Update(ChecklistsFileName, CreateDefaultEndgameChecklists, state =>
            {
                SanitizeMigrateAndAutoResetLocked(state, nowUtc, region);
                var charId = EnsureActiveCharacterForAutoTrackLocked(state, requestedCharId);
                if (string.IsNullOrWhiteSpace(charId))
                    return state;

                foreach (var (taskId, delta) in increments)
                {
                    var task = state.Tasks.FirstOrDefault(t => string.Equals(t.Id, taskId, StringComparison.OrdinalIgnoreCase));
                    if (task is null)
                        continue;

                    var key = $"{charId}:{task.Id}";
                    state.Progress.TryGetValue(key, out var current);
                    int maxCount = Math.Max(1, task.MaxCount);
                    if (current >= maxCount)
                        continue;

                    int next = Math.Clamp(current + Math.Max(1, delta), 0, maxCount);
                    if (next != current)
                    {
                        state.Progress[key] = next;
                        changed = true;
                    }
                }

                return state;
            });

            if (!changed)
                return null;

            var response = BuildChecklistResponse(updated, isDe, nowUtc, region);
            try { ChecklistsChanged?.Invoke(response); } catch { }
            return response;
        }

        private string EnsureActiveCharacterForAutoTrackLocked(ChecklistState state, string? requestedCharId)
        {
            if (!string.IsNullOrWhiteSpace(requestedCharId))
            {
                var matched = state.Characters.FirstOrDefault(c =>
                    string.Equals(c.Id, requestedCharId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Name, requestedCharId, StringComparison.OrdinalIgnoreCase));
                if (matched is not null)
                    return matched.Id;
            }

            if (!string.IsNullOrWhiteSpace(state.ActiveCharacterId) &&
                state.Characters.Any(c => string.Equals(c.Id, state.ActiveCharacterId, StringComparison.OrdinalIgnoreCase)))
            {
                return state.ActiveCharacterId;
            }

            if (state.Characters.Count > 0)
            {
                state.ActiveCharacterId = state.Characters[0].Id;
                return state.ActiveCharacterId;
            }

            // Auto-hydrate from my-character.json if live Npcap/Armory has already detected the player
            try
            {
                var saved = _store.Read("my-character.json", () => new DetectedCharacterDto());
                if (saved is not null && !string.IsNullOrWhiteSpace(saved.Name) && !LegacyDemoNames.Contains(saved.Name.Trim()))
                {
                    var cleanName = saved.Name.Trim();
                    var cleanServer = PlayNcArmoryService.NormalizeServerName(
                        string.IsNullOrWhiteSpace(saved.ServerName) ? _store.GetSettings().DefaultServer : saved.ServerName);
                    var cleanClass = !string.IsNullOrWhiteSpace(saved.Profile?.ClassName)
                        ? saved.Profile.ClassName.Trim()
                        : (string.IsNullOrWhiteSpace(saved.ClassName) ? "Gladiator" : saved.ClassName.Trim());
                    var charId = !string.IsNullOrWhiteSpace(saved.Profile?.Id) &&
                                 !saved.Profile.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase)
                        ? saved.Profile.Id.Trim()
                        : BuildCharacterSlugId(cleanName, cleanServer);

                    state.Characters.Insert(0, new ChecklistCharacter
                    {
                        Id = charId,
                        Name = cleanName,
                        ClassName = cleanClass,
                        Server = cleanServer
                    });
                    state.ActiveCharacterId = charId;
                    return charId;
                }
            }
            catch
            {
                // Best-effort auto-hydrate
            }

            return "";
        }

        private static string? NormalizeChecklistActivityType(string? raw)
        {
            var act = (raw ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(act))
                return null;

            return act switch
            {
                "expedition" or "conquest" or "transcendence" or "nightmare" or "sanctuary"
                    or "ascension" or "shugo" or "dimensional" or "fieldboss" or "abyss"
                    or "arena" or "hiddencube" or "cube" or "supply" or "duty"
                    or "legion" or "daevapass" or "exchange" or "shop" => act,
                _ => Aion2CatalogService.ClassifyActivityFromName(act)
            };
        }

        private static List<string> MapActivityToChecklistTaskIds(string act)
        {
            return act switch
            {
                "sanctuary" => new List<string> { "tsk-weekly-ludra" },
                "nightmare" => new List<string> { "tsk-daily-nightmare" },
                "fissure" or "unknown-fissure" => new List<string> { "tsk-weekly-unknown-fissure" },
                "shugo" => new List<string> { "tsk-daily-shugo" },
                "dimensional" => new List<string> { "tsk-daily-dim-key", "tsk-weekly-siege" },
                "ascension" => new List<string> { "tsk-weekly-ascension" },
                "transcendence" => new List<string> { "tsk-daily-transcendence", "tsk-daily-odyle" },
                "expedition" or "conquest" => new List<string> { "tsk-daily-expedition", "tsk-daily-odyle" },
                "fieldboss" => new List<string> { "tsk-daily-fieldboss" },
                "abyss" => new List<string> { "tsk-weekly-siege" },
                "arena" => new List<string> { "tsk-weekly-arena" },
                "hiddencube" or "cube" => new List<string> { "tsk-weekly-cube" },
                "supply" => new List<string> { "tsk-daily-supply" },
                "duty" => new List<string> { "tsk-daily-duty" },
                "legion" => new List<string> { "tsk-weekly-legion" },
                "daevapass" => new List<string> { "tsk-daily-daevapass", "tsk-weekly-daevapass" },
                "exchange" or "shop" => new List<string> { "tsk-weekly-exchange" },
                _ => new List<string>()
            };
        }

        private static List<string> MatchChecklistTaskIdsForLoot(int itemId, string cleanName, bool isInAbyss)
        {
            var result = new List<string>();
            var knownCat = Aion2CatalogService.ClassifyKnownTrackedItemId(itemId);

            if (knownCat is not null)
            {
                switch (knownCat)
                {
                    case "odyle-energy":
                        result.Add("tsk-daily-odyle");
                        result.Add("tsk-weekly-exchange");
                        return result;
                    case "hidden-cube-key":
                        result.Add("tsk-weekly-cube");
                        return result;
                    case "command-scroll":
                    case "duty-mission":
                        result.Add("tsk-daily-duty");
                        return result;
                    case "amplify-stone":
                        if (isInAbyss)
                            result.Add("tsk-daily-supply");
                        return result;
                    case "legion-coin":
                        result.Add("tsk-weekly-legion");
                        return result;
                    case "daeva-pass":
                        result.Add("tsk-daily-daevapass");
                        result.Add("tsk-weekly-daevapass");
                        return result;
                    case "shugo-key":
                    case "centuryroot-token":
                        result.Add("tsk-daily-shugo");
                        return result;
                    case "phantasmal-fragment":
                        result.Add("tsk-daily-nightmare");
                        return result;
                    case "ascension-ticket":
                        result.Add("tsk-weekly-ascension");
                        return result;
                    case "arena-token":
                        result.Add("tsk-weekly-arena");
                        return result;
                    case "dimensional-key":
                        result.Add("tsk-daily-dim-key");
                        result.Add("tsk-weekly-siege");
                        return result;
                    case "stigma-shard":
                    case "daevanion-crystal":
                    case "soul-codex":
                    case "potential-stone":
                    case "abyss-manastone":
                    case "abyss-soulstone":
                    case "soul-crystal":
                        result.Add("tsk-weekly-exchange");
                        return result;
                }
            }

            if (string.IsNullOrWhiteSpace(cleanName))
                return result;

            var lower = cleanName.ToLowerInvariant();
            bool isOdyleEnergy =
                ((lower.Contains("odyle") || lower.Contains("odella") || lower.Contains("odele") || lower.Contains("obyle")) &&
                 (lower.Contains("energy") || lower.Contains("energie"))) ||
                lower.Contains("odenergie") ||
                lower.Contains("oduenergie") ||
                lower.Contains("substance morph") ||
                lower.Contains("오드 에너지") ||
                lower.Contains("오델라 에너지");

            if (isOdyleEnergy)
            {
                result.Add("tsk-daily-odyle");
                result.Add("tsk-weekly-exchange");
            }
            else if (lower.Contains("hidden cube") || lower.Contains("versteckter kubus") ||
                     lower.Contains("versteckter würfel") || lower.Contains("cube key"))
            {
                result.Add("tsk-weekly-cube");
            }
            else if (lower.Contains("command scroll") || lower.Contains("befehlsrolle") ||
                     lower.Contains("root command") || lower.Contains("abyss command") ||
                     lower.Contains("base command") || lower.Contains("abyss-schriftrolle") ||
                     lower.Contains("westwurzel") || lower.Contains("ostwurzel") ||
                     lower.Contains("duty mission") || lower.Contains("duty quest") ||
                     lower.Contains("dienstmission") || lower.Contains("pflicht-quest"))
            {
                result.Add("tsk-daily-duty");
            }
            else if (lower.Contains("abyss supply") || lower.Contains("supply request") ||
                     lower.Contains("versorgungsauftrag") ||
                     (isInAbyss && (lower.Contains("amplify stone") || lower.Contains("zenitstein"))))
            {
                result.Add("tsk-daily-supply");
            }
            else if (lower.Contains("legion coin") || lower.Contains("legionsmünze"))
            {
                result.Add("tsk-weekly-legion");
            }
            else if (lower.Contains("daeva pass") || lower.Contains("daeva-pass") || lower.Contains("attendance"))
            {
                result.Add("tsk-daily-daevapass");
                result.Add("tsk-weekly-daevapass");
            }
            else if (lower.Contains("centuryroot") || lower.Contains("ginsengmarke") ||
                     lower.Contains("shugo token") || lower.Contains("shugo festival") ||
                     lower.Contains("shugofesta"))
            {
                result.Add("tsk-daily-shugo");
            }
            else if (lower.Contains("phantasmal fragment") || lower.Contains("phantomfragment") ||
                     lower.Contains("nightmare dungeon challenge ticket") || lower.Contains("albtraum-dungeon"))
            {
                result.Add("tsk-daily-nightmare");
            }
            else if (lower.Contains("ascension trial") || lower.Contains("aszensusritus"))
            {
                result.Add("tsk-weekly-ascension");
            }
            else if (lower.Contains("arena token") || lower.Contains("arenamarke"))
            {
                result.Add("tsk-weekly-arena");
            }
            else if (lower.Contains("stigma shard") || lower.Contains("stigmasplitter") ||
                     lower.Contains("daevanion crystal") || lower.Contains("daevanion-kristall") ||
                     lower.Contains("soul codex") || lower.Contains("buch der seele") ||
                     lower.Contains("potential stone") || lower.Contains("potenzial-verstärkungsstein") ||
                     ((lower.Contains("abyss") || lower.Contains("abgrund")) &&
                      (lower.Contains("manastone") || lower.Contains("manastein") ||
                       lower.Contains("soulstone") || lower.Contains("seelenstein"))) ||
                     lower.Contains("soul crystal") || lower.Contains("seelenkristall"))
            {
                result.Add("tsk-weekly-exchange");
            }

            return result;
        }

        private static bool TryParseUtcTimestamp(string? raw, out DateTime utc)
        {
            const System.Globalization.DateTimeStyles styles =
                System.Globalization.DateTimeStyles.AssumeUniversal |
                System.Globalization.DateTimeStyles.AdjustToUniversal;
            if (!string.IsNullOrWhiteSpace(raw) &&
                DateTime.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, styles, out utc))
            {
                return true;
            }
            utc = default;
            return false;
        }

        public static DateTime ComputeLastDailyBoundaryUtc(DateTime nowUtc, string? region = null)
        {
            var reg = LiveBossTimerService.NormalizeRegion(region);
            if (reg is "kr" or "tw")
            {
                var tz = LiveBossTimerService.ResolveTimeZone(reg == "kr" ? "Asia/Seoul" : "Asia/Taipei");
                var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), tz);
                var todayResetLocal = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, 5, 0, 0, DateTimeKind.Unspecified);
                var boundaryLocal = nowLocal >= todayResetLocal ? todayResetLocal : todayResetLocal.AddDays(-1);
                return TimeZoneInfo.ConvertTimeToUtc(boundaryLocal, tz);
            }

            // All Global regions (EU, NAE, NAW, SA, AS) reset simultaneously at 16:00 KST = 07:00 UTC
            var todayReset = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, 7, 0, 0, DateTimeKind.Utc);
            return nowUtc >= todayReset ? todayReset : todayReset.AddDays(-1);
        }

        public static DateTime ComputeNextDailyResetUtc(DateTime nowUtc, string? region = null) =>
            ComputeLastDailyBoundaryUtc(nowUtc, region).AddDays(1);

        public static DateTime ComputeLastWeeklyBoundaryUtc(DateTime nowUtc, string? region = null)
        {
            var reg = LiveBossTimerService.NormalizeRegion(region);
            if (reg is "kr" or "tw")
            {
                var tz = LiveBossTimerService.ResolveTimeZone(reg == "kr" ? "Asia/Seoul" : "Asia/Taipei");
                var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), tz);
                int daysSinceWedLocal = ((int)nowLocal.DayOfWeek - (int)DayOfWeek.Wednesday + 7) % 7;
                var candidateLocal = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, 5, 0, 0, DateTimeKind.Unspecified)
                    .AddDays(-daysSinceWedLocal);
                var boundaryLocal = nowLocal >= candidateLocal ? candidateLocal : candidateLocal.AddDays(-7);
                return TimeZoneInfo.ConvertTimeToUtc(boundaryLocal, tz);
            }

            // Wednesday = DayOfWeek.Wednesday (3), 07:00 UTC (16:00 KST) for all Global regions
            int daysSinceWed = ((int)nowUtc.DayOfWeek - (int)DayOfWeek.Wednesday + 7) % 7;
            var candidate = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, 7, 0, 0, DateTimeKind.Utc)
                .AddDays(-daysSinceWed);
            return nowUtc >= candidate ? candidate : candidate.AddDays(-7);
        }

        public static DateTime ComputeNextWeeklyResetUtc(DateTime nowUtc, string? region = null) =>
            ComputeLastWeeklyBoundaryUtc(nowUtc, region).AddDays(7);

        // ==================== MIGRATION, SANITIZATION & AUTO-RESET ====================

        public static ChecklistState CreateDefaultEndgameChecklists()
        {
            var nowUtc = DateTime.UtcNow;
            return new ChecklistState
            {
                ActiveCharacterId = "",
                Characters = new List<ChecklistCharacter>(),
                Tasks = DefaultEndgameTemplates.Select(t => new ChecklistTask
                {
                    Id = t.Id,
                    Title = t.TitleEn,
                    Cadence = t.Cadence,
                    Category = t.CategoryId,
                    MaxCount = t.MaxCount,
                    Notes = t.NotesEn,
                    RewardHint = t.RewardEn
                }).ToList(),
                Progress = new Dictionary<string, int>(),
                LastDailyResetUtc = ComputeLastDailyBoundaryUtc(nowUtc).ToString("O"),
                LastWeeklyResetUtc = ComputeLastWeeklyBoundaryUtc(nowUtc).ToString("O")
            };
        }

        private static bool NeedsMigrationOrReset(ChecklistState state, DateTime nowUtc, string? region = null)
        {
            if (state.Characters is null || state.Tasks is null || state.Progress is null)
                return true;

            if (HasLegacyDemoCharacters(state) || NeedsActiveCharacterRepair(state))
                return true;

            // Legacy outdated tasks present or missing any of the 15 authentic endgame tasks
            if (state.Tasks.Any(t => LegacyTaskMigrationMap.ContainsKey(t.Id)))
                return true;

            var existingTaskIds = state.Tasks.Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (DefaultEndgameTemplates.Any(def => !existingTaskIds.Contains(def.Id)))
                return true;

            // Upgrade legacy capped matrix task counts (e.g. old nightmare=2 -> 14, shugo=3 -> 21)
            if (state.Tasks.Any(t =>
                (string.Equals(t.Id, "tsk-daily-nightmare", StringComparison.OrdinalIgnoreCase) && t.MaxCount < 14) ||
                (string.Equals(t.Id, "tsk-daily-shugo", StringComparison.OrdinalIgnoreCase) && t.MaxCount < 21)))
                return true;

            // Check if daily or weekly auto-reset boundary has elapsed
            var lastDailyBoundary = ComputeLastDailyBoundaryUtc(nowUtc, region);
            var lastWeeklyBoundary = ComputeLastWeeklyBoundaryUtc(nowUtc, region);

            const System.Globalization.DateTimeStyles utcParseStyles =
                System.Globalization.DateTimeStyles.AssumeUniversal |
                System.Globalization.DateTimeStyles.AdjustToUniversal;

            if (string.IsNullOrWhiteSpace(state.LastDailyResetUtc) ||
                !DateTime.TryParse(state.LastDailyResetUtc, System.Globalization.CultureInfo.InvariantCulture, utcParseStyles, out var lastDaily) ||
                lastDaily < lastDailyBoundary)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(state.LastWeeklyResetUtc) ||
                !DateTime.TryParse(state.LastWeeklyResetUtc, System.Globalization.CultureInfo.InvariantCulture, utcParseStyles, out var lastWeekly) ||
                lastWeekly < lastWeeklyBoundary)
            {
                return true;
            }

            return false;
        }

        private static bool HasLegacyDemoCharacters(ChecklistState state) =>
            state.Characters.Any(c =>
                LegacyDemoIds.Contains(c.Id) ||
                LegacyDemoNames.Contains(c.Name) ||
                c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase));

        private static bool NeedsActiveCharacterRepair(ChecklistState state) =>
            state.Characters.Count > 0 &&
            (string.IsNullOrWhiteSpace(state.ActiveCharacterId) ||
             !state.Characters.Any(c => string.Equals(c.Id, state.ActiveCharacterId, StringComparison.OrdinalIgnoreCase)));

        private static void SanitizeMigrateAndAutoResetLocked(ChecklistState state, DateTime nowUtc, string? region = null)
        {
            state.Characters ??= new();
            state.Tasks ??= new();
            state.Progress ??= new();

            // 1. Purge demo characters (Vaeloria, Kaelen, Drakon) and their progress keys
            var removedCharIds = state.Characters
                .Where(c =>
                    LegacyDemoIds.Contains(c.Id) ||
                    LegacyDemoNames.Contains(c.Name) ||
                    c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
                .Select(c => c.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (removedCharIds.Count > 0)
            {
                state.Characters.RemoveAll(c => removedCharIds.Contains(c.Id));
                var staleCharKeys = state.Progress.Keys
                    .Where(k =>
                    {
                        var sep = k.IndexOf(':');
                        return sep > 0 && removedCharIds.Contains(k[..sep]);
                    })
                    .ToList();
                foreach (var k in staleCharKeys)
                    state.Progress.Remove(k);
            }

            // 2. Migrate outdated legacy tasks -> complete Aion 2 Endgame Daily & Weekly Checklist
            bool hasLegacyTasks = state.Tasks.Any(t => LegacyTaskMigrationMap.ContainsKey(t.Id));
            var existingIds = state.Tasks.Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool missingDefaults = DefaultEndgameTemplates.Any(def => !existingIds.Contains(def.Id));
            bool needsCapUpgrade = state.Tasks.Any(t =>
                (string.Equals(t.Id, "tsk-daily-nightmare", StringComparison.OrdinalIgnoreCase) && t.MaxCount < 14) ||
                (string.Equals(t.Id, "tsk-daily-shugo", StringComparison.OrdinalIgnoreCase) && t.MaxCount < 21));

            if (hasLegacyTasks || missingDefaults || needsCapUpgrade)
            {
                // Carry over any existing progress from legacy task IDs to their mapped new task IDs
                if (hasLegacyTasks)
                {
                    var progressSnapshot = state.Progress.ToList();
                    foreach (var (key, count) in progressSnapshot)
                    {
                        var sep = key.IndexOf(':');
                        if (sep <= 0) continue;
                        var charPart = key[..sep];
                        var taskPart = key[(sep + 1)..];
                        if (!LegacyTaskMigrationMap.TryGetValue(taskPart, out var newTaskId))
                            continue;

                        state.Progress.Remove(key);
                        if (!string.IsNullOrWhiteSpace(newTaskId) && count > 0)
                        {
                            var newKey = $"{charPart}:{newTaskId}";
                            int maxCap = TemplateById.TryGetValue(newTaskId, out var tmpl) ? tmpl.MaxCount : count;
                            state.Progress[newKey] = Math.Min(maxCap, Math.Max(state.Progress.GetValueOrDefault(newKey), count));
                        }
                    }

                    state.Tasks.RemoveAll(t => LegacyTaskMigrationMap.ContainsKey(t.Id));
                }

                // Preserve any custom user-created tasks
                var customTasks = state.Tasks
                    .Where(t => !TemplateById.ContainsKey(t.Id))
                    .ToList();

                var rebuiltTasks = new List<ChecklistTask>(DefaultEndgameTemplates.Length + customTasks.Count);
                foreach (var tmpl in DefaultEndgameTemplates)
                {
                    var existing = state.Tasks.FirstOrDefault(t => string.Equals(t.Id, tmpl.Id, StringComparison.OrdinalIgnoreCase));
                    rebuiltTasks.Add(new ChecklistTask
                    {
                        Id = tmpl.Id,
                        Title = tmpl.TitleEn,
                        Cadence = tmpl.Cadence,
                        Category = tmpl.CategoryId,
                        MaxCount = existing is not null && existing.MaxCount > 0
                            ? Math.Max(existing.MaxCount, tmpl.MaxCount)
                            : tmpl.MaxCount,
                        Notes = tmpl.NotesEn,
                        RewardHint = tmpl.RewardEn
                    });
                }

                foreach (var custom in customTasks)
                {
                    custom.Category = NormalizeCategoryId(custom.Category);
                    rebuiltTasks.Add(custom);
                }

                state.Tasks = rebuiltTasks;
            }

            // 3. Auto-reset daily (07:00 UTC Global) and weekly (Wednesday 07:00 UTC Global) progress on load
            var lastDailyBoundary = ComputeLastDailyBoundaryUtc(nowUtc, region);
            var lastWeeklyBoundary = ComputeLastWeeklyBoundaryUtc(nowUtc, region);

            const System.Globalization.DateTimeStyles utcParseStyles =
                System.Globalization.DateTimeStyles.AssumeUniversal |
                System.Globalization.DateTimeStyles.AdjustToUniversal;

            if (string.IsNullOrWhiteSpace(state.LastDailyResetUtc))
            {
                state.LastDailyResetUtc = lastDailyBoundary.ToString("O");
            }
            else if (!DateTime.TryParse(state.LastDailyResetUtc, System.Globalization.CultureInfo.InvariantCulture, utcParseStyles, out var lastDaily) ||
                     lastDaily < lastDailyBoundary)
            {
                ClearCadenceProgressLocked(state, "daily");
                state.LastDailyResetUtc = lastDailyBoundary.ToString("O");
            }

            if (string.IsNullOrWhiteSpace(state.LastWeeklyResetUtc))
            {
                state.LastWeeklyResetUtc = lastWeeklyBoundary.ToString("O");
            }
            else if (!DateTime.TryParse(state.LastWeeklyResetUtc, System.Globalization.CultureInfo.InvariantCulture, utcParseStyles, out var lastWeekly) ||
                     lastWeekly < lastWeeklyBoundary)
            {
                ClearCadenceProgressLocked(state, "weekly");
                state.LastWeeklyResetUtc = lastWeeklyBoundary.ToString("O");
            }

            // 4. Keep ActiveCharacterId valid
            if (state.Characters.Count == 0)
            {
                state.ActiveCharacterId = "";
            }
            else if (string.IsNullOrWhiteSpace(state.ActiveCharacterId) ||
                     !state.Characters.Any(c => string.Equals(c.Id, state.ActiveCharacterId, StringComparison.OrdinalIgnoreCase)))
            {
                state.ActiveCharacterId = state.Characters[0].Id;
            }
        }

        private static void ClearCadenceProgressLocked(ChecklistState state, string cadence)
        {
            var taskIds = state.Tasks
                .Where(t => string.Equals(t.Cadence, cadence, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var keysToRemove = state.Progress.Keys
                .Where(k =>
                {
                    var sep = k.IndexOf(':');
                    return sep >= 0 && taskIds.Contains(k[(sep + 1)..]);
                })
                .ToList();

            foreach (var k in keysToRemove)
                state.Progress.Remove(k);
        }

        private static ChecklistResponseDto BuildChecklistResponse(ChecklistState state, bool isDe, DateTime nowUtc, string? region = null)
        {
            var localizedTasks = new List<ChecklistTask>(state.Tasks.Count);
            foreach (var t in state.Tasks)
            {
                var normCat = NormalizeCategoryId(t.Category);
                var copy = new ChecklistTask
                {
                    Id = t.Id,
                    Title = t.Title,
                    Cadence = string.Equals(t.Cadence, "weekly", StringComparison.OrdinalIgnoreCase) ? "weekly" : "daily",
                    Category = LocalizeCategory(normCat, isDe),
                    MaxCount = Math.Max(1, t.MaxCount),
                    Notes = t.Notes,
                    RewardHint = t.RewardHint
                };

                if (TemplateById.TryGetValue(t.Id, out var tmpl))
                {
                    copy.Title = isDe ? tmpl.TitleDe : tmpl.TitleEn;
                    copy.Notes = isDe ? tmpl.NotesDe : tmpl.NotesEn;
                    copy.RewardHint = isDe ? tmpl.RewardDe : tmpl.RewardEn;
                    copy.Category = LocalizeCategory(tmpl.CategoryId, isDe);
                }

                localizedTasks.Add(copy);
            }

            var activeCharId = state.ActiveCharacterId;
            if (string.IsNullOrWhiteSpace(activeCharId) && state.Characters.Count > 0)
                activeCharId = state.Characters[0].Id;

            int dailyCompleted = 0, dailyTotal = 0, dailyTicksDone = 0, dailyTicksTotal = 0;
            int weeklyCompleted = 0, weeklyTotal = 0, weeklyTicksDone = 0, weeklyTicksTotal = 0;

            foreach (var t in localizedTasks)
            {
                int count = 0;
                if (!string.IsNullOrWhiteSpace(activeCharId))
                {
                    state.Progress.TryGetValue($"{activeCharId}:{t.Id}", out count);
                }
                count = Math.Clamp(count, 0, t.MaxCount);
                bool isDone = count >= t.MaxCount;

                if (t.Cadence == "weekly")
                {
                    weeklyTotal++;
                    if (isDone) weeklyCompleted++;
                    weeklyTicksDone += count;
                    weeklyTicksTotal += t.MaxCount;
                }
                else
                {
                    dailyTotal++;
                    if (isDone) dailyCompleted++;
                    dailyTicksDone += count;
                    dailyTicksTotal += t.MaxCount;
                }
            }

            var categories = CanonicalCategories.Select(c =>
            {
                var localizedLabel = isDe ? c.LabelDe : c.LabelEn;
                int dCount = localizedTasks.Count(t => t.Cadence == "daily" && string.Equals(t.Category, localizedLabel, StringComparison.OrdinalIgnoreCase));
                int wCount = localizedTasks.Count(t => t.Cadence == "weekly" && string.Equals(t.Category, localizedLabel, StringComparison.OrdinalIgnoreCase));
                return new ChecklistCategorySummaryDto
                {
                    Id = c.Id,
                    Label = localizedLabel,
                    LabelEn = c.LabelEn,
                    LabelDe = c.LabelDe,
                    DailyCount = dCount,
                    WeeklyCount = wCount
                };
            }).ToList();

            var matrixEntries = MatrixDefinitions
                .Where(m => string.Equals(m.Group, "Entries", StringComparison.OrdinalIgnoreCase))
                .Select(m => new ChecklistMatrixItemDto
                {
                    Id = m.Id,
                    TaskId = m.TaskId,
                    Group = m.Group,
                    Title = isDe ? m.TitleDe : m.TitleEn,
                    TitleEn = m.TitleEn,
                    TitleDe = m.TitleDe,
                    Cadence = m.Cadence,
                    RegenHint = isDe ? m.RegenDe : m.RegenEn,
                    RegenHintEn = m.RegenEn,
                    RegenHintDe = m.RegenDe,
                    MaxCount = m.MaxCount,
                    IconUrl = FormatCdnIconUrl(m.IconName),
                    RewardHint = isDe ? m.RewardDe : m.RewardEn,
                    RewardHintEn = m.RewardEn,
                    RewardHintDe = m.RewardDe
                })
                .ToList();

            var matrixKeys = MatrixDefinitions
                .Where(m => string.Equals(m.Group, "Keys", StringComparison.OrdinalIgnoreCase))
                .Select(m => new ChecklistMatrixItemDto
                {
                    Id = m.Id,
                    TaskId = m.TaskId,
                    Group = m.Group,
                    Title = isDe ? m.TitleDe : m.TitleEn,
                    TitleEn = m.TitleEn,
                    TitleDe = m.TitleDe,
                    Cadence = m.Cadence,
                    RegenHint = isDe ? m.RegenDe : m.RegenEn,
                    RegenHintEn = m.RegenEn,
                    RegenHintDe = m.RegenDe,
                    MaxCount = m.MaxCount,
                    IconUrl = FormatCdnIconUrl(m.IconName),
                    RewardHint = isDe ? m.RewardDe : m.RewardEn,
                    RewardHintEn = m.RewardEn,
                    RewardHintDe = m.RewardDe
                })
                .ToList();

            var matrixCorridors = MatrixDefinitions
                .Where(m => string.Equals(m.Group, "Abyss Corridors", StringComparison.OrdinalIgnoreCase))
                .Select(m => new ChecklistMatrixItemDto
                {
                    Id = m.Id,
                    TaskId = m.TaskId,
                    Group = m.Group,
                    Title = isDe ? m.TitleDe : m.TitleEn,
                    TitleEn = m.TitleEn,
                    TitleDe = m.TitleDe,
                    Cadence = m.Cadence,
                    RegenHint = isDe ? m.RegenDe : m.RegenEn,
                    RegenHintEn = m.RegenEn,
                    RegenHintDe = m.RegenDe,
                    MaxCount = m.MaxCount,
                    IconUrl = FormatCdnIconUrl(m.IconName),
                    RewardHint = isDe ? m.RewardDe : m.RewardEn,
                    RewardHintEn = m.RewardEn,
                    RewardHintDe = m.RewardDe
                })
                .ToList();

            return new ChecklistResponseDto
            {
                Language = isDe ? "de" : "en",
                ActiveCharacterId = activeCharId,
                Characters = state.Characters.Select(c => new ChecklistCharacter
                {
                    Id = c.Id,
                    Name = c.Name,
                    ClassName = c.ClassName,
                    Server = PlayNcArmoryService.NormalizeServerName(c.Server)
                }).ToList(),
                Tasks = localizedTasks,
                Progress = new Dictionary<string, int>(state.Progress),
                LastDailyResetUtc = state.LastDailyResetUtc,
                LastWeeklyResetUtc = state.LastWeeklyResetUtc,
                NextDailyResetUtc = ComputeNextDailyResetUtc(nowUtc, region).ToString("O"),
                NextWeeklyResetUtc = ComputeNextWeeklyResetUtc(nowUtc, region).ToString("O"),
                DailyCompleted = dailyCompleted,
                DailyTotal = dailyTotal,
                WeeklyCompleted = weeklyCompleted,
                WeeklyTotal = weeklyTotal,
                DailyTicksCompleted = dailyTicksDone,
                DailyTicksTotal = dailyTicksTotal,
                WeeklyTicksCompleted = weeklyTicksDone,
                WeeklyTicksTotal = weeklyTicksTotal,
                Categories = categories,
                Entries = matrixEntries,
                Keys = matrixKeys,
                AbyssCorridors = matrixCorridors
            };
        }

        private static string NormalizeCategoryId(string? raw)
        {
            var c = (raw ?? "").Trim().ToLowerInvariant();
            if (c.Contains("corridor") || c.Contains("korridor"))
                return "Abyss Corridors";
            if (c == "entries" || c == "eintritte" || c.Contains("fissure"))
                return "Entries";
            if (c == "keys" || c == "schlüssel" || c == "schluessel")
                return "Keys";
            if (c.Contains("dungeon") || c.Contains("raid") || c == "pve")
                return "Dungeons & Raids";
            if (c.Contains("abyss") || c.Contains("pvp") || c.Contains("arena") || c.Contains("siege"))
                return "Abyss & PvP";
            if (c.Contains("event") || c.Contains("boss") || c.Contains("cube"))
                return "Events & Bosses";
            if (c.Contains("daeva") || c.Contains("pass"))
                return "Daeva Pass";
            if (c.Contains("craft") || c.Contains("handwerk") || c.Contains("econ") || c.Contains("wirtschaft") || c.Contains("legion") || c.Contains("market"))
                return "Crafting & Economy";
            return "Dungeons & Raids";
        }

        private static string LocalizeCategory(string categoryId, bool isDe)
        {
            foreach (var c in CanonicalCategories)
            {
                if (string.Equals(c.Id, categoryId, StringComparison.OrdinalIgnoreCase))
                    return isDe ? c.LabelDe : c.LabelEn;
            }
            return categoryId;
        }

        private static string BuildCharacterSlugId(string name, string server)
        {
            var safeName = new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            var safeServer = new string(server.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            if (string.IsNullOrWhiteSpace(safeName))
                return "char-" + Guid.NewGuid().ToString("N")[..8];
            return string.IsNullOrWhiteSpace(safeServer) ? $"char-{safeName}" : $"char-{safeName}-{safeServer}";
        }
    }
}
