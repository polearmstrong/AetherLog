using System.Globalization;
using System.Text.Json;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Models
{
    /// <summary>
    /// Enriched account-character DTO persisted in data/account-roster.json and exposed to
    /// the Multi-Character Account Checklist Matrix with currencies, location, Odyle Energy,
    /// checklist counters, and last-seen metadata while remaining 100% backward-compatible
    /// with AccountCharacterEntry.
    /// </summary>
    public sealed class AccountCharacterDto : AccountCharacterEntry
    {
        public string LastZone { get; set; } = "";
        public string Location { get; set; } = "";
        public long Kina { get; set; }
        public long BoundKina { get; set; }
        public long AbyssPoints { get; set; }
        public int OdyleEnergy { get; set; }
        public int OdyleBonus { get; set; }
        public int OdyleCap { get; set; } = 840;
        public string OdyleUpdatedUtc { get; set; } = "";
        public string KinaSource { get; set; } = "";
        public string AbyssPointsSource { get; set; } = "";
        public string LocationSource { get; set; } = "";
        public Dictionary<string, int> ChecklistCounters { get; set; } = new();
    }

    public sealed class UpdateRosterCharacterResourcesRequest
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? LastZone { get; set; }
        public string? Location { get; set; }
        public long? Kina { get; set; }
        public long? BoundKina { get; set; }
        public long? AbyssPoints { get; set; }
        public int? OdyleEnergy { get; set; }
        public int? OdyleBonus { get; set; }
        public string? OdyleUpdatedUtc { get; set; }
    }
}

namespace Aion2Companion.Server.Services
{
    /// <summary>
    /// Manages ALL detected and linked own-account Aion 2 characters in data/account-roster.json,
    /// keeping Armory pins, Checklists, and multi-character account resources/telemetry automatically
    /// synchronized across mains and alts.
    /// </summary>
    public sealed class AccountRosterService
    {
        private const string FileName = "account-roster.json";
        private const string LegacyRosterFileName = "roster.json";
        private const string PvpFileName = "pvp.json";
        private const string PvpStateFileName = "pvp-state.json";
        private const string MyCharacterFileName = "my-character.json";
        private const string CharacterHistoryFileName = "character-history.json";
        private const string PinnedFileName = "pinned.json";

        private const int DefaultOdyleQuaiCap = 840;
        private const int OdyleRegenPerTick = 15;
        private const long OdyleTickMs = 3L * 3600L * 1000L; // +15 every 3h
        private const long OdyleAnchorOffsetMs = 3600L * 1000L; // 01:00 UTC aligns directly with 07:00 UTC daily reset

        private static readonly HashSet<string> BlockedDemoNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Vaeloria", "Kaelen", "Drakon", "Lyra", "Kratos", "Seraphine", "Vex", "Aurelia",
            "Unknown", "Unknown Opponent", "Enemy", "Main", "You", "Self", "Player", "Target", "Boss", "Dummy"
        };

        private static readonly (string MatrixKey, string TaskId)[] MatrixChecklistLinks =
        {
            ("nightmare", "tsk-daily-nightmare"),
            ("fissure", "tsk-weekly-unknown-fissure"),
            ("ascension", "tsk-weekly-ascension"),
            ("shugoKey", "tsk-daily-shugo"),
            ("dimKey", "tsk-daily-dim-key"),
            ("corridorRoot", "tsk-weekly-corridor-root"),
            ("corridorSulfur", "tsk-weekly-corridor-sulfur"),
            ("corridorSiel", "tsk-weekly-corridor-siel"),
            ("corridorHeart", "tsk-weekly-corridor-heart")
        };

        private readonly ConfigStore _store;
        private readonly PlayNcArmoryService _armory;
        private readonly TimerChecklistService _checklists;
        private readonly object _removedLock = new();
        private readonly HashSet<string> _removedKeys = new(StringComparer.OrdinalIgnoreCase);

        public AccountRosterService(
            ConfigStore store,
            PlayNcArmoryService armory,
            TimerChecklistService checklists)
        {
            _store = store;
            _armory = armory;
            _checklists = checklists;

            PurgeDemoAndInvalidEntries();
        }

