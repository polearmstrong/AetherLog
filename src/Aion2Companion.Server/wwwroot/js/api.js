// Typed REST + SSE client wrapper for AetherLog v7.20.0 Aion 2 Companion API

import { getPlayNcLang, getShortLang } from './state.js';

export const APP_VERSION = '7.20.0';
const API_BASE = '';
let _inFlightRequests = 0;

function emitLoadingDelta(delta) {
  _inFlightRequests = Math.max(0, _inFlightRequests + delta);
  if (typeof window !== 'undefined' && typeof window.dispatchEvent === 'function') {
    try {
      window.dispatchEvent(new CustomEvent('aetherlog:loading', { detail: { count: _inFlightRequests } }));
    } catch {}
  }
}

async function request(path, options = {}) {
  const { silentLoading = false, ...fetchOpts } = options || {};
  const init = {
    headers: {
      'Accept': 'application/json',
      ...(fetchOpts.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      ...(fetchOpts.headers || {})
    },
    ...fetchOpts
  };

  if (init.body !== undefined && typeof init.body !== 'string') {
    init.body = JSON.stringify(init.body);
  }

  if (!silentLoading) emitLoadingDelta(1);
  try {
    const res = await fetch(`${API_BASE}${path}`, init);
    const text = await res.text();
    let data = null;
    if (text) {
      try {
        data = JSON.parse(text);
      } catch {
        data = { raw: text };
      }
    }

    if (!res.ok) {
      const msg = data?.error || data?.message || data?.title || `HTTP ${res.status}`;
      const err = new Error(msg);
      err.status = res.status;
      err.payload = data;
      throw err;
    }

    return data;
  } finally {
    if (!silentLoading) emitLoadingDelta(-1);
  }
}

function buildQuery(params) {
  const usp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== '') {
      usp.set(k, String(v));
    }
  }
  const s = usp.toString();
  return s ? `?${s}` : '';
}

function resolveLang(explicitLang) {
  if (explicitLang) return explicitLang;
  return getPlayNcLang();
}

const VALID_ARMORY_REGIONS = new Set(['eu', 'nae', 'naw', 'la', 'as', 'kr', 'tw']);
const ARMORY_REGION_ALIASES = {
  europe: 'eu',
  'na-east': 'nae',
  naeast: 'nae',
  na: 'nae',
  'na-west': 'naw',
  nawest: 'naw',
  latam: 'la',
  'latin-america': 'la',
  sa: 'la',
  asia: 'as',
  korea: 'kr',
  taiwan: 'tw'
};

export function normalizeArmoryRegion(region, fallback = 'eu') {
  const raw = String(region ?? '').trim().toLowerCase();
  if (!raw) return fallback;
  if (VALID_ARMORY_REGIONS.has(raw)) return raw;
  if (ARMORY_REGION_ALIASES[raw]) return ARMORY_REGION_ALIASES[raw];
  return fallback;
}

