using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

public sealed class CommunityStatsService
{
    private const string FileName = "community-logs.json";

    private readonly ConfigStore _store;
    private readonly KiskApiService? _kisk;
    private readonly SpecialtyTrackerService? _specialties;

    public CommunityStatsService(
        ConfigStore store,
        CombatEngineService combat,
        KiskApiService? kisk = null,
        SpecialtyTrackerService? specialties = null)
    {
        _store = store;
        _kisk = kisk;
        _specialties = specialties;
        combat.EncounterArchived += OnEncounterArchived;
        _ = _store.Read(FileName, CreateBaselineLogs);
    }

    private void OnEncounterArchived(EncounterSummaryDto summary)
    {
        if (summary.IsDummy || summary.Combatants.Count == 0)
            return;

        // Local encounters are already stored in combat-history.json and merged live in GetMetaReport
        // Keep community-logs.json cleanly separated for imported/community baseline logs.
    }

    public CommunityMetaReportDto GetMetaReport(string? bossFilter = "all")
    {
        var filter = string.IsNullOrWhiteSpace(bossFilter) ? "all" : bossFilter.Trim();

        var communityLogs = _store.Read(FileName, CreateBaselineLogs);
        var localLogs = _store.GetCombatHistory();

        var combined = new Dictionary<string, EncounterSummaryDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var log in communityLogs)
        {
            if (log is not null && !string.IsNullOrWhiteSpace(log.Id))
                combined[log.Id] = log;
        }
        foreach (var log in localLogs)
        {
            if (log is not null && !string.IsNullOrWhiteSpace(log.Id))
                combined[log.Id] = log;
        }

        var nonDummyLogs = combined.Values
            .Where(e => !e.IsDummy && e.Combatants is { Count: > 0 })
            .ToList();

