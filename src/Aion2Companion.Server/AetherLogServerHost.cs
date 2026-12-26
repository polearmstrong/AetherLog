using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text.Json;
using System.Threading.Channels;
using Aion2Companion.Server.Models;
using Aion2Companion.Server.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.Win32;

namespace Aion2Companion.Server;

public record AetherLogHostHandle(
    WebApplication App,
    string BaseUrl,
    ConfigStore Store,
    CombatEngineService Combat,
    TimerChecklistService Timers);

public sealed class SetOverlayLockRequest
{
    public bool ClickThrough { get; set; }
    public bool? Locked { get; set; }
}

public sealed class OverlayCommandRequest
{
    public string? Command { get; set; }
    public bool? ClickThrough { get; set; }
    public bool? Locked { get; set; }
}

public sealed class SwitchMyCharacterRequest
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public int? ServerId { get; set; }
    public string? Region { get; set; }
}

public sealed class SetAutostartRequest
{
    public bool Enabled { get; set; }
}

public static class AetherLogServerHost
{
    public const string AppVersion = "7.21.0";

#if AETHERLOG_ADMIN
    public static readonly bool IsAdminEdition = true;
    public const string AppEdition = "admin";
#else
    public static readonly bool IsAdminEdition = false;
    public const string AppEdition = "user";
#endif

    /// <summary>
    /// Optional in-process hook wired by Aion2Companion.Desktop to control the single WPF Overlay HUD directly.
    /// Commands: "launch", "toggle-edit", "edit-mode", "toggle-lock", "set-lock:true", "set-lock:false", "toggle-visibility", "reset-position".
    /// </summary>
    public static Action<string>? DesktopOverlayCommandHandler { get; set; }

    /// <summary>
    /// Server-wide live timer spawn popup broadcast channel consumed by all SSE /api/combat/stream clients
    /// (including the native WPF Overlay HUD and Browser UI).
    /// </summary>
    public static event Action<TimerPopupEventDto>? TimerPopupBroadcast;

    public static void BroadcastTimerPopup(TimerPopupEventDto popup)
    {
        if (popup is null)
            return;
        var handlers = TimerPopupBroadcast;
        if (handlers is null)
            return;
        foreach (var del in handlers.GetInvocationList())
        {
            try
            {
                ((Action<TimerPopupEventDto>)del)(popup);
            }
            catch
            {
                // Isolate individual SSE subscriber failures
            }
        }
    }

