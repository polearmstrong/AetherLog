using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Unicode;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Pure C# LZ4 raw block decoder (standard LZ4 block format, zero external dependencies).
/// </summary>
public static class Lz4BlockDecoder
{
    public static int Decode(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        int s = 0;
        int d = 0;

        while (s < src.Length)
        {
            byte token = src[s++];
            int literalLen = token >> 4;
            if (literalLen == 15)
            {
                bool terminated = false;
                while (s < src.Length)
                {
                    byte ext = src[s++];
                    if (literalLen > src.Length - s && ext == 255)
                        return -1;
                    literalLen += ext;
                    if (literalLen > dst.Length - d || literalLen > src.Length - s)
                        return -1;
                    if (ext != 255)
                    {
                        terminated = true;
                        break;
                    }
                }
                if (!terminated)
                    return -1;
            }

            if (literalLen < 0 || literalLen > src.Length - s || literalLen > dst.Length - d)
                return -1;

            src.Slice(s, literalLen).CopyTo(dst.Slice(d, literalLen));
            s += literalLen;
            d += literalLen;

            if (s >= src.Length || d >= dst.Length)
                break;

            if (s + 2 > src.Length)
                return -1;

            int offset = src[s] | (src[s + 1] << 8);
            s += 2;
            if (offset <= 0 || offset > d)
                return -1;

            int matchLen = (token & 0x0F) + 4;
            if ((token & 0x0F) == 15)
            {
                bool terminated = false;
                while (s < src.Length)
                {
                    byte ext = src[s++];
                    matchLen += ext;
                    if (matchLen > dst.Length - d)
                        return -1;
                    if (ext != 255)
                    {
                        terminated = true;
                        break;
                    }
                }
                if (!terminated)
                    return -1;
            }

            if (matchLen < 4 || matchLen > dst.Length - d)
                return -1;

            int matchPos = d - offset;
            for (int i = 0; i < matchLen; i++)
            {
                dst[d++] = dst[matchPos++];
            }
        }

        return d;
    }
}

/// <summary>
/// Byte-aligned little-endian reader with an independent 1-byte bit buffer,
/// matching the exact Aion 2 S2C wire serialization format.
/// </summary>
public ref struct Aion2BinaryReader
{
    private readonly ReadOnlySpan<byte> _data;
    private int _pos;
    private byte _bitBuffer;
    private int _bitsLeft;

    public Aion2BinaryReader(ReadOnlySpan<byte> data, int offset = 0)
    {
        _data = data;
        _pos = offset;
        _bitBuffer = 0;
        _bitsLeft = 0;
    }

    public int Position => _pos;
    public int Remaining => _data.Length - _pos;

    public bool TryReadU8(out byte value)
    {
        if (_pos >= _data.Length)
        {
            value = 0;
            return false;
        }
        value = _data[_pos++];
        return true;
    }

    public bool TryReadU16(out ushort value)
    {
        if (_pos + 2 > _data.Length)
        {
            value = 0;
            return false;
        }
        value = (ushort)(_data[_pos] | (_data[_pos + 1] << 8));
        _pos += 2;
        return true;
    }

    public bool TryReadU32(out uint value)
    {
        if (_pos + 4 > _data.Length)
        {
            value = 0;
            return false;
        }
        value = BinaryPrimitives.ReadUInt32LittleEndian(_data.Slice(_pos, 4));
        _pos += 4;
        return true;
    }

    public bool TryReadU64(out ulong value)
    {
        if (_pos + 8 > _data.Length)
        {
            value = 0;
            return false;
        }
        value = BinaryPrimitives.ReadUInt64LittleEndian(_data.Slice(_pos, 8));
        _pos += 8;
        return true;
    }

    public bool TryReadVarInt(out uint value)
    {
        value = 0;
        int shift = 0;
        for (int i = 0; i < 5; i++)
        {
            if (!TryReadU8(out byte b))
                return false;
            value |= (uint)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
                return true;
            shift += 7;
        }
        return false;
    }

    public bool TryReadVarInt64(out ulong value)
    {
        value = 0;
        int shift = 0;
        for (int i = 0; i < 10; i++)
        {
            if (!TryReadU8(out byte b))
                return false;
            value |= (ulong)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
                return true;
            shift += 7;
        }
        return false;
    }

    public bool TryReadBit(out bool bit)
    {
        if (_bitsLeft == 0)
        {
            if (!TryReadU8(out _bitBuffer))
            {
                bit = false;
                return false;
            }
            _bitsLeft = 8;
        }
        bit = (_bitBuffer & 0x01) != 0;
        _bitBuffer >>= 1;
        _bitsLeft--;
        return true;
    }

    public bool TrySkip(int count)
    {
        if (count < 0 || count > _data.Length - _pos)
            return false;
        _pos += count;
        return true;
    }

    public bool TryReadLengthPrefixedString(out string value)
    {
        value = "";
        if (!TryReadU8(out byte len))
            return false;
        if (_pos + len > _data.Length)
            return false;
        value = Encoding.UTF8.GetString(_data.Slice(_pos, len));
        _pos += len;
        return true;
    }
}

public sealed record Aion2DamageEvent(
    ulong ActorId,
    ulong TargetId,
    int SkillCode,
    string SkillName,
    string? ClassName,
    long Amount,
    bool IsCrit,
    bool IsHeal,
    bool IsDot,
    string AttackAngle,
    long BaseDamage = 0,
    long MultihitDamage = 0,
    int MultihitCount = 0,
    bool IsBackAttack = false,
    bool IsFrontAttack = false,
    bool IsDoubleDamage = false,
    bool IsPerfect = false,
    bool IsParry = false,
    int PowerScalar = 0,
    bool IsSummon = false);

public sealed record Aion2RemainHpEvent(
    ulong EntityId,
    ulong CurrentHp,
    ulong? MaxHp = null,
    bool HasCurrentHp = true);
public sealed record Aion2MobSummonEvent(ulong EntityId, int MobCode, string MobName, bool IsBoss, bool IsDummy, ulong MaxHp, ulong? OwnerId);
public sealed record Aion2PlayerInfoEvent(ulong EntityId, string PlayerName, int ServerId, string? ClassName, int CombatPower, bool IsSelf);
public sealed record Aion2EntityDeathEvent(
    ulong EntityId,
    ulong KillerEntityId = 0,
    int KillerServerId = 0,
    string? KillerName = null);

public sealed record Aion2AbyssMatchupServer(int ServerId, int Side);
public sealed record Aion2AbyssMatchupEvent(List<Aion2AbyssMatchupServer> Servers, DateTime TimestampUtc);

public sealed record Aion2AbyssArtifactWarEntry(uint EventId, int Layer, long SinceMs, long UntilMs);
public sealed record Aion2AbyssArtifactEntry(uint ArtifactId, string Name, int Layer, byte OwnerCode, string OwnerFaction);
public sealed record Aion2AbyssZoneEvent(
    bool IsEntry,
    int Layer,
    List<Aion2AbyssArtifactWarEntry> Wars,
    List<Aion2AbyssArtifactEntry> Artifacts,
    DateTime TimestampUtc);

public sealed record Aion2LootDropEvent(
    ulong SourceEntityId,
    uint ItemId,
    uint Count,
    byte OwnerKind,
    ulong OwnerId,
    bool IsGainedPacket,
    byte ChangeKind,
    ulong StackTotal,
    DateTime TimestampUtc);

public sealed record Aion2FlightPowerEvent(
    ulong EntityId,
    double? CurrentFp,
    double? MaxFp,
    uint? RawCurrentFp,
    uint? RawMaxFp,
    DateTime TimestampUtc);

public sealed record Aion2SkillCastEvent(
    ulong ActorId,
    ulong TargetId,
    int SkillCode,
    string SkillName,
    string? ClassName,
    string SkillIconUrl,
    DateTime TimestampUtc);

public sealed record Aion2BuffEffectEvent(
    ulong TargetId,
    ulong SourceId,
    int SkillCode,
    string SkillName,
    string SkillIconUrl,
    int DurationMs,
    int Stacks,
    bool IsDebuff,
    bool IsLossOfControl,
    DateTime TimestampUtc);

public sealed record Aion2BuffRemovedEvent(
    ulong TargetId,
    int SkillCode,
    DateTime TimestampUtc);

public sealed record Aion2PartyMemberInfo(
    ulong EntityId,
    string Name,
    string? ClassName,
    int ServerId,
    bool IsLeader,
    bool? IsReady = null);

public sealed record Aion2PartyInfoEvent(
    List<Aion2PartyMemberInfo> Members,
    DateTime TimestampUtc,
    bool IsReadyCheckPacket = false);

public interface IAion2CombatSink
{
    void OnDamageOrHeal(Aion2DamageEvent ev);
    void OnRemainHp(Aion2RemainHpEvent ev);
    void OnMobSummon(Aion2MobSummonEvent ev);
    void OnPlayerInfo(Aion2PlayerInfoEvent ev);
    void OnEntityDeath(Aion2EntityDeathEvent ev);
    void OnPacketMatched();
    void OnIncomingDamage(Aion2DamageEvent ev) { }
    void OnSkillCast(Aion2SkillCastEvent ev) { }
    void OnBuffEffect(Aion2BuffEffectEvent ev) { }
    void OnBuffRemoved(Aion2BuffRemovedEvent ev) { }
    void OnPartyInfo(Aion2PartyInfoEvent ev) { }
    void OnAbyssMatchup(Aion2AbyssMatchupEvent ev) { }
    void OnAbyssZoneEntered(Aion2AbyssZoneEvent ev) { }
    void OnAbyssArtifactsUpdated(Aion2AbyssZoneEvent ev) { }
    void OnLootDropped(Aion2LootDropEvent ev) { }
    void OnFlightPowerUpdated(Aion2FlightPowerEvent ev) { }
    void OnHeartbeatSeen() { }
    void OnPingResponse(long clientSentRaw, DateTime arrivalUtc) { }
    void OnSocialRosterNamesSpotted(IReadOnlyList<string> candidateNames) { }
}

/// <summary>
/// Per-flow TCP sequence reassembler so TCP retransmissions and small out-of-order segments
/// never corrupt the Aion 2 varint/LZ4 packet stream.
/// </summary>
public sealed class TcpFlowReassembler
{
    private const int MaxOutOfOrderSegments = 256;
    private const int MaxOutOfOrderBytes = 2 * 1024 * 1024;
    private const long MaxGapWaitTicks = 600 * TimeSpan.TicksPerMillisecond;

    private bool _initialized;
    private uint _nextExpectedSeq;
    private int _pendingBytes;
    private long _gapStartUtcTicks;
    private readonly SortedDictionary<uint, byte[]> _pending = new();

    public void Reset()
    {
        _initialized = false;
        _nextExpectedSeq = 0;
        _pendingBytes = 0;
        _gapStartUtcTicks = 0;
        _pending.Clear();
    }

    public void FeedSegment(
        uint seq,
        ReadOnlySpan<byte> payload,
        Action<ReadOnlySpan<byte>> onInOrderPayload,
        Action? onGapDetected = null)
    {
        if (payload.IsEmpty)
            return;

        if (!_initialized)
        {
            _initialized = true;
            _nextExpectedSeq = unchecked(seq + (uint)payload.Length);
            onInOrderPayload(payload);
            return;
        }

        int diff = unchecked((int)(seq - _nextExpectedSeq));

        if (diff == 0)
        {
            // Exact in-order segment
            _nextExpectedSeq = unchecked(_nextExpectedSeq + (uint)payload.Length);
            onInOrderPayload(payload);
            DrainPending(onInOrderPayload);
            return;
        }

        if (diff < 0)
        {
            // Retransmission or partial overlap (unsigned distance avoids int.MinValue negation overflow)
            uint backDist = unchecked(_nextExpectedSeq - seq);
            if (backDist >= (uint)payload.Length)
                return; // Complete duplicate — ignore

            var fresh = payload.Slice((int)backDist);
            _nextExpectedSeq = unchecked(_nextExpectedSeq + (uint)fresh.Length);
            onInOrderPayload(fresh);
            DrainPending(onInOrderPayload);
            return;
        }

        // Future out-of-order segment
        if (diff > 512 * 1024)
        {
            // Huge jump (likely new connection or severe drop) — notify gap & resync to current seq
            _pending.Clear();
            _pendingBytes = 0;
            _gapStartUtcTicks = 0;
            onGapDetected?.Invoke();
            _nextExpectedSeq = unchecked(seq + (uint)payload.Length);
            onInOrderPayload(payload);
            return;
        }

        if (_pending.Count == 0)
            _gapStartUtcTicks = DateTime.UtcNow.Ticks;

        if (_pending.TryGetValue(seq, out var existing))
        {
            if (existing.Length < payload.Length)
            {
                _pendingBytes += payload.Length - existing.Length;
                _pending[seq] = payload.ToArray();
            }
        }
        else
        {
            _pending[seq] = payload.ToArray();
            _pendingBytes += payload.Length;
        }

        bool stalledTooLong = _gapStartUtcTicks > 0 &&
                              (DateTime.UtcNow.Ticks - _gapStartUtcTicks) >= MaxGapWaitTicks;

        if (_pending.Count > MaxOutOfOrderSegments || _pendingBytes > MaxOutOfOrderBytes || stalledTooLong)
        {
            // Queue full or gap stalled past Fast-Retransmit window — advance cleanly to earliest pending segment
            uint earliestKey = 0;
            int earliestDiff = int.MaxValue;
            foreach (var k in _pending.Keys)
            {
                int d = unchecked((int)(k - _nextExpectedSeq));
                if (d < earliestDiff)
                {
                    earliestDiff = d;
                    earliestKey = k;
                }
            }

            var seg = _pending[earliestKey];
            _pending.Remove(earliestKey);
            _pendingBytes = Math.Max(0, _pendingBytes - seg.Length);

            if (earliestDiff < 0)
            {
                uint overlap = unchecked(_nextExpectedSeq - earliestKey);
                if (overlap < (uint)seg.Length)
                {
                    var slice = seg.AsSpan((int)overlap);
                    _nextExpectedSeq = unchecked(_nextExpectedSeq + (uint)slice.Length);
                    onInOrderPayload(slice);
                }
            }
            else
            {
                if (earliestDiff > 0)
                    onGapDetected?.Invoke();
                _nextExpectedSeq = unchecked(earliestKey + (uint)seg.Length);
                onInOrderPayload(seg);
            }

            DrainPending(onInOrderPayload);
            _gapStartUtcTicks = _pending.Count > 0 ? DateTime.UtcNow.Ticks : 0;
        }
    }

    private void DrainPending(Action<ReadOnlySpan<byte>> onInOrderPayload)
    {
        while (_pending.Count > 0)
        {
            // Find any buffered segment whose seq <= _nextExpectedSeq (wrapping-safe)
            uint? readyKey = null;
            foreach (var k in _pending.Keys)
            {
                int d = unchecked((int)(k - _nextExpectedSeq));
                if (d <= 0)
                {
                    readyKey = k;
                    break;
                }
            }

            if (!readyKey.HasValue)
                break;

            var key = readyKey.Value;
            var seg = _pending[key];
            _pending.Remove(key);
            _pendingBytes = Math.Max(0, _pendingBytes - seg.Length);

            uint overlap = unchecked(_nextExpectedSeq - key);
            if (overlap >= (uint)seg.Length)
                continue;

            var slice = seg.AsSpan((int)overlap);
            _nextExpectedSeq = unchecked(_nextExpectedSeq + (uint)slice.Length);
            onInOrderPayload(slice);
        }

        if (_pending.Count == 0)
        {
            _pendingBytes = 0;
            _gapStartUtcTicks = 0;
        }
    }
}

/// <summary>
/// Byte-accurate Aion 2 S2C frame accumulator, recursive 0xFFFF LZ4 unpacker,
/// and combat / entity / self-character packet decoder.
/// </summary>
public class Aion2PacketEngine
{
    private const int MaxStreamBufferBytes = 4 * 1024 * 1024;
    private const int MaxPacketBytes = 65_535;
    private const int MaxFragmentWaitBytes = 65_535;
    private const int MaxBundleWaitBytes = 1_048_576;
    private const int MaxBundleDecompressedBytes = 4_000_000;
    private const int MaxLz4UncompressedBytes = 4_000_000;
    private const ulong MaxPlausibleEntityHp = 10_000_000_000UL;

    private const ushort AbyssMatchupOpcode = 0x400A;     // wire: 0A 40
    private const ushort AbyssEntryOpcode = 0xE305;       // wire: 05 E3
    private const ushort AbyssArtifactsOpcode = 0xE307;   // wire: 07 E3
    private const ushort LootDroppedOpcode = 0x561E;      // wire: 1E 56
    private const ushort ItemsGainedOpcode = 0x561B;      // wire: 1B 56
    private const ushort PingResponseOpcode = 0x3603;     // wire: 03 36
    private const ushort OtherPlayersAltOpcode = 0x3644;  // wire: 44 36 (post-June 2026 OtherPlayersInfo)
    private const ushort SkillCastAltOpcode = 0x381C;     // wire: 1C 38 (EU/Global SkillCast/SkillUse)
    private const ushort PartyInfoAltOpcode = 0x9701;     // wire: 01 97 (Party roster update)
    private const ushort PartyReadyCheckOpcode = 0x9703;  // wire: 03 97 (Party Ready Check status)
    private const ushort PartyReadyCheckAltOpcode = 0x9704; // wire: 04 97 (Party Ready Check response)

