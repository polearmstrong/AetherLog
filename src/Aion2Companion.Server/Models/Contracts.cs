using System.Text.Json.Serialization;

namespace Aion2Companion.Server.Models;

// ==================== SETTINGS & CUSTOMIZATION ====================

public class UserSettings
{
    public string Language { get; set; } = "de"; // "de" | "en"
    public string Theme { get; set; } = "abyss-violet"; // abyss-violet | elyos-gold | asmodian-crimson | aether-cyan | obsidian-minimal
    public string AccentColor { get; set; } = "#8b5cf6";
    public double FontScale { get; set; } = 1.0; // 0.85 - 1.25
    public string Density { get; set; } = "comfortable"; // comfortable | compact
    public double GlassOpacity { get; set; } = 0.82;
    public string ActivePreset { get; set; } = "all-in-one"; // all-in-one | raid-leader | dps-focus | farming
    public string DefaultRegion { get; set; } = "eu"; // eu | naev | naw | la | as | kr | tw
    public string DefaultServer { get; set; } = "Ariel";
    public string GameClientPath { get; set; } = "";
    public ArmoryEndpointsConfig ArmoryEndpoints { get; set; } = new();
    public List<DashboardWidgetConfig> DashboardWidgets { get; set; } = CreateDefaultWidgets();
    public OverlaySettings Overlay { get; set; } = new();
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
    public bool LegionAutoScan { get; set; } = false;
    public bool AutoScanLegionOnArmory { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoInstallUpdates { get; set; } = true;
    public bool OnboardingCompleted { get; set; } = false;
    public string KiskApiToken { get; set; } = "";
    public bool StartWithWindows { get; set; } = false;
    public string Atmosphere { get; set; } = "clean";

    public static List<DashboardWidgetConfig> CreateDefaultWidgets() => new()
    {
        new() { Id = "shop-tracker", Title = "Shop-, Odyle-Energie & Limit-Übersicht", Enabled = true, Order = 0, Span = 2 },
        new() { Id = "dps-live", Title = "Live DPS Meter", Enabled = true, Order = 1, Span = 2 },
        new() { Id = "timers-next", Title = "Nächste Events & Bosse", Enabled = true, Order = 2, Span = 1 },
        new() { Id = "armory-pinned", Title = "Gepinnte Charaktere", Enabled = true, Order = 3, Span = 1 },
        new() { Id = "checklists-quick", Title = "Daily & Weekly Checkliste", Enabled = true, Order = 4, Span = 1 },
        new() { Id = "server-status", Title = "Server-Status", Enabled = true, Order = 5, Span = 1 },
        new() { Id = "builds-quick", Title = "Aktive Builds & Notizen", Enabled = true, Order = 6, Span = 2 }
    };

    public static Dictionary<string, string> CreateDefaultClassColors() => new()
    {
        ["Templar"] = "#38bdf8",
        ["Gladiator"] = "#60a5fa",
        ["Assassin"] = "#f43f5e",
        ["Ranger"] = "#4ade80",
        ["Sorcerer"] = "#c084fc",
        ["Spiritmaster"] = "#2dd4bf",
        ["Cleric"] = "#facc15",
        ["Chanter"] = "#f472b6",
        ["Brawler"] = "#fb923c"
    };
}

public class ArmoryEndpointsConfig
{
    public string SearchBaseUrl { get; set; } = "https://api-search.plaync.com/aion2global/search/v2/character";
    public string InfoBaseUrl { get; set; } = "https://aion2.plaync.com/api/character/info";
    public string EquipmentBaseUrl { get; set; } = "https://aion2.plaync.com/api/character/equipment";
    public string CdnBaseUrl { get; set; } = "https://assets.playnccdn.com";
    public bool PreferLiveApi { get; set; } = true;
}

public class DashboardWidgetConfig
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public int Order { get; set; }
    public int Span { get; set; } = 1; // 1 or 2 columns
}

public class OverlaySettings
{
    public bool Enabled { get; set; } = true;
    public bool OnlyShowInGame { get; set; } = true;
    public bool ClickThrough { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;
    public int PosX { get; set; } = 32;
    public int PosY { get; set; } = 120;
    public int Width { get; set; } = 360;
    public double Opacity { get; set; } = 0.85;
    public double Scale { get; set; } = 1.0;
    public int MaxRows { get; set; } = 6;
    public bool ShowDpsModule { get; set; } = true;
    public bool ShowTimerModule { get; set; } = true;
    public bool ShowHpsColumn { get; set; } = true;
    public bool ShowCritColumn { get; set; } = true;
    public bool ShowTotalColumn { get; set; } = true;
    public bool ShowClassBadge { get; set; } = true;
    public string BarStyle { get; set; } = "gradient"; // gradient | solid | minimal
    public string BackgroundHex { get; set; } = "#0b0d17";
    public string AutoHideMode { get; set; } = "minimized"; // off | minimized | fade | hide
    public double MenuFadeOpacity { get; set; } = 0.14;
    public bool ShowFavoriteTimersOnly { get; set; } = true;
    public bool ShowShopAdvisorModule { get; set; } = false;
    public bool ShowSkillIcons { get; set; } = true;
    public string ActiveLayoutId { get; set; } = "default-raid";
    public int UpdateRateMs { get; set; } = 100;
    public bool SnapToGrid { get; set; } = true;
    public bool ShowGameButton { get; set; } = true;
    public string StylePreset { get; set; } = "Default";
    public int MonitorIndex { get; set; } = 1;
    public string HotkeyControls { get; set; } = "Alt+E";
    public bool TimerPopupEnabled { get; set; } = true;
    public int TimerPopupLeadSeconds { get; set; } = 180;
    public int TimerPopupStayAfterSpawnSeconds { get; set; } = 45;
    public bool TimerPopupFieldBosses { get; set; } = true;
    public bool TimerPopupWorldBosses { get; set; } = true;
    public bool TimerPopupEvents { get; set; } = true;
    public double TimerPopupX { get; set; } = -1; // -1 = default top-center auto position
    public double TimerPopupY { get; set; } = 24;
    public double TimerPopupScale { get; set; } = 1.0; // 0.65 - 1.85
    public Dictionary<string, OverlayWidgetStateDto> Widgets { get; set; } = new();
}

public class TimerPopupEventDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "field-boss"; // field-boss | world-boss | event
    public string Zone { get; set; } = "";
    public DateTime SpawnsAtUtc { get; set; } = DateTime.UtcNow.AddSeconds(6);
    public int RemainingSeconds { get; set; } = 6;
    public int StayAfterSpawnSeconds { get; set; } = 45;
    public bool IsFieldBoss { get; set; }
    public bool IsWorldBoss { get; set; }
    public bool IsEvent { get; set; }
    public bool IsTest { get; set; }
}

