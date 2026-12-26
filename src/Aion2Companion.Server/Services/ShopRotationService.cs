using System.Globalization;
using System.Text.RegularExpressions;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

public sealed class ShopRotationToggleRequest
{
    public string ItemId { get; set; } = "";
    public string? Status { get; set; } // owned | sold_out | wishlist | clear
    public string? Lang { get; set; }
}

public sealed class ShopSetPieceDto
{
    public uint CatalogItemId { get; set; }
    public string Name { get; set; } = "";
    public string NameDe { get; set; } = "";
    public string Slot { get; set; } = "";
    public string SlotDe { get; set; } = "";
    public string Rarity { get; set; } = "Heroic";
    public string IconUrl { get; set; } = "";
    public string Description { get; set; } = "";
    public string DescriptionDe { get; set; } = "";
    public bool Owned { get; set; }
    public bool IsBundleRecord { get; set; }
}

/// <summary>
/// Tracks the authentic live in-game Aion 2 Shop Rotation (Atelier Skin Sets, Weapons/Wings/Pets,
/// Single Skins, Emotes, and Season 2 Event Shop), cross-referencing the active character's
/// PlayNC Skins, PetWing, and Equipment to auto-detect Owned items while persisting manual
/// Owned / Sold Out / Wishlist flags in data/shop-rotation.json.
/// </summary>
public sealed class ShopRotationService
{
    private const string FileName = "shop-rotation.json";
    private const string PlayNcCdnResourcesBase = "https://assets.playnccdn.com/static-aion2-gamedata/resources/";

    private static readonly Regex ParenSuffixRegex = new(@"\s*\([^)]*\)", RegexOptions.Compiled);
    private static readonly Regex NonAlphaNumRegex = new(@"[^a-z0-9äöüß]+", RegexOptions.Compiled);

    private sealed class ShopRotationPersistedState
    {
        public Dictionary<string, ShopRotationUserFlags> Flags { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public string UpdatedUtc { get; set; } = "";
    }

    private sealed class ShopRotationUserFlags
    {
        public bool? ManualOwned { get; set; }
        public bool SoldOut { get; set; }
        public bool Wishlist { get; set; }
        public string UpdatedUtc { get; set; } = "";
    }

    private sealed record SetPieceTemplate(
        uint CatalogItemId,
        string Name,
        string NameDe,
        string Slot,
        string SlotDe,
        string Rarity,
        string IconFile,
        string Description,
        string DescriptionDe,
        bool IsBundleRecord = false);

    private sealed record RotationItemTemplate(
        string Id,
        uint CatalogItemId,
        string Tab,          // atelier | event
        string SubCategory,  // skin-sets | weapons-wings-pets | single-skins | emotes | event
        string ItemTypeEn,
        string ItemTypeDe,
        string SlotKey,      // set | weapon | wings | pet | necklace | earrings | helm | emote | starter | coin
        string NameEn,
        string NameDe,
        string Rarity,       // Heroic | Unique | Special | Rare | Common
        string Currency,     // EUR | Quna | Free
        decimal PriceEur,
        int PriceQuna,
        int EarnedPoints,
        bool IsComplimentary,
        string LimitScope,   // character | server | account | none
        int LimitMax,
        string LimitLabelEn,
        string LimitLabelDe,
        bool Featured,
        string NotesEn,
        string NotesDe,
        string[] MatchAliases,
        string VerifiedIconFile,
        SetPieceTemplate[]? Pieces = null);