    private readonly Aion2CatalogService _catalog;
    private readonly IAion2CombatSink _sink;
    private readonly byte[] _heartbeatPattern;
    private readonly ushort _damageOpcode;
    private readonly ushort _dotDamageOpcode;
    private readonly ushort _skillCastOpcode;
    private readonly ushort _buffEffectOpcode;
    private readonly ushort _buffEffectAltOpcode;
    private readonly ushort _buffRemovedOpcode;
    private readonly ushort _partyInfoOpcode;
    private readonly ushort _remainHpOpcode;
    private readonly ushort _mobSummonOpcode;
    private readonly ushort _playerInfoOpcode;
    private readonly ushort _otherPlayersOpcode;
    private readonly ushort _entityDeathOpcode;

    private static readonly string[] LossOfControlKeywords =
    {
        "stun", "fear", "sleep", "silence", "root", "bind", "freeze", "paralyze",
        "knockdown", "knockback", "knock", "aerial", "petrify", "shock", "snare", "blind",
        "pull", "grapple", "aether's hold", "aether hold", "shackle", "stumble", "spin",
        "ankle slice", "crushing wave", "leaping slam", "body smash", "shield bash",
        "ferocious strike", "seismic", "uppercut", "vacuum choke", "capturing", "doom lure",
        "illusion chains", "chain of", "airbind", "entangle", "immob", "incapacit",
        "polymorph", "stagger", "daze", "disarm", "terrify", "shriek", "trip",
        "betäub", "furcht", "schlaf", "stille", "fessel", "lähm", "niederschlag",
        "rückstoß", "zurückstoß", "versteiner", "einfrier", "blend", "ketten", "griff",
        "schock", "stolper", "luftfessel", "knöchelschnitt", "schildschlag", "körperschmetter"
    };

    private static readonly string[] DebuffKeywords =
    {
        "poison", "bleed", "burn", "curse", "weaken", "vulnerability", "shred",
        "corrode", "blight", "choke", "slow", "reduce", "debuff", "hex", "mark",
        "frostbite", "ignite", "decay", "wound", "rupture", "erosion", "corrupt",
        "plague", "venom", "toxic", "hemorrhage", "lacerat", "scorch", "sear",
        "chill", "sunder", "expose", "breach", "shatter", "drain", "siphon", "leech",
        "afflict", "agony", "torment", "gift", "blut", "brand", "brenn", "fluch",
        "schwäch", "verlangsam", "vergift", "wunde", "zerreiß", "korros"
    };

    private static readonly string[] BuffKeywords =
    {
        "blessing", "mantra", "aegis", "shield", "barrier", "protection", "berserk",
        "fury", "iron skin", "determination", "word of protection", "word of",
        "recovery", "sprint", "quickness", "wisdom", "boon", "aura", "vigor",
        "ward", "empyrean", "armor", "stance", "fortitude", "haste", "celerity",
        "devotion", "benediction", "grace", "sanctuary", "valor", "steel wall",
        "radiant", "splendor", "ripple", "rebirth", "regen", "mend", "cleanse",
        "segen", "schild", "barriere", "schutz", "raserei", "zorn", "eisenhaut",
        "entschlossen", "erholung", "heilung", "tempo", "weisheit", "rüstung", "haltung"
    };

    private static readonly string[] ForbiddenSocialNameTokens =
    {
        "UT_", "BP_", "UI_", "STR_", "NPC_", "SKILL_", "ITEM_",
        "AION", "GUILD", "LEGION", "DEFAULT", "NONE", "NULL", "SERVER", "CHANNEL"
    };

    private sealed record SocialSelfContext(
        string SelfName,
        string LegionName,
        byte[] SelfUtf8Exact,
        byte[] SelfUtf8Lower,
        byte[] SelfUtf8Upper,
        byte[] LegionUtf8Exact,
        byte[] LegionUtf8Lower,
        byte[] LegionUtf8Upper)
    {
        public static readonly SocialSelfContext Empty = new(
            "", "",
            Array.Empty<byte>(), Array.Empty<byte>(), Array.Empty<byte>(),
            Array.Empty<byte>(), Array.Empty<byte>(), Array.Empty<byte>());

        public bool HasSelf => SelfName.Length >= 3 && SelfUtf8Exact.Length > 0;
        public bool HasLegion => LegionName.Length >= 2 && LegionUtf8Exact.Length > 0;
    }

    private readonly List<byte> _buffer = new(65536);
    private readonly Dictionary<ulong, ulong> _summonOwners = new();
    private readonly HashSet<ulong> _knownSummonEntities = new();
    private readonly HashSet<ulong> _knownPlayerEntities = new();
    private readonly Dictionary<ulong, string> _knownPlayerClasses = new();
    private readonly Dictionary<ulong, string> _knownPlayerNames = new();
    private readonly HashSet<ulong> _knownMobEntities = new();
    private readonly Dictionary<uint, ulong> _itemStackTotals = new();
    private string _selfServerRegion = "";
    private string _knownSelfName = "";
    private string _knownLegionName = "";
    private SocialSelfContext _socialContext = SocialSelfContext.Empty;

    private volatile bool _isSynchronized;
    private long _heartbeatsSeen;
    private long _framesDecoded;
    private long _lz4BundlesDecoded;
    private long _lz4BundlesFailed;
    private long _streamGapsDetected;
    private readonly object _diagLock = new();
    private readonly Dictionary<ushort, long> _decodedOpcodeCounts = new();

    public bool IsSynchronized
    {
        get => _isSynchronized;
        private set => _isSynchronized = value;
    }
    public long HeartbeatsSeen => Volatile.Read(ref _heartbeatsSeen);
    public long FramesDecoded => Volatile.Read(ref _framesDecoded);
    public long Lz4BundlesDecoded => Volatile.Read(ref _lz4BundlesDecoded);
    public long Lz4BundlesFailed => Volatile.Read(ref _lz4BundlesFailed);
    public long StreamGapsDetected => Volatile.Read(ref _streamGapsDetected);
    public int KnownPlayerEntitiesCount => _knownPlayerEntities.Count;

    public string GetTopDecodedOpcodesSummary(int maxCount = 8)
    {
        lock (_diagLock)
        {
            if (_decodedOpcodeCounts.Count == 0)
                return "";
            return string.Join(", ", _decodedOpcodeCounts
                .OrderByDescending(kv => kv.Value)
                .Take(Math.Clamp(maxCount, 1, 24))
                .Select(kv => $"0x{kv.Key:X4}:{kv.Value}"));
        }
    }

    private void RecordDecodedOpcode(ushort opcode)
    {
        lock (_diagLock)
        {
            if (_decodedOpcodeCounts.TryGetValue(opcode, out var count))
            {
                _decodedOpcodeCounts[opcode] = count + 1;
            }
            else if (_decodedOpcodeCounts.Count < 256)
            {
                _decodedOpcodeCounts[opcode] = 1;
            }
        }
    }

    public bool IsKnownPlayerEntity(ulong entityId) => _knownPlayerEntities.Contains(entityId);
    public string? GetKnownPlayerClass(ulong entityId) =>
        _knownPlayerClasses.TryGetValue(entityId, out var cls) ? cls : null;

    public Aion2PacketEngine(Aion2CatalogService catalog, ProtocolConfig protocol, IAion2CombatSink sink)
    {
        _catalog = catalog;
        _sink = sink;
        _heartbeatPattern = ParseHexBytes(protocol.HeartbeatHex, new byte[] { 0x0E, 0x00, 0x36 });
        _damageOpcode = ParseHexU16(protocol.DamageOpcodeHex, 0x3804);
        _dotDamageOpcode = ParseHexU16(protocol.DotDamageOpcodeHex, 0x3805);
        _skillCastOpcode = 0x3802;
        _buffEffectOpcode = ParseHexU16(protocol.BuffOpcodeHex, 0x382A);
        _buffEffectAltOpcode = 0x382B;
        _buffRemovedOpcode = 0x382C;
        _partyInfoOpcode = 0x9702;
        _remainHpOpcode = ParseHexU16(protocol.RemainHpOpcodeHex, 0x8D00);
        _mobSummonOpcode = ParseHexU16(protocol.MobSummonOpcodeHex, 0x3641);
        _playerInfoOpcode = ParseHexU16(protocol.PlayerInfoOpcodeHex, 0x3633);
        _otherPlayersOpcode = ParseHexU16(protocol.OtherPlayersOpcodeHex, 0x3645);
        _entityDeathOpcode = ParseHexU16(protocol.EntityDeathOpcodeHex, 0x8D04);
    }

    public void SetKnownSelfContext(string? selfName, string? legionName)
    {
        string normalizedSelf = (selfName ?? "").Trim();
        string normalizedLegion = (legionName ?? "").Trim();
        _knownSelfName = normalizedSelf;
        _knownLegionName = normalizedLegion;

        byte[] selfExact = normalizedSelf.Length >= 3 ? Encoding.UTF8.GetBytes(normalizedSelf) : Array.Empty<byte>();
        byte[] selfLower = normalizedSelf.Length >= 3 ? Encoding.UTF8.GetBytes(normalizedSelf.ToLowerInvariant()) : Array.Empty<byte>();
        byte[] selfUpper = normalizedSelf.Length >= 3 ? Encoding.UTF8.GetBytes(normalizedSelf.ToUpperInvariant()) : Array.Empty<byte>();

        byte[] legionExact = normalizedLegion.Length >= 2 ? Encoding.UTF8.GetBytes(normalizedLegion) : Array.Empty<byte>();
        byte[] legionLower = normalizedLegion.Length >= 2 ? Encoding.UTF8.GetBytes(normalizedLegion.ToLowerInvariant()) : Array.Empty<byte>();
        byte[] legionUpper = normalizedLegion.Length >= 2 ? Encoding.UTF8.GetBytes(normalizedLegion.ToUpperInvariant()) : Array.Empty<byte>();

        Volatile.Write(ref _socialContext, new SocialSelfContext(
            normalizedSelf,
            normalizedLegion,
            selfExact,
            selfLower,
            selfUpper,
            legionExact,
            legionLower,
            legionUpper));
    }

    public void ResetStream()
    {
        _buffer.Clear();
        _summonOwners.Clear();
        _knownSummonEntities.Clear();
        _knownPlayerEntities.Clear();
        _knownPlayerClasses.Clear();
        _knownPlayerNames.Clear();
        _knownMobEntities.Clear();
        _itemStackTotals.Clear();
        _selfServerRegion = "";
        IsSynchronized = false;
    }

    /// <summary>
    /// Called when TcpFlowReassembler had to skip a genuine lost TCP segment.
    /// Drops only the broken partial framing buffer and re-locks on the next 0E 00 36 heartbeat
    /// (~50ms on live Aion 2) without wiping known player/mob/summon entity maps.
    /// </summary>
    public void OnStreamGap()
    {
        _buffer.Clear();
        IsSynchronized = false;
        Interlocked.Increment(ref _streamGapsDetected);
    }

    public void FeedTcpPayload(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty || payload.Length > MaxStreamBufferBytes) return;

        if (_buffer.Count + payload.Length > MaxStreamBufferBytes)
        {
            _buffer.Clear();
            IsSynchronized = false;
        }

