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

/// <summary>
/// Tracks the authentic live in-game Aion 2 Shop Rotation (Atelier Skin Sets, Weapons/Wings/Pets,
/// Single Skins, Emotes, and Season 2 Event Shop), cross-referencing the active character's
/// PlayNC Skins, PetWing, and Equipment to auto-detect Owned items while persisting manual
/// Owned / Sold Out / Wishlist flags in data/shop-rotation.json.
/// </summary>
public sealed class ShopRotationService
{
    private const string FileName = "shop-rotation.json";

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
        string[] MatchAliases);

    // 100% authentic in-game Aion 2 Shop Rotation items (verified against user screenshots & official item_names.json)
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
            MatchAliases: new[] { "Holiday Checkered Coat", "Festlicher Karomantel" }),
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
            NotesEn: "Full Winter Atelier costume set featuring festive reindeer accents.",
            NotesDe: "Winter-Atelier-Kostümset im Stil des Schneeflockenrentiers.",
            MatchAliases: new[] { "Snowy Reindeer Festival", "Fest des Schneeflockenrentiers" }),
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
            NotesEn: "Winter Atelier full outfit set in snowy holiday styling.",
            NotesDe: "Winter-Atelier-Komplettset im verschneiten Winterfest-Look.",
            MatchAliases: new[] { "Snowy Holiday", "Verschneites Winterfest" }),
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
            NotesEn: "Winter Atelier seasonal outfit set with crystalline frost trim.",
            NotesDe: "Saisonales Winter-Atelier-Outfit mit Winterblumen-Details.",
            MatchAliases: new[] { "Winter Wonderland", "Winterfest-Winterblume" }),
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
            MatchAliases: new[] { "Snowbutton Suit", "Schneeknopf-Anzug" }),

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
            NotesEn: "Class-matched Winter Welcome weapon appearance skin.",
            NotesDe: "Klassenpassender Waffen-Skin der Winter-Kollektion.",
            MatchAliases: new[] { "Winter Welcome", "Frohe Feiertage" }),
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
            MatchAliases: new[] { "Festive Ribbon Wings", "Winterfestschleifen-Flügel" }),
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
            MatchAliases: new[] { "Wool Felt Reindeer Wings", "Wollfilz-Rentier-Flügel" }),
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
            MatchAliases: new[] { "Holiday Gift Pouch Wings", "Geschenkpaket-Flügel" }),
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
            MatchAliases: new[] { "Frosty Snowman", "Schneeflocken-Schneemann" }),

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
            MatchAliases: new[] { "White Fur Ribbon", "Weißfell-Schleife" }),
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
            MatchAliases: new[] { "Snowflake Crystal (Skin: Earrings)", "Snowflake Crystal (Earrings)", "Schneekristall (Skin: Ohrring)" }),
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
            MatchAliases: new[] { "Snowflake Crystal (Skin: Necklace)", "Snowflake Crystal (Necklace)", "Schneekristall (Skin: Halskette)" }),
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
            MatchAliases: new[] { "Holiday Silk Hat", "Winterfest-Zylinder" }),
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
            MatchAliases: new[] { "Holiday White Bunny", "Weißes Winterfestkaninchen" }),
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
            MatchAliases: new[] { "Holiday Knit Cap", "Festliche Strickmütze" }),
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
            MatchAliases: new[] { "Reindeer Hat", "Rentier-Kopfbedeckung" }),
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
            MatchAliases: new[] { "Warm Ski Cap", "Warme Skimütze" }),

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
            MatchAliases: new[] { "Sparkling Winter Night", "Funkelnde Winternacht" }),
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
            MatchAliases: new[] { "March on White Snow", "Marsch durch den Schnee" }),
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
            MatchAliases: new[] { "Emote: Gaze", "Emote: Blickfang" }),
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
            MatchAliases: new[] { "Emote: Intrigued", "Emote: Stimmungsvoll" }),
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
            MatchAliases: new[] { "Emote: Sentimental", "Emote: Vorfreude" }),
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
            MatchAliases: new[] { "Emote: Ready", "Emote: Bereit" }),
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
            MatchAliases: new[] { "Emote: Doubt", "Emote: Zögern" }),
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
            MatchAliases: new[] { "Emote: Disdain", "Emote: Überheblich" }),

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
            MatchAliases: new[] { "Season 2 Starter", "Starter (Saison 2)" }),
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
            MatchAliases: new[] { "Exciting First Step Coin", "Der aufregende erste Schritt" }),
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
            MatchAliases: new[] { "Taking Flight Coin", "Münze des Abhebens" }),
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
            MatchAliases: new[] { "Slow But Steady Coin", "Langsam, aber sicher" })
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
            syncTooltip = isDe ? ShopTrackerService.SyncTransparencyTooltipDe : ShopTrackerService.SyncTransparencyTooltipEn,
            syncTooltipDe = ShopTrackerService.SyncTransparencyTooltipDe,
            syncTooltipEn = ShopTrackerService.SyncTransparencyTooltipEn,
            updatedUtc = state.UpdatedUtc
        };
    }

    private string ResolveShopIconUrl(RotationItemTemplate tmpl, string? matchedProfileIcon)
    {
        if (!string.IsNullOrWhiteSpace(matchedProfileIcon))
            return matchedProfileIcon;

        if (tmpl.CatalogItemId > 0)
        {
            try
            {
                var cdnUrl = _catalog.ResolveItemIconUrl(tmpl.CatalogItemId, tmpl.NameEn);
                if (!string.IsNullOrWhiteSpace(cdnUrl))
                    return cdnUrl;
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

        // 1. Direct PlayNC ItemId match
        if (tmpl.CatalogItemId > 0)
        {
            foreach (var entry in ownedEntries)
            {
                if (entry.ItemId > 0 && (uint)entry.ItemId == tmpl.CatalogItemId)
                {
                    matchedSlotLabel = entry.SourceLabel;
                    matchedIconUrl = string.IsNullOrWhiteSpace(entry.IconUrl) ? null : entry.IconUrl;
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
