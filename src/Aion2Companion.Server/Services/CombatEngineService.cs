using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Channels;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services
{
public sealed record EquippedSkillHintDto(int SkillCode, string SkillName, string IconUrl, double CooldownSeconds = 8.0);

public class CombatEngineService : IAion2CombatSink, IDisposable
{
    private const string NpcapDir = @"C:\Windows\System32\Npcap";
    private const string NpcapDllPath = @"C:\Windows\System32\Npcap\wpcap.dll";
    private const int KernelBufferBytes = 64 * 1024 * 1024;

    private static readonly string[] ExcludedAdapterKeywords =
    {
        "hyper-v", "vethernet", "vmware", "virtualbox", "vbox",
        "tap-windows", "wan miniport", "bluetooth", "teredo", "isatap",
        "wi-fi direct"
    };

    private readonly ConfigStore _store;
    private readonly Aion2CatalogService _catalog;
    private readonly object _stateLock = new();
    private readonly object _lifecycleLock = new();
    private readonly ConcurrentDictionary<Guid, Channel<CombatSnapshotDto>> _subscribers = new();

    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;
    private readonly CancellationTokenSource _watchdogCts = new();
    private readonly Task _watchdogTask;
    private readonly Task _pingProbeTask;
    private readonly DateTime _appSessionStartedUtc = DateTime.UtcNow;
    private long _lastWatchdogFailureUtcTicks;
    private long _lastImmediateTelemetryBroadcastTickMs;

    private string _mode = "idle";
    private bool _active;
    private bool _inCombat;
    private string _encounterName = "Bereit";
    private string _activeDevice = "";
    private int _lockedPort;
    private string _lockedRemoteIp = "";
    private bool _streamSynchronized;
    private bool _gameProcessDetected;
    private DateTime _startedUtc = DateTime.UtcNow;
    private DateTime _firstHitUtc = DateTime.MinValue;
    private DateTime _lastHitUtc = DateTime.MinValue;
    private DateTime _lastCombatEventUtc = DateTime.MinValue;
    private double _frozenDurationSeconds;
    private ulong _activeBossEntityId;
    private bool _activeBossIsDummy;
    private ulong _lastKilledBossEntityId;
    private bool _bossKilledHold;
    private DateTime _bossKilledHoldUtc = DateTime.MinValue;
    private long _bossMaxHp = 72_000_000;
    private long _bossCurrentHp = 72_000_000;
    private long _packetsCaptured;
    private long _combatPacketsMatched;
    private long _heartbeatsSeen;
    private long _framesDecoded;
    private long _lz4BundlesDecoded;
    private string _detectedSelfName = "";
    private string _detectedSelfServer = "";
    private int _detectedSelfServerId;
    private string _detectedSelfClass = "";
    private int _detectedSelfCombatPower;
    private ulong _selfEntityId;
    private bool _selfEntityIdProvisional;
    private string? _statusMessage = "Bereit — Auto-Detect sucht nach Aion 2...";
    private volatile string _knownSelfName = "";
    private volatile string _knownLegionName = "";
    private Aion2PacketEngine? _activeEngine;
    private readonly object _socialRosterLock = new();
    private readonly Dictionary<string, DateTime> _recentSocialRosterNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<DateTime> _recentSocialRosterWindow = new();

    private readonly Dictionary<string, LiveCombatant> _combatants = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<ulong, (string Name, string? ClassName, int ServerId, bool IsSelf)> _entityPlayers = new();
    private readonly HashSet<ulong> _knownPlayerEntities = new();
    private readonly Dictionary<ulong, string> _entityClasses = new();
    private readonly Dictionary<ulong, int> _entityCombatPower = new();
    private readonly Dictionary<ulong, int> _entityPowerScalars = new();
    private readonly Dictionary<ulong, ulong> _orphanSummonToOwner = new();
    private readonly Dictionary<ulong, (long Current, long Max)> _entityHp = new();
    private readonly Dictionary<ulong, DateTime> _entityLastActionUtc = new();
    private readonly Dictionary<ulong, bool> _partyReadyByEntity = new();
    private readonly Dictionary<string, bool> _partyReadyByName = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _readyCheckActiveUtc = DateTime.MinValue;
    private DateTime _currentTargetDeadUtc = DateTime.MinValue;
    private readonly Dictionary<ulong, (int MobCode, string Name, bool IsBoss, bool IsDummy, bool IsAbyss, ulong MaxHp)> _mobs = new();
    private readonly Dictionary<ulong, TargetDamageTracker> _targetBuckets = new();
    private readonly LinkedList<CombatLogEventDto> _recentEvents = new();
    private readonly Dictionary<(ulong TargetId, int SkillCode), ActiveBuffDto> _activeBuffs = new();
    private readonly LinkedList<RecentSkillCastDto> _recentSkillCasts = new();
    private readonly LinkedList<DamageTakenEntryDto> _damageTakenRecap = new();
    private readonly LinkedList<DamageNumberDto> _recentDamageNumbers = new();
    private readonly LinkedList<SkillPopupDto> _recentSkillPopups = new();
    private readonly Dictionary<int, ActionBarCooldownState> _actionBarCooldowns = new();
    private readonly LinkedList<LootPopupTelemetryDto> _simLootPopups = new();
    private readonly LinkedList<LootPopupTelemetryDto> _liveLootPopups = new();
    private readonly Dictionary<uint, DateTime> _recentLiveLootByItem = new();
    private readonly Dictionary<ulong, DateTime> _recentFieldBossKills = new();
    private readonly object _activityDedupeLock = new();
    private readonly Dictionary<string, DateTime> _recentActivityObserved = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<ulong, DateTime> _claimedActivityKillEntities = new();
    private List<PartyMemberTelemetryDto> _partyMembers = new();

    private readonly object _pingLock = new();
    private readonly Queue<long> _pingRequestTimestampsMs = new();
    private readonly Queue<long> _seenPingResponseTimestamps = new();
    private readonly Queue<int> _pingMedianWindow = new();
    private readonly List<int> _pendingHighPingSamples = new(3);
    private int _consecutiveHighPingSamples;
    private long? _pingClockOffsetMs;
    private List<long> _prevPingCandidateOffsets = new();
    private int? _liveGamePingMs;
    private int? _measuredTcpPingMs;
    private int? _directGameTcpPingMs;
    private int _directPingConsecutiveSpikes;
    private DateTime _lastMeasuredTcpPingUtc = DateTime.MinValue;
    private DateTime _lastDirectGameTcpPingUtc = DateTime.MinValue;
    private DateTime _lastLiveGamePingUtc = DateTime.MinValue;
    private DateTime _lastDirectPingResponseUtc = DateTime.MinValue;

    private ulong _currentTargetEntityId;
    private long _playerMaxHp = 68_500;
    private long _playerCurrentHp = 68_500;
    private long _playerShield;
    private double _playerStaminaCurrent = 100.0;
    private double _playerStaminaMax = 100.0;
    private double _flightTimeSeconds = 60.0;
    private double _flightTimeMaxSeconds = 60.0;
    private double _flightPowerCurrent;
    private double _flightPowerMax;
    private long _damageTakenTotal;
    private DateTime _firstDamageTakenUtc = DateTime.MinValue;
    private HiddenCubeAlertDto _hiddenCubeAlert = new();
    private int _simTickCounter;

    private Func<PvpLiveSummaryDto>? _pvpSummaryProvider;
    private Func<List<LootPopupTelemetryDto>>? _lootPopupsProvider;
    private Func<List<EquippedSkillHintDto>>? _equippedSkillsProvider;

    private static readonly string[] ActionBarHotkeys = { "1", "2", "3", "4", "5", "6", "Q", "E", "R", "F" };

    private static bool _npcapDirConfigured;

    public bool IsNpcapAvailable { get; }
    public string NpcapPath => IsNpcapAvailable ? NpcapDllPath : "";

    public event Action<Aion2PlayerInfoEvent>? SelfCharacterDetected;
    public event Action<EncounterSummaryDto>? EncounterArchived;
    public event Action<Aion2DamageEvent>? LiveCombatEvent;
    public event Action<Aion2DamageEvent>? IncomingDamageObserved;
    public event Action<Aion2MobSummonEvent>? MobSummoned;
    public event Action<Aion2PlayerInfoEvent>? PlayerSpotted;
    public event Action<Aion2EntityDeathEvent>? EntityDied;
    public event Action<Aion2RemainHpEvent>? RemainHpObserved;
    public event Action<Aion2PvpCombatSignal>? PvpCombatSignalObserved;
    public event Action<Aion2SkillCastEvent>? SkillCastObserved;
    public event Action<Aion2BuffEffectEvent>? BuffEffectObserved;
    public event Action<Aion2BuffRemovedEvent>? BuffRemovedObserved;
    public event Action<Aion2PartyInfoEvent>? PartyInfoObserved;
    public event Action<Aion2AbyssMatchupEvent>? AbyssMatchupObserved;
    public event Action<Aion2AbyssZoneEvent>? AbyssZoneEntered;
    public event Action<Aion2AbyssZoneEvent>? AbyssArtifactsUpdated;
    public event Action<Aion2LootDropEvent>? LootDropped;
    public event Action<Aion2FlightPowerEvent>? FlightPowerUpdated;
    public event Action<int, string>? FieldBossKilled;
    public event Action<string, string>? ActivityObserved;
    public event Action<IReadOnlyList<string>>? SocialRosterNamesSpotted;

    public void UpdateSelfLegionContext(string? selfName, string? legionName)
    {
        var normalizedSelf = (selfName ?? "").Trim();
        var normalizedLegion = (legionName ?? "").Trim();
        bool changed =
            !string.Equals(_knownSelfName, normalizedSelf, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(_knownLegionName, normalizedLegion, StringComparison.OrdinalIgnoreCase);

        _knownSelfName = normalizedSelf;
        _knownLegionName = normalizedLegion;
        Volatile.Read(ref _activeEngine)?.SetKnownSelfContext(normalizedSelf, normalizedLegion);

        // Keep pre-seeded self identity synchronized with active character from my-character.json
        SeedSelfIdentityFromStore(forceUpdate: changed);

        if (changed)
        {
            lock (_socialRosterLock)
            {
                _recentSocialRosterNames.Clear();
                _recentSocialRosterWindow.Clear();
            }
        }
    }

    private void SeedSelfIdentityFromStore(bool forceUpdate = false)
    {
        try
        {
            var saved = _store.Read("my-character.json", () => new DetectedCharacterDto());
            if (saved is null || !saved.Detected || string.IsNullOrWhiteSpace(saved.Name))
                return;

            var name = saved.Name.Trim();
            var cls = !string.IsNullOrWhiteSpace(saved.Profile?.ClassName)
                ? saved.Profile.ClassName.Trim()
                : (saved.ClassName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(_knownSelfName))
                _knownSelfName = name;

            lock (_stateLock)
            {
                if (forceUpdate || string.IsNullOrWhiteSpace(_detectedSelfName))
                {
                    _detectedSelfName = name;
                    if (!string.IsNullOrWhiteSpace(cls))
                        _detectedSelfClass = cls;
                    if (saved.ServerId > 0)
                    {
                        _detectedSelfServerId = saved.ServerId;
                        _detectedSelfServer = !string.IsNullOrWhiteSpace(saved.ServerName)
                            ? saved.ServerName.Trim()
                            : _catalog.ServerIdToName(saved.ServerId);
                    }
                    if (saved.CombatPower > 0)
                        _detectedSelfCombatPower = saved.CombatPower;

                    // If we switched character in the roster, drop any provisional entity binding from the old character
                    if (forceUpdate && _selfEntityIdProvisional)
                    {
                        _selfEntityId = 0;
                        _selfEntityIdProvisional = false;
                    }
                }
                else if (string.IsNullOrWhiteSpace(_detectedSelfClass) && !string.IsNullOrWhiteSpace(cls))
                {
                    _detectedSelfClass = cls;
                }
            }
        }
        catch
        {
            // Non-fatal: startup seed is best-effort
        }
    }

    public void RegisterPvpTelemetryProviders(
        Func<PvpLiveSummaryDto> pvpSummaryProvider,
        Func<List<LootPopupTelemetryDto>> lootPopupsProvider)
    {
        _pvpSummaryProvider = pvpSummaryProvider;
        _lootPopupsProvider = lootPopupsProvider;
    }

    public void RegisterEquippedSkillsProvider(Func<List<EquippedSkillHintDto>> provider)
    {
        _equippedSkillsProvider = provider;
    }

    public CombatEngineService(ConfigStore store, Aion2CatalogService catalog)
    {
        _store = store;
        _catalog = catalog;
        IsNpcapAvailable = TryConfigureNpcapDirectory();
        _gameProcessDetected = IsAion2ProcessRunning();
        SeedSelfIdentityFromStore();
        _watchdogTask = Task.Run(() => RunAutoCaptureWatchdogAsync(_watchdogCts.Token));
        _pingProbeTask = Task.Run(() => RunDirectGamePingLoopAsync(_watchdogCts.Token));
    }

    public void StartAutoCaptureIfEnabled()
    {
        var settings = _store.GetSettings();
        if (!settings.AutoStartNpcap || !IsNpcapAvailable)
            return;

        // Launch non-blocking so startup is instant
        _ = Task.Run(() =>
        {
            try
            {
                StartCapture("auto", null);
            }
            catch
            {
                // Best-effort auto-start
            }
        });
    }

    private async Task RunAutoCaptureWatchdogAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    if (!IsNpcapAvailable || !_store.GetSettings().AutoStartNpcap)
                        continue;

                    bool shouldStart;
                    lock (_stateLock)
                    {
                        shouldStart = !_active && _mode != "simulator";
                    }
                    if (!shouldStart)
                        continue;

                    bool gameRunning = IsAion2ProcessRunning();
                    lock (_stateLock) { _gameProcessDetected = gameRunning; }
                    if (!gameRunning)
                        continue;

                    // Brief backoff if the previous auto-start failed (e.g. non-admin) so we don't spam broadcasts
                    long lastFailTicks = Interlocked.Read(ref _lastWatchdogFailureUtcTicks);
                    if (lastFailTicks > 0 &&
                        (DateTime.UtcNow - new DateTime(lastFailTicks, DateTimeKind.Utc)).TotalSeconds < 20)
                        continue;

                    // Re-verify under _lifecycleLock so watchdog can never race and kill a newly started Simulator
                    bool started = false;
                    lock (_lifecycleLock)
                    {
                        bool stillIdle;
                        lock (_stateLock) { stillIdle = !_active && _mode != "simulator"; }
                        if (!stillIdle)
                            continue;
                        (started, _, _) = StartCapture("auto", null);
                    }
                    Interlocked.Exchange(ref _lastWatchdogFailureUtcTicks, started ? 0L : DateTime.UtcNow.Ticks);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    Interlocked.Exchange(ref _lastWatchdogFailureUtcTicks, DateTime.UtcNow.Ticks);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private static bool TryConfigureNpcapDirectory()
    {
        try
        {
            if (OperatingSystem.IsWindows() && Directory.Exists(NpcapDir) && File.Exists(NpcapDllPath))
            {
                if (!_npcapDirConfigured)
                {
                    NativeNpcap.SetDllDirectory(NpcapDir);
                    _npcapDirConfigured = true;
                }
                return true;
            }
        }
        catch { }
        return false;
    }

    // ==================== GAME PROCESS & SOCKET DETECTION ====================

    public static bool IsAion2ProcessRunning()
    {
        try
        {
            return Process.GetProcessesByName("AION2").Length > 0 ||
                   Process.GetProcessesByName("Aion2").Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public sealed record GameServerEndpointInfo(
        string RemoteIp,
        uint RemoteIpBigEndian,
        int RemotePort,
        int LocalPort,
        string LocalIp = "");

    private static readonly int[] PreferredGamePorts = { 13328, 13329, 13330, 23328, 7777, 10241, 17700, 2106 };

    private static bool IsPrivateOrLoopbackIpv4(string? ipStr)
    {
        if (string.IsNullOrWhiteSpace(ipStr) || !IPAddress.TryParse(ipStr.Trim(), out var ip))
            return true;
        if (IPAddress.IsLoopback(ip))
            return true;
        var b = ip.GetAddressBytes();
        if (b.Length != 4) return false;
        return b[0] == 0 || b[0] == 10 || b[0] == 127 ||
               (b[0] == 192 && b[1] == 168) ||
               (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
    }

    /// <summary>
    /// Returns the live detected (RemoteIp, RemotePort) of AION2.exe via Windows GetExtendedTcpTable
    /// (falling back to the currently locked Npcap game server endpoint), prioritizing true world ports
    /// (13328/13329/13330/23328) over lobby/chat port 13700 so Ping probes hit the real game server.
    /// </summary>
    public (string RemoteIp, int RemotePort)? GetActiveGameServerEndpoint()
    {
        var live = GetAion2GameServerEndpoints();
        int lockedPort;
        string lockedIp;
        lock (_stateLock)
        {
            lockedPort = _lockedPort;
            lockedIp = _lockedRemoteIp;
        }

        if (live.Count > 0)
        {
            var preferred = live
                .OrderByDescending(e => !IsPrivateOrLoopbackIpv4(e.RemoteIp))
                .ThenByDescending(e => e.RemotePort is 13328 or 13329 or 13330 or 23328)
                .ThenByDescending(e => Array.IndexOf(PreferredGamePorts, e.RemotePort) >= 0)
                .ThenByDescending(e => e.RemotePort != 13700)
                .ThenByDescending(e => lockedPort > 0 && e.RemotePort == lockedPort)
                .First();
            if (!IsPrivateOrLoopbackIpv4(preferred.RemoteIp))
                return (preferred.RemoteIp, preferred.RemotePort);
        }

        if (!string.IsNullOrWhiteSpace(lockedIp) &&
            lockedPort > 0 &&
            lockedPort != 13700 &&
            !IsPrivateOrLoopbackIpv4(lockedIp))
        {
            return (lockedIp, lockedPort);
        }

        return null;
    }

    /// <summary>
    /// Reads active non-HTTPS established remote TCP endpoints belonging to AION2.exe via iphlpapi.dll.
    /// Non-invasive (uses Windows TCP table, never touches game memory).
    /// </summary>
    public static List<GameServerEndpointInfo> GetAion2GameServerEndpoints()
    {
        var endpoints = new List<GameServerEndpointInfo>();
        if (!OperatingSystem.IsWindows())
            return endpoints;

        try
        {
            var pids = new HashSet<uint>();
            foreach (var proc in Process.GetProcessesByName("AION2"))
            {
                try { pids.Add((uint)proc.Id); }
                finally { proc.Dispose(); }
            }
            foreach (var proc in Process.GetProcessesByName("Aion2"))
            {
                try { pids.Add((uint)proc.Id); }
                finally { proc.Dispose(); }
            }
            if (pids.Count == 0)
                return endpoints;

            int buffSize = 0;
            NativeIpHelper.GetExtendedTcpTable(IntPtr.Zero, ref buffSize, true, 2 /* AF_INET */, 5 /* TCP_TABLE_OWNER_PID_ALL */, 0);
            if (buffSize <= 0)
                return endpoints;

            IntPtr buffer = Marshal.AllocHGlobal(buffSize);
            try
            {
                uint ret = NativeIpHelper.GetExtendedTcpTable(buffer, ref buffSize, true, 2, 5, 0);
                if (ret != 0)
                    return endpoints;

                int rowCount = Marshal.ReadInt32(buffer);
                IntPtr rowPtr = IntPtr.Add(buffer, 4);
                int rowSize = Marshal.SizeOf<NativeIpHelper.MibTcpRowOwnerPid>();

                for (int i = 0; i < rowCount; i++)
                {
                    var row = Marshal.PtrToStructure<NativeIpHelper.MibTcpRowOwnerPid>(rowPtr);
                    rowPtr = IntPtr.Add(rowPtr, rowSize);

                    if (!pids.Contains(row.OwningPid)) continue;
                    if (row.State != 5) continue; // MIB_TCP_STATE_ESTAB

                    // RemotePort & LocalPort are in network byte order (low 16 bits)
                    int remotePort = ((row.RemotePort & 0xFF) << 8) | ((row.RemotePort >> 8) & 0xFF);
                    int localPort = ((row.LocalPort & 0xFF) << 8) | ((row.LocalPort >> 8) & 0xFF);
                    // Exclude standard HTTPS/HTTP web calls (443, 80, 8080) and loopback IPC (127.0.0.1)
                    if (remotePort is > 1024 and not 443 and not 80 and not 8080 && row.RemoteAddr != 0x0100007F && row.RemoteAddr != 0)
                    {
                        var ipStr = new IPAddress((long)row.RemoteAddr).ToString();
                        var localIpStr = row.LocalAddr != 0 ? new IPAddress((long)row.LocalAddr).ToString() : "";
                        uint ipBigEndian = BinaryPrimitives.ReverseEndianness(row.RemoteAddr);
                        endpoints.Add(new GameServerEndpointInfo(ipStr, ipBigEndian, remotePort, localPort, localIpStr));
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch { }

        return endpoints;
    }

    public static HashSet<int> GetAion2GameServerPorts()
    {
        var ports = new HashSet<int>();
        foreach (var ep in GetAion2GameServerEndpoints())
            ports.Add(ep.RemotePort);
        return ports;
    }

    // ==================== NPCAP DEVICE DISCOVERY ====================

    public DevicesResponse GetDevices()
    {
        var resp = new DevicesResponse
        {
            NpcapInstalled = IsNpcapAvailable,
            NpcapPath = NpcapPath
        };

        if (!IsNpcapAvailable)
        {
            resp.Error = "Npcap (wpcap.dll) nicht unter C:\\Windows\\System32\\Npcap gefunden. Bitte Npcap installieren.";
            return resp;
        }

        var alldevs = IntPtr.Zero;
        try
        {
            var errbuf = new StringBuilder(256);
            var rc = NativeNpcap.pcap_findalldevs(out alldevs, errbuf);
            if (rc != 0)
            {
                resp.Error = $"pcap_findalldevs fehlgeschlagen: {errbuf}";
                return resp;
            }

            var current = alldevs;
            while (current != IntPtr.Zero)
            {
                var dev = Marshal.PtrToStructure<NativeNpcap.PcapIf>(current);
                var name = dev.Name != IntPtr.Zero ? Marshal.PtrToStringAnsi(dev.Name) ?? "" : "";
                var desc = dev.Description != IntPtr.Zero ? Marshal.PtrToStringAnsi(dev.Description) ?? "" : "";
                var ip = ExtractIpv4(dev.Addresses);

                if (!string.IsNullOrWhiteSpace(name))
                {
                    resp.Devices.Add(new NetworkDeviceDto
                    {
                        Name = name,
                        Description = string.IsNullOrWhiteSpace(desc) ? name : desc,
                        IpAddress = ip
                    });
                }

                current = dev.Next;
            }

            if (resp.Devices.Count == 0)
                resp.Error = "Keine Netzwerkadapter gefunden (ggf. Administratorrechte erforderlich).";
        }
        catch (Exception ex)
        {
            resp.Error = $"Npcap-Geräteabfrage fehlgeschlagen: {ex.Message}";
        }
        finally
        {
            if (alldevs != IntPtr.Zero)
            {
                try { NativeNpcap.pcap_freealldevs(alldevs); } catch { }
            }
        }

        return resp;
    }

    private static string ExtractIpv4(IntPtr addressesPtr)
    {
        try
        {
            var addrPtr = addressesPtr;
            while (addrPtr != IntPtr.Zero)
            {
                var pcapAddr = Marshal.PtrToStructure<NativeNpcap.PcapAddr>(addrPtr);
                if (pcapAddr.Addr != IntPtr.Zero)
                {
                    var family = Marshal.ReadInt16(pcapAddr.Addr);
                    if (family == 2) // AF_INET
                    {
                        var bytes = new byte[4];
                        Marshal.Copy(IntPtr.Add(pcapAddr.Addr, 4), bytes, 0, 4);
                        return new IPAddress(bytes).ToString();
                    }
                }
                addrPtr = pcapAddr.Next;
            }
        }
        catch { }
        return "";
    }

    private static bool IsLoopbackDevice(NetworkDeviceDto dev) =>
        dev.Name.Contains("NPF_Loopback", StringComparison.OrdinalIgnoreCase) ||
        dev.Description.Contains("loopback", StringComparison.OrdinalIgnoreCase);

    private static bool IsEligibleForAutoDetect(NetworkDeviceDto dev)
    {
        if (IsLoopbackDevice(dev))
            return true;

        var hay = (dev.Name + " " + dev.Description).ToLowerInvariant();
        foreach (var bad in ExcludedAdapterKeywords)
        {
            if (hay.Contains(bad))
                return false;
        }
        return true;
    }

    // ==================== LIVE SIMULATOR ====================

    public CombatSnapshotDto StartSimulator(string? encounterName)
    {
        lock (_lifecycleLock)
        {
            StopActiveWorkerInternal();

            var name = string.IsNullOrWhiteSpace(encounterName)
                ? "Abyssal Forge: Ludra (10-Player Sanctuary)"
                : encounterName.Trim();

            var bossHp = name switch
            {
                var s when s.Contains("Ludra", StringComparison.OrdinalIgnoreCase) => 72_000_000L,
                var s when s.Contains("Nahma", StringComparison.OrdinalIgnoreCase) => 56_000_000L,
                var s when s.Contains("Submerged", StringComparison.OrdinalIgnoreCase) => 26_500_000L,
                var s when s.Contains("Kaira", StringComparison.OrdinalIgnoreCase) => 42_500_000L,
                _ => 42_500_000L
            };

            var cts = new CancellationTokenSource();

            lock (_stateLock)
            {
                _combatants.Clear();
                _targetBuckets.Clear();
                _recentEvents.Clear();
                _recentDamageNumbers.Clear();
                _recentSkillPopups.Clear();
                _actionBarCooldowns.Clear();
                _damageTakenRecap.Clear();
                _activeBuffs.Clear();
                _simLootPopups.Clear();
                _damageTakenTotal = 0;
                _firstDamageTakenUtc = DateTime.UtcNow;
                _simTickCounter = 0;
                _mode = "simulator";
                _active = true;
                _inCombat = true;
                _encounterName = name;
                _activeDevice = "Built-in Sanctuary Simulator";
                _lockedPort = 0;
                _lockedRemoteIp = "";
                _streamSynchronized = true;
                _activeBossEntityId = 990001;
                _currentTargetEntityId = 990001;
                _lastKilledBossEntityId = 0;
                _bossKilledHold = false;
                _bossKilledHoldUtc = DateTime.MinValue;
                _activeBossIsDummy = name.Contains("Dummy", StringComparison.OrdinalIgnoreCase) ||
                                     name.Contains("Punching Bag", StringComparison.OrdinalIgnoreCase) ||
                                     name.Contains("Training", StringComparison.OrdinalIgnoreCase);
                _startedUtc = DateTime.UtcNow;
                _firstHitUtc = DateTime.UtcNow;
                _lastHitUtc = DateTime.UtcNow;
                _lastCombatEventUtc = DateTime.UtcNow;
                _frozenDurationSeconds = 0;
                _bossMaxHp = bossHp;
                _bossCurrentHp = bossHp;
                _playerMaxHp = 74_200;
                _playerCurrentHp = 71_850;
                _playerShield = 8_400;
                _playerStaminaMax = 100.0;
                _playerStaminaCurrent = 92.0;
                _flightTimeMaxSeconds = 60.0;
                _flightTimeSeconds = 54.0;
                Interlocked.Exchange(ref _packetsCaptured, 0);
                _combatPacketsMatched = 0;
                _heartbeatsSeen = 0;
                _framesDecoded = 0;
                _lz4BundlesDecoded = 0;
                _statusMessage = $"Live-Simulation läuft: {name}";
                SeedSimulatedParty();
                SeedSimulatedTelemetryLocked();
                _workerCts = cts;
                _workerTask = Task.Run(() => RunSimulatorLoopAsync(cts.Token));
            }

            var initial = GetSnapshot();
            Broadcast(initial);
            return initial;
        }
    }

    public CombatSnapshotDto StopSimulator()
    {
        lock (_lifecycleLock)
        {
            bool wasSimulator;
            lock (_stateLock) { wasSimulator = _mode == "simulator"; }

            StopActiveWorkerInternal();
            CombatSnapshotDto snap;
            lock (_stateLock)
            {
                if (_inCombat)
                {
                    _lastHitUtc = DateTime.UtcNow;
                    _frozenDurationSeconds = Math.Max(1.0, (_lastHitUtc - _startedUtc).TotalSeconds);
                }
                _active = false;
                _inCombat = false;
                if (_mode == "simulator")
                {
                    _mode = "idle";
                    _streamSynchronized = false;
                    _statusMessage = "Simulator gestoppt.";
                }
                snap = BuildSnapshot();
            }

            // Immediately auto-resume live Npcap capture after stopping the Simulator so AION2.exe capture never stays dead!
            if (wasSimulator && IsNpcapAvailable && _store.GetSettings().AutoStartNpcap)
            {
                Interlocked.Exchange(ref _lastWatchdogFailureUtcTicks, 0L);
                var (_, _, resumedSnap) = StartCapture("auto", null);
                return resumedSnap;
            }

            Broadcast(snap);
            return snap;
        }
    }

    private async Task RunSimulatorLoopAsync(CancellationToken ct)
    {
        var rng = Random.Shared;
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                CombatSnapshotDto snapshot;
                bool bossDefeated = false;

                lock (_stateLock)
                {
                    if (!_active || _mode != "simulator")
                        break;

                    var nowStr = DateTime.Now.ToString("HH:mm:ss");
                    var nowUtc = DateTime.UtcNow;
                    long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _simTickCounter++;
                    _lastHitUtc = nowUtc;
                    _lastCombatEventUtc = nowUtc;
                    Interlocked.Add(ref _packetsCaptured, rng.Next(18, 42));
                    _combatPacketsMatched += rng.Next(6, 15);
                    _framesDecoded += rng.Next(12, 30);

                    foreach (var member in _combatants.Values)
                    {
                        var profile = SimProfiles.FirstOrDefault(p => p.Name == member.Name);
                        if (profile is null) continue;

                        var actions = rng.NextDouble() < 0.35 ? 2 : 1;
                        for (int a = 0; a < actions; a++)
                        {
                            var skill = profile.Skills[rng.Next(profile.Skills.Length)];
                            var isCrit = rng.NextDouble() < profile.CritChance;
                            var isDouble = !skill.IsHeal && rng.NextDouble() < 0.14;
                            var isMulti = !skill.IsHeal && rng.NextDouble() < 0.22;
                            var simSkillCode = skill.SkillCode > 0 ? skill.SkillCode : _catalog.GetSkillCodeByName(skill.Name);
                            var simIconUrl = simSkillCode > 0
                                ? _catalog.GetSkillIconUrl(simSkillCode)
                                : _catalog.GetSkillIconUrlByName(skill.Name);

                            if (skill.IsHeal)
                            {
                                var heal = (long)(skill.BasePower * (0.85 + rng.NextDouble() * 0.35) * (isCrit ? 1.55 : 1.0));
                                member.TotalHealing += heal;
                                _playerCurrentHp = Math.Min(_playerMaxHp, _playerCurrentHp + (long)(heal * 0.18));
                                if (rng.NextDouble() < 0.35)
                                {
                                    AddLogEventLocked(new CombatLogEventDto
                                    {
                                        Timestamp = nowStr,
                                        Source = member.Name,
                                        Target = "Party",
                                        SkillCode = simSkillCode,
                                        Skill = skill.Name,
                                        SkillIconUrl = simIconUrl,
                                        Amount = heal,
                                        Type = "heal",
                                        IsCrit = isCrit
                                    });
                                }
                            }
                            else
                            {
                                var dmg = (long)(skill.BasePower * (0.82 + rng.NextDouble() * 0.38) * (isCrit ? 1.75 : 1.0) * (isDouble ? 1.35 : 1.0));
                                long multiDmg = isMulti ? (long)(dmg * 0.24) : 0;
                                bool simBack = rng.NextDouble() < 0.42;
                                bool simFront = !simBack && rng.NextDouble() < (member.Role == "Tank" ? 0.62 : 0.20);
                                member.RecordDamage(
                                    simSkillCode,
                                    skill.Name,
                                    simIconUrl,
                                    dmg + multiDmg,
                                    isCrit,
                                    baseDamage: dmg,
                                    multihitDamage: multiDmg,
                                    multihitCount: isMulti ? 2 : 0,
                                    isBackAttack: simBack,
                                    isFrontAttack: simFront,
                                    isDoubleDamage: isDouble);
                                _bossCurrentHp = Math.Max(0, _bossCurrentHp - (dmg + multiDmg));

                                if (member.IsSelf)
                                {
                                    RecordDamageNumberLocked(simSkillCode, skill.Name, simIconUrl, dmg + multiDmg, isCrit, isDouble, isMulti, false, member.Name, _encounterName, nowMs);
                                    RecordActionBarCooldownLocked(simSkillCode, skill.Name, simIconUrl, EstimateSkillCooldownSeconds(simSkillCode, skill.Name), nowUtc);
                                    _recentSkillCasts.AddFirst(new RecentSkillCastDto
                                    {
                                        ActorId = 90001,
                                        ActorName = member.Name,
                                        IsSelf = true,
                                        TargetId = _activeBossEntityId,
                                        SkillCode = simSkillCode,
                                        SkillName = skill.Name,
                                        ClassName = member.ClassName,
                                        SkillIconUrl = simIconUrl,
                                        TimestampUtc = nowUtc.ToString("O")
                                    });
                                    while (_recentSkillCasts.Count > 24)
                                        _recentSkillCasts.RemoveLast();

                                    if (isCrit || isDouble)
                                    {
                                        RecordSkillPopupLocked(simSkillCode, skill.Name, simIconUrl, isDouble ? "DOUBLE" : "CRIT", dmg + multiDmg, isCrit, false, nowMs);
                                    }
                                    if (rng.NextDouble() < 0.12)
                                    {
                                        var theoCode = 30010001;
                                        var theoDmg = (long)rng.Next(8500, 19500);
                                        RecordSkillPopupLocked(theoCode, "Theostone: Aether Blaze", _catalog.GetSkillIconUrl(theoCode), "THEOSTONE", theoDmg, true, true, nowMs);
                                    }
                                }

                                if (member.IsSelf || isCrit || rng.NextDouble() < 0.25)
                                {
                                    AddLogEventLocked(new CombatLogEventDto
                                    {
                                        Timestamp = nowStr,
                                        Source = member.Name,
                                        Target = _encounterName,
                                        SkillCode = simSkillCode,
                                        Skill = skill.Name,
                                        SkillIconUrl = simIconUrl,
                                        Amount = dmg + multiDmg,
                                        Type = "damage",
                                        IsCrit = isCrit,
                                        IsBackAttack = simBack,
                                        IsFrontAttack = simFront,
                                        IsDoubleDamage = isDouble,
                                        MultihitCount = isMulti ? 2 : 0,
                                        AttackAngle = simBack ? "Back" : (simFront ? "Front" : "Normal")
                                    });
                                }
                            }
                        }
                    }

                    UpdateSimulatedTelemetryTickLocked(rng, nowUtc, nowStr);

                    if (_bossCurrentHp <= 0)
                    {
                        _bossCurrentHp = 0;
                        _frozenDurationSeconds = Math.Max(1.0, (DateTime.UtcNow - _startedUtc).TotalSeconds);
                        _lastKilledBossEntityId = _activeBossEntityId;
                        _bossKilledHold = true;
                        _bossKilledHoldUtc = DateTime.UtcNow;
                        _active = false;
                        _inCombat = false;
                        _mode = "idle";
                        _streamSynchronized = false;
                        _statusMessage = $"Encounter abgeschlossen: {_encounterName} besiegt!";
                        bossDefeated = true;
                    }

                    snapshot = BuildSnapshot();
                }

                Broadcast(snapshot);

                if (bossDefeated)
                {
                    ArchiveSnapshot(snapshot);
                    break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            CombatSnapshotDto errSnap;
            lock (_stateLock)
            {
                _active = false;
                _inCombat = false;
                if (_mode == "simulator")
                    _mode = "idle";
                _statusMessage = $"Simulator-Fehler: {ex.Message}";
                errSnap = BuildSnapshot();
            }
            Broadcast(errSnap);
        }
    }

    // ==================== REAL AION 2 NPCAP CAPTURE ====================

    private sealed class OpenAdapter : IDisposable
    {
        public NetworkDeviceDto Device { get; }
        public IntPtr Handle { get; private set; }
        public int DataLink { get; }
        public bool IsLoopback { get; }

        public OpenAdapter(NetworkDeviceDto device, IntPtr handle, int dataLink, bool isLoopback)
        {
            Device = device;
            Handle = handle;
            DataLink = dataLink;
            IsLoopback = isLoopback;
        }

        public void Dispose()
        {
            var h = Handle;
            Handle = IntPtr.Zero;
            if (h != IntPtr.Zero)
            {
                try { NativeNpcap.pcap_close(h); } catch { }
            }
        }
    }

    public (bool Started, string? Error, CombatSnapshotDto Snapshot) StartCapture(string? deviceName, string? filter)
    {
        lock (_lifecycleLock)
        {
            StopActiveWorkerInternal();

            if (!IsNpcapAvailable)
            {
                var err = "Npcap ist nicht installiert (C:\\Windows\\System32\\Npcap\\wpcap.dll fehlt). Bitte Npcap installieren.";
                CombatSnapshotDto snap;
                lock (_stateLock)
                {
                    _mode = "idle";
                    _active = false;
                    _inCombat = false;
                    _statusMessage = err;
                    snap = BuildSnapshot();
                }
                Broadcast(snap);
                return (false, err, snap);
            }

            var protocol = _store.GetProtocol();
            var effectiveFilter = string.IsNullOrWhiteSpace(filter)
                ? (string.IsNullOrWhiteSpace(protocol.CaptureFilter) ? "tcp" : protocol.CaptureFilter.Trim())
                : filter.Trim();

            var isAuto = string.IsNullOrWhiteSpace(deviceName) ||
                         deviceName.Equals("auto", StringComparison.OrdinalIgnoreCase);

            var devicesResp = GetDevices();
            if (devicesResp.Devices.Count == 0)
            {
                var err = devicesResp.Error ?? "Keine Npcap-Netzwerkadapter gefunden — bitte AetherLog als Administrator starten!";
                CombatSnapshotDto snap;
                lock (_stateLock)
                {
                    _mode = "idle";
                    _active = false;
                    _inCombat = false;
                    _statusMessage = err;
                    snap = BuildSnapshot();
                }
                Broadcast(snap);
                return (false, err, snap);
            }

            var liveEndpoints = GetAion2GameServerEndpoints();
            var activeLocalIps = liveEndpoints
                .Select(e => e.LocalIp)
                .Where(ip => !string.IsNullOrWhiteSpace(ip) && ip != "0.0.0.0")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var targetDevices = isAuto
                ? devicesResp.Devices
                    .Where(d => IsEligibleForAutoDetect(d) || (!string.IsNullOrWhiteSpace(d.IpAddress) && activeLocalIps.Contains(d.IpAddress)))
                    .OrderByDescending(d => !string.IsNullOrWhiteSpace(d.IpAddress) && activeLocalIps.Contains(d.IpAddress))
                    .ThenByDescending(IsLoopbackDevice)
                    .ToList()
                : devicesResp.Devices.Where(d => string.Equals(d.Name, deviceName, StringComparison.OrdinalIgnoreCase)).ToList();

            if (targetDevices.Count == 0)
                targetDevices = devicesResp.Devices.Take(4).ToList();

            var opened = new List<OpenAdapter>();
            string? lastErr = null;
            foreach (var dev in targetDevices)
            {
                var adapter = TryOpenAdapter(dev, effectiveFilter, out var err);
                if (adapter is not null)
                    opened.Add(adapter);
                else if (!string.IsNullOrWhiteSpace(err))
                    lastErr = err;
            }

            if (opened.Count == 0)
            {
                var err = $"Npcap konnte keinen Adapter öffnen ({lastErr ?? "Zugriff verweigert"}). Bitte AetherLog als Administrator neu starten!";
                CombatSnapshotDto snap;
                lock (_stateLock)
                {
                    _mode = "idle";
                    _active = false;
                    _inCombat = false;
                    _statusMessage = err;
                    snap = BuildSnapshot();
                }
                Broadcast(snap);
                return (false, err, snap);
            }

            var gameRunning = IsAion2ProcessRunning();
            var detectedGamePorts = liveEndpoints.Select(e => e.RemotePort).ToHashSet();

            var cts = new CancellationTokenSource();
            CombatSnapshotDto startedSnap;
            lock (_stateLock)
            {
                bool clearingSimulator = _mode == "simulator" || _activeDevice.Contains("Simulator", StringComparison.OrdinalIgnoreCase);
                _combatants.Clear();
                _targetBuckets.Clear();
                _recentEvents.Clear();
                _simLootPopups.Clear();
                _liveLootPopups.Clear();
                _recentLiveLootByItem.Clear();
                ResetLivePingTracker();
                if (clearingSimulator)
                {
                    _activeBuffs.Clear();
                    _recentSkillCasts.Clear();
                    _damageTakenRecap.Clear();
                    _recentDamageNumbers.Clear();
                    _recentSkillPopups.Clear();
                    _actionBarCooldowns.Clear();
                    _partyMembers.Clear();
                    _entityPlayers.Clear();
                    _knownPlayerEntities.Clear();
                    _entityClasses.Clear();
                    _entityCombatPower.Clear();
                    _entityHp.Clear();
                    _mobs.Clear();
                    _damageTakenTotal = 0;
                    _firstDamageTakenUtc = DateTime.MinValue;
                    _currentTargetEntityId = 0;
                    _playerShield = 0;
                    _hiddenCubeAlert = new HiddenCubeAlertDto();
                }
                _mode = "npcap";
                _active = true;
                _inCombat = false;
                _gameProcessDetected = gameRunning;
                _encounterName = gameRunning ? "Aion 2 Live" : "Warte auf Aion 2...";
                _activeDevice = isAuto
                    ? $"Auto-Detect ({opened.Count} Adapter)"
                    : opened[0].Device.Description;
                _lockedPort = 0;
                _lockedRemoteIp = "";
                _streamSynchronized = false;
                _activeBossEntityId = 0;
                _activeBossIsDummy = false;
                _lastKilledBossEntityId = 0;
                _bossKilledHold = false;
                _bossKilledHoldUtc = DateTime.MinValue;
                _startedUtc = DateTime.UtcNow;
                _firstHitUtc = DateTime.MinValue;
                _lastHitUtc = DateTime.MinValue;
                _lastCombatEventUtc = DateTime.MinValue;
                _frozenDurationSeconds = 0;
                _bossMaxHp = 0;
                _bossCurrentHp = 0;
                Interlocked.Exchange(ref _packetsCaptured, 0);
                _combatPacketsMatched = 0;
                _heartbeatsSeen = 0;
                _framesDecoded = 0;
                _lz4BundlesDecoded = 0;
                _statusMessage = detectedGamePorts.Count > 0
                    ? $"AION2.exe erkannt (Server-Port {string.Join(", ", detectedGamePorts)}) — synchronisiere Stream ({protocol.HeartbeatHex})..."
                    : $"Auto-Detect aktiv auf {opened.Count} Adaptern (inkl. Loopback/ExitLag) — warte auf Aion 2...";
                _workerCts = cts;
                _workerTask = Task.Run(() => RunMultiAdapterNpcapAsync(opened, protocol, isAuto, detectedGamePorts, cts.Token));
                startedSnap = BuildSnapshot();
            }

            Interlocked.Exchange(ref _lastWatchdogFailureUtcTicks, 0L);
            Broadcast(startedSnap);
            return (true, null, startedSnap);
        }
    }

    private static OpenAdapter? TryOpenAdapter(NetworkDeviceDto dev, string filter, out string? error)
    {
        error = null;
        try
        {
            var errbuf = new StringBuilder(256);
            IntPtr handle = IntPtr.Zero;

            // Prefer pcap_create + 64MB kernel buffer (prevents packet drops in heavy raids)
            try
            {
                handle = NativeNpcap.pcap_create(dev.Name, errbuf);
                if (handle != IntPtr.Zero)
                {
                    NativeNpcap.pcap_set_snaplen(handle, 65536);
                    NativeNpcap.pcap_set_promisc(handle, 1);
                    NativeNpcap.pcap_set_timeout(handle, 5);
                    NativeNpcap.pcap_set_buffer_size(handle, KernelBufferBytes);
                    int act = NativeNpcap.pcap_activate(handle);
                    if (act < 0)
                    {
                        NativeNpcap.pcap_close(handle);
                        handle = IntPtr.Zero;
                    }
                }
            }
            catch
            {
                if (handle != IntPtr.Zero) { try { NativeNpcap.pcap_close(handle); } catch { } }
                handle = IntPtr.Zero;
            }

            if (handle == IntPtr.Zero)
            {
                errbuf.Clear();
                handle = NativeNpcap.pcap_open_live(dev.Name, 65536, 1, 5, errbuf);
            }

            if (handle == IntPtr.Zero)
            {
                error = errbuf.ToString();
                return null;
            }

            if (!string.IsNullOrWhiteSpace(filter))
            {
                var prog = new NativeNpcap.BpfProgram();
                if (NativeNpcap.pcap_compile(handle, ref prog, filter, 1, 0xFFFFFF00) == 0)
                {
                    NativeNpcap.pcap_setfilter(handle, ref prog);
                    NativeNpcap.pcap_freecode(ref prog);
                }
            }

            var dlt = NativeNpcap.pcap_datalink(handle);
            return new OpenAdapter(dev, handle, dlt, IsLoopbackDevice(dev));
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    public CombatSnapshotDto StopCapture()
    {
        lock (_lifecycleLock)
        {
            StopActiveWorkerInternal();
            CombatSnapshotDto snap;
            lock (_stateLock)
            {
                if (_inCombat)
                {
                    _frozenDurationSeconds = _firstHitUtc != DateTime.MinValue && _lastHitUtc != DateTime.MinValue
                        ? Math.Max(1.0, (_lastHitUtc - _firstHitUtc).TotalSeconds)
                        : Math.Max(1.0, (DateTime.UtcNow - _startedUtc).TotalSeconds);
                }
                _active = false;
                _inCombat = false;
                if (_mode == "npcap")
                    _statusMessage = "Npcap-Capture gestoppt.";
                else if (_mode == "simulator")
                {
                    _mode = "idle";
                    _streamSynchronized = false;
                    _statusMessage = "Simulator gestoppt.";
                }
                snap = BuildSnapshot();
            }
            Broadcast(snap);
            return snap;
        }
    }

    private async Task RunMultiAdapterNpcapAsync(
        List<OpenAdapter> adapters,
        ProtocolConfig protocol,
        bool isAutoDetect,
        HashSet<int> initialGamePorts,
        CancellationToken ct)
    {
        var heartbeatBytes = Aion2PacketEngine.ParseHexBytes(protocol.HeartbeatHex, new byte[] { 0x0E, 0x00, 0x36 });
        var configuredPorts = (protocol.GamePorts ?? new List<int>()).ToHashSet();
        var engine = new Aion2PacketEngine(_catalog, protocol, this);
        engine.SetKnownSelfContext(_knownSelfName, _knownLegionName);
        Volatile.Write(ref _activeEngine, engine);
        var flowReassemblers = new Dictionary<string, TcpFlowReassembler>();

        var detectionLock = new object();
        var heartbeatCounts = new Dictionary<(string AdapterName, int SrcPort, uint SrcIp, bool IsLoopback), int>();
        var knownGamePorts = new HashSet<int>(initialGamePorts);
        var initialEndpoints = GetAion2GameServerEndpoints();
        var knownGameRemoteIps = new HashSet<uint>(initialEndpoints.Select(e => e.RemoteIpBigEndian));
        var localIpsBigEndian = CollectLocalNonLoopbackIpv4BigEndian(adapters, initialEndpoints);
        DateTime? graceStartUtc = null;
        string? lockedAdapterName = isAutoDetect ? null : adapters[0].Device.Name;
        int lockedSrcPort = 0;
        uint lockedRemoteIp = 0;
        bool lockedIsLoopback = false;
        DateTime lastLockedFlowPacketUtc = DateTime.MinValue;
        bool lockedFlowClosed = false;
        string? activeS2cFlowKey = null;

        bool autoDetectPort = isAutoDetect || protocol.AutoDetectGamePort;

        using var broadcastTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        var broadcastTask = Task.Run(async () =>
        {
            int tickCount = 0;
            try
            {
                while (await broadcastTimer.WaitForNextTickAsync(ct))
                {
                    try
                    {
                        tickCount++;

                        // Refresh AION2.exe process & port hints every 2 seconds when unlocked OR every 3s when flow went silent (zone/Abyss/Arena handoff!)
                        bool isUnlocked;
                        lock (detectionLock) { isUnlocked = lockedSrcPort == 0; }
                        if ((isUnlocked && tickCount % 4 == 0) || tickCount % 6 == 0)
                        {
                            bool running = IsAion2ProcessRunning();
                            List<GameServerEndpointInfo>? freshEndpoints = null;
                            bool needPorts;
                            lock (detectionLock)
                            {
                                bool flowStale = lockedSrcPort > 0 &&
                                                 (lockedFlowClosed ||
                                                  (lastLockedFlowPacketUtc != DateTime.MinValue &&
                                                   (DateTime.UtcNow - lastLockedFlowPacketUtc).TotalSeconds >= 3.0));
                                needPorts = lockedSrcPort == 0 || lockedSrcPort == 13700 || flowStale || !engine.IsSynchronized;
                            }
                            if (running && needPorts)
                                freshEndpoints = GetAion2GameServerEndpoints();

                            lock (detectionLock)
                            {
                                if (freshEndpoints is { Count: > 0 })
                                {
                                    foreach (var ep in freshEndpoints)
                                    {
                                        knownGamePorts.Add(ep.RemotePort);
                                        knownGameRemoteIps.Add(ep.RemoteIpBigEndian);
                                        AddNonLoopbackIpv4String(localIpsBigEndian, ep.LocalIp);
                                    }
                                }
                            }
                            lock (_stateLock) { _gameProcessDetected = running; }
                        }

                        // QuestLog-style auto-end & archive after CombatIdleResetSeconds of inactivity
                        CombatSnapshotDto? toArchive = null;
                        var idleSeconds = Math.Clamp(_store.GetSettings().CombatIdleResetSeconds, 5, 120);
                        lock (_stateLock)
                        {
                            _heartbeatsSeen = engine.HeartbeatsSeen;
                            _framesDecoded = engine.FramesDecoded;
                            _lz4BundlesDecoded = engine.Lz4BundlesDecoded;
                            bool engineSynced = engine.IsSynchronized;
                            if (engineSynced && !_streamSynchronized)
                            {
                                _streamSynchronized = true;
                                if (!_inCombat)
                                {
                                    var isEn = string.Equals(_store.GetSettings().Language, "en", StringComparison.OrdinalIgnoreCase);
                                    _statusMessage = isEn
                                        ? $"Live synced with Aion 2 (Port {_lockedPort}) — ready for combat!"
                                        : $"Live synchronisiert mit Aion 2 (Port {_lockedPort}) — bereit für Kampf!";
                                }
                            }
                            else if (!engineSynced && _streamSynchronized)
                            {
                                _streamSynchronized = false;
                            }

                            if (_inCombat && _lastCombatEventUtc != DateTime.MinValue &&
                                (DateTime.UtcNow - _lastCombatEventUtc).TotalSeconds >= idleSeconds)
                            {
                                _frozenDurationSeconds = _firstHitUtc != DateTime.MinValue && _lastHitUtc != DateTime.MinValue
                                    ? Math.Max(1.0, (_lastHitUtc - _firstHitUtc).TotalSeconds)
                                    : Math.Max(1.0, (_lastCombatEventUtc - _startedUtc).TotalSeconds);
                                _inCombat = false;
                                var snap = BuildSnapshot();
                                if (snap.DurationSeconds >= 2.0 && snap.PartyTotalDamage > 0)
                                {
                                    toArchive = snap;
                                    var isEn = string.Equals(_store.GetSettings().Language, "en", StringComparison.OrdinalIgnoreCase);
                                    _statusMessage = isEn
                                        ? $"Combat ended & saved ({snap.EncounterName}, {snap.DurationSeconds:0.0}s) — ready for next pull."
                                        : $"Kampf beendet & gespeichert ({snap.EncounterName}, {snap.DurationSeconds:0.0}s) — bereit für nächsten Pull.";
                                }
                            }
                        }

                        if (toArchive is not null)
                            ArchiveSnapshot(toArchive);

                        Broadcast(GetSnapshot());
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch
                    {
                        // Keep broadcast & idle-reset loop alive across transient errors
                    }
                }
            }
            catch (OperationCanceledException) { }
        }, CancellationToken.None);

        var adapterTasks = adapters.Select(adapter => Task.Run(() =>
        {
            var devName = adapter.Device.Name;
            int consecutiveErrors = 0;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    string? winner;
                    lock (detectionLock) { winner = lockedAdapterName; }
                    if (winner is not null && !string.Equals(winner, devName, StringComparison.OrdinalIgnoreCase))
                        break;

                    int rc;
                    IntPtr headerPtr;
                    IntPtr dataPtr;
                    try
                    {
                        rc = NativeNpcap.pcap_next_ex(adapter.Handle, out headerPtr, out dataPtr);
                    }
                    catch
                    {
                        break;
                    }

                    if (rc == -2) break; // EOF
                    if (rc < 0)
                    {
                        consecutiveErrors++;
                        if (consecutiveErrors >= 3) break;
                        Thread.Sleep(50);
                        continue;
                    }
                    consecutiveErrors = 0;
                    if (rc != 1 || headerPtr == IntPtr.Zero || dataPtr == IntPtr.Zero) continue;

                    var hdr = Marshal.PtrToStructure<NativeNpcap.PcapPktHdr>(headerPtr);
                    int capLen = (int)Math.Min(hdr.CapLen, 262_144);
                    if (capLen < 24) continue;

                    var rawPacket = new byte[capLen];
                    Marshal.Copy(dataPtr, rawPacket, 0, capLen);

                    Interlocked.Increment(ref _packetsCaptured);

                    if (!TryExtractTcpSegment(
                            rawPacket,
                            adapter.DataLink,
                            out uint srcIp,
                            out uint dstIp,
                            out int srcPort,
                            out int dstPort,
                            out uint seqNum,
                            out byte tcpFlags,
                            out int payloadOffset,
                            out int payloadLen))
                    {
                        continue;
                    }

                    bool isResetOrSyn = (tcpFlags & 0x06) != 0; // SYN (0x02) or RST (0x04)
                    bool isFinOrRst = (tcpFlags & 0x05) != 0;   // FIN (0x01) or RST (0x04)
                    var tcpPayload = payloadLen > 0
                        ? rawPacket.AsSpan(payloadOffset, payloadLen)
                        : ReadOnlySpan<byte>.Empty;

                    bool feedToEngine = false;
                    bool broadcastNow = false;
                    string flowKey = $"{srcIp}:{srcPort}->{dstIp}:{dstPort}";

                    lock (detectionLock)
                    {
                        bool isC2s = IsClientToServerPacket(
                            srcIp,
                            dstIp,
                            srcPort,
                            dstPort,
                            adapter.IsLoopback,
                            knownGamePorts,
                            configuredPorts,
                            localIpsBigEndian);

                        if (lockedSrcPort == 0 && autoDetectPort && payloadLen > 0 && srcPort != dstPort && !isC2s)
                        {
                            // Priority 1: Direct AION2.exe S2C game world socket match (remote game server -> local port).
                            // IMPORTANT: Never lock onto C2S packets OR Aion 2's lobby/chat port (13700)!
                            // Lock immediately on true world ports (13328/13329/13330/23328) once any S2C packet arrives
                            // (with 0.5s grace for ExitLag loopback so loopback still wins over physical NIC).
                            bool isTrueWorldPort = srcPort is 13328 or 13329 or 13330 or 23328;
                            bool matchesKnownGameServer =
                                knownGamePorts.Contains(srcPort) &&
                                !knownGamePorts.Contains(dstPort) &&
                                (adapter.IsLoopback || knownGameRemoteIps.Count == 0 || knownGameRemoteIps.Contains(srcIp));

                            int hbHits = Aion2PacketEngine.CountHeartbeatOccurrences(tcpPayload, heartbeatBytes);
                            if ((matchesKnownGameServer && isTrueWorldPort) ||
                                (matchesKnownGameServer && srcPort != 13700 && hbHits > 0) ||
                                (adapter.IsLoopback && isTrueWorldPort))
                            {
                                var key = (devName, srcPort, srcIp, adapter.IsLoopback);
                                heartbeatCounts.TryGetValue(key, out int prev);
                                // Real heartbeat hits get strong weight (+10) so world sockets always beat idle/chat sockets
                                heartbeatCounts[key] = prev + (hbHits > 0 ? hbHits * 10 : 5);
                                PruneHeartbeatCountsLocked(heartbeatCounts);

                                if (graceStartUtc is null)
                                    graceStartUtc = DateTime.UtcNow;

                                // Lock immediately on ExitLag loopback or after 0.5s loopback grace window on physical NIC
                                if (adapter.IsLoopback || (DateTime.UtcNow - graceStartUtc.Value).TotalSeconds >= 0.5)
                                {
                                    var best = heartbeatCounts
                                        .OrderByDescending(kv => kv.Key.SrcPort is 13328 or 13329 or 13330 or 23328)
                                        .ThenByDescending(kv => kv.Key.IsLoopback)
                                        .ThenByDescending(kv => kv.Value)
                                        .First();
                                    lockedAdapterName = best.Key.AdapterName;
                                    lockedSrcPort = best.Key.SrcPort;
                                    lockedRemoteIp = best.Key.SrcIp;
                                    lockedIsLoopback = best.Key.IsLoopback;
                                    lastLockedFlowPacketUtc = DateTime.UtcNow;
                                    lockedFlowClosed = false;
                                    heartbeatCounts.Clear();
                                    var winningDev = adapters.FirstOrDefault(a =>
                                        string.Equals(a.Device.Name, lockedAdapterName, StringComparison.OrdinalIgnoreCase))?.Device
                                        ?? adapter.Device;
                                    var ipStr = FormatIpv4BigEndian(lockedRemoteIp);

                                    lock (_stateLock)
                                    {
                                        _lockedPort = lockedSrcPort;
                                        _lockedRemoteIp = ipStr;
                                        _activeDevice = winningDev.Description;
                                        if (string.IsNullOrWhiteSpace(_encounterName) ||
                                            _encounterName.StartsWith("Warte auf", StringComparison.OrdinalIgnoreCase) ||
                                            _encounterName.StartsWith("Aion 2", StringComparison.OrdinalIgnoreCase))
                                        {
                                            _encounterName = "Aion 2 Live";
                                        }
                                        _statusMessage = $"Verbunden mit Aion 2 auf {winningDev.Description} ({ipStr}:{lockedSrcPort}) — warte auf Stream-Sync...";
                                    }
                                    broadcastNow = true;
                                }
                            }
                            else if (hbHits > 0 && srcPort != 13700)
                            {
                                // Priority 2: Pure S2C heartbeat signature scan across all adapters (covers ExitLag/VPN/custom ports)
                                // Strictly S2C-only because isC2s packets are already excluded above!
                                var key = (devName, srcPort, srcIp, adapter.IsLoopback);
                                heartbeatCounts.TryGetValue(key, out int prev);
                                int next = prev + hbHits;
                                heartbeatCounts[key] = next;
                                PruneHeartbeatCountsLocked(heartbeatCounts);

                                if (next >= 2 && graceStartUtc is null)
                                    graceStartUtc = DateTime.UtcNow;

                                if (graceStartUtc.HasValue && (DateTime.UtcNow - graceStartUtc.Value).TotalSeconds >= 1.5)
                                {
                                    var best = heartbeatCounts
                                        .Where(kv => kv.Value >= 2)
                                        .OrderByDescending(kv => kv.Key.SrcPort is 13328 or 13329 or 13330 or 23328)
                                        .ThenByDescending(kv => kv.Key.IsLoopback)
                                        .ThenByDescending(kv => kv.Value)
                                        .FirstOrDefault();

                                    if (best.Value >= 2)
                                    {
                                        lockedAdapterName = best.Key.AdapterName;
                                        lockedSrcPort = best.Key.SrcPort;
                                        lockedRemoteIp = best.Key.SrcIp;
                                        lockedIsLoopback = best.Key.IsLoopback;
                                        lastLockedFlowPacketUtc = DateTime.UtcNow;
                                        lockedFlowClosed = false;
                                        heartbeatCounts.Clear();
                                        var winningDev = adapters.FirstOrDefault(a =>
                                            string.Equals(a.Device.Name, lockedAdapterName, StringComparison.OrdinalIgnoreCase))?.Device
                                            ?? adapter.Device;
                                        var ipStr = FormatIpv4BigEndian(lockedRemoteIp);

                                        lock (_stateLock)
                                        {
                                            _lockedPort = lockedSrcPort;
                                            _lockedRemoteIp = ipStr;
                                            _activeDevice = winningDev.Description;
                                            if (string.IsNullOrWhiteSpace(_encounterName) ||
                                                _encounterName.StartsWith("Warte auf", StringComparison.OrdinalIgnoreCase) ||
                                                _encounterName.StartsWith("Aion 2", StringComparison.OrdinalIgnoreCase))
                                            {
                                                _encounterName = "Aion 2 Live";
                                            }
                                            _statusMessage = $"Verbunden mit Aion 2 auf {winningDev.Description} ({ipStr}:{lockedSrcPort}) — warte auf Stream-Sync...";
                                        }
                                        broadcastNow = true;
                                    }
                                }
                            }
                        }
                        else if (lockedSrcPort == 0 && !autoDetectPort && payloadLen > 0 && srcPort != dstPort && !isC2s)
                        {
                            if (configuredPorts.Count == 0 || (configuredPorts.Contains(srcPort) && !configuredPorts.Contains(dstPort)))
                            {
                                lockedSrcPort = srcPort;
                                lockedRemoteIp = srcIp;
                                lockedIsLoopback = adapter.IsLoopback;
                                lastLockedFlowPacketUtc = DateTime.UtcNow;
                                lockedFlowClosed = false;
                                lock (_stateLock)
                                {
                                    _lockedPort = lockedSrcPort;
                                    _lockedRemoteIp = FormatIpv4BigEndian(lockedRemoteIp);
                                }
                                broadcastNow = true;
                            }
                        }
                        else if (lockedSrcPort > 0 &&
                                 autoDetectPort &&
                                 payloadLen > 0 &&
                                 srcPort != dstPort &&
                                 !isC2s &&
                                 (lockedAdapterName is null || string.Equals(lockedAdapterName, devName, StringComparison.OrdinalIgnoreCase)) &&
                                 (srcPort != lockedSrcPort || (!lockedIsLoopback && lockedRemoteIp != 0 && srcIp != lockedRemoteIp)))
                        {
                            // Zone / Lobby->World / Abyss / Arena / Cross-Server Instance Handoff Detection (STRICTLY S2C-ONLY!):
                            // Switch immediately if:
                            //   (a) currently locked on lobby port 13700 and a true world port (13328/13329/13330/23328) appears, OR
                            //   (b) the currently locked flow is still unsynchronized and a real world/heartbeat S2C flow appears, OR
                            //   (c) the old flow closed or went silent >= 3s and a new Aion 2 S2C game server flow starts sending packets/heartbeats.
                            bool oldFlowSilent = lockedFlowClosed ||
                                                 (lastLockedFlowPacketUtc != DateTime.MinValue &&
                                                  (DateTime.UtcNow - lastLockedFlowPacketUtc).TotalSeconds >= 3.0);
                            bool currentUnsynced = !engine.IsSynchronized;
                            bool lockedIsLobbyPort = lockedSrcPort == 13700;
                            int newHbHits = Aion2PacketEngine.CountHeartbeatOccurrences(tcpPayload, heartbeatBytes);
                            bool isTrueWorldPort = srcPort is 13328 or 13329 or 13330 or 23328;
                            bool isConfiguredWorldPort = isTrueWorldPort || (configuredPorts.Contains(srcPort) && srcPort != 13700);

                            if (oldFlowSilent ||
                                (lockedIsLobbyPort && isTrueWorldPort) ||
                                (currentUnsynced && srcPort != 13700 && (newHbHits > 0 || (isConfiguredWorldPort && (adapter.IsLoopback || knownGamePorts.Contains(srcPort))))))
                            {
                                bool isNewGameServerFlow =
                                    (newHbHits > 0 && srcPort != 13700) ||
                                    (adapter.IsLoopback && isConfiguredWorldPort) ||
                                    ((srcPort == lockedSrcPort || knownGamePorts.Contains(srcPort) || isConfiguredWorldPort) &&
                                     srcPort != 13700 &&
                                     !knownGamePorts.Contains(dstPort) &&
                                     (knownGameRemoteIps.Count == 0 || knownGameRemoteIps.Contains(srcIp)));
                                if (isNewGameServerFlow)
                                {
                                    lockedSrcPort = srcPort;
                                    lockedRemoteIp = srcIp;
                                    lockedIsLoopback = adapter.IsLoopback;
                                    lastLockedFlowPacketUtc = DateTime.UtcNow;
                                    lockedFlowClosed = false;
                                    var ipStr = FormatIpv4BigEndian(lockedRemoteIp);
                                    lock (_stateLock)
                                    {
                                        _lockedPort = lockedSrcPort;
                                        _lockedRemoteIp = ipStr;
                                        _streamSynchronized = false;
                                        _statusMessage = $"Server-Wechsel erkannt ({ipStr}:{lockedSrcPort}) — re-synchronisiere Stream...";
                                    }
                                    ResetLivePingTracker();
                                    broadcastNow = true;
                                }
                            }
                        }

                        // STRICT S2C-ONLY TCP FLOW FILTER:
                        // Never feed C2S packets (dstPort == lockedSrcPort) or foreign remote IPs into TcpFlowReassembler!
                        if (lockedSrcPort > 0 &&
                            srcPort == lockedSrcPort &&
                            dstPort != lockedSrcPort &&
                            (lockedAdapterName is null || string.Equals(lockedAdapterName, devName, StringComparison.OrdinalIgnoreCase)) &&
                            (lockedIsLoopback || lockedRemoteIp == 0 || srcIp == lockedRemoteIp))
                        {
                            feedToEngine = true;
                            lastLockedFlowPacketUtc = DateTime.UtcNow;
                            if (isFinOrRst)
                                lockedFlowClosed = true;
                        }
                        else if (lockedSrcPort > 0 &&
                                 dstPort == lockedSrcPort &&
                                 srcPort != lockedSrcPort &&
                                 payloadLen > 0 &&
                                 (lockedAdapterName is null || string.Equals(lockedAdapterName, devName, StringComparison.OrdinalIgnoreCase)) &&
                                 (lockedIsLoopback || lockedRemoteIp == 0 || dstIp == lockedRemoteIp))
                        {
                            // Live In-Game Ping Tracker: observe C2S ping request packets (12..13 byte frame sent every ~10s)
                            RecordClientPingRequest(tcpPayload, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                        }
                    }

                    if (broadcastNow)
                    {
                        Broadcast(GetSnapshot());
                        TriggerImmediateDirectPingProbe();
                    }

                    if (feedToEngine)
                    {
                        lock (engine)
                        {
                            // Prevent interleaving two separate TCP connections into one S2C packet stream
                            if (activeS2cFlowKey is not null &&
                                !string.Equals(activeS2cFlowKey, flowKey, StringComparison.Ordinal))
                            {
                                if (isResetOrSyn || payloadLen > 0)
                                {
                                    flowReassemblers.Clear();
                                    engine.ResetStream();
                                    ResetLivePingTracker();
                                    activeS2cFlowKey = flowKey;
                                }
                            }
                            else if (activeS2cFlowKey is null)
                            {
                                activeS2cFlowKey = flowKey;
                            }

                            if (!flowReassemblers.TryGetValue(flowKey, out var reassembler))
                            {
                                reassembler = new TcpFlowReassembler();
                                flowReassemblers[flowKey] = reassembler;
                            }

                            if (isResetOrSyn)
                            {
                                reassembler.Reset();
                                engine.ResetStream();
                            }

                            if (payloadLen > 0)
                            {
                                reassembler.FeedSegment(
                                    seqNum,
                                    tcpPayload,
                                    inOrder => engine.FeedTcpPayload(inOrder),
                                    onGapDetected: () => engine.OnStreamGap());
                            }
                        }
                    }
                }
            }
            finally
            {
                adapter.Dispose();
            }
        }, CancellationToken.None)).ToArray();

        try
        {
            await Task.WhenAll(adapterTasks);
        }
        finally
        {
            Interlocked.CompareExchange(ref _activeEngine, null, engine);
            foreach (var a in adapters) a.Dispose();
            try { await broadcastTask; } catch { }

            if (!ct.IsCancellationRequested)
            {
                CombatSnapshotDto? disconnectedSnap = null;
                lock (_stateLock)
                {
                    if (_active && _mode == "npcap")
                    {
                        _active = false;
                        _inCombat = false;
                        _streamSynchronized = false;
                        _statusMessage = "Npcap-Capture unterbrochen (Netzwerkadapter getrennt).";
                        disconnectedSnap = BuildSnapshot();
                    }
                }
                if (disconnectedSnap is not null)
                    Broadcast(disconnectedSnap);
            }
        }
    }

    private static bool TryExtractTcpSegment(
        byte[] packet,
        int dataLink,
        out uint srcIp,
        out uint dstIp,
        out int srcPort,
        out int dstPort,
        out uint seqNum,
        out byte tcpFlags,
        out int payloadOffset,
        out int payloadLen)
    {
        srcIp = 0;
        dstIp = 0;
        srcPort = 0;
        dstPort = 0;
        seqNum = 0;
        tcpFlags = 0;
        payloadOffset = 0;
        payloadLen = 0;

        int ipOffset;
        if (dataLink == 0 || dataLink == 108) // DLT_NULL (Npcap Loopback) / DLT_LOOP
        {
            if (packet.Length < 4 + 20) return false;
            int family = dataLink == 108
                ? (packet[0] << 24) | (packet[1] << 16) | (packet[2] << 8) | packet[3]
                : packet[0] | (packet[1] << 8) | (packet[2] << 16) | (packet[3] << 24);
            if (family != 2) return false; // AF_INET
            ipOffset = 4;
        }
        else if (dataLink == 101 || dataLink == 12) // DLT_RAW
        {
            ipOffset = 0;
        }
        else // DLT_EN10MB (Ethernet)
        {
            if (packet.Length < 14 + 20) return false;
            ushort etherType = (ushort)((packet[12] << 8) | packet[13]);
            ipOffset = 14;
            if (etherType == 0x8100 && packet.Length >= 18 + 20)
            {
                etherType = (ushort)((packet[16] << 8) | packet[17]);
                ipOffset = 18;
            }
            if (etherType != 0x0800) return false;
        }

        if (ipOffset + 20 > packet.Length) return false;
        if ((packet[ipOffset] >> 4) != 4) return false; // IPv4

        int ipHeaderLen = (packet[ipOffset] & 0x0F) * 4;
        if (ipHeaderLen < 20 || ipOffset + ipHeaderLen + 20 > packet.Length) return false;
        if (packet[ipOffset + 9] != 6) return false; // TCP

        srcIp = BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(ipOffset + 12, 4));
        dstIp = BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(ipOffset + 16, 4));

        int ipTotalLen = (packet[ipOffset + 2] << 8) | packet[ipOffset + 3];
        // Handle NIC RSC/LSO offloaded packets where ipTotalLen is 0 (use full captured length),
        // while still stripping trailing Ethernet frame padding when ipTotalLen > 0.
        int ipEnd = ipTotalLen == 0 ? packet.Length : Math.Min(packet.Length, ipOffset + ipTotalLen);

        int tcpStart = ipOffset + ipHeaderLen;
        if (tcpStart + 20 > ipEnd) return false;

        srcPort = (packet[tcpStart] << 8) | packet[tcpStart + 1];
        dstPort = (packet[tcpStart + 2] << 8) | packet[tcpStart + 3];
        seqNum = BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(tcpStart + 4, 4));
        int tcpHeaderLen = ((packet[tcpStart + 12] >> 4) & 0x0F) * 4;
        tcpFlags = packet[tcpStart + 13];
        if (tcpHeaderLen < 20 || tcpStart + tcpHeaderLen > ipEnd) return false;

        payloadOffset = tcpStart + tcpHeaderLen;
        payloadLen = ipEnd - payloadOffset;
        return payloadLen > 0 || (tcpFlags & 0x07) != 0; // Include FIN (0x01), SYN (0x02), RST (0x04) for instant handoff
    }

    private static void PruneHeartbeatCountsLocked(
        Dictionary<(string AdapterName, int SrcPort, uint SrcIp, bool IsLoopback), int> heartbeatCounts)
    {
        if (heartbeatCounts.Count <= 256)
            return;

        var weak = heartbeatCounts.Where(kv => kv.Value <= 1).Select(kv => kv.Key).ToList();
        foreach (var k in weak)
            heartbeatCounts.Remove(k);

        if (heartbeatCounts.Count > 512)
            heartbeatCounts.Clear();
    }

    private static HashSet<uint> CollectLocalNonLoopbackIpv4BigEndian(
        List<OpenAdapter> adapters,
        IEnumerable<GameServerEndpointInfo>? liveEndpoints = null)
    {
        var localIps = new HashSet<uint>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(ua.Address))
                        {
                            var bytes = ua.Address.GetAddressBytes();
                            if (bytes.Length == 4)
                            {
                                uint ipBe = BinaryPrimitives.ReadUInt32BigEndian(bytes);
                                if (ipBe != 0) localIps.Add(ipBe);
                            }
                        }
                    }
                }
                catch { }
            }
        }
        catch { }

        foreach (var adapter in adapters)
        {
            if (adapter.IsLoopback) continue;
            AddNonLoopbackIpv4String(localIps, adapter.Device.IpAddress);
        }

        if (liveEndpoints is not null)
        {
            foreach (var ep in liveEndpoints)
                AddNonLoopbackIpv4String(localIps, ep.LocalIp);
        }

        return localIps;
    }

    private static void AddNonLoopbackIpv4String(HashSet<uint> target, string? ipStr)
    {
        if (string.IsNullOrWhiteSpace(ipStr)) return;
        if (IPAddress.TryParse(ipStr.Trim(), out var addr) &&
            addr.AddressFamily == AddressFamily.InterNetwork &&
            !IPAddress.IsLoopback(addr))
        {
            var bytes = addr.GetAddressBytes();
            if (bytes.Length == 4)
            {
                uint ipBe = BinaryPrimitives.ReadUInt32BigEndian(bytes);
                if (ipBe != 0) target.Add(ipBe);
            }
        }
    }

    private static bool IsClientToServerPacket(
        uint srcIp,
        uint dstIp,
        int srcPort,
        int dstPort,
        bool isLoopback,
        HashSet<int> knownGamePorts,
        HashSet<int> configuredPorts,
        HashSet<uint> localIps)
    {
        if (knownGamePorts.Contains(dstPort) ||
            configuredPorts.Contains(dstPort) ||
            dstPort is 13328 or 13329 or 13330 or 23328 or 13700)
        {
            return true;
        }

        if (!isLoopback && localIps.Contains(srcIp) && !localIps.Contains(dstIp))
        {
            return true;
        }

        if (srcPort >= 32768 && dstPort < 32768 && !knownGamePorts.Contains(srcPort))
        {
            return true;
        }

        return false;
    }

    private static string FormatIpv4BigEndian(uint ipBigEndian)
    {
        if (ipBigEndian == 0) return "";
        return $"{(ipBigEndian >> 24) & 0xFF}.{(ipBigEndian >> 16) & 0xFF}.{(ipBigEndian >> 8) & 0xFF}.{ipBigEndian & 0xFF}";
    }

    // ==================== IAion2CombatSink IMPLEMENTATION ====================

    public void OnPacketMatched()
    {
        lock (_stateLock)
        {
            _combatPacketsMatched++;
        }
    }

    public void OnIncomingDamage(Aion2DamageEvent ev)
    {
        Aion2PvpCombatSignal? pvpSignal = null;
        Aion2DamageEvent enriched = ev;

        lock (_stateLock)
        {
            if (ev.Amount <= 0 || ev.IsHeal)
                return;

            var nowUtc = DateTime.UtcNow;
            string? resolvedClass = !string.IsNullOrWhiteSpace(ev.ClassName)
                ? ev.ClassName
                : _catalog.GetClassBySkillCode(ev.SkillCode);

            if (string.IsNullOrWhiteSpace(resolvedClass) && _entityClasses.TryGetValue(ev.ActorId, out var knownCls))
                resolvedClass = knownCls;

            bool actorIsKnownPlayer = !_mobs.ContainsKey(ev.ActorId) &&
                                      (_knownPlayerEntities.Contains(ev.ActorId) ||
                                       _entityPlayers.ContainsKey(ev.ActorId) ||
                                       !string.IsNullOrWhiteSpace(resolvedClass));

            if (actorIsKnownPlayer)
            {
                RegisterKnownPlayerLocked(ev.ActorId, resolvedClass);
                if (string.IsNullOrWhiteSpace(ev.ClassName) && !string.IsNullOrWhiteSpace(resolvedClass))
                    enriched = ev with { ClassName = resolvedClass };
            }

            string sourceName = _mobs.TryGetValue(ev.ActorId, out var mob)
                ? mob.Name
                : _entityPlayers.TryGetValue(ev.ActorId, out var player)
                    ? player.Name
                    : !string.IsNullOrWhiteSpace(resolvedClass)
                        ? $"{resolvedClass} #{ev.ActorId % 10000}"
                        : $"Enemy #{ev.ActorId % 10000}";

            bool isSelfTarget = _selfEntityId != 0 && ev.TargetId == _selfEntityId;
            string targetName = (isSelfTarget && !string.IsNullOrWhiteSpace(_detectedSelfName))
                ? _detectedSelfName
                : _entityPlayers.TryGetValue(ev.TargetId, out var tp)
                    ? tp.Name
                    : $"Player #{ev.TargetId % 10000}";

            if (isSelfTarget || _selfEntityId == 0)
            {
                _damageTakenTotal += ev.Amount;
                if (_firstDamageTakenUtc == DateTime.MinValue)
                    _firstDamageTakenUtc = nowUtc;
                if (isSelfTarget && _playerCurrentHp > 0)
                    _playerCurrentHp = Math.Max(0, _playerCurrentHp - ev.Amount);
            }

            _damageTakenRecap.AddFirst(new DamageTakenEntryDto
            {
                TimestampUtc = nowUtc.ToString("O"),
                Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                SourceId = ev.ActorId,
                SourceName = sourceName,
                TargetId = ev.TargetId,
                TargetName = targetName,
                SkillCode = ev.SkillCode,
                SkillName = ev.SkillName,
                SkillIconUrl = ev.SkillCode > 0
                    ? _catalog.GetSkillIconUrl(ev.SkillCode)
                    : _catalog.GetSkillIconUrlByName(ev.SkillName),
                Amount = ev.Amount,
                IsCrit = ev.IsCrit,
                IsDot = ev.IsDot
            });

            while (_damageTakenRecap.Count > 30)
                _damageTakenRecap.RemoveLast();

            bool targetIsKnownPlayer = isSelfTarget || _knownPlayerEntities.Contains(ev.TargetId) || _entityPlayers.ContainsKey(ev.TargetId);
            if (actorIsKnownPlayer && targetIsKnownPlayer && ev.ActorId != ev.TargetId)
            {
                int actorSrv = _entityPlayers.TryGetValue(ev.ActorId, out var ap) ? ap.ServerId : 0;
                int targetSrv = _entityPlayers.TryGetValue(ev.TargetId, out var tpInfo) ? tpInfo.ServerId : (isSelfTarget ? _detectedSelfServerId : 0);
                string? targetCls = isSelfTarget ? _detectedSelfClass : GetEntityClassLocked(ev.TargetId);

                pvpSignal = new Aion2PvpCombatSignal(
                    ev.ActorId,
                    sourceName,
                    resolvedClass,
                    actorSrv,
                    ev.TargetId,
                    targetName,
                    targetCls,
                    targetSrv,
                    ev.Amount,
                    ev.SkillCode,
                    ev.SkillName,
                    IsSelfActor: false,
                    IsSelfTarget: isSelfTarget,
                    nowUtc);
            }
        }

        SafeInvoke(IncomingDamageObserved, enriched);
        if (pvpSignal is not null)
            SafeInvoke(PvpCombatSignalObserved, pvpSignal);
    }

    public void OnDamageOrHeal(Aion2DamageEvent ev)
    {
        // Never count self-damage hits (but allow legitimate self-heals for HPS tracking)
        if (ev.Amount <= 0 || (!ev.IsHeal && ev.ActorId == ev.TargetId))
            return;

        bool routedToIncoming = false;
        bool startedNewCombat = false;
        Aion2DamageEvent effectiveEv = ev;
        Aion2PvpCombatSignal? pvpSignal = null;
        CombatSnapshotDto? archivedTrashBeforeBoss = null;

        lock (_stateLock)
        {
            var now = DateTime.UtcNow;

            // Ignore trailing post-death hits or ticks targeting a boss that was just killed
            if (_lastKilledBossEntityId != 0 && effectiveEv.TargetId == _lastKilledBossEntityId)
                return;

            if (effectiveEv.PowerScalar is >= 1_000 and <= 200_000)
            {
                _entityPowerScalars[effectiveEv.ActorId] = effectiveEv.PowerScalar;
            }

            // Hard mob / Training Scarecrow guard: a known non-summon mob/dummy is NEVER a player DPS combatant!
            if (!effectiveEv.IsHeal && !effectiveEv.IsSummon && _mobs.ContainsKey(effectiveEv.ActorId))
            {
                routedToIncoming = true;
            }
            else
            {
                string? skillClass = !string.IsNullOrWhiteSpace(effectiveEv.ClassName)
                    ? effectiveEv.ClassName
                    : _catalog.GetClassBySkillCode(effectiveEv.SkillCode);

                // Resolve orphan healing summons (Cleric healing servants/totems/auras) AND damage summons
                // directly to their real player owner so ghost "Cleric #3044" / "Cleric #7486" rows NEVER appear!
                bool isUnnamedHeal = effectiveEv.IsHeal && !HasRealPlayerNameLocked(effectiveEv.ActorId);
                bool looksLikeOrphanDamageSummon = !effectiveEv.IsHeal &&
                                                   (effectiveEv.IsSummon || _catalog.IsKnownSummonSkill(effectiveEv.SkillCode)) &&
                                                   !HasRealPlayerNameLocked(effectiveEv.ActorId);

                if (isUnnamedHeal)
                {
                    ulong resolvedOwner = TryResolveOrphanSummonOwnerLocked(effectiveEv.ActorId, skillClass ?? "Cleric", effectiveEv.PowerScalar);
                    if (resolvedOwner == 0)
                        resolvedOwner = TryResolveNamedHealerOwnerLocked(effectiveEv.ActorId, skillClass);

                    if (resolvedOwner > 0 && resolvedOwner != effectiveEv.ActorId)
                    {
                        _orphanSummonToOwner[effectiveEv.ActorId] = resolvedOwner;
                        MergeCombatantIntoOwnerLocked(effectiveEv.ActorId, resolvedOwner);
                        effectiveEv = effectiveEv with { ActorId = resolvedOwner, IsSummon = false };
                        if (_entityClasses.TryGetValue(resolvedOwner, out var ownerCls) && !string.IsNullOrWhiteSpace(ownerCls))
                            skillClass = ownerCls;
                    }
                    else if (effectiveEv.ActorId != _selfEntityId && !HasRealPlayerNameLocked(effectiveEv.ActorId))
                    {
                        // Drop unresolved orphan healing summon cleanly so fake "Cleric #XXXX" combatants are NEVER created!
                        return;
                    }
                }
                else if (looksLikeOrphanDamageSummon)
                {
                    ulong resolvedOwner = TryResolveOrphanSummonOwnerLocked(effectiveEv.ActorId, skillClass, effectiveEv.PowerScalar);
                    if (resolvedOwner > 0 && resolvedOwner != effectiveEv.ActorId && resolvedOwner != effectiveEv.TargetId)
                    {
                        _orphanSummonToOwner[effectiveEv.ActorId] = resolvedOwner;
                        MergeCombatantIntoOwnerLocked(effectiveEv.ActorId, resolvedOwner);
                        effectiveEv = effectiveEv with { ActorId = resolvedOwner, IsSummon = false };
                        if (_entityClasses.TryGetValue(resolvedOwner, out var ownerCls) && !string.IsNullOrWhiteSpace(ownerCls))
                            skillClass = ownerCls;
                    }
                }

                if (string.IsNullOrWhiteSpace(skillClass) && !_mobs.ContainsKey(effectiveEv.ActorId) &&
                    _entityClasses.TryGetValue(effectiveEv.ActorId, out var cachedActorCls))
                {
                    skillClass = cachedActorCls;
                }

                if (!string.IsNullOrWhiteSpace(skillClass) && !_mobs.ContainsKey(effectiveEv.ActorId) && !looksLikeOrphanDamageSummon)
                {
                    RegisterKnownPlayerLocked(effectiveEv.ActorId, skillClass);
                    if (string.IsNullOrWhiteSpace(effectiveEv.ClassName))
                        effectiveEv = effectiveEv with { ClassName = skillClass };
                }

                // Never count enemy mobs or enemy-to-self attacks as player DPS
                if (!effectiveEv.IsHeal)
                {
                    if (_mobs.ContainsKey(effectiveEv.ActorId))
                    {
                        routedToIncoming = true;
                    }
                    else if (_selfEntityId != 0 && effectiveEv.TargetId == _selfEntityId)
                    {
                        routedToIncoming = true;
                    }
                    else if (!_knownPlayerEntities.Contains(effectiveEv.ActorId) &&
                             !_entityPlayers.ContainsKey(effectiveEv.ActorId) &&
                             string.IsNullOrWhiteSpace(effectiveEv.ClassName) &&
                             effectiveEv.ActorId != _selfEntityId)
                    {
                        // Unknown non-player entity attack — drop cleanly so DPS matches QuestLog/A2Tools
                        return;
                    }
                }
            }

            if (!routedToIncoming)
            {
                // Resolve target metadata early so we can cleanly split a Boss pull from preceding trash
                string targetName;
                int targetMobCode = 0;
                bool targetIsBoss = false;
                bool targetIsDummy = false;
                bool targetIsAbyss = false;
                ulong targetMaxHp = 0;

                if (_mobs.TryGetValue(effectiveEv.TargetId, out var mob))
                {
                    targetName = mob.Name;
                    targetMobCode = mob.MobCode;
                    targetIsBoss = mob.IsBoss && !mob.IsDummy;
                    targetIsDummy = mob.IsDummy;
                    targetIsAbyss = mob.IsAbyss;
                    targetMaxHp = mob.MaxHp;
                }
                else if (_entityPlayers.TryGetValue(effectiveEv.TargetId, out var pTarget))
                {
                    targetName = pTarget.Name;
                }
                else
                {
                    targetName = $"Ziel #{effectiveEv.TargetId % 10000}";
                }

                // Post-Kill Hold: freeze & hold the completed Boss Kill DPS until a NEW Boss is engaged
                // (or a fresh fight starts after the 25s post-kill inspection window)
                if (_bossKilledHold && !_inCombat)
                {
                    if (effectiveEv.IsHeal)
                        return;

                    bool isNewBossAttack = targetIsBoss && effectiveEv.TargetId != _lastKilledBossEntityId;
                    bool holdWindowElapsed = _bossKilledHoldUtc != DateTime.MinValue &&
                                             (now - _bossKilledHoldUtc).TotalSeconds >= 25.0;
                    if (!isNewBossAttack && !holdWindowElapsed)
                        return;

                    _bossKilledHold = false;
                    _lastKilledBossEntityId = 0;
                    _bossKilledHoldUtc = DateTime.MinValue;
                }

                // Auto-split encounter when transitioning from trash mobs onto a true Dungeon/Raid Boss
                // so trash walk-time never dilutes Boss DPS!
                if (_inCombat && !effectiveEv.IsHeal && targetIsBoss && !targetIsDummy &&
                    _activeBossEntityId != 0 && _activeBossEntityId != effectiveEv.TargetId &&
                    (!_targetBuckets.TryGetValue(_activeBossEntityId, out var curTargetBucket) || !curTargetBucket.IsBoss))
                {
                    _frozenDurationSeconds = _firstHitUtc != DateTime.MinValue && _lastHitUtc != DateTime.MinValue
                        ? Math.Max(1.0, (_lastHitUtc - _firstHitUtc).TotalSeconds)
                        : 1.0;
                    var prevSnap = BuildSnapshot();
                    if (prevSnap.DurationSeconds >= 2.0 && prevSnap.PartyTotalDamage > 0)
                        archivedTrashBeforeBoss = prevSnap;
                    _inCombat = false;
                }

                // QuestLog-style automatic new combat segment on first damage hit after idle
                if (!_inCombat)
                {
                    if (effectiveEv.IsHeal)
                    {
                        // Do not start a combat DPS timer from passive out-of-combat heals
                        return;
                    }
                    _combatants.Clear();
                    _targetBuckets.Clear();
                    _recentEvents.Clear();
                    _recentDamageNumbers.Clear();
                    _recentSkillPopups.Clear();
                    _damageTakenRecap.Clear();
                    _orphanSummonToOwner.Clear();
                    _damageTakenTotal = 0;
                    _firstDamageTakenUtc = DateTime.MinValue;
                    _startedUtc = now;
                    _firstHitUtc = now;
                    _lastHitUtc = now;
                    _frozenDurationSeconds = 0;
                    _inCombat = true;
                    _bossKilledHold = false;
                    _lastKilledBossEntityId = 0;
                    _bossKilledHoldUtc = DateTime.MinValue;
                    _activeBossEntityId = 0;
                    _activeBossIsDummy = false;
                    _bossMaxHp = 0;
                    _bossCurrentHp = 0;
                    _statusMessage = $"Kampf aktiv (Port {_lockedPort})";
                    startedNewCombat = true;
                }

                _lastCombatEventUtc = now;
                if (!effectiveEv.IsHeal)
                {
                    if (_firstHitUtc == DateTime.MinValue)
                        _firstHitUtc = now;
                    _lastHitUtc = now;
                }

                // Provisional self-entity binding if 0x3633 was missed (e.g. Npcap started mid-dungeon or solo on dummy):
                // Only bind when actor has no real name yet, is NOT an unlinked summon, and matches pre-seeded _detectedSelfClass!
                if (_selfEntityId == 0 &&
                    !effectiveEv.IsSummon &&
                    !string.IsNullOrWhiteSpace(_detectedSelfName) &&
                    !string.IsNullOrWhiteSpace(_detectedSelfClass) &&
                    !HasRealPlayerNameLocked(effectiveEv.ActorId) &&
                    string.Equals(effectiveEv.ClassName, _detectedSelfClass, StringComparison.OrdinalIgnoreCase))
                {
                    bool anotherSameClassExists = _combatants.Values.Any(c =>
                        !string.Equals(c.Id, $"ent-{effectiveEv.ActorId}", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(c.ClassName, _detectedSelfClass, StringComparison.OrdinalIgnoreCase));
                    if (!anotherSameClassExists)
                    {
                        _selfEntityId = effectiveEv.ActorId;
                        _selfEntityIdProvisional = true;
                        RegisterKnownPlayerLocked(effectiveEv.ActorId, _detectedSelfClass, _detectedSelfName, _detectedSelfServerId, isSelf: true, _detectedSelfCombatPower);
                    }
                }

                var actorKey = $"ent-{effectiveEv.ActorId}";
                _entityLastActionUtc[effectiveEv.ActorId] = now;
                if (effectiveEv.TargetId != 0)
                    _entityLastActionUtc[effectiveEv.TargetId] = now;
                bool isSelf = effectiveEv.ActorId == _selfEntityId && _selfEntityId != 0;
                if (isSelf && !string.IsNullOrWhiteSpace(effectiveEv.ClassName) && string.IsNullOrWhiteSpace(_detectedSelfClass))
                    _detectedSelfClass = effectiveEv.ClassName;

                if (!_combatants.TryGetValue(actorKey, out var combatant))
                {
                    string knownName;
                    string cls = !string.IsNullOrWhiteSpace(effectiveEv.ClassName)
                        ? effectiveEv.ClassName
                        : (isSelf && !string.IsNullOrWhiteSpace(_detectedSelfClass) ? _detectedSelfClass : "");

                    if (_entityPlayers.TryGetValue(effectiveEv.ActorId, out var info) && !IsPlaceholderName(info.Name))
                    {
                        knownName = info.Name;
                        if (string.IsNullOrWhiteSpace(cls) && !string.IsNullOrWhiteSpace(info.ClassName))
                            cls = info.ClassName;
                        if (info.IsSelf) isSelf = true;
                    }
                    else if (isSelf && !string.IsNullOrWhiteSpace(_detectedSelfName))
                    {
                        knownName = _detectedSelfName;
                    }
                    else if (!string.IsNullOrWhiteSpace(cls) && TryResolveUniquePartyMemberNameLocked(cls, out var partyName))
                    {
                        knownName = partyName;
                    }
                    else
                    {
                        knownName = $"{(string.IsNullOrWhiteSpace(cls) ? "Player" : cls)} #{effectiveEv.ActorId % 10000}";
                    }

                    if (string.IsNullOrWhiteSpace(cls))
                        cls = isSelf && !string.IsNullOrWhiteSpace(_detectedSelfClass) ? _detectedSelfClass : "Unknown";

                    combatant = new LiveCombatant(actorKey, knownName, cls, ResolveRole(cls), isSelf);
                    _combatants[actorKey] = combatant;
                }
                else if (!string.IsNullOrWhiteSpace(effectiveEv.ClassName) &&
                         (string.IsNullOrWhiteSpace(combatant.ClassName) ||
                          string.Equals(combatant.ClassName, "Unknown", StringComparison.OrdinalIgnoreCase)))
                {
                    combatant.UpdateClass(effectiveEv.ClassName, ResolveRole(effectiveEv.ClassName));
                    if (IsPlaceholderName(combatant.Name) && TryResolveUniquePartyMemberNameLocked(effectiveEv.ClassName, out var partyName))
                        combatant.UpdateIdentity(partyName, isSelf);
                }

                var skillIconUrl = effectiveEv.SkillCode > 0
                    ? _catalog.GetSkillIconUrl(effectiveEv.SkillCode)
                    : _catalog.GetSkillIconUrlByName(effectiveEv.SkillName);

                var nowStr = DateTime.Now.ToString("HH:mm:ss");
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                if (effectiveEv.IsHeal)
                {
                    combatant.TotalHealing += effectiveEv.Amount;
                    if (_selfEntityId != 0 && effectiveEv.TargetId == _selfEntityId && _playerMaxHp > 0)
                        _playerCurrentHp = Math.Min(_playerMaxHp, _playerCurrentHp + effectiveEv.Amount);

                    AddLogEventLocked(new CombatLogEventDto
                    {
                        Timestamp = nowStr,
                        Source = combatant.Name,
                        Target = targetName,
                        SkillCode = effectiveEv.SkillCode,
                        Skill = effectiveEv.SkillName,
                        SkillIconUrl = skillIconUrl,
                        Amount = effectiveEv.Amount,
                        Type = "heal",
                        IsCrit = effectiveEv.IsCrit
                    });
                }
                else
                {
                    combatant.RecordDamage(
                        effectiveEv.SkillCode,
                        effectiveEv.SkillName,
                        skillIconUrl,
                        effectiveEv.Amount,
                        effectiveEv.IsCrit,
                        effectiveEv.BaseDamage > 0 ? effectiveEv.BaseDamage : effectiveEv.Amount,
                        effectiveEv.MultihitDamage,
                        effectiveEv.MultihitCount,
                        effectiveEv.IsBackAttack,
                        effectiveEv.IsFrontAttack,
                        effectiveEv.IsDoubleDamage,
                        effectiveEv.IsPerfect,
                        effectiveEv.IsParry);

                    if (isSelf || _selfEntityId == 0)
                    {
                        _currentTargetEntityId = effectiveEv.TargetId;
                        _currentTargetDeadUtc = DateTime.MinValue;
                        RecordDamageNumberLocked(
                            effectiveEv.SkillCode,
                            effectiveEv.SkillName,
                            skillIconUrl,
                            effectiveEv.Amount,
                            effectiveEv.IsCrit,
                            effectiveEv.IsDoubleDamage,
                            effectiveEv.MultihitCount > 0,
                            false,
                            combatant.Name,
                            targetName,
                            nowMs);

                        if (isSelf && effectiveEv.SkillCode > 0 && !effectiveEv.IsDot)
                        {
                            RecordActionBarCooldownLocked(
                                effectiveEv.SkillCode,
                                effectiveEv.SkillName,
                                skillIconUrl,
                                EstimateSkillCooldownSeconds(effectiveEv.SkillCode, effectiveEv.SkillName),
                                now);
                        }

                        bool isTheostone = effectiveEv.SkillCode / 1_000_000 == 30;
                        if (isTheostone || effectiveEv.IsCrit || effectiveEv.IsDoubleDamage || effectiveEv.MultihitCount > 0)
                        {
                            string tag = isTheostone ? "THEOSTONE"
                                : effectiveEv.IsDoubleDamage ? "DOUBLE"
                                : effectiveEv.MultihitCount > 0 ? $"MULTI x{effectiveEv.MultihitCount}"
                                : "CRIT";
                            RecordSkillPopupLocked(
                                effectiveEv.SkillCode,
                                effectiveEv.SkillName,
                                skillIconUrl,
                                tag,
                                effectiveEv.Amount,
                                effectiveEv.IsCrit,
                                isTheostone,
                                nowMs);
                        }
                    }

                    // Track accurate per-target damage bucket & pick primary Boss / Dummy / top target cleanly
                    if (!_targetBuckets.TryGetValue(effectiveEv.TargetId, out var bucket))
                    {
                        bucket = new TargetDamageTracker(effectiveEv.TargetId, targetName, targetMobCode, targetIsBoss, targetIsDummy, targetIsAbyss, now);
                        _targetBuckets[effectiveEv.TargetId] = bucket;
                    }
                    else if (!string.IsNullOrWhiteSpace(targetName) && !targetName.StartsWith("Ziel #", StringComparison.Ordinal))
                    {
                        bucket.TargetName = targetName;
                    }
                    bucket.RecordHit(effectiveEv, now);

                    UpdatePrimaryTargetLocked(effectiveEv.TargetId, targetName, targetIsBoss, targetIsDummy, targetMaxHp);

                    AddLogEventLocked(new CombatLogEventDto
                    {
                        Timestamp = nowStr,
                        Source = combatant.Name,
                        Target = targetName,
                        SkillCode = effectiveEv.SkillCode,
                        Skill = effectiveEv.SkillName,
                        SkillIconUrl = skillIconUrl,
                        Amount = effectiveEv.Amount,
                        Type = "damage",
                        IsCrit = effectiveEv.IsCrit,
                        IsBackAttack = effectiveEv.IsBackAttack,
                        IsFrontAttack = effectiveEv.IsFrontAttack,
                        IsDoubleDamage = effectiveEv.IsDoubleDamage,
                        MultihitCount = effectiveEv.MultihitCount,
                        AttackAngle = effectiveEv.AttackAngle
                    });

                    // Emit PvP Combat Signal whenever a known Player deals damage to another known Player (regardless of ServerId!)
                    bool actorIsPlayer = isSelf || _knownPlayerEntities.Contains(effectiveEv.ActorId) || _entityPlayers.ContainsKey(effectiveEv.ActorId);
                    bool targetIsPlayer = !_mobs.ContainsKey(effectiveEv.TargetId) &&
                                          (_knownPlayerEntities.Contains(effectiveEv.TargetId) || _entityPlayers.ContainsKey(effectiveEv.TargetId));
                    if (actorIsPlayer && targetIsPlayer && effectiveEv.ActorId != effectiveEv.TargetId)
                    {
                        int actorSrv = _entityPlayers.TryGetValue(effectiveEv.ActorId, out var ap) ? ap.ServerId : (isSelf ? _detectedSelfServerId : 0);
                        int targetSrv = _entityPlayers.TryGetValue(effectiveEv.TargetId, out var tp) ? tp.ServerId : 0;
                        string? targetCls = GetEntityClassLocked(effectiveEv.TargetId);

                        pvpSignal = new Aion2PvpCombatSignal(
                            effectiveEv.ActorId,
                            combatant.Name,
                            combatant.ClassName,
                            actorSrv,
                            effectiveEv.TargetId,
                            targetName,
                            targetCls,
                            targetSrv,
                            effectiveEv.Amount,
                            effectiveEv.SkillCode,
                            effectiveEv.SkillName,
                            IsSelfActor: isSelf || _selfEntityId == 0,
                            IsSelfTarget: false,
                            now);
                    }
                }
            }
        }

        if (archivedTrashBeforeBoss is not null)
            ArchiveSnapshot(archivedTrashBeforeBoss);

        if (startedNewCombat)
            RequestImmediateTelemetryBroadcast();

        if (routedToIncoming)
        {
            OnIncomingDamage(effectiveEv);
            return;
        }

        SafeInvoke(LiveCombatEvent, effectiveEv);
        if (pvpSignal is not null)
            SafeInvoke(PvpCombatSignalObserved, pvpSignal);
    }

    private static bool IsPlaceholderName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        int hashIdx = name.IndexOf('#');
        if (hashIdx <= 0) return false;
        var prefix = name[..hashIdx].Trim();
        return prefix is "Player" or "Enemy" or "Gladiator" or "Templar" or "Assassin" or "Ranger"
            or "Sorcerer" or "Spiritmaster" or "Cleric" or "Chanter" or "Brawler" or "Unknown" or "Ziel"
            or "Summon" or "Entity";
    }

    private bool HasRealPlayerNameLocked(ulong entityId) =>
        (entityId != 0 && entityId == _selfEntityId && !string.IsNullOrWhiteSpace(_detectedSelfName)) ||
        (_entityPlayers.TryGetValue(entityId, out var p) && !IsPlaceholderName(p.Name));

    private ulong TryResolveOrphanSummonOwnerLocked(ulong summonId, string? summonClass, int powerScalar)
    {
        if (_orphanSummonToOwner.TryGetValue(summonId, out var cachedOwner) && cachedOwner != 0 && cachedOwner != summonId)
            return cachedOwner;

        // 1. Match by exact/near PowerScalar (summons inherit their owner's damage multiplier!)
        if (powerScalar is >= 1_000 and <= 200_000)
        {
            ulong bestByScalar = 0;
            int bestDiff = int.MaxValue;
            foreach (var c in _combatants.Values)
            {
                if (!TryParseEntityIdFromKey(c.Id, out var eid) || eid == summonId || !HasRealPlayerNameLocked(eid))
                    continue;
                if (!string.IsNullOrWhiteSpace(summonClass) && !string.IsNullOrWhiteSpace(c.ClassName) &&
                    !string.Equals(c.ClassName, "Unknown", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(c.ClassName, summonClass, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (_entityPowerScalars.TryGetValue(eid, out var ownerScalar))
                {
                    int diff = Math.Abs(ownerScalar - powerScalar);
                    if (diff <= 50 && diff < bestDiff)
                    {
                        bestDiff = diff;
                        bestByScalar = eid;
                    }
                }
            }
            if (bestByScalar != 0)
                return bestByScalar;
        }

        // 2. Unique named player combatant of the same class in the current fight (e.g. sole Cleric or Spiritmaster)
        if (!string.IsNullOrWhiteSpace(summonClass))
        {
            ulong soleCombatant = 0;
            int count = 0;
            foreach (var c in _combatants.Values)
            {
                if (!TryParseEntityIdFromKey(c.Id, out var eid) || eid == summonId || !HasRealPlayerNameLocked(eid))
                    continue;
                if (string.Equals(c.ClassName, summonClass, StringComparison.OrdinalIgnoreCase))
                {
                    soleCombatant = eid;
                    count++;
                }
            }
            if (count == 1 && soleCombatant != 0)
                return soleCombatant;

            // 3. Unique party member with known EntityId of the same class
            ulong soleParty = 0;
            int partyCount = 0;
            foreach (var pm in _partyMembers)
            {
                if (pm.EntityId != 0 && pm.EntityId != summonId &&
                    string.Equals(pm.ClassName, summonClass, StringComparison.OrdinalIgnoreCase))
                {
                    soleParty = pm.EntityId;
                    partyCount++;
                }
            }
            if (partyCount == 1 && soleParty != 0)
                return soleParty;
        }

        return 0;
    }

    private ulong TryResolveNamedHealerOwnerLocked(ulong excludeEntityId, string? preferredClass)
    {
        string[] classPriority = string.Equals(preferredClass, "Chanter", StringComparison.OrdinalIgnoreCase)
            ? new[] { "Chanter", "Cleric" }
            : new[] { "Cleric", "Chanter" };

        foreach (var targetCls in classPriority)
        {
            ulong bestCombatantId = 0;
            long bestHeal = -1;
            long bestDmg = -1;
            foreach (var c in _combatants.Values)
            {
                if (!TryParseEntityIdFromKey(c.Id, out var eid) || eid == 0 || eid == excludeEntityId)
                    continue;
                if (!HasRealPlayerNameLocked(eid) && IsPlaceholderName(c.Name))
                    continue;
                if (!string.Equals(c.ClassName, targetCls, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (c.TotalHealing > bestHeal || (c.TotalHealing == bestHeal && c.TotalDamage > bestDmg))
                {
                    bestHeal = c.TotalHealing;
                    bestDmg = c.TotalDamage;
                    bestCombatantId = eid;
                }
            }
            if (bestCombatantId != 0)
                return bestCombatantId;

            foreach (var pm in _partyMembers)
            {
                if (pm.EntityId != 0 && pm.EntityId != excludeEntityId &&
                    !IsPlaceholderName(pm.Name) &&
                    string.Equals(pm.ClassName, targetCls, StringComparison.OrdinalIgnoreCase))
                {
                    return pm.EntityId;
                }
            }

            if (_selfEntityId != 0 && _selfEntityId != excludeEntityId &&
                string.Equals(_detectedSelfClass, targetCls, StringComparison.OrdinalIgnoreCase))
            {
                return _selfEntityId;
            }
        }

        return 0;
    }

    private void MergeCombatantIntoOwnerLocked(ulong summonId, ulong ownerId)
    {
        if (summonId == 0 || ownerId == 0 || summonId == ownerId) return;
        string summonKey = $"ent-{summonId}";
        string ownerKey = $"ent-{ownerId}";
        if (!_combatants.TryGetValue(summonKey, out var ghost))
            return;

        if (_combatants.TryGetValue(ownerKey, out var owner))
        {
            owner.MergeFrom(ghost);
            _combatants.Remove(summonKey);
        }
        else if (HasRealPlayerNameLocked(ownerId))
        {
            string ownerName = ownerId == _selfEntityId && !string.IsNullOrWhiteSpace(_detectedSelfName)
                ? _detectedSelfName
                : (_entityPlayers.TryGetValue(ownerId, out var op) ? op.Name : $"Player #{ownerId % 10000}");
            string ownerCls = GetEntityClassLocked(ownerId) ?? ghost.ClassName;
            if (string.IsNullOrWhiteSpace(ownerCls)) ownerCls = "Unknown";
            bool ownerIsSelf = ownerId == _selfEntityId && _selfEntityId != 0;
            var createdOwner = new LiveCombatant(ownerKey, ownerName, ownerCls, ResolveRole(ownerCls), ownerIsSelf);
            createdOwner.MergeFrom(ghost);
            _combatants[ownerKey] = createdOwner;
            _combatants.Remove(summonKey);
        }
    }

    private bool TryResolveUniquePartyMemberNameLocked(string className, out string resolvedName)
    {
        resolvedName = "";
        if (string.IsNullOrWhiteSpace(className) || _partyMembers.Count == 0)
            return false;

        var usedNames = _combatants.Values
            .Where(c => !IsPlaceholderName(c.Name))
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var candidates = _partyMembers
            .Where(pm => !string.IsNullOrWhiteSpace(pm.Name) &&
                         string.Equals(pm.ClassName, className, StringComparison.OrdinalIgnoreCase) &&
                         !usedNames.Contains(pm.Name))
            .ToList();

        if (candidates.Count == 1)
        {
            resolvedName = candidates[0].Name;
            return true;
        }
        return false;
    }

    private static bool TryParseEntityIdFromKey(string key, out ulong entityId)
    {
        entityId = 0;
        return !string.IsNullOrWhiteSpace(key) &&
               key.StartsWith("ent-", StringComparison.Ordinal) &&
               ulong.TryParse(key.AsSpan(4), out entityId);
    }

    private void UpdatePrimaryTargetLocked(ulong targetId, string targetName, bool isBoss, bool isDummy, ulong maxHp)
    {
        bool shouldPromote = false;
        if (_activeBossEntityId == 0)
        {
            shouldPromote = true;
        }
        else if (isBoss && (!_targetBuckets.TryGetValue(_activeBossEntityId, out var cur) || !cur.IsBoss))
        {
            shouldPromote = true;
        }
        else if (isDummy && _activeBossEntityId != targetId &&
                 (!_targetBuckets.TryGetValue(_activeBossEntityId, out var cur2) || !cur2.IsBoss))
        {
            shouldPromote = true;
        }
        else if (_targetBuckets.TryGetValue(targetId, out var cand) &&
                 _targetBuckets.TryGetValue(_activeBossEntityId, out var existing) &&
                 !existing.IsBoss &&
                 cand.TotalDamage > existing.TotalDamage)
        {
            shouldPromote = true;
        }

        if (shouldPromote)
        {
            bool targetChanged = _activeBossEntityId != targetId;
            _activeBossEntityId = targetId;
            _activeBossIsDummy = isDummy;
            if (!string.IsNullOrWhiteSpace(targetName) && !targetName.StartsWith("Ziel #", StringComparison.Ordinal))
                _encounterName = targetName;

            if (targetChanged || _bossMaxHp == 0)
            {
                if (_entityHp.TryGetValue(targetId, out var knownHp) && knownHp.Max > 0)
                {
                    _bossMaxHp = knownHp.Max;
                    _bossCurrentHp = Math.Clamp(knownHp.Current, 0, knownHp.Max);
                }
                else if (maxHp > 0)
                {
                    long clampedMax = (long)Math.Min(maxHp, (ulong)long.MaxValue);
                    _bossMaxHp = clampedMax;
                    _bossCurrentHp = clampedMax;
                }
                else if (targetChanged)
                {
                    _bossMaxHp = 0;
                    _bossCurrentHp = 0;
                }
            }
        }
    }

    public void OnRemainHp(Aion2RemainHpEvent ev)
    {
        CombatSnapshotDto? toArchive = null;
        CombatSnapshotDto? frozenBroadcast = null;
        (int MobCode, string BossName)? killedFieldBoss = null;
        (string ActivityType, string DetailLabel)? observedActivity = null;

        lock (_stateLock)
        {
            if (ev.EntityId != 0)
                _entityLastActionUtc[ev.EntityId] = DateTime.UtcNow;

            long? maxHpLong = ev.MaxHp.HasValue && ev.MaxHp.Value > 0
                ? (long)Math.Min(ev.MaxHp.Value, (ulong)long.MaxValue)
                : null;
            long curHp = (long)Math.Min(ev.CurrentHp, (ulong)long.MaxValue);

            if (ev.HasCurrentHp || maxHpLong.HasValue)
            {
                if (_entityHp.TryGetValue(ev.EntityId, out var prevHp))
                {
                    long nextCur = ev.HasCurrentHp ? curHp : (prevHp.Current > 0 ? prevHp.Current : (maxHpLong ?? prevHp.Max));
                    long nextMax = maxHpLong ?? Math.Max(prevHp.Max, nextCur);
                    if (nextMax < nextCur) nextMax = nextCur;
                    if (nextMax > 0)
                        _entityHp[ev.EntityId] = (nextCur, nextMax);
                }
                else
                {
                    long nextCur = ev.HasCurrentHp ? curHp : (maxHpLong ?? 0);
                    long nextMax = maxHpLong ?? nextCur;
                    if (nextMax > 0)
                        _entityHp[ev.EntityId] = (nextCur, nextMax);
                }
            }

            if (_selfEntityId != 0 && ev.EntityId == _selfEntityId)
            {
                if (maxHpLong.HasValue)
                    _playerMaxHp = maxHpLong.Value;
                if (ev.HasCurrentHp)
                {
                    if (_playerMaxHp < curHp)
                        _playerMaxHp = curHp;
                    _playerCurrentHp = curHp;
                }
            }

            if (_mobs.TryGetValue(ev.EntityId, out var mob))
            {
                ulong updatedMax = maxHpLong.HasValue
                    ? (ulong)maxHpLong.Value
                    : Math.Max(mob.MaxHp, ev.HasCurrentHp ? ev.CurrentHp : mob.MaxHp);
                if (updatedMax != mob.MaxHp)
                    _mobs[ev.EntityId] = (mob.MobCode, mob.Name, mob.IsBoss, mob.IsDummy, mob.IsAbyss, updatedMax);

                bool shouldTrackBossBar = !_bossKilledHold &&
                                          (mob.IsBoss ||
                                           _activeBossEntityId == ev.EntityId ||
                                           (_activeBossEntityId == 0 && (_inCombat || _targetBuckets.ContainsKey(ev.EntityId))));
                if (shouldTrackBossBar)
                {
                    _activeBossEntityId = ev.EntityId;
                    _activeBossIsDummy = mob.IsDummy;
                    long nextBossMax = (long)Math.Min(updatedMax, (ulong)long.MaxValue);
                    if (nextBossMax > 0)
                        _bossMaxHp = nextBossMax;

                    if (ev.HasCurrentHp)
                    {
                        _bossCurrentHp = curHp;
                        if (_bossMaxHp < curHp)
                            _bossMaxHp = curHp;
                    }
                    else if (_bossMaxHp > 0 && _bossCurrentHp == 0)
                    {
                        _bossCurrentHp = _bossMaxHp;
                    }

                    if (!string.IsNullOrWhiteSpace(mob.Name))
                        _encounterName = mob.Name;
                }

                if (ev.HasCurrentHp && ev.CurrentHp == 0)
                {
                    killedFieldBoss = TryClaimFieldBossKillLocked(ev.EntityId, mob.MobCode);
                    observedActivity = TryClaimBossOrActivityKill(ev.EntityId, mob.MobCode, mob.Name, mob.IsBoss, mob.IsDummy);

                    // Instant Boss-Death Capture Freeze if 0x8D00 HP=0 arrives before/without 0x8D04 EntityDeath
                    if (mob.IsBoss && !mob.IsDummy && _inCombat && !_bossKilledHold &&
                        _activeBossEntityId == ev.EntityId && ev.EntityId != 0)
                    {
                        var deathUtc = DateTime.UtcNow;
                        _bossCurrentHp = 0;
                        _frozenDurationSeconds = _firstHitUtc != DateTime.MinValue && _lastHitUtc != DateTime.MinValue
                            ? Math.Max(1.0, (_lastHitUtc - _firstHitUtc).TotalSeconds)
                            : Math.Max(1.0, (deathUtc - _startedUtc).TotalSeconds);
                        _inCombat = false;
                        _lastKilledBossEntityId = ev.EntityId;
                        _bossKilledHold = true;
                        _bossKilledHoldUtc = deathUtc;
                        _statusMessage = $"Boss besiegt: {CleanEncounterDisplayName(_encounterName)} — Log pausiert (bereit für nächsten Boss)";
                        toArchive = BuildSnapshot();
                        frozenBroadcast = toArchive;
                    }
                }
            }
            else if (!_bossKilledHold && _activeBossEntityId == ev.EntityId)
            {
                if (maxHpLong.HasValue)
                {
                    _bossMaxHp = maxHpLong.Value;
                    if (!ev.HasCurrentHp && _bossCurrentHp == 0)
                        _bossCurrentHp = _bossMaxHp;
                }
                if (ev.HasCurrentHp)
                {
                    if (_bossMaxHp < curHp)
                        _bossMaxHp = curHp;
                    if (_bossMaxHp > 0)
                        _bossCurrentHp = Math.Min(_bossMaxHp, curHp);
                }
            }

            PruneEntityMapsLocked();
        }

        if (frozenBroadcast is not null)
            Broadcast(frozenBroadcast);
        if (toArchive is not null)
            ArchiveSnapshot(toArchive);

        SafeInvoke(RemainHpObserved, ev);
        if (killedFieldBoss.HasValue)
            SafeInvokeFieldBossKilled(killedFieldBoss.Value.MobCode, killedFieldBoss.Value.BossName);
        if (observedActivity.HasValue)
            SafeInvokeActivityObserved(observedActivity.Value.ActivityType, observedActivity.Value.DetailLabel);
    }

    public void OnMobSummon(Aion2MobSummonEvent ev)
    {
        bool isDummy = !ev.OwnerId.HasValue && (ev.IsDummy || Aion2CatalogService.IsDummyMobName(ev.MobName));
        bool isBoss = !ev.OwnerId.HasValue && !isDummy && ev.IsBoss;
        bool isAbyss = !ev.OwnerId.HasValue && !isDummy && _catalog.IsAbyssMob(ev.MobCode, ev.MobName);

        lock (_stateLock)
        {
            if (ev.OwnerId.HasValue)
            {
                // Player summon linked to owner: merge any prior ghost combatant row into the owner!
                if (ev.OwnerId.Value != 0 && ev.OwnerId.Value != ev.EntityId)
                {
                    _orphanSummonToOwner[ev.EntityId] = ev.OwnerId.Value;
                    MergeCombatantIntoOwnerLocked(ev.EntityId, ev.OwnerId.Value);
                }
                return;
            }

            _mobs[ev.EntityId] = (ev.MobCode, ev.MobName, isBoss, isDummy, isAbyss, ev.MaxHp);
            // Hard guarantee: a mob / Training Scarecrow can NEVER remain as a player or DPS combatant!
            _knownPlayerEntities.Remove(ev.EntityId);
            _entityClasses.Remove(ev.EntityId);
            _entityPlayers.Remove(ev.EntityId);
            _combatants.Remove($"ent-{ev.EntityId}");

            long maxHpLong = (long)Math.Min(ev.MaxHp, (ulong)long.MaxValue);
            if (maxHpLong > 0)
                _entityHp[ev.EntityId] = (maxHpLong, maxHpLong);

            if (_targetBuckets.TryGetValue(ev.EntityId, out var existingBucket))
            {
                existingBucket.UpdateMobMetadata(ev.MobName, ev.MobCode, isBoss, isDummy, isAbyss);
            }

            if (!_bossKilledHold && (isBoss || _activeBossEntityId == ev.EntityId))
            {
                _activeBossEntityId = ev.EntityId;
                _activeBossIsDummy = isDummy;
                if (!string.IsNullOrWhiteSpace(ev.MobName))
                    _encounterName = ev.MobName;
                if (maxHpLong > 0 && (_bossMaxHp == 0 || isBoss))
                {
                    _bossMaxHp = maxHpLong;
                    if (_bossCurrentHp == 0 || _bossCurrentHp > maxHpLong)
                        _bossCurrentHp = maxHpLong;
                }
            }

            if (IsHiddenCubeName(ev.MobName))
            {
                _hiddenCubeAlert = new HiddenCubeAlertDto
                {
                    Active = true,
                    Zone = isAbyss ? "Reshanta (Abyss)" : "Atreia Live",
                    Hint = $"Hidden Cube detected: {ev.MobName}",
                    DistanceMeters = 18,
                    DetectedAtUtc = DateTime.UtcNow.ToString("O")
                };
            }

            PruneEntityMapsLocked();
        }

        SafeInvoke(MobSummoned, ev);

        if (!ev.OwnerId.HasValue && !isDummy)
        {
            if (IsHiddenCubeName(ev.MobName))
            {
                var label = string.IsNullOrWhiteSpace(ev.MobName) ? "Hidden Cube" : ev.MobName.Trim();
                if (TryClaimActivityEmission("hiddencube", label, cooldownSeconds: 300))
                    SafeInvokeActivityObserved("hiddencube", label);
            }
            else
            {
                var summonActivity = _catalog.ClassifyActivityFromMob(ev.MobCode, ev.MobName);
                if (summonActivity is "shugo" or "dimensional")
                {
                    var label = string.IsNullOrWhiteSpace(ev.MobName) ? summonActivity : ev.MobName.Trim();
                    // Event wave activities (Shugo Festival / Dimensional Invasion) count once per 10-min event window
                    if (TryClaimActivityEmission(summonActivity, summonActivity, cooldownSeconds: 600))
                        SafeInvokeActivityObserved(summonActivity, label);
                }
            }
        }
    }

    public void OnPlayerInfo(Aion2PlayerInfoEvent ev)
    {
        bool fireSelf = false;
        lock (_stateLock)
        {
            // Never overwrite a known mob / Training Scarecrow unless authoritative self packet
            if (!ev.IsSelf && _mobs.ContainsKey(ev.EntityId))
                return;

            bool effectiveIsSelf = ev.IsSelf ||
                                   (!string.IsNullOrWhiteSpace(_detectedSelfName) &&
                                    string.Equals(ev.PlayerName, _detectedSelfName, StringComparison.OrdinalIgnoreCase));

            // If a different player turns out to own our provisionally-bound _selfEntityId, undo the provisional self flag!
            if (!effectiveIsSelf && _selfEntityIdProvisional && _selfEntityId == ev.EntityId)
            {
                _selfEntityId = 0;
                _selfEntityIdProvisional = false;
            }

            RegisterKnownPlayerLocked(ev.EntityId, ev.ClassName, ev.PlayerName, ev.ServerId, effectiveIsSelf, ev.CombatPower);

            if (effectiveIsSelf)
            {
                _selfEntityId = ev.EntityId;
                _selfEntityIdProvisional = false;
                _detectedSelfName = ev.PlayerName;
                if (ev.ServerId > 0)
                {
                    _detectedSelfServerId = ev.ServerId;
                    var resolvedSrv = _catalog.ServerIdToName(ev.ServerId);
                    _detectedSelfServer = !string.IsNullOrWhiteSpace(resolvedSrv)
                        ? resolvedSrv
                        : $"Server #{ev.ServerId}";
                }
                if (!string.IsNullOrWhiteSpace(ev.ClassName)) _detectedSelfClass = ev.ClassName;
                if (ev.CombatPower > 0) _detectedSelfCombatPower = ev.CombatPower;
                fireSelf = ev.IsSelf;
            }

            var key = $"ent-{ev.EntityId}";
            if (_combatants.TryGetValue(key, out var existing))
            {
                existing.UpdateIdentity(ev.PlayerName, effectiveIsSelf, forceSelfFlag: true);
                if (!string.IsNullOrWhiteSpace(ev.ClassName))
                    existing.UpdateClass(ev.ClassName, ResolveRole(ev.ClassName));
            }

            PruneEntityMapsLocked();
        }

        if (fireSelf)
        {
            if (string.IsNullOrWhiteSpace(_knownSelfName) && !string.IsNullOrWhiteSpace(ev.PlayerName))
            {
                var detected = ev.PlayerName.Trim();
                _knownSelfName = detected;
                Volatile.Read(ref _activeEngine)?.SetKnownSelfContext(detected, _knownLegionName);
            }
            SafeInvoke(SelfCharacterDetected, ev);
        }
        else
        {
            SafeInvoke(PlayerSpotted, ev);
        }
    }

    public void OnEntityDeath(Aion2EntityDeathEvent ev)
    {
        CombatSnapshotDto? toArchive = null;
        CombatSnapshotDto? frozenBroadcast = null;
        (int MobCode, string BossName)? killedFieldBoss = null;
        (string ActivityType, string DetailLabel)? observedActivity = null;

        lock (_stateLock)
        {
            if (ev.EntityId != 0)
            {
                var deathNow = DateTime.UtcNow;
                if (_entityHp.TryGetValue(ev.EntityId, out var prevHp))
                    _entityHp[ev.EntityId] = (0, prevHp.Max);

                if (_selfEntityId != 0 && ev.EntityId == _selfEntityId)
                    _playerCurrentHp = 0;

                if (_currentTargetEntityId == ev.EntityId)
                    _currentTargetDeadUtc = deathNow;

                // Expire any active buffs/debuffs/CCs on the dead entity immediately
                if (_activeBuffs.Count > 0)
                {
                    var deadKeys = _activeBuffs.Keys.Where(k => k.TargetId == ev.EntityId).ToList();
                    foreach (var dk in deadKeys)
                        _activeBuffs.Remove(dk);
                }

                if (_mobs.TryGetValue(ev.EntityId, out var deadMob))
                {
                    killedFieldBoss = TryClaimFieldBossKillLocked(ev.EntityId, deadMob.MobCode);
                    observedActivity = TryClaimBossOrActivityKill(ev.EntityId, deadMob.MobCode, deadMob.Name, deadMob.IsBoss, deadMob.IsDummy);
                }
            }

            if (_activeBossEntityId == ev.EntityId && ev.EntityId != 0 && !_activeBossIsDummy)
            {
                var deathUtc = DateTime.UtcNow;
                _bossCurrentHp = 0;
                _lastKilledBossEntityId = ev.EntityId;
                _bossKilledHold = true;
                _bossKilledHoldUtc = deathUtc;

                if (_inCombat)
                {
                    _frozenDurationSeconds = _firstHitUtc != DateTime.MinValue && _lastHitUtc != DateTime.MinValue
                        ? Math.Max(1.0, (_lastHitUtc - _firstHitUtc).TotalSeconds)
                        : Math.Max(1.0, (deathUtc - _startedUtc).TotalSeconds);
                    _inCombat = false;
                    _statusMessage = $"Boss besiegt: {CleanEncounterDisplayName(_encounterName)} — Log pausiert (bereit für nächsten Boss)";
                    toArchive = BuildSnapshot();
                    frozenBroadcast = toArchive;
                }
                else
                {
                    _statusMessage = $"Boss besiegt: {CleanEncounterDisplayName(_encounterName)} — Log pausiert (bereit für nächsten Boss)";
                    frozenBroadcast = BuildSnapshot();
                }
            }
        }

        if (frozenBroadcast is not null)
            Broadcast(frozenBroadcast);

        if (toArchive is not null)
            ArchiveSnapshot(toArchive);

        SafeInvoke(EntityDied, ev);
        if (killedFieldBoss.HasValue)
            SafeInvokeFieldBossKilled(killedFieldBoss.Value.MobCode, killedFieldBoss.Value.BossName);
        if (observedActivity.HasValue)
            SafeInvokeActivityObserved(observedActivity.Value.ActivityType, observedActivity.Value.DetailLabel);
    }

    public void OnAbyssMatchup(Aion2AbyssMatchupEvent ev)
    {
        SafeInvoke(AbyssMatchupObserved, ev);
    }

    public void OnAbyssZoneEntered(Aion2AbyssZoneEvent ev)
    {
        SafeInvoke(AbyssZoneEntered, ev);
    }

    public void OnAbyssArtifactsUpdated(Aion2AbyssZoneEvent ev)
    {
        SafeInvoke(AbyssArtifactsUpdated, ev);
    }

    public void OnLootDropped(Aion2LootDropEvent ev)
    {
        if (ev.ItemId == 0 || ev.Count == 0)
            return;

        (string ActivityType, string DetailLabel)? lootActivity = null;

        lock (_stateLock)
        {
            var nowUtc = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;
            bool recentlyLogged = _recentLiveLootByItem.TryGetValue(ev.ItemId, out var lastSeen) &&
                                  (nowUtc - lastSeen).TotalSeconds < 3.0;
            _recentLiveLootByItem[ev.ItemId] = nowUtc;
            if (_recentLiveLootByItem.Count > 256)
            {
                var stale = _recentLiveLootByItem
                    .Where(kv => (nowUtc - kv.Value).TotalSeconds > 30)
                    .Select(kv => kv.Key)
                    .ToList();
                foreach (var k in stale) _recentLiveLootByItem.Remove(k);
                if (_recentLiveLootByItem.Count > 512)
                    _recentLiveLootByItem.Clear();
            }

            (int MobCode, string Name, bool IsBoss, bool IsDummy, bool IsAbyss, ulong MaxHp) mob = (0, "", false, false, false, 0UL);
            bool hasMob = ev.SourceEntityId != 0 && _mobs.TryGetValue(ev.SourceEntityId, out mob);
            string mobNameSafe = mob.Name ?? "";
            string sourceLabel = hasMob && !string.IsNullOrWhiteSpace(mobNameSafe)
                ? mobNameSafe
                : (ev.IsGainedPacket ? "Item Gained" : "Loot Drop");

            if (!recentlyLogged)
            {
                var lang = _store.GetSettings().Language;
                var (itemName, rarity, iconUrl, _) = _catalog.GetItemInfo(ev.ItemId, lang);
                if (string.IsNullOrWhiteSpace(iconUrl))
                    iconUrl = ResolveLootIconUrl(ev.ItemId, itemName, rarity);

                _liveLootPopups.AddFirst(new LootPopupTelemetryDto
                {
                    Id = $"live-loot-{ev.ItemId}-{nowUtc.Ticks % 100000}",
                    ItemName = itemName,
                    IconUrl = iconUrl,
                    Rarity = rarity,
                    Quantity = (int)Math.Min(ev.Count, int.MaxValue),
                    EstimatedKinah = 0,
                    Source = sourceLabel,
                    TimestampUtc = nowUtc.ToString("O")
                });
                while (_liveLootPopups.Count > 12)
                    _liveLootPopups.RemoveLast();

                if (IsHiddenCubeName(sourceLabel))
                {
                    _hiddenCubeAlert = new HiddenCubeAlertDto
                    {
                        Active = true,
                        Zone = "Atreia Live",
                        Hint = $"Hidden Cube loot: {sourceLabel}",
                        DistanceMeters = 5,
                        DetectedAtUtc = nowUtc.ToString("O")
                    };
                    if (TryClaimActivityEmission("hiddencube", sourceLabel, cooldownSeconds: 300))
                        lootActivity = ("hiddencube", sourceLabel);
                }
                else if (hasMob && !mob.IsDummy && mob.IsBoss)
                {
                    var mobAct = _catalog.ClassifyActivityFromMob(mob.MobCode, mobNameSafe);
                    var detail = !string.IsNullOrWhiteSpace(mobNameSafe) ? mobNameSafe : (mobAct ?? "");
                    if (!string.IsNullOrWhiteSpace(mobAct) &&
                        TryClaimActivityEmission(mobAct, detail, cooldownSeconds: 180))
                    {
                        lootActivity = (mobAct, detail);
                    }
                }
            }
        }

        SafeInvoke(LootDropped, ev);
        RequestImmediateTelemetryBroadcast();
        if (lootActivity.HasValue)
            SafeInvokeActivityObserved(lootActivity.Value.ActivityType, lootActivity.Value.DetailLabel);
    }

    public void OnFlightPowerUpdated(Aion2FlightPowerEvent ev)
    {
        lock (_stateLock)
        {
            if (_selfEntityId == 0 || ev.EntityId == _selfEntityId)
            {
                if (ev.MaxFp.HasValue && ev.MaxFp.Value > 0)
                {
                    // Aion2PacketEngine already scales rawFp / 100.0 (seconds); avoid dividing by 100 a second time
                    double maxSec = ev.MaxFp.Value > 1000.0 ? ev.MaxFp.Value / 100.0 : ev.MaxFp.Value;
                    _flightPowerMax = ev.MaxFp.Value;
                    _flightTimeMaxSeconds = Math.Max(1.0, Math.Round(maxSec, 1));
                }
                if (ev.CurrentFp.HasValue)
                {
                    double curSec = ev.CurrentFp.Value > 1000.0 ? ev.CurrentFp.Value / 100.0 : ev.CurrentFp.Value;
                    _flightPowerCurrent = ev.CurrentFp.Value;
                    double sec = Math.Max(0.0, Math.Round(curSec, 1));
                    _flightTimeSeconds = sec;
                    if (_flightTimeMaxSeconds < sec)
                        _flightTimeMaxSeconds = sec;
                }
            }
        }

        SafeInvoke(FlightPowerUpdated, ev);
    }

    public void OnHeartbeatSeen()
    {
        // Pair the most recent C2S ping request (12..13 byte frame) with this S2C heartbeat if within 1..2000 ms
        long nowUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        lock (_pingLock)
        {
            PruneOldPingRequestsLocked(nowUnixMs);
            if (_pingRequestTimestampsMs.Count == 0)
                return;

            // Find the latest request that produced a plausible 1..2000ms RTT
            long? bestRtt = null;
            foreach (var reqMs in _pingRequestTimestampsMs)
            {
                long rtt = nowUnixMs - reqMs;
                if (rtt is >= 1 and <= 2000)
                {
                    if (!bestRtt.HasValue || rtt < bestRtt.Value)
                        bestRtt = rtt;
                }
            }

            // Only update from heartbeat pairing if we haven't received a direct 0x3603 ping response in the last 15s
            var nowUtc = DateTime.UtcNow;
            if (bestRtt.HasValue &&
                (_lastDirectPingResponseUtc == DateTime.MinValue || (nowUtc - _lastDirectPingResponseUtc).TotalSeconds >= 15.0))
            {
                RecordFilteredPingSampleLocked((int)bestRtt.Value, isDirectPing: false, nowUtc);
            }
        }
    }

    public void OnPingResponse(long clientSentRaw, DateTime arrivalUtc)
    {
        const long DotnetEpochOffsetMs = 62_135_596_800_000L;
        const long UnrealClockOffsetMs = 16_777_216_000L;
        const long OffsetToleranceMs = 15L;

        long arrivalMs = new DateTimeOffset(arrivalUtc.Kind == DateTimeKind.Utc ? arrivalUtc : arrivalUtc.ToUniversalTime())
            .ToUnixTimeMilliseconds();

        lock (_pingLock)
        {
            if (_seenPingResponseTimestamps.Contains(clientSentRaw))
                return;

            PruneOldPingRequestsLocked(arrivalMs);

            // 1. Try Windows QPC (exact Unreal FPlatformTime::Seconds() + 16,777,216s offset),
            //    with fallback to Environment.TickCount64 (which can drift from QPC after Windows sleep/standby).
            long? perfRtt = null;
            long sentCounterMs = unchecked(clientSentRaw - UnrealClockOffsetMs);
            if (sentCounterMs >= 0)
            {
                long qpcMs = (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
                if (sentCounterMs <= qpcMs + 50)
                {
                    long qpcDelta = qpcMs - sentCounterMs;
                    if (qpcDelta is >= 0 and <= 2000)
                        perfRtt = Math.Max(1L, qpcDelta);
                }

                if (!perfRtt.HasValue)
                {
                    long bootMs = Environment.TickCount64;
                    if (sentCounterMs <= bootMs + 50)
                    {
                        long bootDelta = bootMs - sentCounterMs;
                        if (bootDelta is >= 0 and <= 2000)
                            perfRtt = Math.Max(1L, bootDelta);
                    }
                }
            }

            // 2. Try pairing against captured C2S ping requests
            long? pairedRtt = null;
            var candidateOffsets = new List<long>();
            foreach (var reqMs in _pingRequestTimestampsMs)
            {
                long delta = arrivalMs - reqMs;
                if (delta is >= 1 and <= 2000)
                    candidateOffsets.Add(unchecked(reqMs - clientSentRaw));
            }

            long? pickedOffset = null;
            if (candidateOffsets.Count == 1)
            {
                pickedOffset = candidateOffsets[0];
            }
            else if (candidateOffsets.Count > 1)
            {
                if (_pingClockOffsetMs.HasValue)
                {
                    foreach (var off in candidateOffsets)
                    {
                        if (WithinTolerance(off, _pingClockOffsetMs.Value, OffsetToleranceMs))
                        {
                            pickedOffset = off;
                            break;
                        }
                    }
                }
                if (!pickedOffset.HasValue && _prevPingCandidateOffsets.Count > 0)
                {
                    foreach (var off in candidateOffsets)
                    {
                        if (_prevPingCandidateOffsets.Any(prev => WithinTolerance(off, prev, OffsetToleranceMs)))
                        {
                            pickedOffset = off;
                            break;
                        }
                    }
                }
            }

            if (pickedOffset.HasValue)
            {
                long off = pickedOffset.Value;
                if (_pingClockOffsetMs.HasValue && WithinTolerance(off, _pingClockOffsetMs.Value, OffsetToleranceMs))
                {
                    _pingClockOffsetMs = off;
                }
                else if (_prevPingCandidateOffsets.Any(prev => WithinTolerance(off, prev, OffsetToleranceMs)))
                {
                    _pingClockOffsetMs = off;
                }
                else
                {
                    _pingClockOffsetMs = null;
                }

                long rtt = unchecked(arrivalMs - (clientSentRaw + off));
                if (rtt is >= 1 and <= 2000)
                    pairedRtt = rtt;
            }
            _prevPingCandidateOffsets = candidateOffsets;

            // 3. Fallback: .NET wall clock timestamp (KR/TW) or previously learned clock offset
            long wallClockRtt = unchecked(arrivalMs - (clientSentRaw - DotnetEpochOffsetMs));
            long? knownOffsetRtt = _pingClockOffsetMs.HasValue
                ? unchecked(arrivalMs - (clientSentRaw + _pingClockOffsetMs.Value))
                : null;

            long? finalRtt = perfRtt
                ?? pairedRtt
                ?? (wallClockRtt is >= 1 and <= 2000 ? wallClockRtt : (long?)null)
                ?? (knownOffsetRtt is >= 1 and <= 2000 ? knownOffsetRtt : (long?)null);

            if (finalRtt.HasValue)
            {
                _seenPingResponseTimestamps.Enqueue(clientSentRaw);
                while (_seenPingResponseTimestamps.Count > 16)
                    _seenPingResponseTimestamps.Dequeue();

                RecordFilteredPingSampleLocked((int)finalRtt.Value, isDirectPing: true, DateTime.UtcNow);
            }
        }
    }

    /// <summary>
    /// 5-sample rolling median filter + single-sample spike rejection for rock-solid live in-game ping:
    /// rejects any spike > 3x median OR > 250ms when median < 80ms unless 3 consecutive samples confirm high latency.
    /// </summary>
    private void RecordFilteredPingSampleLocked(int sampleMs, bool isDirectPing, DateTime nowUtc)
    {
        if (sampleMs is < 1 or > 2000)
            return;

        if (_pingMedianWindow.Count >= 2)
        {
            int currentMedian = ComputeMedianLocked(_pingMedianWindow);
            bool isSpike = sampleMs > currentMedian * 3 || (currentMedian < 80 && sampleMs > 250);
            if (isSpike)
            {
                _consecutiveHighPingSamples++;
                _pendingHighPingSamples.Add(sampleMs);

                if (_consecutiveHighPingSamples < 3)
                {
                    // Reject isolated spike — keep steady rolling median and refresh liveness timestamps
                    _lastLiveGamePingUtc = nowUtc;
                    if (isDirectPing) _lastDirectPingResponseUtc = nowUtc;
                    return;
                }

                // 3 consecutive high samples confirmed genuine elevated latency — transition cleanly
                _pingMedianWindow.Clear();
                foreach (int confirmed in _pendingHighPingSamples)
                    _pingMedianWindow.Enqueue(confirmed);
                _pendingHighPingSamples.Clear();
                _consecutiveHighPingSamples = 0;

                _liveGamePingMs = ComputeMedianLocked(_pingMedianWindow);
                _lastLiveGamePingUtc = nowUtc;
                if (isDirectPing) _lastDirectPingResponseUtc = nowUtc;
                return;
            }
        }

        _consecutiveHighPingSamples = 0;
        _pendingHighPingSamples.Clear();
        _pingMedianWindow.Enqueue(sampleMs);
        while (_pingMedianWindow.Count > 5)
            _pingMedianWindow.Dequeue();

        _liveGamePingMs = ComputeMedianLocked(_pingMedianWindow);
        _lastLiveGamePingUtc = nowUtc;
        if (isDirectPing) _lastDirectPingResponseUtc = nowUtc;
    }

    private static int ComputeMedianLocked(Queue<int> window)
    {
        int count = window.Count;
        if (count == 0) return 0;
        Span<int> buf = stackalloc int[Math.Min(count, 8)];
        int i = 0;
        foreach (int v in window)
        {
            if (i >= buf.Length) break;
            buf[i++] = v;
        }
        buf[..i].Sort();
        return buf[i / 2];
    }

    public long GetHeartbeatsSeen()
    {
        lock (_stateLock) { return _heartbeatsSeen; }
    }

    public string GetPacketDiagnosticsSummary()
    {
        var eng = Volatile.Read(ref _activeEngine);
        if (eng is null)
            return "engine=inactive";
        var topOps = eng.GetTopDecodedOpcodesSummary(8);
        return $"sync={eng.IsSynchronized} hb={eng.HeartbeatsSeen} frames={eng.FramesDecoded} lz4Ok={eng.Lz4BundlesDecoded} lz4Fail={eng.Lz4BundlesFailed} gaps={eng.StreamGapsDetected} ops=[{topOps}]";
    }

    private void TriggerImmediateDirectPingProbe()
    {
        var ep = GetActiveGameServerEndpoint();
        if (ep is null) return;
        _ = Task.Run(async () =>
        {
            try
            {
                var rtt = await ProbeGameServerTcpRttAsync(ep.Value.RemoteIp, ep.Value.RemotePort, _watchdogCts.Token);
                if (rtt.HasValue)
                {
                    lock (_pingLock)
                    {
                        RecordDirectGameTcpPingLocked(rtt.Value, DateTime.UtcNow);
                    }
                }
            }
            catch { }
        });
    }

    private async Task RunDirectGamePingLoopAsync(CancellationToken ct)
    {
        try { await Task.Delay(500, ct); } catch { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(8));
        try
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var ep = GetActiveGameServerEndpoint();
                    if (ep is not null)
                    {
                        var rtt = await ProbeGameServerTcpRttAsync(ep.Value.RemoteIp, ep.Value.RemotePort, ct);
                        if (rtt.HasValue)
                        {
                            lock (_pingLock)
                            {
                                RecordDirectGameTcpPingLocked(rtt.Value, DateTime.UtcNow);
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Best-effort ping probe
                }

                if (!await timer.WaitForNextTickAsync(ct))
                    break;
            }
        }
        catch (OperationCanceledException) { }
    }

    private static async Task<int?> ProbeGameServerTcpRttAsync(string ipStr, int port, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ipStr) || port <= 0 || !IPAddress.TryParse(ipStr.Trim(), out var targetIp))
            return null;

        // 4 sequential TCP SYN-ACK probes: discard cold 1st probe (ARP/route warm-up), median of warm probes 2..4!
        var rawSamples = new List<int>(4);
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0)
            {
                try { await Task.Delay(15, ct); }
                catch (OperationCanceledException) { return null; }
            }

            try
            {
                using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                probeCts.CancelAfter(700);
                using var client = new TcpClient(targetIp.AddressFamily);
                client.NoDelay = true;
                var sw = Stopwatch.StartNew();
                await client.ConnectAsync(targetIp, port, probeCts.Token);
                sw.Stop();
                rawSamples.Add(Math.Max(1, (int)Math.Round(sw.Elapsed.TotalMilliseconds)));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return null;
            }
            catch
            {
                if (attempt == 0 && rawSamples.Count == 0)
                    return null;
            }
        }

        if (rawSamples.Count == 0)
            return null;

        var samples = rawSamples.Count >= 3 ? rawSamples.Skip(1).ToList() : rawSamples;
        samples.Sort();

        if (samples.Count >= 3)
        {
            if (samples[1] > samples[0] * 2.2 && samples[1] - samples[0] > 25)
                return samples[0];
            return samples[1];
        }

        if (samples.Count == 2)
        {
            if (samples[1] > samples[0] * 2.2 && samples[1] - samples[0] > 25)
                return samples[0];
            return (samples[0] + samples[1]) / 2;
        }

        return samples[0];
    }

    private void RecordDirectGameTcpPingLocked(int rawMedianMs, DateTime nowUtc)
    {
        int clamped = Math.Clamp(rawMedianMs, 1, 2000);
        if (!_directGameTcpPingMs.HasValue || (nowUtc - _lastDirectGameTcpPingUtc).TotalMinutes > 3)
        {
            _directGameTcpPingMs = clamped;
            _directPingConsecutiveSpikes = 0;
            _lastDirectGameTcpPingUtc = nowUtc;
            return;
        }

        int prev = _directGameTcpPingMs.Value;
        int spikeThreshold = Math.Max(prev * 3, prev + 80);
        if (clamped > spikeThreshold)
        {
            _directPingConsecutiveSpikes++;
            if (_directPingConsecutiveSpikes < 2)
            {
                // Reject isolated single-cycle spike
                _lastDirectGameTcpPingUtc = nowUtc;
                return;
            }
            _directGameTcpPingMs = Math.Max(1, (int)Math.Round(prev * 0.30 + clamped * 0.70));
            _directPingConsecutiveSpikes = 0;
            _lastDirectGameTcpPingUtc = nowUtc;
            return;
        }

        _directPingConsecutiveSpikes = 0;
        _directGameTcpPingMs = Math.Max(1, (int)Math.Round(prev * 0.35 + clamped * 0.65));
        _lastDirectGameTcpPingUtc = nowUtc;
    }

    public void SetMeasuredTcpPingMs(int rttMs)
    {
        if (rttMs is < 1 or > 2000)
            return;

        lock (_pingLock)
        {
            _measuredTcpPingMs = rttMs;
            _lastMeasuredTcpPingUtc = DateTime.UtcNow;
        }
    }

    public int? GetLiveInGamePingMs()
    {
        var nowUtc = DateTime.UtcNow;

        // Priority 1: Direct 4-sample warm TCP SYN-ACK median to the active AION2.exe world server (IP:13328)
        // (immune to lobby port 13700, regional web fallback, UE5 server tick, and pcap buffer inflation!)
        lock (_pingLock)
        {
            if (_directGameTcpPingMs is >= 1 and <= 2000 &&
                _lastDirectGameTcpPingUtc != DateTime.MinValue &&
                (nowUtc - _lastDirectGameTcpPingUtc).TotalSeconds <= 45.0)
            {
                return _directGameTcpPingMs.Value;
            }

            // Priority 2: Armory-measured regional TCP RTT fallback (when AION2.exe world endpoint isn't open yet)
            if (_measuredTcpPingMs is >= 1 and <= 2000 &&
                _lastMeasuredTcpPingUtc != DateTime.MinValue &&
                (nowUtc - _lastMeasuredTcpPingUtc).TotalSeconds <= 60.0)
            {
                return _measuredTcpPingMs.Value;
            }
        }

        bool captureRunning;
        lock (_stateLock)
        {
            captureRunning = _active && _mode == "npcap";
        }
        if (!captureRunning)
            return null;

        // Priority 3: In-game 0x3603 / heartbeat packet RTT fallback (only if direct TCP probes were blocked)
        lock (_pingLock)
        {
            if (_liveGamePingMs is >= 1 and <= 2000 &&
                _lastLiveGamePingUtc != DateTime.MinValue &&
                (nowUtc - _lastLiveGamePingUtc).TotalSeconds <= 45.0)
            {
                return _liveGamePingMs.Value;
            }
            return null;
        }
    }

    private static bool WithinTolerance(long a, long b, long tolerance)
    {
        ulong diff = a >= b ? unchecked((ulong)(a - b)) : unchecked((ulong)(b - a));
        return diff <= (ulong)tolerance;
    }

    private void ResetLivePingTracker()
    {
        lock (_pingLock)
        {
            _pingRequestTimestampsMs.Clear();
            _seenPingResponseTimestamps.Clear();
            _pingMedianWindow.Clear();
            _pendingHighPingSamples.Clear();
            _consecutiveHighPingSamples = 0;
            _pingClockOffsetMs = null;
            _prevPingCandidateOffsets.Clear();
            _liveGamePingMs = null;
            _lastLiveGamePingUtc = DateTime.MinValue;
            _lastDirectPingResponseUtc = DateTime.MinValue;
        }
    }

    private void RecordClientPingRequest(ReadOnlySpan<byte> payload, long capturedUnixMs)
    {
        if (!IsClientPingRequestPayload(payload))
            return;

        lock (_pingLock)
        {
            PruneOldPingRequestsLocked(capturedUnixMs);
            _pingRequestTimestampsMs.Enqueue(capturedUnixMs);
            while (_pingRequestTimestampsMs.Count > 16)
                _pingRequestTimestampsMs.Dequeue();
        }
    }

    private void PruneOldPingRequestsLocked(long nowUnixMs)
    {
        while (_pingRequestTimestampsMs.Count > 0 && nowUnixMs - _pingRequestTimestampsMs.Peek() > 10_000)
            _pingRequestTimestampsMs.Dequeue();
    }

    private static bool IsClientPingRequestPayload(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return false;

        // Direct 12..13 byte C2S ping request packet
        if (data.Length is 12 or 13)
            return true;

        // Relay-wrapped ping requests: 05 23 0C 0F or 05 23 0D 10
        for (int i = 0; i + 4 <= data.Length; i++)
        {
            if (data[i] == 0x05 && data[i + 1] == 0x23 &&
                ((data[i + 2] == 0x0C && data[i + 3] == 0x0F) ||
                 (data[i + 2] == 0x0D && data[i + 3] == 0x10)))
            {
                return true;
            }
        }

        // Coalesced cleanly framed C2S payload containing a 12..13 byte ping request frame
        int offset = 0;
        bool found = false;
        while (offset < data.Length)
        {
            uint val = 0;
            int shift = 0;
            int varintLen = 0;
            int max = Math.Min(data.Length - offset, 5);
            bool complete = false;
            for (int i = 0; i < max; i++)
            {
                byte b = data[offset + i];
                val |= (uint)(b & 0x7F) << shift;
                varintLen = i + 1;
                if ((b & 0x80) == 0) { complete = true; break; }
                shift += 7;
            }
            if (!complete || varintLen <= 0)
                return false;

            long size = (long)val + varintLen - 4;
            if (size < varintLen || size <= 0 || size > data.Length - offset)
                return false;

            if (size is 12 or 13)
                found = true;

            offset += (int)size;
        }
        return found;
    }

    private (int MobCode, string BossName)? TryClaimFieldBossKillLocked(ulong entityId, int mobCode)
    {
        if (entityId == 0 || mobCode <= 0)
            return null;
        if (!_catalog.IsTrackedFieldOrWorldBoss(mobCode, out var bossName))
            return null;

        var now = DateTime.UtcNow;
        if (_recentFieldBossKills.TryGetValue(entityId, out var prevKillUtc) &&
            (now - prevKillUtc).TotalSeconds < 30.0)
        {
            return null;
        }

        _recentFieldBossKills[entityId] = now;
        if (_recentFieldBossKills.Count > 128)
        {
            var stale = _recentFieldBossKills
                .Where(kv => (now - kv.Value).TotalMinutes > 5)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var k in stale) _recentFieldBossKills.Remove(k);
            if (_recentFieldBossKills.Count > 256)
                _recentFieldBossKills.Clear();
        }

        return (mobCode, bossName);
    }

    private void SafeInvokeFieldBossKilled(int mobCode, string bossName)
    {
        var handler = FieldBossKilled;
        if (handler is null) return;
        foreach (var d in handler.GetInvocationList())
        {
            try
            {
                ((Action<int, string>)d).Invoke(mobCode, bossName);
            }
            catch
            {
                // Isolate subscriber exceptions
            }
        }
    }

    /// <summary>
    /// Claims a live boss or classified dungeon/event kill with per-entity AND per-(activity, label)
    /// deduplication so one kill fires ActivityObserved exactly once (never on every hit or duplicate death/HP=0 packet).
    /// </summary>
    private (string ActivityType, string DetailLabel)? TryClaimBossOrActivityKill(
        ulong entityId,
        int mobCode,
        string? mobName,
        bool isBoss,
        bool isDummy)
    {
        if (isDummy || Aion2CatalogService.IsDummyMobName(mobName))
            return null;

        string trackedBossName = "";
        bool isTrackedFieldBoss = mobCode > 0 && _catalog.IsTrackedFieldOrWorldBoss(mobCode, out trackedBossName);
        var effectiveName = isTrackedFieldBoss && string.IsNullOrWhiteSpace(mobName)
            ? trackedBossName
            : (mobName ?? "").Trim();

        var activityType = isTrackedFieldBoss
            ? "fieldboss"
            : _catalog.ClassifyActivityFromMob(mobCode, effectiveName);

        if (string.IsNullOrWhiteSpace(activityType))
            return null;

        // Only count real bosses or special non-boss event targets (Hidden Cube, Shugo, Dimensional)
        // so killing random dungeon trash mobs before the boss does not falsely count as a dungeon clear!
        bool allowNonBoss = activityType is "hiddencube" or "shugo" or "dimensional";
        if (!isBoss && !isTrackedFieldBoss && !allowNonBoss)
            return null;

        var now = DateTime.UtcNow;
        lock (_activityDedupeLock)
        {
            if (entityId != 0)
            {
                if (_claimedActivityKillEntities.TryGetValue(entityId, out var prevEntityUtc) &&
                    (now - prevEntityUtc).TotalMinutes < 10.0)
                {
                    return null;
                }
                _claimedActivityKillEntities[entityId] = now;
                if (_claimedActivityKillEntities.Count > 256)
                {
                    var staleEnt = _claimedActivityKillEntities
                        .Where(kv => (now - kv.Value).TotalMinutes > 15)
                        .Select(kv => kv.Key)
                        .ToList();
                    foreach (var k in staleEnt) _claimedActivityKillEntities.Remove(k);
                }
            }
        }

        var detail = string.IsNullOrWhiteSpace(effectiveName) ? activityType : effectiveName;
        int cooldown = activityType is "shugo" or "dimensional" ? 600 : 90;
        var dedupeLabel = activityType is "shugo" or "dimensional" ? activityType : detail;
        if (!TryClaimActivityEmission(activityType, dedupeLabel, cooldown))
            return null;

        return (activityType, detail);
    }

    private bool TryClaimActivityEmission(string activityType, string? label, int cooldownSeconds)
    {
        if (string.IsNullOrWhiteSpace(activityType))
            return false;

        var key = $"{activityType.Trim().ToLowerInvariant()}:{(label ?? "").Trim().ToLowerInvariant()}";
        var now = DateTime.UtcNow;
        lock (_activityDedupeLock)
        {
            if (_recentActivityObserved.TryGetValue(key, out var prevUtc) &&
                (now - prevUtc).TotalSeconds < cooldownSeconds)
            {
                return false;
            }
            _recentActivityObserved[key] = now;
            if (_recentActivityObserved.Count > 256)
            {
                var stale = _recentActivityObserved
                    .Where(kv => (now - kv.Value).TotalMinutes > 20)
                    .Select(kv => kv.Key)
                    .ToList();
                foreach (var k in stale) _recentActivityObserved.Remove(k);
                if (_recentActivityObserved.Count > 512)
                    _recentActivityObserved.Clear();
            }
        }
        return true;
    }

    private void SafeInvokeActivityObserved(string activityType, string detailLabel)
    {
        var handler = ActivityObserved;
        if (handler is null) return;
        foreach (var d in handler.GetInvocationList())
        {
            try
            {
                ((Action<string, string>)d).Invoke(activityType, detailLabel);
            }
            catch
            {
                // Isolate subscriber exceptions
            }
        }
    }

    private static string ClassifyLootRarityByItemId(uint itemId)
    {
        int prefix = (int)(itemId / 100_000_000);
        return prefix switch
        {
            1 or 2 => "Heroic",   // Gear / Weapons / Armor
            5 => "Unique",        // Manastones / Special crystals / Pet souls
            6 or 9 => "Special",  // Gatherables / Enhance stones / Consumables
            _ => "Unique"
        };
    }

    private string ResolveLootIconUrl(uint itemId, string? itemName, string? rarity)
    {
        int prefix = itemId > 0 ? (int)(itemId / 100_000_000) : 0;
        var lower = (itemName ?? "").ToLowerInvariant();
        if (prefix == 5 ||
            lower.Contains("godstone") ||
            lower.Contains("theostone") ||
            lower.Contains("manastone") ||
            lower.Contains("crystal") ||
            lower.Contains("relic"))
        {
            return _catalog.GetSkillIconUrl(30010001);
        }
        return "";
    }

    private static bool IsHiddenCubeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var lower = name.Trim().ToLowerInvariant();
        return lower.Contains("hidden cube") ||
               lower.Contains("aether cube") ||
               lower.Contains("mysterious cube") ||
               lower.Contains("cube") ||
               lower.Contains("würfel") ||
               lower.Contains("hidden chest") ||
               lower.Contains("treasure chest") ||
               lower.Contains("schatztruhe");
    }

    private void RequestImmediateTelemetryBroadcast()
    {
        long nowTick = Environment.TickCount64;
        long prevTick = Interlocked.Read(ref _lastImmediateTelemetryBroadcastTickMs);
        if (nowTick - prevTick < 200)
            return;
        if (Interlocked.CompareExchange(ref _lastImmediateTelemetryBroadcastTickMs, nowTick, prevTick) != prevTick)
            return;

        if (_subscribers.IsEmpty)
            return;

        try
        {
            Broadcast(GetSnapshot());
        }
        catch { }
    }

    public void OnSkillCast(Aion2SkillCastEvent ev)
    {
        bool shouldPush = false;
        lock (_stateLock)
        {
            var castUtc = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;
            if (ev.ActorId != 0)
                _entityLastActionUtc[ev.ActorId] = castUtc;

            string? resolvedClass = !string.IsNullOrWhiteSpace(ev.ClassName)
                ? ev.ClassName
                : _catalog.GetClassBySkillCode(ev.SkillCode);

            // Provisional self-entity binding from skill cast if 0x3633 was missed
            if (_selfEntityId == 0 &&
                ev.ActorId != 0 &&
                !_mobs.ContainsKey(ev.ActorId) &&
                !string.IsNullOrWhiteSpace(_detectedSelfName) &&
                !string.IsNullOrWhiteSpace(_detectedSelfClass) &&
                !HasRealPlayerNameLocked(ev.ActorId) &&
                string.Equals(resolvedClass, _detectedSelfClass, StringComparison.OrdinalIgnoreCase))
            {
                bool anotherSameClass = _combatants.Values.Any(c =>
                    !string.Equals(c.Id, $"ent-{ev.ActorId}", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(c.ClassName, _detectedSelfClass, StringComparison.OrdinalIgnoreCase));
                if (!anotherSameClass)
                {
                    _selfEntityId = ev.ActorId;
                    _selfEntityIdProvisional = true;
                    RegisterKnownPlayerLocked(ev.ActorId, _detectedSelfClass, _detectedSelfName, _detectedSelfServerId, isSelf: true, _detectedSelfCombatPower);
                }
            }

            bool isSelf = ev.ActorId == _selfEntityId && _selfEntityId != 0;

            if (!string.IsNullOrWhiteSpace(resolvedClass) && !_mobs.ContainsKey(ev.ActorId))
                RegisterKnownPlayerLocked(ev.ActorId, resolvedClass);

            if (isSelf && !string.IsNullOrWhiteSpace(resolvedClass))
                _detectedSelfClass = resolvedClass;

            if (isSelf && ev.TargetId != 0 && ev.TargetId != _selfEntityId)
            {
                _currentTargetEntityId = ev.TargetId;
                _currentTargetDeadUtc = DateTime.MinValue;
            }

            if (isSelf && ev.SkillCode > 0)
            {
                RecordActionBarCooldownLocked(
                    ev.SkillCode,
                    ev.SkillName,
                    ev.SkillIconUrl,
                    EstimateSkillCooldownSeconds(ev.SkillCode, ev.SkillName),
                    castUtc);
                shouldPush = true;
            }

            string actorName = isSelf && !string.IsNullOrWhiteSpace(_detectedSelfName)
                ? _detectedSelfName
                : _entityPlayers.TryGetValue(ev.ActorId, out var p)
                    ? p.Name
                    : !string.IsNullOrWhiteSpace(resolvedClass)
                        ? $"{resolvedClass} #{ev.ActorId % 10000}"
                        : $"Player #{ev.ActorId % 10000}";

            _recentSkillCasts.AddFirst(new RecentSkillCastDto
            {
                ActorId = ev.ActorId,
                ActorName = actorName,
                IsSelf = isSelf,
                TargetId = ev.TargetId,
                SkillCode = ev.SkillCode,
                SkillName = ev.SkillName,
                ClassName = resolvedClass ?? "",
                SkillIconUrl = ev.SkillIconUrl,
                TimestampUtc = castUtc.ToString("O")
            });

            while (_recentSkillCasts.Count > 24)
                _recentSkillCasts.RemoveLast();
        }

        SafeInvoke(SkillCastObserved, ev);
        if (shouldPush)
            RequestImmediateTelemetryBroadcast();
    }

    public void OnBuffEffect(Aion2BuffEffectEvent ev)
    {
        lock (_stateLock)
        {
            var nowUtc = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;
            PruneExpiredBuffsLocked(nowUtc);

            if (ev.SourceId != 0)
                _entityLastActionUtc[ev.SourceId] = nowUtc;
            if (ev.TargetId != 0)
                _entityLastActionUtc[ev.TargetId] = nowUtc;

            bool isSelfTarget = (ev.TargetId == _selfEntityId && _selfEntityId != 0) ||
                                (_entityPlayers.TryGetValue(ev.TargetId, out var tpSelf) && tpSelf.IsSelf);
            string targetName = isSelfTarget && !string.IsNullOrWhiteSpace(_detectedSelfName)
                ? _detectedSelfName
                : _entityPlayers.TryGetValue(ev.TargetId, out var p)
                    ? p.Name
                    : _mobs.TryGetValue(ev.TargetId, out var m)
                        ? m.Name
                        : $"Entity #{ev.TargetId % 10000}";

            int clampedDurMs = Math.Clamp(ev.DurationMs, 500, 300_000);

            _activeBuffs[(ev.TargetId, ev.SkillCode)] = new ActiveBuffDto
            {
                TargetId = ev.TargetId,
                TargetName = targetName,
                IsSelfTarget = isSelfTarget,
                SourceId = ev.SourceId,
                SkillCode = ev.SkillCode,
                SkillName = ev.SkillName,
                SkillIconUrl = ev.SkillIconUrl,
                DurationMs = clampedDurMs,
                Stacks = Math.Max(1, ev.Stacks),
                IsDebuff = ev.IsDebuff,
                IsLossOfControl = ev.IsLossOfControl,
                AppliedUtc = nowUtc.ToString("O"),
                ExpiresUtc = nowUtc.AddMilliseconds(clampedDurMs).ToString("O")
            };
        }

        SafeInvoke(BuffEffectObserved, ev);
        RequestImmediateTelemetryBroadcast();
    }

    public void OnBuffRemoved(Aion2BuffRemovedEvent ev)
    {
        bool removed;
        lock (_stateLock)
        {
            removed = _activeBuffs.Remove((ev.TargetId, ev.SkillCode));
        }

        SafeInvoke(BuffRemovedObserved, ev);
        if (removed)
            RequestImmediateTelemetryBroadcast();
    }

    public void OnPartyInfo(Aion2PartyInfoEvent ev)
    {
        lock (_stateLock)
        {
            var nowUtc = ev.TimestampUtc == default ? DateTime.UtcNow : ev.TimestampUtc;

            if (ev.IsReadyCheckPacket)
            {
                _readyCheckActiveUtc = nowUtc;
                foreach (var m in ev.Members)
                {
                    if (m.EntityId != 0)
                        _entityLastActionUtc[m.EntityId] = nowUtc;
                    if (m.IsReady.HasValue)
                    {
                        if (m.EntityId != 0)
                            _partyReadyByEntity[m.EntityId] = m.IsReady.Value;
                        if (!string.IsNullOrWhiteSpace(m.Name))
                            _partyReadyByName[m.Name] = m.IsReady.Value;
                    }
                }
            }
            else
            {
                _partyMembers = ev.Members.Select(m =>
                {
                    bool isSelfMember = (m.EntityId != 0 && m.EntityId == _selfEntityId) ||
                                        (!string.IsNullOrWhiteSpace(_detectedSelfName) &&
                                         string.Equals(m.Name, _detectedSelfName, StringComparison.OrdinalIgnoreCase));
                    if (m.EntityId != 0)
                        _entityLastActionUtc[m.EntityId] = nowUtc;
                    if (m.IsReady.HasValue)
                    {
                        if (m.EntityId != 0) _partyReadyByEntity[m.EntityId] = m.IsReady.Value;
                        if (!string.IsNullOrWhiteSpace(m.Name)) _partyReadyByName[m.Name] = m.IsReady.Value;
                    }
                    return new PartyMemberTelemetryDto
                    {
                        EntityId = m.EntityId,
                        Name = m.Name,
                        ClassName = m.ClassName ?? "",
                        ClassIconUrl = _catalog.GetClassIconPath(m.ClassName),
                        Role = ResolveRole(m.ClassName ?? ""),
                        ServerId = m.ServerId,
                        IsLeader = m.IsLeader,
                        IsSelf = isSelfMember,
                        IsReady = m.IsReady ?? true,
                        LastSeenUtc = nowUtc.ToString("O")
                    };
                }).ToList();

                foreach (var m in ev.Members)
                {
                    bool isSelfMember = (m.EntityId != 0 && m.EntityId == _selfEntityId) ||
                                        (!string.IsNullOrWhiteSpace(_detectedSelfName) &&
                                         string.Equals(m.Name, _detectedSelfName, StringComparison.OrdinalIgnoreCase));
                    if (isSelfMember && m.EntityId > 0)
                    {
                        _selfEntityId = m.EntityId;
                        _selfEntityIdProvisional = false;
                    }

                    if (m.EntityId > 0)
                    {
                        RegisterKnownPlayerLocked(m.EntityId, m.ClassName, m.Name, m.ServerId, isSelfMember);
                        if (_combatants.TryGetValue($"ent-{m.EntityId}", out var existing))
                        {
                            existing.UpdateIdentity(m.Name, isSelfMember);
                            if (!string.IsNullOrWhiteSpace(m.ClassName))
                                existing.UpdateClass(m.ClassName, ResolveRole(m.ClassName));
                        }
                    }
                }

                // Backfill any unnamed placeholder combatants ("Templar #2273") using unique party-member class match
                foreach (var combatant in _combatants.Values)
                {
                    if (IsPlaceholderName(combatant.Name) &&
                        !string.IsNullOrWhiteSpace(combatant.ClassName) &&
                        TryResolveUniquePartyMemberNameLocked(combatant.ClassName, out var partyName))
                    {
                        bool isSelfMatch = !string.IsNullOrWhiteSpace(_detectedSelfName) &&
                                           string.Equals(partyName, _detectedSelfName, StringComparison.OrdinalIgnoreCase);
                        combatant.UpdateIdentity(partyName, isSelfMatch);
                    }
                }
            }
        }

        SafeInvoke(PartyInfoObserved, ev);
        RequestImmediateTelemetryBroadcast();
    }

    public void OnSocialRosterNamesSpotted(IReadOnlyList<string> candidateNames)
    {
        try
        {
            if (candidateNames is null || candidateNames.Count == 0)
                return;

            var nowUtc = DateTime.UtcNow;
            const int MaxPerInvocation = 80;
            const int MaxPerTenSeconds = 200;
            var dedupCooldown = TimeSpan.FromMinutes(5);
            var fresh = new List<string>(Math.Min(candidateNames.Count, MaxPerInvocation));

            lock (_socialRosterLock)
            {
                while (_recentSocialRosterWindow.Count > 0 &&
                       (nowUtc - _recentSocialRosterWindow.Peek()).TotalSeconds > 10.0)
                {
                    _recentSocialRosterWindow.Dequeue();
                }

                if (_recentSocialRosterNames.Count > 1024)
                {
                    var stale = _recentSocialRosterNames
                        .Where(kv => (nowUtc - kv.Value) > dedupCooldown)
                        .Select(kv => kv.Key)
                        .ToList();
                    foreach (var k in stale)
                        _recentSocialRosterNames.Remove(k);
                    if (_recentSocialRosterNames.Count > 2048)
                        _recentSocialRosterNames.Clear();
                }

                for (int i = 0; i < candidateNames.Count && fresh.Count < MaxPerInvocation; i++)
                {
                    if (_recentSocialRosterWindow.Count >= MaxPerTenSeconds)
                        break;

                    var raw = candidateNames[i];
                    if (string.IsNullOrWhiteSpace(raw))
                        continue;

                    var name = raw.Trim();
                    if (_recentSocialRosterNames.TryGetValue(name, out var lastSeen) &&
                        (nowUtc - lastSeen) < dedupCooldown)
                    {
                        continue;
                    }

                    _recentSocialRosterNames[name] = nowUtc;
                    _recentSocialRosterWindow.Enqueue(nowUtc);
                    fresh.Add(name);
                }
            }

            if (fresh.Count > 0)
            {
                SafeInvoke(SocialRosterNamesSpotted, (IReadOnlyList<string>)fresh);
            }
        }
        catch
        {
            // Never disrupt live packet capture on social roster harvesting
        }
    }

    private void PruneExpiredBuffsLocked(DateTime nowUtc)
    {
        if (_activeBuffs.Count == 0) return;
        List<(ulong, int)>? expired = null;
        foreach (var kv in _activeBuffs)
        {
            if (DateTime.TryParse(kv.Value.ExpiresUtc, out var exp) && exp.ToUniversalTime() <= nowUtc)
            {
                expired ??= new();
                expired.Add(kv.Key);
            }
        }
        if (expired is not null)
        {
            foreach (var k in expired)
                _activeBuffs.Remove(k);
        }

        // Hard cap _activeBuffs in large-scale Abyss zergs (keep self & active target effects first)
        if (_activeBuffs.Count > 512)
        {
            ulong keepTarget = _currentTargetEntityId != 0 ? _currentTargetEntityId : _activeBossEntityId;
            var evict = _activeBuffs
                .Where(kv => !kv.Value.IsSelfTarget && kv.Key.TargetId != keepTarget)
                .OrderBy(kv => kv.Value.ExpiresUtc, StringComparer.Ordinal)
                .Take(_activeBuffs.Count - 256)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var k in evict)
                _activeBuffs.Remove(k);
        }
    }

    // ==================== ENTITY CONTEXT & LIVE TELEMETRY QUERIES ====================

    public ulong GetSelfEntityId()
    {
        lock (_stateLock) { return _selfEntityId; }
    }

    public int GetSelfServerId()
    {
        lock (_stateLock) { return _detectedSelfServerId; }
    }

    public bool IsNpcapActive()
    {
        lock (_stateLock) { return _active && _mode == "npcap"; }
    }

    public bool IsStreamSynchronized()
    {
        lock (_stateLock) { return _streamSynchronized; }
    }

    public string GetActiveMode()
    {
        lock (_stateLock) { return _mode; }
    }

    public bool IsKnownPlayerEntity(ulong entityId)
    {
        if (entityId == 0) return false;
        lock (_stateLock)
        {
            return entityId == _selfEntityId ||
                   _knownPlayerEntities.Contains(entityId) ||
                   _entityPlayers.ContainsKey(entityId);
        }
    }

    public bool IsPartyMember(ulong entityId, string? playerName = null)
    {
        lock (_stateLock)
        {
            foreach (var pm in _partyMembers)
            {
                if (entityId != 0 && pm.EntityId == entityId)
                    return true;
                if (!string.IsNullOrWhiteSpace(playerName) &&
                    string.Equals(pm.Name, playerName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    private void PruneEntityMapsLocked()
    {
        if (_mobs.Count > 4000)
        {
            var keepBoss = _activeBossEntityId;
            var keepTarget = _currentTargetEntityId;
            var toRemove = _mobs.Keys.Where(id => id != keepBoss && id != keepTarget).Take(_mobs.Count - 2000).ToList();
            foreach (var id in toRemove)
                _mobs.Remove(id);
        }
        if (_entityHp.Count > 4000)
        {
            var toRemove = _entityHp.Keys
                .Where(id => id != _selfEntityId && id != _activeBossEntityId && id != _currentTargetEntityId)
                .Take(_entityHp.Count - 2000)
                .ToList();
            foreach (var id in toRemove)
                _entityHp.Remove(id);
        }
        if (_entityPlayers.Count > 4000)
        {
            var toRemove = _entityPlayers.Keys
                .Where(id => id != _selfEntityId && id != _currentTargetEntityId)
                .Take(_entityPlayers.Count - 2000)
                .ToList();
            foreach (var id in toRemove)
            {
                _entityPlayers.Remove(id);
                _entityClasses.Remove(id);
                _entityCombatPower.Remove(id);
            }
        }
        if (_entityClasses.Count > 4000)
        {
            var toRemove = _entityClasses.Keys
                .Where(id => id != _selfEntityId && id != _currentTargetEntityId)
                .Take(_entityClasses.Count - 2000)
                .ToList();
            foreach (var id in toRemove)
                _entityClasses.Remove(id);
        }
        if (_entityCombatPower.Count > 4000)
        {
            var toRemove = _entityCombatPower.Keys
                .Where(id => id != _selfEntityId && id != _currentTargetEntityId)
                .Take(_entityCombatPower.Count - 2000)
                .ToList();
            foreach (var id in toRemove)
                _entityCombatPower.Remove(id);
        }
        if (_knownPlayerEntities.Count > 6000)
        {
            _knownPlayerEntities.Clear();
            if (_selfEntityId != 0) _knownPlayerEntities.Add(_selfEntityId);
            foreach (var id in _entityPlayers.Keys)
                _knownPlayerEntities.Add(id);
        }
        if (_entityLastActionUtc.Count > 4000)
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-15);
            var staleAct = _entityLastActionUtc
                .Where(kv => kv.Key != _selfEntityId && kv.Value < cutoff)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var id in staleAct)
                _entityLastActionUtc.Remove(id);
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
                // Isolate subscriber exceptions so capture / telemetry never crashes
            }
        }
    }

    public int GetKnownPlayerEntitiesCount()
    {
        lock (_stateLock)
        {
            return Math.Max(_knownPlayerEntities.Count, _entityPlayers.Count);
        }
    }

    public string? GetEntityClassName(ulong entityId)
    {
        if (entityId == 0) return null;
        lock (_stateLock)
        {
            return GetEntityClassLocked(entityId);
        }
    }

    private string? GetEntityClassLocked(ulong entityId)
    {
        if (entityId == 0) return null;
        // Training Scarecrow / Dummies & Mobs NEVER get a player class (like Cleric)!
        if (_mobs.TryGetValue(entityId, out var mob))
            return mob.IsDummy ? "Dummy" : "NPC";
        if (entityId == _selfEntityId && !string.IsNullOrWhiteSpace(_detectedSelfClass))
            return _detectedSelfClass;
        if (_entityClasses.TryGetValue(entityId, out var cls) && !string.IsNullOrWhiteSpace(cls))
            return cls;
        if (_entityPlayers.TryGetValue(entityId, out var p) && !string.IsNullOrWhiteSpace(p.ClassName))
            return p.ClassName;
        return null;
    }

    private void RegisterKnownPlayerLocked(
        ulong entityId,
        string? className = null,
        string? playerName = null,
        int serverId = 0,
        bool isSelf = false,
        int combatPower = 0)
    {
        if (entityId == 0) return;

        // NEVER register a known mob / Training Scarecrow as a player entity!
        if (!isSelf && _mobs.ContainsKey(entityId))
            return;

        _knownPlayerEntities.Add(entityId);
        if (!string.IsNullOrWhiteSpace(className))
            _entityClasses[entityId] = className;
        if (combatPower > 0)
            _entityCombatPower[entityId] = combatPower;

        if (_entityPlayers.TryGetValue(entityId, out var existing))
        {
            var mergedName = !string.IsNullOrWhiteSpace(playerName) ? playerName : existing.Name;
            var mergedClass = !string.IsNullOrWhiteSpace(className) ? className : existing.ClassName;
            var mergedSrv = serverId > 0 ? serverId : existing.ServerId;
            var mergedSelf = isSelf || existing.IsSelf;
            _entityPlayers[entityId] = (mergedName, mergedClass, mergedSrv, mergedSelf);
        }
        else if (!string.IsNullOrWhiteSpace(playerName) || !string.IsNullOrWhiteSpace(className) || isSelf)
        {
            var fallbackName = !string.IsNullOrWhiteSpace(playerName)
                ? playerName
                : isSelf && !string.IsNullOrWhiteSpace(_detectedSelfName)
                    ? _detectedSelfName
                    : $"{(string.IsNullOrWhiteSpace(className) ? "Player" : className)} #{entityId % 10000}";
            _entityPlayers[entityId] = (fallbackName, className, serverId, isSelf);
        }

        if (_entityPlayers.Count > 4000 || _entityClasses.Count > 4000 || _entityCombatPower.Count > 4000 || _knownPlayerEntities.Count > 6000)
            PruneEntityMapsLocked();
    }

    private void RecordDamageNumberLocked(
        int skillCode,
        string skillName,
        string iconUrl,
        long amount,
        bool isCrit,
        bool isDouble,
        bool isMulti,
        bool isHeal,
        string sourceName,
        string targetName,
        long timestampMs)
    {
        var resolvedIcon = !string.IsNullOrWhiteSpace(iconUrl)
            ? iconUrl
            : (skillCode > 0 ? _catalog.GetSkillIconUrl(skillCode) : _catalog.GetSkillIconUrlByName(skillName));
        _recentDamageNumbers.AddFirst(new DamageNumberDto
        {
            SkillCode = skillCode,
            Skill = skillName,
            SkillIconUrl = resolvedIcon,
            Amount = amount,
            IsCrit = isCrit,
            IsDouble = isDouble,
            IsMulti = isMulti,
            IsHeal = isHeal,
            SourceName = sourceName,
            TargetName = targetName,
            TimestampMs = timestampMs
        });
        while (_recentDamageNumbers.Count > 12)
            _recentDamageNumbers.RemoveLast();
    }

    private void RecordActionBarCooldownLocked(
        int skillCode,
        string skillName,
        string iconUrl,
        double cooldownSeconds,
        DateTime castUtc)
    {
        if (skillCode <= 0) return;
        _actionBarCooldowns[skillCode] = new ActionBarCooldownState(skillCode, skillName, iconUrl, cooldownSeconds, castUtc);
        if (_actionBarCooldowns.Count > 16)
        {
            var oldest = _actionBarCooldowns.OrderBy(kv => kv.Value.CastUtc).First().Key;
            _actionBarCooldowns.Remove(oldest);
        }
    }

    private void RecordSkillPopupLocked(
        int skillCode,
        string skillName,
        string iconUrl,
        string tag,
        long amount,
        bool isCrit,
        bool isTheostone,
        long timestampMs)
    {
        _recentSkillPopups.AddFirst(new SkillPopupDto
        {
            Id = "pop-" + Guid.NewGuid().ToString("N")[..6],
            SkillCode = skillCode,
            SkillName = skillName,
            IconUrl = iconUrl,
            Tag = tag,
            Amount = amount,
            IsCrit = isCrit,
            IsTheostone = isTheostone,
            TimestampMs = timestampMs
        });
        while (_recentSkillPopups.Count > 10)
            _recentSkillPopups.RemoveLast();
    }

    private static double EstimateSkillCooldownSeconds(int skillCode, string skillName)
    {
        var lower = (skillName ?? "").ToLowerInvariant();
        if (lower.Contains("meteor") || lower.Contains("wisdom") || lower.Contains("quickness") || lower.Contains("aegis") || lower.Contains("armor"))
            return 24.0;
        if (lower.Contains("storm") || lower.Contains("ambush") || lower.Contains("fist of") || lower.Contains("ruin") || lower.Contains("snipe"))
            return 12.0;
        if (lower.Contains("fusion") || lower.Contains("cleave") || lower.Contains("heart shot") || lower.Contains("blight"))
            return 8.0;
        return (skillCode % 5) switch
        {
            0 => 10.0,
            1 => 6.0,
            2 => 14.0,
            3 => 8.0,
            _ => 4.5
        };
    }

    private void SeedSimulatedTelemetryLocked()
    {
        var nowUtc = DateTime.UtcNow;
        ulong selfSimId = 90001;

        _partyMembers = new List<PartyMemberTelemetryDto>();
        for (int i = 0; i < SimProfiles.Length; i++)
        {
            var p = SimProfiles[i];
            ulong eid = (ulong)(90001 + i);
            long maxHp = p.Role == "Tank" ? 96_000 : p.Role == "Healer" ? 69_000 : 74_200;
            long curHp = (long)(maxHp * (0.86 + (i % 3) * 0.04));
            _entityHp[eid] = (curHp, maxHp);
            _entityPlayers[eid] = (p.Name, p.ClassName, 1001, p.IsSelf);
            _entityClasses[eid] = p.ClassName;
            _entityCombatPower[eid] = 165_000 + (9 - i) * 3_400;

            _partyMembers.Add(new PartyMemberTelemetryDto
            {
                EntityId = eid,
                Name = p.Name,
                ClassName = p.ClassName,
                ClassIconUrl = _catalog.GetClassIconPath(p.ClassName),
                ServerId = 1001,
                IsLeader = i == 0,
                IsSelf = p.IsSelf
            });
        }

        // Seed self buffs + class stacks + target debuffs
        _activeBuffs[(selfSimId, 15210000)] = new ActiveBuffDto
        {
            TargetId = selfSimId,
            TargetName = "Du (Main)",
            IsSelfTarget = true,
            SourceId = selfSimId,
            SkillCode = 15210000,
            SkillName = "Boon of Quickness",
            SkillIconUrl = _catalog.GetSkillIconUrl(15210000),
            DurationMs = 30_000,
            Stacks = 1,
            IsDebuff = false,
            IsLossOfControl = false,
            AppliedUtc = nowUtc.ToString("O"),
            ExpiresUtc = nowUtc.AddSeconds(26).ToString("O")
        };
        _activeBuffs[(selfSimId, 15250000)] = new ActiveBuffDto
        {
            TargetId = selfSimId,
            TargetName = "Du (Main)",
            IsSelfTarget = true,
            SourceId = selfSimId,
            SkillCode = 15250000,
            SkillName = "Vaizel's Wisdom",
            SkillIconUrl = _catalog.GetSkillIconUrl(15250000),
            DurationMs = 20_000,
            Stacks = 4,
            IsDebuff = false,
            IsLossOfControl = false,
            AppliedUtc = nowUtc.ToString("O"),
            ExpiresUtc = nowUtc.AddSeconds(18).ToString("O")
        };
        _activeBuffs[(selfSimId, 18190000)] = new ActiveBuffDto
        {
            TargetId = selfSimId,
            TargetName = "Du (Main)",
            IsSelfTarget = true,
            SourceId = 90008,
            SkillCode = 18190000,
            SkillName = "Mantra of Victory",
            SkillIconUrl = _catalog.GetSkillIconUrl(18190000),
            DurationMs = 60_000,
            Stacks = 3,
            IsDebuff = false,
            IsLossOfControl = false,
            AppliedUtc = nowUtc.ToString("O"),
            ExpiresUtc = nowUtc.AddSeconds(52).ToString("O")
        };

        // Target debuffs on Boss
        _activeBuffs[(_activeBossEntityId, 16080000)] = new ActiveBuffDto
        {
            TargetId = _activeBossEntityId,
            TargetName = _encounterName,
            IsSelfTarget = false,
            SourceId = 90004,
            SkillCode = 16080000,
            SkillName = "Infernal Blight",
            SkillIconUrl = _catalog.GetSkillIconUrl(16080000),
            DurationMs = 18_000,
            Stacks = 2,
            IsDebuff = true,
            IsLossOfControl = false,
            AppliedUtc = nowUtc.ToString("O"),
            ExpiresUtc = nowUtc.AddSeconds(16).ToString("O")
        };
        _activeBuffs[(_activeBossEntityId, 15060000)] = new ActiveBuffDto
        {
            TargetId = _activeBossEntityId,
            TargetName = _encounterName,
            IsSelfTarget = false,
            SourceId = selfSimId,
            SkillCode = 15060000,
            SkillName = "Flame Fusion Burn",
            SkillIconUrl = _catalog.GetSkillIconUrl(15060000),
            DurationMs = 14_000,
            Stacks = 1,
            IsDebuff = true,
            IsLossOfControl = false,
            AppliedUtc = nowUtc.ToString("O"),
            ExpiresUtc = nowUtc.AddSeconds(12).ToString("O")
        };

        _simLootPopups.AddFirst(new LootPopupTelemetryDto
        {
            Id = "sim-loot-1",
            ItemName = "Abyssal Relic Shard",
            IconUrl = ResolveLootIconUrl(0, "Abyssal Relic Shard", "Heroic"),
            Rarity = "Heroic",
            Quantity = 2,
            EstimatedKinah = 450_000,
            Source = _encounterName,
            TimestampUtc = nowUtc.ToString("O")
        });

        _hiddenCubeAlert = new HiddenCubeAlertDto
        {
            Active = false,
            Zone = "Reshanta / Abyssal Forge",
            Hint = "Scanning for Hidden Cubes...",
            DistanceMeters = 0,
            DetectedAtUtc = ""
        };
    }

    private void UpdateSimulatedTelemetryTickLocked(Random rng, DateTime nowUtc, string nowStr)
    {
        ulong selfSimId = 90001;

        // Smooth stamina & flight time updates
        _playerStaminaCurrent = Math.Clamp(_playerStaminaCurrent + (rng.NextDouble() * 14.0 - 6.5), 28.0, _playerStaminaMax);
        _flightTimeSeconds = Math.Clamp(_flightTimeSeconds + (rng.NextDouble() * 4.0 - 1.8), 18.0, _flightTimeMaxSeconds);

        // Fluctuate party HP realistically
        foreach (var pm in _partyMembers)
        {
            if (!_entityHp.TryGetValue(pm.EntityId, out var hp)) continue;
            long delta = rng.Next(-4200, 4800);
            long nextHp = Math.Clamp(hp.Current + delta, (long)(hp.Max * 0.35), hp.Max);
            _entityHp[pm.EntityId] = (nextHp, hp.Max);
            if (pm.IsSelf)
            {
                _playerCurrentHp = nextHp;
                _playerMaxHp = hp.Max;
            }
        }

        // Periodic boss attack hitting self (Damage Taken + Death Recap)
        if (_simTickCounter % 3 == 0)
        {
            long incomingDmg = rng.Next(2400, 7900);
            bool incomingCrit = rng.NextDouble() < 0.2;
            string bossSkill = (_simTickCounter % 6 == 0) ? "Aether Shockwave" : "Void Cleave";
            _damageTakenTotal += incomingDmg;
            _playerCurrentHp = Math.Max((long)(_playerMaxHp * 0.25), _playerCurrentHp - incomingDmg);
            _entityHp[selfSimId] = (_playerCurrentHp, _playerMaxHp);

            _damageTakenRecap.AddFirst(new DamageTakenEntryDto
            {
                TimestampUtc = nowUtc.ToString("O"),
                Timestamp = nowStr,
                SourceId = _activeBossEntityId,
                SourceName = _encounterName,
                TargetId = selfSimId,
                TargetName = "Du (Main)",
                SkillCode = 19060000,
                SkillName = bossSkill,
                SkillIconUrl = _catalog.GetSkillIconUrl(19060000),
                Amount = incomingDmg,
                IsCrit = incomingCrit,
                IsDot = false
            });
            while (_damageTakenRecap.Count > 30)
                _damageTakenRecap.RemoveLast();
        }

        // Refresh self class stacks & buffs every 5 seconds
        if (_simTickCounter % 10 == 0)
        {
            int stacks = (_simTickCounter / 10) % 5 + 1;
            _activeBuffs[(selfSimId, 15250000)] = new ActiveBuffDto
            {
                TargetId = selfSimId,
                TargetName = "Du (Main)",
                IsSelfTarget = true,
                SourceId = selfSimId,
                SkillCode = 15250000,
                SkillName = "Vaizel's Wisdom",
                SkillIconUrl = _catalog.GetSkillIconUrl(15250000),
                DurationMs = 20_000,
                Stacks = stacks,
                IsDebuff = false,
                IsLossOfControl = false,
                AppliedUtc = nowUtc.ToString("O"),
                ExpiresUtc = nowUtc.AddSeconds(18).ToString("O")
            };
            _activeBuffs[(selfSimId, 15210000)] = new ActiveBuffDto
            {
                TargetId = selfSimId,
                TargetName = "Du (Main)",
                IsSelfTarget = true,
                SourceId = selfSimId,
                SkillCode = 15210000,
                SkillName = "Boon of Quickness",
                SkillIconUrl = _catalog.GetSkillIconUrl(15210000),
                DurationMs = 30_000,
                Stacks = 1,
                IsDebuff = false,
                IsLossOfControl = false,
                AppliedUtc = nowUtc.ToString("O"),
                ExpiresUtc = nowUtc.AddSeconds(26).ToString("O")
            };
            _activeBuffs[(_activeBossEntityId, 16080000)] = new ActiveBuffDto
            {
                TargetId = _activeBossEntityId,
                TargetName = _encounterName,
                IsSelfTarget = false,
                SourceId = 90004,
                SkillCode = 16080000,
                SkillName = "Infernal Blight",
                SkillIconUrl = _catalog.GetSkillIconUrl(16080000),
                DurationMs = 18_000,
                Stacks = Math.Min(5, stacks),
                IsDebuff = true,
                IsLossOfControl = false,
                AppliedUtc = nowUtc.ToString("O"),
                ExpiresUtc = nowUtc.AddSeconds(15).ToString("O")
            };
        }

        // Periodic short Loss of Control / Self Debuff & Party Debuff so all widgets visibly animate in Sim
        if (_simTickCounter % 16 == 4)
        {
            _activeBuffs[(selfSimId, 16040000)] = new ActiveBuffDto
            {
                TargetId = selfSimId,
                TargetName = "Du (Main)",
                IsSelfTarget = true,
                SourceId = _activeBossEntityId,
                SkillCode = 16040000,
                SkillName = "Shock Stun",
                SkillIconUrl = _catalog.GetSkillIconUrl(16040000),
                DurationMs = 3_000,
                Stacks = 1,
                IsDebuff = true,
                IsLossOfControl = true,
                AppliedUtc = nowUtc.ToString("O"),
                ExpiresUtc = nowUtc.AddSeconds(3).ToString("O")
            };
        }

        if (_simTickCounter % 12 == 2 && _partyMembers.Count > 2)
        {
            var ally = _partyMembers[rng.Next(1, Math.Min(_partyMembers.Count, 6))];
            _activeBuffs[(ally.EntityId, 15080000)] = new ActiveBuffDto
            {
                TargetId = ally.EntityId,
                TargetName = ally.Name,
                IsSelfTarget = false,
                SourceId = _activeBossEntityId,
                SkillCode = 15080000,
                SkillName = "Aether Corrosion",
                SkillIconUrl = _catalog.GetSkillIconUrl(15080000),
                DurationMs = 9_000,
                Stacks = 2,
                IsDebuff = true,
                IsLossOfControl = false,
                AppliedUtc = nowUtc.ToString("O"),
                ExpiresUtc = nowUtc.AddSeconds(9).ToString("O")
            };
        }

        // Occasional simulated loot popup & Hidden Cube ping
        if (_simTickCounter % 20 == 8)
        {
            string[] items = { "Heroic Stigma Box", "Manastone: Crit Strike +18", "Radiant Aether Crystal", "Sanctuary Armor Fragment" };
            string[] rarities = { "Heroic", "Unique", "Special", "Unique" };
            int idx = rng.Next(items.Length);
            _simLootPopups.AddFirst(new LootPopupTelemetryDto
            {
                Id = "sim-loot-" + _simTickCounter,
                ItemName = items[idx],
                IconUrl = ResolveLootIconUrl(0, items[idx], rarities[idx]),
                Rarity = rarities[idx],
                Quantity = 1,
                EstimatedKinah = rng.Next(120_000, 950_000),
                Source = _encounterName,
                TimestampUtc = nowUtc.ToString("O")
            });
            while (_simLootPopups.Count > 8)
                _simLootPopups.RemoveLast();
        }

        if (_simTickCounter % 28 == 14)
        {
            _hiddenCubeAlert = new HiddenCubeAlertDto
            {
                Active = true,
                Zone = "Abyssal Forge — East Wing",
                Hint = "Hidden Aether Cube resonance detected nearby!",
                DistanceMeters = rng.Next(12, 48),
                DetectedAtUtc = nowUtc.ToString("O")
            };
        }
    }

    public bool TryGetMobContext(ulong entityId, out int mobCode, out string mobName, out bool isBoss, out bool isDummy, out bool isAbyss)
    {
        lock (_stateLock)
        {
            if (_mobs.TryGetValue(entityId, out var mob))
            {
                mobCode = mob.MobCode;
                mobName = mob.Name;
                isBoss = mob.IsBoss;
                isDummy = mob.IsDummy;
                isAbyss = mob.IsAbyss;
                return true;
            }
        }
        mobCode = 0;
        mobName = "";
        isBoss = false;
        isDummy = false;
        isAbyss = false;
        return false;
    }

    public bool TryGetPlayerContext(ulong entityId, out string name, out string? className, out int serverId, out bool isSelf)
    {
        lock (_stateLock)
        {
            if (_entityPlayers.TryGetValue(entityId, out var p))
            {
                name = p.Name;
                className = p.ClassName;
                serverId = p.ServerId;
                isSelf = p.IsSelf;
                return true;
            }
        }
        name = "";
        className = null;
        serverId = 0;
        isSelf = false;
        return false;
    }

    public LiveCombatTelemetryDto GetLiveTelemetrySnapshot()
    {
        // Query PvP, Loot & Equipped Skills providers OUTSIDE _stateLock to guarantee zero lock-inversion risk
        PvpLiveSummaryDto? pvpSummary = null;
        List<LootPopupTelemetryDto>? pvpLootPopups = null;
        List<EquippedSkillHintDto>? equippedSkills = null;
        try { pvpSummary = _pvpSummaryProvider?.Invoke(); } catch { }
        try { pvpLootPopups = _lootPopupsProvider?.Invoke(); } catch { }
        try { equippedSkills = _equippedSkillsProvider?.Invoke(); } catch { }

        lock (_stateLock)
        {
            var nowUtc = DateTime.UtcNow;
            PruneExpiredBuffsLocked(nowUtc);

            // Auto-expire live Hidden Cube alert after 60 seconds so stale pings clear cleanly
            if (_mode != "simulator" &&
                _hiddenCubeAlert.Active &&
                DateTime.TryParse(_hiddenCubeAlert.DetectedAtUtc, out var cubeUtc) &&
                (nowUtc - cubeUtc.ToUniversalTime()).TotalSeconds > 60.0)
            {
                _hiddenCubeAlert = new HiddenCubeAlertDto
                {
                    Active = false,
                    Zone = _hiddenCubeAlert.Zone,
                    Hint = "",
                    DistanceMeters = 0,
                    DetectedAtUtc = ""
                };
            }

            double duration = ComputeEffectiveDurationLocked();
            double safeDuration = Math.Max(1.0, duration);

            // Compute live RemainingSeconds on all active buffs/debuffs (strictly excluding expired 0.0s entries)
            var allBuffs = _activeBuffs.Values.Select(b =>
            {
                double rem = 0;
                if (DateTime.TryParse(b.ExpiresUtc, out var exp))
                    rem = Math.Max(0, Math.Round((exp.ToUniversalTime() - nowUtc).TotalSeconds, 1));
                return new ActiveBuffDto
                {
                    TargetId = b.TargetId,
                    TargetName = b.TargetName,
                    IsSelfTarget = b.IsSelfTarget,
                    SourceId = b.SourceId,
                    SkillCode = b.SkillCode,
                    SkillName = b.SkillName,
                    SkillIconUrl = b.SkillIconUrl,
                    DurationMs = b.DurationMs,
                    RemainingSeconds = rem,
                    Stacks = b.Stacks,
                    IsDebuff = b.IsDebuff,
                    IsLossOfControl = b.IsLossOfControl,
                    AppliedUtc = b.AppliedUtc,
                    ExpiresUtc = b.ExpiresUtc
                };
            }).Where(b => b.RemainingSeconds > 0.0).ToList();

            // Clear stale dead target selection after 10 seconds so Target Buffs/Debuffs/Health stay clean
            if (_mode != "simulator" &&
                _currentTargetEntityId != 0 &&
                _currentTargetDeadUtc != DateTime.MinValue &&
                (nowUtc - _currentTargetDeadUtc).TotalSeconds > 10.0)
            {
                _currentTargetEntityId = 0;
                _currentTargetDeadUtc = DateTime.MinValue;
            }

            ulong effectiveTargetId = _currentTargetEntityId != 0 ? _currentTargetEntityId : _activeBossEntityId;

            var selfBuffs = allBuffs.Where(b => b.IsSelfTarget && !b.IsDebuff && !b.IsLossOfControl).ToList();
            var selfDebuffs = allBuffs.Where(b => b.IsSelfTarget && b.IsDebuff).ToList();
            var targetBuffs = effectiveTargetId != 0
                ? allBuffs.Where(b => b.TargetId == effectiveTargetId && !b.IsDebuff && !b.IsLossOfControl).ToList()
                : new List<ActiveBuffDto>();
            var targetDebuffs = effectiveTargetId != 0
                ? allBuffs.Where(b => b.TargetId == effectiveTargetId && b.IsDebuff).ToList()
                : new List<ActiveBuffDto>();

            var classStacks = selfBuffs
                .OrderByDescending(b => b.Stacks)
                .ThenBy(b => b.RemainingSeconds)
                .Take(6)
                .Select(b => new ClassStackDto
                {
                    SkillCode = b.SkillCode,
                    Name = b.SkillName,
                    IconUrl = b.SkillIconUrl,
                    Stacks = Math.Max(1, b.Stacks),
                    MaxStacks = Math.Max(5, b.Stacks),
                    RemainingSeconds = b.RemainingSeconds
                })
                .ToList();

            var lossOfControlList = allBuffs
                .Where(b => b.IsLossOfControl)
                .OrderByDescending(b => b.IsSelfTarget)
                .ThenByDescending(b => b.RemainingSeconds)
                .Select(b => new LossOfControlEntryDto
                {
                    SkillCode = b.SkillCode,
                    Name = b.SkillName,
                    Category = ClassifyCcCategory(b.SkillName),
                    IconUrl = b.SkillIconUrl,
                    TargetName = b.TargetName,
                    IsSelf = b.IsSelfTarget,
                    RemainingSeconds = b.RemainingSeconds,
                    TotalSeconds = Math.Round(b.DurationMs / 1000.0, 1)
                })
                .ToList();

            var equippedByCode = new Dictionary<int, EquippedSkillHintDto>();
            var equippedByName = new Dictionary<string, EquippedSkillHintDto>(StringComparer.OrdinalIgnoreCase);
            if (equippedSkills is { Count: > 0 })
            {
                foreach (var hint in equippedSkills)
                {
                    if (hint is null) continue;
                    if (hint.SkillCode > 0 && !equippedByCode.ContainsKey(hint.SkillCode))
                        equippedByCode[hint.SkillCode] = hint;
                    if (!string.IsNullOrWhiteSpace(hint.SkillName) && !equippedByName.ContainsKey(hint.SkillName.Trim()))
                        equippedByName[hint.SkillName.Trim()] = hint;
                }
            }

            var actionBarCooldowns = _actionBarCooldowns.Values
                .OrderByDescending(c => c.CastUtc)
                .Take(10)
                .Select(c =>
                {
                    double elapsed = (nowUtc - c.CastUtc).TotalSeconds;
                    double rem = Math.Max(0, Math.Round(c.CooldownTotalSeconds - elapsed, 1));
                    string iconUrl = c.IconUrl;
                    if (string.IsNullOrWhiteSpace(iconUrl))
                    {
                        if (c.SkillCode > 0 && equippedByCode.TryGetValue(c.SkillCode, out var hByCode) && !string.IsNullOrWhiteSpace(hByCode.IconUrl))
                            iconUrl = hByCode.IconUrl;
                        else if (!string.IsNullOrWhiteSpace(c.SkillName) && equippedByName.TryGetValue(c.SkillName.Trim(), out var hByName) && !string.IsNullOrWhiteSpace(hByName.IconUrl))
                            iconUrl = hByName.IconUrl;
                        else
                            iconUrl = c.SkillCode > 0 ? _catalog.GetSkillIconUrl(c.SkillCode) : _catalog.GetSkillIconUrlByName(c.SkillName);
                    }
                    return new ActionBarCooldownDto
                    {
                        SkillCode = c.SkillCode,
                        SkillName = c.SkillName,
                        IconUrl = iconUrl,
                        CooldownTotalSeconds = c.CooldownTotalSeconds,
                        RemainingSeconds = rem,
                        IsReady = rem <= 0.05,
                        LastCastUtc = c.CastUtc.ToString("O")
                    };
                })
                .ToList();

            // Fill remaining Action Bar slots up to 8 from the synced character's real PlayNC equipped skills
            if (actionBarCooldowns.Count < 8 && equippedSkills is { Count: > 0 })
            {
                var seenCodes = new HashSet<int>(actionBarCooldowns.Where(a => a.SkillCode > 0).Select(a => a.SkillCode));
                var seenNames = new HashSet<string>(
                    actionBarCooldowns.Where(a => !string.IsNullOrWhiteSpace(a.SkillName)).Select(a => a.SkillName.Trim()),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var hint in equippedSkills)
                {
                    if (actionBarCooldowns.Count >= 8) break;
                    if (hint is null) continue;
                    var cleanName = (hint.SkillName ?? "").Trim();
                    if (hint.SkillCode <= 0 && string.IsNullOrWhiteSpace(cleanName)) continue;
                    if (hint.SkillCode > 0 && seenCodes.Contains(hint.SkillCode)) continue;
                    if (!string.IsNullOrWhiteSpace(cleanName) && seenNames.Contains(cleanName)) continue;

                    string iconUrl = !string.IsNullOrWhiteSpace(hint.IconUrl)
                        ? hint.IconUrl.Trim()
                        : (hint.SkillCode > 0 ? _catalog.GetSkillIconUrl(hint.SkillCode) : _catalog.GetSkillIconUrlByName(cleanName));
                    double cd = hint.CooldownSeconds > 0
                        ? hint.CooldownSeconds
                        : EstimateSkillCooldownSeconds(hint.SkillCode, cleanName);

                    actionBarCooldowns.Add(new ActionBarCooldownDto
                    {
                        SkillCode = hint.SkillCode,
                        SkillName = string.IsNullOrWhiteSpace(cleanName) ? _catalog.GetSkillName(hint.SkillCode) : cleanName,
                        IconUrl = iconUrl,
                        CooldownTotalSeconds = cd,
                        RemainingSeconds = 0,
                        IsReady = true,
                        LastCastUtc = ""
                    });

                    if (hint.SkillCode > 0) seenCodes.Add(hint.SkillCode);
                    if (!string.IsNullOrWhiteSpace(cleanName)) seenNames.Add(cleanName);
                }
            }

            for (int i = 0; i < actionBarCooldowns.Count; i++)
            {
                actionBarCooldowns[i].Hotkey = i < ActionBarHotkeys.Length
                    ? ActionBarHotkeys[i]
                    : (i + 1).ToString();
            }

            double dmgTakenDur = _firstDamageTakenUtc != DateTime.MinValue
                ? Math.Max(1.0, (nowUtc - _firstDamageTakenUtc).TotalSeconds)
                : safeDuration;
            double dmgTakenDps = _damageTakenTotal > 0 ? Math.Round(_damageTakenTotal / dmgTakenDur, 1) : 0;

            var selfCombatant = _combatants.Values.FirstOrDefault(c => c.IsSelf) ?? _combatants.Values.OrderByDescending(c => c.TotalDamage).FirstOrDefault();
            var selfDisplayName = !string.IsNullOrWhiteSpace(_detectedSelfName)
                ? _detectedSelfName
                : selfCombatant?.Name ?? "";
            var selfDisplayClass = !string.IsNullOrWhiteSpace(_detectedSelfClass)
                ? _detectedSelfClass
                : selfCombatant?.ClassName ?? "";

            // Boss & Target health
            double bossPct = ComputeBossHpPercentLocked(duration);
            var bossHealth = new EntityHealthDto
            {
                EntityId = _activeBossEntityId,
                Name = CleanEncounterDisplayName(_encounterName),
                CurrentHp = _bossCurrentHp,
                MaxHp = _bossMaxHp,
                Percent = bossPct,
                IsBoss = !_activeBossIsDummy && _bossMaxHp > 100,
                IsActive = _inCombat || _bossKilledHold || _bossMaxHp > 100
            };

            EntityHealthDto targetHealth;
            TargetPlayerDto? targetPlayer = null;
            if (effectiveTargetId != 0 && _entityPlayers.TryGetValue(effectiveTargetId, out var tp) && !tp.IsSelf)
            {
                var hpInfo = _entityHp.TryGetValue(effectiveTargetId, out var eh) ? eh : (Current: 62_000L, Max: 75_000L);
                double tPct = hpInfo.Max > 0 ? Math.Round(Math.Clamp(hpInfo.Current * 100.0 / hpInfo.Max, 0.0, 100.0), 1) : 100.0;
                targetHealth = new EntityHealthDto
                {
                    EntityId = effectiveTargetId,
                    Name = tp.Name,
                    CurrentHp = hpInfo.Current,
                    MaxHp = hpInfo.Max,
                    Percent = tPct,
                    IsBoss = false,
                    IsActive = true
                };
                var tpClass = GetEntityClassLocked(effectiveTargetId) ?? tp.ClassName ?? "";
                targetPlayer = new TargetPlayerDto
                {
                    EntityId = effectiveTargetId,
                    Name = tp.Name,
                    ClassName = tpClass,
                    ClassIconUrl = _catalog.GetClassIconPath(tpClass),
                    CombatPower = _entityCombatPower.TryGetValue(effectiveTargetId, out var cp) ? cp : 0,
                    ServerId = tp.ServerId
                };
            }
            else if (effectiveTargetId != 0 && _mobs.TryGetValue(effectiveTargetId, out var tMob))
            {
                var hpInfo = _entityHp.TryGetValue(effectiveTargetId, out var eh)
                    ? eh
                    : (Current: _bossCurrentHp, Max: (long)Math.Max(tMob.MaxHp, (ulong)Math.Max(1, _bossMaxHp)));
                double tPct = hpInfo.Max > 0 ? Math.Round(Math.Clamp(hpInfo.Current * 100.0 / hpInfo.Max, 0.0, 100.0), 1) : 100.0;
                targetHealth = new EntityHealthDto
                {
                    EntityId = effectiveTargetId,
                    Name = tMob.Name,
                    CurrentHp = hpInfo.Current,
                    MaxHp = hpInfo.Max,
                    Percent = tPct,
                    IsBoss = tMob.IsBoss,
                    IsActive = true
                };
            }
            else
            {
                targetHealth = bossHealth;
            }

            // Build merged real Party Roster (explicit 0x9702 party members + live co-combatants + Self, zero fake/ghost summons!)
            var mergedRoster = new List<PartyMemberTelemetryDto>();
            var seenRosterIds = new HashSet<ulong>();
            var seenRosterNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool hasRealNamedPlayer = !string.IsNullOrWhiteSpace(selfDisplayName) ||
                                      _partyMembers.Any(m => !IsPlaceholderName(m.Name)) ||
                                      _combatants.Values.Any(c => !IsPlaceholderName(c.Name));

            foreach (var pm in _partyMembers)
            {
                if (pm.EntityId != 0 && (_mobs.ContainsKey(pm.EntityId) || _orphanSummonToOwner.ContainsKey(pm.EntityId)))
                    continue;
                if (hasRealNamedPlayer && IsPlaceholderName(pm.Name) && !pm.IsSelf)
                {
                    LiveCombatant? pmComb = null;
                    if (pm.EntityId != 0) _combatants.TryGetValue($"ent-{pm.EntityId}", out pmComb);
                    if (pmComb is null || pmComb.TotalDamage == 0)
                        continue;
                }
                if (pm.EntityId != 0 && !seenRosterIds.Add(pm.EntityId))
                    continue;
                if (!string.IsNullOrWhiteSpace(pm.Name) && !seenRosterNames.Add(pm.Name))
                    continue;
                mergedRoster.Add(pm);
            }

            if (_mode != "simulator")
            {
                // Include Self if known and not already in party roster
                bool selfAlreadyPresent = mergedRoster.Any(m =>
                    m.IsSelf ||
                    (_selfEntityId != 0 && m.EntityId == _selfEntityId) ||
                    (!string.IsNullOrWhiteSpace(selfDisplayName) && string.Equals(m.Name, selfDisplayName, StringComparison.OrdinalIgnoreCase)));
                if (!selfAlreadyPresent && (_selfEntityId != 0 || !string.IsNullOrWhiteSpace(selfDisplayName)))
                {
                    var selfEntryName = !string.IsNullOrWhiteSpace(selfDisplayName)
                        ? selfDisplayName
                        : (!string.IsNullOrWhiteSpace(selfDisplayClass) ? selfDisplayClass : "Self");
                    if (_selfEntityId != 0) seenRosterIds.Add(_selfEntityId);
                    seenRosterNames.Add(selfEntryName);
                    mergedRoster.Insert(0, new PartyMemberTelemetryDto
                    {
                        EntityId = _selfEntityId,
                        Name = selfEntryName,
                        ClassName = selfDisplayClass,
                        ClassIconUrl = _catalog.GetClassIconPath(selfDisplayClass),
                        Role = ResolveRole(selfDisplayClass),
                        ServerId = _detectedSelfServerId,
                        IsLeader = mergedRoster.Count == 0,
                        IsSelf = true
                    });
                }

                // Merge real co-combatants from the current encounter/instance (excluding mobs/dummies/summons)
                foreach (var c in _combatants.Values
                    .OrderByDescending(x => x.IsSelf)
                    .ThenByDescending(x => x.TotalDamage)
                    .ThenByDescending(x => x.TotalHealing))
                {
                    if (mergedRoster.Count >= 10)
                        break;

                    ulong eid = TryParseEntityIdFromKey(c.Id, out var parsedEid) ? parsedEid : 0;
                    if (eid != 0 && (_mobs.ContainsKey(eid) || _orphanSummonToOwner.ContainsKey(eid)))
                        continue;
                    if (hasRealNamedPlayer && IsPlaceholderName(c.Name) && !c.IsSelf && c.TotalDamage == 0)
                        continue;
                    if (eid != 0 && seenRosterIds.Contains(eid))
                        continue;
                    if (!string.IsNullOrWhiteSpace(c.Name) && seenRosterNames.Contains(c.Name))
                        continue;

                    int srvId = eid != 0 && _entityPlayers.TryGetValue(eid, out var epInfo) ? epInfo.ServerId : 0;
                    if (eid != 0) seenRosterIds.Add(eid);
                    if (!string.IsNullOrWhiteSpace(c.Name)) seenRosterNames.Add(c.Name);
                    mergedRoster.Add(new PartyMemberTelemetryDto
                    {
                        EntityId = eid,
                        Name = c.Name,
                        ClassName = c.ClassName,
                        ClassIconUrl = _catalog.GetClassIconPath(c.ClassName),
                        Role = ResolveRole(c.ClassName),
                        ServerId = srvId,
                        IsLeader = false,
                        IsSelf = c.IsSelf || (eid != 0 && eid == _selfEntityId)
                    });
                }
            }

            if (mergedRoster.Count > 0 && !mergedRoster.Any(m => m.IsLeader))
                mergedRoster[0].IsLeader = true;

            bool readyCheckWindowActive = _readyCheckActiveUtc != DateTime.MinValue &&
                                          (nowUtc - _readyCheckActiveUtc).TotalSeconds <= 45.0;

            var partyIds = mergedRoster.Select(m => m.EntityId).Where(id => id != 0).ToHashSet();
            var partyDebuffs = allBuffs
                .Where(b => b.IsDebuff && (b.IsSelfTarget || partyIds.Contains(b.TargetId)))
                .Select(b => new PartyDebuffEntryDto
                {
                    MemberEntityId = b.TargetId,
                    MemberName = b.TargetName,
                    SkillCode = b.SkillCode,
                    SkillName = b.SkillName,
                    IconUrl = b.SkillIconUrl,
                    RemainingSeconds = b.RemainingSeconds,
                    IsLossOfControl = b.IsLossOfControl
                })
                .ToList();

            var enrichedPartyMembers = new List<PartyMemberTelemetryDto>(mergedRoster.Count);
            var partyFrames = new List<PartyFrameTelemetryDto>(mergedRoster.Count);

            foreach (var pm in mergedRoster)
            {
                bool isSelfMember = pm.IsSelf || (pm.EntityId != 0 && pm.EntityId == _selfEntityId);
                LiveCombatant? comb = null;
                if (pm.EntityId != 0)
                    _combatants.TryGetValue($"ent-{pm.EntityId}", out comb);
                comb ??= _combatants.Values.FirstOrDefault(c =>
                    (isSelfMember && c.IsSelf) ||
                    (!string.IsNullOrWhiteSpace(pm.Name) && string.Equals(c.Name, pm.Name, StringComparison.OrdinalIgnoreCase)));

                string memberClass = !string.IsNullOrWhiteSpace(pm.ClassName)
                    ? pm.ClassName
                    : (comb?.ClassName ?? (isSelfMember ? selfDisplayClass : ""));
                string memberIcon = !string.IsNullOrWhiteSpace(pm.ClassIconUrl)
                    ? pm.ClassIconUrl
                    : _catalog.GetClassIconPath(memberClass);
                string memberRole = ResolveRole(memberClass);
                double memberDps = comb is not null ? Math.Round(comb.TotalDamage / safeDuration, 1) : 0.0;

                long hpCur;
                long hpMax;
                bool hasKnownHp;
                if (pm.EntityId != 0 && _entityHp.TryGetValue(pm.EntityId, out var eh))
                {
                    hpCur = eh.Current;
                    hpMax = eh.Max;
                    hasKnownHp = hpMax > 0;
                }
                else if (isSelfMember && _playerMaxHp > 0)
                {
                    hpCur = _playerCurrentHp;
                    hpMax = _playerMaxHp;
                    hasKnownHp = true;
                }
                else
                {
                    hpCur = 0;
                    hpMax = 0;
                    hasKnownHp = false;
                }

                double pct = hasKnownHp
                    ? Math.Round(Math.Clamp(hpCur * 100.0 / hpMax, 0.0, 100.0), 1)
                    : 100.0;
                bool isDead = hasKnownHp && hpCur <= 0;

                DateTime lastSeenUtc = DateTime.MinValue;
                if (pm.EntityId != 0 && _entityLastActionUtc.TryGetValue(pm.EntityId, out var entSeen))
                    lastSeenUtc = entSeen;
                else if (isSelfMember && (_streamSynchronized || _mode == "simulator"))
                    lastSeenUtc = _lastCombatEventUtc != DateTime.MinValue ? _lastCombatEventUtc : nowUtc;
                else if (comb is not null && _lastCombatEventUtc != DateTime.MinValue)
                    lastSeenUtc = _lastCombatEventUtc;
                else if (DateTime.TryParse(pm.LastSeenUtc, out var parsedSeen))
                    lastSeenUtc = parsedSeen.ToUniversalTime();

                bool memberInCombat = (_mode == "simulator" && _inCombat) ||
                                      (lastSeenUtc != DateTime.MinValue && (nowUtc - lastSeenUtc).TotalSeconds < 8.0 && (_inCombat || comb is not null));

                bool isReady;
                if (isDead)
                {
                    isReady = false;
                }
                else if (readyCheckWindowActive)
                {
                    if (pm.EntityId != 0 && _partyReadyByEntity.TryGetValue(pm.EntityId, out var rById))
                        isReady = rById;
                    else if (!string.IsNullOrWhiteSpace(pm.Name) && _partyReadyByName.TryGetValue(pm.Name, out var rByName))
                        isReady = rByName;
                    else
                        isReady = false;
                }
                else if (pm.EntityId != 0 && _partyReadyByEntity.TryGetValue(pm.EntityId, out var explicitReady))
                {
                    isReady = explicitReady;
                }
                else if (!string.IsNullOrWhiteSpace(pm.Name) && _partyReadyByName.TryGetValue(pm.Name, out var explicitNameReady))
                {
                    isReady = explicitNameReady;
                }
                else
                {
                    bool recentlyActive = isSelfMember ||
                                          _mode == "simulator" ||
                                          (lastSeenUtc != DateTime.MinValue && (nowUtc - lastSeenUtc).TotalSeconds <= 120.0);
                    isReady = pct >= 50.0 && recentlyActive;
                }

                string lastSeenIso = lastSeenUtc != DateTime.MinValue ? lastSeenUtc.ToString("O") : nowUtc.ToString("O");
                int debuffCnt = partyDebuffs.Count(d =>
                    (pm.EntityId != 0 && d.MemberEntityId == pm.EntityId) ||
                    (!string.IsNullOrWhiteSpace(pm.Name) && string.Equals(d.MemberName, pm.Name, StringComparison.OrdinalIgnoreCase)));

                enrichedPartyMembers.Add(new PartyMemberTelemetryDto
                {
                    EntityId = pm.EntityId,
                    Name = pm.Name,
                    ClassName = memberClass,
                    ClassIconUrl = memberIcon,
                    Role = memberRole,
                    ServerId = pm.ServerId,
                    IsLeader = pm.IsLeader,
                    IsSelf = isSelfMember,
                    IsReady = isReady,
                    InCombat = memberInCombat,
                    Dps = memberDps,
                    HpPercent = pct,
                    LastSeenUtc = lastSeenIso
                });

                partyFrames.Add(new PartyFrameTelemetryDto
                {
                    EntityId = pm.EntityId,
                    Name = pm.Name,
                    ClassName = memberClass,
                    ClassIconUrl = memberIcon,
                    Role = memberRole,
                    HpCurrent = hpCur,
                    HpMax = hpMax,
                    HpPercent = pct,
                    IsLeader = pm.IsLeader,
                    IsSelf = isSelfMember,
                    IsDead = isDead,
                    IsReady = isReady,
                    InCombat = memberInCombat,
                    Dps = memberDps,
                    LastSeenUtc = lastSeenIso,
                    ActiveDebuffCount = debuffCnt
                });
            }

            // Training Dummy telemetry (auto-expire after 120s idle so old dummy runs don't stick forever)
            var dummyBucket = _targetBuckets.Values.FirstOrDefault(t => t.IsDummy);
            bool dummyFresh = dummyBucket is not null && (nowUtc - dummyBucket.LastHitUtc).TotalSeconds <= 120.0;
            bool dummyActive = (_mode == "simulator" && _activeBossIsDummy) ||
                               dummyFresh ||
                               (_activeBossIsDummy && _lastHitUtc != DateTime.MinValue && (nowUtc - _lastHitUtc).TotalSeconds <= 120.0);
            var dummyTelemetry = new TrainingDummyTelemetryDto
            {
                IsActive = dummyActive,
                TargetName = dummyActive ? (dummyBucket?.TargetName ?? CleanEncounterDisplayName(_encounterName)) : "",
                TotalDamage = dummyActive ? (dummyBucket?.TotalDamage ?? (selfCombatant?.TotalDamage ?? 0)) : 0,
                DurationSeconds = dummyActive
                    ? (dummyBucket is not null
                        ? Math.Round(Math.Max(1.0, (dummyBucket.LastHitUtc - dummyBucket.FirstHitUtc).TotalSeconds), 1)
                        : Math.Round(duration, 1))
                    : 0,
                Dps = dummyActive
                    ? (dummyBucket is not null
                        ? Math.Round(dummyBucket.TotalDamage / Math.Max(1.0, (dummyBucket.LastHitUtc - dummyBucket.FirstHitUtc).TotalSeconds), 1)
                        : (selfCombatant is not null ? Math.Round(selfCombatant.TotalDamage / safeDuration, 1) : 0))
                    : 0,
                Hits = dummyActive ? (dummyBucket?.Hits ?? (selfCombatant?.Hits ?? 0)) : 0,
                CritPercent = dummyActive
                    ? (dummyBucket is { Hits: > 0 }
                        ? Math.Round(dummyBucket.Crits * 100.0 / dummyBucket.Hits, 1)
                        : (selfCombatant is { Hits: > 0 } ? Math.Round(selfCombatant.Crits * 100.0 / selfCombatant.Hits, 1) : 0))
                    : 0
            };

            // Prune stale live loot drops (> 5 min old) and NEVER leak yesterday's persisted Abyss loot into live popups!
            while (_liveLootPopups.Last is not null &&
                   DateTime.TryParse(_liveLootPopups.Last.Value.TimestampUtc, out var oldestLootTs) &&
                   (nowUtc - oldestLootTs.ToUniversalTime()).TotalMinutes > 5.0)
            {
                _liveLootPopups.RemoveLast();
            }

            var combinedLoot = new List<LootPopupTelemetryDto>();
            var seenLootKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void TryAddSessionLoot(LootPopupTelemetryDto item, bool enforceCurrentSession)
            {
                if (item is null || string.IsNullOrWhiteSpace(item.ItemName))
                    return;
                DateTime tsUtc = DateTime.MinValue;
                if (!DateTime.TryParse(item.TimestampUtc, out var parsedTs))
                    return;
                tsUtc = parsedTs.ToUniversalTime();

                if (enforceCurrentSession && tsUtc < _appSessionStartedUtc)
                    return;

                double ageSec = (nowUtc - tsUtc).TotalSeconds;
                if (enforceCurrentSession && ageSec > 300.0)
                    return;

                string dedupeKey = $"{item.ItemName}|{item.Quantity}|{(long)(tsUtc.Ticks / TimeSpan.TicksPerSecond / 3)}";
                if (!seenLootKeys.Add(dedupeKey))
                    return;

                combinedLoot.Add(new LootPopupTelemetryDto
                {
                    Id = item.Id,
                    ItemName = item.ItemName,
                    IconUrl = item.IconUrl,
                    Rarity = item.Rarity,
                    Quantity = item.Quantity,
                    EstimatedKinah = item.EstimatedKinah,
                    Source = item.Source,
                    TimestampUtc = tsUtc.ToString("O"),
                    IsFresh = ageSec <= 10.0
                });
            }

            if (_mode == "simulator")
            {
                foreach (var l in _simLootPopups)
                    TryAddSessionLoot(l, enforceCurrentSession: false);
            }
            else
            {
                foreach (var l in _liveLootPopups)
                    TryAddSessionLoot(l, enforceCurrentSession: true);
                if (pvpLootPopups is { Count: > 0 })
                {
                    foreach (var l in pvpLootPopups)
                        TryAddSessionLoot(l, enforceCurrentSession: true);
                }
            }

            var recentLootPopups = combinedLoot
                .OrderByDescending(l => l.TimestampUtc, StringComparer.Ordinal)
                .Take(8)
                .ToList();

            var effectivePvpSummary = pvpSummary ?? new PvpLiveSummaryDto
            {
                StatusText = _mode == "simulator" ? "Simulator Active · PvP Standby" : "PvP Standby"
            };
            string pvpStatusText = !string.IsNullOrWhiteSpace(effectivePvpSummary.StatusText)
                ? effectivePvpSummary.StatusText
                : "PvP Standby";

            double playerHpPct = _playerMaxHp > 0 ? Math.Round(Math.Clamp(_playerCurrentHp * 100.0 / _playerMaxHp, 0.0, 100.0), 1) : 100.0;
            double staminaPct = _playerStaminaMax > 0 ? Math.Round(Math.Clamp(_playerStaminaCurrent * 100.0 / _playerStaminaMax, 0.0, 100.0), 1) : 100.0;

            return new LiveCombatTelemetryDto
            {
                EncounterName = CleanEncounterDisplayName(_encounterName),
                SelfName = selfDisplayName,
                SelfClassName = selfDisplayClass,
                SelfClassIconUrl = _catalog.GetClassIconPath(selfDisplayClass),
                DurationSeconds = Math.Round(duration, 1),
                ActiveTargetId = effectiveTargetId,
                ActiveBuffs = allBuffs.Where(b => !b.IsDebuff && !b.IsLossOfControl).ToList(),
                ActiveDebuffs = allBuffs.Where(b => b.IsDebuff).ToList(),
                LossOfControlEffects = allBuffs.Where(b => b.IsLossOfControl).ToList(),
                RecentSkillCasts = _recentSkillCasts.ToList(),
                DamageTakenRecap = _damageTakenRecap.ToList(),
                PartyMembers = enrichedPartyMembers,
                Targets = _targetBuckets.Values
                    .OrderByDescending(t => t.IsBoss)
                    .ThenByDescending(t => t.TotalDamage)
                    .Select(t => t.ToDto())
                    .ToList(),
                CombatantsExtended = _combatants.Values
                    .Where(c => !(hasRealNamedPlayer && IsPlaceholderName(c.Name) && !c.IsSelf && c.TotalDamage == 0))
                    .OrderByDescending(c => c.TotalDamage)
                    .Select(c => c.ToExtendedDto(safeDuration, _catalog))
                    .ToList(),

                // Full 37-widget telemetry fields:
                // Combat
                RecentDamageNumbers = _recentDamageNumbers.Take(12).ToList(),
                ActionBarCooldowns = actionBarCooldowns,
                ClassStacks = classStacks,
                DamageTakenTotal = _damageTakenTotal,
                DamageTakenDps = dmgTakenDps,
                DeathRecap = _damageTakenRecap.Take(8).ToList(),
                LossOfControl = lossOfControlList,
                SkillPopups = _recentSkillPopups.Take(8).ToList(),
                TrainingDummy = dummyTelemetry,
                PvpStatus = pvpStatusText,
                PvpSummary = effectivePvpSummary,

                // Health & Party
                BossHealth = bossHealth,
                PlayerHealth = new ResourceBarDto
                {
                    Current = _playerCurrentHp,
                    Max = _playerMaxHp,
                    Shield = _playerShield,
                    Percent = playerHpPct
                },
                PlayerStamina = new ResourceBarDto
                {
                    Current = (long)Math.Round(_playerStaminaCurrent),
                    Max = (long)Math.Round(_playerStaminaMax),
                    Percent = staminaPct
                },
                TargetHealth = targetHealth,
                TargetPlayer = targetPlayer,
                Buffs = selfBuffs,
                Debuffs = selfDebuffs,
                TargetBuffs = targetBuffs,
                TargetDebuffs = targetDebuffs,
                PartyFrames = partyFrames,
                PartyDebuffs = partyDebuffs,

                // World & Travel
                RecentLootPopups = recentLootPopups,
                FlightTimeSeconds = Math.Round(_flightTimeSeconds, 1),
                FlightTimeMaxSeconds = Math.Round(_flightTimeMaxSeconds, 1),
                FlightPowerCurrent = Math.Round(_flightPowerCurrent, 1),
                FlightPowerMax = Math.Round(_flightPowerMax, 1),
                LiveGamePingMs = GetLiveInGamePingMs(),
                HiddenCubeAlert = _hiddenCubeAlert
            };
        }
    }

    private static string ClassifyCcCategory(string? skillName)
    {
        var s = (skillName ?? "").ToLowerInvariant();
        if (s.Contains("stun") || s.Contains("shock") || s.Contains("bash") || s.Contains("daze") || s.Contains("betäub") || s.Contains("schock")) return "Stun";
        if (s.Contains("paralyz") || s.Contains("petrif") || s.Contains("lähm") || s.Contains("versteiner")) return "Paralyze";
        if (s.Contains("sleep") || s.Contains("schlaf")) return "Sleep";
        if (s.Contains("fear") || s.Contains("terrif") || s.Contains("shriek") || s.Contains("furcht")) return "Fear";
        if (s.Contains("root") || s.Contains("bind") || s.Contains("snare") || s.Contains("shackle") || s.Contains("chain") || s.Contains("ankle") || s.Contains("fessel") || s.Contains("ketten")) return "Root";
        if (s.Contains("silence") || s.Contains("stille")) return "Silence";
        if (s.Contains("pull") || s.Contains("grapple") || s.Contains("lure") || s.Contains("captur") || s.Contains("griff")) return "Pull";
        if (s.Contains("blind") || s.Contains("blend")) return "Blind";
        if (s.Contains("knock") || s.Contains("aerial") || s.Contains("slam") || s.Contains("smash") || s.Contains("stumble") || s.Contains("spin") || s.Contains("trip") || s.Contains("niederschlag") || s.Contains("rückstoß")) return "Knockdown";
        return "CC";
    }

    private sealed record ActionBarCooldownState(int SkillCode, string SkillName, string IconUrl, double CooldownTotalSeconds, DateTime CastUtc);

    private static string ResolveRole(string className) => className switch
    {
        "Templar" => "Tank",
        "Cleric" => "Healer",
        "Chanter" => "Support",
        _ => "DPS"
    };

    // ==================== RESET & HISTORY ====================

    public CombatSnapshotDto Reset()
    {
        CombatSnapshotDto beforeReset;
        bool wasActive;
        string prevMode;
        string prevEncounter;

        lock (_stateLock)
        {
            beforeReset = BuildSnapshot();
            wasActive = _active;
            prevMode = _mode;
            prevEncounter = _encounterName;
        }

        if (beforeReset.DurationSeconds > 3.0 && beforeReset.PartyTotalDamage > 0)
            ArchiveSnapshot(beforeReset);

        CombatSnapshotDto afterReset;
        lock (_stateLock)
        {
            _combatants.Clear();
            _targetBuckets.Clear();
            _recentEvents.Clear();
            _recentDamageNumbers.Clear();
            _recentSkillPopups.Clear();
            _actionBarCooldowns.Clear();
            _damageTakenRecap.Clear();
            _damageTakenTotal = 0;
            _firstDamageTakenUtc = DateTime.MinValue;
            _playerShield = 0;
            _hiddenCubeAlert = new HiddenCubeAlertDto();
            _startedUtc = DateTime.UtcNow;
            _firstHitUtc = DateTime.MinValue;
            _lastHitUtc = DateTime.MinValue;
            _lastCombatEventUtc = DateTime.MinValue;
            _frozenDurationSeconds = 0;
            _lastKilledBossEntityId = 0;
            _bossKilledHold = false;
            _bossKilledHoldUtc = DateTime.MinValue;
            _inCombat = wasActive && prevMode == "simulator";
            _bossCurrentHp = _bossMaxHp;

            if (wasActive && prevMode == "simulator")
            {
                _firstHitUtc = DateTime.UtcNow;
                _lastHitUtc = DateTime.UtcNow;
                _firstDamageTakenUtc = DateTime.UtcNow;
                SeedSimulatedParty();
                SeedSimulatedTelemetryLocked();
                _statusMessage = $"Zurückgesetzt — Simulation läuft weiter ({prevEncounter}).";
            }
            else if (wasActive && prevMode == "npcap")
            {
                _encounterName = "Aion 2 Live";
                _activeBossEntityId = 0;
                _activeBossIsDummy = false;
                _currentTargetEntityId = 0;
                _bossMaxHp = 0;
                _bossCurrentHp = 0;
                _statusMessage = _streamSynchronized
                    ? $"Live-Meter zurückgesetzt — bereit für Kampf (Port {_lockedPort})."
                    : "Live-Meter zurückgesetzt — Npcap Auto-Detect läuft weiter.";
            }
            else
            {
                _mode = "idle";
                _encounterName = "Bereit";
                _activeBossEntityId = 0;
                _activeBossIsDummy = false;
                _currentTargetEntityId = 0;
                _bossMaxHp = 0;
                _bossCurrentHp = 0;
                _lockedPort = 0;
                _lockedRemoteIp = "";
                _streamSynchronized = false;
                _statusMessage = "Meter zurückgesetzt.";
            }

            afterReset = BuildSnapshot();
        }

        Broadcast(afterReset);
        return afterReset;
    }

    public List<EncounterSummaryDto> GetHistory()
    {
        var list = _store.GetCombatHistory();
        foreach (var e in list)
        {
            if (e is null) continue;
            var cur = e.BossIconUrl ?? "";
            if (string.IsNullOrWhiteSpace(cur) || cur.StartsWith("/assets/classes/", StringComparison.OrdinalIgnoreCase))
            {
                var lookupName = !string.IsNullOrWhiteSpace(e.BossName) ? e.BossName : e.EncounterName;
                e.BossIconUrl = _catalog.ResolveBossOrNpcIconUrl(0, lookupName);
            }
        }
        return list;
    }

    public bool DeleteHistory(string id)
    {
        var removed = false;
        _store.Update("combat-history.json", () => new List<EncounterSummaryDto>(), list =>
        {
            removed = list.RemoveAll(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;
            return list;
        });
        return removed;
    }

    private void ArchiveSnapshot(CombatSnapshotDto snap)
    {
        if (snap.DurationSeconds < 2.0 || snap.PartyTotalDamage <= 0)
            return;

        bool isDummy;
        string selfClass;
        int archivedBossMobCode = 0;
        lock (_stateLock)
        {
            isDummy = _activeBossIsDummy ||
                      snap.EncounterName.Contains("Dummy", StringComparison.OrdinalIgnoreCase) ||
                      snap.EncounterName.Contains("Punching Bag", StringComparison.OrdinalIgnoreCase) ||
                      snap.EncounterName.Contains("Training", StringComparison.OrdinalIgnoreCase);
            selfClass = _detectedSelfClass;
            if (_activeBossEntityId != 0 && _mobs.TryGetValue(_activeBossEntityId, out var archivedBossMob))
                archivedBossMobCode = archivedBossMob.MobCode;
        }

        var cleanEncounter = CleanEncounterDisplayName(snap.EncounterName);
        var cleanCombatants = FilterGhostCombatants(snap.Combatants, Math.Max(1.0, snap.DurationSeconds));
        var top = cleanCombatants.OrderByDescending(c => c.Dps).FirstOrDefault();
        var selfCombatant = cleanCombatants.FirstOrDefault(c => c.IsSelf);
        var bannerClass = !string.IsNullOrWhiteSpace(selfCombatant?.ClassName)
            ? selfCombatant.ClassName
            : (!string.IsNullOrWhiteSpace(top?.ClassName) ? top.ClassName : selfClass);

        var (instanceName, bossName, bannerColor) = ResolveEncounterMetadata(cleanEncounter, isDummy);
        var summary = new EncounterSummaryDto
        {
            Id = "enc-" + Guid.NewGuid().ToString("N")[..8],
            EncounterName = cleanEncounter,
            InstanceName = instanceName,
            BossName = bossName,
            // Authentic Aion 2 Boss Portrait PNG from PlayNC CDN (verified HTTP 200 via Aion2CatalogService)
            BossIconUrl = _catalog.ResolveBossOrNpcIconUrl(archivedBossMobCode, bossName),
            BannerColor = bannerColor,
            IsDummy = isDummy,
            TimestampUtc = DateTime.UtcNow.ToString("O"),
            Mode = snap.Mode,
            DurationSeconds = Math.Round(snap.DurationSeconds, 1),
            PartyTotalDamage = snap.PartyTotalDamage,
            PartyDps = Math.Round(snap.PartyDps, 1),
            TopPlayerName = top?.Name ?? "-",
            TopPlayerClass = top?.ClassName ?? bannerClass,
            TopPlayerDps = top?.Dps ?? 0,
            Combatants = cleanCombatants
        };

        _store.Update("combat-history.json", () => new List<EncounterSummaryDto>(), list =>
        {
            list.Insert(0, summary);
            if (list.Count > 50)
                list = list.Take(50).ToList();
            return list;
        });

        SafeInvoke(EncounterArchived, summary);

        if (!summary.IsDummy && !string.Equals(summary.Mode, "simulator", StringComparison.OrdinalIgnoreCase))
        {
            var combined = $"{summary.EncounterName} {summary.InstanceName} {summary.BossName}".Trim();
            var act = Aion2CatalogService.ClassifyActivityFromName(combined);
            if (!string.IsNullOrWhiteSpace(act))
            {
                var detail = !string.IsNullOrWhiteSpace(summary.BossName) ? summary.BossName : summary.EncounterName;
                var dedupeLabel = act is "shugo" or "dimensional" ? act : detail;
                int cooldown = act is "shugo" or "dimensional" ? 600 : 90;
                if (TryClaimActivityEmission(act, dedupeLabel, cooldown))
                    SafeInvokeActivityObserved(act, detail);
            }
        }
    }

    private static string CleanEncounterDisplayName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "Aion 2 Live";

        var trimmed = raw.Trim();
        if (trimmed.StartsWith("Aion 2 Live (Port", StringComparison.OrdinalIgnoreCase))
            return "Aion 2 Live";
        return trimmed;
    }

    private static (string InstanceName, string BossName, string BannerColor) ResolveEncounterMetadata(
        string encounterName,
        bool isDummy)
    {
        var name = CleanEncounterDisplayName(encounterName);
        var lower = name.ToLowerInvariant();

        if (isDummy)
            return ("Training Grounds", name, "#64748b");
        if (lower.Contains("ludra"))
            return ("Abyssal Forge (10-Player Sanctuary)", "Ludra, Sovereign of the Forge", "#ef4444");
        if (lower.Contains("rahu"))
            return ("Abyssal Forge (10-Player Sanctuary)", "Rahu, Warden of Rift", "#dc2626");
        if (lower.Contains("ketu"))
            return ("Abyssal Forge (10-Player Sanctuary)", "Ketu, Eclipse Harbinger", "#b91c1c");
        if (lower.Contains("kaira"))
            return ("Chaotic Lower Reshanta (World Boss)", "Watcher Kaira", "#a855f7");
        if (lower.Contains("nahma"))
            return ("Middle Reshanta — Aether Spire (World Boss)", "Guardian Lord Nahma", "#f59e0b");
        if (lower.Contains("submerged") || lower.Contains("tidebound") || lower.Contains("deep sea pydeon") || lower.Contains("singing ellyde"))
            return ("Submerged Life Temple (Expedition / Transcendence)", name, "#0ea5e9");
        if (lower.Contains("krao") || lower.Contains("enhanced harcon") || lower.Contains("neglected gadioton"))
            return ("Krao Cave (Expedition Conquest)", name, "#10b981");
        if (lower.Contains("kromede") || lower.Contains("fire temple") || lower.Contains("silver blade rotan") || lower.Contains("red spark ignus"))
            return ("Fire Temple (Expedition Conquest)", name, "#f97316");
        if (lower.Contains("draupnir") || lower.Contains("bakarma") || lower.Contains("deus research") ||
            lower.Contains("talisra") || lower.Contains("siliator") || lower.Contains("ruthilis") ||
            lower.Contains("atiel") || lower.Contains("nazmun") || lower.Contains("gelcos"))
            return ("Transcendence Dungeon", name, "#6366f1");

        var act = Aion2CatalogService.ClassifyActivityFromName(name);
        return act switch
        {
            "nightmare" => ("Nightmare Solo Ladder", name, "#8b5cf6"),
            "shugo" => ("Shugo Festival", name, "#eab308"),
            "dimensional" => ("Dimensional Invasion", name, "#ec4899"),
            "ascension" => ("Ascension Trials", name, "#14b8a6"),
            "transcendence" => ("Transcendence Dungeon", name, "#6366f1"),
            "expedition" => ("Expedition Conquest Dungeon", name, "#0ea5e9"),
            "fieldboss" => ("Atreia Field Boss", name, "#f59e0b"),
            "abyss" => ("Reshanta (Abyss)", name, "#ef4444"),
            _ => ("Atreia Live Encounter", name, "#6366f1")
        };
    }

    // ==================== SNAPSHOT & SSE STREAM ====================

    public CombatSnapshotDto GetSnapshot()
    {
        lock (_stateLock)
        {
            return BuildSnapshot();
        }
    }

    public async IAsyncEnumerable<CombatSnapshotDto> SubscribeAsync(
        [EnumeratorCancellation] CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<CombatSnapshotDto>(new BoundedChannelOptions(8)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        _subscribers[id] = channel;
        try
        {
            yield return GetSnapshot();

            await foreach (var snap in channel.Reader.ReadAllAsync(ct))
                yield return snap;
        }
        finally
        {
            _subscribers.TryRemove(id, out _);
            channel.Writer.TryComplete();
        }
    }

    private void Broadcast(CombatSnapshotDto snapshot)
    {
        foreach (var ch in _subscribers.Values)
            ch.Writer.TryWrite(snapshot);
    }

    private double ComputeEffectiveDurationLocked()
    {
        if (_bossKilledHold && _frozenDurationSeconds > 0)
            return _frozenDurationSeconds;

        if (_mode == "simulator" && _inCombat)
            return Math.Max(1.0, (DateTime.UtcNow - _startedUtc).TotalSeconds);

        // Accurate QuestLog/RATmeter duration: firstHitUtc -> lastHitUtc (frozen cleanly when hits pause, min 1.0s)
        if (_firstHitUtc != DateTime.MinValue && _lastHitUtc != DateTime.MinValue)
            return Math.Max(1.0, (_lastHitUtc - _firstHitUtc).TotalSeconds);

        return _frozenDurationSeconds;
    }

    private double ComputeBossHpPercentLocked(double durationSeconds)
    {
        if (_bossKilledHold)
            return 0.0;

        // If _bossMaxHp hasn't been received from an HP packet yet (0 or tiny bogus placeholder), never flash 0.1%
        if (_bossMaxHp <= 100)
            return 100.0;

        if (_bossCurrentHp <= 0 && _inCombat && durationSeconds <= 3.0)
            return 100.0;

        double rawPct = Math.Clamp(_bossCurrentHp * 100.0 / _bossMaxHp, 0.0, 100.0);
        if (_inCombat && rawPct < 1.0 && _bossMaxHp < 10_000 && durationSeconds < 5.0)
            return 100.0;

        return Math.Round(rawPct, 1);
    }

    private static List<CombatantDto> FilterGhostCombatants(List<CombatantDto> rawCombatants, double safeDuration)
    {
        if (rawCombatants.Count == 0)
            return rawCombatants;

        bool hasRealNamedPlayer = rawCombatants.Any(c => !IsPlaceholderName(c.Name));
        if (!hasRealNamedPlayer)
            return rawCombatants;

        var kept = new List<CombatantDto>(rawCombatants.Count);
        long residualGhostHealing = 0;

        foreach (var c in rawCombatants)
        {
            if (IsPlaceholderName(c.Name) && !c.IsSelf && c.TotalDamage == 0)
            {
                residualGhostHealing += Math.Max(0, c.TotalHealing);
                continue;
            }
            kept.Add(c);
        }

        if (residualGhostHealing > 0 && kept.Count > 0)
        {
            var namedHealer = kept
                .Where(c => !IsPlaceholderName(c.Name) &&
                            string.Equals(c.ClassName, "Cleric", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.TotalHealing)
                .ThenByDescending(c => c.TotalDamage)
                .FirstOrDefault()
                ?? kept
                    .Where(c => !IsPlaceholderName(c.Name) &&
                                string.Equals(c.ClassName, "Chanter", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(c => c.TotalHealing)
                    .ThenByDescending(c => c.TotalDamage)
                    .FirstOrDefault();

            if (namedHealer is not null)
            {
                namedHealer.TotalHealing += residualGhostHealing;
                namedHealer.Hps = Math.Round(namedHealer.TotalHealing / Math.Max(1.0, safeDuration), 1);
            }
        }

        return kept;
    }

    private CombatSnapshotDto BuildSnapshot()
    {
        double duration = ComputeEffectiveDurationLocked();

        double safeDuration = Math.Max(1.0, duration);
        long partyDamage = _combatants.Values.Sum(c => c.TotalDamage);

        var rawCombatants = _combatants.Values
            .Select(c => c.ToDto(safeDuration, partyDamage))
            .OrderByDescending(c => c.TotalDamage)
            .ThenByDescending(c => c.TotalHealing)
            .ToList();

        var combatants = FilterGhostCombatants(rawCombatants, safeDuration);

        double bossPct = ComputeBossHpPercentLocked(duration);

        var selfClass = !string.IsNullOrWhiteSpace(_detectedSelfClass)
            ? _detectedSelfClass
            : combatants.FirstOrDefault(c => c.IsSelf)?.ClassName ?? "";

        return new CombatSnapshotDto
        {
            Mode = _mode,
            Active = _active,
            InCombat = _inCombat,
            BossKilledHold = _bossKilledHold,
            BossKilledAtUtc = _bossKilledHold && _bossKilledHoldUtc != DateTime.MinValue
                ? _bossKilledHoldUtc.ToString("O")
                : "",
            EncounterName = CleanEncounterDisplayName(_encounterName),
            ActiveDevice = _activeDevice,
            LockedPort = _lockedPort,
            StreamSynchronized = _streamSynchronized,
            GameProcessDetected = _gameProcessDetected,
            DurationSeconds = Math.Round(duration, 1),
            PartyTotalDamage = partyDamage,
            PartyDps = duration > 0 ? Math.Round(partyDamage / safeDuration, 1) : 0,
            BossHpPercent = bossPct,
            BossCurrentHp = _bossCurrentHp,
            BossMaxHp = _bossMaxHp,
            PacketsCaptured = Interlocked.Read(ref _packetsCaptured),
            CombatPacketsMatched = _combatPacketsMatched,
            FramesDecoded = _framesDecoded,
            Lz4BundlesDecoded = _lz4BundlesDecoded,
            DetectedSelfName = _detectedSelfName,
            DetectedSelfServer = _detectedSelfServer,
            DetectedSelfClass = selfClass,
            DetectedSelfCombatPower = _detectedSelfCombatPower,
            Combatants = combatants,
            RecentEvents = _recentEvents.ToList(),
            StatusMessage = _statusMessage
        };
    }

    private void AddLogEventLocked(CombatLogEventDto ev)
    {
        _recentEvents.AddFirst(ev);
        while (_recentEvents.Count > 50)
            _recentEvents.RemoveLast();
    }

    private void StopActiveWorkerInternal()
    {
        CancellationTokenSource? cts;
        Task? task;
        lock (_stateLock)
        {
            cts = _workerCts;
            task = _workerTask;
            _workerCts = null;
            _workerTask = null;
        }

        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            bool completed = true;
            if (task is not null)
            {
                try { completed = task.Wait(TimeSpan.FromSeconds(1.5)); } catch { completed = true; }
            }
            if (completed)
            {
                try { cts.Dispose(); } catch { }
            }
        }
    }

    public void Dispose()
    {
        try { _watchdogCts.Cancel(); } catch { }
        try { _watchdogTask.Wait(TimeSpan.FromSeconds(1)); } catch { }
        try { _pingProbeTask.Wait(TimeSpan.FromSeconds(1)); } catch { }
        try { _watchdogCts.Dispose(); } catch { }

        lock (_lifecycleLock)
        {
            StopActiveWorkerInternal();
            foreach (var ch in _subscribers.Values)
                ch.Writer.TryComplete();
            _subscribers.Clear();
        }
    }

    // ==================== SIMULATOR DATA ====================

    private void SeedSimulatedParty()
    {
        foreach (var p in SimProfiles)
            _combatants[p.Id] = new LiveCombatant(p.Id, p.Name, p.ClassName, p.Role, p.IsSelf);
    }

    private sealed class TargetDamageTracker
    {
        public ulong TargetId { get; }
        public string TargetName { get; set; }
        public int MobCode { get; private set; }
        public bool IsBoss { get; private set; }
        public bool IsDummy { get; private set; }
        public bool IsAbyss { get; private set; }
        public DateTime FirstHitUtc { get; }
        public DateTime LastHitUtc { get; private set; }
        public long TotalDamage { get; private set; }
        public long BaseDamage { get; private set; }
        public long MultihitDamage { get; private set; }
        public int Hits { get; private set; }
        public int Crits { get; private set; }

        public TargetDamageTracker(ulong targetId, string targetName, int mobCode, bool isBoss, bool isDummy, bool isAbyss, DateTime firstHitUtc)
        {
            TargetId = targetId;
            TargetName = targetName;
            MobCode = mobCode;
            IsBoss = isBoss;
            IsDummy = isDummy;
            IsAbyss = isAbyss;
            FirstHitUtc = firstHitUtc;
            LastHitUtc = firstHitUtc;
        }

        public void UpdateMobMetadata(string targetName, int mobCode, bool isBoss, bool isDummy, bool isAbyss)
        {
            if (!string.IsNullOrWhiteSpace(targetName) && !targetName.StartsWith("Ziel #", StringComparison.Ordinal))
                TargetName = targetName;
            if (mobCode > 0) MobCode = mobCode;
            if (isBoss) IsBoss = true;
            if (isDummy) IsDummy = true;
            if (isAbyss) IsAbyss = true;
        }

        public void RecordHit(Aion2DamageEvent ev, DateTime nowUtc)
        {
            LastHitUtc = nowUtc;
            TotalDamage += ev.Amount;
            BaseDamage += ev.BaseDamage > 0 ? ev.BaseDamage : ev.Amount;
            MultihitDamage += ev.MultihitDamage;
            Hits++;
            if (ev.IsCrit) Crits++;
        }

        public TargetDamageSummaryDto ToDto()
        {
            double dur = Math.Max(1.0, (LastHitUtc - FirstHitUtc).TotalSeconds);
            return new TargetDamageSummaryDto
            {
                TargetId = TargetId,
                TargetName = TargetName,
                MobCode = MobCode,
                IsBoss = IsBoss,
                IsDummy = IsDummy,
                IsAbyss = IsAbyss,
                TotalDamage = TotalDamage,
                BaseDamage = BaseDamage,
                MultihitDamage = MultihitDamage,
                DurationSeconds = Math.Round(dur, 1),
                Dps = Math.Round(TotalDamage / dur, 1),
                Hits = Hits,
                Crits = Crits
            };
        }
    }

    private sealed class LiveCombatant
    {
        public string Id { get; }
        public string Name { get; private set; }
        public string ClassName { get; private set; }
        public string Role { get; private set; }
        public bool IsSelf { get; private set; }
        public long TotalDamage { get; private set; }
        public long BaseDamage { get; private set; }
        public long MultihitDamage { get; private set; }
        public long TotalHealing { get; set; }
        public long MaxHit { get; private set; }
        public int Hits { get; private set; }
        public int Crits { get; private set; }
        public int MultihitProcs { get; private set; }
        public int MultihitCount { get; private set; }
        public int BackAttacks { get; private set; }
        public int FrontAttacks { get; private set; }
        public long FrontAttackDamage { get; private set; }
        public int DoubleHits { get; private set; }
        public int PerfectHits { get; private set; }
        public int Parries { get; private set; }
        private readonly Dictionary<string, LiveSkill> _skills = new(StringComparer.OrdinalIgnoreCase);

        public LiveCombatant(string id, string name, string className, string role, bool isSelf)
        {
            Id = id;
            Name = name;
            ClassName = className;
            Role = role;
            IsSelf = isSelf;
        }

        public void UpdateIdentity(string name, bool isSelf, bool forceSelfFlag = false)
        {
            if (!string.IsNullOrWhiteSpace(name)) Name = name;
            if (forceSelfFlag) IsSelf = isSelf;
            else if (isSelf) IsSelf = true;
        }

        public void MergeFrom(LiveCombatant other)
        {
            if (other is null || ReferenceEquals(this, other)) return;
            TotalDamage += other.TotalDamage;
            BaseDamage += other.BaseDamage;
            MultihitDamage += other.MultihitDamage;
            TotalHealing += other.TotalHealing;
            if (other.MaxHit > MaxHit) MaxHit = other.MaxHit;
            Hits += other.Hits;
            Crits += other.Crits;
            MultihitProcs += other.MultihitProcs;
            MultihitCount += other.MultihitCount;
            BackAttacks += other.BackAttacks;
            FrontAttacks += other.FrontAttacks;
            FrontAttackDamage += other.FrontAttackDamage;
            DoubleHits += other.DoubleHits;
            PerfectHits += other.PerfectHits;
            Parries += other.Parries;

            foreach (var (skName, skOther) in other._skills)
            {
                if (!_skills.TryGetValue(skName, out var sk))
                {
                    sk = new LiveSkill(skOther.SkillCode, skOther.SkillName, skOther.IconUrl);
                    _skills[skName] = sk;
                }
                else
                {
                    if (sk.SkillCode == 0 && skOther.SkillCode > 0) sk.SkillCode = skOther.SkillCode;
                    if (string.IsNullOrWhiteSpace(sk.IconUrl) && !string.IsNullOrWhiteSpace(skOther.IconUrl)) sk.IconUrl = skOther.IconUrl;
                }
                sk.TotalDamage += skOther.TotalDamage;
                sk.MultihitDamage += skOther.MultihitDamage;
                sk.MultihitCount += skOther.MultihitCount;
                sk.Hits += skOther.Hits;
                sk.Crits += skOther.Crits;
                sk.BackAttacks += skOther.BackAttacks;
                sk.FrontAttacks += skOther.FrontAttacks;
                sk.FrontAttackDamage += skOther.FrontAttackDamage;
                sk.DoubleHits += skOther.DoubleHits;
                if (skOther.MaxHit > sk.MaxHit) sk.MaxHit = skOther.MaxHit;
            }
        }

        public void UpdateClass(string className, string role)
        {
            if (!string.IsNullOrWhiteSpace(className)) ClassName = className;
            if (!string.IsNullOrWhiteSpace(role)) Role = role;
        }

        public void RecordDamage(
            int skillCode,
            string skillName,
            string iconUrl,
            long amount,
            bool isCrit,
            long baseDamage = 0,
            long multihitDamage = 0,
            int multihitCount = 0,
            bool isBackAttack = false,
            bool isFrontAttack = false,
            bool isDoubleDamage = false,
            bool isPerfect = false,
            bool isParry = false)
        {
            TotalDamage += amount;
            BaseDamage += baseDamage > 0 ? baseDamage : amount;
            MultihitDamage += multihitDamage;
            Hits++;
            if (isCrit) Crits++;
            if (multihitCount > 0)
            {
                MultihitProcs++;
                MultihitCount += multihitCount;
            }
            if (isBackAttack) BackAttacks++;
            if (isFrontAttack)
            {
                FrontAttacks++;
                FrontAttackDamage += amount;
            }
            if (isDoubleDamage) DoubleHits++;
            if (isPerfect) PerfectHits++;
            if (isParry) Parries++;
            if (amount > MaxHit) MaxHit = amount;

            if (!_skills.TryGetValue(skillName, out var sk))
            {
                sk = new LiveSkill(skillCode, skillName, iconUrl);
                _skills[skillName] = sk;
            }
            else
            {
                if (sk.SkillCode == 0 && skillCode > 0) sk.SkillCode = skillCode;
                if (string.IsNullOrWhiteSpace(sk.IconUrl) && !string.IsNullOrWhiteSpace(iconUrl)) sk.IconUrl = iconUrl;
            }
            sk.TotalDamage += amount;
            sk.MultihitDamage += multihitDamage;
            if (multihitCount > 0) sk.MultihitCount += multihitCount;
            sk.Hits++;
            if (isCrit) sk.Crits++;
            if (isBackAttack) sk.BackAttacks++;
            if (isFrontAttack)
            {
                sk.FrontAttacks++;
                sk.FrontAttackDamage += amount;
            }
            if (isDoubleDamage) sk.DoubleHits++;
            if (amount > sk.MaxHit) sk.MaxHit = amount;
        }

        public CombatantDto ToDto(double durationSec, long partyTotalDamage) => new()
        {
            Id = Id,
            Name = Name,
            ClassName = ClassName,
            Role = Role,
            IsSelf = IsSelf,
            TotalDamage = TotalDamage,
            BaseDamage = BaseDamage,
            MultihitDamage = MultihitDamage,
            MultihitCount = MultihitCount,
            MultihitPercent = Hits > 0 ? Math.Round(MultihitProcs * 100.0 / Hits, 1) : 0,
            TotalHealing = TotalHealing,
            Dps = Math.Round(TotalDamage / durationSec, 1),
            Hps = Math.Round(TotalHealing / durationSec, 1),
            DamageSharePercent = partyTotalDamage > 0
                ? Math.Round(TotalDamage * 100.0 / partyTotalDamage, 1)
                : 0,
            CritPercent = Hits > 0 ? Math.Round(Crits * 100.0 / Hits, 1) : 0,
            BackAttacks = BackAttacks,
            BackAttackPercent = Hits > 0 ? Math.Round(BackAttacks * 100.0 / Hits, 1) : 0,
            FrontAttacks = FrontAttacks,
            FrontAttackPercent = Hits > 0 ? Math.Round(FrontAttacks * 100.0 / Hits, 1) : 0,
            FrontAttackDamage = FrontAttackDamage,
            DoubleHits = DoubleHits,
            DoubleHitPercent = Hits > 0 ? Math.Round(DoubleHits * 100.0 / Hits, 1) : 0,
            PerfectHits = PerfectHits,
            Parries = Parries,
            MaxHit = MaxHit,
            Hits = Hits,
            Crits = Crits,
            TopSkills = _skills.Values
                .OrderByDescending(s => s.TotalDamage)
                .Take(8)
                .Select(s => new SkillBreakdownDto
                {
                    SkillCode = s.SkillCode,
                    SkillName = s.SkillName,
                    IconUrl = s.IconUrl,
                    TotalDamage = s.TotalDamage,
                    MultihitDamage = s.MultihitDamage,
                    MultihitCount = s.MultihitCount,
                    Hits = s.Hits,
                    Crits = s.Crits,
                    BackAttacks = s.BackAttacks,
                    FrontAttacks = s.FrontAttacks,
                    FrontAttackPercent = s.Hits > 0 ? Math.Round(s.FrontAttacks * 100.0 / s.Hits, 1) : 0,
                    FrontAttackDamage = s.FrontAttackDamage,
                    DoubleHits = s.DoubleHits,
                    MaxHit = s.MaxHit,
                    SharePercent = TotalDamage > 0
                        ? Math.Round(s.TotalDamage * 100.0 / TotalDamage, 1)
                        : 0
                })
                .ToList()
        };

        public CombatantExtendedDto ToExtendedDto(double durationSec, Aion2CatalogService catalog) => new()
        {
            Id = Id,
            Name = Name,
            ClassName = ClassName,
            ClassIconUrl = catalog.GetClassIconPath(ClassName),
            IsSelf = IsSelf,
            TotalDamage = TotalDamage,
            BaseDamage = BaseDamage,
            MultihitDamage = MultihitDamage,
            Dps = Math.Round(TotalDamage / durationSec, 1),
            Hits = Hits,
            Crits = Crits,
            CritPercent = Hits > 0 ? Math.Round(Crits * 100.0 / Hits, 1) : 0,
            MultihitCount = MultihitCount,
            MultihitPercent = Hits > 0 ? Math.Round(MultihitProcs * 100.0 / Hits, 1) : 0,
            BackAttacks = BackAttacks,
            BackAttackPercent = Hits > 0 ? Math.Round(BackAttacks * 100.0 / Hits, 1) : 0,
            FrontAttacks = FrontAttacks,
            FrontAttackPercent = Hits > 0 ? Math.Round(FrontAttacks * 100.0 / Hits, 1) : 0,
            FrontAttackDamage = FrontAttackDamage,
            DoubleHits = DoubleHits,
            DoubleHitPercent = Hits > 0 ? Math.Round(DoubleHits * 100.0 / Hits, 1) : 0,
            PerfectHits = PerfectHits,
            Parries = Parries
        };
    }

    private sealed class LiveSkill
    {
        public int SkillCode { get; set; }
        public string SkillName { get; }
        public string IconUrl { get; set; }
        public long TotalDamage { get; set; }
        public long MultihitDamage { get; set; }
        public int MultihitCount { get; set; }
        public int Hits { get; set; }
        public int Crits { get; set; }
        public int BackAttacks { get; set; }
        public int FrontAttacks { get; set; }
        public long FrontAttackDamage { get; set; }
        public int DoubleHits { get; set; }
        public long MaxHit { get; set; }
        public LiveSkill(int skillCode, string name, string iconUrl)
        {
            SkillCode = skillCode;
            SkillName = name;
            IconUrl = iconUrl;
        }
    }

    private sealed record SimSkill(string Name, int BasePower, bool IsHeal = false, int SkillCode = 0);
    private sealed record SimProfile(string Id, string Name, string ClassName, string Role, bool IsSelf, double CritChance, SimSkill[] Skills);

    private static readonly SimProfile[] SimProfiles =
    {
        new("sim-self", "Du (Main)", "Sorcerer", "DPS", true, 0.36, new[]
        {
            new SimSkill("Aether Meteor", 46000),
            new SimSkill("Glacial Shard", 31500),
            new SimSkill("Flame Fusion", 28000),
            new SimSkill("Storm Strike", 38500),
            new SimSkill("Arcane Combustion", 25000)
        }),
        new("sim-vaeloria", "Vaeloria", "Assassin", "DPS", false, 0.44, new[]
        {
            new SimSkill("Shadow Ambush", 39000),
            new SimSkill("Fang Strike", 24500),
            new SimSkill("Whirlwind Slash", 29000),
            new SimSkill("Bloodburst", 35000)
        }),
        new("sim-kaelen", "Kaelen", "Brawler", "DPS", false, 0.34, new[]
        {
            new SimSkill("Fist of Azphel", 41000),
            new SimSkill("Seismic Uppercut", 31000),
            new SimSkill("Meteor Knuckle", 36500),
            new SimSkill("Aether Gauntlet Slam", 26000)
        }),
        new("sim-nyxara", "Nyxara", "Spiritmaster", "DPS", false, 0.35, new[]
        {
            new SimSkill("Spirit Ruin", 42000),
            new SimSkill("Infernal Blight", 33500),
            new SimSkill("Vacuum Choke", 24000)
        }),
        new("sim-drakon", "Drakon", "Gladiator", "DPS", false, 0.38, new[]
        {
            new SimSkill("Cleave of Zikel", 39500),
            new SimSkill("Ferocious Strike", 31000),
            new SimSkill("Body Smash", 27500)
        }),
        new("sim-lyris", "Lyris", "Ranger", "DPS", false, 0.41, new[]
        {
            new SimSkill("Focused Shots", 34500),
            new SimSkill("Heart Shot", 39000),
            new SimSkill("Gale Arrow", 25500),
            new SimSkill("Snipe", 28500)
        }),
        new("sim-thalor", "Thalor", "Templar", "Tank", false, 0.22, new[]
        {
            new SimSkill("Punishment of Light", 18500),
            new SimSkill("Provoking Severe Blow", 14200),
            new SimSkill("Shield Bash", 11800),
            new SimSkill("Empyrean Armor", 9500, IsHeal: true)
        }),
        new("sim-mireille", "Mireille", "Chanter", "Support", false, 0.28, new[]
        {
            new SimSkill("Soul Crush", 21500),
            new SimSkill("Mountain Crash", 16800),
            new SimSkill("Recovery Spell", 19500, IsHeal: true),
            new SimSkill("Word of Life", 22500, IsHeal: true)
        }),
        new("sim-seraphina", "Seraphina", "Cleric", "Healer", false, 0.24, new[]
        {
            new SimSkill("Radiant Recovery", 31000, IsHeal: true),
            new SimSkill("Ripple of Healing", 38000, IsHeal: true),
            new SimSkill("Splendor of Rebirth", 26500, IsHeal: true),
            new SimSkill("Divine Spark", 14500)
        })
    };

    // ==================== NATIVE P/INVOKE ====================

    private static class NativeIpHelper
    {
        [DllImport("iphlpapi.dll", SetLastError = true)]
        public static extern uint GetExtendedTcpTable(
            IntPtr pTcpTable,
            ref int dwOutBufLen,
            bool sort,
            int ipVersion,
            int tblClass,
            uint reserved);

        [StructLayout(LayoutKind.Sequential)]
        public struct MibTcpRowOwnerPid
        {
            public uint State;
            public uint LocalAddr;
            public int LocalPort;
            public uint RemoteAddr;
            public int RemotePort;
            public uint OwningPid;
        }
    }

    private static class NativeNpcap
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetDllDirectory(string lpPathName);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern int pcap_findalldevs(out IntPtr alldevs, StringBuilder errbuf);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern void pcap_freealldevs(IntPtr alldevs);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern IntPtr pcap_create(string source, StringBuilder errbuf);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_set_snaplen(IntPtr p, int snaplen);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_set_promisc(IntPtr p, int promisc);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_set_timeout(IntPtr p, int to_ms);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_set_buffer_size(IntPtr p, int buffer_size);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_activate(IntPtr p);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern IntPtr pcap_open_live(string device, int snaplen, int promisc, int to_ms, StringBuilder errbuf);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_datalink(IntPtr p);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern int pcap_compile(IntPtr p, ref BpfProgram fp, string str, int optimize, uint netmask);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_setfilter(IntPtr p, ref BpfProgram fp);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern void pcap_freecode(ref BpfProgram fp);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int pcap_next_ex(IntPtr p, out IntPtr pkt_header, out IntPtr pkt_data);

        [DllImport("wpcap.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern void pcap_close(IntPtr p);

        [StructLayout(LayoutKind.Sequential)]
        public struct PcapIf
        {
            public IntPtr Next;
            public IntPtr Name;
            public IntPtr Description;
            public IntPtr Addresses;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PcapAddr
        {
            public IntPtr Next;
            public IntPtr Addr;
            public IntPtr Netmask;
            public IntPtr Broadaddr;
            public IntPtr Dstaddr;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BpfProgram
        {
            public uint BfLen;
            public IntPtr BfInsns;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PcapPktHdr
        {
            public int TvSec;
            public int TvUsec;
            public uint CapLen;
            public uint Len;
        }
    }
}
}

namespace Aion2Companion.Server.Models
{
    public sealed record Aion2PvpCombatSignal(
        ulong ActorId,
        string ActorName,
        string? ActorClass,
        int ActorServerId,
        ulong TargetId,
        string TargetName,
        string? TargetClass,
        int TargetServerId,
        long Amount,
        int SkillCode,
        string SkillName,
        bool IsSelfActor,
        bool IsSelfTarget,
        DateTime TimestampUtc);

    public sealed class LiveCombatTelemetryDto
    {
        public string EncounterName { get; set; } = "";
        public string SelfName { get; set; } = "";
        public string SelfClassName { get; set; } = "";
        public string SelfClassIconUrl { get; set; } = "";
        public double DurationSeconds { get; set; }
        public ulong ActiveTargetId { get; set; }
        public List<ActiveBuffDto> ActiveBuffs { get; set; } = new();
        public List<ActiveBuffDto> ActiveDebuffs { get; set; } = new();
        public List<ActiveBuffDto> LossOfControlEffects { get; set; } = new();
        public List<RecentSkillCastDto> RecentSkillCasts { get; set; } = new();
        public List<DamageTakenEntryDto> DamageTakenRecap { get; set; } = new();
        public List<PartyMemberTelemetryDto> PartyMembers { get; set; } = new();
        public List<TargetDamageSummaryDto> Targets { get; set; } = new();
        public List<CombatantExtendedDto> CombatantsExtended { get; set; } = new();

        // Combat overlay widgets
        public List<DamageNumberDto> RecentDamageNumbers { get; set; } = new();
        public List<ActionBarCooldownDto> ActionBarCooldowns { get; set; } = new();
        public List<ClassStackDto> ClassStacks { get; set; } = new();
        public long DamageTakenTotal { get; set; }
        public double DamageTakenDps { get; set; }
        public List<DamageTakenEntryDto> DeathRecap { get; set; } = new();
        public List<LossOfControlEntryDto> LossOfControl { get; set; } = new();
        public List<SkillPopupDto> SkillPopups { get; set; } = new();
        public TrainingDummyTelemetryDto TrainingDummy { get; set; } = new();
        public string PvpStatus { get; set; } = "";
        public PvpLiveSummaryDto PvpSummary { get; set; } = new();

        // Health & Party overlay widgets
        public EntityHealthDto BossHealth { get; set; } = new();
        public ResourceBarDto PlayerHealth { get; set; } = new();
        public ResourceBarDto PlayerStamina { get; set; } = new();
        public EntityHealthDto TargetHealth { get; set; } = new();
        public TargetPlayerDto? TargetPlayer { get; set; }
        public List<ActiveBuffDto> Buffs { get; set; } = new();
        public List<ActiveBuffDto> Debuffs { get; set; } = new();
        public List<ActiveBuffDto> TargetBuffs { get; set; } = new();
        public List<ActiveBuffDto> TargetDebuffs { get; set; } = new();
        public List<PartyFrameTelemetryDto> PartyFrames { get; set; } = new();
        public List<PartyDebuffEntryDto> PartyDebuffs { get; set; } = new();

        // World & Travel overlay widgets
        public List<LootPopupTelemetryDto> RecentLootPopups { get; set; } = new();
        public double FlightTimeSeconds { get; set; }
        public double FlightTimeMaxSeconds { get; set; } = 60.0;
        public double FlightPowerCurrent { get; set; }
        public double FlightPowerMax { get; set; }
        public int? LiveGamePingMs { get; set; }
        public HiddenCubeAlertDto HiddenCubeAlert { get; set; } = new();
    }

    public sealed class DamageNumberDto
    {
        public int SkillCode { get; set; }
        public string Skill { get; set; } = "";
        public string SkillIconUrl { get; set; } = "";
        public long Amount { get; set; }
        public bool IsCrit { get; set; }
        public bool IsDouble { get; set; }
        public bool IsMulti { get; set; }
        public bool IsHeal { get; set; }
        public string SourceName { get; set; } = "";
        public string TargetName { get; set; } = "";
        public long TimestampMs { get; set; }
    }

    public sealed class ActionBarCooldownDto
    {
        public int SkillCode { get; set; }
        public string SkillName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string Hotkey { get; set; } = "";
        public double CooldownTotalSeconds { get; set; }
        public double RemainingSeconds { get; set; }
        public bool IsReady { get; set; }
        public string LastCastUtc { get; set; } = "";
    }

    public sealed class ClassStackDto
    {
        public int SkillCode { get; set; }
        public string Name { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public int Stacks { get; set; } = 1;
        public int MaxStacks { get; set; } = 5;
        public double RemainingSeconds { get; set; }
    }

    public sealed class LossOfControlEntryDto
    {
        public int SkillCode { get; set; }
        public string Name { get; set; } = "";
        public string Category { get; set; } = "CC";
        public string IconUrl { get; set; } = "";
        public string TargetName { get; set; } = "";
        public bool IsSelf { get; set; }
        public double RemainingSeconds { get; set; }
        public double TotalSeconds { get; set; }
    }

    public sealed class SkillPopupDto
    {
        public string Id { get; set; } = "";
        public int SkillCode { get; set; }
        public string SkillName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string Tag { get; set; } = "CRIT";
        public long Amount { get; set; }
        public bool IsCrit { get; set; }
        public bool IsTheostone { get; set; }
        public long TimestampMs { get; set; }
    }

    public sealed class TrainingDummyTelemetryDto
    {
        public bool IsActive { get; set; }
        public string TargetName { get; set; } = "";
        public double Dps { get; set; }
        public long TotalDamage { get; set; }
        public double DurationSeconds { get; set; }
        public int Hits { get; set; }
        public double CritPercent { get; set; }
    }

    public sealed class PvpLiveSummaryDto
    {
        public bool InAbyss { get; set; }
        public string Zone { get; set; } = "";
        public int Kills { get; set; }
        public int Deaths { get; set; }
        public int Assists { get; set; }
        public long ApGained { get; set; }
        public bool InArena { get; set; }
        public string ArenaMode { get; set; } = "";
        public string ArenaOpponent { get; set; } = "";
        public string ArenaOpponentClass { get; set; } = "";
        public string StatusText { get; set; } = "";
    }

    public sealed class EntityHealthDto
    {
        public ulong EntityId { get; set; }
        public string Name { get; set; } = "";
        public long CurrentHp { get; set; }
        public long MaxHp { get; set; }
        public double Percent { get; set; } = 100.0;
        public bool IsBoss { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class ResourceBarDto
    {
        public long Current { get; set; }
        public long Max { get; set; }
        public long Shield { get; set; }
        public double Percent { get; set; } = 100.0;
    }

    public sealed class TargetPlayerDto
    {
        public ulong EntityId { get; set; }
        public string Name { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string ClassIconUrl { get; set; } = "";
        public int CombatPower { get; set; }
        public int ServerId { get; set; }
    }

    public sealed class PartyFrameTelemetryDto
    {
        public ulong EntityId { get; set; }
        public string Name { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string ClassIconUrl { get; set; } = "";
        public string Role { get; set; } = "DPS";
        public long HpCurrent { get; set; }
        public long HpMax { get; set; }
        public double HpPercent { get; set; } = 100.0;
        public bool IsLeader { get; set; }
        public bool IsSelf { get; set; }
        public bool IsDead { get; set; }
        public bool IsReady { get; set; } = true;
        public bool InCombat { get; set; }
        public double Dps { get; set; }
        public string LastSeenUtc { get; set; } = "";
        public int ActiveDebuffCount { get; set; }
    }

    public sealed class PartyDebuffEntryDto
    {
        public ulong MemberEntityId { get; set; }
        public string MemberName { get; set; } = "";
        public int SkillCode { get; set; }
        public string SkillName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public double RemainingSeconds { get; set; }
        public bool IsLossOfControl { get; set; }
    }

    public sealed class LootPopupTelemetryDto
    {
        public string Id { get; set; } = "";
        public string ItemName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string Rarity { get; set; } = "Unique";
        public int Quantity { get; set; } = 1;
        public long EstimatedKinah { get; set; }
        public string Source { get; set; } = "";
        public string TimestampUtc { get; set; } = "";
        public bool IsFresh { get; set; } = true;
    }

    public sealed class HiddenCubeAlertDto
    {
        public bool Active { get; set; }
        public string Zone { get; set; } = "";
        public string Hint { get; set; } = "";
        public int DistanceMeters { get; set; }
        public string DetectedAtUtc { get; set; } = "";
    }

    public sealed class CombatantExtendedDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string ClassIconUrl { get; set; } = "";
        public bool IsSelf { get; set; }
        public long TotalDamage { get; set; }
        public long BaseDamage { get; set; }
        public long MultihitDamage { get; set; }
        public double Dps { get; set; }
        public int Hits { get; set; }
        public int Crits { get; set; }
        public double CritPercent { get; set; }
        public int MultihitCount { get; set; }
        public double MultihitPercent { get; set; }
        public int BackAttacks { get; set; }
        public double BackAttackPercent { get; set; }
        public int FrontAttacks { get; set; }
        public double FrontAttackPercent { get; set; }
        public long FrontAttackDamage { get; set; }
        public int DoubleHits { get; set; }
        public double DoubleHitPercent { get; set; }
        public int PerfectHits { get; set; }
        public int Parries { get; set; }
    }

    public sealed class TargetDamageSummaryDto
    {
        public ulong TargetId { get; set; }
        public string TargetName { get; set; } = "";
        public int MobCode { get; set; }
        public bool IsBoss { get; set; }
        public bool IsDummy { get; set; }
        public bool IsAbyss { get; set; }
        public long TotalDamage { get; set; }
        public long BaseDamage { get; set; }
        public long MultihitDamage { get; set; }
        public double DurationSeconds { get; set; }
        public double Dps { get; set; }
        public int Hits { get; set; }
        public int Crits { get; set; }
    }

    public sealed class ActiveBuffDto
    {
        public ulong TargetId { get; set; }
        public string TargetName { get; set; } = "";
        public bool IsSelfTarget { get; set; }
        public ulong SourceId { get; set; }
        public int SkillCode { get; set; }
        public string SkillName { get; set; } = "";
        public string SkillIconUrl { get; set; } = "";
        public int DurationMs { get; set; }
        public double RemainingSeconds { get; set; }
        public int Stacks { get; set; } = 1;
        public bool IsDebuff { get; set; }
        public bool IsLossOfControl { get; set; }
        public string AppliedUtc { get; set; } = "";
        public string ExpiresUtc { get; set; } = "";
    }

    public sealed class RecentSkillCastDto
    {
        public ulong ActorId { get; set; }
        public string ActorName { get; set; } = "";
        public bool IsSelf { get; set; }
        public ulong TargetId { get; set; }
        public int SkillCode { get; set; }
        public string SkillName { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string SkillIconUrl { get; set; } = "";
        public string TimestampUtc { get; set; } = "";
    }

    public sealed class DamageTakenEntryDto
    {
        public string TimestampUtc { get; set; } = "";
        public string Timestamp { get; set; } = "";
        public ulong SourceId { get; set; }
        public string SourceName { get; set; } = "";
        public ulong TargetId { get; set; }
        public string TargetName { get; set; } = "";
        public int SkillCode { get; set; }
        public string SkillName { get; set; } = "";
        public string SkillIconUrl { get; set; } = "";
        public long Amount { get; set; }
        public bool IsCrit { get; set; }
        public bool IsDot { get; set; }
    }

    public sealed class PartyMemberTelemetryDto
    {
        public ulong EntityId { get; set; }
        public string Name { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string ClassIconUrl { get; set; } = "";
        public string Role { get; set; } = "DPS";
        public int ServerId { get; set; }
        public bool IsLeader { get; set; }
        public bool IsSelf { get; set; }
        public bool IsReady { get; set; } = true;
        public bool InCombat { get; set; }
        public double Dps { get; set; }
        public double HpPercent { get; set; } = 100.0;
        public string LastSeenUtc { get; set; } = "";
    }
}
