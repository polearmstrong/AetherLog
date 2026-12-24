using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services
{
    public sealed class StartAbyssSessionRequest
    {
        public string? Zone { get; set; }
        public string? CharacterName { get; set; }
    }

    public sealed class AbyssEventRequest
    {
        public string Type { get; set; } = "kill"; // kill | death | assist
        public string? TargetName { get; set; }
        public string? TargetClass { get; set; }
        public string? Server { get; set; }
        public long? Ap { get; set; }
    }

    public sealed class PvpTrackerService : IDisposable
    {
        private const string FileName = "pvp.json";
        private const double IdleAutoCloseMinutes = 12.0;

        private readonly ConfigStore _store;
        private readonly CombatEngineService _combat;
        private readonly CharacterSyncService _me;
        private readonly Aion2CatalogService _catalog;
        private readonly PlayNcArmoryService? _armory;
        private readonly Timer _watchdogTimer;
        private readonly object _lock = new();
        private int _disposed;

        private long _livePvpHitsThisSession;
        private long _pvpHitsDetected;
        private bool _inAbyssZone;
        private string _currentAbyssZone = "";
        private DateTime _lastAbyssSignalUtc = DateTime.MinValue;
        private DateTime _lastSessionActivityUtc = DateTime.MinValue;
        private DateTime _lastAbyssMapEntryUtc = DateTime.MinValue;
        private DateTime _lastAbyssArtifactUtc = DateTime.MinValue;
        private DateTime _lastAbyssMobSignalUtc = DateTime.MinValue;
        private DateTime _lastRealPvpHitUtc = DateTime.MinValue;
        private DateTime _lastSelfReloadUtc = DateTime.MinValue;
        private DateTime _lastPvEDungeonMobUtc = DateTime.MinValue;
        private DateTime _lastTrainingGroundsUtc = DateTime.MinValue;
        private string _lastAutoDetectReason = "";
        private string _lastNonAbyssMobName = "";
        private int _consecutiveNonAbyssMobs;
        private int _nonAbyssMobsSinceReload;
        private int _abyssSignalsSinceReload;
        private int _abyssMobsSeen;
        private int _hostilePlayersSeen;
        private DateTime _lastManualStartUtc = DateTime.MinValue;
        private int _detectedOpponentServerId;
        private string _detectedOpponentServerName = "";
        private string _detectedOpponentRegion = "";
        private DateTime _lastOpponentServerEventUtc = DateTime.MinValue;
        private (int SelfServerId, int EnemyServerId) _lastOpponentServerEventPair;
        private DateTime _lastArenaBroadcastUtc = DateTime.MinValue;
        private (string MatchId, string Result, ulong OpponentEntityId, DateTime RecordedUtc) _lastAutoArenaOutcome;

        private readonly Dictionary<ulong, SpottedPlayerRecord> _spottedPlayers = new();
        private readonly Dictionary<int, HashSet<ulong>> _opponentServerEntities = new();
        private readonly Dictionary<ulong, (int MobCode, string MobName, bool IsBoss, bool IsAbyss, DateTime SeenUtc)> _spottedMobs = new();
        private readonly Dictionary<ulong, DateTime> _recentDamagedTargets = new();
        private readonly Dictionary<ulong, (DateTime LastHitUtc, ulong LastDamagerId, DateTime LastSelfHitUtc)> _targetDamageAttribution = new();
        private readonly Dictionary<ulong, DateTime> _recentEntityDeaths = new();
        private readonly Dictionary<ulong, TrackedPvpOpponent> _recentPvpOpponents = new();
        private readonly Dictionary<uint, AbyssArtifactHoldingDto> _abyssArtifacts = new();
        private readonly Dictionary<uint, AbyssArtifactWarDto> _abyssArtifactWars = new();
        private readonly Dictionary<uint, DateTime> _recentAbyssLootItemIds = new();
        private List<(int ServerId, int Side)> _currentAbyssMatchup = new();
        private bool _abyssMatchupFromLivePacket;
        private DateTime _lastAbyssMatchupUtc = DateTime.MinValue;
        private (ulong EntityId, string Name, string? ClassName, DateTime HitUtc) _lastHostileAttacker;
        private ActiveArenaMatchDto? _activeArenaMatch;

        // Official NCSOFT Season 2 Global Abyss Matchmaking fallback (mirrors PlayNcArmoryService)
        private static readonly Dictionary<string, (string A, string B)[]> OfficialSeason2AbyssPairings =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["eu"] = new[]
                {
                    ("Siel", "Bakarma"), ("Israphel", "Marchutan"), ("Nezekan", "Vaizel"), ("Zikel", "Lumiel"),
                    ("Kaisinel", "Triniel"), ("Yustiel", "Ariel"), ("Azphel", "Ludra"), ("Fregion", "Atiel"),
                    ("Ereshkigal", "Beritra"), ("Meslamtaeda", "Agnita"), ("Hithanya", "Tassin"), ("Nemon", "Odar"),
                    ("Nania", "Quai"), ("Tahabata", "Fafnir"), ("Luteros", "Kasika"), ("Ulgorn", "Munin"),
                    ("Phernos", "Kromede"), ("Daminu", "Ishtar"), ("Zemurru", "Baba"), ("Tsenka", "Lamuatan"),
                    ("Kochi", "Indnath"), ("Tiamat", "Hadala"), ("Gauss", "Nathara"), ("Talisra", "Heladrir"),
                    ("Zumion", "Valdemar")
                },
                ["nae"] = new[]
                {
                    ("Siel", "Israphel"), ("Nezekan", "Zikel"), ("Vaizel", "Lumiel"), ("Triniel", "Azphel"),
                    ("Kaisinel", "Ereshkigal"), ("Yustiel", "Ariel"), ("Marchutan", "Nemon"), ("Fregion", "Meslamtaeda"),
                    ("Hithanya", "Beritra"), ("Nania", "Hadala")
                },
                ["naw"] = new[]
                {
                    ("Siel", "Nezekan"), ("Israphel", "Zikel"), ("Vaizel", "Marchutan"),
                    ("Kaisinel", "Lumiel"), ("Yustiel", "Triniel"), ("Ariel", "Azphel")
                },
                ["la"] = new[]
                {
                    ("Siel", "Israphel"), ("Nezekan", "Azphel"), ("Vaizel", "Yustiel"),
                    ("Kaisinel", "Triniel"), ("Lumiel", "Marchutan"), ("Ariel", "Zikel")
                },
                ["as"] = new[]
                {
                    ("Siel", "Israphel"), ("Nezekan", "Ereshkigal"), ("Zikel", "Triniel"), ("Vaizel", "Nania"),
                    ("Kaisinel", "Hithanya"), ("Ariel", "Lumiel"), ("Yustiel", "Marchutan"), ("Azphel", "Nemon"),
                    ("Fregion", "Meslamtaeda"), ("Beritra", "Hadala"), ("Tahabata", "Ludra")
                }
            };

        private static readonly string[] TrainingOrDummyMobTokens =
        {
            "training", "scarecrow", "dummy", "punching bag", "(specimen)",
            "übungs", "strohpuppe", "trainingspuppe", "zielpuppe"
        };

        private sealed class SpottedPlayerRecord
        {
            public ulong EntityId { get; set; }
            public string Name { get; set; } = "";
            public string? ClassName { get; set; }
            public int ServerId { get; set; }
            public string ServerName { get; set; } = "";
            public bool IsHostileFaction { get; set; }
            public bool IsDifferentServer { get; set; }
            public bool IsEnemy { get; set; }
            public DateTime SeenUtc { get; set; }
        }

        private sealed class TrackedPvpOpponent
        {
            public ulong EntityId { get; set; }
            public string Name { get; set; } = "";
            public string? ClassName { get; set; }
            public int ServerId { get; set; }
            public bool IsHostileFaction { get; set; }
            public bool IsDifferentServer { get; set; }
            public long DamageDealt { get; set; }
            public long DamageTaken { get; set; }
            public DateTime FirstHitUtc { get; set; }
            public DateTime LastHitUtc { get; set; }
            public bool IsDead { get; set; }
        }

        public int DetectedOpponentServerId
        {
            get { lock (_lock) { return _detectedOpponentServerId; } }
        }

        public string DetectedOpponentServerName
        {
            get { lock (_lock) { return _detectedOpponentServerName; } }
        }

        public event Action<AbyssLootItemDto>? AbyssLootRecorded;
        public event Action<AbyssSessionDetailDto, string>? AbyssSessionChanged;
        public event Action<ArenaSolitudeMatchDto>? ArenaMatchRecorded;
        public event Action<ActiveArenaMatchDto?>? ActiveArenaMatchChanged;
        /// <summary>
        /// Raised when Npcap 0x3645 spots players from a different Aion 2 server in Abyss/open-world PvP:
        /// (region, myServerName, enemyServerName).
        /// </summary>
        public event Action<string, string, string>? AbyssOpponentServerDetected;

        public PvpTrackerService(
            ConfigStore store,
            CombatEngineService combat,
            CharacterSyncService me,
            Aion2CatalogService catalog,
            PlayNcArmoryService? armory = null)
        {
            _store = store;
            _combat = combat;
            _me = me;
            _catalog = catalog;
            _armory = armory;

            PurgeGhostAndStaleSessionsOnLoad();
            SeedOfficialAbyssMatchupIfNeeded();

            _me.CharacterUpdated += _ => SeedOfficialAbyssMatchupIfNeeded();
            _combat.LiveCombatEvent += OnLiveCombatEvent;
            _combat.IncomingDamageObserved += OnIncomingDamage;
            _combat.MobSummoned += OnMobSummoned;
            _combat.PlayerSpotted += OnPlayerSpotted;
            _combat.SelfCharacterDetected += OnSelfCharacterDetected;
            _combat.EntityDied += OnEntityDied;
            _combat.RemainHpObserved += OnRemainHpObserved;
            _combat.PvpCombatSignalObserved += OnPvpCombatSignal;
            _combat.AbyssMatchupObserved += OnAbyssMatchupObserved;
            _combat.AbyssZoneEntered += OnAbyssZoneEntered;
            _combat.AbyssArtifactsUpdated += OnAbyssArtifactsUpdated;
            _combat.LootDropped += OnLootDropped;
            _combat.RegisterPvpTelemetryProviders(BuildLivePvpSummary, GetRecentLootPopupsForTelemetry);

            _watchdogTimer = new Timer(_ => RunWatchdogTick(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;
            try { _watchdogTimer.Dispose(); } catch { }
        }

        private void RunWatchdogTick()
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;
            try
            {
                CheckDeferredAbyssAutoEnd();
                bool clearedStaleArena = false;
                lock (_lock)
                {
                    clearedStaleArena = PruneStaleArenaMatchLocked(DateTime.UtcNow);
                }
                if (clearedStaleArena)
                    SafeInvoke(ActiveArenaMatchChanged, (ActiveArenaMatchDto?)null);
            }
            catch
            {
                // Isolate background watchdog errors
            }
        }

        // ==================== LIVE AUTO-DETECT EVENT HANDLERS ====================

        private void OnAbyssMatchupObserved(Aion2AbyssMatchupEvent ev)
        {
            if (ev.Servers is null || ev.Servers.Count == 0)
                return;

            var now = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;
            var (selfServerId, selfServerName, selfRegion) = ResolveSelfServerContext();
            (string Region, string MyServer, string EnemyServer)? opponentServerNotice = null;

            lock (_lock)
            {
                var nextMatchup = ev.Servers.Select(s => (s.ServerId, s.Side)).ToList();
                bool matchupChanged = nextMatchup.Count != _currentAbyssMatchup.Count ||
                                      !nextMatchup.SequenceEqual(_currentAbyssMatchup) ||
                                      !_abyssMatchupFromLivePacket;
                _currentAbyssMatchup = nextMatchup;
                _abyssMatchupFromLivePacket = true;
                _lastAbyssMatchupUtc = now;
                if (matchupChanged)
                    _opponentServerEntities.Clear();

                int opponentServerId = 0;
                if (selfServerId > 0)
                {
                    var selfEntry = ev.Servers.FirstOrDefault(s => s.ServerId == selfServerId);
                    if (selfEntry is not null)
                    {
                        var enemyEntry = ev.Servers.FirstOrDefault(s => s.Side != selfEntry.Side && s.ServerId != selfServerId);
                        if (enemyEntry is not null)
                            opponentServerId = enemyEntry.ServerId;
                    }
                    else
                    {
                        var enemyEntry = ev.Servers.FirstOrDefault(s => s.ServerId != selfServerId && IsHostileFactionServer(s.ServerId))
                                         ?? ev.Servers.FirstOrDefault(s => s.ServerId != selfServerId);
                        if (enemyEntry is not null)
                            opponentServerId = enemyEntry.ServerId;
                    }
                }
                else if (ev.Servers.Count >= 2)
                {
                    var side2 = ev.Servers.FirstOrDefault(s => s.Side == 2) ?? ev.Servers[1];
                    opponentServerId = side2.ServerId;
                }

                if (opponentServerId > 0)
                {
                    string enemySrvName = _catalog.ServerIdToName(opponentServerId);
                    if (!string.IsNullOrWhiteSpace(enemySrvName))
                    {
                        _detectedOpponentServerId = opponentServerId;
                        _detectedOpponentServerName = enemySrvName;
                        _detectedOpponentRegion = !string.IsNullOrWhiteSpace(selfRegion)
                            ? selfRegion
                            : _catalog.ServerIdToRegion(opponentServerId);
                        _lastAutoDetectReason = $"Live Abyss Pairing (0x400A): vs {enemySrvName}";

                        if (!string.IsNullOrWhiteSpace(selfServerName) &&
                            !string.Equals(selfServerName, enemySrvName, StringComparison.OrdinalIgnoreCase))
                        {
                            var pair = (selfServerId, opponentServerId);
                            bool pairChanged = pair != _lastOpponentServerEventPair;
                            bool throttleElapsed = (now - _lastOpponentServerEventUtc).TotalSeconds >= 30;
                            if (pairChanged || throttleElapsed)
                            {
                                _lastOpponentServerEventPair = pair;
                                _lastOpponentServerEventUtc = now;
                                opponentServerNotice = (
                                    string.IsNullOrWhiteSpace(_detectedOpponentRegion) ? "eu" : _detectedOpponentRegion,
                                    selfServerName,
                                    enemySrvName);
                            }
                        }
                    }
                }
            }

            if (opponentServerNotice.HasValue)
            {
                var n = opponentServerNotice.Value;
                SafeInvokeOpponentDetected(n.Region, n.MyServer, n.EnemyServer);
            }
        }

        private void OnAbyssZoneEntered(Aion2AbyssZoneEvent ev)
        {
            UpdateAbyssArtifactsState(ev);

            string zoneName = ev.Layer == 2
                ? "Upper Reshanta (Abyss Layer 2)"
                : "Reshanta (Abyss)";

            bool clearedArena = false;
            lock (_lock)
            {
                _lastAbyssMapEntryUtc = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;
                if (_activeArenaMatch is not null)
                {
                    _activeArenaMatch = null;
                    clearedArena = true;
                }
            }
            if (clearedArena)
                SafeInvoke(ActiveArenaMatchChanged, (ActiveArenaMatchDto?)null);

            bool notified = HandleAbyssSignal(zoneName, "Abyss Map Entry (0xE305)", isMobSignal: false, forceZoneUpdate: true);

            // If session was already active and zone didn't change, still push SSE so updated live artifact holdings appear immediately
            if (!notified)
            {
                var active = GetExtendedState().ActiveAbyssSession;
                if (active is not null)
                    SafeInvokeSessionChanged(active, "updated");
            }
        }

        private void OnAbyssArtifactsUpdated(Aion2AbyssZoneEvent ev)
        {
            UpdateAbyssArtifactsState(ev);
            var now = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;
            lock (_lock)
            {
                _lastAbyssArtifactUtc = now;
                if (_inAbyssZone)
                {
                    _lastAbyssSignalUtc = now;
                    _lastSessionActivityUtc = now;
                }
            }

            var active = GetExtendedState().ActiveAbyssSession;
            if (active is not null)
                SafeInvokeSessionChanged(active, "updated");
        }

        private void UpdateAbyssArtifactsState(Aion2AbyssZoneEvent ev)
        {
            var nowIso = (ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc).ToString("O");
            lock (_lock)
            {
                if (ev.Wars is not null)
                {
                    foreach (var war in ev.Wars)
                    {
                        _abyssArtifactWars[war.EventId] = new AbyssArtifactWarDto
                        {
                            EventId = war.EventId,
                            Layer = war.Layer,
                            SinceMs = war.SinceMs,
                            UntilMs = war.UntilMs,
                            UpdatedUtc = nowIso
                        };
                    }
                    if (_abyssArtifactWars.Count > 64)
                    {
                        var staleWars = _abyssArtifactWars
                            .OrderBy(kv => kv.Value.UpdatedUtc, StringComparer.Ordinal)
                            .Take(_abyssArtifactWars.Count - 32)
                            .Select(kv => kv.Key)
                            .ToList();
                        foreach (var k in staleWars) _abyssArtifactWars.Remove(k);
                    }
                }

                if (ev.Artifacts is not null)
                {
                    foreach (var art in ev.Artifacts)
                    {
                        _abyssArtifacts[art.ArtifactId] = new AbyssArtifactHoldingDto
                        {
                            ArtifactId = art.ArtifactId,
                            Name = art.Name,
                            Layer = art.Layer,
                            OwnerCode = art.OwnerCode,
                            OwnerFaction = art.OwnerFaction,
                            UpdatedUtc = nowIso
                        };
                    }
                }
            }
        }

        private void OnLootDropped(Aion2LootDropEvent ev)
        {
            if (ev.ItemId == 0 || ev.Count == 0)
                return;

            var now = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;
            bool inAbyss;
            lock (_lock)
            {
                inAbyss = _inAbyssZone;
            }
            var ext = GetExtendedState();
            if (!inAbyss && ext.ActiveAbyssSession is null)
                return;

            // Deduplicate matching 0x561E drop + 0x561B gain within 3 seconds
            lock (_lock)
            {
                if (_recentAbyssLootItemIds.TryGetValue(ev.ItemId, out var prevUtc) &&
                    (now - prevUtc).TotalSeconds < 3.0)
                {
                    return;
                }
                _recentAbyssLootItemIds[ev.ItemId] = now;
                if (_recentAbyssLootItemIds.Count > 256)
                {
                    var stale = _recentAbyssLootItemIds
                        .Where(kv => (now - kv.Value).TotalSeconds > 30)
                        .Select(kv => kv.Key)
                        .ToList();
                    foreach (var k in stale) _recentAbyssLootItemIds.Remove(k);
                }
            }

            string source = ev.IsGainedPacket ? "Abyss Loot (0x561B)" : "Abyss Drop (0x561E)";
            if (ev.SourceEntityId != 0 &&
                _combat.TryGetMobContext(ev.SourceEntityId, out _, out var mobName, out _, out _, out _) &&
                !string.IsNullOrWhiteSpace(mobName))
            {
                source = mobName;
            }

            var lang = _store.GetSettings().Language;
            var (itemName, rarity, iconUrl, _) = _catalog.GetItemInfo(ev.ItemId, lang);
            bool isKinahItem = IsKinahCurrencyItem(itemName);
            bool isAbyssPointsItem = IsAbyssPointsCurrencyItem(itemName);
            int safeQty = (int)Math.Min(ev.Count, int.MaxValue);

            AddAbyssLootInternal(new AddAbyssLootRequest
            {
                ItemName = itemName,
                IconUrl = iconUrl,
                Rarity = rarity,
                Quantity = safeQty,
                EstimatedKinah = isKinahItem ? 1 : 0,
                Source = source,
                SessionId = ext.ActiveAbyssSession?.Id
            });

            if (isAbyssPointsItem && safeQty > 0 && ext.ActiveAbyssSession is not null)
            {
                _store.Update(FileName, () => new PvpExtendedStateDto(), persisted =>
                {
                    if (persisted.ActiveAbyssSession is not null)
                        persisted.ActiveAbyssSession.AbyssPointsGained += safeQty;
                    return persisted;
                });
            }
        }

        private void OnSelfCharacterDetected(Aion2PlayerInfoEvent ev)
        {
            var now = DateTime.UtcNow;
            ActiveArenaMatchDto? drawArena = null;
            bool clearedArena = false;

            lock (_lock)
            {
                // 0x3633 fires on teleport / portal / map change:
                // reset stale non-Abyss mob counters from the previous map so joining Abyss auto-starts on the very first signal,
                // and track post-teleport non-Abyss mobs for clean auto-end when leaving Abyss.
                _lastSelfReloadUtc = now;
                _lastAbyssMapEntryUtc = DateTime.MinValue;
                _consecutiveNonAbyssMobs = 0;
                _nonAbyssMobsSinceReload = 0;
                _abyssSignalsSinceReload = 0;
                _lastNonAbyssMobName = "";

                // If an active Arena match was running and we teleported out (0x3633), either record a Draw if it lasted >= 120s
                // with real two-way combat damage (round timer expiry), or clear the stale banner.
                if (_activeArenaMatch is not null)
                {
                    double elapsedSec = 0;
                    if (DateTime.TryParse(_activeArenaMatch.StartedAtUtc, out var started))
                        elapsedSec = (now - started.ToUniversalTime()).TotalSeconds;

                    if (elapsedSec >= 120.0 &&
                        _activeArenaMatch.DamageDealt > 0 &&
                        _activeArenaMatch.DamageTaken > 0)
                    {
                        drawArena = CloneArenaMatch(_activeArenaMatch);
                    }

                    _activeArenaMatch = null;
                    _recentPvpOpponents.Clear();
                    clearedArena = true;
                }
            }

            SeedOfficialAbyssMatchupIfNeeded();

            if (drawArena is not null)
                RecordAutoArenaResult(drawArena, "Draw", null, null);
            if (clearedArena)
                SafeInvoke(ActiveArenaMatchChanged, (ActiveArenaMatchDto?)null);
        }

        private void OnMobSummoned(Aion2MobSummonEvent ev)
        {
            if (ev.OwnerId.HasValue)
                return;

            var now = DateTime.UtcNow;
            bool isTrainingOrDummy = ev.IsDummy || IsTrainingOrDummyMobName(ev.MobName);
            bool isPveDungeon = isTrainingOrDummy || _catalog.IsPvEDungeonMob(ev.MobCode);
            bool isAbyss = !isTrainingOrDummy && !isPveDungeon && _catalog.IsAbyssMob(ev.MobCode, ev.MobName);
            bool clearedArena = false;

            lock (_lock)
            {
                _spottedMobs[ev.EntityId] = (ev.MobCode, ev.MobName, ev.IsBoss, isAbyss, now);
                if (isAbyss)
                {
                    _lastAbyssMobSignalUtc = now;
                    // Abyss mob presence means we are in open-world Abyss, not Arena of Solitude
                    if (_activeArenaMatch is not null)
                    {
                        _activeArenaMatch = null;
                        clearedArena = true;
                    }
                }
                else
                {
                    if (isTrainingOrDummy)
                        _lastTrainingGroundsUtc = now;
                    if (isPveDungeon)
                        _lastPvEDungeonMobUtc = now;

                    if ((ev.IsBoss || isTrainingOrDummy) && _activeArenaMatch is not null)
                    {
                        _activeArenaMatch = null;
                        clearedArena = true;
                    }
                }
                PruneTrackingMapsLocked(now);
            }

            if (clearedArena)
                SafeInvoke(ActiveArenaMatchChanged, (ActiveArenaMatchDto?)null);

            if (isAbyss)
            {
                var zoneHint = _catalog.GetAbyssZoneHint(ev.MobCode, ev.MobName);
                var label = string.IsNullOrWhiteSpace(ev.MobName) || ev.MobName == "???"
                    ? $"Abyss Entity #{ev.MobCode}"
                    : $"Abyss Mob: {ev.MobName}";
                HandleAbyssSignal(zoneHint, label, isMobSignal: true);
            }
            else
            {
                HandleNonAbyssMobSeen(ev.MobCode, ev.MobName, ev.IsBoss, isTrainingOrDummy);
            }
        }

        private void OnPlayerSpotted(Aion2PlayerInfoEvent ev)
        {
            if (ev.IsSelf || string.IsNullOrWhiteSpace(ev.PlayerName))
                return;

            // Never treat a known mob / Training Scarecrow / dummy as a player!
            if (_combat.TryGetMobContext(ev.EntityId, out _, out _, out _, out _, out _) ||
                IsTrainingOrDummyMobName(ev.PlayerName))
                return;

            var now = DateTime.UtcNow;
            var (selfServerId, selfServerName, selfRegion) = ResolveSelfServerContext();
            string spottedServerName = ev.ServerId > 0 ? _catalog.ServerIdToName(ev.ServerId) : "";
            string spottedRegion = ev.ServerId > 0 ? _catalog.ServerIdToRegion(ev.ServerId) : "";

            bool isHostileFaction = IsHostileFactionServer(ev.ServerId);
            bool isLiveMatchupEnemy = IsEnemyServerInLiveMatchup(selfServerId, ev.ServerId);
            bool isPairedOpponent = IsPairedAbyssOpponentServer(selfServerId, selfServerName, selfRegion, ev.ServerId, spottedServerName);
            bool sameRegion = string.IsNullOrWhiteSpace(selfRegion) ||
                              string.IsNullOrWhiteSpace(spottedRegion) ||
                              string.Equals(selfRegion, spottedRegion, StringComparison.OrdinalIgnoreCase);
            bool isKnownServer = ev.ServerId > 0 && (_catalog.IsExactKnownServerId(ev.ServerId) || _catalog.IsKnownServerId(ev.ServerId));
            bool isDifferentServer = selfServerId > 0 &&
                                     isKnownServer &&
                                     ev.ServerId != selfServerId &&
                                     sameRegion;
            bool isPartyMate = !isHostileFaction && !isLiveMatchupEnemy && _combat.IsPartyMember(ev.EntityId, ev.PlayerName);

            string? resolvedClass = !string.IsNullOrWhiteSpace(ev.ClassName)
                ? ev.ClassName
                : _combat.GetEntityClassName(ev.EntityId);
            if (string.Equals(resolvedClass, "NPC", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(resolvedClass, "Dummy", StringComparison.OrdinalIgnoreCase))
                return;

            bool shouldStartAbyss = false;
            string abyssReason = "";
            ActiveArenaMatchDto? enrichedArena = null;
            (string Region, string MyServer, string EnemyServer)? opponentServerNotice = null;

            lock (_lock)
            {
                bool inNonAbyssZone = IsCurrentlyInNonAbyssOrTrainingZoneLocked(now);
                bool hasAbyssSignal = HasRecentAbyssSignalLocked(now);

                // Strict hostile Abyss enemy detection:
                // 1) NEVER trigger in Training Grounds / PvE dungeons / non-Abyss zones.
                // 2) Cross-server SAME-faction players (e.g. Munin 2313 vs Lumiel 2304 in sanctum/dungeons)
                //    MUST NEVER trigger an Abyss session unless live 0x400A explicitly placed them on the opposing
                //    Abyss side AND we have a confirmed Abyss signal (0xE305 / 0xE307 / Abyss mob / real PvP hit).
                // 3) Opposite-faction players (1xxx Elyos vs 2xxx Asmodian) trigger ONLY when matching the active
                //    Abyss matchup / official paired server OR accompanied by a confirmed Abyss signal.
                bool effectiveEnemy = !inNonAbyssZone && !isPartyMate &&
                    ((isHostileFaction && (isLiveMatchupEnemy || isPairedOpponent || hasAbyssSignal)) ||
                     (isLiveMatchupEnemy && hasAbyssSignal));

                bool wasPreviouslyEnemy = _spottedPlayers.TryGetValue(ev.EntityId, out var prev) && prev.IsEnemy;
                if (string.IsNullOrWhiteSpace(resolvedClass) && prev is not null)
                    resolvedClass = prev.ClassName;

                var cleanPlayerName = ev.PlayerName.Trim();
                var record = new SpottedPlayerRecord
                {
                    EntityId = ev.EntityId,
                    Name = cleanPlayerName,
                    ClassName = resolvedClass,
                    ServerId = ev.ServerId > 0 ? ev.ServerId : (prev?.ServerId ?? 0),
                    ServerName = !string.IsNullOrWhiteSpace(spottedServerName) ? spottedServerName : (prev?.ServerName ?? ""),
                    IsHostileFaction = isHostileFaction || (prev?.IsHostileFaction ?? false),
                    IsDifferentServer = isDifferentServer || (prev?.IsDifferentServer ?? false),
                    IsEnemy = effectiveEnemy || (wasPreviouslyEnemy && !inNonAbyssZone && (isHostileFaction || isLiveMatchupEnemy)),
                    SeenUtc = now
                };
                _spottedPlayers[ev.EntityId] = record;

                if (record.IsEnemy && !wasPreviouslyEnemy)
                    _hostilePlayersSeen++;

                // Only update detected Abyss opponent server from 0x3645 when we are actually in Abyss
                // with an opposite-faction (or live 0x400A enemy) player — NEVER overwrite official pairings
                // from cross-server same-faction players in dungeons/hubs!
                bool hasFreshLiveMatchup = _abyssMatchupFromLivePacket &&
                                           _currentAbyssMatchup.Count >= 2 &&
                                           _lastAbyssMatchupUtc != DateTime.MinValue &&
                                           (now - _lastAbyssMatchupUtc).TotalHours < 4.0;
                if (effectiveEnemy && isDifferentServer && hasAbyssSignal && (isHostileFaction || isLiveMatchupEnemy) &&
                    !string.IsNullOrWhiteSpace(spottedServerName) &&
                    (!hasFreshLiveMatchup || isLiveMatchupEnemy))
                {
                    if (!_opponentServerEntities.TryGetValue(ev.ServerId, out var seenSet))
                    {
                        seenSet = new HashSet<ulong>();
                        _opponentServerEntities[ev.ServerId] = seenSet;
                    }
                    seenSet.Add(ev.EntityId);

                    int bestSrvId = ev.ServerId;
                    int bestScore = (isHostileFaction ? 1000 : 0) + seenSet.Count;
                    foreach (var kv in _opponentServerEntities)
                    {
                        if (kv.Key == selfServerId || !_catalog.IsExactKnownServerId(kv.Key))
                            continue;
                        if (!IsHostileFactionServer(kv.Key) && !IsEnemyServerInLiveMatchup(selfServerId, kv.Key))
                            continue;
                        int score = (IsHostileFactionServer(kv.Key) ? 1000 : 0) + kv.Value.Count;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestSrvId = kv.Key;
                        }
                    }

                    string bestSrvName = _catalog.ServerIdToName(bestSrvId);
                    if (!string.IsNullOrWhiteSpace(bestSrvName))
                    {
                        _detectedOpponentServerId = bestSrvId;
                        _detectedOpponentServerName = bestSrvName;
                        _detectedOpponentRegion = !string.IsNullOrWhiteSpace(selfRegion)
                            ? selfRegion
                            : _catalog.ServerIdToRegion(bestSrvId);

                        if (!string.IsNullOrWhiteSpace(selfServerName) &&
                            !string.Equals(selfServerName, bestSrvName, StringComparison.OrdinalIgnoreCase))
                        {
                            var pair = (selfServerId, bestSrvId);
                            bool pairChanged = pair != _lastOpponentServerEventPair;
                            bool throttleElapsed = (now - _lastOpponentServerEventUtc).TotalSeconds >= 60;
                            if (pairChanged || throttleElapsed)
                            {
                                _lastOpponentServerEventPair = pair;
                                _lastOpponentServerEventUtc = now;
                                opponentServerNotice = (
                                    string.IsNullOrWhiteSpace(_detectedOpponentRegion) ? "eu" : _detectedOpponentRegion,
                                    selfServerName,
                                    bestSrvName);
                            }
                        }
                    }
                }

                // Enrich any active PvP opponent / Arena match with newly decoded 0x3645 player name/class/server
                if (_recentPvpOpponents.TryGetValue(ev.EntityId, out var opp))
                {
                    var prevOppName = opp.Name;
                    opp.Name = record.Name;
                    if (!string.IsNullOrWhiteSpace(record.ClassName))
                        opp.ClassName = record.ClassName;
                    if (record.ServerId > 0)
                        opp.ServerId = record.ServerId;
                    if (record.IsHostileFaction)
                        opp.IsHostileFaction = true;
                    if (record.IsDifferentServer)
                        opp.IsDifferentServer = true;

                    if (_activeArenaMatch is not null)
                    {
                        ReplaceArenaOpponentNameLocked(_activeArenaMatch, prevOppName, record.Name);
                    }
                }

                if (_activeArenaMatch is not null &&
                    (_activeArenaMatch.OpponentEntityId == ev.EntityId ||
                     (_recentPvpOpponents.ContainsKey(ev.EntityId) && IsPlaceholderPlayerName(_activeArenaMatch.OpponentName))))
                {
                    var prevName = _activeArenaMatch.OpponentName;
                    _activeArenaMatch.OpponentEntityId = ev.EntityId;
                    _activeArenaMatch.OpponentName = record.Name;
                    ReplaceArenaOpponentNameLocked(_activeArenaMatch, prevName, record.Name);
                    if (!string.IsNullOrWhiteSpace(record.ClassName))
                    {
                        _activeArenaMatch.OpponentClass = record.ClassName;
                        _activeArenaMatch.OpponentClassIconUrl = _catalog.GetClassIconPath(record.ClassName);
                    }
                    enrichedArena = CloneArenaMatch(_activeArenaMatch);
                }

                if (effectiveEnemy && _activeArenaMatch is null)
                {
                    shouldStartAbyss = true;
                    abyssReason = !string.IsNullOrWhiteSpace(record.ServerName)
                        ? $"Enemy Spotted: {record.Name} ({record.ServerName})"
                        : $"Hostile Player: {record.Name}";
                }

                PruneTrackingMapsLocked(now);
            }

            if (opponentServerNotice.HasValue)
            {
                var n = opponentServerNotice.Value;
                SafeInvokeOpponentDetected(n.Region, n.MyServer, n.EnemyServer);
            }

            if (enrichedArena is not null)
                SafeInvoke(ActiveArenaMatchChanged, (ActiveArenaMatchDto?)enrichedArena);

            if (shouldStartAbyss)
            {
                HandleAbyssSignal("Reshanta (Abyss)", abyssReason, isMobSignal: false);
            }
        }

        private void OnPvpCombatSignal(Aion2PvpCombatSignal sig)
        {
            var now = sig.TimestampUtc == default ? DateTime.UtcNow : sig.TimestampUtc;
            ulong selfId = _combat.GetSelfEntityId();

            // Determine who the enemy player is relative to self; ignore third-party PvP hits that do not involve self
            // once selfId is known so bystander skirmishes never start fake Arena matches or corrupt our damage stats!
            bool isSelfTarget = sig.IsSelfTarget || (selfId != 0 && sig.TargetId == selfId);
            bool isSelfActor = sig.IsSelfActor || (selfId != 0 && sig.ActorId == selfId);
            if (selfId != 0 && !isSelfTarget && !isSelfActor)
            {
                lock (_lock) { _pvpHitsDetected++; }
                return;
            }

            bool isIncomingToSelf = isSelfTarget;
            ulong enemyId = isIncomingToSelf ? sig.ActorId : sig.TargetId;
            string enemyName = isIncomingToSelf ? sig.ActorName : sig.TargetName;
            string? enemyClass = isIncomingToSelf ? sig.ActorClass : sig.TargetClass;
            int enemyServerId = isIncomingToSelf ? sig.ActorServerId : sig.TargetServerId;

            if (enemyId == 0 || (selfId != 0 && enemyId == selfId))
                return;

            // Enrich enemy identity/class from combat engine and skill code when packet fields are partial
            if (string.IsNullOrWhiteSpace(enemyClass) && isIncomingToSelf && sig.SkillCode > 0)
                enemyClass = _catalog.GetClassBySkillCode(sig.SkillCode);
            if (_combat.TryGetPlayerContext(enemyId, out var ctxName, out var ctxCls, out var ctxSrv, out var ctxIsSelf) && !ctxIsSelf)
            {
                if (!string.IsNullOrWhiteSpace(ctxName) && (string.IsNullOrWhiteSpace(enemyName) || IsPlaceholderPlayerName(enemyName)))
                    enemyName = ctxName;
                if (string.IsNullOrWhiteSpace(enemyClass) && !string.IsNullOrWhiteSpace(ctxCls))
                    enemyClass = ctxCls;
                if (enemyServerId <= 0 && ctxSrv > 0)
                    enemyServerId = ctxSrv;
            }

            var (selfServerId, selfServerName, selfRegion) = ResolveSelfServerContext();
            bool enemyIsHostileFaction = IsHostileFactionServer(enemyServerId);
            bool enemyIsLiveMatchup = IsEnemyServerInLiveMatchup(selfServerId, enemyServerId);
            string enemyServerName = enemyServerId > 0 ? _catalog.ServerIdToName(enemyServerId) : "";
            bool enemyIsPairedOpponent = IsPairedAbyssOpponentServer(selfServerId, selfServerName, selfRegion, enemyServerId, enemyServerName);
            bool enemyIsDifferentServer = selfServerId > 0 &&
                                          enemyServerId > 0 &&
                                          enemyServerId != selfServerId &&
                                          _catalog.IsExactKnownServerId(enemyServerId);
            bool triggerAbyss = false;
            string abyssReason = "";
            bool arenaEventNeeded = false;
            ActiveArenaMatchDto? arenaPayload = null;
            (string Region, string MyServer, string EnemyServer)? opponentServerNotice = null;

            lock (_lock)
            {
                _pvpHitsDetected++;
                _livePvpHitsThisSession++;
                _lastRealPvpHitUtc = now;

                if (!isIncomingToSelf)
                {
                    _recentDamagedTargets[enemyId] = now;
                    RecordTargetDamageAttributionLocked(enemyId, sig.ActorId, isSelfActor, now);
                }

                if (_spottedPlayers.TryGetValue(enemyId, out var sp))
                {
                    if (!string.IsNullOrWhiteSpace(sp.Name) && !IsPlaceholderPlayerName(sp.Name)) enemyName = sp.Name;
                    if (string.IsNullOrWhiteSpace(enemyClass) && !string.IsNullOrWhiteSpace(sp.ClassName)) enemyClass = sp.ClassName;
                    if (enemyServerId <= 0 && sp.ServerId > 0) enemyServerId = sp.ServerId;
                    if (sp.IsHostileFaction) enemyIsHostileFaction = true;
                    if (sp.IsDifferentServer) enemyIsDifferentServer = true;
                    sp.IsEnemy = true;
                    sp.SeenUtc = now;
                }
                else
                {
                    string srvName = enemyServerId > 0 ? _catalog.ServerIdToName(enemyServerId) : "";
                    _spottedPlayers[enemyId] = new SpottedPlayerRecord
                    {
                        EntityId = enemyId,
                        Name = string.IsNullOrWhiteSpace(enemyName) ? $"Player #{enemyId % 10000}" : enemyName,
                        ClassName = enemyClass,
                        ServerId = enemyServerId,
                        ServerName = srvName,
                        IsHostileFaction = enemyIsHostileFaction,
                        IsDifferentServer = enemyIsDifferentServer,
                        IsEnemy = true,
                        SeenUtc = now
                    };
                }

                if (string.IsNullOrWhiteSpace(enemyClass))
                    enemyClass = _combat.GetEntityClassName(enemyId);

                if (string.IsNullOrWhiteSpace(enemyName))
                    enemyName = !string.IsNullOrWhiteSpace(enemyClass)
                        ? $"{enemyClass} #{enemyId % 10000}"
                        : $"Player #{enemyId % 10000}";

                if (isIncomingToSelf)
                    _lastHostileAttacker = (enemyId, enemyName, enemyClass, now);

                // Prune stale opponents (> 90s inactive) before counting active enemies
                var staleOpps = _recentPvpOpponents
                    .Where(kv => (now - kv.Value.LastHitUtc).TotalSeconds > 90)
                    .Select(kv => kv.Key)
                    .ToList();
                foreach (var k in staleOpps)
                    _recentPvpOpponents.Remove(k);

                string prevOppName = "";
                if (!_recentPvpOpponents.TryGetValue(enemyId, out var opp))
                {
                    opp = new TrackedPvpOpponent
                    {
                        EntityId = enemyId,
                        Name = enemyName,
                        ClassName = enemyClass,
                        ServerId = enemyServerId,
                        IsHostileFaction = enemyIsHostileFaction,
                        IsDifferentServer = enemyIsDifferentServer,
                        FirstHitUtc = now,
                        LastHitUtc = now,
                        IsDead = false
                    };
                    _recentPvpOpponents[enemyId] = opp;
                }
                else
                {
                    prevOppName = opp.Name;
                    opp.LastHitUtc = now;
                    opp.IsDead = false;
                    if (!string.IsNullOrWhiteSpace(enemyName) && !IsPlaceholderPlayerName(enemyName))
                        opp.Name = enemyName;
                    if (!string.IsNullOrWhiteSpace(enemyClass))
                        opp.ClassName = enemyClass;
                    if (enemyServerId > 0)
                        opp.ServerId = enemyServerId;
                    if (enemyIsHostileFaction)
                        opp.IsHostileFaction = true;
                    if (enemyIsDifferentServer)
                        opp.IsDifferentServer = true;
                }

                if (isIncomingToSelf)
                    opp.DamageTaken += sig.Amount;
                else
                    opp.DamageDealt += sig.Amount;

                int distinctOpponents = _recentPvpOpponents.Values.Count(o => !o.IsDead);
                if (distinctOpponents == 0) distinctOpponents = _recentPvpOpponents.Count;
                bool abyssMobsActive = _lastAbyssMobSignalUtc != DateTime.MinValue &&
                                       (now - _lastAbyssMobSignalUtc).TotalSeconds <= 180;
                bool inExplicitAbyssMap = _inAbyssZone &&
                                          _lastAbyssMapEntryUtc != DateTime.MinValue &&
                                          _abyssSignalsSinceReload > 0;
                bool inNonAbyssZone = IsCurrentlyInNonAbyssOrTrainingZoneLocked(now);

                // Update detected Abyss opponent server ONLY during real open-world Abyss PvP (never during 1v1 Arena!)
                if ((inExplicitAbyssMap || abyssMobsActive || distinctOpponents >= 4) &&
                    enemyIsDifferentServer && (enemyIsHostileFaction || enemyIsLiveMatchup) && enemyServerId > 0)
                {
                    string enemySrvName = _catalog.ServerIdToName(enemyServerId);
                    if (!string.IsNullOrWhiteSpace(enemySrvName))
                    {
                        if (!_opponentServerEntities.TryGetValue(enemyServerId, out var set))
                        {
                            set = new HashSet<ulong>();
                            _opponentServerEntities[enemyServerId] = set;
                        }
                        set.Add(enemyId);
                        _detectedOpponentServerId = enemyServerId;
                        _detectedOpponentServerName = enemySrvName;
                        _detectedOpponentRegion = !string.IsNullOrWhiteSpace(selfRegion)
                            ? selfRegion
                            : _catalog.ServerIdToRegion(enemyServerId);

                        if (!string.IsNullOrWhiteSpace(selfServerName) &&
                            !string.Equals(selfServerName, enemySrvName, StringComparison.OrdinalIgnoreCase))
                        {
                            var pair = (selfServerId, enemyServerId);
                            if (pair != _lastOpponentServerEventPair || (now - _lastOpponentServerEventUtc).TotalSeconds >= 60)
                            {
                                _lastOpponentServerEventPair = pair;
                                _lastOpponentServerEventUtc = now;
                                opponentServerNotice = (
                                    string.IsNullOrWhiteSpace(_detectedOpponentRegion) ? "eu" : _detectedOpponentRegion,
                                    selfServerName,
                                    enemySrvName);
                            }
                        }
                    }
                }

                // Open-world Abyss PvP trigger:
                // - Never start Abyss in Training Grounds / PvE dungeons
                // - Never start a fake Abyss session from a 1v1/3v3 Arena of Solitude duel against another server!
                bool isOpenWorldAbyssPvp = !inNonAbyssZone && (
                    inExplicitAbyssMap ||
                    abyssMobsActive ||
                    distinctOpponents >= 4 ||
                    (_activeArenaMatch is null && enemyIsHostileFaction && (enemyIsLiveMatchup || enemyIsPairedOpponent || _inAbyssZone)) ||
                    (_activeArenaMatch is null && enemyIsLiveMatchup && _inAbyssZone));

                if (isOpenWorldAbyssPvp)
                {
                    triggerAbyss = true;
                    abyssReason = distinctOpponents >= 4
                        ? $"Open-World PvP ({distinctOpponents} Enemies)"
                        : (enemyIsHostileFaction || enemyIsLiveMatchup)
                            ? $"PvP Combat: {opp.Name}"
                            : $"Abyss PvP: {opp.Name}";
                }

                // Auto Arena of Solitude pattern: 1..3 live enemy players with NO explicit 0xE305 Abyss map entry and NO Abyss/Fortress mobs active!
                if (!inExplicitAbyssMap && !abyssMobsActive && !inNonAbyssZone && distinctOpponents is >= 1 and <= 3)
                {
                    string mode = distinctOpponents == 1 ? "1v1" : "3v3";
                    string displayClass = string.IsNullOrWhiteSpace(opp.ClassName) ? "Unknown" : opp.ClassName!;
                    string classIcon = _catalog.GetClassIconPath(displayClass);

                    if (_activeArenaMatch is null)
                    {
                        _activeArenaMatch = new ActiveArenaMatchDto
                        {
                            Id = "arn-live-" + Guid.NewGuid().ToString("N")[..6],
                            OpponentEntityId = opp.EntityId,
                            OpponentName = opp.Name,
                            OpponentClass = displayClass,
                            OpponentClassIconUrl = classIcon,
                            Mode = mode,
                            DamageDealt = isIncomingToSelf ? 0 : sig.Amount,
                            DamageTaken = isIncomingToSelf ? sig.Amount : 0,
                            StartedAtUtc = now.ToString("O"),
                            LastActivityUtc = now.ToString("O"),
                            AutoDetected = true,
                            Opponents = new List<string> { opp.Name }
                        };
                        _lastAutoDetectReason = $"Arena {mode}: vs {opp.Name} ({displayClass})";
                        _lastArenaBroadcastUtc = now;
                        arenaEventNeeded = true;
                        arenaPayload = CloneArenaMatch(_activeArenaMatch);
                    }
                    else
                    {
                        _activeArenaMatch.Mode = mode;
                        _activeArenaMatch.LastActivityUtc = now.ToString("O");
                        if (isIncomingToSelf)
                            _activeArenaMatch.DamageTaken += sig.Amount;
                        else
                            _activeArenaMatch.DamageDealt += sig.Amount;

                        if (!string.IsNullOrWhiteSpace(prevOppName))
                            ReplaceArenaOpponentNameLocked(_activeArenaMatch, prevOppName, opp.Name);

                        if (_activeArenaMatch.OpponentEntityId == opp.EntityId ||
                            _activeArenaMatch.OpponentEntityId == 0 ||
                            (IsPlaceholderPlayerName(_activeArenaMatch.OpponentName) && !IsPlaceholderPlayerName(opp.Name)))
                        {
                            var oldPrimary = _activeArenaMatch.OpponentName;
                            _activeArenaMatch.OpponentEntityId = opp.EntityId;
                            if (!IsPlaceholderPlayerName(opp.Name) || string.IsNullOrWhiteSpace(_activeArenaMatch.OpponentName))
                            {
                                _activeArenaMatch.OpponentName = opp.Name;
                                ReplaceArenaOpponentNameLocked(_activeArenaMatch, oldPrimary, opp.Name);
                            }
                            if (!string.IsNullOrWhiteSpace(opp.ClassName))
                            {
                                _activeArenaMatch.OpponentClass = opp.ClassName;
                                _activeArenaMatch.OpponentClassIconUrl = _catalog.GetClassIconPath(opp.ClassName);
                            }
                        }

                        if (!_activeArenaMatch.Opponents.Any(n => string.Equals(n, opp.Name, StringComparison.OrdinalIgnoreCase)))
                            _activeArenaMatch.Opponents.Add(opp.Name);

                        if ((now - _lastArenaBroadcastUtc).TotalSeconds >= 1.0)
                        {
                            _lastArenaBroadcastUtc = now;
                            arenaEventNeeded = true;
                            arenaPayload = CloneArenaMatch(_activeArenaMatch);
                        }
                    }
                }
                else if ((inExplicitAbyssMap || abyssMobsActive || distinctOpponents >= 4) && _activeArenaMatch is not null)
                {
                    // Escalated to open-world Abyss PvP -> clear Arena duel state
                    _activeArenaMatch = null;
                    arenaEventNeeded = true;
                    arenaPayload = null;
                }
            }

            if (opponentServerNotice.HasValue)
            {
                var n = opponentServerNotice.Value;
                SafeInvokeOpponentDetected(n.Region, n.MyServer, n.EnemyServer);
            }

            if (triggerAbyss)
            {
                HandleAbyssSignal("Reshanta (Abyss)", abyssReason, isMobSignal: false);
            }

            if (arenaEventNeeded)
                SafeInvoke(ActiveArenaMatchChanged, arenaPayload);
        }

        private void OnLiveCombatEvent(Aion2DamageEvent ev)
        {
            if (ev.IsHeal)
                return;

            var now = DateTime.UtcNow;
            ulong selfId = _combat.GetSelfEntityId();
            bool isSelfActor = selfId == 0 || ev.ActorId == selfId;
            bool targetIsAbyssMob = false;
            bool targetIsEnemyPlayer = false;
            string? abyssZoneHint = null;
            string? signalReason = null;

            lock (_lock)
            {
                _livePvpHitsThisSession++;
                if (isSelfActor)
                    _recentDamagedTargets[ev.TargetId] = now;
                RecordTargetDamageAttributionLocked(ev.TargetId, ev.ActorId, isSelfActor, now);

                bool inNonAbyssZone = IsCurrentlyInNonAbyssOrTrainingZoneLocked(now);

                if (_spottedMobs.TryGetValue(ev.TargetId, out var mob) && mob.IsAbyss)
                {
                    targetIsAbyssMob = true;
                    _lastAbyssMobSignalUtc = now;
                    abyssZoneHint = _catalog.GetAbyssZoneHint(mob.MobCode, mob.MobName);
                    signalReason = $"Abyss Combat: {mob.MobName}";
                }
                else if (!inNonAbyssZone && _activeArenaMatch is null &&
                         _spottedPlayers.TryGetValue(ev.TargetId, out var pl) && pl.IsEnemy)
                {
                    targetIsEnemyPlayer = true;
                    abyssZoneHint = "Reshanta (Abyss)";
                    signalReason = $"PvP Combat: {pl.Name}";
                }
            }

            if (!targetIsAbyssMob && !targetIsEnemyPlayer &&
                _combat.TryGetMobContext(ev.TargetId, out var mc, out var mn, out _, out var isDummyMob, out var isAbyss) &&
                isAbyss && !isDummyMob && !IsTrainingOrDummyMobName(mn) && !_catalog.IsPvEDungeonMob(mc))
            {
                targetIsAbyssMob = true;
                lock (_lock) { _lastAbyssMobSignalUtc = now; }
                abyssZoneHint = _catalog.GetAbyssZoneHint(mc, mn);
                signalReason = $"Abyss Combat: {mn}";
            }

            if (targetIsAbyssMob || targetIsEnemyPlayer)
            {
                HandleAbyssSignal(abyssZoneHint ?? "Reshanta (Abyss)", signalReason ?? "Abyss Combat", isMobSignal: targetIsAbyssMob);
            }
        }

        private void OnIncomingDamage(Aion2DamageEvent ev)
        {
            if (ev.IsHeal)
                return;

            var now = DateTime.UtcNow;
            ulong selfId = _combat.GetSelfEntityId();
            if (selfId != 0 && ev.TargetId != selfId)
                return;

            bool attackerIsAbyssEnemy = false;
            string attackerName = "";
            string? attackerClass = !string.IsNullOrWhiteSpace(ev.ClassName)
                ? ev.ClassName
                : _catalog.GetClassBySkillCode(ev.SkillCode) ?? _combat.GetEntityClassName(ev.ActorId);

            bool inNonAbyssOrArena;
            bool hasAbyssSignal;
            lock (_lock)
            {
                inNonAbyssOrArena = IsCurrentlyInNonAbyssOrTrainingZoneLocked(now) || _activeArenaMatch is not null;
                hasAbyssSignal = HasRecentAbyssSignalLocked(now);

                if (_spottedPlayers.TryGetValue(ev.ActorId, out var pl))
                {
                    attackerName = pl.Name;
                    attackerClass ??= pl.ClassName;
                    _lastHostileAttacker = (ev.ActorId, pl.Name, attackerClass, now);
                    if (!inNonAbyssOrArena && pl.IsEnemy)
                        attackerIsAbyssEnemy = true;
                }
                else if (!string.IsNullOrWhiteSpace(attackerClass) || _combat.IsKnownPlayerEntity(ev.ActorId))
                {
                    attackerName = !string.IsNullOrWhiteSpace(attackerClass)
                        ? $"{attackerClass} #{ev.ActorId % 10000}"
                        : $"Player #{ev.ActorId % 10000}";
                    _lastHostileAttacker = (ev.ActorId, attackerName, attackerClass, now);
                }
            }

            if (!attackerIsAbyssEnemy && !inNonAbyssOrArena &&
                _combat.TryGetPlayerContext(ev.ActorId, out var pName, out var pCls, out var pSrv, out var isSelf) &&
                !isSelf)
            {
                attackerName = pName;
                attackerClass ??= pCls;
                lock (_lock)
                {
                    _lastHostileAttacker = (ev.ActorId, pName, attackerClass, now);
                }
                var (selfSrvId, selfSrvName, selfReg) = ResolveSelfServerContext();
                string attackerSrvName = pSrv > 0 ? _catalog.ServerIdToName(pSrv) : "";
                bool isHostileFaction = IsHostileFactionServer(pSrv);
                bool isLiveMatchupEnemy = IsEnemyServerInLiveMatchup(selfSrvId, pSrv);
                bool isPairedOpp = IsPairedAbyssOpponentServer(selfSrvId, selfSrvName, selfReg, pSrv, attackerSrvName);
                if ((isHostileFaction && (isLiveMatchupEnemy || isPairedOpp || hasAbyssSignal)) ||
                    (isLiveMatchupEnemy && hasAbyssSignal))
                {
                    attackerIsAbyssEnemy = true;
                }
            }

            if (attackerIsAbyssEnemy)
            {
                HandleAbyssSignal("Reshanta (Abyss)", $"Hostile Attack: {attackerName}", isMobSignal: false);
            }
        }

        private void OnRemainHpObserved(Aion2RemainHpEvent ev)
        {
            if (ev.EntityId == 0 || !ev.HasCurrentHp || ev.CurrentHp != 0)
                return;

            // Treat RemainHp == 0 as death signal for self or tracked PvP/Abyss entities (deduplicated with 0x8D04!)
            ProcessEntityDeath(ev.EntityId, fromRemainHpZero: true);
        }

        private void OnEntityDied(Aion2EntityDeathEvent ev)
        {
            if (ev.EntityId == 0)
                return;

            ProcessEntityDeath(ev.EntityId, fromRemainHpZero: false, ev.KillerEntityId, ev.KillerServerId, ev.KillerName);
        }

        private void ProcessEntityDeath(
            ulong entityId,
            bool fromRemainHpZero,
            ulong explicitKillerEntityId = 0,
            int explicitKillerServerId = 0,
            string? explicitKillerName = null)
        {
            var now = DateTime.UtcNow;

            // Deduplicate 0x8D00 (RemainHp == 0) and 0x8D04 (EntityDeath) within 5 seconds
            lock (_lock)
            {
                if (_recentEntityDeaths.TryGetValue(entityId, out var lastDeathUtc) &&
                    (now - lastDeathUtc).TotalSeconds < 5.0)
                {
                    return;
                }
                _recentEntityDeaths[entityId] = now;
            }

            ulong selfId = _combat.GetSelfEntityId();

            // 1) Self death during active Arena Match and/or active Abyss session
            if (selfId != 0 && entityId == selfId)
            {
                string? killerName = !string.IsNullOrWhiteSpace(explicitKillerName) ? explicitKillerName : null;
                string? killerClass = null;
                ActiveArenaMatchDto? lostArena = null;
                string? upgradeRecentWinToDrawId = null;

                lock (_lock)
                {
                    if (string.IsNullOrWhiteSpace(killerName) &&
                        _lastHostileAttacker.EntityId != 0 &&
                        (now - _lastHostileAttacker.HitUtc).TotalSeconds <= 30)
                    {
                        killerName = _lastHostileAttacker.Name;
                        killerClass = _lastHostileAttacker.ClassName;
                    }

                    if (_activeArenaMatch is not null)
                    {
                        lostArena = CloneArenaMatch(_activeArenaMatch);
                        _activeArenaMatch = null;
                        _recentPvpOpponents.Clear();
                    }
                    else if (!string.IsNullOrWhiteSpace(_lastAutoArenaOutcome.MatchId) &&
                             string.Equals(_lastAutoArenaOutcome.Result, "Win", StringComparison.OrdinalIgnoreCase) &&
                             (now - _lastAutoArenaOutcome.RecordedUtc).TotalSeconds <= 2.5)
                    {
                        // Simultaneous mutual death within 2.5s in Arena -> Draw!
                        upgradeRecentWinToDrawId = _lastAutoArenaOutcome.MatchId;
                        _lastAutoArenaOutcome = (_lastAutoArenaOutcome.MatchId, "Draw", _lastAutoArenaOutcome.OpponentEntityId, now);
                    }
                }

                if (!string.IsNullOrWhiteSpace(upgradeRecentWinToDrawId))
                {
                    TryUpgradeArenaMatchToDraw(upgradeRecentWinToDrawId);
                }

                if (lostArena is not null)
                {
                    RecordAutoArenaResult(lostArena, "Loss", killerName, killerClass);
                    SafeInvoke(ActiveArenaMatchChanged, (ActiveArenaMatchDto?)null);
                }

                var extState = GetExtendedState();
                if (extState.ActiveAbyssSession is not null)
                {
                    RecordAbyssEvent(new AbyssEventRequest
                    {
                        Type = "death",
                        TargetName = killerName,
                        TargetClass = killerClass
                    });
                }
                return;
            }

            // 2) Enemy Player or Abyss Mob death
            bool recentlyDamaged;
            bool isAssistOnly = false;
            bool isPvpOpponent = false;
            bool isEnemyAbyssPlayer = false;
            string enemyName = "";
            string? enemyClass = null;
            int enemyServerId = 0;
            bool isAbyssMob = false;
            int mobCode = 0;
            string mobName = "";
            bool mobIsBoss = false;
            bool abyssMobsActive;
            ulong attributedKillerId = explicitKillerEntityId;
            int attributedKillerServerId = explicitKillerServerId;
            ActiveArenaMatchDto? wonArena = null;
            string? upgradeRecentLossToDrawId = null;

            lock (_lock)
            {
                abyssMobsActive = _lastAbyssMobSignalUtc != DateTime.MinValue &&
                                  (now - _lastAbyssMobSignalUtc).TotalSeconds <= 180;

                recentlyDamaged = _recentDamagedTargets.TryGetValue(entityId, out var hitUtc) &&
                                  (now - hitUtc).TotalSeconds <= 30;
                if (recentlyDamaged)
                    _recentDamagedTargets.Remove(entityId);

                if (_targetDamageAttribution.TryGetValue(entityId, out var attr))
                {
                    _targetDamageAttribution.Remove(entityId);
                    bool selfDamagedRecently = attr.LastSelfHitUtc != DateTime.MinValue &&
                                               (now - attr.LastSelfHitUtc).TotalSeconds <= 30;
                    if (selfDamagedRecently)
                        recentlyDamaged = true;

                    if (attributedKillerId == 0 && attr.LastDamagerId != 0 && (now - attr.LastHitUtc).TotalSeconds <= 3.0)
                        attributedKillerId = attr.LastDamagerId;

                    // Classify as Assist when self tagged the enemy, another player landed the finishing blow within 3s,
                    // OR self's last hit was > 8s prior to death.
                    if (selfDamagedRecently &&
                        ((selfId != 0 && attributedKillerId != 0 && attributedKillerId != selfId) ||
                         (now - attr.LastSelfHitUtc).TotalSeconds > 8.0))
                    {
                        isAssistOnly = true;
                    }
                }

                if (explicitKillerEntityId != 0 && selfId != 0)
                {
                    if (explicitKillerEntityId == selfId)
                    {
                        recentlyDamaged = true;
                        isAssistOnly = false;
                    }
                    else if (recentlyDamaged)
                    {
                        isAssistOnly = true;
                    }
                }

                if (attributedKillerServerId == 0 && attributedKillerId != 0 &&
                    _spottedPlayers.TryGetValue(attributedKillerId, out var killerSpot))
                {
                    attributedKillerServerId = killerSpot.ServerId;
                }

                if (_recentPvpOpponents.TryGetValue(entityId, out var pvpOpp))
                {
                    isPvpOpponent = true;
                    isEnemyAbyssPlayer = pvpOpp.IsHostileFaction || IsEnemyServerInLiveMatchup(ResolveSelfServerContext().ServerId, pvpOpp.ServerId);
                    enemyName = pvpOpp.Name;
                    enemyClass = pvpOpp.ClassName;
                    enemyServerId = pvpOpp.ServerId;
                    pvpOpp.IsDead = true;

                    if (_activeArenaMatch is not null)
                    {
                        bool allOpponentsDead = _activeArenaMatch.Mode == "1v1" ||
                                                _recentPvpOpponents.Values.All(o => o.IsDead || (now - o.LastHitUtc).TotalSeconds > 45);
                        if (allOpponentsDead)
                        {
                            wonArena = CloneArenaMatch(_activeArenaMatch);
                            _activeArenaMatch = null;
                            _recentPvpOpponents.Clear();
                        }
                    }
                }
                else if (_activeArenaMatch is not null && _activeArenaMatch.OpponentEntityId == entityId)
                {
                    isPvpOpponent = true;
                    enemyName = _activeArenaMatch.OpponentName;
                    enemyClass = _activeArenaMatch.OpponentClass;
                    wonArena = CloneArenaMatch(_activeArenaMatch);
                    _activeArenaMatch = null;
                    _recentPvpOpponents.Clear();
                }
                else if (!string.IsNullOrWhiteSpace(_lastAutoArenaOutcome.MatchId) &&
                         string.Equals(_lastAutoArenaOutcome.Result, "Loss", StringComparison.OrdinalIgnoreCase) &&
                         _lastAutoArenaOutcome.OpponentEntityId == entityId &&
                         (now - _lastAutoArenaOutcome.RecordedUtc).TotalSeconds <= 2.5)
                {
                    // Simultaneous mutual death within 2.5s in Arena -> Draw!
                    upgradeRecentLossToDrawId = _lastAutoArenaOutcome.MatchId;
                    _lastAutoArenaOutcome = (_lastAutoArenaOutcome.MatchId, "Draw", entityId, now);
                }
                else if (_spottedPlayers.TryGetValue(entityId, out var sp))
                {
                    isPvpOpponent = recentlyDamaged;
                    isEnemyAbyssPlayer = sp.IsEnemy;
                    enemyName = sp.Name;
                    enemyClass = sp.ClassName;
                    enemyServerId = sp.ServerId;
                }
                else if (_spottedMobs.TryGetValue(entityId, out var sm) && sm.IsAbyss)
                {
                    isAbyssMob = true;
                    mobCode = sm.MobCode;
                    mobName = sm.MobName;
                    mobIsBoss = sm.IsBoss;
                }
            }

            if (!string.IsNullOrWhiteSpace(upgradeRecentLossToDrawId))
            {
                TryUpgradeArenaMatchToDraw(upgradeRecentLossToDrawId);
                return;
            }

            // Auto-record Arena Win immediately when Arena opponent dies!
            if (wonArena is not null)
            {
                RecordAutoArenaResult(wonArena, "Win", enemyName, enemyClass);
                SafeInvoke(ActiveArenaMatchChanged, (ActiveArenaMatchDto?)null);
            }

            if (!recentlyDamaged && !isPvpOpponent)
                return;

            var (selfSrvIdForKill, _, _) = ResolveSelfServerContext();

            if (attributedKillerServerId == 0 && attributedKillerId != 0 &&
                _combat.TryGetPlayerContext(attributedKillerId, out _, out _, out var ctxKillerSrv, out _))
            {
                attributedKillerServerId = ctxKillerSrv;
            }

            if (!isPvpOpponent && !isEnemyAbyssPlayer && !isAbyssMob)
            {
                if (_combat.TryGetPlayerContext(entityId, out var pn, out var pc, out var ps, out var isSelf) && !isSelf)
                {
                    isPvpOpponent = true;
                    isEnemyAbyssPlayer = IsHostileFactionServer(ps) ||
                                         IsEnemyServerInLiveMatchup(selfSrvIdForKill, ps);
                    enemyName = pn;
                    enemyClass = pc;
                    enemyServerId = ps;
                }
                else if (_combat.TryGetMobContext(entityId, out var mc, out var mn, out var mb, out var isDummyMob, out var ma) &&
                         ma && !isDummyMob && !IsTrainingOrDummyMobName(mn) && !_catalog.IsPvEDungeonMob(mc))
                {
                    isAbyssMob = true;
                    mobCode = mc;
                    mobName = mn;
                    mobIsBoss = mb;
                }
            }

            var activeSess = GetExtendedState().ActiveAbyssSession;
            if (isEnemyAbyssPlayer || (isPvpOpponent && activeSess is not null && wonArena is null))
            {
                // Verify side attribution using live Abyss pairing (0x400A) / faction rules (matches kda.rs killer_on_your_side):
                // An ally killed by an enemy is never our kill/assist even if we touched/buffed them!
                if (isAssistOnly && selfSrvIdForKill > 0 && attributedKillerServerId > 0)
                {
                    int? victimSrvOpt = enemyServerId > 0 ? enemyServerId : null;
                    if (!IsKillerOnYourSide(selfSrvIdForKill, attributedKillerServerId, victimSrvOpt))
                        return;
                }

                // Avoid logging a spurious Abyss kill for a pure isolated Arena duel with no Abyss mobs active
                bool isPureArenaDuel = wonArena is not null && !abyssMobsActive &&
                                       (activeSess is null ||
                                        (activeSess.AutoStarted &&
                                         activeSess.MobKillsCount == 0 &&
                                         !isEnemyAbyssPlayer));
                if (!isPureArenaDuel)
                {
                    if (isAssistOnly)
                        RecordAutoEnemyAssist(enemyName, enemyClass, enemyServerId);
                    else
                        RecordAutoEnemyKill(enemyName, enemyClass, enemyServerId);
                }
            }
            else if (isAbyssMob && (!fromRemainHpZero || recentlyDamaged))
            {
                RecordAutoMobKill(mobCode, mobName, mobIsBoss);
            }
        }

        private void RecordAutoArenaResult(
            ActiveArenaMatchDto match,
            string result,
            string? fallbackOppName,
            string? fallbackOppClass)
        {
            var now = DateTime.UtcNow;
            double dur = 15.0;
            if (DateTime.TryParse(match.StartedAtUtc, out var started))
                dur = Math.Max(1.0, Math.Round((now - started.ToUniversalTime()).TotalSeconds, 1));

            // One final lookup from _spottedPlayers / CombatEngine to replace any placeholder name/class
            string? resolvedName = null;
            string? resolvedClass = null;
            if (match.OpponentEntityId != 0)
            {
                lock (_lock)
                {
                    if (_spottedPlayers.TryGetValue(match.OpponentEntityId, out var sp))
                    {
                        if (!IsPlaceholderPlayerName(sp.Name)) resolvedName = sp.Name;
                        if (!string.IsNullOrWhiteSpace(sp.ClassName)) resolvedClass = sp.ClassName;
                    }
                }
                if (_combat.TryGetPlayerContext(match.OpponentEntityId, out var ctxName, out var ctxCls, out _, out var isSelf) && !isSelf)
                {
                    if (string.IsNullOrWhiteSpace(resolvedName) && !IsPlaceholderPlayerName(ctxName))
                        resolvedName = ctxName;
                    if (string.IsNullOrWhiteSpace(resolvedClass) && !string.IsNullOrWhiteSpace(ctxCls))
                        resolvedClass = ctxCls;
                }
                if (string.IsNullOrWhiteSpace(resolvedClass))
                    resolvedClass = _combat.GetEntityClassName(match.OpponentEntityId);
            }

            var oppName = !string.IsNullOrWhiteSpace(resolvedName)
                ? resolvedName!
                : (!string.IsNullOrWhiteSpace(match.OpponentName) && !IsPlaceholderPlayerName(match.OpponentName))
                    ? match.OpponentName
                    : (!string.IsNullOrWhiteSpace(fallbackOppName) && !IsPlaceholderPlayerName(fallbackOppName))
                        ? fallbackOppName!
                        : (!string.IsNullOrWhiteSpace(match.OpponentName)
                            ? match.OpponentName
                            : (!string.IsNullOrWhiteSpace(fallbackOppName) ? fallbackOppName! : "Arena Opponent"));

            var oppClass = !string.IsNullOrWhiteSpace(resolvedClass) && !string.Equals(resolvedClass, "Unknown", StringComparison.OrdinalIgnoreCase)
                ? resolvedClass!
                : (!string.IsNullOrWhiteSpace(match.OpponentClass) && !string.Equals(match.OpponentClass, "Unknown", StringComparison.OrdinalIgnoreCase))
                    ? match.OpponentClass
                    : (!string.IsNullOrWhiteSpace(fallbackOppClass) && !string.Equals(fallbackOppClass, "Unknown", StringComparison.OrdinalIgnoreCase))
                        ? fallbackOppClass!
                        : "Unknown";

            var dto = new ArenaSolitudeMatchDto
            {
                Id = "arn-" + Guid.NewGuid().ToString("N")[..8],
                TimestampUtc = now.ToString("O"),
                CharacterName = ResolveActiveCharacterName(null),
                OpponentName = oppName,
                OpponentClass = oppClass,
                Result = result,
                RatingDelta = result == "Win" ? 24 : result == "Loss" ? -18 : 0,
                DurationSeconds = dur,
                Notes = $"Auto ({match.Mode}) · Dealt {match.DamageDealt:N0} / Taken {match.DamageTaken:N0}"
            };

            lock (_lock)
            {
                _lastAutoDetectReason = $"Arena {match.Mode} {result}: vs {oppName} ({oppClass})";
                _lastAutoArenaOutcome = (dto.Id, result, match.OpponentEntityId, now);
            }

            AddArenaMatchInternal(dto);
            SafeInvoke(ArenaMatchRecorded, dto);
        }

        private void TryUpgradeArenaMatchToDraw(string matchId)
        {
            ArenaSolitudeMatchDto? upgraded = null;
            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                var existing = state.ArenaMatches.FirstOrDefault(m =>
                    string.Equals(m.Id, matchId, StringComparison.OrdinalIgnoreCase));
                if (existing is not null && !string.Equals(existing.Result, "Draw", StringComparison.OrdinalIgnoreCase))
                {
                    existing.Result = "Draw";
                    existing.RatingDelta = 0;
                    if (!existing.Notes.Contains("Mutual KO", StringComparison.OrdinalIgnoreCase))
                        existing.Notes = string.IsNullOrWhiteSpace(existing.Notes) ? "Mutual KO (Draw)" : $"{existing.Notes} · Mutual KO";
                    upgraded = existing;
                }
                return state;
            });

            if (upgraded is not null)
                SafeInvoke(ArenaMatchRecorded, upgraded);
        }

        private static ActiveArenaMatchDto CloneArenaMatch(ActiveArenaMatchDto src) => new()
        {
            Id = src.Id,
            OpponentEntityId = src.OpponentEntityId,
            OpponentName = src.OpponentName,
            OpponentClass = src.OpponentClass,
            OpponentClassIconUrl = src.OpponentClassIconUrl,
            Mode = src.Mode,
            DamageDealt = src.DamageDealt,
            DamageTaken = src.DamageTaken,
            StartedAtUtc = src.StartedAtUtc,
            LastActivityUtc = src.LastActivityUtc,
            AutoDetected = src.AutoDetected,
            Opponents = new List<string>(src.Opponents)
        };

        private PvpLiveSummaryDto BuildLivePvpSummary()
        {
            CheckDeferredAbyssAutoEnd();
            var ext = GetExtendedState();
            ActiveArenaMatchDto? arena;
            bool inAbyss;
            string zone;
            string oppSrv;
            lock (_lock)
            {
                PruneStaleArenaMatchLocked(DateTime.UtcNow);
                arena = _activeArenaMatch is not null ? CloneArenaMatch(_activeArenaMatch) : null;
                inAbyss = _inAbyssZone || ext.ActiveAbyssSession is not null;
                zone = !string.IsNullOrWhiteSpace(_currentAbyssZone)
                    ? _currentAbyssZone
                    : ext.ActiveAbyssSession?.Zone ?? "";
                oppSrv = _detectedOpponentServerName;
            }

            var activeSess = ext.ActiveAbyssSession;
            string statusText;
            if (arena is not null)
            {
                statusText = $"Arena {arena.Mode} vs {arena.OpponentName} ({arena.OpponentClass})";
            }
            else if (activeSess is not null)
            {
                var vsTag = !string.IsNullOrWhiteSpace(oppSrv) ? $" vs {oppSrv}" : "";
                statusText = $"Abyss: {activeSess.Zone}{vsTag} · {activeSess.Kills}K/{activeSess.Deaths}D · +{activeSess.AbyssPointsGained:N0} AP";
            }
            else
            {
                statusText = "PvP Standby";
            }

            return new PvpLiveSummaryDto
            {
                InAbyss = inAbyss,
                Zone = zone,
                Kills = activeSess?.Kills ?? 0,
                Deaths = activeSess?.Deaths ?? 0,
                Assists = activeSess?.Assists ?? 0,
                ApGained = activeSess?.AbyssPointsGained ?? 0,
                InArena = arena is not null,
                ArenaMode = arena?.Mode ?? "",
                ArenaOpponent = arena?.OpponentName ?? "",
                ArenaOpponentClass = arena?.OpponentClass ?? "",
                StatusText = statusText
            };
        }

        private List<LootPopupTelemetryDto> GetRecentLootPopupsForTelemetry()
        {
            var ext = GetExtendedState();
            return ext.LootLog
                .Take(8)
                .Select(l => new LootPopupTelemetryDto
                {
                    Id = l.Id,
                    ItemName = l.ItemName,
                    IconUrl = l.IconUrl ?? "",
                    Rarity = l.Rarity,
                    Quantity = l.Quantity,
                    EstimatedKinah = l.EstimatedKinah,
                    Source = l.Source,
                    TimestampUtc = l.TimestampUtc
                })
                .ToList();
        }

        private bool PruneStaleArenaMatchLocked(DateTime nowUtc)
        {
            if (_activeArenaMatch is not null &&
                DateTime.TryParse(_activeArenaMatch.LastActivityUtc, out var lastAct) &&
                (nowUtc - lastAct.ToUniversalTime()).TotalSeconds > 150)
            {
                _activeArenaMatch = null;
                _recentPvpOpponents.Clear();
                return true;
            }
            return false;
        }

        private (int ServerId, string ServerName, string Region) ResolveSelfServerContext()
        {
            int selfSrv = _combat.GetSelfServerId();
            var current = _me.GetCurrent();
            if (selfSrv <= 0 && current.ServerId > 0)
                selfSrv = current.ServerId;

            string region = selfSrv > 0 ? _catalog.ServerIdToRegion(selfSrv) : "";
            if (string.IsNullOrWhiteSpace(region))
                region = string.IsNullOrWhiteSpace(current.Region) ? _store.GetSettings().DefaultRegion : current.Region;

            if (selfSrv <= 0 && !string.IsNullOrWhiteSpace(current.ServerName))
                selfSrv = _catalog.TryResolveServerIdByName(current.ServerName, region);

            string srvName = selfSrv > 0 ? _catalog.ServerIdToName(selfSrv) : "";
            if (string.IsNullOrWhiteSpace(srvName))
                srvName = current.ServerName ?? "";

            if (selfSrv > 0 && string.IsNullOrWhiteSpace(region))
                region = _catalog.ServerIdToRegion(selfSrv);

            return (selfSrv, srvName, region);
        }

        private void RecordTargetDamageAttributionLocked(ulong targetId, ulong actorId, bool isSelfActor, DateTime nowUtc)
        {
            if (_targetDamageAttribution.TryGetValue(targetId, out var prev))
            {
                _targetDamageAttribution[targetId] = (
                    nowUtc,
                    actorId != 0 ? actorId : prev.LastDamagerId,
                    isSelfActor ? nowUtc : prev.LastSelfHitUtc);
            }
            else
            {
                _targetDamageAttribution[targetId] = (
                    nowUtc,
                    actorId,
                    isSelfActor ? nowUtc : DateTime.MinValue);
            }
        }

        private void SafeInvokeOpponentDetected(string region, string myServerName, string enemyServerName)
        {
            var handler = AbyssOpponentServerDetected;
            if (handler is null) return;
            foreach (var d in handler.GetInvocationList())
            {
                try
                {
                    ((Action<string, string, string>)d).Invoke(region, myServerName, enemyServerName);
                }
                catch
                {
                    // Isolate subscriber errors
                }
            }
        }

        private static void SafeInvoke<T>(Action<T>? handler, T arg)
        {
            if (handler is null) return;
            foreach (var d in handler.GetInvocationList())
            {
                try
                {
                    ((Action<T>)d).Invoke(arg);
                }
                catch
                {
                    // Isolate subscriber errors
                }
            }
        }

        private void SafeInvokeSessionChanged(AbyssSessionDetailDto session, string kind)
        {
            var handler = AbyssSessionChanged;
            if (handler is null) return;
            foreach (var d in handler.GetInvocationList())
            {
                try
                {
                    ((Action<AbyssSessionDetailDto, string>)d).Invoke(session, kind);
                }
                catch
                {
                    // Isolate subscriber errors
                }
            }
        }

        /// <summary>
        /// Exact kda.rs killer_on_your_side logic using live 0x400A Abyss pairing (serverId, side),
        /// supporting BOTH cross-faction and same-faction pairings.
        /// </summary>
        public bool IsKillerOnYourSide(int ownServerId, int killerServerId, int? victimServerId)
        {
            if (ownServerId <= 0)
                return false;

            List<(int ServerId, int Side)> pairing;
            lock (_lock)
            {
                pairing = _currentAbyssMatchup.Count > 0 ? new List<(int, int)>(_currentAbyssMatchup) : new List<(int, int)>();
            }

            if (pairing.Count > 0)
            {
                int? SideOf(int srv)
                {
                    foreach (var p in pairing)
                        if (p.ServerId == srv) return p.Side;
                    return null;
                }

                var mine = SideOf(ownServerId);
                if (mine.HasValue)
                {
                    var killerSide = SideOf(killerServerId);
                    var victimSide = victimServerId.HasValue ? SideOf(victimServerId.Value) : null;
                    return killerSide == mine && victimSide != mine;
                }
            }

            if (killerServerId == ownServerId && victimServerId != ownServerId)
                return true;

            static int? FactionOf(int srv) => srv > 0 ? srv / 1000 : null;
            var ownFaction = FactionOf(ownServerId);
            return ownFaction.HasValue &&
                   FactionOf(killerServerId) == ownFaction &&
                   (victimServerId.HasValue ? FactionOf(victimServerId.Value) : null) != ownFaction;
        }

        private bool IsEnemyServerInMatchup(int selfServerId, int otherServerId)
        {
            if (selfServerId <= 0 || otherServerId <= 0 || selfServerId == otherServerId)
                return false;

            lock (_lock)
            {
                if (_currentAbyssMatchup.Count == 0)
                    return false;

                int? selfSide = null;
                int? otherSide = null;
                foreach (var p in _currentAbyssMatchup)
                {
                    if (p.ServerId == selfServerId) selfSide = p.Side;
                    if (p.ServerId == otherServerId) otherSide = p.Side;
                }
                return selfSide.HasValue && otherSide.HasValue && selfSide.Value != otherSide.Value;
            }
        }

        private bool IsEnemyServerInLiveMatchup(int selfServerId, int otherServerId)
        {
            if (selfServerId <= 0 || otherServerId <= 0 || selfServerId == otherServerId)
                return false;

            lock (_lock)
            {
                if (!_abyssMatchupFromLivePacket || _currentAbyssMatchup.Count < 2)
                    return false;

                int? selfSide = null;
                int? otherSide = null;
                foreach (var p in _currentAbyssMatchup)
                {
                    if (p.ServerId == selfServerId) selfSide = p.Side;
                    if (p.ServerId == otherServerId) otherSide = p.Side;
                }
                return selfSide.HasValue && otherSide.HasValue && selfSide.Value != otherSide.Value;
            }
        }

        private bool IsPairedAbyssOpponentServer(
            int selfServerId,
            string selfServerName,
            string selfRegion,
            int otherServerId,
            string otherServerName)
        {
            if (selfServerId <= 0 || otherServerId <= 0 || selfServerId == otherServerId)
                return false;

            if (IsEnemyServerInMatchup(selfServerId, otherServerId))
                return true;

            var official = TryResolveOfficialPairing(selfServerId, selfServerName, selfRegion);
            if (official.HasValue)
            {
                if (official.Value.OpponentServerId > 0 && official.Value.OpponentServerId == otherServerId)
                    return true;
                if (!string.IsNullOrWhiteSpace(otherServerName) &&
                    string.Equals(official.Value.OpponentServerName, otherServerName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private bool IsCurrentlyInNonAbyssOrTrainingZoneLocked(DateTime nowUtc)
        {
            if (_lastTrainingGroundsUtc != DateTime.MinValue &&
                (nowUtc - _lastTrainingGroundsUtc).TotalSeconds <= 180 &&
                _lastAbyssMapEntryUtc <= _lastTrainingGroundsUtc &&
                _lastAbyssMobSignalUtc <= _lastTrainingGroundsUtc)
            {
                return true;
            }

            if (_lastPvEDungeonMobUtc != DateTime.MinValue &&
                (nowUtc - _lastPvEDungeonMobUtc).TotalSeconds <= 180 &&
                _lastAbyssMapEntryUtc <= _lastPvEDungeonMobUtc &&
                _lastAbyssMobSignalUtc <= _lastPvEDungeonMobUtc)
            {
                return true;
            }

            if (!_inAbyssZone && _consecutiveNonAbyssMobs >= 2 && _abyssSignalsSinceReload == 0)
                return true;

            return false;
        }

        private bool HasRecentAbyssSignalLocked(DateTime nowUtc)
        {
            if (_inAbyssZone && _lastAbyssMapEntryUtc != DateTime.MinValue &&
                (nowUtc - _lastAbyssMapEntryUtc).TotalMinutes <= 15.0)
            {
                return true;
            }

            if (_lastAbyssArtifactUtc != DateTime.MinValue &&
                (nowUtc - _lastAbyssArtifactUtc).TotalMinutes <= 10.0)
            {
                return true;
            }

            if (_lastAbyssMobSignalUtc != DateTime.MinValue &&
                (nowUtc - _lastAbyssMobSignalUtc).TotalSeconds <= 180.0)
            {
                return true;
            }

            if (_lastRealPvpHitUtc != DateTime.MinValue &&
                (nowUtc - _lastRealPvpHitUtc).TotalSeconds <= 120.0 &&
                _activeArenaMatch is null)
            {
                return true;
            }

            return false;
        }

        private static bool IsTrainingOrDummyMobName(string? mobName)
        {
            if (string.IsNullOrWhiteSpace(mobName))
                return false;

            var lower = mobName.Trim().ToLowerInvariant();
            foreach (var token in TrainingOrDummyMobTokens)
            {
                if (lower.Contains(token, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static bool IsPlaceholderPlayerName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return true;
            var s = name.Trim();
            return s.Contains('#') ||
                   string.Equals(s, "Unknown", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "Unknown Opponent", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "Arena Opponent", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "Enemy Player", StringComparison.OrdinalIgnoreCase);
        }

        private static void ReplaceArenaOpponentNameLocked(ActiveArenaMatchDto match, string? oldName, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
                return;
            if (!string.IsNullOrWhiteSpace(oldName) &&
                !string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
            {
                int idx = match.Opponents.FindIndex(n => string.Equals(n, oldName, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                    match.Opponents[idx] = newName;
            }
            if (!match.Opponents.Any(n => string.Equals(n, newName, StringComparison.OrdinalIgnoreCase)))
                match.Opponents.Add(newName);
        }

        private static bool HasZeroSessionActivity(AbyssSessionDetailDto? s)
        {
            if (s is null)
                return true;

            return s.Kills <= 0 &&
                   s.Deaths <= 0 &&
                   s.Assists <= 0 &&
                   s.MobKillsCount <= 0 &&
                   (s.MobKills is null || s.MobKills.Count == 0) &&
                   (s.EnemyKills is null || s.EnemyKills.Count == 0) &&
                   (s.LootItems is null || s.LootItems.Count == 0) &&
                   s.AbyssPointsGained == 0;
        }

        private bool IsFalseOrGhostSessionReason(string? reason, int selfFactionCode, string selfRegion)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return false;

            var r = reason.Trim();
            var lower = r.ToLowerInvariant();
            if (lower.Contains("training grounds") ||
                lower.Contains("training scarecrow") ||
                lower.Contains("training dummy") ||
                lower.Contains("punching bag") ||
                lower.Contains("prolonged non-abyss") ||
                lower.Contains("entered non-abyss") ||
                lower.Contains("idle timeout"))
            {
                return true;
            }

            // Detect false "Enemy Spotted: Name (ServerName)" where ServerName is same faction as self (e.g. Munin vs Lumiel)
            if (lower.StartsWith("enemy spotted:") || lower.StartsWith("hostile player:"))
            {
                int open = r.LastIndexOf('(');
                int close = r.LastIndexOf(')');
                if (open >= 0 && close > open + 1)
                {
                    var srvName = r.Substring(open + 1, close - open - 1).Trim();
                    int srvId = _catalog.TryResolveServerIdByName(srvName, selfRegion);
                    if (srvId > 0 && selfFactionCode is 1 or 2)
                    {
                        int srvFaction = srvId / 1000;
                        if (srvFaction == selfFactionCode)
                            return true;
                    }
                }
            }

            return false;
        }

        private static DateTime ResolveLatestSessionActivityUtc(AbyssSessionDetailDto session)
        {
            DateTime latest = DateTime.MinValue;

            static void Consider(ref DateTime current, string? iso)
            {
                if (!string.IsNullOrWhiteSpace(iso) && DateTime.TryParse(iso, out var dt))
                {
                    var utc = dt.ToUniversalTime();
                    if (utc > current) current = utc;
                }
            }

            Consider(ref latest, session.StartedUtc);
            if (session.EnemyKills is not null)
            {
                foreach (var k in session.EnemyKills) Consider(ref latest, k.TimestampUtc);
            }
            if (session.MobKills is not null)
            {
                foreach (var m in session.MobKills) Consider(ref latest, m.LastKilledUtc);
            }
            if (session.LootItems is not null)
            {
                foreach (var l in session.LootItems) Consider(ref latest, l.TimestampUtc);
            }

            return latest;
        }

        private void PurgeGhostAndStaleSessionsOnLoad()
        {
            var now = DateTime.UtcNow;
            var (_, _, selfRegion) = ResolveSelfServerContext();
            int selfFaction = ResolveSelfFactionCode();
            DateTime recoveredActivityUtc = DateTime.MinValue;
            string recoveredZone = "";

            try
            {
                _store.Update(FileName, CreateDefaultExtendedState, state =>
                {
                    EnsureExtendedCollections(state);

                    // 1) Purge zero-activity ghost sessions from archived history
                    state.AbyssSessions.RemoveAll(s =>
                    {
                        if (!HasZeroSessionActivity(s))
                            return false;

                        if (IsFalseOrGhostSessionReason(s.AutoDetectReason, selfFaction, selfRegion))
                            return true;

                        // Auto-started zero-activity sessions with >0s duration and only spotted-player / exit reasons are ghosts
                        if (s.AutoStarted)
                        {
                            var reasonLower = (s.AutoDetectReason ?? "").Trim().ToLowerInvariant();
                            if (reasonLower.StartsWith("enemy spotted:") ||
                                reasonLower.StartsWith("hostile player:") ||
                                reasonLower.StartsWith("left abyss zone"))
                            {
                                return true;
                            }

                            if (DateTime.TryParse(s.StartedUtc, out var st) &&
                                DateTime.TryParse(s.EndedUtc, out var en) &&
                                (en.ToUniversalTime() - st.ToUniversalTime()).TotalSeconds > 0)
                            {
                                return true;
                            }
                        }

                        return false;
                    });

                    // 2) Sanitize any leftover ActiveAbyssSession persisted from an earlier run
                    if (state.ActiveAbyssSession is not null)
                    {
                        var active = state.ActiveAbyssSession;
                        var lastAct = ResolveLatestSessionActivityUtc(active);
                        double idleMinutes = lastAct == DateTime.MinValue ? 9999 : (now - lastAct).TotalMinutes;
                        bool zeroAct = HasZeroSessionActivity(active);
                        bool falseReason = IsFalseOrGhostSessionReason(active.AutoDetectReason, selfFaction, selfRegion);

                        if (zeroAct && (falseReason || active.AutoStarted || idleMinutes >= IdleAutoCloseMinutes))
                        {
                            // Discard stale zero-activity ghost session completely
                            state.ActiveAbyssSession = null;
                        }
                        else if (idleMinutes >= IdleAutoCloseMinutes)
                        {
                            // Archive genuine session with a bounded EndedUtc instead of leaving it open for 12+ hours
                            var cappedEnd = lastAct != DateTime.MinValue
                                ? lastAct.AddMinutes(IdleAutoCloseMinutes)
                                : now;
                            if (cappedEnd > now) cappedEnd = now;

                            active.Active = false;
                            active.EndedUtc = cappedEnd.ToString("O");
                            state.AbyssSessions.Insert(0, active);
                            if (state.AbyssSessions.Count > 50)
                                state.AbyssSessions = state.AbyssSessions.Take(50).ToList();
                            state.ActiveAbyssSession = null;
                        }
                        else
                        {
                            recoveredActivityUtc = lastAct != DateTime.MinValue ? lastAct : now;
                            recoveredZone = active.Zone ?? "Reshanta (Abyss)";
                        }
                    }

                    return state;
                });

                if (recoveredActivityUtc != DateTime.MinValue)
                {
                    lock (_lock)
                    {
                        _lastSessionActivityUtc = recoveredActivityUtc;
                        _lastAbyssSignalUtc = recoveredActivityUtc;
                        _currentAbyssZone = recoveredZone;
                        _inAbyssZone = true;
                    }
                }
            }
            catch
            {
                // Keep service resilient if pvp.json is temporarily unreadable
            }
        }

        private (int SelfServerId, string SelfServerName, int OpponentServerId, string OpponentServerName, string Region)?
            TryResolveOfficialPairing(int selfServerId, string selfServerName, string selfRegion)
        {
            var normRegion = PlayNcArmoryService.NormalizeRegion(
                string.IsNullOrWhiteSpace(selfRegion) ? _store.GetSettings().DefaultRegion : selfRegion);
            var cleanSelfName = PlayNcArmoryService.NormalizeServerName(
                !string.IsNullOrWhiteSpace(selfServerName)
                    ? selfServerName
                    : (selfServerId > 0 ? _catalog.ServerIdToName(selfServerId) : ""));

            if (string.IsNullOrWhiteSpace(cleanSelfName))
                return null;

            if (selfServerId <= 0)
                selfServerId = _catalog.TryResolveServerIdByName(cleanSelfName, normRegion);

            string? oppName = null;

            // 1) Check PlayNcArmoryService authoritative pairings (ignoring polluted "live-detected" overrides)
            if (_armory is not null)
            {
                try
                {
                    var entries = _armory.GetPairingMetadata(normRegion);
                    var match = entries.FirstOrDefault(e =>
                        !string.Equals(e.Source, "live-detected", StringComparison.OrdinalIgnoreCase) &&
                        (string.Equals(PlayNcArmoryService.NormalizeServerName(e.ServerA), cleanSelfName, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(PlayNcArmoryService.NormalizeServerName(e.ServerB), cleanSelfName, StringComparison.OrdinalIgnoreCase)));

                    if (match is not null)
                    {
                        oppName = string.Equals(PlayNcArmoryService.NormalizeServerName(match.ServerA), cleanSelfName, StringComparison.OrdinalIgnoreCase)
                            ? PlayNcArmoryService.NormalizeServerName(match.ServerB)
                            : PlayNcArmoryService.NormalizeServerName(match.ServerA);
                    }
                }
                catch
                {
                    // Fall through to official built-in Season 2 table
                }
            }

            // 2) Fallback to official Season 2 matchmaking table (e.g. EU: Lumiel <-> Zikel)
            if (string.IsNullOrWhiteSpace(oppName) &&
                OfficialSeason2AbyssPairings.TryGetValue(normRegion, out var pairs))
            {
                foreach (var (a, b) in pairs)
                {
                    if (string.Equals(a, cleanSelfName, StringComparison.OrdinalIgnoreCase))
                    {
                        oppName = b;
                        break;
                    }
                    if (string.Equals(b, cleanSelfName, StringComparison.OrdinalIgnoreCase))
                    {
                        oppName = a;
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(oppName) ||
                string.Equals(oppName, cleanSelfName, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            int oppServerId = _catalog.TryResolveServerIdByName(oppName, normRegion);
            return (selfServerId, cleanSelfName, oppServerId, oppName, normRegion);
        }

        private void SeedOfficialAbyssMatchupIfNeeded()
        {
            var (selfServerId, selfServerName, selfRegion) = ResolveSelfServerContext();
            var official = TryResolveOfficialPairing(selfServerId, selfServerName, selfRegion);
            if (!official.HasValue)
                return;

            var p = official.Value;
            lock (_lock)
            {
                // Never overwrite an active live 0x400A packet matchup!
                if (_abyssMatchupFromLivePacket && _currentAbyssMatchup.Count >= 2)
                    return;

                if (p.SelfServerId > 0 && p.OpponentServerId > 0)
                {
                    _currentAbyssMatchup = new List<(int ServerId, int Side)>
                    {
                        (p.SelfServerId, 1),
                        (p.OpponentServerId, 2)
                    };
                }

                _detectedOpponentServerId = p.OpponentServerId;
                _detectedOpponentServerName = p.OpponentServerName;
                _detectedOpponentRegion = p.Region;
            }
        }

        private bool IsHostileFactionServer(int serverId)
        {
            if (serverId <= 0)
                return false;

            int spottedFaction = serverId / 1000; // 1xxx = Elyos, 2xxx = Asmodian
            if (spottedFaction is not (1 or 2))
                return false;

            int selfFaction = ResolveSelfFactionCode();
            return selfFaction is 1 or 2 && spottedFaction != selfFaction;
        }

        private int ResolveSelfFactionCode()
        {
            int selfSrv = _combat.GetSelfServerId();
            if (selfSrv > 0)
            {
                int code = selfSrv / 1000;
                if (code is 1 or 2) return code;
            }

            var current = _me.GetCurrent();
            if (current.ServerId > 0)
            {
                int code = current.ServerId / 1000;
                if (code is 1 or 2) return code;
            }

            if (!string.IsNullOrWhiteSpace(current.ServerName))
            {
                var region = string.IsNullOrWhiteSpace(current.Region) ? _store.GetSettings().DefaultRegion : current.Region;
                int resolvedId = _catalog.TryResolveServerIdByName(current.ServerName, region);
                if (resolvedId > 0)
                {
                    int code = resolvedId / 1000;
                    if (code is 1 or 2) return code;
                }
            }

            var faction = current.Profile?.Faction ?? "";
            if (faction.Contains("Elyos", StringComparison.OrdinalIgnoreCase)) return 1;
            if (faction.Contains("Asmodian", StringComparison.OrdinalIgnoreCase)) return 2;
            return 0;
        }

        private bool HandleAbyssSignal(string zoneHint, string reason, bool isMobSignal, bool forceZoneUpdate = false)
        {
            // Never start or refresh an Abyss session from a Training Grounds / Dummy reason
            if (IsTrainingOrDummyMobName(reason))
                return false;

            var now = DateTime.UtcNow;
            lock (_lock)
            {
                // Guard against non-0xE305 false triggers while standing in Training Grounds
                if (!forceZoneUpdate && !isMobSignal &&
                    _lastTrainingGroundsUtc != DateTime.MinValue &&
                    (now - _lastTrainingGroundsUtc).TotalSeconds <= 180 &&
                    _lastAbyssMapEntryUtc <= _lastTrainingGroundsUtc)
                {
                    return false;
                }

                _inAbyssZone = true;
                _currentAbyssZone = zoneHint;
                _lastAbyssSignalUtc = now;
                _lastSessionActivityUtc = now;
                _lastAutoDetectReason = reason;
                _consecutiveNonAbyssMobs = 0;
                _nonAbyssMobsSinceReload = 0;
                _abyssSignalsSinceReload++;
                if (isMobSignal)
                    _abyssMobsSeen++;
            }

            AbyssSessionDetailDto? startedOrUpdated = null;
            string changeKind = "";

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                if (state.ActiveAbyssSession is null)
                {
                    var activeChar = ResolveActiveCharacterName(null);
                    state.ActiveAbyssSession = new AbyssSessionDetailDto
                    {
                        Id = "aby-" + Guid.NewGuid().ToString("N")[..8],
                        CharacterName = activeChar,
                        Zone = string.IsNullOrWhiteSpace(zoneHint) ? "Reshanta (Abyss)" : zoneHint,
                        StartedUtc = now.ToString("O"),
                        Active = true,
                        AutoStarted = true,
                        AutoDetectReason = reason
                    };
                    startedOrUpdated = state.ActiveAbyssSession;
                    changeKind = "auto-started";
                }
                else if (!string.IsNullOrWhiteSpace(zoneHint) &&
                         ((forceZoneUpdate && !string.Equals(state.ActiveAbyssSession.Zone, zoneHint, StringComparison.Ordinal)) ||
                          (state.ActiveAbyssSession.Zone == "Reshanta (Abyss)" && zoneHint != "Reshanta (Abyss)")))
                {
                    state.ActiveAbyssSession.Zone = zoneHint;
                    startedOrUpdated = state.ActiveAbyssSession;
                    changeKind = "updated";
                }
                return state;
            });

            if (startedOrUpdated is not null)
            {
                if (changeKind == "auto-started")
                {
                    lock (_lock) { _livePvpHitsThisSession = 0; }
                }
                SafeInvokeSessionChanged(startedOrUpdated, changeKind);
                return true;
            }
            return false;
        }

        private void HandleNonAbyssMobSeen(int mobCode, string mobName, bool isBoss, bool isDummy)
        {
            var now = DateTime.UtcNow;
            bool isTrainingOrDummy = isDummy || IsTrainingOrDummyMobName(mobName);
            bool isPveDungeon = _catalog.IsPvEDungeonMob(mobCode);
            bool shouldAutoStop = false;
            string stopReason = "";

            lock (_lock)
            {
                _consecutiveNonAbyssMobs++;
                _lastNonAbyssMobName = string.IsNullOrWhiteSpace(mobName) ? $"Mob #{mobCode}" : mobName;
                if (_lastSelfReloadUtc != DateTime.MinValue)
                    _nonAbyssMobsSinceReload++;

                double secSinceAbyss = _lastAbyssSignalUtc == DateTime.MinValue
                    ? 9999
                    : (now - _lastAbyssSignalUtc).TotalSeconds;
                double secSinceManualStart = _lastManualStartUtc == DateTime.MinValue
                    ? 9999
                    : (now - _lastManualStartUtc).TotalSeconds;
                double secSinceMapEntry = _lastAbyssMapEntryUtc == DateTime.MinValue
                    ? 9999
                    : (now - _lastAbyssMapEntryUtc).TotalSeconds;

                bool reloadedAfterManual = _lastSelfReloadUtc != DateTime.MinValue &&
                                           (_lastManualStartUtc == DateTime.MinValue || _lastSelfReloadUtc >= _lastManualStartUtc);

                // 0) Training Grounds / Training Scarecrow -> immediately leave Abyss state (cannot be in Abyss!)
                if (isTrainingOrDummy && secSinceMapEntry >= 10 && secSinceManualStart >= 15)
                {
                    shouldAutoStop = true;
                    stopReason = $"Entered Training Grounds ({_lastNonAbyssMobName})";
                }
                // 1) Post-teleport (0x3633) into city / sanctuary / non-Abyss map + 20+ seconds with zero Abyss signals
                else if (reloadedAfterManual &&
                    _abyssSignalsSinceReload == 0 &&
                    _nonAbyssMobsSinceReload >= 1 &&
                    secSinceAbyss >= 20 &&
                    secSinceManualStart >= 25)
                {
                    shouldAutoStop = true;
                    stopReason = $"Left Abyss Zone ({_lastNonAbyssMobName})";
                }
                // 2) Entered PvE Dungeon / Sanctuary Boss
                else if ((isBoss || isPveDungeon) && secSinceAbyss >= 15 && secSinceManualStart >= 30)
                {
                    shouldAutoStop = true;
                    stopReason = $"Entered Non-Abyss Instance ({_lastNonAbyssMobName})";
                }
                // 3) Fallback without 0x3633 reload: multiple consecutive non-Abyss mobs + 25s silence
                else if (_consecutiveNonAbyssMobs >= 3 && secSinceAbyss >= 25 && secSinceManualStart >= 60)
                {
                    shouldAutoStop = true;
                    stopReason = $"Left Abyss Zone ({_lastNonAbyssMobName})";
                }

                if (shouldAutoStop)
                {
                    _inAbyssZone = false;
                    _currentAbyssZone = "";
                    _lastAbyssMapEntryUtc = DateTime.MinValue;
                    _lastAutoDetectReason = stopReason;
                }
            }

            if (shouldAutoStop)
            {
                AutoArchiveActiveSessionIfAny(stopReason);
            }
        }

        private void CheckDeferredAbyssAutoEnd()
        {
            var now = DateTime.UtcNow;
            string? stopReason = null;
            DateTime? boundedEndUtc = null;

            var currentState = GetExtendedState();
            var activeSess = currentState.ActiveAbyssSession;

            lock (_lock)
            {
                if (!_inAbyssZone && _lastAbyssSignalUtc == DateTime.MinValue && activeSess is null)
                    return;

                DateTime latestActivityUtc = _lastAbyssSignalUtc;
                if (_lastSessionActivityUtc > latestActivityUtc)
                    latestActivityUtc = _lastSessionActivityUtc;
                if (activeSess is not null)
                {
                    var sessAct = ResolveLatestSessionActivityUtc(activeSess);
                    if (sessAct > latestActivityUtc)
                        latestActivityUtc = sessAct;
                }

                double secSinceAbyss = latestActivityUtc == DateTime.MinValue
                    ? 9999
                    : (now - latestActivityUtc).TotalSeconds;
                double minSinceAbyss = secSinceAbyss / 60.0;
                double secSinceManualStart = _lastManualStartUtc == DateTime.MinValue
                    ? 9999
                    : (now - _lastManualStartUtc).TotalSeconds;
                double secSinceReload = _lastSelfReloadUtc == DateTime.MinValue
                    ? 0
                    : (now - _lastSelfReloadUtc).TotalSeconds;
                bool reloadedAfterManual = _lastSelfReloadUtc != DateTime.MinValue &&
                                           (_lastManualStartUtc == DateTime.MinValue || _lastSelfReloadUtc >= _lastManualStartUtc);

                if (reloadedAfterManual &&
                    _abyssSignalsSinceReload == 0 &&
                    _nonAbyssMobsSinceReload >= 1 &&
                    secSinceAbyss >= 20 &&
                    secSinceManualStart >= 25)
                {
                    stopReason = string.IsNullOrWhiteSpace(_lastNonAbyssMobName)
                        ? "Left Abyss Zone (Teleport)"
                        : $"Left Abyss Zone ({_lastNonAbyssMobName})";
                }
                else if (reloadedAfterManual &&
                         _abyssSignalsSinceReload == 0 &&
                         secSinceReload >= 60 &&
                         secSinceAbyss >= 60 &&
                         secSinceManualStart >= 60)
                {
                    // Safe city / sanctuary / hub teleport where zero combat mobs spawn (0xE305 never fired after 0x3633)
                    stopReason = "Left Abyss Zone (Safe Hub Teleport)";
                }
                else if (minSinceAbyss >= IdleAutoCloseMinutes &&
                         (activeSess is not null || _inAbyssZone))
                {
                    // Idle auto-close watchdog: 12 minutes of zero Abyss signals/activity
                    stopReason = "Abyss Idle Timeout (12m)";
                    if (latestActivityUtc != DateTime.MinValue)
                    {
                        var candidateEnd = latestActivityUtc.AddMinutes(IdleAutoCloseMinutes);
                        boundedEndUtc = candidateEnd < now ? candidateEnd : now;
                    }
                }

                if (stopReason is not null)
                {
                    _inAbyssZone = false;
                    _currentAbyssZone = "";
                    _lastAbyssMapEntryUtc = DateTime.MinValue;
                    _lastAutoDetectReason = stopReason;
                }
            }

            if (stopReason is not null)
            {
                AutoArchiveActiveSessionIfAny(stopReason, boundedEndUtc);
            }
        }

        private void AutoArchiveActiveSessionIfAny(string reason, DateTime? explicitEndUtc = null)
        {
            AbyssSessionDetailDto? archived = null;
            bool discardedGhost = false;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                if (state.ActiveAbyssSession is not null)
                {
                    var active = state.ActiveAbyssSession;
                    var endUtc = explicitEndUtc ?? DateTime.UtcNow;

                    // Discard auto-started zero-activity ghost sessions instead of polluting history!
                    if (active.AutoStarted && HasZeroSessionActivity(active))
                    {
                        state.ActiveAbyssSession = null;
                        discardedGhost = true;
                        archived = new AbyssSessionDetailDto
                        {
                            Id = active.Id,
                            CharacterName = active.CharacterName,
                            Zone = active.Zone,
                            StartedUtc = active.StartedUtc,
                            EndedUtc = endUtc.ToString("O"),
                            Active = false,
                            AutoStarted = true,
                            AutoDetectReason = active.AutoDetectReason
                        };
                        return state;
                    }

                    active.Active = false;
                    active.EndedUtc = endUtc.ToString("O");
                    // Preserve original start reason — never overwrite with a stop reason like "Entered Training Grounds"!
                    if (string.IsNullOrWhiteSpace(active.AutoDetectReason) && !string.IsNullOrWhiteSpace(reason))
                        active.AutoDetectReason = reason;
                    archived = active;
                    state.AbyssSessions.Insert(0, active);
                    if (state.AbyssSessions.Count > 50)
                        state.AbyssSessions = state.AbyssSessions.Take(50).ToList();
                    state.ActiveAbyssSession = null;
                }
                return state;
            });

            if (archived is not null)
                SafeInvokeSessionChanged(archived, discardedGhost ? "discarded" : "auto-stopped");
        }

        private void RecordAutoEnemyKill(string targetName, string? targetClass, int serverId)
        {
            var now = DateTime.UtcNow;
            var timeStr = DateTime.Now.ToString("HH:mm:ss");
            var cleanClass = string.IsNullOrWhiteSpace(targetClass) ? "Unknown" : targetClass.Trim();
            var resolvedSrv = serverId > 0 ? _catalog.ServerIdToName(serverId) : "";
            var serverLabel = !string.IsNullOrWhiteSpace(resolvedSrv)
                ? resolvedSrv
                : (serverId > 0 ? $"Server #{serverId}" : "");
            const long defaultKillAp = 1450;
            AbyssSessionDetailDto? updatedSession = null;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                var session = EnsureActiveSessionLocked(state, "Reshanta (Abyss)", autoStarted: true, reason: $"Enemy Kill: {targetName}");
                session.Kills++;
                session.AbyssPointsGained += defaultKillAp;

                session.EnemyKills.Insert(0, new AbyssEnemyKillDto
                {
                    Id = "ek-" + Guid.NewGuid().ToString("N")[..8],
                    TargetName = string.IsNullOrWhiteSpace(targetName) ? "Enemy Player" : targetName.Trim(),
                    TargetClass = cleanClass,
                    ClassIconUrl = _catalog.GetClassIconPath(cleanClass),
                    Server = serverLabel,
                    ApGained = defaultKillAp,
                    TimestampUtc = now.ToString("O"),
                    AutoDetected = true
                });
                if (session.EnemyKills.Count > 100)
                    session.EnemyKills = session.EnemyKills.Take(100).ToList();

                session.RecentKills.Insert(0, $"[{timeStr}] {targetName} ({cleanClass}) +{defaultKillAp:N0} AP");
                if (session.RecentKills.Count > 25)
                    session.RecentKills = session.RecentKills.Take(25).ToList();

                updatedSession = session;
                return state;
            });

            if (updatedSession is not null)
            {
                lock (_lock) { _lastSessionActivityUtc = now; _lastAbyssSignalUtc = now; }
                SafeInvokeSessionChanged(updatedSession, "updated");
            }
        }

        private void RecordAutoEnemyAssist(string targetName, string? targetClass, int serverId)
        {
            var now = DateTime.UtcNow;
            var timeStr = DateTime.Now.ToString("HH:mm:ss");
            var cleanName = string.IsNullOrWhiteSpace(targetName) ? "Enemy Player" : targetName.Trim();
            var cleanClass = string.IsNullOrWhiteSpace(targetClass) ? "Unknown" : targetClass.Trim();
            const long defaultAssistAp = 480;
            AbyssSessionDetailDto? updatedSession = null;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                var session = EnsureActiveSessionLocked(state, "Reshanta (Abyss)", autoStarted: true, reason: $"Assist: {cleanName}");
                session.Assists++;
                session.AbyssPointsGained += defaultAssistAp;

                session.RecentKills.Insert(0, $"[{timeStr}] Assist vs {cleanName} ({cleanClass}) +{defaultAssistAp:N0} AP");
                if (session.RecentKills.Count > 25)
                    session.RecentKills = session.RecentKills.Take(25).ToList();

                updatedSession = session;
                return state;
            });

            if (updatedSession is not null)
            {
                lock (_lock) { _lastSessionActivityUtc = now; _lastAbyssSignalUtc = now; }
                SafeInvokeSessionChanged(updatedSession, "updated");
            }
        }

        private void RecordAutoMobKill(int mobCode, string mobName, bool isBoss)
        {
            var now = DateTime.UtcNow;
            var cleanMob = string.IsNullOrWhiteSpace(mobName) ? $"Abyss Mob #{mobCode}" : mobName.Trim();
            long apBonus = isBoss ? 2500 : 120;
            AbyssSessionDetailDto? updatedSession = null;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                var zoneHint = _catalog.GetAbyssZoneHint(mobCode, cleanMob);
                var session = EnsureActiveSessionLocked(state, zoneHint, autoStarted: true, reason: $"Abyss Mob: {cleanMob}");
                session.MobKillsCount++;
                session.AbyssPointsGained += apBonus;

                var existing = session.MobKills.FirstOrDefault(m =>
                    string.Equals(m.MobName, cleanMob, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    existing.KillCount++;
                    existing.LastKilledUtc = now.ToString("O");
                    if (isBoss) existing.IsBoss = true;
                }
                else
                {
                    session.MobKills.Insert(0, new AbyssMobKillDto
                    {
                        MobCode = mobCode,
                        MobName = cleanMob,
                        IsBoss = isBoss,
                        KillCount = 1,
                        LastKilledUtc = now.ToString("O")
                    });
                }

                session.MobKills = session.MobKills
                    .OrderByDescending(m => m.IsBoss)
                    .ThenByDescending(m => m.KillCount)
                    .Take(50)
                    .ToList();

                if (isBoss)
                {
                    var timeStr = DateTime.Now.ToString("HH:mm:ss");
                    session.RecentKills.Insert(0, $"[{timeStr}] BOSS {cleanMob} +{apBonus:N0} AP");
                    if (session.RecentKills.Count > 25)
                        session.RecentKills = session.RecentKills.Take(25).ToList();
                }

                updatedSession = session;
                return state;
            });

            if (updatedSession is not null)
            {
                lock (_lock) { _lastSessionActivityUtc = now; _lastAbyssSignalUtc = now; }
                SafeInvokeSessionChanged(updatedSession, "updated");
            }
        }

        private void PruneTrackingMapsLocked(DateTime nowUtc)
        {
            if (_spottedPlayers.Count > 250)
            {
                var stale = _spottedPlayers.Where(kv => (nowUtc - kv.Value.SeenUtc).TotalMinutes > 15).Select(kv => kv.Key).ToList();
                foreach (var k in stale) _spottedPlayers.Remove(k);
            }
            if (_opponentServerEntities.Count > 0)
            {
                int totalEnts = _opponentServerEntities.Values.Sum(s => s.Count);
                if (totalEnts > 500)
                {
                    foreach (var kv in _opponentServerEntities)
                        kv.Value.RemoveWhere(id => !_spottedPlayers.ContainsKey(id));
                }
            }
            if (_spottedMobs.Count > 400)
            {
                var stale = _spottedMobs.Where(kv => (nowUtc - kv.Value.SeenUtc).TotalMinutes > 15).Select(kv => kv.Key).ToList();
                foreach (var k in stale) _spottedMobs.Remove(k);
            }
            if (_recentDamagedTargets.Count > 200)
            {
                var stale = _recentDamagedTargets.Where(kv => (nowUtc - kv.Value).TotalMinutes > 2).Select(kv => kv.Key).ToList();
                foreach (var k in stale) _recentDamagedTargets.Remove(k);
            }
            if (_targetDamageAttribution.Count > 200)
            {
                var stale = _targetDamageAttribution.Where(kv => (nowUtc - kv.Value.LastHitUtc).TotalMinutes > 2).Select(kv => kv.Key).ToList();
                foreach (var k in stale) _targetDamageAttribution.Remove(k);
            }
            if (_recentEntityDeaths.Count > 200)
            {
                var stale = _recentEntityDeaths.Where(kv => (nowUtc - kv.Value).TotalMinutes > 2).Select(kv => kv.Key).ToList();
                foreach (var k in stale) _recentEntityDeaths.Remove(k);
            }
            PruneStaleArenaMatchLocked(nowUtc);
        }

        // ==================== PUBLIC STATE & API METHODS ====================

        public PvpStateDto GetState()
        {
            var ext = GetExtendedState();
            return new PvpStateDto
            {
                ActiveAbyssSession = ext.ActiveAbyssSession,
                AbyssSessions = ext.AbyssSessions.Cast<PvpAbyssSessionDto>().ToList(),
                ArenaMatches = ext.ArenaMatches
            };
        }

        private PvpExtendedStateDto GetExtendedState()
        {
            var state = _store.Read(FileName, CreateDefaultExtendedState);
            EnsureExtendedCollections(state);
            if (HydratePlaceholderLootItems(state))
            {
                try
                {
                    _store.Update(FileName, CreateDefaultExtendedState, persisted =>
                    {
                        EnsureExtendedCollections(persisted);
                        HydratePlaceholderLootItems(persisted);
                        return persisted;
                    });
                }
                catch
                {
                    // Non-fatal: in-memory state already carries hydrated real Aion 2 item names
                }
            }
            return state;
        }

        private bool HydratePlaceholderLootItems(PvpExtendedStateDto state)
        {
            var lang = _store.GetSettings().Language;
            bool changed = false;

            bool UpgradeList(List<AbyssLootItemDto>? list)
            {
                if (list is null || list.Count == 0) return false;
                bool any = false;
                foreach (var item in list)
                {
                    if (item is null) continue;
                    if (TryExtractPlaceholderItemId(item.ItemName, out uint itemId) &&
                        _catalog.TryResolveItem(itemId, out var resolvedName, out var resolvedRarity, out var resolvedIconUrl, lang))
                    {
                        item.ItemName = resolvedName;
                        item.Rarity = NormalizeRarity(resolvedRarity);
                        if (!string.IsNullOrWhiteSpace(resolvedIconUrl))
                            item.IconUrl = resolvedIconUrl;
                        any = true;
                    }
                    if (item.EstimatedKinah == 0 && IsKinahCurrencyItem(item.ItemName))
                    {
                        item.EstimatedKinah = 1;
                        any = true;
                    }
                }
                return any;
            }

            if (UpgradeList(state.LootLog)) changed = true;
            if (state.ActiveAbyssSession is not null)
            {
                if (UpgradeList(state.ActiveAbyssSession.LootItems)) changed = true;
                long expectedKinah = state.ActiveAbyssSession.LootItems.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity));
                if (state.ActiveAbyssSession.TotalLootKinah != expectedKinah)
                {
                    state.ActiveAbyssSession.TotalLootKinah = expectedKinah;
                    changed = true;
                }
            }
            foreach (var sess in state.AbyssSessions)
            {
                if (UpgradeList(sess.LootItems)) changed = true;
                long expectedKinah = sess.LootItems.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity));
                if (sess.TotalLootKinah != expectedKinah)
                {
                    sess.TotalLootKinah = expectedKinah;
                    changed = true;
                }
                int lootAp = sess.LootItems.Where(i => IsAbyssPointsCurrencyItem(i.ItemName)).Sum(i => Math.Max(0, i.Quantity));
                if (lootAp > sess.AbyssPointsGained)
                {
                    sess.AbyssPointsGained = lootAp;
                    changed = true;
                }
            }
            return changed;
        }

        private static bool IsKinahCurrencyItem(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            var n = name.Trim().ToLowerInvariant();
            return n == "kina" || n == "kinah" || n.StartsWith("kina (", StringComparison.Ordinal) || n.StartsWith("kinah (", StringComparison.Ordinal) || n.Contains("키나");
        }

        private static bool IsAbyssPointsCurrencyItem(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            var n = name.Trim().ToLowerInvariant();
            return n.Contains("abyss point") || n.Contains("abyss-punkt") || n.Contains("abysspunkt") || n.Contains("어비스 포인트");
        }

        private static bool TryExtractPlaceholderItemId(string? itemName, out uint itemId)
        {
            itemId = 0;
            if (string.IsNullOrWhiteSpace(itemName))
                return false;
            var trimmed = itemName.Trim();
            int hashIdx = trimmed.LastIndexOf('#');
            if (hashIdx < 0 || hashIdx + 1 >= trimmed.Length)
                return false;
            var numSpan = trimmed.AsSpan(hashIdx + 1).TrimEnd(')');
            return numSpan.Length is >= 8 and <= 10 && uint.TryParse(numSpan, out itemId) && itemId >= 100_000_000;
        }

        public object GetStateResponse()
        {
            // Check deferred post-teleport (0x3633 + non-Abyss mobs + 20s) & 12m idle timeout auto-end
            CheckDeferredAbyssAutoEnd();
            SeedOfficialAbyssMatchupIfNeeded();

            var state = GetExtendedState();
            var allSessions = new List<AbyssSessionDetailDto>();
            if (state.ActiveAbyssSession is not null)
                allSessions.Add(state.ActiveAbyssSession);
            allSessions.AddRange(state.AbyssSessions);

            int totalKills = allSessions.Sum(s => s.Kills);
            int totalDeaths = allSessions.Sum(s => s.Deaths);
            int totalAssists = allSessions.Sum(s => s.Assists);
            long totalAp = allSessions.Sum(s => s.AbyssPointsGained);
            int totalMobKills = allSessions.Sum(s => Math.Max(s.MobKillsCount, s.MobKills.Sum(m => m.KillCount)));
            int totalBossKills = allSessions.Sum(s => s.MobKills.Where(m => m.IsBoss).Sum(m => m.KillCount));
            int totalLootItems = state.LootLog.Count;
            long totalLootKinah = state.LootLog.Sum(l => l.EstimatedKinah * Math.Max(1, l.Quantity));

            double kd = totalDeaths > 0
                ? Math.Round((double)totalKills / totalDeaths, 2)
                : totalKills;

            int wins = state.ArenaMatches.Count(m => string.Equals(m.Result, "Win", StringComparison.OrdinalIgnoreCase));
            int losses = state.ArenaMatches.Count(m => string.Equals(m.Result, "Loss", StringComparison.OrdinalIgnoreCase));
            int draws = state.ArenaMatches.Count(m => string.Equals(m.Result, "Draw", StringComparison.OrdinalIgnoreCase));
            int totalMatches = state.ArenaMatches.Count;
            double winRate = totalMatches > 0 ? Math.Round(wins * 100.0 / totalMatches, 1) : 0;
            int ratingDelta = state.ArenaMatches.Sum(m => m.RatingDelta);

            var classMatchups = state.ArenaMatches
                .GroupBy(m => string.IsNullOrWhiteSpace(m.OpponentClass) ? "Unknown" : m.OpponentClass)
                .Select(g =>
                {
                    int gWins = g.Count(x => string.Equals(x.Result, "Win", StringComparison.OrdinalIgnoreCase));
                    int gTotal = g.Count();
                    return new
                    {
                        className = g.Key,
                        classIconUrl = _catalog.GetClassIconPath(g.Key),
                        wins = gWins,
                        losses = g.Count(x => string.Equals(x.Result, "Loss", StringComparison.OrdinalIgnoreCase)),
                        total = gTotal,
                        winRate = gTotal > 0 ? Math.Round(gWins * 100.0 / gTotal, 1) : 0
                    };
                })
                .OrderByDescending(x => x.total)
                .ToList();

            bool inAbyss;
            string currentZone;
            string lastReason;
            string lastSignalIso;
            int abyssMobsSeen;
            int hostilePlayersSeen;
            int playersSpottedCount;
            int detectedOpponentServerId;
            string detectedOpponentServerName;
            long liveHits;
            long pvpHitsDetected;
            ActiveArenaMatchDto? activeArenaMatch;
            List<SpottedPlayerRecord> rawSpottedEnemies;
            List<AbyssArtifactHoldingDto> abyssArtifacts;
            List<AbyssArtifactWarDto> abyssArtifactWars;
            List<(int ServerId, int Side)> abyssMatchupServers;
            bool isLiveMatchupPacket;
            string abyssMatchupUpdatedIso;
            lock (_lock)
            {
                var nowUtc = DateTime.UtcNow;
                PruneStaleArenaMatchLocked(nowUtc);
                inAbyss = _inAbyssZone || state.ActiveAbyssSession is not null;
                currentZone = !string.IsNullOrWhiteSpace(_currentAbyssZone)
                    ? _currentAbyssZone
                    : state.ActiveAbyssSession?.Zone ?? "";
                lastReason = _lastAutoDetectReason;
                lastSignalIso = _lastAbyssSignalUtc == DateTime.MinValue ? "" : _lastAbyssSignalUtc.ToString("O");
                abyssMobsSeen = _abyssMobsSeen;
                hostilePlayersSeen = _hostilePlayersSeen;
                playersSpottedCount = _spottedPlayers.Count;
                detectedOpponentServerId = _detectedOpponentServerId;
                detectedOpponentServerName = _detectedOpponentServerName;
                liveHits = _livePvpHitsThisSession;
                pvpHitsDetected = _pvpHitsDetected;
                activeArenaMatch = _activeArenaMatch is not null ? CloneArenaMatch(_activeArenaMatch) : null;
                abyssArtifacts = _abyssArtifacts.Values
                    .OrderBy(a => a.Layer)
                    .ThenBy(a => a.ArtifactId)
                    .ToList();
                abyssArtifactWars = _abyssArtifactWars.Values
                    .OrderBy(w => w.Layer)
                    .ThenBy(w => w.EventId)
                    .ToList();
                abyssMatchupServers = new List<(int ServerId, int Side)>(_currentAbyssMatchup);
                isLiveMatchupPacket = _abyssMatchupFromLivePacket && abyssMatchupServers.Count >= 2;
                abyssMatchupUpdatedIso = _lastAbyssMatchupUtc == DateTime.MinValue ? "" : _lastAbyssMatchupUtc.ToString("O");

                rawSpottedEnemies = _spottedPlayers.Values
                    .Where(p => p.IsEnemy && (nowUtc - p.SeenUtc).TotalMinutes <= 15)
                    .OrderByDescending(p => p.SeenUtc)
                    .Take(20)
                    .Select(p => new SpottedPlayerRecord
                    {
                        EntityId = p.EntityId,
                        Name = p.Name,
                        ClassName = p.ClassName,
                        ServerId = p.ServerId,
                        ServerName = p.ServerName,
                        IsHostileFaction = p.IsHostileFaction,
                        IsDifferentServer = p.IsDifferentServer,
                        IsEnemy = p.IsEnemy,
                        SeenUtc = p.SeenUtc
                    })
                    .ToList();
            }

            var spottedEnemyPlayers = rawSpottedEnemies
                .Select(p =>
                {
                    var cls = !string.IsNullOrWhiteSpace(p.ClassName)
                        ? p.ClassName!
                        : (_combat.GetEntityClassName(p.EntityId) ?? "Unknown");
                    var srvName = !string.IsNullOrWhiteSpace(p.ServerName)
                        ? p.ServerName
                        : (p.ServerId > 0 ? _catalog.ServerIdToName(p.ServerId) : "");
                    if (string.IsNullOrWhiteSpace(srvName) && p.ServerId > 0)
                        srvName = $"Server #{p.ServerId}";
                    return (object)new
                    {
                        entityId = p.EntityId,
                        name = p.Name,
                        className = cls,
                        classIconUrl = _catalog.GetClassIconPath(cls),
                        serverId = p.ServerId,
                        serverName = srvName,
                        isHostileFaction = p.IsHostileFaction,
                        lastSeenUtc = p.SeenUtc.ToString("O")
                    };
                })
                .ToList();

            var (selfSrvIdResp, selfSrvNameResp, selfRegionResp) = ResolveSelfServerContext();
            var officialFallback = TryResolveOfficialPairing(selfSrvIdResp, selfSrvNameResp, selfRegionResp);

            var matchupServerList = abyssMatchupServers.Count >= 2
                ? abyssMatchupServers.Select(s => new
                {
                    serverId = s.ServerId,
                    serverName = _catalog.ServerIdToName(s.ServerId),
                    faction = _catalog.ServerIdToFaction(s.ServerId),
                    side = s.Side
                }).ToList()
                : officialFallback.HasValue
                    ? new[]
                    {
                        new
                        {
                            serverId = officialFallback.Value.SelfServerId,
                            serverName = officialFallback.Value.SelfServerName,
                            faction = officialFallback.Value.SelfServerId > 0 ? _catalog.ServerIdToFaction(officialFallback.Value.SelfServerId) : "",
                            side = 1
                        },
                        new
                        {
                            serverId = officialFallback.Value.OpponentServerId,
                            serverName = officialFallback.Value.OpponentServerName,
                            faction = officialFallback.Value.OpponentServerId > 0 ? _catalog.ServerIdToFaction(officialFallback.Value.OpponentServerId) : "",
                            side = 2
                        }
                    }.ToList()
                    : Enumerable.Empty<object>().Select(_ => new { serverId = 0, serverName = "", faction = "", side = 0 }).ToList();

            string matchupServerA = matchupServerList.Count >= 1 ? matchupServerList[0].serverName : "";
            string matchupServerB = matchupServerList.Count >= 2 ? matchupServerList[1].serverName : "";
            if (string.IsNullOrWhiteSpace(detectedOpponentServerName) && !string.IsNullOrWhiteSpace(matchupServerB))
            {
                detectedOpponentServerName = matchupServerB;
                if (detectedOpponentServerId <= 0 && matchupServerList.Count >= 2)
                    detectedOpponentServerId = matchupServerList[1].serverId;
            }

            var abyssMatchup = new
            {
                updatedUtc = abyssMatchupUpdatedIso,
                isLivePacket = isLiveMatchupPacket,
                source = isLiveMatchupPacket
                    ? "live-packet-0x400a"
                    : (matchupServerList.Count >= 2 ? "official-pairing" : ""),
                serverA = matchupServerA,
                serverB = matchupServerB,
                servers = matchupServerList
            };

            return new
            {
                activeAbyssSession = state.ActiveAbyssSession,
                activeArenaMatch,
                abyssSessions = state.AbyssSessions,
                arenaMatches = state.ArenaMatches,
                lootItems = state.LootLog,
                spottedEnemyPlayers,
                detectedOpponentServerId,
                detectedOpponentServerName,
                abyssMatchup,
                artifacts = abyssArtifacts,
                abyssArtifacts,
                abyssArtifactWars,
                autoDetect = new
                {
                    enabled = true,
                    inAbyss,
                    currentZone,
                    lastSignalUtc = lastSignalIso,
                    lastSignalReason = lastReason,
                    abyssMobsSeen,
                    hostilePlayersSeen,
                    detectedOpponentServerId,
                    detectedOpponentServerName
                },
                diagnostics = new
                {
                    npcapActive = _combat.IsNpcapActive(),
                    streamSynced = _combat.IsStreamSynchronized(),
                    captureMode = _combat.GetActiveMode(),
                    playersSpottedCount,
                    knownPlayerEntitiesCount = _combat.GetKnownPlayerEntitiesCount(),
                    pvpHitsDetected,
                    abyssMobsSeen,
                    hostilePlayersSeen,
                    detectedOpponentServerId,
                    detectedOpponentServerName,
                    lastAutoDetectReason = lastReason,
                    activeArenaMatch
                },
                stats = new
                {
                    totalAbyssKills = totalKills,
                    totalEnemyKills = totalKills,
                    totalAbyssDeaths = totalDeaths,
                    totalAbyssAssists = totalAssists,
                    totalMobKills,
                    totalBossKills,
                    totalLootItems,
                    totalLootKinah,
                    abyssKdRatio = kd,
                    totalAbyssPoints = totalAp,
                    abyssSessionCount = allSessions.Count,
                    arenaWins = wins,
                    arenaLosses = losses,
                    arenaDraws = draws,
                    arenaMatchCount = totalMatches,
                    arenaWinRate = winRate,
                    arenaRatingDelta = ratingDelta,
                    liveCombatHitsObserved = liveHits,
                    pvpHitsDetected,
                    classMatchups
                }
            };
        }

        public object StartAbyssSession(string? zone, string? characterName)
        {
            var activeChar = ResolveActiveCharacterName(characterName);
            AbyssSessionDetailDto? created = null;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                if (state.ActiveAbyssSession is not null)
                {
                    state.ActiveAbyssSession.Active = false;
                    state.ActiveAbyssSession.EndedUtc = DateTime.UtcNow.ToString("O");
                    state.AbyssSessions.Insert(0, state.ActiveAbyssSession);
                    if (state.AbyssSessions.Count > 50)
                        state.AbyssSessions = state.AbyssSessions.Take(50).ToList();
                }

                state.ActiveAbyssSession = new AbyssSessionDetailDto
                {
                    Id = "aby-" + Guid.NewGuid().ToString("N")[..8],
                    CharacterName = activeChar,
                    Zone = string.IsNullOrWhiteSpace(zone) ? "Reshanta (Abyss)" : zone.Trim(),
                    StartedUtc = DateTime.UtcNow.ToString("O"),
                    Active = true,
                    AutoStarted = false,
                    AutoDetectReason = "Manual Start"
                };
                created = state.ActiveAbyssSession;
                return state;
            });

            lock (_lock)
            {
                var now = DateTime.UtcNow;
                _livePvpHitsThisSession = 0;
                _lastManualStartUtc = now;
                _lastSessionActivityUtc = now;
                _lastAbyssSignalUtc = now;
                _inAbyssZone = true;
                _currentAbyssZone = created?.Zone ?? "Reshanta (Abyss)";
                _consecutiveNonAbyssMobs = 0;
            }

            if (created is not null)
                SafeInvokeSessionChanged(created, "started");

            return GetStateResponse();
        }

        public object StopAbyssSession()
        {
            AbyssSessionDetailDto? stopped = null;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                if (state.ActiveAbyssSession is not null)
                {
                    state.ActiveAbyssSession.Active = false;
                    state.ActiveAbyssSession.EndedUtc = DateTime.UtcNow.ToString("O");
                    stopped = state.ActiveAbyssSession;
                    state.AbyssSessions.Insert(0, state.ActiveAbyssSession);
                    if (state.AbyssSessions.Count > 50)
                        state.AbyssSessions = state.AbyssSessions.Take(50).ToList();
                    state.ActiveAbyssSession = null;
                }
                return state;
            });

            lock (_lock)
            {
                _inAbyssZone = false;
                _currentAbyssZone = "";
                _lastAbyssMapEntryUtc = DateTime.MinValue;
            }

            if (stopped is not null)
                SafeInvokeSessionChanged(stopped, "stopped");

            return GetStateResponse();
        }

        public object RecordAbyssEvent(AbyssEventRequest req)
        {
            if (req is null)
                return GetStateResponse();
            var kind = (req.Type ?? "kill").Trim().ToLowerInvariant();
            var now = DateTime.UtcNow;
            AbyssSessionDetailDto? updatedSession = null;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                var s = EnsureActiveSessionLocked(state, "Reshanta (Abyss)", autoStarted: false, reason: "Event Logged");
                var timeStr = DateTime.Now.ToString("HH:mm:ss");

                if (kind == "kill")
                {
                    s.Kills++;
                    long apGain = req.Ap ?? 1450;
                    s.AbyssPointsGained += apGain;
                    var tName = string.IsNullOrWhiteSpace(req.TargetName) ? "Enemy" : req.TargetName.Trim();
                    var tClass = string.IsNullOrWhiteSpace(req.TargetClass) ? "Unknown" : req.TargetClass.Trim();

                    s.EnemyKills.Insert(0, new AbyssEnemyKillDto
                    {
                        Id = "ek-" + Guid.NewGuid().ToString("N")[..8],
                        TargetName = tName,
                        TargetClass = tClass,
                        ClassIconUrl = _catalog.GetClassIconPath(tClass),
                        Server = (req.Server ?? "").Trim(),
                        ApGained = apGain,
                        TimestampUtc = now.ToString("O"),
                        AutoDetected = false
                    });
                    if (s.EnemyKills.Count > 100)
                        s.EnemyKills = s.EnemyKills.Take(100).ToList();

                    var label = $"[{timeStr}] {tName} ({tClass}) +{apGain:N0} AP";
                    s.RecentKills.Insert(0, label);
                }
                else if (kind == "death")
                {
                    s.Deaths++;
                    long apDelta = req.Ap ?? -320;
                    s.AbyssPointsGained += apDelta;
                    var label = string.IsNullOrWhiteSpace(req.TargetName)
                        ? $"[{timeStr}] Death ({apDelta:N0} AP)"
                        : $"[{timeStr}] Defeated by {req.TargetName.Trim()} ({req.TargetClass ?? "?"}) {apDelta:N0} AP";
                    s.RecentKills.Insert(0, label);
                }
                else if (kind == "assist")
                {
                    s.Assists++;
                    long apGain = req.Ap ?? 480;
                    s.AbyssPointsGained += apGain;
                    var label = string.IsNullOrWhiteSpace(req.TargetName)
                        ? $"[{timeStr}] Assist +{apGain:N0} AP"
                        : $"[{timeStr}] Assist vs {req.TargetName.Trim()} +{apGain:N0} AP";
                    s.RecentKills.Insert(0, label);
                }

                if (s.RecentKills.Count > 25)
                    s.RecentKills = s.RecentKills.Take(25).ToList();

                updatedSession = s;
                return state;
            });

            if (updatedSession is not null)
            {
                lock (_lock) { _lastSessionActivityUtc = now; _lastAbyssSignalUtc = now; }
                SafeInvokeSessionChanged(updatedSession, "updated");
            }

            return GetStateResponse();
        }

        // ==================== ABYSS LOOT TRACKING ====================

        public AbyssLootSummaryDto GetAbyssLootSummary(string? sessionId = null)
        {
            var state = GetExtendedState();
            AbyssSessionDetailDto? targetSession = null;

            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                if (state.ActiveAbyssSession is not null &&
                    string.Equals(state.ActiveAbyssSession.Id, sessionId, StringComparison.OrdinalIgnoreCase))
                {
                    targetSession = state.ActiveAbyssSession;
                }
                else
                {
                    targetSession = state.AbyssSessions.FirstOrDefault(s =>
                        string.Equals(s.Id, sessionId, StringComparison.OrdinalIgnoreCase));
                }
            }
            else
            {
                targetSession = state.ActiveAbyssSession;
            }

            var sessionLoot = targetSession?.LootItems ?? new List<AbyssLootItemDto>();
            var allLoot = state.LootLog;
            var sourceForStats = !string.IsNullOrWhiteSpace(sessionId) ? sessionLoot : allLoot;

            var byRarity = sourceForStats
                .GroupBy(i => string.IsNullOrWhiteSpace(i.Rarity) ? "Unique" : i.Rarity)
                .ToDictionary(
                    g => g.Key,
                    g => (int)Math.Min(int.MaxValue, g.Sum(x => (long)Math.Max(1, x.Quantity))),
                    StringComparer.OrdinalIgnoreCase);

            return new AbyssLootSummaryDto
            {
                ActiveSessionId = targetSession?.Id ?? "",
                ActiveZone = targetSession?.Zone ?? "",
                TotalItems = sourceForStats.Count,
                TotalQuantity = (int)Math.Min(int.MaxValue, sourceForStats.Sum(i => (long)Math.Max(1, i.Quantity))),
                TotalEstimatedKinah = sourceForStats.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity)),
                ActiveSessionLoot = sessionLoot,
                RecentLoot = allLoot.Take(100).ToList(),
                ByRarity = byRarity
            };
        }

        public object AddAbyssLoot(
            string itemName,
            string? rarity = null,
            int quantity = 1,
            long estimatedKinah = 0,
            string? source = null,
            string? sessionId = null) =>
            AddAbyssLoot(new AddAbyssLootRequest
            {
                ItemName = itemName,
                Rarity = rarity ?? "Unique",
                Quantity = quantity,
                EstimatedKinah = estimatedKinah,
                Source = source ?? "",
                SessionId = sessionId
            });

        public object AddAbyssLoot(AddAbyssLootRequest req)
        {
            if (req is null)
                return GetAbyssLootSummary();

            var created = AddAbyssLootInternal(req);
            if (created is null)
                return GetAbyssLootSummary(req.SessionId);

            return new
            {
                item = created,
                summary = GetAbyssLootSummary(req.SessionId),
                state = GetStateResponse()
            };
        }

        private AbyssLootItemDto? AddAbyssLootInternal(AddAbyssLootRequest req)
        {
            var name = (req.ItemName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var normalizedRarity = NormalizeRarity(req.Rarity);
            int qty = Math.Max(1, req.Quantity <= 0 ? 1 : req.Quantity);
            long kinah = Math.Max(0, req.EstimatedKinah);
            var source = string.IsNullOrWhiteSpace(req.Source) ? "Abyss Drop" : req.Source.Trim();

            AbyssLootItemDto? created = null;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                AbyssSessionDetailDto? targetSession = null;

                if (!string.IsNullOrWhiteSpace(req.SessionId))
                {
                    if (state.ActiveAbyssSession is not null &&
                        string.Equals(state.ActiveAbyssSession.Id, req.SessionId, StringComparison.OrdinalIgnoreCase))
                    {
                        targetSession = state.ActiveAbyssSession;
                    }
                    else
                    {
                        targetSession = state.AbyssSessions.FirstOrDefault(s =>
                            string.Equals(s.Id, req.SessionId, StringComparison.OrdinalIgnoreCase));
                    }
                }
                else
                {
                    targetSession = state.ActiveAbyssSession;
                }

                created = new AbyssLootItemDto
                {
                    Id = "loot-" + Guid.NewGuid().ToString("N")[..8],
                    SessionId = targetSession?.Id ?? "",
                    ItemName = name,
                    IconUrl = !string.IsNullOrWhiteSpace(req.IconUrl)
                        ? req.IconUrl.Trim()
                        : ResolveAbyssLootIconFallback(name),
                    Rarity = normalizedRarity,
                    Quantity = qty,
                    EstimatedKinah = kinah,
                    Source = source,
                    TimestampUtc = DateTime.UtcNow.ToString("O")
                };

                if (targetSession is not null)
                {
                    targetSession.LootItems.Insert(0, created);
                    if (targetSession.LootItems.Count > 100)
                        targetSession.LootItems = targetSession.LootItems.Take(100).ToList();
                    targetSession.TotalLootKinah = targetSession.LootItems.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity));
                }

                state.LootLog.Insert(0, created);
                if (state.LootLog.Count > 200)
                    state.LootLog = state.LootLog.Take(200).ToList();

                return state;
            });

            if (created is not null)
            {
                lock (_lock) { _lastSessionActivityUtc = DateTime.UtcNow; }
                SafeInvoke(AbyssLootRecorded, created);
            }

            return created;
        }

        public object DeleteAbyssLoot(string id)
        {
            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                state.LootLog.RemoveAll(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase));
                if (state.ActiveAbyssSession is not null)
                {
                    state.ActiveAbyssSession.LootItems.RemoveAll(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase));
                    state.ActiveAbyssSession.TotalLootKinah = state.ActiveAbyssSession.LootItems.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity));
                }
                foreach (var sess in state.AbyssSessions)
                {
                    sess.LootItems.RemoveAll(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase));
                    sess.TotalLootKinah = sess.LootItems.Sum(i => i.EstimatedKinah * Math.Max(1, i.Quantity));
                }
                return state;
            });

            return GetAbyssLootSummary();
        }

        // ==================== ARENA OF SOLITUDE ====================

        public object AddArenaMatch(ArenaSolitudeMatchDto match)
        {
            if (match is null)
                return GetStateResponse();
            AddArenaMatchInternal(match);
            return GetStateResponse();
        }

        private void AddArenaMatchInternal(ArenaSolitudeMatchDto match)
        {
            if (string.IsNullOrWhiteSpace(match.Id))
                match.Id = "arn-" + Guid.NewGuid().ToString("N")[..8];
            if (string.IsNullOrWhiteSpace(match.TimestampUtc))
                match.TimestampUtc = DateTime.UtcNow.ToString("O");
            if (string.IsNullOrWhiteSpace(match.CharacterName))
                match.CharacterName = ResolveActiveCharacterName(null);
            if (string.IsNullOrWhiteSpace(match.OpponentName))
                match.OpponentName = "Unknown Opponent";
            if (string.IsNullOrWhiteSpace(match.OpponentClass))
                match.OpponentClass = "Unknown";

            match.Result = match.Result?.Trim().ToLowerInvariant() switch
            {
                "win" or "sieg" => "Win",
                "loss" or "niederlage" => "Loss",
                "draw" or "unentschieden" or "tie" => "Draw",
                _ => "Win"
            };

            if (match.RatingDelta == 0)
                match.RatingDelta = match.Result == "Win" ? 24 : match.Result == "Loss" ? -18 : 0;

            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                state.ArenaMatches.Insert(0, match);
                if (state.ArenaMatches.Count > 100)
                    state.ArenaMatches = state.ArenaMatches.Take(100).ToList();
                return state;
            });
        }

        public object DeleteArenaMatch(string id)
        {
            _store.Update(FileName, CreateDefaultExtendedState, state =>
            {
                EnsureExtendedCollections(state);
                state.ArenaMatches.RemoveAll(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));
                return state;
            });

            return GetStateResponse();
        }

        // ==================== INTERNAL HELPERS ====================

        private string ResolveActiveCharacterName(string? explicitName)
        {
            if (!string.IsNullOrWhiteSpace(explicitName))
                return explicitName.Trim();
            var cur = _me.GetCurrent();
            return !string.IsNullOrWhiteSpace(cur.Name) ? cur.Name : "Main";
        }

        private AbyssSessionDetailDto EnsureActiveSessionLocked(
            PvpExtendedStateDto state,
            string zone,
            bool autoStarted,
            string reason)
        {
            EnsureExtendedCollections(state);
            if (state.ActiveAbyssSession is null)
            {
                state.ActiveAbyssSession = new AbyssSessionDetailDto
                {
                    Id = "aby-" + Guid.NewGuid().ToString("N")[..8],
                    CharacterName = ResolveActiveCharacterName(null),
                    Zone = string.IsNullOrWhiteSpace(zone) ? "Reshanta (Abyss)" : zone,
                    StartedUtc = DateTime.UtcNow.ToString("O"),
                    Active = true,
                    AutoStarted = autoStarted,
                    AutoDetectReason = reason
                };
            }
            EnsureSessionCollections(state.ActiveAbyssSession);
            return state.ActiveAbyssSession;
        }

        private string ResolveAbyssLootIconFallback(string itemName)
        {
            var lower = (itemName ?? "").ToLowerInvariant();
            if (lower.Contains("godstone") ||
                lower.Contains("theostone") ||
                lower.Contains("manastone") ||
                lower.Contains("crystal") ||
                lower.Contains("relic"))
            {
                return _catalog.GetSkillIconUrl(30010001);
            }
            return "";
        }

        private static string NormalizeRarity(string? rarity)
        {
            var r = (rarity ?? "Unique").Trim().ToLowerInvariant();
            return r switch
            {
                "heroic" or "epic" or "mythic" or "heldenhaft" => "Heroic",
                "unique" or "gold" or "legendary" or "einzigartig" => "Unique",
                "special" or "fabled" or "spezial" => "Special",
                "rare" or "selten" => "Rare",
                "common" or "gewöhnlich" => "Common",
                _ => "Unique"
            };
        }

        private static void EnsureExtendedCollections(PvpExtendedStateDto state)
        {
            state.AbyssSessions ??= new();
            state.ArenaMatches ??= new();
            state.LootLog ??= new();
            state.AbyssSessions.RemoveAll(s => s is null);
            state.ArenaMatches.RemoveAll(m => m is null);
            state.LootLog.RemoveAll(l => l is null);
            if (state.ActiveAbyssSession is not null)
                EnsureSessionCollections(state.ActiveAbyssSession);
            foreach (var s in state.AbyssSessions)
                EnsureSessionCollections(s);
        }

        private static void EnsureSessionCollections(AbyssSessionDetailDto s)
        {
            s.RecentKills ??= new();
            s.EnemyKills ??= new();
            s.MobKills ??= new();
            s.LootItems ??= new();
        }

        private static PvpExtendedStateDto CreateDefaultExtendedState() => new()
        {
            ActiveAbyssSession = null,
            AbyssSessions = new List<AbyssSessionDetailDto>(),
            ArenaMatches = new List<ArenaSolitudeMatchDto>(),
            LootLog = new List<AbyssLootItemDto>()
        };
    }
}