public class OverlayWidgetStateDto
{
    public string Id { get; set; } = "";
    public string Category { get; set; } = "";
    public string Label { get; set; } = "";
    public bool Enabled { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public int BaseW { get; set; } = 320;
    public int BaseH { get; set; } = 180;
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 1.0;
    public bool ShowHeader { get; set; } = true;
    public bool ShowBackground { get; set; } = true;
    public bool CompactMode { get; set; } = false;
    public double FontScale { get; set; } = 1.0;
    public int MaxItems { get; set; } = 6;
    public Dictionary<string, string> Options { get; set; } = new();
}

public class OverlayLayoutPreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string Author { get; set; } = "AetherLog";
    public string Description { get; set; } = "";
    public string AccentColor { get; set; } = "#6366f1";
    public OverlaySettings Overlay { get; set; } = new();
    public string ShareCode { get; set; } = "";
}

public class ProfileBundle
{
    public string ExportedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public string AppVersion { get; set; } = "7.20.0";
    public UserSettings Settings { get; set; } = new();
    public List<TimerEventItem> Timers { get; set; } = new();
    public ChecklistState Checklists { get; set; } = new();
    public List<BuildPlan> Builds { get; set; } = new();
    public ProtocolConfig Protocol { get; set; } = new();
    public Dictionary<string, CharacterSpecialtySelectionRecord>? CharacterSpecialties { get; set; }
}

public class UpdateStatusDto
{
    public string CurrentVersion { get; set; } = "";
    public string LatestVersion { get; set; } = "";
    public string ReleaseTag { get; set; } = "";
    public string ReleaseUrl { get; set; } = "";
    public string ReleaseNotes { get; set; } = "";
    public string PublishedAtUtc { get; set; } = "";
    public string AssetName { get; set; } = "";
    public string InstallerAssetName { get; set; } = "";
    public string PortableAssetName { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public long AssetSizeBytes { get; set; }
    public bool IsInstallerAsset { get; set; }
    public bool IsPortableInstall { get; set; }
    public bool UpdateAvailable { get; set; }
    public string State { get; set; } = "idle"; // idle | checking | up-to-date | available | downloading | ready | installing | error
    public int DownloadProgress { get; set; }
    public bool Sha256Verified { get; set; }
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoInstallUpdates { get; set; } = true;
    public bool SilentInstallPending { get; set; } = false;
    public string DeferredReason { get; set; } = ""; // "" | "game-active" | "on-exit"
    public bool OnboardingCompleted { get; set; } = false;
    public string LastCheckedUtc { get; set; } = "";
    public string Error { get; set; } = "";
    public string LastError { get; set; } = "";
}

// ==================== ARMORY & SERVERS ====================

public class ServerStatusDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string PairedWith { get; set; } = "";
    public string? RiftPairedWith { get; set; }
    public string Faction { get; set; } = "Elyos"; // Elyos | Asmodian
    public string Region { get; set; } = "eu";
    public string Status { get; set; } = "Online"; // Online | Busy | Full | Maintenance
    public int PopulationPercent { get; set; }
    public bool CreationLocked { get; set; }
    public int PingMs { get; set; }
}

public class ServerPingSnapshotDto
{
    public string Region { get; set; } = "eu";
    public int PingMs { get; set; }
    public string TargetHost { get; set; } = "";
    public string MeasuredAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public string Status { get; set; } = "Online";
    public string PingSource { get; set; } = "tcp"; // "ingame-packet" | "tcp"
}

public class VoiceOptionDto
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Language { get; set; } = "";
    public string Gender { get; set; } = "";
    public bool IsDefault { get; set; }
}

public class CharacterSummaryDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Server { get; set; } = "";
    public int ServerId { get; set; }
    public string Region { get; set; } = "eu";
    public string Faction { get; set; } = "Elyos";
    public string ClassName { get; set; } = "Sorcerer";
    public int Level { get; set; } = 60;
    public int CombatPower { get; set; }
    public string Legion { get; set; } = "";
    public int ServerRank { get; set; }
    public string ProfileImageUrl { get; set; } = "";
}

