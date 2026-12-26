using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

public class ConfigStore
{
    public const string OfficialAbyssPairingRevision = "2026-12-16-s2";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _dataDir;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _fileLocks = new(StringComparer.OrdinalIgnoreCase);

    public event Action<UserSettings>? SettingsChanged;

    public string DataDirectory => _dataDir;

    public ConfigStore(string? baseDir = null)
    {
        var resolvedBase = string.IsNullOrWhiteSpace(baseDir) ? ResolveBaseDirectory() : baseDir;
        _dataDir = Path.Combine(resolvedBase, "data");
        Directory.CreateDirectory(_dataDir);
        EnsureSeeded();
    }

    private static string ResolveBaseDirectory()
    {
        var cwd = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(cwd, "Aion2Companion.Server.csproj")) ||
            Directory.Exists(Path.Combine(cwd, "wwwroot")))
        {
            return cwd;
        }
        return AppContext.BaseDirectory;
    }

    private SemaphoreSlim GetLock(string fileName) =>
        _fileLocks.GetOrAdd(fileName, _ => new SemaphoreSlim(1, 1));

    private string GetPath(string fileName) => Path.Combine(_dataDir, fileName);

    public T Read<T>(string fileName, Func<T> defaultFactory)
    {
        var gate = GetLock(fileName);
        gate.Wait();
        try
        {
            var path = GetPath(fileName);
            if (!File.Exists(path))
            {
                var seeded = defaultFactory();
                WriteInternal(path, seeded);
                return seeded;
            }

            try
            {
                var json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    var seeded = defaultFactory();
                    WriteInternal(path, seeded);
                    return seeded;
                }

                var value = JsonSerializer.Deserialize<T>(json, JsonOptions);
                if (value is null)
                {
                    var seeded = defaultFactory();
                    WriteInternal(path, seeded);
                    return seeded;
                }

                return value;
            }
            catch
            {
                var seeded = defaultFactory();
                WriteInternal(path, seeded);
                return seeded;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public void Write<T>(string fileName, T value)
    {
        var gate = GetLock(fileName);
        gate.Wait();
        try
        {
            var path = GetPath(fileName);
            WriteInternal(path, value);
        }
        finally
        {
            gate.Release();
        }
    }

    public T Update<T>(string fileName, Func<T> defaultFactory, Func<T, T> updater)
    {
        var gate = GetLock(fileName);
        gate.Wait();
        try
        {
            var path = GetPath(fileName);
            T current;
            if (File.Exists(path))
            {
                try
                {
                    var json = File.ReadAllText(path);
                    current = JsonSerializer.Deserialize<T>(json, JsonOptions) ?? defaultFactory();
                }
                catch
                {
                    current = defaultFactory();
                }
            }
            else
            {
                current = defaultFactory();
            }

            var updated = updater(current);
            WriteInternal(path, updated);
            return updated;
        }
        finally
        {
            gate.Release();
        }
    }

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly HashSet<string> RemovedWidgetIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "black-market",
        "black-market-cards",
        "blackmarket",
        "inventory",
        "shop-advisor",
        "wiki",
        "database",
        "legion",
        "legion-roster"
    };

    private static void WriteInternal<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var json = JsonSerializer.Serialize(value, JsonOptions);
        var tmpPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tmpPath, json, Utf8NoBom);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    File.Move(tmpPath, path, overwrite: true);
                    return;
                }
                catch (IOException) when (attempt < 2)
                {
                    Thread.Sleep(25 * (attempt + 1));
                }
            }
        }
        catch
        {
            try
            {
                if (File.Exists(tmpPath))
                    File.Delete(tmpPath);
            }
            catch { }
            throw;
        }
    }

    private static bool SanitizeSettingsInPlace(UserSettings s)
    {
        bool mutated = false;
        if (s.ArmoryEndpoints is null) { s.ArmoryEndpoints = new ArmoryEndpointsConfig(); mutated = true; }
        if (s.Overlay is null) { s.Overlay = new OverlaySettings(); mutated = true; }

        if (s.DashboardWidgets is null || s.DashboardWidgets.Count == 0)
        {
            s.DashboardWidgets = UserSettings.CreateDefaultWidgets();
            mutated = true;
        }
        else
        {
            if (s.DashboardWidgets.RemoveAll(w => w is null || string.IsNullOrWhiteSpace(w.Id) || RemovedWidgetIds.Contains(w.Id)) > 0)
            {
                if (s.DashboardWidgets.Count == 0)
                    s.DashboardWidgets = UserSettings.CreateDefaultWidgets();
                mutated = true;
            }

            // v7.4 migration: inject default shop-tracker dashboard widget at top if missing
            if (!s.DashboardWidgets.Any(w => string.Equals(w.Id, "shop-tracker", StringComparison.OrdinalIgnoreCase)))
            {
                s.DashboardWidgets.Insert(0, new DashboardWidgetConfig
                {
                    Id = "shop-tracker",
                    Title = "Shop-, Odyle-Energie & Limit-Übersicht",
                    Enabled = true,
                    Order = 0,
                    Span = 2
                });
                for (int i = 0; i < s.DashboardWidgets.Count; i++)
                {
                    s.DashboardWidgets[i].Order = i;
                }
                mutated = true;
            }
        }

        if (s.Overlay.Widgets is null)
        {
            s.Overlay.Widgets = new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);
            mutated = true;
        }
        else
        {
            var staleOverlayKeys = s.Overlay.Widgets.Keys
                .Where(k => string.IsNullOrWhiteSpace(k) || RemovedWidgetIds.Contains(k))
                .ToList();
            foreach (var k in staleOverlayKeys)
            {
                s.Overlay.Widgets.Remove(k);
                mutated = true;
            }
        }

        if (s.Overlay.ShowShopAdvisorModule)
        {
            s.Overlay.ShowShopAdvisorModule = false;
            mutated = true;
        }

        if (s.ClassColors is null || s.ClassColors.Count == 0)
        {
            s.ClassColors = UserSettings.CreateDefaultClassColors();
            mutated = true;
        }
        else
        {
            var defaults = UserSettings.CreateDefaultClassColors();
            bool removedLegacy = s.ClassColors.Remove("Guardian")
                               | s.ClassColors.Remove("Bard")
                               | s.ClassColors.Remove("Aetherius");
            if (removedLegacy) mutated = true;
            foreach (var kv in defaults)
            {
                if (!s.ClassColors.ContainsKey(kv.Key))
                {
                    s.ClassColors[kv.Key] = kv.Value;
                    mutated = true;
                }
            }
        }

        double ClampFinite(double val, double fallback, double min, double max) =>
            double.IsFinite(val) ? Math.Clamp(val, min, max) : fallback;

        var fontScale = ClampFinite(s.FontScale, 1.0, 0.85, 1.25);
        if (Math.Abs(s.FontScale - fontScale) > 0.0001) { s.FontScale = fontScale; mutated = true; }

        var glassOpacity = ClampFinite(s.GlassOpacity, 0.82, 0.3, 1.0);
        if (Math.Abs(s.GlassOpacity - glassOpacity) > 0.0001) { s.GlassOpacity = glassOpacity; mutated = true; }

        var voiceVolume = ClampFinite(s.VoiceVolume, 0.85, 0.0, 1.0);
        if (Math.Abs(s.VoiceVolume - voiceVolume) > 0.0001) { s.VoiceVolume = voiceVolume; mutated = true; }

        var alertLead = Math.Clamp(s.AlertLeadMinutes, 1, 30);
        if (s.AlertLeadMinutes != alertLead) { s.AlertLeadMinutes = alertLead; mutated = true; }

        var idleReset = Math.Clamp(s.CombatIdleResetSeconds, 3, 120);
        if (s.CombatIdleResetSeconds != idleReset) { s.CombatIdleResetSeconds = idleReset; mutated = true; }

        var ovOpacity = ClampFinite(s.Overlay.Opacity, 0.85, 0.25, 1.0);
        if (Math.Abs(s.Overlay.Opacity - ovOpacity) > 0.0001) { s.Overlay.Opacity = ovOpacity; mutated = true; }

        var ovScale = ClampFinite(s.Overlay.Scale, 1.0, 0.65, 1.6);
        if (Math.Abs(s.Overlay.Scale - ovScale) > 0.0001) { s.Overlay.Scale = ovScale; mutated = true; }

        var menuFade = ClampFinite(s.Overlay.MenuFadeOpacity, 0.14, 0.05, 0.95);
        if (Math.Abs(s.Overlay.MenuFadeOpacity - menuFade) > 0.0001) { s.Overlay.MenuFadeOpacity = menuFade; mutated = true; }

        var ovWidth = Math.Clamp(s.Overlay.Width, 260, 720);
        if (s.Overlay.Width != ovWidth) { s.Overlay.Width = ovWidth; mutated = true; }

        var ovRows = Math.Clamp(s.Overlay.MaxRows, 1, 16);
        if (s.Overlay.MaxRows != ovRows) { s.Overlay.MaxRows = ovRows; mutated = true; }

        return mutated;
    }

    // ==================== TYPED ACCESSORS ====================

    public UserSettings GetSettings()
    {
        var s = Read("settings.json", CreateDefaultSettings);
        if (SanitizeSettingsInPlace(s))
            Write("settings.json", s);
        return s;
    }

    public UserSettings SaveSettings(UserSettings settings)
    {
        settings ??= CreateDefaultSettings();
        SanitizeSettingsInPlace(settings);
        Write("settings.json", settings);
        SettingsChanged?.Invoke(settings);
        return settings;
    }

    public UserSettings ResetSettings()
    {
        var defaults = CreateDefaultSettings();
        Write("settings.json", defaults);
        SettingsChanged?.Invoke(defaults);
        return defaults;
    }

    public ProtocolConfig GetProtocol()
    {
        var p = Read("protocol.json", CreateDefaultProtocol);
        if (string.Equals(p.DamageOpcodeHex, "0x014A", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(p.HeartbeatHex))
        {
            p = CreateDefaultProtocol();
            Write("protocol.json", p);
        }
        return p;
    }

    public ProtocolConfig SaveProtocol(ProtocolConfig protocol)
    {
        protocol.GamePorts ??= new List<int> { 7777, 10241, 2106, 17700 };
        Write("protocol.json", protocol);
        return protocol;
    }

    public List<EncounterSummaryDto> GetCombatHistory() =>
        Read("combat-history.json", () => new List<EncounterSummaryDto>());

    public void SaveCombatHistory(List<EncounterSummaryDto> history) =>
        Write("combat-history.json", history);

    public List<CharacterSummaryDto> GetPinnedCharacters()
    {
        var pinned = Read("pinned.json", CreateDefaultPinnedCharacters);
        if (pinned.RemoveAll(c =>
            string.Equals(c.Id, "demo-vaeloria", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.Id, "demo-kaelen", StringComparison.OrdinalIgnoreCase)) > 0)
        {
            Write("pinned.json", pinned);
        }
        return pinned;
    }

    public void SavePinnedCharacters(List<CharacterSummaryDto> pinned) =>
        Write("pinned.json", pinned);

    private static readonly HashSet<string> LegacyDemoBuildIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "bld-sorc-sanctuary",
        "bld-brawler-abyss",
        "bld-cleric-transcend"
    };

    private static readonly HashSet<string> LegacyDemoBuildNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Aether Storm Sanctuary Burn",
        "Shatterburst Reshanta Roamer",
        "Celestial Ward Sanctuary Heal"
    };

    public List<BuildPlan> GetBuilds()
    {
        var builds = Read("builds.json", CreateDefaultBuilds);
        if (builds.RemoveAll(b =>
            b is null ||
            (!string.IsNullOrWhiteSpace(b.Id) && LegacyDemoBuildIds.Contains(b.Id.Trim())) ||
            (!string.IsNullOrWhiteSpace(b.Name) && LegacyDemoBuildNames.Contains(b.Name.Trim()))) > 0)
        {
            Write("builds.json", builds);
        }
        return builds;
    }

    public void SaveBuilds(List<BuildPlan> builds) => Write("builds.json", builds);

    // ==================== LOCAL CHARACTER SKILL SPECIALTIES ====================

    public static string BuildCharacterSpecialtyKey(string? region, int serverId, string? characterId)
    {
        var reg = string.IsNullOrWhiteSpace(region) ? "eu" : region.Trim().ToLowerInvariant();
        var cid = (characterId ?? "").Trim();
        try { cid = Uri.UnescapeDataString(cid); } catch { }
        return $"{reg}:{serverId}:{cid}";
    }

    private static List<int> SanitizeSpecialtySlots(IEnumerable<int>? slots)
    {
        if (slots is null) return new List<int>();
        var list = new List<int>(3);
        foreach (var s in slots)
        {
            if (s < 1 || s > 5) continue;
            if (!list.Contains(s))
                list.Add(s);
            if (list.Count >= 3) break;
        }
        list.Sort();
        return list;
    }

    public Dictionary<string, CharacterSpecialtySelectionRecord> GetAllCharacterSpecialties()
    {
        var raw = Read(
            "character-specialties.json",
            () => new Dictionary<string, CharacterSpecialtySelectionRecord>(StringComparer.OrdinalIgnoreCase));
        var normalized = new Dictionary<string, CharacterSpecialtySelectionRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in raw)
        {
            if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value is null) continue;
            kv.Value.CharacterKey = string.IsNullOrWhiteSpace(kv.Value.CharacterKey) ? kv.Key : kv.Value.CharacterKey;
            kv.Value.Skills ??= new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            normalized[kv.Key] = kv.Value;
        }
        return normalized;
    }

    public void SaveAllCharacterSpecialties(Dictionary<string, CharacterSpecialtySelectionRecord> map)
    {
        var clean = new Dictionary<string, CharacterSpecialtySelectionRecord>(StringComparer.OrdinalIgnoreCase);
        if (map is not null)
        {
            foreach (var kv in map)
            {
                if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value is null) continue;
                var sanitizedSkills = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
                if (kv.Value.Skills is not null)
                {
                    foreach (var sk in kv.Value.Skills)
                    {
                        if (string.IsNullOrWhiteSpace(sk.Key)) continue;
                        var slots = SanitizeSpecialtySlots(sk.Value);
                        if (slots.Count > 0)
                            sanitizedSkills[sk.Key.Trim()] = slots;
                    }
                }
                if (sanitizedSkills.Count == 0) continue;
                kv.Value.CharacterKey = kv.Key;
                kv.Value.Skills = sanitizedSkills;
                clean[kv.Key] = kv.Value;
            }
        }
        Write("character-specialties.json", clean);
    }

    public CharacterSpecialtySelectionRecord GetCharacterSpecialties(string? region, int serverId, string? characterId)
    {
        var key = BuildCharacterSpecialtyKey(region, serverId, characterId);
        var map = GetAllCharacterSpecialties();
        if (map.TryGetValue(key, out var rec) && rec is not null)
            return rec;

        // Fallback match by characterId across regions/serverId if serverId was omitted
        var cid = (characterId ?? "").Trim();
        try { cid = Uri.UnescapeDataString(cid); } catch { }
        if (!string.IsNullOrWhiteSpace(cid))
        {
            var byCid = map.Values.FirstOrDefault(v =>
                string.Equals(v.CharacterId, cid, StringComparison.OrdinalIgnoreCase) &&
                (serverId <= 0 || v.ServerId == serverId));
            if (byCid is not null)
                return byCid;
        }

        return new CharacterSpecialtySelectionRecord
        {
            CharacterKey = key,
            Region = string.IsNullOrWhiteSpace(region) ? "eu" : region.Trim().ToLowerInvariant(),
            ServerId = serverId,
            CharacterId = cid,
            Skills = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase)
        };
    }

    public CharacterSpecialtySelectionRecord UpsertCharacterSpecialties(UpdateCharacterSpecialtiesRequest req)
    {
        var reg = string.IsNullOrWhiteSpace(req.Region) ? "eu" : req.Region.Trim().ToLowerInvariant();
        var cid = (req.CharacterId ?? "").Trim();
        try { cid = Uri.UnescapeDataString(cid); } catch { }
        var key = BuildCharacterSpecialtyKey(reg, req.ServerId, cid);

        CharacterSpecialtySelectionRecord result = new();
        Update(
            "character-specialties.json",
            () => new Dictionary<string, CharacterSpecialtySelectionRecord>(StringComparer.OrdinalIgnoreCase),
            map =>
            {
                var next = new Dictionary<string, CharacterSpecialtySelectionRecord>(map, StringComparer.OrdinalIgnoreCase);
                if (!next.TryGetValue(key, out var rec) || rec is null)
                {
                    rec = new CharacterSpecialtySelectionRecord
                    {
                        CharacterKey = key,
                        Region = reg,
                        ServerId = req.ServerId,
                        CharacterId = cid,
                        CharacterName = (req.CharacterName ?? "").Trim(),
                        Skills = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase)
                    };
                }
                else
                {
                    rec.Skills = new Dictionary<string, List<int>>(
                        rec.Skills ?? new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase),
                        StringComparer.OrdinalIgnoreCase);
                    if (!string.IsNullOrWhiteSpace(req.CharacterName))
                        rec.CharacterName = req.CharacterName.Trim();
                }

                if (req.Skills is not null)
                {
                    rec.Skills.Clear();
                    foreach (var kv in req.Skills)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                        var slots = SanitizeSpecialtySlots(kv.Value);
                        if (slots.Count > 0)
                            rec.Skills[kv.Key.Trim()] = slots;
                    }
                }
                else if (req.SkillId.HasValue || !string.IsNullOrWhiteSpace(req.SkillName))
                {
                    var skillKey = req.SkillId.HasValue && req.SkillId.Value > 0
                        ? req.SkillId.Value.ToString()
                        : (req.SkillName ?? "").Trim();
                    if (!string.IsNullOrWhiteSpace(skillKey))
                    {
                        var slots = SanitizeSpecialtySlots(req.SelectedSlots);
                        if (slots.Count > 0)
                            rec.Skills[skillKey] = slots;
                        else
                            rec.Skills.Remove(skillKey);
                    }
                }

                rec.UpdatedUtc = DateTime.UtcNow.ToString("O");
                if (rec.Skills.Count == 0)
                    next.Remove(key);
                else
                    next[key] = rec;

                result = rec;
                return next;
            });

        return result;
    }

    public bool DeleteCharacterSpecialties(string? region, int serverId, string? characterId)
    {
        var key = BuildCharacterSpecialtyKey(region, serverId, characterId);
        var cid = (characterId ?? "").Trim();
        try { cid = Uri.UnescapeDataString(cid); } catch { }
        bool removed = false;
        Update(
            "character-specialties.json",
            () => new Dictionary<string, CharacterSpecialtySelectionRecord>(StringComparer.OrdinalIgnoreCase),
            map =>
            {
                var next = new Dictionary<string, CharacterSpecialtySelectionRecord>(map, StringComparer.OrdinalIgnoreCase);
                removed = next.Remove(key);
                if (!removed && !string.IsNullOrWhiteSpace(cid))
                {
                    var matchKeys = next
                        .Where(kv => string.Equals(kv.Value?.CharacterId, cid, StringComparison.OrdinalIgnoreCase) &&
                                     (serverId <= 0 || kv.Value?.ServerId == serverId))
                        .Select(kv => kv.Key)
                        .ToList();
                    foreach (var mk in matchKeys)
                        removed |= next.Remove(mk);
                }
                return next;
            });
        return removed;
    }

    private static readonly HashSet<string> LegacyGenericTimerIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "tmr-fb-reshanta",
        "tmr-fb-verteron",
        "tmr-fb-eltnen",
        "tmr-fb-patrol",
        "tmr-event-boss",
        "tmr-field-boss",
        "tmr-field-boss-wave",
        // Legacy v3 built-in IDs superseded by the complete 56 official individual boss catalog (v6)
        "tmr-wb-siege-executor",
        "tmr-wb-eldric",
        "tmr-wb-mahabali",
        "tmr-wb-tamapala",
        "tmr-fb-newbold",
        "tmr-fb-axios",
        "tmr-fb-gartua",
        "tmr-fb-lagta",
        "tmr-fb-brons",
        "tmr-fb-bulagan",
        "tmr-fb-sandha",
        "tmr-fb-krache",
        "tmr-fb-bakarma",
        "tmr-fb-kashapa",
        "tmr-fb-dartan",
        "tmr-fb-grymnir",
        "tmr-fb-fios",
        "tmr-fb-glacia",
        "tmr-fb-akasha",
        "tmr-fb-nirmala",
        "tmr-fb-durdhara",
        "tmr-fb-taytra",
        "tmr-fb-vargor",
        "tmr-fb-barthien",
        "tmr-fb-vishwada",
        "tmr-fb-dramos"
    };

    private static readonly Dictionary<string, string> LegacyToV6TimerIdMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tmr-fb-newbold"] = "tmr-fb-2400424",
        ["tmr-fb-axios"] = "tmr-fb-2400425",
        ["tmr-fb-gartua"] = "tmr-fb-2400800",
        ["tmr-fb-lagta"] = "tmr-fb-2400853",
        ["tmr-fb-kashapa"] = "tmr-fb-2400854",
        ["tmr-fb-dartan"] = "tmr-fb-2400855",
        ["tmr-fb-vargor"] = "tmr-fb-2400141",
        ["tmr-fb-barthien"] = "tmr-fb-2400504",
        ["tmr-fb-vishwada"] = "tmr-fb-2400659"
    };

    private static bool IsLegacyGenericPlaceholderTimer(TimerEventItem item)
    {
        if (item is null) return false;
        if (!string.IsNullOrWhiteSpace(item.Id) && LegacyGenericTimerIds.Contains(item.Id))
            return true;

        var name = item.Name ?? string.Empty;
        return name.Contains("Field Boss Wave", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Event Boss Timer", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Chaotic Reshanta Field Bosses", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Verteron / Altgard Field Boss", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Verteron & Altgard", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Eltnen / Morheim Field Boss", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name.Trim(), "Abyss Patrol Commander", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name.Trim(), "Field Boss", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name.Trim(), "Event Boss", StringComparison.OrdinalIgnoreCase);
    }

    public List<TimerEventItem> GetTimers()
    {
        var list = Read("timers.json", CreateDefaultTimers);

        // Auto-migrate legacy v1/v2/v3 timers.json into the complete v6 catalog
        // (8 Events + 8 Abyss World Bosses + 24 Verteron Field Bosses + 24 Altgard Field Bosses = 64 timers)
        // while preserving user favorites, alert toggles, live kill timestamps, and custom timers.
        var defaults = CreateDefaultTimers();
        var defaultIds = defaults.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool hasLegacyPlaceholders = list.Any(IsLegacyGenericPlaceholderTimer);
        bool hasLegacyCategoriesOnBuiltIns = list.Any(t =>
            defaultIds.Contains(t.Id) &&
            (string.Equals(t.Category, "Event", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(t.Category, "Boss", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(t.Category, "Siege", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(t.Category, "Reset", StringComparison.OrdinalIgnoreCase)));
        bool missingV6Catalog =
            !list.Any(t => string.Equals(t.Id, "tmr-fb-2100003", StringComparison.OrdinalIgnoreCase)) ||
            !list.Any(t => string.Equals(t.Id, "tmr-fb-2400017", StringComparison.OrdinalIgnoreCase)) ||
            !list.Any(t => string.Equals(t.Id, "tmr-wb-executor-tamasa", StringComparison.OrdinalIgnoreCase)) ||
            list.Any(t => string.Equals(t.Id, "tmr-kaira", StringComparison.OrdinalIgnoreCase) && t.MobCode == 0);

        if (hasLegacyPlaceholders || hasLegacyCategoriesOnBuiltIns || missingV6Catalog)
        {
            var existingById = new Dictionary<string, TimerEventItem>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in list)
            {
                if (string.IsNullOrWhiteSpace(item.Id))
                    continue;

                if (!existingById.ContainsKey(item.Id))
                    existingById[item.Id] = item;

                if (LegacyToV6TimerIdMap.TryGetValue(item.Id, out var mappedV6Id) &&
                    !existingById.ContainsKey(mappedV6Id))
                {
                    existingById[mappedV6Id] = item;
                }
            }

            // Preserve any user-created custom timers (not part of built-in catalog and not a legacy built-in/placeholder)
            var customTimers = list
                .Where(t => !IsLegacyGenericPlaceholderTimer(t) && !defaultIds.Contains(t.Id))
                .ToList();

            var migrated = new List<TimerEventItem>(defaults.Count + customTimers.Count);
            foreach (var def in defaults)
            {
                if (existingById.TryGetValue(def.Id, out var prev))
                {
                    def.Favorite = prev.Favorite;
                    def.AlertEnabled = prev.AlertEnabled;
                    if (!string.IsNullOrWhiteSpace(prev.LastKilledUtc))
                    {
                        def.LastKilledUtc = prev.LastKilledUtc;
                        if (string.Equals(def.ScheduleType, "interval_hours", StringComparison.OrdinalIgnoreCase))
                        {
                            def.AnchorHourUtc = prev.AnchorHourUtc;
                            def.MinuteOfHour = prev.MinuteOfHour;
                        }
                    }
                }
                migrated.Add(def);
            }

            migrated.AddRange(customTimers);
            Write("timers.json", migrated);
            return migrated;
        }

        // v7 migration: upgrade Global Daily/Weekly Reset anchor hour from 05:00 UTC to official 07:00 UTC
        bool updatedResetBoundary = false;
        foreach (var item in list)
        {
            if (string.Equals(item.Id, "tmr-daily-reset", StringComparison.OrdinalIgnoreCase) && item.AnchorHourUtc == 5)
            {
                item.AnchorHourUtc = 7;
                item.Notes = "Daily 07:00 UTC (08:00 CET / 09:00 CEST) — Resets Expedition Entries, Supply Requests, Transcendence & Daeva Pass.";
                updatedResetBoundary = true;
            }
            else if (string.Equals(item.Id, "tmr-weekly-reset", StringComparison.OrdinalIgnoreCase) && item.AnchorHourUtc == 5)
            {
                item.AnchorHourUtc = 7;
                item.Notes = "Wednesday 07:00 UTC (08:00 CET / 09:00 CEST) — Resets Abyssal Forge: Ludra lockout, Arena, Hidden Cubes & Exchanges.";
                updatedResetBoundary = true;
            }
            // Fix legacy v6-v7.19 mismatch: FieldBoss/WorldBoss timers shown as "No alert" (Favorite=false)
            // still had AlertEnabled=true in timers.json, causing alerts/popups to fire despite being OFF!
            else if ((string.Equals(item.Category, "FieldBoss", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(item.Category, "WorldBoss", StringComparison.OrdinalIgnoreCase)) &&
                     !item.Favorite && item.AlertEnabled)
            {
                item.AlertEnabled = false;
                updatedResetBoundary = true;
            }
        }
        if (updatedResetBoundary)
            Write("timers.json", list);

        return list;
    }

    public void SaveTimers(List<TimerEventItem> timers) => Write("timers.json", timers);

    public ChecklistState GetChecklists()
    {
        var state = Read("checklists.json", CreateDefaultChecklists);
        state.Characters ??= new();
        state.Tasks ??= new();
        state.Progress ??= new();

        bool changed = false;
        // Remove legacy v1 fake demo characters (Vaeloria / Kaelen / Drakon)
        var removedChars = state.Characters.RemoveAll(c =>
            string.Equals(c.Id, "char-vaeloria", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.Id, "char-kaelen", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.Id, "char-drakon", StringComparison.OrdinalIgnoreCase) ||
            c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase));
        if (removedChars > 0)
        {
            changed = true;
            var staleKeys = state.Progress.Keys
                .Where(k => k.StartsWith("char-vaeloria:", StringComparison.OrdinalIgnoreCase) ||
                            k.StartsWith("char-kaelen:", StringComparison.OrdinalIgnoreCase) ||
                            k.StartsWith("char-drakon:", StringComparison.OrdinalIgnoreCase) ||
                            k.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var k in staleKeys)
                state.Progress.Remove(k);
        }

        // Ensure canonical v6 endgame tasks exist without re-injecting retired v1 legacy IDs
        var canonicalDefaults = CreateDefaultChecklists();
        foreach (var defTask in canonicalDefaults.Tasks)
        {
            if (!state.Tasks.Any(t => string.Equals(t.Id, defTask.Id, StringComparison.OrdinalIgnoreCase)))
            {
                state.Tasks.Add(defTask);
                changed = true;
            }
        }

        if (changed)
            Write("checklists.json", state);

        return state;
    }

    public void SaveChecklists(ChecklistState state) => Write("checklists.json", state);

    public List<OverlayLayoutPreset> GetOverlayLayouts() =>
        Read("overlay-layouts.json", CreateDefaultOverlayLayouts);

    public void SaveOverlayLayouts(List<OverlayLayoutPreset> layouts) =>
        Write("overlay-layouts.json", layouts);

    public List<PreBuilderDraftDto> GetPreBuilderDrafts() =>
        Read("prebuilder-drafts.json", () => new List<PreBuilderDraftDto>());

    public void SavePreBuilderDrafts(List<PreBuilderDraftDto> drafts) =>
        Write("prebuilder-drafts.json", drafts);

    public List<GameDataEntryDto> GetGameData() => Read("gamedata.json", CreateDefaultGameData);

    public void SaveGameData(List<GameDataEntryDto> data) => Write("gamedata.json", data);

    private void EnsureSeeded()
    {
        _ = GetSettings();
        _ = GetProtocol();
        _ = GetTimers();
        _ = GetChecklists();
        _ = GetOverlayLayouts();
        _ = GetBuilds();
        _ = GetCombatHistory();
        _ = GetPinnedCharacters();
        _ = GetGameData();
    }

    // ==================== AUTHENTIC AION 2 SEEDS ====================

    public static UserSettings CreateDefaultSettings() => new();

    public static ProtocolConfig CreateDefaultProtocol() => new();

    public static List<CharacterSummaryDto> CreateDefaultPinnedCharacters() => new();

    public static List<OverlayLayoutPreset> CreateDefaultOverlayLayouts() => new()
    {
        new OverlayLayoutPreset
        {
            Id = "default-raid",
            Name = "Sanctuary Raid (Default)",
            Author = "AetherLog",
            Description = "Ausgewogenes Raid-Overlay mit DPS, HPS, Crit%, Skill-Icons und Favoriten-Timern.",
            AccentColor = "#6366f1",
            Overlay = new OverlaySettings
            {
                Enabled = true,
                ClickThrough = false,
                AlwaysOnTop = true,
                PosX = 32,
                PosY = 120,
                Width = 370,
                Opacity = 0.86,
                Scale = 1.0,
                MaxRows = 6,
                ShowDpsModule = true,
                ShowTimerModule = true,
                ShowHpsColumn = true,
                ShowCritColumn = true,
                ShowTotalColumn = true,
                ShowClassBadge = true,
                ShowSkillIcons = true,
                ShowFavoriteTimersOnly = true,
                BarStyle = "gradient",
                BackgroundHex = "#090d16",
                AutoHideMode = "fade",
                MenuFadeOpacity = 0.14,
                ActiveLayoutId = "default-raid"
            }
        },
        new OverlayLayoutPreset
        {
            Id = "compact-dps",
            Name = "Compact DPS Focus",
            Author = "AetherLog",
            Description = "Ultrakompaktes DPS-Meter für Transcendence-Speedruns ohne Timer-Leiste.",
            AccentColor = "#38bdf8",
            Overlay = new OverlaySettings
            {
                Enabled = true,
                ClickThrough = true,
                AlwaysOnTop = true,
                PosX = 24,
                PosY = 96,
                Width = 300,
                Opacity = 0.80,
                Scale = 0.92,
                MaxRows = 5,
                ShowDpsModule = true,
                ShowTimerModule = false,
                ShowHpsColumn = false,
                ShowCritColumn = true,
                ShowTotalColumn = false,
                ShowClassBadge = true,
                ShowSkillIcons = true,
                ShowFavoriteTimersOnly = true,
                BarStyle = "solid",
                BackgroundHex = "#0a0e17",
                AutoHideMode = "fade",
                MenuFadeOpacity = 0.12,
                ActiveLayoutId = "compact-dps"
            }
        },
        new OverlayLayoutPreset
        {
            Id = "streamer-clean",
            Name = "Streamer Clean Minimal",
            Author = "AetherLog",
            Description = "Minimalistisches, transparentes Layout für Streams & YouTube-Guides.",
            AccentColor = "#f59e0b",
            Overlay = new OverlaySettings
            {
                Enabled = true,
                ClickThrough = true,
                AlwaysOnTop = true,
                PosX = 48,
                PosY = 160,
                Width = 340,
                Opacity = 0.72,
                Scale = 1.0,
                MaxRows = 4,
                ShowDpsModule = true,
                ShowTimerModule = true,
                ShowHpsColumn = false,
                ShowCritColumn = false,
                ShowTotalColumn = true,
                ShowClassBadge = true,
                ShowSkillIcons = true,
                ShowFavoriteTimersOnly = true,
                BarStyle = "minimal",
                BackgroundHex = "#0b0f1a",
                AutoHideMode = "hide",
                MenuFadeOpacity = 0.08,
                ActiveLayoutId = "streamer-clean"
            }
        },
        new OverlayLayoutPreset
        {
            Id = "pvp-abyss",
            Name = "Abyss PvP & Siege",
            Author = "AetherLog",
            Description = "Fokus auf Fieldbosse, Artifact Siege Timer und schnelles Burst-Tracking im Abyss.",
            AccentColor = "#ef4444",
            Overlay = new OverlaySettings
            {
                Enabled = true,
                ClickThrough = false,
                AlwaysOnTop = true,
                PosX = 32,
                PosY = 110,
                Width = 360,
                Opacity = 0.88,
                Scale = 1.0,
                MaxRows = 8,
                ShowDpsModule = true,
                ShowTimerModule = true,
                ShowHpsColumn = true,
                ShowCritColumn = true,
                ShowTotalColumn = false,
                ShowClassBadge = true,
                ShowSkillIcons = true,
                ShowFavoriteTimersOnly = false,
                BarStyle = "gradient",
                BackgroundHex = "#12090d",
                AutoHideMode = "fade",
                MenuFadeOpacity = 0.16,
                ActiveLayoutId = "pvp-abyss"
            }
        }
    };

    public static List<TimerEventItem> CreateDefaultTimers() => new()
    {
        // ==================== SCHEDULED WORLD EVENTS & RESETS (Events) ====================
        new TimerEventItem
        {
            Id = "tmr-shugo",
            Name = "Shugo Festival",
            Category = "Events",
            Zone = "Sanctum / Pandaemonium Plaza",
            ScheduleType = "hourly",
            MinuteOfHour = 0,
            DurationMinutes = 15,
            AlertEnabled = true,
            Favorite = true,
            Color = "#facc15",
            Notes = "Hourly (:00, 15m) — Shugo Coins, Kinah & Daevanion materials."
        },
        new TimerEventItem
        {
            Id = "tmr-spacetime",
            Name = "Spacetime Rift",
            Category = "Events",
            Zone = "Cross-Faction Rift Border",
            ScheduleType = "interval_hours",
            IntervalHours = 3,
            AnchorHourUtc = 0,
            MinuteOfHour = 0,
            DurationMinutes = 30,
            AlertEnabled = true,
            Favorite = true,
            Color = "#38bdf8",
            Notes = "Every 3h (30m) — Cross-Faction Rift Border PvPvE portals, Rift Bosses & bonus rewards."
        },
        new TimerEventItem
        {
            Id = "tmr-abyss-supply",
            Name = "Abyss Supply Requests (Regular & Emergency)",
            Category = "Events",
            Zone = "Reshanta / The Abyss",
            ScheduleType = "interval_hours",
            IntervalHours = 4,
            AnchorHourUtc = 1,
            MinuteOfHour = 0,
            DurationMinutes = 30,
            AlertEnabled = true,
            Favorite = false,
            Color = "#2dd4bf",
            Notes = "Every 4h — Regular & Emergency Abyss Supply deliveries for Amplify Stones & Abyss Points."
        },
        new TimerEventItem
        {
            Id = "tmr-siege",
            Name = "Artifact Siege",
            Category = "Events",
            Zone = "Reshanta Artifacts (Lower / Middle / Upper)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 21,
            MinuteOfHour = 30,
            DaysOfWeek = new List<int> { 4, 6 }, // Thu & Sat
            DurationMinutes = 60,
            AlertEnabled = true,
            Favorite = true,
            Color = "#ef4444",
            Notes = "Thu & Sat 21:30 Server Time (UTC) — Capture Reshanta Artifacts & Fortress Buffs."
        },
        new TimerEventItem
        {
            Id = "tmr-dim-inv",
            Name = "Dimensional Invasion",
            Category = "Events",
            Zone = "Chaotic Lower Reshanta / Rift Zones",
            ScheduleType = "hourly",
            MinuteOfHour = 30,
            DurationMinutes = 20,
            AlertEnabled = true,
            Favorite = false,
            Color = "#a855f7",
            Notes = "Hourly (:30, 20m) — Dimensional Core invasion waves for Abyss Points, Manastones & Empyrean Traces."
        },
        new TimerEventItem
        {
            Id = "tmr-arena",
            Name = "Arena of Tactics (10v10)",
            Category = "Events",
            Zone = "Kaisinel / Marchutan Arena",
            ScheduleType = "daily_utc",
            AnchorHourUtc = 18,
            MinuteOfHour = 0,
            DurationMinutes = 120,
            AlertEnabled = false,
            Favorite = false,
            Color = "#f43f5e",
            Notes = "Daily 18:00 UTC (2h) — Ranked 10v10 Arena of Tactics window for PvP Potential & Medals."
        },
        new TimerEventItem
        {
            Id = "tmr-daily-reset",
            Name = "Daily Reset",
            Category = "Events",
            Zone = "Global (EU / NA)",
            ScheduleType = "daily_utc",
            AnchorHourUtc = 7,
            MinuteOfHour = 0,
            DurationMinutes = 5,
            AlertEnabled = false,
            Favorite = false,
            Color = "#14b8a6",
            Notes = "Daily 07:00 UTC (08:00 CET / 09:00 CEST) — Resets Expedition Entries, Supply Requests, Transcendence & Daeva Pass."
        },
        new TimerEventItem
        {
            Id = "tmr-weekly-reset",
            Name = "Weekly Reset",
            Category = "Events",
            Zone = "Global (EU / NA)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 7,
            MinuteOfHour = 0,
            DaysOfWeek = new List<int> { 3 }, // Wed
            DurationMinutes = 10,
            AlertEnabled = false,
            Favorite = false,
            Color = "#4ade80",
            Notes = "Wednesday 07:00 UTC (08:00 CET / 09:00 CEST) — Resets Abyssal Forge: Ludra lockout, Arena, Hidden Cubes & Exchanges."
        },

        // ==================== SCHEDULED ABYSS & MAJOR WORLD BOSSES (WorldBoss — 8) ====================
        new TimerEventItem
        {
            Id = "tmr-kaira",
            MobCode = 2600089,
            Name = "Watcher Kaira",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "interval_hours",
            IntervalHours = 3,
            AnchorHourUtc = 0,
            MinuteOfHour = 0,
            DurationMinutes = 30,
            AlertEnabled = true,
            Favorite = true,
            Color = "#c084fc",
            Notes = "Every 3h (6 rotating spawns in Lower Reshanta) — Drops Heroic Weapons, Amplify Stones & Soulstones."
        },
        new TimerEventItem
        {
            Id = "tmr-nahma",
            MobCode = 2600084,
            Name = "Guardian Lord Nahma",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 21,
            MinuteOfHour = 0,
            DaysOfWeek = new List<int> { 5, 0 }, // Fri & Sun
            DurationMinutes = 45,
            AlertEnabled = true,
            Favorite = true,
            Color = "#fb923c",
            Notes = "Fri & Sun 21:00 UTC — Premier PvPvE Abyss World Boss at Middle Reshanta. Drops Heroic Gear & Stigma Shards."
        },
        new TimerEventItem
        {
            Id = "tmr-wb-enraged-nahma",
            MobCode = 2600150,
            Name = "Enraged Guardian Lord Nahma",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 22,
            MinuteOfHour = 0,
            DaysOfWeek = new List<int> { 6, 0 }, // Sat & Sun Weekend Surge
            DurationMinutes = 45,
            AlertEnabled = true,
            Favorite = true,
            Color = "#ef4444",
            Notes = "Weekend Surge (Sat & Sun 22:00 UTC) — Awakened Nahma World Boss with top-tier Heroic loot & Amplify Stones."
        },
        new TimerEventItem
        {
            Id = "tmr-wb-prasada",
            MobCode = 2600387,
            Name = "Guardian Lord Prasada",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 20,
            MinuteOfHour = 0,
            DaysOfWeek = new List<int> { 2, 4, 6 }, // Tue, Thu, Sat
            DurationMinutes = 40,
            AlertEnabled = true,
            Favorite = true,
            Color = "#f59e0b",
            Notes = "Tue / Thu / Sat 20:00 UTC — Upper Abyss World Boss. Drops Heroic Armor, Abyssal Soulstones & Empyrean Traces."
        },
        new TimerEventItem
        {
            Id = "tmr-wb-argo",
            MobCode = 2600068,
            Name = "Argo, the Spirit King",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "interval_hours",
            IntervalHours = 6,
            AnchorHourUtc = 3,
            MinuteOfHour = 0,
            DurationMinutes = 35,
            AlertEnabled = false,
            Favorite = false,
            Color = "#38bdf8",
            Notes = "Every 6h (35m) — Elemental Abyss World Boss. Drops Heroic Spellbooks/Orbs, Soulstones & Spirit Essences."
        },
        new TimerEventItem
        {
            Id = "tmr-wb-executor-tamasa",
            MobCode = 2600096,
            Name = "Executor Tamasa",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 21,
            MinuteOfHour = 30,
            DaysOfWeek = new List<int> { 4, 6 }, // Thu & Sat
            DurationMinutes = 45,
            AlertEnabled = false,
            Favorite = false,
            Color = "#f43f5e",
            Notes = "Thu & Sat 21:30 UTC — Abyss Artifact Siege Executor Boss (Tamasa). Drops Siege Medals, Heroic Gear & AP."
        },
        new TimerEventItem
        {
            Id = "tmr-wb-executor-argo",
            MobCode = 2600097,
            Name = "Executor Argo",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 21,
            MinuteOfHour = 30,
            DaysOfWeek = new List<int> { 4, 6 }, // Thu & Sat
            DurationMinutes = 45,
            AlertEnabled = false,
            Favorite = false,
            Color = "#e879f9",
            Notes = "Thu & Sat 21:30 UTC — Abyss Artifact Siege Executor Boss (Argo). Drops Siege Medals, Soulstones & AP."
        },
        new TimerEventItem
        {
            Id = "tmr-wb-executor-kaira",
            MobCode = 2600098,
            Name = "Executor Kaira",
            Category = "WorldBoss",
            Zone = "The Abyss (Reshanta)",
            ScheduleType = "weekly_utc",
            AnchorHourUtc = 21,
            MinuteOfHour = 30,
            DaysOfWeek = new List<int> { 4, 6 }, // Thu & Sat
            DurationMinutes = 45,
            AlertEnabled = false,
            Favorite = false,
            Color = "#818cf8",
            Notes = "Thu & Sat 21:30 UTC — Abyss Artifact Siege Executor Boss (Kaira). Drops Siege Medals, Amplify Stones & AP."
        },

        // ==================== OFFICIAL VERTERON (ELYOS) INDIVIDUAL FIELD BOSSES (FieldBoss — 24) ====================
        CreateFieldBossTimer(2100003, "Neikel of the East", "Verteron (Elyos)", 3, 0, 0, "#38bdf8"),
        CreateFieldBossTimer(2100040, "Rotten Kutar", "Verteron (Elyos)", 3, 0, 15, "#38bdf8"),
        CreateFieldBossTimer(2100050, "Kernon of the West", "Verteron (Elyos)", 3, 0, 30, "#38bdf8"),
        CreateFieldBossTimer(2100076, "Kusan the Mad Gladiator", "Verteron (Elyos)", 4, 0, 45, "#0ea5e9"),
        CreateFieldBossTimer(2100077, "Ritualist Garshim", "Verteron (Elyos)", 4, 1, 0, "#0ea5e9"),
        CreateFieldBossTimer(2100079, "Bodyguard Teegant", "Verteron (Elyos)", 4, 1, 15, "#0ea5e9"),
        CreateFieldBossTimer(2100141, "Blooming Korin", "Verteron (Elyos)", 3, 1, 30, "#38bdf8"),
        CreateFieldBossTimer(2100177, "Furious Saursus", "Verteron (Elyos)", 4, 1, 45, "#0ea5e9"),
        CreateFieldBossTimer(2100178, "Bloodfang Pnyn", "Verteron (Elyos)", 4, 2, 0, "#0ea5e9"),
        CreateFieldBossTimer(2100582, "Heretic Layla", "Verteron (Elyos)", 4, 2, 15, "#2dd4bf"),
        CreateFieldBossTimer(2100617, "Black Tentacle Lawa", "Verteron (Elyos)", 4, 2, 30, "#2dd4bf"),
        CreateFieldBossTimer(2100661, "Phantasm Kasia", "Verteron (Elyos)", 4, 2, 45, "#2dd4bf"),
        CreateFieldBossTimer(2100708, "Centurion Demiros", "Verteron (Elyos)", 4, 3, 0, "#2dd4bf"),
        CreateFieldBossTimer(2100718, "Divine Ansas", "Verteron (Elyos)", 4, 3, 15, "#facc15"),
        CreateFieldBossTimer(2100876, "Harvest Manager Moshav", "Verteron (Elyos)", 4, 3, 30, "#facc15"),
        CreateFieldBossTimer(2100877, "Sentinel K'nash", "Verteron (Elyos)", 4, 3, 45, "#facc15"),
        CreateFieldBossTimer(2100988, "Scholar Aulla", "Verteron (Elyos)", 4, 0, 20, "#60a5fa"),
        CreateFieldBossTimer(2100989, "Forest Warrior Aullamu", "Verteron (Elyos)", 4, 0, 40, "#60a5fa"),
        CreateFieldBossTimer(2100991, "Chaser Taulo", "Verteron (Elyos)", 4, 1, 10, "#60a5fa"),
        CreateFieldBossTimer(2101016, "Researcher Setram", "Verteron (Elyos)", 4, 1, 40, "#60a5fa"),
        CreateFieldBossTimer(2101074, "Eternal Gartua", "Verteron (Elyos)", 11, 2, 0, "#ef4444", favorite: true),
        CreateFieldBossTimer(2101120, "Silent Dartan", "Verteron (Elyos)", 8, 3, 0, "#6366f1"),
        CreateFieldBossTimer(2101122, "Soul Ruler Kashapa", "Verteron (Elyos)", 8, 4, 0, "#c084fc"),
        CreateFieldBossTimer(2101131, "High Commander Lagta", "Verteron (Elyos)", 11, 5, 0, "#dc2626", favorite: true),

        // ==================== OFFICIAL ALTGARD (ASMODIAN) INDIVIDUAL FIELD BOSSES (FieldBoss — 24) ====================
        CreateFieldBossTimer(2400017, "Melted Danar", "Altgard (Asmodian)", 3, 0, 5, "#f97316"),
        CreateFieldBossTimer(2400074, "Black Warrior Aed", "Altgard (Asmodian)", 3, 0, 20, "#f97316"),
        CreateFieldBossTimer(2400140, "Faithful Rajit", "Altgard (Asmodian)", 3, 0, 35, "#f97316"),
        CreateFieldBossTimer(2400141, "Berserker Vargor", "Altgard (Asmodian)", 3, 0, 50, "#fb923c"),
        CreateFieldBossTimer(2400212, "Predator Garsan", "Altgard (Asmodian)", 4, 1, 5, "#fb923c"),
        CreateFieldBossTimer(2400223, "Blood Warrior Lannar", "Altgard (Asmodian)", 4, 1, 20, "#fb923c"),
        CreateFieldBossTimer(2400274, "Deceiver Trid", "Altgard (Asmodian)", 4, 1, 35, "#fb923c"),
        CreateFieldBossTimer(2400335, "Blue Wave Kelpina", "Altgard (Asmodian)", 4, 1, 50, "#a855f7"),
        CreateFieldBossTimer(2400353, "High Overseer Nutah", "Altgard (Asmodian)", 4, 2, 5, "#a855f7"),
        CreateFieldBossTimer(2400358, "Advisor Resana", "Altgard (Asmodian)", 4, 2, 20, "#a855f7"),
        CreateFieldBossTimer(2400419, "Special Operations Leader Linx", "Altgard (Asmodian)", 4, 2, 35, "#a855f7"),
        CreateFieldBossTimer(2400424, "Desecrator Newbold", "Altgard (Asmodian)", 3, 0, 15, "#f97316", favorite: true),
        CreateFieldBossTimer(2400425, "Specter Archon Axios", "Altgard (Asmodian)", 3, 1, 0, "#a855f7", favorite: true),
        CreateFieldBossTimer(2400474, "Addicted Hardirun", "Altgard (Asmodian)", 4, 2, 50, "#f43f5e"),
        CreateFieldBossTimer(2400504, "Executioner Barthien", "Altgard (Asmodian)", 4, 3, 5, "#f43f5e"),
        CreateFieldBossTimer(2400593, "Drakan Battalion Weapon Guruta", "Altgard (Asmodian)", 4, 3, 20, "#f43f5e"),
        CreateFieldBossTimer(2400607, "Veteran Shujakan", "Altgard (Asmodian)", 4, 3, 35, "#f43f5e"),
        CreateFieldBossTimer(2400608, "Visionary Karuka", "Altgard (Asmodian)", 4, 3, 50, "#e879f9"),
        CreateFieldBossTimer(2400659, "Dark Shadow Vishwada", "Altgard (Asmodian)", 4, 2, 0, "#8b5cf6"),
        CreateFieldBossTimer(2400709, "Sharp Shylak", "Altgard (Asmodian)", 4, 2, 40, "#e879f9"),
        CreateFieldBossTimer(2400800, "Immortal Gartua", "Altgard (Asmodian)", 11, 2, 0, "#ef4444", favorite: true),
        CreateFieldBossTimer(2400853, "High Commander Lagta (Altgard)", "Altgard (Asmodian)", 11, 5, 0, "#dc2626", favorite: true),
        CreateFieldBossTimer(2400854, "Soul Ruler Kashapa (Altgard)", "Altgard (Asmodian)", 8, 3, 0, "#c084fc"),
        CreateFieldBossTimer(2400855, "Silent Dartan (Altgard)", "Altgard (Asmodian)", 8, 4, 0, "#6366f1")
    };

    private static TimerEventItem CreateFieldBossTimer(
        int mobCode,
        string name,
        string zone,
        int intervalHours,
        int anchorHourUtc,
        int minuteOfHour,
        string color,
        bool favorite = false)
    {
        var tierNote = intervalHours >= 11
            ? $"{intervalHours}h respawn on death — Endgame {zone} Field Boss (ID {mobCode}). Drops Heroic Gear, Amplify Stones & Theostones. Auto-syncs live via Npcap."
            : intervalHours >= 8
                ? $"{intervalHours}h respawn on death — Major {zone} Field Boss (ID {mobCode}). Drops Heroic Weapons/Jewelry, Soulstones & Soul Codex. Auto-syncs live via Npcap."
                : $"~{intervalHours}h respawn on death — Official {zone} Field Boss (ID {mobCode}). Drops Unique/Heroic Gear, Manastones & Arcana Cards. Auto-syncs live via Npcap.";

        return new TimerEventItem
        {
            Id = $"tmr-fb-{mobCode}",
            MobCode = mobCode,
            Name = name,
            Category = "FieldBoss",
            Zone = zone,
            ScheduleType = "interval_hours",
            IntervalHours = intervalHours,
            AnchorHourUtc = anchorHourUtc,
            MinuteOfHour = minuteOfHour,
            DurationMinutes = intervalHours >= 8 ? 30 : 20,
            AlertEnabled = favorite,
            Favorite = favorite,
            Color = color,
            Notes = tierNote
        };
    }

    public static ChecklistState CreateDefaultChecklists() =>
        TimerChecklistService.CreateDefaultEndgameChecklists();

    public static List<BuildPlan> CreateDefaultBuilds() => new();

    public static List<GameDataEntryDto> CreateDefaultGameData() => new()
    {
        // Items & Progression Materials (11)
        new() { Id = "itm-ludra-book", Name = "Ludra's Abyssal Spellbook", Category = "item", SubCategory = "Weapon (Spellbook)", Rarity = "Heroic", Description = "Endgame-Zauberbuch aus Abyssal Forge: Ludra. Bis +15 verstärkbar und über Amplify Stones erweiterbar.", Stats = new() { ["ItemLevel"] = "620", ["MaxEnhance"] = "+15 (Amplify)", ["MagicAttack"] = "+1,480", ["Sockets"] = "4x Manastone" }, Source = "builtin" },
        new() { Id = "itm-ludra-cestus", Name = "Ludra's Forged Cestus", Category = "item", SubCategory = "Weapon (Gauntlets)", Rarity = "Heroic", Description = "Geschmiedete Sanctuary-Kampfhandschuhe mit hohem PvE/PvP-Potential-Bonus.", Stats = new() { ["ItemLevel"] = "620", ["MaxEnhance"] = "+15 (Amplify)", ["PhysicalAttack"] = "+1,390", ["Sockets"] = "4x Manastone" }, Source = "builtin" },
        new() { Id = "itm-kaira-greatsword", Name = "Kaira's Chaotic Greatsword", Category = "item", SubCategory = "Weapon (Greatsword)", Rarity = "Heroic", Description = "Zweihandschwert von Watcher Kaira für Gladiator & Templar mit Soul-Binding-Synergie.", Stats = new() { ["ItemLevel"] = "615", ["MaxEnhance"] = "+15 (Amplify)", ["PhysicalAttack"] = "+1,520", ["Accuracy"] = "+260" }, Source = "builtin" },
        new() { Id = "itm-nahma-mace", Name = "Nahma's Radiant Warhammer", Category = "item", SubCategory = "Weapon (Mace)", Rarity = "Heroic", Description = "Heil-Streitkolben von Guardian Lord Nahma für Cleric & Chanter.", Stats = new() { ["ItemLevel"] = "615", ["MaxEnhance"] = "+15 (Amplify)", ["HealingBoost"] = "+340", ["MagicAttack"] = "+1,140" }, Source = "builtin" },
        new() { Id = "itm-temple-bow", Name = "Submerged Temple Longbow", Category = "item", SubCategory = "Weapon (Bow)", Rarity = "Unique", Description = "Transcendence-Langbogen aus dem Submerged Life Temple mit hohem Crit-Wert.", Stats = new() { ["ItemLevel"] = "595", ["MaxEnhance"] = "+15", ["PhysicalAttack"] = "+1,210", ["CritStrike"] = "+275" }, Source = "builtin" },
        new() { Id = "itm-amplify-stone", Name = "Amplify Stone (Heroic)", Category = "item", SubCategory = "Enhancement Material", Rarity = "Heroic", Description = "Wird für Amplification-Stufen nach +15 Enhancement auf Heroic-Ausrüstung benötigt.", Stats = new() { ["Usage"] = "Post-+15 Amplification", ["DropSource"] = "Abyssal Forge / World Boss" }, Source = "builtin" },
        new() { Id = "itm-potential-stone", Name = "Potential Stone (PvE / PvP)", Category = "item", SubCategory = "Progression Material", Rarity = "Unique", Description = "Schaltet PvE- oder PvP-Potential-Boni auf Waffen, Rüstungen und Accessoires frei.", Stats = new() { ["Usage"] = "Potential Roll", ["DropSource"] = "Transcendence / Arena of Tactics" }, Source = "builtin" },
        new() { Id = "itm-soul-codex", Name = "Soul Codex: Sync Resonance", Category = "item", SubCategory = "Soul Binding", Rarity = "Unique", Description = "Verstärkt Soul Binding & Sync-Resonanz für zusätzliche Sekundärwerte.", Stats = new() { ["Usage"] = "Soul Sync", ["DropSource"] = "Duty Missions / Sealed Dungeons" }, Source = "builtin" },
        new() { Id = "itm-manastone-sup", Name = "Superior Manastone: Crit Strike +28", Category = "item", SubCategory = "Manastone (Weapon/Armor)", Rarity = "Unique", Description = "Sockelstein für Waffen und Rüstungen (Lesser / Intermediate / Superior / Abyssal).", Stats = new() { ["CritStrike"] = "+28", ["SlotType"] = "Weapon & Armor" }, Source = "builtin" },
        new() { Id = "itm-soulstone-abyss", Name = "Abyssal Soulstone: Power +36", Category = "item", SubCategory = "Soulstone (Accessories)", Rarity = "Heroic", Description = "Spezieller Soulstone ausschließlich für Accessoires (Ring, Earring, Necklace, Bracelet).", Stats = new() { ["AttackPower"] = "+36", ["SlotType"] = "Accessories Only" }, Source = "builtin" },
        new() { Id = "itm-empyrean-trace", Name = "Empyrean Trace", Category = "item", SubCategory = "Daevanion Material", Rarity = "Unique", Description = "Schaltet Knoten auf den 6 Empyrean-Lord-Daevanion-Boards (Nezekan, Zikel, Vaizel, Triniel, Azphel, Ariel) frei.", Stats = new() { ["Usage"] = "Daevanion Boards", ["DropSource"] = "Invasions / Duty Missions" }, Source = "builtin" },

        // Skills (7)
        new() { Id = "skl-aether-meteor", Name = "Aether Meteor", Category = "skill", SubCategory = "Sorcerer", Rarity = "Heroic", Description = "Beschwört einen Aether-Kometen auf das Zielgebiet mit massivem Burst-Schaden.", Stats = new() { ["CastTime"] = "2.0s", ["Cooldown"] = "24s", ["Coefficient"] = "485%" }, Source = "builtin" },
        new() { Id = "skl-cleave-zikel", Name = "Cleave of Zikel", Category = "skill", SubCategory = "Gladiator", Rarity = "Heroic", Description = "Mächtiger Rundumschlag mit Blutungseffekt und erhöhtem Boss-Schaden.", Stats = new() { ["CastTime"] = "Instant", ["Cooldown"] = "16s", ["Coefficient"] = "390%" }, Source = "builtin" },
        new() { Id = "skl-shadow-ambush", Name = "Shadow Ambush", Category = "skill", SubCategory = "Assassin", Rarity = "Unique", Description = "Teleportiert hinter das Ziel, betäubt kurzzeitig und erhöht kritische Trefferchance.", Stats = new() { ["CastTime"] = "Instant", ["Cooldown"] = "18s", ["CritBonus"] = "+35%" }, Source = "builtin" },
        new() { Id = "skl-seismic-uppercut", Name = "Seismic Uppercut", Category = "skill", SubCategory = "Brawler", Rarity = "Unique", Description = "Wuchtiger Aufwärtshaken, der Gegner hochschleudert und Rüstung senkt.", Stats = new() { ["CastTime"] = "Instant", ["Cooldown"] = "14s", ["ArmorShred"] = "-18%" }, Source = "builtin" },
        new() { Id = "skl-spirit-ruin", Name = "Spirit Ruin", Category = "skill", SubCategory = "Spiritmaster", Rarity = "Heroic", Description = "Entlädt gebündelte Elementarenergie über den Beschwörungsgeist mit DoT-Explosion.", Stats = new() { ["CastTime"] = "1.5s", ["Cooldown"] = "20s", ["Debuff"] = "Elemental Vuln -12%" }, Source = "builtin" },
        new() { Id = "skl-aegis-ariel", Name = "Aegis of Ariel", Category = "skill", SubCategory = "Cleric", Rarity = "Heroic", Description = "Schützt die gesamte Gruppe mit einer Lichtbarriere und heilt über 8 Sekunden.", Stats = new() { ["CastTime"] = "1.0s", ["Cooldown"] = "60s", ["Shield"] = "18,000 HP" }, Source = "builtin" },
        new() { Id = "skl-mantra-victory", Name = "Mantra of Victory", Category = "skill", SubCategory = "Chanter", Rarity = "Unique", Description = "Stärkt Angriffskraft, Angriffsgeschwindigkeit und Crit-Rate der gesamten Gruppe.", Stats = new() { ["CastTime"] = "Instant", ["Cooldown"] = "45s", ["PartyBuff"] = "+15% ATK / +10% Speed" }, Source = "builtin" },

        // Stigmas (6)
        new() { Id = "stg-boon-quick", Name = "Boon of Quickness", Category = "stigma", SubCategory = "Sorcerer", Rarity = "Heroic", Description = "Reduziert die Zauberzeit aller Skills 15 Sekunden lang um 40% (benötigt Stigma Shards).", Stats = new() { ["CastSpeed"] = "+40%", ["Duration"] = "15s", ["Cooldown"] = "120s" }, Source = "builtin" },
        new() { Id = "stg-fist-azphel", Name = "Fist of Azphel", Category = "stigma", SubCategory = "Brawler", Rarity = "Heroic", Description = "Entfesselt eine 5-fach Kombo mit garantierter Schockwelle am letzten Treffer.", Stats = new() { ["Hits"] = "5", ["Cooldown"] = "30s", ["PvPBonus"] = "+20%" }, Source = "builtin" },
        new() { Id = "stg-empyrean-armor", Name = "Empyrean Armor", Category = "stigma", SubCategory = "Templar", Rarity = "Heroic", Description = "Erhöht maximale HP um 35% und reduziert eingehenden Sanctuary-Raid-Schaden.", Stats = new() { ["MaxHP"] = "+35%", ["DmgRed"] = "15%", ["Duration"] = "20s" }, Source = "builtin" },
        new() { Id = "stg-sympathetic-mind", Name = "Sympathetic Mind", Category = "stigma", SubCategory = "Spiritmaster", Rarity = "Unique", Description = "Synchronisiert den Geist mit dem Spiritmaster und erhöht Magieschaden drastisch.", Stats = new() { ["MagicBoost"] = "+24%", ["Duration"] = "18s", ["Cooldown"] = "60s" }, Source = "builtin" },
        new() { Id = "stg-word-quickness", Name = "Word of Quickness", Category = "stigma", SubCategory = "Chanter", Rarity = "Heroic", Description = "Gruppen-Burst-Buff für Raid-Phasen in Abyssal Forge: Ludra.", Stats = new() { ["CastAttackSpeed"] = "+25%", ["Duration"] = "15s", ["Cooldown"] = "120s" }, Source = "builtin" },
        new() { Id = "stg-focused-shots", Name = "Focused Shots", Category = "stigma", SubCategory = "Ranger", Rarity = "Unique", Description = "Verstärkt die nächsten 4 Bogenschüsse um 30% Bonusschaden.", Stats = new() { ["BonusDamage"] = "+30%", ["Charges"] = "4", ["Cooldown"] = "25s" }, Source = "builtin" },

        // Bosses (6)
        new() { Id = "bos-ludra", Name = "Ludra (Abyssal Forge)", Category = "boss", SubCategory = "10-Player Sanctuary Final Boss", Rarity = "Heroic", Description = "Endboss von Abyssal Forge: Ludra. Mehrphasiger Sanctuary-Kampf mit Schmiedefeuer-Wellen und DPS-Checks.", Stats = new() { ["Level"] = "65", ["HP"] = "72,000,000", ["PartySize"] = "10", ["Drops"] = "Ludra Heroic Weapons & Amplify Stones" }, Source = "builtin" },
        new() { Id = "bos-rahu", Name = "Rahu (Abyssal Forge)", Category = "boss", SubCategory = "10-Player Sanctuary Boss I", Rarity = "Heroic", Description = "Erster Wächter der Abyssal Forge. Erfordert koordinierte Tank-Swaps und Riss-Kontrolle.", Stats = new() { ["Level"] = "64", ["HP"] = "48,000,000", ["PartySize"] = "10", ["Drops"] = "Heroic Armor & Potential Stones" }, Source = "builtin" },
        new() { Id = "bos-ketu", Name = "Ketu (Abyssal Forge)", Category = "boss", SubCategory = "10-Player Sanctuary Boss II", Rarity = "Heroic", Description = "Zweiter Boss der Abyssal Forge. Wirkt Eclipse-Debuffs, die von Cleric/Chanter gereinigt werden müssen.", Stats = new() { ["Level"] = "64", ["HP"] = "55,000,000", ["PartySize"] = "10", ["Drops"] = "Abyssal Soulstones & Heroic Gear" }, Source = "builtin" },
        new() { Id = "bos-kaira", Name = "Watcher Kaira", Category = "boss", SubCategory = "World Boss (Chaotic Lower Reshanta)", Rarity = "Heroic", Description = "World Boss in Chaotic Lower Reshanta. Wirkt Aether-Ring-AoEs bei 75%, 50% und 25% HP.", Stats = new() { ["Level"] = "62", ["HP"] = "42,500,000", ["Respawn"] = "Alle 4 Std.", ["Drops"] = "Kaira Heroic Gear & Amplify Stones" }, Source = "builtin" },
        new() { Id = "bos-nahma", Name = "Guardian Lord Nahma", Category = "boss", SubCategory = "Field Boss (Middle Reshanta)", Rarity = "Heroic", Description = "Mächtiger PvPvE Field Boss im Mittleren Reshanta. Hohe Fraktionskämpfe um den Kill-Credit.", Stats = new() { ["Level"] = "63", ["HP"] = "56,000,000", ["Respawn"] = "Alle 6 Std.", ["Drops"] = "Nahma Warhammer & Stigma Shards" }, Source = "builtin" },
        new() { Id = "bos-submerged", Name = "Tidebound Warden (Submerged Life Temple)", Category = "boss", SubCategory = "Expedition / Transcendence Boss", Rarity = "Unique", Description = "Endboss des Submerged Life Temple (Exploration / Conquest / Transcendence).", Stats = new() { ["Level"] = "61", ["HP"] = "26,500,000", ["Modes"] = "Conquest / Transcendence", ["Drops"] = "Unique Weapons & Soul Codex" }, Source = "builtin" }
    };
}