namespace Aion2Companion.Server.Models
{
    public sealed class AbyssEnemyKillDto
    {
        public string Id { get; set; } = "";
        public string TargetName { get; set; } = "";
        public string TargetClass { get; set; } = "";
        public string ClassIconUrl { get; set; } = "";
        public string Server { get; set; } = "";
        public long ApGained { get; set; }
        public string TimestampUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public bool AutoDetected { get; set; }
    }

    public sealed class AbyssMobKillDto
    {
        public int MobCode { get; set; }
        public string MobName { get; set; } = "";
        public bool IsBoss { get; set; }
        public int KillCount { get; set; }
        public string LastKilledUtc { get; set; } = DateTime.UtcNow.ToString("O");
    }

    public sealed class AbyssLootItemDto
    {
        public string Id { get; set; } = "";
        public string SessionId { get; set; } = "";
        public string ItemName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string Rarity { get; set; } = "Unique"; // Common | Rare | Special | Unique | Heroic
        public int Quantity { get; set; } = 1;
        public long EstimatedKinah { get; set; }
        public string Source { get; set; } = "Abyss Drop";
        public string TimestampUtc { get; set; } = DateTime.UtcNow.ToString("O");
    }

    public sealed class AddAbyssLootRequest
    {
        public string ItemName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string Rarity { get; set; } = "Unique";
        public int Quantity { get; set; } = 1;
        public long EstimatedKinah { get; set; }
        public string Source { get; set; } = "Abyss Drop";
        public string? SessionId { get; set; }
    }