        public static bool IsDemoOrInvalidCharacter(string? id, string? name)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                var cleanId = id.Trim();
                if (cleanId.StartsWith("demo-", StringComparison.OrdinalIgnoreCase) ||
                    cleanId.StartsWith("sim-", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (string.IsNullOrWhiteSpace(name))
                return true;

            var clean = name.Trim();
            if (clean.Length < 2 || clean.Length > 24)
                return true;

            if (!char.IsLetter(clean[0]))
                return true;

            if (clean.Contains('#') || clean.Contains(' ') || clean.Contains('\t'))
                return true;

            if (BlockedDemoNames.Contains(clean))
                return true;

            return false;
        }

        private static bool MatchesMyCharacter(AccountCharacterDto entry, DetectedCharacterDto? myChar)
        {
            if (entry is null || myChar is null)
                return false;

            var myId = (myChar.Profile?.Id ?? "").Trim();
            var myName = (myChar.Name ?? "").Trim();
            if (!string.IsNullOrEmpty(myId) && string.Equals(entry.Id, myId, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrEmpty(myName) && string.Equals(entry.Name, myName, StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        private static bool IsPollutedNonOwnedEntry(AccountCharacterDto? entry, DetectedCharacterDto? myChar)
        {
            if (entry is null)
                return true;

            var src = (entry.Source ?? "").Trim();
            if (string.IsNullOrEmpty(src))
                return false;

            if (string.Equals(src, "character-history", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(src, "armory-alt", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(src, "pvp-session", StringComparison.OrdinalIgnoreCase))
            {
                return !MatchesMyCharacter(entry, myChar);
            }

            return false;
        }

        private DetectedCharacterDto? TryReadMyCharacter()
        {
            try
            {
                return _store.Read(MyCharacterFileName, () => new DetectedCharacterDto());
            }
            catch
            {
                return null;
            }
        }

        private bool RemoveFromChecklistsByIdOrName(string? id, string? name)
        {
            var removedAny = false;
            try
            {
                var cl = _checklists.GetChecklists();
                var matches = cl.Characters
                    .Where(c => c is not null && (
                        (!string.IsNullOrWhiteSpace(id) && (
                            string.Equals(c.Id, id.Trim(), StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(c.Name, id.Trim(), StringComparison.OrdinalIgnoreCase))) ||
                        (!string.IsNullOrWhiteSpace(name) && (
                            string.Equals(c.Id, name.Trim(), StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(c.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)))))
                    .Select(c => c.Id)
                    .Where(cid => !string.IsNullOrWhiteSpace(cid))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var cid in matches)
                {
                    _checklists.DeleteCharacter(cid);
                    removedAny = true;
                }
            }
            catch { }

            return removedAny;
        }

        public int PurgeDemoAndInvalidEntries()
        {
            int removedCount = 0;
            var removedDemoIds = new List<string>();
            var removedAll = new List<(string Id, string Name)>();
            AccountCharacterDto? promoted = null;
            var myChar = TryReadMyCharacter();

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var bad = list
                    .Where(c => c is null || IsDemoOrInvalidCharacter(c.Id, c.Name) || IsPollutedNonOwnedEntry(c, myChar))
                    .ToList();
                if (bad.Count == 0)
                    return list;

                foreach (var b in bad)
                {
                    if (b is null) continue;
                    var bid = (b.Id ?? "").Trim();
                    var bname = (b.Name ?? "").Trim();
                    removedAll.Add((bid, bname));
                    if (!string.IsNullOrWhiteSpace(bid) && IsDemoOrInvalidCharacter(b.Id, b.Name))
                        removedDemoIds.Add(bid);
                }

                removedCount = list.RemoveAll(c =>
                    c is null || IsDemoOrInvalidCharacter(c.Id, c.Name) || IsPollutedNonOwnedEntry(c, myChar));

                if (list.Count > 0 && !list.Any(c => c.IsActive))
                {
                    var best = list
                        .OrderByDescending(c => !c.Id.StartsWith("pkt-", StringComparison.OrdinalIgnoreCase))
                        .ThenByDescending(c => c.CombatPower)
                        .ThenByDescending(c => c.LastSeenUtc, StringComparer.Ordinal)
                        .First();
                    best.IsActive = true;
                    promoted = best;
                }

                return list;
            });

            foreach (var rid in removedDemoIds)
            {
                try { _armory.UnpinCharacter(rid); } catch { }
            }

            foreach (var (rid, rname) in removedAll)
            {
                // Also remove purged demo/polluted non-owned characters from checklists.json so they never re-hydrate
                RemoveFromChecklistsByIdOrName(rid, rname);
            }

            if (promoted is not null)
            {
                SyncToChecklists(promoted.Id, promoted.Name, promoted.ClassName, promoted.ServerName, setActive: true);
            }

            return removedCount;
        }

        /// <summary>
        /// Backward-compatible roster list typed as List&lt;AccountCharacterEntry&gt; for internal callers.
        /// Each element is an AccountCharacterDto instance.
        /// </summary>
        public List<AccountCharacterEntry> GetRoster()
        {
            return GetRosterDtos().Cast<AccountCharacterEntry>().ToList();
        }

        /// <summary>
        /// Returns all own-account characters as enriched AccountCharacterDto objects with
        /// LastSeenUtc, LastZone, Location, Kina, BoundKina, AbyssPoints, OdyleEnergy (+15/3h),
        /// and synced ChecklistCounters ready for JSON serialization to /api/me/roster and the Checklist Matrix.
        /// Strictly keeps ONLY genuine own-account characters (my-character.json, live self-packet detection,
        /// manual user-added characters, verified account-roster/checklists entries) — NEVER adds inspected
        /// other players from character-history.json, pinned Armory profiles, or pvp-session logs.
        /// </summary>
        public List<AccountCharacterDto> GetRosterDtos()
        {
            var myChar = TryReadMyCharacter();
            var list = _store.Read(FileName, () => new List<AccountCharacterDto>());
            if (list.Any(c => c is null || IsDemoOrInvalidCharacter(c.Id, c.Name) || IsPollutedNonOwnedEntry(c, myChar)))
            {
                PurgeDemoAndInvalidEntries();
                list = _store.Read(FileName, () => new List<AccountCharacterDto>());
            }

            var hydrated = AutoHydrateDiscoveredCharacters(list, myChar);

            var filtered = hydrated
                .Where(c => c is not null && !IsDemoOrInvalidCharacter(c.Id, c.Name) && !IsPollutedNonOwnedEntry(c, myChar))
                .OrderByDescending(c => c.IsActive)
                .ThenByDescending(c => c.CombatPower)
                .ThenByDescending(c => c.LastSeenUtc, StringComparer.Ordinal)
                .ToList();

            EnrichReadOnlyTelemetry(filtered);
            return filtered;
        }

        public AccountCharacterDto? FindKnownCharacter(string name, int serverId = 0)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var clean = name.Trim();
            var list = GetRosterDtos();
            if (serverId > 0)
            {
                var exact = list.FirstOrDefault(c =>
                    string.Equals(c.Name, clean, StringComparison.OrdinalIgnoreCase) &&
                    c.ServerId == serverId);
                if (exact is not null)
                    return exact;
            }

            return list.FirstOrDefault(c => string.Equals(c.Name, clean, StringComparison.OrdinalIgnoreCase));
        }

        public AccountCharacterDto? GetActive()
        {
            var list = GetRosterDtos();
            return list.FirstOrDefault(c => c.IsActive) ?? list.FirstOrDefault();
        }

        public AccountCharacterDto? UpsertCharacter(CharacterDetailDto profile, string source, bool setActive = true)
        {
            if (profile is null || IsDemoOrInvalidCharacter(profile.Id, profile.Name))
                return GetActive();

            AccountCharacterDto saved = null!;
            var now = DateTime.UtcNow.ToString("O");

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var idx = FindIndex(list, profile.Id, profile.Name, profile.ServerId);
                var existing = idx >= 0 ? list[idx] : null;
                bool makeActive = setActive || list.Count == 0 || (existing?.IsActive ?? false);

                if (makeActive)
                {
                    foreach (var c in list)
                        c.IsActive = false;
                }

                var existingZone = FirstNonEmpty(existing?.LastZone, existing?.Location);
                long resolvedAp = existing?.AbyssPoints ?? 0;
                if (profile.AbyssRankPoints > 0 && (resolvedAp <= 0 || profile.AbyssRankPoints > resolvedAp))
                {
                    resolvedAp = profile.AbyssRankPoints;
                }

                var entry = new AccountCharacterDto
                {
                    Id = !string.IsNullOrWhiteSpace(profile.Id)
                        ? profile.Id
                        : (existing?.Id ?? BuildSyntheticId(profile.Name, profile.ServerId)),
                    Name = profile.Name.Trim(),
                    ClassName = !string.IsNullOrWhiteSpace(profile.ClassName) ? profile.ClassName : (existing?.ClassName ?? ""),
                    Level = profile.Level > 0 ? profile.Level : (existing?.Level ?? 0),
                    Faction = !string.IsNullOrWhiteSpace(profile.Faction) ? profile.Faction : (existing?.Faction ?? "Asmodian"),
                    ServerId = profile.ServerId > 0 ? profile.ServerId : (existing?.ServerId ?? 0),
                    ServerName = !string.IsNullOrWhiteSpace(profile.Server) ? profile.Server : (existing?.ServerName ?? ""),
                    Region = !string.IsNullOrWhiteSpace(profile.Region) ? profile.Region : (existing?.Region ?? "eu"),
                    CombatPower = profile.CombatPower > 0 ? profile.CombatPower : (existing?.CombatPower ?? 0),
                    ItemLevel = profile.ItemLevel > 0 ? profile.ItemLevel : (existing?.ItemLevel ?? 0),
                    ProfileImageUrl = !string.IsNullOrWhiteSpace(profile.ProfileImageUrl) ? profile.ProfileImageUrl : (existing?.ProfileImageUrl ?? ""),
                    Source = string.IsNullOrWhiteSpace(source) ? (existing?.Source ?? "manual-armory") : source,
                    IsActive = makeActive,
                    LastSeenUtc = now,
                    LastZone = existingZone,
                    Location = existingZone,
                    Kina = existing?.Kina ?? 0,
                    BoundKina = existing?.BoundKina ?? 0,
                    AbyssPoints = resolvedAp,
                    OdyleEnergy = existing?.OdyleEnergy ?? 0,
                    OdyleBonus = existing?.OdyleBonus ?? 0,
                    OdyleUpdatedUtc = existing?.OdyleUpdatedUtc ?? ""
                };

                if (idx >= 0)
                    list[idx] = entry;
                else
                    list.Add(entry);

                saved = entry;
                return list;
            });

            // Auto-pin in Armory (only real non-demo characters)
            try
            {
                if (!saved.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
                {
                    _armory.PinCharacter(new CharacterSummaryDto
                    {
                        Id = profile.Id,
                        Name = profile.Name,
                        Server = profile.Server,
                        ServerId = profile.ServerId,
                        Region = profile.Region,
                        Faction = profile.Faction,
                        ClassName = profile.ClassName,
                        Level = profile.Level,
                        CombatPower = profile.CombatPower,
                        Legion = profile.Legion,
                        ServerRank = profile.ServerRank,
                        ProfileImageUrl = profile.ProfileImageUrl
                    });
                }
            }
            catch { }

            // Auto-sync into Checklists
            SyncToChecklists(saved.Id, saved.Name, saved.ClassName, saved.ServerName, saved.IsActive);

            return saved;
        }

        public AccountCharacterDto? UpsertFromPacket(
            string name,
            int serverId,
            string serverName,
            string region,
            string className,
            int combatPower)
        {
            if (IsDemoOrInvalidCharacter(null, name))
                return GetActive();

            var cleanName = name.Trim();
            var now = DateTime.UtcNow.ToString("O");
            AccountCharacterDto saved = null!;

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var idx = FindIndex(list, null, cleanName, serverId);
                var existing = idx >= 0 ? list[idx] : null;

                foreach (var c in list)
                    c.IsActive = false;

                var existingZone = FirstNonEmpty(existing?.LastZone, existing?.Location);
                var entry = new AccountCharacterDto
                {
                    Id = existing is not null && !string.IsNullOrWhiteSpace(existing.Id)
                        ? existing.Id
                        : BuildSyntheticId(cleanName, serverId),
                    Name = cleanName,
                    ClassName = !string.IsNullOrWhiteSpace(className) ? className : (existing?.ClassName ?? ""),
                    Level = existing?.Level ?? 0,
                    Faction = existing?.Faction ?? "Asmodian",
                    ServerId = serverId > 0 ? serverId : (existing?.ServerId ?? 0),
                    ServerName = !string.IsNullOrWhiteSpace(serverName) ? serverName : (existing?.ServerName ?? ""),
                    Region = !string.IsNullOrWhiteSpace(region) ? region : (existing?.Region ?? "eu"),
                    CombatPower = combatPower > 0 ? combatPower : (existing?.CombatPower ?? 0),
                    ItemLevel = existing?.ItemLevel ?? 0,
                    ProfileImageUrl = existing?.ProfileImageUrl ?? "",
                    Source = "auto-npcap",
                    IsActive = true,
                    LastSeenUtc = now,
                    LastZone = existingZone,
                    Location = existingZone,
                    Kina = existing?.Kina ?? 0,
                    BoundKina = existing?.BoundKina ?? 0,
                    AbyssPoints = existing?.AbyssPoints ?? 0,
                    OdyleEnergy = existing?.OdyleEnergy ?? 0,
                    OdyleBonus = existing?.OdyleBonus ?? 0,
                    OdyleUpdatedUtc = existing?.OdyleUpdatedUtc ?? ""
                };

                if (idx >= 0)
                    list[idx] = entry;
                else
                    list.Add(entry);

                saved = entry;
                return list;
            });

            SyncToChecklists(saved.Id, saved.Name, saved.ClassName, saved.ServerName, setActive: true);

            return saved;
        }

        /// <summary>
        /// Updates saved currencies, location/lastZone, and Odyle Energy for a character in account-roster.json.
        /// Creates a lightweight entry if a known checklist character is not yet in account-roster.json.
        /// </summary>
        public AccountCharacterDto? UpdateCharacterResources(UpdateRosterCharacterResourcesRequest? request)
        {
            if (request is null)
                return null;

            var key = !string.IsNullOrWhiteSpace(request.Id) ? request.Id : request.Name;
            if (string.IsNullOrWhiteSpace(key))
                return null;

            return UpdateCharacterResources(
                key,
                request.Kina,
                request.BoundKina,
                request.AbyssPoints,
                request.OdyleEnergy,
                request.OdyleBonus,
                request.Location,
                request.LastZone,
                request.OdyleUpdatedUtc);
        }

        public AccountCharacterDto? UpdateCharacterResources(
            string idOrName,
            long? kina = null,
            long? boundKina = null,
            long? abyssPoints = null,
            int? odyleEnergy = null,
            int? odyleBonus = null,
            string? location = null,
            string? lastZone = null,
            string? odyleUpdatedUtc = null)
        {
            if (string.IsNullOrWhiteSpace(idOrName))
                return null;

            var needle = idOrName.Trim();
            AccountCharacterDto? updated = null;
            var now = DateTime.UtcNow.ToString("O");

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var idx = list.FindIndex(c =>
                    string.Equals(c.Id, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Name, needle, StringComparison.OrdinalIgnoreCase));

                AccountCharacterDto item;
                if (idx < 0)
                {
                    // Auto-materialize a lightweight entry if character exists in Checklists or hydrated sources
                    var known = FindKnownCharacterFromSources(needle);
                    if (known is null || IsDemoOrInvalidCharacter(known.Id, known.Name))
                        return list;
                    list.Add(known);
                    item = known;
                }
                else
                {
                    item = list[idx];
                }

                if (kina.HasValue)
                {
                    item.Kina = Math.Max(0, kina.Value);
                    item.KinaSource = "saved";
                }
                if (boundKina.HasValue)
                    item.BoundKina = Math.Max(0, boundKina.Value);
                if (abyssPoints.HasValue)
                {
                    item.AbyssPoints = Math.Max(0, abyssPoints.Value);
                    item.AbyssPointsSource = "saved";
                }
                if (odyleEnergy.HasValue)
                {
                    item.OdyleEnergy = Math.Clamp(odyleEnergy.Value, 0, 2000);
                    item.OdyleUpdatedUtc = !string.IsNullOrWhiteSpace(odyleUpdatedUtc) ? odyleUpdatedUtc.Trim() : now;
                }
                if (odyleBonus.HasValue)
                    item.OdyleBonus = Math.Clamp(odyleBonus.Value, 0, 2000);

                var resolvedZone = location ?? lastZone;
                if (resolvedZone is not null)
                {
                    var cleanZone = resolvedZone.Trim();
                    item.LastZone = cleanZone;
                    item.Location = cleanZone;
                    item.LocationSource = string.IsNullOrWhiteSpace(cleanZone) ? "" : "saved";
                }

                if (!string.IsNullOrWhiteSpace(odyleUpdatedUtc) && !odyleEnergy.HasValue)
                    item.OdyleUpdatedUtc = odyleUpdatedUtc.Trim();

                item.LastSeenUtc = string.IsNullOrWhiteSpace(item.LastSeenUtc) ? now : item.LastSeenUtc;
                updated = item;
                return list;
            });

            // Sync Odyle Energy spend/check back into checklists.json so Dashboard & Matrix stay in lockstep
            if (updated is not null && odyleEnergy.HasValue)
            {
                try
                {
                    var cl = _checklists.GetChecklists();
                    var clChar = cl.Characters.FirstOrDefault(c =>
                        string.Equals(c.Id, updated.Id, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(c.Name, updated.Name, StringComparison.OrdinalIgnoreCase));
                    if (clChar is not null)
                    {
                        var spentBelowCap = odyleEnergy.Value < DefaultOdyleQuaiCap ? 1 : 0;
                        _checklists.ToggleProgress(new ToggleChecklistRequest
                        {
                            CharacterId = clChar.Id,
                            TaskId = "tsk-daily-odyle",
                            SetCount = spentBelowCap
                        });
                    }
                }
                catch { }
            }

            return updated;
        }

        public AccountCharacterDto? RecordZoneObserved(string idOrName, string zone)
        {
            if (string.IsNullOrWhiteSpace(idOrName) || string.IsNullOrWhiteSpace(zone))
                return null;

            return UpdateCharacterResources(idOrName, location: zone.Trim(), lastZone: zone.Trim());
        }

        public AccountCharacterDto? AddManualCharacter(
            string name,
            string className,
            string serverName,
            string region = "eu",
            int level = 0,
            string? location = null)
        {
            if (IsDemoOrInvalidCharacter(null, name))
                return null;

            var cleanName = name.Trim();
            var cleanClass = string.IsNullOrWhiteSpace(className) ? "Gladiator" : className.Trim();
            var cleanServer = string.IsNullOrWhiteSpace(serverName) ? "Lumiel" : serverName.Trim();
            var cleanRegion = string.IsNullOrWhiteSpace(region) ? "eu" : region.Trim().ToLowerInvariant();
            var cleanZone = (location ?? "").Trim();
            var now = DateTime.UtcNow.ToString("O");
            AccountCharacterDto saved = null!;

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var idx = FindIndex(list, null, cleanName, 0);
                var existing = idx >= 0 ? list[idx] : null;
                var makeActive = list.Count == 0 || (existing?.IsActive ?? false);

                var entry = new AccountCharacterDto
                {
                    Id = existing?.Id ?? BuildSyntheticId(cleanName, 0),
                    Name = cleanName,
                    ClassName = cleanClass,
                    Level = level > 0 ? level : (existing?.Level ?? 0),
                    Faction = existing?.Faction ?? "Asmodian",
                    ServerId = existing?.ServerId ?? 0,
                    ServerName = cleanServer,
                    Region = cleanRegion,
                    CombatPower = existing?.CombatPower ?? 0,
                    ItemLevel = existing?.ItemLevel ?? 0,
                    ProfileImageUrl = existing?.ProfileImageUrl ?? "",
                    Source = existing?.Source ?? "manual-checklist",
                    IsActive = makeActive,
                    LastSeenUtc = now,
                    LastZone = !string.IsNullOrWhiteSpace(cleanZone) ? cleanZone : FirstNonEmpty(existing?.LastZone, existing?.Location),
                    Location = !string.IsNullOrWhiteSpace(cleanZone) ? cleanZone : FirstNonEmpty(existing?.Location, existing?.LastZone),
                    Kina = existing?.Kina ?? 0,
                    BoundKina = existing?.BoundKina ?? 0,
                    AbyssPoints = existing?.AbyssPoints ?? 0,
                    OdyleEnergy = existing?.OdyleEnergy ?? 0,
                    OdyleBonus = existing?.OdyleBonus ?? 0,
                    OdyleUpdatedUtc = existing?.OdyleUpdatedUtc ?? ""
                };

                if (idx >= 0)
                    list[idx] = entry;
                else
                    list.Add(entry);

                saved = entry;
                return list;
            });