public class EquipmentSlotDto
{
    public string Slot { get; set; } = "";
    public int SlotPos { get; set; }
    public int ItemId { get; set; }
    public string ItemName { get; set; } = "";
    public string Rarity { get; set; } = "Unique"; // Common | Rare | Special | Unique | Heroic
    public int EnchantLevel { get; set; }
    public int ExceedLevel { get; set; }
    public int ItemLevel { get; set; }
    public string IconUrl { get; set; } = "";
    public int SoulBindRate { get; set; }
    public string TheostoneName { get; set; } = "";
    public string TheostoneIconUrl { get; set; } = "";
    public string TheostoneDesc { get; set; } = "";
    public List<string> Manastones { get; set; } = new();
    public List<string> BonusStats { get; set; } = new(); // Soul Binding subStats
    public List<ArcanaSkillBonusDto> SubSkills { get; set; } = new(); // For Arcanas
    public string SetName { get; set; } = "";
    public int SetEquippedCount { get; set; }
    public List<string> SetBonuses { get; set; } = new();
    public int BaseItemLevel { get; set; }
    public int BonusItemLevel { get; set; }
    public string WeaponType { get; set; } = "";
    public string TheostoneGrade { get; set; } = "Rare";
    public List<ItemStatLineDto> MainStats { get; set; } = new();
    public List<ItemSubStatDto> SubStats { get; set; } = new();
    public List<ItemManastoneDto> DetailedManastones { get; set; } = new();
}

public class ItemStatLineDto
{
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
    public string Extra { get; set; } = "";
    public bool IsExceed { get; set; }
}

public class ItemSubStatDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
    public bool IsAdded { get; set; }
}

public class ItemManastoneDto
{
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
    public string Grade { get; set; } = "Rare";
    public string IconUrl { get; set; } = "";
    public int SlotPos { get; set; }
}

public class ArcanaSkillBonusDto
{
    public int SkillId { get; set; }
    public string SkillName { get; set; } = "";
    public int BonusLevel { get; set; }
    public string IconUrl { get; set; } = "";
    public bool IsAdded { get; set; }
}

public class AbyssServerPairingRequest
{
    public string Region { get; set; } = "eu";
    public string ElyosServer { get; set; } = "";
    public string AsmodianServer { get; set; } = "";
    public string? ServerA { get; set; }
    public string? ServerB { get; set; }
}

public class AbyssPairingEntryDto
{
    public string ServerA { get; set; } = "";
    public string FactionA { get; set; } = "";
    public string ServerB { get; set; } = "";
    public string FactionB { get; set; } = "";
    public string? RiftOpponentName { get; set; }
    public string? RiftOpponentA { get; set; }
    public string? RiftOpponentB { get; set; }
    public string Source { get; set; } = "rotation-default"; // live-packet-0x400a | live-detected | custom | rotation-default
    public string UpdatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public class CharacterTitleDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string EquipCategory { get; set; } = ""; // Attack | Defense | Etc
    public string Grade { get; set; } = "Unique";
    public int OwnedPercent { get; set; }
    public List<string> EquipStats { get; set; } = new();
}

public class TitleCategorySummaryDto
{
    public string Category { get; set; } = "";
    public int OwnedCount { get; set; }
    public int TotalCount { get; set; }
    public int OwnedPercent { get; set; }
}

public class CharacterPetWingDto
{
    public string PetName { get; set; } = "";
    public int PetLevel { get; set; }
    public string PetIconUrl { get; set; } = "";
    public string WingName { get; set; } = "";
    public string WingGrade { get; set; } = "Unique";
    public string WingIconUrl { get; set; } = "";
}

public class DaevanionNodeDto
{
    public int NodeId { get; set; }
    public int BoardId { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public string Grade { get; set; } = "None";
    public string Type { get; set; } = "None";
    public string Name { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public bool Open { get; set; }
    public List<string> Effects { get; set; } = new();
}

public class DaevanionBoardDetailDto
{
    public int BoardId { get; set; }
    public string BoardName { get; set; } = "";
    public List<DaevanionNodeDto> Nodes { get; set; } = new();
    public List<string> OpenStatEffects { get; set; } = new();
    public List<string> OpenSkillEffects { get; set; } = new();
}

public class PieceResonanceDto
{
    public string Slot { get; set; } = "";
    public int SlotPos { get; set; }
    public string ItemName { get; set; } = "";
    public string Rarity { get; set; } = "Unique";
    public string IconUrl { get; set; } = "";
    public int EnchantLevel { get; set; }
    public int ExceedLevel { get; set; }
    public int Score { get; set; } // 0-100
    public string Tier { get; set; } = "Special"; // Common | Rare | Special | Unique | Heroic
    public int Stars { get; set; } // 1-5
    public List<string> CurrentLines { get; set; } = new();
    public List<string> IdealLines { get; set; } = new();
    public string Recommendation { get; set; } = "";
    public bool IsRerollable { get; set; } = true;
    public string UpgradeType { get; set; } = "SoulBindReroll"; // SoulBindReroll | EnchantOnly | Exceed | Socket | Optimal
    public double PriorityImpact { get; set; }
    public int MaxEnchantLevel { get; set; } = 15;
    public int SoulBindRate { get; set; }
}

public class SoulResonanceReportDto
{
    public string Mode { get; set; } = "pve"; // pve | pvp
    public string ClassName { get; set; } = "";
    public int OverallScore { get; set; }
    public int PotentialScore { get; set; }
    public string Tier { get; set; } = "Special"; // Common | Rare | Special | Unique | Heroic
    public List<PieceResonanceDto> Pieces { get; set; } = new();
    public List<PieceResonanceDto> UpgradePriority { get; set; } = new();
    public List<string> ArcanaAdvice { get; set; } = new();
    public List<string> StatRerollGuide { get; set; } = new();
}

public class CharacterStatDto
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public int Value { get; set; }
    public List<string> SubStats { get; set; } = new();
}

public class DaevanionBoardSummaryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int OpenNodeCount { get; set; }
    public int TotalNodeCount { get; set; }
    public int OpenPercent { get; set; }
    public string IconUrl { get; set; } = "";
}

