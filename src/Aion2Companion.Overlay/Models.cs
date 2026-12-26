using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aion2Companion.Overlay;

public sealed class UserSettingsDto
{
    public string Language { get; set; } = "de";
    public string Theme { get; set; } = "abyss-violet";
    public string AccentColor { get; set; } = "#8b5cf6";
    public double FontScale { get; set; } = 1.0;
    public string Density { get; set; } = "comfortable";
    public double GlassOpacity { get; set; } = 0.82;
    public string ActivePreset { get; set; } = "all-in-one";
    public string DefaultRegion { get; set; } = "eu";
    public string DefaultServer { get; set; } = "Ariel";
    public string GameClientPath { get; set; } = "";
    public OverlaySettingsDto Overlay { get; set; } = new();
    public Dictionary<string, string> ClassColors { get; set; } = CreateDefaultClassColors();
    public bool SoundAlertsEnabled { get; set; } = true;
    public bool VoiceAlertsEnabled { get; set; } = true;
    public double VoiceVolume { get; set; } = 0.85;
    public int AlertLeadMinutes { get; set; } = 5;
    public bool AutoStartNpcap { get; set; } = true;
    public int CombatIdleResetSeconds { get; set; } = 12;
    public string OverlayEditHotkey { get; set; } = "Ctrl+Shift+L";
    public string OverlayToggleHotkey { get; set; } = "Ctrl+Shift+O";
    public string CombatResetHotkey { get; set; } = "Ctrl+Shift+R";
    public string QuickSearchHotkey { get; set; } = "Ctrl+K";
    public string NavBackHotkey { get; set; } = "Alt+Left";
    public string PreferredVoice { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    public static Dictionary<string, string> CreateDefaultClassColors() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Templar"] = "#38bdf8",
        ["Gladiator"] = "#60a5fa",
        ["Assassin"] = "#f43f5e",
        ["Ranger"] = "#4ade80",
        ["Sorcerer"] = "#c084fc",
        ["Spiritmaster"] = "#2dd4bf",
        ["Elementalist"] = "#2dd4bf",
        ["Cleric"] = "#facc15",
        ["Chanter"] = "#f472b6",
        ["Brawler"] = "#fb923c"
    };
}

