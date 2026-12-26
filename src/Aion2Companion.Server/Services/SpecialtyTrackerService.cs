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
        public int SchemaVersion { get; set; } = 1;
        public string UpdatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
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
        _flushTimer = new Timer(_ => FlushIfDirty(), null, TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(6));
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
        if (skillCode <= 0 || string.IsNullOrWhiteSpace(playerName))
            return;

        var cleanPlayer = playerName.Trim();
        if (cleanPlayer.Length < 2 ||
            cleanPlayer.StartsWith("Entity#", StringComparison.OrdinalIgnoreCase) ||
            cleanPlayer.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Normalize 9-10 digit DoT/effect codes (e.g. 0x3805) back to 8-digit class skillCode
        int normalizedCode = skillCode >= 100_000_000 ? skillCode / 100 : skillCode;

        // Only track real Aion 2 player class skills (11xxxxxx..19xxxxxx), skip generic mob/auto/shared buff skills
        if (normalizedCode is < 11_000_000 or > 19_999_999)
            return;
        if (Aion2CatalogService.IsCrossClassSharedSkill(normalizedCode))
            return;

        int sub = (normalizedCode / 10_000) % 100;
        if (sub <= 0 || sub >= 70) // Exclude mob 00 and passive >=70
            return;

        int baseSkillId = (normalizedCode / 10_000) * 10_000;
        var inferredClass = _catalog.GetClassBySkillCode(normalizedCode);
        var resolvedClass = NormalizeClassName(!string.IsNullOrWhiteSpace(className) ? className : inferredClass ?? "");
        if (string.IsNullOrWhiteSpace(resolvedClass))
            return;

        var resolvedSkillName = _catalog.GetSkillName(baseSkillId);
        if (resolvedSkillName.StartsWith("Skill #", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(skillName))
            resolvedSkillName = skillName.Trim();

        // Decode exact Aion 2 specialty slot digits from CCSS_ABC_V
        var decodedSlots = DecodeSpecialtySlotsFromSkillCode(normalizedCode);
        var comboKey = decodedSlots.Count > 0 ? string.Join("-", decodedSlots) : null;
        var nowUtc = DateTime.UtcNow.ToString("O");

        lock (_sync)
        {
            if (!_state.Players.TryGetValue(cleanPlayer, out var playerRec))
            {
                playerRec = new PlayerObservedRecord
                {
                    PlayerName = cleanPlayer,
                    ClassName = resolvedClass,
                    FirstSeenUtc = nowUtc,
                    LastSeenUtc = nowUtc
                };
                _state.Players[cleanPlayer] = playerRec;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(resolvedClass))
                    playerRec.ClassName = resolvedClass;
                playerRec.LastSeenUtc = nowUtc;
            }

            playerRec.TotalSkillEvents++;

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
                    ClassName = resolvedClass
                };
                playerRec.Skills[baseSkillId] = skillRec;
            }
            else if (skillRec.SkillName.StartsWith("Skill #", StringComparison.Ordinal) &&
                     !resolvedSkillName.StartsWith("Skill #", StringComparison.Ordinal))
            {
                skillRec.SkillName = resolvedSkillName;
            }

            skillRec.TotalHits++;
            if (isCrit) skillRec.CritHits++;
            if (isDouble) skillRec.DoubleHits++;
            if (isBackAttack) skillRec.BackAttackHits++;
            if (multihitCount > 1)
            {
                skillRec.MultihitProcs++;
                if (multihitCount > skillRec.MaxMultihitCount)
                    skillRec.MaxMultihitCount = multihitCount;
            }
            if (isDot || _catalog.IsDotDamageSkill(skillCode))
                skillRec.DotProcs++;

            skillRec.LastObservedUtc = nowUtc;

            if (skillRec.ObservedRawCodes.Count < 16)
                skillRec.ObservedRawCodes.Add(normalizedCode);

            if (!string.IsNullOrEmpty(comboKey))
            {
                skillRec.ObservedComboCounts.TryGetValue(comboKey, out var cur);
                skillRec.ObservedComboCounts[comboKey] = cur + 1;
            }

            if (_state.Players.Count > MaxStoredPlayers)
            {
                TrimOldestPlayersLocked();
            }

            _state.UpdatedAtUtc = nowUtc;
            _dirty = true;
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

                entries.Add(new ObservedSkillSpecialtyEntryDto
                {
                    SkillId = sk.BaseSkillId,
                    SkillName = sk.SkillName,
                    IconUrl = _catalog.GetSkillIconUrl(sk.BaseSkillId),
                    ObservedSpecialtySlots = slots,
                    Confidence = confidence,
                    EvidenceSource = evidence,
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
            return new ObservedPlayerSpecialtiesDto
            {
                PlayerName = rec.PlayerName,
                ClassName = resolvedClass,
                HasLiveObservations = entries.Count > 0,
                TotalSkillEvents = rec.TotalSkillEvents,
                DecodedSpecialtySkillCount = decodedCount,
                FirstSeenUtc = rec.FirstSeenUtc,
                LastSeenUtc = rec.LastSeenUtc,
                EvidenceSource = decodedCount > 0 ? "observed-live" : "observed-usage",
                Note = decodedCount > 0
                    ? $"Observed {decodedCount} skill specialty loadout(s) across {rec.TotalSkillEvents:N0} live combat hits."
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
                    result[sk.BaseSkillId] = slots;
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
        loaded.Players = new Dictionary<string, PlayerObservedRecord>(
            loaded.Players ?? new Dictionary<string, PlayerObservedRecord>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var p in loaded.Players.Values)
        {
            p.Skills ??= new Dictionary<int, SkillObservedRecord>();
            foreach (var sk in p.Skills.Values)
            {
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