public class SkillSpecialtyDto
{
    public int SlotIndex { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Selected { get; set; }
    public bool Unlocked { get; set; }
    public int UnlockLevel { get; set; }
    public string IconUrl { get; set; } = "";
}

public class CharacterSkillDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Active";
    public int SkillLevel { get; set; }
    public bool Equipped { get; set; }
    public string IconUrl { get; set; } = "";
    public List<SkillSpecialtyDto> Specialties { get; set; } = new();
    public string SpecialtySource { get; set; } = ""; // "plaync" | "local-saved" | "observed-live" | "unlock-milestones"
    public int UnlockedSpecialtySlots { get; set; }
    public string SpecialtyNote { get; set; } = "";
}

public class CharacterSpecialtySelectionRecord
{
    public string CharacterKey { get; set; } = "";
    public string Region { get; set; } = "eu";
    public int ServerId { get; set; }
    public string CharacterId { get; set; } = "";
    public string CharacterName { get; set; } = "";
    public string UpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public Dictionary<string, List<int>> Skills { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class UpdateCharacterSpecialtiesRequest
{
    public string? Region { get; set; }
    public int ServerId { get; set; }
    public string CharacterId { get; set; } = "";
    public string? CharacterName { get; set; }
    public Dictionary<string, List<int>>? Skills { get; set; }
    public int? SkillId { get; set; }
    public string? SkillName { get; set; }
    public List<int>? SelectedSlots { get; set; }
}

public class EquippedSkinDto
{
    public int SlotPos { get; set; }
    public string SlotName { get; set; } = "";
    public int ItemId { get; set; }
    public string Name { get; set; } = "";
    public string Rarity { get; set; } = "Special"; // Common | Rare | Special | Unique | Heroic
    public string IconUrl { get; set; } = "";
    public string Category { get; set; } = ""; // Weapon | Armor | Cosmetic | Wing
}

public class CharacterDetailDto : CharacterSummaryDto
{
    public string Title { get; set; } = "";
    public string TitleGrade { get; set; } = "";
    public int ItemLevel { get; set; }
    public int TitlesOwnedCount { get; set; }
    public int TitlesTotalCount { get; set; }
    public List<TitleCategorySummaryDto> TitleCategories { get; set; } = new();
    public string TitleSyncNote { get; set; } = "";
    public int AttackPower { get; set; }
    public int CritRate { get; set; }
    public int Accuracy { get; set; }
    public int MaxHp { get; set; }
    public int MagicResist { get; set; }
    public int AbyssRankPoints { get; set; }
    public string AbyssRankTitle { get; set; } = "";
    public int AvailableSkillPoints { get; set; }
    public List<CharacterStatDto> Stats { get; set; } = new();
    public List<EquipmentSlotDto> Equipment { get; set; } = new();
    public List<EquipmentSlotDto> Arcanas { get; set; } = new();
    public List<EquippedSkinDto> Skins { get; set; } = new();
    public List<CharacterSkillDto> Skills { get; set; } = new();
    public List<CharacterSkillDto> StigmaSkills { get; set; } = new();
    public List<CharacterTitleDto> Titles { get; set; } = new();
    public CharacterPetWingDto? PetWing { get; set; }
    public List<DaevanionBoardSummaryDto> DaevanionBoards { get; set; } = new();
    public SoulResonanceReportDto? ResonancePve { get; set; }
    public SoulResonanceReportDto? ResonancePvp { get; set; }
    public List<string> Stigmas { get; set; } = new();
    public List<string> DaevanionNodes { get; set; } = new();
    public string LastUpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public class AccountCharacterEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public int Level { get; set; }
    public string Faction { get; set; } = "Asmodian";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string Region { get; set; } = "eu";
    public int CombatPower { get; set; }
    public int ItemLevel { get; set; }
    public string ProfileImageUrl { get; set; } = "";
    public string Source { get; set; } = "auto-npcap";
    public bool IsActive { get; set; }
    public string LastSeenUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public class ArmorySearchResponse
{
    public string Source { get; set; } = "demo"; // plaync | demo
    public string? Warning { get; set; }
    public List<CharacterSummaryDto> Results { get; set; } = new();
}

public class ArmoryCharacterResponse
{
    public string Source { get; set; } = "demo";
    public string? Warning { get; set; }
    public CharacterDetailDto? Character { get; set; }
}

// ==================== COMBAT / DPS / NPCAP ====================

public class NetworkDeviceDto
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string IpAddress { get; set; } = "";
}

public class DevicesResponse
{
    public bool NpcapInstalled { get; set; }
    public string NpcapPath { get; set; } = "";
    public List<NetworkDeviceDto> Devices { get; set; } = new();
    public string? Error { get; set; }
}

public class ProtocolConfig
{
    public string GameVersion { get; set; } = "Aion 2 Global Live";
    public bool AutoDetectGamePort { get; set; } = true;
    public List<int> GamePorts { get; set; } = new() { 7777, 10241, 17700, 2106 };
    public string CaptureFilter { get; set; } = "tcp";
    public string HeartbeatHex { get; set; } = "0E 00 36";
    public string DamageOpcodeHex { get; set; } = "0x3804";
    public string DotDamageOpcodeHex { get; set; } = "0x3805";
    public string HealOpcodeHex { get; set; } = "0x3804";
    public string RemainHpOpcodeHex { get; set; } = "0x8D00";
    public string MobSummonOpcodeHex { get; set; } = "0x3641";
    public string PlayerInfoOpcodeHex { get; set; } = "0x3633";
    public string OtherPlayersOpcodeHex { get; set; } = "0x3645";
    public string EntityDeathOpcodeHex { get; set; } = "0x8D04";
    public string BuffOpcodeHex { get; set; } = "0x382A";
    public string BossStateOpcodeHex { get; set; } = "0x8D00";
    public int HeaderLengthBytes { get; set; } = 2;
    public bool LittleEndian { get; set; } = true;
    public string Notes { get; set; } = "Echte Aion 2 S2C Wire-Opcodes (Varint-Framing + LZ4 0xFFFF). Bei Spiel-Patches hier anpassbar.";
}

public class SkillBreakdownDto
{
    public int SkillCode { get; set; }
    public string SkillName { get; set; } = "";
    public string IconUrl { get; set; } = "";
    public long TotalDamage { get; set; }
    public long MultihitDamage { get; set; }
    public int MultihitCount { get; set; }
    public int Hits { get; set; }
    public int Crits { get; set; }
    public int BackAttacks { get; set; }
    public int FrontAttacks { get; set; }
    public double FrontAttackPercent { get; set; }
    public long FrontAttackDamage { get; set; }
    public int DoubleHits { get; set; }
    public long MaxHit { get; set; }
    public double SharePercent { get; set; }
}

public class CombatantDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string ClassIconUrl { get; set; } = "";
    public string Role { get; set; } = "DPS"; // Tank | DPS | Healer | Support
    public bool IsSelf { get; set; }
    public long TotalDamage { get; set; }
    public long BaseDamage { get; set; }
    public long MultihitDamage { get; set; }
    public int MultihitCount { get; set; }
    public double MultihitPercent { get; set; }
    public long TotalHealing { get; set; }
    public double Dps { get; set; }
    public double Hps { get; set; }
    public double DamageSharePercent { get; set; }
    public double CritPercent { get; set; }
    public int BackAttacks { get; set; }
    public double BackAttackPercent { get; set; }
    public int FrontAttacks { get; set; }
    public double FrontAttackPercent { get; set; }
    public long FrontAttackDamage { get; set; }
    public int DoubleHits { get; set; }
    public double DoubleHitPercent { get; set; }
    public int PerfectHits { get; set; }
    public int Parries { get; set; }
    public long MaxHit { get; set; }
    public int Hits { get; set; }
    public int Crits { get; set; }
    public List<SkillBreakdownDto> TopSkills { get; set; } = new();
}

public class CombatLogEventDto
{
    public string Timestamp { get; set; } = "";
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public int SkillCode { get; set; }
    public string Skill { get; set; } = "";
    public string SkillIconUrl { get; set; } = "";
    public long Amount { get; set; }
    public string Type { get; set; } = "damage"; // damage | heal | buff
    public bool IsCrit { get; set; }
    public bool IsBackAttack { get; set; }
    public bool IsFrontAttack { get; set; }
    public bool IsDoubleDamage { get; set; }
    public int MultihitCount { get; set; }
    public string AttackAngle { get; set; } = "Normal";
}

public class CombatSnapshotDto
{
    public string Mode { get; set; } = "idle"; // idle | simulator | npcap
    public bool Active { get; set; }
    public string EncounterName { get; set; } = "Bereit";
    public string ActiveDevice { get; set; } = "";
    public int LockedPort { get; set; }
    public bool StreamSynchronized { get; set; }
    public bool InCombat { get; set; }
    public bool BossKilledHold { get; set; }
    public string BossKilledAtUtc { get; set; } = "";
    public double DurationSeconds { get; set; }
    public long PartyTotalDamage { get; set; }
    public double PartyDps { get; set; }
    public double BossHpPercent { get; set; } = 100.0;
    public long BossCurrentHp { get; set; }
    public long BossMaxHp { get; set; }
    public long PacketsCaptured { get; set; }
    public long CombatPacketsMatched { get; set; }
    public long FramesDecoded { get; set; }
    public long Lz4BundlesDecoded { get; set; }
    public string DetectedSelfName { get; set; } = "";
    public string DetectedSelfServer { get; set; } = "";
    public string DetectedSelfClass { get; set; } = "";
    public int DetectedSelfCombatPower { get; set; }
    public bool GameProcessDetected { get; set; }
    public List<CombatantDto> Combatants { get; set; } = new();
    public List<CombatLogEventDto> RecentEvents { get; set; } = new();
    public string? StatusMessage { get; set; }
}

public class DetectedCharacterDto
{
    public bool Detected { get; set; }
    public string Source { get; set; } = "none"; // none | auto-npcap | manual-armory
    public ulong EntityId { get; set; }
    public string Name { get; set; } = "";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string Region { get; set; } = "eu";
    public string ClassName { get; set; } = "";
    public int CombatPower { get; set; }
    public bool ArmorySynced { get; set; }
    public string LastDetectedUtc { get; set; } = "";
    public string LastSyncedUtc { get; set; } = "";
    public string StatusMessage { get; set; } = "";
    public CharacterDetailDto? Profile { get; set; }
}

public class BindMyCharacterRequest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Region { get; set; } = "eu";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
}

