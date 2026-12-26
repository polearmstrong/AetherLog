using System.Text.RegularExpressions;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Models
{

public sealed class AuthenticShopCatalogItemDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "skin"; // wing | pet | skin | theostone
    public string CategoryLabel { get; set; } = "";
    public string Rarity { get; set; } = "Unique"; // Common | Rare | Special | Unique | Heroic
    public string Source { get; set; } = "Black Market"; // Black Market | Style Shop | Daeva Pass | Abyss Vendor | PlayNC Profile
    public long Price { get; set; }
    public long OriginalPrice { get; set; }
    public string Currency { get; set; } = "Kinah";
    public string Tab { get; set; } = "Skins"; // Special | Pets | Skins | Wings
    public string StatBonus { get; set; } = "";
    public string StatBonusEn { get; set; } = "";
    public string StatBonusDe { get; set; } = "";
    public bool Owned { get; set; }
    public bool SyncedFromProfile { get; set; }
    public string OwnershipSource { get; set; } = "Not Owned"; // PlayNC Profile Sync | Manual Toggle | Not Owned
    public string OwnershipSourceDe { get; set; } = "Nicht im Besitz";
    public bool Recommended { get; set; }
    public bool BlackMarketOnly { get; set; }
    public double DropChancePct { get; set; }
    public int DiscountPct { get; set; }
    public string? PetFamily { get; set; } // Cogni | Fera | Aether
    public int? PetLevel { get; set; }
    public int? CollectionCurrent { get; set; }
    public int? CollectionMax { get; set; }
    public string Recommendation { get; set; } = "Optional"; // Must Buy | Buy | Optional | Skip | Owned
    public string Reason { get; set; } = "";
    public string RecommendationReasonEn { get; set; } = "";
    public string RecommendationReasonDe { get; set; } = "";
    public string IconUrl { get; set; } = "";
}

public sealed class ShopOwnershipOverridesDto
{
    public Dictionary<string, bool> ManualOwned { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

}

namespace Aion2Companion.Server.Services
{

public sealed class ToggleShopOwnedRequest
{
    public string? Kind { get; set; }
    public string ItemId { get; set; } = "";
}

public sealed class InventoryShopService
{
    private const string FileName = "inventory.json";
    private const string OverridesFileName = "shop-ownership.json";
    private const string Cdn = Aion2CatalogService.CdnResourcesBase;

    private static readonly HashSet<string> LegacyFakeIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "wing-abyssal-sovereign",
        "wing-empyrean-aegis",
        "wing-reshanta-gale",
        "wing-shadow-seraph",
        "wing-crystalline-aurora",
        "pet-shugo-merchant",
        "pet-ember-drake",
        "pet-aether-sprite",
        "pet-iron-golem",
        "pet-fluffy-poro",
        "skin-ludra-vanguard",
        "skin-zikel-blade",
        "skin-celestial-oracle",
        "skin-nightmare-stalker",
        "skin-summer-resort",
        "skin-neon-cyber"
    };

    private static readonly string[] InvalidIconMarkers =
    {
        "ICON_CO_SKILL_",
        "ICON_GL_SKILL_",
        "ICON_SO_SKILL_",
        "ICON_AS_SKILL_",
        "ICON_RA_SKILL_",
        "ICON_EL_SKILL_",
        "ICON_CL_SKILL_",
        "ICON_TE_SKILL_",
        "ICON_CH_SKILL_",
        "ICON_GT_SKILL_",
        "ICON_DV_SKILL_",
        "Item/ETC/",
        "Icon_Item_Usable_Godstone_WP_r_011"
    };

    private static readonly Regex SlugRegex = new("[^a-z0-9]+", RegexOptions.Compiled);

    private readonly ConfigStore _store;
    private readonly CharacterSyncService _me;
    private readonly PvpTrackerService? _pvp;

    public InventoryShopService(ConfigStore store, CharacterSyncService me, PvpTrackerService? pvp = null)
    {
        _store = store;
        _me = me;
        _pvp = pvp;
    }

    /// <summary>
    /// Dedicated pure QuestLog-style Inventory API (Item #7):
    /// Synced player equipment + tracked bag/warehouse items + live Kinah valuation
    /// + category breakdown + auto-merged Abyss loot items.
    /// </summary>
    public object GetInventoryOnlyResponse(string? lang = null)
    {
        var isEn = ResolveIsEnglish(lang);
        var state = LoadAndMigrateState(isEn);
        var itemsResponse = state.Items.Select(it => NormalizeInventoryItemForLanguage(it, isEn)).ToList();

        var detected = _me.GetCurrent();
        var profile = detected.Profile;

        var equippedGear = new List<object>();
        if (profile?.Equipment is not null)
        {
            foreach (var eq in profile.Equipment)
            {
                equippedGear.Add(new
                {
                    id = $"eq-{eq.SlotPos}-{eq.ItemId}",
                    slot = eq.Slot,
                    slotPos = eq.SlotPos,
                    itemId = eq.ItemId,
                    name = eq.ItemName,
                    category = "Equipment",
                    rarity = NormalizeRarity(eq.Rarity),
                    enchantLevel = eq.EnchantLevel,
                    exceedLevel = eq.ExceedLevel,
                    itemLevel = eq.ItemLevel,
                    soulBindRate = eq.SoulBindRate,
                    theostoneName = eq.TheostoneName,
                    manastonesCount = eq.Manastones.Count,
                    isArcana = false,
                    iconUrl = eq.IconUrl
                });
            }
        }
        if (profile?.Arcanas is not null)
        {
            foreach (var arc in profile.Arcanas)
            {
                equippedGear.Add(new
                {
                    id = $"arc-{arc.SlotPos}-{arc.ItemId}",
                    slot = arc.Slot,
                    slotPos = arc.SlotPos,
                    itemId = arc.ItemId,
                    name = arc.ItemName,
                    category = "Arcana",
                    rarity = NormalizeRarity(arc.Rarity),
                    enchantLevel = arc.EnchantLevel,
                    exceedLevel = arc.ExceedLevel,
                    itemLevel = arc.ItemLevel,
                    soulBindRate = arc.SoulBindRate,
                    theostoneName = "",
                    manastonesCount = 0,
                    isArcana = true,
                    iconUrl = arc.IconUrl
                });
            }
        }

        // Pull live Abyss loot items from PvpTrackerService (or pvp.json fallback)
        var abyssLootSummary = _pvp is not null
            ? _pvp.GetAbyssLootSummary()
            : ReadAbyssLootFallback();

        var abyssLootItems = (abyssLootSummary?.RecentLoot ?? new List<AbyssLootItemDto>())
            .Select(l => new
            {
                id = l.Id,
                name = l.ItemName,
                category = "Abyss Loot",
                rarity = NormalizeRarity(l.Rarity),
                quantity = Math.Max(1, l.Quantity),
                estimatedKinah = l.EstimatedKinah,
                source = l.Source,
                sessionId = l.SessionId,
                timestampUtc = l.TimestampUtc,
                iconUrl = DefaultIconForInventoryCategory("Abyss Loot"),
                notes = string.IsNullOrWhiteSpace(l.Source)
                    ? (isEn ? "Captured in Abyss session" : "In Abyss-Session erbeutet")
                    : l.Source
            })
            .ToList();

        var totalBagKinah = itemsResponse.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity));
        var totalAbyssKinah = abyssLootItems.Sum(i => i.estimatedKinah * Math.Max(1, i.quantity));
        var totalCombinedKinah = totalBagKinah + totalAbyssKinah;

        var categoryDefs = new (string Id, string LabelEn, string LabelDe)[]
        {
            ("Equipment", "Equipped Gear", "Ausgerüstetes Gear"),
            ("Stones", "Stones & Enchants", "Steine & Verzauberungen"),
            ("Materials", "Materials", "Materialien"),
            ("Consumables", "Consumables", "Verbrauchsgüter"),
            ("Arcana", "Arcana Seals", "Arcana-Siegel"),
            ("Keys", "Keys", "Schlüssel"),
            ("Abyss Loot", "Abyss Loot", "Abyss-Beute")
        };

        var categoryBreakdown = categoryDefs.Select(def =>
        {
            if (def.Id == "Equipment")
            {
                int bagEquipCount = itemsResponse.Count(i => string.Equals(NormalizeInventoryCategory(i.Category), "Equipment", StringComparison.OrdinalIgnoreCase));
                long bagEquipKinah = itemsResponse
                    .Where(i => string.Equals(NormalizeInventoryCategory(i.Category), "Equipment", StringComparison.OrdinalIgnoreCase))
                    .Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity));
                return new
                {
                    id = def.Id,
                    label = isEn ? def.LabelEn : def.LabelDe,
                    labelEn = def.LabelEn,
                    labelDe = def.LabelDe,
                    count = equippedGear.Count + bagEquipCount,
                    totalQuantity = equippedGear.Count + bagEquipCount,
                    totalKinah = bagEquipKinah
                };
            }
            if (def.Id == "Abyss Loot")
            {
                return new
                {
                    id = def.Id,
                    label = isEn ? def.LabelEn : def.LabelDe,
                    labelEn = def.LabelEn,
                    labelDe = def.LabelDe,
                    count = abyssLootItems.Count,
                    totalQuantity = abyssLootItems.Sum(a => a.quantity),
                    totalKinah = totalAbyssKinah
                };
            }

