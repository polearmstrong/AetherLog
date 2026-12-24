using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Automatically detects the player's own Aion 2 character from live Npcap 0x3633 packets
/// (or manual binding / roster switch), syncs full live PlayNC profile, deep item details,
/// Soul Binding Rate, Arcanas, Titles, PetWing, and Daevanion boards, and keeps AccountRoster,
/// Armory pins, and Checklists synchronized across mains and alts with full EN/DE cache isolation.
/// </summary>
public sealed class CharacterSyncService
{
    private const string FileName = "my-character.json";

    private readonly ConfigStore _store;
    private readonly PlayNcArmoryService _armory;
    private readonly TimerChecklistService _checklists;
    private readonly AccountRosterService _roster;
    private readonly object _lock = new();
    private readonly SemaphoreSlim _syncGate = new(1, 1);

    private DetectedCharacterDto _current;
    private DateTime _lastAutoSyncUtc = DateTime.MinValue;
    private string _lastSyncedKey = "";
    private string _lastLanguage;
    private string? _inFlightLangRefreshCode;
    private Task<DetectedCharacterDto>? _inFlightLangRefreshTask;

    public event Action<DetectedCharacterDto>? CharacterUpdated;

    public CharacterSyncService(
        ConfigStore store,
        PlayNcArmoryService armory,
        TimerChecklistService checklists,
        CombatEngineService combat,
        AccountRosterService roster)
    {
        _store = store;
        _armory = armory;
        _checklists = checklists;
        _roster = roster;
        _lastLanguage = NormalizeLang(_store.GetSettings().Language);

        _current = _store.Read(FileName, () => new DetectedCharacterDto
        {
            Detected = false,
            Source = "none",
            StatusMessage = IsDe()
                ? "Warte auf Aion 2 oder verknüpfe deinen Charakter in der Armory."
                : "Waiting for Aion 2 or bind your character in Armory."
        });

        combat.SelfCharacterDetected += OnSelfCharacterDetected;
        _store.SettingsChanged += OnSettingsChanged;

        InitializeStartupSeed();
    }

    private static string NormalizeLang(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return "de";
        return lang.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "de";
    }

    private bool IsDe(string? langOverride = null)
    {
        var effective = !string.IsNullOrWhiteSpace(langOverride)
            ? langOverride
            : _store.GetSettings().Language;
        return !NormalizeLang(effective).Equals("en", StringComparison.OrdinalIgnoreCase);
    }

    private void OnSettingsChanged(UserSettings updated)
    {
        var nextLang = NormalizeLang(updated.Language);
        Task<DetectedCharacterDto> refreshTask;
        lock (_lock)
        {
            if (string.Equals(_lastLanguage, nextLang, StringComparison.OrdinalIgnoreCase))
                return;

            _lastLanguage = nextLang;
            _armory.ClearLanguageCaches();

            refreshTask = Task.Run(async () =>
            {
                try
                {
                    return await RefreshAsync(CancellationToken.None, nextLang);
                }
                catch
                {
                    return GetCurrent();
                }
                finally
                {
                    lock (_lock)
                    {
                        if (string.Equals(_inFlightLangRefreshCode, nextLang, StringComparison.OrdinalIgnoreCase))
                        {
                            _inFlightLangRefreshCode = null;
                            _inFlightLangRefreshTask = null;
                        }
                    }
                }
            });

            _inFlightLangRefreshCode = nextLang;
            _inFlightLangRefreshTask = refreshTask;
        }
        _ = refreshTask;
    }