public class EncounterSummaryDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string EncounterName { get; set; } = "";
    public string InstanceName { get; set; } = "";
    public string BossName { get; set; } = "";
    public string BossIconUrl { get; set; } = "";
    public string BannerColor { get; set; } = "#6366f1";
    public bool IsDummy { get; set; }
    public string TimestampUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public string Mode { get; set; } = "simulator";
    public double DurationSeconds { get; set; }
    public long PartyTotalDamage { get; set; }
    public double PartyDps { get; set; }
    public string TopPlayerName { get; set; } = "";
    public string TopPlayerClass { get; set; } = "";
    public double TopPlayerDps { get; set; }
    public List<CombatantDto> Combatants { get; set; } = new();
}

// ==================== PVP, INVENTORY, DATABASE, WIKI, COMMUNITY META ====================

public class PvpAbyssSessionDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string CharacterName { get; set; } = "";
    public string Zone { get; set; } = "Reshanta (Abyss)";
    public string StartedUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public string? EndedUtc { get; set; }
    public bool Active { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public long AbyssPointsGained { get; set; }
    public List<string> RecentKills { get; set; } = new();
}

public class ArenaSolitudeMatchDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string TimestampUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public string CharacterName { get; set; } = "";
    public string OpponentName { get; set; } = "";
    public string OpponentClass { get; set; } = "Sorcerer";
    public string Result { get; set; } = "Win"; // Win | Loss | Draw
    public int RatingDelta { get; set; }
    public double DurationSeconds { get; set; }
    public string Notes { get; set; } = "";
}