    // 100% authentic in-game Aion 2 Shop Rotation items (verified against official client item_names.json,
    // item_icons.json, wings.json, and HTTP-200 verified assets.playnccdn.com/static-aion2-gamedata/resources/ icons)
    private static readonly RotationItemTemplate[] RotationCatalog =
    {
        // ==================== ATELIER -> SKIN SETS ====================
        new(
            Id: "rot-set-holiday-checkered-coat",
            CatalogItemId: 535510229,
            Tab: "atelier",
            SubCategory: "skin-sets",
            ItemTypeEn: "Skin: Set",
            ItemTypeDe: "Skin: Set",
            SlotKey: "set",
            NameEn: "Holiday Checkered Coat (Skin: Set)",
            NameDe: "Festlicher Karomantel (Skin: Set)",
            Rarity: "Heroic",
            Currency: "EUR",
            PriceEur: 25.49m,
            PriceQuna: 0,
            EarnedPoints: 4350,
            IsComplimentary: false,
            LimitScope: "none",
            LimitMax: 0,
            LimitLabelEn: "Atelier Rotation",
            LimitLabelDe: "Atelier-Rotation",
            Featured: true,
            NotesEn: "Featured Winter Atelier full cosmetic armor set (bound upon purchase).",
            NotesDe: "Empfohlenes Winter-Atelier-Komplettset (beim Kauf gebunden).",
            MatchAliases: new[] { "Holiday Checkered Coat", "Festlicher Karomantel" },
            VerifiedIconFile: "Icon_GM_Xmas_06_Torso.png",
            Pieces: new[]
            {
                new SetPieceTemplate(
                    CatalogItemId: 535510229,
                    Name: "Holiday Checkered Coat (Skin: Set) (Bound)",
                    NameDe: "Festlicher Karomantel (Skin: Set) (Gebunden)",
                    Slot: "Skin: Set Bundle",
                    SlotDe: "Skin: Set-Paket",
                    Rarity: "Heroic",
                    IconFile: "Icon_GM_Xmas_06_Torso.png",
                    Description: "Official Aion 2 client catalog Skin Set bundle (#535510229). Individual wearable sub-item IDs are not separately indexed in the client item table yet; opening unlocks the full Holiday Checkered Coat appearance directly in your Closet.",
                    DescriptionDe: "Offizielles Aion 2 Client-Katalog Skin-Set-Paket (#535510229). Einzelne Teile-IDs sind in der Client-Datenbank derzeit nicht separat hinterlegt; beim Öffnen wird das komplette Erscheinungsbild direkt im Kleiderschrank freigeschaltet.",
                    IsBundleRecord: true)
            }),
        new(
            Id: "rot-set-snowy-reindeer-festival",
            CatalogItemId: 535510122,
            Tab: "atelier",
            SubCategory: "skin-sets",
            ItemTypeEn: "Skin: Set",
            ItemTypeDe: "Skin: Set",
            SlotKey: "set",
            NameEn: "Snowy Reindeer Festival (Skin: Set)",
            NameDe: "Fest des Schneeflockenrentiers (Skin: Set)",
            Rarity: "Heroic",
            Currency: "EUR",
            PriceEur: 25.49m,
            PriceQuna: 0,
            EarnedPoints: 4350,
            IsComplimentary: false,
            LimitScope: "none",
            LimitMax: 0,
            LimitLabelEn: "Atelier Rotation",
            LimitLabelDe: "Atelier-Rotation",
            Featured: false,
            NotesEn: "Full 6-piece Winter Atelier costume set featuring festive reindeer accents.",
            NotesDe: "6-teiliges Winter-Atelier-Kostümset im Stil des Schneeflockenrentiers.",
            MatchAliases: new[] { "Snowy Reindeer Festival", "Fest des Schneeflockenrentiers" },
            VerifiedIconFile: "Icon_GM_Xmas_01_Torso.png",
            Pieces: new[]
            {
                new SetPieceTemplate(535810850, "Snowy Reindeer Festival (Skin: Helm)", "Fest des Schneeflockenrentiers (Skin: Helm)", "Helm", "Helm", "Heroic", "Icon_GM_Xmas_01_Helmet.png", "Official Aion 2 catalog helm appearance (#535810850, Bound).", "Offizielle Aion 2 Katalog-Helm-Erscheinung (#535810850, Gebunden)."),
                new SetPieceTemplate(535810848, "Snowy Reindeer Festival (Skin: Breastplate)", "Fest des Schneeflockenrentiers (Skin: Brustpanzer)", "Breastplate", "Brustpanzer", "Heroic", "Icon_GM_Xmas_01_Torso.png", "Official Aion 2 catalog breastplate appearance (#535810848, Bound).", "Offizielle Aion 2 Katalog-Brustpanzer-Erscheinung (#535810848, Gebunden)."),
                new SetPieceTemplate(535810849, "Snowy Reindeer Festival (Skin: Greaves)", "Fest des Schneeflockenrentiers (Skin: Beinschutz)", "Greaves", "Beinschutz", "Heroic", "Icon_GM_Xmas_01_Pants.png", "Official Aion 2 catalog greaves appearance (#535810849, Bound).", "Offizielle Aion 2 Katalog-Beinschutz-Erscheinung (#535810849, Gebunden)."),
                new SetPieceTemplate(535810852, "Snowy Reindeer Festival (Skin: Gloves)", "Fest des Schneeflockenrentiers (Skin: Handschuhe)", "Gloves", "Handschuhe", "Heroic", "Icon_GM_Xmas_01_Gloves.png", "Official Aion 2 catalog gloves appearance (#535810852, Bound).", "Offizielle Aion 2 Katalog-Handschuh-Erscheinung (#535810852, Gebunden)."),
                new SetPieceTemplate(535810853, "Snowy Reindeer Festival (Skin: Boots)", "Fest des Schneeflockenrentiers (Skin: Stiefel)", "Boots", "Stiefel", "Heroic", "Icon_GM_Xmas_01_Boots.png", "Official Aion 2 catalog boots appearance (#535810853, Bound).", "Offizielle Aion 2 Katalog-Stiefel-Erscheinung (#535810853, Gebunden)."),
                new SetPieceTemplate(535810854, "Snowy Reindeer Festival (Skin: Cloak)", "Fest des Schneeflockenrentiers (Skin: Umhang)", "Cloak", "Umhang", "Heroic", "Icon_GM_Xmas_01_Cape.png", "Official Aion 2 catalog cloak appearance (#535810854, Bound).", "Offizielle Aion 2 Katalog-Umhang-Erscheinung (#535810854, Gebunden).")
            }),
        new(
            Id: "rot-set-snowy-holiday",
            CatalogItemId: 535510123,
            Tab: "atelier",
            SubCategory: "skin-sets",
            ItemTypeEn: "Skin: Set",
            ItemTypeDe: "Skin: Set",
            SlotKey: "set",
            NameEn: "Snowy Holiday (Skin: Set)",
            NameDe: "Verschneites Winterfest (Skin: Set)",
            Rarity: "Heroic",
            Currency: "EUR",
            PriceEur: 25.49m,
            PriceQuna: 0,
            EarnedPoints: 4350,
            IsComplimentary: false,
            LimitScope: "none",
            LimitMax: 0,
            LimitLabelEn: "Atelier Rotation",
            LimitLabelDe: "Atelier-Rotation",
            Featured: false,
            NotesEn: "Full 6-piece Winter Atelier outfit set in snowy holiday styling.",
            NotesDe: "6-teiliges Winter-Atelier-Komplettset im verschneiten Winterfest-Look.",
            MatchAliases: new[] { "Snowy Holiday", "Verschneites Winterfest" },
            VerifiedIconFile: "Icon_GM_Xmas_02_Torso.png",
            Pieces: new[]
            {
                new SetPieceTemplate(535810857, "Snowy Holiday (Skin: Helm)", "Verschneites Winterfest (Skin: Helm)", "Helm", "Helm", "Heroic", "Icon_GM_Xmas_02_Helmet.png", "Official Aion 2 catalog helm appearance (#535810857, Bound).", "Offizielle Aion 2 Katalog-Helm-Erscheinung (#535810857, Gebunden)."),
                new SetPieceTemplate(535810855, "Snowy Holiday (Skin: Breastplate)", "Verschneites Winterfest (Skin: Brustpanzer)", "Breastplate", "Brustpanzer", "Heroic", "Icon_GM_Xmas_02_Torso.png", "Official Aion 2 catalog breastplate appearance (#535810855, Bound).", "Offizielle Aion 2 Katalog-Brustpanzer-Erscheinung (#535810855, Gebunden)."),
                new SetPieceTemplate(535810856, "Snowy Holiday (Skin: Greaves)", "Verschneites Winterfest (Skin: Beinschutz)", "Greaves", "Beinschutz", "Heroic", "Icon_GM_Xmas_02_Pants.png", "Official Aion 2 catalog greaves appearance (#535810856, Bound).", "Offizielle Aion 2 Katalog-Beinschutz-Erscheinung (#535810856, Gebunden)."),
                new SetPieceTemplate(535810859, "Snowy Holiday (Skin: Gloves)", "Verschneites Winterfest (Skin: Handschuhe)", "Gloves", "Handschuhe", "Heroic", "Icon_GM_Xmas_02_Gloves.png", "Official Aion 2 catalog gloves appearance (#535810859, Bound).", "Offizielle Aion 2 Katalog-Handschuh-Erscheinung (#535810859, Gebunden)."),
                new SetPieceTemplate(535810860, "Snowy Holiday (Skin: Boots)", "Verschneites Winterfest (Skin: Stiefel)", "Boots", "Stiefel", "Heroic", "Icon_GM_Xmas_02_Boots.png", "Official Aion 2 catalog boots appearance (#535810860, Bound).", "Offizielle Aion 2 Katalog-Stiefel-Erscheinung (#535810860, Gebunden)."),
                new SetPieceTemplate(535810861, "Snowy Holiday (Skin: Cloak)", "Verschneites Winterfest (Skin: Umhang)", "Cloak", "Umhang", "Heroic", "Icon_GM_Xmas_02_Cape.png", "Official Aion 2 catalog cloak appearance (#535810861, Bound).", "Offizielle Aion 2 Katalog-Umhang-Erscheinung (#535810861, Gebunden).")
            }),
        new(
            Id: "rot-set-winter-wonderland",
            CatalogItemId: 535510155,
            Tab: "atelier",
            SubCategory: "skin-sets",
            ItemTypeEn: "Skin: Set",
            ItemTypeDe: "Skin: Set",
            SlotKey: "set",
            NameEn: "Winter Wonderland (Skin: Set)",
            NameDe: "Winterfest-Winterblume (Skin: Set)",
            Rarity: "Heroic",
            Currency: "EUR",
            PriceEur: 25.49m,
            PriceQuna: 0,
            EarnedPoints: 4350,
            IsComplimentary: false,
            LimitScope: "none",
            LimitMax: 0,
            LimitLabelEn: "Atelier Rotation",
            LimitLabelDe: "Atelier-Rotation",
            Featured: false,
            NotesEn: "4-piece Winter Atelier seasonal outfit set with crystalline frost trim.",
            NotesDe: "4-teiliges saisonales Winter-Atelier-Outfit mit Winterblumen-Details.",
            MatchAliases: new[] { "Winter Wonderland", "Winterfest-Winterblume" },
            VerifiedIconFile: "Icon_GM_Xmas_03_Torso.png",
            Pieces: new[]
            {
                new SetPieceTemplate(535811079, "Winter Wonderland (Skin: Breastplate)", "Winterfest-Winterblume (Skin: Brustpanzer)", "Breastplate", "Brustpanzer", "Heroic", "Icon_GM_Xmas_03_Torso.png", "Official Aion 2 catalog breastplate appearance (#535811079, Bound).", "Offizielle Aion 2 Katalog-Brustpanzer-Erscheinung (#535811079, Gebunden)."),
                new SetPieceTemplate(535811080, "Winter Wonderland (Skin: Greaves)", "Winterfest-Winterblume (Skin: Beinschutz)", "Greaves", "Beinschutz", "Heroic", "Icon_GM_Xmas_03_Pants.png", "Official Aion 2 catalog greaves appearance (#535811080, Bound).", "Offizielle Aion 2 Katalog-Beinschutz-Erscheinung (#535811080, Gebunden)."),
                new SetPieceTemplate(535811083, "Winter Wonderland (Skin: Gloves)", "Winterfest-Winterblume (Skin: Handschuhe)", "Gloves", "Handschuhe", "Heroic", "Icon_GM_Xmas_03_Gloves.png", "Official Aion 2 catalog gloves appearance (#535811083, Bound).", "Offizielle Aion 2 Katalog-Handschuh-Erscheinung (#535811083, Gebunden)."),
                new SetPieceTemplate(535811084, "Winter Wonderland (Skin: Boots)", "Winterfest-Winterblume (Skin: Stiefel)", "Boots", "Stiefel", "Heroic", "Icon_GM_Xmas_03_Boots.png", "Official Aion 2 catalog boots appearance (#535811084, Bound).", "Offizielle Aion 2 Katalog-Stiefel-Erscheinung (#535811084, Gebunden).")
            }),
        new(
            Id: "rot-set-snowbutton-suit",
            CatalogItemId: 535510227,
            Tab: "atelier",
            SubCategory: "skin-sets",
            ItemTypeEn: "Skin: Set",
            ItemTypeDe: "Skin: Set",
            SlotKey: "set",
            NameEn: "Snowbutton Suit (Skin: Set)",
            NameDe: "Schneeknopf-Anzug (Skin: Set)",
            Rarity: "Heroic",
            Currency: "EUR",
            PriceEur: 25.49m,
            PriceQuna: 0,
            EarnedPoints: 4350,
            IsComplimentary: false,
            LimitScope: "none",
            LimitMax: 0,
            LimitLabelEn: "Atelier Rotation",
            LimitLabelDe: "Atelier-Rotation",
            Featured: false,
            NotesEn: "Winter Atelier Snowbutton tailored cosmetic suit set.",
            NotesDe: "Winter-Atelier-Kostümset im Schneeknopf-Stil.",
            MatchAliases: new[] { "Snowbutton Suit", "Schneeknopf-Anzug" },
            VerifiedIconFile: "Icon_GM_Xmas_04_Torso.png",
            Pieces: new[]
            {
                new SetPieceTemplate(
                    CatalogItemId: 535510227,
                    Name: "Snowbutton Suit (Skin: Set) (Bound)",
                    NameDe: "Schneeknopf-Anzug (Skin: Set) (Gebunden)",
                    Slot: "Skin: Set Bundle",
                    SlotDe: "Skin: Set-Paket",
                    Rarity: "Heroic",
                    IconFile: "Icon_GM_Xmas_04_Torso.png",
                    Description: "Official Aion 2 client catalog Skin Set bundle (#535510227). Individual wearable sub-item IDs are not separately indexed in the client item table yet; opening unlocks the full Snowbutton Suit appearance directly in your Closet.",
                    DescriptionDe: "Offizielles Aion 2 Client-Katalog Skin-Set-Paket (#535510227). Einzelne Teile-IDs sind in der Client-Datenbank derzeit nicht separat hinterlegt; beim Öffnen wird das komplette Erscheinungsbild direkt im Kleiderschrank freigeschaltet.",
                    IsBundleRecord: true)
            }),

        // ==================== ATELIER -> WEAPONS / WINGS / PETS ====================
        new(
            Id: "rot-wpn-winter-welcome",
            CatalogItemId: 535711268,
            Tab: "atelier",
            SubCategory: "weapons-wings-pets",
            ItemTypeEn: "Weapon Skin",
            ItemTypeDe: "Waffen-Skin",
            SlotKey: "weapon",
            NameEn: "Winter Welcome Weapon Skin",
            NameDe: "Frohe Feiertage (Waffen-Skin)",
            Rarity: "Unique",
            Currency: "EUR",
            PriceEur: 10.25m,
            PriceQuna: 0,
            EarnedPoints: 1750,
            IsComplimentary: false,
            LimitScope: "none",
            LimitMax: 0,
            LimitLabelEn: "Atelier Rotation",
            LimitLabelDe: "Atelier-Rotation",
            Featured: false,
            NotesEn: "Class-matched Winter Welcome weapon appearance skin across all 9 weapon types.",
            NotesDe: "Klassenpassender Waffen-Skin der Winter-Kollektion für alle 9 Waffentypen.",
            MatchAliases: new[] { "Winter Welcome", "Frohe Feiertage" },
            VerifiedIconFile: "Icon_WP_GS_Xmas_01.png",
            Pieces: new[]
            {
                new SetPieceTemplate(535711268, "Winter Welcome (Skin: Greatsword)", "Frohe Feiertage (Skin: Großschwert)", "Greatsword", "Großschwert", "Unique", "Icon_WP_GS_Xmas_01.png", "Gladiator / Templar two-handed greatsword weapon skin (#535711268, Bound).", "Großschwert-Waffen-Skin für Gladiator / Templer (#535711268, Gebunden)."),
                new SetPieceTemplate(535711269, "Winter Welcome (Skin: Longsword)", "Frohe Feiertage (Skin: Langschwert)", "Longsword", "Langschwert", "Unique", "Icon_WP_SW_Xmas_01.png", "Templar / Gladiator longsword weapon skin (#535711269, Bound).", "Langschwert-Waffen-Skin für Templer / Gladiator (#535711269, Gebunden)."),
                new SetPieceTemplate(535711270, "Winter Welcome (Skin: Dagger)", "Frohe Feiertage (Skin: Dolch)", "Dagger", "Dolch", "Unique", "Icon_WP_DA_Xmas_01.png", "Assassin dagger weapon skin (#535711270, Bound).", "Dolch-Waffen-Skin für Assassine (#535711270, Gebunden)."),
                new SetPieceTemplate(535711271, "Winter Welcome (Skin: Bow)", "Frohe Feiertage (Skin: Bogen)", "Bow", "Bogen", "Unique", "Icon_WP_BW_Xmas_01.png", "Ranger bow weapon skin (#535711271, Bound).", "Bogen-Waffen-Skin für Jäger (#535711271, Gebunden)."),
                new SetPieceTemplate(535711272, "Winter Welcome (Skin: Spellbook)", "Frohe Feiertage (Skin: Grimoire)", "Spellbook", "Grimoire", "Unique", "Icon_WP_MB_Xmas_01.png", "Sorcerer spellbook weapon skin (#535711272, Bound).", "Grimoire-Waffen-Skin für Zauberer (#535711272, Gebunden)."),
                new SetPieceTemplate(535711273, "Winter Welcome (Skin: Orb)", "Frohe Feiertage (Skin: Orb)", "Orb", "Orb", "Unique", "Icon_WP_OR_Xmas_01.png", "Spiritmaster orb weapon skin (#535711273, Bound).", "Orb-Waffen-Skin für Beschwörer (#535711273, Gebunden)."),
                new SetPieceTemplate(535711274, "Winter Welcome (Skin: Mace)", "Frohe Feiertage (Skin: Streitkolben)", "Mace", "Streitkolben", "Unique", "Icon_WP_MA_Xmas_01.png", "Cleric mace weapon skin (#535711274, Bound).", "Streitkolben-Waffen-Skin für Kleriker (#535711274, Gebunden)."),
                new SetPieceTemplate(535711275, "Winter Welcome (Skin: Staff)", "Frohe Feiertage (Skin: Stab)", "Staff", "Stab", "Unique", "Icon_WP_ST_Xmas_01.png", "Chanter staff weapon skin (#535711275, Bound).", "Stab-Waffen-Skin für Kantor (#535711275, Gebunden)."),
                new SetPieceTemplate(535711276, "Winter Welcome (Skin: Fist)", "Frohe Feiertage (Skin: Faust)", "Fist", "Faust", "Unique", "Icon_WP_GT_Xmas_01.png", "Brawler fist / gauntlet weapon skin (#535711276, Bound).", "Faust-Waffen-Skin für Raufbold (#535711276, Gebunden).")
            }),
        new(
            Id: "rot-wing-festive-ribbon",
            CatalogItemId: 532400097,
            Tab: "atelier",
            SubCategory: "weapons-wings-pets",
            ItemTypeEn: "Wings",
            ItemTypeDe: "Flügel",
            SlotKey: "wings",
            NameEn: "Festive Ribbon Wings",
            NameDe: "Winterfestschleifen-Flügel",
            Rarity: "Unique",
            Currency: "EUR",
            PriceEur: 16.99m,
            PriceQuna: 0,
            EarnedPoints: 2900,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 0/1",
            LimitLabelDe: "Pro Char 0/1",
            Featured: false,
            NotesEn: "Seasonal holiday ribbon wings (1 per character).",
            NotesDe: "Saisonale Winterfestschleifen-Flügel (1 pro Charakter).",
            MatchAliases: new[] { "Festive Ribbon Wings", "Winterfestschleifen-Flügel" },
            VerifiedIconFile: "Icon_WingD_014.png"),
        new(
            Id: "rot-wing-wool-felt-reindeer",
            CatalogItemId: 532400167,
            Tab: "atelier",
            SubCategory: "weapons-wings-pets",
            ItemTypeEn: "Wings",
            ItemTypeDe: "Flügel",
            SlotKey: "wings",
            NameEn: "Wool Felt Reindeer Wings",
            NameDe: "Wollfilz-Rentier-Flügel",
            Rarity: "Unique",
            Currency: "EUR",
            PriceEur: 16.99m,
            PriceQuna: 0,
            EarnedPoints: 2900,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 0/1",
            LimitLabelDe: "Pro Char 0/1",
            Featured: false,
            NotesEn: "Crafted wool-felt reindeer wing appearance (1 per character).",
            NotesDe: "Wollfilz-Rentier-Flügel-Erscheinung (1 pro Charakter).",
            MatchAliases: new[] { "Wool Felt Reindeer Wings", "Wollfilz-Rentier-Flügel" },
            VerifiedIconFile: "Icon_WingZ_014.png"),
        new(
            Id: "rot-wing-holiday-gift-pouch",
            CatalogItemId: 532400169,
            Tab: "atelier",
            SubCategory: "weapons-wings-pets",
            ItemTypeEn: "Wings",
            ItemTypeDe: "Flügel",
            SlotKey: "wings",
            NameEn: "Holiday Gift Pouch Wings",
            NameDe: "Geschenkpaket-Flügel des Geschenkeboten",
            Rarity: "Unique",
            Currency: "EUR",
            PriceEur: 16.99m,
            PriceQuna: 0,
            EarnedPoints: 2900,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 0/1",
            LimitLabelDe: "Pro Char 0/1",
            Featured: false,
            NotesEn: "Holiday Gift Pouch backpack-style wings (1 per character).",
            NotesDe: "Geschenkpaket-Flügel im Winterfest-Design (1 pro Charakter).",
            MatchAliases: new[] { "Holiday Gift Pouch Wings", "Geschenkpaket-Flügel" },
            VerifiedIconFile: "Icon_WingZ_016.png"),
        new(
            Id: "rot-pet-frosty-snowman",
            CatalogItemId: 534760228,
            Tab: "atelier",
            SubCategory: "weapons-wings-pets",
            ItemTypeEn: "Pet",
            ItemTypeDe: "Begleiter",
            SlotKey: "pet",
            NameEn: "Pet: Frosty Snowman",
            NameDe: "Pet: Schneeflocken-Schneemann",
            Rarity: "Unique",
            Currency: "EUR",
            PriceEur: 16.99m,
            PriceQuna: 0,
            EarnedPoints: 2900,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Winter companion pet unlocked server-wide (1 per server).",
            NotesDe: "Winter-Begleiter, serverweit freigeschaltet (1 pro Server).",
            MatchAliases: new[] { "Frosty Snowman", "Schneeflocken-Schneemann" },
            VerifiedIconFile: "UT_Vehicle_Portrait_Snowman_01.png"),

        // ==================== ATELIER -> SINGLE SKINS (300 QUNA) ====================
        new(
            Id: "rot-skin-white-fur-ribbon-necklace",
            CatalogItemId: 535910306,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Necklace",
            ItemTypeDe: "Skin: Halskette",
            SlotKey: "necklace",
            NameEn: "White Fur Ribbon (Skin: Necklace)",
            NameDe: "Weißfell-Schleife (Skin: Halskette)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Single winter neck accessory skin (300 Quna, 1 per server).",
            NotesDe: "Einzelner Winter-Halsketten-Skin (300 Quna, 1 pro Server).",
            MatchAliases: new[] { "White Fur Ribbon", "Weißfell-Schleife" },
            VerifiedIconFile: "Icon_ACC_NL_Xmas_03.png"),
        new(
            Id: "rot-skin-snowflake-crystal-earrings",
            CatalogItemId: 535910364,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Earrings",
            ItemTypeDe: "Skin: Ohrring",
            SlotKey: "earrings",
            NameEn: "Snowflake Crystal (Skin: Earrings)",
            NameDe: "Schneekristall (Skin: Ohrring)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Snowflake crystal earring cosmetic skin (300 Quna, 1 per server).",
            NotesDe: "Schneekristall-Ohrring-Skin (300 Quna, 1 pro Server).",
            MatchAliases: new[] { "Snowflake Crystal (Skin: Earrings)", "Snowflake Crystal (Earrings)", "Schneekristall (Skin: Ohrring)" },
            VerifiedIconFile: "Icon_ACC_ER_Xmas_04.png"),
        new(
            Id: "rot-skin-snowflake-crystal-necklace",
            CatalogItemId: 535910365,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Necklace",
            ItemTypeDe: "Skin: Halskette",
            SlotKey: "necklace",
            NameEn: "Snowflake Crystal (Skin: Necklace)",
            NameDe: "Schneekristall (Skin: Halskette)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Snowflake crystal necklace cosmetic skin (300 Quna, 1 per server).",
            NotesDe: "Schneekristall-Halsketten-Skin (300 Quna, 1 pro Server).",
            MatchAliases: new[] { "Snowflake Crystal (Skin: Necklace)", "Snowflake Crystal (Necklace)", "Schneekristall (Skin: Halskette)" },
            VerifiedIconFile: "Icon_ACC_NL_Xmas_04.png"),
        new(
            Id: "rot-skin-holiday-silk-hat",
            CatalogItemId: 536010051,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Helm",
            ItemTypeDe: "Skin: Helm",
            SlotKey: "helm",
            NameEn: "Holiday Silk Hat (Skin: Helm)",
            NameDe: "Winterfest-Zylinder (Skin: Helm)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Festive silk top-hat headpiece skin (300 Quna, 1 per server).",
            NotesDe: "Festlicher Winterfest-Zylinder als Helm-Skin (300 Quna, 1 pro Server).",
            MatchAliases: new[] { "Holiday Silk Hat", "Winterfest-Zylinder" },
            VerifiedIconFile: "Icon_AR_Part_GM_XmasHat_05.png"),
        new(
            Id: "rot-skin-holiday-white-bunny",
            CatalogItemId: 536010052,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Helm",
            ItemTypeDe: "Skin: Helm",
            SlotKey: "helm",
            NameEn: "Holiday White Bunny (Skin: Helm)",
            NameDe: "Weißes Winterfestkaninchen (Skin: Helm)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "White winter bunny ears helm skin (300 Quna, 1 per server).",
            NotesDe: "Weißes Winterfestkaninchen-Helm-Skin (300 Quna, 1 pro Server).",
            MatchAliases: new[] { "Holiday White Bunny", "Weißes Winterfestkaninchen" },
            VerifiedIconFile: "Icon_AR_Part_GM_XmasHat_06.png"),
        new(
            Id: "rot-skin-holiday-knit-cap",
            CatalogItemId: 536010111,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Helm",
            ItemTypeDe: "Skin: Helm",
            SlotKey: "helm",
            NameEn: "Holiday Knit Cap (Skin: Helm)",
            NameDe: "Festliche Strickmütze (Skin: Helm)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Cozy winter knit cap headpiece skin (300 Quna, 1 per server).",
            NotesDe: "Festliche Strickmütze als Helm-Skin (300 Quna, 1 pro Server).",
            MatchAliases: new[] { "Holiday Knit Cap", "Festliche Strickmütze" },
            VerifiedIconFile: "Icon_AR_Part_GM_XmasHat_07_Helmet.png"),
        new(
            Id: "rot-skin-reindeer-hat",
            CatalogItemId: 536010112,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Helm",
            ItemTypeDe: "Skin: Helm",
            SlotKey: "helm",
            NameEn: "Reindeer Hat (Skin: Helm)",
            NameDe: "Rentier-Kopfbedeckung (Skin: Helm)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Festive reindeer antler headpiece skin (300 Quna, 1 per server).",
            NotesDe: "Rentier-Kopfbedeckung als Helm-Skin (300 Quna, 1 pro Server).",
            MatchAliases: new[] { "Reindeer Hat", "Rentier-Kopfbedeckung" },
            VerifiedIconFile: "Icon_AR_Part_GM_XmasHat_08_Helmet.png"),
        new(
            Id: "rot-skin-warm-ski-cap",
            CatalogItemId: 536010113,
            Tab: "atelier",
            SubCategory: "single-skins",
            ItemTypeEn: "Skin: Helm",
            ItemTypeDe: "Skin: Helm",
            SlotKey: "helm",
            NameEn: "Warm Ski Cap (Skin: Helm)",
            NameDe: "Warme Skimütze (Skin: Helm)",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "server",
            LimitMax: 1,
            LimitLabelEn: "Per Server 0/1",
            LimitLabelDe: "Pro Server 0/1",
            Featured: false,
            NotesEn: "Warm winter ski cap helm skin — auto-detected if equipped in PlayNC Skins.",
            NotesDe: "Warme Skimütze als Helm-Skin — wird bei PlayNC-Skins automatisch erkannt.",
            MatchAliases: new[] { "Warm Ski Cap", "Warme Skimütze" },
            VerifiedIconFile: "Icon_AR_Part_GM_XmasHat_09_Helmet.png"),

        // ==================== ATELIER -> EMOTES (300 QUNA) ====================
        new(
            Id: "rot-emote-sparkling-winter-night",
            CatalogItemId: 534200025,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: Sparkling Winter Night",
            NameDe: "Emote: Funkelnde Winternacht",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Seasonal sparkling winter night emote (300 Quna, 1 per character).",
            NotesDe: "Saisonales Winternacht-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "Sparkling Winter Night", "Funkelnde Winternacht" },
            VerifiedIconFile: "Icon_Item_Social_Christmas_02.png"),
        new(
            Id: "rot-emote-march-on-white-snow",
            CatalogItemId: 534200024,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: March on White Snow",
            NameDe: "Emote: Marsch durch den Schnee",
            Rarity: "Special",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Playful snow-marching character emote (300 Quna, 1 per character).",
            NotesDe: "Winterliches Schneemarsch-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "March on White Snow", "Marsch durch den Schnee" },
            VerifiedIconFile: "Icon_Item_Social_Christmas_01.png"),
        new(
            Id: "rot-emote-gaze",
            CatalogItemId: 534200001,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: Gaze",
            NameDe: "Emote: Blickfang",
            Rarity: "Rare",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Atelier pose emote (300 Quna, 1 per character).",
            NotesDe: "Atelier-Posen-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "Emote: Gaze", "Emote: Blickfang" },
            VerifiedIconFile: "Icon_Item_SocialAction_A_001.png"),
        new(
            Id: "rot-emote-intrigued",
            CatalogItemId: 534200002,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: Intrigued",
            NameDe: "Emote: Stimmungsvoll",
            Rarity: "Rare",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Atelier expression emote (300 Quna, 1 per character).",
            NotesDe: "Atelier-Ausdrucks-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "Emote: Intrigued", "Emote: Stimmungsvoll" },
            VerifiedIconFile: "Icon_Item_SocialAction_A_002.png"),
        new(
            Id: "rot-emote-sentimental",
            CatalogItemId: 534200003,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: Sentimental",
            NameDe: "Emote: Vorfreude",
            Rarity: "Rare",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Atelier expression emote (300 Quna, 1 per character).",
            NotesDe: "Atelier-Ausdrucks-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "Emote: Sentimental", "Emote: Vorfreude" },
            VerifiedIconFile: "Icon_Item_SocialAction_A_003.png"),
        new(
            Id: "rot-emote-ready",
            CatalogItemId: 534200004,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: Ready",
            NameDe: "Emote: Bereit",
            Rarity: "Rare",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Combat-ready stance emote (300 Quna, 1 per character).",
            NotesDe: "Kampfbereitschafts-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "Emote: Ready", "Emote: Bereit" },
            VerifiedIconFile: "Icon_Item_SocialAction_A_004.png"),
        new(
            Id: "rot-emote-doubt",
            CatalogItemId: 534200005,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: Doubt",
            NameDe: "Emote: Zögern",
            Rarity: "Rare",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Atelier expression emote (300 Quna, 1 per character).",
            NotesDe: "Atelier-Ausdrucks-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "Emote: Doubt", "Emote: Zögern" },
            VerifiedIconFile: "Icon_Item_SocialAction_A_005.png"),
        new(
            Id: "rot-emote-disdain",
            CatalogItemId: 534200006,
            Tab: "atelier",
            SubCategory: "emotes",
            ItemTypeEn: "Emote",
            ItemTypeDe: "Emote",
            SlotKey: "emote",
            NameEn: "Emote: Disdain",
            NameDe: "Emote: Überheblich",
            Rarity: "Rare",
            Currency: "Quna",
            PriceEur: 0m,
            PriceQuna: 300,
            EarnedPoints: 0,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: false,
            NotesEn: "Atelier expression emote (300 Quna, 1 per character).",
            NotesDe: "Atelier-Ausdrucks-Emote (300 Quna, 1 pro Charakter).",
            MatchAliases: new[] { "Emote: Disdain", "Emote: Überheblich" },
            VerifiedIconFile: "Icon_Item_Social_Pose006.png"),

        // ==================== EVENT SHOP TAB ====================
        new(
            Id: "rot-event-season2-starter",
            CatalogItemId: 503700236,
            Tab: "event",
            SubCategory: "event",
            ItemTypeEn: "Event Bundle",
            ItemTypeDe: "Event-Paket",
            SlotKey: "starter",
            NameEn: "AION 2 Season 2 Starter",
            NameDe: "AION 2: Starter (Saison 2)",
            Rarity: "Heroic",
            Currency: "EUR",
            PriceEur: 16.99m,
            PriceQuna: 0,
            EarnedPoints: 2900,
            IsComplimentary: false,
            LimitScope: "character",
            LimitMax: 1,
            LimitLabelEn: "Per Char 1/1",
            LimitLabelDe: "Pro Char 1/1",
            Featured: true,
            NotesEn: "Limited Season 2 progression starter package (1 per character).",
            NotesDe: "Limitiertes Saison-2-Starterpaket (1 pro Charakter).",
            MatchAliases: new[] { "Season 2 Starter", "Starter (Saison 2)" },
            VerifiedIconFile: "Icon_Season2.png"),
        new(
            Id: "rot-event-exciting-first-step-coin",
            CatalogItemId: 930100042,
            Tab: "event",
            SubCategory: "event",
            ItemTypeEn: "Event Coin",
            ItemTypeDe: "Event-Münze",
            SlotKey: "coin",
            NameEn: "Exciting First Step Coin",
            NameDe: "Münze: Der aufregende erste Schritt",
            Rarity: "Unique",
            Currency: "Free",
            PriceEur: 0m,
            PriceQuna: 0,
            EarnedPoints: 0,
            IsComplimentary: true,
            LimitScope: "account",
            LimitMax: 1,
            LimitLabelEn: "Per Account 1/1",
            LimitLabelDe: "Pro Account 1/1",
            Featured: false,
            NotesEn: "Complimentary Event Shop coin — claim once per account!",
            NotesDe: "Kostenlose Event-Shop-Münze — einmal pro Account abholen!",
            MatchAliases: new[] { "Exciting First Step Coin", "Der aufregende erste Schritt" },
            VerifiedIconFile: "Icon_Item_Coin_Onboarding_Premium_04.png"),
        new(
            Id: "rot-event-taking-flight-coin",
            CatalogItemId: 930100037,
            Tab: "event",
            SubCategory: "event",
            ItemTypeEn: "Event Coin",
            ItemTypeDe: "Event-Münze",
            SlotKey: "coin",
            NameEn: "Taking Flight Coin",
            NameDe: "Münze des Abhebens",
            Rarity: "Unique",
            Currency: "Free",
            PriceEur: 0m,
            PriceQuna: 0,
            EarnedPoints: 0,
            IsComplimentary: true,
            LimitScope: "account",
            LimitMax: 1,
            LimitLabelEn: "Per Account 1/1",
            LimitLabelDe: "Pro Account 1/1",
            Featured: false,
            NotesEn: "Complimentary Event Shop coin — claim once per account!",
            NotesDe: "Kostenlose Event-Shop-Münze — einmal pro Account abholen!",
            MatchAliases: new[] { "Taking Flight Coin", "Münze des Abhebens" },
            VerifiedIconFile: "Icon_Item_Coin_Onboarding_Premium_01.png"),
        new(
            Id: "rot-event-slow-but-steady-coin",
            CatalogItemId: 930100039,
            Tab: "event",
            SubCategory: "event",
            ItemTypeEn: "Event Coin",
            ItemTypeDe: "Event-Münze",
            SlotKey: "coin",
            NameEn: "Slow But Steady Coin",
            NameDe: "Münze: Langsam, aber sicher",
            Rarity: "Unique",
            Currency: "Free",
            PriceEur: 0m,
            PriceQuna: 0,
            EarnedPoints: 0,
            IsComplimentary: true,
            LimitScope: "account",
            LimitMax: 1,
            LimitLabelEn: "Per Account 1/1",
            LimitLabelDe: "Pro Account 1/1",
            Featured: false,
            NotesEn: "Complimentary Event Shop coin — claim once per account!",
            NotesDe: "Kostenlose Event-Shop-Münze — einmal pro Account abholen!",
            MatchAliases: new[] { "Slow But Steady Coin", "Langsam, aber sicher" },
            VerifiedIconFile: "Icon_Item_Coin_Onboarding_Premium_03.png")
    };