    private void InitializeStartupSeed()
    {
        _roster.PurgeDemoAndInvalidEntries();

        // Purge corrupted/demo my-character.json (e.g. demo-vaeloria hijack) immediately on startup
        lock (_lock)
        {
            bool currentIsDemo =
                AccountRosterService.IsDemoOrInvalidCharacter(_current.Profile?.Id, _current.Name) ||
                string.Equals(_current.Source, "demo", StringComparison.OrdinalIgnoreCase) ||
                (_current.Profile is not null && AccountRosterService.IsDemoOrInvalidCharacter(_current.Profile.Id, _current.Profile.Name));

            if (currentIsDemo)
            {
                _current = new DetectedCharacterDto
                {
                    Detected = false,
                    Source = "none",
                    StatusMessage = IsDe()
                        ? "Bereinige ungültige Charakterdaten und synchronisiere von PlayNC..."
                        : "Cleaning invalid character state and syncing from PlayNC..."
                };
                SaveLocked();
            }
        }

        var existingRoster = _roster.GetRoster();
        if (existingRoster.Count == 0)
        {
            return;
        }

        var active = _roster.GetActive();
        if (active is null)
            return;

        // Immediately sync checklist profile & ActiveCharacterId for the active character
        try
        {
            _checklists.SyncForActiveCharacter(active.Id, active.Name, active.ClassName, active.ServerName);
        }
        catch { }

        bool nameMismatch = !string.Equals(_current.Name, active.Name, StringComparison.OrdinalIgnoreCase);
        bool needsHydration = !_current.Detected ||
                              string.IsNullOrWhiteSpace(_current.Name) ||
                              nameMismatch ||
                              _current.Profile is null ||
                              _current.Profile.ResonancePve is null ||
                              AccountRosterService.IsDemoOrInvalidCharacter(_current.Profile.Id, _current.Profile.Name);

        if (!_current.Detected || string.IsNullOrWhiteSpace(_current.Name) || nameMismatch)
        {
            lock (_lock)
            {
                _current.Detected = true;
                _current.Source = active.Source;
                _current.Name = active.Name;
                _current.ServerId = active.ServerId;
                _current.ServerName = PlayNcArmoryService.NormalizeServerName(active.ServerName);
                _current.Region = active.Region;
                _current.ClassName = active.ClassName;
                _current.CombatPower = active.CombatPower;
                _current.Profile = nameMismatch ? null : _current.Profile;
                _current.ArmorySynced = !nameMismatch && _current.ArmorySynced;
                _current.StatusMessage = IsDe()
                    ? $"Aktiver Account-Charakter: {active.Name} ({_current.ServerName})"
                    : $"Active account character: {active.Name} ({_current.ServerName})";
                SaveLocked();
            }
        }

        // Auto-heal stale packet class mismatch (e.g. raw jobCode overriding PlayNC's authoritative ClassName)
        lock (_lock)
        {
            if (_current.Profile is not null &&
                !string.IsNullOrWhiteSpace(_current.Profile.ClassName) &&
                !string.Equals(_current.ClassName, _current.Profile.ClassName, StringComparison.OrdinalIgnoreCase))
            {
                _current.ClassName = _current.Profile.ClassName;
                SaveLocked();
            }
        }

        if (needsHydration)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await SwitchActiveAsync(active.Id, CancellationToken.None);
                }
                catch { }
            });
        }
    }

    public DetectedCharacterDto GetCurrent()
    {
        lock (_lock)
        {
            return new DetectedCharacterDto
            {
                Detected = _current.Detected,
                Source = _current.Source,
                EntityId = _current.EntityId,
                Name = _current.Name,
                ServerId = _current.ServerId,
                ServerName = _current.ServerName,
                Region = _current.Region,
                ClassName = !string.IsNullOrWhiteSpace(_current.Profile?.ClassName)
                    ? _current.Profile.ClassName
                    : _current.ClassName,
                CombatPower = _current.CombatPower,
                ArmorySynced = _current.ArmorySynced,
                LastDetectedUtc = _current.LastDetectedUtc,
                LastSyncedUtc = _current.LastSyncedUtc,
                StatusMessage = _current.StatusMessage,
                Profile = _current.Profile
            };
        }
    }

    private void OnSelfCharacterDetected(Aion2PlayerInfoEvent ev)
    {
        if (string.IsNullOrWhiteSpace(ev.PlayerName))
            return;

        var cleanName = ev.PlayerName.Trim();
        // Reject demo/invalid/placeholder names or packets missing a verified serverId + className
        if (AccountRosterService.IsDemoOrInvalidCharacter(null, cleanName) ||
            ev.ServerId <= 0 ||
            string.IsNullOrWhiteSpace(ev.ClassName))
        {
            return;
        }

        string syncKey = $"{cleanName.ToLowerInvariant()}:{ev.ServerId}";
        var knownInRoster = _roster.FindKnownCharacter(cleanName, ev.ServerId);
        bool isSameAsCurrent;
        bool shouldFetchArmory = false;

        lock (_lock)
        {
            isSameAsCurrent = string.Equals(_current.Name, cleanName, StringComparison.OrdinalIgnoreCase) &&
                              (_current.ServerId <= 0 || _current.ServerId == ev.ServerId);

            if (isSameAsCurrent)
            {
                // Same active character confirmed live — update entityId / live CP without wiping profile
                // Never overwrite PlayNC's authoritative ClassName with raw packet jobCode
                _current.Detected = true;
                _current.EntityId = ev.EntityId;
                if (ev.ServerId > 0) _current.ServerId = ev.ServerId;
                if (string.IsNullOrWhiteSpace(_current.Profile?.ClassName) && !string.IsNullOrWhiteSpace(ev.ClassName))
                    _current.ClassName = ev.ClassName;
                if (ev.CombatPower > 0) _current.CombatPower = ev.CombatPower;
                _current.LastDetectedUtc = DateTime.UtcNow.ToString("O");

                shouldFetchArmory = !_current.ArmorySynced ||
                                    _current.Profile is null ||
                                    !string.Equals(_lastSyncedKey, syncKey, StringComparison.Ordinal) ||
                                    (DateTime.UtcNow - _lastAutoSyncUtc).TotalMinutes >= 3;
                if (shouldFetchArmory)
                {
                    _lastSyncedKey = syncKey;
                    _lastAutoSyncUtc = DateTime.UtcNow;
                }
                SaveLocked();
            }
            else if (knownInRoster is not null)
            {
                // Known own-account alt — fast-path switch!
                _lastSyncedKey = syncKey;
                _lastAutoSyncUtc = DateTime.UtcNow;
                shouldFetchArmory = true;
            }
            else
            {
                // Unknown character name from packet: DO NOT overwrite _current, _roster, or _checklists yet!
                // Throttle background live PlayNC verification so noisy/spurious frames cannot spam or hijack.
                bool recentlyChecked = string.Equals(_lastSyncedKey, syncKey, StringComparison.Ordinal) &&
                                       (DateTime.UtcNow - _lastAutoSyncUtc).TotalSeconds < 30;
                if (recentlyChecked)
                    return;

                _lastSyncedKey = syncKey;
                _lastAutoSyncUtc = DateTime.UtcNow;
                shouldFetchArmory = true;
            }
        }

        if (isSameAsCurrent)
        {
            CharacterUpdated?.Invoke(GetCurrent());
            if (shouldFetchArmory)
            {
                _ = Task.Run(() => SyncWithPlayNcAsync(
                    cleanName,
                    ev.ServerId,
                    regionHint: null,
                    source: "auto-npcap",
                    expectedClassName: ev.ClassName));
            }
            return;
        }

        if (knownInRoster is not null)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    var switched = await SwitchActiveAsync(knownInRoster.Id, CancellationToken.None);
                    lock (_lock)
                    {
                        if (string.Equals(_current.Name, cleanName, StringComparison.OrdinalIgnoreCase))
                        {
                            _current.EntityId = ev.EntityId;
                            _current.LastDetectedUtc = DateTime.UtcNow.ToString("O");
                            SaveLocked();
                        }
                    }
                    _ = switched;
                }
                catch { }
            });
            return;
        }

        // Unknown packet character: verify strictly against LIVE PlayNC (exact name + exact server + matching class)
        // before EVER modifying _current, AccountRoster, or Checklists.
        if (shouldFetchArmory)
        {
            _ = Task.Run(() => SyncWithPlayNcAsync(
                cleanName,
                ev.ServerId,
                regionHint: null,
                source: "auto-npcap",
                expectedClassName: ev.ClassName,
                packetEntityId: ev.EntityId));
        }
    }

    public async Task<DetectedCharacterDto> SwitchActiveAsync(string idOrName, CancellationToken ct = default, string? lang = null)
    {
        if (string.IsNullOrWhiteSpace(idOrName))
            return GetCurrent();

        var needle = idOrName.Trim();
        var target = _roster.SetActive(needle);

        if (target is null)
        {
            return await SyncWithPlayNcAsync(needle, 0, regionHint: null, source: "manual-switch", ct, lang);
        }

        var isDe = IsDe(lang);
        var normalizedServer = PlayNcArmoryService.NormalizeServerName(target.ServerName);

        lock (_lock)
        {
            _current.Detected = true;
            _current.Source = target.Source;
            _current.Name = target.Name;
            _current.ServerId = target.ServerId;
            _current.ServerName = normalizedServer;
            _current.Region = target.Region;
            _current.ClassName = target.ClassName;
            _current.CombatPower = target.CombatPower;
            _current.StatusMessage = isDe
                ? $"Wechsle zu {target.Name} ({normalizedServer}) — lade Live-Profil..."
                : $"Switching to {target.Name} ({normalizedServer}) — loading live profile...";
            SaveLocked();
        }

        // Immediately switch active checklist character!
        try
        {
            _checklists.SyncForActiveCharacter(target.Id, target.Name, target.ClassName, normalizedServer);
        }
        catch { }

        UpdateDefaultRegionAndServer(target.Region, normalizedServer);
        CharacterUpdated?.Invoke(GetCurrent());

        if (!string.IsNullOrWhiteSpace(target.Id) &&
            !target.Id.StartsWith("pkt-", StringComparison.OrdinalIgnoreCase) &&
            !target.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
        {
            var resp = await _armory.GetCharacterAsync(
                target.Id,
                target.Region,
                target.ServerId > 0 ? target.ServerId : null,
                true,
                ct,
                deep: true,
                lang: lang);

            if (resp.Character is not null && resp.Source == "plaync")
            {
                return ApplySyncedProfile(resp.Character, target.Source, isLivePlayNc: true, ct, lang);
            }
        }

        return await SyncWithPlayNcAsync(target.Name, target.ServerId, target.Region, target.Source, ct, lang);
    }

    public async Task<DetectedCharacterDto> BindManuallyAsync(BindMyCharacterRequest req, CancellationToken ct = default, string? lang = null)
    {
        var region = string.IsNullOrWhiteSpace(req.Region) ? _store.GetSettings().DefaultRegion : req.Region;

        if (!string.IsNullOrWhiteSpace(req.Id))
        {
            var detailResp = await _armory.GetCharacterAsync(
                req.Id,
                region,
                req.ServerId > 0 ? req.ServerId : null,
                true,
                ct,
                deep: true,
                lang: lang);

            if (detailResp.Character is not null)
            {
                return ApplySyncedProfile(detailResp.Character, "manual-armory", detailResp.Source == "plaync", ct, lang);
            }
        }

        if (!string.IsNullOrWhiteSpace(req.Name))
        {
            return await SyncWithPlayNcAsync(req.Name.Trim(), req.ServerId, region, source: "manual-armory", ct, lang);
        }

        return GetCurrent();
    }

    public async Task<DetectedCharacterDto> RefreshAsync(CancellationToken ct = default, string? lang = null)
    {
        if (!string.IsNullOrWhiteSpace(lang))
        {
            var requestedLang = NormalizeLang(lang);
            if (!string.Equals(_lastLanguage, requestedLang, StringComparison.OrdinalIgnoreCase))
            {
                _lastLanguage = requestedLang;
                _armory.ClearLanguageCaches();
            }
        }

        DetectedCharacterDto cur = GetCurrent();
        if (!cur.Detected && string.IsNullOrWhiteSpace(cur.Name))
        {
            var active = _roster.GetActive();
            if (active is not null)
                return await SwitchActiveAsync(active.Id, ct, lang);

            return cur;
        }

        if (cur.Profile is not null && !string.IsNullOrWhiteSpace(cur.Profile.Id) &&
            !cur.Profile.Id.StartsWith("demo-", StringComparison.OrdinalIgnoreCase))
        {
            _armory.InvalidateCharacterCache(cur.Profile.Id);
            var resp = await _armory.GetCharacterAsync(
                cur.Profile.Id,
                cur.Region,
                cur.ServerId > 0 ? cur.ServerId : null,
                true,
                ct,
                deep: true,
                lang: lang);

            if (resp.Character is not null)
            {
                return ApplySyncedProfile(resp.Character, cur.Source, resp.Source == "plaync", ct, lang);
            }
        }

        return await SyncWithPlayNcAsync(cur.Name, cur.ServerId, cur.Region, cur.Source, ct, lang);
    }

    public async Task<DetectedCharacterDto> RefreshForLanguageAsync(string lang, CancellationToken ct = default)
    {
        var normalized = NormalizeLang(lang);
        Task<DetectedCharacterDto>? existingTask = null;
        lock (_lock)
        {
            if (string.Equals(_inFlightLangRefreshCode, normalized, StringComparison.OrdinalIgnoreCase) &&
                _inFlightLangRefreshTask is { IsCompleted: false })
            {
                existingTask = _inFlightLangRefreshTask;
            }
        }

        if (existingTask is not null)
            return await existingTask.WaitAsync(ct);

        _armory.ClearLanguageCaches();
        lock (_lock)
        {
            _lastLanguage = normalized;
        }
        return await RefreshAsync(ct, normalized);
    }

    private async Task<DetectedCharacterDto> SyncWithPlayNcAsync(
        string name,
        int packetServerId,
        string? regionHint,
        string source = "auto-npcap",
        CancellationToken ct = default,
        string? lang = null,
        string? expectedClassName = null,
        ulong packetEntityId = 0)
    {
        bool isAutoPacket = string.Equals(source, "auto-npcap", StringComparison.OrdinalIgnoreCase);

        if (AccountRosterService.IsDemoOrInvalidCharacter(null, name))
            return GetCurrent();

        await _syncGate.WaitAsync(ct);
        try
        {
            var settings = _store.GetSettings();
            var primaryRegion = string.IsNullOrWhiteSpace(regionHint) ? settings.DefaultRegion : regionHint;
            var isDe = IsDe(lang);

            var candidateRegions = new List<string> { primaryRegion, "eu", "nae", "naw", "la", "as", "kr", "tw" }
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            string matchedRegion = primaryRegion;
            int resolvedServerId = packetServerId;
            string resolvedServerName = "";

            if (packetServerId > 0)
            {
                foreach (var reg in candidateRegions.Take(5))
                {
                    var servers = await _armory.GetServersAsync(reg, ct, lang);
                    var exact = servers.FirstOrDefault(s => int.TryParse(s.Id, out int sid) && sid == packetServerId);
                    if (exact is not null)
                    {
                        matchedRegion = reg;
                        resolvedServerId = packetServerId;
                        resolvedServerName = PlayNcArmoryService.NormalizeServerName(exact.Name);
                        break;
                    }

                    int mod100 = packetServerId % 100;
                    int racePrefix = packetServerId / 1000;
                    var suffixMatch = servers.FirstOrDefault(s =>
                        int.TryParse(s.Id, out int sid) && (sid % 100) == mod100 && (sid / 1000) == racePrefix);
                    if (suffixMatch is not null && int.TryParse(suffixMatch.Id, out int mappedSid))
                    {
                        matchedRegion = reg;
                        resolvedServerId = mappedSid;
                        resolvedServerName = PlayNcArmoryService.NormalizeServerName(suffixMatch.Name);
                        break;
                    }
                }
            }

            var search = await _armory.SearchAsync(
                name,
                matchedRegion,
                resolvedServerId > 0 ? resolvedServerId.ToString() : null,
                true,
                ct,
                lang);

            // STRICT EXACT NAME MATCHING ONLY — never grab an unrelated random FirstOrDefault() player!
            CharacterSummaryDto? hit = null;
            if (search.Source == "plaync" && search.Results is { Count: > 0 })
            {
                hit = search.Results.FirstOrDefault(c =>
                    !AccountRosterService.IsDemoOrInvalidCharacter(c.Id, c.Name) &&
                    string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase) &&
                    (resolvedServerId <= 0 || c.ServerId == resolvedServerId));

                // For non-auto manual searches, allow exact name on another server in same region
                if (hit is null && !isAutoPacket)
                {
                    hit = search.Results.FirstOrDefault(c =>
                        !AccountRosterService.IsDemoOrInvalidCharacter(c.Id, c.Name) &&
                        string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                }
            }

            if (hit is null && resolvedServerId > 0 && !isAutoPacket)
            {
                search = await _armory.SearchAsync(name, matchedRegion, null, true, ct, lang);
                if (search.Source == "plaync" && search.Results is { Count: > 0 })
                {
                    hit = search.Results.FirstOrDefault(c =>
                        !AccountRosterService.IsDemoOrInvalidCharacter(c.Id, c.Name) &&
                        string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                }
            }

            if (hit is not null && search.Source == "plaync")
            {
                var detailResp = await _armory.GetCharacterAsync(
                    hit.Id,
                    matchedRegion,
                    hit.ServerId > 0 ? hit.ServerId : null,
                    true,
                    ct,
                    deep: true,
                    lang: lang);

                if (detailResp.Character is not null &&
                    detailResp.Source == "plaync" &&
                    !AccountRosterService.IsDemoOrInvalidCharacter(detailResp.Character.Id, detailResp.Character.Name))
                {
                    // For auto-npcap detections, verify exact live PlayNC name + exact server
                    if (isAutoPacket)
                    {
                        bool nameOk = string.Equals(detailResp.Character.Name, name, StringComparison.OrdinalIgnoreCase);
                        bool serverOk = resolvedServerId <= 0 || detailResp.Character.ServerId == resolvedServerId;

                        if (!nameOk || !serverOk)
                        {
                            // Packet mismatch — silently ignore to prevent character hijack
                            return GetCurrent();
                        }
                    }

                    var applied = ApplySyncedProfile(detailResp.Character, source, isLivePlayNc: true, ct, lang);
                    if (packetEntityId > 0)
                    {
                        lock (_lock)
                        {
                            if (string.Equals(_current.Name, detailResp.Character.Name, StringComparison.OrdinalIgnoreCase))
                            {
                                _current.EntityId = packetEntityId;
                                _current.LastDetectedUtc = DateTime.UtcNow.ToString("O");
                                SaveLocked();
                            }
                        }
                    }
                    return applied;
                }
            }

            // CRITICAL ANTI-HIJACK GUARD: If an auto-npcap packet did NOT match an exact live PlayNC character,
            // NEVER overwrite the user's current synced character, roster, or checklists!
            if (isAutoPacket)
            {
                return GetCurrent();
            }

            // For non-auto refresh/seed calls: never overwrite an already-synced real character with an unsynced stub
            lock (_lock)
            {
                bool alreadyHasRealProfile =
                    _current.ArmorySynced &&
                    _current.Profile is not null &&
                    !AccountRosterService.IsDemoOrInvalidCharacter(_current.Profile.Id, _current.Profile.Name) &&
                    string.Equals(_current.Name, name, StringComparison.OrdinalIgnoreCase);

                if (alreadyHasRealProfile)
                {
                    _current.StatusMessage = isDe
                        ? $"PlayNC momentan ausgelastet — zeige gespeichertes Live-Profil für {_current.Name}."
                        : $"PlayNC temporarily busy — keeping cached live profile for {_current.Name}.";
                    SaveLocked();
                }
                else
                {
                    _current.Detected = true;
                    _current.Source = source;
                    _current.Name = name;
                    _current.Region = matchedRegion;
                    if (resolvedServerId > 0) _current.ServerId = resolvedServerId;
                    if (!string.IsNullOrWhiteSpace(resolvedServerName)) _current.ServerName = resolvedServerName;
                    _current.ArmorySynced = false;
                    var srvSuffix = !string.IsNullOrWhiteSpace(resolvedServerName) ? " @ " + resolvedServerName : "";
                    _current.StatusMessage = isDe
                        ? $"Charakter erkannt ({name}{srvSuffix}), PlayNC-Armory-Abgleich noch ausstehend."
                        : $"Character detected ({name}{srvSuffix}), PlayNC Armory sync pending.";
                    SaveLocked();
                }
            }

            try
            {
                _checklists.SyncForActiveCharacter(null, name, _current.ClassName, resolvedServerName);
            }
            catch { }

            var snap = GetCurrent();
            CharacterUpdated?.Invoke(snap);
            return snap;
        }
        catch (Exception ex)
        {
            if (isAutoPacket)
            {
                return GetCurrent();
            }

            var isDe = IsDe(lang);
            lock (_lock)
            {
                _current.StatusMessage = isDe
                    ? $"Armory-Sync fehlgeschlagen: {ex.Message}"
                    : $"Armory sync failed: {ex.Message}";
                SaveLocked();
            }
            var snap = GetCurrent();
            CharacterUpdated?.Invoke(snap);
            return snap;
        }
        finally
        {
            _syncGate.Release();
        }
    }

    private DetectedCharacterDto ApplySyncedProfile(
        CharacterDetailDto profile,
        string source,
        bool isLivePlayNc,
        CancellationToken ct,
        string? lang = null)
    {
        _ = ct;

        // STRICT GUARD: Never let demo/invalid profiles (e.g. demo-vaeloria) overwrite the user's character!
        if (profile is null ||
            AccountRosterService.IsDemoOrInvalidCharacter(profile.Id, profile.Name) ||
            !isLivePlayNc)
        {
            return GetCurrent();
        }

        var isDe = IsDe(lang);
        profile.Server = PlayNcArmoryService.NormalizeServerName(profile.Server);

        lock (_lock)
        {
            _current.Detected = true;
            _current.Source = source;
            _current.Name = profile.Name;
            _current.ServerId = profile.ServerId;
            _current.ServerName = profile.Server;
            _current.Region = profile.Region;
            _current.ClassName = profile.ClassName;
            _current.CombatPower = profile.CombatPower;
            _current.ArmorySynced = isLivePlayNc;
            _current.LastSyncedUtc = DateTime.UtcNow.ToString("O");
            _current.Profile = profile;
            _current.StatusMessage = isDe
                ? $"Live synchronisiert mit PlayNC: {profile.Name} ({profile.ClassName} Lv.{profile.Level} · {profile.Server} · {profile.CombatPower:N0} CP)"
                : $"Live synced with PlayNC: {profile.Name} ({profile.ClassName} Lv.{profile.Level} · {profile.Server} · {profile.CombatPower:N0} CP)";
            SaveLocked();
        }

        UpdateDefaultRegionAndServer(profile.Region, profile.Server);

        // Upsert into AccountRoster (auto-pins in Armory)
        try
        {
            _roster.UpsertCharacter(profile, source, setActive: true);
        }
        catch { }

        // Strictly sync active character into Checklists (auto-adds & switches ActiveCharacterId, purges demos)
        try
        {
            _checklists.SyncForActiveCharacter(
                profile.Id,
                profile.Name,
                string.IsNullOrWhiteSpace(profile.ClassName) ? "Gladiator" : profile.ClassName,
                string.IsNullOrWhiteSpace(profile.Server) ? "" : profile.Server);
        }
        catch { }

        var snap = GetCurrent();
        CharacterUpdated?.Invoke(snap);
        return snap;
    }

    private void UpdateDefaultRegionAndServer(string? region, string? server)
    {
        try
        {
            var settings = _store.GetSettings();
            bool changed = false;
            if (!string.IsNullOrWhiteSpace(region) && !string.Equals(settings.DefaultRegion, region, StringComparison.OrdinalIgnoreCase))
            {
                settings.DefaultRegion = region;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(server) && !string.Equals(settings.DefaultServer, server, StringComparison.OrdinalIgnoreCase))
            {
                settings.DefaultServer = server;
                changed = true;
            }
            if (changed)
                _store.SaveSettings(settings);
        }
        catch { }
    }

    private void SaveLocked()
    {
        _store.Write(FileName, _current);
    }
}