public class PvpStateDto
{
    public PvpAbyssSessionDto? ActiveAbyssSession { get; set; }
    public List<PvpAbyssSessionDto> AbyssSessions { get; set; } = new();
    public List<ArenaSolitudeMatchDto> ArenaMatches { get; set; } = new();
}

public class InventoryItemDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Material"; // Gear | Consumable | Material | Stone | Arcana | Cosmetic
    public string Rarity { get; set; } = "Unique";
    public int Quantity { get; set; } = 1;
    public long EstimatedKinah { get; set; }
    public string IconUrl { get; set; } = "";
    public string Notes { get; set; } = "";
}

public class ShopCatalogItemDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "skin"; // skin | pet | wing
    public string Rarity { get; set; } = "Unique";
    public string Source { get; set; } = "Black Market"; // Black Market | Style Shop | Daeva Pass | Dungeon
    public long Price { get; set; }
    public string Currency { get; set; } = "Kinah";
    public string StatBonus { get; set; } = "";
    public bool Owned { get; set; }
    public string Recommendation { get; set; } = "Buy"; // Must Buy | Buy | Optional | Skip | Owned
    public string Reason { get; set; } = "";
    public string IconUrl { get; set; } = "";
}

public class InventoryShopStateDto
{
    public List<InventoryItemDto> Items { get; set; } = new();
    public List<ShopCatalogItemDto> ShopCatalog { get; set; } = new();
}

public class DatabaseCategorySummaryDto
{
    public string Id { get; set; } = "";
    public string LabelDe { get; set; } = "";
    public string LabelEn { get; set; } = "";
    public string Icon { get; set; } = "";
    public int Count { get; set; }
}

public class DatabaseEntryDto
{
    public string Id { get; set; } = "";
    public string Category { get; set; } = "";
    public string Name { get; set; } = "";
    public string SubCategory { get; set; } = "";
    public string Rarity { get; set; } = "Unique";
    public string IconUrl { get; set; } = "";
    public string Description { get; set; } = "";
    public string LocationOrSource { get; set; } = "";
    public Dictionary<string, string> Meta { get; set; } = new();
}

public class WikiArticleDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<string> Steps { get; set; } = new();
    public List<string> Tags { get; set; } = new();
}

public class ClassMetaStatDto
{
    public string ClassName { get; set; } = "";
    public double AvgDps { get; set; }
    public double TopDps { get; set; }
    public double RelativeDpsPercent { get; set; }
    public double PlayRatePercent { get; set; }
    public int SampleCount { get; set; }
}

public class CommunityMetaReportDto
{
    public string BossFilter { get; set; } = "all";
    public int TotalLogsAnalyzed { get; set; }
    public List<string> AvailableBosses { get; set; } = new();
    public List<ClassMetaStatDto> ClassStats { get; set; } = new();
}

public class PreBuilderDraftDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "Gladiator";
    public int Level { get; set; } = 45;
    public string Mode { get; set; } = "pve";
    public Dictionary<string, int> SkillLevels { get; set; } = new();
    public Dictionary<string, List<int>> DaevanionSelectedNodes { get; set; } = new();
    public List<string> ArcanaSlots { get; set; } = new();
    public string UpdatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public class StartSimRequest
{
    public string? Encounter { get; set; }
}

