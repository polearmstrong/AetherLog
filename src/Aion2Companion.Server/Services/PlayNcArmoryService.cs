using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services
{

public class PlayNcArmoryService
{
    private const string ChromeUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36";

    private const string ProfileImgHost = "https://profileimg.plaync.com";
    private const string DefaultCdnHost = "https://assets.playnccdn.com";

    private static readonly Regex HtmlTagRegex = new("<.*?>", RegexOptions.Compiled);
    private static readonly Regex TahavathaRegex = new("tahavatha", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly ConfigStore _store;
    private readonly SoulResonanceService _resonance;
    private Aion2IndexService? _indexService;
    private readonly HttpClient _http;
    private readonly List<CharacterDetailDto> _demoCharacters;
    private string _lastLanguage;

    public Aion2IndexService? IndexFallbackService
    {
        get => _indexService;
        set => _indexService = value;
    }

    private sealed record PingSmoothingState(int LastStableMs, int ConsecutiveSpikes, DateTime UpdatedUtc);

    private static long _foregroundBusyUntilTickMs;
    public static long ForegroundBusyUntilTickMs => Volatile.Read(ref _foregroundBusyUntilTickMs);

    public static void SignalForegroundArmoryBusy(int ms = 12_000)
    {
        if (ms <= 0) return;
        var target = Environment.TickCount64 + ms;
        while (true)
        {
            var current = Volatile.Read(ref _foregroundBusyUntilTickMs);
            if (current >= target)
                return;
            if (Interlocked.CompareExchange(ref _foregroundBusyUntilTickMs, target, current) == current)
                return;
        }
    }

    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, List<ServerStatusDto> Data)> _serverCache = new();
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, Dictionary<int, string> Data)> _pcDataCache = new();
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, ArmorySearchResponse Data)> _searchCache = new();
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, CharacterDetailDto Data)> _characterCache = new();
    private readonly ConcurrentDictionary<string, Task<ArmoryCharacterResponse>> _inFlightCharacters = new();
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, DaevanionBoardDetailDto Data)> _daevanionCache = new();
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, ServerPingSnapshotDto Data)> _pingCache = new();
    private readonly ConcurrentDictionary<string, PingSmoothingState> _pingSmoothing = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _knownServerFactions = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _pairingsLock = new();

    public event Action<CharacterDetailDto>? CharacterProfileFetched;

    /// <summary>
    /// Optional provider returning real in-game ping RTT (ms, 1..999) observed from live AION2.exe packets.
    /// When set and returning a valid value for the active region, GetLivePingSnapshotAsync returns it with PingSource = "ingame-packet".
    /// </summary>
    public Func<int?>? LiveInGamePingProvider { get; set; }
    public Action<int>? OnNetworkPingMeasured { get; set; }

    /// <summary>
    /// Optional provider returning Npcap / Combat-DB / kisk.app-observed 1-based specialty slot picks per skill ID for a player/class.
    /// Keys include normalized 8-digit PlayNC base skill IDs ((skillCode / 10000) * 10000) and raw skill codes.
    /// </summary>
    public Func<string, string?, Dictionary<int, List<int>>>? ObservedSpecialtiesProvider { get; set; }

    /// <summary>
    /// Optional provider returning the evidence source ("observed-live" | "kisk-api") per observed skill ID.
    /// </summary>
    public Func<string, string?, Dictionary<int, string>>? ObservedSpecialtySourcesProvider { get; set; }

    public IReadOnlyList<CharacterDetailDto> GetCachedCharacters() =>
        _characterCache.Values.Select(v => v.Data).ToList();

    public CharacterDetailDto? FindCachedCharacter(string? region, string? server, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var cleanName = name.Trim();
        var normRegion = string.IsNullOrWhiteSpace(region) ? "" : NormalizeRegion(region);
        var normServer = NormalizeServerName(server);
        var now = DateTime.UtcNow;

        CharacterDetailDto? bestMatch = null;
        int bestScore = -1;

        foreach (var kv in _characterCache)
        {
            var data = kv.Value.Data;
            if (data is null || !string.Equals(data.Name?.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(normRegion) &&
                !string.Equals(NormalizeRegion(data.Region), normRegion, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(normServer) &&
                !string.IsNullOrWhiteSpace(data.Server) &&
                !string.Equals(NormalizeServerName(data.Server), normServer, StringComparison.OrdinalIgnoreCase))
                continue;

            int score = 0;
            if (kv.Value.ExpiresUtc > now) score += 8;
            if (kv.Key.EndsWith(":True", StringComparison.Ordinal)) score += 4;
            if (data.Equipment.Count > 0) score += 2;
            if (data.CombatPower > 0) score += 1;

            if (score > bestScore)
            {
                bestScore = score;
                bestMatch = data;
            }
        }

        return bestMatch;
    }

    public PlayNcArmoryService(
        ConfigStore store,
        SoulResonanceService? resonance = null,
        Aion2IndexService? indexService = null)
    {
        _store = store;
        _resonance = resonance ?? new SoulResonanceService(store);
        _indexService = indexService;
        _lastLanguage = NormalizeLangCode(_store.GetSettings().Language);
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", ChromeUserAgent);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _demoCharacters = BuildDemoRoster();
        PurgeLegacyDemoPins();

        _store.SettingsChanged += OnSettingsChanged;
    }

    private void OnSettingsChanged(UserSettings updated)
    {
        var nextLang = NormalizeLangCode(updated.Language);
        if (!string.Equals(_lastLanguage, nextLang, StringComparison.OrdinalIgnoreCase))
        {
            _lastLanguage = nextLang;
            ClearLanguageCaches();
        }
    }

    /// <summary>
    /// Clears all language-dependent PlayNC caches (character detail, equipment, daevanion, pcdata, servers)
    /// so switching DE &lt;-&gt; EN immediately fetches pure English or pure German from PlayNC.
    /// </summary>
    public void ClearLanguageCaches()
    {
        _characterCache.Clear();
        _searchCache.Clear();
        _daevanionCache.Clear();
        _pcDataCache.Clear();
        _serverCache.Clear();
    }

    private static string NormalizeLangCode(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return "de";
        return lang.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "de";
    }

    public static string NormalizeServerName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        return TahavathaRegex.Replace(name.Trim(), "Tahabata");
    }

    // ==================== REGION ROUTING ====================

    public static string NormalizeRegion(string? region)
    {
        var r = (region ?? "eu").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(r)) return "eu";
        return r switch
        {
            "eu" or "europe" or "emea" => "eu",
            "nae" or "naev" or "na" or "na-east" or "na_east" or "naeast" or "na east" or "us-east" or "useast" => "nae",
            "naw" or "na-west" or "na_west" or "nawest" or "na west" or "us-west" or "uswest" => "naw",
            "la" or "sa" or "latam" or "latin-america" or "latin_america" or "latin america" or "south-america" or "south america" => "la",
            "as" or "asia" or "sea" or "ap" or "apac" => "as",
            "kr" or "korea" => "kr",
            "tw" or "taiwan" => "tw",
            _ => "eu"
        };
    }

    public static string? InferRegionFromServerId(int serverId)
    {
        if (serverId <= 0) return null;
        var mod = serverId >= 2000 ? serverId - 1000 : serverId;
        return mod switch
        {
            >= 1100 and <= 1199 => "nae",
            >= 1200 and <= 1299 => "naw",
            >= 1300 and <= 1399 => "eu",
            >= 1400 and <= 1499 => "la",
            >= 1500 and <= 1599 => "as",
            _ => null
        };
    }

    private sealed record PlayNcRoute(
        string Region,
        string SiteOrigin,
        string LocalePath,
        string LangParam,
        bool IsDe,
        string ServersUrl,
        string PcDataUrl,
        string SearchBaseUrl,
        string InfoBaseUrl,
        string EquipmentBaseUrl,
        string DaevanionDetailBaseUrl,
        bool IncludeRegionParam,
        bool IsGlobalSearch);

    private PlayNcRoute ResolveRoute(string? regionParam, string? langOverride = null, int? serverIdHint = null)
    {
        var settings = _store.GetSettings();
        var inferredFromServer = serverIdHint is > 0 ? InferRegionFromServerId(serverIdHint.Value) : null;
        string reg;
        if (!string.IsNullOrWhiteSpace(inferredFromServer))
        {
            // Global server IDs (11xx/21xx=nae, 12xx/22xx=naw, 13xx/23xx=eu, 14xx/24xx=la, 15xx/25xx=as)
            // are strictly non-overlapping and authoritative even if a caller omitted or mismatched region.
            reg = inferredFromServer;
        }
        else if (!string.IsNullOrWhiteSpace(regionParam))
        {
            reg = NormalizeRegion(regionParam);
        }
        else
        {
            reg = NormalizeRegion(settings.DefaultRegion);
        }
        var effectiveLang = string.IsNullOrWhiteSpace(langOverride) ? settings.Language : langOverride;
        var isDe = (effectiveLang ?? "de").Trim().StartsWith("de", StringComparison.OrdinalIgnoreCase);

        if (reg == "kr")
        {
            return new PlayNcRoute(
                "kr",
                "https://aion2.plaync.com",
                "/ko-kr",
                "ko-KR",
                isDe,
                "https://aion2.plaync.com/api/gameinfo/servers?lang=ko-KR",
                "https://aion2.plaync.com/api/gameinfo/pcdata?lang=ko-KR",
                "https://aion2.plaync.com/api/search/character",
                "https://aion2.plaync.com/api/character/info",
                "https://aion2.plaync.com/api/character/equipment",
                "https://aion2.plaync.com/api/character/daevanion/detail",
                IncludeRegionParam: false,
                IsGlobalSearch: false);
        }

        if (reg == "tw")
        {
            return new PlayNcRoute(
                "tw",
                "https://tw.ncsoft.com/aion2",
                "",
                "zh",
                isDe,
                "https://tw.ncsoft.com/aion2/api/gameinfo/servers?lang=zh",
                "https://tw.ncsoft.com/aion2/api/gameinfo/pcdata?lang=zh",
                "https://tw.ncsoft.com/aion2/api/search/character",
                "https://tw.ncsoft.com/aion2/api/character/info",
                "https://tw.ncsoft.com/aion2/api/character/equipment",
                "https://tw.ncsoft.com/aion2/api/character/daevanion/detail",
                IncludeRegionParam: false,
                IsGlobalSearch: false);
        }

        var localePath = isDe ? "/de-de" : "/en-us";
        var langParam = isDe ? "de-DE" : "en-US";
        var searchBase = string.IsNullOrWhiteSpace(settings.ArmoryEndpoints?.SearchBaseUrl)
            ? "https://api-search.plaync.com/aion2global/search/v2/character"
            : settings.ArmoryEndpoints.SearchBaseUrl.TrimEnd('/');
        var infoBase = string.IsNullOrWhiteSpace(settings.ArmoryEndpoints?.InfoBaseUrl)
            ? "https://aion2.plaync.com/api/character/info"
            : settings.ArmoryEndpoints.InfoBaseUrl.TrimEnd('/');
        var equipBase = string.IsNullOrWhiteSpace(settings.ArmoryEndpoints?.EquipmentBaseUrl)
            ? "https://aion2.plaync.com/api/character/equipment"
            : settings.ArmoryEndpoints.EquipmentBaseUrl.TrimEnd('/');

        return new PlayNcRoute(
            reg,
            "https://aion2.plaync.com",
            localePath,
            langParam,
            isDe,
            $"https://aion2.plaync.com{localePath}/api/gameinfo/servers?lang={langParam}&region={reg}",
            $"https://aion2.plaync.com{localePath}/api/gameinfo/pcdata?lang={langParam}&region={reg}",
            searchBase,
            infoBase,
            equipBase,
            "https://aion2.plaync.com/api/character/daevanion/detail",
            IncludeRegionParam: true,
            IsGlobalSearch: true);
    }

    // ==================== REAL REGIONAL TCP PING ====================

    public async Task<int> MeasureRegionalPingAsync(string region, CancellationToken ct = default)
    {
        var snapshot = await GetLivePingSnapshotAsync(region, ct);
        return snapshot.PingMs;
    }

    public async Task<ServerPingSnapshotDto> GetLivePingSnapshotAsync(string? region = null, CancellationToken ct = default)
    {
        var settings = _store.GetSettings();
        var reg = NormalizeRegion(string.IsNullOrWhiteSpace(region) ? settings.DefaultRegion : region);
        var defaultReg = NormalizeRegion(settings.DefaultRegion);
        bool isActiveRegion = string.IsNullOrWhiteSpace(region) || reg == defaultReg;

        if (_pingCache.TryGetValue(reg, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            return cached.Data;
        }

        var candidates = new List<(string Host, int Port, bool IsLiveGame)>();

        // 1. PRIMARY: Direct warm TCP SYN-ACK probe to the live established AION2.exe game server endpoint!
        //    Unlike 0x3603 application heartbeats (which include 50-100ms UE5 server tick + pcap buffering),
        //    direct warm TCP SYN-ACK measures the true network RTT (~9-15ms in EU).
        if (isActiveRegion || reg == "eu")
        {
            var liveEndpoint = FindLiveAion2GameEndpoint();
            if (liveEndpoint is not null)
                candidates.Add((liveEndpoint.Value.Host, liveEndpoint.Value.Port, true));
        }

        // 2. Regional PlayNC / NC / AWS game-region hosts
        foreach (var h in GetRegionalPingHosts(reg))
            candidates.Add((h.Host, h.Port, false));

        ServerPingSnapshotDto? measured = null;
        var seenHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (host, port, isLiveGame) in candidates)
        {
            if (!seenHosts.Add($"{host}:{port}"))
                continue;

            var rtt = await ProbeTcpRttAsync(host, port, ct);
            if (rtt is > 0)
            {
                var stabilizedMs = SmoothRegionalPing(reg, rtt.Value);
                if (isActiveRegion)
                {
                    try { OnNetworkPingMeasured?.Invoke(stabilizedMs); } catch { }
                }

                measured = new ServerPingSnapshotDto
                {
                    Region = reg,
                    PingMs = stabilizedMs,
                    TargetHost = isLiveGame ? $"{host}:{port} (AION2.exe)" : $"{host}:{port}",
                    MeasuredAtUtc = DateTime.UtcNow.ToString("O"),
                    Status = "Online",
                    PingSource = isLiveGame ? "game-tcp" : "tcp"
                };
                break;
            }
        }

        // 3. Fallback to in-game packet RTT only if direct TCP probes were blocked (e.g. strict VPN/proxy)
        if (measured is null && isActiveRegion)
        {
            int? inGameMs = null;
            try { inGameMs = LiveInGamePingProvider?.Invoke(); } catch { }
            if (inGameMs is >= 1 and <= 999)
            {
                measured = new ServerPingSnapshotDto
                {
                    Region = reg,
                    PingMs = inGameMs.Value,
                    TargetHost = "AION2.exe (In-Game)",
                    MeasuredAtUtc = DateTime.UtcNow.ToString("O"),
                    Status = "Online",
                    PingSource = "ingame-packet"
                };
            }
        }

        measured ??= new ServerPingSnapshotDto
        {
            Region = reg,
            PingMs = _pingSmoothing.TryGetValue(reg, out var prevState) && (DateTime.UtcNow - prevState.UpdatedUtc).TotalMinutes < 10
                ? prevState.LastStableMs
                : GetFallbackRegionalPing(reg),
            TargetHost = candidates.Count > 0 ? $"{candidates[0].Host}:{candidates[0].Port}" : "aion2.plaync.com:443",
            MeasuredAtUtc = DateTime.UtcNow.ToString("O"),
            Status = "Offline",
            PingSource = "tcp"
        };

        var ttl = string.Equals(measured.Status, "Online", StringComparison.OrdinalIgnoreCase)
            ? (isActiveRegion ? TimeSpan.FromSeconds(8) : TimeSpan.FromSeconds(15))
            : TimeSpan.FromSeconds(4);
        if (!ct.IsCancellationRequested)
            _pingCache[reg] = (DateTime.UtcNow.Add(ttl), measured);
        return measured;
    }

    private int SmoothRegionalPing(string region, int rawMedianMs)
    {
        var now = DateTime.UtcNow;
        var clamped = Math.Clamp(rawMedianMs, 1, 999);

        if (!_pingSmoothing.TryGetValue(region, out var prev) ||
            (now - prev.UpdatedUtc).TotalMinutes > 5)
        {
            _pingSmoothing[region] = new PingSmoothingState(clamped, 0, now);
            return clamped;
        }

        var spikeThreshold = Math.Max(prev.LastStableMs * 3, prev.LastStableMs + 120);
        if (clamped > spikeThreshold)
        {
            var nextSpikes = prev.ConsecutiveSpikes + 1;
            if (nextSpikes < 2)
            {
                // Reject isolated single-cycle spike / transient TCP SYN retransmit
                _pingSmoothing[region] = new PingSmoothingState(prev.LastStableMs, nextSpikes, now);
                return prev.LastStableMs;
            }

            // Sustained high latency confirmed across consecutive measurement cycles
            var accepted = (int)Math.Round(prev.LastStableMs * 0.30 + clamped * 0.70);
            _pingSmoothing[region] = new PingSmoothingState(accepted, 0, now);
            return accepted;
        }

        // Smooth normal jitter (EWMA weighted toward fresh median)
        var smoothed = Math.Max(1, (int)Math.Round(prev.LastStableMs * 0.35 + clamped * 0.65));
        _pingSmoothing[region] = new PingSmoothingState(smoothed, 0, now);
        return smoothed;
    }

    private static (string Host, int Port)[] GetRegionalPingHosts(string region) => region switch
    {
        "eu" => new[]
        {
            ("193.202.112.115", 13328),
            ("ec2.eu-central-1.amazonaws.com", 443),
            ("s3.eu-central-1.amazonaws.com", 443),
            ("aion2.plaync.com", 443)
        },
        "nae" => new[]
        {
            ("ec2.us-east-1.amazonaws.com", 443),
            ("s3.us-east-1.amazonaws.com", 443),
            ("aion2.plaync.com", 443)
        },
        "naw" => new[]
        {
            ("ec2.us-west-2.amazonaws.com", 443),
            ("s3.us-west-2.amazonaws.com", 443),
            ("aion2.plaync.com", 443)
        },
        "la" => new[]
        {
            ("ec2.sa-east-1.amazonaws.com", 443),
            ("aion2.plaync.com", 443)
        },
        "as" => new[]
        {
            ("ec2.ap-southeast-1.amazonaws.com", 443),
            ("aion2.plaync.com", 443)
        },
        "kr" => new[]
        {
            ("aion2.plaync.com", 443),
            ("ec2.ap-northeast-2.amazonaws.com", 443)
        },
        "tw" => new[]
        {
            ("tw.ncsoft.com", 443),
            ("ec2.ap-east-1.amazonaws.com", 443)
        },
        _ => new[]
        {
            ("193.202.112.115", 13328),
            ("ec2.eu-central-1.amazonaws.com", 443),
            ("s3.eu-central-1.amazonaws.com", 443),
            ("aion2.plaync.com", 443)
        }
    };

    private static int GetFallbackRegionalPing(string region) => region switch
    {
        "eu" => 24,
        "nae" => 95,
        "naw" => 148,
        "la" => 195,
        "as" => 185,
        "kr" => 225,
        "tw" => 240,
        _ => 28
    };

    private static async Task<int?> ProbeTcpRttAsync(string host, int port, CancellationToken ct)
    {
        // Pre-resolve DNS before starting the RTT Stopwatch so cold DNS never inflates ping
        IPAddress? targetIp = null;
        if (IPAddress.TryParse(host, out var parsedIp))
        {
            targetIp = parsedIp;
        }
        else
        {
            try
            {
                using var dnsCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                dnsCts.CancelAfter(900);
                var addrs = await Dns.GetHostAddressesAsync(host, dnsCts.Token);
                targetIp = addrs.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                    ?? addrs.FirstOrDefault();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        if (targetIp is null)
            return null;

        // 4 sequential TCP connect probes: discard cold 1st probe (ARP/route warm-up), take median of warm probes 2-4!
        var rawSamples = new List<int>(4);
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0)
            {
                try { await Task.Delay(15, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            }

            try
            {
                using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                probeCts.CancelAfter(750);
                using var client = new TcpClient(targetIp.AddressFamily);
                client.NoDelay = true;
                var sw = Stopwatch.StartNew();
                await client.ConnectAsync(targetIp, port, probeCts.Token);
                sw.Stop();
                int ms = Math.Max(1, (int)Math.Round(sw.Elapsed.TotalMilliseconds));
                rawSamples.Add(ms);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Fail fast if host is unreachable on first probe
                if (attempt == 0 && rawSamples.Count == 0)
                    return null;
            }
        }

        if (rawSamples.Count == 0)
            return null;

        // Discard cold 1st probe whenever we have at least 2 warm probes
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

    private const int AfInet = 2;
    private const int TcpTableOwnerPidAll = 5;
    private const uint MibTcpStateEstab = 5;

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRowOwnerPid
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable,
        ref int pdwSize,
        bool bOrder,
        int ulAf,
        int tableClass,
        uint reserved);

    private static (string Host, int Port)? FindLiveAion2GameEndpoint()
    {
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            var aionPids = new HashSet<uint>();
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (proc.ProcessName.Contains("aion2", StringComparison.OrdinalIgnoreCase))
                        aionPids.Add((uint)proc.Id);
                }
                catch { }
                finally
                {
                    proc.Dispose();
                }
            }

            if (aionPids.Count == 0)
                return null;

            int bufferSize = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, false, AfInet, TcpTableOwnerPidAll, 0);
            if (bufferSize <= 0)
                return null;

            IntPtr buffer = Marshal.AllocHGlobal(bufferSize);
            try
            {
                uint status = GetExtendedTcpTable(buffer, ref bufferSize, false, AfInet, TcpTableOwnerPidAll, 0);
                if (status != 0)
                    return null;

                int rowCount = Marshal.ReadInt32(buffer);
                IntPtr rowPtr = IntPtr.Add(buffer, 4);
                int rowSize = Marshal.SizeOf<MibTcpRowOwnerPid>();

                for (int i = 0; i < rowCount; i++)
                {
                    var row = Marshal.PtrToStructure<MibTcpRowOwnerPid>(rowPtr);
                    rowPtr = IntPtr.Add(rowPtr, rowSize);

                    if (row.State != MibTcpStateEstab || !aionPids.Contains(row.OwningPid))
                        continue;

                    int remotePort = (int)(((row.RemotePort & 0xFF) << 8) | ((row.RemotePort >> 8) & 0xFF));
                    if (remotePort <= 0 || remotePort == 443 || remotePort == 80)
                        continue;

                    var ip = new IPAddress(row.RemoteAddr);
                    var bytes = ip.GetAddressBytes();
                    if (bytes[0] == 127 || bytes[0] == 0 || bytes[0] == 10 ||
                        (bytes[0] == 192 && bytes[1] == 168) ||
                        (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31))
                    {
                        continue;
                    }

                    return (ip.ToString(), remotePort);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            // Fall back to static regional hosts on any inspection error
        }

        return null;
    }

    // ==================== LIVE SERVER LIST ====================

    public async Task<List<ServerStatusDto>> GetServersAsync(string? region, CancellationToken ct = default, string? lang = null)
    {
        var route = ResolveRoute(region, lang);
        var cacheKey = $"{route.Region}:{route.LangParam}";
        var pingTask = MeasureRegionalPingAsync(route.Region, ct);

        if (_serverCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            var freshPing = await pingTask;
            var cloned = CloneServerList(cached.Data, freshPing);
            ApplyAbyssPairings(cloned, route.Region);
            return cloned;
        }

        try
        {
            using var resp = await _http.GetAsync(route.ServersUrl, ct);
            var rttMs = await pingTask;

            if (resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                var liveServers = ParsePlayNcServers(body, route.Region, rttMs);
                if (liveServers.Count > 0)
                {
                    ApplyAbyssPairings(liveServers, route.Region);
                    _serverCache[cacheKey] = (DateTime.UtcNow.AddMinutes(10), CloneServerList(liveServers, rttMs));
                    return liveServers;
                }
            }
        }
        catch
        {
            // Fall through to offline fallback server list
        }

        var fallbackPing = await pingTask;
        var fallback = GetFallbackServers(route.Region);
        ApplyAbyssPairings(fallback, route.Region);
        foreach (var srv in fallback)
            srv.PingMs = fallbackPing;
        return fallback;
    }

    private static List<ServerStatusDto> CloneServerList(List<ServerStatusDto> source, int pingMs) =>
        source.Select(s => new ServerStatusDto
        {
            Id = s.Id,
            Name = s.Name,
            PairedWith = s.PairedWith,
            RiftPairedWith = s.RiftPairedWith,
            Faction = s.Faction,
            Region = s.Region,
            Status = s.Status,
            PopulationPercent = s.PopulationPercent,
            CreationLocked = s.CreationLocked,
            PingMs = pingMs
        }).ToList();

    private const string AbyssPairingsFile = "abyss-pairings.json";
    public const string OfficialPairingRevision = ConfigStore.OfficialAbyssPairingRevision;
    private const string ShugoSitemapUrl = "https://shugo.gg/sitemap-pages.xml";

    private sealed class PersistedAbyssPairingsStore
    {
        public string Revision { get; set; } = OfficialPairingRevision;
        public Dictionary<string, List<AbyssPairingEntryDto>> Regions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Dictionary<string, string>>? RiftRegions { get; set; }
    }

    public sealed record OfficialMatchmakingRefreshResult(
        bool Ok,
        string Revision,
        string? SourceUrl,
        int RegionsUpdated,
        int AbyssPairsCount,
        int RiftPairsCount,
        string RefreshedAtUtc,
        string? Error = null);

    private readonly ConcurrentDictionary<string, Dictionary<string, string>> _riftPartnerMaps = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> DefaultEuServerFactions = new(StringComparer.OrdinalIgnoreCase)
    {
        // Elyos (25 EU servers)
        ["Siel"] = "Elyos",
        ["Nezekan"] = "Elyos",
        ["Vaizel"] = "Elyos",
        ["Kaisinel"] = "Elyos",
        ["Yustiel"] = "Elyos",
        ["Ariel"] = "Elyos",
        ["Fregion"] = "Elyos",
        ["Meslamtaeda"] = "Elyos",
        ["Hithanya"] = "Elyos",
        ["Nania"] = "Elyos",
        ["Tahabata"] = "Elyos",
        ["Luteros"] = "Elyos",
        ["Phernos"] = "Elyos",
        ["Daminu"] = "Elyos",
        ["Kasika"] = "Elyos",
        ["Kasaka"] = "Elyos",
        ["Bakarma"] = "Elyos",
        ["Tsenka"] = "Elyos",
        ["Kochi"] = "Elyos",
        ["Ishtar"] = "Elyos",
        ["Tiamat"] = "Elyos",
        ["Gauss"] = "Elyos",
        ["Lamuatan"] = "Elyos",
        ["Nathara"] = "Elyos",
        ["Talisra"] = "Elyos",
        ["Zumion"] = "Elyos",
        // Asmodian (25 EU servers)
        ["Israphel"] = "Asmodian",
        ["Zikel"] = "Asmodian",
        ["Triniel"] = "Asmodian",
        ["Lumiel"] = "Asmodian",
        ["Marchutan"] = "Asmodian",
        ["Azphel"] = "Asmodian",
        ["Ereshkigal"] = "Asmodian",
        ["Beritra"] = "Asmodian",
        ["Nemon"] = "Asmodian",
        ["Hadala"] = "Asmodian",
        ["Ludra"] = "Asmodian",
        ["Ulgorn"] = "Asmodian",
        ["Munin"] = "Asmodian",
        ["Odar"] = "Asmodian",
        ["Zemurru"] = "Asmodian",
        ["Kromede"] = "Asmodian",
        ["Quai"] = "Asmodian",
        ["Baba"] = "Asmodian",
        ["Fafnir"] = "Asmodian",
        ["Indnath"] = "Asmodian",
        ["Agnita"] = "Asmodian",
        ["Atiel"] = "Asmodian",
        ["Tassin"] = "Asmodian",
        ["Heladrir"] = "Asmodian",
        ["Valdemar"] = "Asmodian"
    };

    private static Dictionary<string, Dictionary<string, string>> CreateDefaultRiftPartnerMaps()
    {
        static Dictionary<string, string> BuildSymmetricMap(params (string Elyos, string Asmodian)[] pairs)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (e, a) in pairs)
            {
                var na = NormalizeServerName(e);
                var nb = NormalizeServerName(a);
                map[na] = nb;
                map[nb] = na;
                if (string.Equals(na, "Kasika", StringComparison.OrdinalIgnoreCase))
                    map["Kasaka"] = nb;
            }
            return map;
        }

        // Official Dec 16, 2026 NCSOFT Season 2 Spacetime Rift pairings (Elyos - Asmodian)
        return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["eu"] = BuildSymmetricMap(
                ("Siel", "Zikel"), ("Vaizel", "Lumiel"), ("Kaisinel", "Triniel"), ("Nezekan", "Ludra"),
                ("Fregion", "Beritra"), ("Tahabata", "Azphel"), ("Yustiel", "Munin"), ("Phernos", "Marchutan"),
                ("Tiamat", "Israphel"), ("Ariel", "Kromede"), ("Meslamtaeda", "Odar"), ("Luteros", "Hadala"),
                ("Kochi", "Ereshkigal"), ("Hithanya", "Quai"), ("Kasika", "Ulgorn"), ("Nania", "Baba"),
                ("Bakarma", "Zemurru"), ("Nathara", "Nemon"), ("Daminu", "Agnita"), ("Tsenka", "Tassin"),
                ("Gauss", "Fafnir"), ("Ishtar", "Atiel"), ("Lamuatan", "Indnath"), ("Talisra", "Heladrir"),
                ("Zumion", "Valdemar")),
            ["nae"] = BuildSymmetricMap(
                ("Siel", "Israphel"), ("Nezekan", "Zikel"), ("Kaisinel", "Lumiel"), ("Yustiel", "Triniel"),
                ("Vaizel", "Beritra"), ("Ariel", "Azphel"), ("Meslamtaeda", "Marchutan"), ("Fregion", "Nemon"),
                ("Hithanya", "Ereshkigal"), ("Nania", "Hadala")),
            ["naw"] = BuildSymmetricMap(
                ("Siel", "Israphel"), ("Vaizel", "Zikel"), ("Nezekan", "Lumiel"),
                ("Kaisinel", "Triniel"), ("Yustiel", "Marchutan"), ("Ariel", "Azphel")),
            ["la"] = BuildSymmetricMap(
                ("Siel", "Lumiel"), ("Nezekan", "Triniel"), ("Kaisinel", "Israphel"),
                ("Vaizel", "Marchutan"), ("Ariel", "Zikel"), ("Yustiel", "Azphel")),
            ["as"] = BuildSymmetricMap(
                ("Siel", "Lumiel"), ("Yustiel", "Israphel"), ("Vaizel", "Triniel"), ("Nezekan", "Ereshkigal"),
                ("Meslamtaeda", "Zikel"), ("Ariel", "Marchutan"), ("Kaisinel", "Nemon"), ("Fregion", "Azphel"),
                ("Nania", "Beritra"), ("Hithanya", "Hadala"), ("Tahabata", "Ludra"))
        };
    }

    private static readonly Dictionary<string, Dictionary<string, string>> DefaultRiftPartnerMaps = CreateDefaultRiftPartnerMaps();

    public string? GetRiftOpponent(string? region, string? serverName)
    {
        var norm = NormalizeServerName(serverName);
        if (string.IsNullOrWhiteSpace(norm))
            return null;

        var reg = NormalizeRegion(region);
        if (_riftPartnerMaps.TryGetValue(reg, out var liveMap))
        {
            if (liveMap.TryGetValue(norm, out var livePartner))
                return livePartner;
            if (string.Equals(norm, "Kasaka", StringComparison.OrdinalIgnoreCase) && liveMap.TryGetValue("Kasika", out var kLive))
                return kLive;
        }

        if (DefaultRiftPartnerMaps.TryGetValue(reg, out var defMap))
        {
            if (defMap.TryGetValue(norm, out var defPartner))
                return defPartner;
            if (string.Equals(norm, "Kasaka", StringComparison.OrdinalIgnoreCase) && defMap.TryGetValue("Kasika", out var kDef))
                return kDef;
        }

        return null;
    }

    private static AbyssPairingEntryDto CreateDefaultPair(
        string region,
        string serverA,
        string serverB,
        Dictionary<string, Dictionary<string, string>>? riftMaps = null)
    {
        var a = NormalizeServerName(serverA);
        var b = NormalizeServerName(serverB);
        var fA = DefaultEuServerFactions.TryGetValue(a, out var fa) ? fa : "";
        var fB = DefaultEuServerFactions.TryGetValue(b, out var fb) ? fb : "";
        var rMaps = riftMaps ?? DefaultRiftPartnerMaps;
        string? riftA = null;
        string? riftB = null;
        if (rMaps.TryGetValue(region, out var rMap))
        {
            rMap.TryGetValue(a, out riftA);
            rMap.TryGetValue(b, out riftB);
        }

        return new AbyssPairingEntryDto
        {
            ServerA = a,
            FactionA = fA,
            ServerB = b,
            FactionB = fB,
            RiftOpponentA = riftA,
            RiftOpponentB = riftB,
            RiftOpponentName = riftA ?? riftB,
            Source = "rotation-default",
            UpdatedAtUtc = DateTime.UtcNow.ToString("O")
        };
    }

    private static List<AbyssPairingEntryDto> BuildRegionDefaultPairs(string region, params (string A, string B)[] pairs) =>
        pairs.Select(p => CreateDefaultPair(region, p.A, p.B)).ToList();

    private static Dictionary<string, List<AbyssPairingEntryDto>> CreateDefaultAbyssPairings() => new(StringComparer.OrdinalIgnoreCase)
    {
        // Official Dec 16, 2026 NCSOFT Season 2 Global Matchmaking Tables
        ["eu"] = BuildRegionDefaultPairs("eu",
            ("Siel", "Bakarma"), ("Israphel", "Marchutan"), ("Nezekan", "Vaizel"), ("Zikel", "Lumiel"),
            ("Kaisinel", "Triniel"), ("Yustiel", "Ariel"), ("Azphel", "Ludra"), ("Fregion", "Atiel"),
            ("Ereshkigal", "Beritra"), ("Meslamtaeda", "Agnita"), ("Hithanya", "Tassin"), ("Nemon", "Odar"),
            ("Nania", "Quai"), ("Tahabata", "Fafnir"), ("Luteros", "Kasika"), ("Ulgorn", "Munin"),
            ("Phernos", "Kromede"), ("Daminu", "Ishtar"), ("Zemurru", "Baba"), ("Tsenka", "Lamuatan"),
            ("Kochi", "Indnath"), ("Tiamat", "Hadala"), ("Gauss", "Nathara"), ("Talisra", "Heladrir"),
            ("Zumion", "Valdemar")),
        ["nae"] = BuildRegionDefaultPairs("nae",
            ("Siel", "Israphel"), ("Nezekan", "Zikel"), ("Vaizel", "Lumiel"), ("Triniel", "Azphel"),
            ("Kaisinel", "Ereshkigal"), ("Yustiel", "Ariel"), ("Marchutan", "Nemon"), ("Fregion", "Meslamtaeda"),
            ("Hithanya", "Beritra"), ("Nania", "Hadala")),
        ["naw"] = BuildRegionDefaultPairs("naw",
            ("Siel", "Nezekan"), ("Israphel", "Zikel"), ("Vaizel", "Marchutan"),
            ("Kaisinel", "Lumiel"), ("Yustiel", "Triniel"), ("Ariel", "Azphel")),
        ["la"] = BuildRegionDefaultPairs("la",
            ("Siel", "Israphel"), ("Nezekan", "Azphel"), ("Vaizel", "Yustiel"),
            ("Kaisinel", "Triniel"), ("Lumiel", "Marchutan"), ("Ariel", "Zikel")),
        ["as"] = BuildRegionDefaultPairs("as",
            ("Siel", "Israphel"), ("Nezekan", "Ereshkigal"), ("Zikel", "Triniel"), ("Vaizel", "Nania"),
            ("Kaisinel", "Hithanya"), ("Ariel", "Lumiel"), ("Yustiel", "Marchutan"), ("Azphel", "Nemon"),
            ("Fregion", "Meslamtaeda"), ("Beritra", "Hadala"), ("Tahabata", "Ludra"))
    };

    private string ResolveServerFaction(string region, string serverName)
    {
        var norm = NormalizeServerName(serverName);
        if (string.IsNullOrWhiteSpace(norm))
            return "";

        if (_knownServerFactions.TryGetValue($"{region}:{norm}", out var cached) && !string.IsNullOrWhiteSpace(cached))
            return cached;

        if (_knownServerFactions.TryGetValue($"*:{norm}", out var anyCached) && !string.IsNullOrWhiteSpace(anyCached))
            return anyCached;

        if (DefaultEuServerFactions.TryGetValue(norm, out var euFaction))
            return euFaction;

        return "";
    }

    private void CacheServerFactions(string region, IEnumerable<ServerStatusDto> servers)
    {
        foreach (var s in servers)
        {
            var norm = NormalizeServerName(s.Name);
            if (!string.IsNullOrWhiteSpace(norm) && !string.IsNullOrWhiteSpace(s.Faction))
            {
                _knownServerFactions[$"{region}:{norm}"] = s.Faction;
                _knownServerFactions[$"*:{norm}"] = s.Faction;
            }
        }
    }

    private void PersistAbyssPairingsLocked(Dictionary<string, List<AbyssPairingEntryDto>> regions, string? revision = null)
    {
        var riftSnapshot = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in DefaultRiftPartnerMaps)
            riftSnapshot[kv.Key] = new Dictionary<string, string>(kv.Value, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _riftPartnerMaps)
            riftSnapshot[kv.Key] = new Dictionary<string, string>(kv.Value, StringComparer.OrdinalIgnoreCase);

        _store.Write(AbyssPairingsFile, new PersistedAbyssPairingsStore
        {
            Revision = string.IsNullOrWhiteSpace(revision) ? OfficialPairingRevision : revision,
            Regions = regions,
            RiftRegions = riftSnapshot
        });
    }

    private static bool IsPreservedOverrideSource(string? source)
    {
        var s = (source ?? "").Trim();
        return string.Equals(s, "custom", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(s, "live-packet-0x400a", StringComparison.OrdinalIgnoreCase);
    }

    private void PopulateRiftFields(string region, AbyssPairingEntryDto entry)
    {
        var riftA = GetRiftOpponent(region, entry.ServerA);
        var riftB = GetRiftOpponent(region, entry.ServerB);
        entry.RiftOpponentA = riftA;
        entry.RiftOpponentB = riftB;
        entry.RiftOpponentName = riftA ?? riftB;
    }

    private Dictionary<string, List<AbyssPairingEntryDto>> LoadAndMigrateAbyssPairingsLocked()
    {
        var path = Path.Combine(_store.DataDirectory, AbyssPairingsFile);
        if (!File.Exists(path))
        {
            var defaults = CreateDefaultAbyssPairings();
            PersistAbyssPairingsLocked(defaults, OfficialPairingRevision);
            return defaults;
        }

        try
        {
            var rawJson = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                var defaults = CreateDefaultAbyssPairings();
                PersistAbyssPairingsLocked(defaults, OfficialPairingRevision);
                return defaults;
            }

            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                var defaults = CreateDefaultAbyssPairings();
                PersistAbyssPairingsLocked(defaults, OfficialPairingRevision);
                return defaults;
            }

            string storedRevision = "";
            JsonElement regionsElement = doc.RootElement;
            JsonElement regEl = default;
            bool isEnvelope = doc.RootElement.TryGetProperty("revision", out var revEl) &&
                              revEl.ValueKind == JsonValueKind.String &&
                              doc.RootElement.TryGetProperty("regions", out regEl) &&
                              regEl.ValueKind == JsonValueKind.Object;

            if (isEnvelope)
            {
                storedRevision = revEl.GetString() ?? "";
                regionsElement = regEl;

                if (doc.RootElement.TryGetProperty("riftRegions", out var riftEl) && riftEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var rr in riftEl.EnumerateObject())
                    {
                        if (rr.Value.ValueKind != JsonValueKind.Object) continue;
                        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var kv in rr.Value.EnumerateObject())
                        {
                            var val = kv.Value.ValueKind == JsonValueKind.String ? kv.Value.GetString() : null;
                            if (!string.IsNullOrWhiteSpace(kv.Name) && !string.IsNullOrWhiteSpace(val))
                                map[NormalizeServerName(kv.Name)] = NormalizeServerName(val);
                        }
                        if (map.Count > 0)
                            _riftPartnerMaps[NormalizeRegion(rr.Name)] = map;
                    }
                }
            }

            var parsedRegions = new Dictionary<string, List<AbyssPairingEntryDto>>(StringComparer.OrdinalIgnoreCase);
            bool migrated = !isEnvelope;
            var defaultMap = CreateDefaultAbyssPairings();

            foreach (var regionProp in regionsElement.EnumerateObject())
            {
                var reg = NormalizeRegion(regionProp.Name);
                var list = new List<AbyssPairingEntryDto>();

                if (regionProp.Value.ValueKind == JsonValueKind.Array)
                {
                    var parsed = regionProp.Value.Deserialize<List<AbyssPairingEntryDto>>(ConfigStore.JsonOptions);
                    if (parsed is not null)
                    {
                        foreach (var entry in parsed)
                        {
                            var a = NormalizeServerName(entry.ServerA);
                            var b = NormalizeServerName(entry.ServerB);
                            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) ||
                                string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                                continue;

                            var item = new AbyssPairingEntryDto
                            {
                                ServerA = a,
                                FactionA = !string.IsNullOrWhiteSpace(entry.FactionA) ? entry.FactionA : ResolveServerFaction(reg, a),
                                ServerB = b,
                                FactionB = !string.IsNullOrWhiteSpace(entry.FactionB) ? entry.FactionB : ResolveServerFaction(reg, b),
                                Source = string.IsNullOrWhiteSpace(entry.Source) ? "custom" : entry.Source,
                                UpdatedAtUtc = string.IsNullOrWhiteSpace(entry.UpdatedAtUtc) ? DateTime.UtcNow.ToString("O") : entry.UpdatedAtUtc
                            };
                            PopulateRiftFields(reg, item);
                            list.Add(item);
                        }
                    }
                }
                else if (regionProp.Value.ValueKind == JsonValueKind.Object)
                {
                    migrated = true;
                    defaultMap.TryGetValue(reg, out var defaultPairs);
                    var now = DateTime.UtcNow.ToString("O");

                    foreach (var pairProp in regionProp.Value.EnumerateObject())
                    {
                        var a = NormalizeServerName(pairProp.Name);
                        var b = NormalizeServerName(pairProp.Value.ValueKind == JsonValueKind.String ? pairProp.Value.GetString() : null);
                        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) ||
                            string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                            continue;

                        bool matchesDefault = defaultPairs is not null && defaultPairs.Any(d =>
                            (string.Equals(d.ServerA, a, StringComparison.OrdinalIgnoreCase) && string.Equals(d.ServerB, b, StringComparison.OrdinalIgnoreCase)) ||
                            (string.Equals(d.ServerA, b, StringComparison.OrdinalIgnoreCase) && string.Equals(d.ServerB, a, StringComparison.OrdinalIgnoreCase)));

                        var item = new AbyssPairingEntryDto
                        {
                            ServerA = a,
                            FactionA = ResolveServerFaction(reg, a),
                            ServerB = b,
                            FactionB = ResolveServerFaction(reg, b),
                            Source = matchesDefault ? "rotation-default" : "custom",
                            UpdatedAtUtc = now
                        };
                        PopulateRiftFields(reg, item);
                        list.Add(item);
                    }
                }

                parsedRegions[reg] = list;
            }

            // Revision-based auto-migration (e.g. upgrading pre-Dec 16 cached Kaisinel-Lumiel to official 2026-12-16-s2)
            // while preserving user manual overrides ("custom") and authoritative live 0x400A packet detections!
            bool revisionMismatch = !string.Equals(storedRevision, OfficialPairingRevision, StringComparison.OrdinalIgnoreCase) &&
                                    !storedRevision.StartsWith("shugo-", StringComparison.OrdinalIgnoreCase);

            if (revisionMismatch)
            {
                migrated = true;
                var upgraded = new Dictionary<string, List<AbyssPairingEntryDto>>(StringComparer.OrdinalIgnoreCase);

                foreach (var (reg, defList) in defaultMap)
                {
                    var merged = new List<AbyssPairingEntryDto>(defList);
                    if (parsedRegions.TryGetValue(reg, out var oldList))
                    {
                        foreach (var preserved in oldList.Where(e => IsPreservedOverrideSource(e.Source)))
                        {
                            merged.RemoveAll(e =>
                                string.Equals(e.ServerA, preserved.ServerA, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.ServerB, preserved.ServerA, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.ServerA, preserved.ServerB, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.ServerB, preserved.ServerB, StringComparison.OrdinalIgnoreCase));
                            PopulateRiftFields(reg, preserved);
                            merged.Add(preserved);
                        }
                    }
                    upgraded[reg] = merged;
                }

                // Preserve any extra non-Global regions (e.g. kr/tw) that existed previously
                foreach (var (reg, oldList) in parsedRegions)
                {
                    if (!upgraded.ContainsKey(reg))
                        upgraded[reg] = oldList;
                }

                PersistAbyssPairingsLocked(upgraded, OfficialPairingRevision);
                return upgraded;
            }

            // Ensure any missing Global regions are seeded without clobbering existing ones
            foreach (var (reg, defList) in defaultMap)
            {
                if (!parsedRegions.TryGetValue(reg, out var existing) || existing.Count == 0)
                {
                    parsedRegions[reg] = defList;
                    migrated = true;
                }
            }

            if (migrated)
                PersistAbyssPairingsLocked(parsedRegions, string.IsNullOrWhiteSpace(storedRevision) ? OfficialPairingRevision : storedRevision);

            return parsedRegions;
        }
        catch
        {
            var defaults = CreateDefaultAbyssPairings();
            PersistAbyssPairingsLocked(defaults, OfficialPairingRevision);
            return defaults;
        }
    }

    public List<AbyssPairingEntryDto> GetPairingMetadata(string? region)
    {
        var reg = ResolveRoute(region, null).Region;
        List<AbyssPairingEntryDto> stored;
        lock (_pairingsLock)
        {
            var all = LoadAndMigrateAbyssPairingsLocked();
            stored = all.TryGetValue(reg, out var list) && list is not null
                ? list.Select(e =>
                {
                    var dto = new AbyssPairingEntryDto
                    {
                        ServerA = NormalizeServerName(e.ServerA),
                        FactionA = !string.IsNullOrWhiteSpace(e.FactionA) ? e.FactionA : ResolveServerFaction(reg, e.ServerA),
                        ServerB = NormalizeServerName(e.ServerB),
                        FactionB = !string.IsNullOrWhiteSpace(e.FactionB) ? e.FactionB : ResolveServerFaction(reg, e.ServerB),
                        Source = string.IsNullOrWhiteSpace(e.Source) ? "rotation-default" : e.Source,
                        UpdatedAtUtc = e.UpdatedAtUtc
                    };
                    PopulateRiftFields(reg, dto);
                    return dto;
                }).ToList()
                : new List<AbyssPairingEntryDto>();
        }

        // Supplement with any additional symmetric default pairs from cached live servers (without persisting them)
        var trackedServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in stored)
        {
            trackedServers.Add(e.ServerA);
            trackedServers.Add(e.ServerB);
        }

        var cachedEntry = _serverCache
            .FirstOrDefault(kv => kv.Key.StartsWith(reg + ":", StringComparison.OrdinalIgnoreCase) && kv.Value.ExpiresUtc > DateTime.UtcNow)
            .Value;

        if (cachedEntry.Data is { Count: > 0 })
        {
            var byName = cachedEntry.Data
                .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var srv in cachedEntry.Data)
            {
                if (string.IsNullOrWhiteSpace(srv.PairedWith)) continue;
                if (trackedServers.Contains(srv.Name) || trackedServers.Contains(srv.PairedWith)) continue;
                if (string.Equals(srv.Name, srv.PairedWith, StringComparison.OrdinalIgnoreCase)) continue;

                byName.TryGetValue(srv.PairedWith, out var partner);
                trackedServers.Add(srv.Name);
                trackedServers.Add(srv.PairedWith);
                var extra = new AbyssPairingEntryDto
                {
                    ServerA = srv.Name,
                    FactionA = srv.Faction,
                    ServerB = srv.PairedWith,
                    FactionB = partner?.Faction ?? ResolveServerFaction(reg, srv.PairedWith),
                    Source = "rotation-default",
                    UpdatedAtUtc = DateTime.UtcNow.ToString("O")
                };
                PopulateRiftFields(reg, extra);
                stored.Add(extra);
            }
        }

        return stored;
    }

    /// <summary>
    /// On-demand live refresh of official NCSOFT Global Abyss &amp; Spacetime Rift matchmaking tables
    /// from shugo.gg/sitemap-pages.xml -&gt; latest global-server-matchmaking-* page.
    /// Preserves user manual overrides ("custom") and live 0x400A packet detections.
    /// </summary>
    public async Task<OfficialMatchmakingRefreshResult> RefreshOfficialMatchmakingFromShugoAsync(CancellationToken ct = default)
    {
        try
        {
            using var sitemapResp = await _http.GetAsync(ShugoSitemapUrl, ct);
            if (!sitemapResp.IsSuccessStatusCode)
            {
                return new OfficialMatchmakingRefreshResult(
                    false, OfficialPairingRevision, null, 0, 0, 0, DateTime.UtcNow.ToString("O"),
                    $"Sitemap HTTP {(int)sitemapResp.StatusCode}");
            }

            var sitemapXml = await sitemapResp.Content.ReadAsStringAsync(ct);
            var urlMatches = Regex.Matches(sitemapXml, @"<loc>\s*(https://shugo\.gg/news/global-server-matchmaking[^<\s]*)\s*</loc>", RegexOptions.IgnoreCase);
            var candidates = urlMatches
                .Select(m => m.Groups[1].Value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var targetUrl = candidates.FirstOrDefault(u => !u.EndsWith("/global-server-matchmaking", StringComparison.OrdinalIgnoreCase))
                ?? candidates.FirstOrDefault();

            if (string.IsNullOrWhiteSpace(targetUrl))
            {
                return new OfficialMatchmakingRefreshResult(
                    false, OfficialPairingRevision, null, 0, 0, 0, DateTime.UtcNow.ToString("O"),
                    "No global-server-matchmaking page found in sitemap.");
            }

            using var pageResp = await _http.GetAsync(targetUrl, ct);
            if (!pageResp.IsSuccessStatusCode)
            {
                return new OfficialMatchmakingRefreshResult(
                    false, OfficialPairingRevision, targetUrl, 0, 0, 0, DateTime.UtcNow.ToString("O"),
                    $"Matchmaking page HTTP {(int)pageResp.StatusCode}");
            }

            var html = await pageResp.Content.ReadAsStringAsync(ct);
            var unescaped = html
                .Replace("\\u003c", "<", StringComparison.OrdinalIgnoreCase)
                .Replace("\\u003e", ">", StringComparison.OrdinalIgnoreCase)
                .Replace("&ndash;", "-", StringComparison.OrdinalIgnoreCase)
                .Replace("–", "-", StringComparison.Ordinal);

            var abyssIdx = unescaped.IndexOf("Abyss pairings", StringComparison.OrdinalIgnoreCase);
            var riftIdx = unescaped.IndexOf("Rift pairings", StringComparison.OrdinalIgnoreCase);

            var parsedAbyss = abyssIdx >= 0
                ? ParseShugoMatchmakingSection(unescaped.Substring(abyssIdx, riftIdx > abyssIdx ? riftIdx - abyssIdx : Math.Min(4000, unescaped.Length - abyssIdx)))
                : new Dictionary<string, List<(string A, string B)>>(StringComparer.OrdinalIgnoreCase);

            var parsedRift = riftIdx >= 0
                ? ParseShugoMatchmakingSection(unescaped.Substring(riftIdx, Math.Min(4000, unescaped.Length - riftIdx)))
                : new Dictionary<string, List<(string A, string B)>>(StringComparer.OrdinalIgnoreCase);

            if (parsedAbyss.Count == 0)
            {
                return new OfficialMatchmakingRefreshResult(
                    false, OfficialPairingRevision, targetUrl, 0, 0, 0, DateTime.UtcNow.ToString("O"),
                    "Could not parse Abyss pairing sections from matchmaking page.");
            }

            int totalRiftPairs = 0;
            foreach (var (reg, pairs) in parsedRift)
            {
                var rMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (a, b) in pairs)
                {
                    rMap[a] = b;
                    rMap[b] = a;
                    if (string.Equals(a, "Kasika", StringComparison.OrdinalIgnoreCase))
                        rMap["Kasaka"] = b;
                }
                if (rMap.Count > 0)
                {
                    _riftPartnerMaps[reg] = rMap;
                    totalRiftPairs += pairs.Count;
                }
            }

            var slug = targetUrl.Split('/').LastOrDefault() ?? OfficialPairingRevision;
            var liveRevision = $"shugo-{slug}";
            int totalAbyssPairs = 0;

            lock (_pairingsLock)
            {
                var current = LoadAndMigrateAbyssPairingsLocked();
                foreach (var (reg, pairs) in parsedAbyss)
                {
                    var refreshed = new List<AbyssPairingEntryDto>(pairs.Count);
                    foreach (var (a, b) in pairs)
                    {
                        var entry = new AbyssPairingEntryDto
                        {
                            ServerA = a,
                            FactionA = ResolveServerFaction(reg, a),
                            ServerB = b,
                            FactionB = ResolveServerFaction(reg, b),
                            Source = "rotation-default",
                            UpdatedAtUtc = DateTime.UtcNow.ToString("O")
                        };
                        PopulateRiftFields(reg, entry);
                        refreshed.Add(entry);
                    }

                    if (current.TryGetValue(reg, out var oldList))
                    {
                        foreach (var preserved in oldList.Where(e => IsPreservedOverrideSource(e.Source)))
                        {
                            refreshed.RemoveAll(e =>
                                string.Equals(e.ServerA, preserved.ServerA, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.ServerB, preserved.ServerA, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.ServerA, preserved.ServerB, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.ServerB, preserved.ServerB, StringComparison.OrdinalIgnoreCase));
                            PopulateRiftFields(reg, preserved);
                            refreshed.Add(preserved);
                        }
                    }

                    current[reg] = refreshed;
                    totalAbyssPairs += refreshed.Count;
                }

                PersistAbyssPairingsLocked(current, liveRevision);
            }

            _serverCache.Clear();

            return new OfficialMatchmakingRefreshResult(
                Ok: true,
                Revision: liveRevision,
                SourceUrl: targetUrl,
                RegionsUpdated: parsedAbyss.Count,
                AbyssPairsCount: totalAbyssPairs,
                RiftPairsCount: totalRiftPairs,
                RefreshedAtUtc: DateTime.UtcNow.ToString("O"));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new OfficialMatchmakingRefreshResult(
                false, OfficialPairingRevision, null, 0, 0, 0, DateTime.UtcNow.ToString("O"), ex.Message);
        }
    }

    private static Dictionary<string, List<(string A, string B)>> ParseShugoMatchmakingSection(string sectionHtml)
    {
        var result = new Dictionary<string, List<(string A, string B)>>(StringComparer.OrdinalIgnoreCase);
        var matches = Regex.Matches(
            sectionHtml,
            @"<strong>\s*(Europe|NA East|NA West|South America|Asia)\s*:?\s*</strong>\s*([^<]+)",
            RegexOptions.IgnoreCase);

        foreach (Match m in matches)
        {
            var regionLabel = m.Groups[1].Value.Trim().ToLowerInvariant();
            var reg = regionLabel switch
            {
                "europe" => "eu",
                "na east" => "nae",
                "na west" => "naw",
                "south america" => "la",
                "asia" => "as",
                _ => ""
            };
            if (string.IsNullOrEmpty(reg)) continue;

            var list = new List<(string A, string B)>();
            var rawPairs = m.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var rawPair in rawPairs)
            {
                var parts = rawPair.Trim().Split('-', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2) continue;
                var a = NormalizeServerName(parts[0]);
                var b = NormalizeServerName(parts[1]);
                if (!string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
                    !string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                {
                    list.Add((a, b));
                }
            }

            if (list.Count > 0)
                result[reg] = list;
        }

        return result;
    }

    public Dictionary<string, string> GetAbyssPairings(string? region)
    {
        var entries = GetPairingMetadata(region);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in entries)
        {
            if (!string.IsNullOrWhiteSpace(e.ServerA) && !string.IsNullOrWhiteSpace(e.ServerB))
                map[e.ServerA] = e.ServerB;
        }
        return map;
    }

    public List<AbyssPairingEntryDto> UpdateAbyssPairing(string? region, string serverA, string serverB)
    {
        UpsertPairingInternal(region, serverA, serverB, "custom");
        return GetPairingMetadata(region);
    }

    public AbyssPairingEntryDto? RecordDetectedAbyssOpponent(
        string? region,
        string myServerName,
        string enemyServerName,
        string source = "live-detected")
    {
        var effectiveSource = string.IsNullOrWhiteSpace(source) ? "live-detected" : source.Trim();
        return UpsertPairingInternal(region, myServerName, enemyServerName, effectiveSource);
    }

    /// <summary>
    /// Records an authoritative Abyss server matchup pair directly from Aion 2's live 0x400A packet.
    /// Resolves server IDs via Aion2CatalogService (or cached/fallback server lists) and persists with Source = "live-packet-0x400a".
    /// </summary>
    public AbyssPairingEntryDto? RecordLiveMatchupPacket(string? region, int serverIdA, int serverIdB)
    {
        if (serverIdA <= 0 || serverIdB <= 0 || serverIdA == serverIdB)
            return null;

        var inferredRegion = !string.IsNullOrWhiteSpace(region)
            ? NormalizeRegion(region)
            : Aion2CatalogService.ResolveServerRegion(serverIdA);
        if (string.IsNullOrWhiteSpace(inferredRegion))
            inferredRegion = Aion2CatalogService.ResolveServerRegion(serverIdB);
        if (string.IsNullOrWhiteSpace(inferredRegion))
            inferredRegion = NormalizeRegion(_store.GetSettings().DefaultRegion);

        var nameA = ResolveServerNameById(inferredRegion, serverIdA);
        var nameB = ResolveServerNameById(inferredRegion, serverIdB);
        if (string.IsNullOrWhiteSpace(nameA) || string.IsNullOrWhiteSpace(nameB) ||
            string.Equals(nameA, nameB, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var factionA = Aion2CatalogService.ResolveServerFaction(serverIdA);
        if (!string.IsNullOrWhiteSpace(factionA))
        {
            _knownServerFactions[$"{inferredRegion}:{nameA}"] = factionA;
            _knownServerFactions[$"*:{nameA}"] = factionA;
        }

        var factionB = Aion2CatalogService.ResolveServerFaction(serverIdB);
        if (!string.IsNullOrWhiteSpace(factionB))
        {
            _knownServerFactions[$"{inferredRegion}:{nameB}"] = factionB;
            _knownServerFactions[$"*:{nameB}"] = factionB;
        }

        return RecordDetectedAbyssOpponent(inferredRegion, nameA, nameB, "live-packet-0x400a");
    }

    private string ResolveServerNameById(string region, int serverId)
    {
        var catalogName = NormalizeServerName(Aion2CatalogService.ResolveServerName(serverId));
        if (!string.IsNullOrWhiteSpace(catalogName))
            return catalogName;

        var idText = serverId.ToString();
        foreach (var kv in _serverCache)
        {
            var found = kv.Value.Data?.FirstOrDefault(s => string.Equals(s.Id, idText, StringComparison.OrdinalIgnoreCase));
            if (found is not null && !string.IsNullOrWhiteSpace(found.Name))
                return NormalizeServerName(found.Name);
        }

        var fallback = GetFallbackServers(region)
            .FirstOrDefault(s => string.Equals(s.Id, idText, StringComparison.OrdinalIgnoreCase));
        return fallback is not null ? NormalizeServerName(fallback.Name) : "";
    }

    public List<AbyssPairingEntryDto> ResetAbyssPairings(string? region)
    {
        var reg = ResolveRoute(region, null).Region;
        lock (_pairingsLock)
        {
            var all = LoadAndMigrateAbyssPairingsLocked();
            var defaults = CreateDefaultAbyssPairings();
            if (defaults.TryGetValue(reg, out var defaultList))
                all[reg] = defaultList;
            else
                all.Remove(reg);

            _riftPartnerMaps.TryRemove(reg, out _);
            PersistAbyssPairingsLocked(all, OfficialPairingRevision);
        }

        _serverCache.Clear();
        return GetPairingMetadata(reg);
    }

    private AbyssPairingEntryDto? UpsertPairingInternal(string? region, string serverA, string serverB, string source)
    {
        var reg = ResolveRoute(region, null).Region;
        var a = NormalizeServerName(serverA);
        var b = NormalizeServerName(serverB);
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) ||
            string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        AbyssPairingEntryDto savedEntry;
        bool cacheDirty = true;

        lock (_pairingsLock)
        {
            var all = LoadAndMigrateAbyssPairingsLocked();
            if (!all.TryGetValue(reg, out var list) || list is null)
            {
                list = new List<AbyssPairingEntryDto>();
                all[reg] = list;
            }

            // Avoid redundant disk writes/cache clears if live-detected already recorded this exact pair recently
            var existingSame = list.FirstOrDefault(e =>
                (string.Equals(e.ServerA, a, StringComparison.OrdinalIgnoreCase) && string.Equals(e.ServerB, b, StringComparison.OrdinalIgnoreCase)) ||
                (string.Equals(e.ServerA, b, StringComparison.OrdinalIgnoreCase) && string.Equals(e.ServerB, a, StringComparison.OrdinalIgnoreCase)));

            if (existingSame is not null &&
                string.Equals(existingSame.Source, source, StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(source, "live-detected", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(source, "live-packet-0x400a", StringComparison.OrdinalIgnoreCase)) &&
                DateTime.TryParse(existingSame.UpdatedAtUtc, out var prevUtc) &&
                (DateTime.UtcNow - prevUtc.ToUniversalTime()).TotalSeconds < 60)
            {
                cacheDirty = false;
                return existingSame;
            }

            // Properly unpair any previous partners of serverA or serverB (supports Any-vs-Any & Same-Faction pairings!)
            list.RemoveAll(e =>
                string.Equals(e.ServerA, a, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.ServerB, a, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.ServerA, b, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.ServerB, b, StringComparison.OrdinalIgnoreCase));

            savedEntry = new AbyssPairingEntryDto
            {
                ServerA = a,
                FactionA = ResolveServerFaction(reg, a),
                ServerB = b,
                FactionB = ResolveServerFaction(reg, b),
                Source = source,
                UpdatedAtUtc = DateTime.UtcNow.ToString("O")
            };
            PopulateRiftFields(reg, savedEntry);

            list.Add(savedEntry);
            PersistAbyssPairingsLocked(all, OfficialPairingRevision);
        }

        if (cacheDirty)
            _serverCache.Clear();

        return savedEntry;
    }

    private void ApplyAbyssPairings(List<ServerStatusDto> servers, string region)
    {
        if (servers.Count == 0) return;

        CacheServerFactions(region, servers);

        List<AbyssPairingEntryDto> storedEntries;
        lock (_pairingsLock)
        {
            var all = LoadAndMigrateAbyssPairingsLocked();
            storedEntries = all.TryGetValue(region, out var list) && list is not null
                ? list
                : new List<AbyssPairingEntryDto>();
        }

        // Build symmetric Any-vs-Any partner map (Cross-Faction OR Same-Faction!)
        var partnerMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in storedEntries)
        {
            var a = NormalizeServerName(e.ServerA);
            var b = NormalizeServerName(e.ServerB);
            if (!string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
                !string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
            {
                partnerMap[a] = b;
                partnerMap[b] = a;
                if (string.Equals(a, "Kasika", StringComparison.OrdinalIgnoreCase))
                    partnerMap["Kasaka"] = b;
                else if (string.Equals(b, "Kasika", StringComparison.OrdinalIgnoreCase))
                    partnerMap["Kasaka"] = a;
            }
        }

        foreach (var s in servers)
        {
            s.RiftPairedWith = GetRiftOpponent(region, s.Name);
        }

        if (partnerMap.Count > 0)
        {
            foreach (var s in servers)
            {
                if (partnerMap.TryGetValue(s.Name, out var explicitPartner))
                {
                    s.PairedWith = explicitPartner;
                }
                else if (!string.IsNullOrWhiteSpace(s.PairedWith) && partnerMap.ContainsKey(s.PairedWith))
                {
                    // Previous default partner is now paired elsewhere; cleanly unpair this server
                    s.PairedWith = "";
                }
            }
        }

        // Final symmetry guarantee across ALL servers regardless of faction (A.PairedWith == B <=> B.PairedWith == A)
        var byName = servers
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var s in servers)
        {
            if (string.IsNullOrWhiteSpace(s.PairedWith))
                continue;

            if (string.Equals(s.PairedWith, s.Name, StringComparison.OrdinalIgnoreCase))
            {
                s.PairedWith = "";
                continue;
            }

            if (byName.TryGetValue(s.PairedWith, out var partner))
            {
                if (string.IsNullOrWhiteSpace(partner.PairedWith))
                {
                    partner.PairedWith = s.Name;
                }
                else if (!string.Equals(partner.PairedWith, s.Name, StringComparison.OrdinalIgnoreCase))
                {
                    // Resolve conflict in favor of explicit partnerMap if present
                    if (partnerMap.TryGetValue(s.Name, out var mapped) &&
                        string.Equals(mapped, partner.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        partner.PairedWith = s.Name;
                    }
                    else
                    {
                        s.PairedWith = "";
                    }
                }
            }
        }
    }

    private static List<ServerStatusDto> ParsePlayNcServers(string json, string region, int rttMs)
    {
        var raw = new List<(int ServerId, int RaceId, string Name, string ShortName)>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("serverList", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return new List<ServerStatusDto>();

            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var sid = GetInt(item, 0, "serverId", "id");
                var raceId = GetInt(item, 1, "raceId", "race");
                var name = NormalizeServerName(GetStr(item, "serverName", "name"));
                var shortName = NormalizeServerName(GetStr(item, "serverShortName") ?? name);
                if (sid > 0 && !string.IsNullOrWhiteSpace(name))
                    raw.Add((sid, raceId, name, shortName));
            }
        }
        catch
        {
            return new List<ServerStatusDto>();
        }

        var elyos = raw.Where(x => x.RaceId == 1).ToList();
        var asmo = raw.Where(x => x.RaceId == 2).ToList();
        var result = new List<ServerStatusDto>(raw.Count);

        int maxPairs = Math.Max(elyos.Count, asmo.Count);
        for (int i = 0; i < maxPairs; i++)
        {
            if (i < elyos.Count)
            {
                var e = elyos[i];
                var paired = i < asmo.Count ? asmo[i].Name : "";
                result.Add(new ServerStatusDto
                {
                    Id = e.ServerId.ToString(),
                    Name = e.Name,
                    PairedWith = paired,
                    Faction = "Elyos",
                    Region = region,
                    Status = "Online",
                    PopulationPercent = 72,
                    CreationLocked = false,
                    PingMs = rttMs
                });
            }

            if (i < asmo.Count)
            {
                var a = asmo[i];
                var paired = i < elyos.Count ? elyos[i].Name : "";
                result.Add(new ServerStatusDto
                {
                    Id = a.ServerId.ToString(),
                    Name = a.Name,
                    PairedWith = paired,
                    Faction = "Asmodian",
                    Region = region,
                    Status = "Online",
                    PopulationPercent = 70,
                    CreationLocked = false,
                    PingMs = rttMs
                });
            }
        }

        return result;
    }

    // ==================== LIVE PCDATA (pcId -> ClassName) ====================

    private async Task<Dictionary<int, string>> GetPcDataMapAsync(PlayNcRoute route, CancellationToken ct)
    {
        var cacheKey = $"{route.Region}:{route.LangParam}";
        if (_pcDataCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Data;

        var map = new Dictionary<int, string>();
        try
        {
            using var resp = await _http.GetAsync(route.PcDataUrl, ct);
            if (resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("pcDataList", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in arr.EnumerateArray())
                    {
                        var id = GetInt(item, 0, "id", "pcId");
                        var rawClass = GetStr(item, "className", "classText");
                        if (id > 0 && !string.IsNullOrWhiteSpace(rawClass))
                            map[id] = NormalizeClassName(rawClass);
                    }
                }
            }
        }
        catch
        {
            // Fallback static pcId mapping below
        }

        if (map.Count > 0)
            _pcDataCache[cacheKey] = (DateTime.UtcNow.AddHours(1), map);

        return map;
    }

    // ==================== LIVE SEARCH ====================

    public Task<ArmorySearchResponse> SearchCharactersAsync(
        string? keyword,
        string? region,
        string? serverId,
        bool? liveParam,
        CancellationToken ct,
        string? lang = null)
    {
        SignalForegroundArmoryBusy(12_000);
        return SearchAsync(keyword, region, serverId, liveParam, ct, lang);
    }

    public async Task<ArmorySearchResponse> SearchAsync(
        string? keyword,
        string? region,
        string? serverId,
        bool? liveParam,
        CancellationToken ct,
        string? lang = null)
    {
        SignalForegroundArmoryBusy(12_000);
        var settings = _store.GetSettings();
        var useLive = liveParam ?? (settings.ArmoryEndpoints?.PreferLiveApi ?? true);
        var kw = (keyword ?? string.Empty).Trim();
        var srv = (serverId ?? string.Empty).Trim();
        int? parsedNumericServerId = int.TryParse(srv, out var tmpSrvId) && tmpSrvId > 0 ? tmpSrvId : null;
        var route = ResolveRoute(region, lang, parsedNumericServerId);

        if (!useLive)
        {
            return new ArmorySearchResponse
            {
                Source = "demo",
                Warning = route.IsDe
                    ? "Demo-Modus aktiv (PlayNC Live-API deaktiviert)."
                    : "Demo mode active (PlayNC Live API disabled).",
                Results = FilterDemoCharacters(kw, route.Region, srv)
            };
        }

        if (string.IsNullOrWhiteSpace(kw))
        {
            return new ArmorySearchResponse
            {
                Source = "plaync",
                Warning = route.IsDe
                    ? "Gib einen Charakternamen ein, um die offizielle PlayNC Aion 2 Armory live zu durchsuchen."
                    : "Enter a character name to query the official PlayNC Aion 2 Armory live.",
                Results = new List<CharacterSummaryDto>()
            };
        }

        var searchCacheKey = $"{route.Region}:{route.LangParam}:{srv.ToLowerInvariant()}:{kw.ToLowerInvariant()}";
        if (_searchCache.TryGetValue(searchCacheKey, out var cachedSearch) && cachedSearch.ExpiresUtc > DateTime.UtcNow)
        {
            return cachedSearch.Data;
        }

        try
        {
            var pcMapTask = GetPcDataMapAsync(route, ct);

            var queryParts = new List<string>
            {
                $"keyword={Uri.EscapeDataString(kw)}"
            };

            if (route.IsGlobalSearch)
            {
                queryParts.Add($"region={Uri.EscapeDataString(route.Region)}");
                queryParts.Add($"localeInfo={Uri.EscapeDataString(route.LangParam)}");
            }
            else
            {
                queryParts.Add($"lang={Uri.EscapeDataString(route.LangParam)}");
            }

            queryParts.Add("page=1");
            queryParts.Add("size=20");

            if (int.TryParse(srv, out var numericServerId) && numericServerId > 0)
            {
                queryParts.Add($"serverId={numericServerId}");
            }

            var url = $"{route.SearchBaseUrl}?{string.Join('&', queryParts)}";
            using var response = await GetWithRateLimitRetryAsync(url, ct, SearchRateLimitBackoffsMs);

            if (!response.IsSuccessStatusCode)
            {
                var idxFallback = await TrySearchViaIndexFallbackAsync(kw, route.Region, srv, ct);
                if (idxFallback is not null)
                    return idxFallback;

                return new ArmorySearchResponse
                {
                    Source = "error",
                    Warning = route.IsDe
                        ? $"PlayNC Armory HTTP {(int)response.StatusCode} ({response.ReasonPhrase}) — Live-Suche fehlgeschlagen."
                        : $"PlayNC Armory HTTP {(int)response.StatusCode} ({response.ReasonPhrase}) — live search failed.",
                    Results = new List<CharacterSummaryDto>()
                };
            }

            var body = await response.Content.ReadAsStringAsync(ct);
            var pcMap = await pcMapTask;
            var results = ParseLiveSearch(body, route.Region, pcMap);

            if (!string.IsNullOrWhiteSpace(srv) &&
                !srv.Equals("all", StringComparison.OrdinalIgnoreCase) &&
                !int.TryParse(srv, out _))
            {
                results = results
                    .Where(c => c.Server.Contains(srv, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (results.Count == 0 && !string.IsNullOrWhiteSpace(srv) && !srv.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                var idxFallback = await TrySearchViaIndexFallbackAsync(kw, route.Region, srv, ct);
                if (idxFallback is not null)
                    return idxFallback;
            }

            var searchResponse = new ArmorySearchResponse
            {
                Source = "plaync",
                Warning = results.Count == 0
                    ? (route.IsDe
                        ? $"Keine Charaktere für '{kw}' auf Region {route.Region.ToUpperInvariant()} gefunden."
                        : $"No characters found for '{kw}' in region {route.Region.ToUpperInvariant()}.")
                    : null,
                Results = results
            };
            PruneExpiredCachesIfNeeded();
            _searchCache[searchCacheKey] = (DateTime.UtcNow.AddSeconds(90), searchResponse);
            return searchResponse;
        }
        catch (TaskCanceledException)
        {
            return new ArmorySearchResponse
            {
                Source = "error",
                Warning = route.IsDe
                    ? "PlayNC Armory Zeitüberschreitung (Timeout) — bitte erneut versuchen."
                    : "PlayNC Armory request timed out — please try again.",
                Results = new List<CharacterSummaryDto>()
            };
        }
        catch (Exception ex)
        {
            var idxFallback = await TrySearchViaIndexFallbackAsync(kw, route.Region, srv, ct);
            if (idxFallback is not null)
                return idxFallback;

            return new ArmorySearchResponse
            {
                Source = "error",
                Warning = route.IsDe
                    ? $"PlayNC Armory nicht erreichbar ({ex.Message})."
                    : $"PlayNC Armory unreachable ({ex.Message}).",
                Results = new List<CharacterSummaryDto>()
            };
        }
    }

    private async Task<ArmorySearchResponse?> TrySearchViaIndexFallbackAsync(
        string keyword,
        string region,
        string serverHint,
        CancellationToken ct)
    {
        if (_indexService is null || string.IsNullOrWhiteSpace(keyword) || string.IsNullOrWhiteSpace(serverHint) ||
            serverHint.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var detail = await _indexService.GetCharacterDetailFromIndexAsync(region, serverHint, keyword, ct);
            if (detail is null)
                return null;

            return new ArmorySearchResponse
            {
                Source = "aion2index",
                Results = new List<CharacterSummaryDto>
                {
                    new()
                    {
                        Id = detail.Id,
                        Name = detail.Name,
                        Server = detail.Server,
                        ServerId = detail.ServerId,
                        Region = detail.Region,
                        Faction = detail.Faction,
                        ClassName = detail.ClassName,
                        Level = detail.Level,
                        CombatPower = detail.CombatPower,
                        Legion = detail.Legion,
                        ServerRank = detail.ServerRank,
                        ProfileImageUrl = detail.ProfileImageUrl
                    }
                }
            };
        }
        catch
        {
            return null;
        }
    }

    private static List<CharacterSummaryDto> ParseLiveSearch(string json, string region, Dictionary<int, string> pcMap)
    {
        var list = new List<CharacterSummaryDto>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            JsonElement arr = default;

            if (root.ValueKind == JsonValueKind.Array)
            {
                arr = root;
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in new[] { "list", "results", "characters", "items", "data", "contents" })
                {
                    if (root.TryGetProperty(prop, out var candidate))
                    {
                        if (candidate.ValueKind == JsonValueKind.Array)
                        {
                            arr = candidate;
                            break;
                        }
                        if (candidate.ValueKind == JsonValueKind.Object &&
                            candidate.TryGetProperty("list", out var nested) &&
                            nested.ValueKind == JsonValueKind.Array)
                        {
                            arr = nested;
                            break;
                        }
                    }
                }
            }

            if (arr.ValueKind != JsonValueKind.Array)
                return list;

            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var rawName = GetStr(item, "name", "characterName", "charName") ?? "";
                var cleanName = HtmlTagRegex.Replace(rawName, "").Trim();
                if (string.IsNullOrWhiteSpace(cleanName)) continue;

                var rawCid = GetStr(item, "characterId", "id", "charId") ?? cleanName;
                var cid = SafeUnescape(rawCid);
                var pcId = GetInt(item, 0, "pcId", "classId");
                var rawClass = pcMap.TryGetValue(pcId, out var mappedClass)
                    ? mappedClass
                    : (GetStr(item, "className", "jobName") ?? ResolveFallbackClassByPcId(pcId));

                var rawRace = GetInt(item, 0, "race", "raceId");
                var faction = rawRace switch
                {
                    1 => "Elyos",
                    2 => "Asmodian",
                    _ => NormalizeFaction(GetStr(item, "raceName", "faction"))
                };

                var imgUrl = NormalizeProfileImageUrl(GetStr(item, "profileImageUrl", "profileImage"));

                list.Add(new CharacterSummaryDto
                {
                    Id = cid,
                    Name = cleanName,
                    Server = NormalizeServerName(GetStr(item, "serverName", "server")),
                    ServerId = GetInt(item, 0, "serverId"),
                    Region = NormalizeRegion(GetStr(item, "region") ?? region),
                    Faction = faction,
                    ClassName = NormalizeClassName(rawClass),
                    Level = GetInt(item, 1, "level", "characterLevel"),
                    CombatPower = GetInt(item, 0, "combatPower", "power", "itemLevel"),
                    Legion = GetStr(item, "regionName", "guildName", "legion", "legionName") ?? "",
                    ServerRank = GetInt(item, 0, "rank", "serverRank"),
                    ProfileImageUrl = imgUrl
                });
            }
        }
        catch
        {
            return new List<CharacterSummaryDto>();
        }
        return list;
    }

    // ==================== LIVE CHARACTER DETAIL, DEEP ITEMS & RESONANCE ====================

    public void InvalidateCharacterCache(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        var unescaped = SafeUnescape(id);
        foreach (var key in _characterCache.Keys)
        {
            if (key.Contains(unescaped, StringComparison.OrdinalIgnoreCase))
                _characterCache.TryRemove(key, out _);
        }
        foreach (var key in _daevanionCache.Keys)
        {
            if (key.Contains(unescaped, StringComparison.OrdinalIgnoreCase))
                _daevanionCache.TryRemove(key, out _);
        }
    }

    private static readonly int[] DefaultRateLimitBackoffsMs = { 450, 1000, 1800 };
    private static readonly int[] SearchRateLimitBackoffsMs = { 400, 900 };
    private static readonly int[] DeepItemRateLimitBackoffsMs = { 450, 1100 };

    private async Task<HttpResponseMessage> GetWithRateLimitRetryAsync(
        string targetUrl,
        CancellationToken ct,
        int[]? customBackoffsMs = null)
    {
        var backoffs = customBackoffsMs ?? DefaultRateLimitBackoffsMs;
        var response = await _http.GetAsync(targetUrl, ct);
        for (int attempt = 0; attempt < backoffs.Length && response.StatusCode == HttpStatusCode.TooManyRequests; attempt++)
        {
            SignalForegroundArmoryBusy(25_000);
            var retryDelayMs = backoffs[attempt];
            if (response.Headers.RetryAfter?.Delta is { } delta && delta.TotalMilliseconds > 0)
                retryDelayMs = Math.Clamp((int)delta.TotalMilliseconds, 300, 4000);
            else
                retryDelayMs += Random.Shared.Next(25, 140);

            response.Dispose();
            await Task.Delay(retryDelayMs, ct);
            response = await _http.GetAsync(targetUrl, ct);
        }
        return response;
    }

    private static CharacterDetailDto? CloneCharacterDetail(CharacterDetailDto source)
    {
        try
        {
            var json = JsonSerializer.Serialize(source);
            return JsonSerializer.Deserialize<CharacterDetailDto>(json);
        }
        catch
        {
            return null;
        }
    }

    public Task<ArmoryCharacterResponse> GetCharacterAsync(
        string id,
        string? region,
        int? serverId,
        bool? liveParam,
        CancellationToken ct)
        => GetCharacterAsync(id, region, serverId, liveParam, ct, deep: true, lang: null, fallbackName: null);

    public Task<ArmoryCharacterResponse> GetCharacterDetailAsync(
        string id,
        string? region,
        int? serverId,
        bool? liveParam,
        CancellationToken ct,
        bool deep = true,
        string? lang = null,
        string? fallbackName = null)
        => GetCharacterAsync(id, region, serverId, liveParam, ct, deep, lang, fallbackName);

    public async Task<ArmoryCharacterResponse> GetCharacterDetailByNameOrIdAsync(
        string idOrName,
        string? region,
        int? serverId = null,
        string? serverNameOrSlug = null,
        bool? liveParam = null,
        CancellationToken ct = default,
        bool deep = true,
        string? lang = null,
        string? fallbackName = null)
    {
        var effectiveServerId = serverId;
        var effectiveRegion = region;

        if ((effectiveServerId is null or <= 0) && !string.IsNullOrWhiteSpace(serverNameOrSlug))
        {
            if (int.TryParse(serverNameOrSlug.Trim(), out var parsedSid) && parsedSid > 0)
            {
                effectiveServerId = parsedSid;
            }
            else
            {
                if (_indexService is not null)
                {
                    var dirMatch = await _indexService.ResolveServerFromDirectoryAsync(effectiveRegion, serverNameOrSlug, ct);
                    if (dirMatch is not null)
                    {
                        effectiveServerId = dirMatch.Value.ServerId;
                        if (string.IsNullOrWhiteSpace(effectiveRegion))
                            effectiveRegion = dirMatch.Value.Region;
                    }
                }

                if (effectiveServerId is null or <= 0)
                {
                    var servers = await GetServersAsync(effectiveRegion, ct, lang);
                    var normTarget = NormalizeServerName(serverNameOrSlug);
                    var matched = servers.FirstOrDefault(s =>
                        string.Equals(NormalizeServerName(s.Name), normTarget, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(s.Id, serverNameOrSlug.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (matched is not null && int.TryParse(matched.Id, out var resolvedId) && resolvedId > 0)
                        effectiveServerId = resolvedId;
                }
            }
        }

        var response = await GetCharacterAsync(
            idOrName,
            effectiveRegion,
            effectiveServerId,
            liveParam,
            ct,
            deep,
            lang,
            fallbackName ?? idOrName,
            serverNameHint: serverNameOrSlug);

        return response;
    }

    public async Task<ArmoryCharacterResponse> GetCharacterAsync(
        string id,
        string? region,
        int? serverId,
        bool? liveParam,
        CancellationToken ct,
        bool deep = true,
        string? lang = null,
        string? fallbackName = null,
        string? serverNameHint = null)
    {
        SignalForegroundArmoryBusy(12_000);
        var settings = _store.GetSettings();
        var useLive = liveParam ?? (settings.ArmoryEndpoints?.PreferLiveApi ?? true);
        var route = ResolveRoute(region, lang, serverId);
        var cdnBase = string.IsNullOrWhiteSpace(settings.ArmoryEndpoints?.CdnBaseUrl)
            ? DefaultCdnHost
            : settings.ArmoryEndpoints.CdnBaseUrl.TrimEnd('/');

        var safeId = (id ?? string.Empty).Trim();
        var safeFallbackName = (fallbackName ?? string.Empty).Trim();
        var isDemoId = safeId.StartsWith("demo-", StringComparison.OrdinalIgnoreCase);

        if (useLive && !isDemoId)
        {
            if (string.IsNullOrWhiteSpace(safeId) && string.IsNullOrWhiteSpace(safeFallbackName))
            {
                return new ArmoryCharacterResponse
                {
                    Source = "error",
                    Warning = route.IsDe
                        ? "Charakter-ID fehlt für die Live-Abfrage."
                        : "Character ID is required for live Armory lookup.",
                    Character = null
                };
            }

            var unescapedId = SafeUnescape(safeId);
            var effectiveServerId = serverId;
            var candidateNameForFallback = !string.IsNullOrWhiteSpace(safeFallbackName)
                ? safeFallbackName
                : (!IsLikelyPlayNcCharacterId(unescapedId) ? unescapedId : "");

            // Pre-flight name -> real PlayNC characterId resolution (eliminates HTTP 404 when inspecting kisk.app / rankings / spotted members!)
            if (!IsLikelyPlayNcCharacterId(unescapedId))
            {
                var candidateName = !string.IsNullOrWhiteSpace(safeFallbackName)
                    ? safeFallbackName
                    : unescapedId;

                var resolved = await ResolveRealCharacterFromSearchAsync(candidateName, route, effectiveServerId, ct);
                if (resolved is null)
                {
                    var indexFallback = await TryLoadFromAion2IndexFallbackAsync(
                        route, effectiveServerId, serverNameHint, candidateName, ct);
                    if (indexFallback is not null)
                        return indexFallback;

                    return new ArmoryCharacterResponse
                    {
                        Source = "error",
                        Warning = route.IsDe
                            ? $"Charakter '{candidateName}' wurde in der PlayNC Armory ({route.Region.ToUpperInvariant()}) nicht gefunden."
                            : $"Character '{candidateName}' was not found in PlayNC Armory ({route.Region.ToUpperInvariant()}).",
                        Character = null
                    };
                }

                unescapedId = resolved.Value.CharacterId;
                if (resolved.Value.ServerId > 0)
                    effectiveServerId = resolved.Value.ServerId;
                if (string.IsNullOrWhiteSpace(safeFallbackName))
                    safeFallbackName = candidateName;
                candidateNameForFallback = safeFallbackName;
            }

            var fastKey = $"{route.Region}:{route.LangParam}:{effectiveServerId ?? 0}:{unescapedId}:False";
            var deepKey = $"{route.Region}:{route.LangParam}:{effectiveServerId ?? 0}:{unescapedId}:True";
            var now = DateTime.UtcNow;

            // Fast-path cache hits: a valid deep cache satisfies both deep=true and deep=false immediately!
            if (_characterCache.TryGetValue(deepKey, out var cachedDeep) && cachedDeep.ExpiresUtc > now)
            {
                ApplyLocalSpecialtySelections(cachedDeep.Data, route.IsDe);
                try { CharacterProfileFetched?.Invoke(cachedDeep.Data); } catch { }
                return new ArmoryCharacterResponse
                {
                    Source = "plaync",
                    Character = cachedDeep.Data
                };
            }

            if (!deep && _characterCache.TryGetValue(fastKey, out var cachedFast) && cachedFast.ExpiresUtc > now)
            {
                ApplyLocalSpecialtySelections(cachedFast.Data, route.IsDe);
                try { CharacterProfileFetched?.Invoke(cachedFast.Data); } catch { }
                return new ArmoryCharacterResponse
                {
                    Source = "plaync",
                    Character = cachedFast.Data
                };
            }

            // In-flight request coalescing: concurrent/rapid calls for the same character share ONE PlayNC fetch!
            var cacheKey = deep ? deepKey : fastKey;
            var resolvedIdForTask = unescapedId;
            var resolvedServerForTask = effectiveServerId;
            var fallbackForTask = safeFallbackName;
            var sharedTask = _inFlightCharacters.GetOrAdd(cacheKey, key =>
            {
                var task = FetchCharacterLiveCoreAsync(resolvedIdForTask, route, resolvedServerForTask, cdnBase, deep, fastKey, deepKey, fallbackForTask);
                _ = task.ContinueWith(
                    completed => _inFlightCharacters.TryRemove(new KeyValuePair<string, Task<ArmoryCharacterResponse>>(key, completed)),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                return task;
            });

            var liveResult = await sharedTask.WaitAsync(ct);
            if (liveResult.Character is null && !string.IsNullOrWhiteSpace(candidateNameForFallback))
            {
                var indexFallback = await TryLoadFromAion2IndexFallbackAsync(
                    route, effectiveServerId, serverNameHint, candidateNameForFallback, ct);
                if (indexFallback is not null)
                    return indexFallback;
            }
            return liveResult;
        }

        return new ArmoryCharacterResponse
        {
            Source = "demo",
            Warning = isDemoId
                ? null
                : (route.IsDe ? "Demo-Profil geladen (PlayNC Live-API deaktiviert)." : "Demo profile loaded (PlayNC Live API disabled)."),
            Character = WithResonance(FindDemoCharacter(safeId), route.IsDe)
        };
    }

    private async Task<ArmoryCharacterResponse?> TryLoadFromAion2IndexFallbackAsync(
        PlayNcRoute route,
        int? serverId,
        string? serverNameHint,
        string candidateName,
        CancellationToken ct)
    {
        if (_indexService is null || string.IsNullOrWhiteSpace(candidateName))
            return null;

        var serverArg = !string.IsNullOrWhiteSpace(serverNameHint)
            ? serverNameHint.Trim()
            : (serverId is > 0 ? ResolveServerNameById(route.Region, serverId.Value) : "");
        if (string.IsNullOrWhiteSpace(serverArg) && serverId is > 0)
            serverArg = serverId.Value.ToString();
        if (string.IsNullOrWhiteSpace(serverArg))
            return null;

        try
        {
            var indexDetail = await _indexService.GetCharacterDetailFromIndexAsync(
                route.Region,
                serverArg,
                candidateName,
                ct);
            if (indexDetail is null)
                return null;

            FinalizeDerivedFields(indexDetail, route.IsDe);
            var key = $"{route.Region}:{route.LangParam}:{indexDetail.ServerId}:{indexDetail.Id}:True";
            PruneExpiredCachesIfNeeded();
            _characterCache[key] = (DateTime.UtcNow.AddMinutes(5), indexDetail);
            try { CharacterProfileFetched?.Invoke(indexDetail); } catch { }

            return new ArmoryCharacterResponse
            {
                Source = "aion2index",
                Character = indexDetail
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private sealed record CharacterInfoEquipAttempt(
        HttpStatusCode StatusCode,
        CharacterDetailDto? Detail,
        string EncCid,
        string? EquipJson,
        int? RetryAfterMs = null);

    private async Task<CharacterInfoEquipAttempt> FetchInfoAndEquipOnceAsync(
        string unescapedId,
        PlayNcRoute route,
        int? serverId,
        string cdnBase,
        CancellationToken ct)
    {
        var normalizedId = SafeUnescape(unescapedId);
        var encCid = Uri.EscapeDataString(normalizedId);

        var commonParams = new List<string>
        {
            $"lang={Uri.EscapeDataString(route.LangParam)}",
            $"characterId={encCid}"
        };

        if (serverId is > 0)
            commonParams.Add($"serverId={serverId.Value}");

        if (route.IncludeRegionParam)
            commonParams.Add($"region={Uri.EscapeDataString(route.Region)}");

        var qs = string.Join('&', commonParams);
        var infoUrl = $"{route.InfoBaseUrl}?{qs}";
        var equipUrl = $"{route.EquipmentBaseUrl}?{qs}";

        // Staggered parallel fetch (info starts immediately, equipment starts 60ms later) -> fast <0.5s load without burst 429
        var infoTask = GetWithRateLimitRetryAsync(infoUrl, ct);
        var equipTask = Task.Run<HttpResponseMessage?>(async () =>
        {
            try
            {
                await Task.Delay(60, ct);
                return await GetWithRateLimitRetryAsync(equipUrl, ct);
            }
            catch
            {
                return null;
            }
        }, ct);

        using var infoResp = await infoTask;
        HttpResponseMessage? equipResp = null;
        try
        {
            equipResp = await equipTask;
        }
        catch
        {
            // Non-fatal: still return valid character info if equipment endpoint temporarily failed
        }

        using (equipResp)
        {
            CharacterDetailDto? detail = null;
            string? equipJson = null;

            if (infoResp.IsSuccessStatusCode)
            {
                var infoJson = await infoResp.Content.ReadAsStringAsync(ct);
                detail = ParsePlayNcCharacterInfo(infoJson, normalizedId, route.Region, serverId ?? 0, cdnBase, route.IsDe);
                if (detail is not null && equipResp is { IsSuccessStatusCode: true })
                {
                    equipJson = await equipResp.Content.ReadAsStringAsync(ct);
                }
            }

            int? retryAfterMs = infoResp.Headers.RetryAfter?.Delta is { } delta && delta.TotalMilliseconds > 0
                ? (int)delta.TotalMilliseconds
                : null;

            return new CharacterInfoEquipAttempt(infoResp.StatusCode, detail, encCid, equipJson, retryAfterMs);
        }
    }

    private async Task<(string CharacterId, int ServerId)?> ResolveRealCharacterFromSearchAsync(
        string candidateName,
        PlayNcRoute route,
        int? preferredServerId,
        CancellationToken ct,
        bool skipCache = false)
    {
        var cleanName = HtmlTagRegex.Replace(candidateName ?? string.Empty, string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanName))
            return null;

        // Instant in-memory hit if we already fetched this character recently in this region
        if (!skipCache)
        {
            var now = DateTime.UtcNow;
            CharacterDetailDto? sameServerCached = null;
            CharacterDetailDto? anyServerCached = null;

            foreach (var kv in _characterCache)
            {
                if (kv.Value.ExpiresUtc <= now)
                    continue;
                var data = kv.Value.Data;
                if (data is null || !IsLikelyPlayNcCharacterId(data.Id))
                    continue;
                if (!string.Equals(NormalizeRegion(data.Region), route.Region, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.Equals(data.Name?.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (preferredServerId is > 0 && data.ServerId == preferredServerId.Value)
                {
                    sameServerCached = data;
                    break;
                }
                anyServerCached ??= data;
            }

            var cachedHit = sameServerCached ?? anyServerCached;
            if (cachedHit is not null)
                return (SafeUnescape(cachedHit.Id), cachedHit.ServerId);
        }

        var combined = new List<CharacterSummaryDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Collect(List<CharacterSummaryDto>? items)
        {
            if (items is null) return;
            foreach (var item in items)
            {
                if (item is null || string.IsNullOrWhiteSpace(item.Name) || !IsLikelyPlayNcCharacterId(item.Id))
                    continue;
                var unescaped = SafeUnescape(item.Id);
                if (seen.Add($"{item.ServerId}:{unescaped}"))
                {
                    combined.Add(item);
                }
            }
        }

        // 1. Targeted search on preferred serverId first (exact match fast-path)
        if (preferredServerId is > 0)
        {
            var serverSearch = await SearchCharactersAsync(
                cleanName,
                route.Region,
                preferredServerId.Value.ToString(),
                liveParam: true,
                ct,
                lang: route.LangParam);
            Collect(serverSearch.Results);

            var exactSameServer = combined
                .Where(c => c.ServerId == preferredServerId.Value &&
                            string.Equals(c.Name.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.CombatPower)
                .ThenByDescending(c => c.Level)
                .FirstOrDefault();

            if (exactSameServer is not null)
                return (SafeUnescape(exactSameServer.Id), exactSameServer.ServerId);
        }

        // 2. Region-wide search fallback (covers wrong/missing serverId or server transfer)
        var regionSearch = await SearchCharactersAsync(
            cleanName,
            route.Region,
            serverId: null,
            liveParam: true,
            ct,
            lang: route.LangParam);
        Collect(regionSearch.Results);

        if (combined.Count == 0)
            return null;

        // Priority 1: Exact case-insensitive name match on preferred serverId
        CharacterSummaryDto? best = null;
        if (preferredServerId is > 0)
        {
            best = combined
                .Where(c => c.ServerId == preferredServerId.Value &&
                            string.Equals(c.Name.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.CombatPower)
                .ThenByDescending(c => c.Level)
                .FirstOrDefault();
        }

        // Priority 2: Exact case-insensitive name match on any server in the region
        best ??= combined
            .Where(c => string.Equals(c.Name.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.CombatPower)
            .ThenByDescending(c => c.Level)
            .FirstOrDefault();

        // Priority 3: Closest name match (starts-with > contains, preferring preferredServerId and closest length)
        best ??= combined
            .OrderByDescending(c => preferredServerId is > 0 && c.ServerId == preferredServerId.Value)
            .ThenByDescending(c => c.Name.Trim().StartsWith(cleanName, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(c => c.Name.Trim().Contains(cleanName, StringComparison.OrdinalIgnoreCase))
            .ThenBy(c => Math.Abs(c.Name.Trim().Length - cleanName.Length))
            .ThenByDescending(c => c.CombatPower)
            .ThenByDescending(c => c.Level)
            .FirstOrDefault();

        return best is not null ? (SafeUnescape(best.Id), best.ServerId) : null;
    }

    private static bool LooksLikePlainNameFallback(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return false;
        var clean = SafeUnescape(raw);
        if (!IsLikelyPlayNcCharacterId(clean))
            return true;
        // Even if >= 20 chars, pure letters with no Base64 punctuation/digits can still be a long player name
        foreach (var ch in clean)
        {
            if (!char.IsLetter(ch))
                return false;
        }
        return true;
    }

    private async Task<ArmoryCharacterResponse> FetchCharacterLiveCoreAsync(
        string unescapedId,
        PlayNcRoute route,
        int? serverId,
        string cdnBase,
        bool deep,
        string fastKey,
        string deepKey,
        string? fallbackName = null)
    {
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(deep ? 32 : 16));
        var ct = timeoutCts.Token;

        try
        {
            var normalizedId = SafeUnescape(unescapedId);
            var encCid = Uri.EscapeDataString(normalizedId);

            // Two-phase cached fast-path: if Phase 1 (deep=false) just populated fastKey, clone it and ONLY hydrate deep item details!
            if (deep &&
                _characterCache.TryGetValue(fastKey, out var freshFast) &&
                freshFast.ExpiresUtc > DateTime.UtcNow)
            {
                var cloned = CloneCharacterDetail(freshFast.Data);
                if (cloned is not null)
                {
                    var clonedEncCid = Uri.EscapeDataString(SafeUnescape(!string.IsNullOrWhiteSpace(cloned.Id) ? cloned.Id : normalizedId));
                    await EnrichDeepItemsAndArcanasAsync(cloned, route, clonedEncCid, cdnBase, ct);
                    FinalizeDerivedFields(cloned, route.IsDe);
                    PruneExpiredCachesIfNeeded();
                    _characterCache[deepKey] = (DateTime.UtcNow.AddMinutes(10), cloned);
                    try { CharacterProfileFetched?.Invoke(cloned); } catch { }

                    return new ArmoryCharacterResponse
                    {
                        Source = "plaync",
                        Character = cloned
                    };
                }
            }

            var attempt = await FetchInfoAndEquipOnceAsync(normalizedId, route, serverId, cdnBase, ct);
            string? resolvedFastKey = null;
            string? resolvedDeepKey = null;

            // On HTTP 429: immediately silence all background scanners for 25s and perform 1 automatic smart retry (1.2s–3.0s)
            if (attempt.Detail is null && attempt.StatusCode == HttpStatusCode.TooManyRequests)
            {
                SignalForegroundArmoryBusy(25_000);
                var smartRetryDelayMs = Math.Clamp(attempt.RetryAfterMs ?? 1600, 1200, 3000);
                await Task.Delay(smartRetryDelayMs, ct);
                attempt = await FetchInfoAndEquipOnceAsync(normalizedId, route, serverId, cdnBase, ct);
                if (attempt.Detail is null && attempt.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    SignalForegroundArmoryBusy(25_000);
                }
            }

            // Automatic 404 / empty-profile recovery: discover fresh real PlayNC characterId + serverId via search and retry ONCE!
            if (attempt.Detail is null && attempt.StatusCode != HttpStatusCode.TooManyRequests)
            {
                var retryName = !string.IsNullOrWhiteSpace(fallbackName)
                    ? fallbackName.Trim()
                    : (LooksLikePlainNameFallback(normalizedId) ? normalizedId : null);

                if (!string.IsNullOrWhiteSpace(retryName))
                {
                    var fresh = await ResolveRealCharacterFromSearchAsync(retryName, route, serverId, ct, skipCache: true);
                    if (fresh is not null)
                    {
                        var freshId = fresh.Value.CharacterId;
                        var freshServerId = fresh.Value.ServerId > 0 ? fresh.Value.ServerId : serverId;
                        bool changedTarget =
                            !string.Equals(freshId, normalizedId, StringComparison.Ordinal) ||
                            freshServerId != serverId;

                        if (changedTarget || attempt.StatusCode == HttpStatusCode.NotFound)
                        {
                            var retryAttempt = await FetchInfoAndEquipOnceAsync(freshId, route, freshServerId, cdnBase, ct);
                            if (retryAttempt.Detail is not null)
                            {
                                attempt = retryAttempt;
                                resolvedFastKey = $"{route.Region}:{route.LangParam}:{freshServerId ?? 0}:{freshId}:False";
                                resolvedDeepKey = $"{route.Region}:{route.LangParam}:{freshServerId ?? 0}:{freshId}:True";
                            }
                        }
                    }
                }
            }

            if (attempt.Detail is not null)
            {
                var detail = attempt.Detail;
                if (!string.IsNullOrWhiteSpace(attempt.EquipJson))
                {
                    ApplyPlayNcEquipmentAndSkills(detail, attempt.EquipJson, cdnBase, route.IsDe);
                }

                if (!deep)
                {
                    FinalizeDerivedFields(detail, route.IsDe);
                    PruneExpiredCachesIfNeeded();
                    var expiresFast = DateTime.UtcNow.AddMinutes(5);
                    _characterCache[fastKey] = (expiresFast, detail);
                    if (!string.IsNullOrWhiteSpace(resolvedFastKey) && !string.Equals(resolvedFastKey, fastKey, StringComparison.Ordinal))
                        _characterCache[resolvedFastKey] = (expiresFast, detail);
                    try { CharacterProfileFetched?.Invoke(detail); } catch { }

                    return new ArmoryCharacterResponse
                    {
                        Source = "plaync",
                        Character = detail
                    };
                }

                // Save a clean fast snapshot before deep hydration so parallel fast requests hit cache immediately
                var fastSnapshot = CloneCharacterDetail(detail);
                if (fastSnapshot is not null)
                {
                    FinalizeDerivedFields(fastSnapshot, route.IsDe);
                    var expiresFast = DateTime.UtcNow.AddMinutes(5);
                    _characterCache[fastKey] = (expiresFast, fastSnapshot);
                    if (!string.IsNullOrWhiteSpace(resolvedFastKey) && !string.Equals(resolvedFastKey, fastKey, StringComparison.Ordinal))
                        _characterCache[resolvedFastKey] = (expiresFast, fastSnapshot);
                }

                await EnrichDeepItemsAndArcanasAsync(detail, route, attempt.EncCid, cdnBase, ct);
                FinalizeDerivedFields(detail, route.IsDe);
                PruneExpiredCachesIfNeeded();
                var expiresDeep = DateTime.UtcNow.AddMinutes(10);
                _characterCache[deepKey] = (expiresDeep, detail);
                if (!string.IsNullOrWhiteSpace(resolvedDeepKey) && !string.Equals(resolvedDeepKey, deepKey, StringComparison.Ordinal))
                    _characterCache[resolvedDeepKey] = (expiresDeep, detail);
                try { CharacterProfileFetched?.Invoke(detail); } catch { }

                return new ArmoryCharacterResponse
                {
                    Source = "plaync",
                    Character = detail
                };
            }

            // Graceful stale-cache fallback on PlayNC HTTP 429 so UI never breaks on transient rate limiting
            if (attempt.StatusCode == HttpStatusCode.TooManyRequests)
            {
                if (_characterCache.TryGetValue(deepKey, out var staleDeep))
                {
                    ApplyLocalSpecialtySelections(staleDeep.Data, route.IsDe);
                    return new ArmoryCharacterResponse
                    {
                        Source = "plaync",
                        Warning = route.IsDe
                            ? "PlayNC Rate-Limit (HTTP 429) — zwischengespeichertes Profil angezeigt."
                            : "PlayNC rate limit (HTTP 429) — showing cached profile.",
                        Character = staleDeep.Data
                    };
                }
                if (_characterCache.TryGetValue(fastKey, out var staleFast))
                {
                    ApplyLocalSpecialtySelections(staleFast.Data, route.IsDe);
                    return new ArmoryCharacterResponse
                    {
                        Source = "plaync",
                        Warning = route.IsDe
                            ? "PlayNC Rate-Limit (HTTP 429) — zwischengespeichertes Profil angezeigt."
                            : "PlayNC rate limit (HTTP 429) — showing cached profile.",
                        Character = staleFast.Data
                    };
                }
            }

            return new ArmoryCharacterResponse
            {
                Source = "error",
                Warning = route.IsDe
                    ? $"PlayNC Charakter-Detail nicht verfügbar (HTTP {(int)attempt.StatusCode})."
                    : $"PlayNC character detail unavailable (HTTP {(int)attempt.StatusCode}).",
                Character = null
            };
        }
        catch (Exception ex)
        {
            return new ArmoryCharacterResponse
            {
                Source = "error",
                Warning = route.IsDe
                    ? $"PlayNC Detail-Abfrage fehlgeschlagen ({ex.Message})."
                    : $"PlayNC detail request failed ({ex.Message}).",
                Character = null
            };
        }
    }

    private async Task EnrichDeepItemsAndArcanasAsync(
        CharacterDetailDto detail,
        PlayNcRoute route,
        string encCid,
        string cdnBase,
        CancellationToken ct)
    {
        var allSlots = new List<EquipmentSlotDto>(detail.Equipment.Count + detail.Arcanas.Count);
        allSlots.AddRange(detail.Equipment);
        allSlots.AddRange(detail.Arcanas);

        var targets = allSlots.Where(s => s.ItemId > 0).ToList();
        if (targets.Count == 0)
            return;

        var itemDetailBase = route.EquipmentBaseUrl.TrimEnd('/') + "/item";
        var effectiveSid = detail.ServerId;
        // Polite concurrency gate: max 3 concurrent item calls with 50ms stagger to prevent PlayNC HTTP 429
        using var gate = new SemaphoreSlim(3, 3);
        int rateLimitHits = 0;

        var tasks = targets.Select(async (slot, index) =>
        {
            if (index > 0)
            {
                // Initial stagger across batch launch
                await Task.Delay(Math.Min(index, 6) * 50, ct);
            }

            await gate.WaitAsync(ct);
            try
            {
                // Polite 50ms pacing before each PlayNC item fetch (expanded slightly if PlayNC throttles)
                var currentHits = Volatile.Read(ref rateLimitHits);
                await Task.Delay(currentHits > 0 ? 150 : 50, ct);

                // PlayNC expects total enchantLevel (base enchant + exceed) to return exceed:true mainStats and full levelValue!
                var effectiveEnchant = slot.EnchantLevel + Math.Max(0, slot.ExceedLevel);
                var baseQuery = new List<string>
                {
                    $"lang={Uri.EscapeDataString(route.LangParam)}",
                    $"characterId={encCid}"
                };
                if (effectiveSid > 0)
                    baseQuery.Add($"serverId={effectiveSid}");
                if (route.IncludeRegionParam)
                    baseQuery.Add($"region={Uri.EscapeDataString(route.Region)}");

                baseQuery.Add($"id={slot.ItemId}");
                baseQuery.Add($"slotPos={slot.SlotPos}");

                var url = $"{itemDetailBase}?{string.Join('&', baseQuery)}&enchantLevel={effectiveEnchant}";
                using var resp = await GetWithRateLimitRetryAsync(url, ct, DeepItemRateLimitBackoffsMs);
                HttpResponseMessage activeResp = resp;
                HttpResponseMessage? fallbackResp = null;

                try
                {
                    if (activeResp.StatusCode == HttpStatusCode.TooManyRequests)
                    {
                        Interlocked.Increment(ref rateLimitHits);
                        return;
                    }

                    if (!activeResp.IsSuccessStatusCode && slot.ExceedLevel > 0)
                    {
                        var fallbackUrl = $"{itemDetailBase}?{string.Join('&', baseQuery)}&enchantLevel={slot.EnchantLevel}";
                        fallbackResp = await GetWithRateLimitRetryAsync(fallbackUrl, ct, DeepItemRateLimitBackoffsMs);
                        activeResp = fallbackResp;
                    }

                    if (!activeResp.IsSuccessStatusCode)
                        return;

                    var body = await activeResp.Content.ReadAsStringAsync(ct);
                    ApplyDeepItemDetail(slot, body, cdnBase);
                }
                finally
                {
                    fallbackResp?.Dispose();
                }
            }
            catch
            {
                // Individual slot failure must never break overall character response
            }
            finally
            {
                gate.Release();
            }
        });

        await Task.WhenAll(tasks);
    }

    private static void ApplyDeepItemDetail(EquipmentSlotDto slot, string json, string cdnBase)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("data", out var dataEl) &&
                dataEl.ValueKind == JsonValueKind.Object)
            {
                root = dataEl;
            }
            if (root.ValueKind != JsonValueKind.Object)
                return;

            var itemLv = GetInt(root, 0, "level", "itemLevel");
            var levelVal = GetInt(root, 0, "levelValue", "bonusItemLevel", "addLevel");
            if (itemLv > 0)
            {
                slot.ItemLevel = itemLv;
                slot.BaseItemLevel = itemLv;
            }
            if (levelVal > 0)
            {
                slot.BonusItemLevel = levelVal;
            }

            var grade = GetStr(root, "grade", "rarity");
            if (!string.IsNullOrWhiteSpace(grade))
                slot.Rarity = NormalizeRarity(grade);

            var bindRate = GetInt(root, 0, "soulBindRate");
            if (bindRate > 0) slot.SoulBindRate = bindRate;

            var catName = GetStr(root, "categoryName");
            if (!string.IsNullOrWhiteSpace(catName))
            {
                slot.WeaponType = catName;
                if (slot.SlotPos is >= 41 and <= 46)
                    slot.Slot = catName;
            }

            // Main Stats + Exceed Stats (mainStats)
            if (root.TryGetProperty("mainStats", out var mainArr) && mainArr.ValueKind == JsonValueKind.Array)
            {
                var mainStats = new List<ItemStatLineDto>();
                foreach (var ms in mainArr.EnumerateArray())
                {
                    if (ms.ValueKind != JsonValueKind.Object) continue;
                    var mName = GetStr(ms, "name", "id");
                    if (string.IsNullOrWhiteSpace(mName)) continue;
                    mainStats.Add(new ItemStatLineDto
                    {
                        Name = mName,
                        Value = GetStr(ms, "value") ?? "",
                        Extra = GetStr(ms, "extra") ?? "",
                        IsExceed = GetBool(ms, "exceed")
                    });
                }
                if (mainStats.Count > 0)
                    slot.MainStats = mainStats;
            }

            // Soul Binding subStats (preserving added:true for purple Special Stat highlight!)
            if (root.TryGetProperty("subStats", out var subArr) && subArr.ValueKind == JsonValueKind.Array)
            {
                var lines = new List<string>();
                var subStatDtos = new List<ItemSubStatDto>();
                foreach (var st in subArr.EnumerateArray())
                {
                    if (st.ValueKind != JsonValueKind.Object) continue;
                    var sId = GetStr(st, "id") ?? "";
                    var sName = GetStr(st, "name", "id");
                    var sVal = GetStr(st, "value") ?? "";
                    var isAdded = GetBool(st, "added");
                    if (string.IsNullOrWhiteSpace(sName)) continue;

                    subStatDtos.Add(new ItemSubStatDto
                    {
                        Id = sId,
                        Name = sName,
                        Value = sVal.Trim(),
                        IsAdded = isAdded
                    });

                    if (string.IsNullOrWhiteSpace(sVal))
                    {
                        lines.Add(sName);
                    }
                    else
                    {
                        var trimmedVal = sVal.Trim();
                        var prefix = (trimmedVal.StartsWith('+') || trimmedVal.StartsWith('-')) ? "" : "+";
                        lines.Add($"{sName} {prefix}{trimmedVal}");
                    }
                }
                if (lines.Count > 0)
                    slot.BonusStats = lines;
                if (subStatDtos.Count > 0)
                    slot.SubStats = subStatDtos;
            }

            // Manastones (magicStoneStat) — both string list and detailed structured DTOs
            if (root.TryGetProperty("magicStoneStat", out var msArr) && msArr.ValueKind == JsonValueKind.Array)
            {
                var stones = new List<string>();
                var detailed = new List<ItemManastoneDto>();
                int idx = 0;
                foreach (var ms in msArr.EnumerateArray())
                {
                    if (ms.ValueKind != JsonValueKind.Object) continue;
                    var mName = GetStr(ms, "name", "id");
                    var mVal = GetStr(ms, "value") ?? "";
                    if (string.IsNullOrWhiteSpace(mName)) continue;

                    stones.Add(string.IsNullOrWhiteSpace(mVal) ? mName : $"{mName} {mVal.Trim()}");
                    detailed.Add(new ItemManastoneDto
                    {
                        Name = mName,
                        Value = mVal.Trim(),
                        Grade = NormalizeRarity(GetStr(ms, "grade", "rarity") ?? "Rare"),
                        IconUrl = NormalizeCdnUrl(GetStr(ms, "icon", "iconUrl"), cdnBase),
                        SlotPos = GetInt(ms, idx, "slotPos")
                    });
                    idx++;
                }
                if (stones.Count > 0)
                    slot.Manastones = stones;
                if (detailed.Count > 0)
                    slot.DetailedManastones = detailed;
            }

            // Theostone (godStoneStat)
            if (root.TryGetProperty("godStoneStat", out var gsArr) && gsArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var gs in gsArr.EnumerateArray())
                {
                    if (gs.ValueKind != JsonValueKind.Object) continue;
                    var gName = GetStr(gs, "name");
                    if (string.IsNullOrWhiteSpace(gName)) continue;
                    slot.TheostoneName = gName;
                    slot.TheostoneIconUrl = NormalizeCdnUrl(GetStr(gs, "icon", "iconUrl"), cdnBase);
                    slot.TheostoneDesc = GetStr(gs, "desc", "description") ?? "";
                    var gGrade = GetStr(gs, "grade", "rarity");
                    slot.TheostoneGrade = string.IsNullOrWhiteSpace(gGrade) ? "Rare" : NormalizeRarity(gGrade);
                    break;
                }
            }

            // Equipment & Arcana Soul Binding Passive Skills (subSkills / subSkillList / passiveSkills)
            var parsedSubSkills = ParseSubSkillsFromItemElement(root, cdnBase);
            if (parsedSubSkills.Count > 0)
                slot.SubSkills = parsedSubSkills;

            // Set info (Arcana sets & Gear sets)
            if (root.TryGetProperty("set", out var setObj) && setObj.ValueKind == JsonValueKind.Object)
            {
                var setName = GetStr(setObj, "name");
                if (!string.IsNullOrWhiteSpace(setName))
                {
                    slot.SetName = setName;
                    slot.SetEquippedCount = GetInt(setObj, 0, "equippedCount");

                    if (setObj.TryGetProperty("bonuses", out var bonusArr) && bonusArr.ValueKind == JsonValueKind.Array)
                    {
                        var bonuses = new List<string>();
                        foreach (var b in bonusArr.EnumerateArray())
                        {
                            if (b.ValueKind != JsonValueKind.Object) continue;
                            var degree = GetInt(b, 0, "degree");
                            if (b.TryGetProperty("descriptions", out var descArr) && descArr.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var d in descArr.EnumerateArray())
                                {
                                    if (d.ValueKind == JsonValueKind.String)
                                    {
                                        var txt = d.GetString();
                                        if (!string.IsNullOrWhiteSpace(txt))
                                            bonuses.Add(degree > 0 ? $"{degree}-Set: {txt}" : txt);
                                    }
                                }
                            }
                        }
                        if (bonuses.Count > 0)
                            slot.SetBonuses = bonuses;
                    }
                }
            }
        }
        catch
        {
            // Keep basic slot info if deep payload differs
        }
    }

    private void FinalizeDerivedFields(CharacterDetailDto detail, bool isDe)
    {
        if (detail.ItemLevel <= 0)
        {
            var gearSum = detail.Equipment.Sum(e => e.ItemLevel) + detail.Arcanas.Sum(a => a.ItemLevel);
            if (gearSum > 0)
                detail.ItemLevel = gearSum;
        }

        var lang = isDe ? "de" : "en";
        detail.AvailableSkillPoints = Math.Max(0, detail.Level * 4 + 20);
        ApplyLocalSpecialtySelections(detail, isDe);
        detail.ResonancePve = _resonance.Evaluate(detail, "pve", lang);
        detail.ResonancePvp = _resonance.Evaluate(detail, "pvp", lang);
    }

    public void ApplyLocalSpecialtySelections(CharacterDetailDto detail, bool isDe)
    {
        if (detail is null || detail.Skills is null || detail.Skills.Count == 0)
            return;

        var saved = _store.GetCharacterSpecialties(detail.Region, detail.ServerId, detail.Id);
        var skillMap = saved.Skills ?? new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

        Dictionary<int, List<int>>? observedMap = null;
        Dictionary<int, string>? observedSources = null;
        if (ObservedSpecialtiesProvider is not null && !string.IsNullOrWhiteSpace(detail.Name))
        {
            try
            {
                observedMap = ObservedSpecialtiesProvider(detail.Name, detail.ClassName);
            }
            catch
            {
                observedMap = null;
            }
        }
        if (ObservedSpecialtySourcesProvider is not null && !string.IsNullOrWhiteSpace(detail.Name))
        {
            try
            {
                observedSources = ObservedSpecialtySourcesProvider(detail.Name, detail.ClassName);
            }
            catch
            {
                observedSources = null;
            }
        }

        foreach (var sk in detail.Skills)
        {
            if (sk is null || sk.Specialties is null || sk.Specialties.Count == 0)
                continue;
            if (string.Equals(sk.Category, "Passive", StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(sk.Category, "Dp", StringComparison.OrdinalIgnoreCase) ||
                sk.Category.Contains("stigma", StringComparison.OrdinalIgnoreCase))
                continue;

            // Priority 1: Live PlayNC data always wins if PlayNC ever begins exposing selected specialties
            if (string.Equals(sk.SpecialtySource, "plaync", StringComparison.OrdinalIgnoreCase))
                continue;

            var maxPicks = ComputeActiveUnlockedSpecialtySlots(sk.SkillLevel);
            int normalizedSkillCode = sk.Id >= 100_000_000 ? sk.Id / 100 : sk.Id;
            int baseSkillId = normalizedSkillCode > 0 ? (normalizedSkillCode / 10_000) * 10_000 : 0;

            // Priority 2: Real In-Game DB Observed (observed-live from Npcap/Combat History, or kisk-api killmails)
            List<int>? obsPicked = null;
            string? obsSource = null;
            if (observedMap is { Count: > 0 } && sk.Id > 0)
            {
                int matchedKey = 0;
                if (observedMap.TryGetValue(sk.Id, out obsPicked))
                {
                    matchedKey = sk.Id;
                }
                else if (baseSkillId > 0 && observedMap.TryGetValue(baseSkillId, out obsPicked))
                {
                    matchedKey = baseSkillId;
                }
                else if (normalizedSkillCode > 0 && normalizedSkillCode != sk.Id && observedMap.TryGetValue(normalizedSkillCode, out obsPicked))
                {
                    matchedKey = normalizedSkillCode;
                }

                if (matchedKey > 0 && observedSources is not null)
                {
                    if (!observedSources.TryGetValue(matchedKey, out obsSource) && baseSkillId > 0)
                        observedSources.TryGetValue(baseSkillId, out obsSource);
                }
            }

            if (obsPicked is { Count: > 0 })
            {
                var effectiveCap = Math.Clamp(Math.Max(maxPicks, Math.Min(3, obsPicked.Count)), 1, 3);
                var observedSet = new HashSet<int>();
                foreach (var slotIdx in obsPicked)
                {
                    if (observedSet.Count >= effectiveCap) break;
                    var slot = sk.Specialties.FirstOrDefault(s => s.SlotIndex == slotIdx);
                    if (slot is not null)
                    {
                        slot.Unlocked = true;
                        observedSet.Add(slotIdx);
                    }
                }

                if (observedSet.Count > 0)
                {
                    foreach (var sp in sk.Specialties)
                        sp.Selected = observedSet.Contains(sp.SlotIndex);

                    sk.UnlockedSpecialtySlots = Math.Max(sk.UnlockedSpecialtySlots, observedSet.Count);
                    bool isKiskApi = string.Equals(obsSource, "kisk-api", StringComparison.OrdinalIgnoreCase);
                    sk.SpecialtySource = isKiskApi ? "kisk-api" : "observed-live";
                    sk.SpecialtyNote = isKiskApi
                        ? (isDe
                            ? $"Echte In-Game-Spezialisierungen aus kisk.app Killmails erkannt ({observedSet.Count}/{Math.Max(maxPicks, observedSet.Count)} aktiv)."
                            : $"Real in-game skill specialties detected via kisk.app killmails ({observedSet.Count}/{Math.Max(maxPicks, observedSet.Count)} active).")
                        : (isDe
                            ? $"Echte In-Game-Spezialisierungen aus Npcap / Kampf-Datenbank erkannt ({observedSet.Count}/{Math.Max(maxPicks, observedSet.Count)} aktiv)."
                            : $"Real in-game skill specialties observed from Npcap / Combat DB ({observedSet.Count}/{Math.Max(maxPicks, observedSet.Count)} active).");
                    continue;
                }
            }

            // Priority 3: Local saved (optional legacy fallback when no observed In-Game DB entry exists yet)
            List<int>? picked = null;
            if (sk.Id > 0)
                skillMap.TryGetValue(sk.Id.ToString(), out picked);
            if (picked is null && baseSkillId > 0 && baseSkillId != sk.Id)
                skillMap.TryGetValue(baseSkillId.ToString(), out picked);
            if (picked is null && !string.IsNullOrWhiteSpace(sk.Name))
                skillMap.TryGetValue(sk.Name.Trim(), out picked);

            var validSet = new HashSet<int>();
            if (picked is { Count: > 0 } && maxPicks > 0)
            {
                foreach (var slotIdx in picked)
                {
                    if (validSet.Count >= maxPicks) break;
                    var slot = sk.Specialties.FirstOrDefault(s => s.SlotIndex == slotIdx);
                    if (slot is not null && slot.Unlocked)
                        validSet.Add(slotIdx);
                }
            }

            if (validSet.Count > 0)
            {
                foreach (var sp in sk.Specialties)
                    sp.Selected = validSet.Contains(sp.SlotIndex);

                sk.SpecialtySource = "local-saved";
                sk.SpecialtyNote = isDe
                    ? $"Lokal gespeicherte Specialty-Auswahl ({validSet.Count}/{maxPicks} aktiv) — wird automatisch durch echte In-Game-Daten aktualisiert, sobald im Kampf beobachtet."
                    : $"Locally saved specialty selection ({validSet.Count}/{maxPicks} active) — automatically upgraded once real in-game combat data is observed.";
                continue;
            }

            // Priority 4: Unlock milestones (frontend can overlay observed Class Meta pick-rates from /api/specialties/meta)
            foreach (var sp in sk.Specialties)
                sp.Selected = false;

            sk.SpecialtySource = "unlock-milestones";
            sk.SpecialtyNote = isDe
                ? "PlayNC liefert nur Skill-Stufen (Lv.8=1 Slot, Lv.12=2, Lv.16=5. Option, Lv.20=3 Slots) — echte In-Game-Picks erscheinen automatisch über Npcap, Kampf-DB oder kisk.app."
                : "PlayNC only exposes skill levels (Lv.8=1 slot, Lv.12=2, Lv.16=5th option, Lv.20=3 slots) — real in-game picks populate automatically via Npcap, Combat DB, or kisk.app.";
        }
    }

    public void RefreshCachedCharacterSpecialties(string? region, int serverId, string? characterId)
    {
        var cid = SafeUnescape(characterId ?? "");
        if (string.IsNullOrWhiteSpace(cid)) return;

        foreach (var kv in _characterCache)
        {
            var data = kv.Value.Data;
            if (data is null) continue;
            if (!string.Equals(SafeUnescape(data.Id), cid, StringComparison.OrdinalIgnoreCase)) continue;
            if (serverId > 0 && data.ServerId != serverId) continue;

            var isDe = kv.Key.Contains(":de-DE:", StringComparison.OrdinalIgnoreCase);
            ApplyLocalSpecialtySelections(data, isDe);
        }
    }

    private CharacterDetailDto WithResonance(CharacterDetailDto demo, bool isDe)
    {
        var lang = isDe ? "de" : "en";
        demo.AvailableSkillPoints = Math.Max(0, demo.Level * 4 + 20);
        if (demo.ItemLevel <= 0)
            demo.ItemLevel = demo.Equipment.Sum(e => e.ItemLevel);
        demo.ResonancePve = _resonance.Evaluate(demo, "pve", lang);
        demo.ResonancePvp = _resonance.Evaluate(demo, "pvp", lang);
        return demo;
    }

    // ==================== REAL DAEVANION 225-NODE BOARD DETAIL ====================

    public async Task<DaevanionBoardDetailDto> GetDaevanionBoardAsync(
        string id,
        string? region,
        int? serverId,
        int boardId,
        CancellationToken ct,
        string? lang = null)
    {
        var boardName = ResolveDaevanionBoardName(boardId);
        if (string.IsNullOrWhiteSpace(id) || id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
        {
            return new DaevanionBoardDetailDto
            {
                BoardId = boardId,
                BoardName = boardName
            };
        }

        var settings = _store.GetSettings();
        var route = ResolveRoute(region, lang, serverId);
        var cdnBase = string.IsNullOrWhiteSpace(settings.ArmoryEndpoints?.CdnBaseUrl)
            ? DefaultCdnHost
            : settings.ArmoryEndpoints.CdnBaseUrl.TrimEnd('/');

        var unescapedId = SafeUnescape(id);
        var cacheKey = $"{route.Region}:{route.LangParam}:{serverId ?? 0}:{unescapedId}:{boardId}";
        if (_daevanionCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Data;

        try
        {
            SignalForegroundArmoryBusy(8_000);
            var encCid = Uri.EscapeDataString(unescapedId);
            var q = new List<string>
            {
                $"lang={Uri.EscapeDataString(route.LangParam)}",
                $"characterId={encCid}"
            };
            if (serverId is > 0)
                q.Add($"serverId={serverId.Value}");
            if (route.IncludeRegionParam)
                q.Add($"region={Uri.EscapeDataString(route.Region)}");
            q.Add($"boardId={boardId}");

            var url = $"{route.DaevanionDetailBaseUrl}?{string.Join('&', q)}";
            using var resp = await GetWithRateLimitRetryAsync(url, ct, SearchRateLimitBackoffsMs);
            if (!resp.IsSuccessStatusCode)
            {
                return new DaevanionBoardDetailDto
                {
                    BoardId = boardId,
                    BoardName = boardName
                };
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var parsed = ParseDaevanionDetail(json, boardId, boardName, cdnBase);
            _daevanionCache[cacheKey] = (DateTime.UtcNow.AddMinutes(5), parsed);
            return parsed;
        }
        catch
        {
            return new DaevanionBoardDetailDto
            {
                BoardId = boardId,
                BoardName = boardName
            };
        }
    }

    private static DaevanionBoardDetailDto ParseDaevanionDetail(
        string json,
        int boardId,
        string boardName,
        string cdnBase)
    {
        var dto = new DaevanionBoardDetailDto
        {
            BoardId = boardId,
            BoardName = boardName
        };

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("data", out var dataEl) &&
                dataEl.ValueKind == JsonValueKind.Object)
            {
                root = dataEl;
            }
            if (root.ValueKind != JsonValueKind.Object)
                return dto;

            if (root.TryGetProperty("nodeList", out var nodesEl) && nodesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var n in nodesEl.EnumerateArray())
                {
                    if (n.ValueKind != JsonValueKind.Object) continue;

                    var rawGrade = GetStr(n, "grade") ?? "None";
                    var normalizedGrade = rawGrade.Equals("None", StringComparison.OrdinalIgnoreCase)
                        ? "None"
                        : NormalizeRarity(rawGrade);

                    var effects = new List<string>();
                    if (n.TryGetProperty("effectList", out var effArr) && effArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var e in effArr.EnumerateArray())
                        {
                            var desc = e.ValueKind == JsonValueKind.String
                                ? e.GetString()
                                : (e.ValueKind == JsonValueKind.Object ? GetStr(e, "desc", "description", "name") : null);
                            if (!string.IsNullOrWhiteSpace(desc))
                                effects.Add(desc);
                        }
                    }

                    dto.Nodes.Add(new DaevanionNodeDto
                    {
                        NodeId = GetInt(n, 0, "nodeId", "id"),
                        BoardId = GetInt(n, boardId, "boardId"),
                        Row = GetInt(n, 0, "row"),
                        Col = GetInt(n, 0, "col"),
                        Grade = normalizedGrade,
                        Type = GetStr(n, "type") ?? "None",
                        Name = GetStr(n, "name") ?? "",
                        IconUrl = NormalizeCdnUrl(GetStr(n, "icon", "iconUrl"), cdnBase),
                        Open = GetBool(n, "open"),
                        Effects = effects
                    });
                }
            }

            ExtractEffectDescList(root, "openStatEffectList", dto.OpenStatEffects);
            ExtractEffectDescList(root, "openSkillEffectList", dto.OpenSkillEffects);
        }
        catch
        {
            // Keep partial DTO on unexpected structure
        }

        return dto;
    }

    private static void ExtractEffectDescList(JsonElement root, string propName, List<string> target)
    {
        if (!root.TryGetProperty(propName, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return;

        foreach (var item in arr.EnumerateArray())
        {
            var desc = item.ValueKind == JsonValueKind.String
                ? item.GetString()
                : (item.ValueKind == JsonValueKind.Object ? GetStr(item, "desc", "description", "name") : null);
            if (!string.IsNullOrWhiteSpace(desc))
                target.Add(desc);
        }
    }

    private static string ResolveDaevanionBoardName(int boardId) => boardId switch
    {
        11 => "Nezekan",
        12 => "Zikel",
        13 => "Vaizel",
        14 => "Triniel",
        15 => "Ariel",
        16 => "Azphel",
        17 => "Marchutan",
        18 => "Kaisinel",
        19 => "Yustiel",
        20 => "Lumiel",
        21 => "Siel",
        22 => "Israphel",
        _ => $"Board #{boardId}"
    };

    // ==================== CHARACTER INFO & EQUIPMENT PARSERS ====================

    private static CharacterDetailDto? ParsePlayNcCharacterInfo(
        string json,
        string fallbackId,
        string region,
        int fallbackServerId,
        string cdnBase,
        bool isDe = false)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            JsonElement profile = root;
            if (root.TryGetProperty("profile", out var profEl) && profEl.ValueKind == JsonValueKind.Object)
                profile = profEl;
            else if (root.TryGetProperty("data", out var dataEl) && dataEl.ValueKind == JsonValueKind.Object)
            {
                root = dataEl;
                if (dataEl.TryGetProperty("profile", out var p2) && p2.ValueKind == JsonValueKind.Object)
                    profile = p2;
            }

            var name = GetStr(profile, "characterName", "name");
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var profileTitleId = GetInt(profile, 0, "titleId", "equipTitleId");
            var rawTitleGrade = GetStr(profile, "titleGrade", "titleRarity", "equipTitleGrade");
            var rawTitleName = GetStr(profile, "titleName", "title") ?? "";
            var cleanTitleName = HtmlTagRegex.Replace(rawTitleName, "").Trim();
            var level = GetInt(profile, 1, "characterLevel", "level");

            var detail = new CharacterDetailDto
            {
                Id = SafeUnescape(GetStr(profile, "characterId") ?? fallbackId),
                Name = HtmlTagRegex.Replace(name, "").Trim(),
                Server = NormalizeServerName(GetStr(profile, "serverName", "server")),
                ServerId = GetInt(profile, fallbackServerId, "serverId"),
                Region = NormalizeRegion(GetStr(profile, "region") ?? region),
                Faction = NormalizeFaction(GetStr(profile, "raceName", "race", "faction")),
                ClassName = NormalizeClassName(GetStr(profile, "className", "jobName") ?? ResolveFallbackClassByPcId(GetInt(profile, 0, "pcId", "classId"))),
                Level = level,
                CombatPower = GetInt(profile, 0, "combatPower", "power"),
                ItemLevel = GetInt(profile, 0, "itemLevel"),
                // On PlayNC, profile.regionName holds the Legion name
                Legion = GetStr(profile, "regionName", "guildName", "legionName", "legion") ?? "",
                ServerRank = GetInt(profile, 0, "rank", "serverRank"),
                ProfileImageUrl = NormalizeProfileImageUrl(GetStr(profile, "profileImage", "profileImageUrl")),
                Title = cleanTitleName,
                TitleGrade = string.IsNullOrWhiteSpace(rawTitleGrade) ? "" : NormalizeRarity(rawTitleGrade),
                AbyssRankTitle = NormalizeAbyssRankTitle(GetStr(profile, "abyssRankName", "abyssGradeName", "gradeName"), GetInt(profile, 0, "abyssGradeId", "gradeId")),
                AbyssRankPoints = GetInt(profile, 0, "abyssPoint", "abyssPoints"),
                AvailableSkillPoints = Math.Max(0, level * 4 + 20),
                LastUpdatedUtc = DateTime.UtcNow.ToString("O")
            };

            // Parse PlayNC ranking.rankingList / root.rankingList / root.abyss for authoritative Abyss Rank, Points & Position
            ExtractAbyssRankFromPlayNcInfo(root, profile, detail);

            // Parse title section (ownedCount, totalCount, titleList + Attack/Defense/Etc category summaries)
            if (root.TryGetProperty("title", out var titleObj) && titleObj.ValueKind == JsonValueKind.Object)
            {
                detail.TitlesOwnedCount = GetInt(titleObj, 0, "ownedCount");
                detail.TitlesTotalCount = GetInt(titleObj, 0, "totalCount");

                // Check for equipped title metadata object when profile.titleGrade / titleName was omitted
                foreach (var eqProp in new[] { "equippedTitle", "equipTitle", "currentTitle" })
                {
                    if (titleObj.TryGetProperty(eqProp, out var eqObj) && eqObj.ValueKind == JsonValueKind.Object)
                    {
                        if (profileTitleId <= 0)
                            profileTitleId = GetInt(eqObj, 0, "id", "titleId");
                        if (string.IsNullOrWhiteSpace(detail.Title))
                        {
                            var eqName = GetStr(eqObj, "name", "titleName");
                            if (!string.IsNullOrWhiteSpace(eqName))
                                detail.Title = HtmlTagRegex.Replace(eqName, "").Trim();
                        }
                        if (string.IsNullOrWhiteSpace(detail.TitleGrade))
                        {
                            var eqGrade = GetStr(eqObj, "grade", "titleGrade", "rarity");
                            if (!string.IsNullOrWhiteSpace(eqGrade))
                                detail.TitleGrade = NormalizeRarity(eqGrade);
                        }
                        break;
                    }
                }

                var seenCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                JsonElement titleArr = default;
                foreach (var arrProp in new[] { "titleList", "equipTitleList", "list" })
                {
                    if (titleObj.TryGetProperty(arrProp, out var candArr) && candArr.ValueKind == JsonValueKind.Array)
                    {
                        titleArr = candArr;
                        break;
                    }
                }

                if (titleArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var t in titleArr.EnumerateArray())
                    {
                        if (t.ValueKind != JsonValueKind.Object) continue;
                        var tId = GetInt(t, 0, "id", "titleId");
                        var rawTName = GetStr(t, "name", "titleName");
                        var tName = string.IsNullOrWhiteSpace(rawTName) ? null : HtmlTagRegex.Replace(rawTName, "").Trim();
                        var equipCategory = GetStr(t, "equipCategory", "category") ?? "";
                        var catOwned = GetInt(t, 0, "ownedCount");
                        var catTotal = GetInt(t, 0, "totalCount");
                        var catPct = GetInt(t, 0, "ownedPercent");

                        if (!string.IsNullOrWhiteSpace(equipCategory) &&
                            (catTotal > 0 || catOwned > 0) &&
                            seenCategories.Add(equipCategory))
                        {
                            if (catPct <= 0 && catTotal > 0)
                                catPct = (int)Math.Round(catOwned * 100.0 / catTotal);

                            detail.TitleCategories.Add(new TitleCategorySummaryDto
                            {
                                Category = equipCategory,
                                OwnedCount = catOwned,
                                TotalCount = catTotal,
                                OwnedPercent = catPct
                            });
                        }

                        if (string.IsNullOrWhiteSpace(tName)) continue;

                        var equipStats = new List<string>();
                        if (t.TryGetProperty("equipStatList", out var esArr) && esArr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var es in esArr.EnumerateArray())
                            {
                                var desc = es.ValueKind == JsonValueKind.String
                                    ? es.GetString()
                                    : (es.ValueKind == JsonValueKind.Object ? GetStr(es, "desc", "description", "name") : null);
                                if (!string.IsNullOrWhiteSpace(desc))
                                    equipStats.Add(desc);
                            }
                        }

                        var rawEntryGrade = GetStr(t, "grade", "titleGrade", "rarity");
                        var normalizedEntryGrade = string.IsNullOrWhiteSpace(rawEntryGrade)
                            ? "Unique"
                            : NormalizeRarity(rawEntryGrade);

                        detail.Titles.Add(new CharacterTitleDto
                        {
                            Id = tId,
                            Name = tName,
                            EquipCategory = equipCategory,
                            Grade = normalizedEntryGrade,
                            OwnedPercent = catPct,
                            EquipStats = equipStats
                        });
                    }
                }

                // Backfill equipped Title / TitleGrade from titleList by titleId or exact name match if PlayNC omitted profile.titleGrade
                if (detail.Titles.Count > 0 &&
                    (string.IsNullOrWhiteSpace(detail.TitleGrade) || string.IsNullOrWhiteSpace(detail.Title)))
                {
                    CharacterTitleDto? matchedTitle = null;
                    if (profileTitleId > 0)
                        matchedTitle = detail.Titles.FirstOrDefault(ti => ti.Id == profileTitleId);
                    if (matchedTitle is null && !string.IsNullOrWhiteSpace(detail.Title))
                        matchedTitle = detail.Titles.FirstOrDefault(ti => string.Equals(ti.Name, detail.Title, StringComparison.OrdinalIgnoreCase));

                    if (matchedTitle is not null)
                    {
                        if (string.IsNullOrWhiteSpace(detail.Title))
                            detail.Title = matchedTitle.Name;
                        if (string.IsNullOrWhiteSpace(detail.TitleGrade) && !string.IsNullOrWhiteSpace(matchedTitle.Grade))
                            detail.TitleGrade = matchedTitle.Grade;
                    }
                }

                if (detail.TitlesTotalCount > 0)
                {
                    detail.TitleSyncNote = isDe
                        ? $"PlayNC Web-API meldet Basis-Kodex-Titel ({detail.TitlesOwnedCount}/{detail.TitlesTotalCount}). Saisonale & Event-Titel (z.B. Transcendence Season) erscheinen nur im Spiel."
                        : $"PlayNC's web API reports base codex titles ({detail.TitlesOwnedCount}/{detail.TitlesTotalCount}). Seasonal and event titles (e.g. Transcendence Season) appear only in-game.";
                }
            }

            // Parse stat.statList
            if (root.TryGetProperty("stat", out var statObj) &&
                statObj.ValueKind == JsonValueKind.Object &&
                statObj.TryGetProperty("statList", out var statList) &&
                statList.ValueKind == JsonValueKind.Array)
            {
                foreach (var st in statList.EnumerateArray())
                {
                    if (st.ValueKind != JsonValueKind.Object) continue;
                    var statName = GetStr(st, "name") ?? "";
                    var statType = GetStr(st, "type") ?? "";
                    var statVal = GetInt(st, 0, "value");
                    var subStats = new List<string>();

                    if (statType.Equals("ItemLevel", StringComparison.OrdinalIgnoreCase))
                    {
                        if (statVal > 0)
                            detail.ItemLevel = statVal;
                        statName = "Item Level";
                    }

                    if (st.TryGetProperty("statSecondList", out var secArr) && secArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var sec in secArr.EnumerateArray())
                        {
                            if (sec.ValueKind == JsonValueKind.String)
                            {
                                var s = sec.GetString();
                                if (!string.IsNullOrWhiteSpace(s)) subStats.Add(s);
                            }
                            else if (sec.ValueKind == JsonValueKind.Object)
                            {
                                var sn = GetStr(sec, "name");
                                var sv = GetStr(sec, "value");
                                if (!string.IsNullOrWhiteSpace(sn))
                                    subStats.Add(string.IsNullOrWhiteSpace(sv) ? sn : $"{sn}: {sv}");
                            }
                        }
                    }

                    detail.Stats.Add(new CharacterStatDto
                    {
                        Name = statName,
                        Type = statType,
                        Value = statVal,
                        SubStats = subStats
                    });

                    var key = (statType + " " + statName).ToLowerInvariant();
                    if (detail.AttackPower == 0 && (key.Contains("attack") || key.Contains("angriff") || key.Contains("power") || statType.Equals("STR", StringComparison.OrdinalIgnoreCase)))
                        detail.AttackPower = statVal;
                    else if (detail.CritRate == 0 && (key.Contains("crit") || key.Contains("krit")))
                        detail.CritRate = statVal;
                    else if (detail.Accuracy == 0 && (key.Contains("accuracy") || key.Contains("präzision") || key.Contains("genau") || statType.Equals("AGI", StringComparison.OrdinalIgnoreCase)))
                        detail.Accuracy = statVal;
                    else if (detail.MaxHp == 0 && (key.Contains("hp") || key.Contains("lebens") || statType.Equals("CON", StringComparison.OrdinalIgnoreCase)))
                        detail.MaxHp = statVal;
                    else if (detail.MagicResist == 0 && (key.Contains("resist") || key.Contains("widerstand") || statType.Equals("WIS", StringComparison.OrdinalIgnoreCase)))
                        detail.MagicResist = statVal;
                }
            }

            // Parse daevanion.boardList
            if (root.TryGetProperty("daevanion", out var daevObj) &&
                daevObj.ValueKind == JsonValueKind.Object &&
                daevObj.TryGetProperty("boardList", out var boardList) &&
                boardList.ValueKind == JsonValueKind.Array)
            {
                foreach (var b in boardList.EnumerateArray())
                {
                    if (b.ValueKind != JsonValueKind.Object) continue;
                    var board = new DaevanionBoardSummaryDto
                    {
                        Id = GetInt(b, 0, "id"),
                        Name = GetStr(b, "name") ?? "Daevanion",
                        OpenNodeCount = GetInt(b, 0, "openNodeCount"),
                        TotalNodeCount = GetInt(b, 0, "totalNodeCount"),
                        OpenPercent = GetInt(b, 0, "openPercent"),
                        IconUrl = NormalizeCdnUrl(GetStr(b, "icon", "iconUrl"), cdnBase)
                    };
                    detail.DaevanionBoards.Add(board);
                    detail.DaevanionNodes.Add($"{board.Name} ({board.OpenNodeCount}/{board.TotalNodeCount} · {board.OpenPercent}%)");
                }
            }

            return detail;
        }
        catch
        {
            return null;
        }
    }

    private static void ExtractAbyssRankFromPlayNcInfo(JsonElement root, JsonElement profile, CharacterDetailDto detail)
    {
        // 1. Check root.ranking.rankingList or root.rankingList
        JsonElement rankingArr = default;
        if (root.TryGetProperty("ranking", out var rankObj) && rankObj.ValueKind == JsonValueKind.Object)
        {
            if (rankObj.TryGetProperty("rankingList", out var rl) && rl.ValueKind == JsonValueKind.Array)
                rankingArr = rl;
            else if (rankObj.TryGetProperty("list", out var l2) && l2.ValueKind == JsonValueKind.Array)
                rankingArr = l2;
        }
        else if (root.TryGetProperty("rankingList", out var directRl) && directRl.ValueKind == JsonValueKind.Array)
        {
            rankingArr = directRl;
        }

        if (rankingArr.ValueKind == JsonValueKind.Array)
        {
            JsonElement? bestAbyssEntry = null;
            int bestScore = -1;

            foreach (var entry in rankingArr.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object) continue;
                var contentsType = GetInt(entry, 0, "rankingContentsType", "contentsType");
                var contentsName = (GetStr(entry, "rankingContentsName", "contentsName", "name") ?? "").Trim();
                var rawGradeName = (GetStr(entry, "gradeName", "abyssRankName", "rankName", "tierName") ?? "").Trim();
                var gradeId = GetInt(entry, 0, "gradeId", "grade", "abyssGradeId");
                var point = GetInt(entry, 0, "point", "points", "abyssPoint", "abyssPoints", "score");
                var rank = GetInt(entry, 0, "rank", "ranking", "rankPosition");

                bool isAbyssContent = contentsType == 1 ||
                                      contentsName.Contains("abyss", StringComparison.OrdinalIgnoreCase) ||
                                      contentsName.Contains("abgrund", StringComparison.OrdinalIgnoreCase) ||
                                      contentsName.Contains("어비스", StringComparison.OrdinalIgnoreCase);

                var normalizedTitle = NormalizeAbyssRankTitle(rawGradeName, isAbyssContent ? gradeId : 0);
                int score = 0;
                if (isAbyssContent) score += 100;
                if (!string.IsNullOrWhiteSpace(normalizedTitle)) score += 20;
                if (point > 0) score += 10;
                if (rank > 0) score += 5;

                if (score > bestScore && (isAbyssContent || !string.IsNullOrWhiteSpace(normalizedTitle)))
                {
                    bestScore = score;
                    bestAbyssEntry = entry;
                }
                else if (rank > 0 && detail.ServerRank <= 0)
                {
                    detail.ServerRank = rank;
                }
            }

            if (bestAbyssEntry is { ValueKind: JsonValueKind.Object } abyssEl)
            {
                var rawGrade = GetStr(abyssEl, "gradeName", "abyssRankName", "rankName", "tierName");
                var gradeId = GetInt(abyssEl, 0, "gradeId", "grade", "abyssGradeId");
                var normalized = NormalizeAbyssRankTitle(rawGrade, gradeId);
                if (!string.IsNullOrWhiteSpace(normalized))
                    detail.AbyssRankTitle = normalized;

                var pts = GetInt(abyssEl, 0, "point", "points", "abyssPoint", "abyssPoints");
                if (pts > 0)
                    detail.AbyssRankPoints = pts;

                var pos = GetInt(abyssEl, 0, "rank", "ranking", "rankPosition");
                if (pos > 0)
                    detail.ServerRank = pos;
            }
        }

        // 2. Check root.abyss / root.abyssRank nested object if present
        foreach (var prop in new[] { "abyss", "abyssRank", "abyssInfo" })
        {
            if (root.TryGetProperty(prop, out var aObj) && aObj.ValueKind == JsonValueKind.Object)
            {
                if (string.IsNullOrWhiteSpace(detail.AbyssRankTitle))
                {
                    var rawGrade = GetStr(aObj, "gradeName", "abyssRankName", "rankName", "name");
                    var gradeId = GetInt(aObj, 0, "gradeId", "grade", "tier");
                    var normalized = NormalizeAbyssRankTitle(rawGrade, gradeId);
                    if (!string.IsNullOrWhiteSpace(normalized))
                        detail.AbyssRankTitle = normalized;
                }
                if (detail.AbyssRankPoints <= 0)
                {
                    var pts = GetInt(aObj, 0, "point", "points", "abyssPoint", "abyssPoints");
                    if (pts > 0) detail.AbyssRankPoints = pts;
                }
                if (detail.ServerRank <= 0)
                {
                    var pos = GetInt(aObj, 0, "rank", "ranking", "rankPosition");
                    if (pos > 0) detail.ServerRank = pos;
                }
            }
        }

        // 3. Final fallback check on profile-level rank/grade fields (never fabricates if absent)
        if (string.IsNullOrWhiteSpace(detail.AbyssRankTitle))
        {
            var profGrade = GetStr(profile, "abyssRankName", "abyssGradeName", "gradeName");
            var profGradeId = GetInt(profile, 0, "abyssGradeId", "gradeId");
            var normalized = NormalizeAbyssRankTitle(profGrade, profGradeId);
            if (!string.IsNullOrWhiteSpace(normalized))
                detail.AbyssRankTitle = normalized;
        }
    }

    public static string NormalizeAbyssRankTitle(string? rawTitle, int gradeId = 0)
    {
        var raw = (rawTitle ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var clean = HtmlTagRegex.Replace(raw, "").Trim();
            var lower = clean.ToLowerInvariant();

            // Canonical Aion 2 Abyss Rank Ladder (EN / DE / KR)
            if (lower.Contains("governor") || lower.Contains("statthalter") || lower.Contains("총사령관"))
                return "Governor";
            if (lower.Contains("marshal") || lower.Contains("marschall"))
                return "Marshal";
            if (lower.Contains("commander") || lower.Contains("kommandant") || lower.Contains("사령관"))
                return "Commander";
            if (lower.Contains("great general") || lower.Contains("großgeneral") || lower.Contains("grossgeneral") || lower.Contains("대장군"))
                return "Great General";
            if (lower.Contains("general") || lower.Contains("장군"))
                return "General";

            var starMatch = Regex.Match(clean, @"(?:([1-5])\s*[-\s]?(?:star|stern|성)|\b([1-5])\s*★)", RegexOptions.IgnoreCase);
            if (starMatch.Success)
            {
                var stars = starMatch.Groups[1].Success ? starMatch.Groups[1].Value : starMatch.Groups[2].Value;
                return $"{stars}-Star Officer";
            }

            if (lower.Contains("officer") || lower.Contains("offizier") || lower.Contains("장교"))
            {
                var digit = Regex.Match(clean, @"[1-5]");
                if (digit.Success)
                    return $"{digit.Value}-Star Officer";
            }

            if (lower.Contains("soldier") || lower.Contains("soldat") || lower.Contains("병"))
            {
                var rankDigit = Regex.Match(clean, @"[1-9]");
                if (rankDigit.Success)
                    return $"Soldier, Rank {rankDigit.Value}";
            }

            return clean;
        }

        return gradeId switch
        {
            1 => "Soldier, Rank 9",
            2 => "Soldier, Rank 8",
            3 => "Soldier, Rank 7",
            4 => "Soldier, Rank 6",
            5 => "Soldier, Rank 5",
            6 => "Soldier, Rank 4",
            7 => "Soldier, Rank 3",
            8 => "Soldier, Rank 2",
            9 => "Soldier, Rank 1",
            10 => "1-Star Officer",
            11 => "2-Star Officer",
            12 => "3-Star Officer",
            13 => "4-Star Officer",
            14 => "5-Star Officer",
            15 => "General",
            16 => "Great General",
            17 => "Commander",
            18 => "Governor",
            _ => ""
        };
    }

    public static int ResolveAbyssRankTier(string? rankTitle, int gradeId = 0)
    {
        if (gradeId is >= 1 and <= 18)
            return gradeId;

        var norm = NormalizeAbyssRankTitle(rankTitle, 0);
        if (string.IsNullOrWhiteSpace(norm))
            return 0;

        return norm switch
        {
            "Soldier, Rank 9" => 1,
            "Soldier, Rank 8" => 2,
            "Soldier, Rank 7" => 3,
            "Soldier, Rank 6" => 4,
            "Soldier, Rank 5" => 5,
            "Soldier, Rank 4" => 6,
            "Soldier, Rank 3" => 7,
            "Soldier, Rank 2" => 8,
            "Soldier, Rank 1" => 9,
            "1-Star Officer" => 10,
            "2-Star Officer" => 11,
            "3-Star Officer" => 12,
            "4-Star Officer" => 13,
            "5-Star Officer" => 14,
            "General" => 15,
            "Great General" => 16,
            "Commander" => 17,
            "Governor" or "Marshal" => 18,
            _ => 0
        };
    }

    public static AbyssRankSummaryDto ResolveAbyssRankSummary(CharacterDetailDto? detail)
    {
        if (detail is null)
            return new AbyssRankSummaryDto();

        var title = NormalizeAbyssRankTitle(detail.AbyssRankTitle, 0);
        var tier = ResolveAbyssRankTier(title, 0);
        return new AbyssRankSummaryDto
        {
            RankName = title,
            Tier = tier,
            GradeId = tier,
            Points = detail.AbyssRankPoints,
            RankPosition = detail.ServerRank
        };
    }

    private static void ApplyPlayNcEquipmentAndSkills(CharacterDetailDto detail, string json, string cdnBase, bool isDe = false)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("data", out var inner) &&
                inner.ValueKind == JsonValueKind.Object)
            {
                root = inner;
            }

            if (root.ValueKind != JsonValueKind.Object)
                return;

            // Parse equipment.equipmentList — split Gear vs Arcanas (slotPos 41..46) — plus equipment.skinList!
            if (root.TryGetProperty("equipment", out var eqObj) && eqObj.ValueKind == JsonValueKind.Object)
            {
                if (eqObj.TryGetProperty("equipmentList", out var eqList) && eqList.ValueKind == JsonValueKind.Array)
                {
                    detail.Equipment.Clear();
                    detail.Arcanas.Clear();

                    foreach (var item in eqList.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object) continue;
                        var itemName = GetStr(item, "name", "itemName");
                        if (string.IsNullOrWhiteSpace(itemName)) continue;

                        var slotPos = GetInt(item, 0, "slotPos");
                        var itemId = GetInt(item, 0, "id", "itemId");
                        var rawSlotName = GetStr(item, "slotPosName", "slotName", "slot") ?? "Gear";
                        var enchant = GetInt(item, 0, "enchantLevel", "enchant");
                        var exceed = GetInt(item, 0, "exceedLevel", "amplifyLevel");

                        bool isArcana = (slotPos >= 41 && slotPos <= 46) ||
                                        rawSlotName.StartsWith("Arcana", StringComparison.OrdinalIgnoreCase);

                        var slotDto = new EquipmentSlotDto
                        {
                            Slot = isArcana ? ResolveArcanaSlotName(slotPos, rawSlotName) : rawSlotName,
                            SlotPos = slotPos,
                            ItemId = itemId,
                            ItemName = itemName,
                            Rarity = NormalizeRarity(GetStr(item, "grade", "rarity")),
                            EnchantLevel = enchant,
                            ExceedLevel = exceed,
                            ItemLevel = GetInt(item, 0, "itemLevel", "level"),
                            IconUrl = NormalizeCdnUrl(GetStr(item, "icon", "iconUrl"), cdnBase),
                            SubSkills = ParseSubSkillsFromItemElement(item, cdnBase)
                        };

                        if (isArcana)
                            detail.Arcanas.Add(slotDto);
                        else
                            detail.Equipment.Add(slotDto);
                    }

                    detail.Equipment = detail.Equipment.OrderBy(e => e.SlotPos).ToList();
                    detail.Arcanas = detail.Arcanas.OrderBy(a => a.SlotPos).ToList();
                }

                // Parse equipped skins from equipment.skinList (or fallback equipment.skins)
                detail.Skins.Clear();
                JsonElement skinListEl = default;
                if (eqObj.TryGetProperty("skinList", out var sl1) && sl1.ValueKind == JsonValueKind.Array)
                    skinListEl = sl1;
                else if (eqObj.TryGetProperty("skins", out var sl2) && sl2.ValueKind == JsonValueKind.Array)
                    skinListEl = sl2;

                if (skinListEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var skin in skinListEl.EnumerateArray())
                    {
                        if (skin.ValueKind != JsonValueKind.Object) continue;
                        var skinName = GetStr(skin, "name", "itemName");
                        if (string.IsNullOrWhiteSpace(skinName)) continue;

                        var slotPos = GetInt(skin, 0, "slotPos");
                        var rawSlotName = GetStr(skin, "slotPosName", "slotName", "slot") ?? "Skin";
                        var category = ClassifySkinCategory(slotPos, rawSlotName);

                        detail.Skins.Add(new EquippedSkinDto
                        {
                            SlotPos = slotPos,
                            SlotName = FormatSkinSlotName(rawSlotName),
                            ItemId = GetInt(skin, 0, "id", "itemId"),
                            Name = skinName.Trim(),
                            Rarity = NormalizeRarity(GetStr(skin, "grade", "rarity")),
                            IconUrl = NormalizeCdnUrl(GetStr(skin, "icon", "iconUrl"), cdnBase),
                            Category = category
                        });
                    }
                }
            }

            // Parse petwing (pet, ACTUALLY EQUIPPED wing, and cosmetic wingSkin)
            if (root.TryGetProperty("petwing", out var pwObj) && pwObj.ValueKind == JsonValueKind.Object)
            {
                var petWing = new CharacterPetWingDto();
                bool hasAny = false;

                if (pwObj.TryGetProperty("pet", out var petObj) && petObj.ValueKind == JsonValueKind.Object)
                {
                    var pName = GetStr(petObj, "name");
                    if (!string.IsNullOrWhiteSpace(pName))
                    {
                        petWing.PetName = pName;
                        petWing.PetLevel = GetInt(petObj, 1, "level");
                        petWing.PetIconUrl = NormalizeCdnUrl(GetStr(petObj, "icon", "iconUrl"), cdnBase);
                        hasAny = true;
                    }
                }

                // STRICT: populate PetWing.Wing* ONLY from the ACTUALLY EQUIPPED wing (petwing.wing), NEVER from wingSkin!
                if (pwObj.TryGetProperty("wing", out var wingObj) && wingObj.ValueKind == JsonValueKind.Object)
                {
                    var wName = GetStr(wingObj, "name");
                    if (!string.IsNullOrWhiteSpace(wName))
                    {
                        petWing.WingName = wName;
                        petWing.WingGrade = NormalizeRarity(GetStr(wingObj, "grade", "rarity"));
                        petWing.WingIconUrl = NormalizeCdnUrl(GetStr(wingObj, "icon", "iconUrl"), cdnBase);
                        hasAny = true;
                    }
                }

                // Fallback only to an actual equipped Wing item in equipmentList (still never cosmetic wingSkin!)
                if (string.IsNullOrWhiteSpace(petWing.WingName))
                {
                    var equippedWingItem = detail.Equipment.FirstOrDefault(e =>
                        !string.IsNullOrWhiteSpace(e.ItemName) &&
                        (e.Slot.Equals("Wing", StringComparison.OrdinalIgnoreCase) ||
                         e.Slot.Equals("Wings", StringComparison.OrdinalIgnoreCase)));
                    if (equippedWingItem is not null)
                    {
                        petWing.WingName = equippedWingItem.ItemName;
                        petWing.WingGrade = equippedWingItem.Rarity;
                        petWing.WingIconUrl = equippedWingItem.IconUrl;
                        hasAny = true;
                    }
                }

                // Include equipped cosmetic Wing Skin ONLY in detail.Skins (never in PetWing)
                if (pwObj.TryGetProperty("wingSkin", out var wingSkinEl) && wingSkinEl.ValueKind == JsonValueKind.Object)
                {
                    var wsName = GetStr(wingSkinEl, "name");
                    if (!string.IsNullOrWhiteSpace(wsName) &&
                        !detail.Skins.Any(s => string.Equals(s.Category, "Wing", StringComparison.OrdinalIgnoreCase)))
                    {
                        detail.Skins.Add(new EquippedSkinDto
                        {
                            SlotPos = 99,
                            SlotName = "Wings",
                            ItemId = GetInt(wingSkinEl, 0, "id", "itemId"),
                            Name = wsName.Trim(),
                            Rarity = NormalizeRarity(GetStr(wingSkinEl, "grade", "rarity")),
                            IconUrl = NormalizeCdnUrl(GetStr(wingSkinEl, "icon", "iconUrl"), cdnBase),
                            Category = "Wing"
                        });
                    }
                }

                if (hasAny)
                    detail.PetWing = petWing;
            }

            if (detail.Skins.Count > 1)
            {
                detail.Skins = detail.Skins
                    .OrderBy(s => GetSkinCategorySortOrder(s.Category))
                    .ThenBy(s => s.SlotPos)
                    .ToList();
            }

            // Parse skill.skillList — CRITICAL FIX: category == "Dp" are STIGMAS!
            if (root.TryGetProperty("skill", out var skObj) &&
                skObj.ValueKind == JsonValueKind.Object &&
                skObj.TryGetProperty("skillList", out var skList) &&
                skList.ValueKind == JsonValueKind.Array)
            {
                detail.Skills.Clear();
                detail.StigmaSkills.Clear();
                detail.Stigmas.Clear();

                foreach (var sk in skList.EnumerateArray())
                {
                    if (sk.ValueKind != JsonValueKind.Object) continue;
                    var skName = GetStr(sk, "name");
                    if (string.IsNullOrWhiteSpace(skName)) continue;

                    var category = GetStr(sk, "category") ?? "Active";
                    var rawEquip = GetBool(sk, "equip", "equipped");
                    var skillLevel = GetInt(sk, 0, "skillLevel", "level");
                    var iconUrl = NormalizeCdnUrl(GetStr(sk, "icon", "iconUrl"), cdnBase);
                    var skId = GetInt(sk, 0, "id");

                    if (category.Equals("Dp", StringComparison.OrdinalIgnoreCase) ||
                        category.Contains("stigma", StringComparison.OrdinalIgnoreCase))
                    {
                        bool isEquippedStigma = rawEquip && skillLevel > 0;
                        var stigmaDto = new CharacterSkillDto
                        {
                            Id = skId,
                            Name = skName,
                            Category = "Dp",
                            SkillLevel = skillLevel,
                            Equipped = isEquippedStigma,
                            IconUrl = iconUrl
                        };
                        EnrichSkillSpecialties(stigmaDto, sk, cdnBase, isDe);
                        detail.StigmaSkills.Add(stigmaDto);
                    }
                    else
                    {
                        var skillDto = new CharacterSkillDto
                        {
                            Id = skId,
                            Name = skName,
                            Category = category,
                            SkillLevel = skillLevel,
                            Equipped = rawEquip,
                            IconUrl = iconUrl
                        };
                        EnrichSkillSpecialties(skillDto, sk, cdnBase, isDe);
                        detail.Skills.Add(skillDto);
                    }
                }

                // Sort StigmaSkills: equipped (equip == 1 && skillLevel > 0) first!
                detail.StigmaSkills = detail.StigmaSkills
                    .OrderByDescending(s => s.Equipped)
                    .ThenByDescending(s => s.SkillLevel)
                    .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // Populate Stigmas string list ONLY with equipped Stigmas (equip == 1 && skillLevel > 0)
                foreach (var st in detail.StigmaSkills.Where(s => s.Equipped && s.SkillLevel > 0))
                {
                    detail.Stigmas.Add($"{st.Name} Lv.{st.SkillLevel}");
                }

                // Sort Active/Passive skills cleanly
                detail.Skills = detail.Skills
                    .OrderBy(s => s.Category.Equals("Active", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenByDescending(s => s.Equipped)
                    .ThenByDescending(s => s.SkillLevel)
                    .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }
        catch
        {
            // Keep character info even if equipment JSON differs
        }
    }

    private static List<ArcanaSkillBonusDto> ParseSubSkillsFromItemElement(JsonElement root, string cdnBase)
    {
        var result = new List<ArcanaSkillBonusDto>();
        if (root.ValueKind != JsonValueKind.Object)
            return result;

        var candidateProps = new[] { "subSkills", "subSkillList", "passiveSkills", "skillBonuses", "soulBindSkills" };
        foreach (var propName in candidateProps)
        {
            if (!root.TryGetProperty(propName, out var el))
                continue;

            if (el.ValueKind == JsonValueKind.Array)
            {
                foreach (var sk in el.EnumerateArray())
                {
                    var parsed = ParseSingleSubSkill(sk, cdnBase);
                    if (parsed is not null)
                        result.Add(parsed);
                }
            }
            else if (el.ValueKind == JsonValueKind.Object)
            {
                var parsed = ParseSingleSubSkill(el, cdnBase);
                if (parsed is not null)
                    result.Add(parsed);
            }

            if (result.Count > 0)
                break;
        }

        return result;
    }

    private static ArcanaSkillBonusDto? ParseSingleSubSkill(JsonElement sk, string cdnBase)
    {
        if (sk.ValueKind != JsonValueKind.Object)
            return null;

        var skName = GetStr(sk, "name", "skillName", "title");
        if (string.IsNullOrWhiteSpace(skName))
            return null;

        var bonusLv = GetInt(sk, 0, "level", "bonusLevel", "skillLevel", "addLevel");
        if (bonusLv <= 0)
        {
            var rawVal = GetStr(sk, "value", "levelText");
            if (!string.IsNullOrWhiteSpace(rawVal))
            {
                var digits = new string(rawVal.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out var parsedVal) && parsedVal > 0)
                    bonusLv = parsedVal;
            }
        }
        if (bonusLv <= 0)
            bonusLv = 1;

        return new ArcanaSkillBonusDto
        {
            SkillId = GetInt(sk, 0, "id", "skillId", "skillCode"),
            SkillName = skName.Trim(),
            BonusLevel = bonusLv,
            IconUrl = NormalizeCdnUrl(GetStr(sk, "icon", "iconUrl", "iconPath"), cdnBase),
            IsAdded = GetBool(sk, "added", "isAdded", "isSpecial")
        };
    }

    private static string ClassifySkinCategory(int slotPos, string rawSlotName)
    {
        var lower = (rawSlotName ?? "").Trim().ToLowerInvariant();
        if (lower.Contains("wing"))
            return "Wing";

        if (slotPos is >= 10 and <= 19 ||
            lower.Contains("sword") || lower.Contains("dagger") || lower.Contains("bow") ||
            lower.Contains("staff") || lower.Contains("mace") || lower.Contains("shield") ||
            lower.Contains("orb") || lower.Contains("book") || lower.Contains("tome") ||
            lower.Contains("gauntlet") || lower.Contains("fist") || lower.Contains("weapon") ||
            lower.Contains("hand") || lower.Contains("guard"))
        {
            return "Weapon";
        }

        if (slotPos is >= 1 and <= 7 ||
            lower is "helmet" or "helm" or "shoulder" or "torso" or "chest" or "pants" or "gloves" or "boots" or "cape" or "cloak")
        {
            return "Armor";
        }

        return "Cosmetic";
    }

    private static string FormatSkinSlotName(string rawSlotName) => (rawSlotName ?? "").Trim() switch
    {
        "" => "Skin",
        "MouthWear" => "Facewear",
        "EyeWear" => "Eyewear",
        "HeadWear" => "Headwear",
        "BackWear" => "Backwear",
        "Torso" => "Chest",
        "Cape" => "Cloak",
        var other => other
    };

    private static int GetSkinCategorySortOrder(string category) => category switch
    {
        "Weapon" => 0,
        "Armor" => 1,
        "Cosmetic" => 2,
        "Wing" => 3,
        _ => 4
    };

    private static readonly int[] StigmaUnlockLevels = { 5, 10, 15, 20 };
    private static readonly int[] ActiveUnlockLevels = { 8, 8, 8, 12, 16 };

    private static void EnrichSkillSpecialties(CharacterSkillDto dto, JsonElement rawSkillEl, string cdnBase, bool isDe)
    {
        var isPassive = string.Equals(dto.Category, "Passive", StringComparison.OrdinalIgnoreCase);
        var isStigma = string.Equals(dto.Category, "Dp", StringComparison.OrdinalIgnoreCase) ||
                       dto.Category.Contains("stigma", StringComparison.OrdinalIgnoreCase);

        // 1. Check if PlayNC ever includes live chosen specialties directly on the skill object
        var liveSpecialties = ParseLivePlayNcSpecialties(rawSkillEl, dto.SkillLevel, cdnBase, isDe, isStigma);
        if (liveSpecialties.Count > 0)
        {
            dto.Specialties = liveSpecialties;
            dto.SpecialtySource = "plaync";
            dto.UnlockedSpecialtySlots = isStigma
                ? liveSpecialties.Count(s => s.Unlocked)
                : ComputeActiveUnlockedSpecialtySlots(dto.SkillLevel);
            dto.SpecialtyNote = isDe
                ? "Live von der PlayNC Armory-API geladen."
                : "Loaded live from PlayNC Armory API.";
            return;
        }

        if (isPassive)
        {
            dto.UnlockedSpecialtySlots = 0;
            dto.SpecialtySource = "";
            dto.SpecialtyNote = "";
            return;
        }

        // 2. Look up verified Aion 2 skill specialties (exact ID or normalized base skill ID)
        (int UnlockLevel, string Description)[]? verifiedEntries = null;
        if (dto.Id > 0)
        {
            if (!VerifiedSkillSpecialties.TryGetValue(dto.Id, out verifiedEntries))
            {
                var baseSkillId = (dto.Id / 10000) * 10000;
                if (baseSkillId != dto.Id)
                    VerifiedSkillSpecialties.TryGetValue(baseSkillId, out verifiedEntries);
            }
        }

        if (isStigma)
        {
            // Aion 2 Stigmas ALWAYS have STRICTLY 4 specialty tiers (+5, +10, +15, +20)!
            dto.Specialties = new List<SkillSpecialtyDto>(4);
            for (int i = 0; i < StigmaUnlockLevels.Length; i++)
            {
                int slotIdx = i + 1;
                int reqLv = StigmaUnlockLevels[i];
                string desc;
                if (verifiedEntries is not null && i < verifiedEntries.Length && !string.IsNullOrWhiteSpace(verifiedEntries[i].Description))
                {
                    desc = verifiedEntries[i].Description;
                }
                else
                {
                    desc = isDe
                        ? $"Freigeschaltet ab Stigma-Lv. +{reqLv}"
                        : $"Unlocks at Stigma Lv. +{reqLv}";
                }

                dto.Specialties.Add(new SkillSpecialtyDto
                {
                    SlotIndex = slotIdx,
                    Id = dto.Id > 0 ? dto.Id + slotIdx : slotIdx,
                    Name = $"Stigma +{reqLv}",
                    Description = desc,
                    Selected = false,
                    Unlocked = dto.SkillLevel >= reqLv,
                    UnlockLevel = reqLv,
                    IconUrl = ""
                });
            }

            dto.UnlockedSpecialtySlots = dto.Specialties.Count(s => s.Unlocked);
            dto.SpecialtySource = "unlock-milestones";
            dto.SpecialtyNote = isDe
                ? "Aion 2 Stigmas besitzen 4 Spezialisierungs-Stufen (+5 / +10 / +15 / +20)."
                : "Aion 2 Stigmas have 4 specialty tiers (+5 / +10 / +15 / +20).";
            return;
        }

        // Active Skills ALWAYS have 5 specialty options (Lv.8 / 8 / 8 / 12 / 16)
        dto.Specialties = new List<SkillSpecialtyDto>(5);
        for (int i = 0; i < ActiveUnlockLevels.Length; i++)
        {
            int slotIdx = i + 1;
            int reqLv = verifiedEntries is not null && i < verifiedEntries.Length && verifiedEntries[i].UnlockLevel > 0
                ? verifiedEntries[i].UnlockLevel
                : ActiveUnlockLevels[i];
            string desc = verifiedEntries is not null && i < verifiedEntries.Length && !string.IsNullOrWhiteSpace(verifiedEntries[i].Description)
                ? verifiedEntries[i].Description
                : (isDe ? $"Freigeschaltet ab Skill-Lv. {reqLv}" : $"Unlocks at Skill Lv. {reqLv}");

            dto.Specialties.Add(new SkillSpecialtyDto
            {
                SlotIndex = slotIdx,
                Id = dto.Id > 0 ? dto.Id + slotIdx : slotIdx,
                Name = isDe ? $"Spezialisierung {slotIdx}" : $"Specialty {slotIdx}",
                Description = desc,
                Selected = false,
                Unlocked = dto.SkillLevel >= reqLv,
                UnlockLevel = reqLv,
                IconUrl = ""
            });
        }

        dto.UnlockedSpecialtySlots = ComputeActiveUnlockedSpecialtySlots(dto.SkillLevel);
        dto.SpecialtySource = "unlock-milestones";
        dto.SpecialtyNote = verifiedEntries is not null
            ? (isDe
                ? "PlayNCs öffentliche Armory-API liefert keine gewählten Spezialisierungen — angezeigt werden verifizierte Aion-2-Optionen & Freischalt-Meilensteine (Lv.8=1 Slot, Lv.12=2, Lv.16=5. Option, Lv.20=3 Slots)."
                : "PlayNC's public Armory API omits chosen skill specialties — showing verified Aion 2 specialty options & unlock milestones (Lv.8=1 slot, Lv.12=2, Lv.16=5th option, Lv.20=3 slots).")
            : (isDe
                ? "PlayNCs öffentliche Armory-API liefert keine gewählten Spezialisierungen — angezeigt werden offizielle Freischalt-Meilensteine (Lv.8=1 Slot, Lv.12=2, Lv.16=5. Option, Lv.20=3 Slots)."
                : "PlayNC's public Armory API omits chosen skill specialties — showing official unlock milestones (Lv.8=1 slot, Lv.12=2, Lv.16=5th option, Lv.20=3 slots).");
    }

    private static int ComputeActiveUnlockedSpecialtySlots(int skillLevel) => skillLevel switch
    {
        >= 20 => 3,
        >= 12 => 2,
        >= 8 => 1,
        _ => 0
    };

    private static List<SkillSpecialtyDto> ParseLivePlayNcSpecialties(
        JsonElement rawSkillEl,
        int skillLevel,
        string cdnBase,
        bool isDe,
        bool isStigma)
    {
        var result = new List<SkillSpecialtyDto>();
        if (rawSkillEl.ValueKind != JsonValueKind.Object)
            return result;

        var candidateArrays = new[]
        {
            "specialties", "specialtyList", "specializations", "specializationList",
            "specList", "subSpecialties", "traitList", "skillSpecialtyList"
        };

        int maxSlots = isStigma ? 4 : 5;

        foreach (var propName in candidateArrays)
        {
            if (!rawSkillEl.TryGetProperty(propName, out var arr) || arr.ValueKind != JsonValueKind.Array)
                continue;

            int idx = 0;
            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                if (idx >= maxSlots) break;
                idx++;
                var slotIdx = GetInt(item, idx, "slotIndex", "slot", "index", "order");
                int defaultUnlock = isStigma
                    ? StigmaUnlockLevels[Math.Clamp(idx - 1, 0, StigmaUnlockLevels.Length - 1)]
                    : ActiveUnlockLevels[Math.Clamp(idx - 1, 0, ActiveUnlockLevels.Length - 1)];
                var unlockLv = GetInt(item, defaultUnlock, "unlockLevel", "needLevel", "rankRequired", "reqLevel");
                var selected = GetBool(item, "selected", "equip", "equipped", "active", "isSelected");
                var unlocked = item.TryGetProperty("unlocked", out _) || item.TryGetProperty("open", out _)
                    ? GetBool(item, "unlocked", "open")
                    : (selected || skillLevel >= unlockLv);

                result.Add(new SkillSpecialtyDto
                {
                    SlotIndex = slotIdx > 0 ? slotIdx : idx,
                    Id = GetInt(item, idx, "id", "specialtyId", "specId"),
                    Name = GetStr(item, "name", "title") ?? (isStigma ? $"Stigma +{unlockLv}" : (isDe ? $"Spezialisierung {idx}" : $"Specialty {idx}")),
                    Description = GetStr(item, "description", "desc", "text", "effect") ?? "",
                    Selected = selected,
                    Unlocked = unlocked,
                    UnlockLevel = unlockLv,
                    IconUrl = NormalizeCdnUrl(GetStr(item, "icon", "iconUrl"), cdnBase)
                });
            }

            if (result.Count > 0)
                break;
        }

        return result;
    }

    // Verified Aion 2 Skill Specialties (215 Active & Stigma skills across all 8 classes, sourced from Aion 2 client data)
    private static readonly Dictionary<int, (int UnlockLevel, string Description)[]> VerifiedSkillSpecialties = new()
    {
        // assassin (25 skills)
        [13010000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 0.7% HP"), (8, "+50% Multi-Hit on hit"), (12, "-1s [Insignia Explosion] cooldown on hit"), (16, "Ignores Block and Evasion and lands as a Critical Hit") },
        [13020000] = new[] { (5, "Adds [Shadowblade Pursuit] Chain Skill"), (10, "Resets cooldown on defeating an enemy"), (15, "Critical Hit on hit"), (20, "Changes to AoE Skill") },
        [13050000] = new[] { (8, "+2s Blind duration"), (8, "+6m Range"), (8, "Up to +20% damage when more targets hit"), (12, "+1 consecutive use"), (16, "50% chance to rotate and inflict Stun for 3s on hitting a target afflicted with Blind") },
        [13060000] = new[] { (8, "Engraves 2 Insignias for 10s on landing as a Back attack"), (8, "Absorbs 3% HP"), (8, "Breaks Protective Shields on hit"), (12, "50% chance to trigger [Whirlwind Slice] on hit"), (16, "+2 consecutive uses") },
        [13070000] = new[] { (8, "+1s Stun duration"), (8, "+20% caster Critical Damage Boost for 5s on hit"), (8, "50% chance to inflict Seal for 5s on hit"), (12, "50% chance to inflict Root for 5s on hit"), (16, "Changes to AoE Skill") },
        [13080000] = new[] { (5, "+1 consecutive use"), (10, "Changes to mobile skill"), (15, "+20% Move Speed for 3s on Evasion"), (20, "Restore 10% HP once after successfully evading") },
        [13100000] = new[] { (8, "-20% MP consumed"), (8, "+20% Skill Speed"), (8, "Deals up to 12% more damage when less targets are hit"), (12, "-1s [Shadowstrike] cooldown on hit"), (16, "Pulls nearby targets on using [Savage Smash]") },
        [13130000] = new[] { (8, "Adds rotate effect"), (8, "+50% Multi-Hit on hit"), (8, "Keep 2 stacks of Insignias after [Insignia Explosion]"), (12, "+1s Stun duration"), (16, "-3s cooldown") },
        [13140000] = new[] { (5, "40% chance to rotate and inflict Stun for 3s on hit"), (10, "Engraves 5 Insignias for 10s on hit"), (15, "+200 Evasion for 10s on use"), (20, "-15s cooldown") },
        [13180000] = new[] { (5, "Critical Hit on attack during Stealth"), (10, "+20% Move Speed for the duration"), (15, "Available in combat"), (20, "Resets cooldown on player kill assists") },
        [13210000] = new[] { (8, "+50% Multi-Hit on hit"), (8, "Changes to AoE damage"), (8, "+16m range"), (12, "+20% Stun Chance"), (16, "25% chance to reset [Whirlwind Slice] cooldown on Evasion") },
        [13220000] = new[] { (8, "Absorbs 10% HP"), (8, "Engraves 3 Insignias for 10s on hit"), (8, "-5s cooldown"), (12, "+1s Knockdown duration"), (16, "Can be used on targets afflicted with Blind") },
        [13230000] = new[] { (5, "+16m [Aerial Bind] range"), (10, "Adds [Aerial Slaughter] Chain Skill"), (15, "x1.5 [Ambush Stance] effect for 10s on first strike of [Aerial Bind]"), (20, "-30s cooldown") },
        [13250000] = new[] { (5, "+10m range"), (10, "Changes to AoE Skill"), (15, "Inflicts Slow for 5s on hit"), (20, "+1 consecutive use") },
        [13260000] = new[] { (8, "Adds [Storm Slice] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 20% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [13270000] = new[] { (5, "Up to +20% damage when more targets hit"), (10, "+50 Stagger Gauge Damage"), (15, "+10% PvE Damage Boost and +5% PvP Damage Boost for 10s on hit"), (20, "Critical Hit on hit") },
        [13280000] = new[] { (5, "Removes up to 2 buffs"), (10, "Rotates and inflicts Stun for 3s when removing 2 or more buffs"), (15, "Removes up to 3 buffs"), (20, "-30s cooldown") },
        [13300000] = new[] { (5, "Changes to mobile skill"), (10, "-10% all skill cooldowns on hit"), (15, "Resets cooldown on defeating an enemy with [Triniel's Dagger]"), (20, "+3% all skill cooldowns") },
        [13310000] = new[] { (5, "+10% Status Effect Chance for the duration"), (10, "+20% Critical Damage Boost for the duration"), (15, "x1.5 [Exploit Weakness] effect for the duration"), (20, "50% chance to deal extra damage on Critical Hit for the duration") },
        [13340000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP on hit"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all skill cooldowns on hit") },
        [13350000] = new[] { (8, "Absorbs 0.7% HP"), (8, "Engraves 1 Insignia for 10s on hit"), (8, "Up to +20% Critical Hit when less targets hit"), (12, "Multi-Hit on hit"), (16, "Resets [Heart Gore] cooldown on landing a Critical Hit") },
        [13360000] = new[] { (8, "Restores 300 Stamina on landing [Infiltrate]"), (8, "+10m [Infiltrate] range"), (8, "Breaks Protective Shields on landing [Infiltrate]"), (12, "Adds [Dark Strike] Chain Skill"), (16, "+20% [Infiltrate] Blind Chance") },
        [13370000] = new[] { (5, "25% chance of Projectile Immunity for the duration"), (10, "+30% Move Speed for the duration"), (15, "50% chance to reduce all skill cooldowns by 1s on Evasion for the duration"), (20, "+100 Evasion increase") },
        [13390000] = new[] { (5, "-20% MP Cost for the duration"), (10, "x1.5 [Rear Smite] effect for the duration"), (15, "x1.5 [Assault Stance] effect for the duration"), (20, "+10% additional Combat Speed") },
        [13700000] = new[] { (5, "+20% Attack for 5s on hit"), (10, "500 MP damage on hit"), (15, "+10m range"), (20, "+20% Blind Chance") },
        // chanter (25 skills)
        [18010000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 0.7% HP"), (8, "+50% Multi-Hit on hit"), (12, "-1s [Spinning Strike] cooldown on hit"), (16, "Adds [Storm Chain] Chain Skill") },
        [18040000] = new[] { (8, "-20% MP consumed"), (8, "+200 Block while using skill"), (8, "Deals up to 12% more damage when less targets are hit"), (12, "-200 enemy Accuracy for 3s on landing Bursting Blow"), (16, "Ignores Block and Evasion and lands as Multi-Hit") },
        [18060000] = new[] { (8, "Changes to AoE damage"), (8, "+1s [Impactful Crush] Stun duration"), (8, "Changes to mobile skill"), (12, "+30% Skill Speed"), (16, "+20% [Impactful Crush] Stun Chance") },
        [18080000] = new[] { (8, "Multi-Hit on hit"), (8, "+6m Range"), (8, "+1s Knockdown duration"), (12, "-15% target's PvE Damage Boost and -7.5% PvP Damage Boost for 10s"), (16, "-5s cooldown") },
        [18090000] = new[] { (8, "-20% target's Impact-type Resist for 5s"), (8, "Changes to Charge Skill, dealing up to 200% more damage"), (8, "50% chance to trigger [Heat Wave Blow] on hit"), (12, "Resets cooldown on defeating an enemy"), (16, "Ignores Block and Evasion and lands as Multi-Hit") },
        [18100000] = new[] { (8, "Absorbs 0.7% HP"), (8, "Deals extra damage on attacking a target afflicted with Impact-type status"), (8, "Critical Hit on hit"), (12, "Adds [Piercing Strike] Chain Skill"), (16, "Removes [Dark Crush] cooldown") },
        [18120000] = new[] { (8, "+1 consecutive use and Heal over Time can stack up to 2 times"), (8, "Removes up to 2 debuffs"), (8, "+4s healing duration"), (12, "+5% HP restored"), (16, "-3s cooldown") },
        [18130000] = new[] { (5, "-15s cooldown"), (10, "Inflict Exposed for 5s on hit"), (15, "Critical Hit on hit"), (20, "+30% additional Impact-type Status target damage") },
        [18140000] = new[] { (5, "+1 consecutive use"), (10, "Changes to mobile skill"), (15, "+20% Move Speed for 3s on Block"), (20, "Restores 5% HP once on Parry") },
        [18150000] = new[] { (8, "40% chance to inflict Stun for 3s"), (8, "+20% Seal Chance"), (8, "Up to +20% damage when more targets hit"), (12, "Ignores Block and Evasion and lands as Multi-Hit"), (16, "25% chance to reset [Heat Wave Blow] cooldown on Block") },
        [18160000] = new[] { (5, "+10% Incoming Heal"), (10, "+30% Natural Stamina Regen"), (15, "+50% amount restored when HP is 50% or less"), (20, "+10% Restoration") },
        [18170000] = new[] { (5, "+20% amount healed when HP is 50% or less"), (10, "Restores 1000 Stamina"), (15, "Removes 5 debuff(s)"), (20, "+5% HP restored") },
        [18190000] = new[] { (5, "+100 Critical Hit"), (10, "+100 Accuracy"), (15, "+5% Critical Damage Boost"), (20, "+5% Double Chance") },
        [18200000] = new[] { (8, "Adds [Crushing Strike] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 10% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [18210000] = new[] { (8, "Restores 300 Stamina on hit"), (8, "+10m [Tremor Crush] range"), (8, "+50% Multi-Hit on hit"), (12, "Adds [Surging Strike] Chain Skill"), (16, "+25% [Tremor Crush] Stun Chance") },
        [18220000] = new[] { (5, "Up to +20% damage when more targets hit"), (10, "+20% Skill Speed"), (15, "Critical Hit on hit"), (20, "+25% Knockdown Chance") },
        [18230000] = new[] { (5, "50% chance to inflict Root"), (10, "50% chance to inflict -1000 enemy Max Stamina"), (15, "+3s Seal, Root, Max Stamina reduction effect"), (20, "+25% Seal, Root, Max Stamina reduction chance") },
        [18240000] = new[] { (5, "+15% Defense"), (10, "+10% Incoming Heal"), (15, "+10% PvE Damage Tolerance, +5% PvP Damage Tolerance"), (20, "Restores 7% of Max HP when Protective Shield ends or is broken") },
        [18250000] = new[] { (5, "-30s cooldown"), (10, "+200 Accuracy"), (15, "+200 Critical Hit"), (20, "+20% Caster Attack and +10% party member Attack") },
        [18290000] = new[] { (8, "-5s cooldown"), (8, "+10% Heal Boost (up to 20%)"), (8, "Up to +20% damage when less targets hit"), (12, "40% chance to inflict Seal for 3s"), (16, "Ignores Block and Evasion and lands as a Critical Hit") },
        [18300000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all skill cooldowns on hit") },
        [18330000] = new[] { (5, "Up to +20% damage when less targets hit"), (10, "50% chance to inflict Stun for 3s"), (15, "-70% Incoming Heal and Potion Recovery"), (20, "+25% additional Stun Chance") },
        [18420000] = new[] { (5, "+10% Status Effect Resist"), (10, "x1.5 [Crossguard] effect for the duration"), (15, "x1.5 [Wind's Promise] effect for the duration"), (20, "+10% Incoming Heal") },
        [18440000] = new[] { (5, "Restores 10% HP when effect expires naturally"), (10, "+10% PvE Damage Tolerance and +5% PvP Damage Tolerance for 10s when effect expires naturally"), (15, "+10% HP limit"), (20, "+1s effect duration") },
        [18700000] = new[] { (5, "+20% Attack for 5s on hit"), (10, "500 MP damage on hit"), (15, "+10m Range"), (20, "+20% Stun Chance") },
        // cleric (28 skills)
        [17010000] = new[] { (8, "+20% MP restored"), (8, "+20% [Discharge] Chain Skill trigger chance"), (8, "+50% Multi-Hit on hit"), (12, "-7s [Bolt] cooldown on landing [Discharge]"), (16, "Ignores Block and Evasion") },
        [17020000] = new[] { (8, "+20% MP restored"), (8, "+20% [Discharge] Chain Skill trigger chance"), (8, "+50% Multi-Hit on hit"), (12, "-7s [Bolt] cooldown on landing [Discharge]"), (16, "Ignores Block and Evasion") },
        [17030000] = new[] { (8, "+20% MP restored"), (8, "+20% [Discharge] Chain Skill trigger chance"), (8, "+50% Multi-Hit on hit"), (12, "-7s [Bolt] cooldown on landing [Discharge]"), (16, "Ignores Block and Evasion") },
        [17040000] = new[] { (8, "-20% MP consumed"), (8, "Deals up to 12% more damage when less targets are hit"), (8, "-10% enemy Combat Speed for 5s on landing [Divine Punishment]"), (12, "10% chance to inflict Root for 2s on landing [Divine Punishment]"), (16, "Activates [Divine Punishment] 1 extra time") },
        [17050000] = new[] { (8, "-20% MP consumed"), (8, "Deals up to 12% more damage when less targets are hit"), (8, "-10% enemy Combat Speed for 5s on landing [Divine Punishment]"), (12, "10% chance to inflict Root for 2s on landing [Divine Punishment]"), (16, "Activates [Divine Punishment] 1 extra time") },
        [17060000] = new[] { (8, "30% chance to inflict Stun for 3s when fully charged"), (8, "+300 Skill Accuracy"), (8, "+30% Skill Speed"), (12, "Up to +20% damage when less targets hit"), (16, "Critical Hit on hit") },
        [17070000] = new[] { (8, "Slows target for 5s"), (8, "+3s Damage over Time"), (8, "Has a 20% chance to inflict Knockdown on the target for 3s"), (12, "+10% PvE Damage Tolerance reduction and +5% PvP Damage Tolerance reduction"), (16, "Ignores Block and Evasion and reduces Damage over Time interval by 50%") },
        [17080000] = new[] { (8, "Removes MP Consumed and restores 150 MP"), (8, "-15% target Defense for duration of Damage over Time"), (8, "Has a 20% chance to inflict Stun on the target for 3s"), (12, "+10% PvE Damage Boost reduction and +5% PvP Damage Boost reduction"), (16, "Ignores Block and Evasion and reduces Damage over Time interval by 50%") },
        [17090000] = new[] { (8, "+5% Defense while healing"), (8, "+20% amount healed when HP is 50% or less"), (8, "+5% Incoming Heal during healing"), (12, "+5% Move Speed during healing"), (16, "+5% PvE Damage Tolerance and +2.5% PvP Damage Tolerance during healing") },
        [17100000] = new[] { (8, "+2 consecutive uses"), (8, "+20% amount healed when HP is 50% or less"), (8, "50% chance to remove 1 debuff"), (12, "+2% HP restored"), (16, "-2s cooldown") },
        [17120000] = new[] { (8, "Removes up to 2 debuffs"), (8, "+20% Skill Speed"), (8, "-3s cooldown"), (12, "+10% Incoming Heal for 10s"), (16, "+5% HP restored") },
        [17150000] = new[] { (8, "-40% Move Speed for 3s to up to 4 enemies within 4m of the Aura"), (8, "Changes to AoE Skill"), (8, "+50% [Divine Aura] attacking speed"), (12, "+3s [Divine Aura] duration"), (16, "-10s cooldown") },
        [17160000] = new[] { (5, "+10s duration"), (10, "Restores 200 Stamina every 5s for the duration"), (15, "Restores 2% HP every 5s for the duration"), (20, "Cleansing effect every 5s for the duration") },
        [17190000] = new[] { (5, "Changes to mobile skill"), (10, "+2s Root duration"), (15, "+25% Root chance"), (20, "x2 Damage over Time on Root targets") },
        [17240000] = new[] { (8, "Adds [Blessing of Regeneration] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 10% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [17270000] = new[] { (5, "+100% Incoming Heal"), (10, "Restores 20% of Max HP at the end of [Salvation]"), (15, "Grants base effect of [Salvation] to the party member with the lowest HP"), (20, "Triggers [Salvation] when afflicted with Impact-type status") },
        [17280000] = new[] { (5, "+20% Skill Speed"), (10, "Critical Hit on hit"), (15, "75% chance to inflict Knock Back"), (20, "75% chance to inflict Stun for 3s") },
        [17290000] = new[] { (5, "-30s cooldown"), (10, "Removes all debuffs"), (15, "+5% HP restored"), (20, "Restores 1.5% HP every 2s for 10s") },
        [17300000] = new[] { (5, "Up to +20% damage when more targets hit"), (10, "Removes Protective Shields on hit"), (15, "-200 Critical Hit Resist for duration"), (20, "-50% Damage over Time intervals") },
        [17350000] = new[] { (8, "Restores 100 MP on hit"), (8, "Up to +12% damage when less targets hit"), (8, "20% chance to inflict Root for 3s"), (12, "Resets cooldown on landing a Critical Hit with [Condemnation]"), (16, "Multi-Hit on hit") },
        [17370000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all skill cooldowns on hit") },
        [17390000] = new[] { (5, "-1s casting time"), (10, "Invincible for 3s after resurrection"), (15, "Restores 20% of Max HP"), (20, "Invincible for 5s after resurrection") },
        [17400000] = new[] { (5, "[Condemnation] lands as a Critical Hit on targets afflicted with [Earth Punishment]"), (10, "+10% Double Chance to caster and +5% to party members from [Earth's Blessing]"), (15, "+10% Attack and Defense to caster and +5% to party members from [Earth's Blessing]"), (20, "+10s [Earth Punishment] and [Earth's Blessing] duration") },
        [17410000] = new[] { (5, "+10% Incoming Heal"), (10, "+100 Accuracy"), (15, "+10% Max HP"), (20, "+10% Perfect Chance") },
        [17420000] = new[] { (5, "10% Max HP Protective Shield"), (10, "+100 Block, Evasion"), (15, "+20% Status Effect Resist"), (20, "+10% PvE Damage Tolerance increase and +5% PvP Damage Tolerance increase") },
        [17430000] = new[] { (5, "+20% PvE Damage Boost and +10% PvP Damage Boost"), (10, "x1.5 [Empyrean Lord's Grace] effect for the duration"), (15, "x1.5 [Earth's Grace] effect for the duration"), (20, "+15% additional Attack") },
        [17440000] = new[] { (5, "+200 Aura Critical Hit"), (10, "+20 damage to targets afflicted with Debilitating Mark"), (15, "+30% damage to targets with Incapacitated Immunity"), (20, "-1s Aura attack cooldown") },
        [17700000] = new[] { (5, "+20% Attack for 5s on hit"), (10, "500 MP damage on hit"), (15, "+10m Range"), (20, "+20% Root Chance") },
        // gladiator (25 skills)
        [11010000] = new[] { (8, "-20% MP consumed"), (8, "+200 Block while using skill"), (8, "Changes to mobile skill"), (12, "Deals up to 12% more damage when less targets are hit"), (16, "Restores 50 MP on landing a Critical Hit") },
        [11020000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "-1s [Ruinous Blow] cooldown on hit"), (16, "Adds [Reckless Strike] Chain Skill") },
        [11050000] = new[] { (8, "Absorbs 2% HP"), (8, "Restores 50 MP on landing a Critical Hit"), (8, "Up to +20% damage when more targets hit"), (12, "Resets cooldown on landing a Critical Hit"), (16, "50% chance to pull") },
        [11080000] = new[] { (5, "+20% [Blade Toss] Incoming Heal reduction"), (10, "[Blade Toss] inflicts Slow for 5s"), (15, "[Blade Toss] breaks Protective Shields"), (20, "[Blade Dance] has 30% chance to inflict Knockdown for 3s") },
        [11100000] = new[] { (8, "+20% Skill Speed"), (8, "+12.5m Range"), (8, "+30% Skill Critical Hit"), (12, "Extra damage on hit"), (16, "Ignores Block and Evasion and lands as Multi-Hit") },
        [11110000] = new[] { (5, "+1 consecutive use"), (10, "Changes to mobile skill"), (15, "+20% Move Speed for 3s on Parry"), (20, "Restores 10% HP once on Parry") },
        [11130000] = new[] { (5, "+20% Ailment-type and Mental-type Resist"), (10, "x1.5 [Blood Absorption] effect for the duration"), (15, "x1.5 [Protection Armor] effect for the duration"), (20, "+50% Impact-type Resist increase") },
        [11170000] = new[] { (8, "Absorbs 0.7% HP"), (8, "Changes to AoE Skill"), (8, "Adds [Upward Strike] Chain Skill"), (12, "Critical Hit on hit"), (16, "Remove cooldown") },
        [11190000] = new[] { (8, "Prepare for Battle effect on the caster for 3s"), (8, "50% chance to trigger [Ankle Slice] on hit"), (8, "Resets cooldown on defeating an enemy"), (12, "+20% PvE Damage Tolerance and +10 PvP Damage Tolerance for 3s"), (16, "Changes to AoE skill and pulls in enemies") },
        [11200000] = new[] { (8, "30% chance to inflict Knockdown for 3s on landing [Ankle Slice]"), (8, "Adds [Ankle Smash] Chain Skill"), (8, "+16m [Ankle Slice] range"), (12, "Ignores Block and Evasion and lands as Multi-Hit"), (16, "25% chance to reset [Ankle Slice] cooldown on Block") },
        [11240000] = new[] { (5, "Up to +20% damage when more targets hit"), (10, "Reduces Attack by 20% for 5s"), (15, "Deals damage 1 additional time"), (20, "+25% Knockdown Chance") },
        [11250000] = new[] { (5, "+50% Stagger Gauge Damage"), (10, "+10% PvE Damage Boost and +5% PvP Damage Boost"), (15, "+50% Multi-Hit chance"), (20, "+20% Status Effect Chance") },
        [11260000] = new[] { (8, "Adds [Wrath Burst] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 20% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [11280000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all skill cooldowns on hit") },
        [11290000] = new[] { (8, "Absorbs 4% HP, absorbs 15% HP of target with Incapacitated Immunity"), (8, "Changes to AoE damage on down strike"), (8, "Adds 2 additional strikes"), (12, "+1s Knockdown duration"), (16, "Ignores Block and Evasion and lands as Multi-Hit") },
        [11300000] = new[] { (8, "Multi-Hit on hit"), (8, "+25% [Aerial Snare] Airborne Chance"), (8, "+100% damage to targets with Incapacitated Immunity"), (12, "Adds [Forced Fall] Chain Skill"), (16, "-50% [Aerial Snare] cooldown") },
        [11340000] = new[] { (5, "Up to +20% damage when more targets hit"), (10, "Predation effect on party members for 20s"), (15, "-30s cooldown"), (20, "+5% HP absorbed") },
        [11360000] = new[] { (8, "Restores 300 Stamina on hit"), (8, "+10m Range"), (8, "Changes to Charge Skill and deals AoE damage"), (12, "-10s cooldown"), (16, "+25% Knockdown Chance") },
        [11380000] = new[] { (5, "+100% Incoming Heal"), (10, "Restores 20% Max HP when the effect ends"), (15, "+20% Attack"), (20, "Trigger [Tenaciousness] when afflicted with Impact-type status") },
        [11390000] = new[] { (5, "-15s [Rage Burst] cooldown"), (10, "+10% Attack reduction"), (15, "Critical Hit on hit"), (20, "+10% PvE Damage Boost increase and +5% PvP Damage Boost increase") },
        [11400000] = new[] { (5, "+5% Double Chance for the duration"), (10, "Increases Move Speed by 20% for the duration"), (15, "x1.5 [Identify Weakness] effect for the duration"), (20, "50% chance to reduce all skill cooldowns by 1s on Critical Hit for the duration") },
        [11410000] = new[] { (5, "Absorbs 2% HP"), (10, "x1.5 [Experienced Counterstrike] effect for the duration"), (15, "x1.5 [Murderous Burst] effect for the duration"), (20, "Reflects 10% of damage taken") },
        [11430000] = new[] { (5, "50% chance to inflict Root for 5s"), (10, "-1,000 Stamina"), (15, "+2s Seal duration"), (20, "+25% Seal Chance") },
        [11450000] = new[] { (5, "+2 max targets hit"), (10, "Adds [Destructive Rush] Chain Skill"), (15, "+20% Root Chance"), (20, "50% chance to inflict Airborne for 3s") },
        [11700000] = new[] { (5, "+20% Attack for 5s on hit"), (10, "500 MP damage on hit"), (15, "+10m Range"), (20, "+20% Knockdown Chance") },
        // ranger (28 skills)
        [14010000] = new[] { (8, "Removes MP consumed"), (8, "+30% Skill Speed"), (8, "Changes to mobile skill"), (12, "Ignores Block and Evasion and lands as Multi-Hit"), (16, "[Deadshot] grants extra damage on hit") },
        [14020000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 0.7% HP"), (8, "+50% Multi-Hit on hit"), (12, "-1s [Deadshot] cooldown on hit"), (16, "Adds [Tempest Arrow] Chain Skill") },
        [14030000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 0.7% HP"), (8, "+50% Multi-Hit on hit"), (12, "-1s [Deadshot] cooldown on hit"), (16, "Adds [Tempest Arrow] Chain Skill") },
        [14040000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 0.7% HP"), (8, "+50% Multi-Hit on hit"), (12, "-1s [Deadshot] cooldown on hit"), (16, "Adds [Tempest Arrow] Chain Skill") },
        [14050000] = new[] { (8, "Absorbs 3% HP"), (8, "+2s Bleed duration"), (8, "+20% Skill Speed"), (12, "Multi-Hit on hit"), (16, "Activates [Drill Dart] 1 extra time") },
        [14060000] = new[] { (5, "Changes to mobile skill"), (10, "+5s Damage over Time duration"), (15, "Enhanced Crimson Flames - Extra damage when hit while afflicted with Crimson Flames"), (20, "-50% Damage over Time intervals") },
        [14070000] = new[] { (8, "+50% Multi-Hit on hit"), (8, "+1s Stun duration"), (8, "+20% Skill Speed"), (12, "+20% Stun Chance"), (16, "25% chance to reset cooldown on hit") },
        [14080000] = new[] { (8, "Absorbs 10% HP"), (8, "+50% Multi-Hit on hit"), (8, "Changes to mobile skill"), (12, "Up to +20% damage when less targets hit"), (16, "25% chance to reset cooldown on hit") },
        [14090000] = new[] { (8, "+5% Perfect Chance for the duration"), (8, "30% chance to inflict Knock Back on hit"), (8, "+5s duration"), (12, "+1 consecutive use"), (16, "Ignores Block and Evasion and lands as a Critical Hit") },
        [14110000] = new[] { (8, "+5s duration"), (8, "50% chance to inflict Knock Back on hit"), (8, "Changes to mobile skill"), (12, "Increases Combat Speed, PvE Damage Boost, and PvP Damage Boost when less targets hit"), (16, "-10s cooldown") },
        [14120000] = new[] { (5, "+5m Range"), (10, "10% Max HP Protective Shield for 5s on hit"), (15, "50% chance to inflict Stun for 3s on hit"), (20, "+50% Stun Chance") },
        [14130000] = new[] { (8, "+20% Move Speed reduction"), (8, "+20% Skill Speed"), (8, "Changes to mobile skill"), (12, "Adds [Shackling Arrow] Chain Skill"), (16, "+2s Slow and Root duration") },
        [14150000] = new[] { (5, "+1s Blind duration"), (10, "Changes to AoE Skill"), (15, "Inflicts Slow for 5s on hit"), (20, "+1 consecutive use") },
        [14160000] = new[] { (5, "50% chance to inflict Root for 5s on hit"), (10, "-1000 enemy Max Stamina for 5s on hit"), (15, "+2s Seal duration"), (20, "+25% Seal chance") },
        [14170000] = new[] { (8, "Pulls enemies on explosion"), (8, "+1s Stun duration"), (8, "Extra damage after 3s on hit"), (12, "+20% Stun Chance"), (16, "+1 consecutive use") },
        [14180000] = new[] { (5, "Adds [Guerilla Strike] Chain Skill"), (10, "Removes up to 2 buffs"), (15, "+1s Airborne duration"), (20, "-30s cooldown") },
        [14190000] = new[] { (5, "Critical Hit on attack during Stealth"), (10, "+20% Move Speed for the duration"), (15, "Available in combat"), (20, "+10s Stealth duration") },
        [14220000] = new[] { (5, "+50% Multi-Hit Chance for duration"), (10, "Increases Attack proportional to Critical Hit for the duration"), (15, "+20% Critical Damage Boost for the duration"), (20, "+7% Double Chance for the duration") },
        [14230000] = new[] { (8, "-15s cooldown"), (8, "+10% additional damage to targets afflicted with Slow or Root"), (8, "Critical Hit on hit"), (12, "+20% additional damage to targets afflicted with Slow or Root"), (16, "-50% cooldown for [Explosive Arrow] when hitting targets afflicted with Slow or Root") },
        [14260000] = new[] { (8, "Adds [Lightning Arrow] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 20% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [14270000] = new[] { (5, "Up to +20% max damage when more targets hit"), (10, "Inflicts Slow for 10s on hit"), (15, "+1s Stun duration"), (20, "+25% Stun Chance") },
        [14310000] = new[] { (5, "+10% Perfect Chance for the duration"), (10, "x1.5 [Focused Eye] effect for the duration"), (15, "x1.5 [Hunter's Soul] effect for the duration"), (20, "50% chance to reduce all skill cooldowns by 1s on Critical Hit for the duration") },
        [14330000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP on hit"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all cooldowns on hit") },
        [14340000] = new[] { (8, "-20% MP consumed"), (8, "+10% skill Critical Hit"), (8, "Deals up to 12% more damage when less targets are hit"), (12, "5% chance to inflict Knock Back on Critical Hit"), (16, "+20% Skill Speed") },
        [14350000] = new[] { (5, "Removes and grants immunity to Damage over Time effects"), (10, "x1.5 [Vigilant Eye] effect for the duration"), (15, "x1.5 [Unyielding Resolve] effect for the duration"), (20, "+20% PvE Damage Tolerance increase and +10% PvP Damage Tolerance increase") },
        [14360000] = new[] { (5, "-15s cooldown"), (10, "+10% additional damage to targets afflicted with Slow or Root"), (15, "Critical Hit on hit"), (20, "+20% additional damage to targets afflicted with Slow or Root") },
        [14380000] = new[] { (5, "+25% activation chance"), (10, "+15s duration"), (15, "-30s cooldown"), (20, "Critical Hit on hit") },
        [14700000] = new[] { (5, "+20% Attack for 5s on hit"), (10, "500 MP damage on hit"), (15, "+10m Range"), (20, "+20% Stun Chance") },
        // sorcerer (30 skills)
        [15010000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all skill cooldowns on hit") },
        [15030000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "+5% Fire Damage Boost for 10s on activating [Pyroclasm]"), (16, "Reset [Blaze] cooldown on landing [Pyroclasm]") },
        [15040000] = new[] { (8, "-50% MP Cost"), (8, "+20% Skill Speed"), (8, "-60% Incoming Heal for 5s on hit"), (12, "-2s [Hellfire] cooldown per fireball"), (16, "+15% damage per fireball, up to +75%") },
        [15050000] = new[] { (8, "Absorbs 3% HP"), (8, "+50% MP restored"), (8, "Delayed Damage after 3s"), (12, "Multi-Hit on hit"), (16, "-3s [Wish of Concentration] cooldown on hit") },
        [15060000] = new[] { (8, "+30% Skill Speed"), (8, "Fire Damage over Time for 10s on hit"), (8, "Changes to mobile skill"), (12, "Ignores Block and Evasion and lands as Multi-Hit"), (16, "-15s cooldown") },
        [15090000] = new[] { (8, "-20% MP Cost"), (8, "+20% Skill Speed"), (8, "Deals up to 12% more damage when less targets are hit"), (12, "-1s [Winter's Shackles] cooldown on hit"), (16, "5% chance to inflict Frost for 2s on landing [Cold Wave]") },
        [15100000] = new[] { (8, "-20% MP Cost"), (8, "+20% Skill Speed"), (8, "Deals up to 12% more damage when less targets are hit"), (12, "-1s [Winter's Shackles] cooldown on hit"), (16, "5% chance to inflict Frost for 2s on landing [Cold Wave]") },
        [15110000] = new[] { (8, "Changes to mobile skill"), (8, "30% chance to inflict Frost for 3s on landing [Winter's Shackles]"), (8, "+20% PvE Damage Boost and +10% PvP Damage Boost for 5s on landing [Winter's Shackles]"), (12, "Adds [Winter's Illusion] Chain Skill"), (16, "-15s [Winter's Shackles] cooldown") },
        [15120000] = new[] { (5, "Up to +20% damage when more targets hit"), (10, "-30s cooldown"), (15, "50% chance to inflict Frost for 3s"), (20, "Ignores Block and Evasion and lands as Multi-Hit") },
        [15130000] = new[] { (5, "50% chance to inflict Root for 5s"), (10, "-1,000 Stamina"), (15, "+2s Seal duration"), (20, "+25% Seal chance") },
        [15140000] = new[] { (5, "Increases number of hits required to remove Polymorph"), (10, "-200 Block, Evasion for 10s when Polymorph ends"), (15, "-20% Impact-type Resist for 10s when Polymorph ends"), (20, "Inflicts debuff even if Polymorph is removed through attacks") },
        [15150000] = new[] { (8, "Restores 200 MP"), (8, "-5s cooldown"), (8, "Reset [Frost Burst] cooldown on landing Frost"), (12, "+25% PC target Frost Chance"), (16, "+1s Frost duration") },
        [15160000] = new[] { (5, "+10% Move Speed"), (10, "HP Regen at fixed intervals"), (15, "+10% PvE Damage Tolerance increase and +5% PvP Damage Tolerance increase"), (20, "-15s cooldown") },
        [15200000] = new[] { (5, "Enhanced Frostbite - Grants extra damage when landing an attack"), (10, "30% chance to inflict Root for 2s"), (15, "+3s [Cold Storm] summoning duration"), (20, "+10s Frostbite duration") },
        [15210000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "+5% Fire Damage Boost for 10s on activating [Pyroclasm]"), (16, "Reset [Blaze] cooldown on landing [Pyroclasm]") },
        [15220000] = new[] { (8, "Absorbs 7% HP"), (8, "Changes to mobile skill"), (8, "75% chance to Knock Back 2m"), (12, "Ignores Block and Evasion and lands as a Critical Hit"), (16, "50% chance to reset cooldown") },
        [15230000] = new[] { (5, "+20% Impact-type Resist"), (10, "x1.5 [Absorb Essence] effect"), (15, "x1.5 [Robe of Cold] effect"), (20, "+20% PvE Damage Tolerance increase and +10% PvP Damage Tolerance increase") },
        [15240000] = new[] { (8, "Adds [Curse: Old Tree] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 20% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [15250000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "+5% Fire Damage Boost for 10s on activating [Pyroclasm]"), (16, "Reset [Blaze] cooldown on landing [Pyroclasm]") },
        [15280000] = new[] { (8, "+1s [Bittercold Wind] summon duration"), (8, "Changes to mobile skill"), (8, "Pull effect"), (12, "Ignores Block and Evasion and lands as a Critical Hit"), (16, "-1s [Frost] cooldown on hit") },
        [15300000] = new[] { (5, "Up to +20% damage when more targets hit"), (10, "Adds [The Depths] Chain Skill"), (15, "+1s [The Depths] Knockdown duration"), (20, "-30s [Lumiel's Space] cooldown") },
        [15310000] = new[] { (8, "Reduces MP Cost by 10%"), (8, "+10% additional Attack"), (8, "+500 Max MP"), (12, "+10% Combat Speed"), (16, "-10s all skill cooldowns") },
        [15320000] = new[] { (5, "Restores 200 MP"), (10, "-10s [Delayed Explosion] cooldown"), (15, "Changes to AoE Skill"), (20, "+10% additional Damage Taken") },
        [15330000] = new[] { (8, "Changes to mobile skill"), (8, "30% chance to inflict Frost for 3s on landing [Winter's Shackles]"), (8, "+20% PvE Damage Boost and +10% PvP Damage Boost for 5s on landing [Winter's Shackles]"), (12, "Adds [Winter's Illusion] Chain Skill"), (16, "-15s [Winter's Shackles] cooldown") },
        [15340000] = new[] { (8, "Adds [Curse: Old Tree] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 20% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [15360000] = new[] { (5, "+20% Skill Speed"), (10, "Absorbs 10% HP"), (15, "75% chance to inflict Knock Back"), (20, "Inflict Stun for 3s after Knock Back") },
        [15390000] = new[] { (5, "Enhanced Embers - Grants extra damage when landing an attack"), (10, "+2m wall width"), (15, "+2s [Fire Wall] summoning duration"), (20, "+10s Embers duration") },
        [15400000] = new[] { (5, "+200 Accuracy"), (10, "x1.5 [Robe of Flame] effect"), (15, "x1.5 [Grace of Enhancement] effect"), (20, "+10% additional Fire and Water Attack") },
        [15410000] = new[] { (5, "+100% Incoming Heal"), (10, "Restores 5% Max HP every 1s for the duration"), (15, "+2s duration"), (20, "Triggers when afflicted with Impact-type status") },
        [15700000] = new[] { (5, "+20% Attack for 5s on hit"), (10, "500 MP damage on hit"), (15, "+10m range"), (20, "+20% Frost Chance") },
        // spiritmaster (25 skills)
        [16010000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "+2% Attack on landing [Earth Tremor] (Up to 5 stacks)"), (16, "10% chance to remove 1 buff on landing [Earth Tremor]") },
        [16040000] = new[] { (8, "-20% MP consumed"), (8, "Deals up to 12% more damage when less targets are hit"), (8, "+100 Skill Accuracy"), (12, "+20% Skill Speed"), (16, "Adds [Ashy Call] Chain Skill") },
        [16060000] = new[] { (5, "+20% Skill Speed"), (10, "+5% HP absorbed"), (15, "30% of Max HP as Protective Shield for 30s on use"), (20, "Stun for 3s on hit") },
        [16070000] = new[] { (8, "+50% Multi-Hit on hit"), (8, "Inflicts Root for 5s"), (8, "Changes to mobile skill"), (12, "-10s cooldown"), (16, "+2s Fear duration") },
        [16080000] = new[] { (5, "Root for 5s on hit"), (10, "Up to +20% damage when more targets hit"), (15, "+2s Fear duration"), (20, "+20% Fear Chance") },
        [16100000] = new[] { (8, "-50% MP Cost"), (8, "+20% Fire Spirit Critical Hit damage"), (8, "10% chance to activate skill when Fire Spirit lands attack"), (12, "5% chance to inflict Knockdown for 3s on landing Fire Spirit attack"), (16, "+20% Fire Spirit Stats") },
        [16110000] = new[] { (8, "-50% MP Cost"), (8, "+10% Water Spirit Attack"), (8, "10% chance to activate skill when Water Spirit lands attack"), (12, "5% chance to inflict Root for 2s on landing Water Spirit attack"), (16, "+20% Water Spirit Stats") },
        [16120000] = new[] { (8, "-50% MP Cost"), (8, "+20% Wind Spirit Critical Hit"), (8, "10% chance to activate skill when Wind Spirit lands attack"), (12, "5% chance to reduce enemy Attack Speed by 30% for 10s on landing Wind Spirit attack"), (16, "+20% Wind Spirit Stats") },
        [16130000] = new[] { (8, "-50% MP Cost"), (8, "+20% PvE Damage Tolerance and +10 PvP Damage Tolerance to Earth Spirit"), (8, "10% chance to activate skill when Earth Spirit lands attack"), (12, "5% chance to restore 5% of Spirit HP when landing Earth Spirit attack"), (16, "+20% Earth Spirit Stats") },
        [16140000] = new[] { (8, "+2s Curse duration"), (8, "+50% Multi-Hit on hit"), (8, "Changes to mobile skill"), (12, "-2s cooldown"), (16, "[Jointstrike: Curse] ignores Block and Evasion and lands as a Critical Hit") },
        [16150000] = new[] { (5, "+15% extra damage taken from Spirit during Corrode"), (10, "-20% Combat Speed on hit for 10s"), (15, "-70% Incoming Heal during Corrode"), (20, "+10s Corrode effect duration") },
        [16170000] = new[] { (5, "+2s Command: Proxy duration"), (10, "+10% PVP Damage Tolerance increase and +5% PvP Damage Tolerance increase to Spirit"), (15, "x1.5 [Spirit Protection] effect during Command: Proxy"), (20, "Restores 3% of Spirit's HP every 1s for Command: Proxy duration") },
        [16190000] = new[] { (5, "Restores 10% of Max HP on cast"), (10, "x1.5 [Spirit Strike] Damage Boost effect"), (15, "x1.5 activation chance and amount healed from [Spirit Communion]"), (20, "+25% PvE Damage Boost and Damage Tolerance, +12.5% PvP Damage Boost and Damage Tolerance for caster and Spirit") },
        [16200000] = new[] { (8, "Adds [Curse of Despair] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 20% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [16220000] = new[] { (5, "-1000 enemy Max Stamina during Damage over Time"), (10, "-20% Max HP of PC targets during Damage over Time"), (15, "+10s Damage over Time duration"), (20, "-30% Status Effect Resist during Damage over Time") },
        [16230000] = new[] { (5, "Removes up to 3 buffs"), (10, "Inflicts Seal for 5s when removing 3 or more buffs"), (15, "Removes up to 5 buffs"), (20, "-30s cooldown") },
        [16240000] = new[] { (5, "Changes to Charge Skill, dealing up to 200% more [Jointstrike: Destructive Attack] damage"), (10, "+30% Skill Speed"), (15, "Critical Hit on hit"), (20, "Reset [Jointstrike: Curse] and [Jointstrike: Corrode] cooldown on landing [Jointstrike: Destructive Attack] first hit") },
        [16250000] = new[] { (5, "+10% Ancient Spirit Attack"), (10, "x1.5 [Spirit's Descent] activation chance and damage for 30s"), (15, "Ancient Spirit uses skill after 5 basic attacks"), (20, "+20% Ancient Spirit Stats") },
        [16260000] = new[] { (5, "50% chance to inflict Root for 5s on hit"), (10, "-1000 enemy Max Stamina for 5s on hit"), (15, "+2s Seal duration"), (20, "+25% Seal chance") },
        [16300000] = new[] { (8, "Changes to AoE Skill"), (8, "Extra damage after 3s on hit"), (8, "+10 all Element Boost on hit"), (12, "Changes to Charge Skill, dealing up to 200% more damage"), (16, "25% chance to regain Four Elements") },
        [16330000] = new[] { (8, "+20% Slow effect"), (8, "Extra damage after 3s on hit"), (8, "+50% Multi-Hit chance on hit"), (12, "Pull in nearby targets"), (16, "30% chance to inflict Root for 3s on hit") },
        [16340000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all skill cooldowns on hit") },
        [16360000] = new[] { (5, "+150 Block and Evasion"), (10, "+15% Status Effect Resist"), (15, "+150 Accuracy"), (20, "+15% Status Effect Chance") },
        [16370000] = new[] { (5, "+100 Accuracy"), (10, "+100 Critical Hit"), (15, "+10% Critical Damage Boost"), (20, "-50% extra damage cooldown") },
        [16700000] = new[] { (5, "+20% caster's Attack for 5s"), (10, "500 MP damage on hit"), (15, "+10m Range"), (20, "+20% Fear Chance") },
        // templar (29 skills)
        [12010000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "-2s [Warding Strike] cooldown on hit"), (16, "Adds [Threatening Blow] Chain Skill") },
        [12020000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "-2s [Warding Strike] cooldown on hit"), (16, "Adds [Threatening Blow] Chain Skill") },
        [12030000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "-2s [Warding Strike] cooldown on hit"), (16, "Adds [Threatening Blow] Chain Skill") },
        [12040000] = new[] { (8, "-20% MP consumed"), (8, "[Punishing Strike] absorbs 3% HP"), (8, "Deals up to 12% more damage when less targets are hit"), (12, "-1s [Punishment] cooldown on landing [Punishing Strike]"), (16, "Activates [Punishing Strike] 1 extra time") },
        [12060000] = new[] { (8, "-20% MP consumed"), (8, "[Punishing Strike] absorbs 3% HP"), (8, "Deals up to 12% more damage when less targets are hit"), (12, "-1s [Punishment] cooldown on hit"), (16, "Extra damage on hit") },
        [12070000] = new[] { (5, "Resets [Annihilate] cooldown on hit"), (10, "+200 Block for 5s on hit"), (15, "Resets cooldown on defeating an enemy"), (20, "+25% Knockdown Chance") },
        [12090000] = new[] { (8, "Absorbs 10% HP"), (8, "Inflicts Damage over Time to target on hit"), (8, "+30% Skill Speed"), (12, "Changes to mobile skill"), (16, "Ignores Block and Evasion and lands as a Critical Hit") },
        [12100000] = new[] { (8, "+1s Stun duration"), (8, "Removes MP Cost and restores 200 MP on hit"), (8, "50% chance to trigger [Debilitating Smash] on hit"), (12, "-2s cooldown"), (16, "AoE Stun") },
        [12110000] = new[] { (5, "+1 consecutive use"), (10, "Changes to mobile skill"), (15, "+20% Move Speed for 3s on Block"), (20, "Restores 10% HP once on Block") },
        [12120000] = new[] { (5, "Adds 10% PvE Damage Tolerance reduction and 5% PvP Damage Tolerance reduction effect to Shrink"), (10, "+10% Shrink Attack reduction"), (15, "-5s cooldown"), (20, "+2s Taunt duration, +5s Shrink duration") },
        [12130000] = new[] { (8, "Moves to the target if target has Incapacitated Immunity"), (8, "-20% Status Effect Resist for 5s on hit"), (8, "Resets cooldown on defeating an enemy"), (12, "10% Max HP Protective Shield"), (16, "50% chance to Stun for 3s") },
        [12190000] = new[] { (5, "+10% all Element Tolerance for the duration"), (10, "+20% Block for the duration"), (15, "x1.5 [Ironclad Defense] effect for the duration"), (20, "+20% PvE Damage Tolerance increase and +10% PvP Damage Tolerance increase") },
        [12200000] = new[] { (5, "+20% Ailment-type, Mental-type Resist for the duration"), (10, "+20% Move Speed for the duration"), (15, "x1.5 [Warding Shield] effect for the duration"), (20, "+50% Impact-type Resist increase") },
        [12220000] = new[] { (5, "50% chance to inflict Stun for 3s on hit"), (10, "20% of Max HP as Protective Shield for 10s on use"), (15, "-30s cooldown"), (20, "Up to +20% PvE Damage Tolerance and +10% PvP Damage Tolerance when more targets hit") },
        [12230000] = new[] { (5, "+5% Defense for the duration"), (10, "x1.5 [Insulting Roar] effect for the duration"), (15, "x1.5 [Fury] effect for the duration"), (20, "+10% Incoming Heal for the duration") },
        [12240000] = new[] { (8, "Absorbs 1% HP"), (8, "Deals extra damage on attacking a target afflicted with Impact-type status"), (8, "Extra damage on hit"), (12, "Critical Hit on hit"), (16, "Remove cooldown") },
        [12250000] = new[] { (5, "Restores 25% of Max HP once if hit during Comrade in Arms while HP is 25% or less"), (10, "x1.5 [Guarding Seal] Protective Shield effect for the duration"), (15, "x1.5 [Block Pain] effect for the duration"), (20, "Restores 50% of caster's Max HP when the effect ends") },
        [12260000] = new[] { (8, "Adds [Capture] Chain Skill"), (8, "Restores 1000 Stamina on using [Defiance]"), (8, "Restores 20% HP on using [Defiance]"), (12, "+2s Tenacity duration"), (16, "+50% PvE Damage Tolerance and +25% PvP Damage Tolerance for Tenacity duration") },
        [12270000] = new[] { (8, "30% chance to inflict Stun for 3s"), (8, "+3s Debilitate duration"), (8, "-60% Incoming Heal during Debilitate"), (12, "Ignores Block and Evasion and lands as Multi-Hit"), (16, "25% chance to reset cooldown on Block") },
        [12300000] = new[] { (8, "+50% Multi-Hit on hit"), (8, "+20% Knockdown Chance"), (8, "+100% damage to targets with Incapacitated Immunity"), (12, "-10s cooldown"), (16, "Changes to AoE Skill") },
        [12310000] = new[] { (5, "Up to +20% damage when less targets hit"), (10, "+50 Stagger Gauge Damage"), (15, "+10% PvE Damage Boost and +5% PvP Damage Boost for 10s on hit"), (20, "+25% Stun Chance") },
        [12320000] = new[] { (5, "+20% all Element Tolerance for Protective Shield duration"), (10, "+2s Protective Shield duration"), (15, "+20% PvE Damage Tolerance and +10% PvP Damage Tolerance for Protective Shield duration"), (20, "Restores 20% of Max HP when Protective Shield is removed") },
        [12340000] = new[] { (8, "Absorbs 5% HP"), (8, "Restores 120 MP on hit"), (8, "Changes to mobile skill"), (12, "Multi-Hit on hit"), (16, "-1s all cooldowns on hit") },
        [12350000] = new[] { (8, "-5s cooldown"), (8, "+100 Block during Warding"), (8, "Heal over Time during Warding"), (12, "Adds PvE Damage Tolerance and PvP Damage Tolerance increase effect when more targets hit to Warding"), (16, "+10% PvE Damage Tolerance and +5% PvP Damage Tolerance to party members on skill use") },
        [12410000] = new[] { (5, "-15s cooldown"), (10, "Inflict Exposed for 5s on hit"), (15, "Critical Hit on hit"), (20, "+30% damage on attacking a target inflicted with Impact-type status") },
        [12430000] = new[] { (8, "Restores 300 Stamina on hit"), (8, "+10m Range"), (8, "Changes to Charge Skill and deals AoE damage"), (12, "-10s cooldown"), (16, "+25% Stun Chance") },
        [12440000] = new[] { (8, "+20% MP restored"), (8, "Absorbs 1% HP"), (8, "+50% Multi-Hit on hit"), (12, "-2s [Warding Strike] cooldown on hit"), (16, "Adds [Threatening Blow] Chain Skill") },
        [12450000] = new[] { (5, "+10% Multi-Hit Chance for duration"), (10, "+10% Weapon Damage Boost for duration"), (15, "+20% Attack increase proportional to Defense"), (20, "-30s cooldown") },
        [12700000] = new[] { (5, "+20% Attack for 5s on hit"), (10, "500 MP damage on hit"), (15, "+10m Range"), (20, "+20% Stun Chance") },
    };

    private static string ResolveArcanaSlotName(int slotPos, string fallback) => slotPos switch
    {
        41 => "Chalice",
        42 => "Parchment",
        43 => "Compass",
        44 => "Bell",
        45 => "Mirror",
        46 => "Scales",
        _ => fallback
    };

    // ==================== PINNED CHARACTERS (ZERO DEMO PINS!) ====================

    private void PurgeLegacyDemoPins()
    {
        try
        {
            var current = _store.Read("pinned.json", () => new List<CharacterSummaryDto>());
            if (current.Any(c => c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase)))
            {
                current.RemoveAll(c => c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase));
                _store.Write("pinned.json", current);
            }
        }
        catch { }
    }

    public List<CharacterSummaryDto> GetPinned()
    {
        var list = _store.Read("pinned.json", () => new List<CharacterSummaryDto>());
        if (list.Any(c => c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase)))
        {
            list = list.Where(c => !c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase)).ToList();
            _store.Write("pinned.json", list);
        }
        return list;
    }

    public List<CharacterSummaryDto> PinCharacter(CharacterSummaryDto character)
    {
        if (string.IsNullOrWhiteSpace(character.Id))
            character.Id = "pin-" + Guid.NewGuid().ToString("N")[..8];

        return _store.Update("pinned.json", () => new List<CharacterSummaryDto>(), list =>
        {
            list.RemoveAll(c => c.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase));
            var idx = list.FindIndex(c =>
                string.Equals(c.Id, character.Id, StringComparison.OrdinalIgnoreCase) ||
                (string.Equals(c.Name, character.Name, StringComparison.OrdinalIgnoreCase) &&
                 c.ServerId == character.ServerId && character.ServerId > 0));

            if (idx >= 0)
                list[idx] = character;
            else
                list.Add(character);
            return list;
        });
    }

    public List<CharacterSummaryDto> UnpinCharacter(string id)
    {
        return _store.Update("pinned.json", () => new List<CharacterSummaryDto>(), list =>
        {
            list.RemoveAll(c =>
                string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.Name, id, StringComparison.OrdinalIgnoreCase));
            return list;
        });
    }

    // ==================== NORMALIZATION HELPERS ====================

    /// <summary>
    /// Detects whether <paramref name="id"/> looks like a genuine PlayNC encoded Base64 characterId token
    /// (len >= 12 with '=', '+', '/', '%', '_', '-' OR >= 20 valid Base64 chars) rather than a plain player name
    /// (e.g. a plain display name) or synthetic demo/packet ID.
    /// </summary>
    public static bool IsLikelyPlayNcCharacterId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return false;

        var raw = id.Trim();
        if (raw.StartsWith("demo-", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("pkt-", StringComparison.OrdinalIgnoreCase))
            return false;

        var unescaped = SafeUnescape(raw);
        if (unescaped.Length < 12)
            return false;

        bool hasTokenSymbol = raw.Contains('%');
        foreach (var ch in unescaped)
        {
            bool isAlphaNum = (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9');
            bool isBase64Sym = ch is '=' or '+' or '/' or '_' or '-';
            if (!isAlphaNum && !isBase64Sym)
                return false;
            if (isBase64Sym)
                hasTokenSymbol = true;
        }

        return hasTokenSymbol || unescaped.Length >= 20;
    }

    public static string SafeUnescape(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var current = raw.Trim();
        for (int i = 0; i < 3 && current.Contains('%'); i++)
        {
            try
            {
                var next = Uri.UnescapeDataString(current);
                if (string.Equals(next, current, StringComparison.Ordinal))
                    break;
                current = next;
            }
            catch
            {
                break;
            }
        }
        return current;
    }

    public static string NormalizeProfileImageUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return raw;
        return ProfileImgHost + (raw.StartsWith('/') ? raw : "/" + raw);
    }

    private static string NormalizeCdnUrl(string? raw, string cdnBase)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return raw;
        return cdnBase + (raw.StartsWith('/') ? raw : "/" + raw);
    }

    public static string NormalizeClassName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Sorcerer";
        var c = raw.Trim();
        return c.ToLowerInvariant() switch
        {
            "elementalist" or "beschwörer" or "beschwoerer" or "spiritmaster" or "정령성" => "Spiritmaster",
            "fighter" or "kämpfer" or "kaempfer" or "faustkämpfer" or "faustkaempfer" or "raufbold" or "brawler" or "권성" or "무도가" or "격투가" => "Brawler",
            "gladiator" or "gladi" or "검성" => "Gladiator",
            "templar" or "templer" or "수호성" => "Templar",
            "assassin" or "assassine" or "살성" => "Assassin",
            "ranger" or "jäger" or "jaeger" or "waldläufer" or "waldlaeufer" or "궁성" => "Ranger",
            "sorcerer" or "zauberer" or "magier" or "마도성" => "Sorcerer",
            "cleric" or "kleriker" or "치유성" => "Cleric",
            "chanter" or "kantor" or "호법성" => "Chanter",
            _ => c
        };
    }

    public static string ResolveClassIconUrl(string? className)
    {
        var normalized = NormalizeClassName(className);
        return normalized.ToLowerInvariant() switch
        {
            "templar" => "/assets/classes/templar.png",
            "gladiator" => "/assets/classes/gladiator.png",
            "assassin" => "/assets/classes/assassin.png",
            "ranger" => "/assets/classes/ranger.png",
            "sorcerer" => "/assets/classes/sorcerer.png",
            "spiritmaster" => "/assets/classes/spiritmaster.png",
            "cleric" => "/assets/classes/cleric.png",
            "chanter" => "/assets/classes/chanter.png",
            "brawler" => "/assets/classes/brawler.png",
            _ => ""
        };
    }

    private void PruneExpiredCachesIfNeeded()
    {
        var now = DateTime.UtcNow;
        if (_characterCache.Count > 64)
        {
            foreach (var kv in _characterCache)
            {
                if (kv.Value.ExpiresUtc <= now)
                    _characterCache.TryRemove(kv.Key, out _);
            }
        }
        if (_searchCache.Count > 128)
        {
            foreach (var kv in _searchCache)
            {
                if (kv.Value.ExpiresUtc <= now)
                    _searchCache.TryRemove(kv.Key, out _);
            }
        }
        if (_daevanionCache.Count > 128)
        {
            foreach (var kv in _daevanionCache)
            {
                if (kv.Value.ExpiresUtc <= now)
                    _daevanionCache.TryRemove(kv.Key, out _);
            }
        }
    }

    public static string ResolveFallbackClassByPcId(int pcId) => pcId switch
    {
        >= 5 and <= 8 => "Gladiator",
        >= 9 and <= 12 => "Templar",
        >= 13 and <= 16 => "Ranger",
        >= 17 and <= 20 => "Assassin",
        >= 21 and <= 24 => "Spiritmaster",
        >= 25 and <= 28 => "Sorcerer",
        >= 29 and <= 32 => "Cleric",
        >= 33 and <= 36 => "Chanter",
        >= 45 and <= 48 => "Brawler",
        _ => "Gladiator"
    };

    /// <summary>
    /// Official Aion 2 Rarity Normalization:
    /// PlayNC "Epic" MUST ALWAYS map to "Heroic" (Red)!
    /// </summary>
    public static string NormalizeRarity(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Unique";
        return raw.Trim().ToLowerInvariant() switch
        {
            "epic" or "heroic" or "hero" or "mythic" or "eternal" or "영웅" or "heldenhaft" or "episch" or "전승" or "5" => "Heroic",
            "unique" or "fabled" or "유일" or "einzigartig" or "4" => "Unique",
            "special" or "legend" or "legendary" or "전설" or "spezial" or "besonders" or "3" => "Special",
            "rare" or "superior" or "uncommon" or "희귀" or "selten" or "2" => "Rare",
            "common" or "normal" or "일반" or "gewöhnlich" or "1" => "Common",
            "none" => "None",
            _ => "Unique"
        };
    }

    public static string NormalizeFaction(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Elyos";
        return raw.Contains("asmo", StringComparison.OrdinalIgnoreCase) || raw.Contains("마족") || raw == "2"
            ? "Asmodian"
            : "Elyos";
    }

    private static string? GetStr(JsonElement el, params string[] names)
    {
        foreach (var n in names)
        {
            if (el.TryGetProperty(n, out var v))
            {
                if (v.ValueKind == JsonValueKind.String)
                    return v.GetString();
                if (v.ValueKind == JsonValueKind.Number)
                    return v.GetRawText();
            }
        }
        return null;
    }

    private static int GetInt(JsonElement el, int fallback, params string[] names)
    {
        foreach (var n in names)
        {
            if (el.TryGetProperty(n, out var v))
            {
                if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i))
                    return i;
                if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d))
                    return (int)Math.Round(d);
                if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out var parsed))
                    return parsed;
            }
        }
        return fallback;
    }

    private static bool GetBool(JsonElement el, params string[] names)
    {
        foreach (var n in names)
        {
            if (el.TryGetProperty(n, out var v))
            {
                if (v.ValueKind == JsonValueKind.True) return true;
                if (v.ValueKind == JsonValueKind.False) return false;
                if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i)) return i != 0;
            }
        }
        return false;
    }

    // ==================== FALLBACK DEMO DATA (OFFLINE ONLY — NEVER PINNED) ====================

    private static List<ServerStatusDto> GetFallbackServers(string reg)
    {
        (string Id, string Elyos, string Asmo, int Ping)[] pairs = reg switch
        {
            "eu" => new[]
            {
                ("1301", "Siel", "Israphel", 24),
                ("1302", "Nezekan", "Zikel", 26),
                ("1303", "Vaizel", "Triniel", 27),
                ("1304", "Kaisinel", "Lumiel", 25),
                ("1305", "Yustiel", "Marchutan", 26),
                ("1306", "Ariel", "Azphel", 24)
            },
            "nae" => new[]
            {
                ("1101", "Siel", "Israphel", 94),
                ("1102", "Nezekan", "Zikel", 95),
                ("1103", "Vaizel", "Triniel", 96),
                ("1104", "Kaisinel", "Lumiel", 96),
                ("1105", "Yustiel", "Marchutan", 97),
                ("1106", "Ariel", "Azphel", 95),
                ("1107", "Fregion", "Ereshkigal", 96),
                ("1108", "Meslamtaeda", "Beritra", 97),
                ("1109", "Hithanya", "Nemon", 98)
            },
            "naw" => new[]
            {
                ("1201", "Siel", "Israphel", 146),
                ("1202", "Nezekan", "Zikel", 148),
                ("1203", "Vaizel", "Triniel", 148),
                ("1204", "Kaisinel", "Lumiel", 149),
                ("1205", "Yustiel", "Marchutan", 150)
            },
            "la" => new[]
            {
                ("1401", "Siel", "Israphel", 192),
                ("1402", "Nezekan", "Zikel", 194),
                ("1403", "Vaizel", "Triniel", 195),
                ("1404", "Kaisinel", "Lumiel", 195),
                ("1405", "Yustiel", "Marchutan", 196),
                ("1406", "Ariel", "Azphel", 194)
            },
            "as" => new[]
            {
                ("1501", "Siel", "Israphel", 182),
                ("1502", "Nezekan", "Zikel", 184),
                ("1503", "Vaizel", "Triniel", 185),
                ("1504", "Kaisinel", "Lumiel", 186),
                ("1505", "Yustiel", "Marchutan", 185),
                ("1506", "Ariel", "Azphel", 184),
                ("1507", "Fregion", "Ereshkigal", 186),
                ("1508", "Meslamtaeda", "Beritra", 187),
                ("1509", "Hithanya", "Nemon", 186),
                ("1510", "Nania", "Hadala", 188)
            },
            "kr" => new[]
            {
                ("1001", "Siel-KR", "Israphel-KR", 220),
                ("1002", "Ariel-KR", "Azphel-KR", 226)
            },
            "tw" => new[]
            {
                ("1001", "Siel-TW", "Israphel-TW", 238),
                ("1002", "Ariel-TW", "Azphel-TW", 242)
            },
            _ => new[]
            {
                ("1301", "Siel", "Israphel", 24),
                ("1306", "Ariel", "Azphel", 24)
            }
        };

        var result = new List<ServerStatusDto>();
        foreach (var p in pairs)
        {
            result.Add(new ServerStatusDto
            {
                Id = p.Id,
                Name = NormalizeServerName(p.Elyos),
                PairedWith = NormalizeServerName(p.Asmo),
                Faction = "Elyos",
                Region = reg,
                Status = "Online",
                PopulationPercent = 78,
                PingMs = p.Ping
            });
            result.Add(new ServerStatusDto
            {
                Id = (int.Parse(p.Id) + 1000).ToString(),
                Name = NormalizeServerName(p.Asmo),
                PairedWith = NormalizeServerName(p.Elyos),
                Faction = "Asmodian",
                Region = reg,
                Status = "Online",
                PopulationPercent = 76,
                PingMs = p.Ping + 1
            });
        }
        return result;
    }

    private CharacterDetailDto FindDemoCharacter(string id) =>
        _demoCharacters.FirstOrDefault(c =>
            string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.Name, id, StringComparison.OrdinalIgnoreCase))
        ?? _demoCharacters[0];

    private List<CharacterSummaryDto> FilterDemoCharacters(string keyword, string region, string serverId)
    {
        IEnumerable<CharacterDetailDto> query = _demoCharacters;

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(c =>
                c.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                c.ClassName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                c.Legion.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                c.Server.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(serverId) &&
            !serverId.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(c =>
                c.Server.Contains(serverId, StringComparison.OrdinalIgnoreCase) ||
                c.ServerId.ToString() == serverId);
        }

        var filtered = query.ToList();
        if (!string.IsNullOrWhiteSpace(region) && !region.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var regionMatches = filtered
                .Where(c => string.Equals(c.Region, region, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (regionMatches.Count > 0)
                filtered = regionMatches;
        }

        return filtered
            .OrderByDescending(c => c.CombatPower)
            .Select(c => new CharacterSummaryDto
            {
                Id = c.Id,
                Name = c.Name,
                Server = c.Server,
                ServerId = c.ServerId,
                Region = c.Region,
                Faction = c.Faction,
                ClassName = c.ClassName,
                Level = c.Level,
                CombatPower = c.CombatPower,
                Legion = c.Legion,
                ServerRank = c.ServerRank,
                ProfileImageUrl = c.ProfileImageUrl
            })
            .ToList();
    }

    private static List<CharacterDetailDto> BuildDemoRoster() => new()
    {
        CreateDemo("demo-vaeloria", "Vaeloria", "Ariel", 1306, "eu", "Elyos", "Sorcerer", 45, 248600, "Celestial Vanguard", 14,
            "Conqueror of Abyssal Forge: Ludra", 4420, 1680, 3890, 31400, 2540, 2840000, "Governor",
            "Ludra's Abyssal Spellbook", 15, 4, "Ketu's Eclipse Orb", 15, "Submerged Temple Silk",
            "Magic Boost +42", "Critical Hit +28", "Magic Power +36",
            new[] { "Storm Strike", "Boon of Quickness", "Wintry Armor", "Illusion Storm" },
            new[] { ("Vaizel", 18, 20), ("Ariel", 16, 20), ("Triniel", 14, 20), ("Nezekan", 10, 20) }),

        CreateDemo("demo-drakon", "Drakon", "Lumiel", 2304, "eu", "Asmodian", "Gladiator", 45, 269500, "Iron Legion", 15,
            "Vanguard of Abyssal Forge", 4180, 1620, 3780, 46900, 2540, 2280000, "General",
            "Splendent Ebony Dragon Lord Greatsword", 15, 5, "Splendent Ebony Dragon Lord Guard", 15, "Abyssal Forge Plate",
            "Front Attack Damage Boost +100", "Accuracy Bonus +15", "Weapon Damage Boost +9.6%",
            new[] { "Lunge Stance", "Zikel's Blessing", "Focused Block" },
            new[] { ("Zikel", 20, 20), ("Azphel", 17, 20), ("Nezekan", 15, 20), ("Triniel", 12, 20) })
    };

    private static CharacterDetailDto CreateDemo(
        string id, string name, string server, int serverId, string region, string faction, string className,
        int level, int cp, string legion, int rank, string title,
        int atk, int crit, int acc, int hp, int mres, int ap, string apTitle,
        string mainWeapon, int mainEnchant, int mainExceed, string offhand, int offEnchant, string armorSet,
        string stoneA, string stoneB, string soulstone, string[] stigmas, (string Board, int Open, int Total)[] boards)
    {
        var boardDtos = boards.Select((b, idx) => new DaevanionBoardSummaryDto
        {
            Id = 11 + idx,
            Name = b.Board,
            OpenNodeCount = b.Open,
            TotalNodeCount = b.Total,
            OpenPercent = (int)Math.Round(b.Open * 100.0 / b.Total)
        }).ToList();

        var stigmaDtos = stigmas.Select((s, idx) => new CharacterSkillDto
        {
            Id = 11400000 + idx * 1000,
            Name = s,
            Category = "Dp",
            SkillLevel = 20,
            Equipped = true,
            UnlockedSpecialtySlots = 4,
            SpecialtySource = "unlock-milestones",
            Specialties = StigmaUnlockLevels.Select((lv, sIdx) => new SkillSpecialtyDto
            {
                SlotIndex = sIdx + 1,
                Id = 11400000 + idx * 1000 + sIdx + 1,
                Name = $"Stigma +{lv}",
                Description = $"Unlocks at Stigma Lv. +{lv}",
                Unlocked = true,
                UnlockLevel = lv
            }).ToList()
        }).ToList();

        return new CharacterDetailDto
        {
            Id = id,
            Name = name,
            Server = server,
            ServerId = serverId,
            Region = region,
            Faction = faction,
            ClassName = className,
            Level = level,
            CombatPower = cp,
            ItemLevel = 3420,
            Legion = legion,
            ServerRank = rank,
            Title = title,
            TitleGrade = "Heroic",
            AttackPower = atk,
            CritRate = crit,
            Accuracy = acc,
            MaxHp = hp,
            MagicResist = mres,
            AbyssRankPoints = ap,
            AbyssRankTitle = apTitle,
            AvailableSkillPoints = Math.Max(0, level * 4 + 20),
            Stats = new List<CharacterStatDto>
            {
                new() { Name = "Attack Power", Type = "Attack", Value = atk },
                new() { Name = "Crit Rate", Type = "Crit", Value = crit },
                new() { Name = "Accuracy", Type = "Accuracy", Value = acc },
                new() { Name = "Max HP", Type = "HP", Value = hp },
                new() { Name = "Magic Resist", Type = "MagicResist", Value = mres }
            },
            Equipment = new List<EquipmentSlotDto>
            {
                new() { Slot = "MainHand", SlotPos = 1, ItemName = mainWeapon, Rarity = "Heroic", EnchantLevel = mainEnchant, ExceedLevel = mainExceed, ItemLevel = 102, SoulBindRate = 100, Manastones = new() { stoneA, stoneA, stoneB, stoneB }, BonusStats = new() { "Combat Speed +13%", "Weapon Damage Boost +9.6%", "Damage Boost +7.3%", "Multi-Hit Chance +9.6%" } },
                new() { Slot = "SubHand", SlotPos = 2, ItemName = offhand, Rarity = "Heroic", EnchantLevel = offEnchant, ExceedLevel = 3, ItemLevel = 100, SoulBindRate = 100, Manastones = new() { stoneA, stoneB, stoneB }, BonusStats = new() { "Damage Boost +6.8%", "Critical Hit +85", "Might +28" } },
                new() { Slot = "Torso", SlotPos = 4, ItemName = $"{armorSet} Cuirass", Rarity = "Heroic", EnchantLevel = 15, ExceedLevel = 2, ItemLevel = 98, SoulBindRate = 95, Manastones = new() { stoneA, stoneA, stoneB }, BonusStats = new() { "Boss Damage Boost +5.5%", "Critical Hit +74", "HP +1200" } },
                new() { Slot = "Gloves", SlotPos = 6, ItemName = $"{armorSet} Gauntlets", Rarity = "Unique", EnchantLevel = 15, ExceedLevel = 1, ItemLevel = 95, SoulBindRate = 90, Manastones = new() { stoneA, stoneB }, BonusStats = new() { "Combat Speed +8%", "Weapon Damage Boost +6.2%" } },
                new() { Slot = "Necklace", SlotPos = 10, ItemName = "Abyssal Forge Pendant", Rarity = "Heroic", EnchantLevel = 12, ItemLevel = 96, SoulBindRate = 100, Manastones = new() { soulstone }, BonusStats = new() { "Damage Boost +6.5%", "Multi-Hit Chance +7.2%" } }
            },
            Arcanas = new List<EquipmentSlotDto>
            {
                new() { Slot = "Chalice", SlotPos = 41, ItemName = "Chalice of Punishment", Rarity = "Unique", EnchantLevel = 5, ItemLevel = 90, SetName = "Punishing Overture", SetEquippedCount = 4, SetBonuses = new() { "2-Set: +5% PvE Damage Tolerance", "4-Set: +100 PvE Attack, +5% Boss Damage Boost" } },
                new() { Slot = "Parchment", SlotPos = 42, ItemName = "Parchment of Punishment", Rarity = "Unique", EnchantLevel = 5, ItemLevel = 90, SetName = "Punishing Overture", SetEquippedCount = 4 }
            },
            StigmaSkills = stigmaDtos,
            Stigmas = stigmaDtos.Select(s => $"{s.Name} Lv.{s.SkillLevel}").ToList(),
            DaevanionBoards = boardDtos,
            DaevanionNodes = boardDtos.Select(b => $"{b.Name} ({b.OpenNodeCount}/{b.TotalNodeCount} · {b.OpenPercent}%)").ToList(),
            LastUpdatedUtc = DateTime.UtcNow.ToString("O")
        };
    }
}

}

namespace Aion2Companion.Server.Models
{
    public sealed class AbyssRankSummaryDto
    {
        public string RankName { get; set; } = "";
        public int Tier { get; set; }
        public int GradeId { get; set; }
        public int Points { get; set; }
        public int RankPosition { get; set; }
        public string IconUrl { get; set; } = "";
    }
}