            SyncToChecklists(saved.Id, saved.Name, saved.ClassName, saved.ServerName, setActive: saved.IsActive);
            return saved;
        }

        public object GetAccountTotals()
        {
            var chars = GetRosterDtos();
            return new
            {
                characterCount = chars.Count,
                totalKina = chars.Sum(c => Math.Max(0, c.Kina)),
                totalBoundKina = chars.Sum(c => Math.Max(0, c.BoundKina)),
                totalAbyssPoints = chars.Sum(c => Math.Max(0, c.AbyssPoints)),
                totalOdyleEnergy = chars.Sum(c => Math.Max(0, c.OdyleEnergy)),
                characters = chars
            };
        }

        public bool RemoveCharacter(string idOrName)
        {
            if (string.IsNullOrWhiteSpace(idOrName))
                return false;

            var needle = idOrName.Trim();
            var removed = false;
            string? removedId = null;
            string? removedName = null;
            AccountCharacterDto? promotedActive = null;

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var idx = list.FindIndex(c =>
                    string.Equals(c.Id, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Name, needle, StringComparison.OrdinalIgnoreCase));

                if (idx >= 0)
                {
                    var wasActive = list[idx].IsActive;
                    removedId = list[idx].Id;
                    removedName = list[idx].Name;
                    list.RemoveAt(idx);
                    removed = true;

                    if ((wasActive || !list.Any(c => c.IsActive)) && list.Count > 0)
                    {
                        var next = list
                            .OrderByDescending(c => !c.Id.StartsWith("pkt-", StringComparison.OrdinalIgnoreCase))
                            .ThenByDescending(c => c.CombatPower)
                            .ThenByDescending(c => c.LastSeenUtc, StringComparer.Ordinal)
                            .First();
                        next.IsActive = true;
                        promotedActive = next;
                    }
                }

                return list;
            });

            // Also remove from checklists.json (even if the character existed only in checklists.json)
            var removedFromChecklists = RemoveFromChecklistsByIdOrName(removedId ?? needle, removedName ?? needle);
            if (removedFromChecklists)
                removed = true;

            if (removed)
            {
                lock (_removedLock)
                {
                    _removedKeys.Add(needle);
                    if (!string.IsNullOrWhiteSpace(removedId)) _removedKeys.Add(removedId);
                    if (!string.IsNullOrWhiteSpace(removedName)) _removedKeys.Add(removedName);
                }
            }

            if (removed && !string.IsNullOrWhiteSpace(removedId))
            {
                try { _armory.UnpinCharacter(removedId); } catch { }
            }

            if (promotedActive is not null)
            {
                SyncToChecklists(promotedActive.Id, promotedActive.Name, promotedActive.ClassName, promotedActive.ServerName, setActive: true);
            }

            return removed;
        }

        public AccountCharacterDto? SetActive(string idOrName)
        {
            if (string.IsNullOrWhiteSpace(idOrName))
                return null;

            var needle = idOrName.Trim();
            AccountCharacterDto? activated = null;

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var idx = list.FindIndex(c =>
                    string.Equals(c.Id, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Name, needle, StringComparison.OrdinalIgnoreCase));

                if (idx < 0)
                    return list;

                for (int i = 0; i < list.Count; i++)
                    list[i].IsActive = (i == idx);

                list[idx].LastSeenUtc = DateTime.UtcNow.ToString("O");
                activated = list[idx];
                return list;
            });

            if (activated is not null)
                SyncToChecklists(activated.Id, activated.Name, activated.ClassName, activated.ServerName, setActive: true);

            return activated;
        }

        private bool IsExplicitlyRemoved(string? id, string? name)
        {
            lock (_removedLock)
            {
                if (!string.IsNullOrWhiteSpace(id) && _removedKeys.Contains(id.Trim())) return true;
                if (!string.IsNullOrWhiteSpace(name) && _removedKeys.Contains(name.Trim())) return true;
                return false;
            }
        }

        private AccountCharacterDto? FindKnownCharacterFromSources(string needle)
        {
            var all = GetRosterDtos();
            var hit = all.FirstOrDefault(c =>
                string.Equals(c.Id, needle, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.Name, needle, StringComparison.OrdinalIgnoreCase));
            if (hit is not null)
                return hit;

            try
            {
                var cl = _checklists.GetChecklists();
                var clCh = cl.Characters.FirstOrDefault(c =>
                    string.Equals(c.Id, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Name, needle, StringComparison.OrdinalIgnoreCase));
                if (clCh is not null && !IsDemoOrInvalidCharacter(clCh.Id, clCh.Name))
                {
                    return new AccountCharacterDto
                    {
                        Id = !string.IsNullOrWhiteSpace(clCh.Id) ? clCh.Id : BuildSyntheticId(clCh.Name, 0),
                        Name = clCh.Name.Trim(),
                        ClassName = string.IsNullOrWhiteSpace(clCh.ClassName) ? "Gladiator" : clCh.ClassName.Trim(),
                        ServerName = clCh.Server ?? "",
                        Region = _store.GetSettings().DefaultRegion ?? "eu",
                        Source = "checklist",
                        LastSeenUtc = DateTime.UtcNow.ToString("O")
                    };
                }
            }
            catch { }

            return null;
        }

        private List<AccountCharacterDto> AutoHydrateDiscoveredCharacters(List<AccountCharacterDto> baseRoster, DetectedCharacterDto? myChar = null)
        {
            myChar ??= TryReadMyCharacter();
            var result = baseRoster
                .Where(c => c is not null && !IsDemoOrInvalidCharacter(c.Id, c.Name) && !IsPollutedNonOwnedEntry(c, myChar))
                .ToList();
            bool addedAny = false;
            var newlyAddedForChecklists = new List<AccountCharacterDto>();

            AccountCharacterDto? MergeOrAdd(AccountCharacterDto candidate, bool allowAdd)
            {
                if (candidate is null || IsDemoOrInvalidCharacter(candidate.Id, candidate.Name))
                    return null;
                if (IsExplicitlyRemoved(candidate.Id, candidate.Name))
                    return null;

                var idx = FindIndex(result, candidate.Id, candidate.Name, candidate.ServerId);
                if (idx >= 0)
                {
                    var cur = result[idx];
                    if (string.IsNullOrWhiteSpace(cur.ClassName) && !string.IsNullOrWhiteSpace(candidate.ClassName))
                        cur.ClassName = candidate.ClassName;
                    if (cur.Level <= 0 && candidate.Level > 0)
                        cur.Level = candidate.Level;
                    if (string.IsNullOrWhiteSpace(cur.Faction) && !string.IsNullOrWhiteSpace(candidate.Faction))
                        cur.Faction = candidate.Faction;
                    if (cur.ServerId <= 0 && candidate.ServerId > 0)
                        cur.ServerId = candidate.ServerId;
                    if (string.IsNullOrWhiteSpace(cur.ServerName) && !string.IsNullOrWhiteSpace(candidate.ServerName))
                        cur.ServerName = candidate.ServerName;
                    if (string.IsNullOrWhiteSpace(cur.Region) && !string.IsNullOrWhiteSpace(candidate.Region))
                        cur.Region = candidate.Region;
                    if (candidate.CombatPower > cur.CombatPower)
                        cur.CombatPower = candidate.CombatPower;
                    if (candidate.ItemLevel > cur.ItemLevel)
                        cur.ItemLevel = candidate.ItemLevel;
                    if (string.IsNullOrWhiteSpace(cur.ProfileImageUrl) && !string.IsNullOrWhiteSpace(candidate.ProfileImageUrl))
                        cur.ProfileImageUrl = candidate.ProfileImageUrl;
                    if (string.IsNullOrWhiteSpace(cur.LastSeenUtc) && !string.IsNullOrWhiteSpace(candidate.LastSeenUtc))
                        cur.LastSeenUtc = candidate.LastSeenUtc;
                    if (cur.Kina <= 0 && candidate.Kina > 0)
                        cur.Kina = candidate.Kina;
                    if (cur.BoundKina <= 0 && candidate.BoundKina > 0)
                        cur.BoundKina = candidate.BoundKina;
                    if (cur.AbyssPoints <= 0 && candidate.AbyssPoints > 0)
                        cur.AbyssPoints = candidate.AbyssPoints;
                    if (cur.OdyleEnergy <= 0 && candidate.OdyleEnergy > 0)
                    {
                        cur.OdyleEnergy = candidate.OdyleEnergy;
                        if (string.IsNullOrWhiteSpace(cur.OdyleUpdatedUtc))
                            cur.OdyleUpdatedUtc = candidate.OdyleUpdatedUtc;
                    }
                    if (string.IsNullOrWhiteSpace(cur.Location) && !string.IsNullOrWhiteSpace(candidate.Location))
                    {
                        cur.Location = candidate.Location;
                        cur.LastZone = candidate.Location;
                    }
                    return cur;
                }

                if (!allowAdd)
                    return null;

                if (string.IsNullOrWhiteSpace(candidate.Id))
                    candidate.Id = BuildSyntheticId(candidate.Name, candidate.ServerId);
                if (result.Count == 0)
                    candidate.IsActive = true;
                result.Add(candidate);
                addedAny = true;
                newlyAddedForChecklists.Add(candidate);
                return candidate;
            }

            // 1. Legacy roster.json (if present alongside account-roster.json — only genuine non-polluted entries)
            try
            {
                var legacyPath = Path.Combine(_store.DataDirectory, LegacyRosterFileName);
                if (File.Exists(legacyPath))
                {
                    var legacyList = _store.Read(LegacyRosterFileName, () => new List<AccountCharacterDto>());
                    foreach (var lc in legacyList)
                    {
                        if (lc is not null)
                            MergeOrAdd(lc, allowAdd: !IsPollutedNonOwnedEntry(lc, myChar));
                    }
                }
            }
            catch { }

            // 2. Active detected character from my-character.json (genuine own-account source)
            try
            {
                if (myChar is not null && !string.IsNullOrWhiteSpace(myChar.Name))
                {
                    var p = myChar.Profile;
                    MergeOrAdd(new AccountCharacterDto
                    {
                        Id = !string.IsNullOrWhiteSpace(p?.Id) ? p.Id : BuildSyntheticId(myChar.Name, myChar.ServerId),
                        Name = myChar.Name.Trim(),
                        ClassName = FirstNonEmpty(p?.ClassName, myChar.ClassName),
                        Level = p?.Level ?? 0,
                        Faction = FirstNonEmpty(p?.Faction, "Asmodian"),
                        ServerId = myChar.ServerId > 0 ? myChar.ServerId : (p?.ServerId ?? 0),
                        ServerName = FirstNonEmpty(myChar.ServerName, p?.Server),
                        Region = FirstNonEmpty(myChar.Region, p?.Region),
                        CombatPower = Math.Max(myChar.CombatPower, p?.CombatPower ?? 0),
                        ItemLevel = p?.ItemLevel ?? 0,
                        ProfileImageUrl = p?.ProfileImageUrl ?? "",
                        Source = FirstNonEmpty(myChar.Source, "auto-npcap"),
                        IsActive = result.Count == 0,
                        LastSeenUtc = FirstNonEmpty(myChar.LastSyncedUtc, myChar.LastDetectedUtc),
                        AbyssPoints = p?.AbyssRankPoints ?? 0
                    }, allowAdd: true);
                }
            }
            catch { }

            // 3. Characters present in checklists.json (user-managed own-account checklist characters)
            try
            {
                var cl = _checklists.GetChecklists();
                var defaultRegion = _store.GetSettings().DefaultRegion ?? "eu";
                foreach (var clCh in cl.Characters)
                {
                    if (clCh is null || IsDemoOrInvalidCharacter(clCh.Id, clCh.Name))
                        continue;
                    MergeOrAdd(new AccountCharacterDto
                    {
                        Id = !string.IsNullOrWhiteSpace(clCh.Id) ? clCh.Id : BuildSyntheticId(clCh.Name, 0),
                        Name = clCh.Name.Trim(),
                        ClassName = string.IsNullOrWhiteSpace(clCh.ClassName) ? "Gladiator" : clCh.ClassName.Trim(),
                        ServerName = clCh.Server ?? "",
                        Region = defaultRegion,
                        Source = "checklist",
                        LastSeenUtc = DateTime.UtcNow.ToString("O")
                    }, allowAdd: true);
                }
            }
            catch { }

            // 4. pvp.json and pvp-state.json — enrich metadata ONLY for characters ALREADY in own roster (allowAdd: false!)
            foreach (var pvpFile in new[] { PvpFileName, PvpStateFileName })
            {
                try
                {
                    var pvpPath = Path.Combine(_store.DataDirectory, pvpFile);
                    if (!File.Exists(pvpPath)) continue;
                    var pvp = _store.Read(pvpFile, () => new PvpExtendedStateDto());
                    if (pvp is null) continue;

                    var seenPvpNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (pvp.ActiveAbyssSession is not null && !string.IsNullOrWhiteSpace(pvp.ActiveAbyssSession.CharacterName))
                    {
                        seenPvpNames.Add(pvp.ActiveAbyssSession.CharacterName.Trim());
                    }
                    foreach (var s in pvp.AbyssSessions ?? Enumerable.Empty<AbyssSessionDetailDto>())
                    {
                        if (!string.IsNullOrWhiteSpace(s?.CharacterName))
                            seenPvpNames.Add(s.CharacterName.Trim());
                    }
                    foreach (var m in pvp.ArenaMatches ?? Enumerable.Empty<ArenaSolitudeMatchDto>())
                    {
                        if (!string.IsNullOrWhiteSpace(m?.CharacterName))
                            seenPvpNames.Add(m.CharacterName.Trim());
                    }

                    foreach (var pname in seenPvpNames)
                    {
                        if (IsDemoOrInvalidCharacter(null, pname)) continue;
                        MergeOrAdd(new AccountCharacterDto
                        {
                            Id = BuildSyntheticId(pname, 0),
                            Name = pname,
                            Region = _store.GetSettings().DefaultRegion ?? "eu",
                            Source = "pvp-session",
                            LastSeenUtc = DateTime.UtcNow.ToString("O")
                        }, allowAdd: false);
                    }
                }
                catch { }
            }

            // 5. character-history.json — enrich metadata ONLY for characters ALREADY in own roster (allowAdd: false!)
            // NEVER add inspected other players or Armory-pinned players into My Account Characters!
            try
            {
                var histPath = Path.Combine(_store.DataDirectory, CharacterHistoryFileName);
                if (File.Exists(histPath))
                {
                    var pinnedByName = new Dictionary<string, CharacterSummaryDto>(StringComparer.OrdinalIgnoreCase);
                    try
                    {
                        var pinnedPath = Path.Combine(_store.DataDirectory, PinnedFileName);
                        if (File.Exists(pinnedPath))
                        {
                            var pinnedList = _store.Read(PinnedFileName, () => new List<CharacterSummaryDto>());
                            foreach (var pin in pinnedList)
                            {
                                if (pin is not null && !string.IsNullOrWhiteSpace(pin.Name) && !IsDemoOrInvalidCharacter(pin.Id, pin.Name))
                                    pinnedByName[pin.Name.Trim()] = pin;
                            }
                        }
                    }
                    catch { }

                    using var doc = JsonDocument.Parse(File.ReadAllText(histPath));
                    if (doc.RootElement.TryGetProperty("characters", out var charsEl) && charsEl.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var prop in charsEl.EnumerateObject())
                        {
                            if (prop.Value.ValueKind != JsonValueKind.Array || prop.Value.GetArrayLength() == 0)
                                continue;

                            int snapshotCount = prop.Value.GetArrayLength();
                            var latest = prop.Value[snapshotCount - 1];
                            var hName = TryGetJsonString(latest, "name");
                            if (string.IsNullOrWhiteSpace(hName) || IsDemoOrInvalidCharacter(null, hName))
                                continue;

                            var hServer = TryGetJsonString(latest, "server");
                            var hServerId = TryGetJsonInt(latest, "serverId");
                            var hRegion = TryGetJsonString(latest, "region");
                            var hClass = TryGetJsonString(latest, "className");
                            var hLevel = TryGetJsonInt(latest, "level");
                            var hCp = TryGetJsonInt(latest, "combatPower");
                            var hIlvl = TryGetJsonInt(latest, "itemLevel");
                            var hImg = TryGetJsonString(latest, "profileImageUrl");
                            var hTs = TryGetJsonString(latest, "timestampUtc");

                            pinnedByName.TryGetValue(hName.Trim(), out var pinMatch);
                            var hFaction = !string.IsNullOrWhiteSpace(pinMatch?.Faction)
                                ? pinMatch.Faction
                                : (hServerId >= 1000 && hServerId < 2000 ? "Elyos" : "Asmodian");

                            // Strictly allowAdd: false — enrich metadata ONLY for own characters already in roster
                            MergeOrAdd(new AccountCharacterDto
                            {
                                Id = !string.IsNullOrWhiteSpace(pinMatch?.Id) ? pinMatch.Id : BuildSyntheticId(hName, hServerId),
                                Name = hName.Trim(),
                                ClassName = FirstNonEmpty(hClass, pinMatch?.ClassName),
                                Level = hLevel > 0 ? hLevel : (pinMatch?.Level ?? 0),
                                Faction = hFaction,
                                ServerId = hServerId > 0 ? hServerId : (pinMatch?.ServerId ?? 0),
                                ServerName = FirstNonEmpty(hServer, pinMatch?.Server),
                                Region = FirstNonEmpty(hRegion, pinMatch?.Region),
                                CombatPower = Math.Max(hCp, pinMatch?.CombatPower ?? 0),
                                ItemLevel = hIlvl,
                                ProfileImageUrl = FirstNonEmpty(hImg, pinMatch?.ProfileImageUrl),
                                Source = "character-history",
                                LastSeenUtc = FirstNonEmpty(hTs, DateTime.UtcNow.ToString("O"))
                            }, allowAdd: false);
                        }
                    }
                }
            }
            catch { }

            if (result.Count > 0 && !result.Any(c => c.IsActive))
            {
                result[0].IsActive = true;
            }

            if (addedAny)
            {
                try
                {
                    _store.Update(FileName, () => new List<AccountCharacterDto>(), existing =>
                    {
                        foreach (var c in result)
                        {
                            var idx = FindIndex(existing, c.Id, c.Name, c.ServerId);
                            if (idx < 0)
                                existing.Add(c);
                        }
                        return existing;
                    });
                }
                catch { }

                foreach (var added in newlyAddedForChecklists)
                {
                    SyncToChecklists(added.Id, added.Name, added.ClassName, added.ServerName, setActive: false);
                }
            }

            return result;
        }

        private void EnrichReadOnlyTelemetry(List<AccountCharacterDto> roster)
        {
            if (roster.Count == 0)
                return;

            var nowUtc = DateTime.UtcNow;
            var nowMs = new DateTimeOffset(nowUtc).ToUnixTimeMilliseconds();

            // 1. Keep LastZone & Location mirrored cleanly and tag saved sources
            foreach (var c in roster)
            {
                var zone = FirstNonEmpty(c.Location, c.LastZone);
                c.LastZone = zone;
                c.Location = zone;
                if (!string.IsNullOrWhiteSpace(zone) && string.IsNullOrWhiteSpace(c.LocationSource))
                    c.LocationSource = "saved";
                if (c.Kina > 0 && string.IsNullOrWhiteSpace(c.KinaSource))
                    c.KinaSource = "saved";
                if (c.AbyssPoints > 0 && string.IsNullOrWhiteSpace(c.AbyssPointsSource))
                    c.AbyssPointsSource = "saved";
                if (c.OdyleCap <= 0)
                    c.OdyleCap = DefaultOdyleQuaiCap;
                c.ChecklistCounters ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            }

            // 2. Non-destructive Abyss Points & profile enrichment from my-character.json
            DetectedCharacterDto? myChar = null;
            try
            {
                myChar = _store.Read(MyCharacterFileName, () => new DetectedCharacterDto());
                if (myChar?.Profile is not null)
                {
                    var match = roster.FirstOrDefault(c =>
                        (!string.IsNullOrWhiteSpace(myChar.Profile.Id) &&
                         string.Equals(c.Id, myChar.Profile.Id, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrWhiteSpace(myChar.Name) &&
                         string.Equals(c.Name, myChar.Name, StringComparison.OrdinalIgnoreCase)));
                    if (match is not null)
                    {
                        long profileAp = myChar.Profile.AbyssRankPoints;
                        if (profileAp <= 0 && myChar.Profile.Stats is { Count: > 0 })
                        {
                            var apStat = myChar.Profile.Stats.FirstOrDefault(s =>
                                s is not null &&
                                ((s.Type?.Contains("Abyss", StringComparison.OrdinalIgnoreCase) ?? false) ||
                                 (s.Name?.Contains("Abyss Point", StringComparison.OrdinalIgnoreCase) ?? false)));
                            if (apStat is not null && apStat.Value > 0)
                                profileAp = Convert.ToInt64(apStat.Value);
                        }

                        if (profileAp > 0 && match.AbyssPoints <= 0)
                        {
                            match.AbyssPoints = profileAp;
                            match.AbyssPointsSource = "armory";
                        }

                        if (string.IsNullOrWhiteSpace(match.ServerName) && !string.IsNullOrWhiteSpace(myChar.ServerName))
                            match.ServerName = myChar.ServerName.Trim();
                        if (string.IsNullOrWhiteSpace(match.Faction) && !string.IsNullOrWhiteSpace(myChar.Profile.Faction))
                            match.Faction = myChar.Profile.Faction.Trim();
                    }
                }
            }
            catch { }

            // 3. Non-destructive Zone / AbyssPoints / Session Loot Kinah enrichment from pvp.json & pvp-state.json
            var pvpSnapshots = LoadPvpTelemetrySnapshots();
            foreach (var c in roster)
            {
                string? detectedZone = null;
                long sessionApSum = 0;
                long sessionLootKinah = 0;

                foreach (var snap in pvpSnapshots)
                {
                    if (c.IsActive && string.IsNullOrWhiteSpace(detectedZone))
                    {
                        detectedZone = FirstNonEmpty(snap.RawCurrentZone, snap.RawLastZone);
                    }

                    var allSessions = new List<AbyssSessionDetailDto>();
                    if (snap.State?.ActiveAbyssSession is not null)
                        allSessions.Add(snap.State.ActiveAbyssSession);
                    if (snap.State?.AbyssSessions is { Count: > 0 })
                        allSessions.AddRange(snap.State.AbyssSessions);

                    var matchingSessions = allSessions
                        .Where(s => s is not null &&
                                    (string.Equals(s.CharacterName, c.Name, StringComparison.OrdinalIgnoreCase) ||
                                     (string.IsNullOrWhiteSpace(s.CharacterName) && c.IsActive)))
                        .OrderByDescending(s => s.Active)
                        .ThenByDescending(s => s.StartedUtc, StringComparer.Ordinal)
                        .ToList();

                    if (string.IsNullOrWhiteSpace(detectedZone))
                    {
                        detectedZone = matchingSessions
                            .Select(s => s.Zone)
                            .FirstOrDefault(z => !string.IsNullOrWhiteSpace(z));
                    }

                    foreach (var s in matchingSessions)
                    {
                        if (s.AbyssPointsGained > 0)
                            sessionApSum += s.AbyssPointsGained;
                        if (s.TotalLootKinah > 0)
                            sessionLootKinah += s.TotalLootKinah;
                        else if (s.LootItems is { Count: > 0 })
                            sessionLootKinah += s.LootItems.Sum(li => Math.Max(0, li.EstimatedKinah) * Math.Max(1, li.Quantity));
                    }

                    if (c.IsActive && sessionLootKinah <= 0 && snap.State?.LootLog is { Count: > 0 })
                    {
                        sessionLootKinah = snap.State.LootLog.Sum(li => Math.Max(0, li.EstimatedKinah) * Math.Max(1, li.Quantity));
                    }

                    if (string.IsNullOrWhiteSpace(detectedZone) && snap.State?.ArenaMatches is { Count: > 0 })
                    {
                        var recentArena = snap.State.ArenaMatches
                            .Where(m => m is not null && string.Equals(m.CharacterName, c.Name, StringComparison.OrdinalIgnoreCase))
                            .OrderByDescending(m => m.TimestampUtc, StringComparer.Ordinal)
                            .FirstOrDefault();
                        if (recentArena is not null)
                            detectedZone = "Arena of Solitude";
                    }
                }

                if (string.IsNullOrWhiteSpace(c.Location) && !string.IsNullOrWhiteSpace(detectedZone))
                {
                    c.LastZone = detectedZone.Trim();
                    c.Location = detectedZone.Trim();
                    c.LocationSource = "pvp-session";
                }
                else if (string.IsNullOrWhiteSpace(c.Location))
                {
                    // Clean server/faction context from my-character.json / roster when no zone packet observed yet
                    var srv = FirstNonEmpty(c.ServerName, c.IsActive ? myChar?.ServerName : null);
                    var fac = FirstNonEmpty(c.Faction, c.IsActive ? myChar?.Profile?.Faction : null);
                    if (!string.IsNullOrWhiteSpace(srv))
                    {
                        var fallbackLoc = !string.IsNullOrWhiteSpace(fac) ? $"{srv} · {fac}" : srv;
                        c.LastZone = fallbackLoc;
                        c.Location = fallbackLoc;
                        c.LocationSource = "server";
                    }
                }

                if (c.AbyssPoints <= 0 && sessionApSum > 0)
                {
                    c.AbyssPoints = sessionApSum;
                    c.AbyssPointsSource = "pvp-session";
                }

                if (c.Kina <= 0 && sessionLootKinah > 0)
                {
                    c.Kina = sessionLootKinah;
                    c.KinaSource = "session-loot";
                }
                else if (c.Kina <= 0)
                {
                    c.KinaSource = "awaiting-packet";
                }
            }

            // 4. Sync Odyle Energy (+15 every 3h) AND Entries / Keys / Abyss Corridors directly with TimerChecklistService
            try
            {
                var cl = _checklists.GetChecklists();
                var progress = cl?.Progress ?? new Dictionary<string, int>();
                var clChars = cl?.Characters ?? new List<ChecklistCharacter>();

                foreach (var c in roster)
                {
                    var cap = c.OdyleCap > 0 ? c.OdyleCap : DefaultOdyleQuaiCap;

                    // Resolve all possible progress prefixes for this character (ID match or ChecklistCharacter name match)
                    var prefixes = new List<string>();
                    if (!string.IsNullOrWhiteSpace(c.Id))
                        prefixes.Add(c.Id);
                    var matchingClChar = clChars.FirstOrDefault(ch =>
                        string.Equals(ch.Id, c.Id, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(ch.Name, c.Name, StringComparison.OrdinalIgnoreCase));
                    if (matchingClChar is not null && !string.IsNullOrWhiteSpace(matchingClChar.Id) &&
                        !prefixes.Contains(matchingClChar.Id, StringComparer.OrdinalIgnoreCase))
                    {
                        prefixes.Add(matchingClChar.Id);
                    }

                    int ReadTaskCount(string taskId)
                    {
                        int best = 0;
                        foreach (var pref in prefixes)
                        {
                            if (progress.TryGetValue($"{pref}:{taskId}", out var val) && val > best)
                                best = val;
                        }
                        return best;
                    }

                    // Sync Entries, Keys & Abyss Corridors counts
                    foreach (var (matrixKey, taskId) in MatrixChecklistLinks)
                    {
                        c.ChecklistCounters[matrixKey] = ReadTaskCount(taskId);
                    }

                    // Sync Odyle Energy (+15 every 3h aligned to 01:00/04:00/07:00 UTC) ONLY from real observed/saved values.
                    // Never fabricate an Odyle number when no observation/user value has been recorded yet!
                    var savedUpdatedMs = ParseUtcMs(c.OdyleUpdatedUtc);
                    if (savedUpdatedMs.HasValue && (c.OdyleEnergy > 0 || c.OdyleBonus > 0))
                    {
                        var ticks = ComputeElapsedOdyleTicks(savedUpdatedMs.Value, nowMs);
                        c.OdyleEnergy = Math.Clamp(c.OdyleEnergy + ticks * OdyleRegenPerTick, 0, cap);
                    }
                    else if (c.OdyleEnergy > 0)
                    {
                        c.OdyleEnergy = Math.Clamp(c.OdyleEnergy, 0, cap);
                    }
                    else
                    {
                        // Leave OdyleEnergy = 0 and OdyleUpdatedUtc = "" so UI renders honest "— / 840" until observed or set
                        c.OdyleEnergy = 0;
                        c.OdyleUpdatedUtc = "";
                    }
                }
            }
            catch { }
        }

        private sealed record PvpTelemetrySnapshot(
            PvpExtendedStateDto? State,
            string RawCurrentZone,
            string RawLastZone);

        private List<PvpTelemetrySnapshot> LoadPvpTelemetrySnapshots()
        {
            var snapshots = new List<PvpTelemetrySnapshot>(2);
            foreach (var file in new[] { PvpFileName, PvpStateFileName })
            {
                try
                {
                    var path = Path.Combine(_store.DataDirectory, file);
                    if (!File.Exists(path)) continue;

                    var state = _store.Read(file, () => new PvpExtendedStateDto());
                    string rawCurrent = "";
                    string rawLast = "";
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(path));
                        if (doc.RootElement.ValueKind == JsonValueKind.Object)
                        {
                            rawCurrent = TryGetJsonString(doc.RootElement, "currentZone");
                            rawLast = TryGetJsonString(doc.RootElement, "lastZone");
                        }
                    }
                    catch { }

                    snapshots.Add(new PvpTelemetrySnapshot(state, rawCurrent, rawLast));
                }
                catch { }
            }
            return snapshots;
        }

        private static int ComputeElapsedOdyleTicks(long fromMs, long toMs)
        {
            if (toMs <= fromMs) return 0;
            long fromTick = (long)Math.Floor((double)(fromMs - OdyleAnchorOffsetMs) / OdyleTickMs);
            long toTick = (long)Math.Floor((double)(toMs - OdyleAnchorOffsetMs) / OdyleTickMs);
            return (int)Math.Max(0, toTick - fromTick);
        }

        private static long? ParseUtcMs(string? iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return null;
            const DateTimeStyles styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
            if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, styles, out var dt))
                return new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
            return null;
        }

        private static string TryGetJsonString(JsonElement el, string propName)
        {
            if (el.ValueKind != JsonValueKind.Object) return "";
            foreach (var p in el.EnumerateObject())
            {
                if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase) &&
                    p.Value.ValueKind == JsonValueKind.String)
                {
                    return p.Value.GetString()?.Trim() ?? "";
                }
            }
            return "";
        }

        private static int TryGetJsonInt(JsonElement el, string propName)
        {
            if (el.ValueKind != JsonValueKind.Object) return 0;
            foreach (var p in el.EnumerateObject())
            {
                if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase))
                {
                    if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out var n))
                        return n;
                    if (p.Value.ValueKind == JsonValueKind.String && int.TryParse(p.Value.GetString(), out var s))
                        return s;
                }
            }
            return 0;
        }

        private void SyncToChecklists(string? id, string name, string className, string serverName, bool setActive)
        {
            if (string.IsNullOrWhiteSpace(name))
                return;

            try
            {
                if (setActive)
                {
                    _checklists.SyncForActiveCharacter(
                        id,
                        name,
                        string.IsNullOrWhiteSpace(className) ? "Gladiator" : className,
                        string.IsNullOrWhiteSpace(serverName) ? "Lumiel" : serverName);
                    return;
                }

                var cl = _checklists.GetChecklists();
                if (!cl.Characters.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    _checklists.AddCharacter(new ChecklistCharacter
                    {
                        Id = !string.IsNullOrWhiteSpace(id) && !id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase) ? id : "",
                        Name = name,
                        ClassName = string.IsNullOrWhiteSpace(className) ? "Gladiator" : className,
                        Server = string.IsNullOrWhiteSpace(serverName) ? "Lumiel" : serverName
                    });
                }
            }
            catch { }
        }

        private static string FirstNonEmpty(string? primary, string? fallback)
        {
            if (!string.IsNullOrWhiteSpace(primary)) return primary.Trim();
            if (!string.IsNullOrWhiteSpace(fallback)) return fallback.Trim();
            return "";
        }

        private static int FindIndex(List<AccountCharacterDto> list, string? id, string name, int serverId)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                var byId = list.FindIndex(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));
                if (byId >= 0) return byId;
            }

            if (serverId > 0)
            {
                var byNameAndServer = list.FindIndex(c =>
                    string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase) &&
                    c.ServerId == serverId);
                if (byNameAndServer >= 0) return byNameAndServer;
            }

            return list.FindIndex(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private static string BuildSyntheticId(string name, int serverId)
        {
            var safe = new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            return serverId > 0 ? $"pkt-{serverId}-{safe}" : $"pkt-{safe}";
        }
    }
}