    public sealed class AbyssLootSummaryDto
    {
        public string ActiveSessionId { get; set; } = "";
        public string ActiveZone { get; set; } = "";
        public int TotalItems { get; set; }
        public int TotalQuantity { get; set; }
        public long TotalEstimatedKinah { get; set; }
        public List<AbyssLootItemDto> ActiveSessionLoot { get; set; } = new();
        public List<AbyssLootItemDto> RecentLoot { get; set; } = new();
        public Dictionary<string, int> ByRarity { get; set; } = new();
    }

    public sealed class AbyssSessionDetailDto : PvpAbyssSessionDto
    {
        public bool AutoStarted { get; set; }
        public string AutoDetectReason { get; set; } = "";
        public List<AbyssEnemyKillDto> EnemyKills { get; set; } = new();
        public int MobKillsCount { get; set; }
        public List<AbyssMobKillDto> MobKills { get; set; } = new();
        public List<AbyssLootItemDto> LootItems { get; set; } = new();
        public long TotalLootKinah { get; set; }
    }

    public sealed class ActiveArenaMatchDto
    {
        public string Id { get; set; } = "";
        public ulong OpponentEntityId { get; set; }
        public string OpponentName { get; set; } = "";
        public string OpponentClass { get; set; } = "";
        public string OpponentClassIconUrl { get; set; } = "";
        public string Mode { get; set; } = "1v1"; // 1v1 | 3v3
        public long DamageDealt { get; set; }
        public long DamageTaken { get; set; }
        public string StartedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public string LastActivityUtc { get; set; } = DateTime.UtcNow.ToString("O");
        public bool AutoDetected { get; set; } = true;
        public List<string> Opponents { get; set; } = new();
    }

    public sealed class AbyssArtifactHoldingDto
    {
        public uint ArtifactId { get; set; }
        public string Name { get; set; } = "";
        public int Layer { get; set; } = 1;
        public byte OwnerCode { get; set; }
        public string OwnerFaction { get; set; } = "None";
        public string UpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
    }

    public sealed class AbyssArtifactWarDto
    {
        public uint EventId { get; set; }
        public int Layer { get; set; } = 1;
        public long SinceMs { get; set; }
        public long UntilMs { get; set; }
        public string UpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
    }

    public sealed class PvpExtendedStateDto
    {
        public AbyssSessionDetailDto? ActiveAbyssSession { get; set; }
        public List<AbyssSessionDetailDto> AbyssSessions { get; set; } = new();
        public List<ArenaSolitudeMatchDto> ArenaMatches { get; set; } = new();
        public List<AbyssLootItemDto> LootLog { get; set; } = new();
    }
}