public sealed class OverlayWidgetStateDto
{
    public string Id { get; set; } = "";
    public string Category { get; set; } = "Combat";
    public string Label { get; set; } = "";
    public bool Enabled { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; } = 320;
    public int H { get; set; } = 160;
    public int BaseW { get; set; } = 320;
    public int BaseH { get; set; } = 160;
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 1.0;
    public bool ShowHeader { get; set; } = true;
    public bool ShowBackground { get; set; } = true;
    public bool CompactMode { get; set; }
    public double FontScale { get; set; } = 1.0;
    public int MaxItems { get; set; } = 6;
    public Dictionary<string, string> Options { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    public bool GetOptionBool(string key, bool fallback)
    {
        if (Options is not null && Options.TryGetValue(key, out var raw) && bool.TryParse(raw, out var parsed))
        {
            return parsed;
        }

        return fallback;
    }

    public int GetOptionInt(string key, int fallback)
    {
        if (Options is not null && Options.TryGetValue(key, out var raw) && int.TryParse(raw, out var parsed))
        {
            return parsed;
        }

        return fallback;
    }

    public string GetOptionString(string key, string fallback)
    {
        if (Options is not null && Options.TryGetValue(key, out var raw) && !string.IsNullOrWhiteSpace(raw))
        {
            return raw.Trim();
        }

        return fallback;
    }
}

public sealed class OverlaySettingsDto
{
    public bool Enabled { get; set; } = true;
    public bool OnlyShowInGame { get; set; } = true;
    // Play Mode (Locked / Click-Through) is default so 100% of clicks pass straight to Aion 2!
    public bool ClickThrough { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;
    public int PosX { get; set; } = 24;
    public int PosY { get; set; } = 120;
    public int Width { get; set; } = 360;
    public double Opacity { get; set; } = 0.88;
    public double Scale { get; set; } = 1.0;
    public int MaxRows { get; set; } = 6;
    public bool ShowDpsModule { get; set; } = true;
    public bool ShowTimerModule { get; set; } = true;
    public bool ShowHpsColumn { get; set; } = true;
    public bool ShowCritColumn { get; set; } = true;
    public bool ShowTotalColumn { get; set; } = true;
    public bool ShowClassBadge { get; set; } = true;
    public string BarStyle { get; set; } = "gradient";
    public string BackgroundHex { get; set; } = "#0b0f1a";
    public string AutoHideMode { get; set; } = "minimized"; // off | minimized | fade | hide
    public double MenuFadeOpacity { get; set; } = 0.14;
    public bool ShowFavoriteTimersOnly { get; set; } = true;
    public bool ShowSkillIcons { get; set; } = true;
    public string ActiveLayoutId { get; set; } = "default-raid";

    // v7.14 Live Boss / Event Spawn Pop-up Alerts
    public bool TimerPopupEnabled { get; set; } = true;
    public int TimerPopupLeadSeconds { get; set; } = 180;
    public int TimerPopupStayAfterSpawnSeconds { get; set; } = 45;
    public bool TimerPopupFieldBosses { get; set; } = true;
    public bool TimerPopupWorldBosses { get; set; } = true;
    public bool TimerPopupEvents { get; set; } = true;

    public int UpdateRateMs { get; set; } = 150;
    public bool SnapToGrid { get; set; } = true;
    public bool ShowGameButton { get; set; } = true;
    public string StylePreset { get; set; } = "Default";
    public int MonitorIndex { get; set; } = 1;
    public string HotkeyControls { get; set; } = "Alt+E";
    public Dictionary<string, OverlayWidgetStateDto> Widgets { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class OverlayWidgetLayoutFromServerDto
{
    public string StylePreset { get; set; } = "Default";
    public double UiScale { get; set; } = 1.0;
    public double Opacity { get; set; } = 0.88;
    public int UpdateRateMs { get; set; } = 150;
    public bool SnapToGrid { get; set; } = true;
    public bool ShowGameButton { get; set; } = true;
    public string GameButtonHotkey { get; set; } = "Alt+E";
    public int ActiveMonitor { get; set; } = 1;
    public List<OverlayWidgetInstanceFromServerDto> Widgets { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class OverlayWidgetInstanceFromServerDto
{
    public string Id { get; set; } = "";
    public bool Enabled { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public int BaseW { get; set; }
    public int BaseH { get; set; }
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 1.0;
    public bool? ShowHeader { get; set; }
    public bool? ShowBackground { get; set; }
    public bool? CompactMode { get; set; }
    public double FontScale { get; set; } = 1.0;
    public int MaxItems { get; set; } = 6;
    public Dictionary<string, string>? Options { get; set; }
    public Dictionary<string, string>? CustomOptions { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class OverlayWidgetCatalogEnvelopeDto
{
    public OverlayWidgetLayoutFromServerDto? Layout { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class OverlayLayoutPresetDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Author { get; set; } = "AetherLog";
    public string Description { get; set; } = "";
    public string AccentColor { get; set; } = "#6366f1";
    public OverlaySettingsDto Overlay { get; set; } = new();
    public string ShareCode { get; set; } = "";

    public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Id : Name;
}

public sealed class SkillBreakdownDto
{
    public int SkillCode { get; set; }
    public string SkillName { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public long TotalDamage { get; set; }
    public int Hits { get; set; }
    public int Crits { get; set; }
    public long MaxHit { get; set; }
    public double SharePercent { get; set; }
}

public sealed class CombatLogEventDto
{
    public string Timestamp { get; set; } = "";
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public int SkillCode { get; set; }
    public string Skill { get; set; } = "";
    public string SkillIconUrl { get; set; } = "";
    public long Amount { get; set; }
    public string Type { get; set; } = "damage";
    public bool IsCrit { get; set; }
    public bool IsDouble { get; set; }
    public bool IsMulti { get; set; }
}

public sealed class CombatSnapshotDto
{
    public string Mode { get; set; } = "idle";
    public bool Active { get; set; }
    public string EncounterName { get; set; } = "Bereit";
    public string ActiveDevice { get; set; } = "";
    public int LockedPort { get; set; }
    public bool StreamSynchronized { get; set; }
    public bool InCombat { get; set; }
    public double DurationSeconds { get; set; }
    public long PartyTotalDamage { get; set; }
    public double PartyDps { get; set; }
    public double BossHpPercent { get; set; } = 100.0;
    public long BossCurrentHp { get; set; }
    public long BossMaxHp { get; set; }
    public long PacketsCaptured { get; set; }
    public long CombatPacketsMatched { get; set; }
    public string DetectedSelfName { get; set; } = "";
    public string DetectedSelfServer { get; set; } = "";
    public string DetectedSelfClass { get; set; } = "";
    public int DetectedSelfCombatPower { get; set; }
    public bool GameProcessDetected { get; set; }
    public bool BossKilledHold { get; set; }
    public string BossKilledAtUtc { get; set; } = "";
    public List<CombatantDto> Combatants { get; set; } = [];
    public List<CombatLogEventDto> RecentEvents { get; set; } = [];
    public string? StatusMessage { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class OverlayEncounterHistoryDto
{
    public string Id { get; set; } = "";
    public string TimestampUtc { get; set; } = "";
    public string EncounterName { get; set; } = "";
    public string BossName { get; set; } = "";
    public string InstanceName { get; set; } = "";
    public string Mode { get; set; } = "";
    public double DurationSeconds { get; set; }
    public long PartyTotalDamage { get; set; }
    public double PartyDps { get; set; }
    public string TopPlayerName { get; set; } = "";
    public string TopPlayerClass { get; set; } = "";
    public double TopPlayerDps { get; set; }
    public List<CombatantDto> Combatants { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class CombatantDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string ClassIconUrl { get; set; } = "";
    public string Role { get; set; } = "DPS";
    public bool IsSelf { get; set; }
    public long TotalDamage { get; set; }
    public long TotalHealing { get; set; }
    public double Dps { get; set; }
    public double Hps { get; set; }
    public double DamageSharePercent { get; set; }
    public double CritPercent { get; set; }
    public double MultihitPercent { get; set; }
    public double BackAttackPercent { get; set; }
    public double FrontAttackPercent { get; set; }
    public long FrontAttackDamage { get; set; }
    public long MaxHit { get; set; }
    public int Hits { get; set; }
    public int Crits { get; set; }
    public List<SkillBreakdownDto> TopSkills { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

// ==================== LIVE TELEMETRY (ALL 35 WIDGETS) ====================

public sealed class TelemetryDamageNumberDto
{
    public int SkillCode { get; set; }
    public string Skill { get; set; } = "";
    public string SkillName { get; set; } = "";
    public string SkillIconUrl { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public long Amount { get; set; }
    public bool IsCrit { get; set; }
    public bool IsDouble { get; set; }
    public bool IsMulti { get; set; }
    public long TimestampMs { get; set; }

    public string DisplaySkill => !string.IsNullOrWhiteSpace(Skill) ? Skill : SkillName;
    public string EffectiveIconUrl => !string.IsNullOrWhiteSpace(SkillIconUrl) ? SkillIconUrl : IconUrl;
}

public sealed class TelemetryActionCooldownDto
{
    public int SkillCode { get; set; }
    public string SkillName { get; set; } = "";
    public string Skill { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public double RemainingSeconds { get; set; }
    public double CooldownSeconds { get; set; }
    public double CooldownTotalSeconds { get; set; }
    public bool IsReady { get; set; }
    public string Hotkey { get; set; } = "";

    public string DisplayName => !string.IsNullOrWhiteSpace(SkillName) ? SkillName : Skill;
    public double EffectiveTotalSeconds =>
        CooldownTotalSeconds > 0 ? CooldownTotalSeconds
        : CooldownSeconds > 0 ? CooldownSeconds
        : Math.Max(RemainingSeconds, 1.0);
}

public sealed class TelemetryBuffItemDto
{
    public ulong TargetId { get; set; }
    public string TargetName { get; set; } = "";
    public bool IsSelf { get; set; }
    public bool IsSelfTarget { get; set; }
    public int SkillCode { get; set; }
    public string Name { get; set; } = "";
    public string SkillName { get; set; } = "";
    public string Category { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public string SkillIconUrl { get; set; } = "";
    public int Stacks { get; set; } = 1;
    public int MaxStacks { get; set; } = 5;
    public double RemainingSeconds { get; set; }
    public double DurationSeconds { get; set; }
    public double TotalSeconds { get; set; }
    public int DurationMs { get; set; }
    public bool IsDebuff { get; set; }
    public bool Dispellable { get; set; }
    public bool IsLossOfControl { get; set; }
    public string MemberName { get; set; } = "";
    public string Source { get; set; } = "";
    public string Type { get; set; } = "";
    public string AppliedUtc { get; set; } = "";
    public string ExpiresUtc { get; set; } = "";

    public bool IsSelfAny => IsSelf || IsSelfTarget;
    public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name : SkillName;
    public string EffectiveIconUrl => !string.IsNullOrWhiteSpace(IconUrl) ? IconUrl : SkillIconUrl;
    public double EffectiveDuration =>
        DurationSeconds > 0 ? DurationSeconds
        : TotalSeconds > 0 ? TotalSeconds
        : DurationMs > 0 ? DurationMs / 1000.0
        : Math.Max(RemainingSeconds, 3.0);

    public string EffectiveCcCategory
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Category))
            {
                return Category.Trim().ToUpperInvariant();
            }

            if (!string.IsNullOrWhiteSpace(Type))
            {
                return Type.Trim().ToUpperInvariant();
            }

            string lower = DisplayName.ToLowerInvariant();
            if (lower.Contains("stun") || lower.Contains("betäub") || lower.Contains("shock") || lower.Contains("daze")) return "STUN";
            if (lower.Contains("fear") || lower.Contains("furcht") || lower.Contains("shriek") || lower.Contains("terror")) return "FEAR";
            if (lower.Contains("silence") || lower.Contains("stille") || lower.Contains("mute")) return "SILENCE";
            if (lower.Contains("root") || lower.Contains("bind") || lower.Contains("snare") || lower.Contains("fessel") || lower.Contains("immobil")) return "ROOT";
            if (lower.Contains("knock") || lower.Contains("stumble") || lower.Contains("trip") || lower.Contains("aether's hold") || lower.Contains("aerial")) return "KNOCKDOWN";
            if (lower.Contains("sleep") || lower.Contains("schlaf") || lower.Contains("slumber") || lower.Contains("tranquil")) return "SLEEP";
            if (lower.Contains("paraly") || lower.Contains("petrif") || lower.Contains("freeze") || lower.Contains("frozen")) return "PARALYZE";
            if (lower.Contains("blind") || lower.Contains("blend")) return "BLIND";
            return "CC";
        }
    }
}

public sealed class TelemetryDamageTakenItemDto
{
    public int SkillCode { get; set; }
    public string Timestamp { get; set; } = "";
    public string Source { get; set; } = "";
    public string SourceName { get; set; } = "";
    public string Skill { get; set; } = "";
    public string SkillName { get; set; } = "";
    public string SkillIconUrl { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public long Amount { get; set; }
    public bool IsCrit { get; set; }

    public string DisplaySkill => !string.IsNullOrWhiteSpace(Skill) ? Skill : SkillName;
    public string DisplaySource => !string.IsNullOrWhiteSpace(SourceName) ? SourceName : Source;
    public string EffectiveIconUrl => !string.IsNullOrWhiteSpace(SkillIconUrl) ? SkillIconUrl : IconUrl;
}

public sealed class TelemetrySkillPopupDto
{
    public string Id { get; set; } = "";
    public int SkillCode { get; set; }
    public string Skill { get; set; } = "";
    public string SkillName { get; set; } = "";
    public string Tag { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public long Amount { get; set; }
    public bool IsCrit { get; set; }
    public bool IsTheostone { get; set; }
    public long TimestampMs { get; set; }

    public string DisplaySkill => !string.IsNullOrWhiteSpace(Skill) ? Skill : SkillName;
}

public sealed class TelemetryDummyDto
{
    public bool IsActive { get; set; }
    public string TargetName { get; set; } = "Training Dummy";
    public double Dps { get; set; }
    public long TotalDamage { get; set; }
    public double DurationSeconds { get; set; }
    public int Hits { get; set; }
    public double CritPercent { get; set; }
}

public sealed class TelemetryGaugeDto
{
    public ulong EntityId { get; set; }
    public string Name { get; set; } = "";
    public long Current { get; set; }
    public long Max { get; set; }
    public long CurrentHp { get; set; }
    public long MaxHp { get; set; }
    public long Shield { get; set; }
    public double Percent { get; set; }
    public bool IsBoss { get; set; }
    public bool IsActive { get; set; }

    public long EffectiveCurrent => Current > 0 ? Current : CurrentHp;
    public long EffectiveMax => Max > 0 ? Max : MaxHp;
}

public sealed class TelemetryTargetPlayerDto
{
    public ulong EntityId { get; set; }
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string ClassIconUrl { get; set; } = "";
    public int CombatPower { get; set; }
    public int GearScore { get; set; }
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public bool IsHostile { get; set; }
}

public sealed class TelemetryPartyMemberDto
{
    public ulong EntityId { get; set; }
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string ClassIconUrl { get; set; } = "";
    public string Role { get; set; } = "DPS";
    public long HpCurrent { get; set; }
    public long HpMax { get; set; }
    public double HpPercent { get; set; } = 100.0;
    public int CombatPower { get; set; }
    public int GearScore { get; set; }
    public double Dps { get; set; }
    public bool IsLeader { get; set; }
    public bool IsSelf { get; set; }
    public bool IsReady { get; set; } = true;
    public bool InCombat { get; set; }
    public bool IsDead { get; set; }
    public int ActiveDebuffCount { get; set; }
    public string LastSeenUtc { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class TelemetryLootPopupDto
{
    public string ItemName { get; set; } = "";
    public string Name { get; set; } = "";
    public string Rarity { get; set; } = "Unique";
    public string IconUrl { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public long EstimatedKinah { get; set; }
    public string Source { get; set; } = "";
    public string TimestampUtc { get; set; } = "";

    public string DisplayName => !string.IsNullOrWhiteSpace(ItemName) ? ItemName : Name;
}

public sealed class TelemetryHiddenCubeDto
{
    public bool Active { get; set; }
    public string Zone { get; set; } = "";
    public string Message { get; set; } = "";
    public string Hint { get; set; } = "";
    public int DistanceMeters { get; set; }
    public int KeysRemaining { get; set; }

    public string DisplayMessage => !string.IsNullOrWhiteSpace(Message) ? Message : Hint;
}

public sealed class TelemetryPvpSummaryDto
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

public sealed class LiveTelemetryDto
{
    public bool InCombat { get; set; }
    public string Mode { get; set; } = "idle";
    public string EncounterName { get; set; } = "";
    public string SelfName { get; set; } = "";
    public string SelfClassName { get; set; } = "";
    public string SelfClassIconUrl { get; set; } = "";
    public double DurationSeconds { get; set; }
    public ulong ActiveTargetId { get; set; }
    public List<TelemetryDamageNumberDto> RecentDamageNumbers { get; set; } = [];
    public List<TelemetryActionCooldownDto> ActionBarCooldowns { get; set; } = [];
    public List<TelemetryBuffItemDto> ClassStacks { get; set; } = [];
    public long DamageTakenTotal { get; set; }
    public double DamageTakenDps { get; set; }
    public List<TelemetryDamageTakenItemDto> DeathRecap { get; set; } = [];
    public List<TelemetryDamageTakenItemDto> DamageTakenRecap { get; set; } = [];
    public List<TelemetryBuffItemDto> LossOfControl { get; set; } = [];
    public List<TelemetryBuffItemDto> LossOfControlEffects { get; set; } = [];
    public List<TelemetrySkillPopupDto> SkillPopups { get; set; } = [];
    public TelemetryDummyDto? TrainingDummy { get; set; }
    public string PvpStatus { get; set; } = "";
    public TelemetryPvpSummaryDto? PvpSummary { get; set; }
    public string AbyssOpponentServer { get; set; } = "";

    public TelemetryGaugeDto? BossHealth { get; set; }
    public TelemetryGaugeDto? PlayerHealth { get; set; }
    public TelemetryGaugeDto? PlayerStamina { get; set; }
    public TelemetryGaugeDto? TargetHealth { get; set; }
    public TelemetryTargetPlayerDto? TargetPlayer { get; set; }
    public List<TelemetryBuffItemDto> ActiveBuffs { get; set; } = [];
    public List<TelemetryBuffItemDto> ActiveDebuffs { get; set; } = [];
    public List<TelemetryBuffItemDto> Buffs { get; set; } = [];
    public List<TelemetryBuffItemDto> Debuffs { get; set; } = [];
    public List<TelemetryBuffItemDto> TargetBuffs { get; set; } = [];
    public List<TelemetryBuffItemDto> TargetDebuffs { get; set; } = [];
    public List<TelemetryPartyMemberDto> PartyFrames { get; set; } = [];
    public List<TelemetryPartyMemberDto> PartyMembers { get; set; } = [];
    public List<TelemetryBuffItemDto> PartyDebuffs { get; set; } = [];

    public List<TelemetryLootPopupDto> RecentLootPopups { get; set; } = [];
    public double FlightTimeSeconds { get; set; }
    public double FlightTimeMaxSeconds { get; set; } = 120;
    public double FlightPowerCurrent { get; set; }
    public double FlightPowerMax { get; set; }
    public int? LiveGamePingMs { get; set; }
    public TelemetryHiddenCubeDto? HiddenCubeAlert { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

// ==================== PVP / CHECKLISTS / PING / CHARACTER ====================

public sealed class AbyssLootOverlayDto
{
    public string Id { get; set; } = "";
    public string ItemName { get; set; } = "";
    public string Rarity { get; set; } = "Unique";
    public string IconUrl { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public long EstimatedKinah { get; set; }
    public string Source { get; set; } = "";
    public string TimestampUtc { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class AbyssArtifactOverlayDto
{
    public uint ArtifactId { get; set; }
    public string Name { get; set; } = "";
    public int Layer { get; set; } = 1;
    public byte OwnerCode { get; set; }
    public string OwnerFaction { get; set; } = "None";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class AbyssEnemyKillOverlayDto
{
    public string TargetName { get; set; } = "";
    public string TargetClass { get; set; } = "";
    public string Server { get; set; } = "";
    public long ApGained { get; set; }
    public string TimestampUtc { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class AbyssMobKillOverlayDto
{
    public string MobName { get; set; } = "";
    public int KillCount { get; set; }
    public bool IsBoss { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class ActiveAbyssSessionOverlayDto
{
    public string Id { get; set; } = "";
    public string Zone { get; set; } = "";
    public string StartedUtc { get; set; } = "";
    public string StartedAtUtc { get; set; } = "";
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public int MobKillsCount { get; set; }
    public List<AbyssMobKillOverlayDto> MobKills { get; set; } = [];
    public List<AbyssEnemyKillOverlayDto> EnemyKills { get; set; } = [];
    public long AbyssPointsGained { get; set; }
    public long ApGained { get; set; }
    public string OpponentServer { get; set; } = "";
    public string DetectedOpponentServer { get; set; } = "";
    public List<AbyssLootOverlayDto> LootItems { get; set; } = [];

    public long EffectiveApGained => AbyssPointsGained > 0 ? AbyssPointsGained : ApGained;
    public int EffectiveMobKills => MobKillsCount > 0 ? MobKillsCount : MobKills.Sum(m => m.KillCount);
    public string EffectiveOpponentServer
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(OpponentServer)) return OpponentServer;
            if (!string.IsNullOrWhiteSpace(DetectedOpponentServer)) return DetectedOpponentServer;
            var latestKillServer = EnemyKills
                .Select(k => k.Server)
                .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
            return latestKillServer ?? "";
        }
    }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class ActiveArenaMatchOverlayDto
{
    public string OpponentName { get; set; } = "";
    public string OpponentClass { get; set; } = "";
    public string OpponentClassIconUrl { get; set; } = "";
    public string Mode { get; set; } = "1v1";
    public long DamageDealt { get; set; }
    public long DamageTaken { get; set; }
    public string StartedAtUtc { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class ArenaMatchRecordOverlayDto
{
    public string Result { get; set; } = "";
    public string OpponentName { get; set; } = "";
    public string OpponentClass { get; set; } = "";
    public string Mode { get; set; } = "1v1";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class PvpDiagnosticsOverlayDto
{
    public bool NpcapActive { get; set; }
    public bool StreamSynced { get; set; }
    public int PlayersSpottedCount { get; set; }
    public long PvpHitsDetected { get; set; }
    public int AbyssMobsSeen { get; set; }
    public int HostilePlayersSeen { get; set; }
    public string LastAutoDetectReason { get; set; } = "";
    public string OpponentServer { get; set; } = "";
    public string DetectedOpponentServerName { get; set; } = "";
    public ActiveArenaMatchOverlayDto? ActiveArenaMatch { get; set; }

    public string EffectiveOpponentServer =>
        !string.IsNullOrWhiteSpace(DetectedOpponentServerName) ? DetectedOpponentServerName : OpponentServer;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class PvpAutoDetectOverlayDto
{
    public bool InAbyss { get; set; }
    public string CurrentZone { get; set; } = "";
    public string OpponentServer { get; set; } = "";
    public string DetectedOpponentServerName { get; set; } = "";
    public string LastSignalReason { get; set; } = "";

    public string EffectiveOpponentServer =>
        !string.IsNullOrWhiteSpace(DetectedOpponentServerName) ? DetectedOpponentServerName : OpponentServer;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class PvpOverlayStateDto
{
    public ActiveAbyssSessionOverlayDto? ActiveAbyssSession { get; set; }
    public ActiveArenaMatchOverlayDto? ActiveArenaMatch { get; set; }
    public List<ArenaMatchRecordOverlayDto> ArenaMatches { get; set; } = [];
    public List<AbyssLootOverlayDto> LootItems { get; set; } = [];
    public List<AbyssLootOverlayDto> AbyssLoot { get; set; } = [];
    public List<AbyssArtifactOverlayDto> Artifacts { get; set; } = [];
    public List<AbyssArtifactOverlayDto> AbyssArtifacts { get; set; } = [];
    public string DetectedOpponentServerName { get; set; } = "";
    public PvpAutoDetectOverlayDto? AutoDetect { get; set; }
    public PvpDiagnosticsOverlayDto? Diagnostics { get; set; }

    public List<AbyssLootOverlayDto> EffectiveLootItems =>
        LootItems.Count > 0 ? LootItems : AbyssLoot;

    public List<AbyssArtifactOverlayDto> EffectiveArtifacts =>
        Artifacts.Count > 0 ? Artifacts : AbyssArtifacts;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class ChecklistTaskOverlayDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Cadence { get; set; } = "daily";
    public string Category { get; set; } = "";
    public int MaxCount { get; set; } = 1;
    public string Notes { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class ChecklistOverlayStateDto
{
    public string ActiveCharacterId { get; set; } = "";
    public int DailyCompleted { get; set; }
    public int DailyTotal { get; set; }
    public int WeeklyCompleted { get; set; }
    public int WeeklyTotal { get; set; }
    public string NextDailyResetUtc { get; set; } = "";
    public string NextWeeklyResetUtc { get; set; } = "";
    public List<ChecklistTaskOverlayDto> Tasks { get; set; } = [];
    // Server sends "{charId}:{taskId}" -> int count; JsonElement accepts int or nested objects safely.
    public Dictionary<string, JsonElement> Progress { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    public int GetTaskProgress(string taskId)
    {
        if (Progress is null || string.IsNullOrWhiteSpace(taskId))
        {
            return 0;
        }

        string compositeKey = string.IsNullOrWhiteSpace(ActiveCharacterId)
            ? taskId
            : $"{ActiveCharacterId}:{taskId}";

        if (Progress.TryGetValue(compositeKey, out var el) || Progress.TryGetValue(taskId, out el))
        {
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int count))
            {
                return count;
            }

            if (el.ValueKind == JsonValueKind.True)
            {
                return 1;
            }
        }

        return 0;
    }
}

public sealed class LivePingSnapshotDto
{
    public string Region { get; set; } = "eu";
    public int PingMs { get; set; }
    public string TargetHost { get; set; } = "";
    public string MeasuredAtUtc { get; set; } = "";
    public string Status { get; set; } = "ok";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class CharacterSkillOverlayDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public int Level { get; set; }
    public int SkillLevel { get; set; }
    public string Category { get; set; } = "Active";
    public bool Equipped { get; set; }

    public int EffectiveLevel => Level > 0 ? Level : SkillLevel;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class CharacterMiniProfileDto
{
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string Server { get; set; } = "";
    public string Faction { get; set; } = "";
    public string Legion { get; set; } = "";
    public int Level { get; set; }
    public int CombatPower { get; set; }
    public int ItemLevel { get; set; }
    public string ProfileImageUrl { get; set; } = "";
    public List<CharacterSkillOverlayDto> Skills { get; set; } = [];
    public List<CharacterSkillOverlayDto> StigmaSkills { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class DetectedCharacterOverlayDto
{
    public bool Detected { get; set; }
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string Region { get; set; } = "eu";
    public int CombatPower { get; set; }
    public CharacterMiniProfileDto? Profile { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class TimerEventItemDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Event";
    public string Zone { get; set; } = "";
    public string ScheduleType { get; set; } = "hourly";
    public int MinuteOfHour { get; set; }
    public int IntervalHours { get; set; } = 2;
    public int AnchorHourUtc { get; set; }
    public List<int> DaysOfWeek { get; set; } = [];
    public int DurationMinutes { get; set; } = 20;
    public bool AlertEnabled { get; set; } = true;
    public bool Favorite { get; set; }
    public string Color { get; set; } = "#8b5cf6";
    public string Notes { get; set; } = "";
    public int MobCode { get; set; }
    public string? LastKilledUtc { get; set; }
    public string? NextSpawnUtc { get; set; }
    public string SpawnSource { get; set; } = "";
    public string ServerName { get; set; } = "";
}

public sealed record WidgetDefinition(
    string Id,
    string Category,
    string Label,
    bool DefaultEnabled,
    int DefaultX,
    int DefaultY,
    int DefaultW,
    int DefaultH,
    int MinW,
    int MaxW,
    int MinH,
    int MaxH);

public sealed record OverlayStyleTheme(
    string Name,
    string PanelBgHex,
    byte PanelBgAlpha,
    string BorderHex,
    string AccentHex,
    double CornerRadius,
    string BarStyle,
    bool NeonGlow);

public static class OverlayWidgetCatalog
{
    public const double LogicalCanvasWidth = 1920.0;
    public const double LogicalCanvasHeight = 1080.0;

    private static readonly HashSet<string> RemovedWidgetIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "black-market",
        "black-market-cards",
        "inventory",
        "wiki",
        "legion",
        "shop-advisor"
    };

    private static readonly HashSet<string> ValidClassPngSlugs = new(StringComparer.OrdinalIgnoreCase)
    {
        "assassin", "brawler", "chanter", "cleric", "elementalist",
        "gladiator", "ranger", "sorcerer", "spiritmaster", "templar",
        "11", "12", "13", "14", "15", "16", "17", "18", "19"
    };

    public static bool IsRemovedWidgetId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && RemovedWidgetIds.Contains(id.Trim());

    public static string NormalizeAutoHideMode(string? mode)
    {
        return (mode ?? "minimized").Trim().ToLowerInvariant() switch
        {
            "off" or "never" => "off",
            "fade" => "fade",
            "hide" => "hide",
            _ => "minimized"
        };
    }

    public static readonly IReadOnlyList<string> Categories =
    [
        "Combat",
        "Health and party",
        "World and travel",
        "Status"
    ];

    // ALL 35 Overlay Control Widgets (Black Market removed):
    // Combat (10), Health and party (11), World and travel (8), Status (6)
    // Coordinates are in logical 1920x1080 space matching OverlayLayoutService 1:1.
    public static readonly IReadOnlyList<WidgetDefinition> All =
    [
        // Combat (10)
        new("action-bars", "Combat", "Action Bars", false, 660, 890, 420, 74, 200, 760, 52, 180),
        new("class-stacks", "Combat", "Class Stacks", false, 845, 700, 230, 60, 140, 480, 46, 140),
        new("damage-meter", "Combat", "Damage Meter", true, 24, 120, 368, 260, 175, 740, 92, 560),
        new("damage-numbers", "Combat", "Damage Numbers", false, 1120, 378, 240, 146, 150, 520, 64, 360),
        new("damage-taken", "Combat", "Damage Taken", false, 24, 400, 320, 148, 170, 600, 76, 360),
        new("death-recap", "Combat", "Death Recap", false, 720, 378, 380, 172, 180, 640, 82, 380),
        new("loss-of-control", "Combat", "Loss of Control", false, 780, 306, 340, 60, 170, 560, 46, 140),
        new("pvp-hud", "Combat", "PvP", false, 24, 570, 320, 140, 175, 560, 86, 280),
        new("skill-popups", "Combat", "Skill Popups", false, 817, 622, 286, 68, 160, 520, 46, 160),
        new("training-dummy", "Combat", "Training Dummy", false, 410, 120, 264, 126, 160, 520, 76, 260),

        // Health and party (11)
        new("boss-health", "Health and party", "Boss Health", true, 680, 112, 480, 60, 180, 900, 44, 140),
        new("buffs", "Health and party", "Buffs", false, 680, 770, 268, 56, 140, 640, 44, 240),
        new("debuffs", "Health and party", "Debuffs", false, 960, 770, 260, 56, 140, 640, 44, 240),
        new("party-debuffs", "Health and party", "Party Debuffs", false, 400, 320, 264, 144, 165, 520, 70, 340),
        new("party-frames", "Health and party", "Party Frames", false, 400, 490, 260, 196, 165, 520, 74, 420),
        new("player-health", "Health and party", "Player Health", false, 680, 836, 268, 48, 140, 560, 40, 120),
        new("player-stamina", "Health and party", "Player Stamina", false, 960, 836, 260, 44, 140, 560, 38, 110),
        new("target-buffs", "Health and party", "Target Buffs", false, 1040, 180, 256, 50, 140, 600, 42, 220),
        new("target-debuffs", "Health and party", "Target Debuffs", false, 680, 180, 320, 50, 140, 600, 42, 220),
        new("target-health", "Health and party", "Target Health", false, 680, 240, 380, 52, 160, 760, 42, 130),
        new("target-player", "Health and party", "Target Player", false, 1120, 240, 280, 78, 175, 540, 64, 160),

        // World and travel (8) — Timers & Event Alerts are 100% independent of Damage Meter!
        new("event-alerts", "World and travel", "Event Alerts", true, 760, 36, 390, 66, 180, 720, 48, 150),
        new("flight-time", "World and travel", "Flight Time", false, 862, 562, 196, 48, 130, 420, 40, 110),
        new("hidden-cubes", "World and travel", "Hidden Cubes", false, 1540, 560, 320, 92, 170, 560, 60, 200),
        new("loot-popup", "World and travel", "Loot Popup", false, 1540, 680, 320, 100, 170, 560, 60, 200),
        new("loot-tracker", "World and travel", "Loot Tracker", false, 1540, 810, 320, 150, 170, 560, 74, 360),
        new("timers", "World and travel", "Timers", true, 1540, 120, 336, 206, 175, 600, 76, 460),
        new("tracker", "World and travel", "Tracker", false, 1540, 350, 320, 126, 170, 560, 70, 340),
        new("tracker-map", "World and travel", "Tracker Map", false, 1240, 740, 252, 204, 150, 480, 136, 420),

        // Status (6)
        new("checklist", "Status", "Checklist", false, 24, 824, 326, 170, 175, 560, 88, 380),
        new("clock", "Status", "Clock", false, 1580, 18, 152, 40, 104, 340, 34, 100),
        new("currencies", "Status", "Currencies", false, 1230, 18, 336, 40, 150, 600, 36, 120),
        new("party-check", "Status", "Party Check", false, 400, 720, 264, 142, 165, 520, 70, 340),
        new("ping", "Status", "Ping", true, 1744, 18, 152, 40, 96, 320, 34, 100),
        new("character-card", "Status", "Character Card", true, 24, 24, 412, 68, 185, 680, 58, 150)
    ];

    public static readonly IReadOnlyList<OverlayStyleTheme> StylePresets =
    [
        new("Default", "#0B0F1A", 0xE6, "#38BDF8", "#6366F1", 10, "gradient", false),
        new("Aion", "#0D111C", 0xEB, "#D9A84E", "#F59E0B", 8, "gradient", true),
        new("FLOAT", "#090C14", 0xB8, "#38BDF8", "#38BDF8", 14, "minimal", false),
        new("NEON", "#070912", 0xED, "#22D3EE", "#C084FC", 10, "gradient", true),
        new("CARBON", "#111318", 0xF2, "#475569", "#94A3B8", 5, "solid", false),
        new("Tide", "#08141E", 0xE6, "#14B8A6", "#2DD4BF", 12, "gradient", false),
        new("Iris", "#110B1F", 0xEA, "#A855F7", "#E879F9", 12, "gradient", true),
        new("GILDED", "#141008", 0xED, "#F59E0B", "#FBBF24", 7, "gradient", true)
    ];

    public static WidgetDefinition? GetDefinition(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        foreach (var def in All)
        {
            if (string.Equals(def.Id, id.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return def;
            }
        }

        return null;
    }

    public static OverlayStyleTheme GetTheme(string? presetName)
    {
        if (!string.IsNullOrWhiteSpace(presetName))
        {
            foreach (var preset in StylePresets)
            {
                if (string.Equals(preset.Name, presetName.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return preset;
                }
            }
        }

        return StylePresets[0];
    }

    /// <summary>
    /// Creates the default 35-widget map in logical 1920x1080 coordinates so native overlay
    /// and Desktop Overlay Editor stay 100% synchronized across any screen resolution or DPI.
    /// </summary>
    public static Dictionary<string, OverlayWidgetStateDto> CreateDefaultWidgetMap()
    {
        var map = new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in All)
        {
            map[def.Id] = new OverlayWidgetStateDto
            {
                Id = def.Id,
                Category = def.Category,
                Label = def.Label,
                Enabled = def.DefaultEnabled,
                X = def.DefaultX,
                Y = def.DefaultY,
                W = def.DefaultW,
                H = def.DefaultH,
                BaseW = def.DefaultW,
                BaseH = def.DefaultH,
                Scale = 1.0,
                Opacity = 1.0,
                ShowHeader = true,
                ShowBackground = true,
                CompactMode = false,
                FontScale = 1.0,
                MaxItems = 6
            };
        }

        return map;
    }

    public static string GetClassSlug(string? className)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return "";
        }

        string mapped = className.Trim().ToLowerInvariant() switch
        {
            "gladiator" or "glad" or "gladiateur" or "11" => "gladiator",
            "templar" or "temp" or "templer" or "templier" or "12" => "templar",
            "assassin" or "sin" or "assassine" or "13" => "assassin",
            "ranger" or "jäger" or "jager" or "rôdeur" or "rodeur" or "14" => "ranger",
            "sorcerer" or "sorc" or "zauberer" or "sorcier" or "15" => "sorcerer",
            "spiritmaster" or "sm" or "beschwörer" or "beschworer" or "spiritualiste" or "16" => "spiritmaster",
            "elementalist" or "elem" => "elementalist",
            "cleric" or "kleriker" or "clerc" or "17" => "cleric",
            "chanter" or "kantor" or "aède" or "aede" or "18" => "chanter",
            "brawler" or "raufbold" or "fighter" or "19" => "brawler",
            var s => s.Replace(" ", "")
        };

        return ValidClassPngSlugs.Contains(mapped) ? mapped : "";
    }

    public static string AbbreviateCode(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var letters = new string(value.Trim().Where(char.IsLetterOrDigit).ToArray());
        if (letters.Length == 0)
        {
            return fallback;
        }

        return letters.Length <= 3
            ? letters.ToUpperInvariant()
            : letters[..3].ToUpperInvariant();
    }
}

public enum TimerPopupKind
{
    FieldBoss,
    WorldBoss,
    Event
}

public sealed class TimerPopupPayload
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "FieldBoss";
    public string Zone { get; set; } = "";
    public string ServerName { get; set; } = "";
    public string? SpawnsAtUtc { get; set; }
    public double RemainingSeconds { get; set; }
    public int StayAfterSpawnSeconds { get; set; } = 45;
    public bool IsFieldBoss { get; set; }
    public bool IsWorldBoss { get; set; }
    public bool IsEvent { get; set; }
    public bool IsTest { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    public string DisplayTitle => !string.IsNullOrWhiteSpace(Title) ? Title : Name;
}

public sealed record TimerSpawnWindow(
    TimerEventItemDto Timer,
    DateTime SpawnUtc,
    double SecondsUntilSpawn,
    string CycleKey);

public sealed record TimerOccurrence(
    TimerEventItemDto Timer,
    bool IsActive,
    TimeSpan Remaining,
    DateTime TargetUtc);

public static class TimerScheduleCalculator
{
    public static TimerPopupKind ClassifyPopupKind(
        string? category,
        bool isFieldBoss = false,
        bool isWorldBoss = false,
        bool isEvent = false)
    {
        if (isFieldBoss)
        {
            return TimerPopupKind.FieldBoss;
        }

        if (isWorldBoss)
        {
            return TimerPopupKind.WorldBoss;
        }

        if (isEvent)
        {
            return TimerPopupKind.Event;
        }

        string norm = (category ?? "").Trim().ToLowerInvariant();
        if (norm.Contains("field") || norm.Contains("feld"))
        {
            return TimerPopupKind.FieldBoss;
        }

        if (norm.Contains("world") || norm.Contains("welt") || norm.Contains("abyss") || norm == "boss")
        {
            return TimerPopupKind.WorldBoss;
        }

        return TimerPopupKind.Event;
    }

    public static TimerSpawnWindow? ComputeSpawnWindow(
        TimerEventItemDto timer,
        DateTime nowUtc,
        int leadSeconds,
        int stayAfterSpawnSeconds)
    {
        int safeLead = Math.Clamp(leadSeconds, 15, 3600);
        int safeStay = Math.Clamp(stayAfterSpawnSeconds, 10, 300);

        if (!string.IsNullOrWhiteSpace(timer.NextSpawnUtc)
            && DateTime.TryParse(
                timer.NextSpawnUtc,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                out var liveSpawnUtc))
        {
            double liveSecs = (liveSpawnUtc - nowUtc).TotalSeconds;
            if (liveSecs <= safeLead && liveSecs > -safeStay)
            {
                string liveKey = $"{timer.Id}@{liveSpawnUtc:yyyyMMddHHmmss}";
                return new TimerSpawnWindow(timer, liveSpawnUtc, liveSecs, liveKey);
            }
        }

        var minute = Math.Clamp(timer.MinuteOfHour, 0, 59);
        var anchorHour = ((timer.AnchorHourUtc % 24) + 24) % 24;
        var scheduleType = (timer.ScheduleType ?? "hourly").Trim().ToLowerInvariant();
        var candidates = new List<DateTime>();

        switch (scheduleType)
        {
            case "hourly":
            {
                var baseHour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
                for (int offset = -1; offset <= 2; offset++)
                {
                    candidates.Add(baseHour.AddHours(offset).AddMinutes(minute));
                }
                break;
            }
            case "interval_hours":
            {
                int interval = Math.Clamp(timer.IntervalHours, 1, 24);
                if (!string.IsNullOrWhiteSpace(timer.LastKilledUtc)
                    && DateTime.TryParse(
                        timer.LastKilledUtc,
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                        out var killedUtc))
                {
                    var nextRespawn = killedUtc.AddHours(interval);
                    double respawnSecs = (nextRespawn - nowUtc).TotalSeconds;
                    if (respawnSecs <= safeLead && respawnSecs > -safeStay)
                    {
                        string respawnKey = $"{timer.Id}@{nextRespawn:yyyyMMddHHmmss}";
                        return new TimerSpawnWindow(timer, nextRespawn, respawnSecs, respawnKey);
                    }
                }

                var anchorToday = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, 0, 0, 0, DateTimeKind.Utc)
                    .AddHours(anchorHour)
                    .AddMinutes(minute);
                var start = anchorToday.AddHours(-interval * ((24 / interval) + 1));
                var end = anchorToday.AddHours(36);
                for (var dt = start; dt <= end; dt = dt.AddHours(interval))
                {
                    candidates.Add(dt);
                }
                break;
            }
            case "daily_utc":
            {
                var today = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, anchorHour, minute, 0, DateTimeKind.Utc);
                candidates.Add(today.AddDays(-1));
                candidates.Add(today);
                candidates.Add(today.AddDays(1));
                break;
            }
            case "weekly_utc":
            {
                var days = timer.DaysOfWeek is { Count: > 0 } ? timer.DaysOfWeek : [0];
                var baseDay = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, anchorHour, minute, 0, DateTimeKind.Utc);
                for (int d = -1; d <= 8; d++)
                {
                    var dt = baseDay.AddDays(d);
                    if (days.Contains((int)dt.DayOfWeek))
                    {
                        candidates.Add(dt);
                    }
                }
                break;
            }
            default:
            {
                var baseHour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
                candidates.Add(baseHour.AddHours(-1).AddMinutes(minute));
                candidates.Add(baseHour.AddMinutes(minute));
                candidates.Add(baseHour.AddHours(1).AddMinutes(minute));
                break;
            }
        }

        DateTime? bestStart = null;
        double bestSecs = double.MaxValue;
        foreach (var start in candidates)
        {
            double secs = (start - nowUtc).TotalSeconds;
            if (secs <= safeLead && secs > -safeStay)
            {
                if (bestStart is null || Math.Abs(secs) < Math.Abs(bestSecs))
                {
                    bestStart = start;
                    bestSecs = secs;
                }
            }
        }

        if (bestStart is null)
        {
            return null;
        }

        string cycleKey = $"{timer.Id}@{bestStart.Value:yyyyMMddHHmmss}";
        return new TimerSpawnWindow(timer, bestStart.Value, bestSecs, cycleKey);
    }
    public static List<TimerOccurrence> GetUpcoming(
        IEnumerable<TimerEventItemDto> timers,
        DateTime nowUtc,
        int take = 4,
        bool favoritesOnly = false)
    {
        var allList = timers as IList<TimerEventItemDto> ?? timers.ToList();
        IEnumerable<TimerEventItemDto> source = allList;

        if (favoritesOnly)
        {
            var favs = allList.Where(t => t.Favorite).ToList();
            if (favs.Count > 0)
            {
                source = favs;
            }
        }

        var results = new List<TimerOccurrence>();
        foreach (var timer in source)
        {
            var occ = ComputeNext(timer, nowUtc);
            if (occ is not null)
            {
                results.Add(occ);
            }
        }

        return results
            .OrderByDescending(o => o.IsActive)
            .ThenBy(o => o.Remaining)
            .Take(take)
            .ToList();
    }

    public static TimerOccurrence? ComputeNext(TimerEventItemDto timer, DateTime nowUtc)
    {
        var duration = TimeSpan.FromMinutes(Math.Max(0, timer.DurationMinutes));

        // Prioritize live per-server spawn timestamp (NextSpawnUtc) when present & valid!
        if (!string.IsNullOrWhiteSpace(timer.NextSpawnUtc)
            && DateTime.TryParse(
                timer.NextSpawnUtc,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                out var liveSpawnUtc))
        {
            if (duration > TimeSpan.Zero && nowUtc >= liveSpawnUtc && nowUtc < liveSpawnUtc + duration)
            {
                return new TimerOccurrence(timer, true, (liveSpawnUtc + duration) - nowUtc, liveSpawnUtc + duration);
            }

            if (liveSpawnUtc > nowUtc)
            {
                return new TimerOccurrence(timer, false, liveSpawnUtc - nowUtc, liveSpawnUtc);
            }
        }

        var minute = Math.Clamp(timer.MinuteOfHour, 0, 59);
        var anchorHour = ((timer.AnchorHourUtc % 24) + 24) % 24;
        var scheduleType = (timer.ScheduleType ?? "hourly").Trim().ToLowerInvariant();

        var candidates = new List<DateTime>();

        switch (scheduleType)
        {
            case "hourly":
            {
                var baseHour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
                for (int offset = -2; offset <= 3; offset++)
                {
                    candidates.Add(baseHour.AddHours(offset).AddMinutes(minute));
                }
                break;
            }
            case "interval_hours":
            {
                int interval = Math.Clamp(timer.IntervalHours, 1, 24);
                if (!string.IsNullOrWhiteSpace(timer.LastKilledUtc)
                    && DateTime.TryParse(
                        timer.LastKilledUtc,
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                        out var killedUtc))
                {
                    var nextRespawn = killedUtc.AddHours(interval);
                    if (nextRespawn > nowUtc && (nextRespawn - nowUtc) <= TimeSpan.FromHours(interval))
                    {
                        return new TimerOccurrence(timer, false, nextRespawn - nowUtc, nextRespawn);
                    }
                }

                var anchorToday = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, 0, 0, 0, DateTimeKind.Utc)
                    .AddHours(anchorHour)
                    .AddMinutes(minute);
                var start = anchorToday.AddHours(-interval * ((24 / interval) + 2));
                var end = anchorToday.AddHours(48);
                for (var dt = start; dt <= end; dt = dt.AddHours(interval))
                {
                    candidates.Add(dt);
                }
                break;
            }
            case "daily_utc":
            {
                var today = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, anchorHour, minute, 0, DateTimeKind.Utc);
                candidates.Add(today.AddDays(-1));
                candidates.Add(today);
                candidates.Add(today.AddDays(1));
                break;
            }
            case "weekly_utc":
            {
                var days = timer.DaysOfWeek is { Count: > 0 } ? timer.DaysOfWeek : [0];
                var baseDay = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, anchorHour, minute, 0, DateTimeKind.Utc);
                for (int d = -1; d <= 8; d++)
                {
                    var dt = baseDay.AddDays(d);
                    if (days.Contains((int)dt.DayOfWeek))
                    {
                        candidates.Add(dt);
                    }
                }
                break;
            }
            default:
            {
                var baseHour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
                candidates.Add(baseHour.AddMinutes(minute));
                candidates.Add(baseHour.AddHours(1).AddMinutes(minute));
                break;
            }
        }

        foreach (var start in candidates)
        {
            if (duration > TimeSpan.Zero && nowUtc >= start && nowUtc < start + duration)
            {
                return new TimerOccurrence(timer, true, (start + duration) - nowUtc, start + duration);
            }
        }

        DateTime? next = null;
        foreach (var start in candidates)
        {
            if (start > nowUtc && (next is null || start < next.Value))
            {
                next = start;
            }
        }

        if (next is null)
        {
            return null;
        }

        return new TimerOccurrence(timer, false, next.Value - nowUtc, next.Value);
    }

    public static string FormatCountdown(TimeSpan ts)
    {
        if (ts < TimeSpan.Zero)
        {
            ts = TimeSpan.Zero;
        }

        if (ts.TotalDays >= 1)
        {
            return $"{(int)ts.TotalDays}d {ts.Hours:D2}h {ts.Minutes:D2}m";
        }

        if (ts.TotalHours >= 1)
        {
            return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
        }

        return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }
}