    private static readonly Dictionary<string, RotationItemTemplate> RotationById =
        RotationCatalog.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);

    private readonly ConfigStore _store;
    private readonly CharacterSyncService _me;
    private readonly Aion2CatalogService _catalog;
    private readonly ShopTrackerService? _shopTracker;

    public ShopRotationService(
        ConfigStore store,
        CharacterSyncService me,
        Aion2CatalogService catalog,
        ShopTrackerService? shopTracker = null)
    {
        _store = store;
        _me = me;
        _catalog = catalog;
        _shopTracker = shopTracker;
    }

    public object GetRotationSnapshot(string? category = null, string? lang = null)
    {
        var isDe = ResolveIsDe(lang);
        var state = LoadState();
        return BuildSnapshot(state, category, isDe);
    }

    public object ToggleItemStatus(string itemId, string? status, string? lang = null)
    {
        var isDe = ResolveIsDe(lang);
        var cleanId = (itemId ?? "").Trim();
        var normStatus = NormalizeStatusToken(status);

        if (string.IsNullOrWhiteSpace(cleanId) || !RotationById.TryGetValue(cleanId, out var tmpl))
        {
            return BuildSnapshot(LoadState(), null, isDe);
        }

        // Pre-compute PlayNC auto-owned detection so toggling "owned" behaves intuitively
        var detected = _me.GetCurrent();
        var profile = detected.Profile;
        var profileMatches = BuildProfileOwnershipIndex(profile);
        bool autoOwned = TryMatchProfileOwnership(tmpl, profileMatches, out _, out _);