    public static AetherLogHostHandle CreateApp(
        string[] args,
        string? contentRoot = null,
        int? preferredPort = null)
    {
        var port = ResolveAvailablePort(preferredPort);
        var baseUrl = $"http://127.0.0.1:{port}";

        var resolvedContentRoot = !string.IsNullOrWhiteSpace(contentRoot)
            ? contentRoot
            : Directory.GetCurrentDirectory();

        var webRootPath = !string.IsNullOrWhiteSpace(contentRoot)
            ? Path.Combine(contentRoot, "wwwroot")
            : ResolveWebRootPath();

        var options = !string.IsNullOrWhiteSpace(contentRoot)
            ? new WebApplicationOptions
            {
                Args = args,
                ContentRootPath = resolvedContentRoot,
                WebRootPath = webRootPath
            }
            : new WebApplicationOptions
            {
                Args = args,
                WebRootPath = webRootPath
            };

        var builder = WebApplication.CreateBuilder(options);
        builder.WebHost.UseUrls(baseUrl);

        builder.Services.ConfigureHttpJsonOptions(jsonOptions =>
        {
            jsonOptions.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            jsonOptions.SerializerOptions.PropertyNameCaseInsensitive = true;
            jsonOptions.SerializerOptions.WriteIndented = false;
        });

        builder.Services.AddCors(corsOptions =>
        {
            corsOptions.AddDefaultPolicy(policy =>
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader());
        });

        builder.Services.AddSingleton(_ => new ConfigStore(contentRoot));
        builder.Services.AddSingleton(_ => new Aion2CatalogService(contentRoot));
        builder.Services.AddSingleton<SoulResonanceService>();
        builder.Services.AddSingleton<PlayNcArmoryService>();
        builder.Services.AddSingleton<CombatEngineService>();
        builder.Services.AddSingleton<LiveBossTimerService>();
        builder.Services.AddSingleton<TimerChecklistService>();
        builder.Services.AddSingleton<AccountRosterService>();
        builder.Services.AddSingleton<CharacterSyncService>();
        builder.Services.AddSingleton(sp => new LegionService(
            sp.GetRequiredService<ConfigStore>(),
            sp.GetRequiredService<PlayNcArmoryService>(),
            sp.GetRequiredService<AccountRosterService>(),
            sp.GetRequiredService<CharacterSyncService>(),
            sp.GetRequiredService<CombatEngineService>(),
            sp.GetRequiredService<KiskApiService>()));
        builder.Services.AddSingleton<PvpTrackerService>();
        builder.Services.AddSingleton<InventoryShopService>();
        builder.Services.AddSingleton<ShopTrackerService>();
        builder.Services.AddSingleton<ShopRotationService>();
        builder.Services.AddSingleton<DatabaseCatalogService>();
        builder.Services.AddSingleton<KiskApiService>();
        builder.Services.AddSingleton<Aion2IndexService>();
        builder.Services.AddSingleton<InstanceDpsRankingService>();
        builder.Services.AddSingleton<SpecialtyTrackerService>();
        builder.Services.AddSingleton<CommunityStatsService>();
        builder.Services.AddSingleton<OverlayLayoutService>();
        builder.Services.AddSingleton<GameDataService>();
        builder.Services.AddSingleton<VoiceTtsService>();
        builder.Services.AddSingleton<AutoUpdateService>();
        builder.Services.AddSingleton<ChangelogService>();

        var app = builder.Build();
        app.UseCors();

        var effectiveWebRoot = Directory.Exists(webRootPath) ? webRootPath : ResolveWebRootPath();
        if (Directory.Exists(effectiveWebRoot))
        {
            var fileProvider = new PhysicalFileProvider(effectiveWebRoot);
            app.Lifetime.ApplicationStopping.Register(() =>
            {
                try { fileProvider.Dispose(); } catch { }
            });
            app.UseDefaultFiles(new DefaultFilesOptions
            {
                FileProvider = fileProvider,
                DefaultFileNames = new List<string> { "index.html" }
            });
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = fileProvider,
                OnPrepareResponse = ctx =>
                {
                    ctx.Context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
                    ctx.Context.Response.Headers.Pragma = "no-cache";
                    ctx.Context.Response.Headers.Expires = "0";
                }
            });
        }

        MapEndpoints(app);

        var store = app.Services.GetRequiredService<ConfigStore>();
        var catalog = app.Services.GetRequiredService<Aion2CatalogService>();
        var armory = app.Services.GetRequiredService<PlayNcArmoryService>();
        var combat = app.Services.GetRequiredService<CombatEngineService>();
        var liveBossTimers = app.Services.GetRequiredService<LiveBossTimerService>();
        var timers = app.Services.GetRequiredService<TimerChecklistService>();
        var me = app.Services.GetRequiredService<CharacterSyncService>();
        var legion = app.Services.GetRequiredService<LegionService>();
        var aion2Index = app.Services.GetRequiredService<Aion2IndexService>();
        var specialties = app.Services.GetRequiredService<SpecialtyTrackerService>();
        _ = app.Services.GetRequiredService<CommunityStatsService>();
        var pvp = app.Services.GetRequiredService<PvpTrackerService>();

        // Wire live In-Game DB observed specialties (Npcap + Combat History + kisk.app) & aion2index.com fallback into Armory
        armory.IndexFallbackService ??= aion2Index;
        armory.ObservedSpecialtiesProvider = (name, cls) => specialties.GetObservedSpecialtyPicksForArmory(name, cls);
        armory.ObservedSpecialtySourcesProvider = (name, cls) => specialties.GetObservedSpecialtySourcesForArmory(name, cls);

        // Automatically feed every archived combat encounter's 8-digit skill codes into persistent specialty DB
        combat.EncounterArchived += summary =>
        {
            try
            {
                specialties.RecordEncounterArchived(summary);
            }
            catch
            {
                // Non-fatal background specialty archive hook
            }
        };

        // Feed live Npcap combat skill events into SpecialtyTrackerService for real-time player & class specialty tracking
        combat.LiveCombatEvent += ev =>
        {
            if (ev is null || ev.SkillCode <= 0)
                return;
            if (string.Equals(combat.GetActiveMode(), "simulator", StringComparison.OrdinalIgnoreCase))
                return;

            try
            {
                string? playerName = null;
                string? className = !string.IsNullOrWhiteSpace(ev.ClassName) ? ev.ClassName : null;

                if (combat.TryGetPlayerContext(ev.ActorId, out var resolvedName, out var resolvedClass, out _, out var isSelf))
                {
                    if (!string.IsNullOrWhiteSpace(resolvedName))
                        playerName = resolvedName;
                    if (string.IsNullOrWhiteSpace(className) && !string.IsNullOrWhiteSpace(resolvedClass))
                        className = resolvedClass;
                    if (isSelf)
                    {
                        var activeSelf = me.GetCurrent();
                        if (string.IsNullOrWhiteSpace(playerName) && !string.IsNullOrWhiteSpace(activeSelf.Name))
                            playerName = activeSelf.Name;
                        if (string.IsNullOrWhiteSpace(className) && !string.IsNullOrWhiteSpace(activeSelf.ClassName))
                            className = activeSelf.ClassName;
                    }
                }
                else if (ev.ActorId != 0 && ev.ActorId == combat.GetSelfEntityId())
                {
                    var activeSelf = me.GetCurrent();
                    playerName = activeSelf.Name;
                    if (string.IsNullOrWhiteSpace(className))
                        className = activeSelf.ClassName;
                }

                if (string.IsNullOrWhiteSpace(className))
                    className = combat.GetEntityClassName(ev.ActorId) ?? catalog.GetClassBySkillCode(ev.SkillCode);

                specialties.RecordObservedCombatSkill(
                    playerName,
                    className,
                    ev.SkillCode,
                    ev.SkillName,
                    ev.IsCrit,
                    ev.IsDoubleDamage,
                    ev.IsBackAttack,
                    ev.MultihitCount,
                    ev.IsDot);
            }
            catch
            {
                // Non-fatal background specialty telemetry hook
            }
        };

        // Wire LiveBossTimerService (NotMeter-Cache + shugo.gg) into TimerChecklistService
        timers.LiveTimerSync = liveBossTimers;
        var initialChar = me.GetCurrent();
        if (initialChar.ServerId > 0)
        {
            timers.SetActiveServerContext(initialChar.Region, initialChar.ServerId, initialChar.ServerName);
        }
        if (!string.IsNullOrWhiteSpace(initialChar.Name) || !string.IsNullOrWhiteSpace(initialChar.Profile?.Legion))
        {
            try { combat.UpdateSelfLegionContext(initialChar.Name, initialChar.Profile?.Legion); } catch { }
        }

        me.CharacterUpdated += updated =>
        {
            if (updated is null)
                return;

            if (updated.ServerId > 0)
            {
                timers.SetActiveServerContext(updated.Region, updated.ServerId, updated.ServerName);
            }

            try { combat.UpdateSelfLegionContext(updated.Name, updated.Profile?.Legion); } catch { }

            if (updated.Profile is not null)
            {
                try { legion.RecordCharacterProfile(updated.Profile, "Armory", overwriteSource: false); } catch { }
                try { aion2Index.RecordLocalSnapshot(updated.Profile); } catch { }
            }
        };

        // Feed the active synced character's REAL PlayNC equipped skills & CDN icons into the Action Bars overlay
        combat.RegisterEquippedSkillsProvider(() =>
        {
            var profile = me.GetCurrent().Profile;
            if (profile is null)
                return new List<EquippedSkillHintDto>();

            var seenCodes = new HashSet<int>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<EquippedSkillHintDto>(8);

            void AddCandidate(CharacterSkillDto sk, double defaultCd)
            {
                if (sk is null || string.IsNullOrWhiteSpace(sk.Name))
                    return;

                var cleanName = sk.Name.Trim();
                var code = sk.Id > 0 ? sk.Id : catalog.GetSkillCodeByName(cleanName);
                if (code > 0 && !seenCodes.Add(code))
                    return;
                if (code <= 0 && !seenNames.Add(cleanName))
                    return;

                var icon = !string.IsNullOrWhiteSpace(sk.IconUrl)
                    ? sk.IconUrl
                    : (code > 0 ? catalog.GetSkillIconUrl(code) : catalog.GetSkillIconUrlByName(cleanName));

                result.Add(new EquippedSkillHintDto(code, cleanName, icon ?? "", defaultCd));
            }

            if (profile.Skills is { Count: > 0 })
            {
                foreach (var sk in profile.Skills
                    .Where(s => !string.Equals(s.Category, "Passive", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(s => s.Equipped)
                    .ThenByDescending(s => s.SkillLevel)
                    .ThenBy(s => s.Id))
                {
                    AddCandidate(sk, 8.0);
                    if (result.Count >= 8) break;
                }
            }

            if (result.Count < 8 && profile.StigmaSkills is { Count: > 0 })
            {
                foreach (var st in profile.StigmaSkills
                    .Where(s => s.Equipped && s.SkillLevel > 0)
                    .OrderByDescending(s => s.SkillLevel))
                {
                    AddCandidate(st, 18.0);
                    if (result.Count >= 8) break;
                }
            }

            if (result.Count < 8 && profile.Skills is { Count: > 0 })
            {
                foreach (var sk in profile.Skills
                    .OrderByDescending(s => !string.IsNullOrWhiteSpace(s.IconUrl))
                    .ThenByDescending(s => s.SkillLevel))
                {
                    AddCandidate(sk, 10.0);
                    if (result.Count >= 8) break;
                }
            }

            return result;
        });

        // Auto-harvest spotted players from S2C 0x3645 into persistent Legion DB (rate-limited background queue)
        combat.PlayerSpotted += ev =>
        {
            if (ev is null || string.IsNullOrWhiteSpace(ev.PlayerName))
                return;

            try
            {
                var activeChar = me.GetCurrent();
                var effectiveServerId = ev.ServerId > 0 ? ev.ServerId : activeChar.ServerId;
                if (effectiveServerId <= 0)
                    return;

                var defaultReg = store.GetSettings().DefaultRegion;
                var inferred = Aion2CatalogService.ResolveServerRegion(effectiveServerId);
                var effectiveRegion = string.IsNullOrWhiteSpace(inferred)
                    ? (!string.IsNullOrWhiteSpace(activeChar.Region) ? activeChar.Region : defaultReg)
                    : (string.Equals(inferred, "kr", StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(defaultReg, "tw", StringComparison.OrdinalIgnoreCase)
                        ? "tw"
                        : inferred);

                legion.EnqueueSpottedPlayer(ev.PlayerName, effectiveServerId, effectiveRegion);
            }
            catch
            {
                // Non-fatal background Legion auto-harvest
            }
        };

        // Auto-verify S2C in-game social/Legion (G-window) roster candidates with priority via PlayNC Armory
        combat.SocialRosterNamesSpotted += names =>
        {
            if (names is null || names.Count == 0)
                return;

            try
            {
                var activeChar = me.GetCurrent();
                var effectiveServerId = activeChar.ServerId;
                if (effectiveServerId <= 0)
                    return;

                var defaultReg = store.GetSettings().DefaultRegion;
                var inferred = Aion2CatalogService.ResolveServerRegion(effectiveServerId);
                var effectiveRegion = string.IsNullOrWhiteSpace(inferred)
                    ? (!string.IsNullOrWhiteSpace(activeChar.Region) ? activeChar.Region : defaultReg)
                    : (string.Equals(inferred, "kr", StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(defaultReg, "tw", StringComparison.OrdinalIgnoreCase)
                        ? "tw"
                        : inferred);

                legion.EnqueueSocialRosterCandidates(names, effectiveServerId, effectiveRegion);
            }
            catch
            {
                // Non-fatal background Legion social roster auto-harvest
            }
        };

        // Auto-record every Armory profile inspection into the persistent Legion DB & local progression history
        armory.CharacterProfileFetched += detail =>
        {
            try
            {
                legion.RecordCharacterProfile(detail);
            }
            catch
            {
                // Non-fatal Legion DB auto-record
            }
            try
            {
                aion2Index.RecordLocalSnapshot(detail);
            }
            catch
            {
                // Non-fatal local progression history snapshot
            }
        };

        // Provide real in-game ping RTT fallback + push direct warm TCP SYN-ACK RTT to CombatEngineService
        armory.LiveInGamePingProvider = () => combat.GetLiveInGamePingMs();
        armory.OnNetworkPingMeasured = ms => combat.SetMeasuredTcpPingMs(ms);

        // Background 10s warm TCP RTT loop so Overlay Ping, Topbar, Servers & DPS all share the exact real ~10ms latency
        _ = Task.Run(async () =>
        {
            var stopToken = app.Lifetime.ApplicationStopping;
            try { await Task.Delay(1500, stopToken); } catch { return; }
            while (!stopToken.IsCancellationRequested)
            {
                try
                {
                    await armory.GetLivePingSnapshotAsync(null, stopToken);
                }
                catch (OperationCanceledException) { break; }
                catch { }

                try { await Task.Delay(TimeSpan.FromSeconds(10), stopToken); }
                catch (OperationCanceledException) { break; }
            }
        });

        // Auto-update live Server vs Server matchup immediately when Aion 2 sends 0x400A Abyss Pairing packet
        combat.AbyssMatchupObserved += ev =>
        {
            if (ev?.Servers is null || ev.Servers.Count < 2)
                return;

            try
            {
                var defaultRegion = store.GetSettings().DefaultRegion;
                string? ResolveRegionFor(int serverId)
                {
                    var inferred = Aion2CatalogService.ResolveServerRegion(serverId);
                    if (string.Equals(inferred, "kr", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(defaultRegion, "tw", StringComparison.OrdinalIgnoreCase))
                    {
                        return "tw";
                    }
                    return string.IsNullOrWhiteSpace(inferred) ? defaultRegion : inferred;
                }

                var myServerId = me.GetCurrent().ServerId;
                var myEntry = myServerId > 0
                    ? ev.Servers.FirstOrDefault(s => s.ServerId == myServerId)
                    : null;

                if (myEntry is not null)
                {
                    var opponent = ev.Servers.FirstOrDefault(s => s.Side != myEntry.Side && s.ServerId != myEntry.ServerId)
                        ?? ev.Servers.FirstOrDefault(s => s.ServerId != myEntry.ServerId);
                    if (opponent is not null)
                    {
                        armory.RecordLiveMatchupPacket(ResolveRegionFor(myEntry.ServerId), myEntry.ServerId, opponent.ServerId);
                        return;
                    }
                }

                var side1 = ev.Servers.FirstOrDefault(s => s.Side == 1);
                var side2 = ev.Servers.FirstOrDefault(s => s.Side == 2 && (side1 is null || s.ServerId != side1.ServerId));
                if (side1 is not null && side2 is not null)
                {
                    armory.RecordLiveMatchupPacket(ResolveRegionFor(side1.ServerId), side1.ServerId, side2.ServerId);
                }
                else
                {
                    var distinct = ev.Servers.Select(s => s.ServerId).Where(id => id > 0).Distinct().ToList();
                    if (distinct.Count >= 2)
                    {
                        armory.RecordLiveMatchupPacket(ResolveRegionFor(distinct[0]), distinct[0], distinct[1]);
                    }
                }
            }
            catch
            {
                // Non-fatal live matchup sync
            }
        };

        // Auto-sync respawn timers whenever any of the 56 Field/Abyss Bosses dies live via Npcap (0x8D04 / RemainHp == 0)
        combat.FieldBossKilled += (mobCode, bossName) =>
        {
            try
            {
                timers.MarkBossKilledByCode(mobCode, bossName);
            }
            catch
            {
                // Non-fatal live boss timer sync
            }
        };

        // Auto-update Abyss server pairings whenever live Npcap 0x3645 spots an opponent server
        pvp.AbyssOpponentServerDetected += (region, mySrv, enemySrv) =>
            armory.RecordDetectedAbyssOpponent(region, mySrv, enemySrv);

        // Auto-sync checklists AND shop/Odyle limits when live Npcap loot/dungeons/bosses/Arena occur
        var shopTracker = app.Services.GetRequiredService<ShopTrackerService>();
        var catalogSvc = app.Services.GetRequiredService<Aion2CatalogService>();
        WireChecklistAutomationHooks(combat, pvp, timers, me, shopTracker, catalogSvc);

        // Idempotent startup backfill: immediately reflect today's / this week's already-recorded sessions & loot
        try { shopTracker.SeedFromTodaysActivity(combat, pvp); } catch { }
        try { timers.SeedFromTodaysActivity(combat, pvp); } catch { }

        // Background live timer spawn popup monitor: broadcasts SSE "timer-popup" in sync with alert lead time
        StartTimerPopupMonitorLoop(store, timers, app.Lifetime.ApplicationStopping);

        // Auto-start passive Npcap auto-detect & GitHub Release Auto-Updater on launch
        combat.StartAutoCaptureIfEnabled();
        var updater = app.Services.GetRequiredService<AutoUpdateService>();
        updater.StartBackgroundChecker();

        return new AetherLogHostHandle(app, baseUrl, store, combat, timers);
    }

    private static void MapEndpoints(WebApplication app)
    {
        var sseJsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = false
        };

        // ==================== FAVICON ====================

        app.MapGet("/favicon.ico", () => Results.NoContent());

        // ==================== HEALTH & SYSTEM ====================

        app.MapGet("/api/health", (CombatEngineService combat, Aion2CatalogService catalog) => Results.Ok(new
        {
            status = "ok",
            version = AppVersion,
            edition = AppEdition,
            isAdminClient = IsAdminEdition,
            npcapAvailable = combat.IsNpcapAvailable,
            npcapPath = combat.NpcapPath,
            isAdmin = IsRunningAsAdministrator(),
            overlayRunning = DesktopOverlayCommandHandler is not null || IsOverlayRunning(),
            inProcessDesktop = DesktopOverlayCommandHandler is not null,
            catalogSkills = catalog.SkillsCount,
            catalogMobs = catalog.MobsCount,
            serverTimeUtc = DateTime.UtcNow.ToString("O")
        }));

        // ==================== IN-APP PATCH CHANGELOG (v7.18) ====================

        app.MapGet("/api/changelog", async (
            string? lang,
            ChangelogService changelog,
            ConfigStore store,
            CancellationToken ct) =>
        {
            var effectiveLang = NormalizeApiLanguage(lang, store.GetSettings().Language);
            return Results.Ok(await changelog.GetChangelogAsync(effectiveLang, ct));
        });

        // ==================== GITHUB AUTO-UPDATER ====================

        app.MapGet("/api/update/status", (AutoUpdateService updater) =>
            Results.Ok(updater.GetStatus()));

        app.MapPost("/api/update/check", async (bool? autoDownload, AutoUpdateService updater, CancellationToken ct) =>
        {
            var res = await updater.CheckForUpdatesAsync(ct);
            if (autoDownload == true && res.UpdateAvailable)
            {
                res = await updater.DownloadUpdateAsync(ct);
            }
            return Results.Ok(res);
        });

        app.MapPost("/api/update/download", async (AutoUpdateService updater, CancellationToken ct) =>
            Results.Ok(await updater.DownloadUpdateAsync(ct)));

        app.MapPost("/api/update/install", async (AutoUpdateService updater, CancellationToken ct) =>
            Results.Ok(await updater.InstallUpdateAsync(ct)));

        app.MapPost("/api/system/elevate", (ConfigStore store) =>
        {
            var isEn = (store.GetSettings().Language ?? "de").Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
            if (IsRunningAsAdministrator())
            {
                return Results.Ok(new
                {
                    ok = true,
                    alreadyAdmin = true,
                    message = isEn
                        ? "AetherLog is already running with Administrator privileges."
                        : "AetherLog läuft bereits mit Administratorrechten."
                });
            }

            var handler = DesktopOverlayCommandHandler;
            if (handler is not null)
            {
                handler.Invoke("elevate");
                return Results.Ok(new
                {
                    ok = true,
                    alreadyAdmin = false,
                    inProcessDesktop = true,
                    message = isEn
                        ? "Restart with Administrator privileges requested."
                        : "Neustart mit Administratorrechten angefordert."
                });
            }

            return Results.Ok(new
            {
                ok = false,
                alreadyAdmin = false,
                inProcessDesktop = false,
                message = isEn
                    ? "Please start the server manually from an Administrator console."
                    : "Bitte den Server manuell in einer Administrator-Konsole starten."
            });
        });

        app.MapGet("/api/system/autostart", (ConfigStore store) =>
        {
            var isAdmin = IsRunningAsAdministrator();
            var enabled = OperatingSystem.IsWindows()
                ? IsWindowsAutostartEnabled()
                : store.GetSettings().StartWithWindows;
            return Results.Ok(new
            {
                ok = true,
                enabled,
                isAdmin
            });
        });

        app.MapPost("/api/system/autostart", (SetAutostartRequest req, ConfigStore store) =>
        {
            var isAdmin = IsRunningAsAdministrator();
            var ok = TrySetWindowsAutostart(req.Enabled, out _, out var error);
            var effectiveEnabled = ok
                ? req.Enabled
                : (OperatingSystem.IsWindows() ? IsWindowsAutostartEnabled() : store.GetSettings().StartWithWindows);

            var settings = store.GetSettings();
            if (settings.StartWithWindows != effectiveEnabled)
            {
                settings.StartWithWindows = effectiveEnabled;
                store.SaveSettings(settings);
            }

            return Results.Ok(new
            {
                ok,
                enabled = effectiveEnabled,
                isAdmin,
                error
            });
        });

        app.MapPost("/api/system/shutdown", () =>
        {
            var handler = DesktopOverlayCommandHandler;
            if (handler is not null)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(150);
                    handler.Invoke("shutdown");
                });
                return Results.Ok(new { ok = true });
            }
            return Results.Ok(new { ok = false });
        });

        // ==================== MY CHARACTER & ACCOUNT ROSTER ====================

        app.MapGet("/api/me", (string? lang, CharacterSyncService me) =>
            Results.Ok(me.GetCurrent()));

        app.MapGet("/api/character/me", (string? lang, CharacterSyncService me) =>
            Results.Ok(me.GetCurrent()));

        app.MapGet("/api/me/roster", (AccountRosterService roster) =>
            Results.Ok(roster.GetRosterDtos()));

        app.MapPost("/api/me/roster/resources", (UpdateRosterCharacterResourcesRequest? req, AccountRosterService roster) =>
        {
            if (req is null)
                return Results.BadRequest(new { error = "Resource update payload is required." });
            var updated = roster.UpdateCharacterResources(req);
            return updated is null
                ? Results.NotFound(new { error = "Character not found in roster." })
                : Results.Ok(updated);
        });

        app.MapPost("/api/me/switch", async (string? lang, SwitchMyCharacterRequest req, AccountRosterService roster, CharacterSyncService me, CancellationToken ct) =>
        {
            var reqId = (req.Id ?? "").Trim();
            var reqName = (req.Name ?? "").Trim();
            var key = !string.IsNullOrWhiteSpace(reqId) ? reqId : reqName;
            if (string.IsNullOrWhiteSpace(key))
                return Results.BadRequest(new { error = "Character id or name is required." });

            // Check whether the target already exists in the local roster before deciding between Switch vs Bind
            var existing = roster.GetRoster().FirstOrDefault(c =>
                (!string.IsNullOrWhiteSpace(reqId) && string.Equals(c.Id, reqId, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(reqName) && string.Equals(c.Name, reqName, StringComparison.OrdinalIgnoreCase) &&
                 (req.ServerId is null or <= 0 || c.ServerId == req.ServerId.Value)));

            if (existing is not null)
            {
                return Results.Ok(await me.SwitchActiveAsync(existing.Id, ct, lang));
            }

            if (!string.IsNullOrWhiteSpace(reqName) || !string.IsNullOrWhiteSpace(reqId))
            {
                return Results.Ok(await me.BindManuallyAsync(new BindMyCharacterRequest
                {
                    Id = reqId,
                    Name = reqName,
                    Region = req.Region ?? "eu",
                    ServerId = req.ServerId ?? 0
                }, ct, lang));
            }

            return Results.Ok(await me.SwitchActiveAsync(key, ct, lang));
        });

        app.MapDelete("/api/me/roster/{*id}", (string id, AccountRosterService roster) =>
        {
            var decodedId = Uri.UnescapeDataString(id ?? "").Trim();
            var removed = roster.RemoveCharacter(decodedId);
            return Results.Ok(new { ok = removed, id = decodedId, roster = roster.GetRosterDtos() });
        });

        app.MapPost("/api/me/bind", async (string? lang, BindMyCharacterRequest req, CharacterSyncService me, CancellationToken ct) =>
            Results.Ok(await me.BindManuallyAsync(req, ct, lang)));

        app.MapPost("/api/me/refresh", async (string? lang, CharacterSyncService me, CancellationToken ct) =>
            Results.Ok(await me.RefreshAsync(ct, lang)));

        app.MapPost("/api/character/refresh", async (string? lang, CharacterSyncService me, CancellationToken ct) =>
            Results.Ok(await me.RefreshAsync(ct, lang)));

        // ==================== SETTINGS & PROFILE ====================

        app.MapGet("/api/settings", (ConfigStore store) => Results.Ok(store.GetSettings()));

        app.MapPut("/api/settings", async (
            HttpRequest req,
            ConfigStore store,
            PlayNcArmoryService armory,
            CharacterSyncService me,
            TimerChecklistService timers,
            CancellationToken ct) =>
        {
            var prev = store.GetSettings();
            var prevLang = NormalizeApiLanguage(prev.Language, "de");

            UserSettings? settings;
            string? explicitLang = null;
            bool hasEditHk = false, hasToggleHk = false, hasCombatResetHk = false, hasQuickSearchHk = false, hasNavBackHk = false, hasControlsHk = false;
            try
            {
                using var doc = await JsonDocument.ParseAsync(req.Body, cancellationToken: ct);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    return Results.BadRequest(new { error = "Invalid settings JSON payload." });

                if (TryGetString(doc.RootElement, "language", out var rawLang) && !string.IsNullOrWhiteSpace(rawLang))
                {
                    explicitLang = NormalizeApiLanguage(rawLang, prevLang);
                }

                hasEditHk = TryGetString(doc.RootElement, "overlayEditHotkey", out _);
                hasToggleHk = TryGetString(doc.RootElement, "overlayToggleHotkey", out _);
                hasCombatResetHk = TryGetString(doc.RootElement, "combatResetHotkey", out _);
                hasQuickSearchHk = TryGetString(doc.RootElement, "quickSearchHotkey", out _);
                hasNavBackHk = TryGetString(doc.RootElement, "navBackHotkey", out _);
                if (TryGetPropertyCaseInsensitive(doc.RootElement, "overlay", out var ovNode) && ovNode.ValueKind == JsonValueKind.Object)
                {
                    hasControlsHk = TryGetString(ovNode, "hotkeyControls", out _);
                }

                settings = doc.RootElement.Deserialize<UserSettings>(sseJsonOptions);
            }
            catch
            {
                return Results.BadRequest(new { error = "Invalid settings JSON payload." });
            }

            if (settings is null)
                return Results.BadRequest(new { error = "Settings payload is required." });

            // Never allow a partial/blank payload to silently revert language or custom keybinds back to defaults
            settings.Language = explicitLang ?? prevLang;
            settings.Atmosphere = NormalizeAtmosphere(settings.Atmosphere);
            settings.OverlayEditHotkey = hasEditHk
                ? NormalizeHotkeyOrDefault(settings.OverlayEditHotkey, prev.OverlayEditHotkey, "Ctrl+Shift+L")
                : NormalizeHotkeyOrDefault(prev.OverlayEditHotkey, null, "Ctrl+Shift+L");
            settings.OverlayToggleHotkey = hasToggleHk
                ? NormalizeHotkeyOrDefault(settings.OverlayToggleHotkey, prev.OverlayToggleHotkey, "Ctrl+Shift+O")
                : NormalizeHotkeyOrDefault(prev.OverlayToggleHotkey, null, "Ctrl+Shift+O");
            settings.CombatResetHotkey = hasCombatResetHk
                ? NormalizeHotkeyOrDefault(settings.CombatResetHotkey, prev.CombatResetHotkey, "Ctrl+Shift+R")
                : NormalizeHotkeyOrDefault(prev.CombatResetHotkey, null, "Ctrl+Shift+R");
            settings.QuickSearchHotkey = hasQuickSearchHk
                ? NormalizeHotkeyOrDefault(settings.QuickSearchHotkey, prev.QuickSearchHotkey, "Ctrl+K")
                : NormalizeHotkeyOrDefault(prev.QuickSearchHotkey, null, "Ctrl+K");
            settings.NavBackHotkey = hasNavBackHk
                ? NormalizeHotkeyOrDefault(settings.NavBackHotkey, prev.NavBackHotkey, "Alt+Left")
                : NormalizeHotkeyOrDefault(prev.NavBackHotkey, null, "Alt+Left");
            settings.Overlay ??= prev.Overlay ?? new OverlaySettings();
            settings.Overlay.HotkeyControls = hasControlsHk
                ? NormalizeHotkeyOrDefault(settings.Overlay.HotkeyControls, prev.Overlay?.HotkeyControls, "Alt+E")
                : NormalizeHotkeyOrDefault(prev.Overlay?.HotkeyControls, null, "Alt+E");
            settings.Overlay.AutoHideMode = NormalizeAutoHideMode(settings.Overlay.AutoHideMode);
            SanitizeTimerPopupSettings(settings.Overlay);

            // User Edition protection: regular users cannot break PlayNC API endpoints
            if (!IsAdminEdition)
            {
                settings.ArmoryEndpoints = prev.ArmoryEndpoints ?? new ArmoryEndpointsConfig();
            }

            // Skip redundant disk write & SSE 'settings' broadcast when payload is identical to stored settings
            var prevJson = JsonSerializer.Serialize(prev, sseJsonOptions);
            var nextJson = JsonSerializer.Serialize(settings, sseJsonOptions);
            if (string.Equals(prevJson, nextJson, StringComparison.Ordinal))
            {
                return Results.Ok(prev);
            }

            if (prev.StartWithWindows != settings.StartWithWindows && OperatingSystem.IsWindows())
            {
                TrySetWindowsAutostart(settings.StartWithWindows, out _, out _);
            }

            var saved = store.SaveSettings(settings);
            var nextLang = NormalizeApiLanguage(saved.Language, prevLang);

            if (!string.Equals(prevLang, nextLang, StringComparison.OrdinalIgnoreCase))
            {
                armory.ClearLanguageCaches();
                _ = timers.GetChecklists(nextLang);
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await me.RefreshForLanguageAsync(nextLang, app.Lifetime.ApplicationStopping);
                    }
                    catch
                    {
                        // Non-fatal: active character will re-sync on next refresh if offline
                    }
                });
            }

            return Results.Ok(saved);
        });

        app.MapPost("/api/settings/reset", (ConfigStore store) =>
            Results.Ok(store.ResetSettings()));

        app.MapGet("/api/settings/export", (ConfigStore store) => Results.Ok(new ProfileBundle
        {
            ExportedAtUtc = DateTime.UtcNow.ToString("O"),
            AppVersion = AppVersion,
            Settings = store.GetSettings(),
            Timers = store.GetTimers(),
            Checklists = store.GetChecklists(),
            Builds = store.GetBuilds(),
            Protocol = store.GetProtocol(),
            CharacterSpecialties = store.GetAllCharacterSpecialties()
        }));

        app.MapPost("/api/settings/import", (ProfileBundle bundle, ConfigStore store) =>
        {
            if (bundle.Settings is not null)
            {
                var prev = store.GetSettings();
                bundle.Settings.Language = NormalizeApiLanguage(bundle.Settings.Language, prev.Language);
                bundle.Settings.Atmosphere = NormalizeAtmosphere(bundle.Settings.Atmosphere);
                bundle.Settings.OverlayEditHotkey = NormalizeHotkeyOrDefault(bundle.Settings.OverlayEditHotkey, prev.OverlayEditHotkey, "Ctrl+Shift+L");
                bundle.Settings.OverlayToggleHotkey = NormalizeHotkeyOrDefault(bundle.Settings.OverlayToggleHotkey, prev.OverlayToggleHotkey, "Ctrl+Shift+O");
                bundle.Settings.CombatResetHotkey = NormalizeHotkeyOrDefault(bundle.Settings.CombatResetHotkey, prev.CombatResetHotkey, "Ctrl+Shift+R");
                bundle.Settings.QuickSearchHotkey = NormalizeHotkeyOrDefault(bundle.Settings.QuickSearchHotkey, prev.QuickSearchHotkey, "Ctrl+K");
                bundle.Settings.NavBackHotkey = NormalizeHotkeyOrDefault(bundle.Settings.NavBackHotkey, prev.NavBackHotkey, "Alt+Left");
                bundle.Settings.Overlay ??= prev.Overlay ?? new OverlaySettings();
                bundle.Settings.Overlay.HotkeyControls = NormalizeHotkeyOrDefault(bundle.Settings.Overlay.HotkeyControls, prev.Overlay?.HotkeyControls, "Alt+E");
                bundle.Settings.Overlay.AutoHideMode = NormalizeAutoHideMode(bundle.Settings.Overlay.AutoHideMode);
                SanitizeTimerPopupSettings(bundle.Settings.Overlay);
                if (!IsAdminEdition)
                {
                    bundle.Settings.ArmoryEndpoints = prev.ArmoryEndpoints ?? new ArmoryEndpointsConfig();
                }
                if (prev.StartWithWindows != bundle.Settings.StartWithWindows && OperatingSystem.IsWindows())
                {
                    TrySetWindowsAutostart(bundle.Settings.StartWithWindows, out _, out _);
                }
                store.SaveSettings(bundle.Settings);
            }
            if (bundle.Timers is { Count: > 0 })
                store.SaveTimers(bundle.Timers);
            if (bundle.Checklists is not null &&
                ((bundle.Checklists.Characters?.Count ?? 0) > 0 || (bundle.Checklists.Tasks?.Count ?? 0) > 0))
                store.SaveChecklists(bundle.Checklists);
            if (bundle.Builds is not null)
                store.SaveBuilds(bundle.Builds);
            if (bundle.Protocol is not null && IsAdminEdition)
                store.SaveProtocol(bundle.Protocol);
            if (bundle.CharacterSpecialties is not null)
                store.SaveAllCharacterSpecialties(bundle.CharacterSpecialties);

            return Results.Ok(new ProfileBundle
            {
                ExportedAtUtc = DateTime.UtcNow.ToString("O"),
                AppVersion = AppVersion,
                Settings = store.GetSettings(),
                Timers = store.GetTimers(),
                Checklists = store.GetChecklists(),
                Builds = store.GetBuilds(),
                Protocol = store.GetProtocol(),
                CharacterSpecialties = store.GetAllCharacterSpecialties()
            });
        });

        // ==================== ARMORY & SERVERS ====================

        app.MapGet("/api/armory/servers", async (string? region, string? lang, PlayNcArmoryService armory, CancellationToken ct) =>
            Results.Ok(await armory.GetServersAsync(region, ct, lang)));

        app.MapGet("/api/servers", async (string? region, string? lang, PlayNcArmoryService armory, CancellationToken ct) =>
            Results.Ok(await armory.GetServersAsync(region, ct, lang)));

        app.MapGet("/api/servers/ping", async (string? region, PlayNcArmoryService armory, CancellationToken ct) =>
            Results.Ok(await armory.GetLivePingSnapshotAsync(region, ct)));

        app.MapGet("/api/servers/pairings", (string? region, PlayNcArmoryService armory) =>
            Results.Ok(armory.GetPairingMetadata(region)));

        app.MapPut("/api/servers/pairings", (AbyssServerPairingRequest req, PlayNcArmoryService armory) =>
        {
            var serverA = !string.IsNullOrWhiteSpace(req.ServerA) ? req.ServerA : (req.ElyosServer ?? "");
            var serverB = !string.IsNullOrWhiteSpace(req.ServerB) ? req.ServerB : (req.AsmodianServer ?? "");
            return Results.Ok(armory.UpdateAbyssPairing(req.Region, serverA, serverB));
        });

        app.MapDelete("/api/servers/pairings", (string? region, PlayNcArmoryService armory) =>
            Results.Ok(armory.ResetAbyssPairings(region)));

        app.MapGet("/api/armory/search", async (
            string? keyword,
            string? region,
            string? serverId,
            string? server,
            bool? live,
            string? lang,
            PlayNcArmoryService armory,
            Aion2IndexService aion2Index,
            ConfigStore store,
            CancellationToken ct) =>
        {
            var effectiveLang = NormalizeApiLanguage(lang, store.GetSettings().Language);
            var normalizedRegion = !string.IsNullOrWhiteSpace(region)
                ? PlayNcArmoryService.NormalizeRegion(region)
                : PlayNcArmoryService.NormalizeRegion(store.GetSettings().DefaultRegion);

            var effectiveServerId = serverId;
            if (string.IsNullOrWhiteSpace(effectiveServerId) && !string.IsNullOrWhiteSpace(server))
            {
                var resolved = await aion2Index.ResolveServerFromDirectoryAsync(normalizedRegion, server, ct);
                if (resolved.HasValue && resolved.Value.ServerId > 0)
                {
                    effectiveServerId = resolved.Value.ServerId.ToString();
                    normalizedRegion = PlayNcArmoryService.NormalizeRegion(resolved.Value.Region);
                }
            }

            var res = await armory.SearchAsync(keyword, normalizedRegion, effectiveServerId, live, ct, effectiveLang);
            if ((res.Results is null || res.Results.Count == 0)
                && !string.IsNullOrWhiteSpace(keyword)
                && !string.IsNullOrWhiteSpace(server))
            {
                var fallback = await aion2Index.GetCharacterDetailFromIndexAsync(normalizedRegion, server, keyword.Trim(), ct);
                if (fallback is not null)
                {
                    res = new ArmorySearchResponse
                    {
                        Source = "aion2index",
                        Results = new List<CharacterSummaryDto>
                        {
                            new()
                            {
                                Id = fallback.Id,
                                Name = fallback.Name,
                                Server = fallback.Server,
                                ServerId = fallback.ServerId,
                                Region = PlayNcArmoryService.NormalizeRegion(fallback.Region),
                                Faction = fallback.Faction,
                                ClassName = fallback.ClassName,
                                Level = fallback.Level,
                                CombatPower = fallback.CombatPower,
                                Legion = fallback.Legion,
                                ServerRank = fallback.ServerRank,
                                ProfileImageUrl = fallback.ProfileImageUrl
                            }
                        }
                    };
                }
            }

            return Results.Ok(res);
        });

        async Task<IResult> HandleGetArmoryCharacterAsync(
            string? id,
            string? name,
            string? region,
            int? serverId,
            string? server,
            bool? live,
            bool? deep,
            string? lang,
            HttpContext httpCtx,
            PlayNcArmoryService armory,
            LegionService legion,
            ConfigStore store,
            CancellationToken ct)
        {
            var fallbackName = !string.IsNullOrWhiteSpace(name)
                ? name.Trim()
                : httpCtx.Request.Query["name"].FirstOrDefault()?.Trim();
            var effectiveId = !string.IsNullOrWhiteSpace(id) ? id.Trim() : (fallbackName ?? "");
            if (string.IsNullOrWhiteSpace(effectiveId))
                return Results.BadRequest(new { error = "Character id or name is required." });

            var effectiveServer = !string.IsNullOrWhiteSpace(server)
                ? server.Trim()
                : (httpCtx.Request.Query["serverSlug"].FirstOrDefault()?.Trim()
                   ?? httpCtx.Request.Query["serverName"].FirstOrDefault()?.Trim());

            var inferredFromServerId = serverId is > 0
                ? PlayNcArmoryService.InferRegionFromServerId(serverId.Value)
                : null;
            var effectiveRegion = !string.IsNullOrWhiteSpace(region)
                ? PlayNcArmoryService.NormalizeRegion(region)
                : (!string.IsNullOrWhiteSpace(inferredFromServerId)
                    ? inferredFromServerId
                    : PlayNcArmoryService.NormalizeRegion(store.GetSettings().DefaultRegion));

            var effectiveLang = NormalizeApiLanguage(lang, store.GetSettings().Language);
            var res = await armory.GetCharacterDetailByNameOrIdAsync(
                effectiveId,
                effectiveRegion,
                serverId,
                effectiveServer,
                live,
                ct,
                deep ?? true,
                effectiveLang,
                fallbackName: fallbackName);

            var detail = res?.Character;
            if (detail is not null)
            {
                var effServerId = detail.ServerId > 0 ? detail.ServerId : (serverId ?? 0);
                var effRegion = !string.IsNullOrWhiteSpace(detail.Region)
                    ? PlayNcArmoryService.NormalizeRegion(detail.Region)
                    : effectiveRegion;

                if (!string.IsNullOrWhiteSpace(detail.Id) && !string.IsNullOrWhiteSpace(detail.Name))
                {
                    try
                    {
                        legion.CacheResolvedCharacterId(
                            detail.Name,
                            detail.Id,
                            effServerId,
                            effRegion,
                            detail.Legion);
                    }
                    catch
                    {
                        // Non-fatal PlayNC ID caching
                    }
                }

                if (store.GetSettings().AutoScanLegionOnArmory && !string.IsNullOrWhiteSpace(detail.Legion))
                {
                    try
                    {
                        legion.EnsureBackgroundScanForCharacter(
                            detail.Legion,
                            effServerId,
                            effRegion,
                            detail.Faction);
                    }
                    catch
                    {
                        // Non-fatal silent background legion scan
                    }
                }
            }

            return Results.Ok(res);
        }

        app.MapGet("/api/armory/character", (
            string? id,
            string? name,
            string? region,
            int? serverId,
            string? server,
            bool? live,
            bool? deep,
            string? lang,
            HttpContext httpCtx,
            PlayNcArmoryService armory,
            LegionService legion,
            ConfigStore store,
            CancellationToken ct) =>
            HandleGetArmoryCharacterAsync(id, name, region, serverId, server, live, deep, lang, httpCtx, armory, legion, store, ct));

        app.MapGet("/api/armory/detail", (
            string? id,
            string? name,
            string? region,
            int? serverId,
            string? server,
            bool? live,
            bool? deep,
            string? lang,
            HttpContext httpCtx,
            PlayNcArmoryService armory,
            LegionService legion,
            ConfigStore store,
            CancellationToken ct) =>
            HandleGetArmoryCharacterAsync(id, name, region, serverId, server, live, deep, lang, httpCtx, armory, legion, store, ct));

        app.MapGet("/api/armory/character/deep", (
            string? id,
            string? name,
            string? region,
            int? serverId,
            string? server,
            bool? live,
            string? lang,
            HttpContext httpCtx,
            PlayNcArmoryService armory,
            LegionService legion,
            ConfigStore store,
            CancellationToken ct) =>
            HandleGetArmoryCharacterAsync(id, name, region, serverId, server, live, true, lang, httpCtx, armory, legion, store, ct));

        app.MapGet("/api/armory/character/{*id}", (
            string id,
            string? name,
            string? region,
            int? serverId,
            string? server,
            bool? live,
            bool? deep,
            string? lang,
            HttpContext httpCtx,
            PlayNcArmoryService armory,
            LegionService legion,
            ConfigStore store,
            CancellationToken ct) =>
            HandleGetArmoryCharacterAsync(id, name, region, serverId, server, live, deep, lang, httpCtx, armory, legion, store, ct));

        app.MapGet("/api/armory/specialties", (
            string? id,
            string? characterId,
            string? region,
            int? serverId,
            ConfigStore store) =>
        {
            var cid = !string.IsNullOrWhiteSpace(characterId) ? characterId : (id ?? "");
            if (string.IsNullOrWhiteSpace(cid))
                return Results.BadRequest(new { error = "characterId is required" });
            var rec = store.GetCharacterSpecialties(region, serverId ?? 0, cid);
            return Results.Ok(rec);
        });

        app.MapPut("/api/armory/specialties", (
            UpdateCharacterSpecialtiesRequest req,
            ConfigStore store,
            PlayNcArmoryService armory) =>
        {
            if (string.IsNullOrWhiteSpace(req.CharacterId))
                return Results.BadRequest(new { error = "characterId is required" });
            var saved = store.UpsertCharacterSpecialties(req);
            armory.RefreshCachedCharacterSpecialties(req.Region, req.ServerId, req.CharacterId);
            return Results.Ok(new { ok = true, record = saved });
        });

        app.MapDelete("/api/armory/specialties", (
            string? id,
            string? characterId,
            string? region,
            int? serverId,
            ConfigStore store,
            PlayNcArmoryService armory) =>
        {
            var cid = !string.IsNullOrWhiteSpace(characterId) ? characterId : (id ?? "");
            if (string.IsNullOrWhiteSpace(cid))
                return Results.BadRequest(new { error = "characterId is required" });
            var removed = store.DeleteCharacterSpecialties(region, serverId ?? 0, cid);
            armory.RefreshCachedCharacterSpecialties(region, serverId ?? 0, cid);
            return Results.Ok(new { ok = true, removed });
        });

        app.MapGet("/api/armory/daevanion", async (
            string id,
            string? region,
            int? serverId,
            int? boardId,
            string? lang,
            PlayNcArmoryService armory,
            ConfigStore store,
            CancellationToken ct) =>
        {
            var effectiveLang = NormalizeApiLanguage(lang, store.GetSettings().Language);
            var board = await armory.GetDaevanionBoardAsync(id, region, serverId, boardId ?? 11, ct, effectiveLang);
            return Results.Ok(board);
        });

        async Task<IResult> EvaluateSoulResonanceAsync(
            string? id,
            string? region,
            int? serverId,
            string? mode,
            string? lang,
            PlayNcArmoryService armory,
            CharacterSyncService me,
            SoulResonanceService resonance,
            CancellationToken ct)
        {
            CharacterDetailDto? profile = null;
            if (!string.IsNullOrWhiteSpace(id))
            {
                var res = await armory.GetCharacterAsync(id, region, serverId, true, ct, deep: true, lang: lang);
                profile = res.Character;
            }
            else
            {
                profile = me.GetCurrent().Profile;
            }

            if (profile is null)
                return Results.NotFound(new { error = "Character not found" });

            var report = resonance.Evaluate(profile, string.IsNullOrWhiteSpace(mode) ? "pve" : mode, lang);
            return Results.Ok(report);
        }

        app.MapGet("/api/armory/resonance", EvaluateSoulResonanceAsync);
        app.MapGet("/api/soul-resonance", EvaluateSoulResonanceAsync);

        app.MapGet("/api/armory/pinned", (PlayNcArmoryService armory) =>
            Results.Ok(armory.GetPinned()));

        app.MapPost("/api/armory/pinned", (CharacterSummaryDto character, PlayNcArmoryService armory) =>
            Results.Ok(armory.PinCharacter(character)));

        app.MapDelete("/api/armory/pinned/{id}", (string id, PlayNcArmoryService armory) =>
            Results.Ok(armory.UnpinCharacter(id)));

        // ==================== AION2INDEX RANKINGS, PROGRESSION HISTORY & GENUS INSIGHT (v7.17) ====================

        app.MapGet("/api/rankings", async (
            string? region,
            string? server,
            string? classKey,
            string? faction,
            string? mode,
            int? page,
            int? limit,
            HttpContext httpCtx,
            Aion2IndexService aion2Index,
            CancellationToken ct) =>
        {
            var effectiveClass = httpCtx.Request.Query["class"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(effectiveClass))
                effectiveClass = classKey;

            var res = await aion2Index.GetRankingsAsync(
                region,
                server,
                effectiveClass,
                faction,
                mode,
                page ?? 1,
                limit ?? 50,
                ct);
            return Results.Ok(res);
        });

        app.MapGet("/api/rankings/dps/catalog", async (
            string? region,
            InstanceDpsRankingService instanceDps,
            CancellationToken ct) =>
            Results.Ok(await instanceDps.GetCatalogAsync(region, ct)));

        app.MapGet("/api/rankings/dps", async (
            string? region,
            int? dungeonId,
            int? bossMobCode,
            string? className,
            string? meter,
            int? minDuration,
            int? limit,
            HttpContext httpCtx,
            InstanceDpsRankingService instanceDps,
            CancellationToken ct) =>
        {
            var effectiveClass = !string.IsNullOrWhiteSpace(className)
                ? className
                : httpCtx.Request.Query["class"].FirstOrDefault();

            return Results.Ok(await instanceDps.GetRankingsAsync(
                region,
                dungeonId,
                bossMobCode,
                effectiveClass,
                meter,
                minDuration ?? 10,
                limit ?? 50,
                ct));
        });

        app.MapGet("/api/armory/history", async (
            string? region,
            string? server,
            string? name,
            string? days,
            Aion2IndexService aion2Index,
            CancellationToken ct) =>
        {
            int parsedDays = 30;
            if (!string.IsNullOrWhiteSpace(days))
            {
                var trimmed = days.Trim();
                if (string.Equals(trimmed, "all", StringComparison.OrdinalIgnoreCase))
                    parsedDays = 0;
                else if (int.TryParse(trimmed, out var d))
                    parsedDays = d;
            }

            var res = await aion2Index.GetCharacterHistoryAsync(region, server, name, parsedDays, ct);
            return Results.Ok(res);
        });

        app.MapGet("/api/armory/genus", async (
            string? region,
            string? server,
            string? name,
            Aion2IndexService aion2Index,
            CancellationToken ct) =>
        {
            var res = await aion2Index.GetGenusInsightAsync(region, server, name, ct);
            return Results.Ok(res);
        });

        // ==================== LEGION DATABASE & ROSTER ====================

        // ==================== FAVORITE LEGIONS (v7.18) ====================

        app.MapGet("/api/legion/favorites", (LegionService legion) =>
            Results.Ok(new { ok = true, favorites = legion.GetFavoriteLegions() }));

        app.MapPost("/api/legion/favorites/toggle", (FavoriteLegionEntry? req, LegionService legion) =>
        {
            if (req is null || string.IsNullOrWhiteSpace(req.LegionName))
                return Results.BadRequest(new { ok = false, error = "Legion name is required." });

            var (isFavorite, favorites) = legion.ToggleFavoriteLegion(req);
            return Results.Ok(new { ok = true, isFavorite, favorites });
        });

        app.MapDelete("/api/legion/favorites/{*key}", (string key, LegionService legion) =>
        {
            var decodedKey = Uri.UnescapeDataString(key ?? "");
            var favorites = legion.RemoveFavoriteLegion(decodedKey);
            return Results.Ok(new { ok = true, key = decodedKey, favorites });
        });

        app.MapGet("/api/armory/legion", async (
            string? name,
            string? legionName,
            int? serverId,
            string? region,
            LegionService legion,
            CancellationToken ct) =>
        {
            var effectiveName = !string.IsNullOrWhiteSpace(name) ? name : (legionName ?? "");
            if (string.IsNullOrWhiteSpace(effectiveName))
                return Results.BadRequest(new { error = "Legion name is required." });

            var roster = await legion.GetLegionAsync(effectiveName, serverId ?? 0, region, ct);
            return Results.Ok(roster);
        });

        app.MapPost("/api/armory/legion/member", async (
            AddLegionMemberRequest req,
            LegionService legion,
            CancellationToken ct) =>
        {
            var result = await legion.AddMemberAsync(req, ct);
            return Results.Ok(result);
        });

        app.MapPost("/api/armory/legion/batch", async (
            BatchImportLegionRequest req,
            LegionService legion,
            CancellationToken ct) =>
        {
            var result = await legion.BatchImportMembersAsync(req, ct);
            return Results.Ok(result);
        });

        app.MapPost("/api/armory/legion/discover", async (
            string? name,
            string? legionName,
            int? serverId,
            string? region,
            string? faction,
            bool? deepScan,
            HttpRequest req,
            LegionService legion,
            CancellationToken ct) =>
        {
            var effName = !string.IsNullOrWhiteSpace(name) ? name : (legionName ?? "");
            var effServerId = serverId ?? 0;
            var effRegion = region ?? "";
            var effFaction = faction;
            var effDeepScan = deepScan ?? true;

            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(req.Body, cancellationToken: ct);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (string.IsNullOrWhiteSpace(effName))
                        {
                            if (TryGetString(doc.RootElement, "legionName", out var bLeg) && !string.IsNullOrWhiteSpace(bLeg))
                                effName = bLeg;
                            else if (TryGetString(doc.RootElement, "name", out var bName) && !string.IsNullOrWhiteSpace(bName))
                                effName = bName;
                        }
                        if (effServerId <= 0 && TryGetInt(doc.RootElement, "serverId", out var bSrv) && bSrv > 0)
                            effServerId = bSrv;
                        if (string.IsNullOrWhiteSpace(effRegion) && TryGetString(doc.RootElement, "region", out var bReg) && !string.IsNullOrWhiteSpace(bReg))
                            effRegion = bReg;
                        if (string.IsNullOrWhiteSpace(effFaction) && TryGetString(doc.RootElement, "faction", out var bFac) && !string.IsNullOrWhiteSpace(bFac))
                            effFaction = bFac;
                        if (deepScan is null && TryGetBool(doc.RootElement, "deepScan", out var bDeep))
                            effDeepScan = bDeep;
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(effName))
                return Results.BadRequest(new { error = "Legion name is required." });

            var status = legion.StartDiscovery(new DiscoverLegionRequest
            {
                LegionName = effName.Trim(),
                ServerId = effServerId,
                Region = effRegion,
                Faction = effFaction,
                DeepScan = effDeepScan
            });
            return Results.Ok(status);
        });

        app.MapGet("/api/armory/legion/discover/status", (
            string? name,
            string? legionName,
            int? serverId,
            string? region,
            LegionService legion) =>
        {
            var effectiveName = !string.IsNullOrWhiteSpace(name) ? name : (legionName ?? "");
            if (string.IsNullOrWhiteSpace(effectiveName))
                return Results.BadRequest(new { error = "Legion name is required." });

            var status = legion.GetDiscoveryStatus(effectiveName, serverId ?? 0, region);
            return Results.Ok(status);
        });

        app.MapPost("/api/armory/legion/discover/stop", async (
            string? name,
            string? legionName,
            int? serverId,
            string? region,
            HttpRequest req,
            LegionService legion,
            CancellationToken ct) =>
        {
            var effName = !string.IsNullOrWhiteSpace(name) ? name : (legionName ?? "");
            var effServerId = serverId ?? 0;
            var effRegion = region;

            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(req.Body, cancellationToken: ct);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (string.IsNullOrWhiteSpace(effName))
                        {
                            if (TryGetString(doc.RootElement, "legionName", out var bLeg) && !string.IsNullOrWhiteSpace(bLeg))
                                effName = bLeg;
                            else if (TryGetString(doc.RootElement, "name", out var bName) && !string.IsNullOrWhiteSpace(bName))
                                effName = bName;
                        }
                        if (effServerId <= 0 && TryGetInt(doc.RootElement, "serverId", out var bSrv) && bSrv > 0)
                            effServerId = bSrv;
                        if (string.IsNullOrWhiteSpace(effRegion) && TryGetString(doc.RootElement, "region", out var bReg) && !string.IsNullOrWhiteSpace(bReg))
                            effRegion = bReg;
                    }
                }
                catch { }
            }

            var status = legion.StopDiscovery(effName, effServerId, effRegion);
            return Results.Ok(status);
        });

        app.MapPost("/api/armory/legion/refresh", async (
            string? name,
            string? legionName,
            int? serverId,
            string? region,
            string? faction,
            bool? deepScan,
            bool? asyncMode,
            HttpRequest req,
            LegionService legion,
            CancellationToken ct) =>
        {
            var effName = !string.IsNullOrWhiteSpace(name) ? name : (legionName ?? "");
            var effServerId = serverId ?? 0;
            var effRegion = region;
            var effFaction = faction;
            var effDeepScan = deepScan ?? true;
            var effAsync = asyncMode ?? string.Equals(req.Query["async"].ToString(), "true", StringComparison.OrdinalIgnoreCase);

            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(req.Body, cancellationToken: ct);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (string.IsNullOrWhiteSpace(effName))
                        {
                            if (TryGetString(doc.RootElement, "legionName", out var bLeg) && !string.IsNullOrWhiteSpace(bLeg))
                                effName = bLeg;
                            else if (TryGetString(doc.RootElement, "name", out var bName) && !string.IsNullOrWhiteSpace(bName))
                                effName = bName;
                        }
                        if (effServerId <= 0 && TryGetInt(doc.RootElement, "serverId", out var bSrv) && bSrv > 0)
                            effServerId = bSrv;
                        if (string.IsNullOrWhiteSpace(effRegion) && TryGetString(doc.RootElement, "region", out var bReg) && !string.IsNullOrWhiteSpace(bReg))
                            effRegion = bReg;
                        if (string.IsNullOrWhiteSpace(effFaction) && TryGetString(doc.RootElement, "faction", out var bFac) && !string.IsNullOrWhiteSpace(bFac))
                            effFaction = bFac;
                        if (deepScan is null && TryGetBool(doc.RootElement, "deepScan", out var bDeep))
                            effDeepScan = bDeep;
                        if (!effAsync && TryGetBool(doc.RootElement, "async", out var bAsync) && bAsync)
                            effAsync = true;
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(effName))
                return Results.BadRequest(new { error = "Legion name is required." });

            if (effAsync)
            {
                var status = legion.StartDiscovery(new DiscoverLegionRequest
                {
                    LegionName = effName.Trim(),
                    ServerId = effServerId,
                    Region = effRegion ?? "",
                    Faction = effFaction,
                    DeepScan = effDeepScan
                });
                return Results.Ok(status);
            }

            var refreshed = await legion.RefreshLegionAsync(effName, effServerId, effRegion, ct);
            return Results.Ok(refreshed);
        });

        // ==================== NEURAL VOICE TTS ====================

        app.MapGet("/api/voice/voices", (VoiceTtsService tts) =>
            Results.Ok(tts.GetAvailableVoices()));

        app.MapGet("/api/voice/speak", async (
            string? text,
            string? lang,
            string? voice,
            VoiceTtsService tts,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(text))
                return Results.NoContent();

            var audioBytes = await tts.SynthesizeAsync(text, lang, voice, ct);
            if (audioBytes is null || audioBytes.Length == 0)
                return Results.NoContent();

            return Results.File(audioBytes, "audio/mpeg");
        });

        // ==================== PRE-BUILDER & META GUIDES ====================

        app.MapGet("/api/prebuilder/meta", (string? className, string? mode, int? level, string? lang, SoulResonanceService resonance) =>
            Results.Ok(resonance.GetClassMetaGuide(
                string.IsNullOrWhiteSpace(className) ? "Gladiator" : className,
                string.IsNullOrWhiteSpace(mode) ? "pve" : mode,
                level ?? 45,
                lang)));

        app.MapGet("/api/prebuilder/drafts", (ConfigStore store) =>
            Results.Ok(store.GetPreBuilderDrafts()));

        app.MapPost("/api/prebuilder/drafts", (PreBuilderDraftDto draft, ConfigStore store) =>
        {
            draft.Id = string.IsNullOrWhiteSpace(draft.Id)
                ? "drf-" + Guid.NewGuid().ToString("N")[..8]
                : draft.Id.Trim();
            draft.Name = string.IsNullOrWhiteSpace(draft.Name) ? $"{draft.ClassName} Pre-Build" : draft.Name.Trim();
            draft.SkillLevels ??= new();
            draft.DaevanionSelectedNodes ??= new();
            draft.ArcanaSlots ??= new();
            draft.UpdatedAtUtc = DateTime.UtcNow.ToString("O");

            store.Update("prebuilder-drafts.json", () => new List<PreBuilderDraftDto>(), list =>
            {
                var idx = list.FindIndex(d => string.Equals(d.Id, draft.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) list[idx] = draft;
                else list.Insert(0, draft);
                return list;
            });

            return Results.Ok(draft);
        });

        app.MapDelete("/api/prebuilder/drafts/{id}", (string id, ConfigStore store) =>
        {
            bool deleted = false;
            store.Update("prebuilder-drafts.json", () => new List<PreBuilderDraftDto>(), list =>
            {
                deleted = list.RemoveAll(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;
                return list;
            });
            return Results.Ok(new { ok = deleted, id });
        });

        // ==================== COMBAT / DPS / NPCAP / SSE ====================

        app.MapGet("/api/combat/devices", (CombatEngineService combat) =>
            Results.Ok(combat.GetDevices()));

        app.MapGet("/api/combat/state", (CombatEngineService combat) =>
            Results.Ok(EnrichCombatSnapshot(combat.GetSnapshot(), combat)));

        app.MapGet("/api/combat/snapshot", (CombatEngineService combat) =>
            Results.Ok(EnrichCombatSnapshot(combat.GetSnapshot(), combat)));

        app.MapGet("/api/combat/telemetry", (CombatEngineService combat) =>
            Results.Ok(combat.GetLiveTelemetrySnapshot()));

        app.MapGet("/api/combat/stream", async (
            HttpContext ctx,
            CombatEngineService combat,
            ConfigStore store,
            CharacterSyncService me,
            PvpTrackerService pvp,
            TimerChecklistService timers,
            CancellationToken ct) =>
        {
            ctx.Response.Headers.ContentType = "text/event-stream; charset=utf-8";
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers.Connection = "keep-alive";
            ctx.Response.Headers["X-Accel-Buffering"] = "no";

            var outChannel = Channel.CreateBounded<(string EventName, string Json)>(new BoundedChannelOptions(64)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            });

            void TryPushPvpState()
            {
                try
                {
                    var json = JsonSerializer.Serialize(pvp.GetStateResponse(), sseJsonOptions);
                    outChannel.Writer.TryWrite(("pvp", json));
                }
                catch { }
            }

            void TryPushTelemetry()
            {
                try
                {
                    var json = JsonSerializer.Serialize(combat.GetLiveTelemetrySnapshot(), sseJsonOptions);
                    outChannel.Writer.TryWrite(("telemetry", json));
                }
                catch { }
            }

            string? lastPushedSettingsJson = null;
            void OnSettingsChanged(UserSettings updated)
            {
                try
                {
                    var current = store.GetSettings();
                    current.Language = NormalizeApiLanguage(current.Language, "de");
                    var json = JsonSerializer.Serialize(current, sseJsonOptions);
                    var prevJson = Interlocked.Exchange(ref lastPushedSettingsJson, json);
                    if (string.Equals(prevJson, json, StringComparison.Ordinal))
                        return;
                    outChannel.Writer.TryWrite(("settings", json));
                }
                catch { }
            }

            void OnCharacterUpdated(DetectedCharacterDto updated)
            {
                try
                {
                    var json = JsonSerializer.Serialize(updated, sseJsonOptions);
                    outChannel.Writer.TryWrite(("my-character", json));
                }
                catch { }
            }

            void OnAbyssLootRecorded(AbyssLootItemDto loot)
            {
                try
                {
                    var json = JsonSerializer.Serialize(loot, sseJsonOptions);
                    outChannel.Writer.TryWrite(("abyss-loot", json));
                }
                catch { }
                TryPushPvpState();
                TryPushTelemetry();
            }

            void OnAbyssSessionChanged(AbyssSessionDetailDto _, string __) => TryPushPvpState();
            void OnArenaMatchRecorded(ArenaSolitudeMatchDto _) => TryPushPvpState();
            void OnActiveArenaMatchChanged(ActiveArenaMatchDto? _) => TryPushPvpState();
            void OnAbyssMatchupObserved(Aion2AbyssMatchupEvent _) => TryPushPvpState();
            void OnAbyssArtifactsUpdated(Aion2AbyssZoneEvent _) => TryPushPvpState();
            void OnBossKillSynced(TimerEventItem synced)
            {
                try
                {
                    var json = JsonSerializer.Serialize(synced, sseJsonOptions);
                    outChannel.Writer.TryWrite(("boss-killed", json));
                }
                catch { }
            }

            var shopSvc = ctx.RequestServices.GetRequiredService<ShopTrackerService>();
            var updateSvc = ctx.RequestServices.GetRequiredService<AutoUpdateService>();
            void OnShopTrackerUpdated(ShopTrackerResponseDto updatedShop)
            {
                try
                {
                    var json = JsonSerializer.Serialize(EnrichShopTrackerResponse(updatedShop), sseJsonOptions);
                    outChannel.Writer.TryWrite(("shop-tracker", json));
                }
                catch { }
            }

            void OnUpdateStatusChanged(UpdateStatusDto updatedStatus)
            {
                try
                {
                    var json = JsonSerializer.Serialize(updatedStatus, sseJsonOptions);
                    outChannel.Writer.TryWrite(("update-status", json));
                }
                catch { }
            }

            void OnChecklistsChanged(ChecklistResponseDto updatedChecklists)
            {
                try
                {
                    var json = JsonSerializer.Serialize(updatedChecklists, sseJsonOptions);
                    outChannel.Writer.TryWrite(("checklists", json));
                }
                catch { }
            }

            void OnTimerPopupBroadcast(TimerPopupEventDto popup)
            {
                try
                {
                    var json = JsonSerializer.Serialize(popup, sseJsonOptions);
                    outChannel.Writer.TryWrite(("timer-popup", json));
                }
                catch { }
            }

            store.SettingsChanged += OnSettingsChanged;
            me.CharacterUpdated += OnCharacterUpdated;
            pvp.AbyssLootRecorded += OnAbyssLootRecorded;
            pvp.AbyssSessionChanged += OnAbyssSessionChanged;
            pvp.ArenaMatchRecorded += OnArenaMatchRecorded;
            pvp.ActiveArenaMatchChanged += OnActiveArenaMatchChanged;
            combat.AbyssMatchupObserved += OnAbyssMatchupObserved;
            combat.AbyssArtifactsUpdated += OnAbyssArtifactsUpdated;
            timers.BossKillSynced += OnBossKillSynced;
            timers.ChecklistsChanged += OnChecklistsChanged;
            shopSvc.ShopTrackerUpdated += OnShopTrackerUpdated;
            updateSvc.StatusChanged += OnUpdateStatusChanged;
            TimerPopupBroadcast += OnTimerPopupBroadcast;

            // Emit initial telemetry, PvP & update state immediately on connect
            TryPushTelemetry();
            TryPushPvpState();
            OnUpdateStatusChanged(updateSvc.GetStatus());

            using var pumpCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            long lastTelemetryPushMs = 0;

            var snapshotPump = Task.Run(async () =>
            {
                try
                {
                    await foreach (var snap in combat.SubscribeAsync(pumpCts.Token))
                    {
                        var json = JsonSerializer.Serialize(EnrichCombatSnapshot(snap, combat), sseJsonOptions);
                        outChannel.Writer.TryWrite(("snapshot", json));

                        long nowMs = Environment.TickCount64;
                        if (nowMs - Interlocked.Read(ref lastTelemetryPushMs) >= 250)
                        {
                            Interlocked.Exchange(ref lastTelemetryPushMs, nowMs);
                            TryPushTelemetry();
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Normal disconnect
                }
                finally
                {
                    outChannel.Writer.TryComplete();
                }
            }, CancellationToken.None);

            // Periodic background telemetry & PvP refresh ticker for idle/buff/cooldown countdowns
            var periodicPump = Task.Run(async () =>
            {
                int tick = 0;
                try
                {
                    while (!pumpCts.Token.IsCancellationRequested)
                    {
                        await Task.Delay(1200, pumpCts.Token);
                        tick++;

                        long nowMs = Environment.TickCount64;
                        if (nowMs - Interlocked.Read(ref lastTelemetryPushMs) >= 1000)
                        {
                            Interlocked.Exchange(ref lastTelemetryPushMs, nowMs);
                            TryPushTelemetry();
                        }

                        if (tick % 4 == 0)
                        {
                            TryPushPvpState();
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Normal disconnect
                }
            }, CancellationToken.None);

            Task<bool>? waitReadTask = null;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    waitReadTask ??= outChannel.Reader.WaitToReadAsync(ct).AsTask();
                    using var keepaliveCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var keepaliveTask = Task.Delay(TimeSpan.FromSeconds(15), keepaliveCts.Token);
                    var completed = await Task.WhenAny(waitReadTask, keepaliveTask);

                    if (completed == waitReadTask)
                    {
                        keepaliveCts.Cancel();
                        var canRead = await waitReadTask;
                        waitReadTask = null;
                        if (!canRead)
                            break;

                        while (outChannel.Reader.TryRead(out var msg))
                        {
                            await ctx.Response.WriteAsync($"event: {msg.EventName}\ndata: {msg.Json}\n\n", ct);
                        }
                        await ctx.Response.Body.FlushAsync(ct);
                    }
                    else
                    {
                        await ctx.Response.WriteAsync(": keepalive\n\n", ct);
                        await ctx.Response.Body.FlushAsync(ct);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Client disconnected cleanly
            }
            catch (IOException)
            {
                // Abrupt socket reset by SSE client
            }
            catch (ObjectDisposedException)
            {
                // Response stream already disposed on disconnect
            }
            finally
            {
                store.SettingsChanged -= OnSettingsChanged;
                me.CharacterUpdated -= OnCharacterUpdated;
                pvp.AbyssLootRecorded -= OnAbyssLootRecorded;
                pvp.AbyssSessionChanged -= OnAbyssSessionChanged;
                pvp.ArenaMatchRecorded -= OnArenaMatchRecorded;
                pvp.ActiveArenaMatchChanged -= OnActiveArenaMatchChanged;
                combat.AbyssMatchupObserved -= OnAbyssMatchupObserved;
                combat.AbyssArtifactsUpdated -= OnAbyssArtifactsUpdated;
                timers.BossKillSynced -= OnBossKillSynced;
                timers.ChecklistsChanged -= OnChecklistsChanged;
                shopSvc.ShopTrackerUpdated -= OnShopTrackerUpdated;
                updateSvc.StatusChanged -= OnUpdateStatusChanged;
                TimerPopupBroadcast -= OnTimerPopupBroadcast;
                try { pumpCts.Cancel(); } catch { }
                outChannel.Writer.TryComplete();
                try { await snapshotPump; } catch { }
                try { await periodicPump; } catch { }
            }
        });

        app.MapPost("/api/combat/simulator/start", async (HttpRequest req, CombatEngineService combat) =>
        {
            StartSimRequest? body = null;
            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    body = await JsonSerializer.DeserializeAsync<StartSimRequest>(req.Body, ConfigStore.JsonOptions);
                }
                catch
                {
                    // Ignore malformed/empty body and start default encounter
                }
            }
            return Results.Ok(combat.StartSimulator(body?.Encounter));
        });

        app.MapPost("/api/combat/simulator/stop", (CombatEngineService combat) =>
            Results.Ok(combat.StopSimulator()));

        app.MapPost("/api/combat/capture/start", (StartCaptureRequest? req, CombatEngineService combat) =>
        {
            var (started, error, snapshot) = combat.StartCapture(req?.DeviceName ?? "", req?.Filter);
            return started
                ? Results.Ok(snapshot)
                : Results.BadRequest(new { error, snapshot });
        });

        app.MapPost("/api/combat/capture/stop", (CombatEngineService combat) =>
            Results.Ok(combat.StopCapture()));

        app.MapPost("/api/combat/reset", (CombatEngineService combat) =>
            Results.Ok(combat.Reset()));

        app.MapGet("/api/combat/history", (CombatEngineService combat) =>
            Results.Ok(combat.GetHistory()));

        app.MapDelete("/api/combat/history/{id}", (string id, CombatEngineService combat) =>
        {
            var deleted = combat.DeleteHistory(id);
            return Results.Ok(new { ok = deleted, id });
        });

        app.MapGet("/api/combat/protocol", (ConfigStore store) =>
            Results.Ok(store.GetProtocol()));

        app.MapPut("/api/combat/protocol", (ProtocolConfig protocol, ConfigStore store) =>
        {
            if (!IsAdminEdition)
            {
                return Results.Json(
                    new { error = "Protocol & Opcode editing is restricted to the AetherLog Admin Client." },
                    statusCode: StatusCodes.Status403Forbidden);
            }
            return Results.Ok(store.SaveProtocol(protocol));
        });

        // ==================== COMMUNITY META, KISK.APP & SPECIALTY TRACKER ====================

        app.MapGet("/api/kisk/meta", async (
            string? region,
            string? server,
            KiskApiService kisk,
            CancellationToken ct) =>
            Results.Ok(await kisk.GetMetaOverviewAsync(string.IsNullOrWhiteSpace(region) ? "eu" : region, server, ct)));

        app.MapGet("/api/kisk/battles", async (
            string? region,
            string? server,
            int? days,
            KiskApiService kisk,
            CancellationToken ct) =>
            Results.Ok(await kisk.GetRecentBattlesAsync(
                string.IsNullOrWhiteSpace(region) ? "eu" : region,
                server,
                Math.Clamp(days ?? 7, 1, 90),
                ct)));

        app.MapGet("/api/kisk/character", async (
            string? region,
            string? server,
            string? name,
            KiskApiService kisk,
            CancellationToken ct) =>
        {
            var effectiveRegion = string.IsNullOrWhiteSpace(region) ? "eu" : region.Trim();
            var effectiveServer = (server ?? "").Trim();
            var effectiveName = (name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(effectiveName))
                return Results.BadRequest(new { error = "name is required", source = "Data from kisk.app", sourceUrl = "https://kisk.app" });

            var intel = await kisk.GetCharacterIntelAsync(effectiveRegion, effectiveServer, effectiveName, ct);
            if (intel is null)
            {
                return Results.Ok(new
                {
                    found = false,
                    region = effectiveRegion,
                    server = effectiveServer,
                    name = effectiveName,
                    source = "Data from kisk.app",
                    sourceUrl = "https://kisk.app"
                });
            }
            return Results.Ok(intel);
        });

        app.MapGet("/api/specialties/observed", async (
            string? name,
            string? className,
            string? region,
            string? server,
            SpecialtyTrackerService specialties,
            KiskApiService kisk,
            CancellationToken ct) =>
        {
            var cleanName = (name ?? "").Trim();
            var current = specialties.GetPlayerSpecialties(cleanName, className);

            if (!string.IsNullOrWhiteSpace(cleanName) &&
                current.DecodedSpecialtySkillCount < 3 &&
                !string.IsNullOrWhiteSpace(region) &&
                !string.IsNullOrWhiteSpace(server))
            {
                try
                {
                    var discoveredCodes = await kisk.FetchPlayerSkillCodesAsync(region, server, cleanName, ct);
                    if (discoveredCodes.Count > 0)
                    {
                        specialties.RecordExternalApiSkillCodes(cleanName, className, discoveredCodes, "kisk-api");
                        current = specialties.GetPlayerSpecialties(cleanName, className);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    // Non-fatal: return local DB observations even if kisk.app lookup fails
                }
            }

            return Results.Ok(current);
        });

        app.MapGet("/api/specialties/meta", (
            string? className,
            SpecialtyTrackerService specialties) =>
            Results.Ok(specialties.GetClassSpecialtyMeta(className)));

        app.MapGet("/api/community/meta", (string? boss, CommunityStatsService community) =>
            Results.Ok(community.GetMetaReport(boss)));

        app.MapPost("/api/community/logs/import", async (HttpRequest req, CommunityStatsService community, SpecialtyTrackerService specialties, ConfigStore store) =>
        {
            var isEn = (store.GetSettings().Language ?? "de").Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
            List<EncounterSummaryDto>? logs = null;
            try
            {
                using var doc = await JsonDocument.ParseAsync(req.Body);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    logs = doc.RootElement.Deserialize<List<EncounterSummaryDto>>(ConfigStore.JsonOptions);
                }
                else if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (doc.RootElement.TryGetProperty("logs", out var logsEl) && logsEl.ValueKind == JsonValueKind.Array)
                    {
                        logs = logsEl.Deserialize<List<EncounterSummaryDto>>(ConfigStore.JsonOptions);
                    }
                    else
                    {
                        var single = doc.RootElement.Deserialize<EncounterSummaryDto>(ConfigStore.JsonOptions);
                        if (single is not null)
                            logs = new List<EncounterSummaryDto> { single };
                    }
                }
            }
            catch
            {
                return Results.BadRequest(new
                {
                    ok = false,
                    error = isEn
                        ? "Invalid JSON format for combat log import."
                        : "Ungültiges JSON-Format für Combat-Log-Import."
                });
            }

            if (logs is { Count: > 0 })
            {
                foreach (var log in logs)
                {
                    try { specialties.RecordEncounterArchived(log); } catch { }
                }
            }

            return Results.Ok(community.ImportLogs(logs));
        });

        // ==================== PVP (ABYSS SESSIONS & ARENA OF SOLITUDE) ====================

        app.MapGet("/api/pvp", (PvpTrackerService pvp) =>
            Results.Ok(pvp.GetStateResponse()));

        app.MapGet("/api/pvp/state", (PvpTrackerService pvp) =>
            Results.Ok(pvp.GetStateResponse()));

        app.MapPost("/api/pvp/abyss/start", async (HttpRequest req, PvpTrackerService pvp) =>
        {
            StartAbyssSessionRequest? body = null;
            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    body = await JsonSerializer.DeserializeAsync<StartAbyssSessionRequest>(req.Body, ConfigStore.JsonOptions);
                }
                catch { }
            }
            return Results.Ok(pvp.StartAbyssSession(body?.Zone, body?.CharacterName));
        });

        app.MapPost("/api/pvp/abyss/stop", (PvpTrackerService pvp) =>
            Results.Ok(pvp.StopAbyssSession()));

        app.MapPost("/api/pvp/abyss/event", (AbyssEventRequest req, PvpTrackerService pvp) =>
            Results.Ok(pvp.RecordAbyssEvent(req)));

        app.MapPost("/api/pvp/arena", (ArenaSolitudeMatchDto match, PvpTrackerService pvp) =>
            Results.Ok(pvp.AddArenaMatch(match)));

        app.MapDelete("/api/pvp/arena/{id}", (string id, PvpTrackerService pvp) =>
            Results.Ok(pvp.DeleteArenaMatch(id)));

        app.MapGet("/api/pvp/abyss-loot", (string? sessionId, PvpTrackerService pvp) =>
            Results.Ok(pvp.GetAbyssLootSummary(sessionId)));

        app.MapPost("/api/pvp/abyss-loot", (AddAbyssLootRequest req, PvpTrackerService pvp) =>
            Results.Ok(pvp.AddAbyssLoot(req)));

        app.MapDelete("/api/pvp/abyss-loot/{id}", (string id, PvpTrackerService pvp) =>
            Results.Ok(pvp.DeleteAbyssLoot(id)));

        // ==================== DATABASE (18+ CATEGORIES), LIVE ITEM DICT & LIVE WIKI ====================

        app.MapGet("/api/database/categories", (string? lang, Aion2CatalogService catalog, ConfigStore store) =>
        {
            var effectiveLang = NormalizeApiLanguage(lang, store.GetSettings().Language);
            return Results.Ok(catalog.GetDatabaseCategoriesSummary(effectiveLang));
        });

        app.MapGet("/api/database/browse", (
            string? category,
            string? subCategory,
            string? q,
            string? query,
            string? grade,
            string? lang,
            int? page,
            int? pageSize,
            Aion2CatalogService catalog,
            ConfigStore store) =>
        {
            var effectiveQuery = !string.IsNullOrWhiteSpace(q) ? q : query;
            var effectiveLang = NormalizeApiLanguage(lang, store.GetSettings().Language);
            return Results.Ok(catalog.BrowseDatabase(
                category,
                subCategory,
                effectiveQuery,
                grade,
                effectiveLang,
                page ?? 1,
                pageSize ?? 40));
        });

        app.MapGet("/api/database/live-items", async (string? q, int? page, int? size, DatabaseCatalogService db, CancellationToken ct) =>
            Results.Ok(await db.SearchLiveItemsAsync(q, page ?? 1, size ?? 30, ct)));

        app.MapGet("/api/database/{category}", (string category, string? q, int? limit, string? lang, DatabaseCatalogService db) =>
            Results.Ok(db.GetEntries(category, q, limit ?? 80, lang)));

        app.MapGet("/api/wiki", (string? q, string? lang, DatabaseCatalogService db) =>
            Results.Ok(db.GetWikiArticles(q, lang)));

        app.MapGet("/api/wiki/search", async (string? q, int? limit, DatabaseCatalogService db, CancellationToken ct) =>
            Results.Ok(await db.SearchWikiAsync(q, limit ?? 25, ct)));

        app.MapGet("/api/wiki/page", async (string? title, DatabaseCatalogService db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(title))
                return Results.BadRequest(new { error = "Wiki page title is required." });

            var page = await db.GetWikiPageAsync(title, ct);
            return page is null
                ? Results.NotFound(new { error = "Wiki page not found", title })
                : Results.Ok(page);
        });

        // ==================== INVENTORY & SHOP / BLACK MARKET ADVISOR ====================

        app.MapGet("/api/inventory", (string? lang, InventoryShopService inv) =>
            Results.Ok(inv.GetStateResponse(lang)));

        app.MapGet("/api/inventory/items", (string? lang, InventoryShopService inv) =>
            Results.Ok(inv.GetInventoryOnlyResponse(lang)));

        app.MapGet("/api/blackmarket", (string? lang, InventoryShopService inv) =>
            Results.Ok(inv.GetBlackMarketOnlyResponse(lang)));

        app.MapPost("/api/inventory/item", (string? lang, InventoryItemDto item, InventoryShopService inv) =>
            Results.Ok(inv.AddOrUpdateItem(item, lang)));

        app.MapDelete("/api/inventory/item/{id}", (string id, string? lang, InventoryShopService inv) =>
            Results.Ok(inv.DeleteItem(id, lang)));

        app.MapPost("/api/inventory/toggle-owned", (string? lang, ToggleShopOwnedRequest req, InventoryShopService inv) =>
            Results.Ok(inv.ToggleOwned(req.Kind, req.ItemId, lang)));

        // ==================== IN-GAME SHOP, ODYLE ENERGY & LIMIT TRACKER ====================

        app.MapGet("/api/shop-tracker", (string? characterId, string? lang, ShopTrackerService shop) =>
            Results.Ok(EnrichShopTrackerResponse(shop.GetSnapshot(characterId, lang))));

        app.MapPost("/api/shop-tracker/update", (string? lang, ShopTrackerUpdateRequest? req, ShopTrackerService shop) =>
        {
            if (req is null)
                return Results.BadRequest(new { error = "Shop tracker update payload is required." });
            return Results.Ok(EnrichShopTrackerResponse(shop.UpdateItem(req, !string.IsNullOrWhiteSpace(lang) ? lang : req.Lang)));
        });

        app.MapPost("/api/shop-tracker/reset", async (string? characterId, string? cadence, string? lang, HttpRequest req, ShopTrackerService shop, CancellationToken ct) =>
        {
            var body = new ShopTrackerResetRequest
            {
                CharacterId = characterId,
                Cadence = cadence,
                Lang = lang
            };

            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    var parsed = await JsonSerializer.DeserializeAsync<ShopTrackerResetRequest>(req.Body, ConfigStore.JsonOptions, ct);
                    if (parsed is not null)
                    {
                        if (!string.IsNullOrWhiteSpace(parsed.CharacterId)) body.CharacterId = parsed.CharacterId;
                        if (!string.IsNullOrWhiteSpace(parsed.Cadence)) body.Cadence = parsed.Cadence;
                        if (string.IsNullOrWhiteSpace(body.Lang) && !string.IsNullOrWhiteSpace(parsed.Lang)) body.Lang = parsed.Lang;
                    }
                }
                catch { }
            }

            return Results.Ok(EnrichShopTrackerResponse(shop.ResetProgress(body, body.Lang)));
        });

        app.MapPost("/api/shop-tracker/custom", (string? lang, ShopTrackerCustomItemRequest? req, ShopTrackerService shop) =>
        {
            if (req is null)
                return Results.BadRequest(new { error = "Custom shop item payload is required." });
            return Results.Ok(EnrichShopTrackerResponse(shop.UpsertOrDeleteCustomItem(req, !string.IsNullOrWhiteSpace(lang) ? lang : req.Lang)));
        });

        app.MapPost("/api/shop-tracker/category-complete", (
            string? lang,
            ShopTrackerCategoryCompleteRequest? req,
            ShopTrackerService shop,
            ConfigStore store) =>
        {
            if (req is null || string.IsNullOrWhiteSpace(req.Category))
                return Results.BadRequest(new { error = "Category is required." });
            var effectiveLang = NormalizeApiLanguage(!string.IsNullOrWhiteSpace(lang) ? lang : req.Lang, store.GetSettings().Language);
            return Results.Ok(EnrichShopTrackerResponse(shop.MarkCategoryComplete(req, effectiveLang)));
        });

        // ==================== SHOP ROTATION SHOWCASE (v7.17) ====================

        app.MapGet("/api/shop-rotation", (
            string? category,
            string? lang,
            ShopRotationService shopRotation,
            ConfigStore store) =>
        {
            var effectiveLang = NormalizeApiLanguage(lang, store.GetSettings().Language);
            return Results.Ok(shopRotation.GetRotationSnapshot(category, effectiveLang));
        });

        app.MapPost("/api/shop-rotation/toggle", (
            string? lang,
            ShopRotationToggleRequest? req,
            ShopRotationService shopRotation,
            ConfigStore store) =>
        {
            if (req is null || string.IsNullOrWhiteSpace(req.ItemId))
                return Results.BadRequest(new { error = "itemId is required." });
            var effectiveLang = NormalizeApiLanguage(!string.IsNullOrWhiteSpace(lang) ? lang : req.Lang, store.GetSettings().Language);
            return Results.Ok(shopRotation.ToggleItemStatus(req.ItemId, req.Status, effectiveLang));
        });

        // ==================== TIMERS ====================

        app.MapGet("/api/timers", async (
            string? lang,
            string? region,
            int? serverId,
            TimerChecklistService svc,
            CharacterSyncService me,
            ConfigStore store,
            CancellationToken ct) =>
        {
            var active = me.GetCurrent();
            var effServerId = serverId is > 0 ? serverId.Value : active.ServerId;
            var effRegion = !string.IsNullOrWhiteSpace(region)
                ? region
                : (!string.IsNullOrWhiteSpace(active.Region) ? active.Region : store.GetSettings().DefaultRegion);
            var effServerName = effServerId > 0
                ? (effServerId == active.ServerId && !string.IsNullOrWhiteSpace(active.ServerName)
                    ? active.ServerName
                    : PlayNcArmoryService.NormalizeServerName(Aion2CatalogService.ResolveServerName(effServerId)))
                : active.ServerName;

            return Results.Ok(await svc.GetTimersForServerAsync(lang, effRegion, effServerId, effServerName, ct));
        });

        app.MapPost("/api/timers/sync-live", async (
            string? region,
            HttpRequest req,
            LiveBossTimerService liveTimers,
            CharacterSyncService me,
            ConfigStore store,
            CancellationToken ct) =>
        {
            var effRegion = region;
            if (string.IsNullOrWhiteSpace(effRegion) &&
                (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding")))
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(req.Body, cancellationToken: ct);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                        TryGetString(doc.RootElement, "region", out var bodyRegion) &&
                        !string.IsNullOrWhiteSpace(bodyRegion))
                    {
                        effRegion = bodyRegion;
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(effRegion))
            {
                var active = me.GetCurrent();
                effRegion = !string.IsNullOrWhiteSpace(active.Region)
                    ? active.Region
                    : store.GetSettings().DefaultRegion;
            }

            return Results.Ok(await liveTimers.ForceRefreshAsync(effRegion, ct));
        });

        app.MapPost("/api/timers/test-popup", async (HttpRequest req, ConfigStore store, CancellationToken ct) =>
        {
            string requestedCategory = "field-boss";
            string? requestedTitle = null;
            string? requestedZone = null;
            int? requestedRemaining = null;

            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(req.Body, cancellationToken: ct);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (TryGetString(doc.RootElement, "category", out var c) && !string.IsNullOrWhiteSpace(c))
                            requestedCategory = c.Trim();
                        if (TryGetString(doc.RootElement, "title", out var t) && !string.IsNullOrWhiteSpace(t))
                            requestedTitle = t.Trim();
                        else if (TryGetString(doc.RootElement, "name", out var n) && !string.IsNullOrWhiteSpace(n))
                            requestedTitle = n.Trim();
                        if (TryGetString(doc.RootElement, "zone", out var z) && !string.IsNullOrWhiteSpace(z))
                            requestedZone = z.Trim();
                        if (TryGetInt(doc.RootElement, "remainingSeconds", out var rem) && rem > 0)
                            requestedRemaining = rem;
                    }
                }
                catch
                {
                    // Treat empty/malformed optional body as default Field Boss test popup
                }
            }

            var settings = store.GetSettings();
            var ov = settings.Overlay ?? new OverlaySettings();
            SanitizeTimerPopupSettings(ov);

            var normCat = requestedCategory.ToLowerInvariant().Replace("_", "-").Replace(" ", "-");
            bool isWorldBoss = normCat is "world-boss" or "worldboss" or "world" or "boss";
            bool isEvent = normCat is "event" or "events" or "siege" or "rift";
            bool isFieldBoss = !isWorldBoss && !isEvent;

            string canonicalCategory = isWorldBoss ? "world-boss" : (isEvent ? "event" : "field-boss");
            string defaultTitle = isWorldBoss
                ? "Guardian Lord Nahma"
                : (isEvent ? "Shugo Festival" : "Watcher Kaira");
            string defaultZone = isEvent
                ? "Sanctum / Pandaemonium Plaza"
                : "The Abyss (Reshanta)";

            int remaining = Math.Clamp(requestedRemaining ?? 6, 1, 600);
            var popup = new TimerPopupEventDto
            {
                Id = "test-" + Guid.NewGuid().ToString("N")[..8],
                Title = !string.IsNullOrWhiteSpace(requestedTitle) ? requestedTitle : defaultTitle,
                Category = canonicalCategory,
                Zone = !string.IsNullOrWhiteSpace(requestedZone) ? requestedZone : defaultZone,
                SpawnsAtUtc = DateTime.UtcNow.AddSeconds(remaining),
                RemainingSeconds = remaining,
                StayAfterSpawnSeconds = ov.TimerPopupStayAfterSpawnSeconds,
                IsFieldBoss = isFieldBoss,
                IsWorldBoss = isWorldBoss,
                IsEvent = isEvent,
                IsTest = true
            };

            BroadcastTimerPopup(popup);
            return Results.Ok(popup);
        });

        app.MapPost("/api/timers/popup", async (HttpRequest req, ConfigStore store, CancellationToken ct) =>
        {
            TimerPopupEventDto? incoming = null;
            try
            {
                incoming = await JsonSerializer.DeserializeAsync<TimerPopupEventDto>(req.Body, ConfigStore.JsonOptions, ct);
            }
            catch
            {
                return Results.BadRequest(new { ok = false, error = "Invalid timer popup payload." });
            }

            if (incoming is null || string.IsNullOrWhiteSpace(incoming.Title))
                return Results.BadRequest(new { ok = false, error = "Popup title is required." });

            var ov = store.GetSettings().Overlay ?? new OverlaySettings();
            SanitizeTimerPopupSettings(ov);
            if (!incoming.IsTest && !ov.TimerPopupEnabled)
                return Results.Ok(new { suppressed = true, reason = "timerPopupEnabled=false" });
            if (string.IsNullOrWhiteSpace(incoming.Id))
                incoming.Id = "live-" + Guid.NewGuid().ToString("N")[..8];
            if (incoming.StayAfterSpawnSeconds <= 0)
                incoming.StayAfterSpawnSeconds = ov.TimerPopupStayAfterSpawnSeconds;
            if (incoming.SpawnsAtUtc == default)
                incoming.SpawnsAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(0, incoming.RemainingSeconds));

            BroadcastTimerPopup(incoming);
            return Results.Ok(incoming);
        });

        app.MapPost("/api/timers", (TimerEventItem item, TimerChecklistService svc) =>
            Results.Ok(svc.CreateTimer(item)));

        app.MapPut("/api/timers/{id}", (string id, TimerEventItem item, TimerChecklistService svc) =>
        {
            var updated = svc.UpdateTimer(id, item);
            return updated is null ? Results.NotFound(new { error = "Timer not found" }) : Results.Ok(updated);
        });

        app.MapDelete("/api/timers/{id}", (string id, TimerChecklistService svc) =>
        {
            var deleted = svc.DeleteTimer(id);
            return Results.Ok(new { ok = deleted, id });
        });

        // ==================== CHECKLISTS ====================

        app.MapGet("/api/checklists", (string? lang, TimerChecklistService svc) =>
            Results.Ok(svc.GetChecklists(lang)));

        app.MapPost("/api/checklists/characters", (ChecklistCharacter character, TimerChecklistService svc) =>
            Results.Ok(svc.AddCharacter(character)));

        app.MapDelete("/api/checklists/characters/{charId}", (string charId, TimerChecklistService svc) =>
            Results.Ok(svc.DeleteCharacter(charId)));

        app.MapPost("/api/checklists/tasks", (ChecklistTask task, TimerChecklistService svc) =>
            Results.Ok(svc.AddTask(task)));

        app.MapPut("/api/checklists/tasks/{taskId}", (string taskId, ChecklistTask task, TimerChecklistService svc) =>
        {
            var updated = svc.UpdateTask(taskId, task);
            return updated is null ? Results.NotFound(new { error = "Task not found" }) : Results.Ok(updated);
        });

        app.MapDelete("/api/checklists/tasks/{taskId}", (string taskId, TimerChecklistService svc) =>
            Results.Ok(svc.DeleteTask(taskId)));

        app.MapPost("/api/checklists/toggle", (ToggleChecklistRequest req, TimerChecklistService svc) =>
            Results.Ok(svc.ToggleProgress(req)));

        app.MapPost("/api/checklists/reset", async (string? cadence, HttpRequest req, TimerChecklistService svc) =>
        {
            var effectiveCadence = cadence;
            if (string.IsNullOrWhiteSpace(effectiveCadence) &&
                (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding")))
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(req.Body);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                        TryGetString(doc.RootElement, "cadence", out var bodyCadence))
                    {
                        effectiveCadence = bodyCadence;
                    }
                }
                catch { }
            }
            return Results.Ok(svc.ResetProgress(effectiveCadence));
        });

        // ==================== BUILDS ====================

        app.MapGet("/api/builds", (ConfigStore store) =>
            Results.Ok(store.GetBuilds()));

        app.MapPost("/api/builds", (BuildPlan plan, ConfigStore store) =>
        {
            if (string.IsNullOrWhiteSpace(plan.Id))
                plan.Id = "bld-" + Guid.NewGuid().ToString("N")[..8];
            plan.CoreSkills ??= new();
            plan.Stigmas ??= new();
            plan.GearWishlist ??= new();
            plan.UpdatedAtUtc = DateTime.UtcNow.ToString("O");

            store.Update("builds.json", ConfigStore.CreateDefaultBuilds, list =>
            {
                list.Insert(0, plan);
                return list;
            });
            return Results.Ok(plan);
        });

        app.MapPut("/api/builds/{id}", (string id, BuildPlan plan, ConfigStore store) =>
        {
            BuildPlan? saved = null;
            store.Update("builds.json", ConfigStore.CreateDefaultBuilds, list =>
            {
                var idx = list.FindIndex(b => string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    plan.Id = list[idx].Id;
                    plan.CoreSkills ??= new();
                    plan.Stigmas ??= new();
                    plan.GearWishlist ??= new();
                    plan.UpdatedAtUtc = DateTime.UtcNow.ToString("O");
                    list[idx] = plan;
                    saved = plan;
                }
                return list;
            });

            return saved is null ? Results.NotFound(new { error = "Build not found" }) : Results.Ok(saved);
        });

        app.MapDelete("/api/builds/{id}", (string id, ConfigStore store) =>
        {
            var deleted = false;
            store.Update("builds.json", ConfigStore.CreateDefaultBuilds, list =>
            {
                deleted = list.RemoveAll(b => string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;
                return list;
            });
            return Results.Ok(new { ok = deleted, id });
        });

        // ==================== GAME DATA & DATAMINE IMPORTER ====================

        app.MapGet("/api/gamedata/stats", (GameDataService svc) =>
            Results.Ok(svc.GetStats()));

        app.MapGet("/api/gamedata", (string? q, string? category, GameDataService svc) =>
            Results.Ok(svc.Query(q, category)));

        app.MapPost("/api/gamedata/import", (GameDataImportRequest req, GameDataService svc) =>
            Results.Ok(svc.Import(req)));

        // ==================== NATIVE OVERLAY CONTROL (SINGLE IN-GAME HUD) ====================

        app.MapGet("/api/overlay/settings", (ConfigStore store) =>
        {
            var settings = store.GetSettings();
            settings.Overlay ??= new OverlaySettings();
            SanitizeTimerPopupSettings(settings.Overlay);
            return Results.Ok(settings.Overlay);
        });

        app.MapPut("/api/overlay/settings", (HttpRequest req, ConfigStore store, CancellationToken ct) =>
            ApplyOverlaySettingsUpdateAsync(req, store, sseJsonOptions, ct));

        app.MapPost("/api/overlay/settings", (HttpRequest req, ConfigStore store, CancellationToken ct) =>
            ApplyOverlaySettingsUpdateAsync(req, store, sseJsonOptions, ct));

        app.MapPost("/api/overlay/launch", (ConfigStore store) =>
        {
            var isEn = (store.GetSettings().Language ?? "de").Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
            var handler = DesktopOverlayCommandHandler;
            if (handler is not null)
            {
                handler.Invoke("launch");
                return Results.Ok(new
                {
                    started = true,
                    alreadyRunning = true,
                    inProcess = true,
                    pid = Environment.ProcessId,
                    path = Environment.ProcessPath,
                    message = isEn
                        ? "In-Game HUD Overlay active (Alt+E for Edit Mode)."
                        : "In-Game HUD Overlay aktiv (Alt+E für Edit-Modus)."
                });
            }

            // Never spawn an extra external Aion2Companion.Overlay.exe popup process
            var running = IsOverlayRunning();
            return Results.Ok(new
            {
                started = running,
                alreadyRunning = running,
                inProcess = false,
                pid = (int?)null,
                path = (string?)null,
                message = running
                    ? (isEn ? "Native Windows overlay is already running." : "Native Windows-Overlay läuft bereits.")
                    : (isEn
                        ? "Please launch AetherLog.exe to use the integrated In-Game HUD Overlay."
                        : "Bitte AetherLog.exe starten, um das integrierte In-Game HUD Overlay zu nutzen.")
            });
        });

        app.MapPost("/api/overlay/command", (OverlayCommandRequest req, ConfigStore store) =>
        {
            var raw = (req.Command ?? "").Trim();
            if (string.IsNullOrWhiteSpace(raw))
                return Results.BadRequest(new { ok = false, error = "Overlay command is required." });

            var cmd = raw.ToLowerInvariant();
            if (cmd is "edit-mode" or "toggle-edit")
            {
                DesktopOverlayCommandHandler?.Invoke("toggle-edit");
                return Results.Ok(new
                {
                    ok = true,
                    command = "toggle-edit",
                    inProcess = DesktopOverlayCommandHandler is not null,
                    clickThrough = store.GetSettings().Overlay.ClickThrough
                });
            }

            if (cmd == "toggle-lock")
            {
                var settings = store.GetSettings();
                settings.Overlay.ClickThrough = !settings.Overlay.ClickThrough;
                store.SaveSettings(settings);
                DesktopOverlayCommandHandler?.Invoke(settings.Overlay.ClickThrough ? "set-lock:true" : "set-lock:false");
                return Results.Ok(new
                {
                    ok = true,
                    command = "toggle-lock",
                    inProcess = DesktopOverlayCommandHandler is not null,
                    clickThrough = settings.Overlay.ClickThrough
                });
            }

            if (cmd is "show" or "hide" or "launch" or "set-enabled:true" or "set-enabled:false")
            {
                bool targetEnabled = cmd is "show" or "launch" or "set-enabled:true";
                var settings = store.GetSettings();
                if (settings.Overlay.Enabled != targetEnabled)
                {
                    settings.Overlay.Enabled = targetEnabled;
                    store.SaveSettings(settings);
                }
                DesktopOverlayCommandHandler?.Invoke(targetEnabled ? "set-enabled:true" : "set-enabled:false");
                return Results.Ok(new
                {
                    ok = true,
                    command = targetEnabled ? "set-enabled:true" : "set-enabled:false",
                    enabled = settings.Overlay.Enabled,
                    inProcess = DesktopOverlayCommandHandler is not null,
                    clickThrough = settings.Overlay.ClickThrough
                });
            }

            if (cmd is "lock" or "unlock" or "set-lock:true" or "set-lock:false" or "set-lock")
            {
                bool targetLocked = cmd switch
                {
                    "lock" or "set-lock:true" => true,
                    "unlock" or "set-lock:false" => false,
                    _ => req.ClickThrough ?? req.Locked ?? true
                };
                var settings = store.GetSettings();
                if (settings.Overlay.ClickThrough != targetLocked)
                {
                    settings.Overlay.ClickThrough = targetLocked;
                    store.SaveSettings(settings);
                }
                DesktopOverlayCommandHandler?.Invoke(targetLocked ? "set-lock:true" : "set-lock:false");
                return Results.Ok(new
                {
                    ok = true,
                    command = targetLocked ? "set-lock:true" : "set-lock:false",
                    inProcess = DesktopOverlayCommandHandler is not null,
                    clickThrough = settings.Overlay.ClickThrough
                });
            }

            if (cmd == "reset-position")
            {
                var settings = store.GetSettings();
                bool changed = settings.Overlay.PosX != 40
                    || settings.Overlay.PosY != 120
                    || settings.Overlay.ClickThrough
                    || !settings.Overlay.Enabled;
                if (changed)
                {
                    settings.Overlay.PosX = 40;
                    settings.Overlay.PosY = 120;
                    settings.Overlay.ClickThrough = false;
                    settings.Overlay.Enabled = true;
                    store.SaveSettings(settings);
                }
                DesktopOverlayCommandHandler?.Invoke("reset-position");
                return Results.Ok(new
                {
                    ok = true,
                    command = "reset-position",
                    inProcess = DesktopOverlayCommandHandler is not null,
                    clickThrough = false
                });
            }

            DesktopOverlayCommandHandler?.Invoke(raw);
            return Results.Ok(new
            {
                ok = true,
                command = cmd,
                inProcess = DesktopOverlayCommandHandler is not null,
                clickThrough = store.GetSettings().Overlay.ClickThrough
            });
        });

        app.MapPost("/api/overlay/toggle-edit", () =>
        {
            DesktopOverlayCommandHandler?.Invoke("toggle-edit");
            return Results.Ok(new
            {
                ok = true,
                command = "toggle-edit",
                inProcess = DesktopOverlayCommandHandler is not null
            });
        });

        app.MapPost("/api/overlay/lock", async (HttpRequest req, ConfigStore store) =>
        {
            bool? requestedLock = null;
            if (req.ContentLength is > 0 || req.Headers.ContainsKey("Transfer-Encoding"))
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(req.Body);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (TryGetBool(doc.RootElement, "clickThrough", out var ctVal))
                            requestedLock = ctVal;
                        else if (TryGetBool(doc.RootElement, "locked", out var lockVal))
                            requestedLock = lockVal;
                    }
                }
                catch { }
            }

            var settings = store.GetSettings();
            bool targetLocked = requestedLock ?? !settings.Overlay.ClickThrough;
            if (settings.Overlay.ClickThrough != targetLocked)
            {
                settings.Overlay.ClickThrough = targetLocked;
                store.SaveSettings(settings);
            }
            DesktopOverlayCommandHandler?.Invoke(settings.Overlay.ClickThrough ? "set-lock:true" : "set-lock:false");
            return Results.Ok(new { clickThrough = settings.Overlay.ClickThrough, inProcess = DesktopOverlayCommandHandler is not null });
        });

        app.MapPost("/api/overlay/toggle-lock", (ConfigStore store) =>
        {
            var settings = store.GetSettings();
            settings.Overlay.ClickThrough = !settings.Overlay.ClickThrough;
            store.SaveSettings(settings);
            DesktopOverlayCommandHandler?.Invoke(settings.Overlay.ClickThrough ? "set-lock:true" : "set-lock:false");
            return Results.Ok(new { clickThrough = settings.Overlay.ClickThrough });
        });

        app.MapPost("/api/overlay/set-lock", (SetOverlayLockRequest req, ConfigStore store) =>
        {
            var settings = store.GetSettings();
            bool targetLocked = req.Locked ?? req.ClickThrough;
            if (settings.Overlay.ClickThrough != targetLocked)
            {
                settings.Overlay.ClickThrough = targetLocked;
                store.SaveSettings(settings);
            }
            DesktopOverlayCommandHandler?.Invoke(targetLocked ? "set-lock:true" : "set-lock:false");
            return Results.Ok(new { clickThrough = settings.Overlay.ClickThrough });
        });

        app.MapPost("/api/overlay/toggle-visibility", () =>
        {
            DesktopOverlayCommandHandler?.Invoke("toggle-visibility");
            return Results.Ok(new { ok = true, inProcess = DesktopOverlayCommandHandler is not null });
        });

        app.MapPost("/api/overlay/reset-position", (ConfigStore store) =>
        {
            var settings = store.GetSettings();
            settings.Overlay.PosX = 40;
            settings.Overlay.PosY = 120;
            settings.Overlay.ClickThrough = false;
            store.SaveSettings(settings);
            DesktopOverlayCommandHandler?.Invoke("reset-position");
            return Results.Ok(new { posX = 40, posY = 120, clickThrough = false });
        });

        // ==================== OVERLAY WIDGETS (4-CATEGORY CATALOG & LIVE SYNC) ====================

        app.MapGet("/api/overlay/widgets", (OverlayLayoutService layouts) =>
            Results.Ok(layouts.GetWidgetCatalog()));

        app.MapPut("/api/overlay/widgets", async (HttpRequest req, OverlayLayoutService layouts, ConfigStore store) =>
        {
            var currentLayout = layouts.GetWidgetLayout();
            OverlayWidgetLayoutStateDto parsed;
            string? incomingAutoHideMode = null;
            try
            {
                using var doc = await JsonDocument.ParseAsync(req.Body);
                parsed = ParseOverlayWidgetsPayload(doc.RootElement, currentLayout);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    TryGetString(doc.RootElement, "autoHideMode", out var ahRaw) &&
                    !string.IsNullOrWhiteSpace(ahRaw))
                {
                    incomingAutoHideMode = NormalizeAutoHideMode(ahRaw);
                }
            }
            catch
            {
                return Results.BadRequest(new { ok = false, error = "Invalid overlay widget layout JSON payload." });
            }

            bool layoutChanged = !AreWidgetLayoutsEquivalent(currentLayout, parsed);
            OverlayWidgetLayoutStateDto saved = layoutChanged
                ? layouts.SaveWidgetLayout(parsed)
                : currentLayout;

            var currentSettings = store.GetSettings();
            if (!string.IsNullOrWhiteSpace(incomingAutoHideMode) &&
                !string.Equals(currentSettings.Overlay.AutoHideMode, incomingAutoHideMode, StringComparison.OrdinalIgnoreCase))
            {
                currentSettings.Overlay.AutoHideMode = incomingAutoHideMode;
                currentSettings = store.SaveSettings(currentSettings);
            }

            return Results.Ok(new
            {
                ok = true,
                unchanged = !layoutChanged && string.IsNullOrWhiteSpace(incomingAutoHideMode),
                layout = saved,
                settings = currentSettings
            });
        });

        app.MapPost("/api/overlay/widgets/reset", (OverlayLayoutService layouts, ConfigStore store) =>
        {
            var reset = layouts.ResetWidgetLayout();
            return Results.Ok(new
            {
                ok = true,
                layout = reset,
                settings = store.GetSettings()
            });
        });

        app.MapPost("/api/overlay/widgets/import-code", (ImportShareCodeRequest req, OverlayLayoutService layouts, ConfigStore store) =>
        {
            var (ok, error, layout) = layouts.ImportWidgetShareCode(req.Code);
            return ok
                ? Results.Ok(new { ok = true, layout, settings = store.GetSettings() })
                : Results.BadRequest(new { ok = false, error });
        });

        app.MapPut("/api/overlay/widgets/{id}", async (string id, HttpRequest req, OverlayLayoutService layouts, ConfigStore store) =>
        {
            var currentLayout = layouts.GetWidgetLayout();
            var existing = currentLayout.Widgets.FirstOrDefault(w =>
                string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase));
            OverlayWidgetStateDto mergedDto;
            try
            {
                using var doc = await JsonDocument.ParseAsync(req.Body);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    return Results.BadRequest(new { ok = false, error = "Invalid widget JSON payload." });

                mergedDto = new OverlayWidgetStateDto
                {
                    Id = id,
                    Enabled = existing?.Enabled ?? true,
                    X = existing?.X ?? 0,
                    Y = existing?.Y ?? 0,
                    W = existing?.W ?? 0,
                    H = existing?.H ?? 0,
                    BaseW = existing?.BaseW ?? 0,
                    BaseH = existing?.BaseH ?? 0,
                    Scale = existing?.Scale ?? 1.0,
                    Opacity = existing?.Opacity ?? 1.0,
                    ShowHeader = existing?.ShowHeader ?? true,
                    ShowBackground = existing?.ShowBackground ?? true,
                    CompactMode = existing?.CompactMode ?? false,
                    FontScale = existing?.FontScale ?? 1.0,
                    MaxItems = existing?.MaxItems ?? 6,
                    Options = existing?.Options is not null
                        ? new Dictionary<string, string>(existing.Options, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                };

                var el = doc.RootElement;
                if (TryGetBool(el, "enabled", out var enabled)) mergedDto.Enabled = enabled;
                if (TryGetInt(el, "x", out var x)) mergedDto.X = x;
                if (TryGetInt(el, "y", out var y)) mergedDto.Y = y;
                if (TryGetInt(el, "w", out var w)) mergedDto.W = w;
                if (TryGetInt(el, "h", out var h)) mergedDto.H = h;
                if (TryGetInt(el, "baseW", out var baseW)) mergedDto.BaseW = baseW;
                if (TryGetInt(el, "baseH", out var baseH)) mergedDto.BaseH = baseH;
                if (TryGetDouble(el, "scale", out var scale)) mergedDto.Scale = scale;
                if (TryGetDouble(el, "opacity", out var opacity)) mergedDto.Opacity = opacity;
                if (TryGetBool(el, "showHeader", out var showHeader)) mergedDto.ShowHeader = showHeader;
                if (TryGetBool(el, "showBackground", out var showBackground)) mergedDto.ShowBackground = showBackground;
                if (TryGetBool(el, "compactMode", out var compactMode)) mergedDto.CompactMode = compactMode;
                if (TryGetDouble(el, "fontScale", out var fontScale)) mergedDto.FontScale = fontScale;
                if (TryGetInt(el, "maxItems", out var maxItems)) mergedDto.MaxItems = maxItems;
                if (TryGetPropertyCaseInsensitive(el, "options", out var optsEl) && optsEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var p in optsEl.EnumerateObject())
                    {
                        mergedDto.Options[p.Name] = p.Value.ValueKind == JsonValueKind.String
                            ? (p.Value.GetString() ?? "")
                            : p.Value.ToString();
                    }
                }
                else if (TryGetPropertyCaseInsensitive(el, "customOptions", out var custEl) && custEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var p in custEl.EnumerateObject())
                    {
                        mergedDto.Options[p.Name] = p.Value.ValueKind == JsonValueKind.String
                            ? (p.Value.GetString() ?? "")
                            : p.Value.ToString();
                    }
                }
            }
            catch
            {
                return Results.BadRequest(new { ok = false, error = "Invalid overlay widget JSON payload." });
            }

            if (existing is not null && IsWidgetStateUnchanged(existing, mergedDto))
            {
                return Results.Ok(new
                {
                    ok = true,
                    unchanged = true,
                    layout = currentLayout,
                    settings = store.GetSettings()
                });
            }

            var saved = layouts.UpdateSingleWidget(id, mergedDto);
            return saved is null
                ? Results.NotFound(new { ok = false, error = $"Overlay widget '{id}' not found." })
                : Results.Ok(new
                {
                    ok = true,
                    layout = saved,
                    settings = store.GetSettings()
                });
        });

        // ==================== OVERLAY LAYOUTS & SHARE CODES ====================

        app.MapGet("/api/overlay/layouts", (OverlayLayoutService layouts) =>
            Results.Ok(layouts.GetLayouts()));

        app.MapPost("/api/overlay/layouts", (OverlayLayoutPreset preset, OverlayLayoutService layouts) =>
            Results.Ok(layouts.CreateLayout(preset)));

        app.MapPut("/api/overlay/layouts/{id}", (string id, OverlayLayoutPreset preset, OverlayLayoutService layouts) =>
        {
            var updated = layouts.UpdateLayout(id, preset);
            return updated is null ? Results.NotFound(new { error = "Overlay layout not found" }) : Results.Ok(updated);
        });

        app.MapDelete("/api/overlay/layouts/{id}", (string id, OverlayLayoutService layouts) =>
        {
            var deleted = layouts.DeleteLayout(id);
            return Results.Ok(new { ok = deleted, id });
        });

        app.MapPost("/api/overlay/layouts/{id}/activate", (string id, OverlayLayoutService layouts, ConfigStore store) =>
        {
            var active = layouts.ActivateLayout(id);
            return active is null
                ? Results.NotFound(new { error = "Overlay layout not found" })
                : Results.Ok(new { ok = true, layout = active, settings = store.GetSettings() });
        });

        app.MapPost("/api/overlay/layouts/import-code", (ImportShareCodeRequest req, OverlayLayoutService layouts) =>
        {
            var (ok, error, layout) = layouts.ImportShareCode(req.Code);
            return ok
                ? Results.Ok(new { ok = true, layout })
                : Results.BadRequest(new { ok = false, error });
        });
    }

    // ==================== HELPER FUNCTIONS ====================

    private sealed class EnrichedCombatSnapshotDto : CombatSnapshotDto
    {
        public long HeartbeatsSeen { get; set; }
        public int? LiveGamePingMs { get; set; }
    }

    private static EnrichedCombatSnapshotDto EnrichCombatSnapshot(CombatSnapshotDto snap, CombatEngineService combat) => new()
    {
        Mode = snap.Mode,
        Active = snap.Active,
        EncounterName = snap.EncounterName,
        ActiveDevice = snap.ActiveDevice,
        LockedPort = snap.LockedPort,
        StreamSynchronized = snap.StreamSynchronized,
        InCombat = snap.InCombat,
        DurationSeconds = snap.DurationSeconds,
        PartyTotalDamage = snap.PartyTotalDamage,
        PartyDps = snap.PartyDps,
        BossHpPercent = snap.BossHpPercent,
        BossCurrentHp = snap.BossCurrentHp,
        BossMaxHp = snap.BossMaxHp,
        PacketsCaptured = snap.PacketsCaptured,
        CombatPacketsMatched = snap.CombatPacketsMatched,
        HeartbeatsSeen = combat.GetHeartbeatsSeen(),
        FramesDecoded = snap.FramesDecoded,
        Lz4BundlesDecoded = snap.Lz4BundlesDecoded,
        LiveGamePingMs = combat.GetLiveInGamePingMs(),
        DetectedSelfName = snap.DetectedSelfName,
        DetectedSelfServer = snap.DetectedSelfServer,
        DetectedSelfClass = snap.DetectedSelfClass,
        DetectedSelfCombatPower = snap.DetectedSelfCombatPower,
        GameProcessDetected = snap.GameProcessDetected,
        Combatants = snap.Combatants,
        RecentEvents = snap.RecentEvents,
        StatusMessage = snap.StatusMessage
    };

    private static OverlayWidgetLayoutStateDto ParseOverlayWidgetsPayload(
        JsonElement root,
        OverlayWidgetLayoutStateDto current)
    {
        var source = root;
        if (source.ValueKind == JsonValueKind.Object &&
            source.TryGetProperty("layout", out var layoutEl) &&
            layoutEl.ValueKind == JsonValueKind.Object)
        {
            source = layoutEl;
        }

        var result = new OverlayWidgetLayoutStateDto
        {
            StylePreset = current.StylePreset,
            UiScale = current.UiScale,
            Opacity = current.Opacity,
            UpdateRateMs = current.UpdateRateMs,
            SnapToGrid = current.SnapToGrid,
            GridSize = current.GridSize,
            ShowGameButton = current.ShowGameButton,
            GameButtonHotkey = current.GameButtonHotkey,
            ActiveMonitor = current.ActiveMonitor,
            Widgets = current.Widgets.Select(w => new OverlayWidgetInstanceDto
            {
                Id = w.Id,
                Enabled = w.Enabled,
                X = w.X,
                Y = w.Y,
                W = w.W,
                H = w.H,
                BaseW = w.BaseW,
                BaseH = w.BaseH,
                Scale = w.Scale,
                Opacity = w.Opacity,
                ShowHeader = w.ShowHeader,
                ShowBackground = w.ShowBackground,
                CompactMode = w.CompactMode,
                FontScale = w.FontScale,
                MaxItems = w.MaxItems,
                MonitorIndex = w.MonitorIndex,
                Locked = w.Locked,
                ZIndex = w.ZIndex,
                Options = w.Options is null ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) : new Dictionary<string, string>(w.Options, StringComparer.OrdinalIgnoreCase),
                CustomOptions = w.CustomOptions is null ? null : new Dictionary<string, string>(w.CustomOptions, StringComparer.OrdinalIgnoreCase)
            }).ToList()
        };

        if (source.ValueKind != JsonValueKind.Object)
            return result;

        if (TryGetString(source, "stylePreset", out var preset)) result.StylePreset = preset;
        if (TryGetDouble(source, "uiScale", out var uiScale)) result.UiScale = uiScale;
        else if (TryGetDouble(source, "scale", out var scale)) result.UiScale = scale;
        if (TryGetDouble(source, "opacity", out var opacity)) result.Opacity = opacity;
        if (TryGetInt(source, "updateRateMs", out var rateMs)) result.UpdateRateMs = rateMs;
        if (TryGetBool(source, "snapToGrid", out var snap)) result.SnapToGrid = snap;
        if (TryGetInt(source, "gridSize", out var gridSize)) result.GridSize = gridSize;
        if (TryGetBool(source, "showGameButton", out var showBtn)) result.ShowGameButton = showBtn;
        if (TryGetString(source, "gameButtonHotkey", out var hotkey)) result.GameButtonHotkey = hotkey;
        else if (TryGetString(source, "hotkeyControls", out var hotkeyAlt)) result.GameButtonHotkey = hotkeyAlt;
        if (TryGetInt(source, "activeMonitor", out var mon)) result.ActiveMonitor = mon;
        else if (TryGetInt(source, "monitorIndex", out var monAlt)) result.ActiveMonitor = monAlt;

        if (source.TryGetProperty("widgets", out var widgetsEl))
        {
            var existingById = result.Widgets.ToDictionary(w => w.Id, StringComparer.OrdinalIgnoreCase);
            var incomingList = new List<OverlayWidgetInstanceDto>();
            if (widgetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in widgetsEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var itemId = TryGetString(item, "id", out var parsedId) ? parsedId : "";
                    existingById.TryGetValue(itemId, out var existingWidget);
                    var parsedItem = ParseWidgetInstance(item, null, existingWidget);
                    if (!string.IsNullOrWhiteSpace(parsedItem.Id))
                        incomingList.Add(parsedItem);
                }
            }
            else if (widgetsEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in widgetsEl.EnumerateObject())
                {
                    if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                    var itemId = TryGetString(prop.Value, "id", out var parsedId) && !string.IsNullOrWhiteSpace(parsedId)
                        ? parsedId
                        : prop.Name;
                    existingById.TryGetValue(itemId, out var existingWidget);
                    var parsedItem = ParseWidgetInstance(prop.Value, prop.Name, existingWidget);
                    if (!string.IsNullOrWhiteSpace(parsedItem.Id))
                        incomingList.Add(parsedItem);
                }
            }

            if (incomingList.Count > 0)
            {
                foreach (var w in incomingList)
                    existingById[w.Id] = w;
                result.Widgets = existingById.Values.ToList();
            }
        }

        return result;
    }

    private static OverlayWidgetInstanceDto ParseWidgetInstance(JsonElement el, string? fallbackId, OverlayWidgetInstanceDto? existing = null)
    {
        var dto = new OverlayWidgetInstanceDto
        {
            Id = TryGetString(el, "id", out var id) && !string.IsNullOrWhiteSpace(id) ? id : (fallbackId ?? existing?.Id ?? ""),
            Enabled = existing?.Enabled ?? false,
            X = existing?.X ?? 0,
            Y = existing?.Y ?? 0,
            W = existing?.W ?? 0,
            H = existing?.H ?? 0,
            BaseW = existing?.BaseW ?? 320,
            BaseH = existing?.BaseH ?? 180,
            Scale = existing?.Scale ?? 1.0,
            Opacity = existing?.Opacity ?? 0.88,
            ShowHeader = existing?.ShowHeader ?? true,
            ShowBackground = existing?.ShowBackground ?? true,
            CompactMode = existing?.CompactMode ?? false,
            FontScale = existing?.FontScale ?? 1.0,
            MaxItems = existing?.MaxItems ?? 6,
            MonitorIndex = existing?.MonitorIndex ?? 1,
            Locked = existing?.Locked ?? false,
            ZIndex = existing?.ZIndex ?? 1,
            Options = existing?.Options is not null
                ? new Dictionary<string, string>(existing.Options, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            CustomOptions = existing?.CustomOptions is not null
                ? new Dictionary<string, string>(existing.CustomOptions, StringComparer.OrdinalIgnoreCase)
                : null
        };
        if (TryGetBool(el, "enabled", out var enabled)) dto.Enabled = enabled;
        if (TryGetInt(el, "x", out var x)) dto.X = x;
        if (TryGetInt(el, "y", out var y)) dto.Y = y;
        if (TryGetInt(el, "w", out var w)) dto.W = w;
        if (TryGetInt(el, "h", out var h)) dto.H = h;
        if (TryGetInt(el, "baseW", out var baseW)) dto.BaseW = baseW;
        if (TryGetInt(el, "baseH", out var baseH)) dto.BaseH = baseH;
        if (TryGetDouble(el, "scale", out var scale)) dto.Scale = scale;
        if (TryGetDouble(el, "opacity", out var opacity)) dto.Opacity = opacity;
        if (TryGetBool(el, "showHeader", out var showHeader)) dto.ShowHeader = showHeader;
        if (TryGetBool(el, "showBackground", out var showBackground)) dto.ShowBackground = showBackground;
        if (TryGetBool(el, "compactMode", out var compactMode)) dto.CompactMode = compactMode;
        if (TryGetDouble(el, "fontScale", out var fontScale)) dto.FontScale = fontScale;
        if (TryGetInt(el, "maxItems", out var maxItems)) dto.MaxItems = maxItems;
        if (TryGetInt(el, "monitorIndex", out var mon)) dto.MonitorIndex = mon;
        if (TryGetBool(el, "locked", out var locked)) dto.Locked = locked;
        if (TryGetInt(el, "zIndex", out var z)) dto.ZIndex = z;
        if (TryGetPropertyCaseInsensitive(el, "options", out var optsEl) && optsEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in optsEl.EnumerateObject())
            {
                dto.Options[p.Name] = p.Value.ValueKind == JsonValueKind.String
                    ? (p.Value.GetString() ?? "")
                    : p.Value.ToString();
            }
            dto.CustomOptions = new Dictionary<string, string>(dto.Options, StringComparer.OrdinalIgnoreCase);
        }
        else if (TryGetPropertyCaseInsensitive(el, "customOptions", out var custEl) && custEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in custEl.EnumerateObject())
            {
                dto.Options[p.Name] = p.Value.ValueKind == JsonValueKind.String
                    ? (p.Value.GetString() ?? "")
                    : p.Value.ToString();
            }
            dto.CustomOptions = new Dictionary<string, string>(dto.Options, StringComparer.OrdinalIgnoreCase);
        }
        return dto;
    }

    private static ShopTrackerResponseDto EnrichShopTrackerResponse(ShopTrackerResponseDto dto)
    {
        if (dto is null)
            return new ShopTrackerResponseDto();

        int liveCount = 0;
        string latestUtc = dto.LastLiveSyncUtc ?? "";
        if (dto.Items is not null)
        {
            foreach (var item in dto.Items)
            {
                if (item is null || !item.AutoTracked)
                    continue;
                liveCount++;
                if (!string.IsNullOrWhiteSpace(item.LastAutoTrackedUtc) &&
                    (string.IsNullOrWhiteSpace(latestUtc) ||
                     string.CompareOrdinal(item.LastAutoTrackedUtc, latestUtc) > 0))
                {
                    latestUtc = item.LastAutoTrackedUtc;
                }
            }
        }

        dto.LiveTrackedCount = liveCount;
        dto.AutoTracked = liveCount > 0;
        dto.LastLiveSyncUtc = latestUtc;
        return dto;
    }

    private static void WireChecklistAutomationHooks(
        CombatEngineService combat,
        PvpTrackerService pvp,
        TimerChecklistService timers,
        CharacterSyncService me,
        ShopTrackerService shop,
        Aion2CatalogService catalog)
    {
        void EnsureChecklistCharacterSynced()
        {
            try
            {
                var currentChar = me.GetCurrent();
                if (currentChar.Detected && !string.IsNullOrWhiteSpace(currentChar.Name))
                {
                    timers.SyncForActiveCharacter(
                        currentChar.Profile?.Id,
                        currentChar.Name,
                        currentChar.ClassName,
                        currentChar.ServerName);
                }
            }
            catch
            {
                // Non-fatal active character sync
            }
        }

        // Live 1:1 combat/dungeon/boss/event/cube activity observations -> BOTH ShopTracker & Checklists
        combat.ActivityObserved += (actType, detail) =>
        {
            if (string.IsNullOrWhiteSpace(actType))
                return;
            EnsureChecklistCharacterSynced();
            try { shop.RecordAutoActivity(actType, detail); } catch { }
            try { timers.RecordAutoActivity(actType, detail); } catch { }
        };

        // Passive Npcap 0x561E / 0x561B item acquisitions auto-track Odyle Energy, Stigma Shards,
        // Daevanion Crystals, Potential Stones, Abyssal Manastones/Soulstones, Soul Codex & Command Scrolls!
        combat.LootDropped += ev =>
        {
            try
            {
                var info = catalog.GetItemInfo(ev.ItemId);
                string resolvedName = info.Known && !string.IsNullOrWhiteSpace(info.Name) ? info.Name : "";
                bool inAbyss = pvp.GetState().ActiveAbyssSession is not null;

                // Always forward real gained drops or known item IDs so live drops are never silently dropped
                if (ev.IsGainedPacket || info.Known || ev.ItemId > 0)
                {
                    EnsureChecklistCharacterSynced();
                    try { shop.RecordAutoItemAcquired((int)ev.ItemId, resolvedName, ev.Count, inAbyss); } catch { }
                    try { timers.RecordLoot((int)ev.ItemId, resolvedName, ev.Count, inAbyss); } catch { }
                }
            }
            catch
            {
                // Non-fatal live item auto-tracking
            }
        };

        combat.FieldBossKilled += (_, bossName) =>
        {
            EnsureChecklistCharacterSynced();
            try { shop.RecordAutoActivity("fieldboss", bossName); } catch { }
            try { timers.RecordAutoActivity("fieldboss", bossName); } catch { }
        };

        combat.AbyssZoneEntered += ev =>
        {
            EnsureChecklistCharacterSynced();
            var label = ev is not null ? $"Abyss Layer {ev.Layer}" : "Reshanta";
            try { shop.RecordAutoActivity("abyss", label); } catch { }
            try { timers.RecordAutoActivity("abyss", label); } catch { }
        };

        pvp.ArenaMatchRecorded += match =>
        {
            EnsureChecklistCharacterSynced();
            var label = match?.OpponentName;
            try { shop.RecordAutoActivity("arena", label); } catch { }
            try { timers.RecordAutoActivity("arena", label); } catch { }
        };

        pvp.AbyssLootRecorded += loot =>
        {
            if (loot is null) return;
            EnsureChecklistCharacterSynced();
            var qty = Math.Max(1, loot.Quantity);
            try { shop.RecordAutoItemAcquired(0, loot.ItemName, qty, isInAbyss: true); } catch { }
            try { timers.RecordLoot(0, loot.ItemName, qty, isInAbyss: true); } catch { }
        };
    }

    private static void SanitizeTimerPopupSettings(OverlaySettings ov)
    {
        if (ov is null) return;
        ov.TimerPopupLeadSeconds = ov.TimerPopupLeadSeconds <= 0
            ? 180
            : Math.Clamp(ov.TimerPopupLeadSeconds, 15, 3600);
        ov.TimerPopupStayAfterSpawnSeconds = ov.TimerPopupStayAfterSpawnSeconds <= 0
            ? 45
            : Math.Clamp(ov.TimerPopupStayAfterSpawnSeconds, 10, 300);
        ov.TimerPopupX = double.IsFinite(ov.TimerPopupX)
            ? (ov.TimerPopupX < 0 ? -1.0 : Math.Round(Math.Clamp(ov.TimerPopupX, 0.0, 1920.0), 1))
            : -1.0;
        ov.TimerPopupY = double.IsFinite(ov.TimerPopupY)
            ? Math.Round(Math.Clamp(ov.TimerPopupY, 0.0, 1080.0), 1)
            : 24.0;
        ov.TimerPopupScale = double.IsFinite(ov.TimerPopupScale) && ov.TimerPopupScale > 0
            ? Math.Round(Math.Clamp(ov.TimerPopupScale, 0.65, 1.85), 2)
            : 1.0;
    }

    private static async Task<IResult> ApplyOverlaySettingsUpdateAsync(
        HttpRequest req,
        ConfigStore store,
        JsonSerializerOptions sseJsonOptions,
        CancellationToken ct)
    {
        var prev = store.GetSettings();
        var prevJson = JsonSerializer.Serialize(prev, sseJsonOptions);
        var next = JsonSerializer.Deserialize<UserSettings>(prevJson, sseJsonOptions) ?? new UserSettings();
        next.Overlay ??= new OverlaySettings();
        SanitizeTimerPopupSettings(next.Overlay);

        try
        {
            using var doc = await JsonDocument.ParseAsync(req.Body, cancellationToken: ct);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return Results.BadRequest(new { ok = false, error = "Invalid overlay settings JSON payload." });

            var root = doc.RootElement;
            var ovEl = TryGetPropertyCaseInsensitive(root, "overlay", out var nestedOv) && nestedOv.ValueKind == JsonValueKind.Object
                ? nestedOv
                : root;

            var ov = next.Overlay;
            if (TryGetBool(ovEl, "enabled", out var enabled)) ov.Enabled = enabled;
            if (TryGetBool(ovEl, "clickThrough", out var clickThrough)) ov.ClickThrough = clickThrough;
            if (TryGetBool(ovEl, "alwaysOnTop", out var alwaysOnTop)) ov.AlwaysOnTop = alwaysOnTop;
            if (TryGetInt(ovEl, "posX", out var posX)) ov.PosX = posX;
            if (TryGetInt(ovEl, "posY", out var posY)) ov.PosY = posY;
            if (TryGetInt(ovEl, "width", out var width)) ov.Width = Math.Clamp(width, 200, 1400);
            if (TryGetDouble(ovEl, "opacity", out var opacity)) ov.Opacity = Math.Clamp(opacity, 0.25, 1.0);
            if (TryGetDouble(ovEl, "scale", out var scale)) ov.Scale = Math.Clamp(scale, 0.65, 1.6);
            if (TryGetInt(ovEl, "maxRows", out var maxRows)) ov.MaxRows = Math.Clamp(maxRows, 1, 24);
            if (TryGetBool(ovEl, "showDpsModule", out var showDps)) ov.ShowDpsModule = showDps;
            if (TryGetBool(ovEl, "showTimerModule", out var showTimer)) ov.ShowTimerModule = showTimer;
            if (TryGetBool(ovEl, "showHpsColumn", out var showHps)) ov.ShowHpsColumn = showHps;
            if (TryGetBool(ovEl, "showCritColumn", out var showCrit)) ov.ShowCritColumn = showCrit;
            if (TryGetBool(ovEl, "showTotalColumn", out var showTotal)) ov.ShowTotalColumn = showTotal;
            if (TryGetBool(ovEl, "showClassBadge", out var showBadge)) ov.ShowClassBadge = showBadge;
            if (TryGetString(ovEl, "barStyle", out var barStyle) && !string.IsNullOrWhiteSpace(barStyle)) ov.BarStyle = barStyle.Trim();
            if (TryGetString(ovEl, "backgroundHex", out var bgHex) && !string.IsNullOrWhiteSpace(bgHex)) ov.BackgroundHex = bgHex.Trim();
            if (TryGetString(ovEl, "autoHideMode", out var autoHide) && !string.IsNullOrWhiteSpace(autoHide)) ov.AutoHideMode = NormalizeAutoHideMode(autoHide);
            if (TryGetDouble(ovEl, "menuFadeOpacity", out var menuFade)) ov.MenuFadeOpacity = Math.Clamp(menuFade, 0.05, 0.9);
            if (TryGetBool(ovEl, "showFavoriteTimersOnly", out var favOnly)) ov.ShowFavoriteTimersOnly = favOnly;
            if (TryGetBool(ovEl, "showSkillIcons", out var showIcons)) ov.ShowSkillIcons = showIcons;
            if (TryGetString(ovEl, "activeLayoutId", out var layoutId) && !string.IsNullOrWhiteSpace(layoutId)) ov.ActiveLayoutId = layoutId.Trim();
            if (TryGetInt(ovEl, "updateRateMs", out var updateRate)) ov.UpdateRateMs = Math.Clamp(updateRate, 50, 1000);
            if (TryGetBool(ovEl, "snapToGrid", out var snap)) ov.SnapToGrid = snap;
            if (TryGetBool(ovEl, "showGameButton", out var showBtn)) ov.ShowGameButton = showBtn;
            if (TryGetString(ovEl, "stylePreset", out var preset) && !string.IsNullOrWhiteSpace(preset)) ov.StylePreset = preset.Trim();
            if (TryGetInt(ovEl, "monitorIndex", out var mon)) ov.MonitorIndex = Math.Max(1, mon);
            if (TryGetString(ovEl, "hotkeyControls", out var hk) && !string.IsNullOrWhiteSpace(hk)) ov.HotkeyControls = hk.Trim();

            // v7.14 / v7.18 Timer Spawn Popup Settings (movable & scalable)
            if (TryGetBool(ovEl, "timerPopupEnabled", out var tpEnabled)) ov.TimerPopupEnabled = tpEnabled;
            if (TryGetInt(ovEl, "timerPopupLeadSeconds", out var tpLead)) ov.TimerPopupLeadSeconds = Math.Clamp(tpLead, 15, 3600);
            if (TryGetInt(ovEl, "timerPopupStayAfterSpawnSeconds", out var tpStay)) ov.TimerPopupStayAfterSpawnSeconds = Math.Clamp(tpStay, 10, 300);
            if (TryGetBool(ovEl, "timerPopupFieldBosses", out var tpFb)) ov.TimerPopupFieldBosses = tpFb;
            if (TryGetBool(ovEl, "timerPopupWorldBosses", out var tpWb)) ov.TimerPopupWorldBosses = tpWb;
            if (TryGetBool(ovEl, "timerPopupEvents", out var tpEv)) ov.TimerPopupEvents = tpEv;
            if (TryGetDouble(ovEl, "timerPopupX", out var tpX) && double.IsFinite(tpX)) ov.TimerPopupX = tpX < 0 ? -1.0 : Math.Round(Math.Clamp(tpX, 0.0, 1920.0), 1);
            if (TryGetDouble(ovEl, "timerPopupY", out var tpY) && double.IsFinite(tpY)) ov.TimerPopupY = Math.Round(Math.Clamp(tpY, 0.0, 1080.0), 1);
            if (TryGetDouble(ovEl, "timerPopupScale", out var tpScale) && double.IsFinite(tpScale) && tpScale > 0) ov.TimerPopupScale = Math.Round(Math.Clamp(tpScale, 0.65, 1.85), 2);

            // Optional top-level Voice/Alert settings synced from Overlay Timer settings popover
            if (TryGetBool(root, "voiceAlertsEnabled", out var voiceOn)) next.VoiceAlertsEnabled = voiceOn;
            if (TryGetBool(root, "soundAlertsEnabled", out var soundOn)) next.SoundAlertsEnabled = soundOn;
            if (TryGetDouble(root, "voiceVolume", out var voiceVol)) next.VoiceVolume = Math.Clamp(voiceVol, 0.0, 1.0);
            if (TryGetInt(root, "alertLeadMinutes", out var leadMin)) next.AlertLeadMinutes = Math.Clamp(leadMin, 1, 30);

            SanitizeTimerPopupSettings(ov);

            // User Edition protection: never allow tampering with PlayNC endpoints
            if (!IsAdminEdition)
            {
                next.ArmoryEndpoints = prev.ArmoryEndpoints ?? new ArmoryEndpointsConfig();
            }
        }
        catch
        {
            return Results.BadRequest(new { ok = false, error = "Invalid overlay settings JSON payload." });
        }

        var nextJson = JsonSerializer.Serialize(next, sseJsonOptions);
        if (string.Equals(prevJson, nextJson, StringComparison.Ordinal))
        {
            return Results.Ok(new { ok = true, unchanged = true, overlay = prev.Overlay, settings = prev });
        }

        var saved = store.SaveSettings(next);
        return Results.Ok(new { ok = true, unchanged = false, overlay = saved.Overlay, settings = saved });
    }

    private static void StartTimerPopupMonitorLoop(
        ConfigStore store,
        TimerChecklistService timers,
        CancellationToken stopToken)
    {
        var firedCycles = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        _ = Task.Run(async () =>
        {
            try { await Task.Delay(TimeSpan.FromSeconds(8), stopToken); } catch { return; }

            while (!stopToken.IsCancellationRequested)
            {
                try
                {
                    var settings = store.GetSettings();
                    var ov = settings.Overlay ?? new OverlaySettings();
                    SanitizeTimerPopupSettings(ov);

                    if (ov.TimerPopupEnabled && TimerPopupBroadcast is not null)
                    {
                        var nowUtc = DateTime.UtcNow;
                        int leadSec = ov.TimerPopupLeadSeconds;
                        int staySec = ov.TimerPopupStayAfterSpawnSeconds;

                        var items = timers.GetTimers(settings.Language);
                        foreach (var item in items)
                        {
                            if (item is null || !item.AlertEnabled)
                                continue;

                            var cat = (item.Category ?? "").Trim();
                            bool isFieldBoss = string.Equals(cat, "FieldBoss", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(cat, "Field Boss", StringComparison.OrdinalIgnoreCase);
                            bool isWorldBoss = string.Equals(cat, "WorldBoss", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(cat, "World Boss", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(cat, "Boss", StringComparison.OrdinalIgnoreCase);
                            bool isEvent = !isFieldBoss && !isWorldBoss;

                            // Boss timers must be explicitly tracked (AlertEnabled AND Favorite) so "No alert" bosses never fire!
                            if ((isFieldBoss || isWorldBoss) && !item.Favorite)
                                continue;

                            if (isFieldBoss && !ov.TimerPopupFieldBosses) continue;
                            if (isWorldBoss && !ov.TimerPopupWorldBosses) continue;
                            if (isEvent && !ov.TimerPopupEvents) continue;

                            // Skip Daily/Weekly Reset entries from boss/event spawn popups unless explicitly favorited
                            if (isEvent && !item.Favorite &&
                                (string.Equals(item.Id, "tmr-daily-reset", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(item.Id, "tmr-weekly-reset", StringComparison.OrdinalIgnoreCase)))
                            {
                                continue;
                            }

                            var nextSpawn = ResolveNextTimerOccurrenceUtc(item, nowUtc);
                            if (!nextSpawn.HasValue)
                                continue;

                            int remaining = (int)Math.Ceiling((nextSpawn.Value - nowUtc).TotalSeconds);
                            if (remaining <= 0 || remaining > leadSec)
                                continue;

                            var cycleKey = $"{item.Id}:{nextSpawn.Value:yyyyMMddHHmm}";
                            if (firedCycles.ContainsKey(cycleKey))
                                continue;

                            firedCycles[cycleKey] = nowUtc;
                            BroadcastTimerPopup(new TimerPopupEventDto
                            {
                                Id = item.Id,
                                Title = item.Name,
                                Category = isFieldBoss ? "field-boss" : (isWorldBoss ? "world-boss" : "event"),
                                Zone = item.Zone ?? "",
                                SpawnsAtUtc = nextSpawn.Value,
                                RemainingSeconds = remaining,
                                StayAfterSpawnSeconds = staySec,
                                IsFieldBoss = isFieldBoss,
                                IsWorldBoss = isWorldBoss,
                                IsEvent = isEvent,
                                IsTest = false
                            });
                        }

                        if (firedCycles.Count > 128)
                        {
                            var cutoff = nowUtc.AddHours(-6);
                            foreach (var key in firedCycles.Where(kv => kv.Value < cutoff).Select(kv => kv.Key).ToList())
                            {
                                firedCycles.Remove(key);
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { break; }
                catch
                {
                    // Non-fatal background timer popup check
                }

                try { await Task.Delay(TimeSpan.FromSeconds(10), stopToken); }
                catch (OperationCanceledException) { break; }
            }
        }, CancellationToken.None);
    }

    private static DateTime? ResolveNextTimerOccurrenceUtc(TimerEventItem item, DateTime nowUtc)
    {
        if (!string.IsNullOrWhiteSpace(item.NextSpawnUtc) &&
            DateTime.TryParse(
                item.NextSpawnUtc,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                out var explicitUtc))
        {
            return explicitUtc;
        }

        var sched = (item.ScheduleType ?? "").Trim().ToLowerInvariant();
        int min = Math.Clamp(item.MinuteOfHour, 0, 59);
        int anchorHour = ((item.AnchorHourUtc % 24) + 24) % 24;

        if (sched == "hourly")
        {
            var cand = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, min, 0, DateTimeKind.Utc);
            if (cand <= nowUtc) cand = cand.AddHours(1);
            return cand;
        }

        if (sched == "interval_hours")
        {
            int interval = Math.Clamp(item.IntervalHours, 1, 48);
            var anchor = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, anchorHour, min, 0, DateTimeKind.Utc);
            while (anchor > nowUtc) anchor = anchor.AddHours(-interval);
            while (anchor <= nowUtc) anchor = anchor.AddHours(interval);
            return anchor;
        }

        if (sched == "daily_utc")
        {
            var cand = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, anchorHour, min, 0, DateTimeKind.Utc);
            if (cand <= nowUtc) cand = cand.AddDays(1);
            return cand;
        }

        if (sched == "weekly_utc" && item.DaysOfWeek is { Count: > 0 })
        {
            for (int d = 0; d <= 7; d++)
            {
                var day = nowUtc.Date.AddDays(d);
                if (!item.DaysOfWeek.Contains((int)day.DayOfWeek))
                    continue;
                var cand = new DateTime(day.Year, day.Month, day.Day, anchorHour, min, 0, DateTimeKind.Utc);
                if (cand > nowUtc)
                    return cand;
            }
        }

        return null;
    }

    private static string NormalizeAutoHideMode(string? mode)
    {
        var normalized = (mode ?? "").Trim().ToLowerInvariant();
        return normalized is "off" or "fade" or "hide" or "minimized" ? normalized : "minimized";
    }

    private static string NormalizeAtmosphere(string? atmosphere)
    {
        var normalized = (atmosphere ?? "").Trim().ToLowerInvariant();
        return string.IsNullOrWhiteSpace(normalized) ? "clean" : normalized;
    }

    private static string NormalizeHotkeyOrDefault(string? value, string? fallback, string defaultValue)
    {
        if (!string.IsNullOrWhiteSpace(value))
            return value.Trim();
        if (!string.IsNullOrWhiteSpace(fallback))
            return fallback.Trim();
        return defaultValue;
    }

    private static string NormalizeApiLanguage(string? lang, string? fallbackLang)
    {
        var raw = !string.IsNullOrWhiteSpace(lang) ? lang.Trim() : (fallbackLang ?? "de").Trim();
        return raw.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "de";
    }

    private const string AutostartRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AutostartValueName = "AetherLog";

    private static bool IsWindowsAutostartEnabled()
    {
        if (!OperatingSystem.IsWindows())
            return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AutostartRunKeyPath, writable: false);
            var val = key?.GetValue(AutostartValueName) as string;
            return !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }

    private static bool TrySetWindowsAutostart(bool enabled, out string? commandPath, out string? error)
    {
        commandPath = null;
        error = null;
        if (!OperatingSystem.IsWindows())
        {
            error = "Windows autostart is only supported on Windows.";
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(AutostartRunKeyPath, writable: true);
            if (key is null)
            {
                error = "Unable to open HKCU Run registry key.";
                return false;
            }

            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    error = "Unable to determine current executable path.";
                    return false;
                }

                var quoted = exePath.StartsWith('"') && exePath.EndsWith('"') ? exePath : $"\"{exePath}\"";
                key.SetValue(AutostartValueName, quoted, RegistryValueKind.String);
                commandPath = quoted;
            }
            else
            {
                key.DeleteValue(AutostartValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool AreStringDictionariesEqual(Dictionary<string, string>? a, Dictionary<string, string>? b)
    {
        int countA = a?.Count ?? 0;
        int countB = b?.Count ?? 0;
        if (countA != countB) return false;
        if (countA == 0) return true;
        foreach (var kv in a!)
        {
            if (!b!.TryGetValue(kv.Key, out var otherVal) || !string.Equals(kv.Value, otherVal, StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    private static bool IsWidgetStateUnchanged(OverlayWidgetInstanceDto existing, OverlayWidgetStateDto incoming)
    {
        int clampedX = Math.Clamp(incoming.X, 0, 3840);
        int clampedY = Math.Clamp(incoming.Y, 0, 2160);
        int effW = incoming.W > 0 ? Math.Clamp(incoming.W, 80, 1400) : existing.W;
        int effH = incoming.H > 0 ? Math.Clamp(incoming.H, 24, 1000) : existing.H;
        int effBaseW = incoming.BaseW > 0 ? Math.Clamp(incoming.BaseW, 80, 1400) : existing.BaseW;
        int effBaseH = incoming.BaseH > 0 ? Math.Clamp(incoming.BaseH, 24, 1000) : existing.BaseH;
        double effScale = incoming.Scale > 0 ? Math.Round(Math.Clamp(incoming.Scale, 0.5, 2.2), 2) : existing.Scale;
        double effOpacity = incoming.Opacity > 0 ? Math.Round(Math.Clamp(incoming.Opacity, 0.2, 1.0), 2) : existing.Opacity;
        double effFontScale = incoming.FontScale > 0 ? Math.Round(Math.Clamp(incoming.FontScale, 0.65, 1.8), 2) : existing.FontScale;
        int effMaxItems = incoming.MaxItems > 0 ? Math.Clamp(incoming.MaxItems, 1, 24) : existing.MaxItems;

        return existing.Enabled == incoming.Enabled
            && existing.X == clampedX
            && existing.Y == clampedY
            && existing.W == effW
            && existing.H == effH
            && existing.BaseW == effBaseW
            && existing.BaseH == effBaseH
            && Math.Abs(existing.Scale - effScale) < 0.001
            && Math.Abs(existing.Opacity - effOpacity) < 0.001
            && existing.ShowHeader == incoming.ShowHeader
            && existing.ShowBackground == incoming.ShowBackground
            && existing.CompactMode == incoming.CompactMode
            && Math.Abs(existing.FontScale - effFontScale) < 0.001
            && existing.MaxItems == effMaxItems
            && AreStringDictionariesEqual(existing.Options, incoming.Options);
    }

    private static bool AreWidgetLayoutsEquivalent(OverlayWidgetLayoutStateDto a, OverlayWidgetLayoutStateDto b)
    {
        if (!string.Equals(a.StylePreset, b.StylePreset, StringComparison.OrdinalIgnoreCase)) return false;
        if (Math.Abs(a.UiScale - b.UiScale) >= 0.001) return false;
        if (Math.Abs(a.Opacity - b.Opacity) >= 0.001) return false;
        if (a.UpdateRateMs != b.UpdateRateMs) return false;
        if (a.SnapToGrid != b.SnapToGrid) return false;
        if (a.GridSize != b.GridSize) return false;
        if (a.ShowGameButton != b.ShowGameButton) return false;
        if (!string.Equals(a.GameButtonHotkey, b.GameButtonHotkey, StringComparison.OrdinalIgnoreCase)) return false;
        if (a.ActiveMonitor != b.ActiveMonitor) return false;

        var listA = a.Widgets ?? new();
        var listB = b.Widgets ?? new();
        if (listA.Count != listB.Count) return false;

        var mapB = listB.ToDictionary(w => w.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var wa in listA)
        {
            if (!mapB.TryGetValue(wa.Id, out var wb)) return false;
            if (wa.Enabled != wb.Enabled
                || wa.X != wb.X
                || wa.Y != wb.Y
                || wa.W != wb.W
                || wa.H != wb.H
                || wa.BaseW != wb.BaseW
                || wa.BaseH != wb.BaseH
                || Math.Abs(wa.Scale - wb.Scale) >= 0.001
                || Math.Abs(wa.Opacity - wb.Opacity) >= 0.001
                || wa.ShowHeader != wb.ShowHeader
                || wa.ShowBackground != wb.ShowBackground
                || wa.CompactMode != wb.CompactMode
                || Math.Abs(wa.FontScale - wb.FontScale) >= 0.001
                || wa.MaxItems != wb.MaxItems
                || wa.MonitorIndex != wb.MonitorIndex
                || wa.Locked != wb.Locked
                || wa.ZIndex != wb.ZIndex
                || !AreStringDictionariesEqual(wa.Options, wb.Options))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement obj, string name, out JsonElement val)
    {
        if (obj.TryGetProperty(name, out val)) return true;
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                val = prop.Value;
                return true;
            }
        }
        val = default;
        return false;
    }

    private static bool TryGetString(JsonElement obj, string name, out string value)
    {
        if (TryGetPropertyCaseInsensitive(obj, name, out var el) && el.ValueKind == JsonValueKind.String)
        {
            value = el.GetString() ?? "";
            return true;
        }
        value = "";
        return false;
    }

    private static bool TryGetBool(JsonElement obj, string name, out bool value)
    {
        if (TryGetPropertyCaseInsensitive(obj, name, out var el) &&
            (el.ValueKind == JsonValueKind.True || el.ValueKind == JsonValueKind.False))
        {
            value = el.GetBoolean();
            return true;
        }
        value = false;
        return false;
    }

    private static bool TryGetInt(JsonElement obj, string name, out int value)
    {
        if (TryGetPropertyCaseInsensitive(obj, name, out var el) && el.ValueKind == JsonValueKind.Number)
        {
            if (el.TryGetInt32(out value)) return true;
            if (el.TryGetDouble(out var d)) { value = (int)Math.Round(d); return true; }
        }
        value = 0;
        return false;
    }

    private static bool TryGetDouble(JsonElement obj, string name, out double value)
    {
        if (TryGetPropertyCaseInsensitive(obj, name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out value))
            return true;
        value = 0;
        return false;
    }

    private static int ResolveAvailablePort(int? preferredPort)
    {
        int candidate;
        if (preferredPort is > 0 and <= 65535)
        {
            candidate = preferredPort.Value;
        }
        else
        {
            var portRaw = Environment.GetEnvironmentVariable("AION2_PORT");
            candidate = int.TryParse(portRaw, out var envPort) && envPort is > 0 and <= 65535
                ? envPort
                : 5219;
        }

        if (IsPortAvailable(candidate))
            return candidate;

        // Auto-fallback to an OS-assigned ephemeral port when preferred port is busy
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var ephemeral = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return ephemeral;
    }

    private static bool IsPortAvailable(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveWebRootPath()
    {
        var cwdWww = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        if (Directory.Exists(cwdWww))
            return cwdWww;

        var baseWww = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (Directory.Exists(baseWww))
            return baseWww;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 5 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "wwwroot");
            if (Directory.Exists(candidate))
                return candidate;
        }

        return cwdWww;
    }

    private static bool IsRunningAsAdministrator()
    {
        try
        {
            if (!OperatingSystem.IsWindows())
                return false;
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsOverlayRunning()
    {
        try
        {
            return Process.GetProcessesByName("Aion2Companion.Overlay").Length > 0;
        }
        catch
        {
            return false;
        }
    }
}