export const api = {
  // Health, My Account Roster & Settings
  getHealth: () => request('/api/health'),
  getMe: (lang) => request(`/api/me${buildQuery({ lang: resolveLang(lang) })}`),
  getCharacterMe: (lang) => request(`/api/character/me${buildQuery({ lang: resolveLang(lang) })}`),
  getRoster: () => request('/api/me/roster'),
  switchMe: (payload) => {
    const body = typeof payload === 'string' ? { name: payload } : (payload || {});
    return request(`/api/me/switch${buildQuery({ lang: resolveLang(body.lang) })}`, { method: 'POST', body });
  },
  removeAccountCharacter: (idOrName) => request(`/api/me/roster/${encodeURIComponent(idOrName)}`, { method: 'DELETE' }),
  removeRosterChar: (id) => request(`/api/me/roster/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  bindMe: (payload) => request(`/api/me/bind${buildQuery({ lang: resolveLang(payload?.lang) })}`, { method: 'POST', body: payload }),
  refreshMe: (lang) => request(`/api/me/refresh${buildQuery({ lang: resolveLang(lang) })}`, { method: 'POST' }),
  refreshCharacter: (lang) => request(`/api/character/refresh${buildQuery({ lang: resolveLang(lang) })}`, { method: 'POST' }),

  getSettings: () => request('/api/settings'),
  saveSettings: (settings) => request('/api/settings', { method: 'PUT', body: settings }),
  resetSettings: () => request('/api/settings/reset', { method: 'POST' }),
  exportProfile: () => request('/api/settings/export'),
  importProfile: (bundle) => request('/api/settings/import', { method: 'POST', body: bundle }),

  // Armory, Deep PlayNC, Daevanion, Soul Binding Rate & Servers + Live Ping
  getServers: (region = 'eu', lang) =>
    request(`/api/armory/servers${buildQuery({ region: normalizeArmoryRegion(region), lang: resolveLang(lang) })}`),

  getLivePing: (region = 'eu') =>
    request(`/api/servers/ping${buildQuery({ region: normalizeArmoryRegion(region) })}`, { silentLoading: true }),

  getServerPairings: (region = 'eu') =>
    request(`/api/servers/pairings${buildQuery({ region: normalizeArmoryRegion(region) })}`),

  updateServerPairing: (payload) =>
    request('/api/servers/pairings', { method: 'PUT', body: payload }),

  resetServerPairings: (region = 'eu') =>
    request(`/api/servers/pairings${buildQuery({ region: normalizeArmoryRegion(region) })}`, { method: 'DELETE' }),

  searchArmory: (keywordOrOpts = '', region = 'eu', serverId = '', live = true, lang) => {
    const opts = typeof keywordOrOpts === 'object' && keywordOrOpts !== null
      ? keywordOrOpts
      : { keyword: keywordOrOpts, region, serverId, live, lang };
    return request(`/api/armory/search${buildQuery({
      keyword: opts.keyword ?? opts.name ?? '',
      region: normalizeArmoryRegion(opts.region, 'eu'),
      serverId: opts.serverId ?? '',
      server: opts.server ?? opts.serverSlug ?? '',
      live: opts.live !== undefined ? opts.live : true,
      lang: resolveLang(opts.lang)
    })}`);
  },

  getCharacter: (idOrOpts, region = 'eu', serverIdOrLive = '', liveOrServerId = true, langOrDeep, deepArg, nameArg) => {
    let opts;
    if (typeof idOrOpts === 'object' && idOrOpts !== null) {
      opts = idOrOpts;
    } else if (typeof serverIdOrLive === 'boolean') {
      // Backward-compatible legacy positional form: (id, region, live, serverId, deep, lang, name)
      opts = {
        id: idOrOpts,
        region,
        live: serverIdOrLive,
        serverId: typeof liveOrServerId === 'boolean' ? '' : (liveOrServerId ?? ''),
        deep: typeof langOrDeep === 'boolean' ? langOrDeep : true,
        lang: typeof deepArg === 'string' ? deepArg : (typeof langOrDeep === 'string' ? langOrDeep : undefined),
        name: typeof nameArg === 'string' ? nameArg : (typeof nameArg === 'object' && nameArg ? (nameArg.name ?? nameArg.fallbackName ?? '') : '')
      };
    } else if (typeof liveOrServerId === 'object' && liveOrServerId !== null) {
      // Modern form: (id, region, serverId, opts)
      opts = {
        ...liveOrServerId,
        id: idOrOpts,
        region: region ?? liveOrServerId.region ?? 'eu',
        serverId: serverIdOrLive ?? liveOrServerId.serverId ?? ''
      };
    } else {
      // Standard two-phase signature: (id, region, serverId, live, lang, deep = true, nameOrOpts)
      const extraOpts = typeof nameArg === 'object' && nameArg !== null ? nameArg : {};
      opts = {
        ...extraOpts,
        id: idOrOpts,
        region,
        serverId: serverIdOrLive ?? '',
        live: typeof liveOrServerId === 'boolean' ? liveOrServerId : true,
        lang: typeof langOrDeep === 'string' ? langOrDeep : extraOpts.lang,
        deep: typeof deepArg === 'boolean'
          ? deepArg
          : (typeof langOrDeep === 'boolean' ? langOrDeep : (extraOpts.deep ?? true)),
        name: typeof nameArg === 'string' ? nameArg : (extraOpts.name ?? extraOpts.fallbackName ?? '')
      };
    }
    const fallbackName = String(opts.name ?? opts.fallbackName ?? '').trim();
    return request(`/api/armory/character${buildQuery({
      id: opts.id ?? '',
      name: fallbackName,
      region: normalizeArmoryRegion(opts.region, 'eu'),
      serverId: opts.serverId ?? '',
      server: opts.server ?? opts.serverSlug ?? opts.serverName ?? '',
      live: opts.live !== undefined ? opts.live : true,
      deep: opts.deep !== undefined ? opts.deep : true,
      lang: resolveLang(opts.lang)
    })}`, opts.silentLoading ? { silentLoading: true } : {});
  },

  getArmoryCharacter: (idOrOpts, region = 'eu', serverId = '', opts = {}) => {
    if (typeof idOrOpts === 'object' && idOrOpts !== null) {
      return api.getCharacter(idOrOpts);
    }
    const extra = typeof opts === 'object' && opts !== null
      ? opts
      : (typeof opts === 'string' ? { name: opts } : {});
    return api.getCharacter({
      ...extra,
      id: idOrOpts,
      region: normalizeArmoryRegion(region ?? extra.region, 'eu'),
      serverId: serverId ?? extra.serverId ?? '',
      server: extra.server ?? extra.serverSlug ?? extra.serverName ?? '',
      name: extra.name ?? extra.fallbackName ?? ''
    });
  },

  getArmoryDetail: (idOrOpts, region = 'eu', serverId = '', opts = {}) => {
    const merged = typeof idOrOpts === 'object' && idOrOpts !== null
      ? idOrOpts
      : {
          ...(typeof opts === 'object' && opts !== null ? opts : { name: typeof opts === 'string' ? opts : '' }),
          id: idOrOpts,
          region,
          serverId
        };
    const normalizedRegion = normalizeArmoryRegion(merged.region, 'eu');
    const fallbackName = String(merged.name ?? merged.fallbackName ?? '').trim();
    return request(`/api/armory/detail${buildQuery({
      id: merged.id ?? merged.characterId ?? '',
      name: fallbackName,
      region: normalizedRegion,
      serverId: merged.serverId ?? '',
      server: merged.server ?? merged.serverSlug ?? merged.serverName ?? '',
      live: merged.live !== undefined ? merged.live : true,
      deep: merged.deep !== undefined ? merged.deep : true,
      lang: resolveLang(merged.lang)
    })}`, merged.silentLoading ? { silentLoading: true } : {}).catch((err) => {
      if (err?.status === 404) {
        return api.getCharacter({ ...merged, region: normalizedRegion });
      }
      throw err;
    });
  },

  getCharacterDeep: (idOrOpts, region = 'eu', serverId = '', lang, name = '') => {
    const opts = typeof idOrOpts === 'object' && idOrOpts !== null
      ? idOrOpts
      : { id: idOrOpts, region, serverId, lang, name };
    const normalizedRegion = normalizeArmoryRegion(opts.region, 'eu');
    const fallbackName = String(opts.name ?? opts.fallbackName ?? '').trim();
    return request(`/api/armory/character/deep${buildQuery({
      id: opts.id ?? '',
      name: fallbackName,
      region: normalizedRegion,
      serverId: opts.serverId ?? '',
      server: opts.server ?? opts.serverSlug ?? '',
      lang: resolveLang(opts.lang)
    })}`).catch((err) => {
      if (err?.status === 404) {
        return api.getCharacter({ ...opts, region: normalizedRegion, live: true, deep: true });
      }
      throw err;
    });
  },

  getCharacterSpecialties: (id, region = 'eu', serverId = '') =>
    request(`/api/armory/specialties${buildQuery({ id: id ?? '', region: normalizeArmoryRegion(region), serverId: serverId ?? '' })}`),

  saveCharacterSpecialties: (payload) =>
    request('/api/armory/specialties', { method: 'PUT', body: payload }),

  resetCharacterSpecialties: (id, region = 'eu', serverId = '') =>
    request(`/api/armory/specialties${buildQuery({ id: id ?? '', region: normalizeArmoryRegion(region), serverId: serverId ?? '' })}`, { method: 'DELETE' }),

  getDaevanionBoard: (idOrOpts, boardId = 11, region = 'eu', serverId = '', lang) => {
    const opts = typeof idOrOpts === 'object' && idOrOpts !== null
      ? idOrOpts
      : { id: idOrOpts, boardId, region, serverId, lang };
    return request(`/api/armory/daevanion${buildQuery({
      id: opts.id ?? '',
      region: normalizeArmoryRegion(opts.region),
      serverId: opts.serverId ?? '',
      boardId: opts.boardId ?? 11,
      lang: resolveLang(opts.lang)
    })}`);
  },

  getResonance: (idOrOpts, mode = 'pve', region = 'eu', serverId = '', lang) => {
    const opts = typeof idOrOpts === 'object' && idOrOpts !== null
      ? idOrOpts
      : { id: idOrOpts, mode, region, serverId, lang };
    return request(`/api/armory/resonance${buildQuery({
      id: opts.id ?? '',
      region: normalizeArmoryRegion(opts.region),
      serverId: opts.serverId ?? '',
      mode: opts.mode ?? 'pve',
      lang: resolveLang(opts.lang)
    })}`);
  },

  getPinned: () => request('/api/armory/pinned'),
  pinCharacter: (character) => request('/api/armory/pinned', { method: 'POST', body: character }),
  unpinCharacter: (id) => request(`/api/armory/pinned/${encodeURIComponent(id)}`, { method: 'DELETE' }),

  // Legion Roster Database (Location-Bound PlayNC Armory Discovery + In-Game S2C Harvester + Batch Import + Favorites)
  getLegion: (name, serverId = '', region = 'eu') =>
    request(`/api/armory/legion${buildQuery({ name, serverId, region: normalizeArmoryRegion(region) })}`),
  discoverLegion: ({ legionName, name, serverId = 0, region = 'eu', faction = '', deepScan = true, background = false } = {}) => {
    const cleanName = legionName || name || '';
    return request('/api/armory/legion/discover', {
      method: 'POST',
      body: {
        legionName: cleanName,
        serverId: Number(serverId) || 0,
        region: normalizeArmoryRegion(region),
        faction: faction || '',
        deepScan: deepScan !== false,
        background: Boolean(background)
      }
    });
  },
  startLegionDiscovery: (payload = {}) => api.discoverLegion(payload),
  getLegionDiscoveryStatus: (name, serverId = '', region = 'eu') =>
    request(`/api/armory/legion/discover/status${buildQuery({ name, serverId, region: normalizeArmoryRegion(region) })}`),
  stopLegionDiscovery: ({ legionName, name, serverId = 0, region = 'eu' } = {}) => {
    const cleanName = legionName || name || '';
    return request('/api/armory/legion/discover/stop', {
      method: 'POST',
      body: {
        legionName: cleanName,
        name: cleanName,
        serverId: Number(serverId) || 0,
        region: normalizeArmoryRegion(region)
      }
    });
  },
  addLegionMember: (payload) =>
    request('/api/armory/legion/member', { method: 'POST', body: payload }),
  batchImportLegion: (payload) =>
    request('/api/armory/legion/batch', { method: 'POST', body: payload }),
  refreshLegion: (name, serverId = '', region = 'eu') =>
    request(`/api/armory/legion/refresh${buildQuery({ name, serverId, region: normalizeArmoryRegion(region) })}`, {
      method: 'POST',
      body: { legionName: name, name, serverId: Number(serverId) || 0, region: normalizeArmoryRegion(region) }
    }),
  getFavoriteLegions: () => request('/api/legion/favorites'),
  toggleFavoriteLegion: (entry) => request('/api/legion/favorites/toggle', { method: 'POST', body: entry }),
  removeFavoriteLegion: (key) => request(`/api/legion/favorites/${encodeURIComponent(key)}`, { method: 'DELETE' }),

  // Pre-Builder & Meta Guides
  getPreBuilderMeta: (classNameOrOpts = 'Gladiator', mode = 'pve', level = 45, lang) => {
    const opts = typeof classNameOrOpts === 'object' && classNameOrOpts !== null
      ? classNameOrOpts
      : { className: classNameOrOpts, mode, level, lang };
    return request(`/api/prebuilder/meta${buildQuery({
      className: opts.className ?? 'Gladiator',
      mode: opts.mode ?? 'pve',
      level: opts.level ?? 45,
      lang: resolveLang(opts.lang)
    })}`);
  },
  getPreBuilderDrafts: () => request('/api/prebuilder/drafts'),
  savePreBuilderDraft: (draft) => request('/api/prebuilder/drafts', { method: 'POST', body: draft }),
  deletePreBuilderDraft: (id) => request(`/api/prebuilder/drafts/${encodeURIComponent(id)}`, { method: 'DELETE' }),

  // Combat, Simulator, Npcap, Protocol & Community Meta
  getDevices: () => request('/api/combat/devices'),
  getCombatState: () => request('/api/combat/state'),
  getCombatTelemetry: () => request('/api/combat/telemetry'),
  startSim: (encounter) => {
    const body = typeof encounter === 'object' && encounter !== null
      ? encounter
      : (encounter ? { encounter } : {});
    return request('/api/combat/simulator/start', { method: 'POST', body });
  },
  stopSim: () => request('/api/combat/simulator/stop', { method: 'POST' }),
  startCapture: (deviceNameOrOpts, filter) => {
    const body = typeof deviceNameOrOpts === 'object' && deviceNameOrOpts !== null
      ? deviceNameOrOpts
      : { deviceName: deviceNameOrOpts, ...(filter ? { filter } : {}) };
    return request('/api/combat/capture/start', { method: 'POST', body });
  },
  stopCapture: () => request('/api/combat/capture/stop', { method: 'POST' }),
  resetCombat: () => request('/api/combat/reset', { method: 'POST' }),
  getCombatHistory: () => request('/api/combat/history'),
  deleteCombatHistory: (id) => request(`/api/combat/history/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  getProtocol: () => request('/api/combat/protocol'),
  saveProtocol: (protocol) => request('/api/combat/protocol', { method: 'PUT', body: protocol }),
  getCommunityMeta: (boss = 'all') => request(`/api/community/meta${buildQuery({ boss })}`),
  importCommunityLogs: (logs) => request('/api/community/logs/import', { method: 'POST', body: logs }),

  // kisk.app Live Meta & Observed Skill Specialties (v7.13)
  getKiskMeta: (region = 'eu', server = '') => request('/api/kisk/meta' + buildQuery({ region, server })),
  getKiskBattles: (region = 'eu', server = '', days = 7) => request('/api/kisk/battles' + buildQuery({ region, server, days })),
  getKiskCharacter: (region = 'eu', server = '', name = '') => request('/api/kisk/character' + buildQuery({ region, server, name })),
  getObservedSpecialties: (name = '', className = '', region = '', server = '') => request('/api/specialties/observed' + buildQuery({ name, className, region, server })),
  getSpecialtyMeta: (className = '') => request('/api/specialties/meta' + buildQuery({ className })),

  // PvP (Abyss Sessions, Loot Tracking & Arena of Solitude)
  getPvpState: () => request('/api/pvp/state'),
  startAbyssSession: (payload = {}) => {
    const body = typeof payload === 'string' ? { zone: payload } : (payload || {});
    return request('/api/pvp/abyss/start', { method: 'POST', body });
  },
  stopAbyssSession: () => request('/api/pvp/abyss/stop', { method: 'POST' }),
  recordAbyssEvent: (evt) => request('/api/pvp/abyss/event', { method: 'POST', body: evt }),
  getAbyssLoot: () => request('/api/pvp/abyss-loot'),
  addAbyssLoot: (payload) => request('/api/pvp/abyss-loot', { method: 'POST', body: payload }),
  deleteAbyssLoot: (id) => request(`/api/pvp/abyss-loot/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  addArenaMatch: (match) => request('/api/pvp/arena', { method: 'POST', body: match }),
  deleteArenaMatch: (id) => request(`/api/pvp/arena/${encodeURIComponent(id)}`, { method: 'DELETE' }),

  // Timers (Bound to Active Character Region & Server + On-Demand Live Sync + Overlay Spawn Popups)
  getTimers: (lang, region, serverId) =>
    request(`/api/timers${buildQuery({ lang: resolveLang(lang), region, serverId })}`),
  syncLiveTimers: (region) =>
    request(`/api/timers/sync-live${buildQuery({ region })}`, {
      method: 'POST',
      body: region ? { region } : {}
    }),
  testTimerPopup: (payload) =>
    request('/api/timers/test-popup', { method: 'POST', body: payload || {} }),
  createTimer: (timer) => request('/api/timers', { method: 'POST', body: timer }),
  updateTimer: (idOrTimer, maybeTimer) => {
    const isObj = typeof idOrTimer === 'object' && idOrTimer !== null;
    const id = isObj ? idOrTimer.id : idOrTimer;
    const body = isObj ? idOrTimer : maybeTimer;
    return request(`/api/timers/${encodeURIComponent(id)}`, { method: 'PUT', body });
  },
  deleteTimer: (id) => request(`/api/timers/${encodeURIComponent(id)}`, { method: 'DELETE' }),

  // Checklists
  getChecklists: (lang) => request(`/api/checklists${buildQuery({ lang: resolveLang(lang) })}`),
  addCharacter: (character) => request('/api/checklists/characters', { method: 'POST', body: character }),
  deleteCharacter: (charId) => request(`/api/checklists/characters/${encodeURIComponent(charId)}`, { method: 'DELETE' }),
  addTask: (task) => request('/api/checklists/tasks', { method: 'POST', body: task }),
  updateTask: (idOrTask, maybeTask) => {
    const isObj = typeof idOrTask === 'object' && idOrTask !== null;
    const id = isObj ? idOrTask.id : idOrTask;
    const body = isObj ? idOrTask : maybeTask;
    return request(`/api/checklists/tasks/${encodeURIComponent(id)}`, { method: 'PUT', body });
  },
  deleteTask: (taskId) => request(`/api/checklists/tasks/${encodeURIComponent(taskId)}`, { method: 'DELETE' }),
  toggleChecklist: (charIdOrReq, taskId, setCount) => {
    const body = typeof charIdOrReq === 'object' && charIdOrReq !== null
      ? charIdOrReq
      : { characterId: charIdOrReq, taskId, ...(setCount !== undefined ? { setCount } : {}) };
    return request('/api/checklists/toggle', { method: 'POST', body });
  },
  resetChecklists: (cadence = 'daily') =>
    request(`/api/checklists/reset${buildQuery({ cadence })}`, { method: 'POST', body: { cadence } }),

  // Shop, Odyle Energy & Daily/Weekly Limit Tracker + Shop Rotation Showcase (v7.17)
  getShopTracker: (characterIdOrOpts = '', lang) => {
    const opts = typeof characterIdOrOpts === 'object' && characterIdOrOpts !== null
      ? characterIdOrOpts
      : { characterId: characterIdOrOpts, lang };
    return request(`/api/shop-tracker${buildQuery({
      characterId: opts.characterId ?? '',
      lang: resolveLang(opts.lang)
    })}`);
  },
  updateShopTracker: (payload) =>
    request('/api/shop-tracker/update', { method: 'POST', body: payload }),
  completeShopTrackerCategory: (payload) =>
    request('/api/shop-tracker/category-complete', { method: 'POST', body: payload }),
  resetShopTracker: (payload = {}) =>
    request('/api/shop-tracker/reset', { method: 'POST', body: payload }),
  saveCustomShopItem: (payload) =>
    request('/api/shop-tracker/custom', { method: 'POST', body: payload }),

  getShopRotation: (params = {}) => {
    const opts = typeof params === 'string' ? { category: params } : (params || {});
    return request(`/api/shop-rotation${buildQuery({
      category: opts.category ?? '',
      lang: resolveLang(opts.lang)
    })}`);
  },
  toggleShopRotationItem: (payload = {}) =>
    request('/api/shop-rotation/toggle', { method: 'POST', body: payload }),

  // Aion2Index Rankings, Instance DPS Leaderboards, Character Progression History & Genus Insight (v7.20)
  getRankings: (params = {}) => {
    const opts = typeof params === 'object' && params !== null ? params : {};
    return request(`/api/rankings${buildQuery({
      region: opts.region ?? '',
      server: opts.server ?? '',
      class: opts.class ?? opts.classKey ?? '',
      faction: opts.faction ?? '',
      mode: opts.mode ?? 'cp',
      page: opts.page ?? 1,
      limit: opts.limit ?? 50
    })}`);
  },
  getInstanceDpsCatalog: (region = 'eu') =>
    request(`/api/rankings/dps/catalog${buildQuery({ region: normalizeArmoryRegion(region) })}`),
  getInstanceDpsRankings: (params = {}) => {
    const opts = typeof params === 'object' && params !== null ? { ...params } : {};
    if (opts.region) opts.region = normalizeArmoryRegion(opts.region);
    if (opts.classKey && !opts.class) {
      opts.class = opts.classKey;
      delete opts.classKey;
    }
    return request(`/api/rankings/dps${buildQuery(opts)}`);
  },
  getArmoryHistory: (params = {}) => {
    const opts = typeof params === 'object' && params !== null ? params : {};
    return request(`/api/armory/history${buildQuery({
      region: opts.region ?? 'eu',
      server: opts.server ?? opts.serverSlug ?? '',
      name: opts.name ?? '',
      days: opts.days ?? 30
    })}`);
  },
  getArmoryGenus: (params = {}) => {
    const opts = typeof params === 'object' && params !== null ? params : {};
    return request(`/api/armory/genus${buildQuery({
      region: opts.region ?? 'eu',
      server: opts.server ?? opts.serverSlug ?? '',
      name: opts.name ?? ''
    })}`);
  },

  // Neural Voice TTS
  getVoiceUrl: (text, lang, voice = '') =>
    `${API_BASE}/api/voice/speak${buildQuery({
      text: text || '',
      lang: lang || getShortLang(),
      voice
    })}`,
  getVoiceVoices: () => request('/api/voice/voices'),

  // Builds (Legacy / Quick Builds)
  getBuilds: () => request('/api/builds'),
  createBuild: (build) => request('/api/builds', { method: 'POST', body: build }),
  updateBuild: (idOrBuild, maybeBuild) => {
    const isObj = typeof idOrBuild === 'object' && idOrBuild !== null;
    const id = isObj ? idOrBuild.id : idOrBuild;
    const body = isObj ? idOrBuild : maybeBuild;
    return request(`/api/builds/${encodeURIComponent(id)}`, { method: 'PUT', body });
  },
  deleteBuild: (id) => request(`/api/builds/${encodeURIComponent(id)}`, { method: 'DELETE' }),

  // Local Game Data / Client Importer & Aion 2 Wiki / Database (v7.17)
  getGameData: (qOrOpts = '', category = 'all') => {
    const opts = typeof qOrOpts === 'object' && qOrOpts !== null
      ? qOrOpts
      : { q: qOrOpts, category };
    return request(`/api/gamedata${buildQuery({ q: opts.q ?? '', category: opts.category ?? 'all' })}`);
  },
  getGameDataStats: () => request('/api/gamedata/stats'),
  importGameData: (payload) => request('/api/gamedata/import', { method: 'POST', body: payload }),

  getDatabaseCategories: (lang) =>
    request(`/api/database/categories${buildQuery({ lang: resolveLang(lang) })}`),

  browseDatabase: (params = {}) => {
    const opts = typeof params === 'string' ? { category: params } : (params || {});
    return request(`/api/database/browse${buildQuery({
      category: opts.category ?? '',
      subCategory: opts.subCategory ?? '',
      q: opts.q ?? opts.query ?? '',
      grade: opts.grade ?? '',
      lang: resolveLang(opts.lang),
      page: opts.page ?? 1,
      pageSize: opts.pageSize ?? 40
    })}`);
  },

  // System / Admin Elevation, Windows Autostart, In-App Changelog & GitHub Auto-Updater
  getChangelog: (lang) =>
    request(`/api/changelog${buildQuery({ lang: lang || getShortLang() })}`),
  elevateAdmin: () => request('/api/system/elevate', { method: 'POST' }),
  getAutostart: () => request('/api/system/autostart', { silentLoading: true }),
  setAutostart: (enabled) => request('/api/system/autostart', { method: 'POST', body: { enabled: Boolean(enabled) } }),
  getUpdateStatus: () => request('/api/update/status'),
  checkUpdate: (autoDownload = false) =>
    request(`/api/update/check${buildQuery({ autoDownload: autoDownload ? 'true' : '' })}`, { method: 'POST' }),
  downloadUpdate: () => request('/api/update/download', { method: 'POST' }),
  installUpdate: () => request('/api/update/install', { method: 'POST' }),

  // Native Overlay Controls, 4-Category Widgets, Layouts & Share Codes
  saveOverlaySettings: (overlay) =>
    request('/api/overlay/settings', { method: 'PUT', body: overlay }),
  sendOverlayCommand: (command, extra = {}) =>
    request('/api/overlay/command', { method: 'POST', body: { command, ...extra } }),
  toggleOverlayEdit: () =>
    request('/api/overlay/command', { method: 'POST', body: { command: 'toggle-edit' } }),
  launchOverlay: () => request('/api/overlay/launch', { method: 'POST' }),
  toggleOverlayLock: () => request('/api/overlay/toggle-lock', { method: 'POST' }),
  setOverlayLock: (clickThrough) =>
    request('/api/overlay/set-lock', { method: 'POST', body: { clickThrough: Boolean(clickThrough) } }),
  toggleOverlayVisibility: () => request('/api/overlay/toggle-visibility', { method: 'POST' }),
  resetOverlayPosition: () => request('/api/overlay/reset-position', { method: 'POST' }),
  getOverlayWidgets: () => request('/api/overlay/widgets'),
  saveOverlayWidgets: (payload) => request('/api/overlay/widgets', { method: 'PUT', body: payload }),
  resetOverlayWidgets: () => request('/api/overlay/widgets/reset', { method: 'POST' }),
  updateOverlayWidget: (id, patch) =>
    request(`/api/overlay/widgets/${encodeURIComponent(id)}`, { method: 'PUT', body: patch }),

  getOverlayLayouts: () => request('/api/overlay/layouts'),
  createOverlayLayout: (layout) => request('/api/overlay/layouts', { method: 'POST', body: layout }),
  updateOverlayLayout: (idOrLayout, maybeLayout) => {
    const isObj = typeof idOrLayout === 'object' && idOrLayout !== null;
    const id = isObj ? idOrLayout.id : idOrLayout;
    const body = isObj ? idOrLayout : maybeLayout;
    return request(`/api/overlay/layouts/${encodeURIComponent(id)}`, { method: 'PUT', body });
  },
  deleteOverlayLayout: (id) => request(`/api/overlay/layouts/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  activateOverlayLayout: (id) => request(`/api/overlay/layouts/${encodeURIComponent(id)}/activate`, { method: 'POST' }),
  importOverlayShareCode: (codeOrObj) => {
    const body = typeof codeOrObj === 'string' ? { code: codeOrObj } : (codeOrObj || {});
    return request('/api/overlay/layouts/import-code', { method: 'POST', body });
  },

  // Live SSE Combat, Settings, My-Character, PvP, Abyss-Loot & Boss-Kill Stream
  subscribeCombat: (onSnapshot, onStatus, onSettings, onMyCharacter, extraHandlers = {}) => {
    let es = null;
    let closed = false;
    let retryTimer = null;

    const connect = () => {
      if (closed) return;
      try {
        es = new EventSource(`${API_BASE}/api/combat/stream`);
        onStatus?.('connecting');

        es.onopen = () => {
          onStatus?.('connected');
        };

        const parseAndCall = (fn) => (evt) => {
          if (typeof fn !== 'function') return;
          try {
            const payload = JSON.parse(evt.data);
            fn(payload);
          } catch {
            // ignore malformed frame
          }
        };

        const handleData = parseAndCall(onSnapshot);
        es.addEventListener('snapshot', handleData);
        es.addEventListener('settings', parseAndCall(onSettings));
        es.addEventListener('my-character', parseAndCall(onMyCharacter));
        es.addEventListener('pvp', parseAndCall(extraHandlers.onPvp));
        es.addEventListener('abyss-loot', parseAndCall(extraHandlers.onAbyssLoot));
        es.addEventListener('boss-killed', parseAndCall(extraHandlers.onBossKilled));
        es.addEventListener('timer-popup', parseAndCall(extraHandlers.onTimerPopup));
        es.addEventListener('checklists', parseAndCall(extraHandlers.onChecklists));
        es.addEventListener('shop-tracker', parseAndCall(extraHandlers.onShopTracker));
        es.addEventListener('update-status', parseAndCall(extraHandlers.onUpdateStatus));
        es.onmessage = handleData;

        es.onerror = () => {
          onStatus?.('reconnecting');
          if (es && es.readyState === EventSource.CLOSED && !closed) {
            retryTimer = setTimeout(connect, 2500);
          }
        };
      } catch {
        onStatus?.('reconnecting');
        retryTimer = setTimeout(connect, 3000);
      }
    };

    connect();

    return {
      close() {
        closed = true;
        if (retryTimer) clearTimeout(retryTimer);
        if (es) es.close();
        onStatus?.('disconnected');
      }
    };
  }
};
