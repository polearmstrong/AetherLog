using System.Text;
using System.Text.Json;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Models
{

public sealed class OverlayWidgetDefinitionDto
{
    public string Id { get; set; } = "";
    public string CategoryId { get; set; } = ""; // combat | health-party | world-travel | status
    public string NameEn { get; set; } = "";
    public string NameDe { get; set; } = "";
    public string DescriptionEn { get; set; } = "";
    public string DescriptionDe { get; set; } = "";
    public string Icon { get; set; } = "";
    public int DefaultX { get; set; }
    public int DefaultY { get; set; }
    public int DefaultW { get; set; }
    public int DefaultH { get; set; }
    public int BaseW { get; set; }
    public int BaseH { get; set; }
    public int DefaultMaxItems { get; set; } = 6;
    public bool DefaultShowHeader { get; set; } = true;
    public bool DefaultEnabled { get; set; }
    public bool Resizable { get; set; } = true;
    public Dictionary<string, string> DefaultOptions { get; set; } = new();
}

public sealed class OverlayWidgetCategoryDto
{
    public string Id { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string NameDe { get; set; } = "";
    public List<OverlayWidgetDefinitionDto> Widgets { get; set; } = new();
}

public sealed class OverlayStylePresetDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string DescriptionEn { get; set; } = "";
    public string DescriptionDe { get; set; } = "";
    public string AccentColor { get; set; } = "#6366f1";
    public string BackgroundHex { get; set; } = "#0b0f1a";
    public string BorderColor { get; set; } = "#334155";
    public string TextColor { get; set; } = "#f8fafc";
    public double Opacity { get; set; } = 0.86;
    public int BorderRadius { get; set; } = 10;
    public string BarStyle { get; set; } = "gradient"; // gradient | solid | minimal
    public bool GlowEffect { get; set; }
}

public sealed class OverlayWidgetInstanceDto
{
    public string Id { get; set; } = "";
    public bool Enabled { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public int BaseW { get; set; } = 320;
    public int BaseH { get; set; } = 180;
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 0.88;
    public bool ShowHeader { get; set; } = true;
    public bool ShowBackground { get; set; } = true;
    public bool CompactMode { get; set; } = false;
    public double FontScale { get; set; } = 1.0;
    public int MaxItems { get; set; } = 6;
    public int MonitorIndex { get; set; } = 1;
    public bool Locked { get; set; }
    public int ZIndex { get; set; } = 1;
    public Dictionary<string, string> Options { get; set; } = new();
    public Dictionary<string, string>? CustomOptions { get; set; }
}

public sealed class OverlayWidgetLayoutStateDto
{
    public string StylePreset { get; set; } = "Default"; // Default | Aion | FLOAT | NEON | CARBON | Tide | Iris | GILDED
    public double UiScale { get; set; } = 1.0;
    public double Opacity { get; set; } = 0.86;
    public int UpdateRateMs { get; set; } = 100; // 50 | 100 | 250 | 500 | 1000
    public bool SnapToGrid { get; set; } = true;
    public int GridSize { get; set; } = 8;
    public bool ShowGameButton { get; set; } = true; // "Button over the game (Alt+E)"
    public string GameButtonHotkey { get; set; } = "Alt+E";
    public int ActiveMonitor { get; set; } = 1;
    public List<OverlayWidgetInstanceDto> Widgets { get; set; } = new();
    public string ShareCode { get; set; } = "";
    public string UpdatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
}

public sealed class OverlayWidgetCatalogResponseDto
{
    public List<OverlayWidgetCategoryDto> Categories { get; set; } = new();
    public List<OverlayStylePresetDto> StylePresets { get; set; } = new();
    public int[] UpdateRateOptions { get; set; } = { 50, 100, 250, 500, 1000 };
    public OverlayWidgetLayoutStateDto Layout { get; set; } = new();
}

}

namespace Aion2Companion.Server.Services
{

public sealed class ImportShareCodeRequest
{
    public string Code { get; set; } = "";
}

public sealed class OverlayLayoutService
{
    private const string ShareCodePrefix = "A2OV-";
    private const string WidgetShareCodePrefix = "A2WL-";
    private const string WidgetsFileName = "overlay-widgets.json";

    private static readonly int[] AllowedUpdateRates = { 50, 100, 250, 500, 1000 };

    private static readonly JsonSerializerOptions CompactJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private readonly ConfigStore _store;
    private readonly object _layoutLock = new();

    public OverlayLayoutService(ConfigStore store)
    {
        _store = store;
    }

    // ==================== 4-CATEGORY WIDGET CATALOG & LAYOUTS ====================

    public OverlayWidgetCatalogResponseDto GetWidgetCatalog()
    {
        return new OverlayWidgetCatalogResponseDto
        {
            Categories = BuildWidgetCategories(),
            StylePresets = BuildStylePresets(),
            UpdateRateOptions = AllowedUpdateRates,
            Layout = GetWidgetLayout()
        };
    }

    public OverlayWidgetLayoutStateDto GetWidgetLayout()
    {
        lock (_layoutLock)
        {
            var state = _store.Read(WidgetsFileName, CreateDefaultWidgetLayoutState);
            bool changed = NormalizeWidgetLayoutState(state);
            if (changed)
                _store.Write(WidgetsFileName, state);
            return state;
        }
    }

    public OverlayWidgetLayoutStateDto SaveWidgetLayout(OverlayWidgetLayoutStateDto incoming)
    {
        lock (_layoutLock)
        {
            return SaveWidgetLayoutLocked(incoming);
        }
    }

    private OverlayWidgetLayoutStateDto SaveWidgetLayoutLocked(OverlayWidgetLayoutStateDto incoming)
    {
        incoming ??= CreateDefaultWidgetLayoutState();
        NormalizeWidgetLayoutState(incoming);
        incoming.UpdatedAtUtc = DateTime.UtcNow.ToString("O");
        incoming.ShareCode = EncodeWidgetShareCode(incoming);

        _store.Write(WidgetsFileName, incoming);

        // Sync core settings back to ConfigStore so SSE broadcasts immediately to native WPF overlay
        SyncWidgetLayoutToOverlaySettings(incoming);

        return incoming;
    }

    public OverlayWidgetLayoutStateDto ResetWidgetLayout()
    {
        lock (_layoutLock)
        {
            var defaults = CreateDefaultWidgetLayoutState();
            return SaveWidgetLayoutLocked(defaults);
        }
    }

    /// <summary>
    /// Updates a single overlay widget's geometry, visual flags, and widget-specific Options,
    /// persists overlay-widgets.json, and immediately syncs ConfigStore.Settings so SSE pushes
    /// the live change to the native WPF overlay and Browser UI.
    /// </summary>
    public OverlayWidgetLayoutStateDto? UpdateSingleWidget(string widgetId, OverlayWidgetStateDto updated)
    {
        if (string.IsNullOrWhiteSpace(widgetId) || updated is null)
            return null;

        lock (_layoutLock)
        {
            var layout = _store.Read(WidgetsFileName, CreateDefaultWidgetLayoutState);
            NormalizeWidgetLayoutState(layout);

            var def = BuildWidgetCategories()
                .SelectMany(c => c.Widgets)
                .FirstOrDefault(d => string.Equals(d.Id, widgetId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (def is null)
                return null;

            var inst = layout.Widgets.FirstOrDefault(w => string.Equals(w.Id, def.Id, StringComparison.OrdinalIgnoreCase));
            if (inst is null)
            {
                inst = CreateDefaultInstance(def, layout.Opacity, layout.Widgets.Count + 1);
                layout.Widgets.Add(inst);
            }

            inst.Enabled = updated.Enabled;
            inst.X = Math.Clamp(updated.X, 0, 3840);
            inst.Y = Math.Clamp(updated.Y, 0, 2160);
            if (updated.W > 0) inst.W = Math.Clamp(updated.W, 80, 1400);
            if (updated.H > 0) inst.H = Math.Clamp(updated.H, 24, 1000);
            inst.BaseW = updated.BaseW > 0 ? Math.Clamp(updated.BaseW, 80, 1400) : def.BaseW;
            inst.BaseH = updated.BaseH > 0 ? Math.Clamp(updated.BaseH, 24, 1000) : def.BaseH;
            if (updated.Scale > 0) inst.Scale = Math.Round(Math.Clamp(updated.Scale, 0.5, 2.2), 2);
            if (updated.Opacity > 0) inst.Opacity = Math.Round(Math.Clamp(updated.Opacity, 0.2, 1.0), 2);
            inst.ShowHeader = updated.ShowHeader;
            inst.ShowBackground = updated.ShowBackground;
            inst.CompactMode = updated.CompactMode;
            if (updated.FontScale > 0) inst.FontScale = Math.Round(Math.Clamp(updated.FontScale, 0.65, 1.8), 2);
            if (updated.MaxItems > 0) inst.MaxItems = Math.Clamp(updated.MaxItems, 1, 24);

            inst.Options = MergeWidgetOptions(def.DefaultOptions, inst.Options, updated.Options);
            inst.CustomOptions = new Dictionary<string, string>(inst.Options, StringComparer.OrdinalIgnoreCase);

            return SaveWidgetLayoutLocked(layout);
        }
    }

    public (bool Ok, string? Error, OverlayWidgetLayoutStateDto? Layout) ImportWidgetShareCode(string? rawCode)
    {
        var code = (rawCode ?? "").Trim();
        if (string.IsNullOrWhiteSpace(code) || !code.StartsWith(WidgetShareCodePrefix, StringComparison.OrdinalIgnoreCase))
            return (false, "Invalid widget share code: must start with 'A2WL-'.", null);

        try
        {
            var b64 = code[WidgetShareCodePrefix.Length..].Trim();
            var bytes = Convert.FromBase64String(b64);
            var json = Encoding.UTF8.GetString(bytes);
            var payload = JsonSerializer.Deserialize<OverlayWidgetLayoutStateDto>(json, CompactJson);
            if (payload is null || payload.Widgets is null || payload.Widgets.Count == 0)
                return (false, "Widget share code did not contain valid widget data.", null);

            var saved = SaveWidgetLayout(payload);
            return (true, null, saved);
        }
        catch (Exception ex)
        {
            return (false, $"Failed to decode widget share code: {ex.Message}", null);
        }
    }

    public static string EncodeWidgetShareCode(OverlayWidgetLayoutStateDto layout)
    {
        var clone = new OverlayWidgetLayoutStateDto
        {
            StylePreset = layout.StylePreset,
            UiScale = layout.UiScale,
            Opacity = layout.Opacity,
            UpdateRateMs = layout.UpdateRateMs,
            SnapToGrid = layout.SnapToGrid,
            GridSize = layout.GridSize,
            ShowGameButton = layout.ShowGameButton,
            GameButtonHotkey = layout.GameButtonHotkey,
            ActiveMonitor = layout.ActiveMonitor,
            Widgets = layout.Widgets ?? new(),
            ShareCode = "",
            UpdatedAtUtc = ""
        };
        var json = JsonSerializer.Serialize(clone, CompactJson);
        return WidgetShareCodePrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    private void SyncWidgetLayoutToOverlaySettings(OverlayWidgetLayoutStateDto state)
    {
        var settings = _store.GetSettings();
        settings.Overlay ??= new OverlaySettings();
        settings.Overlay.Widgets ??= new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);

        var defsById = BuildWidgetCategories()
            .SelectMany(c => c.Widgets)
            .ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);

        var dps = state.Widgets.FirstOrDefault(w => w.Id.Equals("damage-meter", StringComparison.OrdinalIgnoreCase));
        var timers = state.Widgets.FirstOrDefault(w => w.Id.Equals("timers", StringComparison.OrdinalIgnoreCase));
        var eventAlerts = state.Widgets.FirstOrDefault(w => w.Id.Equals("event-alerts", StringComparison.OrdinalIgnoreCase));

        settings.Overlay.Opacity = Math.Clamp(state.Opacity, 0.25, 1.0);
        settings.Overlay.Scale = Math.Clamp(state.UiScale, 0.65, 1.6);
        settings.Overlay.UpdateRateMs = state.UpdateRateMs;
        settings.Overlay.SnapToGrid = state.SnapToGrid;
        settings.Overlay.ShowGameButton = state.ShowGameButton;
        settings.Overlay.StylePreset = state.StylePreset;
        settings.Overlay.MonitorIndex = state.ActiveMonitor;
        settings.Overlay.HotkeyControls = state.GameButtonHotkey;

        // Sync all 35 widgets with full per-widget config schema into OverlaySettings.Widgets
        var syncedMap = new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var w in state.Widgets)
        {
            if (!defsById.TryGetValue(w.Id, out var def))
                continue;
            var opts = MergeWidgetOptions(def.DefaultOptions, w.Options, w.CustomOptions);
            syncedMap[w.Id] = new OverlayWidgetStateDto
            {
                Id = w.Id,
                Category = def.CategoryId ?? "",
                Label = def.NameEn ?? w.Id,
                Enabled = w.Enabled,
                X = w.X,
                Y = w.Y,
                W = w.W,
                H = w.H,
                BaseW = w.BaseW > 0 ? w.BaseW : def.BaseW,
                BaseH = w.BaseH > 0 ? w.BaseH : def.BaseH,
                Scale = w.Scale > 0 ? w.Scale : 1.0,
                Opacity = w.Opacity > 0 ? w.Opacity : state.Opacity,
                ShowHeader = w.ShowHeader,
                ShowBackground = w.ShowBackground,
                CompactMode = w.CompactMode,
                FontScale = w.FontScale > 0 ? w.FontScale : 1.0,
                MaxItems = w.MaxItems > 0 ? w.MaxItems : def.DefaultMaxItems,
                Options = opts
            };
        }
        settings.Overlay.Widgets = syncedMap;

        if (dps is not null)
        {
            settings.Overlay.ShowDpsModule = dps.Enabled;
            settings.Overlay.PosX = dps.X;
            settings.Overlay.PosY = dps.Y;
            settings.Overlay.Width = Math.Clamp(dps.W, 260, 720);
            if (dps.Options.TryGetValue("showHps", out var showHps) && bool.TryParse(showHps, out var hpsBool))
                settings.Overlay.ShowHpsColumn = hpsBool;
            if (dps.Options.TryGetValue("showCrit", out var showCrit) && bool.TryParse(showCrit, out var critBool))
                settings.Overlay.ShowCritColumn = critBool;
            if (dps.Options.TryGetValue("showTotal", out var showTotal) && bool.TryParse(showTotal, out var totalBool))
                settings.Overlay.ShowTotalColumn = totalBool;
            if (dps.MaxItems > 0)
                settings.Overlay.MaxRows = Math.Clamp(dps.MaxItems, 1, 16);
        }

        if (timers is not null || eventAlerts is not null)
        {
            settings.Overlay.ShowTimerModule = (timers?.Enabled ?? false) || (eventAlerts?.Enabled ?? false);
            if (timers is not null && timers.Options.TryGetValue("favoritesOnly", out var favOnly) && bool.TryParse(favOnly, out var favBool))
                settings.Overlay.ShowFavoriteTimersOnly = favBool;
        }

        settings.Overlay.ShowShopAdvisorModule = false;

        var style = BuildStylePresets().FirstOrDefault(p =>
            p.Name.Equals(state.StylePreset, StringComparison.OrdinalIgnoreCase) ||
            p.Id.Equals(state.StylePreset, StringComparison.OrdinalIgnoreCase));
        if (style is not null)
        {
            settings.Overlay.BackgroundHex = style.BackgroundHex;
            settings.Overlay.BarStyle = style.BarStyle;
        }

        _store.SaveSettings(settings);
    }

    private static bool NormalizeWidgetLayoutState(OverlayWidgetLayoutStateDto state)
    {
        bool changed = false;
        var presets = BuildStylePresets();
        var matchedPreset = presets.FirstOrDefault(p =>
            p.Name.Equals(state.StylePreset, StringComparison.OrdinalIgnoreCase) ||
            p.Id.Equals(state.StylePreset, StringComparison.OrdinalIgnoreCase));
        if (matchedPreset is null)
        {
            state.StylePreset = "Default";
            changed = true;
        }
        else if (!string.Equals(state.StylePreset, matchedPreset.Name, StringComparison.Ordinal))
        {
            state.StylePreset = matchedPreset.Name;
            changed = true;
        }

        var clampedScale = Math.Round(Math.Clamp(state.UiScale <= 0 ? 1.0 : state.UiScale, 0.65, 1.5), 2);
        if (Math.Abs(state.UiScale - clampedScale) > 0.001) { state.UiScale = clampedScale; changed = true; }

        var clampedOpacity = Math.Round(Math.Clamp(state.Opacity <= 0 ? 0.86 : state.Opacity, 0.25, 1.0), 2);
        if (Math.Abs(state.Opacity - clampedOpacity) > 0.001) { state.Opacity = clampedOpacity; changed = true; }

        if (!AllowedUpdateRates.Contains(state.UpdateRateMs))
        {
            state.UpdateRateMs = 100;
            changed = true;
        }

        if (state.GridSize is < 4 or > 32)
        {
            state.GridSize = 8;
            changed = true;
        }

        if (string.IsNullOrWhiteSpace(state.GameButtonHotkey))
        {
            state.GameButtonHotkey = "Alt+E";
            changed = true;
        }

        if (state.ActiveMonitor is < 1 or > 3)
        {
            state.ActiveMonitor = 1;
            changed = true;
        }

        state.Widgets ??= new();

        var allDefs = BuildWidgetCategories().SelectMany(c => c.Widgets).ToList();
        var validIds = new HashSet<string>(allDefs.Select(d => d.Id), StringComparer.OrdinalIgnoreCase);

        // Auto-filter out stale/removed widgets (such as black-market / black-market-cards) from persisted layouts
        if (state.Widgets.RemoveAll(w =>
                string.IsNullOrWhiteSpace(w.Id) ||
                w.Id.Equals("black-market", StringComparison.OrdinalIgnoreCase) ||
                w.Id.Equals("black-market-cards", StringComparison.OrdinalIgnoreCase) ||
                !validIds.Contains(w.Id)) > 0)
        {
            changed = true;
        }

        var existingById = state.Widgets
            .Where(w => !string.IsNullOrWhiteSpace(w.Id))
            .GroupBy(w => w.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var normalizedWidgets = new List<OverlayWidgetInstanceDto>(allDefs.Count);
        foreach (var def in allDefs)
        {
            if (existingById.TryGetValue(def.Id, out var inst))
            {
                inst.Id = def.Id;
                inst.X = Math.Clamp(inst.X, 0, 3840);
                inst.Y = Math.Clamp(inst.Y, 0, 2160);
                inst.W = Math.Clamp(inst.W <= 0 ? def.DefaultW : inst.W, 80, 1400);
                inst.H = Math.Clamp(inst.H <= 0 ? def.DefaultH : inst.H, 24, 1000);
                if (inst.BaseW <= 0) { inst.BaseW = def.BaseW; changed = true; }
                if (inst.BaseH <= 0) { inst.BaseH = def.BaseH; changed = true; }
                inst.Scale = Math.Round(Math.Clamp(inst.Scale <= 0 ? 1.0 : inst.Scale, 0.5, 2.2), 2);
                inst.Opacity = Math.Round(Math.Clamp(inst.Opacity <= 0 ? state.Opacity : inst.Opacity, 0.2, 1.0), 2);
                inst.FontScale = Math.Round(Math.Clamp(inst.FontScale <= 0 ? 1.0 : inst.FontScale, 0.65, 1.8), 2);
                if (inst.MaxItems <= 0) { inst.MaxItems = def.DefaultMaxItems; changed = true; }
                else inst.MaxItems = Math.Clamp(inst.MaxItems, 1, 24);
                inst.MonitorIndex = Math.Clamp(inst.MonitorIndex <= 0 ? 1 : inst.MonitorIndex, 1, 3);

                var mergedOpts = MergeWidgetOptions(def.DefaultOptions, inst.CustomOptions, inst.Options);
                if (inst.Options is null || inst.Options.Count < mergedOpts.Count)
                    changed = true;
                inst.Options = mergedOpts;
                inst.CustomOptions = new Dictionary<string, string>(mergedOpts, StringComparer.OrdinalIgnoreCase);

                normalizedWidgets.Add(inst);
            }
            else
            {
                normalizedWidgets.Add(CreateDefaultInstance(def, state.Opacity, normalizedWidgets.Count + 1));
                changed = true;
            }
        }

        // Enforce that Timers and Event Alerts never overlap Damage Meter by default if both sit at (0,0)
        var dpsW = normalizedWidgets.First(w => w.Id == "damage-meter");
        var timersW = normalizedWidgets.First(w => w.Id == "timers");
        if (timersW.X == dpsW.X && timersW.Y == dpsW.Y)
        {
            timersW.X = 1540;
            timersW.Y = 120;
            changed = true;
        }

        if (state.Widgets.Count != normalizedWidgets.Count)
            changed = true;
        state.Widgets = normalizedWidgets;

        if (string.IsNullOrWhiteSpace(state.ShareCode) || !state.ShareCode.StartsWith(WidgetShareCodePrefix, StringComparison.Ordinal))
        {
            state.ShareCode = EncodeWidgetShareCode(state);
            changed = true;
        }

        return changed;
    }

    private static OverlayWidgetInstanceDto CreateDefaultInstance(OverlayWidgetDefinitionDto def, double opacity, int zIndex)
    {
        var opts = new Dictionary<string, string>(def.DefaultOptions, StringComparer.OrdinalIgnoreCase);
        return new OverlayWidgetInstanceDto
        {
            Id = def.Id,
            Enabled = def.DefaultEnabled,
            X = def.DefaultX,
            Y = def.DefaultY,
            W = def.DefaultW,
            H = def.DefaultH,
            BaseW = def.BaseW,
            BaseH = def.BaseH,
            Scale = 1.0,
            Opacity = opacity,
            ShowHeader = def.DefaultShowHeader,
            ShowBackground = true,
            CompactMode = false,
            FontScale = 1.0,
            MaxItems = def.DefaultMaxItems,
            MonitorIndex = 1,
            Locked = false,
            ZIndex = zIndex,
            Options = opts,
            CustomOptions = new Dictionary<string, string>(opts, StringComparer.OrdinalIgnoreCase)
        };
    }

    private static Dictionary<string, string> MergeWidgetOptions(
        Dictionary<string, string>? defaults,
        Dictionary<string, string>? existing,
        Dictionary<string, string>? incoming)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (defaults is not null)
        {
            foreach (var kv in defaults)
                result[kv.Key] = kv.Value;
        }
        if (existing is not null)
        {
            foreach (var kv in existing)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key))
                    result[kv.Key] = kv.Value ?? "";
            }
        }
        if (incoming is not null)
        {
            foreach (var kv in incoming)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key))
                    result[kv.Key] = kv.Value ?? "";
            }
        }
        return result;
    }

    public static OverlayWidgetLayoutStateDto CreateDefaultWidgetLayoutState()
    {
        var layout = new OverlayWidgetLayoutStateDto
        {
            StylePreset = "Default",
            UiScale = 1.0,
            Opacity = 0.86,
            UpdateRateMs = 100,
            SnapToGrid = true,
            GridSize = 8,
            ShowGameButton = true,
            GameButtonHotkey = "Alt+E",
            ActiveMonitor = 1,
            Widgets = BuildWidgetCategories()
                .SelectMany(c => c.Widgets)
                .Select((def, idx) => CreateDefaultInstance(def, 0.86, idx + 1))
                .ToList(),
            UpdatedAtUtc = DateTime.UtcNow.ToString("O")
        };
        layout.ShareCode = EncodeWidgetShareCode(layout);
        return layout;
    }

    public static List<OverlayStylePresetDto> BuildStylePresets() => new()
    {
        new()
        {
            Id = "default",
            Name = "Default",
            DescriptionEn = "Balanced dark Aether glass frame with crisp indigo accents.",
            DescriptionDe = "Ausgewogener dunkler Aether-Glasrahmen mit klaren Indigo-Akzenten.",
            AccentColor = "#6366f1",
            BackgroundHex = "#0b0f1a",
            BorderColor = "#334155",
            TextColor = "#f8fafc",
            Opacity = 0.86,
            BorderRadius = 10,
            BarStyle = "gradient",
            GlowEffect = false
        },
        new()
        {
            Id = "aion",
            Name = "Aion",
            DescriptionEn = "Classic Empyrean gold trim over deep obsidian slate.",
            DescriptionDe = "Klassischer Empyrean-Goldrahmen auf tiefem Obsidian-Schiefer.",
            AccentColor = "#d4af37",
            BackgroundHex = "#0e0b14",
            BorderColor = "#a16207",
            TextColor = "#fef3c7",
            Opacity = 0.88,
            BorderRadius = 6,
            BarStyle = "gradient",
            GlowEffect = true
        },
        new()
        {
            Id = "float",
            Name = "FLOAT",
            DescriptionEn = "Ultra-clean translucent floating bars with minimal chrome.",
            DescriptionDe = "Ultraklare, schwebende transparente Leisten mit minimalem Rahmen.",
            AccentColor = "#38bdf8",
            BackgroundHex = "#090e18",
            BorderColor = "#1e293b",
            TextColor = "#e2e8f0",
            Opacity = 0.72,
            BorderRadius = 14,
            BarStyle = "minimal",
            GlowEffect = false
        },
        new()
        {
            Id = "neon",
            Name = "NEON",
            DescriptionEn = "High-contrast cyber cyan edge glow for instant readability.",
            DescriptionDe = "Kontrastreiches Cyan-Neonleuchten für sofortige Lesbarkeit im Kampf.",
            AccentColor = "#22d3ee",
            BackgroundHex = "#060914",
            BorderColor = "#06b6d4",
            TextColor = "#ecfeff",
            Opacity = 0.84,
            BorderRadius = 10,
            BarStyle = "gradient",
            GlowEffect = true
        },
        new()
        {
            Id = "carbon",
            Name = "CARBON",
            DescriptionEn = "Tactical matte carbon panels with sharp edges and solid bars.",
            DescriptionDe = "Taktische matte Carbon-Panels mit klaren Kanten und soliden Balken.",
            AccentColor = "#94a3b8",
            BackgroundHex = "#111318",
            BorderColor = "#3f3f46",
            TextColor = "#f4f4f5",
            Opacity = 0.92,
            BorderRadius = 4,
            BarStyle = "solid",
            GlowEffect = false
        },
        new()
        {
            Id = "tide",
            Name = "Tide",
            DescriptionEn = "Calm deep-sea teal glass inspired by Submerged Life Temple.",
            DescriptionDe = "Ruhiges Tiefsee-Türkis inspiriert vom Submerged Life Temple.",
            AccentColor = "#14b8a6",
            BackgroundHex = "#071419",
            BorderColor = "#0f766e",
            TextColor = "#ccfbf1",
            Opacity = 0.82,
            BorderRadius = 12,
            BarStyle = "gradient",
            GlowEffect = false
        },
        new()
        {
            Id = "iris",
            Name = "Iris",
            DescriptionEn = "Vibrant Abyss violet aesthetic with soft arcane aura.",
            DescriptionDe = "Leuchtendes Abyss-Violett mit sanfter arkaner Aura.",
            AccentColor = "#a855f7",
            BackgroundHex = "#10091c",
            BorderColor = "#7e22ce",
            TextColor = "#f3e8ff",
            Opacity = 0.85,
            BorderRadius = 12,
            BarStyle = "gradient",
            GlowEffect = true
        },
        new()
        {
            Id = "gilded",
            Name = "GILDED",
            DescriptionEn = "Regal gilded amber & dark bronze showcase theme.",
            DescriptionDe = "Edles vergoldetes Bernstein- & Dunkelbronze-Design.",
            AccentColor = "#f59e0b",
            BackgroundHex = "#141008",
            BorderColor = "#d97706",
            TextColor = "#fffbeb",
            Opacity = 0.90,
            BorderRadius = 8,
            BarStyle = "gradient",
            GlowEffect = true
        }
    };

    public static List<OverlayWidgetCategoryDto> BuildWidgetCategories() => new()
    {
        new()
        {
            Id = "combat",
            NameEn = "Combat",
            NameDe = "Kampf",
            Widgets = new()
            {
                W("action-bars", "combat", "Action Bars", "Aktionsleisten", "Track core skill cooldowns & proc readiness.", "Kern-Skill-Abklingzeiten & Proc-Bereitschaft.", "⚡", 660, 890, 600, 72, false, 8, false,
                    Opts(("showKeybinds", "true"), ("showCooldownNumbers", "true"), ("highlightProcs", "true"), ("slotCount", "8"))),
                W("class-stacks", "combat", "Class Stacks", "Klassen-Stacks", "Display class resource gauges & buff stacks.", "Klassen-Ressourcen & Buff-Stacks anzeigen.", "💠", 860, 740, 220, 56, false, 5, false,
                    Opts(("showLabels", "true"), ("pulseAtMax", "true"), ("orientation", "horizontal"))),
                W("damage-meter", "combat", "Damage Meter", "Schadensanzeige", "Live party DPS/HPS meter with real Aion 2 Class Icons.", "Live-Gruppen-DPS/HPS mit echten Aion-2-Klassen-Icons.", "📊", 24, 120, 360, 260, true, 6, true,
                    Opts(("showHps", "true"), ("showCrit", "true"), ("showMultiHit", "true"), ("showTotal", "true"), ("barStyle", "gradient"), ("showClassIcons", "true"), ("showBossHp", "true"))),
                W("damage-numbers", "combat", "Damage Numbers", "Schadenszahlen", "Compact scrolling crit & multi-hit combat numbers.", "Kompakte Krit- & Multi-Hit-Schadenszahlen.", "💥", 1040, 440, 240, 150, false, 6, false,
                    Opts(("critOnly", "false"), ("showSkillName", "true"), ("showMultiHitBadge", "true"), ("minDamage", "0"))),
                W("damage-taken", "combat", "Damage Taken", "Erlittener Schaden", "Incoming boss & PvP damage breakdown.", "Eingehender Boss- & PvP-Schaden.", "🛡️", 24, 400, 320, 150, false, 5, true,
                    Opts(("showSourceName", "true"), ("showDps", "true"), ("highlightSpikes", "true"))),
                W("death-recap", "combat", "Death Recap", "Todesübersicht", "Last 5 hits before death with skill names.", "Letzte 5 Treffer vor dem Tod mit Skill-Namen.", "💀", 760, 300, 400, 190, false, 5, true,
                    Opts(("showTimestamps", "true"), ("showKillingBlow", "true"), ("autoShowOnDeath", "true"))),
                W("loss-of-control", "combat", "Loss of Control", "Kontrollverlust", "Instant alert bar for Stumble, Stun, Fear & Silence.", "Sofort-Warnleiste bei Stumble, Stun, Fear & Stille.", "⛓️", 780, 380, 360, 62, false, 3, false,
                    Opts(("showRemainingBar", "true"), ("soundAlert", "false"), ("showSkillSource", "true"))),
                W("pvp-hud", "combat", "PvP HUD", "PvP-HUD", "Live Abyss session K/D, AP/hr & Arena match tracker.", "Live-Abyss-Session K/D, AP/h & Arena-Match-Tracker.", "⚔️", 24, 570, 320, 136, false, 4, true,
                    Opts(("showKdRatio", "true"), ("showApPerHour", "true"), ("showArenaMatch", "true"), ("showAutoDetectBadge", "true"))),
                W("skill-popups", "combat", "Skill Popups", "Skill-Popups", "Highlight major Theostone procs & burst cooldowns.", "Wichtige Theostone-Procs & Burst-Cooldowns hervorheben.", "✨", 820, 660, 280, 60, false, 4, false,
                    Opts(("showTheostoneProcs", "true"), ("showBurstCooldowns", "true"), ("durationMs", "2500"))),
                W("training-dummy", "combat", "Training Dummy", "Trainingspuppe", "Dedicated parse timer & dummy benchmark delta.", "Parse-Timer & Trainingspuppen-Benchmark.", "🎯", 410, 120, 260, 128, false, 4, true,
                    Opts(("showTargetDps", "true"), ("showCritRate", "true"), ("autoResetSeconds", "10")))
            }
        },
        new()
        {
            Id = "health-party",
            NameEn = "Health and party",
            NameDe = "Leben & Gruppe",
            Widgets = new()
            {
                W("boss-health", "health-party", "Boss Health", "Boss-Lebensleiste", "Encounter boss HP bar with phase markers (75/50/25%).", "Boss-HP-Leiste mit Phasenmarkierungen (75/50/25%).", "👹", 680, 112, 560, 56, true, 1, false,
                    Opts(("showPhaseMarkers", "true"), ("showExactHp", "true"), ("showPercent", "true"), ("barColor", "#ef4444"))),
                W("buffs", "health-party", "Buffs", "Buffs", "Active self buffs & party burst durations.", "Aktive Eigen-Buffs & Gruppen-Burst-Laufzeiten.", "🟢", 680, 780, 260, 52, false, 8, false,
                    Opts(("showTimers", "true"), ("onlyLongBuffs", "false"), ("sortByRemaining", "true"))),
                W("debuffs", "health-party", "Debuffs", "Debuffs", "Active debuffs on your character with dispel alerts.", "Aktive Debuffs auf deinem Charakter mit Dispel-Warnung.", "🔴", 980, 780, 260, 52, false, 8, false,
                    Opts(("showTimers", "true"), ("highlightDispellable", "true"), ("sortByRemaining", "true"))),
                W("party-debuffs", "health-party", "Party Debuffs", "Gruppen-Debuffs", "Dispellable raid debuffs (e.g. Ketu's Eclipse Curse).", "Dispellbare Raid-Debuffs (z. B. Ketus Eclipse Curse).", "🧪", 400, 320, 260, 150, false, 6, true,
                    Opts(("dispellableOnly", "true"), ("showMemberName", "true"), ("urgentFlash", "true"))),
                W("party-frames", "health-party", "Party Frames", "Gruppenfenster", "Compact party HP & class status bars.", "Kompakte Gruppen-HP- & Klassenstatus-Leisten.", "👥", 400, 490, 260, 210, false, 6, true,
                    Opts(("showClassIcons", "true"), ("showHpPercent", "true"), ("showRoleBadge", "true"))),
                W("player-health", "health-party", "Player Health", "Spieler-HP", "Clean player HP & shield bar.", "Klare Spieler-HP- & Schildleiste.", "❤️", 680, 836, 260, 38, false, 1, false,
                    Opts(("showExactNumbers", "true"), ("showShieldBar", "true"), ("lowHpWarnPct", "30"))),
                W("player-stamina", "health-party", "Player Stamina", "Spieler-Ausdauer", "Dodge & sprint stamina bar.", "Ausweich- & Sprint-Ausdauerleiste.", "🟡", 980, 836, 260, 38, false, 1, false,
                    Opts(("showPercent", "true"), ("showMpBar", "true"), ("lowStaminaWarnPct", "25"))),
                W("target-buffs", "health-party", "Target Buffs", "Ziel-Buffs", "Active buffs on current enemy or boss target.", "Aktive Buffs auf aktuellem Gegner oder Boss.", "🔷", 1040, 180, 240, 48, false, 6, false,
                    Opts(("showTimers", "true"), ("highlightStealable", "true"))),
                W("target-debuffs", "health-party", "Target Debuffs", "Ziel-Debuffs", "Armor Break, Bleed & raid debuffs on target.", "Rüstungsbruch, Blutung & Raid-Debuffs am Ziel.", "🔥", 680, 180, 320, 48, false, 6, false,
                    Opts(("showTimers", "true"), ("ownDebuffsFirst", "true"))),
                W("target-health", "health-party", "Target Health", "Ziel-HP", "Current target HP bar & exact remaining health.", "Aktuelle Ziel-HP-Leiste & verbleibendes Leben.", "🎯", 680, 232, 420, 46, false, 1, false,
                    Opts(("showExactHp", "true"), ("showPercent", "true"), ("showClassColor", "true"))),
                W("target-player", "health-party", "Target Player", "Zielspieler", "Inspect card for targeted ally or hostile player.", "Schnellinfo zu anvisiertem Spieler (Klasse/CP).", "👤", 1120, 232, 280, 68, false, 1, false,
                    Opts(("showCombatPower", "true"), ("showGearScore", "true"), ("showServer", "true"), ("showClassIcon", "true")))
            }
        },
        new()
        {
            Id = "world-travel",
            NameEn = "World and travel",
            NameDe = "Welt & Reise",
            Widgets = new()
            {
                W("event-alerts", "world-travel", "Event Alerts", "Event-Alarme", "Standalone live countdown strip for Shugo Festival & Sieges (separate from DPS!).", "Eigenständige Event-Countdown-Leiste für Shugo & Sieges (getrennt vom DPS!).", "🔔", 760, 36, 400, 66, true, 3, false,
                    Opts(("leadMinutes", "5"), ("voiceAlerts", "true"), ("favoritesOnly", "false"), ("showUrgentPulse", "true"))),
                W("flight-time", "world-travel", "Flight Time", "Flugzeit", "Abyss remaining flight timer & warning pulse.", "Verbleibende Abyss-Flugzeit & Warnpuls.", "🪽", 900, 610, 150, 44, false, 1, false,
                    Opts(("warnSeconds", "20"), ("showExactSeconds", "true"), ("pulseOnLow", "true"))),
                W("hidden-cubes", "world-travel", "Hidden Cubes", "Versteckte Würfel", "Nearby hidden cube & feather relic proximity helper.", "Nähe-Anzeige für versteckte Würfel & Relikte.", "🧊", 1540, 560, 340, 96, false, 3, true,
                    Opts(("showKeyCount", "true"), ("soundAlert", "true"), ("showZoneHint", "true"))),
                W("loot-popup", "world-travel", "Loot Popup", "Beute-Popup", "Instant toast for Heroic/Unique drops & Kinah value.", "Sofort-Popup bei Heroic/Unique-Drops & Kinah-Wert.", "🎁", 1540, 680, 340, 110, false, 3, true,
                    Opts(("minRarity", "Unique"), ("showKinahValue", "true"), ("durationMs", "4000"))),
                W("loot-tracker", "world-travel", "Loot Tracker", "Beute-Tracker", "Session loot summary with total Kinah & AP gained.", "Session-Beuteübersicht mit Kinah- & AP-Bilanz.", "💰", 1540, 810, 340, 156, false, 6, true,
                    Opts(("showKinahTotal", "true"), ("showApTotal", "true"), ("groupByRarity", "false"))),
                W("timers", "world-travel", "Timers", "Timer", "Independent World Boss & Field Boss timer panel (separate from Damage Meter!).", "Unabhängiges World- & Field-Boss-Timer-Panel (getrennt vom Damage Meter!).", "⏱️", 1540, 120, 340, 210, true, 6, true,
                    Opts(("favoritesOnly", "true"), ("showFieldBosses", "true"), ("showWorldBosses", "true"), ("voiceAlerts", "true"))),
                W("tracker", "world-travel", "Tracker", "Tracker", "Pinned daily/weekly objective & farm tracker.", "Angepinnter Tages-/Wochen- & Farm-Tracker.", "📌", 1540, 350, 340, 126, false, 5, true,
                    Opts(("showDailyProgress", "true"), ("showWeeklyProgress", "true"), ("hideCompleted", "false"))),
                W("tracker-map", "world-travel", "Tracker Map", "Tracker-Karte", "Compact Reshanta boss & rift minimap widget.", "Kompaktes Reshanta Boss- & Rift-Minimap-Widget.", "🗺️", 1240, 740, 260, 220, false, 6, true,
                    Opts(("showBossSpawns", "true"), ("showRifts", "true"), ("showArtifacts", "true"), ("zoom", "1.0")))
            }
        },
        new()
        {
            Id = "status",
            NameEn = "Status",
            NameDe = "Status",
            Widgets = new()
            {
                W("checklist", "status", "Checklist", "Checkliste", "Active character Daily & Weekly checklist overlay.", "Tages- & Wochen-Checkliste für den aktiven Charakter.", "☑️", 24, 824, 340, 176, false, 6, true,
                    Opts(("cadenceFilter", "all"), ("showResetCountdown", "true"), ("hideCompleted", "false"))),
                W("clock", "status", "Clock", "Uhr", "Local time & UTC server reset clock.", "Ortszeit & UTC-Server-Reset-Uhr.", "🕒", 1590, 18, 144, 38, false, 1, false,
                    Opts(("showUtc", "true"), ("use24Hour", "true"), ("showResetHint", "true"))),
                W("currencies", "status", "Currencies", "Währungen", "Track Kinah, Quna, AP & Empyrean Traces at a glance.", "Kinah, Quna, AP & Empyrean Traces auf einen Blick.", "💎", 1240, 18, 336, 38, false, 4, false,
                    Opts(("showKinah", "true"), ("showQuna", "true"), ("showAp", "true"), ("showEmpyreanTraces", "true"))),
                W("party-check", "status", "Party Check", "Gruppen-Check", "Quick Combat Power & Gear Score check for party members.", "Schnellcheck für Combat Power & Gear Score der Gruppe.", "✅", 400, 720, 260, 146, false, 6, true,
                    Opts(("showCombatPower", "true"), ("showGearScore", "true"), ("minCpWarn", "2500000"))),
                W("ping", "status", "Ping", "Latenz", "Live regional game server latency pill with signal bars.", "Live-Latenz-Anzeige mit Signalbalken zum Spielserver.", "📶", 1740, 18, 152, 38, true, 1, false,
                    Opts(("warnMs", "90"), ("critMs", "150"), ("showBars", "true"), ("showRegion", "true"))),
                W("character-card", "status", "Character Card", "Charakterkarte", "Compact synced character banner (Class Icon, Level, Server, CP, GS).", "Kompaktes synchronisiertes Charakter-Banner (Klassen-Icon, Stufe, Server, CP, GS).", "🪪", 24, 24, 390, 74, true, 1, false,
                    Opts(("showClassIcon", "true"), ("showCombatPower", "true"), ("showGearScore", "true"), ("showPing", "true"), ("showServer", "true")))
            }
        }
    };

    private static Dictionary<string, string> Opts(params (string Key, string Value)[] pairs)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in pairs)
            dict[k] = v;
        return dict;
    }

    private static OverlayWidgetDefinitionDto W(
        string id,
        string catId,
        string nameEn,
        string nameDe,
        string descEn,
        string descDe,
        string icon,
        int x,
        int y,
        int w,
        int h,
        bool enabled,
        int defaultMaxItems = 6,
        bool defaultShowHeader = true,
        Dictionary<string, string>? defaultOptions = null) => new()
    {
        Id = id,
        CategoryId = catId,
        NameEn = nameEn,
        NameDe = nameDe,
        DescriptionEn = descEn,
        DescriptionDe = descDe,
        Icon = icon,
        DefaultX = x,
        DefaultY = y,
        DefaultW = w,
        DefaultH = h,
        BaseW = w,
        BaseH = h,
        DefaultMaxItems = defaultMaxItems,
        DefaultShowHeader = defaultShowHeader,
        DefaultEnabled = enabled,
        Resizable = true,
        DefaultOptions = defaultOptions ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    };

    // ==================== LEGACY PRESETS & SHARE CODES (100% BACKWARDS-COMPATIBLE) ====================

    public List<OverlayLayoutPreset> GetLayouts()
    {
        var list = _store.GetOverlayLayouts();
        bool changed = false;
        foreach (var preset in list)
        {
            preset.Overlay ??= new OverlaySettings();
            if (string.IsNullOrWhiteSpace(preset.ShareCode) || !preset.ShareCode.StartsWith(ShareCodePrefix, StringComparison.Ordinal))
            {
                preset.ShareCode = EncodeShareCode(preset);
                changed = true;
            }
        }
        if (changed)
            _store.SaveOverlayLayouts(list);
        return list;
    }

    public OverlayLayoutPreset CreateLayout(OverlayLayoutPreset preset)
    {
        preset.Id = string.IsNullOrWhiteSpace(preset.Id)
            ? "ovl-" + Guid.NewGuid().ToString("N")[..8]
            : preset.Id.Trim();
        preset.Name = string.IsNullOrWhiteSpace(preset.Name) ? "Custom Overlay" : preset.Name.Trim();
        preset.Author = string.IsNullOrWhiteSpace(preset.Author) ? "Custom" : preset.Author.Trim();
        preset.AccentColor = string.IsNullOrWhiteSpace(preset.AccentColor) ? "#6366f1" : preset.AccentColor.Trim();
        preset.Overlay ??= _store.GetSettings().Overlay ?? new OverlaySettings();
        preset.Overlay.ActiveLayoutId = preset.Id;
        preset.ShareCode = EncodeShareCode(preset);

        _store.Update("overlay-layouts.json", ConfigStore.CreateDefaultOverlayLayouts, list =>
        {
            list.Add(preset);
            return list;
        });

        return preset;
    }

    public OverlayLayoutPreset? UpdateLayout(string id, OverlayLayoutPreset updated)
    {
        OverlayLayoutPreset? saved = null;
        _store.Update("overlay-layouts.json", ConfigStore.CreateDefaultOverlayLayouts, list =>
        {
            var idx = list.FindIndex(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                updated.Id = list[idx].Id;
                updated.Name = string.IsNullOrWhiteSpace(updated.Name) ? list[idx].Name : updated.Name.Trim();
                updated.Author = string.IsNullOrWhiteSpace(updated.Author) ? list[idx].Author : updated.Author.Trim();
                updated.AccentColor = string.IsNullOrWhiteSpace(updated.AccentColor) ? "#6366f1" : updated.AccentColor.Trim();
                updated.Overlay ??= new OverlaySettings();
                updated.Overlay.ActiveLayoutId = updated.Id;
                updated.ShareCode = EncodeShareCode(updated);
                list[idx] = updated;
                saved = updated;
            }
            return list;
        });

        if (saved is not null)
        {
            var settings = _store.GetSettings();
            if (string.Equals(settings.Overlay.ActiveLayoutId, saved.Id, StringComparison.OrdinalIgnoreCase))
            {
                ApplyOverlayToSettings(settings, saved);
                _store.SaveSettings(settings);
            }
        }

        return saved;
    }

    public bool DeleteLayout(string id)
    {
        bool deleted = false;
        _store.Update("overlay-layouts.json", ConfigStore.CreateDefaultOverlayLayouts, list =>
        {
            deleted = list.RemoveAll(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;
            return list;
        });
        return deleted;
    }

    public OverlayLayoutPreset? ActivateLayout(string id)
    {
        var list = GetLayouts();
        var match = list.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            return null;

        var settings = _store.GetSettings();
        ApplyOverlayToSettings(settings, match);
        _store.SaveSettings(settings);
        return match;
    }

    public (bool Ok, string? Error, OverlayLayoutPreset? Layout) ImportShareCode(string? rawCode)
    {
        var code = (rawCode ?? "").Trim();
        if (code.StartsWith(WidgetShareCodePrefix, StringComparison.OrdinalIgnoreCase))
        {
            var (ok, err, wLayout) = ImportWidgetShareCode(code);
            if (!ok || wLayout is null)
                return (false, err, null);

            var syncedSettings = _store.GetSettings().Overlay ?? new OverlaySettings();
            var created = CreateLayout(new OverlayLayoutPreset
            {
                Name = $"Imported ({wLayout.StylePreset})",
                Author = "Community",
                Description = $"Imported 4-category widget layout ({wLayout.Widgets.Count(w => w.Enabled)} active widgets).",
                AccentColor = BuildStylePresets().FirstOrDefault(p => p.Name.Equals(wLayout.StylePreset, StringComparison.OrdinalIgnoreCase))?.AccentColor ?? "#6366f1",
                Overlay = syncedSettings
            });
            return (true, null, created);
        }

        if (string.IsNullOrWhiteSpace(code) || !code.StartsWith(ShareCodePrefix, StringComparison.OrdinalIgnoreCase))
            return (false, "Invalid share code: must start with 'A2OV-' or 'A2WL-'.", null);

        try
        {
            var b64 = code[ShareCodePrefix.Length..].Trim();
            var bytes = Convert.FromBase64String(b64);
            var json = Encoding.UTF8.GetString(bytes);
            var payload = JsonSerializer.Deserialize<ShareCodePayload>(json, CompactJson);
            if (payload is null || payload.Overlay is null)
                return (false, "Share code did not contain valid overlay data.", null);

            var imported = new OverlayLayoutPreset
            {
                Id = "ovl-" + Guid.NewGuid().ToString("N")[..8],
                Name = string.IsNullOrWhiteSpace(payload.Name) ? "Imported Layout" : payload.Name.Trim(),
                Author = string.IsNullOrWhiteSpace(payload.Author) ? "Community" : payload.Author.Trim(),
                Description = payload.Description ?? "Overlay layout imported via A2OV share code.",
                AccentColor = string.IsNullOrWhiteSpace(payload.AccentColor) ? "#6366f1" : payload.AccentColor.Trim(),
                Overlay = payload.Overlay
            };
            imported.Overlay.ActiveLayoutId = imported.Id;
            imported.ShareCode = EncodeShareCode(imported);

            _store.Update("overlay-layouts.json", ConfigStore.CreateDefaultOverlayLayouts, list =>
            {
                list.Add(imported);
                return list;
            });

            return (true, null, imported);
        }
        catch (Exception ex)
        {
            return (false, $"Failed to decode share code: {ex.Message}", null);
        }
    }

    public static string EncodeShareCode(OverlayLayoutPreset preset)
    {
        var payload = new ShareCodePayload
        {
            Name = preset.Name,
            Author = preset.Author,
            Description = preset.Description,
            AccentColor = preset.AccentColor,
            Overlay = preset.Overlay ?? new OverlaySettings()
        };
        var json = JsonSerializer.Serialize(payload, CompactJson);
        return ShareCodePrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    private static void ApplyOverlayToSettings(UserSettings settings, OverlayLayoutPreset layout)
    {
        var prev = settings.Overlay ?? new OverlaySettings();
        var src = layout.Overlay ?? new OverlaySettings();
        settings.Overlay = new OverlaySettings
        {
            Enabled = src.Enabled,
            ClickThrough = src.ClickThrough,
            AlwaysOnTop = src.AlwaysOnTop,
            PosX = src.PosX,
            PosY = src.PosY,
            Width = src.Width,
            Opacity = src.Opacity,
            Scale = src.Scale,
            MaxRows = src.MaxRows,
            ShowDpsModule = src.ShowDpsModule,
            ShowTimerModule = src.ShowTimerModule,
            ShowHpsColumn = src.ShowHpsColumn,
            ShowCritColumn = src.ShowCritColumn,
            ShowTotalColumn = src.ShowTotalColumn,
            ShowClassBadge = src.ShowClassBadge,
            BarStyle = src.BarStyle,
            BackgroundHex = src.BackgroundHex,
            AutoHideMode = src.AutoHideMode,
            MenuFadeOpacity = src.MenuFadeOpacity,
            ShowFavoriteTimersOnly = src.ShowFavoriteTimersOnly,
            ShowShopAdvisorModule = false,
            ShowSkillIcons = src.ShowSkillIcons,
            ActiveLayoutId = layout.Id,
            UpdateRateMs = src.UpdateRateMs > 0 ? src.UpdateRateMs : prev.UpdateRateMs,
            SnapToGrid = src.SnapToGrid,
            ShowGameButton = src.ShowGameButton,
            StylePreset = !string.IsNullOrWhiteSpace(src.StylePreset) ? src.StylePreset : prev.StylePreset,
            MonitorIndex = src.MonitorIndex > 0 ? src.MonitorIndex : prev.MonitorIndex,
            HotkeyControls = !string.IsNullOrWhiteSpace(src.HotkeyControls) ? src.HotkeyControls : prev.HotkeyControls,
            Widgets = FilterValidOverlayWidgets(src.Widgets is { Count: > 0 } ? src.Widgets : (prev.Widgets ?? new()))
        };
    }

    private static Dictionary<string, OverlayWidgetStateDto> FilterValidOverlayWidgets(
        Dictionary<string, OverlayWidgetStateDto> source)
    {
        var validIds = BuildWidgetCategories()
            .SelectMany(c => c.Widgets)
            .Select(w => w.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var filtered = new Dictionary<string, OverlayWidgetStateDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in source)
        {
            if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value is not null && validIds.Contains(kv.Key))
                filtered[kv.Key] = kv.Value;
        }
        return filtered;
    }

    private sealed class ShareCodePayload
    {
        public string Name { get; set; } = "";
        public string Author { get; set; } = "";
        public string Description { get; set; } = "";
        public string AccentColor { get; set; } = "#6366f1";
        public OverlaySettings? Overlay { get; set; }
    }
}

}
