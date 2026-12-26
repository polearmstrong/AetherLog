using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Models
{
    /// <summary>
    /// Enriched account-character DTO persisted in data/account-roster.json and exposed to
    /// the Multi-Character Account Checklist Matrix with currencies, location, Odyle Energy,
    /// and last-seen metadata while remaining 100% backward-compatible with AccountCharacterEntry.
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
        public string OdyleUpdatedUtc { get; set; } = "";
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
        private const string PvpStateFileName = "pvp-state.json";
        private const string MyCharacterFileName = "my-character.json";

        private static readonly HashSet<string> BlockedDemoNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Vaeloria", "Kaelen", "Drakon", "Lyra", "Kratos", "Seraphine", "Vex", "Aurelia",
            "Unknown", "Unknown Opponent", "Enemy", "Main", "You", "Self", "Player", "Target", "Boss", "Dummy"
        };

        private readonly ConfigStore _store;
        private readonly PlayNcArmoryService _armory;
        private readonly TimerChecklistService _checklists;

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

        public int PurgeDemoAndInvalidEntries()
        {
            int removedCount = 0;
            var removedIds = new List<string>();
            AccountCharacterDto? promoted = null;

            _store.Update(FileName, () => new List<AccountCharacterDto>(), list =>
            {
                var bad = list.Where(c => c is null || IsDemoOrInvalidCharacter(c.Id, c.Name)).ToList();
                if (bad.Count == 0)
                    return list;

                foreach (var b in bad)
                {
                    if (b is not null && !string.IsNullOrWhiteSpace(b.Id))
                        removedIds.Add(b.Id);
                }

                removedCount = list.RemoveAll(c => c is null || IsDemoOrInvalidCharacter(c.Id, c.Name));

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

            foreach (var rid in removedIds)
            {
                try { _armory.UnpinCharacter(rid); } catch { }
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
        /// Returns all account characters as enriched AccountCharacterDto objects with
        /// LastSeenUtc, LastZone, Location, Kina, BoundKina, AbyssPoints, and OdyleEnergy
        /// ready for JSON serialization to /api/me/roster and the Checklist Matrix.
        /// </summary>
        public List<AccountCharacterDto> GetRosterDtos()
        {
            var list = _store.Read(FileName, () => new List<AccountCharacterDto>());
            if (list.Any(c => c is null || IsDemoOrInvalidCharacter(c.Id, c.Name)))
            {
                PurgeDemoAndInvalidEntries();
                list = _store.Read(FileName, () => new List<AccountCharacterDto>());
            }

            var filtered = list
                .Where(c => c is not null && !IsDemoOrInvalidCharacter(c.Id, c.Name))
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

                if (idx < 0)
                    return list;

                var item = list[idx];
                if (kina.HasValue)
                    item.Kina = Math.Max(0, kina.Value);
                if (boundKina.HasValue)
                    item.BoundKina = Math.Max(0, boundKina.Value);
                if (abyssPoints.HasValue)
                    item.AbyssPoints = Math.Max(0, abyssPoints.Value);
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
                }

                if (!string.IsNullOrWhiteSpace(odyleUpdatedUtc) && !odyleEnergy.HasValue)
                    item.OdyleUpdatedUtc = odyleUpdatedUtc.Trim();

                item.LastSeenUtc = string.IsNullOrWhiteSpace(item.LastSeenUtc) ? now : item.LastSeenUtc;
                updated = item;
                return list;
            });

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
                    list.RemoveAt(idx);
                    removed = true;

                    if (wasActive && list.Count > 0)
                    {
                        var next = list
                            .OrderByDescending(c => c.LastSeenUtc, StringComparer.Ordinal)
                            .First();
                        next.IsActive = true;
                        promotedActive = next;
                    }
                }

                return list;
            });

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

        private void EnrichReadOnlyTelemetry(List<AccountCharacterDto> roster)
        {
            if (roster.Count == 0)
                return;

            // 1. Keep LastZone & Location mirrored cleanly
            foreach (var c in roster)
            {
                var zone = FirstNonEmpty(c.Location, c.LastZone);
                c.LastZone = zone;
                c.Location = zone;
            }

            // 2. Non-destructive AP fallback from active PlayNC profile in my-character.json
            try
            {
                var myChar = _store.Read(MyCharacterFileName, () => new DetectedCharacterDto());
                if (myChar?.Profile is not null && myChar.Profile.AbyssRankPoints > 0)
                {
                    var match = roster.FirstOrDefault(c =>
                        (!string.IsNullOrWhiteSpace(myChar.Profile.Id) &&
                         string.Equals(c.Id, myChar.Profile.Id, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrWhiteSpace(myChar.Name) &&
                         string.Equals(c.Name, myChar.Name, StringComparison.OrdinalIgnoreCase)));
                    if (match is not null && match.AbyssPoints <= 0)
                    {
                        match.AbyssPoints = myChar.Profile.AbyssRankPoints;
                    }
                }
            }
            catch { }

            // 3. Non-destructive LastZone / Location fallback from active/recent PvP Abyss session
            try
            {
                if (roster.Any(c => string.IsNullOrWhiteSpace(c.Location)))
                {
                    var pvp = _store.Read(PvpStateFileName, () => new PvpStateDto());
                    if (pvp is not null)
                    {
                        foreach (var c in roster)
                        {
                            if (!string.IsNullOrWhiteSpace(c.Location))
                                continue;

                            string? zone = null;
                            if (pvp.ActiveAbyssSession is not null &&
                                !string.IsNullOrWhiteSpace(pvp.ActiveAbyssSession.Zone) &&
                                string.Equals(pvp.ActiveAbyssSession.CharacterName, c.Name, StringComparison.OrdinalIgnoreCase))
                            {
                                zone = pvp.ActiveAbyssSession.Zone;
                            }
                            else if (pvp.AbyssSessions is not null)
                            {
                                zone = pvp.AbyssSessions
                                    .Where(s => !string.IsNullOrWhiteSpace(s.Zone) &&
                                                string.Equals(s.CharacterName, c.Name, StringComparison.OrdinalIgnoreCase))
                                    .OrderByDescending(s => s.StartedUtc, StringComparer.Ordinal)
                                    .Select(s => s.Zone)
                                    .FirstOrDefault();
                            }

                            if (!string.IsNullOrWhiteSpace(zone))
                            {
                                c.LastZone = zone.Trim();
                                c.Location = zone.Trim();
                            }
                        }
                    }
                }
            }
            catch { }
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