        var updated = _store.Update(FileName, () => new ShopRotationPersistedState(), state =>
        {
            state.Flags ??= new Dictionary<string, ShopRotationUserFlags>(StringComparer.OrdinalIgnoreCase);
            if (!state.Flags.TryGetValue(cleanId, out var flags) || flags is null)
            {
                flags = new ShopRotationUserFlags();
                state.Flags[cleanId] = flags;
            }

            switch (normStatus)
            {
                case "owned":
                {
                    bool currentlyOwned = flags.ManualOwned ?? autoOwned;
                    if (currentlyOwned)
                    {
                        // If it was auto-owned from PlayNC, store explicit false override; if manual true, clear override
                        flags.ManualOwned = autoOwned ? false : null;
                    }
                    else
                    {
                        flags.ManualOwned = true;
                        flags.Wishlist = false;
                    }
                    break;
                }
                case "sold_out":
                    flags.SoldOut = !flags.SoldOut;
                    break;
                case "wishlist":
                    flags.Wishlist = !flags.Wishlist;
                    break;
                case "clear":
                    flags.ManualOwned = null;
                    flags.SoldOut = false;
                    flags.Wishlist = false;
                    break;
            }

            flags.UpdatedUtc = DateTime.UtcNow.ToString("O");
            if (flags.ManualOwned is null && !flags.SoldOut && !flags.Wishlist)
                state.Flags.Remove(cleanId);

            state.UpdatedUtc = DateTime.UtcNow.ToString("O");
            return state;
        });