public class StartCaptureRequest
{
    public string DeviceName { get; set; } = "";
    public string? Filter { get; set; }
}

// ==================== TIMERS & CHECKLISTS ====================

public class TimerEventItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Event"; // Event | Boss | Siege | Reset | Custom
    public string Zone { get; set; } = "";
    public string ScheduleType { get; set; } = "hourly"; // hourly | interval_hours | daily_utc | weekly_utc
    public int MinuteOfHour { get; set; } = 0; // for hourly
    public int IntervalHours { get; set; } = 2; // for interval_hours
    public int AnchorHourUtc { get; set; } = 0; // for interval_hours / daily_utc / weekly_utc
    public List<int> DaysOfWeek { get; set; } = new(); // 0=Sun .. 6=Sat for weekly_utc
    public int DurationMinutes { get; set; } = 20;
    public bool AlertEnabled { get; set; } = true;
    public bool Favorite { get; set; } = false;
    public string Color { get; set; } = "#8b5cf6";
    public string Notes { get; set; } = "";
    public int MobCode { get; set; }
    public string? LastKilledUtc { get; set; }
    public string? NextSpawnUtc { get; set; }
    public string SpawnSource { get; set; } = "schedule"; // live-server | npcap-kill | schedule
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
}

public class ChecklistCharacter
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "Sorcerer";
    public string Server { get; set; } = "Ariel";
}

public class ChecklistTask
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Title { get; set; } = "";
    public string Cadence { get; set; } = "daily"; // daily | weekly
    public string Category { get; set; } = "PvE"; // Dungeons & Raids | Abyss & PvP | Events & Bosses | Daeva Pass | Crafting & Economy | PvE | PvP | Crafting | Abyss
    public int MaxCount { get; set; } = 1;
    public string Notes { get; set; } = "";
    public string RewardHint { get; set; } = "";
}

public class ChecklistState
{
    public string ActiveCharacterId { get; set; } = "";
    public List<ChecklistCharacter> Characters { get; set; } = new();
    public List<ChecklistTask> Tasks { get; set; } = new();
    // key: "{charId}:{taskId}" -> completed count
    public Dictionary<string, int> Progress { get; set; } = new();
    public string LastDailyResetUtc { get; set; } = "";
    public string LastWeeklyResetUtc { get; set; } = "";
}

public class ToggleChecklistRequest
{
    public string CharacterId { get; set; } = "";
    public string TaskId { get; set; } = "";
    public int? SetCount { get; set; }
}

// ==================== BUILDS & LOCAL GAME DATA ====================

public class BuildPlan
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "Sorcerer";
    public string Role { get; set; } = "Sanctuary Raid"; // Sanctuary Raid | Transcendence | Abyss PvP | Nightmare / Solo
    public List<string> CoreSkills { get; set; } = new();
    public List<string> Stigmas { get; set; } = new();
    public List<string> GearWishlist { get; set; } = new();
    public string DaevanionNotes { get; set; } = "";
    public string RotationNotes { get; set; } = "";
    public bool Pinned { get; set; } = false;
    public string UpdatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public class GameDataEntryDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "item"; // item | skill | stigma | boss
    public string SubCategory { get; set; } = "";
    public string Rarity { get; set; } = "Heroic";
    public string Description { get; set; } = "";
    public Dictionary<string, string> Stats { get; set; } = new();
    public string Source { get; set; } = "builtin"; // builtin | imported
}

public class GameDataImportRequest
{
    public List<GameDataEntryDto>? Entries { get; set; }
    public string? ScanClientPath { get; set; }
}

// ==================== LEGION / GUILD ROSTER ====================

