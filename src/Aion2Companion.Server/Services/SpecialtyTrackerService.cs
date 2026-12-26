using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services
{
public sealed class SpecialtyTrackerService : IDisposable
{
    private const string StoreFileName = "observed-specialties.json";
    private const int MaxStoredPlayers = 500;
    private const int MaxSkillsPerPlayer = 48;

    private readonly ConfigStore _store;
    private readonly Aion2CatalogService _catalog;
    private readonly object _sync = new();
    private readonly Timer _flushTimer;

    private ObservedSpecialtiesStoreModel _state;
    private volatile bool _dirty;

    private sealed class ObservedSpecialtiesStoreModel
    {
        public int SchemaVersion { get; set; } = 2;
        public string UpdatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public HashSet<string> SeededEncounterIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, PlayerObservedRecord> Players { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class PlayerObservedRecord
    {
        public string PlayerName { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string FirstSeenUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public string LastSeenUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public int TotalSkillEvents { get; set; }
        public Dictionary<int, SkillObservedRecord> Skills { get; set; } = new();
    }

    private sealed class SkillObservedRecord
    {
        public int BaseSkillId { get; set; }
        public string SkillName { get; set; } = "";
        public string ClassName { get; set; } = "";
        public int TotalHits { get; set; }
        public int CritHits { get; set; }
        public int DoubleHits { get; set; }
        public int BackAttackHits { get; set; }
        public int MultihitProcs { get; set; }
        public int MaxMultihitCount { get; set; }
        public int DotProcs { get; set; }
        public string LastObservedUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public string LastSource { get; set; } = "observed-live";
        // Maps encoded specialty combo key (e.g. "1-3-5") -> observation count
        public Dictionary<string, int> ObservedComboCounts { get; set; } = new(StringComparer.Ordinal);
        // Tracks distinct raw sub-codes seen for evidence transparency
        public HashSet<int> ObservedRawCodes { get; set; } = new();
    }

    public SpecialtyTrackerService(ConfigStore store, Aion2CatalogService catalog)
    {
        _store = store;
        _catalog = catalog;
        _state = LoadInitialState();
        SeedFromArchivedHistory();
        _flushTimer = new Timer(_ => FlushIfDirty(), null, TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(6));
    }

    /// <summary>
    /// Idempotently backfills real 8-digit Aion 2 skill codes (CCSS_ABC_V) from saved combat-history.json
    /// and community-logs.json (if present) without overwriting newer live Npcap observations.
    /// </summary>
    public int SeedFromArchivedHistory()
    {
        var allEncounters = new List<EncounterSummaryDto>();

        try
        {
            var combatHistory = _store.GetCombatHistory();
            if (combatHistory is { Count: > 0 })
                allEncounters.AddRange(combatHistory);
        }
        catch
        {
            // Non-fatal startup backfill
        }

        try
        {
            var communityPath = Path.Combine(_store.DataDirectory, "community-logs.json");
            if (File.Exists(communityPath))
            {
                var communityLogs = _store.Read("community-logs.json", () => new List<EncounterSummaryDto>());
                if (communityLogs is { Count: > 0 })
                    allEncounters.AddRange(communityLogs);
            }
        }
        catch
        {
            // Non-fatal startup backfill
        }

        if (allEncounters.Count == 0)
            return 0;

        int seededCount = 0;
        foreach (var enc in allEncounters
            .Where(e => e is not null)
            .OrderBy(e => e.TimestampUtc ?? "", StringComparer.Ordinal))
        {
            if (IngestEncounterSummary(enc, isBackfill: true))
                seededCount++;
        }

        if (seededCount > 0)
            FlushIfDirty();

        return seededCount;
    }

    /// <summary>
    /// Automatically ingests all party/combatant 8-digit skill codes whenever a real combat encounter is archived.
    /// </summary>
    public void RecordEncounterArchived(EncounterSummaryDto? summary)
    {
        if (summary is null)
            return;

        if (IngestEncounterSummary(summary, isBackfill: false))
            FlushIfDirty();
    }

    /// <summary>
    /// Ingests real 8-digit Aion 2 skill codes discovered via external APIs (e.g. kisk.app killmails)
    /// into the persistent specialty database without overwriting fresher live Npcap data.
    /// </summary>
    public int RecordExternalApiSkillCodes(
        string playerName,
        string? className,
        IEnumerable<int>? skillCodes,
        string source = "kisk-api")
    {
        if (string.IsNullOrWhiteSpace(playerName) || skillCodes is null)
            return 0;

        var cleanSource = string.IsNullOrWhiteSpace(source) ? "kisk-api" : source.Trim();
        var expectedClass = NormalizeClassName(className ?? "");
        int recorded = 0;

        foreach (var rawCode in skillCodes)
        {
            if (rawCode <= 0)
                continue;

            int normalizedCode = rawCode >= 100_000_000 ? rawCode / 100 : rawCode;
            if (normalizedCode is < 11_000_000 or > 19_999_999)
                continue;
            if (Aion2CatalogService.IsCrossClassSharedSkill(normalizedCode))
                continue;

            var inferredClass = NormalizeClassName(_catalog.GetClassBySkillCode(normalizedCode) ?? "");
            if (!string.IsNullOrWhiteSpace(expectedClass) &&
                !string.IsNullOrWhiteSpace(inferredClass) &&
                !string.Equals(expectedClass, inferredClass, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var effectiveClass = !string.IsNullOrWhiteSpace(expectedClass) ? expectedClass : inferredClass;
            if (RecordObservedSkillCore(
                playerName,
                effectiveClass,
                normalizedCode,
                skillName: null,
                hitCount: 1,
                critCount: 0,
                doubleCount: 0,
                backAttackCount: 0,
                multihitProcs: 0,
                maxMultihit: 0,
                dotProcs: 0,
                source: cleanSource,
                observedAtUtc: null,
                preserveNewerLive: true,
                avoidDuplicateLiveCount: false))
            {
                recorded++;
            }
        }

        if (recorded > 0)
            FlushIfDirty();

        return recorded;
    }

    private bool IngestEncounterSummary(EncounterSummaryDto summary, bool isBackfill)
    {
        if (summary is null || summary.Combatants is null || summary.Combatants.Count == 0)
            return false;

        if (string.Equals(summary.Mode, "simulator", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(summary.Mode, "community-baseline", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var encKey = !string.IsNullOrWhiteSpace(summary.Id)
            ? summary.Id.Trim()
            : $"{summary.TimestampUtc}|{summary.EncounterName}|{summary.PartyTotalDamage}";

        lock (_sync)
        {
            if (_state.SeededEncounterIds.Contains(encKey))
                return false;
            _state.SeededEncounterIds.Add(encKey);
            if (_state.SeededEncounterIds.Count > 2500)
            {
                // Keep seeded set bounded while preserving recent history
                var trimmed = _state.SeededEncounterIds.Skip(_state.SeededEncounterIds.Count - 2000).ToList();
                _state.SeededEncounterIds = new HashSet<string>(trimmed, StringComparer.OrdinalIgnoreCase);
            }
            _dirty = true;
        }

        var observedAtUtc = !string.IsNullOrWhiteSpace(summary.TimestampUtc)
            ? summary.TimestampUtc
            : DateTime.UtcNow.ToString("O");

        bool anyIngested = false;
        foreach (var c in summary.Combatants)
        {
            if (c is null || string.IsNullOrWhiteSpace(c.Name) || c.TopSkills is null || c.TopSkills.Count == 0)
                continue;

            foreach (var sk in c.TopSkills)
            {
                if (sk is null || sk.SkillCode <= 0)
                    continue;

                int hits = Math.Max(1, sk.Hits);
                int crits = Math.Clamp(sk.Crits, 0, hits);
                int doubles = Math.Clamp(sk.DoubleHits, 0, hits);
                int backs = Math.Clamp(sk.BackAttacks, 0, hits);
                int multihits = Math.Max(0, sk.MultihitCount);

                if (RecordObservedSkillCore(
                    c.Name,
                    c.ClassName,
                    sk.SkillCode,
                    sk.SkillName,
                    hitCount: hits,
                    critCount: crits,
                    doubleCount: doubles,
                    backAttackCount: backs,
                    multihitProcs: multihits > 0 ? Math.Min(hits, multihits) : 0,
                    maxMultihit: multihits > 0 ? 2 : 0,
                    dotProcs: _catalog.IsDotDamageSkill(sk.SkillCode) ? hits : 0,
                    source: "observed-live",
                    observedAtUtc: observedAtUtc,
                    preserveNewerLive: isBackfill,
                    avoidDuplicateLiveCount: !isBackfill))
                {
                    anyIngested = true;
                }
            }
        }

        return anyIngested;
    }

    /// <summary>
    /// Records a real combat skill hit observed via live Npcap packets for ANY player (self, party, or enemy).
    /// Decodes Aion 2's native 8-digit specialty skillCode encoding (CCSS_ABC_V where ABC are 1-based sorted
    /// specialty slots 1..5, verified against Assets/aion2/skills.json) and aggregates combat trait evidence
    /// (Crit, Double, Back Attack, Multi-Hit, DoT).
    /// </summary>
    public void RecordObservedCombatSkill(
        string? playerName,
        string? className,
        int skillCode,
        string? skillName,
        bool isCrit,
        bool isDouble,
        bool isBackAttack,
        int multihitCount,
        bool isDot)
    {
        RecordObservedSkillCore(
            playerName,
            className,
            skillCode,
            skillName,
            hitCount: 1,
            critCount: isCrit ? 1 : 0,
            doubleCount: isDouble ? 1 : 0,
            backAttackCount: isBackAttack ? 1 : 0,
            multihitProcs: multihitCount > 1 ? 1 : 0,
            maxMultihit: multihitCount > 1 ? multihitCount : 0,
            dotProcs: (isDot || _catalog.IsDotDamageSkill(skillCode)) ? 1 : 0,
            source: "observed-live",
            observedAtUtc: null,
            preserveNewerLive: false,
            avoidDuplicateLiveCount: false);
    }

    private bool RecordObservedSkillCore(
        string? playerName,
        string? className,
        int skillCode,
        string? skillName,
        int hitCount,
        int critCount,
        int doubleCount,
        int backAttackCount,
        int multihitProcs,
        int maxMultihit,
        int dotProcs,
        string source,
        string? observedAtUtc,
        bool preserveNewerLive,
        bool avoidDuplicateLiveCount)
    {
        if (skillCode <= 0 || string.IsNullOrWhiteSpace(playerName))
            return false;

        var cleanPlayer = playerName.Trim();
        if (cleanPlayer.Length < 2 ||
            cleanPlayer.StartsWith("Entity#", StringComparison.OrdinalIgnoreCase) ||
            cleanPlayer.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Normalize 9-10 digit DoT/effect codes (e.g. 0x3805) back to 8-digit class skillCode
        int normalizedCode = skillCode >= 100_000_000 ? skillCode / 100 : skillCode;

        // Only track real Aion 2 player class skills (11xxxxxx..19xxxxxx), skip generic mob/auto/shared buff skills
        if (normalizedCode is < 11_000_000 or > 19_999_999)
            return false;
        if (Aion2CatalogService.IsCrossClassSharedSkill(normalizedCode))
            return false;

        int sub = (normalizedCode / 10_000) % 100;
        if (sub <= 0 || sub >= 70) // Exclude mob 00 and passive >=70
            return false;

        int baseSkillId = (normalizedCode / 10_000) * 10_000;
        var inferredClass = _catalog.GetClassBySkillCode(normalizedCode);
        var resolvedClass = NormalizeClassName(!string.IsNullOrWhiteSpace(className) ? className : inferredClass ?? "");
        if (string.IsNullOrWhiteSpace(resolvedClass))
            return false;

        var resolvedSkillName = _catalog.GetSkillName(baseSkillId);
        if (resolvedSkillName.StartsWith("Skill #", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(skillName))
            resolvedSkillName = skillName.Trim();

        // Decode exact Aion 2 specialty slot digits from CCSS_ABC_V
        var decodedSlots = DecodeSpecialtySlotsFromSkillCode(normalizedCode);
        var comboKey = decodedSlots.Count > 0 ? string.Join("-", decodedSlots) : null;
        var effectiveTimeUtc = !string.IsNullOrWhiteSpace(observedAtUtc)
            ? observedAtUtc
            : DateTime.UtcNow.ToString("O");
        var cleanSource = string.IsNullOrWhiteSpace(source) ? "observed-live" : source.Trim();
        int safeHits = Math.Max(1, hitCount);

        lock (_sync)
        {
            if (!_state.Players.TryGetValue(cleanPlayer, out var playerRec))
            {
                playerRec = new PlayerObservedRecord
                {
                    PlayerName = cleanPlayer,
                    ClassName = resolvedClass,
                    FirstSeenUtc = effectiveTimeUtc,
                    LastSeenUtc = effectiveTimeUtc
                };
                _state.Players[cleanPlayer] = playerRec;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(resolvedClass))
                    playerRec.ClassName = resolvedClass;
                if (string.IsNullOrWhiteSpace(playerRec.FirstSeenUtc) ||
                    StringComparer.Ordinal.Compare(effectiveTimeUtc, playerRec.FirstSeenUtc) < 0)
                {
                    playerRec.FirstSeenUtc = effectiveTimeUtc;
                }
                if (string.IsNullOrWhiteSpace(playerRec.LastSeenUtc) ||
                    StringComparer.Ordinal.Compare(effectiveTimeUtc, playerRec.LastSeenUtc) > 0)
                {
                    playerRec.LastSeenUtc = effectiveTimeUtc;
                }
            }

            bool isNewSkill = false;
            if (!playerRec.Skills.TryGetValue(baseSkillId, out var skillRec))
            {
                if (playerRec.Skills.Count >= MaxSkillsPerPlayer)
                {
                    var leastUsed = playerRec.Skills.OrderBy(kv => kv.Value.TotalHits).First().Key;
                    playerRec.Skills.Remove(leastUsed);
                }
                skillRec = new SkillObservedRecord
                {
                    BaseSkillId = baseSkillId,
                    SkillName = resolvedSkillName,
                    ClassName = resolvedClass,
                    LastObservedUtc = effectiveTimeUtc,
                    LastSource = cleanSource
                };
                playerRec.Skills[baseSkillId] = skillRec;
                isNewSkill = true;
            }
            else if (skillRec.SkillName.StartsWith("Skill #", StringComparison.Ordinal) &&
                     !resolvedSkillName.StartsWith("Skill #", StringComparison.Ordinal))
            {
                skillRec.SkillName = resolvedSkillName;
            }

            if (skillRec.ObservedRawCodes.Count < 16)
                skillRec.ObservedRawCodes.Add(normalizedCode);

            bool existingHasDecoded = skillRec.ObservedComboCounts.Count > 0;
            bool existingIsLive = string.Equals(skillRec.LastSource, "observed-live", StringComparison.OrdinalIgnoreCase);
            bool incomingIsExternal = !string.Equals(cleanSource, "observed-live", StringComparison.OrdinalIgnoreCase);
            bool incomingIsOlder = !isNewSkill &&
                !string.IsNullOrWhiteSpace(skillRec.LastObservedUtc) &&
                StringComparer.Ordinal.Compare(effectiveTimeUtc, skillRec.LastObservedUtc) < 0;

            // Never clobber fresher live Npcap specialty observations during historical backfill or external API hydration
            if (preserveNewerLive && !isNewSkill && existingHasDecoded &&
                ((incomingIsExternal && existingIsLive) || incomingIsOlder))
            {
                _dirty = true;
                return false;
            }

            // When archiving an encounter whose hits were already streamed live via LiveCombatEvent,
            // avoid double-counting identical combo hits while still capturing any newly resolved combos/deltas.
            if (avoidDuplicateLiveCount && !isNewSkill && !string.IsNullOrEmpty(comboKey) &&
                skillRec.ObservedComboCounts.TryGetValue(comboKey, out var existingComboHits) &&
                existingComboHits >= safeHits &&
                skillRec.TotalHits >= safeHits)
            {
                if (StringComparer.Ordinal.Compare(effectiveTimeUtc, skillRec.LastObservedUtc) > 0)
                    skillRec.LastObservedUtc = effectiveTimeUtc;
                _dirty = true;
                return true;
            }

            playerRec.TotalSkillEvents += safeHits;
            skillRec.TotalHits += safeHits;
            skillRec.CritHits += Math.Max(0, critCount);
            skillRec.DoubleHits += Math.Max(0, doubleCount);
            skillRec.BackAttackHits += Math.Max(0, backAttackCount);
            if (multihitProcs > 0)
            {
                skillRec.MultihitProcs += multihitProcs;
                if (maxMultihit > skillRec.MaxMultihitCount)
                    skillRec.MaxMultihitCount = maxMultihit;
            }
            if (dotProcs > 0)
                skillRec.DotProcs += dotProcs;

            if (isNewSkill ||
                string.IsNullOrWhiteSpace(skillRec.LastObservedUtc) ||
                StringComparer.Ordinal.Compare(effectiveTimeUtc, skillRec.LastObservedUtc) >= 0)
            {
                skillRec.LastObservedUtc = effectiveTimeUtc;
            }

            if (isNewSkill || !existingIsLive || !incomingIsExternal)
                skillRec.LastSource = cleanSource;

            if (!string.IsNullOrEmpty(comboKey))
            {
                skillRec.ObservedComboCounts.TryGetValue(comboKey, out var cur);
                skillRec.ObservedComboCounts[comboKey] = cur + safeHits;
            }

            if (_state.Players.Count > MaxStoredPlayers)
            {
                TrimOldestPlayersLocked();
            }

            _state.UpdatedAtUtc = DateTime.UtcNow.ToString("O");
            _dirty = true;
            return true;
        }
    }

    public ObservedPlayerSpecialtiesDto GetPlayerSpecialties(string playerName, string? className = null)
    {
        var cleanPlayer = (playerName ?? "").Trim();
        var fallbackClass = NormalizeClassName(className ?? "");

        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(cleanPlayer) || !_state.Players.TryGetValue(cleanPlayer, out var rec))
            {
                return new ObservedPlayerSpecialtiesDto
                {
                    PlayerName = cleanPlayer,
                    ClassName = fallbackClass,
                    HasLiveObservations = false,
                    EvidenceSource = "none",
                    Note = "No live Npcap combat skills observed for this player yet."
                };
            }

            var resolvedClass = !string.IsNullOrWhiteSpace(rec.ClassName) ? rec.ClassName : fallbackClass;
            var entries = new List<ObservedSkillSpecialtyEntryDto>(rec.Skills.Count);

            foreach (var sk in rec.Skills.Values.OrderByDescending(s => s.TotalHits))
            {
                var (slots, confidence, evidence) = ResolveSkillSpecialtySlots(sk);
                var traits = BuildTraitBadges(sk);
                var entryEvidence = slots.Count > 0 && string.Equals(sk.LastSource, "kisk-api", StringComparison.OrdinalIgnoreCase)
                    ? "kisk-api"
                    : evidence;

                entries.Add(new ObservedSkillSpecialtyEntryDto
                {
                    SkillId = (sk.BaseSkillId / 10_000) * 10_000,
                    SkillName = sk.SkillName,
                    IconUrl = _catalog.GetSkillIconUrl(sk.BaseSkillId),
                    ObservedSpecialtySlots = slots,
                    Confidence = confidence,
                    EvidenceSource = entryEvidence,
                    TotalHits = sk.TotalHits,
                    CritRatePercent = sk.TotalHits > 0 ? Math.Round(sk.CritHits * 100.0 / sk.TotalHits, 1) : 0,
                    DoubleRatePercent = sk.TotalHits > 0 ? Math.Round(sk.DoubleHits * 100.0 / sk.TotalHits, 1) : 0,
                    BackAttackRatePercent = sk.TotalHits > 0 ? Math.Round(sk.BackAttackHits * 100.0 / sk.TotalHits, 1) : 0,
                    MultihitRatePercent = sk.TotalHits > 0 ? Math.Round(sk.MultihitProcs * 100.0 / sk.TotalHits, 1) : 0,
                    DotRatePercent = sk.TotalHits > 0 ? Math.Round(sk.DotProcs * 100.0 / sk.TotalHits, 1) : 0,
                    ObservedTraits = traits,
                    LastObservedUtc = sk.LastObservedUtc
                });
            }

            int decodedCount = entries.Count(e => e.ObservedSpecialtySlots.Count > 0);
            bool hasLiveDecoded = entries.Any(e => e.ObservedSpecialtySlots.Count > 0 && !string.Equals(e.EvidenceSource, "kisk-api", StringComparison.OrdinalIgnoreCase));
            bool hasKiskDecoded = entries.Any(e => e.ObservedSpecialtySlots.Count > 0 && string.Equals(e.EvidenceSource, "kisk-api", StringComparison.OrdinalIgnoreCase));
            string playerEvidenceSource = decodedCount > 0
                ? (hasLiveDecoded ? "observed-live" : "kisk-api")
                : "observed-usage";

            return new ObservedPlayerSpecialtiesDto
            {
                PlayerName = rec.PlayerName,
                ClassName = resolvedClass,
                HasLiveObservations = entries.Count > 0,
                TotalSkillEvents = rec.TotalSkillEvents,
                DecodedSpecialtySkillCount = decodedCount,
                FirstSeenUtc = rec.FirstSeenUtc,
                LastSeenUtc = rec.LastSeenUtc,
                EvidenceSource = playerEvidenceSource,
                Note = decodedCount > 0
                    ? (hasKiskDecoded && !hasLiveDecoded
                        ? $"Observed {decodedCount} in-game skill specialty loadout(s) via kisk.app killmails."
                        : $"Observed {decodedCount} in-game skill specialty loadout(s) across {rec.TotalSkillEvents:N0} combat hits.")
                    : $"Observed {entries.Count} combat skill(s) ({rec.TotalSkillEvents:N0} hits); specialty variants decode automatically as skills are cast.",
                Skills = entries
            };
        }
    }

    public ClassSpecialtyMetaDto GetClassSpecialtyMeta(string? className = null)
    {
        var filterClass = string.IsNullOrWhiteSpace(className) ||
                          className.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? ""
            : NormalizeClassName(className);

        var skillAgg = new Dictionary<(string Cls, int SkillId), AggregatedSkillMeta>();
        int playersAnalyzed = 0;
        int totalEvents = 0;

        lock (_sync)
        {
            foreach (var player in _state.Players.Values)
            {
                if (!string.IsNullOrWhiteSpace(filterClass) &&
                    !string.Equals(player.ClassName, filterClass, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                playersAnalyzed++;
                totalEvents += player.TotalSkillEvents;

                foreach (var sk in player.Skills.Values)
                {
                    var cls = !string.IsNullOrWhiteSpace(sk.ClassName) ? sk.ClassName : player.ClassName;
                    if (!string.IsNullOrWhiteSpace(filterClass) &&
                        !string.Equals(cls, filterClass, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var key = (cls, sk.BaseSkillId);
                    if (!skillAgg.TryGetValue(key, out var agg))
                    {
                        agg = new AggregatedSkillMeta
                        {
                            ClassName = cls,
                            SkillId = sk.BaseSkillId,
                            SkillName = sk.SkillName
                        };
                        skillAgg[key] = agg;
                    }

                    agg.PlayerCount++;
                    agg.TotalHits += sk.TotalHits;
                    agg.CritHits += sk.CritHits;
                    agg.DoubleHits += sk.DoubleHits;
                    agg.BackAttackHits += sk.BackAttackHits;
                    agg.MultihitProcs += sk.MultihitProcs;
                    agg.DotProcs += sk.DotProcs;

                    var (slots, _, _) = ResolveSkillSpecialtySlots(sk);
                    if (slots.Count > 0)
                    {
                        agg.PlayersWithDecodedSlots++;
                        var combo = string.Join("-", slots);
                        agg.ComboPlayerCounts.TryGetValue(combo, out var cc);
                        agg.ComboPlayerCounts[combo] = cc + 1;

                        foreach (var slot in slots)
                        {
                            agg.SlotPlayerCounts.TryGetValue(slot, out var sc);
                            agg.SlotPlayerCounts[slot] = sc + 1;
                        }
                    }
                }
            }
        }

        var picks = new List<SpecialtyMetaPickDto>();
        foreach (var agg in skillAgg.Values.OrderByDescending(a => a.PlayerCount).ThenByDescending(a => a.TotalHits).Take(40))
        {
            var topCombo = agg.ComboPlayerCounts
                .OrderByDescending(kv => kv.Value)
                .FirstOrDefault();

            var topSlots = !string.IsNullOrEmpty(topCombo.Key)
                ? ParseComboKey(topCombo.Key)
                : agg.SlotPlayerCounts.OrderByDescending(kv => kv.Value).Take(3).Select(kv => kv.Key).OrderBy(x => x).ToList();

            var slotRates = new Dictionary<int, double>();
            if (agg.PlayersWithDecodedSlots > 0)
            {
                for (int s = 1; s <= 5; s++)
                {
                    agg.SlotPlayerCounts.TryGetValue(s, out var count);
                    if (count > 0)
                        slotRates[s] = Math.Round(count * 100.0 / agg.PlayersWithDecodedSlots, 1);
                }
            }

            double pickRate = agg.PlayersWithDecodedSlots > 0 && topCombo.Value > 0
                ? Math.Round(topCombo.Value * 100.0 / agg.PlayersWithDecodedSlots, 1)
                : (playersAnalyzed > 0 ? Math.Round(agg.PlayerCount * 100.0 / playersAnalyzed, 1) : 0);

            var critPct = agg.TotalHits > 0 ? Math.Round(agg.CritHits * 100.0 / agg.TotalHits, 1) : 0;
            var dblPct = agg.TotalHits > 0 ? Math.Round(agg.DoubleHits * 100.0 / agg.TotalHits, 1) : 0;
            var mhPct = agg.TotalHits > 0 ? Math.Round(agg.MultihitProcs * 100.0 / agg.TotalHits, 1) : 0;
            var dotPct = agg.TotalHits > 0 ? Math.Round(agg.DotProcs * 100.0 / agg.TotalHits, 1) : 0;
            var traitParts = new List<string>();
            if (critPct > 0) traitParts.Add($"Crit {critPct:0.#}%");
            if (mhPct > 0) traitParts.Add($"Multi-Hit {mhPct:0.#}%");
            if (dblPct > 0) traitParts.Add($"Double {dblPct:0.#}%");
            if (dotPct > 0) traitParts.Add($"DoT {dotPct:0.#}%");

            picks.Add(new SpecialtyMetaPickDto
            {
                ClassName = agg.ClassName,
                SkillId = agg.SkillId,
                SkillName = agg.SkillName,
                IconUrl = _catalog.GetSkillIconUrl(agg.SkillId),
                TopSpecialtySlots = topSlots,
                SlotPickRatesPercent = slotRates,
                PickRatePercent = pickRate,
                PlayerCount = agg.PlayerCount,
                TotalObservations = agg.TotalHits,
                CritRatePercent = critPct,
                DoubleRatePercent = dblPct,
                MultihitRatePercent = mhPct,
                DotRatePercent = dotPct,
                Description = traitParts.Count > 0 ? string.Join(" · ", traitParts) : "Observed live in Npcap combat",
                IsLiveObserved = true,
                EvidenceSource = agg.PlayersWithDecodedSlots > 0 ? "observed-live" : "observed-usage"
            });
        }

        // If no live observations exist yet for this class filter, include curated Aion 2 community baseline
        // clearly labeled as community-meta-baseline (live observations always take priority once captured).
        bool usedBaseline = false;
        if (picks.Count == 0)
        {
            usedBaseline = true;
            picks = BuildBaselineSpecialtyMeta(filterClass);
        }

        return new ClassSpecialtyMetaDto
        {
            ClassFilter = string.IsNullOrWhiteSpace(filterClass) ? "all" : filterClass,
            PlayersTracked = playersAnalyzed,
            TotalCombatEvents = totalEvents,
            HasLiveObservations = !usedBaseline,
            UpdatedAtUtc = _state.UpdatedAtUtc,
            Note = usedBaseline
                ? "Showing Aion 2 community specialty baseline. Enter combat with Npcap active to automatically track live player specialty pick rates."
                : $"Aggregated from {playersAnalyzed} live Npcap-observed player(s) ({totalEvents:N0} skill events).",
            Picks = picks
        };
    }

    public Dictionary<int, List<int>> GetObservedSpecialtyPicksForArmory(string playerName, string? className = null)
    {
        var result = new Dictionary<int, List<int>>();
        if (string.IsNullOrWhiteSpace(playerName))
            return result;

        var cleanPlayer = playerName.Trim();
        lock (_sync)
        {
            if (!_state.Players.TryGetValue(cleanPlayer, out var rec))
                return result;

            foreach (var sk in rec.Skills.Values)
            {
                var (slots, confidence, _) = ResolveSkillSpecialtySlots(sk);
                if (slots.Count > 0 && confidence >= 0.70)
                {
                    int normalizedBaseId = (sk.BaseSkillId / 10_000) * 10_000;
                    if (normalizedBaseId > 0)
                        result[normalizedBaseId] = slots;
                    if (sk.BaseSkillId > 0 && sk.BaseSkillId != normalizedBaseId)
                        result[sk.BaseSkillId] = slots;

                    foreach (var rawCode in sk.ObservedRawCodes)
                    {
                        if (rawCode <= 0) continue;
                        result.TryAdd(rawCode, slots);
                        int rawBase = (rawCode / 10_000) * 10_000;
                        if (rawBase > 0)
                            result.TryAdd(rawBase, slots);
                    }
                }
            }
        }

        return result;
    }

    public Dictionary<int, string> GetObservedSpecialtySourcesForArmory(string playerName, string? className = null)
    {
        var result = new Dictionary<int, string>();
        if (string.IsNullOrWhiteSpace(playerName))
            return result;

        var cleanPlayer = playerName.Trim();
        lock (_sync)
        {
            if (!_state.Players.TryGetValue(cleanPlayer, out var rec))
                return result;

            foreach (var sk in rec.Skills.Values)
            {
                var (slots, confidence, _) = ResolveSkillSpecialtySlots(sk);
                if (slots.Count > 0 && confidence >= 0.70)
                {
                    var src = string.Equals(sk.LastSource, "kisk-api", StringComparison.OrdinalIgnoreCase)
                        ? "kisk-api"
                        : "observed-live";

                    int normalizedBaseId = (sk.BaseSkillId / 10_000) * 10_000;
                    if (normalizedBaseId > 0)
                        result[normalizedBaseId] = src;
                    if (sk.BaseSkillId > 0 && sk.BaseSkillId != normalizedBaseId)
                        result[sk.BaseSkillId] = src;

                    foreach (var rawCode in sk.ObservedRawCodes)
                    {
                        if (rawCode <= 0) continue;
                        result.TryAdd(rawCode, src);
                        int rawBase = (rawCode / 10_000) * 10_000;
                        if (rawBase > 0)
                            result.TryAdd(rawBase, src);
                    }
                }
            }
        }

        return result;
    }

    public void FlushIfDirty()
    {
        if (!_dirty) return;

        ObservedSpecialtiesStoreModel snapshot;
        lock (_sync)
        {
            if (!_dirty) return;
            _dirty = false;
            snapshot = CloneStateLocked();
        }

        try
        {
            _store.Write(StoreFileName, snapshot);
        }
        catch
        {
            _dirty = true;
        }
    }

    public void Dispose()
    {
        _flushTimer.Dispose();
        FlushIfDirty();
    }

    // ==================== SPECIALTY DECODING & HELPERS ====================

    /// <summary>
    /// Decodes 1-based specialty slot numbers (1..5, up to 3 slots) from Aion 2's 8-digit skillCode format:
    /// CCSS_ABC_V, where ABC are 3 digits encoding chosen slots in ascending order with leading zeros
    /// (e.g. 11010010 -> [1], 11010240 -> [2, 4], 11011350 -> [1, 3, 5]).
    /// </summary>
    public static List<int> DecodeSpecialtySlotsFromSkillCode(int skillCode)
    {
        var slots = new List<int>(3);
        if (skillCode is < 11_000_000 or > 19_999_999)
            return slots;

        int specCode = (skillCode / 10) % 1000;
        if (specCode <= 0)
            return slots;

        int d1 = specCode / 100;
        int d2 = (specCode / 10) % 10;
        int d3 = specCode % 10;

        // Every non-zero digit must be in 1..5
        if (d1 > 5 || d2 > 5 || d3 > 5)
            return slots;

        // Leading zeros only (no zero after a non-zero digit)
        if ((d1 > 0 && (d2 == 0 || d3 == 0)) || (d2 > 0 && d3 == 0))
            return slots;

        // Non-zero digits must be strictly ascending
        if (d1 > 0 && d1 >= d2) return slots;
        if (d2 > 0 && d2 >= d3) return slots;

        if (d1 > 0) slots.Add(d1);
        if (d2 > 0) slots.Add(d2);
        if (d3 > 0) slots.Add(d3);
        return slots;
    }

    private static (List<int> Slots, double Confidence, string Evidence) ResolveSkillSpecialtySlots(SkillObservedRecord sk)
    {
        if (sk.ObservedComboCounts.Count > 0)
        {
            // Prefer the most frequently observed combination (if player swapped specialties, tie-break by count)
            var totalComboObs = sk.ObservedComboCounts.Values.Sum();
            var best = sk.ObservedComboCounts.OrderByDescending(kv => kv.Value).First();
            var slots = ParseComboKey(best.Key);
            if (slots.Count > 0)
            {
                double dominance = totalComboObs > 0 ? (double)best.Value / totalComboObs : 1.0;
                double confidence = Math.Round(Math.Clamp(0.82 + (dominance * 0.17), 0.80, 0.99), 2);
                return (slots, confidence, "skillcode-variant");
            }
        }

        return (new List<int>(), 0.0, "combat-usage-only");
    }

    private static List<string> BuildTraitBadges(SkillObservedRecord sk)
    {
        var badges = new List<string>();
        if (sk.TotalHits <= 0) return badges;

        if (sk.DotProcs > 0) badges.Add("DoT / Bleed");
        if (sk.MultihitProcs > 0) badges.Add(sk.MaxMultihitCount > 1 ? $"Multi-Hit ×{sk.MaxMultihitCount}" : "Multi-Hit");
        if (sk.DoubleHits > 0) badges.Add("Double Proc");
        if (sk.BackAttackHits * 100.0 / sk.TotalHits >= 25.0) badges.Add("Back Attack");
        if (sk.CritHits * 100.0 / sk.TotalHits >= 35.0) badges.Add("High Crit");
        return badges;
    }

    private static List<int> ParseComboKey(string key)
    {
        var list = new List<int>(3);
        foreach (var part in key.Split('-', StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(part, out var n) && n is >= 1 and <= 5 && !list.Contains(n))
                list.Add(n);
        }
        list.Sort();
        return list;
    }

    private ObservedSpecialtiesStoreModel LoadInitialState()
    {
        var loaded = _store.Read(StoreFileName, () => new ObservedSpecialtiesStoreModel());
        loaded.SeededEncounterIds = new HashSet<string>(
            loaded.SeededEncounterIds ?? new HashSet<string>(),
            StringComparer.OrdinalIgnoreCase);
        loaded.Players = new Dictionary<string, PlayerObservedRecord>(
            loaded.Players ?? new Dictionary<string, PlayerObservedRecord>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var p in loaded.Players.Values)
        {
            p.Skills ??= new Dictionary<int, SkillObservedRecord>();
            foreach (var sk in p.Skills.Values)
            {
                sk.LastSource = string.IsNullOrWhiteSpace(sk.LastSource) ? "observed-live" : sk.LastSource;
                sk.ObservedComboCounts ??= new Dictionary<string, int>(StringComparer.Ordinal);
                sk.ObservedRawCodes ??= new HashSet<int>();
            }
        }

        return loaded;
    }

    private ObservedSpecialtiesStoreModel CloneStateLocked()
    {
        var copy = new ObservedSpecialtiesStoreModel
        {
            SchemaVersion = _state.SchemaVersion,
            UpdatedAtUtc = _state.UpdatedAtUtc,
            SeededEncounterIds = new HashSet<string>(_state.SeededEncounterIds, StringComparer.OrdinalIgnoreCase),
            Players = new Dictionary<string, PlayerObservedRecord>(_state.Players.Count, StringComparer.OrdinalIgnoreCase)
        };

        foreach (var (playerKey, p) in _state.Players)
        {
            var pCopy = new PlayerObservedRecord
            {
                PlayerName = p.PlayerName,
                ClassName = p.ClassName,
                FirstSeenUtc = p.FirstSeenUtc,
                LastSeenUtc = p.LastSeenUtc,
                TotalSkillEvents = p.TotalSkillEvents,
                Skills = new Dictionary<int, SkillObservedRecord>(p.Skills.Count)
            };

            foreach (var (sid, sk) in p.Skills)
            {
                pCopy.Skills[sid] = new SkillObservedRecord
                {
                    BaseSkillId = sk.BaseSkillId,
                    SkillName = sk.SkillName,
                    ClassName = sk.ClassName,
                    TotalHits = sk.TotalHits,
                    CritHits = sk.CritHits,
                    DoubleHits = sk.DoubleHits,
                    BackAttackHits = sk.BackAttackHits,
                    MultihitProcs = sk.MultihitProcs,
                    MaxMultihitCount = sk.MaxMultihitCount,
                    DotProcs = sk.DotProcs,
                    LastObservedUtc = sk.LastObservedUtc,
                    LastSource = sk.LastSource,
                    ObservedComboCounts = new Dictionary<string, int>(sk.ObservedComboCounts, StringComparer.Ordinal),
                    ObservedRawCodes = new HashSet<int>(sk.ObservedRawCodes)
                };
            }

            copy.Players[playerKey] = pCopy;
        }

        return copy;
    }

    private void TrimOldestPlayersLocked()
    {
        var overflow = _state.Players.Count - MaxStoredPlayers;
        if (overflow <= 0) return;

        var oldestKeys = _state.Players
            .OrderBy(kv => kv.Value.LastSeenUtc, StringComparer.Ordinal)
            .Take(overflow)
            .Select(kv => kv.Key)
            .ToList();

        foreach (var k in oldestKeys)
            _state.Players.Remove(k);
    }

    private List<SpecialtyMetaPickDto> BuildBaselineSpecialtyMeta(string filterClass)
    {
        var all = new List<(string Cls, int SkillId, string Name, int[] Slots, double PickRate)>
        {
            ("Gladiator", 11010000, "Rending Blow", new[] { 1, 3, 5 }, 88.0),
            ("Gladiator", 11060000, "Cleave of Zikel", new[] { 1, 2, 4 }, 83.5),
            ("Templar", 12060000, "Punishment of Light", new[] { 1, 2, 4 }, 84.0),
            ("Templar", 12040000, "Shield Bash", new[] { 1, 3, 5 }, 79.5),
            ("Assassin", 13010000, "Quick Slice", new[] { 1, 2, 5 }, 91.2),
            ("Assassin", 13040000, "Shadow Ambush", new[] { 1, 3, 4 }, 86.4),
            ("Ranger", 14010000, "Deadshot", new[] { 1, 3, 4 }, 89.5),
            ("Ranger", 14080000, "Focused Shots", new[] { 1, 2, 5 }, 84.8),
            ("Sorcerer", 15150000, "Aether Meteor", new[] { 1, 2, 5 }, 93.0),
            ("Sorcerer", 15020000, "Firebomb", new[] { 1, 3, 4 }, 85.2),
            ("Spiritmaster", 16080000, "Infernal Blight", new[] { 1, 3, 4 }, 87.1),
            ("Spiritmaster", 16120000, "Spirit Ruin", new[] { 1, 2, 5 }, 84.0),
            ("Cleric", 17050000, "Divine Punishment", new[] { 1, 2, 4 }, 82.4),
            ("Cleric", 17110000, "Ripple of Healing", new[] { 1, 3, 5 }, 90.6),
            ("Chanter", 18060000, "Impactful Crush", new[] { 1, 3, 5 }, 90.2),
            ("Chanter", 18040000, "Mountain Crash", new[] { 1, 2, 4 }, 81.9),
            ("Brawler", 19150000, "Fist of Azphel", new[] { 1, 2, 4 }, 86.8),
            ("Brawler", 19060000, "Seismic Uppercut", new[] { 1, 3, 5 }, 83.2)
        };

        var filtered = string.IsNullOrWhiteSpace(filterClass)
            ? all
            : all.Where(x => string.Equals(x.Cls, filterClass, StringComparison.OrdinalIgnoreCase)).ToList();

        return filtered.Select(item =>
        {
            var resolvedName = _catalog.HasSkill(item.SkillId) ? _catalog.GetSkillName(item.SkillId) : item.Name;
            var slotMap = item.Slots.ToDictionary(s => s, _ => item.PickRate);
            return new SpecialtyMetaPickDto
            {
                ClassName = item.Cls,
                SkillId = item.SkillId,
                SkillName = resolvedName,
                IconUrl = _catalog.GetSkillIconUrl(item.SkillId),
                TopSpecialtySlots = item.Slots.ToList(),
                SlotPickRatesPercent = slotMap,
                PickRatePercent = item.PickRate,
                PlayerCount = 0,
                TotalObservations = 0,
                Description = "Aion 2 community meta specialty baseline",
                IsLiveObserved = false,
                EvidenceSource = "community-meta-baseline"
            };
        }).ToList();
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

    private sealed class AggregatedSkillMeta
    {
        public string ClassName { get; set; } = "";
        public int SkillId { get; set; }
        public string SkillName { get; set; } = "";
        public int PlayerCount { get; set; }
        public int PlayersWithDecodedSlots { get; set; }
        public int TotalHits { get; set; }
        public int CritHits { get; set; }
        public int DoubleHits { get; set; }
        public int BackAttackHits { get; set; }
        public int MultihitProcs { get; set; }
        public int DotProcs { get; set; }
        public Dictionary<string, int> ComboPlayerCounts { get; } = new(StringComparer.Ordinal);
        public Dictionary<int, int> SlotPlayerCounts { get; } = new();
    }
}
}

namespace Aion2Companion.Server.Models
{
    public class ObservedPlayerSpecialtiesDto
    {
        public string PlayerName { get; set; } = "";
        public string ClassName { get; set; } = "";
        public bool HasLiveObservations { get; set; }
        public int TotalSkillEvents { get; set; }
        public int DecodedSpecialtySkillCount { get; set; }
        public string FirstSeenUtc { get; set; } = "";
        public string LastSeenUtc { get; set; } = "";
        public string EvidenceSource { get; set; } = "none"; // observed-live | observed-usage | none
        public string Note { get; set; } = "";
        public List<ObservedSkillSpecialtyEntryDto> Skills { get; set; } = new();
    }

    public class ObservedSkillSpecialtyEntryDto
    {
        public int SkillId { get; set; }
        public string SkillName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public List<int> ObservedSpecialtySlots { get; set; } = new();
        public double Confidence { get; set; }
        public string EvidenceSource { get; set; } = ""; // skillcode-variant | combat-usage-only
        public int TotalHits { get; set; }
        public double CritRatePercent { get; set; }
        public double DoubleRatePercent { get; set; }
        public double BackAttackRatePercent { get; set; }
        public double MultihitRatePercent { get; set; }
        public double DotRatePercent { get; set; }
        public List<string> ObservedTraits { get; set; } = new();
        public string LastObservedUtc { get; set; } = "";
    }

    public class ClassSpecialtyMetaDto
    {
        public string ClassFilter { get; set; } = "all";
        public string ClassName => ClassFilter;
        public int PlayersTracked { get; set; }
        public int TotalPlayersObserved => PlayersTracked;
        public int TotalCombatEvents { get; set; }
        public int TotalObservations => TotalCombatEvents;
        public bool HasLiveObservations { get; set; }
        public string UpdatedAtUtc { get; set; } = "";
        public string Note { get; set; } = "";
        public List<SpecialtyMetaPickDto> Picks { get; set; } = new();
    }

    public class SpecialtyMetaPickDto
    {
        public string ClassName { get; set; } = "";
        public int SkillId { get; set; }
        public string SkillName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public List<int> TopSpecialtySlots { get; set; } = new();
        public int SpecialtySlot => TopSpecialtySlots.Count > 0 ? TopSpecialtySlots[0] : 1;
        public string SpecialtyName => TopSpecialtySlots.Count > 0
            ? "Slots " + string.Join(" + ", TopSpecialtySlots.Select(s => $"#{s}"))
            : "Active Skill";
        public Dictionary<int, double> SlotPickRatesPercent { get; set; } = new();
        public double PickRatePercent { get; set; }
        public int PlayerCount { get; set; }
        public int TotalObservations { get; set; }
        public int ObservedCount => TotalObservations > 0 ? TotalObservations : PlayerCount;
        public double CritRatePercent { get; set; }
        public double DoubleRatePercent { get; set; }
        public double MultihitRatePercent { get; set; }
        public double DotRatePercent { get; set; }
        public string Description { get; set; } = "";
        public bool IsLiveObserved { get; set; }
        public string EvidenceSource { get; set; } = "observed-live"; // observed-live | observed-usage | community-meta-baseline
        public string Source => EvidenceSource;
    }
}