            var matching = itemsResponse
                .Where(i => string.Equals(NormalizeInventoryCategory(i.Category), def.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            return new
            {
                id = def.Id,
                label = isEn ? def.LabelEn : def.LabelDe,
                labelEn = def.LabelEn,
                labelDe = def.LabelDe,
                count = matching.Count,
                totalQuantity = matching.Sum(m => Math.Max(1, m.Quantity)),
                totalKinah = matching.Sum(m => m.EstimatedKinah * Math.Max(1, m.Quantity))
            };
        }).ToList();

        var rarityCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Heroic"] = 0,
            ["Unique"] = 0,
            ["Special"] = 0,
            ["Rare"] = 0,
            ["Common"] = 0
        };
        foreach (var it in itemsResponse)
        {
            var r = NormalizeRarity(it.Rarity);
            rarityCounts[r] = rarityCounts.GetValueOrDefault(r) + 1;
        }
        foreach (var al in abyssLootItems)
        {
            rarityCounts[al.rarity] = rarityCounts.GetValueOrDefault(al.rarity) + 1;
        }

        int stonesAndMaterialsCount = itemsResponse.Count(i =>
        {
            var c = NormalizeInventoryCategory(i.Category);
            return c is "Stones" or "Materials";
        });

        return new
        {
            language = isEn ? "en" : "de",
            character = profile is null
                ? null
                : new
                {
                    name = profile.Name,
                    className = profile.ClassName,
                    server = profile.Server,
                    level = profile.Level,
                    combatPower = profile.CombatPower,
                    itemLevel = profile.ItemLevel,
                    profileImageUrl = profile.ProfileImageUrl
                },
            equippedGear,
            items = itemsResponse,
            abyssLoot = abyssLootItems,
            categories = categoryBreakdown,
            summary = new
            {
                inventoryCount = itemsResponse.Count,
                equippedCount = equippedGear.Count,
                abyssLootCount = abyssLootItems.Count,
                stonesAndMaterialsCount,
                totalTrackedCount = itemsResponse.Count + abyssLootItems.Count,
                totalInventoryKinah = totalBagKinah,
                totalAbyssLootKinah = totalAbyssKinah,
                totalCombinedKinah,
                byRarity = rarityCounts
            }
        };
    }

    /// <summary>
    /// Dedicated pure QuestLog-style Shugo Black Market API (Item #7):
    /// Live hourly refresh countdown, Special/Pets/Skins/Wings tabs, dropChancePct,
    /// discountPct, originalPrice, price, pet progression, and PlayNC ownership sync.
    /// </summary>
    public object GetBlackMarketOnlyResponse(string? lang = null)
    {
        var isEn = ResolveIsEnglish(lang);
        var state = LoadAndMigrateState(isEn);
        var overrides = _store.Read(OverridesFileName, () => new ShopOwnershipOverridesDto());
        overrides.ManualOwned ??= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        var catalog = BuildEnrichedCatalog(state, overrides, isEn);

        var nowUtc = DateTime.UtcNow;
        var nextRefreshUtc = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc).AddHours(1);
        int secondsUntilRefresh = Math.Max(0, (int)Math.Ceiling((nextRefreshUtc - nowUtc).TotalSeconds));
        const int refreshIntervalMinutes = 60;

        var tabDefs = new (string Id, string Kind, string LabelEn, string LabelDe)[]
        {
            ("Special", "theostone", "Special", "Spezial"),
            ("Pets", "pet", "Pets", "Pets"),
            ("Skins", "skin", "Skins", "Skins"),
            ("Wings", "wing", "Wings", "Flügel")
        };

        var tabs = tabDefs.Select(td =>
        {
            var group = catalog.Where(x => string.Equals(x.Tab, td.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            return new
            {
                id = td.Id,
                kind = td.Kind,
                label = isEn ? td.LabelEn : td.LabelDe,
                labelEn = td.LabelEn,
                labelDe = td.LabelDe,
                totalCount = group.Count,
                ownedCount = group.Count(x => x.Owned),
                unownedCount = group.Count(x => !x.Owned),
                recommendedCount = group.Count(x => !x.Owned && x.Recommended)
            };
        }).ToList();

        var ownedSkins = catalog.Where(x => x.Owned && x.Kind == "skin").Select(x => x.Id).ToList();
        var ownedPets = catalog.Where(x => x.Owned && x.Kind == "pet").Select(x => x.Id).ToList();
        var ownedWings = catalog.Where(x => x.Owned && x.Kind == "wing").Select(x => x.Id).ToList();
        var ownedTheostones = catalog.Where(x => x.Owned && x.Kind == "theostone").Select(x => x.Id).ToList();

        return new
        {
            language = isEn ? "en" : "de",
            refreshIntervalMinutes,
            serverTimeUtc = nowUtc.ToString("O"),
            nextRefreshUtc = nextRefreshUtc.ToString("O"),
            secondsUntilRefresh,
            tabs,
            items = catalog,
            shopCatalog = catalog,
            ownedSkins,
            ownedPets,
            ownedWings,
            ownedTheostones,
            summary = new
            {
                totalCount = catalog.Count,
                ownedCount = catalog.Count(x => x.Owned),
                unownedCount = catalog.Count(x => !x.Owned),
                recommendedCount = catalog.Count(x => !x.Owned && x.Recommended),
                mustBuyCount = catalog.Count(x => !x.Owned && x.Recommendation == "Must Buy"),
                buyCount = catalog.Count(x => !x.Owned && x.Recommendation == "Buy"),
                blackMarketOnlyCount = catalog.Count(x => x.BlackMarketOnly),
                syncedProfileCount = catalog.Count(x => x.SyncedFromProfile),
                refreshIntervalMinutes,
                nextRefreshUtc = nextRefreshUtc.ToString("O"),
                secondsUntilRefresh
            }
        };
    }

    private AbyssLootSummaryDto? ReadAbyssLootFallback()
    {
        try
        {
            var pvpState = _store.Read("pvp.json", () => new PvpExtendedStateDto());
            var allLoot = pvpState.LootLog ?? new List<AbyssLootItemDto>();
            return new AbyssLootSummaryDto
            {
                TotalItems = allLoot.Count,
                TotalQuantity = allLoot.Sum(i => Math.Max(1, i.Quantity)),
                TotalEstimatedKinah = allLoot.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity)),
                RecentLoot = allLoot.Take(100).ToList()
            };
        }
        catch
        {
            return null;
        }
    }

    public object GetStateResponse(string? lang = null)
    {
        var isEn = ResolveIsEnglish(lang);
        var state = LoadAndMigrateState(isEn);
        var overrides = _store.Read(OverridesFileName, () => new ShopOwnershipOverridesDto());
        overrides.ManualOwned ??= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        var catalog = BuildEnrichedCatalog(state, overrides, isEn);

        var ownedSkins = catalog.Where(x => x.Owned && x.Kind == "skin").Select(x => x.Id).ToList();
        var ownedPets = catalog.Where(x => x.Owned && x.Kind == "pet").Select(x => x.Id).ToList();
        var ownedWings = catalog.Where(x => x.Owned && x.Kind == "wing").Select(x => x.Id).ToList();
        var ownedTheostones = catalog.Where(x => x.Owned && x.Kind == "theostone").Select(x => x.Id).ToList();

        var itemsResponse = state.Items.Select(it => NormalizeInventoryItemForLanguage(it, isEn)).ToList();

        return new
        {
            language = isEn ? "en" : "de",
            items = itemsResponse,
            ownedSkins,
            ownedPets,
            ownedWings,
            ownedTheostones,
            shopCatalog = catalog,
            summary = new
            {
                inventoryCount = itemsResponse.Count,
                totalInventoryKinah = itemsResponse.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity)),
                ownedCatalogCount = catalog.Count(x => x.Owned),
                unownedCatalogCount = catalog.Count(x => !x.Owned),
                totalCatalogCount = catalog.Count,
                recommendedCount = catalog.Count(x => !x.Owned && x.Recommended),
                blackMarketOnlyCount = catalog.Count(x => x.BlackMarketOnly),
                syncedProfileCount = catalog.Count(x => x.SyncedFromProfile),
                mustBuyCount = catalog.Count(x => !x.Owned && x.Recommendation == "Must Buy"),
                buyCount = catalog.Count(x => !x.Owned && x.Recommendation == "Buy")
            }
        };
    }

    public object AddOrUpdateItem(InventoryItemDto item, string? lang = null)
    {
        var isEn = ResolveIsEnglish(lang);
        if (string.IsNullOrWhiteSpace(item.Name))
            item.Name = isEn ? "Unnamed Item" : "Unbenanntes Item";
        if (string.IsNullOrWhiteSpace(item.Category))
            item.Category = "Material";
        if (string.IsNullOrWhiteSpace(item.Rarity))
            item.Rarity = "Unique";
        else
            item.Rarity = NormalizeRarity(item.Rarity);
        if (item.Quantity < 1)
            item.Quantity = 1;
        if (string.IsNullOrWhiteSpace(item.IconUrl) || HasInvalidIcon(item.IconUrl))
            item.IconUrl = DefaultIconForInventoryCategory(item.Category);

        _store.Update(FileName, CreateDefaultState, state =>
        {
            state.Items ??= new();
            var idx = string.IsNullOrWhiteSpace(item.Id)
                ? -1
                : state.Items.FindIndex(x => string.Equals(x.Id, item.Id, StringComparison.OrdinalIgnoreCase));

            if (idx >= 0)
            {
                state.Items[idx] = item;
            }
            else
            {
                item.Id = string.IsNullOrWhiteSpace(item.Id) ? "inv-" + Guid.NewGuid().ToString("N")[..8] : item.Id.Trim();
                state.Items.Insert(0, item);
            }
            return state;
        });

        return GetStateResponse(lang);
    }

    public object DeleteItem(string id, string? lang = null)
    {
        _store.Update(FileName, CreateDefaultState, state =>
        {
            state.Items ??= new();
            state.Items.RemoveAll(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase));
            return state;
        });

        return GetStateResponse(lang);
    }

    public object ToggleOwned(string? kind, string itemId, string? lang = null)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return GetStateResponse(lang);

        var id = itemId.Trim();
        var isEn = ResolveIsEnglish(lang);
        var state = LoadAndMigrateState(isEn);
        var currentOverrides = _store.Read(OverridesFileName, () => new ShopOwnershipOverridesDto());
        currentOverrides.ManualOwned ??= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        var currentCatalog = BuildEnrichedCatalog(state, currentOverrides, isEn);
        var target = currentCatalog.FirstOrDefault(x =>
            string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrWhiteSpace(kind) || string.Equals(x.Kind, kind, StringComparison.OrdinalIgnoreCase)));

        bool nextOwned = target is not null ? !target.Owned : true;

        _store.Update(OverridesFileName, () => new ShopOwnershipOverridesDto(), ov =>
        {
            ov.ManualOwned ??= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            ov.ManualOwned[id] = nextOwned;
            return ov;
        });

        _store.Update(FileName, CreateDefaultState, st =>
        {
            st.ShopCatalog ??= CreatePersistedShopCatalog();
            var persisted = st.ShopCatalog.FirstOrDefault(x =>
                string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (persisted is not null)
            {
                persisted.Owned = nextOwned;
                persisted.Recommendation = nextOwned ? "Owned" : ComputeRecommendationLabel(persisted.Rarity, persisted.Currency, persisted.Price, persisted.StatBonus, false, false);
            }
            return st;
        });

        return GetStateResponse(lang);
    }

    // ==================== STATE MIGRATION & ENRICHMENT ====================

    private InventoryShopStateDto LoadAndMigrateState(bool isEn)
    {
        var state = _store.Read(FileName, CreateDefaultState);
        state.Items ??= new();
        state.ShopCatalog ??= new();

        bool dirty = false;

        // 1. Purge ALL legacy invented shop items or items using skill icons / broken paths
        int removed = state.ShopCatalog.RemoveAll(x =>
            string.IsNullOrWhiteSpace(x.Id) ||
            LegacyFakeIds.Contains(x.Id) ||
            HasInvalidIcon(x.IconUrl));
        if (removed > 0)
            dirty = true;

        // 2. Ensure every authentic catalog seed exists and has up-to-date authentic metadata/icons
        var seeds = CreateAuthenticSeeds();
        var validIds = new HashSet<string>(seeds.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);

        // Preserve any previously toggled owned flags on valid authentic IDs
        var preservedOwned = state.ShopCatalog
            .Where(x => validIds.Contains(x.Id) && x.Owned)
            .Select(x => x.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rebuilt = new List<ShopCatalogItemDto>(seeds.Count);
        foreach (var seed in seeds)
        {
            var existing = state.ShopCatalog.FirstOrDefault(x => string.Equals(x.Id, seed.Id, StringComparison.OrdinalIgnoreCase));
            bool owned = preservedOwned.Contains(seed.Id);
            if (existing is null ||
                !string.Equals(existing.IconUrl, seed.IconUrl, StringComparison.Ordinal) ||
                !string.Equals(existing.Name, seed.Name, StringComparison.Ordinal) ||
                !string.Equals(existing.Kind, seed.Kind, StringComparison.OrdinalIgnoreCase))
            {
                dirty = true;
            }

            rebuilt.Add(new ShopCatalogItemDto
            {
                Id = seed.Id,
                Name = seed.Name,
                Kind = seed.Kind,
                Rarity = seed.Rarity,
                Source = seed.Source,
                Price = seed.Price,
                Currency = seed.Currency,
                StatBonus = isEn ? seed.StatBonusEn : seed.StatBonusDe,
                Owned = owned,
                Recommendation = owned ? "Owned" : seed.BaseRecommendation,
                Reason = isEn ? seed.ReasonEn : seed.ReasonDe,
                IconUrl = seed.IconUrl
            });
        }

        if (state.ShopCatalog.Count != rebuilt.Count)
            dirty = true;
        state.ShopCatalog = rebuilt;

        // 3. Migrate broken CDN paths or wrong skill icons on persisted default inventory items
        foreach (var inv in state.Items)
        {
            if (HasInvalidIcon(inv.IconUrl) || string.IsNullOrWhiteSpace(inv.IconUrl))
            {
                inv.IconUrl = ResolveAuthenticInventoryIcon(inv);
                dirty = true;
            }
            var normRarity = NormalizeRarity(inv.Rarity);
            if (!string.Equals(inv.Rarity, normRarity, StringComparison.Ordinal))
            {
                inv.Rarity = normRarity;
                dirty = true;
            }
        }

        if (dirty)
            _store.Write(FileName, state);

        return state;
    }

    private List<AuthenticShopCatalogItemDto> BuildEnrichedCatalog(
        InventoryShopStateDto state,
        ShopOwnershipOverridesDto overrides,
        bool isEn)
    {
        var seeds = CreateAuthenticSeeds();
        var profile = _me.GetCurrent().Profile;
        var petWing = profile?.PetWing;

        var equippedTheostones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (profile?.Equipment is not null)
        {
            foreach (var eq in profile.Equipment)
            {
                if (!string.IsNullOrWhiteSpace(eq.TheostoneName))
                    equippedTheostones.Add(eq.TheostoneName.Trim());
            }
        }

        var persistedOwned = state.ShopCatalog
            .Where(x => x.Owned)
            .Select(x => x.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var result = new List<AuthenticShopCatalogItemDto>(seeds.Count + 2);
        bool matchedSyncedWing = false;
        bool matchedSyncedPet = false;

        foreach (var seed in seeds)
        {
            bool syncedFromProfile = false;
            int? petLevel = seed.PetLevel;
            string iconUrl = seed.IconUrl;

            // Auto-detect ownership from live synced PlayNC PetWing
            if (petWing is not null)
            {
                if (seed.Kind == "wing" && !string.IsNullOrWhiteSpace(petWing.WingName) &&
                    NamesMatch(seed.Name, petWing.WingName))
                {
                    syncedFromProfile = true;
                    matchedSyncedWing = true;
                    if (!string.IsNullOrWhiteSpace(petWing.WingIconUrl))
                        iconUrl = petWing.WingIconUrl;
                }
                else if (seed.Kind == "pet" && !string.IsNullOrWhiteSpace(petWing.PetName) &&
                    NamesMatch(seed.Name, petWing.PetName))
                {
                    syncedFromProfile = true;
                    matchedSyncedPet = true;
                    if (petWing.PetLevel > 0)
                        petLevel = petWing.PetLevel;
                    if (!string.IsNullOrWhiteSpace(petWing.PetIconUrl))
                        iconUrl = petWing.PetIconUrl;
                }
            }

            // Auto-detect equipped Theostones from synced PlayNC Equipment
            if (seed.Kind == "theostone" && equippedTheostones.Count > 0)
            {
                foreach (var eqTheo in equippedTheostones)
                {
                    if (NamesMatch(seed.Name, eqTheo))
                    {
                        syncedFromProfile = true;
                        break;
                    }
                }
            }

            // Ownership precedence: explicit manual override -> PlayNC Profile Sync -> persisted state
            bool hasManualOverride = overrides.ManualOwned.TryGetValue(seed.Id, out var manualVal);
            bool owned;
            string ownershipSourceEn;
            string ownershipSourceDe;

            if (hasManualOverride)
            {
                owned = manualVal;
                ownershipSourceEn = owned ? "Manual Toggle" : "Not Owned";
                ownershipSourceDe = owned ? "Manuell markiert" : "Nicht im Besitz";
                if (!owned) syncedFromProfile = false;
            }
            else if (syncedFromProfile)
            {
                owned = true;
                ownershipSourceEn = "PlayNC Profile Sync";
                ownershipSourceDe = "PlayNC Profil-Sync";
            }
            else if (persistedOwned.Contains(seed.Id))
            {
                owned = true;
                ownershipSourceEn = "Manual Toggle";
                ownershipSourceDe = "Manuell markiert";
            }
            else
            {
                owned = false;
                ownershipSourceEn = "Not Owned";
                ownershipSourceDe = "Nicht im Besitz";
            }

            var recLabel = owned ? "Owned" : seed.BaseRecommendation;
            var reasonEn = owned
                ? BuildOwnedReasonEn(ownershipSourceEn, seed)
                : seed.ReasonEn;
            var reasonDe = owned
                ? BuildOwnedReasonDe(ownershipSourceEn, seed)
                : seed.ReasonDe;

            result.Add(new AuthenticShopCatalogItemDto
            {
                Id = seed.Id,
                Name = seed.Name,
                Kind = seed.Kind,
                Tab = ResolveBlackMarketTab(seed.Kind),
                CategoryLabel = seed.CategoryLabel,
                Rarity = seed.Rarity,
                Source = seed.Source,
                Price = seed.Price,
                OriginalPrice = ComputeOriginalPrice(seed.Price, seed.DiscountPct, seed.Currency),
                Currency = seed.Currency,
                StatBonus = isEn ? seed.StatBonusEn : seed.StatBonusDe,
                StatBonusEn = seed.StatBonusEn,
                StatBonusDe = seed.StatBonusDe,
                Owned = owned,
                SyncedFromProfile = syncedFromProfile,
                OwnershipSource = ownershipSourceEn,
                OwnershipSourceDe = ownershipSourceDe,
                Recommended = !owned && seed.Recommended,
                BlackMarketOnly = seed.BlackMarketOnly,
                DropChancePct = seed.DropChancePct,
                DiscountPct = seed.DiscountPct,
                PetFamily = seed.PetFamily,
                PetLevel = petLevel,
                CollectionCurrent = seed.CollectionCurrent,
                CollectionMax = seed.CollectionMax,
                Recommendation = recLabel,
                Reason = isEn ? reasonEn : reasonDe,
                RecommendationReasonEn = reasonEn,
                RecommendationReasonDe = reasonDe,
                IconUrl = iconUrl
            });
        }

        // Dynamically inject the player's own equipped Wing if not already in the curated catalog
        if (petWing is not null && !string.IsNullOrWhiteSpace(petWing.WingName) && !matchedSyncedWing)
        {
            var wingSlug = MakeSlug(petWing.WingName);
            var wingId = $"wing-synced-{wingSlug}";
            bool hasOverride = overrides.ManualOwned.TryGetValue(wingId, out var manualOwned);
            bool owned = hasOverride ? manualOwned : true;
            bool synced = !hasOverride || manualOwned;
            var srcEn = hasOverride ? (owned ? "Manual Toggle" : "Not Owned") : "PlayNC Profile Sync";
            var srcDe = hasOverride ? (owned ? "Manuell markiert" : "Nicht im Besitz") : "PlayNC Profil-Sync";
            var reasonEn = owned
                ? $"Currently equipped on your synced PlayNC character ({profile?.Name ?? "Active Character"}). Skip duplicates in Shugo Black Market."
                : "Previously detected on your PlayNC profile; manually marked as unowned.";
            var reasonDe = owned
                ? $"Aktuell auf deinem synchronisierten PlayNC-Charakter ({profile?.Name ?? "Aktiver Charakter"}) ausgerüstet. Duplikate im Shugo-Schwarzmarkt überspringen."
                : "Zuvor im PlayNC-Profil erkannt; manuell als nicht im Besitz markiert.";

            result.Insert(0, new AuthenticShopCatalogItemDto
            {
                Id = wingId,
                Name = petWing.WingName.Trim(),
                Kind = "wing",
                Tab = "Wings",
                CategoryLabel = "Equipped Wings",
                Rarity = NormalizeRarity(petWing.WingGrade),
                Source = "PlayNC Profile",
                Price = 0,
                OriginalPrice = 0,
                Currency = "Kinah",
                StatBonus = isEn ? "Equipped Wing · Synced from PlayNC Armory" : "Ausgerüstete Flügel · Synchronisiert aus PlayNC Armory",
                StatBonusEn = "Equipped Wing · Synced from PlayNC Armory",
                StatBonusDe = "Ausgerüstete Flügel · Synchronisiert aus PlayNC Armory",
                Owned = owned,
                SyncedFromProfile = synced,
                OwnershipSource = srcEn,
                OwnershipSourceDe = srcDe,
                Recommended = false,
                BlackMarketOnly = false,
                DropChancePct = 0,
                DiscountPct = 0,
                Recommendation = owned ? "Owned" : "Optional",
                Reason = isEn ? reasonEn : reasonDe,
                RecommendationReasonEn = reasonEn,
                RecommendationReasonDe = reasonDe,
                IconUrl = !string.IsNullOrWhiteSpace(petWing.WingIconUrl)
                    ? petWing.WingIconUrl
                    : $"{Cdn}Icon_WingB_021.png"
            });
        }

        // Dynamically inject the player's own equipped Pet if not already in the curated catalog
        if (petWing is not null && !string.IsNullOrWhiteSpace(petWing.PetName) && !matchedSyncedPet)
        {
            var petSlug = MakeSlug(petWing.PetName);
            var petId = $"pet-synced-{petSlug}";
            bool hasOverride = overrides.ManualOwned.TryGetValue(petId, out var manualOwned);
            bool owned = hasOverride ? manualOwned : true;
            bool synced = !hasOverride || manualOwned;
            var srcEn = hasOverride ? (owned ? "Manual Toggle" : "Not Owned") : "PlayNC Profile Sync";
            var srcDe = hasOverride ? (owned ? "Manuell markiert" : "Nicht im Besitz") : "PlayNC Profil-Sync";
            var lvl = petWing.PetLevel > 0 ? petWing.PetLevel : 1;
            var reasonEn = owned
                ? $"Equipped Pet (LV {lvl}) detected automatically via PlayNC Armory sync ({profile?.Name ?? "Active Character"})."
                : "Previously detected on your PlayNC profile; manually marked as unowned.";
            var reasonDe = owned
                ? $"Ausgerüstetes Pet (LV {lvl}) automatisch über PlayNC Armory-Sync ({profile?.Name ?? "Aktiver Charakter"}) erkannt."
                : "Zuvor im PlayNC-Profil erkannt; manuell als nicht im Besitz markiert.";

            var firstPetIndex = result.FindIndex(x => x.Kind == "pet");
            var injectedPet = new AuthenticShopCatalogItemDto
            {
                Id = petId,
                Name = petWing.PetName.Trim(),
                Kind = "pet",
                Tab = "Pets",
                CategoryLabel = "Equipped Pet",
                Rarity = "Unique",
                Source = "PlayNC Profile",
                Price = 0,
                OriginalPrice = 0,
                Currency = "Kinah",
                StatBonus = isEn ? $"Active Companion · LV {lvl} · Synced from PlayNC" : $"Aktiver Begleiter · LV {lvl} · PlayNC-Sync",
                StatBonusEn = $"Active Companion · LV {lvl} · Synced from PlayNC",
                StatBonusDe = $"Aktiver Begleiter · LV {lvl} · PlayNC-Sync",
                Owned = owned,
                SyncedFromProfile = synced,
                OwnershipSource = srcEn,
                OwnershipSourceDe = srcDe,
                Recommended = false,
                BlackMarketOnly = false,
                DropChancePct = 0,
                DiscountPct = 0,
                PetFamily = "Aether",
                PetLevel = lvl,
                CollectionCurrent = null,
                CollectionMax = null,
                Recommendation = owned ? "Owned" : "Optional",
                Reason = isEn ? reasonEn : reasonDe,
                RecommendationReasonEn = reasonEn,
                RecommendationReasonDe = reasonDe,
                IconUrl = !string.IsNullOrWhiteSpace(petWing.PetIconUrl)
                    ? petWing.PetIconUrl
                    : $"{Cdn}UT_Vehicle_Portrait_Pajama_01.png"
            };

            if (firstPetIndex >= 0) result.Insert(firstPetIndex, injectedPet);
            else result.Add(injectedPet);
        }

        return result;
    }

    private static string BuildOwnedReasonEn(string ownershipSource, CatalogSeed seed)
    {
        if (ownershipSource == "PlayNC Profile Sync")
            return $"Owned (Synced from PlayNC Profile). {seed.CategoryLabel} already active on your account — skip duplicates in Shugo Black Market.";
        return $"Owned (Marked manually). {seed.CategoryLabel} tracked as collected — avoid buying duplicates unless leveling pet collection.";
    }

    private static string BuildOwnedReasonDe(string ownershipSource, CatalogSeed seed)
    {
        if (ownershipSource == "PlayNC Profile Sync")
            return $"Im Besitz (PlayNC Profil-Sync). {seed.CategoryLabel} ist bereits auf deinem Account aktiv — Duplikate im Shugo-Schwarzmarkt überspringen.";
        return $"Im Besitz (Manuell markiert). {seed.CategoryLabel} als gesammelt erfasst — keine Duplikate kaufen (außer für Pet-Sammlungsstufen).";
    }

    private static bool NamesMatch(string a, string b)
    {
        var na = NormalizeCompareName(a);
        var nb = NormalizeCompareName(b);
        if (string.IsNullOrEmpty(na) || string.IsNullOrEmpty(nb)) return false;
        return na.Equals(nb, StringComparison.OrdinalIgnoreCase) ||
               na.Contains(nb, StringComparison.OrdinalIgnoreCase) ||
               nb.Contains(na, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeCompareName(string raw)
    {
        var s = (raw ?? "").Trim();
        if (s.StartsWith("Pet:", StringComparison.OrdinalIgnoreCase))
            s = s[4..].Trim();
        if (s.StartsWith("Theostone:", StringComparison.OrdinalIgnoreCase))
            s = s[10..].Trim();
        return s;
    }

    private static string MakeSlug(string raw)
    {
        var slug = SlugRegex.Replace((raw ?? "").Trim().ToLowerInvariant(), "-").Trim('-');
        return string.IsNullOrEmpty(slug) ? "item" : slug;
    }

    private bool ResolveIsEnglish(string? lang)
    {
        var effective = !string.IsNullOrWhiteSpace(lang)
            ? lang.Trim()
            : (_store.GetSettings().Language ?? "de");
        return effective.StartsWith("en", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasInvalidIcon(string? iconUrl)
    {
        if (string.IsNullOrWhiteSpace(iconUrl)) return false;
        foreach (var marker in InvalidIconMarkers)
        {
            if (iconUrl.Contains(marker, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string NormalizeRarity(string? rarity)
    {
        var r = (rarity ?? "Unique").Trim();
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

    private static string ComputeRecommendationLabel(string rarity, string currency, long price, string statBonus, bool owned, bool recommended)
    {
        if (owned) return "Owned";
        if (recommended && string.Equals(rarity, "Heroic", StringComparison.OrdinalIgnoreCase)) return "Must Buy";
        if (recommended) return "Buy";
        if (string.Equals(currency, "Kinah", StringComparison.OrdinalIgnoreCase) && price > 0 && price <= 10_000_000) return "Optional";
        return "Skip";
    }

    private static string ResolveBlackMarketTab(string kind) => (kind ?? "").ToLowerInvariant() switch
    {
        "theostone" or "special" => "Special",
        "pet" => "Pets",
        "wing" => "Wings",
        _ => "Skins"
    };

    private static long ComputeOriginalPrice(long price, int discountPct, string currency)
    {
        if (price <= 0 || discountPct <= 0 || discountPct >= 95)
            return price;

        double raw = price / (1.0 - discountPct / 100.0);
        if (string.Equals(currency, "Kinah", StringComparison.OrdinalIgnoreCase) && raw >= 100_000)
            return (long)(Math.Round(raw / 100_000.0) * 100_000);
        return (long)(Math.Round(raw / 50.0) * 50);
    }

    private static string NormalizeInventoryCategory(string? category)
    {
        var c = (category ?? "").Trim().ToLowerInvariant();
        if (c is "equipment" or "gear" or "weapon" or "armor" or "accessory") return "Equipment";
        if (c is "stones" or "stone" or "manastone" or "enchant" or "theostone") return "Stones";
        if (c is "materials" or "material" or "craft" or "crafting") return "Materials";
        if (c is "consumables" or "consumable" or "scroll" or "potion" or "food") return "Consumables";
        if (c is "arcana" or "arcana seal") return "Arcana";
        if (c is "keys" or "key" or "cube") return "Keys";
        if (c is "abyss loot" or "abyss" or "loot") return "Abyss Loot";
        return "Materials";
    }

    private static InventoryItemDto NormalizeInventoryItemForLanguage(InventoryItemDto src, bool isEn)
    {
        var notes = src.Notes ?? "";
        if (isEn)
        {
            notes = src.Id switch
            {
                "inv-amp-01" => "Reserved for +15 -> Exceed / Amplification on main weapon",
                "inv-emp-01" => "Daevanion Board node unlocks (Zikel / Nezekan)",
                "inv-mana-01" => "Socket reserve for Abyssal Forge: Ludra gear",
                "inv-arc-01" => "4+2 Meta Arcana set target for PvE DPS",
                "inv-cons-01" => "Raid burst consumable (+9% Attack Speed & Combat Speed)",
                "inv-key-01" => "Opens Hidden Cubes in Reshanta & Rift zones",
                _ => notes
            };
        }
        else
        {
            notes = src.Id switch
            {
                "inv-amp-01" => "Für +15 -> Exceed / Amplification auf Hauptwaffe reserviert",
                "inv-emp-01" => "Daevanion-Board Knoten-Freischaltung (Zikel / Nezekan)",
                "inv-mana-01" => "Sockel-Vorrat für Abyssal Forge: Ludra Ausrüstung",
                "inv-arc-01" => "4+2 Meta-Arcana-Set Ziel für PvE DPS",
                "inv-cons-01" => "Raid-Verbrauchsgut (+9% Angriffs- & Kampftempo)",
                "inv-key-01" => "Öffnet Versteckte Würfel (Hidden Cubes) in Reshanta & Rissen",
                _ => notes
            };
        }

        return new InventoryItemDto
        {
            Id = src.Id,
            Name = src.Name,
            Category = NormalizeInventoryCategory(src.Category),
            Rarity = NormalizeRarity(src.Rarity),
            Quantity = src.Quantity,
            EstimatedKinah = src.EstimatedKinah,
            IconUrl = HasInvalidIcon(src.IconUrl) || string.IsNullOrWhiteSpace(src.IconUrl)
                ? ResolveAuthenticInventoryIcon(src)
                : src.IconUrl,
            Notes = notes
        };
    }

    private static string ResolveAuthenticInventoryIcon(InventoryItemDto item) => item.Id switch
    {
        "inv-amp-01" => $"{Cdn}Icon_Item_Enchant_Amplify_A_001.png",
        "inv-emp-01" => $"{Cdn}Icon_Item_Craft_Conversion_Crystal_L_lv5_01.png",
        "inv-mana-01" => $"{Cdn}Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_003.png",
        "inv-arc-01" => $"{Cdn}Icon_Arcana_Card_Grail_u_PveSet1.png",
        "inv-cons-01" => $"{Cdn}Icon_Item_Usable_Scroll_AttackSpeed_A_002.png",
        "inv-key-01" => $"{Cdn}Icon_Arcana_Card_Key_u_PveSet1.png",
        _ => DefaultIconForInventoryCategory(item.Category)
    };

    private static string DefaultIconForInventoryCategory(string? category) => NormalizeInventoryCategory(category) switch
    {
        "Equipment" => $"{Cdn}Icon_WP_GS_0108_T06.png",
        "Stones" => $"{Cdn}Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_003.png",
        "Arcana" => $"{Cdn}Icon_Arcana_Card_Grail_u_PveSet1.png",
        "Consumables" => $"{Cdn}Icon_Item_Usable_Scroll_AttackSpeed_A_002.png",
        "Keys" => $"{Cdn}Icon_Arcana_Card_Key_u_PveSet1.png",
        "Abyss Loot" => $"{Cdn}Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_001.png",
        _ => $"{Cdn}Icon_Currency_Box_Normal_Epic_02.png"
    };

    private static InventoryShopStateDto CreateDefaultState() => new()
    {
        Items = new List<InventoryItemDto>
        {
            new() { Id = "inv-amp-01", Name = "Amplify Stone (Heroic)", Category = "Stones", Rarity = "Heroic", Quantity = 6, EstimatedKinah = 4_200_000, IconUrl = $"{Cdn}Icon_Item_Enchant_Amplify_A_001.png", Notes = "Reserved for +15 -> Exceed / Amplification on main weapon" },
            new() { Id = "inv-emp-01", Name = "Empyrean Trace", Category = "Materials", Rarity = "Unique", Quantity = 42, EstimatedKinah = 185_000, IconUrl = $"{Cdn}Icon_Item_Craft_Conversion_Crystal_L_lv5_01.png", Notes = "Daevanion Board node unlocks (Zikel / Nezekan)" },
            new() { Id = "inv-mana-01", Name = "Superior Manastone: Critical Hit +28", Category = "Stones", Rarity = "Unique", Quantity = 14, EstimatedKinah = 920_000, IconUrl = $"{Cdn}Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_003.png", Notes = "Socket reserve for Abyssal Forge: Ludra gear" },
            new() { Id = "inv-arc-01", Name = "Arcana Seal: Punishing Overture", Category = "Arcana", Rarity = "Heroic", Quantity = 2, EstimatedKinah = 8_500_000, IconUrl = $"{Cdn}Icon_Arcana_Card_Grail_u_PveSet1.png", Notes = "4+2 Meta Arcana set target for PvE DPS" },
            new() { Id = "inv-cons-01", Name = "Greater Courage Scroll", Category = "Consumables", Rarity = "Special", Quantity = 35, EstimatedKinah = 45_000, IconUrl = $"{Cdn}Icon_Item_Usable_Scroll_AttackSpeed_A_002.png", Notes = "Raid burst consumable (+9% Attack Speed & Combat Speed)" },
            new() { Id = "inv-key-01", Name = "Hidden Cube Key", Category = "Keys", Rarity = "Unique", Quantity = 5, EstimatedKinah = 650_000, IconUrl = $"{Cdn}Icon_Arcana_Card_Key_u_PveSet1.png", Notes = "Opens Hidden Cubes in Reshanta & Rift zones" }
        },
        ShopCatalog = CreatePersistedShopCatalog()
    };

    private static List<ShopCatalogItemDto> CreatePersistedShopCatalog() =>
        CreateAuthenticSeeds().Select(s => new ShopCatalogItemDto
        {
            Id = s.Id,
            Name = s.Name,
            Kind = s.Kind,
            Rarity = s.Rarity,
            Source = s.Source,
            Price = s.Price,
            Currency = s.Currency,
            StatBonus = s.StatBonusEn,
            Owned = false,
            Recommendation = s.BaseRecommendation,
            Reason = s.ReasonEn,
            IconUrl = s.IconUrl
        }).ToList();

    private sealed record CatalogSeed(
        string Id,
        string Name,
        string Kind,
        string CategoryLabel,
        string Rarity,
        string Source,
        long Price,
        string Currency,
        string StatBonusEn,
        string StatBonusDe,
        bool Recommended,
        bool BlackMarketOnly,
        double DropChancePct,
        int DiscountPct,
        string? PetFamily,
        int? PetLevel,
        int? CollectionCurrent,
        int? CollectionMax,
        string BaseRecommendation,
        string ReasonEn,
        string ReasonDe,
        string IconUrl);

    private static List<CatalogSeed> CreateAuthenticSeeds() => new()
    {
        // ==================== WINGS (Authentic PlayNC Icon_WingB_*.png) ====================
        new(
            Id: "wing-abyssal-waves",
            Name: "Abyssal Waves Wings",
            Kind: "wing",
            CategoryLabel: "Heroic Wings",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 14_500_000,
            Currency: "Kinah",
            StatBonusEn: "Flight Speed +22 · Attack +58 · Critical Hit +42 · Max HP +380",
            StatBonusDe: "Fluggeschwindigkeit +22 · Angriff +58 · Kritischer Treffer +42 · Max HP +380",
            Recommended: true,
            BlackMarketOnly: false,
            DropChancePct: 1.2,
            DiscountPct: 20,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended: Authentic Heroic endgame wings with top flight speed and combat stats; great value when discounted on Shugo Black Market.",
            ReasonDe: "Empfohlen: Authentische Heroic-Endgame-Flügel mit starker Fluggeschwindigkeit und Kampfwerten; starker Kinah-Wert im Shugo-Schwarzmarkt.",
            IconUrl: $"{Cdn}Icon_WingB_021.png"),

        new(
            Id: "wing-lumiel-radiance",
            Name: "Wings of Lumiel's Radiance",
            Kind: "wing",
            CategoryLabel: "Heroic Wings",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 16_000_000,
            Currency: "Kinah",
            StatBonusEn: "Flight Speed +20 · Boss Damage +3.5% · Max HP +450",
            StatBonusDe: "Fluggeschwindigkeit +20 · Boss-Schaden +3,5% · Max HP +450",
            Recommended: true,
            BlackMarketOnly: true,
            DropChancePct: 0.85,
            DiscountPct: 30,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended (Black Market only): Rare 0.85% roll with permanent Boss Damage & Wing Collection milestone progress.",
            ReasonDe: "Empfohlen (Nur Schwarzmarkt): Seltener 0,85%-Roll mit permanentem Boss-Schaden und Flügel-Sammlungsfortschritt.",
            IconUrl: $"{Cdn}Icon_WingB_025.png"),

        new(
            Id: "wing-reshanta-vanguard",
            Name: "Reshanta Vanguard Wings",
            Kind: "wing",
            CategoryLabel: "Unique Wings",
            Rarity: "Unique",
            Source: "Black Market",
            Price: 9_800_000,
            Currency: "Kinah",
            StatBonusEn: "Flight Speed +18 · PvP Damage Boost +3% · Accuracy +140",
            StatBonusDe: "Fluggeschwindigkeit +18 · PvP-Schadensverstärkung +3% · Präzision +140",
            Recommended: true,
            BlackMarketOnly: false,
            DropChancePct: 2.4,
            DiscountPct: 30,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Buy",
            ReasonEn: "Recommended for Abyss PvP: Efficient Kinah purchase for aerial Reshanta skirmishes and Wing Codex stats.",
            ReasonDe: "Empfohlen für Abyss-PvP: Effizienter Kinah-Kauf für Luftkämpfe in Reshanta und Flügel-Kodex-Boni.",
            IconUrl: $"{Cdn}Icon_WingB_010.png"),

        new(
            Id: "wing-vermilion-crest",
            Name: "Vermilion Crest Wings",
            Kind: "wing",
            CategoryLabel: "Unique Wings",
            Rarity: "Unique",
            Source: "Black Market",
            Price: 11_200_000,
            Currency: "Kinah",
            StatBonusEn: "Flight Speed +17 · Critical Hit +30 · Max HP +260",
            StatBonusDe: "Fluggeschwindigkeit +17 · Kritischer Treffer +30 · Max HP +260",
            Recommended: false,
            BlackMarketOnly: true,
            DropChancePct: 1.8,
            DiscountPct: 0,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Optional",
            ReasonEn: "Black Market exclusive cosmetic/collection wings — worth grabbing at -30% or -50% discount for collection stats.",
            ReasonDe: "Schwarzmarkt-exklusive Sammlungsflügel — lohnt sich vor allem bei -30% oder -50% Rabatt für Sammlungs-Stats.",
            IconUrl: $"{Cdn}Icon_WingB_020.png"),

        new(
            Id: "wing-ascension-daeva",
            Name: "Ascension Daeva Wings",
            Kind: "wing",
            CategoryLabel: "Unique Wings",
            Rarity: "Unique",
            Source: "Daeva Pass",
            Price: 1_500,
            Currency: "Quna",
            StatBonusEn: "Flight Speed +16 · Attack +24 · Flight Time +15s",
            StatBonusDe: "Fluggeschwindigkeit +16 · Angriff +24 · Flugzeit +15s",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 0,
            DiscountPct: 0,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Optional",
            ReasonEn: "Included in Daeva Pass progression — unlock via seasonal pass milestones instead of direct shop purchase.",
            ReasonDe: "Im Daeva-Pass-Fortschritt enthalten — über Saison-Meilensteine freischalten statt separat zu kaufen.",
            IconUrl: $"{Cdn}Icon_WingB_015.png"),

        new(
            Id: "wing-azure-feather",
            Name: "Azure Feather Wings",
            Kind: "wing",
            CategoryLabel: "Cosmetic Wings",
            Rarity: "Special",
            Source: "Style Shop",
            Price: 2_200,
            Currency: "Quna",
            StatBonusEn: "Wardrobe Appearance (No direct combat upgrade)",
            StatBonusDe: "Garderoben-Aussehen (Kein direktes Kampf-Upgrade)",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 0,
            DiscountPct: 0,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Skip",
            ReasonEn: "Skip for power progression: Purely cosmetic Quna purchase with no combat stat upgrade.",
            ReasonDe: "Für Kampfkraft überspringen: Rein kosmetischer Quna-Kauf ohne direktes Stat-Upgrade.",
            IconUrl: $"{Cdn}Icon_WingB_005.png"),

        // ==================== PETS (Authentic Aion 2 Shugo Black Market Families: Cogni / Fera / Aether) ====================
        new(
            Id: "pet-moon",
            Name: "Moon",
            Kind: "pet",
            CategoryLabel: "Pet (Aether)",
            Rarity: "Unique",
            Source: "PlayNC Profile",
            Price: 0,
            Currency: "Kinah",
            StatBonusEn: "Auto-Loot · Aether Family Collection · Movement & Utility Companion",
            StatBonusDe: "Auto-Loot · Aether-Familien-Sammlung · Bewegungs- & Utility-Begleiter",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 0,
            DiscountPct: 0,
            PetFamily: "Aether", PetLevel: 1, CollectionCurrent: 15, CollectionMax: 25,
            BaseRecommendation: "Optional",
            ReasonEn: "Auto-syncs as Owned when equipped on your PlayNC character profile (PetWing).",
            ReasonDe: "Wird automatisch als Besessen synchronisiert, sobald im PlayNC-Charakterprofil (PetWing) ausgerüstet.",
            IconUrl: $"{Cdn}UT_Vehicle_Portrait_Pajama_01.png"),

        new(
            Id: "pet-ashen-lupine",
            Name: "Pet: Ashen Lupine",
            Kind: "pet",
            CategoryLabel: "Pet (Fera)",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 4_800_000,
            Currency: "Kinah",
            StatBonusEn: "Fera Family LV 1 (20/25) · +Attack Power & Critical Hit Collection Tier",
            StatBonusDe: "Fera-Familie LV 1 (20/25) · +Angriffskraft & Kritischer Treffer Sammlungsstufe",
            Recommended: true,
            BlackMarketOnly: true,
            DropChancePct: 1.5,
            DiscountPct: 50,
            PetFamily: "Fera", PetLevel: 1, CollectionCurrent: 20, CollectionMax: 25,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended (Black Market only): Only 5 points away from Fera LV 2 milestone (20/25)! High-value 1.5% Shugo Black Market exclusive.",
            ReasonDe: "Empfohlen (Nur Schwarzmarkt): Nur noch 5 Punkte bis Fera LV 2 (20/25)! Hochwertiger 1,5% Shugo-Schwarzmarkt-Exklusivfund.",
            IconUrl: $"{Cdn}UT_Vehicle_Portrait_Dog_01.png"),

        new(
            Id: "pet-venomous-arachna",
            Name: "Pet: Venomous Arachna",
            Kind: "pet",
            CategoryLabel: "Pet (Fera)",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 6_200_000,
            Currency: "Kinah",
            StatBonusEn: "Fera Family LV 2 (50/75) · +Boss Damage & Critical Damage Collection Tier",
            StatBonusDe: "Fera-Familie LV 2 (50/75) · +Boss-Schaden & Kritischer Schaden Sammlungsstufe",
            Recommended: true,
            BlackMarketOnly: true,
            DropChancePct: 1.5,
            DiscountPct: 50,
            PetFamily: "Fera", PetLevel: 2, CollectionCurrent: 50, CollectionMax: 75,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended (Black Market only): Strong Fera LV 2 progress (50/75) with 1.5% roll chance — always prioritize at -50% discount.",
            ReasonDe: "Empfohlen (Nur Schwarzmarkt): Starker Fera LV 2 Fortschritt (50/75) bei 1,5% Chance — bei -50% Rabatt immer priorisieren.",
            IconUrl: $"{Cdn}UT_Vehicle_Portrait_Spider_01.png"),

        new(
            Id: "pet-kuru-overseer",
            Name: "Pet: Kuru Overseer",
            Kind: "pet",
            CategoryLabel: "Pet (Cogni)",
            Rarity: "Unique",
            Source: "Black Market",
            Price: 4_500_000,
            Currency: "Kinah",
            StatBonusEn: "Cogni Family LV 2 (12/75) · +Accuracy & Skill Cooldown Collection Tier",
            StatBonusDe: "Cogni-Familie LV 2 (12/75) · +Präzision & Abklingzeit Sammlungsstufe",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 1.5,
            DiscountPct: 20,
            PetFamily: "Cogni", PetLevel: 2, CollectionCurrent: 12, CollectionMax: 75,
            BaseRecommendation: "Buy",
            ReasonEn: "Useful Cogni LV 2 progression (12/75) at 1.5% Black Market rate — good buy if discounted or pushing Cogni collection.",
            ReasonDe: "Sinnvoller Cogni LV 2 Fortschritt (12/75) bei 1,5% Schwarzmarkt-Chance — guter Kauf bei Rabatt oder für Cogni-Sammlung.",
            IconUrl: $"{Cdn}UT_Vehicle_Portrait_Kuru_01.png"),

        new(
            Id: "pet-starlight-feline",
            Name: "Pet: Starlight Feline",
            Kind: "pet",
            CategoryLabel: "Pet (Cogni)",
            Rarity: "Unique",
            Source: "Black Market",
            Price: 3_600_000,
            Currency: "Kinah",
            StatBonusEn: "Cogni Family LV 1 (8/25) · +Magic Accuracy & MP Recovery Collection",
            StatBonusDe: "Cogni-Familie LV 1 (8/25) · +Magiepräzision & MP-Regeneration Sammlung",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 2.1,
            DiscountPct: 30,
            PetFamily: "Cogni", PetLevel: 1, CollectionCurrent: 8, CollectionMax: 25,
            BaseRecommendation: "Optional",
            ReasonEn: "Optional Cogni collection filler (8/25) — buy only when discounted by 30–50% in Kinah.",
            ReasonDe: "Optionaler Cogni-Sammlungs-Baustein (8/25) — nur bei 30–50% Kinah-Rabatt mitnehmen.",
            IconUrl: $"{Cdn}UT_Vehicle_Portrait_Cat_01.png"),

        new(
            Id: "pet-lunar-hare",
            Name: "Pet: Lunar Hare",
            Kind: "pet",
            CategoryLabel: "Pet (Aether)",
            Rarity: "Unique",
            Source: "Style Shop",
            Price: 1_400,
            Currency: "Quna",
            StatBonusEn: "Aether Family LV 1 (5/25) · Gathering & Movement Speed Utility",
            StatBonusDe: "Aether-Familie LV 1 (5/25) · Sammel- & Bewegungsgeschwindigkeit",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 0,
            DiscountPct: 0,
            PetFamily: "Aether", PetLevel: 1, CollectionCurrent: 5, CollectionMax: 25,
            BaseRecommendation: "Skip",
            ReasonEn: "Skip for Kinah efficiency: Quna Style Shop pet with low combat impact compared to Fera Black Market pets.",
            ReasonDe: "Überspringen für Kinah-Effizienz: Quna-Style-Shop-Pet mit geringem Kampfeinfluss gegenüber Fera-Schwarzmarkt-Pets.",
            IconUrl: $"{Cdn}UT_Vehicle_Portrait_Rabbit_01.png"),

        new(
            Id: "pet-slumber-spirit",
            Name: "Pet: Slumber Spirit",
            Kind: "pet",
            CategoryLabel: "Pet (Aether)",
            Rarity: "Special",
            Source: "Daeva Pass",
            Price: 1_200,
            Currency: "Quna",
            StatBonusEn: "Aether Family LV 1 (10/25) · Auto-Loot & Inventory Utility",
            StatBonusDe: "Aether-Familie LV 1 (10/25) · Auto-Loot & Inventar-Komfort",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 0,
            DiscountPct: 0,
            PetFamily: "Aether", PetLevel: 1, CollectionCurrent: 10, CollectionMax: 25,
            BaseRecommendation: "Optional",
            ReasonEn: "Earnable via Daeva Pass track — solid Aether family collection progress without spending extra Kinah.",
            ReasonDe: "Über den Daeva Pass erspielbar — solider Aether-Sammlungsfortschritt ohne zusätzliche Kinah-Kosten.",
            IconUrl: $"{Cdn}UT_Vehicle_Portrait_Pajama_02.png"),

        // ==================== SKINS (Authentic Aion 2 Shugo Black Market & Style Shop) ====================
        new(
            Id: "skin-judicator-of-truth",
            Name: "Judicator of Truth",
            Kind: "skin",
            CategoryLabel: "Costume Skin",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 12_500_000,
            Currency: "Kinah",
            StatBonusEn: "Wardrobe Collection +Attack Power & +Critical Hit (Heroic Set)",
            StatBonusDe: "Garderoben-Sammlung +Angriffskraft & +Kritischer Treffer (Heroic-Set)",
            Recommended: true,
            BlackMarketOnly: true,
            DropChancePct: 2.3,
            DiscountPct: 30,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended (2.3% Black Market): High-tier Heroic wardrobe skin unlocking account-wide offensive collection stats.",
            ReasonDe: "Empfohlen (2,3% Schwarzmarkt): Hochwertiger Heroic-Garderoben-Skin für accountweite offensive Sammlungs-Stats.",
            IconUrl: $"{Cdn}Icon_Equip_AR_L_Zikel_01_Torso.png"),

        new(
            Id: "skin-journey-progress",
            Name: "Journey Progress",
            Kind: "skin",
            CategoryLabel: "Costume Skin",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 15_000_000,
            Currency: "Kinah",
            StatBonusEn: "Wardrobe Collection +Damage Boost & +Max HP (Ultra-Rare 0.45% Roll)",
            StatBonusDe: "Garderoben-Sammlung +Schadensverstärkung & +Max HP (Sehr seltener 0,45%-Roll)",
            Recommended: true,
            BlackMarketOnly: true,
            DropChancePct: 0.45,
            DiscountPct: 50,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended (0.45% Black Market only): Ultra-rare Shugo Black Market appearance — grab immediately whenever it rolls!",
            ReasonDe: "Empfohlen (0,45% Nur Schwarzmarkt): Extrem seltener Shugo-Schwarzmarkt-Roll — bei Erscheinen sofort sichern!",
            IconUrl: $"{Cdn}Icon_GM_0079_T06_Torso.png"),

        new(
            Id: "skin-eclipse-form-weapon",
            Name: "Eclipse Form (Weapon Skin)",
            Kind: "skin",
            CategoryLabel: "Weapon Skin",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 10_800_000,
            Currency: "Kinah",
            StatBonusEn: "Weapon Wardrobe Collection +Attack Power & +Accuracy (4.8% Roll)",
            StatBonusDe: "Waffen-Garderobe +Angriffskraft & +Präzision (4,8%-Roll)",
            Recommended: true,
            BlackMarketOnly: true,
            DropChancePct: 4.8,
            DiscountPct: 30,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Buy",
            ReasonEn: "Recommended (4.8% Black Market): Iconic Lunar/Eclipse weapon appearance with permanent Weapon Wardrobe collection bonus.",
            ReasonDe: "Empfohlen (4,8% Schwarzmarkt): Beliebter Eclipse-Waffen-Skin mit permanentem Waffen-Garderoben-Sammlungsbonus.",
            IconUrl: $"{Cdn}Icon_WP_GS_Moon_01.png"),

        new(
            Id: "skin-unwavering-will",
            Name: "Unwavering Will",
            Kind: "skin",
            CategoryLabel: "Costume Skin",
            Rarity: "Unique",
            Source: "Black Market",
            Price: 5_200_000,
            Currency: "Kinah",
            StatBonusEn: "Wardrobe Collection +Defense & +Max HP (14% Black Market Roll)",
            StatBonusDe: "Garderoben-Sammlung +Verteidigung & +Max HP (14% Schwarzmarkt-Roll)",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 14.0,
            DiscountPct: 20,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Optional",
            ReasonEn: "Common 14% Black Market roll — wait for a -50% discount before picking up for wardrobe completion.",
            ReasonDe: "Häufiger 14%-Schwarzmarkt-Roll — am besten auf -50% Rabatt warten, bevor du den Garderoben-Eintrag kaufst.",
            IconUrl: $"{Cdn}Icon_Equip_AR_L_Zikel_01_Pants.png"),

        new(
            Id: "skin-eclipse-orb",
            Name: "Eclipse Form: Orb (Weapon Skin)",
            Kind: "skin",
            CategoryLabel: "Weapon Skin",
            Rarity: "Unique",
            Source: "Black Market",
            Price: 7_400_000,
            Currency: "Kinah",
            StatBonusEn: "Weapon Wardrobe Collection +Magic Attack & +Crit Spell",
            StatBonusDe: "Waffen-Garderobe +Magieangriff & +Magiekrit",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 4.8,
            DiscountPct: 20,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Optional",
            ReasonEn: "Solid magic-class weapon skin from the Eclipse Form collection — buy on discount for Weapon Codex progress.",
            ReasonDe: "Solider Magier-Waffen-Skin aus der Eclipse-Form-Kollektion — bei Rabatt für den Waffen-Kodex lohnenswert.",
            IconUrl: $"{Cdn}Icon_WP_OR_Moon_01.png"),

        new(
            Id: "skin-shugo-festival-parade",
            Name: "Shugo Festival Parade Outfit",
            Kind: "skin",
            CategoryLabel: "Costume Skin",
            Rarity: "Rare",
            Source: "Style Shop",
            Price: 2_200,
            Currency: "Quna",
            StatBonusEn: "Cosmetic Event Outfit (Earnable via Shugo Festival Coins)",
            StatBonusDe: "Kosmetisches Event-Outfit (Über Shugo-Festival-Münzen erspielbar)",
            Recommended: false,
            BlackMarketOnly: false,
            DropChancePct: 0,
            DiscountPct: 0,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Skip",
            ReasonEn: "Skip in Style Shop: Save Quna and earn via hourly Shugo Festival event coins instead.",
            ReasonDe: "Im Style Shop überspringen: Spare Quna und erspiele es stattdessen über stündliche Shugo-Festival-Münzen.",
            IconUrl: $"{Cdn}Icon_GM_0071_T06_Torso.png"),

        // ==================== THEOSTONES (Special Black Market Tab — Verified PlayNC Godstone Icons) ====================
        new(
            Id: "theo-nua-scheme",
            Name: "Theostone: Nua's Scheme",
            Kind: "theostone",
            CategoryLabel: "Heroic Theostone",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 18_000_000,
            Currency: "Kinah",
            StatBonusEn: "Weapon Proc: Triggers high burst elemental damage + debuff pressure on hit",
            StatBonusDe: "Waffen-Proc: Löst starken Elementar-Burst-Schaden + Debuff-Druck bei Treffern aus",
            Recommended: true,
            BlackMarketOnly: false,
            DropChancePct: 3.2,
            DiscountPct: 30,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended: Top-tier Heroic weapon Theostone contributing 7–11% total DPS in Sanctuary & Transcendence.",
            ReasonDe: "Empfohlen: Top-Tier Heroic-Waffen-Theostone mit 7–11% Gesamtschaden-Anteil in Sanctuary & Transcendence.",
            IconUrl: $"{Cdn}Icon_Item_Usable_Godstone_WP_r_006.png"),

        new(
            Id: "theo-aulos-wrath",
            Name: "Theostone: Aulos's Wrath",
            Kind: "theostone",
            CategoryLabel: "Heroic Theostone",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 15_500_000,
            Currency: "Kinah",
            StatBonusEn: "Weapon Proc: Inflicts lightning burst damage on attack (5.9% Black Market Roll)",
            StatBonusDe: "Waffen-Proc: Verursacht Blitz-Burst-Schaden bei Angriffen (5,9% Schwarzmarkt-Roll)",
            Recommended: true,
            BlackMarketOnly: false,
            DropChancePct: 5.9,
            DiscountPct: 50,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Must Buy",
            ReasonEn: "Recommended (5.9% Black Market): Reliable single-target PvE & PvP proc Theostone — instant buy at -30%/-50%.",
            ReasonDe: "Empfohlen (5,9% Schwarzmarkt): Zuverlässiger Single-Target-Proc für PvE & PvP — Sofortkauf bei -30%/-50%.",
            IconUrl: $"{Cdn}Icon_Item_Usable_Godstone_WP_r_001.png"),

        new(
            Id: "theo-ulgorn-flame",
            Name: "Theostone: Ulgorn's Flame",
            Kind: "theostone",
            CategoryLabel: "Heroic Theostone",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 15_500_000,
            Currency: "Kinah",
            StatBonusEn: "Weapon Proc: Unleashes searing fire damage over time on hit (5.9% Roll)",
            StatBonusDe: "Waffen-Proc: Entfesselt brennenden Feuerschaden bei Treffern (5,9%-Roll)",
            Recommended: true,
            BlackMarketOnly: false,
            DropChancePct: 5.9,
            DiscountPct: 30,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Buy",
            ReasonEn: "Recommended (5.9% Black Market): Strong sustained boss DPS proc for fast-hitting melee & ranged classes.",
            ReasonDe: "Empfohlen (5,9% Schwarzmarkt): Starker konstanter Boss-DPS-Proc für schnell schlagende Nah- & Fernkämpfer.",
            IconUrl: $"{Cdn}Icon_Item_Usable_Godstone_WP_r_002.png"),

        new(
            Id: "theo-bolvig-shadow",
            Name: "Theostone: Bolvig's Shadow",
            Kind: "theostone",
            CategoryLabel: "Heroic Theostone",
            Rarity: "Heroic",
            Source: "Black Market",
            Price: 14_800_000,
            Currency: "Kinah",
            StatBonusEn: "Weapon Proc: Deals shadow burst damage & disrupts target defenses (5.5% Roll)",
            StatBonusDe: "Waffen-Proc: Verursacht Schattenschaden & schwächt gegnerische Defensive (5,5%-Roll)",
            Recommended: true,
            BlackMarketOnly: false,
            DropChancePct: 5.5,
            DiscountPct: 20,
            PetFamily: null, PetLevel: null, CollectionCurrent: null, CollectionMax: null,
            BaseRecommendation: "Buy",
            ReasonEn: "Recommended (5.5% Black Market): Great PvP/Abyss & boss utility Theostone with strong burst proc scaling.",
            ReasonDe: "Empfohlen (5,5% Schwarzmarkt): Starkes PvP/Abyss- & Boss-Theostone mit hoher Burst-Skalierung.",
            IconUrl: $"{Cdn}Icon_Item_Usable_Godstone_WP_r_003.png")
    };
}

}
