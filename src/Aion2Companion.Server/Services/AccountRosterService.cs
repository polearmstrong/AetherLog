using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Manages ALL detected and linked own-account Aion 2 characters in data/account-roster.json,
/// keeping Armory pins and Checklists automatically synchronized across mains and alts.
/// </summary>
public sealed class AccountRosterService
{
    private const string FileName = "account-roster.json";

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
        AccountCharacterEntry? promoted = null;

        _store.Update(FileName, () => new List<AccountCharacterEntry>(), list =>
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

    public List<AccountCharacterEntry> GetRoster()
    {
        var list = _store.Read(FileName, () => new List<AccountCharacterEntry>());
        if (list.Any(c => c is null || IsDemoOrInvalidCharacter(c.Id, c.Name)))
        {
            PurgeDemoAndInvalidEntries();
            list = _store.Read(FileName, () => new List<AccountCharacterEntry>());
        }

        return list
            .Where(c => c is not null && !IsDemoOrInvalidCharacter(c.Id, c.Name))
            .OrderByDescending(c => c.IsActive)
            .ThenByDescending(c => c.CombatPower)
            .ThenByDescending(c => c.LastSeenUtc, StringComparer.Ordinal)
            .ToList();
    }

    public AccountCharacterEntry? FindKnownCharacter(string name, int serverId = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var clean = name.Trim();
        var list = GetRoster();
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

    public AccountCharacterEntry? GetActive()
    {
        var list = GetRoster();
        return list.FirstOrDefault(c => c.IsActive) ?? list.FirstOrDefault();
    }

    public AccountCharacterEntry? UpsertCharacter(CharacterDetailDto profile, string source, bool setActive = true)
    {
        if (profile is null || IsDemoOrInvalidCharacter(profile.Id, profile.Name))
            return GetActive();

        AccountCharacterEntry saved = null!;
        var now = DateTime.UtcNow.ToString("O");

        _store.Update(FileName, () => new List<AccountCharacterEntry>(), list =>
        {
            var idx = FindIndex(list, profile.Id, profile.Name, profile.ServerId);
            var existing = idx >= 0 ? list[idx] : null;
            bool makeActive = setActive || list.Count == 0 || (existing?.IsActive ?? false);

            if (makeActive)
            {
                foreach (var c in list)
                    c.IsActive = false;
            }

            var entry = new AccountCharacterEntry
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
                LastSeenUtc = now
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

    public AccountCharacterEntry? UpsertFromPacket(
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
        AccountCharacterEntry saved = null!;

        _store.Update(FileName, () => new List<AccountCharacterEntry>(), list =>
        {
            var idx = FindIndex(list, null, cleanName, serverId);
            var existing = idx >= 0 ? list[idx] : null;

            foreach (var c in list)
                c.IsActive = false;

            var entry = new AccountCharacterEntry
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
                LastSeenUtc = now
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

    public bool RemoveCharacter(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName))
            return false;

        var needle = idOrName.Trim();
        var removed = false;
        string? removedId = null;
        AccountCharacterEntry? promotedActive = null;

        _store.Update(FileName, () => new List<AccountCharacterEntry>(), list =>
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

    public AccountCharacterEntry? SetActive(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName))
            return null;

        var needle = idOrName.Trim();
        AccountCharacterEntry? activated = null;

        _store.Update(FileName, () => new List<AccountCharacterEntry>(), list =>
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

    private static int FindIndex(List<AccountCharacterEntry> list, string? id, string name, int serverId)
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