public class LegionMemberDto
{
    public string CharacterId { get; set; } = "";
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string ClassIconUrl { get; set; } = "";
    public int Level { get; set; }
    public int CombatPower { get; set; }
    public int ItemLevel { get; set; }
    public string Faction { get; set; } = "";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string Region { get; set; } = "eu";
    public string ProfileImageUrl { get; set; } = "";
    public string Source { get; set; } = "armory"; // armory | npcap | batch | roster | pinned
    public string UpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public class LegionRosterDto
{
    public string LegionName { get; set; } = "";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string Region { get; set; } = "eu";
    public string Faction { get; set; } = "";
    public int MemberCount { get; set; }
    public int AverageCombatPower { get; set; }
    public int AverageItemLevel { get; set; }
    public Dictionary<string, int> ClassBreakdown { get; set; } = new();
    public string Source { get; set; } = "local-db";
    public bool AutoHarvestActive { get; set; }
    public string LastUpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public List<LegionMemberDto> Members { get; set; } = new();
}

public class AddLegionMemberRequest
{
    public string LegionName { get; set; } = "";
    public string CharacterName { get; set; } = "";
    public int ServerId { get; set; }
    public string Region { get; set; } = "eu";
}

public class BatchImportLegionRequest
{
    public string LegionName { get; set; } = "";
    public List<string> Names { get; set; } = new();
    public int ServerId { get; set; }
    public string Region { get; set; } = "eu";
}

public class AddLegionMemberResultDto
{
    public bool Added { get; set; }
    public string MatchedLegion { get; set; } = "";
    public string Message { get; set; } = "";
    public LegionMemberDto? Member { get; set; }
    public LegionRosterDto? Roster { get; set; }
}

public class BatchImportLegionResultDto
{
    public int RequestedCount { get; set; }
    public int AddedCount { get; set; }
    public int SkippedOtherLegionCount { get; set; }
    public List<string> NotFoundNames { get; set; } = new();
    public List<string> WrongLegionNames { get; set; } = new();
    public LegionRosterDto? Roster { get; set; }
}

public class LegionDiscoveryStatusDto
{
    public string LegionName { get; set; } = "";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string Region { get; set; } = "eu";
    public string Faction { get; set; } = "";
    public bool Running { get; set; }
    public string Stage { get; set; } = "idle"; // idle | harvesting | scanning-armory | refreshing | completed | error
    public string Message { get; set; } = "";
    public int CheckedCount { get; set; }
    public int TotalCandidates { get; set; }
    public int FoundCount { get; set; }
    public int NewMembersAdded { get; set; }
    public string LastCheckedName { get; set; } = "";
    public string StartedAtUtc { get; set; } = "";
    public string? CompletedAtUtc { get; set; }
    public LegionRosterDto? Roster { get; set; }
}

public class DiscoverLegionRequest
{
    public string LegionName { get; set; } = "";
    public int ServerId { get; set; }
    public string Region { get; set; } = "eu";
    public string? Faction { get; set; }
    public bool DeepScan { get; set; } = true;
}

public class ServerCharacterIndexEntry
{
    public string CharacterId { get; set; } = "";
    public string Name { get; set; } = "";
    public string LegionName { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string ClassIconUrl { get; set; } = "";
    public int Level { get; set; }
    public int CombatPower { get; set; }
    public int ItemLevel { get; set; }
    public string Faction { get; set; } = "";
    public int ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string Region { get; set; } = "eu";
    public string ProfileImageUrl { get; set; } = "";
    public string UpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public class StopLegionDiscoveryRequest
{
    public string? LegionName { get; set; }
    public string? Name { get; set; }
    public int? ServerId { get; set; }
    public string? Region { get; set; }
}

// ==================== IN-GAME SHOP, ODYLE ENERGY & LIMIT TRACKER ====================

public class ShopTrackerItemDto
{
    public string Id { get; set; } = "";
    public string Category { get; set; } = "energy"; // energy | nightmare | abyss | shugo | supply | custom
    public string CategoryLabel { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameDe { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string ShopName { get; set; } = "";
    public string Currency { get; set; } = "";
    public string Cadence { get; set; } = "weekly"; // daily | weekly
    public string Scope { get; set; } = "character"; // character | server
    public int CurrentCount { get; set; }
    public int MaxCount { get; set; } = 1;
    public int RemainingCount { get; set; }
    public bool Completed { get; set; }
    public string Notes { get; set; } = "";
    public bool IsCustom { get; set; }
    public bool AutoTracked { get; set; }
    public string LastAutoTrackedUtc { get; set; } = "";
    public string AutoTrackSource { get; set; } = "";
}

public class ShopTrackerCategorySummaryDto
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string LabelDe { get; set; } = "";
    public string LabelEn { get; set; } = "";
    public int TotalItems { get; set; }
    public int CompletedItems { get; set; }
    public int OpenItems { get; set; }
}

public class ShopTrackerResponseDto
{
    public string Language { get; set; } = "de";
    public string CharacterId { get; set; } = "";
    public string CharacterName { get; set; } = "";
    public string ServerName { get; set; } = "";
    public int ServerId { get; set; }
    public string Region { get; set; } = "eu";
    public string LastDailyResetUtc { get; set; } = "";
    public string LastWeeklyResetUtc { get; set; } = "";
    public string NextDailyResetUtc { get; set; } = "";
    public string NextWeeklyResetUtc { get; set; } = "";
    public int TotalItems { get; set; }
    public int CompletedItems { get; set; }
    public int OpenItems { get; set; }
    public int DailyOpen { get; set; }
    public int WeeklyOpen { get; set; }
    public bool AutoTracked { get; set; }
    public string LastLiveSyncUtc { get; set; } = "";
    public int LiveTrackedCount { get; set; }
    public List<ShopTrackerCategorySummaryDto> Categories { get; set; } = new();
    public List<ShopTrackerItemDto> Items { get; set; } = new();
}

public class ShopTrackerUpdateRequest
{
    public string? CharacterId { get; set; }
    public string ItemId { get; set; } = "";
    public int? Delta { get; set; }
    public int? SetCount { get; set; }
    public int? MaxCount { get; set; }
    public string? Lang { get; set; }
}

public class ShopTrackerResetRequest
{
    public string? CharacterId { get; set; }
    public string? Cadence { get; set; } // daily | weekly | all
    public string? Lang { get; set; }
}

public class ShopTrackerCustomItemRequest
{
    public string? Action { get; set; } // upsert | delete | remove | reset-limit
    public string? CharacterId { get; set; }
    public string? Id { get; set; }
    public string? ItemId { get; set; }
    public string? Category { get; set; }
    public string? Name { get; set; }
    public string? NameDe { get; set; }
    public string? NameEn { get; set; }
    public string? ShopName { get; set; }
    public string? Currency { get; set; }
    public string? Cadence { get; set; } // daily | weekly
    public string? Scope { get; set; } // character | server
    public int? MaxCount { get; set; }
    public string? Notes { get; set; }
    public string? Lang { get; set; }
}