        return BuildSnapshot(updated, null, isDe);
    }

    // ==================== INTERNAL HELPERS ====================

    private ShopRotationPersistedState LoadState()
    {
        var state = _store.Read(FileName, () => new ShopRotationPersistedState());
        state.Flags ??= new Dictionary<string, ShopRotationUserFlags>(StringComparer.OrdinalIgnoreCase);
        return state;
    }

    private bool ResolveIsDe(string? lang)
    {
        var eff = string.IsNullOrWhiteSpace(lang) ? _store.GetSettings().Language : lang;
        return !(eff ?? "de").Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeStatusToken(string? status)
    {
        var s = (status ?? "owned").Trim().ToLowerInvariant();
        return s switch
        {
            "soldout" or "sold-out" or "sold_out" or "sold" => "sold_out",
            "wishlist" or "wish" or "star" or "favorite" => "wishlist",
            "clear" or "reset" or "none" => "clear",
            _ => "owned"
        };
    }

    private object BuildSnapshot(ShopRotationPersistedState state, string? categoryFilter, bool isDe)
    {
        var nowUtc = DateTime.UtcNow;
        var detected = _me.GetCurrent();
        var profile = detected.Profile;
        var region = PlayNcArmoryService.NormalizeRegion(
            !string.IsNullOrWhiteSpace(detected.Region) ? detected.Region : _store.GetSettings().DefaultRegion);

        var profileMatches = BuildProfileOwnershipIndex(profile);
        var catNorm = (categoryFilter ?? "").Trim().ToLowerInvariant();

        var allBuiltItems = new List<Dictionary<string, object?>>(RotationCatalog.Length);

        foreach (var tmpl in RotationCatalog)
        {
            bool autoOwned = TryMatchProfileOwnership(tmpl, profileMatches, out var matchedSlotLabel, out var matchedProfileIcon);

            state.Flags.TryGetValue(tmpl.Id, out var userFlags);
            bool effectiveOwned = userFlags?.ManualOwned ?? autoOwned;
            bool soldOut = userFlags?.SoldOut ?? false;
            bool wishlist = userFlags?.Wishlist ?? false;

            string iconUrl = ResolveShopIconUrl(tmpl, matchedProfileIcon);
            var pieces = BuildSetPieces(tmpl, profileMatches, effectiveOwned);
            string priceDisplay = FormatPriceDisplay(tmpl, isDe);
            string earnedDisplay = tmpl.EarnedPoints > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0:N0} {1}", tmpl.EarnedPoints, isDe ? "Verdient" : "Earned")
                : "";

            string ownershipSourceEn = effectiveOwned
                ? (autoOwned && userFlags?.ManualOwned != true ? $"PlayNC Sync ({matchedSlotLabel})" : "Marked Owned")
                : "Not Owned";
            string ownershipSourceDe = effectiveOwned
                ? (autoOwned && userFlags?.ManualOwned != true ? $"PlayNC-Sync ({matchedSlotLabel})" : "Als im Besitz markiert")
                : "Nicht im Besitz";

            allBuiltItems.Add(new Dictionary<string, object?>
            {
                ["id"] = tmpl.Id,
                ["catalogItemId"] = tmpl.CatalogItemId,
                ["tab"] = tmpl.Tab,
                ["subCategory"] = tmpl.SubCategory,
                ["itemType"] = isDe ? tmpl.ItemTypeDe : tmpl.ItemTypeEn,
                ["itemTypeEn"] = tmpl.ItemTypeEn,
                ["itemTypeDe"] = tmpl.ItemTypeDe,
                ["slotKey"] = tmpl.SlotKey,
                ["name"] = isDe ? tmpl.NameDe : tmpl.NameEn,
                ["nameEn"] = tmpl.NameEn,
                ["nameDe"] = tmpl.NameDe,
                ["rarity"] = tmpl.Rarity,
                ["currency"] = tmpl.Currency,
                ["priceEur"] = tmpl.PriceEur,
                ["priceQuna"] = tmpl.PriceQuna,
                ["earnedPoints"] = tmpl.EarnedPoints,
                ["isComplimentary"] = tmpl.IsComplimentary,
                ["priceDisplay"] = priceDisplay,
                ["earnedDisplay"] = earnedDisplay,
                ["limitScope"] = tmpl.LimitScope,
                ["limitMax"] = tmpl.LimitMax,
                ["limitLabel"] = isDe ? tmpl.LimitLabelDe : tmpl.LimitLabelEn,
                ["limitLabelEn"] = tmpl.LimitLabelEn,
                ["limitLabelDe"] = tmpl.LimitLabelDe,
                ["featured"] = tmpl.Featured,
                ["notes"] = isDe ? tmpl.NotesDe : tmpl.NotesEn,
                ["notesEn"] = tmpl.NotesEn,
                ["notesDe"] = tmpl.NotesDe,
                ["iconUrl"] = iconUrl,
                ["pieces"] = pieces,
                ["pieceCount"] = pieces.Count,
                ["isInspectableSet"] = pieces.Count > 0,
                ["owned"] = effectiveOwned,
                ["autoDetectedOwned"] = autoOwned && userFlags?.ManualOwned != false,
                ["manualOwned"] = userFlags?.ManualOwned,
                ["soldOut"] = soldOut,
                ["wishlist"] = wishlist,
                ["ownershipSource"] = isDe ? ownershipSourceDe : ownershipSourceEn,
                ["ownershipSourceEn"] = ownershipSourceEn,
                ["ownershipSourceDe"] = ownershipSourceDe
            });
        }

        // Optional server-side filtering if caller passed ?category=atelier|event|skin-sets|weapons-wings-pets|single-skins|emotes
        var visibleItems = string.IsNullOrWhiteSpace(catNorm) || catNorm == "all"
            ? allBuiltItems
            : allBuiltItems.Where(it =>
                string.Equals(it["tab"] as string, catNorm, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(it["subCategory"] as string, catNorm, StringComparison.OrdinalIgnoreCase))
              .ToList();

        var nextDailyUtc = TimerChecklistService.ComputeNextDailyResetUtc(nowUtc, region);
        var nextWeeklyUtc = TimerChecklistService.ComputeNextWeeklyResetUtc(nowUtc, region);
        // Official Aion 2 Atelier & Event rotations flip on Wednesday 07:00 UTC maintenance windows
        var atelierRotationEndsUtc = (nextWeeklyUtc - nowUtc).TotalDays < 3 ? nextWeeklyUtc.AddDays(14) : nextWeeklyUtc.AddDays(7);
        var eventRotationEndsUtc = nextWeeklyUtc.AddDays(14);

        int totalCount = allBuiltItems.Count;
        int ownedCount = allBuiltItems.Count(x => x["owned"] is true);
        int autoOwnedCount = allBuiltItems.Count(x => x["autoDetectedOwned"] is true);
        int soldOutCount = allBuiltItems.Count(x => x["soldOut"] is true);
        int wishlistCount = allBuiltItems.Count(x => x["wishlist"] is true);
        int atelierCount = allBuiltItems.Count(x => string.Equals(x["tab"] as string, "atelier", StringComparison.OrdinalIgnoreCase));
        int eventCount = allBuiltItems.Count(x => string.Equals(x["tab"] as string, "event", StringComparison.OrdinalIgnoreCase));
        int freeEventCount = allBuiltItems.Count(x => x["isComplimentary"] is true && x["owned"] is not true && x["soldOut"] is not true);

        object? limitsSummary = null;
        if (_shopTracker is not null)
        {
            try
            {
                var lim = _shopTracker.GetSnapshot(null, isDe ? "de" : "en");
                limitsSummary = new
                {
                    totalItems = lim.TotalItems,
                    completedItems = lim.CompletedItems,
                    openItems = lim.OpenItems,
                    dailyOpen = lim.DailyOpen,
                    weeklyOpen = lim.WeeklyOpen,
                    nextDailyResetUtc = lim.NextDailyResetUtc,
                    nextWeeklyResetUtc = lim.NextWeeklyResetUtc
                };
            }
            catch { }
        }

        var subCategories = new[]
        {
            new
            {
                id = "skin-sets",
                tab = "atelier",
                label = isDe ? "Skin-Sets" : "Skin Sets",
                labelDe = "Skin-Sets",
                labelEn = "Skin Sets",
                count = allBuiltItems.Count(x => string.Equals(x["subCategory"] as string, "skin-sets", StringComparison.OrdinalIgnoreCase))
            },
            new
            {
                id = "weapons-wings-pets",
                tab = "atelier",
                label = isDe ? "Waffen / Flügel / Pets" : "Weapons / Wings / Pets",
                labelDe = "Waffen / Flügel / Pets",
                labelEn = "Weapons / Wings / Pets",
                count = allBuiltItems.Count(x => string.Equals(x["subCategory"] as string, "weapons-wings-pets", StringComparison.OrdinalIgnoreCase))
            },
            new
            {
                id = "single-skins",
                tab = "atelier",
                label = isDe ? "Einzel-Skins" : "Single Skins",
                labelDe = "Einzel-Skins",
                labelEn = "Single Skins",
                count = allBuiltItems.Count(x => string.Equals(x["subCategory"] as string, "single-skins", StringComparison.OrdinalIgnoreCase))
            },
            new
            {
                id = "emotes",
                tab = "atelier",
                label = "Emotes",
                labelDe = "Emotes",
                labelEn = "Emotes",
                count = allBuiltItems.Count(x => string.Equals(x["subCategory"] as string, "emotes", StringComparison.OrdinalIgnoreCase))
            }
        };

        return new
        {
            language = isDe ? "de" : "en",
            seasonTitle = isDe ? "Winter-Atelier & Saison 2 Event-Shop" : "Winter Atelier & Season 2 Event Shop",
            seasonTitleDe = "Winter-Atelier & Saison 2 Event-Shop",
            seasonTitleEn = "Winter Atelier & Season 2 Event Shop",
            region,
            character = new
            {
                detected = detected.Detected && !string.IsNullOrWhiteSpace(detected.Name),
                name = detected.Name ?? "",
                serverName = detected.ServerName ?? "",
                className = profile?.ClassName ?? detected.ClassName ?? "",
                profileImageUrl = profile?.ProfileImageUrl ?? "",
                skinsSyncedCount = profile?.Skins?.Count ?? 0,
                hasPetWing = profile?.PetWing is not null
            },
            timers = new
            {
                nowUtc = nowUtc.ToString("O"),
                nextDailyResetUtc = nextDailyUtc.ToString("O"),
                nextWeeklyResetUtc = nextWeeklyUtc.ToString("O"),
                atelierRotationEndsUtc = atelierRotationEndsUtc.ToString("O"),
                eventRotationEndsUtc = eventRotationEndsUtc.ToString("O")
            },
            summary = new
            {
                totalItems = totalCount,
                atelierCount,
                eventCount,
                ownedCount,
                autoOwnedCount,
                soldOutCount,
                wishlistCount,
                unclaimedFreeEventCount = freeEventCount
            },
            subCategories,
            featured = allBuiltItems.Where(x => x["featured"] is true).ToList(),
            items = visibleItems,
            limitsSummary,
            limitsIcons = new
            {
                categories = ShopTrackerService.GetCategoryIconUrls(),
                items = ShopTrackerService.GetBuiltInItemIconUrls()
            },
            syncTooltip = isDe ? ShopTrackerService.SyncTransparencyTooltipDe : ShopTrackerService.SyncTransparencyTooltipEn,
            syncTooltipDe = ShopTrackerService.SyncTransparencyTooltipDe,
            syncTooltipEn = ShopTrackerService.SyncTransparencyTooltipEn,
            updatedUtc = state.UpdatedUtc
        };
    }

    private static List<ShopSetPieceDto> BuildSetPieces(
        RotationItemTemplate tmpl,
        List<ProfileOwnedEntry> profileMatches,
        bool setOwned)
    {
        if (tmpl.Pieces is null || tmpl.Pieces.Length == 0)
            return new List<ShopSetPieceDto>();

        var result = new List<ShopSetPieceDto>(tmpl.Pieces.Length);
        foreach (var p in tmpl.Pieces)
        {
            bool pieceOwned = setOwned;
            string? matchedPieceIcon = null;
            if (profileMatches.Count > 0)
            {
                var normEn = NormalizeMatchName(p.Name);
                var normDe = NormalizeMatchName(p.NameDe);
                foreach (var entry in profileMatches)
                {
                    bool idHit = entry.ItemId > 0 && (uint)entry.ItemId == p.CatalogItemId;
                    bool nameHit = !string.IsNullOrWhiteSpace(entry.NormalizedName) &&
                                   (entry.NormalizedName == normEn || entry.NormalizedName == normDe) &&
                                   (string.IsNullOrWhiteSpace(p.Slot) ||
                                    entry.RawName.Contains(p.Slot, StringComparison.OrdinalIgnoreCase) ||
                                    entry.RawName.Contains(p.SlotDe, StringComparison.OrdinalIgnoreCase) ||
                                    entry.SourceLabel.Contains(p.Slot, StringComparison.OrdinalIgnoreCase));
                    if (idHit || nameHit)
                    {
                        pieceOwned = true;
                        var safeIcon = SanitizePlayNcIconUrl(entry.IconUrl);
                        if (!string.IsNullOrWhiteSpace(safeIcon))
                            matchedPieceIcon = safeIcon;
                        break;
                    }
                }
            }

            result.Add(new ShopSetPieceDto
            {
                CatalogItemId = p.CatalogItemId,
                Name = p.Name,
                NameDe = p.NameDe,
                Slot = p.Slot,
                SlotDe = p.SlotDe,
                Rarity = p.Rarity,
                IconUrl = matchedPieceIcon ?? (PlayNcCdnResourcesBase + p.IconFile),
                Description = p.Description,
                DescriptionDe = p.DescriptionDe,
                Owned = pieceOwned,
                IsBundleRecord = p.IsBundleRecord
            });
        }
        return result;
    }

    private static string SanitizePlayNcIconUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "";
        var trimmed = url.Trim();
        // Block fizz-download.playnccdn.com (triggers ERR_BLOCKED_BY_ORB in Chromium/WebView2)
        if (trimmed.Contains("fizz-download.playnccdn.com", StringComparison.OrdinalIgnoreCase))
            return "";
        // Fix legacy broken subfolder prefix from DefaultTheostoneIcon
        if (trimmed.Contains("/resources/Item/ETC/", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed.Replace("/resources/Item/ETC/", "/resources/", StringComparison.OrdinalIgnoreCase);
        if (!trimmed.StartsWith(PlayNcCdnResourcesBase, StringComparison.OrdinalIgnoreCase))
            return "";
        return trimmed;
    }

    private string ResolveShopIconUrl(RotationItemTemplate tmpl, string? matchedProfileIcon)
    {
        var safeProfileIcon = SanitizePlayNcIconUrl(matchedProfileIcon);
        if (!string.IsNullOrWhiteSpace(safeProfileIcon))
            return safeProfileIcon;

        // Always prefer our HTTP-200 verified official PlayNC CDN icon for each catalog item
        if (!string.IsNullOrWhiteSpace(tmpl.VerifiedIconFile))
            return PlayNcCdnResourcesBase + tmpl.VerifiedIconFile;

        if (tmpl.CatalogItemId > 0)
        {
            try
            {
                var safeCdn = SanitizePlayNcIconUrl(_catalog.ResolveItemIconUrl(tmpl.CatalogItemId, tmpl.NameEn));
                if (!string.IsNullOrWhiteSpace(safeCdn))
                    return safeCdn;
            }
            catch { }
        }

        return "";
    }

    private static string FormatPriceDisplay(RotationItemTemplate tmpl, bool isDe)
    {
        if (tmpl.IsComplimentary)
            return isDe ? "Kostenlos" : "Complimentary";
        if (tmpl.PriceEur > 0m)
            return string.Format(CultureInfo.InvariantCulture, "€{0:0.00}", tmpl.PriceEur);
        if (tmpl.PriceQuna > 0)
            return string.Format(CultureInfo.InvariantCulture, "{0:N0} Quna", tmpl.PriceQuna);
        return isDe ? "Shop" : "Shop";
    }

    private sealed record ProfileOwnedEntry(int ItemId, string RawName, string NormalizedName, string SourceLabel, string IconUrl);

    private static List<ProfileOwnedEntry> BuildProfileOwnershipIndex(CharacterDetailDto? profile)
    {
        var list = new List<ProfileOwnedEntry>();
        if (profile is null)
            return list;

        if (profile.Skins is { Count: > 0 })
        {
            foreach (var skin in profile.Skins)
            {
                if (skin is null) continue;
                var name = (skin.Name ?? "").Trim();
                if (string.IsNullOrWhiteSpace(name) && skin.ItemId <= 0) continue;
                var slotLabel = string.IsNullOrWhiteSpace(skin.SlotName) ? "Skin" : $"Skin: {skin.SlotName}";
                list.Add(new ProfileOwnedEntry(
                    skin.ItemId,
                    name,
                    NormalizeMatchName(name),
                    slotLabel,
                    skin.IconUrl ?? ""));
            }
        }

        if (profile.PetWing is not null)
        {
            if (!string.IsNullOrWhiteSpace(profile.PetWing.PetName))
            {
                var pet = profile.PetWing.PetName.Trim();
                list.Add(new ProfileOwnedEntry(0, pet, NormalizeMatchName(pet), "PetWing: Pet", profile.PetWing.PetIconUrl ?? ""));
            }
            if (!string.IsNullOrWhiteSpace(profile.PetWing.WingName))
            {
                var wing = profile.PetWing.WingName.Trim();
                list.Add(new ProfileOwnedEntry(0, wing, NormalizeMatchName(wing), "PetWing: Wings", profile.PetWing.WingIconUrl ?? ""));
            }
        }

        if (profile.Equipment is { Count: > 0 })
        {
            foreach (var eq in profile.Equipment)
            {
                if (eq is null) continue;
                if (!string.IsNullOrWhiteSpace(eq.ItemName) || eq.ItemId > 0)
                {
                    var name = (eq.ItemName ?? "").Trim();
                    var slotLabel = string.IsNullOrWhiteSpace(eq.Slot) ? "Equipment" : $"Equip: {eq.Slot}";
                    list.Add(new ProfileOwnedEntry(eq.ItemId, name, NormalizeMatchName(name), slotLabel, eq.IconUrl ?? ""));
                }
                if (!string.IsNullOrWhiteSpace(eq.SetName))
                {
                    var setName = eq.SetName.Trim();
                    list.Add(new ProfileOwnedEntry(0, setName, NormalizeMatchName(setName), "Equip: Set", eq.IconUrl ?? ""));
                }
            }
        }

        return list;
    }

    private static bool TryMatchProfileOwnership(
        RotationItemTemplate tmpl,
        List<ProfileOwnedEntry> ownedEntries,
        out string matchedSlotLabel,
        out string? matchedIconUrl)
    {
        matchedSlotLabel = "";
        matchedIconUrl = null;
        if (ownedEntries.Count == 0)
            return false;

        // 1. Direct PlayNC ItemId match (set ID or any verified catalog piece ID)
        if (tmpl.CatalogItemId > 0 || (tmpl.Pieces is { Length: > 0 }))
        {
            foreach (var entry in ownedEntries)
            {
                if (entry.ItemId <= 0) continue;
                var eid = (uint)entry.ItemId;
                bool matched = eid == tmpl.CatalogItemId;
                if (!matched && tmpl.Pieces is { Length: > 0 })
                {
                    foreach (var p in tmpl.Pieces)
                    {
                        if (p.CatalogItemId > 0 && p.CatalogItemId == eid)
                        {
                            matched = true;
                            break;
                        }
                    }
                }
                if (matched)
                {
                    matchedSlotLabel = entry.SourceLabel;
                    var safe = SanitizePlayNcIconUrl(entry.IconUrl);
                    matchedIconUrl = string.IsNullOrWhiteSpace(safe) ? null : safe;
                    return true;
                }
            }
        }

        // 2. Normalized exact / base-name match across EN/DE aliases (handles e.g. "Warm Ski Cap (Helm)" == "Warm Ski Cap (Skin: Helm)")
        var candidateTokens = new HashSet<string>(StringComparer.Ordinal);
        AddMatchToken(candidateTokens, tmpl.NameEn);
        AddMatchToken(candidateTokens, tmpl.NameDe);
        foreach (var alias in tmpl.MatchAliases)
            AddMatchToken(candidateTokens, alias);

        // Special-case disambiguation for Snowflake Crystal Earrings vs Necklace so one doesn't falsely match the other
        bool isEarrings = tmpl.SlotKey == "earrings";
        bool isNecklace = tmpl.SlotKey == "necklace";

        foreach (var entry in ownedEntries)
        {
            if (string.IsNullOrWhiteSpace(entry.NormalizedName))
                continue;

            if (isEarrings && (entry.RawName.Contains("Necklace", StringComparison.OrdinalIgnoreCase) ||
                               entry.RawName.Contains("Halskette", StringComparison.OrdinalIgnoreCase)))
                continue;
            if (isNecklace && (entry.RawName.Contains("Earring", StringComparison.OrdinalIgnoreCase) ||
                               entry.RawName.Contains("Ohrring", StringComparison.OrdinalIgnoreCase)))
                continue;

            if (candidateTokens.Contains(entry.NormalizedName))
            {
                matchedSlotLabel = entry.SourceLabel;
                matchedIconUrl = string.IsNullOrWhiteSpace(entry.IconUrl) ? null : entry.IconUrl;
                return true;
            }

            // Also match when a piece of a skin set (e.g. "Holiday Checkered Coat (Breastplate)") starts with the set base name
            foreach (var tok in candidateTokens)
            {
                if (tok.Length >= 8 &&
                    (entry.NormalizedName.Contains(tok, StringComparison.Ordinal) ||
                     tok.Contains(entry.NormalizedName, StringComparison.Ordinal) && entry.NormalizedName.Length >= 8))
                {
                    matchedSlotLabel = entry.SourceLabel;
                    matchedIconUrl = string.IsNullOrWhiteSpace(entry.IconUrl) ? null : entry.IconUrl;
                    return true;
                }
            }
        }

        return false;
    }

    private static void AddMatchToken(HashSet<string> set, string? raw)
    {
        var norm = NormalizeMatchName(raw);
        if (!string.IsNullOrWhiteSpace(norm))
            set.Add(norm);
    }

    private static string NormalizeMatchName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";
        var s = raw.Trim();
        // Strip prefixes like "Pet: " or "Emote: "
        if (s.StartsWith("Pet:", StringComparison.OrdinalIgnoreCase))
            s = s[4..].Trim();
        // Strip parenthetical slot/bound suffixes like "(Skin: Helm)", "(Helm)", "(Bound)", "(Gebunden)"
        s = ParenSuffixRegex.Replace(s, " ");
        s = NonAlphaNumRegex.Replace(s.ToLowerInvariant(), " ").Trim();
        return s;
    }
}
