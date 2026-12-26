using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Serves rich, accurate, bilingual (DE &amp; EN) AetherLog patch notes for v7.21.0 down to v7.9.0,
/// optionally enriched with live GitHub Releases metadata from polearmstrong/AetherLog (15-min cache,
/// graceful offline fallback).
/// </summary>
public sealed class ChangelogService : IDisposable
{
    public const string CurrentVersion = "7.21.0";
    public const string GitHubOwner = "polearmstrong";
    public const string GitHubRepo = "AetherLog";
    private const string GitHubReleasesApiUrl = $"https://api.github.com/repos/{GitHubOwner}/{GitHubRepo}/releases?per_page=15";
    private const string GitHubReleasesPageUrl = $"https://github.com/{GitHubOwner}/{GitHubRepo}/releases";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);

    private readonly HttpClient _http;
    private readonly SemaphoreSlim _syncGate = new(1, 1);

    private DateTimeOffset _lastGitHubFetchUtc = DateTimeOffset.MinValue;
    private List<GitHubReleaseMeta> _cachedGitHubReleases = [];
    private bool _githubSynced;
    private bool _disposed;

    public ChangelogService()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(5)
        };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AetherLog", CurrentVersion));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    public async Task<object> GetChangelogAsync(string? lang, CancellationToken ct = default)
    {
        var isEn = NormalizeLang(lang) == "en";
        var githubReleases = await GetGitHubReleasesCachedAsync(ct).ConfigureAwait(false);
        var githubByTag = githubReleases
            .Where(r => !string.IsNullOrWhiteSpace(r.TagName))
            .GroupBy(r => NormalizeVersionTag(r.TagName), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var curated = BuildCuratedReleases(isEn);
        var merged = new List<ChangelogReleaseDto>(curated.Count + 4);
        var seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rel in curated)
        {
            var tagKey = NormalizeVersionTag(rel.Tag);
            seenTags.Add(tagKey);

            if (githubByTag.TryGetValue(tagKey, out var gh))
            {
                if (!string.IsNullOrWhiteSpace(gh.PublishedDate))
                    rel.ReleaseDate = gh.PublishedDate;
                if (!string.IsNullOrWhiteSpace(gh.HtmlUrl))
                    rel.ReleaseUrl = gh.HtmlUrl;
                rel.Source = "curated+github";
            }

            merged.Add(rel);
        }

        // Optionally merge any newer or extra published GitHub releases not already curated
        foreach (var gh in githubReleases)
        {
            var tagKey = NormalizeVersionTag(gh.TagName);
            if (string.IsNullOrWhiteSpace(tagKey) || seenTags.Contains(tagKey))
                continue;

            var parsed = ParseGitHubRelease(gh, isEn);
            if (parsed is not null)
            {
                seenTags.Add(tagKey);
                merged.Add(parsed);
            }
        }

        merged.Sort((a, b) => CompareSemVerDesc(a.Version, b.Version));

        for (var i = 0; i < merged.Count; i++)
        {
            merged[i].IsLatest = i == 0;
        }

        return new
        {
            currentVersion = CurrentVersion,
            language = isEn ? "en" : "de",
            githubReleasesUrl = GitHubReleasesPageUrl,
            githubSynced = _githubSynced,
            lastSyncedUtc = _lastGitHubFetchUtc == DateTimeOffset.MinValue
                ? (string?)null
                : _lastGitHubFetchUtc.UtcDateTime.ToString("O"),
            releases = merged
        };
    }

    private async Task<List<GitHubReleaseMeta>> GetGitHubReleasesCachedAsync(CancellationToken ct)
    {
        if (DateTimeOffset.UtcNow - _lastGitHubFetchUtc < CacheDuration && _lastGitHubFetchUtc != DateTimeOffset.MinValue)
        {
            return _cachedGitHubReleases;
        }

        await _syncGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (DateTimeOffset.UtcNow - _lastGitHubFetchUtc < CacheDuration && _lastGitHubFetchUtc != DateTimeOffset.MinValue)
            {
                return _cachedGitHubReleases;
            }

            using var req = new HttpRequestMessage(HttpMethod.Get, GitHubReleasesApiUrl);
            using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            if (res.IsSuccessStatusCode)
            {
                await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);

                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    var list = new List<GitHubReleaseMeta>();
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        if (el.TryGetProperty("draft", out var draftProp) && draftProp.ValueKind == JsonValueKind.True)
                            continue;

                        var tag = el.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "" : "";
                        var name = el.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? "" : "";
                        var htmlUrl = el.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() ?? "" : "";
                        var body = el.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() ?? "" : "";
                        var publishedAt = el.TryGetProperty("published_at", out var pubProp) ? pubProp.GetString() ?? "" : "";

                        var publishedDate = "";
                        if (DateTimeOffset.TryParse(publishedAt, out var dt))
                            publishedDate = dt.UtcDateTime.ToString("yyyy-MM-dd");

                        if (!string.IsNullOrWhiteSpace(tag))
                        {
                            list.Add(new GitHubReleaseMeta(tag.Trim(), name.Trim(), htmlUrl.Trim(), body, publishedDate));
                        }
                    }

                    _cachedGitHubReleases = list;
                    _githubSynced = true;
                    _lastGitHubFetchUtc = DateTimeOffset.UtcNow;
                    return _cachedGitHubReleases;
                }
            }

            // Cache the failed/rate-limited attempt briefly by recording timestamp so offline mode stays snappy
            _lastGitHubFetchUtc = DateTimeOffset.UtcNow;
            return _cachedGitHubReleases;
        }
        catch
        {
            _lastGitHubFetchUtc = DateTimeOffset.UtcNow;
            return _cachedGitHubReleases;
        }
        finally
        {
            _syncGate.Release();
        }
    }

    private static string NormalizeLang(string? lang)
    {
        var raw = (lang ?? "de").Trim().ToLowerInvariant();
        return raw.StartsWith("en", StringComparison.Ordinal) ? "en" : "de";
    }

    private static string NormalizeVersionTag(string? tag)
    {
        var clean = (tag ?? "").Trim();
        if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            clean = clean[1..];
        var parts = clean.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2)
            return $"{parts[0]}.{parts[1]}.0";
        return clean;
    }

    private static int CompareSemVerDesc(string a, string b)
    {
        var va = ParseVersionTuple(a);
        var vb = ParseVersionTuple(b);
        var cmp = vb.Major.CompareTo(va.Major);
        if (cmp != 0) return cmp;
        cmp = vb.Minor.CompareTo(va.Minor);
        if (cmp != 0) return cmp;
        return vb.Patch.CompareTo(va.Patch);
    }

    private static (int Major, int Minor, int Patch) ParseVersionTuple(string? ver)
    {
        var clean = NormalizeVersionTag(ver);
        var m = Regex.Match(clean, @"^(\d+)\.(\d+)(?:\.(\d+))?");
        if (!m.Success) return (0, 0, 0);
        int.TryParse(m.Groups[1].Value, out var maj);
        int.TryParse(m.Groups[2].Value, out var min);
        int.TryParse(m.Groups[3].Value, out var pat);
        return (maj, min, pat);
    }

    private static ChangelogReleaseDto? ParseGitHubRelease(GitHubReleaseMeta gh, bool isEn)
    {
        var version = NormalizeVersionTag(gh.TagName);
        if (string.IsNullOrWhiteSpace(version) || !char.IsDigit(version[0]))
            return null;

        var features = new List<string>();
        var fixes = new List<string>();
        var uiAssets = new List<string>();

        var section = "features";
        foreach (var rawLine in (gh.Body ?? "").Split('\n'))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.StartsWith('#'))
            {
                var lower = line.ToLowerInvariant();
                if (lower.Contains("fix") || lower.Contains("bug") || lower.Contains("behoben"))
                    section = "fixes";
                else if (lower.Contains("ui") || lower.Contains("asset") || lower.Contains("icon") || lower.Contains("style") || lower.Contains("visual"))
                    section = "ui";
                else
                    section = "features";
                continue;
            }

            if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
            {
                var text = line[2..].Trim();
                if (string.IsNullOrWhiteSpace(text)) continue;

                var target = section;
                var lowerText = text.ToLowerInvariant();
                if (target == "features" && (lowerText.StartsWith("fix") || lowerText.Contains("fixed ") || lowerText.Contains("behoben")))
                    target = "fixes";

                if (target == "fixes") fixes.Add(text);
                else if (target == "ui") uiAssets.Add(text);
                else features.Add(text);
            }
        }

        if (features.Count == 0 && fixes.Count == 0 && uiAssets.Count == 0)
        {
            features.Add(isEn
                ? $"Published GitHub release {gh.TagName}."
                : $"GitHub-Release {gh.TagName} veröffentlicht.");
        }

        return BuildReleaseDto(
            version: version,
            tag: gh.TagName.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? gh.TagName : $"v{version}",
            releaseDate: string.IsNullOrWhiteSpace(gh.PublishedDate) ? DateTime.UtcNow.ToString("yyyy-MM-dd") : gh.PublishedDate,
            title: string.IsNullOrWhiteSpace(gh.Name) ? $"AetherLog v{version}" : gh.Name,
            summary: isEn
                ? $"Synced directly from GitHub Releases ({GitHubOwner}/{GitHubRepo})."
                : $"Direkt aus GitHub Releases ({GitHubOwner}/{GitHubRepo}) synchronisiert.",
            releaseUrl: string.IsNullOrWhiteSpace(gh.HtmlUrl) ? $"{GitHubReleasesPageUrl}/tag/v{version}" : gh.HtmlUrl,
            source: "github",
            features: features,
            fixes: fixes,
            uiAssets: uiAssets);
    }

    private static List<ChangelogReleaseDto> BuildCuratedReleases(bool isEn)
    {
        return
        [
            BuildReleaseDto(
                version: "7.21.0",
                tag: "v7.21.0",
                releaseDate: "2026-04-15",
                title: isEn
                    ? "Game-Only Overlay Auto-Hide, Full HUD Audit, Richer Home Dashboard & Armory/Soul Binding Polish"
                    : "Game-Only Overlay Auto-Hide, vollständiges HUD-Audit, optimiertes Home-Dashboard & Armory-/Soul-Binding-Feinschliff",
                summary: isEn
                    ? "Stability, immersion, and polish update: the in-game HUD overlay now automatically hides on Alt-Tab and reappears exclusively over Aion 2 with zero focus steal, backed by a full overlay widget audit, a balanced Home Dashboard with live combat stats & recent boss kills, live type-to-search Deep Compare pickers, and authentic PlayNC icons across Soul Binding & Checklists."
                    : "Stabilitäts-, Immersions- und Feinschliff-Update: Das In-Game-HUD-Overlay blendet bei Alt-Tab automatisch aus und erscheint ausschließlich über Aion 2 ohne Fokus-Klau — begleitet von einem vollständigen Overlay-Widget-Audit, einem ausgewogenen Home-Dashboard mit Live-Kampfwerten & aktuellen Boss-Kills, Live-Suchfeldern im Armory-Tiefenvergleich und authentischen PlayNC-Icons in Soul Binding & Checklisten.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.21.0",
                source: "curated",
                features: isEn
                    ? [
                        "Game-Only Overlay Auto-Hide (Alt-Tab Guard): the native HUD overlay automatically displays only while Aion 2 is in the foreground, hides immediately on Alt-Tab, and returns instantly when tabbing back into the game — with zero focus steal or flicker.",
                        "Cleaner Home Dashboard: eliminated the empty space beside the User Card by adding live Core Combat Stats, Daevanion/Arcana progress, and recent Boss Kills with authentic PlayNC boss portraits.",
                        "Armory Deep Compare Live Pickers: added instant type-to-search character pickers for both left and right sides of Deep Compare so you can compare any two characters without leaving the view.",
                        "Exclusive Owner Badge: displays a dedicated Owner badge in Armory for Polearmstark (Lumiel · EU)."
                    ]
                    : [
                        "Game-Only Overlay Auto-Hide (Alt-Tab-Schutz): Das In-Game-HUD-Overlay wird automatisch nur angezeigt, solange Aion 2 im Vordergrund aktiv ist, blendet bei Alt-Tab sofort aus und kehrt beim Zurückwechseln ins Spiel ohne Fokus-Klau oder Flackern sofort zurück.",
                        "Aufgeräumtes Home-Dashboard: Der leere Bereich neben der Benutzerkarte wurde durch Live-Kernkampfwerte, Daevanion-/Arkana-Fortschritt und aktuelle Boss-Kills mit authentischen PlayNC-Boss-Porträts ersetzt.",
                        "Armory-Tiefenvergleich mit Live-Suchfeldern: Beide Seiten im Deep Compare verfügen nun über direkte Type-to-Search-Charakterauswahl für sofortige Vergleiche.",
                        "Exklusives Owner-Badge: Zeigt im Armory ein eigenes Owner-Badge für Polearmstark (Lumiel · EU)."
                    ],
                fixes: isEn
                    ? [
                        "Full Overlay Bug & Widget Audit: fixed widget bindings, live data updates, and visibility consistency across all HUD modules while keeping zero-FPS-drop performance.",
                        "Removed the duplicate Compare button from the Armory header for a cleaner toolbar."
                    ]
                    : [
                        "Vollständiges Overlay-Bug- & Widget-Audit: Widget-Bindungen, Live-Datenupdates und Sichtbarkeits-Konsistenz über alle HUD-Module hinweg korrigiert — bei konstanter Zero-FPS-Drop-Performance.",
                        "Doppelten Vergleichen-Button aus dem Armory-Header entfernt."
                    ],
                uiAssets: isEn
                    ? [
                        "Authentic PlayNC item & slot icons rendered across the Soul Binding Piece Table and BiS recommendation cards.",
                        "Authentic in-game checklist icons and PlayNC boss portraits integrated into the refreshed Home Dashboard."
                    ]
                    : [
                        "Authentische PlayNC-Item- & Slot-Icons in der Soul-Binding-Ausrüstungstabelle und den BiS-Karten.",
                        "Authentische In-Game-Checklisten-Icons und PlayNC-Boss-Porträts im überarbeiteten Home-Dashboard."
                    ]),

            BuildReleaseDto(
                version: "7.20.0",
                tag: "v7.20.0",
                releaseDate: "2026-04-14",
                title: isEn
                    ? "Topbar Quick Actions, Back/Forward Navigation, Guided Setup Wizard, Custom Keybinds, Armory Multi-Tabs & Instance DPS Rankings"
                    : "Topbar-Schnellaktionen, Zurück/Vorwärts-Navigation, Grundeinstellungen-Assistent, eigene Keybinds, Armory-Multi-Tabs & Instanz-DPS-Rankings",
                summary: isEn
                    ? "Major usability & workflow upgrade: Quick Actions move into a sleek collapsible Topbar dropdown, real Back/Forward history navigation (with mouse button & customizable hotkey support), an interactive post-tour Initial Setup Wizard, customizable app & overlay keybinds, Armory multi-tab browsing with deep comparison, and Instance/Boss DPS Rankings."
                    : "Großes Usability- & Workflow-Update: Schnellaktionen wandern in ein aufklappbares Topbar-Menü, echte Zurück/Vorwärts-Historie (inkl. Maustasten & anpassbarem Hotkey), ein interaktiver Grundeinstellungen-Assistent direkt nach der Tour, anpassbare App- & Overlay-Keybinds, Armory-Multi-Tabs mit Tiefenvergleich sowie Instanz- & Boss-DPS-Rankings.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.20.0",
                source: "curated",
                features: isEn
                    ? [
                        "Collapsible Topbar Quick Actions (⚡ Actions ▾): moved Overlay Edit/Toggle/Lock/Reset, Combat Simulator, and live Timer Voice Volume out of the left sidebar into a clean floating Topbar popover.",
                        "Automatic Back & Forward Navigation (← / →): real 40-entry navigation history stack supporting view switches, Armory character jumps, Mouse Buttons 3/4, and customizable Back hotkey (Alt+Left default).",
                        "Interactive Initial Setup Wizard: launches right after the Guided Tour (and anytime from the Welcome modal or Settings) to configure Language, Region, Timer Audio/Volume/Lead Time, Overlay Spawn Pop-ups, and Auto-Start Npcap in one pass.",
                        "Customizable App Keybind Dispatcher: configure and live-record shortcuts for Quick Search (Ctrl+K), Navigation Back (Alt+Left), Combat Meter Reset (Ctrl+Shift+R), and Overlay controls.",
                        "Armory Multi-Tab Character Bar & Deep Compare: inspect multiple characters in parallel tabs with side-by-side slot-level gear diffs.",
                        "Instance & Boss DPS Rankings API & Leaderboard integration (/api/rankings/dps) with dungeon/boss catalog filtering & DPS Meter attribution.",
                        "Silent Focus-Safe Auto-Updater: downloads & SHA-256 verifies new releases silently in the background, never steals focus or kicks you out of Aion 2, applies updates invisibly on exit (or via background relaunch), and displays a clear non-intrusive in-client update strip only inside AetherLog."
                    ]
                    : [
                        "Aufklappbare Topbar-Schnellaktionen (⚡ Aktionen ▾): Overlay-Edit/Toggle/Lock/Reset, Combat-Simulator und Live-Timer-Lautstärke sind aus der linken Sidebar in ein elegantes Topbar-Menü umgezogen.",
                        "Automatische Zurück- & Vorwärts-Navigation (← / →): echte 40-Schritte-Navigationshistorie für Ansichten & Armory-Charakterwechsel inkl. Maustaste 3/4 und anpassbarem Hotkey (Standard: Alt+←).",
                        "Interaktiver Grundeinstellungen-Assistent: startet direkt nach der Einführungstour (sowie jederzeit im Willkommens-Dialog oder in den Einstellungen) für Sprache, Region, Timer-Audio/Lautstärke/Vorlaufzeit, Overlay-Spawn-Pop-ups und Npcap-Autostart.",
                        "Anpassbare App-Keybinds: eigene Tastenkürzel für Globale Suche (Strg+K), Zurück-Navigation (Alt+←), Kampf-Meter-Reset (Strg+Shift+R) und Overlay-Steuerung.",
                        "Armory-Multi-Tab-Leiste & Tiefenvergleich: mehrere Charaktere parallel in Tabs öffnen und Ausrüstung Slot-für-Slot vergleichen.",
                        "Instanz- & Boss-DPS-Rankings (/api/rankings/dps) mit Dungeon-/Boss-Katalog, Klassenfiltern & DPS-Meter-Kennzeichnung.",
                        "Lautloses Auto-Update ohne Fokus-Klau: lädt & verifiziert neue Releases still im Hintergrund, kickt dich niemals aus dem Aion-2-Spieltab, installiert unbemerkt beim Beenden (oder per Hintergrund-Neustart) und zeigt im Client eine offensichtliche, nicht-penetrante Update-Leiste."
                    ],
                fixes: isEn
                    ? [
                        "Keybind dispatcher automatically pauses while recording a new shortcut in Settings so rebinding never triggers unintended navigation or modals.",
                        "Topbar Quick Actions labels and Timer Volume slider remain fully visible even when the left sidebar is collapsed."
                    ]
                    : [
                        "Der globale Keybind-Dispatcher pausiert automatisch während der Tastenkürzel-Aufnahme in den Einstellungen, sodass beim Umbelegen keine Aktion versehentlich auslöst.",
                        "Beschriftungen und Lautstärke-Regler im Topbar-Schnellaktionen-Menü bleiben auch bei eingeklappter Sidebar vollständig sichtbar."
                    ],
                uiAssets: isEn
                    ? [
                        "Cleaner, uncluttered left sidebar focused purely on your character portrait card and primary module navigation.",
                        "Dynamic Topbar shortcut hint pill and navigation tooltips reflecting your customized keybinds live."
                    ]
                    : [
                        "Aufgeräumte linke Sidebar mit vollem Fokus auf Charakter-Porträtkarte und Hauptnavigation.",
                        "Dynamische Topbar-Shortcut-Anzeige und Navigations-Tooltips, die deine benutzerdefinierten Keybinds live widerspiegeln."
                    ]),
            BuildReleaseDto(
                version: "7.19.0",
                tag: "v7.19.0",
                releaseDate: "2026-04-13",
                title: isEn
                    ? "Ghost-Free DPS & Boss-Kill Hold, Overlay Fight History, Front Attack % & Authentic Icon Audit"
                    : "Geisterfreies DPS & Boss-Kill-Hold, Overlay-Kampfverlauf, Front-Attack-% & Original-Icon-Audit",
                summary: isEn
                    ? "Precision combat & HUD upgrade eliminating ghost Cleric summons and party-check glitches, freezing DPS capture on boss death with built-in Overlay Fight History browsing, inline Combat History details with Front Attack %, a clean own-account character roster with manual removal, and a strict original Aion 2 icon audit."
                    : "Präzisions-Update für Kampf-Analyse & HUD: Geister-Beschwörungen und Party-Check-Fehler beseitigt, sofortiges DPS-Einfrieren beim Boss-Kill inkl. Overlay-Kampfverlauf, Inline-Kampfdetails mit Front-Attack-%, saubere eigene Charakterliste mit manuellem Entfernen sowie ein striktes Original-Aion-2-Icon-Audit.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.19.0",
                source: "curated",
                features: isEn
                    ? [
                        "Instant Boss-Death Capture Freeze & Auto-Restart: combat capture holds cleanly the moment a boss dies so you can inspect your final DPS peacefully, then automatically resets and restarts on the next boss pull.",
                        "Built-in Overlay Fight History Browser (◀ / LIVE / ▶ / 📜): browse past boss kills and full party DPS/Crit/Multi-Hit/HPS breakdowns right inside the in-game DPS overlay.",
                        "Inline Combat History Details: clicking any encounter card expands its full telemetry breakdown directly beneath that card with a richer KPI strip (Duration, Party DPS, Total Damage, Party HPS, Crit/Multi/Back/Front %, Top Hit).",
                        "Front Attack % & Front Damage telemetry added alongside Crit, Back, Double, and Multi-Hit in Live DPS and Combat History skill drawers.",
                        "Manual Remove Character option (✕) right inside the Sidebar Switch Active Character popover and Checklists matrix so you can curate your account roster anytime."
                    ]
                    : [
                        "Sofortiger Boss-Kill-Freeze & Auto-Neustart: die Kampfaufzeichnung friert beim Tod des Bosses sofort ein, damit du dein finales DPS in Ruhe prüfen kannst, und startet beim nächsten Boss-Pull automatisch sauber neu.",
                        "Integrierter Overlay-Kampfverlauf (◀ / LIVE / ▶ / 📜): blättere direkt im In-Game-DPS-Overlay durch vergangene Boss-Kills samt vollständiger Gruppen-DPS-, Crit-, Multi-Hit- und HPS-Übersicht.",
                        "Inline-Kampfverlauf-Details: ein Klick auf eine Kampf-Karte klappt die Detailanalyse direkt unter der geklickten Karte auf — inkl. übersichtlicher Telemetrie-Leiste (Dauer, Gruppen-DPS, Gesamtschaden, Gruppen-HPS, Crit/Multi/Back/Front %, Max-Hit).",
                        "Front-Attack-% & Front-Schaden direkt neben Crit, Back, Double und Multi-Hit in den Live-DPS- und Kampfverlauf-Skill-Drawern.",
                        "Manuelles Charakter-Entfernen (✕) direkt im Sidebar-Charakterwechsler („Meine Account-Charaktere“) sowie in der Checklisten-Matrix."
                    ],
                fixes: isEn
                    ? [
                        "Ghost-free DPS & Party Check: Cleric healing servants/totems are attributed cleanly to their real healer instead of spawning phantom Cleric #XXXX combatants.",
                        "Fixed Party 7/6 overflow counter, false red ✕ dead status on active live DPS teammates, duplicate ⚔ ⚔ / ✓ ✓ status icons, and clipped party leader names in the Overlay.",
                        "Clean Own-Account Character Roster: stopped inspected Armory players and third-party PvP/history records from polluting Switch Active Character, keeping only your genuinely played account characters."
                    ]
                    : [
                        "Geisterfreies DPS & Party-Check: Heil-Beschwörungen/Totems von Klerikern werden sauber dem echten Heiler zugerechnet, sodass keine Phantom-Einträge wie Cleric #XXXX mehr entstehen.",
                        "Behoben: Party-7/6-Zähler, fälschliches rotes ✕ (Tot) bei aktiven Gruppenmitgliedern, doppelte ⚔ ⚔- / ✓ ✓-Symbole sowie abgeschnittene Gruppenleiter-Namen im Overlay.",
                        "Saubere eigene Charakterliste: inspizierte Armory-Fremdspieler und fremde PvP-/Verlaufsdaten landen nicht mehr in „Meine Account-Charaktere“ — dort erscheinen ausschließlich deine eigenen Charaktere."
                    ],
                uiAssets: isEn
                    ? [
                        "Strict Original Aion 2 Icon Audit across Emotes, Checklists (Nightmare Attempt Count, Unknown Fissure Entry Count, Ascension Trial, Shugo & Dimensional Keys, Odyle Energy, Corridors), Shop Rotation, Wiki & Dashboard — zero mismatched weapon/Ludra tickets or fabricated icons.",
                        "New amber-teal Front Attack metric chip styling, smooth inline encounter detail expansion drawer, and hover-crimson character removal button in the Sidebar switcher."
                    ]
                    : [
                        "Striktes Original-Aion-2-Icon-Audit für Emotes, Checklisten (Nightmare, Unknown Fissure, Ascension Trial, Shugo- & Dimensions-Schlüssel, Odyle-Energie, Korridore), Shop-Rotation, Wiki & Dashboard — ohne falsche Ludra-Tickets oder erfundene Icons.",
                        "Neuer Bernstein-Türkis-Chip für Front Attack %, sanft ausklappendes Inline-Detail-Panel im Kampfverlauf sowie dezenter Rot-Hover-Entfernen-Button im Sidebar-Charakterwechsler."
                    ]),

            BuildReleaseDto(
                version: "7.18.0",
                tag: "v7.18.0",
                releaseDate: "2026-04-12",
                title: isEn
                    ? "Global Multi-Region Armory, Movable Spawn Pop-ups & Authentic Assets"
                    : "Globale Multi-Region Armory, verschiebbare Spawn-Pop-ups & echte Spiel-Assets",
                summary: isEn
                    ? "Full 5-region Global Aion 2 support (EU, NA East, NA West, Latin America, Asia + KR/TW), movable & scalable Overlay Timer Spawn Pop-ups, direct Rankings-to-Armory inspection, authentic in-game title banners, Abyss Rank emblems, Favorite Legions, complete PlayNC CDN icon audit, and this in-app Changelog."
                    : "Volle globale 5-Regionen-Unterstützung (EU, NA East, NA West, Latin America, Asia + KR/TW), verschiebbare & skalierbare Overlay-Timer-Spawn-Pop-ups, direkte Rankings→Armory-Öffnung, authentische In-Game-Titelbanner, Abyss-Rang-Embleme, Favoriten-Legionen, vollständiges PlayNC-CDN-Icon-Audit und dieser In-App-Changelog.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.18.0",
                source: "curated",
                features: isEn
                    ? [
                        "True Global Multi-Region Armory across EU, NA East (nae), NA West (naw), Latin America (la), Asia (as), plus KR & TW with seamless aion2index.com character fallback.",
                        "Direct Rankings → Armory navigation: clicking any ranked player opens their full Armory profile immediately in their exact region without stopping at the search bar.",
                        "Movable & scalable Overlay Timer Spawn Pop-ups (drag in Alt+E Edit Mode, resize/scale 65%–185%, plus first-class Timer Spawn Pop-up widget in the Overlay Editor canvas).",
                        "Favorite Legions: pin and manage favorite guilds with one-click Legion Roster access from Armory.",
                        "Brawler class support across Armory, Rankings, Pre-Builder, and global class helpers.",
                        "New In-App Patch Changelog view & modal accessible from the Sidebar and clickable topbar version badge."
                    ]
                    : [
                        "Echter globaler Multi-Region-Armory-Support für EU, NA East (nae), NA West (naw), Latin America (la), Asia (as) sowie KR & TW inkl. automatischem aion2index.com-Fallback.",
                        "Direkte Rankings → Armory-Navigation: Klick auf einen Spieler im Ranking öffnet sofort sein vollständiges Armory-Profil in der korrekten Region ohne Umweg über die Suchleiste.",
                        "Verschiebbare & skalierbare Overlay-Timer-Spawn-Pop-ups (im Alt+E-Edit-Modus frei ziehen, 65%–185% skalieren sowie direkt im Overlay Editor als Widget konfigurierbar).",
                        "Favoriten-Legionen: Lieblingsgilden anpinnen und mit einem Klick direkt im Armory öffnen.",
                        "Volle Unterstützung der Klasse Brawler (Raufbold) in Armory, Rankings, Pre-Builder und globalen Klassen-Helfern.",
                        "Neuer In-App Patch-Changelog als eigene Ansicht & Modal über die Sidebar und das klickbare Versions-Badge in der Topbar."
                    ],
                fixes: isEn
                    ? [
                        "Fixed Asia / NA / Latin America characters failing to open when selected from Rankings.",
                        "Removed manual boss kill/edit timer controls so Field Boss & Event timers stay strictly authoritative and cannot be accidentally manipulated.",
                        "Fixed Checklists Account Matrix auto-sync so Odyle Energy, Abyss Points, location, entries, and alt characters stay synchronized with Dashboard and live gameplay.",
                        "Eliminated all PlayNC CDN 404 icon errors (Godstone & Pantheon art) and replaced blocked fizz-download.playnccdn.com URLs across Shop Rotation."
                    ]
                    : [
                        "Behoben: Charaktere aus Asia, NA und Latin America konnten beim Klick im Ranking nicht direkt geladen werden.",
                        "Manuelle Timer-Manipulation (z. B. manuelles Boss-Kill-Markieren) entfernt, damit Boss- & Event-Timer stets verlässlich und unverfälscht bleiben.",
                        "Auto-Sync der Checklisten Account-Matrix korrigiert: Odyle-Energie, Abyss-Punkte, Standort, Einträge und Twinks bleiben synchron zum Dashboard.",
                        "Alle PlayNC-CDN-404-Icon-Fehler (Godstone & Pantheon) behoben und blockierte fizz-download.playnccdn.com-URLs in der Shop-Rotation ersetzt."
                    ],
                uiAssets: isEn
                    ? [
                        "Complete PlayNC CDN Icon Audit for Wiki & DB (Currency, Wings, Items, NPCs, Theostones) plus variant deduplication badges.",
                        "Real verified PlayNC in-game icons for Field Bosses, Event Alerts, Shop Rotation, Event Shop, and Shop & Odyle Limits — plus clickable Skin Set Inspector modals.",
                        "All 5 authentic Aion 2 in-game title styles: Transcendence Season Banner, Abyss Marshal Banner, Winter Event Banner, Divine/Gold Notched Plaques, and Frameless colored titles.",
                        "Dedicated Abyss Rank Badge with authentic multi-tier in-game ranking emblem insignia in Armory."
                    ]
                    : [
                        "Vollständiges PlayNC-CDN-Icon-Audit für Wiki & DB (Währungen, Flügel, Items, NPCs, Theostones) inkl. Varianten-Deduplizierung.",
                        "Echte verifizierte PlayNC In-Game-Icons für Fieldbosse, Event-Alerts, Shop-Rotation, Event-Shop und Shop-&-Odyle-Limits — inkl. klickbarer Skin-Set-Detailansicht.",
                        "Alle 5 authentischen Aion-2-Titelstile: Transcendence-Season-Banner, Abyss-Marshal-Banner, Winter-Event-Banner, Divine/Gold-Plaketten und rahmenlose In-Game-Titel.",
                        "Eigenes Abyss-Rang-Badge mit authentischem In-Game-Rangemblem im Armory-Header."
                    ]),

            BuildReleaseDto(
                version: "7.17.0",
                tag: "v7.17.0",
                releaseDate: "2026-04-06",
                title: isEn
                    ? "Rankings, Character History, Shop Rotation & Tarot Arcana Overhaul"
                    : "Rankings, Charakter-Verlauf, Shop-Rotation & Tarot-Arkana-Overhaul",
                summary: isEn
                    ? "Major content and visual update introducing global Combat Power Rankings, day-by-day Character Progression History, Shop Rotation Showcase, 6-column Tarot Arcana cards, and a dark-obsidian UI modernization."
                    : "Großes Funktions- und Design-Update mit globalen Combat-Power-Rankings, täglichem Charakter-Fortschrittsverlauf, Shop-Rotation-Showcase, 6-Spalten-Tarot-Arkana-Karten und modernisiertem Obsidian-UI.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.17.0",
                source: "curated",
                features: isEn
                    ? [
                        "New Combat Power Rankings & Fastest Climbers leaderboard powered by live aion2index.com data.",
                        "New Armory History tab with 7d/30d/90d/All interactive CP line chart, rival comparison overlay, and day-by-day What Changed timeline.",
                        "New Shop Rotation view with category tabs, countdowns, and Owned / Wishlist tracking.",
                        "Added Multi-Character Checklist Matrix with Odyle Energy overflow warnings and sticky task column.",
                        "Added Daevanion ALL BOARDS · TOTALS summary aggregating unlocked nodes, stats, and skill levels across all 7 boards."
                    ]
                    : [
                        "Neues Combat-Power-Ranking & Fastest-Climbers-Leaderboard auf Basis echter aion2index.com-Daten.",
                        "Neuer Armory-Verlauf-Tab mit interaktivem 7T/30T/90T/Alle-CP-Diagramm, Rivalen-Vergleich und täglicher Änderungs-Timeline.",
                        "Neue Shop-Rotation-Ansicht mit Kategorien, Countdowns sowie Besessen-/Wunschlisten-Markierung.",
                        "Multi-Charakter-Checklisten-Matrix mit Odyle-Energie-Überlaufwarnung und fixierter Aufgabenspalte.",
                        "Daevanion GESAMT-ÜBERSICHT (All Boards Totals) mit summierten Knoten, Stats und Skill-Leveln über alle 7 Tafeln."
                    ],
                fixes: isEn
                    ? [
                        "Fixed EN → DE language revert bug on tab switches and incoming SSE settings frames using a persistent language lock window.",
                        "Eliminated Legion Modal flickering during live discovery scans via targeted in-place DOM updates.",
                        "Fixed Genus Insight API wiring with honest availability reporting and zero fabricated values."
                    ]
                    : [
                        "EN → DE Sprach-Rücksprung beim Tab-Wechsel und bei eingehenden SSE-Frames durch einen persistenten Sprach-Lock behoben.",
                        "Flackern des Legion-Modals während laufender Scans durch gezielte In-Place-DOM-Updates beseitigt.",
                        "Genus-Insight-API sauber angebunden — ohne erfundene Werte bei fehlenden Daten."
                    ],
                uiAssets: isEn
                    ? [
                        "6-column Tarot-style Arcana showcase in Armory & Pre-Builder with diamond meta meter, official PlayNC skill icons, and Keep/Meta/Craft verdicts.",
                        "Upgraded Field Bosses & Event Alerts tables with drop icon strips and animated toggle switches.",
                        "Upgraded Precision Dark-Grid Overlay Editor canvas (dual-pitch grid, 50%–150% zoom, monitor tabs, live widget previews).",
                        "Enhanced all 4 optional Background Atmospheres (Atreia Mist, Abyssal Nebula, Sanctum Ember, Empyrean Grid)."
                    ]
                    : [
                        "6-Spalten-Tarot-Arkana-Showcase in Armory & Pre-Builder mit Diamant-Meta-Anzeige, offiziellen PlayNC-Skill-Icons und Keep/Meta/Craft-Bewertung.",
                        "Überarbeitete Fieldboss- & Event-Alert-Tabellen mit Drop-Icon-Leisten und modernen Schaltern.",
                        "Präzisions-Raster-Canvas im Overlay Editor (Doppelraster, 50%–150% Zoom, Monitor-Tabs, Live-Widget-Vorschau).",
                        "Alle 4 optionalen Hintergrund-Atmosphären (Atreia Mist, Abyssal Nebula, Sanctum Ember, Empyrean Grid) visuell aufgewertet."
                    ]),

            BuildReleaseDto(
                version: "7.16.0",
                tag: "v7.16.0",
                releaseDate: "2026-03-31",
                title: isEn
                    ? "Aion 2 Wiki & Database (29.7k Records), 22-Slot User Card & Zero-429 PlayNC"
                    : "Aion 2 Wiki & Datenbank (29.700 Einträge), 22-Slot-User-Card & Zero-429 PlayNC",
                summary: isEn
                    ? "Launched the full offline-ready Aion 2 Wiki & Database browser with 29,700+ verified PlayNC client records, 22-slot Armory User Card, CP/Standing/Upgrades analytics, and strict PlayNC rate-limit protection."
                    : "Start der vollständigen Aion 2 Wiki & Datenbank mit über 29.700 verifizierten PlayNC-Client-Einträgen, 22-Slot Armory User Card, CP-/Standing-/Upgrades-Analyse und striktem PlayNC-Rate-Limit-Schutz.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.16.0",
                source: "curated",
                features: isEn
                    ? [
                        "Introduced Aion 2 Wiki & Database Hub with instant bilingual search, collapsible category tree, grade filters, and 29,700+ verified client records.",
                        "Added 22-slot Armory User Card alongside Combat Power Breakdown, Standing, Upgrades, and Genus Insight panels.",
                        "Added dedicated UAC Admin manifest support for seamless Npcap capture on Admin Edition builds."
                    ]
                    : [
                        "Neue Aion 2 Wiki & Datenbank mit Sofortsuche (DE & EN), klappbarem Kategoriebaum, Qualitätsfiltern und über 29.700 verifizierten Client-Einträgen.",
                        "22-Slot Armory User Card sowie detaillierte Combat-Power-, Standing-, Upgrades- und Genus-Insight-Ansichten.",
                        "UAC-Admin-Manifest für reibungslose Npcap-Erfassung in der Admin-Edition."
                    ],
                fixes: isEn
                    ? [
                        "Implemented zero-429 PlayNC request throttling, deduplication, and caching to eliminate API rate-limit errors.",
                        "Completed end-to-end DE & EN bilingual localization across Armory, Wiki, and server endpoints."
                    ]
                    : [
                        "Zero-429 PlayNC Request-Throttling, Deduplizierung und Caching gegen API-Rate-Limits implementiert.",
                        "Vollständige DE & EN Lokalisierung über Armory, Wiki und Server-Endpunkte abgeschlossen."
                    ],
                uiAssets: isEn
                    ? [
                        "Introduced authentic notched-corner Divine Skill in-game title plaque styling.",
                        "Refined Armory gear tooltips, Soul Imprint stat rows, and rarity color consistency (Heroic Red, Unique Gold, Special Cyan)."
                    ]
                    : [
                        "Authentische Divine-Skill-Titelplakette mit abgeschrägten Ecken eingeführt.",
                        "Armory-Tooltips, Soul-Imprint-Stat-Zeilen und strikte Aion-2-Seltenheitsfarben (Heroic Rot, Unique Gold, Special Cyan) verfeinert."
                    ]),

            BuildReleaseDto(
                version: "7.15.0",
                tag: "v7.15.0",
                releaseDate: "2026-03-25",
                title: isEn
                    ? "In-Tile Daevanion Stats, Authentic Title Crests & Flicker-Free Overlay Rework"
                    : "In-Tile Daevanion-Stats, authentische Titelwappen & flackerfreies Overlay-Rework",
                summary: isEn
                    ? "Reworked the native WPF HUD Overlay for zero-flicker live rendering, added readable in-tile Daevanion stats, authentic in-game title crests, and zero-404 Legion auto-scan."
                    : "Komplettes Anti-Flacker-Rework des nativen WPF-HUD-Overlays, lesbare In-Tile-Daevanion-Stats, authentische Titelwappen und Zero-404-Legion-Auto-Scan.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.15.0",
                source: "curated",
                features: isEn
                    ? [
                        "Zero-404 automatic Legion roster discovery with stop/progress telemetry.",
                        "Signature-diff WPF Overlay rendering loop eliminating visual flicker during high-frequency combat updates."
                    ]
                    : [
                        "Zero-404 automatischer Legion-Roster-Scan mit Fortschrittsanzeige und Stopp-Funktion.",
                        "Signatur-Diff-Rendering im WPF-Overlay verhindert Flackern bei hochfrequenten Kampf-Updates."
                    ],
                fixes: isEn
                    ? [
                        "Fixed PlayNC 404 noise during background Legion member scanning.",
                        "Improved WPF overlay click-through and window focus restoration when returning to Aion 2."
                    ]
                    : [
                        "404-Fehler beim Hintergrund-Scan von Legionsmitgliedern beseitigt.",
                        "Click-Through-Verhalten und Fokus-Wiederherstellung beim Zurückwechseln in Aion 2 verbessert."
                    ],
                uiAssets: isEn
                    ? [
                        "In-tile Daevanion node values, stat labels, and keystone highlights readable directly on the board.",
                        "Added authentic in-game title crest badges across Armory and Pre-Builder."
                    ]
                    : [
                        "Daevanion-Werte, Stat-Bezeichnungen und Keystone-Highlights direkt in den Kacheln lesbar.",
                        "Authentische In-Game-Titelwappen in Armory und Pre-Builder ergänzt."
                    ]),

            BuildReleaseDto(
                version: "7.14.0",
                tag: "v7.14.0",
                releaseDate: "2026-03-19",
                title: isEn
                    ? "Square Rune Daevanion Boards, Live Shop/Odyle Limits & Boss Spawn Pop-ups"
                    : "Quadratische Daevanion-Runen, Live Shop-/Odyle-Limits & Boss-Spawn-Pop-ups",
                summary: isEn
                    ? "Introduced authentic square rune Daevanion boards, compact Armory layout, instant kisk.app Legion roster integration, 1:1 Shop & Odyle Energy limit tracking, and native Overlay Boss Spawn Pop-ups."
                    : "Authentische quadratische Daevanion-Runen, kompaktes Armory-Layout, sofortiges kisk.app-Legion-Roster, 1:1 Shop-&-Odyle-Limit-Tracking sowie native Overlay-Boss-Spawn-Pop-ups.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.14.0",
                source: "curated",
                features: isEn
                    ? [
                        "Native Overlay Boss & Event Spawn Pop-ups with configurable lead time and post-spawn duration.",
                        "Live 1:1 Shop, Odyle Energy & Daily/Weekly Limit Tracker on the Dashboard with automatic UTC reset schedules.",
                        "Instant kisk.app Legion roster lookup integrated into Armory."
                    ]
                    : [
                        "Native Overlay-Boss- & Event-Spawn-Pop-ups mit konfigurierbarer Vorlauf- und Nachlaufzeit.",
                        "Live 1:1 Shop-, Odyle-Energie- & Daily/Weekly-Limit-Tracker im Dashboard inkl. automatischem UTC-Reset.",
                        "Sofortige kisk.app-Legion-Roster-Abfrage direkt im Armory integriert."
                    ],
                fixes: isEn
                    ? [
                        "Improved sticky sidebar scrolling and compact Armory viewport fit on 1080p displays.",
                        "Hardened multi-character checklist persistence and UTC reset edge cases."
                    ]
                    : [
                        "Sticky-Sidebar-Scrolling und kompakte Armory-Darstellung für 1080p-Monitore optimiert.",
                        "Multi-Charakter-Checklisten-Speicherung und UTC-Reset-Grenzfälle stabilisiert."
                    ],
                uiAssets: isEn
                    ? [
                        "Redesigned Daevanion boards with authentic square rune tiles matching Aion 2 in-game geometry.",
                        "Compact high-density Armory layout with cleaner stat grouping."
                    ]
                    : [
                        "Daevanion-Tafeln mit authentischen quadratischen Runen-Kacheln im Aion-2-Stil neu gestaltet.",
                        "Kompaktes Armory-Layout mit klarerer Stat-Gruppierung."
                    ]),

            BuildReleaseDto(
                version: "7.12.0",
                tag: "v7.12.0",
                releaseDate: "2026-03-11",
                title: isEn
                    ? "kisk.app Live Meta, In-Client Patcher & Sidebar Character Portrait Card"
                    : "kisk.app Live-Meta, In-Client Patcher & Sidebar-Charakterkarte",
                summary: isEn
                    ? "Added kisk.app live meta & observed skill specialty tracking, exact in-game Arcana pools, enlarged Daevanion boards, sidebar character portrait switcher, and the dedicated GitHub In-Client Patcher."
                    : "Integration von kisk.app Live-Meta & beobachteten Skill-Specialties, exakte In-Game-Arkana-Pools, vergrößerte Daevanion-Tafeln, Sidebar-Charakter-Porträtkarte und dedizierter In-Client-Patcher.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.12.0",
                source: "curated",
                features: isEn
                    ? [
                        "Dedicated In-Client Patcher modal with GitHub Release checks, SHA-256 verification, and one-click silent Inno Setup updates.",
                        "kisk.app live meta & observed skill specialty tracking with exact in-game Arcana roll pools.",
                        "Experimental 3D Armory viewer and quick account character switcher in the sidebar."
                    ]
                    : [
                        "Dediziertes In-Client-Patcher-Modal mit GitHub-Release-Prüfung, SHA-256-Verifizierung und 1-Klick-Updates.",
                        "kisk.app Live-Meta & beobachtete Skill-Specialties inkl. exakter In-Game-Arkana-Roll-Pools.",
                        "Experimenteller 3D-Armory-Viewer und schneller Account-Charakterwechsel in der Sidebar."
                    ],
                fixes: isEn
                    ? [
                        "Guaranteed local data/ directory preservation across all automatic in-place updates.",
                        "Fixed neural TTS voice queue overlap with strict FIFO playback."
                    ]
                    : [
                        "Lokaler data/-Ordner bleibt bei allen automatischen Updates vollständig erhalten.",
                        "Überlappungen in der Neural-TTS-Sprachausgabe durch strikte FIFO-Warteschlange behoben."
                    ],
                uiAssets: isEn
                    ? [
                        "Large visual Sidebar Character Portrait Card with class emblem fallback and live Combat Power chip.",
                        "Enlarged interactive Daevanion board canvas with crisp zoom & pan."
                    ]
                    : [
                        "Große visuelle Sidebar-Charakter-Porträtkarte mit Klassenemblem-Fallback und Combat-Power-Chip.",
                        "Vergrößerte interaktive Daevanion-Leinwand mit flüssigem Zoom & Pan."
                    ]),

            BuildReleaseDto(
                version: "7.9.0",
                tag: "v7.9.0",
                releaseDate: "2026-02-26",
                title: isEn
                    ? "Initial AetherLog Release — Native Aion 2 Companion & HUD Overlay"
                    : "Erstes AetherLog-Release — Nativer Aion 2 Companion & HUD-Overlay",
                summary: isEn
                    ? "First public release of AetherLog: local-first .NET 10 desktop companion, native click-through WPF in-game HUD overlay, passive Npcap live DPS meter, PlayNC Armory, PvP/Abyss tracker, and boss timers."
                    : "Erstes öffentliches Release von AetherLog: lokaler .NET-10-Desktop-Companion, natives Click-Through-WPF-HUD-Overlay, passives Npcap-Live-DPS-Meter, PlayNC Armory, PvP/Abyss-Tracker und Boss-Timer.",
                releaseUrl: $"{GitHubReleasesPageUrl}/tag/v7.9.0",
                source: "curated",
                features: isEn
                    ? [
                        "Native click-through WPF In-Game HUD Overlay with modular drag-and-drop widgets and Alt+E / Ctrl+Shift+O hotkeys.",
                        "Passive Npcap Live DPS/HPS Meter with Crit%, Multi-Hit%, Skill Breakdown, and Combat History (zero memory reading).",
                        "PlayNC Live Armory, Daevanion Pre-Builder, PvP/Abyss Session Tracker, Boss/Event Timers with Voice Alerts, and Multi-Char Checklists."
                    ]
                    : [
                        "Natives Click-Through-WPF-In-Game-HUD-Overlay mit modularen Drag-&-Drop-Widgets und Alt+E / Strg+Shift+O Hotkeys.",
                        "Passives Npcap-Live-DPS/HPS-Meter mit Crit%, Multi-Hit%, Skill-Aufschlüsselung und Kampfhistorie (ohne Memory-Reading).",
                        "PlayNC Live Armory, Daevanion Pre-Builder, PvP/Abyss-Session-Tracker, Boss-/Event-Timer mit Sprach-Alerts und Multi-Char-Checklisten."
                    ],
                fixes: isEn
                    ? [
                        "100% local JSON persistence in data/ with full profile export/import backup support."
                    ]
                    : [
                        "100% lokale JSON-Speicherung im data/-Ordner mit vollständigem Profil-Export/-Import."
                    ],
                uiAssets: isEn
                    ? [
                        "5 curated dark themes (Aether Obsidian, Elyos Gold, Asmodian Crimson, Aether Cyan, Obsidian Minimal) and official Aion 2 class icons."
                    ]
                    : [
                        "5 abgestimmte Dark-Themes (Aether Obsidian, Elyos Gold, Asmodian Crimson, Aether Cyan, Obsidian Minimal) und offizielle Aion-2-Klassenicons."
                    ])
        ];
    }

    private static ChangelogReleaseDto BuildReleaseDto(
        string version,
        string tag,
        string releaseDate,
        string title,
        string summary,
        string releaseUrl,
        string source,
        List<string> features,
        List<string> fixes,
        List<string> uiAssets)
    {
        var changes = new List<ChangelogChangeItemDto>(features.Count + fixes.Count + uiAssets.Count);
        foreach (var f in features)
            changes.Add(new ChangelogChangeItemDto("features", "new", f));
        foreach (var u in uiAssets)
            changes.Add(new ChangelogChangeItemDto("ui", "improved", u));
        foreach (var x in fixes)
            changes.Add(new ChangelogChangeItemDto("fixes", "fixed", x));

        return new ChangelogReleaseDto
        {
            Version = version,
            Tag = tag,
            ReleaseDate = releaseDate,
            Title = title,
            Summary = summary,
            ReleaseUrl = releaseUrl,
            Source = source,
            Features = features,
            Fixes = fixes,
            UiAssets = uiAssets,
            Changes = changes
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _http.Dispose();
        _syncGate.Dispose();
    }

    private sealed record GitHubReleaseMeta(
        string TagName,
        string Name,
        string HtmlUrl,
        string Body,
        string PublishedDate);

    private sealed class ChangelogReleaseDto
    {
        public string Version { get; set; } = "";
        public string Tag { get; set; } = "";
        public bool IsLatest { get; set; }
        public string ReleaseDate { get; set; } = "";
        public string Title { get; set; } = "";
        public string Summary { get; set; } = "";
        public string ReleaseUrl { get; set; } = "";
        public string Source { get; set; } = "curated";
        public List<string> Features { get; set; } = [];
        public List<string> Fixes { get; set; } = [];
        public List<string> UiAssets { get; set; } = [];
        public List<ChangelogChangeItemDto> Changes { get; set; } = [];
    }

    private sealed record ChangelogChangeItemDto(string Category, string Tag, string Text);
}