        int oldCount = _buffer.Count;
        System.Runtime.InteropServices.CollectionsMarshal.SetCount(_buffer, oldCount + payload.Length);
        payload.CopyTo(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_buffer).Slice(oldCount));

        ProcessBuffer();
    }

    public void DecodeRawFrame(ReadOnlySpan<byte> frame) => DispatchFrame(frame, 0);

    public static int CountHeartbeatOccurrences(ReadOnlySpan<byte> data, ReadOnlySpan<byte> pattern)
    {
        if (pattern.IsEmpty || data.Length < pattern.Length)
            return 0;

        int count = 0;
        int pos = 0;
        while (pos <= data.Length - pattern.Length)
        {
            int idx = data.Slice(pos).IndexOf(pattern);
            if (idx < 0) break;
            count++;
            pos += idx + pattern.Length;
        }
        return count;
    }

    public static byte[] ParseHexBytes(string? hex, byte[] fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            var cleaned = hex.Replace("0x", "", StringComparison.OrdinalIgnoreCase)
                             .Replace(" ", "")
                             .Replace("-", "")
                             .Trim();
            if (cleaned.Length < 2 || cleaned.Length % 2 != 0)
                return fallback;

            var bytes = new byte[cleaned.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = byte.Parse(cleaned.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return bytes;
        }
        catch
        {
            return fallback;
        }
    }

    public static ushort ParseHexU16(string? hex, ushort fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        var cleaned = hex.Trim();
        if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned[2..];
        return ushort.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var val)
            ? val
            : fallback;
    }

    private void ProcessBuffer()
    {
        while (_buffer.Count > 0)
        {
            var span = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_buffer);

            if (!IsSynchronized)
            {
                int hbIdx = span.IndexOf(_heartbeatPattern);
                if (hbIdx < 0)
                {
                    int keep = Math.Max(0, _heartbeatPattern.Length - 1);
                    if (_buffer.Count > keep)
                        _buffer.RemoveRange(0, _buffer.Count - keep);
                    return;
                }

                // Keep the heartbeat bytes at index 0 so the varint length reader consumes
                // all 11 bytes of the 0E-00-36 frame cleanly and lands on the exact next frame!
                if (hbIdx > 0)
                    _buffer.RemoveRange(0, hbIdx);

                IsSynchronized = true;
                continue;
            }

            // 1. Skip ALL leading 0x00 padding bytes so 0x00 never desyncs the stream or drops LZ4 bundles.
            int zeroCount = 0;
            while (zeroCount < span.Length && span[zeroCount] == 0x00)
                zeroCount++;
            if (zeroCount > 0)
            {
                _buffer.RemoveRange(0, zeroCount);
                continue;
            }

            // 2. Peek frame length varint (once synchronized on the plaintext Aion 2 S2C stream,
            //    never attempt TLS record skipping — 0x14..0x17 0x03 0x01..0x04 collides with valid 17..20B frames!).
            if (!TryPeekVarInt(span, out ulong varintVal, out int varintLen))
            {
                if (span.Length < 5)
                    return; // Incomplete varint — wait for next TCP segment
                // 5+ bytes all with continuation bit set -> shift 1 byte to resync
                _buffer.RemoveAt(0);
                continue;
            }

            long packetSizeLong = (long)varintVal + varintLen - 4;
            if (varintVal == 0 || packetSizeLong < varintLen + 2 || packetSizeLong > MaxBundleWaitBytes)
            {
                // Invalid frame length (every valid Aion 2 S2C frame has at least varintLen + 2 opcode bytes)
                _buffer.RemoveAt(0);
                continue;
            }

            int packetSize = (int)packetSizeLong;

            // 3. Smart fragment wait (supports >64KB zone-load / raid FF FF LZ4 bundles up to 1 MB):
            if (packetSize > MaxPacketBytes)
            {
                if (span.Length < varintLen + 7)
                    return; // Wait until enough bytes arrive to inspect a potential 6-7 byte LZ4 bundle header

                if (!IsValidBundleHeaderAt(span, varintLen))
                {
                    _buffer.RemoveAt(0);
                    continue;
                }

                if (span.Length < packetSize)
                    return; // Genuine large LZ4 bundle — wait for remaining TCP segments
            }
            else if (span.Length < packetSize)
            {
                return; // Legitimate TCP fragment — wait for more bytes
            }

            byte[] rented = ArrayPool<byte>.Shared.Rent(packetSize);
            try
            {
                span.Slice(0, packetSize).CopyTo(rented);
                _buffer.RemoveRange(0, packetSize);

                if (packetSize == 11 &&
                    rented[0] == 0x0E && rented[1] == 0x00 && rented[2] == 0x36)
                {
                    Interlocked.Increment(ref _heartbeatsSeen);
                    _sink.OnHeartbeatSeen();
                    continue;
                }

                DispatchFrame(rented.AsSpan(0, packetSize), 0);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    private static bool IsValidBundleHeaderAt(ReadOnlySpan<byte> buffer, int at)
    {
        if (at < 0 || at >= buffer.Length)
            return false;

        int offset = at;
        byte first = buffer[offset];
        if ((first & 0xF0) == 0xF0 && first != 0xFF)
            offset++;

        if (offset + 6 > buffer.Length)
            return false;

        if (buffer[offset] != 0xFF || buffer[offset + 1] != 0xFF)
            return false;

        uint uncompressedSize = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(offset + 2, 4));
        return uncompressedSize >= 1 && uncompressedSize <= MaxBundleDecompressedBytes;
    }

    private void DispatchFrame(ReadOnlySpan<byte> frame, int depth)
    {
        if (frame.Length < 3 || depth > 5)
            return;

        Interlocked.Increment(ref _framesDecoded);

        if (!TryPeekVarInt(frame, out _, out int varintLen))
            return;

        if (varintLen < frame.Length && TryUnpackLz4Bundle(frame.Slice(varintLen), depth))
            return;

        if (TryUnpackLz4Bundle(frame, depth))
            return;

        if (varintLen + 2 > frame.Length)
            return;

        ushort opcode = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(varintLen, 2));
        RecordDecodedOpcode(opcode);

        if (opcode == _damageOpcode)
            TryDecodeDamage(frame);
        else if (opcode == _dotDamageOpcode)
            TryDecodeDotDamage(frame);
        else if (opcode == _skillCastOpcode || opcode == SkillCastAltOpcode)
            TryDecodeSkillCast(frame);
        else if (opcode == _buffEffectOpcode || opcode == _buffEffectAltOpcode)
            TryDecodeBuffEffect(frame, opcode == _buffEffectAltOpcode);
        else if (opcode == _buffRemovedOpcode)
            TryDecodeBuffRemoved(frame);
        else if (opcode == _partyInfoOpcode || opcode == PartyInfoAltOpcode)
            TryDecodePartyInfo(frame);
        else if (opcode == PartyReadyCheckOpcode || opcode == PartyReadyCheckAltOpcode)
            TryDecodePartyReadyCheck(frame);
        else if (opcode == _remainHpOpcode)
            TryDecodeRemainHp(frame);
        else if (opcode == _mobSummonOpcode)
            TryDecodeMobSummon(frame);
        else if (opcode == _playerInfoOpcode)
            TryDecodePlayerInfo(frame);
        else if (opcode == _otherPlayersOpcode || opcode == OtherPlayersAltOpcode)
            TryDecodeOtherPlayersInfo(frame);
        else if (opcode == _entityDeathOpcode)
            TryDecodeEntityDeath(frame);
        else if (opcode == AbyssMatchupOpcode)
            TryDecodeAbyssMatchup(frame);
        else if (opcode == AbyssEntryOpcode)
            TryDecodeAbyssArtifacts(frame, isEntry: true);
        else if (opcode == AbyssArtifactsOpcode)
            TryDecodeAbyssArtifacts(frame, isEntry: false);
        else if (opcode == LootDroppedOpcode)
            TryDecodeLootDropped(frame);
        else if (opcode == ItemsGainedOpcode)
            TryDecodeItemsGained(frame);
        else if (opcode == PingResponseOpcode)
            TryDecodePingResponse(frame);
        else if (frame.Length >= 32 && frame.Length <= 32768 && !IsExcludedSocialHarvestOpcode(opcode))
            TryHarvestSocialRosterNames(frame);
    }

    private bool TryUnpackLz4Bundle(ReadOnlySpan<byte> slice, int depth)
    {
        if (!TryCheckCompressedHeader(slice, out int headerBytes, out int uncompressedSize))
            return false;

        var compressed = slice.Slice(headerBytes);
        if (compressed.IsEmpty)
            return false;

        byte[] decompressed = ArrayPool<byte>.Shared.Rent(uncompressedSize);
        try
        {
            int decodedLen = Lz4BlockDecoder.Decode(compressed, decompressed.AsSpan(0, uncompressedSize));
            if (decodedLen <= 0)
            {
                Interlocked.Increment(ref _lz4BundlesFailed);
                return false;
            }

            Interlocked.Increment(ref _lz4BundlesDecoded);
            RecordDecodedOpcode(0xFFFF);
            ScanInnerFrames(decompressed.AsSpan(0, decodedLen), depth + 1);
            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(decompressed);
        }
    }

    private static bool TryCheckCompressedHeader(ReadOnlySpan<byte> slice, out int headerBytes, out int uncompressedSize)
    {
        headerBytes = 0;
        uncompressedSize = 0;
        if (slice.Length < 7)
            return false;

        int offset = 0;
        byte first = slice[0];
        if ((first & 0xF0) == 0xF0 && first != 0xFF)
            offset = 1;

        if (offset + 6 > slice.Length)
            return false;

        if (slice[offset] != 0xFF || slice[offset + 1] != 0xFF)
            return false;

        int size = BinaryPrimitives.ReadInt32LittleEndian(slice.Slice(offset + 2, 4));
        if (size < 1 || size > MaxLz4UncompressedBytes)
            return false;

        headerBytes = offset + 6;
        uncompressedSize = size;
        return true;
    }

    private void ScanInnerFrames(ReadOnlySpan<byte> buffer, int depth)
    {
        int pos = 0;
        while (pos < buffer.Length)
        {
            while (pos < buffer.Length && buffer[pos] == 0x00)
                pos++;
            if (pos >= buffer.Length)
                break;

            var rem = buffer.Slice(pos);
            if (!TryPeekVarInt(rem, out ulong varintVal, out int varintLen))
            {
                if (rem.Length < 5)
                    break;
                pos++;
                continue;
            }

            if (varintVal == 0 || varintVal > (ulong)MaxBundleDecompressedBytes)
            {
                pos++;
                continue;
            }

            long packetSizeLong = (long)varintVal + varintLen - 4;
            if (packetSizeLong < varintLen + 2 || packetSizeLong > rem.Length)
            {
                pos++;
                continue;
            }

            int packetSize = (int)packetSizeLong;
            DispatchFrame(rem.Slice(0, packetSize), depth);
            pos += packetSize;
        }
    }

    private static bool TryPeekVarInt(ReadOnlySpan<byte> data, out ulong value, out int length)
    {
        value = 0;
        length = 0;
        int shift = 0;
        int max = Math.Min(data.Length, 5);
        for (int i = 0; i < max; i++)
        {
            byte b = data[i];
            value |= (ulong)(b & 0x7F) << shift;
            length = i + 1;
            if ((b & 0x80) == 0)
                return true;
            shift += 7;
        }
        return false;
    }

    private static bool TryPeekVarInt64(ReadOnlySpan<byte> data, out ulong value, out int length)
    {
        value = 0;
        length = 0;
        int shift = 0;
        int max = Math.Min(data.Length, 10);
        for (int i = 0; i < max; i++)
        {
            byte b = data[i];
            value |= (ulong)(b & 0x7F) << shift;
            length = i + 1;
            if ((b & 0x80) == 0)
                return true;
            shift += 7;
        }
        return false;
    }

    // ==================== S2C COMBAT PACKET DECODERS ====================

    private ulong ResolveSummonOwner(ulong actorId, out bool resolvedFromChain)
    {
        resolvedFromChain = false;
        if (actorId == 0 || _summonOwners.Count == 0)
            return actorId;

        ulong current = actorId;
        int hops = 0;
        while (hops < 8 && _summonOwners.TryGetValue(current, out var parent) && parent > 0 && parent != current)
        {
            current = parent;
            resolvedFromChain = true;
            hops++;
        }
        return current;
    }

    private void TryDecodeDamage(ReadOnlySpan<byte> frame)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return; // len
            if (!r.TryReadU16(out _)) return;    // opcode (0x3804)

            bool parsedAny = false;
            int hitsInFrame = 0;

            while (r.Remaining >= 12 && hitsInFrame < 32)
            {
                // Chained hit marker inside a single 0x3804 frame: [01 00]
                if (parsedAny)
                {
                    if (r.Remaining < 2 || frame[r.Position] != 0x01 || frame[r.Position + 1] != 0x00)
                        break;
                    r.TrySkip(2);
                }

                if (!r.TryReadVarInt64(out ulong targetId) || targetId == 0) break;
                if (!r.TryReadU16(out ushort mask)) break;
                if ((mask & 0x04) == 0) break;

                if (!r.TryReadVarInt64(out ulong actorId) || actorId == 0) break;

                if (!r.TryReadU32(out uint rawSkillCode)) break;
                int skillCode = unchecked((int)rawSkillCode);
                // Normalize 7-digit Theostone raw item IDs (3,000,000..3,099,999 -> *10+1)
                if (skillCode is >= 3_000_000 and <= 3_099_999)
                    skillCode = skillCode * 10 + 1;
                if (skillCode <= 0 || skillCode > 999_999_999) break;

                bool isHeal = _catalog.IsHealingSkill(skillCode);

                if (!r.TryReadU8(out _)) break; // actionUid
                if ((mask & 0x01) != 0 && !r.TryReadU32(out _)) break;

                if (!r.TryReadU8(out byte damageType)) break;
                bool isCrit = damageType == 3;

                bool isParry = false;
                bool isPerfect = false;
                bool isDoubleDamage = false;
                bool isBackAttack = false;
                bool isFrontAttack = false;
                string angle = "Normal";

                if ((mask & 0x02) != 0)
                {
                    // Exact plotter layout verified against Aion 2 Damage Analyzer:
                    // 6 bits: shieldBlock/parry, parry, perfect, doubleDamage, ironWall, isRestoration
                    // -> varint restorationHp -> 1 bit -> u8 attackAngle
                    if (!r.TryReadBit(out bool parry1)) break;
                    if (!r.TryReadBit(out bool parry2)) break;
                    if (!r.TryReadBit(out isPerfect)) break;
                    if (!r.TryReadBit(out isDoubleDamage)) break;
                    if (!r.TryReadBit(out _)) break; // ironWall
                    if (!r.TryReadBit(out _)) break; // isRestoration
                    isParry = parry1 || parry2;

                    if (!r.TryReadVarInt(out _)) break; // restorationHp
                    if (!r.TryReadBit(out _)) break;    // 1 bit
                    if (!r.TryReadU8(out byte attackAngle)) break;
                    if ((attackAngle & 0x01) != 0)
                    {
                        isBackAttack = true;
                        angle = "Back";
                    }
                    else if ((attackAngle & 0x02) != 0)
                    {
                        isFrontAttack = true;
                        angle = "Front";
                    }
                }

                if (!r.TrySkip(8)) break; // 2x u32 tail

                // Post-2026-06 layout: [optional 0 pad] <powerScalar varint> <totalDamage varint>
                // If first varint is 0 (leading pad), realign by one varint so scalar & damage never shift!
                if (!r.TryReadVarInt(out uint firstVal)) break;
                uint rawDamage = 0;
                if ((mask & 0x04) != 0 && !r.TryReadVarInt(out rawDamage)) break;

                int powerScalar = 0;
                if (firstVal == 0 && (mask & 0x04) != 0 && r.Remaining > 0 && r.TryReadVarInt(out uint shiftedDamage))
                {
                    powerScalar = unchecked((int)rawDamage);
                    rawDamage = shiftedDamage;
                }
                else if (firstVal is >= 1_000 and <= 200_000)
                {
                    powerScalar = (int)firstVal;
                }

                if ((mask & 0x08) != 0 && !r.TryReadU32(out _)) break;
                if ((mask & 0x10) != 0 && !r.TryReadBit(out _)) break;

                ulong multihitSum = 0;
                int multihitCount = 0;
                if ((mask & 0x20) != 0)
                {
                    if (!r.TryReadVarInt(out uint extraCount)) break;
                    int cappedCount = (int)Math.Min(extraCount, 32);
                    for (int i = 0; i < cappedCount; i++)
                    {
                        if (!r.TryReadVarInt(out uint extraVal)) break;
                        if (extraVal <= 100_000_000)
                        {
                            multihitSum += extraVal;
                            if (extraVal > 0) multihitCount++;
                        }
                    }
                }

                // Shield absorption tail (mask & 0x40): <count varint> + count * u32 absorbing effect IDs
                if ((mask & 0x40) != 0)
                {
                    if (r.TryReadVarInt(out uint absorbCount) && absorbCount <= 16)
                        r.TrySkip((int)absorbCount * 4);
                }

                parsedAny = true;
                hitsInFrame++;

                // CRITICAL ACCURACY FIX (verified against in-game Damage Analyzer & A2Tools):
                // In Aion 2 0x3804, rawDamage ALREADY INCLUDES multihitSum!
                // Adding multihitSum on top of rawDamage double-counted every multihit by +15..35%!
                ulong totalDamage = rawDamage;
                if (totalDamage == 0 || totalDamage > 100_000_000)
                    continue;

                long baseDamage = (multihitCount > 0 && multihitSum > 0 && totalDamage > multihitSum)
                    ? (long)(totalDamage - multihitSum)
                    : (long)totalDamage;
                long effectiveMultihitDmg = (multihitCount > 0 && multihitSum > 0 && totalDamage > multihitSum)
                    ? (long)multihitSum
                    : 0L;

                ulong effectiveActorId = ResolveSummonOwner(actorId, out bool isLinkedSummon);
                bool isUnlinkedSummon = !isLinkedSummon &&
                                        (_knownSummonEntities.Contains(actorId) || _catalog.IsKnownSummonSkill(skillCode));
                bool isSummon = isLinkedSummon || isUnlinkedSummon;

                if (effectiveActorId == targetId && !isHeal)
                    continue;

                // NEVER classify a known non-summon mob / Training Scarecrow as a player!
                bool actorIsHostileMob = !isSummon && _knownMobEntities.Contains(effectiveActorId);
                bool isTheostone = skillCode / 1_000_000 == 30;
                string skillName = _catalog.GetSkillName(skillCode);
                string? className = actorIsHostileMob ? null : _catalog.GetClassBySkillCode(skillCode);

                if (!actorIsHostileMob && !isUnlinkedSummon && (className is not null || isHeal || isLinkedSummon))
                {
                    TrackKnownPlayerEntity(effectiveActorId, className);
                }
                else if (!actorIsHostileMob && className is null && _knownPlayerClasses.TryGetValue(effectiveActorId, out var cachedCls))
                {
                    className = cachedCls;
                }

                bool actorIsKnownPlayer = !actorIsHostileMob && _knownPlayerEntities.Contains(effectiveActorId);
                bool isKnownTheostone = isTheostone && actorIsKnownPlayer;
                bool isKnownPlayerVsPlayer = !isHeal && actorIsKnownPlayer && _knownPlayerEntities.Contains(targetId);
                bool isPlayerAction = !actorIsHostileMob &&
                                      (className is not null || isHeal || isSummon || actorIsKnownPlayer || isKnownTheostone || isKnownPlayerVsPlayer);

                var dmgEvent = new Aion2DamageEvent(
                    effectiveActorId,
                    targetId,
                    skillCode,
                    skillName,
                    className,
                    (long)totalDamage,
                    isCrit,
                    isHeal,
                    IsDot: false,
                    angle,
                    BaseDamage: baseDamage,
                    MultihitDamage: effectiveMultihitDmg,
                    MultihitCount: effectiveMultihitDmg > 0 ? multihitCount : 0,
                    IsBackAttack: isBackAttack,
                    IsFrontAttack: isFrontAttack,
                    IsDoubleDamage: isDoubleDamage,
                    IsPerfect: isPerfect,
                    IsParry: isParry,
                    PowerScalar: powerScalar,
                    IsSummon: isUnlinkedSummon);

                if (!isPlayerAction)
                {
                    // Route enemy-to-player hits strictly to incoming-damage telemetry (never to player DPS)
                    if (!isHeal && _knownPlayerEntities.Contains(targetId))
                    {
                        _sink.OnIncomingDamage(dmgEvent);
                        TryEmitDerivedEffectFromSkill(
                            effectiveActorId,
                            targetId,
                            skillCode,
                            skillName,
                            isHeal: false,
                            isDot: false,
                            isDamageHit: true,
                            isHostileActor: true);
                    }
                    continue;
                }

                _sink.OnPacketMatched();
                _sink.OnDamageOrHeal(dmgEvent);
                TryEmitDerivedEffectFromSkill(
                    effectiveActorId,
                    targetId,
                    skillCode,
                    skillName,
                    isHeal: isHeal,
                    isDot: false,
                    isDamageHit: !isHeal,
                    isHostileActor: false);
            }
        }
        catch
        {
            // Never crash on unexpected packet payload
        }
    }

    private void TryDecodeDotDamage(ReadOnlySpan<byte> frame)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return; // len
            if (!r.TryReadU16(out _)) return;    // opcode (0x3805)
            if (!r.TryReadVarInt64(out ulong targetId)) return;
            if (targetId == 0) return;
            if (!r.TryReadU8(out byte effectType)) return;

            // Exact effectType match (NOT bitmask & 0x02!):
            // 0x02/0x0A = DoT damage, 0x06/0x0E = DoT into shield, 0x01/0x09 = heal, 0x0B = HoT.
            bool isDamageEffect = effectType is 0x02 or 0x0A or 0x06 or 0x0E;
            bool isHealEffect = effectType is 0x01 or 0x09 or 0x0B;
            if (!isDamageEffect && !isHealEffect)
                return;

            if (!r.TryReadVarInt64(out ulong actorId)) return;
            if (actorId == 0) return;
            if (!r.TryReadVarInt(out _)) return;
            if (!r.TryReadU32(out uint rawSkillCode)) return;
            if (!r.TryReadVarInt(out uint amount)) return;

            if (amount == 0 || amount > 100_000_000)
                return;

            int skillCode = (int)(rawSkillCode / 100);
            if (skillCode <= 0 || skillCode > 999_999_999)
                return;

            bool isTheostone = skillCode / 1_000_000 == 30;
            bool isHeal = isHealEffect || _catalog.IsHealingSkill(skillCode);
            bool isDotDamage = isDamageEffect && _catalog.IsDotDamageSkill(skillCode);

            if (actorId == targetId && !isHeal)
                return;

            // Reject non-DoT 0x3805 buff/status packets for player DPS (allow verified DoT damage, Theostone procs,
            // 0x01/0x09/0x0B heals/HoTs, and enemy-to-player incoming DoTs)
            bool incomingEnemyDot = isDamageEffect && !isHeal && _knownPlayerEntities.Contains(targetId) &&
                                    (_knownMobEntities.Contains(actorId) || _catalog.GetClassBySkillCode(skillCode) is null);
            if (!isDotDamage && !isTheostone && !isHeal && !incomingEnemyDot)
                return;

            ulong effectiveActorId = ResolveSummonOwner(actorId, out bool isLinkedSummon);
            bool isUnlinkedSummon = !isLinkedSummon &&
                                    (_knownSummonEntities.Contains(actorId) || _catalog.IsKnownSummonSkill(skillCode));
            bool isSummon = isLinkedSummon || isUnlinkedSummon;
            if (effectiveActorId == targetId && !isHeal)
                return;

            bool actorIsHostileMob = !isSummon && _knownMobEntities.Contains(effectiveActorId);
            string? className = actorIsHostileMob ? null : _catalog.GetClassBySkillCode(skillCode);

            if (!actorIsHostileMob && !isUnlinkedSummon && (className is not null || isHeal || isLinkedSummon))
            {
                TrackKnownPlayerEntity(effectiveActorId, className);
            }
            else if (!actorIsHostileMob && className is null && _knownPlayerClasses.TryGetValue(effectiveActorId, out var cachedCls))
            {
                className = cachedCls;
            }

            string skillName = _catalog.GetSkillName(skillCode);

            bool actorIsKnownPlayer = !actorIsHostileMob && _knownPlayerEntities.Contains(effectiveActorId);
            bool isKnownTheostone = isTheostone && actorIsKnownPlayer;
            bool isKnownPlayerVsPlayer = !isHeal && actorIsKnownPlayer && _knownPlayerEntities.Contains(targetId);
            if (actorIsHostileMob || (className is null && !isHeal && !isSummon && !actorIsKnownPlayer && !isKnownTheostone && !isKnownPlayerVsPlayer))
            {
                if (!isHeal && _knownPlayerEntities.Contains(targetId))
                {
                    _sink.OnIncomingDamage(new Aion2DamageEvent(
                        effectiveActorId,
                        targetId,
                        skillCode,
                        skillName,
                        null,
                        amount,
                        IsCrit: false,
                        IsHeal: false,
                        IsDot: true,
                        AttackAngle: "DoT",
                        BaseDamage: amount));

                    TryEmitDerivedEffectFromSkill(
                        effectiveActorId,
                        targetId,
                        skillCode,
                        skillName,
                        isHeal: false,
                        isDot: true,
                        isDamageHit: true,
                        isHostileActor: true);
                }
                return;
            }

            _sink.OnPacketMatched();
            _sink.OnDamageOrHeal(new Aion2DamageEvent(
                effectiveActorId,
                targetId,
                skillCode,
                skillName,
                className,
                amount,
                IsCrit: false,
                isHeal,
                IsDot: true,
                AttackAngle: isHeal ? "HoT" : "DoT",
                BaseDamage: amount,
                MultihitDamage: 0,
                MultihitCount: 0,
                IsSummon: isUnlinkedSummon));

            // Always emit live DoT debuff (or HoT buff) from real 0x3805 ticks so Target Debuffs & Self Debuffs stay live
            TryEmitDerivedEffectFromSkill(
                effectiveActorId,
                targetId,
                skillCode,
                skillName,
                isHeal: isHeal,
                isDot: !isHeal,
                isDamageHit: !isHeal,
                isHostileActor: false);
        }
        catch
        {
            // Resilient against malformed DoT packets
        }
    }

    private void TryDecodeSkillCast(ReadOnlySpan<byte> frame)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return; // len
            if (!r.TryReadU16(out _)) return;    // opcode (0x3802 / 0x381C)
            if (!r.TryReadVarInt64(out ulong actorId)) return;
            if (actorId == 0) return;

            ulong effectiveActorId = ResolveSummonOwner(actorId, out _);
            ulong targetId = 0;
            int skillCode = 0;

            int afterActorPos = r.Position;
            // Layout A: targetId varint + u32 skillCode
            if (r.TryReadVarInt64(out ulong candidateTarget) && r.TryReadU32(out uint candidateSkill))
            {
                int sc = NormalizeBuffSkillCode(candidateSkill);
                if (sc > 0 && (IsPlausibleTelemetrySkillCode(sc) || _catalog.HasSkill(sc)))
                {
                    targetId = candidateTarget;
                    skillCode = sc;
                }
            }

            // Layout B: direct u32 skillCode + optional targetId varint (common in 0x381C self-cast/buff frames)
            if (skillCode == 0)
            {
                var r2 = new Aion2BinaryReader(frame, afterActorPos);
                if (r2.TryReadU32(out uint directSkill))
                {
                    int sc = NormalizeBuffSkillCode(directSkill);
                    if (sc > 0 && (IsPlausibleTelemetrySkillCode(sc) || _catalog.HasSkill(sc)))
                    {
                        skillCode = sc;
                        if (r2.TryReadVarInt64(out ulong directTarget) && directTarget is > 0 and <= 500_000_000)
                            targetId = directTarget;
                    }
                }
            }

            // Layout C: safe bounded scan for known skill code if mask/flags preceded skillCode
            if (skillCode == 0)
            {
                int scanEnd = Math.Min(frame.Length - 4, afterActorPos + 32);
                for (int i = afterActorPos; i <= scanEnd; i++)
                {
                    uint raw = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i, 4));
                    int sc = NormalizeBuffSkillCode(raw);
                    if (sc > 0 && (IsPlausibleTelemetrySkillCode(sc) || _catalog.HasSkill(sc)))
                    {
                        skillCode = sc;
                        if (targetId == 0 && i > afterActorPos &&
                            TryPeekVarInt64(frame.Slice(afterActorPos), out ulong preTarget, out int tLen) &&
                            tLen > 0 && afterActorPos + tLen <= i && preTarget is >= 100 and <= 500_000_000)
                        {
                            targetId = preTarget;
                        }
                        break;
                    }
                }
            }

            if (skillCode == 0)
                return;

            bool actorIsHostileMob = _knownMobEntities.Contains(effectiveActorId);
            string? className = actorIsHostileMob ? null : _catalog.GetClassBySkillCode(skillCode);
            if (!actorIsHostileMob && className is not null)
            {
                TrackKnownPlayerEntity(effectiveActorId, className);
            }

            string skillName = _catalog.GetSkillName(skillCode);
            string iconUrl = _catalog.GetSkillIconUrl(skillCode);

            _sink.OnSkillCast(new Aion2SkillCastEvent(
                effectiveActorId,
                targetId,
                skillCode,
                skillName,
                className,
                iconUrl,
                DateTime.UtcNow));

            TryEmitDerivedEffectFromSkill(
                effectiveActorId,
                targetId,
                skillCode,
                skillName,
                isHeal: _catalog.IsHealingSkill(skillCode),
                isDot: _catalog.IsDotDamageSkill(skillCode),
                isDamageHit: false,
                isHostileActor: actorIsHostileMob);
        }
        catch
        {
            // Never crash on SkillCast variation
        }
    }

    private void TryEmitDerivedEffectFromSkill(
        ulong sourceId,
        ulong targetId,
        int skillCode,
        string skillName,
        bool isHeal,
        bool isDot,
        bool isDamageHit,
        bool isHostileActor)
    {
        if (skillCode <= 0 || string.IsNullOrWhiteSpace(skillName))
            return;

        string lower = skillName.ToLowerInvariant();
        bool isLoc = !isHeal && ContainsAny(lower, LossOfControlKeywords);
        bool isDebuffKeyword = !isHeal && ContainsAny(lower, DebuffKeywords);
        bool isBuffKeyword = isHeal || ContainsAny(lower, BuffKeywords);

        // 1. Loss of Control / CC on victim (Target Debuff or Self Loss-of-Control!)
        if (isLoc && targetId != 0 && targetId != sourceId)
        {
            int durMs = EstimateEffectDurationMs(lower, isLoc: true, isDot: false, isBuff: false);
            _sink.OnBuffEffect(new Aion2BuffEffectEvent(
                TargetId: targetId,
                SourceId: sourceId,
                SkillCode: skillCode,
                SkillName: skillName,
                SkillIconUrl: _catalog.GetSkillIconUrl(skillCode),
                DurationMs: durMs,
                Stacks: 1,
                IsDebuff: true,
                IsLossOfControl: true,
                TimestampUtc: DateTime.UtcNow));
            return;
        }

        // 2. DoT / Debuff on victim (Target Debuff or Self Debuff when mob/enemy hits player!)
        if (!isHeal && (isDot || isDebuffKeyword) && targetId != 0 && targetId != sourceId)
        {
            int durMs = EstimateEffectDurationMs(lower, isLoc: false, isDot: isDot, isBuff: false);
            _sink.OnBuffEffect(new Aion2BuffEffectEvent(
                TargetId: targetId,
                SourceId: sourceId,
                SkillCode: skillCode,
                SkillName: skillName,
                SkillIconUrl: _catalog.GetSkillIconUrl(skillCode),
                DurationMs: durMs,
                Stacks: 1,
                IsDebuff: true,
                IsLossOfControl: false,
                TimestampUtc: DateTime.UtcNow));
            return;
        }

        // 3. Buff / Shield / Mantra / Heal (Self Buff, Ally Buff, or Boss Self-Buff -> Target Buffs!)
        if (isBuffKeyword && (!isDamageHit || isHeal || targetId == sourceId))
        {
            ulong recipientId;
            if (isHeal && targetId != 0)
            {
                recipientId = targetId;
            }
            else if (isHostileActor)
            {
                // Mob/Boss casting a buff skill -> lands on the mob itself (Target Buffs!)
                recipientId = (targetId != 0 && _knownMobEntities.Contains(targetId)) ? targetId : sourceId;
            }
            else
            {
                // Player casting a buff/mantra/shield -> lands on targeted ally if known player, otherwise on self
                recipientId = (targetId != 0 && (_knownPlayerEntities.Contains(targetId) || targetId == sourceId))
                    ? targetId
                    : sourceId;
            }

            if (recipientId == 0)
                return;

            int durMs = EstimateEffectDurationMs(lower, isLoc: false, isDot: false, isBuff: true);
            _sink.OnBuffEffect(new Aion2BuffEffectEvent(
                TargetId: recipientId,
                SourceId: sourceId,
                SkillCode: skillCode,
                SkillName: skillName,
                SkillIconUrl: _catalog.GetSkillIconUrl(skillCode),
                DurationMs: durMs,
                Stacks: 1,
                IsDebuff: false,
                IsLossOfControl: false,
                TimestampUtc: DateTime.UtcNow));
        }
    }

    private static int EstimateEffectDurationMs(string lowerName, bool isLoc, bool isDot, bool isBuff)
    {
        if (isLoc)
        {
            if (lowerName.Contains("sleep") || lowerName.Contains("schlaf") ||
                lowerName.Contains("fear") || lowerName.Contains("furcht") ||
                lowerName.Contains("silence") || lowerName.Contains("stille") ||
                lowerName.Contains("root") || lowerName.Contains("bind") || lowerName.Contains("fessel"))
                return 4_500;
            if (lowerName.Contains("pull") || lowerName.Contains("grapple") ||
                lowerName.Contains("stumble") || lowerName.Contains("snare") ||
                lowerName.Contains("knockback") || lowerName.Contains("rückstoß"))
                return 2_500;
            return 3_500;
        }

        if (isDot)
            return 10_000;

        if (isBuff)
        {
            if (lowerName.Contains("mantra") || lowerName.Contains("blessing") || lowerName.Contains("segen") ||
                lowerName.Contains("aura") || lowerName.Contains("word of") || lowerName.Contains("wisdom") ||
                lowerName.Contains("weisheit"))
                return 30_000;
            if (lowerName.Contains("shield") || lowerName.Contains("schild") || lowerName.Contains("barrier") ||
                lowerName.Contains("aegis") || lowerName.Contains("armor") || lowerName.Contains("rüstung") ||
                lowerName.Contains("protection") || lowerName.Contains("schutz") || lowerName.Contains("berserk") ||
                lowerName.Contains("fury") || lowerName.Contains("iron skin") || lowerName.Contains("determination") ||
                lowerName.Contains("quickness") || lowerName.Contains("empyrean"))
                return 15_000;
            return 10_000;
        }

        return 10_000;
    }

    private void TryDecodeBuffEffect(ReadOnlySpan<byte> frame, bool isAltOpcode)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return; // len
            if (!r.TryReadU16(out _)) return;    // opcode (0x382A / 0x382B)
            if (!r.TryReadVarInt64(out ulong targetId)) return;
            if (targetId == 0) return;

            int bodyStart = r.Position;
            ulong sourceId = 0;
            int skillCode = 0;
            int durationMs = 0;
            int stacks = 1;

            // Layout A: u8 flags + varint sourceId + u32 skillCode + optional varint duration + optional u8 stacks
            {
                var ra = new Aion2BinaryReader(frame, bodyStart);
                if (ra.TryReadU8(out _) && ra.TryReadVarInt64(out ulong srcCandidate) && ra.TryReadU32(out uint scCandidate))
                {
                    int sc = NormalizeBuffSkillCode(scCandidate);
                    if (sc > 0 && _catalog.HasSkill(sc))
                    {
                        sourceId = srcCandidate;
                        skillCode = sc;
                        if (ra.TryReadVarInt(out uint dur))
                            durationMs = NormalizeBuffDurationMs(dur);
                        if (ra.TryReadU8(out byte st) && st is >= 1 and <= 99)
                            stacks = st;
                    }
                }
            }

            // Layout B: direct u32 skillCode (or u16 flags + u32 skillCode) without sourceId prefix
            if (skillCode == 0)
            {
                ReadOnlySpan<int> offsets = stackalloc int[] { 0, 1, 2, 3 };
                foreach (int delta in offsets)
                {
                    int p = bodyStart + delta;
                    if (p + 4 > frame.Length) break;
                    uint raw = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(p, 4));
                    int sc = NormalizeBuffSkillCode(raw);
                    if (sc > 0 && _catalog.HasSkill(sc))
                    {
                        skillCode = sc;
                        var rb = new Aion2BinaryReader(frame, p + 4);
                        if (rb.TryReadVarInt(out uint dur))
                            durationMs = NormalizeBuffDurationMs(dur);
                        if (rb.TryReadU8(out byte st) && st is >= 1 and <= 99)
                            stacks = st;
                        break;
                    }
                }
            }

            // Layout C: bounded scan up to +48 bytes for any known skillCode in frame
            if (skillCode == 0)
            {
                int scanEnd = Math.Min(frame.Length - 4, bodyStart + 48);
                for (int i = bodyStart; i <= scanEnd; i++)
                {
                    uint raw = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i, 4));
                    int sc = NormalizeBuffSkillCode(raw);
                    if (sc > 0 && _catalog.HasSkill(sc))
                    {
                        skillCode = sc;
                        var rc = new Aion2BinaryReader(frame, i + 4);
                        if (rc.TryReadVarInt(out uint dur))
                            durationMs = NormalizeBuffDurationMs(dur);
                        break;
                    }
                }
            }

            if (skillCode == 0)
                return;

            string skillName = _catalog.GetSkillName(skillCode);
            string iconUrl = _catalog.GetSkillIconUrl(skillCode);
            string lowerName = skillName.ToLowerInvariant();

            bool isLoc = ContainsAny(lowerName, LossOfControlKeywords);
            bool isHeal = _catalog.IsHealingSkill(skillCode);
            bool isDot = _catalog.IsDotDamageSkill(skillCode);
            bool isBuff = isHeal || ContainsAny(lowerName, BuffKeywords);
            bool isDebuff = isLoc || isDot || isAltOpcode ||
                            ContainsAny(lowerName, DebuffKeywords) ||
                            (!isBuff && sourceId != 0 && sourceId != targetId && _catalog.GetClassBySkillCode(skillCode) is null);

            if (durationMs <= 0)
                durationMs = EstimateEffectDurationMs(lowerName, isLoc, isDot, !isDebuff);

            _sink.OnBuffEffect(new Aion2BuffEffectEvent(
                targetId,
                sourceId,
                skillCode,
                skillName,
                iconUrl,
                Math.Clamp(durationMs, 1_500, 300_000),
                stacks,
                isDebuff,
                isLoc,
                DateTime.UtcNow));
        }
        catch
        {
            // Resilient against malformed buff packets
        }
    }

    private static int NormalizeBuffDurationMs(uint raw)
    {
        if (raw == 0) return 0;
        if (raw is >= 250 and <= 300_000) return (int)raw;
        if (raw is >= 1 and <= 249) return (int)(raw * 1000);
        if (raw is > 300_000 and <= 3_600_000) return 300_000;
        return 0;
    }

    private void TryDecodeBuffRemoved(ReadOnlySpan<byte> frame)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return; // len
            if (!r.TryReadU16(out _)) return;    // opcode (0x382C)
            if (!r.TryReadVarInt64(out ulong targetId)) return;
            if (targetId == 0) return;

            int bodyStart = r.Position;
            int skillCode = 0;

            if (r.TryReadU32(out uint rawCode))
            {
                int sc = NormalizeBuffSkillCode(rawCode);
                if (sc > 0 && _catalog.HasSkill(sc))
                    skillCode = sc;
            }

            if (skillCode == 0)
            {
                int scanEnd = Math.Min(frame.Length - 4, bodyStart + 32);
                for (int i = bodyStart; i <= scanEnd; i++)
                {
                    uint raw = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i, 4));
                    int sc = NormalizeBuffSkillCode(raw);
                    if (sc > 0 && _catalog.HasSkill(sc))
                    {
                        skillCode = sc;
                        break;
                    }
                }
            }

            if (skillCode == 0)
                return;

            _sink.OnBuffRemoved(new Aion2BuffRemovedEvent(targetId, skillCode, DateTime.UtcNow));
        }
        catch
        {
            // Resilient against malformed buff-removed packets
        }
    }

    private void TryDecodePartyInfo(ReadOnlySpan<byte> frame)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int lenBytes)) return;
            int pos = lenBytes + 2; // len + opcode (0x9702 / 0x9701)
            if (pos + 3 >= frame.Length) return;

            var members = new List<Aion2PartyMemberInfo>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Safe structural scan for party member blocks (length-prefixed UTF-8/Aion2 names + entity/job/server hints)
            for (int i = pos; i < frame.Length - 3 && members.Count < 24; i++)
            {
                byte nameLen = frame[i];
                if (nameLen < 2 || nameLen > 36) continue;
                if (i + 1 + nameLen > frame.Length) continue;

                // Validate bytes look like printable ASCII/UTF-8 character name bytes
                var slice = frame.Slice(i + 1, nameLen);
                if (!LooksLikeNameSlice(slice)) continue;

                string name = DecodeGameString(frame, i + 1, nameLen);
                if (string.IsNullOrWhiteSpace(name) || name.Length < 2 || name.Length > 24 ||
                    !char.IsLetter(name[0]) || IsAllDigits(name))
                    continue;
                if (!seenNames.Add(name))
                    continue;

                ulong entityId = 0;
                // Strategy 1: direct u32le entityId immediately before nameLen
                if (i >= pos + 4)
                {
                    uint maybeId = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i - 4, 4));
                    if (maybeId is >= 100 and <= 500_000_000)
                        entityId = maybeId;
                }
                // Strategy 2: u32le entityId preceding a 1..5 byte flag/header before nameLen (ReadPlayerName-style)
                if (entityId == 0 && i >= pos + 5)
                {
                    int maxBack = Math.Min(9, i - pos);
                    for (int back = 5; back <= maxBack; back++)
                    {
                        if (i - back >= pos && i - back + 4 <= i)
                        {
                            uint cand = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i - back, 4));
                            if (cand is >= 100 and <= 500_000_000 && !_knownMobEntities.Contains(cand))
                            {
                                entityId = cand;
                                break;
                            }
                        }
                    }
                }
                // Strategy 3: match already-known player name -> entityId
                if (entityId == 0)
                {
                    foreach (var kv in _knownPlayerNames)
                    {
                        if (string.Equals(kv.Value, name, StringComparison.OrdinalIgnoreCase))
                        {
                            entityId = kv.Key;
                            break;
                        }
                    }
                }

                int after = i + 1 + nameLen;
                int serverId = FindServerId(frame, after);
                string? className = null;
                if (after + 4 <= frame.Length)
                {
                    // Exact Aion 2 0x9702 party roster layout: u32le pcId right after member's name
                    uint pcId = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(after, 4));
                    if (pcId <= 255)
                        className = MapJobCodeToClass((int)pcId);
                }
                if (className is null && after < frame.Length)
                {
                    className = MapJobCodeToClass(frame[after]);
                    if (className is null && after + 2 < frame.Length)
                        className = MapJobCodeToClass(frame[after + 2]);
                    if (className is null && after + 3 < frame.Length)
                        className = MapJobCodeToClass(frame[after + 3]);
                }

                if (entityId > 0)
                    TrackKnownPlayerEntity(entityId, className, authoritativePlayerPacket: true, playerName: name);

                members.Add(new Aion2PartyMemberInfo(
                    entityId,
                    name,
                    className,
                    serverId,
                    IsLeader: members.Count == 0));

                i = after;
            }

            if (members.Count > 0)
            {
                _sink.OnPacketMatched();
                _sink.OnPartyInfo(new Aion2PartyInfoEvent(members, DateTime.UtcNow, IsReadyCheckPacket: false));
            }
        }
        catch
        {
            // Resilient against malformed party packets
        }
    }

    private void TryDecodePartyReadyCheck(ReadOnlySpan<byte> frame)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return; // len
            if (!r.TryReadU16(out _)) return;    // opcode (0x9703 / 0x9704)
            if (r.Remaining < 2) return;

            var members = new List<Aion2PartyMemberInfo>();
            var seenIds = new HashSet<ulong>();

            // Parse one or more [entityId varint64][readyState u8 (0=pending, 1=ready, 2=not ready)] entries
            while (r.Remaining >= 2 && members.Count < 16)
            {
                if (!r.TryReadVarInt64(out ulong eid) || eid < 100 || eid > 500_000_000)
                    break;
                if (!r.TryReadU8(out byte readyFlag))
                    break;
                if (readyFlag > 2)
                    break;
                if (!seenIds.Add(eid))
                    continue;

                string name = _knownPlayerNames.TryGetValue(eid, out var knownName) ? knownName : "";
                string? cls = _knownPlayerClasses.TryGetValue(eid, out var knownCls) ? knownCls : null;
                members.Add(new Aion2PartyMemberInfo(
                    eid,
                    name,
                    cls,
                    ServerId: 0,
                    IsLeader: false,
                    IsReady: readyFlag == 1));
            }

            if (members.Count > 0)
            {
                _sink.OnPacketMatched();
                _sink.OnPartyInfo(new Aion2PartyInfoEvent(members, DateTime.UtcNow, IsReadyCheckPacket: true));
            }
        }
        catch
        {
            // Resilient against malformed party ready-check packets
        }
    }

    private bool IsPlausibleTelemetrySkillCode(int skillCode)
    {
        if (skillCode <= 0 || skillCode > 999_999_999)
            return false;
        if (_catalog.GetClassBySkillCode(skillCode) is not null)
            return true;
        if (skillCode / 1_000_000 == 30)
            return true;
        return _catalog.IsHealingSkill(skillCode);
    }

    private static int NormalizeBuffSkillCode(uint raw)
    {
        if (raw == 0) return 0;
        if (raw >= 100_000_000)
        {
            int scaled = (int)(raw / 100);
            return scaled is > 0 and <= 999_999_999 ? scaled : 0;
        }
        return raw <= 999_999_999 ? (int)raw : 0;
    }

    private static bool ContainsAny(string haystack, string[] needles)
    {
        foreach (var n in needles)
        {
            if (haystack.Contains(n, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static bool LooksLikeNameSlice(ReadOnlySpan<byte> slice)
    {
        int printable = 0;
        for (int i = 0; i < slice.Length; i++)
        {
            byte b = slice[i];
            if (b == 0) return false;
            if ((b >= (byte)'A' && b <= (byte)'Z') ||
                (b >= (byte)'a' && b <= (byte)'z') ||
                (b >= (byte)'0' && b <= (byte)'9') ||
                b == (byte)'_' || b == (byte)'-' || b >= 0x80)
            {
                printable++;
            }
            else
            {
                return false;
            }
        }
        return printable >= 2;
    }

    private void TryDecodeRemainHp(ReadOnlySpan<byte> frame)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int lenBytes)) return;
            int pos = lenBytes + 2; // len + opcode (0x8D00 / 00 8D)
            if (pos >= frame.Length) return;

            if (!TryPeekVarInt64(frame.Slice(pos), out ulong entityId, out int eidLen)) return;
            if (entityId == 0) return;
            pos += eidLen;

            if (pos >= frame.Length) return;
            byte head = frame[pos];

            // Structured 00 8D resource / HP packet (verified from A2Tools flight_power.rs):
            //   head == 1: <count u8> [<resId u8 (1..14)> <val u32le>] * count (ends at frame.Length)
            //   head == 2: <n u8 (1..4)> [<kind u8> <val u64le>] * n (kind 0 = current HP, kind 7 = max HP)
            //   head == 3: <count u8> [<resId u8 (1..14)> <val u32le>] * count + HP tail (<n u8> [<kind u8> <val u64le>] * n)
            if (head is 1 or 2 or 3)
            {
                bool parsedStructured = false;
                int hpListOffset = -1;

                if (head is 1 or 3)
                {
                    if (pos + 2 <= frame.Length)
                    {
                        int count = frame[pos + 1];
                        int resStart = pos + 2;
                        int resEnd = resStart + count * 5;
                        if (count is >= 1 and <= 20 && resEnd <= frame.Length && (head == 3 || resEnd == frame.Length))
                        {
                            uint? rawFp = null;
                            uint? rawFpMax = null;
                            bool allValid = true;
                            for (int i = 0; i < count; i++)
                            {
                                int entryPos = resStart + i * 5;
                                byte resId = frame[entryPos];
                                if (resId < 1 || resId > 24)
                                {
                                    allValid = false;
                                    break;
                                }
                                uint val = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(entryPos + 1, 4));
                                if (resId == 6) rawFp = val;
                                else if (resId == 13) rawFpMax = val;
                            }

                            if (allValid)
                            {
                                parsedStructured = true;
                                if (rawFp.HasValue || rawFpMax.HasValue)
                                {
                                    _sink.OnPacketMatched();
                                    _sink.OnFlightPowerUpdated(new Aion2FlightPowerEvent(
                                        entityId,
                                        rawFp.HasValue ? rawFp.Value / 100.0 : null,
                                        rawFpMax.HasValue ? rawFpMax.Value / 100.0 : null,
                                        rawFp,
                                        rawFpMax,
                                        DateTime.UtcNow));
                                }

                                if (head == 3 && resEnd < frame.Length)
                                    hpListOffset = resEnd;
                            }
                        }
                    }
                }
                else // head == 2
                {
                    hpListOffset = pos + 1;
                }

                if (hpListOffset >= 0 && hpListOffset < frame.Length)
                {
                    var hpSlice = frame.Slice(hpListOffset);
                    int n = hpSlice[0];
                    if (n is >= 1 and <= 8 && hpSlice.Length == 1 + n * 9)
                    {
                        ulong? currentHp = null;
                        ulong? maxHp = null;
                        bool hpValid = true;

                        for (int i = 0; i < n; i++)
                        {
                            int entryPos = 1 + i * 9;
                            byte kind = hpSlice[entryPos];
                            ulong val = BinaryPrimitives.ReadUInt64LittleEndian(hpSlice.Slice(entryPos + 1, 8));
                            if (kind == 0)
                            {
                                if (val > MaxPlausibleEntityHp)
                                {
                                    hpValid = false;
                                    break;
                                }
                                currentHp = val;
                            }
                            else if (kind == 7)
                            {
                                if (val == 0 || val > MaxPlausibleEntityHp)
                                {
                                    hpValid = false;
                                    break;
                                }
                                maxHp = val;
                            }
                            else if (kind > 15)
                            {
                                hpValid = false;
                                break;
                            }
                        }

                        if (hpValid && (currentHp.HasValue || maxHp.HasValue))
                        {
                            parsedStructured = true;
                            _sink.OnPacketMatched();
                            _sink.OnRemainHp(new Aion2RemainHpEvent(
                                entityId,
                                currentHp ?? 0,
                                maxHp,
                                HasCurrentHp: currentHp.HasValue));
                        }
                    }
                }

                if (parsedStructured || head == 1)
                    return;
            }

            // Legacy fallback for any alternative 0x8D00 HP layout (strict exact-length + sanity cap to prevent bogus HP/false deaths)
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return;         // len
            if (!r.TryReadU16(out _)) return;            // opcode (0x8D00)
            if (!r.TryReadVarInt64(out ulong legacyEid)) return;
            if (legacyEid == 0) return;
            if (!r.TryReadVarInt64(out _)) return;       // skip varint 1
            if (!r.TryReadVarInt64(out _)) return;       // skip varint 2
            if (!r.TryReadVarInt64(out _)) return;       // skip varint 3
            if (!r.TryReadU64(out ulong hpCurrent)) return;
            if (r.Remaining != 0 || hpCurrent > MaxPlausibleEntityHp) return;

            _sink.OnPacketMatched();
            _sink.OnRemainHp(new Aion2RemainHpEvent(legacyEid, hpCurrent, MaxHp: null, HasCurrentHp: true));
        }
        catch
        {
            // Ignore malformed HP / resource frames
        }
    }

    private void TryDecodeMobSummon(ReadOnlySpan<byte> frame)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return; // len
            if (!r.TryReadU16(out _)) return;    // opcode (0x3641)
            if (!r.TryReadVarInt64(out ulong entityId)) return;
            if (entityId == 0) return;

            int maskOffset = r.Position;
            if (maskOffset + 2 > frame.Length) return;

            // Read wide u32 mask (post-update width changed from u16 to u32 while keeping low byte = entity kind
            // and bit 0x0010 = parent_key flag).
            byte kind = frame[maskOffset];
            uint wideMask = maskOffset + 4 <= frame.Length
                ? BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(maskOffset, 4))
                : BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(maskOffset, 2));
            ushort mask = (ushort)(wideMask & 0xFFFF);
            r.TrySkip(2);

            // Extract inline spawn name at u32-mask or u16-mask subtree offset (for summons, this IS the owner's character name!)
            string? inlineOwnerName = TryReadSpawnNameAt(frame, maskOffset, out int afterSpawnNameOffset);

            int generalInfoPos = r.Position;
            uint rawMobCode = 0;
            bool parsedGeneral = false;

            // ReadMobGeneralInfo
            if (r.TryReadU8(out byte idMask))
            {
                bool ok = true;
                if ((idMask & 0x01) != 0)
                {
                    if (!r.TryReadVarInt(out uint strLen) || strLen > 256 || !r.TrySkip((int)strLen))
                        ok = false;
                }
                if (ok && !r.TrySkip(2)) ok = false;
                if (ok && !r.TryReadU32(out rawMobCode)) ok = false;
                if (ok)
                {
                    parsedGeneral = true;
                    if ((idMask & 0x02) != 0 && !r.TryReadU8(out _)) parsedGeneral = false;
                    if (parsedGeneral && (idMask & 0x04) != 0 && !r.TryReadU8(out _)) parsedGeneral = false;
                    if (parsedGeneral && (idMask & 0x08) != 0)
                    {
                        if (!r.TryReadU8(out _) || !r.TryReadU32(out _)) parsedGeneral = false;
                    }
                    if (parsedGeneral && (idMask & 0x10) != 0 && !r.TryReadU8(out _)) parsedGeneral = false;
                }
            }

            int mobCode = unchecked((int)rawMobCode);
            bool hasKnownMob = mobCode > 0 && (_catalog.HasMob(mobCode) || _catalog.IsAbyssMob(mobCode) || _catalog.IsPlayerSummonNpc(mobCode));

            // Safe bounded fallback scan (covers both u16 and u32 mask shift)
            if (!hasKnownMob)
            {
                int scanEnd = Math.Min(frame.Length - 4, maskOffset + 48);
                for (int i = maskOffset + 2; i <= scanEnd; i++)
                {
                    int candidate = unchecked((int)BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i, 4)));
                    if (_catalog.HasMob(candidate) || _catalog.IsPlayerSummonNpc(candidate))
                    {
                        mobCode = candidate;
                        hasKnownMob = true;
                        break;
                    }
                }
            }

            bool isKnownPlayerSummonNpc = mobCode > 0 && _catalog.IsPlayerSummonNpc(mobCode);
            bool isMonsterNpc = mobCode > 0 && !isKnownPlayerSummonNpc && _catalog.HasMob(mobCode);
            bool isSummonKind = kind is 0x5F or 0x1F or 0x1D or 0x5D;
            bool isPlayerSummon = !isMonsterNpc && (isKnownPlayerSummonNpc || isSummonKind || (mask & 0x0010) != 0 && kind != 0x1C && kind != 0x0C && kind != 0x0D);

            // Fast multi-strategy summon owner extraction (verified from Aion 2 live captures):
            // 1) kind == 0x5F && (mask & 0x0010): owner block after 0x06 marker (works even before owner is named!)
            // 2) inline owner name match against already-known players
            // 3) Spirit buff-block 8-byte anchor (0x80 75 D5 2A BB 03 00 00) + ownerId varint
            // 4) Lingering ground-spell caster marker (07 02 06 / 07 02 01) + casterId u32
            ulong resolvedOwnerId = 0;
            if (isPlayerSummon)
            {
                if (kind == 0x5F && (mask & 0x0010) != 0)
                {
                    int searchFrom = afterSpawnNameOffset > maskOffset ? afterSpawnNameOffset : maskOffset + 5;
                    if (TryFindSpawnParentKey(frame, searchFrom, entityId, out ulong parentKey))
                        resolvedOwnerId = parentKey;
                }

                if (resolvedOwnerId == 0 && !string.IsNullOrWhiteSpace(inlineOwnerName))
                {
                    foreach (var kv in _knownPlayerNames)
                    {
                        if (kv.Key != entityId && string.Equals(kv.Value, inlineOwnerName, StringComparison.OrdinalIgnoreCase))
                        {
                            resolvedOwnerId = kv.Key;
                            break;
                        }
                    }
                }

                if (resolvedOwnerId == 0 && isSummonKind)
                {
                    if (TryExtractSpiritOwnerFromSpawn(frame, maskOffset, entityId, out ulong spiritOwner))
                        resolvedOwnerId = spiritOwner;
                }

                if (resolvedOwnerId == 0 && (kind is 0x1F or 0x5F))
                {
                    if (TryFindEffectCaster(frame, maskOffset, entityId, out ulong effectCaster))
                        resolvedOwnerId = effectCaster;
                }

                if (resolvedOwnerId > 0 && resolvedOwnerId != entityId && !_knownMobEntities.Contains(resolvedOwnerId))
                {
                    RegisterSummonLink(entityId, resolvedOwnerId);
                    // For 0x5F summons carrying the owner's inline character name, emit owner identity if unnamed!
                    if (kind == 0x5F &&
                        !string.IsNullOrWhiteSpace(inlineOwnerName) &&
                        !_knownPlayerNames.ContainsKey(resolvedOwnerId))
                    {
                        _knownPlayerNames[resolvedOwnerId] = inlineOwnerName;
                        TrackKnownPlayerEntity(resolvedOwnerId, null, authoritativePlayerPacket: true);
                        _sink.OnPlayerInfo(new Aion2PlayerInfoEvent(resolvedOwnerId, inlineOwnerName, ServerId: 0, ClassName: null, CombatPower: 0, IsSelf: false));
                    }

                    var (sumName, sumBoss, sumDummy) = mobCode > 0 ? _catalog.GetMobInfo(mobCode) : ("Summon", false, false);
                    _sink.OnPacketMatched();
                    _sink.OnMobSummon(new Aion2MobSummonEvent(entityId, mobCode, sumName, sumBoss, sumDummy, MaxHp: 0, OwnerId: resolvedOwnerId));
                    return;
                }

                // Mark as known summon entity even if owner wasn't linked yet so CombatEngineService attributes it
                // instead of showing a fake "Cleric #8892" or "Spiritmaster #6308" row!
                if (isKnownPlayerSummonNpc || isSummonKind)
                {
                    if (_knownSummonEntities.Count > 12_000)
                        _knownSummonEntities.Clear();
                    _knownSummonEntities.Add(entityId);
                }
            }

            if (mobCode <= 0 || (!hasKnownMob && !parsedGeneral))
                return;

            // ReadMobState (for non-summon mobs, do NOT silently drop if a guard/artifact/NPC frame omits tail fields!)
            ulong maxHp = 0;
            ushort stateMask = 0;
            bool parsedState = false;
            if (parsedGeneral &&
                r.TryReadU16(out stateMask) &&
                r.TrySkip(18) && // x, y, z, heading (4x u32) + u16
                ((stateMask & 0x0001) == 0 || r.TrySkip(12)) &&
                ((stateMask & 0x0002) == 0 || r.TrySkip(4)) &&
                ((stateMask & 0x0004) == 0 || r.TrySkip(2)) &&
                ((stateMask & 0x0008) == 0 || r.TrySkip(12)) &&
                ((stateMask & 0x0010) == 0 || r.TrySkip(12)) &&
                ((stateMask & 0x0020) == 0 || r.TrySkip(4)) &&
                r.TryReadU8(out _) && // isAlive
                r.TryReadVarInt64(out _) && // hp
                r.TryReadVarInt64(out maxHp))
            {
                if (maxHp > MaxPlausibleEntityHp)
                    maxHp = 0;
                parsedState = true;
            }

            var (mobName, isBoss, isDummy) = _catalog.GetMobInfo(mobCode);

            if (!isPlayerSummon)
            {
                // Always emit valid non-summon mobs/guards/artifacts even if ReadMobState was shortened
                if (!parsedState && !hasKnownMob)
                    return;

                if (_knownMobEntities.Count > 12_000)
                    _knownMobEntities.Clear();
                _knownMobEntities.Add(entityId);
                // Hard guarantee: a mob / Training Scarecrow can NEVER remain in player caches!
                _knownPlayerEntities.Remove(entityId);
                _knownPlayerClasses.Remove(entityId);
                _knownPlayerNames.Remove(entityId);
                _sink.OnPacketMatched();
                _sink.OnMobSummon(new Aion2MobSummonEvent(entityId, mobCode, mobName, isBoss, isDummy, maxHp, null));
                return;
            }

            if (!parsedState)
                return;

            // Continue past remaining MobState fields to reach legacy summon ownerId
            if (!r.TrySkip(52)) return; // 13x u32
            if ((stateMask & 0x0040) != 0 && !r.TryReadU8(out _)) return;
            if ((stateMask & 0x0080) != 0 && !r.TrySkip(4)) return;
            if ((stateMask & 0x0100) != 0 && !r.TryReadU8(out _)) return;
            if ((stateMask & 0x0200) != 0 && !r.TryReadU8(out _)) return;
            if ((stateMask & 0x0400) != 0 && !r.TryReadVarInt(out _)) return;
            if ((stateMask & 0x0800) != 0 && !r.TrySkip(4)) return;
            if ((stateMask & 0x1000) != 0 && !r.TrySkip(4)) return;
            if ((stateMask & 0x2000) != 0 && !r.TryReadU8(out _)) return;
            if ((stateMask & 0x4000) != 0 && !r.TrySkip(4)) return;
            if ((stateMask & 0x8000) != 0 && !r.TrySkip(4)) return;

            if (!r.TryReadVarInt(out uint entryCount) || entryCount > 64) return;
            for (int i = 0; i < (int)entryCount; i++)
            {
                if (!r.TryReadU8(out byte eMask)) return;
                if (!r.TryReadVarInt(out _)) return;
                if (!r.TrySkip(20)) return; // u32 + u64 + u64
                if ((eMask & 0x01) != 0 && !r.TryReadVarInt(out _)) return;
                if (!r.TryReadU8(out _)) return;
                if ((eMask & 0x02) != 0 && !r.TrySkip(4)) return;
                if (!r.TryReadBit(out _)) return;
                if ((eMask & 0x04) != 0 && !r.TryReadVarInt(out _)) return;
                if ((eMask & 0x08) != 0 && !r.TrySkip(4)) return;
                if ((eMask & 0x10) != 0 && !r.TrySkip(12)) return;
            }

            if ((mask & 0x0001) != 0 && !r.TryReadU8(out _)) return;
            if ((mask & 0x0002) != 0 && !r.TryReadU8(out _)) return;
            if ((mask & 0x0004) != 0 && !r.TryReadU8(out _)) return;
            if ((mask & 0x0008) != 0 && !r.TryReadBit(out _)) return;
            if (!r.TryReadU32(out uint ownerId)) return;

            if (ownerId > 0 && ownerId != entityId)
            {
                RegisterSummonLink(entityId, ownerId);
            }

            _sink.OnPacketMatched();
            _sink.OnMobSummon(new Aion2MobSummonEvent(entityId, mobCode, mobName, isBoss, isDummy, maxHp, ownerId));
        }
        catch
        {
            // Ignore malformed MobSummon frames
        }
    }

    private void RegisterSummonLink(ulong summonEntityId, ulong ownerEntityId)
    {
        if (summonEntityId == 0 || ownerEntityId == 0 || summonEntityId == ownerEntityId)
            return;
        if (_summonOwners.Count > 12_000)
            _summonOwners.Clear();
        if (_knownSummonEntities.Count > 12_000)
            _knownSummonEntities.Clear();
        _summonOwners[summonEntityId] = ownerEntityId;
        _knownSummonEntities.Add(summonEntityId);
        _knownMobEntities.Remove(summonEntityId);
    }

    private static string? TryReadSpawnNameAt(ReadOnlySpan<byte> frame, int maskOffset, out int endOffset)
    {
        endOffset = maskOffset;
        // Try both u32-mask subtree (+4) and legacy u16-mask subtree (+2)
        ReadOnlySpan<int> subOffsets = stackalloc int[] { 4, 2 };
        foreach (int sub in subOffsets)
        {
            int gateIdx = maskOffset + sub;
            if (gateIdx + 2 >= frame.Length) continue;
            if ((frame[gateIdx] & 0x01) == 0) continue;

            int len = frame[gateIdx + 1];
            if (len < 2 || len > 32 || gateIdx + 2 + len > frame.Length) continue;

            var slice = frame.Slice(gateIdx + 2, len);
            if (!LooksLikeNameSlice(slice)) continue;

            string decoded = DecodeGameString(frame, gateIdx + 2, len);
            if (decoded.Length is >= 2 and <= 16 && char.IsLetter(decoded[0]) && !IsAllDigits(decoded))
            {
                endOffset = gateIdx + 2 + len;
                return decoded;
            }
        }
        return null;
    }

    private bool TryFindSpawnParentKey(ReadOnlySpan<byte> frame, int searchFrom, ulong selfId, out ulong parentKey)
    {
        parentKey = 0;
        int start = Math.Max(1, searchFrom);
        for (int i = start; i + 13 <= frame.Length; i++)
        {
            if (frame[i - 1] != 0x06) continue;

            uint parent = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i, 4));
            if (parent == 0 || parent > 9_999_999 || parent == selfId) continue;
            if (BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(i + 8, 2)) != 0) continue;

            ushort serverId = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(i + 10, 2));
            if (serverId == 0 || serverId > 9_999) continue;

            int legionLen = frame[i + 12];
            if (legionLen > 40 || i + 13 + legionLen > frame.Length) continue;

            if (legionLen > 0)
            {
                var legSlice = frame.Slice(i + 13, legionLen);
                Span<char> tmp = stackalloc char[40];
                if (Utf8.ToUtf16(legSlice, tmp, out int bytesRead, out _, replaceInvalidSequences: false, isFinalBlock: true) != OperationStatus.Done ||
                    bytesRead != legionLen)
                {
                    continue;
                }
            }

            if (_knownMobEntities.Contains(parent)) continue;
            parentKey = parent;
            return true;
        }
        return false;
    }

    private static ReadOnlySpan<byte> SpiritOwnerBuffAnchor => new byte[] { 0x80, 0x75, 0xD5, 0x2A, 0xBB, 0x03, 0x00, 0x00 };

    private bool TryExtractSpiritOwnerFromSpawn(ReadOnlySpan<byte> frame, int startOffset, ulong selfId, out ulong ownerId)
    {
        ownerId = 0;
        var anchor = SpiritOwnerBuffAnchor;
        int maxSearch = Math.Min(frame.Length - anchor.Length, startOffset + 120);
        for (int i = startOffset; i <= maxSearch; i++)
        {
            if (frame.Slice(i, anchor.Length).SequenceEqual(anchor))
            {
                int valStart = i + anchor.Length;
                if (valStart < frame.Length &&
                    TryPeekVarInt64(frame.Slice(valStart), out ulong cand, out int len) &&
                    len > 0 && cand is >= 1 and <= 9_999_999 && cand != selfId && !_knownMobEntities.Contains(cand))
                {
                    ownerId = cand;
                    return true;
                }
            }
        }
        return false;
    }

    private bool TryFindEffectCaster(ReadOnlySpan<byte> frame, int startOffset, ulong selfId, out ulong casterId)
    {
        casterId = 0;
        int end = Math.Min(frame.Length - 7, startOffset + 240);
        for (int i = startOffset; i <= end; i++)
        {
            if (frame[i] == 0x07 && frame[i + 1] == 0x02 && (frame[i + 2] == 0x06 || frame[i + 2] == 0x01))
            {
                uint caster = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(i + 3, 4));
                if (caster is >= 100 and <= 9_999_999 && caster != selfId && !_knownMobEntities.Contains(caster))
                {
                    casterId = caster;
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Exact RATmeter BasePlayerInfoProcessor.ReadPlayerName implementation:
    /// skips 4 header bytes after entityId varint, verifies bit 0x01 flag, reads varint byte length (1..72),
    /// and decodes with exact Aion 2 prefix-repeat RLE DecodeGameString.
    /// </summary>
    public static bool ReadPlayerName(ReadOnlySpan<byte> data, int start, out string name, out int endOffset)
    {
        name = "";
        endOffset = start;

        start += 4; // skip 4 header bytes after entityId varint
        if (start < 0 || start >= data.Length)
            return false;

        if ((data[start] & 0x01) == 0)
            return false;

        int pos = start + 1;
        if (pos >= data.Length)
            return false;

        if (!TryPeekVarInt(data.Slice(pos), out ulong nameByteLength, out int lenBytes))
            return false;

        if (nameByteLength < 1 || nameByteLength > 72)
            return false;

        pos += lenBytes;
        int byteLen = (int)nameByteLength;
        if (pos + byteLen > data.Length)
            return false;

        string decoded = DecodeGameString(data, pos, byteLen);
        if (string.IsNullOrEmpty(decoded) || IsAllDigits(decoded))
            return false;

        // Require >= 2 chars for pure ASCII names to filter 1-byte noise while allowing CJK names
        if (decoded.Length < 2 && decoded[0] < 0x80)
            return false;

        name = decoded;
        endOffset = pos + byteLen;
        return true;
    }

    /// <summary>
    /// Exact RATmeter RLE game string decoder:
    /// stops on 0x00; byte &lt; 32 repeats Math.Min(b, writePos) bytes from outBuf[0..repeatCount];
    /// UTF-8 decodes outBuf[0..writePos] and retains only Rune.IsLetterOrDigit(r).
    /// </summary>
    public static string DecodeGameString(ReadOnlySpan<byte> data, int pos, int maxLen)
    {
        if (maxLen <= 0 || pos < 0 || pos >= data.Length)
            return "";

        int available = Math.Min(maxLen, data.Length - pos);
        byte[] outBuf = new byte[available * 4];
        int writePos = 0;

        for (int i = 0; i < available; i++)
        {
            byte b = data[pos + i];
            if (b == 0)
                break;

            if (b < 32)
            {
                int repeatCount = Math.Min(b, writePos);
                for (int j = 0; j < repeatCount && writePos < outBuf.Length; j++)
                    outBuf[writePos++] = outBuf[j];
            }
            else if (writePos < outBuf.Length)
            {
                outBuf[writePos++] = b;
            }
        }

        if (writePos == 0)
            return "";

        string decoded = Encoding.UTF8.GetString(outBuf, 0, writePos);
        var sb = new StringBuilder(decoded.Length);
        foreach (Rune r in decoded.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(r))
                sb.Append(r);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Exact RATmeter 0x3633 (PlayerInfo / self) decoder:
    /// pos = varintLen + 2 -> entityId varint -> ReadPlayerName -> u16le serverId -> u8 jobCode ->
    /// backward 256-byte scan for CombatPower pair (currentCP &lt;= highestCP in [10_000..2_000_000]).
    /// Strictly validates frame size, character name, exact known serverId right after name, and valid jobCode
    /// so misaligned/partial frames can never hijack the active character.
    /// </summary>
    private void TryDecodePlayerInfo(ReadOnlySpan<byte> frame)
    {
        try
        {
            // Real Aion 2 self PlayerInfo (0x3633) packets are substantial character state frames
            if (frame.Length < 32) return;
            if (!TryPeekVarInt(frame, out _, out int varintLen)) return;
            int pos = varintLen + 2; // len + opcode (0x3633)
            if (pos >= frame.Length) return;

            if (!TryPeekVarInt64(frame.Slice(pos), out ulong entityId, out int eidLen)) return;
            if (entityId < 1) return;
            pos += eidLen;

            string name;
            int afterNameOffset;
            if (!ReadPlayerName(frame, pos, out name, out afterNameOffset))
            {
                // Bounded tight recovery for minor +/-1..2 byte client header shifts ONLY when an exact official
                // PlayNC ServerId and valid adjacent jobCode immediately follow the recovered name.
                bool recovered = false;
                ReadOnlySpan<int> deltas = stackalloc int[] { 1, -1, 2 };
                foreach (int delta in deltas)
                {
                    int candPos = pos + delta;
                    if (candPos < 0 || candPos >= frame.Length) continue;
                    if (ReadPlayerName(frame, candPos, out var candName, out var candEnd) &&
                        candName.Length is >= 2 and <= 16 &&
                        char.IsLetter(candName[0]) &&
                        !IsAllDigits(candName))
                    {
                        int tightLimit = Math.Min(frame.Length - 2, candEnd + 12);
                        int nearSrv = FindServerIdInWindow(frame, candEnd, tightLimit, requireExact: true, out int nearSrvOff);
                        if (nearSrv > 0 && ResolveJobCodeNearServer(frame, candEnd, nearSrvOff) is not null)
                        {
                            name = candName;
                            afterNameOffset = candEnd;
                            recovered = true;
                            break;
                        }
                    }
                }
                if (!recovered)
                    return;
            }

            // Strict player name sanity: 2..16 chars, starts with a letter, no digits-only or whitespace/#
            if (name.Length < 2 || name.Length > 16 || !char.IsLetter(name[0]) || IsAllDigits(name))
                return;

            if (afterNameOffset + 3 > frame.Length)
                return;

            int rawServerId = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(afterNameOffset, 2));
            int serverId = 0;
            int serverIdOffset = afterNameOffset;

            if (_catalog.IsExactKnownServerId(rawServerId) || _catalog.IsKnownServerId(rawServerId))
            {
                serverId = rawServerId;
            }
            else
            {
                // Bounded tight header window (+12 bytes) ONLY for exact official PlayNC server IDs
                int tightLimit = Math.Min(frame.Length - 2, afterNameOffset + 12);
                serverId = FindServerIdInWindow(frame, afterNameOffset, tightLimit, requireExact: true, out serverIdOffset);
            }

            // Never emit a self PlayerInfo event without a verified known Aion 2 ServerId
            if (serverId <= 0)
                return;

            string? className = ResolveJobCodeNearServer(frame, afterNameOffset, serverIdOffset);

            // Never emit a self PlayerInfo event with an unknown/corrupt jobCode byte
            if (string.IsNullOrWhiteSpace(className))
                return;

            var reg = _catalog.ServerIdToRegion(serverId);
            if (!string.IsNullOrWhiteSpace(reg))
                _selfServerRegion = reg;

            TryParseCombatPower(frame, out int combatPower);

            TrackKnownPlayerEntity(entityId, className, authoritativePlayerPacket: true, playerName: name);

            _sink.OnPacketMatched();
            _sink.OnPlayerInfo(new Aion2PlayerInfoEvent(entityId, name, serverId, className, combatPower, IsSelf: true));
        }
        catch
        {
            // Ignore malformed 0x3633 PlayerInfo frames
        }
    }

    /// <summary>
    /// Exact RATmeter 0x3645 (OtherPlayersInfo) decoder:
    /// pos = varintLen + 2 -> entityId varint -> ReadPlayerName -> jobCode & serverId detection
    /// (supports both jobCode-first and serverId-first layouts and prioritizes the near header window
    /// + self region so appearance bytes later in the frame never shadow the real serverId).
    /// </summary>
    private void TryDecodeOtherPlayersInfo(ReadOnlySpan<byte> frame)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int varintLen)) return;
            int pos = varintLen + 2; // len + opcode (0x3645)
            if (pos >= frame.Length) return;

            if (!TryPeekVarInt64(frame.Slice(pos), out ulong entityId, out int eidLen)) return;
            if (entityId < 1) return;
            pos += eidLen;

            string name;
            int afterNameOffset;
            if (!ReadPlayerName(frame, pos, out name, out afterNameOffset))
            {
                // Bounded fallback for minor client header shifts: only accept when an exact known ServerId follows nearby
                bool recovered = false;
                ReadOnlySpan<int> deltas = stackalloc int[] { 1, -1, 2 };
                foreach (int delta in deltas)
                {
                    int candPos = pos + delta;
                    if (candPos < 0 || candPos >= frame.Length) continue;
                    if (ReadPlayerName(frame, candPos, out var candName, out var candEnd) &&
                        candName.Length is >= 2 and <= 24)
                    {
                        int nearSrv = FindServerIdInWindow(frame, candEnd, Math.Min(frame.Length - 2, candEnd + 40), requireExact: true);
                        if (nearSrv > 0)
                        {
                            name = candName;
                            afterNameOffset = candEnd;
                            recovered = true;
                            break;
                        }
                    }
                }
                if (!recovered)
                    return;
            }

            int jobCode = -1;
            int serverId = 0;

            // Check if serverId appears directly at afterNameOffset (u16le serverId + u8 jobCode, matching 0x3633)
            if (afterNameOffset + 2 <= frame.Length)
            {
                int directSrv = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(afterNameOffset, 2));
                bool directIsExact = _catalog.IsExactKnownServerId(directSrv);
                bool directMatchesRegion = directIsExact &&
                    (string.IsNullOrEmpty(_selfServerRegion) ||
                     string.Equals(_catalog.ServerIdToRegion(directSrv), _selfServerRegion, StringComparison.OrdinalIgnoreCase));

                int nextJob = afterNameOffset + 6 <= frame.Length
                    ? (int)BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(afterNameOffset + 2, 4))
                    : (afterNameOffset + 2 < frame.Length ? frame[afterNameOffset + 2] : -1);
                if (directMatchesRegion && (MapJobCodeToClass(frame[afterNameOffset]) is null || MapJobCodeToClass(nextJob) is not null))
                {
                    serverId = directSrv;
                    if (MapJobCodeToClass(nextJob) is not null)
                        jobCode = nextJob;
                }
            }

            // Standard RATmeter 0x3645 layout: varint jobCode at afterNameOffset followed by serverId
            if (serverId == 0)
            {
                int serverScanStart = afterNameOffset;
                if (afterNameOffset < frame.Length &&
                    TryPeekVarInt(frame.Slice(afterNameOffset), out ulong jobCodeVarInt, out int jobVarIntLen) &&
                    jobVarIntLen >= 1 &&
                    MapJobCodeToClass((int)jobCodeVarInt) is not null)
                {
                    jobCode = (int)jobCodeVarInt;
                    serverScanStart = afterNameOffset + jobVarIntLen;
                }

                serverId = FindServerId(frame, serverScanStart);
                if (serverId == 0 && serverScanStart > afterNameOffset)
                    serverId = FindServerId(frame, afterNameOffset);
            }

            string? className = MapJobCodeToClass(jobCode);
            TrackKnownPlayerEntity(entityId, className, authoritativePlayerPacket: true, playerName: name);

            _sink.OnPacketMatched();
            _sink.OnPlayerInfo(new Aion2PlayerInfoEvent(entityId, name, serverId, className, CombatPower: 0, IsSelf: false));
        }
        catch
        {
            // Ignore malformed 0x3645 OtherPlayersInfo frames
        }
    }

    private void TrackKnownPlayerEntity(
        ulong entityId,
        string? className,
        bool authoritativePlayerPacket = false,
        string? playerName = null)
    {
        if (entityId == 0) return;

        // NEVER promote a known mob / Training Scarecrow into a player from a skill or damage packet!
        if (!authoritativePlayerPacket && _knownMobEntities.Contains(entityId))
            return;

        if (_knownPlayerEntities.Count > 12_000)
            _knownPlayerEntities.Clear();
        if (_knownPlayerClasses.Count > 12_000)
            _knownPlayerClasses.Clear();
        if (_knownPlayerNames.Count > 12_000)
            _knownPlayerNames.Clear();
        if (_knownMobEntities.Count > 12_000)
            _knownMobEntities.Clear();
        if (_summonOwners.Count > 12_000)
            _summonOwners.Clear();

        _knownPlayerEntities.Add(entityId);
        if (authoritativePlayerPacket)
            _knownMobEntities.Remove(entityId);
        if (className is not null)
            _knownPlayerClasses[entityId] = className;
        if (!string.IsNullOrWhiteSpace(playerName))
            _knownPlayerNames[entityId] = playerName.Trim();
    }

    public static bool TryParseCombatPower(ReadOnlySpan<byte> frame, out int combatPower)
    {
        combatPower = 0;
        const int pairSize = 16;
        if (frame.Length < pairSize) return false;

        int start = frame.Length - pairSize;
        int min = Math.Max(0, start - 256);
        for (int offset = start; offset >= min; offset--)
        {
            ulong cur = BinaryPrimitives.ReadUInt64LittleEndian(frame.Slice(offset, 8));
            ulong high = BinaryPrimitives.ReadUInt64LittleEndian(frame.Slice(offset + 8, 8));
            if (cur is >= 10_000 and <= 2_000_000 &&
                high is >= 10_000 and <= 2_000_000 &&
                cur <= high)
            {
                combatPower = (int)cur;
                return true;
            }
        }
        return false;
    }

    private int FindServerId(ReadOnlySpan<byte> data, int startOffset)
    {
        int limit = data.Length - 2;
        if (startOffset < 0 || startOffset > limit)
            return 0;

        int nearLimit = Math.Min(limit, startOffset + 48);

        // Pass 1: Prefer exact official PlayNC server IDs in the near header window (matching self region first)
        int found = FindServerIdInWindow(data, startOffset, nearLimit, requireExact: true);
        if (found > 0) return found;

        // Pass 2: Full remaining frame for exact official PlayNC server IDs (matching self region first)
        if (nearLimit < limit)
        {
            found = FindServerIdInWindow(data, nearLimit + 1, limit, requireExact: true);
            if (found > 0) return found;
        }

        // Pass 3: Fallback to broader valid Aion 2 regional server ID blocks (near header first, then full frame)
        found = FindServerIdInWindow(data, startOffset, nearLimit, requireExact: false);
        if (found > 0) return found;

        if (nearLimit < limit)
            return FindServerIdInWindow(data, nearLimit + 1, limit, requireExact: false);

        return 0;
    }

    private static string? ResolveJobCodeNearServer(ReadOnlySpan<byte> frame, int afterNameOffset, int serverIdOffset)
    {
        // Primary Aion 2 0x3633 layout (verified against live PlayNC pcdata API & A2Tools self_profile):
        // [u16le serverId][u32le pcId] (where pcId is 5..8 Gladiator, 9..12 Templar, ..., 45..48 Brawler)
        if (serverIdOffset >= 0 && serverIdOffset + 6 <= frame.Length)
        {
            uint pcId32 = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(serverIdOffset + 2, 4));
            if (pcId32 <= 255)
            {
                var cls32 = MapJobCodeToClass((int)pcId32);
                if (cls32 is not null)
                    return cls32;
            }
        }

        if (serverIdOffset >= 0 && serverIdOffset + 2 < frame.Length)
        {
            var cls = MapJobCodeToClass(frame[serverIdOffset + 2]);
            if (cls is not null)
                return cls;
        }

        // Alternate layout: [u8 pcId][u16le serverId]
        if (serverIdOffset > afterNameOffset && serverIdOffset - 1 < frame.Length)
        {
            var cls = MapJobCodeToClass(frame[serverIdOffset - 1]);
            if (cls is not null)
                return cls;
        }

        if (afterNameOffset >= 0 && afterNameOffset < frame.Length)
            return MapJobCodeToClass(frame[afterNameOffset]);

        return null;
    }

    private int FindServerIdInWindow(ReadOnlySpan<byte> data, int startOffset, int endOffset, bool requireExact) =>
        FindServerIdInWindow(data, startOffset, endOffset, requireExact, out _);

    private int FindServerIdInWindow(ReadOnlySpan<byte> data, int startOffset, int endOffset, bool requireExact, out int foundOffset)
    {
        foundOffset = -1;
        if (startOffset < 0 || startOffset > endOffset || endOffset > data.Length - 2)
            return 0;

        if (!string.IsNullOrEmpty(_selfServerRegion))
        {
            for (int i = startOffset; i <= endOffset; i++)
            {
                int candidate = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(i, 2));
                bool ok = requireExact ? _catalog.IsExactKnownServerId(candidate) : _catalog.IsKnownServerId(candidate);
                if (ok && string.Equals(_catalog.ServerIdToRegion(candidate), _selfServerRegion, StringComparison.OrdinalIgnoreCase))
                {
                    foundOffset = i;
                    return candidate;
                }
            }
        }

        for (int i = startOffset; i <= endOffset; i++)
        {
            int candidate = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(i, 2));
            bool ok = requireExact ? _catalog.IsExactKnownServerId(candidate) : _catalog.IsKnownServerId(candidate);
            if (ok)
            {
                foundOffset = i;
                return candidate;
            }
        }

        return 0;
    }

    /// <summary>
    /// Exact official Aion 2 pcId -> ClassName table verified live against PlayNC Global/EU pcdata API
    /// (https://aion2.plaync.com/en-us/api/gameinfo/pcdata?lang=en-US&amp;region=eu).
    /// Each class occupies a 4-ID block: (Male Light, Female Light, Male Dark, Female Dark).
    /// </summary>
    public static string? MapJobCodeToClass(int code) => code switch
    {
        >= 5 and <= 8 => "Gladiator",       // 5=Light M, 6=Light F, 7=Dark M, 8=Dark F
        >= 9 and <= 12 => "Templar",        // 9..12
        >= 13 and <= 16 => "Ranger",        // 13..16
        >= 17 and <= 20 => "Assassin",      // 17..20
        >= 21 and <= 24 => "Spiritmaster",  // 21..24 (ELEMENTALIST)
        >= 25 and <= 28 => "Sorcerer",      // 25..28
        >= 29 and <= 32 => "Cleric",        // 29..32
        >= 33 and <= 36 => "Chanter",       // 33..36
        >= 45 and <= 48 => "Brawler",       // 45..48 (Fighter)
        _ => null
    };

    private static bool IsAllDigits(string value)
    {
        foreach (char c in value)
            if (!char.IsDigit(c)) return false;
        return true;
    }

    private void TryDecodeEntityDeath(ReadOnlySpan<byte> frame)
    {
        try
        {
            var r = new Aion2BinaryReader(frame);
            if (!r.TryReadVarInt(out _)) return;            // len
            if (!r.TryReadU16(out _)) return;               // opcode (0x8D04)
            if (!r.TryReadVarInt64(out ulong entityId)) return;
            if (entityId == 0) return;

            // Optional ownership/kill tail: <4 bytes> <killer varint> <serverId u16le> <nameLen u8> <utf8 name>
            ulong killerEntityId = 0;
            int killerServerId = 0;
            string? killerName = null;
            if (r.Remaining >= 9)
            {
                var tail = r;
                if (tail.TrySkip(4) &&
                    tail.TryReadVarInt64(out ulong candKiller) &&
                    candKiller > 0 &&
                    tail.TryReadU16(out ushort candSrv) &&
                    _catalog.IsKnownServerId(candSrv) &&
                    tail.TryReadLengthPrefixedString(out string candName) &&
                    !string.IsNullOrWhiteSpace(candName) &&
                    candName.Length <= 32)
                {
                    killerEntityId = candKiller;
                    killerServerId = candSrv;
                    killerName = candName.Trim();
                }
            }

            if (killerEntityId > 0 && killerEntityId != entityId)
            {
                // 0x8D04 also carries summon-ownership records when entityId is a player summon!
                if (_knownSummonEntities.Contains(entityId) && !_knownMobEntities.Contains(killerEntityId))
                {
                    RegisterSummonLink(entityId, killerEntityId);
                }

                if (!string.IsNullOrWhiteSpace(killerName) &&
                    killerName.Length is >= 2 and <= 16 &&
                    char.IsLetter(killerName[0]) &&
                    !IsAllDigits(killerName) &&
                    !_knownMobEntities.Contains(killerEntityId) &&
                    !_knownPlayerNames.ContainsKey(killerEntityId))
                {
                    _knownPlayerNames[killerEntityId] = killerName;
                    TrackKnownPlayerEntity(killerEntityId, null, authoritativePlayerPacket: true, playerName: killerName);
                    _sink.OnPlayerInfo(new Aion2PlayerInfoEvent(killerEntityId, killerName, killerServerId, ClassName: null, CombatPower: 0, IsSelf: false));
                }
            }

            _sink.OnPacketMatched();
            _sink.OnEntityDeath(new Aion2EntityDeathEvent(entityId, killerEntityId, killerServerId, killerName));
        }
        catch
        {
            // Ignore malformed death frames
        }
    }

    // ==================== LIVE ABYSS PAIRING (0x400A), ARTIFACTS (0xE305/0xE307), LOOT (0x561E/0x561B), PING (0x3603) ====================

    /// <summary>
    /// Live Abyss server pairing packet (0x400A, wire bytes 0A 40):
    /// &lt;len varint&gt; &lt;0A 40&gt; &lt;kind u16 (01 01)&gt; &lt;count u8 (1..8)&gt; [&lt;serverId u16le (1000..2999)&gt; &lt;side u8 (1..2)&gt;] * count
    /// </summary>
    private void TryDecodeAbyssMatchup(ReadOnlySpan<byte> frame)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int at)) return;
            if (at + 5 > frame.Length) return;
            if (frame[at] != 0x0A || frame[at + 1] != 0x40) return;

            int count = frame[at + 4];
            if (count < 1 || count > 8) return;
            if (at + 5 + count * 3 > frame.Length) return;

            var servers = new List<Aion2AbyssMatchupServer>(count);
            for (int i = 0; i < count; i++)
            {
                int p = at + 5 + i * 3;
                int serverId = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(p, 2));
                int side = frame[p + 2];
                if (serverId is < 1000 or > 2999 || side is not (1 or 2))
                    return;
                servers.Add(new Aion2AbyssMatchupServer(serverId, side));
            }

            if (servers.Count == 0) return;

            _sink.OnPacketMatched();
            _sink.OnAbyssMatchup(new Aion2AbyssMatchupEvent(servers, DateTime.UtcNow));
        }
        catch
        {
            // Ignore malformed matchup frames
        }
    }

    /// <summary>
    /// Exact Instant Abyss Entry (0xE305, wire 05 E3) and Abyss Map Artifacts (0xE307, wire 07 E3):
    ///   07 E3 &lt;00 00&gt; &lt;wars u8&gt; wars * &lt;war&gt; &lt;artifacts u8&gt; artifacts * &lt;artifact (17B)&gt;
    ///   05 E3 &lt;war&gt; &lt;artifacts u8&gt; artifacts * &lt;artifact (17B)&gt;
    /// </summary>
    private void TryDecodeAbyssArtifacts(ReadOnlySpan<byte> frame, bool isEntry)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int at)) return;
            int pos = at + 2;
            if (pos >= frame.Length) return;

            int warCount;
            if (!isEntry)
            {
                if (pos + 3 > frame.Length) return;
                if (frame[pos] != 0x00 || frame[pos + 1] != 0x00) return;
                warCount = frame[pos + 2];
                if (warCount < 1 || warCount > 8) return;
                pos += 3;
            }
            else
            {
                warCount = 1;
            }

            if (!TryParseArtifactWarsAndList(frame, pos, warCount, out var wars, out var artifacts))
                return;

            int layer = wars.Count > 0 && wars[0].Layer > 0
                ? wars[0].Layer
                : (artifacts.Count > 0 ? artifacts[0].Layer : 1);

            var ev = new Aion2AbyssZoneEvent(isEntry, layer, wars, artifacts, DateTime.UtcNow);
            _sink.OnPacketMatched();
            if (isEntry)
                _sink.OnAbyssZoneEntered(ev);
            else
                _sink.OnAbyssArtifactsUpdated(ev);
        }
        catch
        {
            // Ignore malformed Abyss artifact frames
        }
    }

    private static bool TryParseArtifactWarsAndList(
        ReadOnlySpan<byte> frame,
        int offset,
        int warsRemaining,
        out List<Aion2AbyssArtifactWarEntry> wars,
        out List<Aion2AbyssArtifactEntry> artifacts)
    {
        wars = new List<Aion2AbyssArtifactWarEntry>();
        artifacts = new List<Aion2AbyssArtifactEntry>();

        if (warsRemaining == 0)
            return TryParseArtifactEntries(frame, offset, out artifacts);

        if (offset + 15 > frame.Length)
            return false;

        uint eventId = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(offset + 1, 4));
        if (eventId is < 1 or >= 1_000_000)
            return false;

        if (!TryReadArtifactTimestampMs(frame, offset + 7, out long sinceMs))
            return false;

        int layer = Math.Max(1, (int)(eventId / 1000));

        if (sinceMs != 0)
        {
            if (TryParseArtifactWarWithUntil(frame, offset, warsRemaining, eventId, layer, sinceMs, out wars, out artifacts))
                return true;
            return TryParseArtifactWarWithoutUntil(frame, offset, warsRemaining, eventId, layer, sinceMs, out wars, out artifacts);
        }
        else
        {
            if (TryParseArtifactWarWithoutUntil(frame, offset, warsRemaining, eventId, layer, sinceMs, out wars, out artifacts))
                return true;
            return TryParseArtifactWarWithUntil(frame, offset, warsRemaining, eventId, layer, sinceMs, out wars, out artifacts);
        }
    }

    private static bool TryParseArtifactWarWithUntil(
        ReadOnlySpan<byte> frame,
        int offset,
        int warsRemaining,
        uint eventId,
        int layer,
        long sinceMs,
        out List<Aion2AbyssArtifactWarEntry> wars,
        out List<Aion2AbyssArtifactEntry> artifacts)
    {
        wars = new List<Aion2AbyssArtifactWarEntry>();
        artifacts = new List<Aion2AbyssArtifactEntry>();
        if (offset + 23 > frame.Length) return false;
        if (!TryReadArtifactTimestampMs(frame, offset + 15, out long untilMs)) return false;
        if (!TryParseArtifactWarsAndList(frame, offset + 23, warsRemaining - 1, out var restWars, out artifacts))
            return false;
        wars.Add(new Aion2AbyssArtifactWarEntry(eventId, layer, sinceMs, untilMs));
        wars.AddRange(restWars);
        return true;
    }

    private static bool TryParseArtifactWarWithoutUntil(
        ReadOnlySpan<byte> frame,
        int offset,
        int warsRemaining,
        uint eventId,
        int layer,
        long sinceMs,
        out List<Aion2AbyssArtifactWarEntry> wars,
        out List<Aion2AbyssArtifactEntry> artifacts)
    {
        wars = new List<Aion2AbyssArtifactWarEntry>();
        artifacts = new List<Aion2AbyssArtifactEntry>();
        if (!TryParseArtifactWarsAndList(frame, offset + 15, warsRemaining - 1, out var restWars, out artifacts))
            return false;
        wars.Add(new Aion2AbyssArtifactWarEntry(eventId, layer, sinceMs, 0));
        wars.AddRange(restWars);
        return true;
    }

    private static bool TryParseArtifactEntries(
        ReadOnlySpan<byte> frame,
        int offset,
        out List<Aion2AbyssArtifactEntry> artifacts)
    {
        artifacts = new List<Aion2AbyssArtifactEntry>();
        if (offset >= frame.Length)
            return false;

        int count = frame[offset];
        const int artifactBytes = 17;
        if (count < 1 || count > 32 || frame.Length != offset + 1 + count * artifactBytes)
            return false;

        artifacts = new List<Aion2AbyssArtifactEntry>(count);
        for (int i = 0; i < count; i++)
        {
            int at = offset + 1 + i * artifactBytes;
            uint id = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(at, 4));
            if (id is < 1 or >= 1_000_000)
                return false;

            byte ownerCode = frame[at + 8];
            int layer = Math.Max(1, (int)(id / 1000));
            string name = Aion2CatalogService.ResolveAbyssArtifactName(id);
            string ownerFaction = Aion2CatalogService.ResolveAbyssArtifactOwner(ownerCode);
            artifacts.Add(new Aion2AbyssArtifactEntry(id, name, layer, ownerCode, ownerFaction));
        }

        return true;
    }

    private static bool TryReadArtifactTimestampMs(ReadOnlySpan<byte> frame, int offset, out long tsMs)
    {
        tsMs = 0;
        if (offset + 8 > frame.Length)
            return false;
        ulong raw = BinaryPrimitives.ReadUInt64LittleEndian(frame.Slice(offset, 8));
        if (raw > (ulong)long.MaxValue)
            return false;
        long val = (long)raw;
        if (val != 0 && (val < 1_577_836_800_000L || val >= 4_102_444_800_000L))
            return false;
        tsMs = val;
        return true;
    }

    /// <summary>
    /// Exact Live Loot Dropped packet (0x561E, wire 1E 56):
    /// 1E 56 &lt;n u8&gt; (&lt;drop: 63 bytes&gt;)* &lt;u8&gt;
    /// Within each 63-byte drop: +28 sourceEntity u32, +32 u32, +36 itemId u32 (9 digits), +40 count u32, +44 ownerKind u8, +45 ownerId u64.
    /// </summary>
    private void TryDecodeLootDropped(ReadOnlySpan<byte> frame)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int at)) return;
            int bodyStart = at + 2;
            if (bodyStart >= frame.Length) return;

            var b = frame.Slice(bodyStart);
            int n = b[0];
            const int dropSize = 63;
            if (n < 1 || (b.Length != 1 + n * dropSize + 1 && b.Length != 1 + n * dropSize))
                return;

            var nowUtc = DateTime.UtcNow;
            var decoded = new List<Aion2LootDropEvent>(n);
            for (int i = 0; i < n; i++)
            {
                var d = b.Slice(1 + i * dropSize, dropSize);
                uint itemId = BinaryPrimitives.ReadUInt32LittleEndian(d.Slice(36, 4));
                if (itemId is < 100_000_000 or >= 1_000_000_000)
                    return;

                uint sourceEntity = BinaryPrimitives.ReadUInt32LittleEndian(d.Slice(28, 4));
                uint count = BinaryPrimitives.ReadUInt32LittleEndian(d.Slice(40, 4));
                byte ownerKind = d[44];
                ulong ownerId = BinaryPrimitives.ReadUInt64LittleEndian(d.Slice(45, 8));

                decoded.Add(new Aion2LootDropEvent(
                    SourceEntityId: sourceEntity,
                    ItemId: itemId,
                    Count: Math.Max(1u, count),
                    OwnerKind: ownerKind,
                    OwnerId: ownerId,
                    IsGainedPacket: false,
                    ChangeKind: 0,
                    StackTotal: count,
                    TimestampUtc: nowUtc));
            }

            foreach (var ev in decoded)
            {
                _sink.OnPacketMatched();
                _sink.OnLootDropped(ev);
            }
        }
        catch
        {
            // Ignore malformed loot drop frames
        }
    }

    /// <summary>
    /// Exact Live Items Gained packet (0x561B, wire 1B 56):
    /// 1B 56 &lt;n u8&gt; (&lt;entry&gt;)* where each entry head (22 bytes) has:
    ///   +0 change u8 (0=New, 1=Changed, 2=Removed), +1 &lt;=1, +2 instance u32 (!=0), +5..+9 zero mask,
    ///   +10 itemId u32 (100_000_000..999_999_999), +14 stackTotal u64.
    /// </summary>
    private void TryDecodeItemsGained(ReadOnlySpan<byte> frame)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int at)) return;
            int bodyStart = at + 2;
            if (bodyStart >= frame.Length) return;

            var b = frame.Slice(bodyStart);
            int n = b[0];
            if (n < 1 || n > 64) return;

            var parsed = new List<(uint ItemId, ulong Total, byte Change)>(n);
            int cur = 1;
            for (int i = 0; i < n; i++)
            {
                if (!TryReadItemGainedHead(b, cur, out uint itemId, out ulong total, out byte change))
                    return;
                parsed.Add((itemId, total, change));
                if (i + 1 == n) break;

                int next = -1;
                for (int p = cur + 22 + 15; p + 22 <= b.Length; p++)
                {
                    if (TryReadItemGainedHead(b, p, out _, out _, out _))
                    {
                        next = p;
                        break;
                    }
                }
                if (next < 0) return;
                cur = next;
            }

            var nowUtc = DateTime.UtcNow;
            if (_itemStackTotals.Count > 2048)
                _itemStackTotals.Clear();

            foreach (var (itemId, total, change) in parsed)
            {
                bool hadPrev = _itemStackTotals.TryGetValue(itemId, out ulong prevTotal);
                _itemStackTotals[itemId] = total;

                ulong gained;
                if (change == 0) // New
                    gained = Math.Max(1UL, total);
                else if (change == 1 && hadPrev && total > prevTotal) // Stack grew
                    gained = total - prevTotal;
                else
                    continue; // Removed (2) or unchanged/decreased stack -> not loot gained

                uint clampedCount = gained > uint.MaxValue ? uint.MaxValue : (uint)gained;
                _sink.OnPacketMatched();
                _sink.OnLootDropped(new Aion2LootDropEvent(
                    SourceEntityId: 0,
                    ItemId: itemId,
                    Count: clampedCount,
                    OwnerKind: 2,
                    OwnerId: 0,
                    IsGainedPacket: true,
                    ChangeKind: change,
                    StackTotal: total,
                    TimestampUtc: nowUtc));
            }
        }
        catch
        {
            // Ignore malformed items-gained frames
        }
    }

    private static bool TryReadItemGainedHead(
        ReadOnlySpan<byte> b,
        int offset,
        out uint itemId,
        out ulong total,
        out byte change)
    {
        itemId = 0;
        total = 0;
        change = 0;
        if (offset < 0 || offset + 22 > b.Length)
            return false;

        var h = b.Slice(offset, 22);
        change = h[0];
        if (change > 2 || h[1] > 1)
            return false;

        uint instance = BinaryPrimitives.ReadUInt32LittleEndian(h.Slice(2, 4));
        if (instance == 0)
            return false;

        if (h[5] != 0 || h[6] != 0 || h[8] != 0 || h[9] != 0)
            return false;

        itemId = BinaryPrimitives.ReadUInt32LittleEndian(h.Slice(10, 4));
        if (itemId is < 100_000_000 or >= 1_000_000_000)
            return false;

        total = BinaryPrimitives.ReadUInt64LittleEndian(h.Slice(14, 8));
        bool stackOk = change == 2 ? total == 0 : (total >= 1 && total < (1UL << 40));
        return stackOk;
    }

    /// <summary>
    /// Exact S2C Ping Response packet (0x3603, wire 03 36 00 00 &lt;clientSentRaw i64le&gt; ...).
    /// </summary>
    private void TryDecodePingResponse(ReadOnlySpan<byte> frame)
    {
        try
        {
            if (!TryPeekVarInt(frame, out _, out int at)) return;
            if (at + 12 > frame.Length) return;
            if (frame[at] != 0x03 || frame[at + 1] != 0x36 || frame[at + 2] != 0x00 || frame[at + 3] != 0x00)
                return;

            long clientSentRaw = BinaryPrimitives.ReadInt64LittleEndian(frame.Slice(at + 4, 8));
            _sink.OnPingResponse(clientSentRaw, DateTime.UtcNow);
        }
        catch
        {
            // Ignore malformed ping response frames
        }
    }

    // ==================== PASSIVE S2C SOCIAL / LEGION WINDOW NAME HARVESTER ====================

    private static bool IsExcludedSocialHarvestOpcode(ushort opcode) => opcode switch
    {
        0x3804 or 0x3805 or 0x3802 or 0x381C or 0x382A or 0x382B or 0x382C or
        0x9701 or 0x9702 or 0x9703 or 0x9704 or
        0x8D00 or 0x8D04 or 0x3603 or 0x3641 or
        0x400A or 0xE305 or 0xE307 or 0x561E or 0x561B or 0xFFFF => true,
        _ => false
    };

    private void TryHarvestSocialRosterNames(ReadOnlySpan<byte> frame)
    {
        try
        {
            var ctx = Volatile.Read(ref _socialContext);
            if (!ctx.HasLegion && !ctx.HasSelf)
                return;

            if (!TryPeekVarInt(frame, out _, out int varintLen))
                return;

            int bodyStart = varintLen + 2;
            if (bodyStart >= frame.Length)
                return;

            var body = frame.Slice(bodyStart);
            bool matchedContext =
                (ctx.HasLegion && ContainsUtf8IgnoreCase(body, ctx.LegionUtf8Exact, ctx.LegionUtf8Lower, ctx.LegionUtf8Upper)) ||
                (ctx.HasSelf && ContainsUtf8IgnoreCase(body, ctx.SelfUtf8Exact, ctx.SelfUtf8Lower, ctx.SelfUtf8Upper));

            if (!matchedContext)
                return;

            const int MaxCandidatesPerFrame = 80;
            var candidates = new List<string>(32);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < body.Length - 2 && candidates.Count < MaxCandidatesPerFrame; i++)
            {
                byte rawLen = body[i];
                if (rawLen < 2 || rawLen > 20)
                    continue;
                if (i + 1 + rawLen > body.Length)
                    continue;

                var slice = body.Slice(i + 1, rawLen);
                if (TryExtractSocialCandidateName(slice, ctx.LegionName, out string candidate))
                {
                    if (seen.Add(candidate))
                        candidates.Add(candidate);
                    i += rawLen;
                }
            }

            if (candidates.Count >= 2)
            {
                _sink.OnSocialRosterNamesSpotted(candidates);
            }
        }
        catch
        {
            // Never interfere with live S2C frame decoding
        }
    }

    private static bool ContainsUtf8IgnoreCase(
        ReadOnlySpan<byte> haystack,
        byte[] needleExact,
        byte[] needleLower,
        byte[] needleUpper)
    {
        if (needleExact.Length == 0 || haystack.Length < needleExact.Length)
            return false;

        if (haystack.IndexOf(needleExact) >= 0)
            return true;
        if (needleLower.Length > 0 && haystack.IndexOf(needleLower) >= 0)
            return true;
        if (needleUpper.Length > 0 && haystack.IndexOf(needleUpper) >= 0)
            return true;

        if (needleLower.Length == 0 || haystack.Length < needleLower.Length)
            return false;

        bool hasAsciiLetter = false;
        for (int i = 0; i < needleLower.Length; i++)
        {
            if (needleLower[i] is >= (byte)'a' and <= (byte)'z')
            {
                hasAsciiLetter = true;
                break;
            }
        }
        if (!hasAsciiLetter)
            return false;

        byte first = needleLower[0];
        bool firstIsAsciiLower = first is >= (byte)'a' and <= (byte)'z';
        byte firstUpper = firstIsAsciiLower ? (byte)(first - 32) : first;
        int limit = haystack.Length - needleLower.Length;
        int pos = 0;

        while (pos <= limit)
        {
            int found = firstIsAsciiLower
                ? haystack.Slice(pos, limit - pos + 1).IndexOfAny(first, firstUpper)
                : haystack.Slice(pos, limit - pos + 1).IndexOf(first);
            if (found < 0)
                return false;

            int start = pos + found;
            bool matched = true;
            for (int j = 1; j < needleLower.Length; j++)
            {
                byte hb = haystack[start + j];
                if (hb is >= (byte)'A' and <= (byte)'Z')
                    hb = (byte)(hb + 32);
                if (hb != needleLower[j])
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
                return true;

            pos = start + 1;
        }

        return false;
    }

    private static bool TryExtractSocialCandidateName(
        ReadOnlySpan<byte> slice,
        string knownLegionName,
        out string candidateName)
    {
        candidateName = "";
        if (slice.Length < 2 || slice.Length > 20)
            return false;

        // First byte must be an ASCII letter or a valid UTF-8 multi-byte lead byte (never control/digit/punctuation)
        byte first = slice[0];
        bool validStart =
            (first >= (byte)'A' && first <= (byte)'Z') ||
            (first >= (byte)'a' && first <= (byte)'z') ||
            (first >= 0xC2 && first <= 0xF4);
        if (!validStart)
            return false;

        bool hasRle = false;
        int simWritePos = 0;
        int literalBytes = 0;
        int rleOps = 0;

        for (int i = 0; i < slice.Length; i++)
        {
            byte b = slice[i];
            if (b == 0)
                return false;

            if (b < 0x20)
            {
                if (i == 0 || b > simWritePos || rleOps >= 2)
                    return false;
                hasRle = true;
                rleOps++;
                simWritePos += b;
                if (simWritePos > 64)
                    return false;
            }
            else if (b < 0x80)
            {
                bool isAsciiAlnum =
                    (b >= (byte)'A' && b <= (byte)'Z') ||
                    (b >= (byte)'a' && b <= (byte)'z') ||
                    (b >= (byte)'0' && b <= (byte)'9');
                if (!isAsciiAlnum)
                    return false;
                literalBytes++;
                simWritePos++;
            }
            else
            {
                literalBytes++;
                simWritePos++;
            }
        }

        string decoded;
        Span<char> charBuf = stackalloc char[64];

        if (!hasRle)
        {
            var status = Utf8.ToUtf16(slice, charBuf, out int bytesRead, out int charsWritten, replaceInvalidSequences: false, isFinalBlock: true);
            if (status != OperationStatus.Done || bytesRead != slice.Length || charsWritten < 2 || charsWritten > 16)
                return false;
            decoded = new string(charBuf.Slice(0, charsWritten));
        }
        else
        {
            if (literalBytes < 2)
                return false;

            Span<byte> expanded = stackalloc byte[64];
            int writePos = 0;
            for (int i = 0; i < slice.Length; i++)
            {
                byte b = slice[i];
                if (b < 0x20)
                {
                    int repeatCount = Math.Min(b, writePos);
                    if (writePos + repeatCount > expanded.Length)
                        return false;
                    for (int j = 0; j < repeatCount; j++)
                        expanded[writePos++] = expanded[j];
                }
                else
                {
                    if (writePos >= expanded.Length)
                        return false;
                    expanded[writePos++] = b;
                }
            }

            var status = Utf8.ToUtf16(expanded.Slice(0, writePos), charBuf, out int bytesRead, out int charsWritten, replaceInvalidSequences: false, isFinalBlock: true);
            if (status != OperationStatus.Done || bytesRead != writePos || charsWritten < 2 || charsWritten > 16)
                return false;

            decoded = DecodeGameString(slice, 0, slice.Length);
            if (decoded.Length != charsWritten)
                return false;
        }

        if (!IsValidSocialCandidateName(decoded, knownLegionName))
            return false;

        candidateName = decoded;
        return true;
    }

    internal static bool IsValidSocialCandidateName(string name, string knownLegionName)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 2 || name.Length > 16)
            return false;

        if (!char.IsLetter(name[0]))
            return false;

        foreach (char c in name)
        {
            if (!char.IsLetterOrDigit(c))
                return false;
        }

        if (!string.IsNullOrEmpty(knownLegionName) &&
            string.Equals(name, knownLegionName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var forbidden in ForbiddenSocialNameTokens)
        {
            if (name.Contains(forbidden, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }
}