        var availableBosses = nonDummyLogs
            .Select(e => !string.IsNullOrWhiteSpace(e.BossName) ? e.BossName : (e.EncounterName ?? ""))
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var matchingLogs = string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase)
            ? nonDummyLogs
            : nonDummyLogs.Where(e =>
                string.Equals(e.BossName, filter, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.EncounterName, filter, StringComparison.OrdinalIgnoreCase) ||
                (e.BossName ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                (e.EncounterName ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                (e.InstanceName ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase))
              .ToList();

        var classSamples = new Dictionary<string, List<double>>(StringComparer.OrdinalIgnoreCase);
        int totalSamples = 0;

        foreach (var enc in matchingLogs)
        {
            foreach (var c in enc.Combatants)
            {
                if (c.Dps <= 0 || string.IsNullOrWhiteSpace(c.ClassName))
                    continue;
                var cls = NormalizeClassName(c.ClassName);
                if (!classSamples.TryGetValue(cls, out var list))
                {
                    list = new List<double>();
                    classSamples[cls] = list;
                }
                list.Add(c.Dps);
                totalSamples++;
            }
        }

        var rawStats = classSamples
            .Select(kv => new ClassMetaStatDto
            {
                ClassName = kv.Key,
                AvgDps = Math.Round(kv.Value.Average(), 1),
                TopDps = Math.Round(kv.Value.Max(), 1),
                SampleCount = kv.Value.Count,
                PlayRatePercent = totalSamples > 0 ? Math.Round(kv.Value.Count * 100.0 / totalSamples, 1) : 0
            })
            .OrderByDescending(s => s.AvgDps)
            .ToList();

        double maxAvg = rawStats.Count > 0 ? rawStats[0].AvgDps : 0;
        foreach (var stat in rawStats)
        {
            stat.RelativeDpsPercent = maxAvg > 0
                ? Math.Round(stat.AvgDps * 100.0 / maxAvg, 1)
                : 0;
        }

        return new CommunityMetaReportDto
        {
            BossFilter = filter,
            TotalLogsAnalyzed = matchingLogs.Count,
            AvailableBosses = availableBosses,
            ClassStats = rawStats
        };
    }

    public async Task<object> GetEnrichedMetaReportAsync(
        string? bossFilter = "all",
        string? region = null,
        string? server = null,
        string? className = null,
        CancellationToken ct = default)
    {
        var localReport = GetMetaReport(bossFilter);
        KiskMetaOverviewDto? kiskMeta = null;
        List<KiskBattleSummaryDto>? recentBattles = null;
        ClassSpecialtyMetaDto? specialtyMeta = _specialties?.GetClassSpecialtyMeta(className);

        if (_kisk is not null)
        {
            var effectiveRegion = string.IsNullOrWhiteSpace(region)
                ? _store.GetSettings().DefaultRegion
                : region;
            kiskMeta = await _kisk.GetMetaOverviewAsync(effectiveRegion, server, ct).ConfigureAwait(false);
            recentBattles = await _kisk.GetRecentBattlesAsync(effectiveRegion, server, 7, ct).ConfigureAwait(false);
        }

        return new
        {
            report = localReport,
            kiskMeta,
            recentBattles = recentBattles ?? new List<KiskBattleSummaryDto>(),
            specialtyMeta,
            source = KiskApiService.AttributionText,
            sourceUrl = KiskApiService.AttributionUrl
        };
    }

    public object ImportLogs(List<EncounterSummaryDto>? logs)
    {
        if (logs is null || logs.Count == 0)
        {
            return new
            {
                ok = false,
                importedCount = 0,
                message = "Keine gültigen Combat-Logs zum Import übergeben.",
                report = GetMetaReport("all")
            };
        }

        int imported = 0;
        _store.Update(FileName, CreateBaselineLogs, current =>
        {
            var map = new Dictionary<string, EncounterSummaryDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in current)
            {
                if (item is not null && !string.IsNullOrWhiteSpace(item.Id))
                    map[item.Id] = item;
            }
            foreach (var log in logs)
            {
                if (log is null || log.Combatants is null || log.Combatants.Count == 0)
                    continue;
                if (string.IsNullOrWhiteSpace(log.Id))
                    log.Id = "imp-" + Guid.NewGuid().ToString("N")[..8];
                if (string.IsNullOrWhiteSpace(log.BossName))
                    log.BossName = string.IsNullOrWhiteSpace(log.EncounterName) ? "Imported Boss" : log.EncounterName;
                if (string.IsNullOrWhiteSpace(log.InstanceName))
                    log.InstanceName = "Community Import";
                map[log.Id] = log;
                imported++;
            }
            return map.Values.OrderByDescending(x => x.TimestampUtc).Take(250).ToList();
        });

        return new
        {
            ok = imported > 0,
            importedCount = imported,
            message = imported > 0
                ? $"{imported} Combat-Log(s) erfolgreich in Community Meta importiert."
                : "Keine verwertbaren Combatants in den Logs gefunden.",
            report = GetMetaReport("all")
        };
    }

    private static string NormalizeClassName(string cls) => cls.Trim().ToLowerInvariant() switch
    {
        "elementalist" => "Spiritmaster",
        "fighter" => "Brawler",
        "gladiator" => "Gladiator",
        "templar" => "Templar",
        "assassin" => "Assassin",
        "ranger" => "Ranger",
        "sorcerer" => "Sorcerer",
        "spiritmaster" => "Spiritmaster",
        "cleric" => "Cleric",
        "chanter" => "Chanter",
        "brawler" => "Brawler",
        _ => cls.Trim()
    };

    private static List<EncounterSummaryDto> CreateBaselineLogs()
    {
        var now = DateTime.UtcNow;
        return new List<EncounterSummaryDto>
        {
            MakeSeed("seed-ludra-1", "Abyssal Forge (10-Player Sanctuary)", "Ludra, Sovereign of the Forge", "#ef4444", now.AddHours(-6), 245,
                ("Gladiator", 98400), ("Assassin", 104200), ("Sorcerer", 101800), ("Ranger", 96500),
                ("Brawler", 95100), ("Spiritmaster", 92800), ("Gladiator", 94200), ("Templar", 48600),
                ("Chanter", 54100), ("Cleric", 31200)),
            MakeSeed("seed-ludra-2", "Abyssal Forge (10-Player Sanctuary)", "Ludra, Sovereign of the Forge", "#ef4444", now.AddHours(-12), 232,
                ("Sorcerer", 106900), ("Assassin", 101400), ("Gladiator", 100200), ("Brawler", 97400),
                ("Ranger", 94800), ("Spiritmaster", 95200), ("Assassin", 99100), ("Templar", 51200),
                ("Chanter", 56800), ("Cleric", 29800)),
            MakeSeed("seed-kaira-1", "Chaotic Lower Reshanta (World Boss)", "Watcher Kaira", "#a855f7", now.AddHours(-4), 178,
                ("Ranger", 91400), ("Sorcerer", 94600), ("Gladiator", 92100), ("Assassin", 89800),
                ("Brawler", 88900), ("Spiritmaster", 90400), ("Templar", 45800), ("Chanter", 51200), ("Cleric", 27400)),
            MakeSeed("seed-nahma-1", "Middle Reshanta — Aether Spire (World Boss)", "Guardian Lord Nahma", "#f59e0b", now.AddHours(-9), 205,
                ("Gladiator", 96200), ("Brawler", 94300), ("Sorcerer", 95800), ("Assassin", 97200),
                ("Ranger", 92600), ("Spiritmaster", 89700), ("Templar", 49100), ("Chanter", 53400), ("Cleric", 28900)),
            MakeSeed("seed-submerged-1", "Submerged Life Temple (Expedition / Transcendence)", "Tidebound Warden", "#0ea5e9", now.AddHours(-2), 118,
                ("Gladiator", 88400), ("Sorcerer", 91200), ("Chanter", 49500), ("Cleric", 26800)),
            MakeSeed("seed-submerged-2", "Submerged Life Temple (Expedition / Transcendence)", "Tidebound Warden", "#0ea5e9", now.AddHours(-16), 112,
                ("Assassin", 93600), ("Ranger", 89900), ("Templar", 44200), ("Cleric", 28100)),
            MakeSeed("seed-draupnir-1", "Draupnir Cave (Transcendence)", "Commander Bakarma", "#6366f1", now.AddHours(-20), 146,
                ("Brawler", 91800), ("Spiritmaster", 89400), ("Gladiator", 93500), ("Cleric", 30400))
        };
    }

    private static EncounterSummaryDto MakeSeed(
        string id,
        string instanceName,
        string bossName,
        string bannerColor,
        DateTime ts,
        double durationSec,
        params (string ClassName, double Dps)[] entries)
    {
        long totalDmg = entries.Sum(e => (long)(e.Dps * durationSec));
        var combatants = entries.Select((e, idx) => new CombatantDto
        {
            Id = $"{id}-p{idx + 1}",
            Name = $"{e.ClassName} #{idx + 1}",
            ClassName = e.ClassName,
            Role = e.ClassName == "Templar" ? "Tank" : e.ClassName == "Cleric" ? "Healer" : e.ClassName == "Chanter" ? "Support" : "DPS",
            TotalDamage = (long)(e.Dps * durationSec),
            Dps = e.Dps,
            DamageSharePercent = totalDmg > 0 ? Math.Round(e.Dps * durationSec * 100.0 / totalDmg, 1) : 0,
            CritPercent = e.ClassName is "Assassin" or "Ranger" ? 41.5 : 34.0
        }).OrderByDescending(c => c.Dps).ToList();

        var top = combatants[0];
        return new EncounterSummaryDto
        {
            Id = id,
            EncounterName = bossName,
            InstanceName = instanceName,
            BossName = bossName,
            BannerColor = bannerColor,
            IsDummy = false,
            TimestampUtc = ts.ToString("O"),
            Mode = "community-baseline",
            DurationSeconds = durationSec,
            PartyTotalDamage = totalDmg,
            PartyDps = Math.Round(entries.Sum(e => e.Dps), 1),
            TopPlayerName = top.Name,
            TopPlayerClass = top.ClassName,
            TopPlayerDps = top.Dps,
            Combatants = combatants
        };
    }
}
