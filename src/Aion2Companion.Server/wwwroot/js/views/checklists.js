// AetherLog v7.18 — Multi-Character Account Checklist Matrix
// Side-by-side account character columns with sticky left label column, verified HTTP-200 PlayNC CDN icons,
// Σ account currency totals (Kina, Bound Kina, Abyss Points), live ticking Odyle Energy (+15/3h synced
// directly with Dashboard & checklists.json, blue bonus overflow +350, crimson overcap warning), Entries,
// Keys, Abyss Corridors (lockstep synced with checklists.json), Completed filter (Show | Hide | Group),
// Add Character & Settings modals, collapsible Custom & Endgame Tasks drawer, live Npcap SSE updates, 100% DE/EN.

const CDN_BASE = 'https://assets.playnccdn.com/static-aion2-gamedata/resources/';
const MATRIX_STORAGE_KEY = 'aetherlog.checklistMatrix.v1';

const AION2_CLASSES = [
  'Gladiator', 'Templar', 'Assassin', 'Ranger',
  'Sorcerer', 'Spiritmaster', 'Cleric', 'Chanter', 'Brawler'
];

const AION2_ZONES = [
  'Reshanta (Lower)',
  'Reshanta (Middle)',
  'Reshanta (Upper)',
  'Pandaemonium',
  'Sanctum',
  'Altgard',
  'Morheim',
  'Beluslan',
  'Verteron',
  'Eltnen',
  'Heiron',
  'Abyssal Forge: Ludra',
  'Submerged Life Temple',
  'Krao Cave',
  'Deus Research Base'
];

const CATEGORIES = [
  { id: 'Dungeons & Raids', icon: '🏰', color: '#818cf8', de: 'Dungeons & Raids', en: 'Dungeons & Raids' },
  { id: 'Abyss & PvP', icon: '🔥', color: '#f43f5e', de: 'Abyss & PvP', en: 'Abyss & PvP' },
  { id: 'Events & Bosses', icon: '⚡', color: '#f59e0b', de: 'Events & Bosse', en: 'Events & Bosses' },
  { id: 'Daeva Pass', icon: '✨', color: '#38bdf8', de: 'Daeva Pass', en: 'Daeva Pass' },
  { id: 'Crafting & Economy', icon: '⚒', color: '#2dd4bf', de: 'Handwerk & Wirtschaft', en: 'Crafting & Economy' }
];

const DEMO_NAMES = new Set([
  'vaeloria', 'kaelen', 'lyra', 'tharos', 'seraphina', 'drakon', 'kratos', 'vex', 'aurelia'
]);

const ODYLE_REGEN_AMOUNT = 15;
const ODYLE_REGEN_INTERVAL_MS = 3 * 3600 * 1000; // 3h

// Verified HTTP 200 original Aion 2 PlayNC CDN resource icons (1:1 synced with official Aion 2 item IDs & TimerChecklistService.cs) + crisp SVG fallbacks
const ROW_ICONS = {
  kina: {
    cdn: `${CDN_BASE}Icon_Currency_Box_AchievementGroup_step_1.png`,
    tint: '#f59e0b',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><circle cx="12" cy="12" r="9" fill="#f59e0b" fill-opacity="0.22" stroke="#fbbf24" stroke-width="1.8"/><text x="12" y="16" text-anchor="middle" fill="#fde68a" font-size="11" font-weight="800">K</text></svg>'
  },
  boundKina: {
    cdn: `${CDN_BASE}Icon_Currency_Box_AchievementGroup_step_2.png`,
    tint: '#d97706',
    bound: true,
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><circle cx="12" cy="12" r="9" fill="#d97706" fill-opacity="0.24" stroke="#f59e0b" stroke-width="1.8"/><text x="12" y="16" text-anchor="middle" fill="#fcd34d" font-size="10.5" font-weight="800">K</text></svg>'
  },
  abyssPoints: {
    cdn: `${CDN_BASE}Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_001.png`,
    tint: '#f43f5e',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><polygon points="12,2 21,12 12,22 3,12" fill="#f43f5e" fill-opacity="0.24" stroke="#fb7185" stroke-width="1.8"/><text x="12" y="15.5" text-anchor="middle" fill="#fecdd3" font-size="8.5" font-weight="800">AP</text></svg>'
  },
  location: {
    cdn: `${CDN_BASE}Icon_Arcana_Card_Compass_u_PveSet1.png`,
    tint: '#38bdf8',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><path d="M12 2a7 7 0 0 0-7 7c0 5.25 7 13 7 13s7-7.75 7-13a7 7 0 0 0-7-7zm0 9.5A2.5 2.5 0 1 1 12 6.5a2.5 2.5 0 0 1 0 5z" fill="#38bdf8" fill-opacity="0.85"/></svg>'
  },
  odyle: {
    cdn: `${CDN_BASE}Icon_Item_Odenergy_A_001.png`,
    tint: '#22d3ee',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><polygon points="12,2 19,9 15,22 9,22 5,9" fill="#22d3ee" fill-opacity="0.26" stroke="#67e8f9" stroke-width="1.7"/></svg>'
  },
  nightmare: {
    cdn: `${CDN_BASE}Icon_Ticket_Entrance_BossChallenge_001.png`,
    tint: '#a855f7',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><circle cx="12" cy="12" r="8.5" fill="#a855f7" fill-opacity="0.24" stroke="#c084fc" stroke-width="1.8"/><path d="M9 10.5c1-1.5 5-1.5 6 0M9.5 15c1.5 1.2 3.5 1.2 5 0" stroke="#e9d5ff" stroke-width="1.5" fill="none" stroke-linecap="round"/></svg>'
  },
  fissure: {
    cdn: `${CDN_BASE}Icon_Ticket_Entrance_DailyDungeon_001.png`,
    tint: '#6366f1',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><path d="M13 2L5 14h6l-1 8 9-12h-6l0-8z" fill="#818cf8" fill-opacity="0.3" stroke="#a5b4fc" stroke-width="1.6" stroke-linejoin="round"/></svg>'
  },
  ascension: {
    cdn: `${CDN_BASE}Icon_Ticket_Entrance_Awaken_001.png`,
    tint: '#38bdf8',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><path d="M12 3l8 16H4L12 3z" fill="#38bdf8" fill-opacity="0.22" stroke="#7dd3fc" stroke-width="1.7" stroke-linejoin="round"/></svg>'
  },
  shugoKey: {
    cdn: `${CDN_BASE}Icon_Currency_Treasure_Key_Legend_004.png`,
    tint: '#fbbf24',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><circle cx="8" cy="14" r="4" fill="#fbbf24" fill-opacity="0.25" stroke="#fcd34d" stroke-width="1.7"/><path d="M11.5 11.5L20 3m-2 2l2.5 2.5M15.5 7.5L18 10" stroke="#fcd34d" stroke-width="1.7" stroke-linecap="round"/></svg>'
  },
  dimKey: {
    cdn: `${CDN_BASE}Icon_Currency_Treasure_Key_Legend_002.png`,
    tint: '#ec4899',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><circle cx="8" cy="14" r="4" fill="#ec4899" fill-opacity="0.25" stroke="#f472b6" stroke-width="1.7"/><path d="M11.5 11.5L20 3m-2 2l2.5 2.5M15.5 7.5L18 10" stroke="#f472b6" stroke-width="1.7" stroke-linecap="round"/></svg>'
  },
  corridorRoot: {
    cdn: `${CDN_BASE}Icon_Item_Currency_AbyssTicket_A_c_002.png`,
    tint: '#ef4444',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><ellipse cx="12" cy="12" rx="6" ry="9" fill="#ef4444" fill-opacity="0.22" stroke="#f87171" stroke-width="1.7"/></svg>'
  },
  corridorSulfur: {
    cdn: `${CDN_BASE}Icon_Item_Currency_AbyssTicket_A_c_003.png`,
    tint: '#f97316',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><ellipse cx="12" cy="12" rx="6" ry="9" fill="#f97316" fill-opacity="0.22" stroke="#fb923c" stroke-width="1.7"/></svg>'
  },
  corridorSiel: {
    cdn: `${CDN_BASE}Icon_Item_Currency_AbyssTicekt_A_c_001.png`,
    tint: '#38bdf8',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><ellipse cx="12" cy="12" rx="6" ry="9" fill="#38bdf8" fill-opacity="0.22" stroke="#7dd3fc" stroke-width="1.7"/></svg>'
  },
  corridorHeart: {
    cdn: `${CDN_BASE}Icon_Item_Currency_AbyssTicket_A_c_004.png`,
    tint: '#c084fc',
    svg: '<svg viewBox="0 0 24 24" width="18" height="18"><ellipse cx="12" cy="12" rx="6" ry="9" fill="#c084fc" fill-opacity="0.22" stroke="#d8b4fe" stroke-width="1.7"/></svg>'
  }
};

// Matrix group & row definitions
const MATRIX_GROUPS = [
  {
    id: 'character',
    de: 'CHARAKTER',
    en: 'CHARACTER',
    accent: '#fbbf24',
    rows: [
      { id: 'kina', kind: 'currency', field: 'kina', icon: 'kina', showSum: true, de: 'Kinah', en: 'Kina', subDe: 'Handelbar', subEn: 'Tradable' },
      { id: 'boundKina', kind: 'currency', field: 'boundKina', icon: 'boundKina', showSum: true, de: 'Kinah (Gebunden)', en: 'Kina (Bound)', subDe: 'Charaktergebunden', subEn: 'Character-bound' },
      { id: 'abyssPoints', kind: 'currency', field: 'abyssPoints', icon: 'abyssPoints', showSum: true, de: 'Abysspunkte', en: 'Abyss Points', subDe: 'AP-Stand', subEn: 'AP balance' },
      { id: 'location', kind: 'location', field: 'location', icon: 'location', showSum: false, de: 'Standort', en: 'Location', subDe: 'Aktuelle Zone', subEn: 'Current zone' }
    ]
  },
  {
    id: 'energy',
    de: 'ENERGIE',
    en: 'ENERGY',
    accent: '#22d3ee',
    rows: [
      { id: 'odyle', kind: 'odyle', icon: 'odyle', de: 'Odyle-Energie', en: 'Odyle Energy', subDe: '+15 alle 3 Std.', subEn: '+15 every 3h' }
    ]
  },
  {
    id: 'entries',
    de: 'EINTRITTE',
    en: 'ENTRIES',
    accent: '#818cf8',
    rows: [
      {
        id: 'nightmare',
        kind: 'counter',
        cadence: 'daily',
        accrual: 2,
        defaultMax: 14,
        overcapDanger: true,
        icon: 'nightmare',
        de: 'Albtraum-Versuche',
        en: 'Nightmare Attempt Count',
        subDe: '+2 täglich',
        subEn: '+2 daily',
        taskIds: ['tsk-daily-nightmare', 'tsk-entry-nightmare', 'tsk-matrix-nightmare'],
        titleMatch: /nightmare\s*(attempt|entry|count|solo)|albtraum/i
      },
      {
        id: 'fissure',
        kind: 'counter',
        cadence: 'weekly',
        accrual: 14,
        defaultMax: 14,
        overcapDanger: true,
        icon: 'fissure',
        de: 'Unbekannter Riss Eintritte',
        en: 'Unknown Fissure Entry Count',
        subDe: '+14 wöchentlich',
        subEn: '+14 weekly',
        taskIds: ['tsk-weekly-unknown-fissure', 'tsk-entry-fissure', 'tsk-weekly-fissure', 'tsk-matrix-fissure'],
        titleMatch: /unknown\s*fissure|unbekannter\s*riss/i
      },
      {
        id: 'ascension',
        kind: 'counter',
        cadence: 'weekly',
        accrual: 3,
        defaultMax: 3,
        overcapDanger: true,
        icon: 'ascension',
        de: 'Aszensusritus Eintritte',
        en: 'Ascension Trial Entry Count',
        subDe: '+3 wöchentlich',
        subEn: '+3 weekly',
        taskIds: ['tsk-weekly-ascension', 'tsk-entry-ascension', 'tsk-matrix-ascension'],
        titleMatch: /ascension\s*trial|aszensusritus|aufstiegspr[üu]fung/i
      }
    ]
  },
  {
    id: 'keys',
    de: 'SCHLÜSSEL',
    en: 'KEYS',
    accent: '#f59e0b',
    rows: [
      {
        id: 'shugoKey',
        kind: 'counter',
        cadence: 'daily',
        accrual: 2,
        defaultMax: 21,
        overcapDanger: true,
        icon: 'shugoKey',
        de: 'Shugo-Festival Schlüssel',
        en: 'Shugo Festival Reward Key',
        subDe: '+2 täglich',
        subEn: '+2 daily',
        taskIds: ['tsk-daily-shugo', 'tsk-key-shugo', 'tsk-matrix-shugo-key'],
        titleMatch: /shugo.*reward\s*key|shugo.*schl[üu]ssel/i
      },
      {
        id: 'dimKey',
        kind: 'counter',
        cadence: 'daily',
        accrual: 1,
        defaultMax: 7,
        overcapDanger: true,
        icon: 'dimKey',
        de: 'Dimensionale Invasion Schlüssel',
        en: 'Dimensional Invasion Reward Key',
        subDe: '+1 täglich',
        subEn: '+1 daily',
        taskIds: ['tsk-daily-dim-key', 'tsk-key-dimensional', 'tsk-matrix-dim-key'],
        titleMatch: /dimensional\s*invasion.*key|dimensions?-?invasion.*schl[üu]ssel|dimensionale\s*invasion.*schl[üu]ssel/i
      }
    ]
  },
  {
    id: 'corridors',
    de: 'ABYSS-KORRIDORE',
    en: 'ABYSS CORRIDORS',
    accent: '#f43f5e',
    rows: [
      {
        id: 'corridorRoot',
        kind: 'corridor',
        cadence: 'weekly',
        defaultMax: 1,
        icon: 'corridorRoot',
        de: 'Wurzel von Reshanta',
        en: "Reshanta's Root",
        subDe: 'Wöchentlicher Korridor',
        subEn: 'Weekly corridor',
        taskIds: ['tsk-weekly-corridor-root', 'tsk-corridor-reshanta-root', 'tsk-abyss-reshanta-root', 'tsk-corridor-root'],
        titleMatch: /reshanta'?s\s*root|wurzel\s*von\s*reshanta|reshantas\s*wurzel/i
      },
      {
        id: 'corridorSulfur',
        kind: 'corridor',
        cadence: 'weekly',
        defaultMax: 1,
        icon: 'corridorSulfur',
        de: 'Schwefelbaum-Insel',
        en: 'Sulfur Tree Island',
        subDe: 'Wöchentlicher Korridor',
        subEn: 'Weekly corridor',
        taskIds: ['tsk-weekly-corridor-sulfur', 'tsk-corridor-sulfur-tree', 'tsk-abyss-sulfur-tree', 'tsk-corridor-sulfur'],
        titleMatch: /sulfur\s*tree|schwefelbaum/i
      },
      {
        id: 'corridorSiel',
        kind: 'corridor',
        cadence: 'weekly',
        defaultMax: 1,
        icon: 'corridorSiel',
        de: 'Archipel von Siels Schwingen',
        en: "Archipelago of Siel's Wings",
        subDe: 'Wöchentlicher Korridor',
        subEn: 'Weekly corridor',
        taskIds: ['tsk-weekly-corridor-siel', 'tsk-corridor-siel-wings', 'tsk-abyss-siel-wings', 'tsk-corridor-siel'],
        titleMatch: /siel'?s\s*wings|siels\s*(schwingen|fl[üu]gel)/i
      },
      {
        id: 'corridorHeart',
        kind: 'corridor',
        cadence: 'weekly',
        defaultMax: 1,
        icon: 'corridorHeart',
        de: 'Korrodiertes Herz',
        en: 'Corroded Heart',
        subDe: 'Wöchentlicher Korridor',
        subEn: 'Weekly corridor',
        taskIds: ['tsk-weekly-corridor-heart', 'tsk-corridor-corroded-heart', 'tsk-abyss-corroded-heart', 'tsk-corridor-heart'],
        titleMatch: /corroded\s*heart|korr(od|ump)iertes\s*herz/i
      }
    ]
  }
];

const ui = {
  completedMode: 'show', // show | hide | group
  completedGroupOpen: true,
  customDrawerOpen: false,
  cadenceFilter: 'all', // all | daily | weekly
  categoryFilter: 'all',
  customCharId: null,
  showAddTaskForm: false,
  modal: null, // null | { type: 'edit', ... } | { type: 'addChar' } | { type: 'settings' }
  rosterHydratedOnce: false
};

// ==================== LOCAL PERSISTENCE & AUTO-RESET ====================

function defaultMatrixStore() {
  return {
    version: 1,
    settings: {
      odyleCap: 840, // 840 Quai/Membership | 560 Free
      completedMode: 'show',
      visibleGroups: {
        character: true,
        energy: true,
        entries: true,
        keys: true,
        corridors: true
      },
      hiddenChars: {},
      customDrawerOpen: false
    },
    lastDailyBucket: '',
    lastWeeklyBucket: '',
    chars: {} // key (charKey) -> { kina, boundKina, abyssPoints, location, odyleBase, odyleBonus, odyleUpdatedMs, counters: { [rowId]: number }, maxOverrides: { [rowId]: number } }
  };
}

let _matrixStoreCache = null;

function getUtcDailyBucket(nowMs = Date.now()) {
  // Shifts 07:00 UTC to 00:00 UTC so each Aion 2 day has a clean YYYY-MM-DD key
  const shifted = new Date(nowMs - 7 * 3600 * 1000);
  return `${shifted.getUTCFullYear()}-${String(shifted.getUTCMonth() + 1).padStart(2, '0')}-${String(shifted.getUTCDate()).padStart(2, '0')}`;
}

function getUtcWeeklyBucket(nowMs = Date.now()) {
  // Wednesday 07:00 UTC weekly anchor
  const shifted = new Date(nowMs - 7 * 3600 * 1000);
  const dow = shifted.getUTCDay(); // 0=Sun..3=Wed..6=Sat
  const daysSinceWed = (dow - 3 + 7) % 7;
  const anchor = new Date(Date.UTC(shifted.getUTCFullYear(), shifted.getUTCMonth(), shifted.getUTCDate() - daysSinceWed));
  return `${anchor.getUTCFullYear()}-${String(anchor.getUTCMonth() + 1).padStart(2, '0')}-${String(anchor.getUTCDate()).padStart(2, '0')}`;
}

function loadMatrixStore() {
  if (_matrixStoreCache) {
    applyAutomaticRollovers(_matrixStoreCache);
    return _matrixStoreCache;
  }
  const base = defaultMatrixStore();
  try {
    const raw = localStorage.getItem(MATRIX_STORAGE_KEY);
    if (raw) {
      const parsed = JSON.parse(raw);
      if (parsed && typeof parsed === 'object') {
        base.lastDailyBucket = String(parsed.lastDailyBucket || '');
        base.lastWeeklyBucket = String(parsed.lastWeeklyBucket || '');
        if (parsed.settings && typeof parsed.settings === 'object') {
          base.settings = {
            ...base.settings,
            ...parsed.settings,
            visibleGroups: {
              ...base.settings.visibleGroups,
              ...(parsed.settings.visibleGroups || {})
            },
            hiddenChars: { ...(parsed.settings.hiddenChars || {}) }
          };
        }
        if (parsed.chars && typeof parsed.chars === 'object') {
          base.chars = parsed.chars;
        }
      }
    }
  } catch {
    // ignore corrupted localStorage
  }

  ui.completedMode = base.settings.completedMode || 'show';
  ui.customDrawerOpen = Boolean(base.settings.customDrawerOpen);
  _matrixStoreCache = base;
  applyAutomaticRollovers(_matrixStoreCache);
  return _matrixStoreCache;
}

function saveMatrixStore(store) {
  _matrixStoreCache = store;
  try {
    localStorage.setItem(MATRIX_STORAGE_KEY, JSON.stringify(store));
  } catch {
    // ignore storage quota errors
  }
}

function applyAutomaticRollovers(store) {
  const nowMs = Date.now();
  const curDaily = getUtcDailyBucket(nowMs);
  const curWeekly = getUtcWeeklyBucket(nowMs);
  let dirty = false;

  if (!store.lastDailyBucket) {
    store.lastDailyBucket = curDaily;
    dirty = true;
  } else if (store.lastDailyBucket !== curDaily) {
    const daysElapsed = Math.max(1, Math.min(14, Math.round((Date.parse(curDaily) - Date.parse(store.lastDailyBucket)) / 86400_000) || 1));
    for (const c of Object.values(store.chars || {})) {
      if (!c || !c.counters) continue;
      for (const grp of MATRIX_GROUPS) {
        for (const row of grp.rows) {
          if (row.kind === 'counter' && row.cadence === 'daily' && row.accrual) {
            const max = Number(c.maxOverrides?.[row.id] || row.defaultMax);
            if (typeof c.counters[row.id] === 'number') {
              c.counters[row.id] = Math.min(max, c.counters[row.id] + row.accrual * daysElapsed);
            }
          }
        }
      }
    }
    store.lastDailyBucket = curDaily;
    dirty = true;
  }

  if (!store.lastWeeklyBucket) {
    store.lastWeeklyBucket = curWeekly;
    dirty = true;
  } else if (store.lastWeeklyBucket !== curWeekly) {
    for (const c of Object.values(store.chars || {})) {
      if (!c || !c.counters) continue;
      for (const grp of MATRIX_GROUPS) {
        for (const row of grp.rows) {
          if (row.kind === 'corridor' && row.cadence === 'weekly') {
            c.counters[row.id] = 0;
          } else if (row.kind === 'counter' && row.cadence === 'weekly' && row.accrual) {
            const max = Number(c.maxOverrides?.[row.id] || row.defaultMax);
            if (typeof c.counters[row.id] === 'number') {
              c.counters[row.id] = Math.min(max, c.counters[row.id] + row.accrual);
            }
          }
        }
      }
    }
    store.lastWeeklyBucket = curWeekly;
    dirty = true;
  }

  if (dirty) saveMatrixStore(store);
}

function charStoreKey(ch) {
  return String(ch?.name || ch?.id || '').trim().toLowerCase();
}

function getOrCreateCharRecord(store, ch) {
  const key = charStoreKey(ch);
  if (!store.chars[key]) {
    store.chars[key] = {
      kina: null,
      boundKina: null,
      abyssPoints: null,
      location: '',
      odyleBase: null,
      odyleBonus: 0,
      odyleUpdatedMs: 0,
      counters: {},
      maxOverrides: {}
    };
  }
  const rec = store.chars[key];
  if (!rec.counters) rec.counters = {};
  if (!rec.maxOverrides) rec.maxOverrides = {};
  return rec;
}

// ==================== HELPERS & LOCALIZATION ====================

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function getLang(ctx) {
  const raw =
    ctx?.state?.settings?.language ||
    (typeof window !== 'undefined' && window.__aetherLang) ||
    (typeof localStorage !== 'undefined' && localStorage.getItem('aetherlog.lang')) ||
    'de';
  return String(raw).toLowerCase().startsWith('en') ? 'en' : 'de';
}

function getT(ctx) {
  const isEn = getLang(ctx) === 'en';
  return (de, en) => (isEn ? (en ?? de) : de);
}

function getClassColor(ctx, className) {
  return ctx?.classColor ? ctx.classColor(className) : (ctx?.state?.settings?.classColors?.[className] || '#818cf8');
}

function getClassSlug(cls) {
  const r = String(cls || 'gladiator').trim().toLowerCase();
  if (r.includes('temp')) return 'templar';
  if (r.includes('glad')) return 'gladiator';
  if (r.includes('assa') || r.includes('sin')) return 'assassin';
  if (r.includes('rang') || r.includes('jäger') || r.includes('jaeger')) return 'ranger';
  if (r.includes('sorc') || r.includes('zauber')) return 'sorcerer';
  if (r.includes('spirit') || r.includes('elem') || r.includes('beschw')) return 'spiritmaster';
  if (r.includes('cler') || r.includes('klerik')) return 'cleric';
  if (r.includes('chan') || r.includes('kantor')) return 'chanter';
  if (r.includes('braw') || r.includes('raufbold')) return 'brawler';
  return 'gladiator';
}

function renderClassImg(ctx, cls, size = 24) {
  if (typeof ctx?.renderClassIcon === 'function') return ctx.renderClassIcon(cls, size);
  const url = typeof ctx?.getClassIconUrl === 'function'
    ? ctx.getClassIconUrl(cls)
    : (typeof window !== 'undefined' && typeof window.getClassIconUrl === 'function')
      ? window.getClassIconUrl(cls)
      : `/assets/classes/${getClassSlug(cls)}.png`;
  return `<img src="${esc(url)}" alt="${esc(cls || '')}" width="${size}" height="${size}" class="class-icon-img" style="width:${size}px;height:${size}px;flex-shrink:0;" onerror="this.style.display='none'" />`;
}

function renderRowIcon(iconKey, size = 24) {
  const def = ROW_ICONS[iconKey] || ROW_ICONS.kina;
  const boundBadge = def.bound
    ? `<span class="a2-mtx-bound-lock" title="Bound">🔒</span>`
    : '';
  return `
    <span class="a2-mtx-icon-box" style="--ic-tint:${def.tint};width:${size}px;height:${size}px;">
      <img src="${esc(def.cdn)}" alt="" width="${size - 2}" height="${size - 2}" loading="lazy" referrerpolicy="no-referrer"
        onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='flex';" />
      <span class="a2-mtx-icon-fb" style="display:none;">${def.svg}</span>
      ${boundBadge}
    </span>
  `;
}

function formatExactNumber(val, ctx) {
  const n = Number(val || 0);
  if (!Number.isFinite(n)) return '0';
  try {
    return Math.round(n).toLocaleString(getLang(ctx) === 'en' ? 'en-US' : 'de-DE');
  } catch {
    return String(Math.round(n));
  }
}

function formatCompactNumber(val, ctx) {
  const n = Number(val || 0);
  if (!Number.isFinite(n) || n === 0) return '0';
  const abs = Math.abs(n);
  if (abs >= 1_000_000_000) return `${(n / 1_000_000_000).toFixed(2)}B`;
  if (abs >= 1_000_000) return `${(n / 1_000_000).toFixed(abs >= 100_000_000 ? 1 : 2)}M`;
  return formatExactNumber(n, ctx);
}

function formatRelativeSeen(isoStr, isActive, npcapLive, ctx) {
  const t = getT(ctx);
  if (isActive && npcapLive) return t('Live aktiv', 'Live now');
  const ms = isoStr ? Date.parse(isoStr) : NaN;
  if (!Number.isFinite(ms)) return isActive ? t('Aktiv', 'Active') : t('Synchronisiert', 'Synced');
  const diffSec = Math.max(0, Math.floor((Date.now() - ms) / 1000));
  if (diffSec < 60) return t('gerade eben', 'just now');
  const mins = Math.floor(diffSec / 60);
  if (mins < 60) return t(`vor ${mins} Min.`, `${mins}m ago`);
  const hrs = Math.floor(mins / 60);
  if (hrs < 24) return t(`vor ${hrs} Std.`, `${hrs}h ago`);
  const days = Math.floor(hrs / 24);
  return t(`vor ${days} T.`, `${days}d ago`);
}

function computeNextDailyResetMs(cl) {
  if (cl?.nextDailyResetUtc) {
    const ms = Date.parse(cl.nextDailyResetUtc);
    if (Number.isFinite(ms) && ms > Date.now()) return ms;
  }
  const now = new Date();
  let target = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 7, 0, 0, 0);
  if (target <= now.getTime()) target += 86400_000;
  return target;
}

function computeNextWeeklyResetMs(cl) {
  if (cl?.nextWeeklyResetUtc) {
    const ms = Date.parse(cl.nextWeeklyResetUtc);
    if (Number.isFinite(ms) && ms > Date.now()) return ms;
  }
  const now = new Date();
  const base = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 7, 0, 0, 0);
  const dow = now.getUTCDay();
  let daysAhead = (3 - dow + 7) % 7;
  let target = base + daysAhead * 86400_000;
  if (target <= now.getTime()) target += 7 * 86400_000;
  return target;
}

function formatDailyHms(msRemaining) {
  const sec = Math.max(0, Math.floor(msRemaining / 1000));
  const h = Math.floor(sec / 3600);
  const m = Math.floor((sec % 3600) / 60);
  const s = sec % 60;
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
}

function formatWeeklyDHm(msRemaining) {
  const sec = Math.max(0, Math.floor(msRemaining / 1000));
  const d = Math.floor(sec / 86400);
  const h = Math.floor((sec % 86400) / 3600);
  const m = Math.floor((sec % 3600) / 60);
  return `${d}d ${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
}

function formatShortDuration(ms, ctx) {
  const isEn = getLang(ctx) === 'en';
  const totalSec = Math.max(0, Math.floor(ms / 1000));
  const d = Math.floor(totalSec / 86400);
  const h = Math.floor((totalSec % 86400) / 3600);
  const m = Math.floor((totalSec % 3600) / 60);
  if (d > 0) return isEn ? `${d}d ${h}h` : `${d}T ${h}Std.`;
  if (h > 0) return isEn ? `${h}h ${m}m` : `${h}Std. ${m}m`;
  return isEn ? `${m}m` : `${m}m`;
}

// ==================== ODYLE ENERGY LIVE CALCULATION ====================

function computeLiveOdyle(ch, rec, cap, nowMs = Date.now()) {
  const serverBase = Number(ch?.odyleEnergy || 0);
  const serverBonus = Number(ch?.odyleBonus || 0);
  const serverUpdatedMs = ch?.odyleUpdatedUtc ? Date.parse(ch.odyleUpdatedUtc) : 0;

  const hasLocal = typeof rec?.odyleBase === 'number' && Number.isFinite(rec.odyleBase);
  const localUpdatedMs = Number(rec?.odyleUpdatedMs || 0);

  // Prefer the fresher source between local override and backend AccountCharacterDto (never fabricate an unobserved value!)
  const hasServerObs = serverBase > 0 || serverBonus > 0 || serverUpdatedMs > 0;
  const useServer = !hasLocal || (serverUpdatedMs > localUpdatedMs && hasServerObs);
  const rawBase = useServer ? serverBase : Number(rec.odyleBase || 0);
  const bonus = Math.max(0, Math.round(useServer ? serverBonus : Number(rec?.odyleBonus || 0)));
  const updatedMs = useServer ? (serverUpdatedMs || nowMs) : (localUpdatedMs || nowMs);
  const hasObservation = hasLocal || hasServerObs;

  // Align regen ticks to 3-hour UTC intervals (01:00, 04:00, 07:00, 10:00, 13:00, 16:00, 19:00, 22:00 UTC)
  const anchorOffset = 3600 * 1000; // 01:00 UTC aligns directly with 07:00 UTC daily reset
  const tickOf = (ts) => Math.floor((ts - anchorOffset) / ODYLE_REGEN_INTERVAL_MS);
  const ticksPassed = hasObservation ? Math.max(0, tickOf(nowMs) - tickOf(updatedMs)) : 0;

  const gained = ticksPassed * ODYLE_REGEN_AMOUNT;
  const current = Math.min(cap, Math.max(0, Math.round(rawBase + gained)));
  const isCapped = current >= cap;

  const nextTickMs = (tickOf(nowMs) + 1) * ODYLE_REGEN_INTERVAL_MS + anchorOffset;
  const msToNext = Math.max(1000, nextTickMs - nowMs);

  let msToFull = 0;
  if (!isCapped) {
    const missing = cap - current;
    const ticksNeeded = Math.ceil(missing / ODYLE_REGEN_AMOUNT);
    msToFull = msToNext + Math.max(0, ticksNeeded - 1) * ODYLE_REGEN_INTERVAL_MS;
  }

  return {
    current,
    cap,
    bonus,
    totalWithBonus: current + bonus,
    isCapped,
    hasObservation,
    msToNext,
    msToFull,
    basePct: Math.min(100, Math.round((current / Math.max(1, cap)) * 100)),
    bonusPct: Math.min(45, Math.round((bonus / Math.max(1, cap)) * 100))
  };
}

// ==================== CHARACTER & DATA RESOLUTION ====================

function resolveAccountCharacters(ctx) {
  const clChars = Array.isArray(ctx.state?.checklists?.characters) ? ctx.state.checklists.characters : [];
  const roster = Array.isArray(ctx.state?.roster) ? ctx.state.roster : [];
  const me = ctx.state?.myCharacter || null;
  const pvp = ctx.state?.pvp || null;

  const activeName = (me?.name || roster.find((r) => r.isActive)?.name || '').trim().toLowerCase();
  const merged = [];
  const seen = new Set();

  const findPvpZone = (name) => {
    if (!pvp || !name) return '';
    const low = name.trim().toLowerCase();
    if (pvp.activeAbyssSession?.zone && String(pvp.activeAbyssSession.characterName || '').trim().toLowerCase() === low) {
      return pvp.activeAbyssSession.zone;
    }
    const recent = (pvp.abyssSessions || []).find((s) => s?.zone && String(s.characterName || '').trim().toLowerCase() === low);
    return recent?.zone || '';
  };

  const pushChar = (entry) => {
    const key = (entry.name || '').trim().toLowerCase();
    if (!key || DEMO_NAMES.has(key) || seen.has(key)) return;
    seen.add(key);
    merged.push(entry);
  };

  if (me?.detected && me.name) {
    const meKey = me.name.trim().toLowerCase();
    const clMatch = clChars.find((c) => (c.name || '').trim().toLowerCase() === meKey);
    const rMatch = roster.find((r) => (r.name || '').trim().toLowerCase() === meKey);
    const region = String(me.region || rMatch?.region || ctx.state?.settings?.defaultRegion || 'eu').toUpperCase();
    const srv = me.serverName || me.profile?.server || clMatch?.server || rMatch?.serverName || '';
    const fallbackSrvLoc = srv ? `${srv}${me.profile?.faction ? ` · ${me.profile.faction}` : ''}` : '';
    pushChar({
      id: clMatch?.id || rMatch?.id || me.profile?.id || me.name,
      checklistId: clMatch?.id || rMatch?.id || me.profile?.id || me.name,
      rosterId: rMatch?.id || me.profile?.id || me.name,
      name: me.name,
      className: me.profile?.className || me.className || clMatch?.className || rMatch?.className || 'Gladiator',
      server: srv,
      region,
      level: me.profile?.level || rMatch?.level || 0,
      profileImageUrl: me.profile?.profileImageUrl || rMatch?.profileImageUrl || '',
      combatPower: me.profile?.combatPower || rMatch?.combatPower || 0,
      lastSeenUtc: rMatch?.lastSeenUtc || me.lastDetectedUtc || me.lastSyncedUtc || '',
      location: rMatch?.location || rMatch?.lastZone || findPvpZone(me.name) || fallbackSrvLoc,
      locationSource: rMatch?.locationSource || (findPvpZone(me.name) ? 'pvp-session' : (fallbackSrvLoc ? 'server' : '')),
      kina: Number(rMatch?.kina || 0),
      kinaSource: rMatch?.kinaSource || '',
      boundKina: Number(rMatch?.boundKina || 0),
      abyssPoints: Number(rMatch?.abyssPoints || me.profile?.abyssRankPoints || 0),
      abyssPointsSource: rMatch?.abyssPointsSource || '',
      odyleEnergy: Number(rMatch?.odyleEnergy || 0),
      odyleBonus: Number(rMatch?.odyleBonus || 0),
      odyleCap: Number(rMatch?.odyleCap || 840),
      odyleUpdatedUtc: rMatch?.odyleUpdatedUtc || '',
      checklistCounters: rMatch?.checklistCounters || {},
      source: rMatch?.source || me.source || 'auto-npcap',
      isActive: true
    });
  }

  for (const r of roster) {
    const key = (r.name || '').trim().toLowerCase();
    const clMatch = clChars.find((c) => (c.name || '').trim().toLowerCase() === key);
    const srv = r.serverName || clMatch?.server || '';
    const fallbackSrvLoc = srv ? `${srv}${r.faction ? ` · ${r.faction}` : ''}` : '';
    pushChar({
      id: clMatch?.id || r.id || r.name,
      checklistId: clMatch?.id || r.id || r.name,
      rosterId: r.id || r.name,
      name: r.name,
      className: r.className || clMatch?.className || 'Gladiator',
      server: srv,
      region: String(r.region || ctx.state?.settings?.defaultRegion || 'eu').toUpperCase(),
      level: r.level || 0,
      profileImageUrl: r.profileImageUrl || '',
      combatPower: r.combatPower || 0,
      lastSeenUtc: r.lastSeenUtc || '',
      location: r.location || r.lastZone || findPvpZone(r.name) || fallbackSrvLoc,
      locationSource: r.locationSource || (findPvpZone(r.name) ? 'pvp-session' : (fallbackSrvLoc ? 'server' : '')),
      kina: Number(r.kina || 0),
      kinaSource: r.kinaSource || '',
      boundKina: Number(r.boundKina || 0),
      abyssPoints: Number(r.abyssPoints || 0),
      abyssPointsSource: r.abyssPointsSource || '',
      odyleEnergy: Number(r.odyleEnergy || 0),
      odyleBonus: Number(r.odyleBonus || 0),
      odyleCap: Number(r.odyleCap || 840),
      odyleUpdatedUtc: r.odyleUpdatedUtc || '',
      checklistCounters: r.checklistCounters || {},
      source: r.source || 'roster',
      isActive: activeName ? key === activeName : Boolean(r.isActive)
    });
  }

  for (const ch of clChars) {
    const key = (ch.name || '').trim().toLowerCase();
    const srv = ch.server || '';
    pushChar({
      id: ch.id,
      checklistId: ch.id,
      rosterId: ch.id,
      name: ch.name,
      className: ch.className || 'Gladiator',
      server: srv,
      region: String(ctx.state?.settings?.defaultRegion || 'eu').toUpperCase(),
      level: 0,
      profileImageUrl: '',
      combatPower: 0,
      lastSeenUtc: '',
      location: findPvpZone(ch.name) || srv || '',
      locationSource: findPvpZone(ch.name) ? 'pvp-session' : (srv ? 'server' : ''),
      kina: 0,
      kinaSource: 'awaiting-packet',
      boundKina: 0,
      abyssPoints: 0,
      abyssPointsSource: '',
      odyleEnergy: 0,
      odyleBonus: 0,
      odyleCap: 840,
      odyleUpdatedUtc: '',
      checklistCounters: {},
      source: 'checklist',
      isActive: activeName ? key === activeName : false
    });
  }

  merged.sort((a, b) => {
    if (a.isActive !== b.isActive) return b.isActive ? 1 : -1;
    if ((b.combatPower || 0) !== (a.combatPower || 0)) return (b.combatPower || 0) - (a.combatPower || 0);
    return String(a.name || '').localeCompare(String(b.name || ''));
  });
  return { characters: merged, activeName };
}

function matchBackendTaskForRow(row, allTasks) {
  if (!row || !Array.isArray(allTasks) || allTasks.length === 0) return null;
  if (Array.isArray(row.taskIds)) {
    for (const tid of row.taskIds) {
      const hit = allTasks.find((tk) => String(tk.id || '').toLowerCase() === tid.toLowerCase());
      if (hit) return hit;
    }
  }
  if (row.titleMatch) {
    const hit = allTasks.find((tk) => row.titleMatch.test(String(tk.title || '')));
    if (hit) return hit;
  }
  return null;
}

function getRowCellData(row, ch, store, allTasks, progress, nowMs) {
  const rec = getOrCreateCharRecord(store, ch);
  if (row.kind === 'currency') {
    const serverVal = Number(ch[row.field] || 0);
    const localVal = rec[row.field];
    const value = (typeof localVal === 'number' && Number.isFinite(localVal)) ? localVal : serverVal;
    return { value, max: 0, complete: false, overcap: false };
  }
  if (row.kind === 'location') {
    const value = (rec.location || ch.location || '').trim();
    return { value, max: 0, complete: false, overcap: false };
  }
  if (row.kind === 'odyle') {
    const cap = Number(store.settings?.odyleCap || 840);
    const od = computeLiveOdyle(ch, rec, cap, nowMs);
    return { ...od, value: od.current, max: cap, complete: false, overcap: od.isCapped };
  }

  // Counter or Corridor row (lockstep synced with checklists.json & AccountRosterService.ChecklistCounters)
  const linkedTask = matchBackendTaskForRow(row, allTasks);
  const max = Math.max(1, Number(rec.maxOverrides?.[row.id] || linkedTask?.maxCount || row.defaultMax || 1));

  const readBackendCounter = () => {
    let best = 0;
    if (linkedTask) {
      const ids = new Set([ch.checklistId, ch.id, ch.rosterId].filter(Boolean));
      for (const cid of ids) {
        const v = Number(progress[`${cid}:${linkedTask.id}`] || 0);
        if (v > best) best = v;
      }
    }
    const rosterVal = Number(ch.checklistCounters?.[row.id] || 0);
    if (rosterVal > best) best = rosterVal;
    return best;
  };

  const backendVal = readBackendCounter();
  let cur;
  if (typeof rec.counters?.[row.id] === 'number' && Number.isFinite(rec.counters[row.id])) {
    cur = rec.counters[row.id];
    // If live Npcap / Dashboard checklist incremented higher than local, adopt backend count
    if (backendVal > cur && backendVal <= max) cur = backendVal;
  } else {
    cur = backendVal;
  }

  cur = Math.max(0, Math.min(max, Math.round(cur)));
  const isFull = cur >= max;
  // Corridors: 1/1 = Cleared (✓).
  // Entries & Keys: 0/max = untouched or spent (clean neutral), 1..max-1 = active progress, max/max = Cap! warning.
  const complete = row.kind === 'corridor' ? isFull : false;
  const overcap = Boolean(row.overcapDanger && isFull);

  return {
    value: cur,
    max,
    pct: Math.round((cur / max) * 100),
    complete,
    overcap,
    linkedTask
  };
}

function isRowCompletedForFilter(row, visibleChars, store, allTasks, progress, nowMs) {
  if (row.kind === 'currency' || row.kind === 'location' || row.kind === 'odyle') return false;
  if (visibleChars.length === 0) return false;
  return visibleChars.every((ch) => getRowCellData(row, ch, store, allTasks, progress, nowMs).complete);
}

// ==================== API SYNC HELPERS ====================

async function syncChecklistsState(ctx) {
  const playNcLang = getLang(ctx) === 'en' ? 'en-US' : 'de-DE';
  const [clData, rosterData] = await Promise.all([
    (ctx.api?.getChecklists
      ? ctx.api.getChecklists(playNcLang)
      : fetch(`/api/checklists?lang=${encodeURIComponent(playNcLang)}`).then((r) => r.json())
    ).catch(() => null),
    (ctx.api?.getRoster
      ? ctx.api.getRoster()
      : fetch('/api/me/roster').then((r) => r.json())
    ).catch(() => null)
  ]);
  if (ctx.state && clData) ctx.state.checklists = clData;
  if (ctx.state && Array.isArray(rosterData)) ctx.state.roster = rosterData;
}

async function persistRosterResourcesOpportunistic(ch, patch) {
  try {
    const body = {
      id: ch.rosterId || ch.id || '',
      name: ch.name || '',
      ...patch
    };
    await fetch('/api/me/roster/resources', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
      body: JSON.stringify(body)
    });
  } catch {
    // Graceful no-op if endpoint is offline or not yet wired
  }
}

async function setMatrixCounter(ch, row, nextVal, ctx, store, allTasks, progress) {
  const rec = getOrCreateCharRecord(store, ch);
  const linkedTask = matchBackendTaskForRow(row, allTasks);
  const max = Math.max(1, Number(rec.maxOverrides?.[row.id] || linkedTask?.maxCount || row.defaultMax || 1));
  const clamped = Math.max(0, Math.min(max, Math.round(nextVal)));

  rec.counters[row.id] = clamped;
  saveMatrixStore(store);

  if (linkedTask && ctx.api?.toggleChecklist) {
    try {
      const targetCharId = ch.checklistId || ch.id;
      const updated = await ctx.api.toggleChecklist(targetCharId, linkedTask.id, clamped);
      if (updated && updated.characters && ctx.state) {
        ctx.state.checklists = updated;
      }
    } catch {
      // Keep local update smoothly even if backend toggle failed
    }
  }
}

// ==================== CUSTOM / ENDGAME TASKS HELPERS ====================

function normalizeCategory(task) {
  const raw = String(task?.category || '').trim().toLowerCase();
  const text = `${task?.title || ''} ${task?.notes || ''}`.toLowerCase();

  if (raw.includes('daeva') || text.includes('daeva pass')) return 'Daeva Pass';
  if (raw.includes('event') || raw.includes('boss') || text.includes('shugo festival') || text.includes('field boss') || text.includes('world boss') || text.includes('hidden cube') || text.includes('nightmare')) {
    return 'Events & Bosses';
  }
  if (raw.includes('abyss') || raw.includes('pvp') || text.includes('abyss') || text.includes('arena') || text.includes('siege') || text.includes('fortress') || text.includes('artifact')) {
    return 'Abyss & PvP';
  }
  if (raw.includes('craft') || raw.includes('econ') || raw.includes('gather') || raw.includes('legion') || raw.includes('exchange') || text.includes('craft') || text.includes('handwerk') || text.includes('black market') || text.includes('exchange') || text.includes('supply') || text.includes('odyle') || text.includes('duty mission')) {
    return 'Crafting & Economy';
  }
  return 'Dungeons & Raids';
}

function extractRewardBadges(task, ctx) {
  const t = getT(ctx);
  if (Array.isArray(task.rewards) && task.rewards.length > 0) return task.rewards.slice(0, 3);
  if (typeof task.reward === 'string' && task.reward.trim()) {
    return task.reward.split(/[,·&+]/).map((s) => s.trim()).filter(Boolean).slice(0, 3);
  }
  const src = `${task.notes || ''} ${task.title || ''}`;
  const found = [];
  const patterns = [
    [/odyle/i, t('⚡ Odyle-Energie', '⚡ Odyle Energy')],
    [/kinah/i, '🪙 Kinah'],
    [/abyss\s*point|\bap\b/i, '🔥 AP'],
    [/empyrean\s*trace/i, '💠 Empyrean Traces'],
    [/daevanion/i, '✦ Daevanion'],
    [/amplify/i, '⚒ Amplify Stones'],
    [/stigma/i, '✨ Stigma Shards'],
    [/manastone|soulstone/i, '💎 Stones'],
    [/medal|medaille/i, t('🏅 Medaillen', '🏅 Medals')],
    [/shugo|coin|münz/i, t('🪙 Event-Münzen', '🪙 Event Coins')],
    [/key|cube|würfel/i, '🗝 Cube Keys'],
    [/ludra|raid|sanctuary|transcendence|expedition/i, '🛡 Dungeon/Raid Loot']
  ];
  for (const [rx, label] of patterns) {
    if (rx.test(src)) found.push(label);
    if (found.length >= 2) break;
  }
  return found;
}

// ==================== SCOPED MATRIX STYLES ====================

function ensureMatrixStyles() {
  if (typeof document === 'undefined') return;
  if (document.getElementById('a2-checklists-matrix-styles')) return;
  const style = document.createElement('style');
  style.id = 'a2-checklists-matrix-styles';
  style.textContent = `
    .a2-mtx-topbar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 10px;
      flex-wrap: wrap;
      padding: 11px 14px;
      margin-bottom: 12px;
      border-radius: var(--radius, 12px);
      background: linear-gradient(180deg, rgba(20, 27, 45, 0.86) 0%, rgba(12, 16, 28, 0.92) 100%);
      border: 1px solid var(--border-subtle, rgba(148, 163, 184, 0.16));
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.05);
    }
    .a2-mtx-topbar-left, .a2-mtx-topbar-right {
      display: flex;
      align-items: center;
      gap: 8px;
      flex-wrap: wrap;
    }
    .a2-mtx-seg-wrap {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 3px 4px 3px 9px;
      border-radius: 9px;
      background: rgba(8, 12, 22, 0.72);
      border: 1px solid rgba(148, 163, 184, 0.18);
    }
    .a2-mtx-seg-label {
      font-size: 0.72rem;
      font-weight: 700;
      color: var(--text-muted, #94a3b8);
      text-transform: uppercase;
      letter-spacing: 0.04em;
    }
    .a2-mtx-seg {
      display: inline-flex;
      gap: 2px;
    }
    .a2-mtx-seg button {
      border: 1px solid transparent;
      background: transparent;
      color: var(--text-secondary, #cbd5e1);
      font-size: 0.75rem;
      font-weight: 600;
      padding: 4px 9px;
      border-radius: 6px;
      cursor: pointer;
      transition: all 0.14s ease;
    }
    .a2-mtx-seg button:hover {
      background: rgba(148, 163, 184, 0.12);
      color: #fff;
    }
    .a2-mtx-seg button.active {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.24);
      border-color: rgba(var(--accent-rgb, 129, 140, 248), 0.55);
      color: #fff;
      box-shadow: 0 0 10px rgba(var(--accent-rgb, 129, 140, 248), 0.2);
    }
    .a2-mtx-reset-pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 5px 10px;
      border-radius: 8px;
      background: rgba(10, 15, 28, 0.76);
      border: 1px solid rgba(148, 163, 184, 0.18);
      font-size: 0.76rem;
      line-height: 1.1;
    }
    .a2-mtx-reset-pill.is-daily { border-color: rgba(56, 189, 248, 0.34); }
    .a2-mtx-reset-pill.is-weekly { border-color: rgba(192, 132, 252, 0.34); }
    .a2-mtx-reset-pill .k {
      font-weight: 700;
      text-transform: uppercase;
      font-size: 0.67rem;
      letter-spacing: 0.04em;
    }
    .a2-mtx-reset-pill.is-daily .k { color: #7dd3fc; }
    .a2-mtx-reset-pill.is-weekly .k { color: #d8b4fe; }
    .a2-mtx-reset-pill .v {
      font-family: var(--font-mono, monospace);
      font-weight: 800;
      color: #f8fafc;
      font-size: 0.8rem;
    }
    .a2-mtx-shell {
      border-radius: var(--radius, 12px);
      border: 1px solid var(--border-subtle, rgba(148, 163, 184, 0.16));
      background: rgba(10, 14, 24, 0.86);
      overflow: hidden;
      box-shadow: 0 10px 30px rgba(0, 0, 0, 0.28), inset 0 1px 0 rgba(255, 255, 255, 0.04);
      margin-bottom: 14px;
    }
    .a2-mtx-scroll {
      overflow-x: auto;
      overflow-y: visible;
      width: 100%;
    }
    .a2-matrix-table {
      width: 100%;
      border-collapse: separate;
      border-spacing: 0;
      table-layout: fixed;
    }
    .a2-matrix-table th, .a2-matrix-table td {
      border-bottom: 1px solid rgba(148, 163, 184, 0.1);
      border-right: 1px solid rgba(148, 163, 184, 0.08);
      vertical-align: middle;
    }
    .a2-matrix-table tr:last-child td {
      border-bottom: none;
    }
    .a2-matrix-table th:last-child, .a2-matrix-table td:last-child {
      border-right: none;
    }
    .a2-matrix-table .a2-mtx-sticky {
      position: sticky;
      left: 0;
      z-index: 6;
      width: 286px;
      min-width: 265px;
      max-width: 315px;
      background: #0d1220;
      box-shadow: 4px 0 12px rgba(0, 0, 0, 0.32);
    }
    .a2-matrix-table thead th.a2-mtx-sticky {
      z-index: 9;
      background: #0b101d;
      padding: 12px 14px;
      text-align: left;
    }
    .a2-matrix-table .a2-mtx-char-th {
      min-width: 178px;
      width: 198px;
      padding: 10px 12px;
      background: linear-gradient(180deg, rgba(22, 30, 50, 0.88) 0%, rgba(13, 18, 32, 0.95) 100%);
      text-align: left;
      position: sticky;
      top: 0;
      z-index: 5;
      transition: background 0.15s ease;
    }
    .a2-matrix-table .a2-mtx-char-th.is-active {
      background: linear-gradient(180deg, rgba(var(--accent-rgb, 129, 140, 248), 0.18) 0%, rgba(14, 20, 36, 0.96) 100%);
    }
    .a2-mtx-char-head {
      display: flex;
      align-items: center;
      gap: 9px;
      min-width: 0;
    }
    .a2-mtx-char-meta {
      min-width: 0;
      flex: 1;
    }
    .a2-mtx-char-name-row {
      display: flex;
      align-items: center;
      gap: 6px;
      min-width: 0;
    }
    .a2-mtx-char-name {
      font-size: 0.9rem;
      font-weight: 800;
      color: #f8fafc;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .a2-mtx-char-sub {
      font-size: 0.71rem;
      color: var(--text-muted, #94a3b8);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      margin-top: 2px;
    }
    .a2-mtx-live-dot {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      background: #22c55e;
      box-shadow: 0 0 8px #22c55e;
      flex-shrink: 0;
    }
    .a2-mtx-char-del-btn {
      width: 22px;
      height: 22px;
      border-radius: 6px;
      border: 1px solid rgba(148, 163, 184, 0.2);
      background: rgba(9, 13, 24, 0.65);
      color: var(--text-muted, #94a3b8);
      font-size: 0.72rem;
      line-height: 1;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
      cursor: pointer;
      opacity: 0.58;
      transition: opacity 0.14s ease, border-color 0.14s ease, color 0.14s ease, background 0.14s ease;
    }
    .a2-mtx-char-th:hover .a2-mtx-char-del-btn {
      opacity: 1;
    }
    .a2-mtx-char-del-btn:hover {
      opacity: 1;
      border-color: rgba(239, 68, 68, 0.65);
      background: rgba(239, 68, 68, 0.18);
      color: #fca5a5;
    }
    .a2-mtx-manage-list {
      display: flex;
      flex-direction: column;
      gap: 6px;
      max-height: 180px;
      overflow-y: auto;
      padding-right: 2px;
    }
    .a2-mtx-manage-row {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      padding: 6px 9px;
      border-radius: 8px;
      background: rgba(9, 13, 24, 0.72);
      border: 1px solid rgba(148, 163, 184, 0.16);
    }
    .a2-matrix-table .a2-mtx-group-row td {
      padding: 6px 14px;
      background: rgba(18, 25, 42, 0.94);
      border-top: 1px solid rgba(148, 163, 184, 0.15);
      border-bottom: 1px solid rgba(148, 163, 184, 0.14);
    }
    .a2-matrix-table .a2-mtx-group-row td.a2-mtx-sticky {
      background: #12192b;
    }
    .a2-mtx-group-title {
      display: inline-flex;
      align-items: center;
      gap: 7px;
      font-size: 0.69rem;
      font-weight: 800;
      letter-spacing: 0.09em;
      text-transform: uppercase;
    }
    .a2-mtx-group-bar {
      width: 3px;
      height: 11px;
      border-radius: 2px;
      display: inline-block;
    }
    .a2-matrix-table .a2-mtx-row:hover td {
      background: rgba(30, 41, 68, 0.34);
    }
    .a2-matrix-table .a2-mtx-row:hover td.a2-mtx-sticky {
      background: #131b2f;
    }
    .a2-matrix-table .a2-mtx-label-cell {
      padding: 8px 12px 8px 14px;
    }
    .a2-mtx-label-inner {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      min-width: 0;
    }
    .a2-mtx-label-left {
      display: flex;
      align-items: center;
      gap: 9px;
      min-width: 0;
      flex: 1;
    }
    .a2-mtx-icon-box {
      position: relative;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      border-radius: 7px;
      background: color-mix(in srgb, var(--ic-tint, #818cf8) 14%, rgba(15, 23, 42, 0.85));
      border: 1px solid color-mix(in srgb, var(--ic-tint, #818cf8) 38%, transparent);
      flex-shrink: 0;
      overflow: visible;
    }
    .a2-mtx-icon-box img {
      border-radius: 5px;
      object-fit: contain;
      display: block;
    }
    .a2-mtx-icon-fb {
      align-items: center;
      justify-content: center;
      width: 100%;
      height: 100%;
    }
    .a2-mtx-bound-lock {
      position: absolute;
      right: -4px;
      bottom: -4px;
      font-size: 0.56rem;
      line-height: 1;
      background: #0b101d;
      border: 1px solid rgba(245, 158, 11, 0.55);
      border-radius: 4px;
      padding: 1px 2px;
    }
    .a2-mtx-row-title {
      font-size: 0.82rem;
      font-weight: 700;
      color: #f1f5f9;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      line-height: 1.22;
    }
    .a2-mtx-row-sub {
      font-size: 0.68rem;
      color: var(--text-muted, #94a3b8);
      line-height: 1.2;
      margin-top: 1px;
    }
    .a2-mtx-sum-pill {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 2px 7px;
      border-radius: 6px;
      background: rgba(251, 191, 36, 0.11);
      border: 1px solid rgba(251, 191, 36, 0.32);
      color: #fde68a;
      font-family: var(--font-mono, monospace);
      font-size: 0.72rem;
      font-weight: 800;
      flex-shrink: 0;
      white-space: nowrap;
    }
    .a2-mtx-sum-pill.is-ap {
      background: rgba(244, 63, 94, 0.12);
      border-color: rgba(244, 63, 94, 0.34);
      color: #fda4af;
    }
    .a2-matrix-table .a2-mtx-cell {
      padding: 7px 11px;
      cursor: pointer;
      position: relative;
      user-select: none;
      transition: background 0.13s ease, box-shadow 0.13s ease;
    }
    .a2-matrix-table .a2-mtx-cell:hover {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.1) !important;
    }
    .a2-matrix-table .a2-mtx-cell.is-overcap {
      background: rgba(239, 68, 68, 0.13);
      box-shadow: inset 0 0 0 1px rgba(239, 68, 68, 0.36);
    }
    .a2-matrix-table .a2-mtx-cell.is-overcap:hover {
      background: rgba(239, 68, 68, 0.2) !important;
    }
    .a2-matrix-table .a2-mtx-cell.is-done {
      background: rgba(34, 197, 94, 0.08);
    }
    .a2-mtx-edit-btn {
      position: absolute;
      top: 5px;
      right: 5px;
      width: 20px;
      height: 20px;
      border-radius: 5px;
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: rgba(9, 13, 24, 0.85);
      color: #cbd5e1;
      font-size: 0.66rem;
      display: grid;
      place-items: center;
      opacity: 0;
      cursor: pointer;
      transition: opacity 0.12s ease, border-color 0.12s ease;
    }
    .a2-mtx-cell:hover .a2-mtx-edit-btn {
      opacity: 1;
    }
    .a2-mtx-edit-btn:hover {
      border-color: rgba(var(--accent-rgb, 129, 140, 248), 0.7);
      color: #fff;
    }
    .a2-mtx-num-val {
      font-family: var(--font-mono, monospace);
      font-size: 0.86rem;
      font-weight: 800;
      color: #f8fafc;
    }
    .a2-mtx-num-val.is-muted {
      color: var(--text-muted, #64748b);
      font-weight: 600;
    }
    .a2-mtx-loc-val {
      font-size: 0.78rem;
      font-weight: 600;
      color: #e2e8f0;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      padding-right: 18px;
    }
    /* Odyle Energy Cell */
    .a2-odyle-top {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 6px;
      margin-bottom: 5px;
      padding-right: 18px;
    }
    .a2-odyle-nums {
      display: inline-flex;
      align-items: baseline;
      gap: 4px;
      font-family: var(--font-mono, monospace);
      font-size: 0.84rem;
      font-weight: 800;
      color: #f8fafc;
    }
    .a2-odyle-nums .cap {
      font-size: 0.72rem;
      font-weight: 600;
      color: var(--text-muted, #94a3b8);
    }
    .a2-odyle-bonus {
      display: inline-flex;
      align-items: center;
      padding: 1px 5px;
      border-radius: 5px;
      font-family: var(--font-mono, monospace);
      font-size: 0.69rem;
      font-weight: 800;
      background: rgba(56, 189, 248, 0.18);
      border: 1px solid rgba(56, 189, 248, 0.45);
      color: #7dd3fc;
    }
    .a2-odyle-bar-track {
      display: flex;
      height: 7px;
      width: 100%;
      border-radius: 99px;
      background: rgba(148, 163, 184, 0.15);
      overflow: hidden;
      margin-bottom: 5px;
    }
    .a2-odyle-bar-base {
      height: 100%;
      background: linear-gradient(90deg, #06b6d4 0%, #22d3ee 100%);
      transition: width 0.25s ease;
    }
    .a2-odyle-bar-base.is-capped {
      background: linear-gradient(90deg, #dc2626 0%, #ef4444 100%);
      box-shadow: 0 0 10px rgba(239, 68, 68, 0.6);
    }
    .a2-odyle-bar-bonus {
      height: 100%;
      background: linear-gradient(90deg, #2563eb 0%, #3b82f6 100%);
      border-left: 1px solid rgba(15, 23, 42, 0.7);
      transition: width 0.25s ease;
    }
    .a2-odyle-meta {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 6px;
      font-size: 0.68rem;
      color: var(--text-muted, #94a3b8);
    }
    .a2-odyle-warn {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      color: #fca5a5;
      font-weight: 800;
      font-family: var(--font-mono, monospace);
      font-size: 0.69rem;
    }
    .a2-odyle-quick {
      display: inline-flex;
      gap: 3px;
    }
    .a2-odyle-qbtn {
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: rgba(15, 23, 42, 0.8);
      color: #cbd5e1;
      font-family: var(--font-mono, monospace);
      font-size: 0.64rem;
      font-weight: 700;
      padding: 1px 5px;
      border-radius: 4px;
      cursor: pointer;
    }
    .a2-odyle-qbtn:hover {
      border-color: #38bdf8;
      color: #fff;
    }
    /* Counter Cells (Entries & Keys) */
    .a2-cnt-top {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 6px;
      margin-bottom: 5px;
      padding-right: 18px;
    }
    .a2-cnt-nums {
      font-family: var(--font-mono, monospace);
      font-size: 0.84rem;
      font-weight: 800;
      color: #f8fafc;
    }
    .a2-cnt-nums.is-overcap { color: #fca5a5; }
    .a2-cnt-nums.is-zero { color: #4ade80; }
    .a2-cnt-badge {
      font-size: 0.64rem;
      font-weight: 800;
      padding: 1px 5px;
      border-radius: 4px;
      text-transform: uppercase;
      letter-spacing: 0.03em;
    }
    .a2-cnt-badge.is-overcap {
      background: rgba(239, 68, 68, 0.22);
      border: 1px solid rgba(239, 68, 68, 0.5);
      color: #fca5a5;
    }
    .a2-cnt-badge.is-zero {
      background: rgba(34, 197, 94, 0.16);
      border: 1px solid rgba(34, 197, 94, 0.4);
      color: #86efac;
    }
    .a2-cnt-bar {
      height: 5px;
      width: 100%;
      border-radius: 99px;
      background: rgba(148, 163, 184, 0.15);
      overflow: hidden;
    }
    .a2-cnt-fill {
      height: 100%;
      border-radius: 99px;
      transition: width 0.2s ease;
    }
    /* Abyss Corridor Cell */
    .a2-corr-pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 4px 10px;
      border-radius: 7px;
      font-size: 0.76rem;
      font-weight: 700;
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: rgba(15, 23, 42, 0.72);
      color: var(--text-muted, #94a3b8);
      transition: all 0.15s ease;
    }
    .a2-corr-pill.is-done {
      background: rgba(34, 197, 94, 0.16);
      border-color: rgba(34, 197, 94, 0.48);
      color: #86efac;
    }
    /* Modal Backdrop */
    .a2-mtx-modal-backdrop {
      position: fixed;
      inset: 0;
      z-index: 950;
      background: rgba(3, 6, 14, 0.72);
      backdrop-filter: blur(5px);
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 16px;
    }
    .a2-mtx-modal {
      width: 100%;
      max-width: 440px;
      border-radius: 14px;
      background: linear-gradient(180deg, #141c2f 0%, #0d1322 100%);
      border: 1px solid rgba(var(--accent-rgb, 129, 140, 248), 0.42);
      box-shadow: 0 24px 60px rgba(0, 0, 0, 0.55);
      padding: 16px 18px;
      color: #f1f5f9;
    }
    .a2-mtx-quick-chips {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      margin-top: 8px;
    }
    .a2-mtx-hint-bar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 10px;
      flex-wrap: wrap;
      padding: 7px 14px;
      font-size: 0.72rem;
      color: var(--text-muted, #94a3b8);
      background: rgba(8, 12, 22, 0.78);
      border-top: 1px solid rgba(148, 163, 184, 0.1);
    }
    .a2-mtx-drawer-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      cursor: pointer;
      user-select: none;
    }
  `;
  document.head.appendChild(style);
}

// ==================== LIVE TIMER TICKER (1s) ====================

export function tickChecklistTimers(container, ctx) {
  if (!container) return;
  const cl = ctx?.state?.checklists;
  const now = Date.now();
  const dailyEl = container.querySelector('[data-cl-daily-reset]');
  const weeklyEl = container.querySelector('[data-cl-weekly-reset]');
  if (dailyEl) dailyEl.textContent = formatDailyHms(computeNextDailyResetMs(cl) - now);
  if (weeklyEl) weeklyEl.textContent = formatWeeklyDHm(computeNextWeeklyResetMs(cl) - now);

  // Live tick Odyle Energy regen timers in-place (zero DOM teardown!)
  const store = loadMatrixStore();
  const cap = Number(store.settings?.odyleCap || 840);
  const { characters } = resolveAccountCharacters(ctx);
  const byKey = new Map(characters.map((c) => [charStoreKey(c), c]));
  const t = getT(ctx);

  container.querySelectorAll('[data-odyle-cell]').forEach((cell) => {
    const ckey = cell.getAttribute('data-odyle-cell') || '';
    const ch = byKey.get(ckey);
    if (!ch) return;
    const rec = getOrCreateCharRecord(store, ch);
    const od = computeLiveOdyle(ch, rec, cap, now);

    const valEl = cell.querySelector('[data-odyle-val]');
    if (valEl) valEl.textContent = od.hasObservation ? String(od.current) : '—';

    const baseBar = cell.querySelector('[data-odyle-base-bar]');
    if (baseBar) {
      baseBar.style.width = `${od.hasObservation ? od.basePct : 0}%`;
      baseBar.classList.toggle('is-capped', od.hasObservation && od.isCapped);
    }

    const timerEl = cell.querySelector('[data-odyle-timer]');
    if (timerEl) {
      if (!od.hasObservation) {
        timerEl.className = '';
        timerEl.textContent = `+15 ${t('in', 'in')} ${formatShortDuration(od.msToNext, ctx)} · ${t('Stand eintragen', 'Click to set')}`;
      } else if (od.isCapped) {
        timerEl.className = 'a2-odyle-warn';
        timerEl.textContent = `⚠ ${t('-15 alle 3 Std.', '-15 every 3h')}`;
      } else {
        timerEl.className = '';
        timerEl.textContent = `+15 ${t('in', 'in')} ${formatShortDuration(od.msToNext, ctx)} · ${t('Voll in', 'Full in')} ${formatShortDuration(od.msToFull, ctx)}`;
      }
    }
    cell.classList.toggle('is-overcap', od.hasObservation && od.isCapped);
  });
}

// ==================== MATRIX CELL RENDERERS ====================

function renderRowLabelCell(row, visibleChars, store, allTasks, progress, nowMs, ctx) {
  const t = getT(ctx);
  let sumHtml = '';
  if (row.showSum && visibleChars.length > 0) {
    let total = 0;
    for (const ch of visibleChars) {
      const cell = getRowCellData(row, ch, store, allTasks, progress, nowMs);
      total += Number(cell.value || 0);
    }
    const exactTitle = `Σ ${formatExactNumber(total, ctx)}`;
    sumHtml = `<span class="a2-mtx-sum-pill ${row.id === 'abyssPoints' ? 'is-ap' : ''}" title="${esc(exactTitle)}">Σ ${esc(formatCompactNumber(total, ctx))}</span>`;
  }

  return `
    <td class="a2-mtx-sticky a2-mtx-label-cell">
      <div class="a2-mtx-label-inner">
        <div class="a2-mtx-label-left">
          ${renderRowIcon(row.icon, 26)}
          <div style="min-width:0;flex:1;">
            <div class="a2-mtx-row-title" title="${esc(t(row.de, row.en))}">${esc(t(row.de, row.en))}</div>
            <div class="a2-mtx-row-sub">${esc(t(row.subDe, row.subEn))}</div>
          </div>
        </div>
        ${sumHtml}
      </div>
    </td>
  `;
}

function renderMatrixCell(row, ch, store, allTasks, progress, nowMs, ctx) {
  const t = getT(ctx);
  const ckey = charStoreKey(ch);
  const cell = getRowCellData(row, ch, store, allTasks, progress, nowMs);

  if (row.kind === 'currency') {
    const num = Number(cell.value || 0);
    const exact = formatExactNumber(num, ctx);
    const display = num > 0 ? exact : '—';
    const isSessionLoot = row.id === 'kina' && ch.kinaSource === 'session-loot' && num > 0;
    const isSessionAp = row.id === 'abyssPoints' && ch.abyssPointsSource === 'pvp-session' && num > 0;
    const sourceBadge = isSessionLoot
      ? `<span class="pill" style="margin-left:5px;font-size:0.6rem;padding:1px 4px;border-color:rgba(245,158,11,0.45);color:#fde68a;">${esc(t('Session', 'Session'))}</span>`
      : isSessionAp
        ? `<span class="pill" style="margin-left:5px;font-size:0.6rem;padding:1px 4px;border-color:rgba(244,63,94,0.45);color:#fda4af;">${esc(t('Session', 'Session'))}</span>`
        : '';
    const tooltip = num > 0
      ? (isSessionLoot
          ? `${ch.name} · ${t(row.de, row.en)}: ${exact} (${t('Session-Loot-Kinah — noch kein Wallet-Paket in dieser Sitzung, klicken für exakten Stand', 'Session loot Kinah — no exact wallet packet yet, click to enter wallet balance')})`
          : `${ch.name} · ${t(row.de, row.en)}: ${exact} (${t('Klicken zum Bearbeiten', 'Click to edit')})`)
      : `${ch.name} · ${t(row.de, row.en)}: ${t('Noch kein Wallet-Paket in dieser Sitzung erkannt — klicken zum Eintragen', 'No wallet packet observed in this session yet — click to enter balance')}`;
    return `
      <td class="a2-mtx-cell" data-mtx-cell data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(tooltip)}">
        <span class="a2-mtx-num-val ${num === 0 ? 'is-muted' : ''}">${esc(display)}</span>${sourceBadge}
        <button type="button" class="a2-mtx-edit-btn" data-mtx-edit data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(t('Bearbeiten', 'Edit'))}">✎</button>
      </td>
    `;
  }

  if (row.kind === 'location') {
    const loc = cell.value || '';
    const isServerFallback = ch.locationSource === 'server' && Boolean(loc);
    const locIcon = isServerFallback ? '🌐' : '📍';
    const locTitle = isServerFallback
      ? `${loc} (${t('Server-Kontext — aktualisiert sich automatisch bei Zonenwechsel im Spiel', 'Server context — auto-updates when entering a live zone in-game')})`
      : (loc || t('Standort setzen', 'Set location'));
    return `
      <td class="a2-mtx-cell" data-mtx-cell data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(locTitle)}">
        <div class="a2-mtx-loc-val ${!loc ? 'muted' : ''}">${loc ? `${locIcon} ${esc(loc)}` : `— ${esc(t('Unbekannt', 'Not set'))}`}</div>
        <button type="button" class="a2-mtx-edit-btn" data-mtx-edit data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(t('Standort ändern', 'Edit location'))}">✎</button>
      </td>
    `;
  }

  if (row.kind === 'odyle') {
    const cap = cell.cap;
    const observed = Boolean(cell.hasObservation);
    const timerHtml = !observed
      ? `<span data-odyle-timer>+15 ${esc(t('in', 'in'))} ${esc(formatShortDuration(cell.msToNext, ctx))} · ${esc(t('Stand eintragen', 'Click to set'))}</span>`
      : cell.isCapped
        ? `<span data-odyle-timer class="a2-odyle-warn">⚠ ${esc(t('-15 alle 3 Std.', '-15 every 3h'))}</span>`
        : `<span data-odyle-timer>+15 ${esc(t('in', 'in'))} ${esc(formatShortDuration(cell.msToNext, ctx))} · ${esc(t('Voll in', 'Full in'))} ${esc(formatShortDuration(cell.msToFull, ctx))}</span>`;
    const bonusPill = observed && cell.bonus > 0 ? `<span class="a2-odyle-bonus" title="${esc(t('Bonus-Überlauf (Tränke/Items)', 'Bonus overflow (potions/items)'))}">+${cell.bonus}</span>` : '';
    const bonusBar = observed && cell.bonus > 0 ? `<div class="a2-odyle-bar-bonus" style="width:${cell.bonusPct}%;"></div>` : '';
    const odTitle = observed
      ? t('Klicken: Odyle bearbeiten · Rechtsklick: −40 verbrauchen', 'Click: Edit Odyle · Right-click: Spend −40')
      : t('Noch kein Odyle-Stand erfasst — klicken um deinen aktuellen Stand einzutragen (Cap 560 Free / 840 Quai, danach automatischer +15/3h Tick)', 'No Odyle value observed yet — click to enter your current Odyle (Cap 560 Free / 840 Quai, then auto-ticks +15 every 3h)');

    return `
      <td class="a2-mtx-cell ${observed && cell.isCapped ? 'is-overcap' : ''}" data-mtx-cell data-odyle-cell="${esc(ckey)}" data-row-id="odyle" data-char-key="${esc(ckey)}" title="${esc(odTitle)}">
        <div class="a2-odyle-top">
          <span class="a2-odyle-nums">
            <span data-odyle-val class="${observed ? '' : 'is-muted'}">${observed ? cell.current : '—'}</span>
            <span class="cap">/ ${cap}</span>
          </span>
          ${bonusPill}
        </div>
        <div class="a2-odyle-bar-track">
          <div class="a2-odyle-bar-base ${observed && cell.isCapped ? 'is-capped' : ''}" data-odyle-base-bar style="width:${observed ? cell.basePct : 0}%;"></div>
          ${bonusBar}
        </div>
        <div class="a2-odyle-meta">
          ${timerHtml}
          <span class="a2-odyle-quick">
            <button type="button" class="a2-odyle-qbtn" data-odyle-delta="-40" data-char-key="${esc(ckey)}" title="${esc(t('40 Odyle verbrauchen', 'Spend 40 Odyle'))}">−40</button>
            <button type="button" class="a2-odyle-qbtn" data-odyle-delta="15" data-char-key="${esc(ckey)}" title="${esc(t('+15 Odyle hinzufügen', 'Add +15 Odyle'))}">+15</button>
          </span>
        </div>
        <button type="button" class="a2-mtx-edit-btn" data-mtx-edit data-row-id="odyle" data-char-key="${esc(ckey)}" title="${esc(t('Odyle bearbeiten', 'Edit Odyle'))}">✎</button>
      </td>
    `;
  }

  if (row.kind === 'corridor') {
    const done = cell.value >= cell.max;
    return `
      <td class="a2-mtx-cell ${done ? 'is-done' : ''}" data-mtx-cell data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(t('Linksklick: Umschalten · Rechtsklick: Zurücksetzen', 'Left-click: Toggle · Right-click: Clear'))}">
        <span class="a2-corr-pill ${done ? 'is-done' : ''}">
          <span>${done ? '✓' : '○'}</span>
          <span>${done ? esc(t('Erledigt', 'Cleared')) : esc(t('Offen', 'Open'))}</span>
        </span>
        <button type="button" class="a2-mtx-edit-btn" data-mtx-edit data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(t('Bearbeiten', 'Edit'))}">✎</button>
      </td>
    `;
  }

  // Entries & Keys counter cell
  const fillColor = cell.overcap
    ? 'linear-gradient(90deg, #dc2626 0%, #ef4444 100%)'
    : cell.value === 0
      ? '#22c55e'
      : 'linear-gradient(90deg, #6366f1 0%, #38bdf8 100%)';

  const statusBadge = cell.overcap
    ? `<span class="a2-cnt-badge is-overcap">${esc(t('Cap!', 'Cap!'))}</span>`
    : (cell.complete ? `<span class="a2-cnt-badge is-zero">✓</span>` : '');

  return `
    <td class="a2-mtx-cell ${cell.overcap ? 'is-overcap' : (cell.complete ? 'is-done' : '')}" data-mtx-cell data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(t('Linksklick: +1 · Rechtsklick: −1 · ✎: Exakt bearbeiten', 'Left-click: +1 · Right-click: −1 · ✎: Inline edit'))}">
      <div class="a2-cnt-top">
        <span class="a2-cnt-nums ${cell.overcap ? 'is-overcap' : (cell.complete ? 'is-zero' : '')}">${cell.value} <span style="opacity:0.55;font-weight:600;">/ ${cell.max}</span></span>
        ${statusBadge}
      </div>
      <div class="a2-cnt-bar">
        <div class="a2-cnt-fill" style="width:${cell.pct}%;background:${fillColor};"></div>
      </div>
      <button type="button" class="a2-mtx-edit-btn" data-mtx-edit data-row-id="${esc(row.id)}" data-char-key="${esc(ckey)}" title="${esc(t('Exakt bearbeiten', 'Edit exact count'))}">✎</button>
    </td>
  `;
}

// ==================== COLLAPSIBLE CUSTOM & ENDGAME TASKS ====================

function renderGroupedTaskList(ch, tasks, progress, cadenceLabel, cadenceAccent, ctx) {
  const t = getT(ctx);
  if (tasks.length === 0) return '';

  const doneCount = tasks.filter((tk) => Number(progress[`${ch.id}:${tk.id}`] || 0) >= Math.max(1, Number(tk.maxCount || 1))).length;
  const pct = Math.round((doneCount / tasks.length) * 100);

  const groups = CATEGORIES.map((cat) => ({
    cat,
    items: tasks.filter((tk) => normalizeCategory(tk) === cat.id)
  })).filter((g) => g.items.length > 0);

  return `
    <div style="margin-bottom:12px;">
      <div class="flex-between" style="margin-bottom:7px;">
        <div class="flex" style="gap:8px;">
          <span style="width:8px;height:8px;border-radius:50%;background:${cadenceAccent};box-shadow:0 0 8px ${cadenceAccent};"></span>
          <strong style="font-size:0.88rem;">${cadenceLabel}</strong>
          <span class="mono badge" style="background:${cadenceAccent}1c;color:${cadenceAccent};border-color:${cadenceAccent}55;">${doneCount}/${tasks.length} (${pct}%)</span>
        </div>
        <div class="progress-bar" style="width:120px;height:5px;">
          <div class="progress-fill" style="width:${pct}%;background:${pct === 100 ? '#22c55e' : cadenceAccent};"></div>
        </div>
      </div>
      <div class="stack" style="gap:8px;">
        ${groups.map(({ cat, items }) => {
          const gDone = items.filter((tk) => Number(progress[`${ch.id}:${tk.id}`] || 0) >= Math.max(1, Number(tk.maxCount || 1))).length;
          return `
            <div class="cl-category-group" style="border-left:3px solid ${cat.color};padding:8px 10px;">
              <div class="flex-between" style="margin-bottom:6px;">
                <div class="flex" style="gap:6px;">
                  <span>${cat.icon}</span>
                  <strong style="font-size:0.8rem;color:${cat.color};">${t(cat.de, cat.en)}</strong>
                  <span class="mono muted" style="font-size:0.71rem;">${gDone}/${items.length}</span>
                </div>
              </div>
              <div class="stack" style="gap:4px;">
                ${items.map((tk) => {
                  const max = Math.max(1, Number(tk.maxCount || 1));
                  const cur = Number(progress[`${ch.id}:${tk.id}`] || 0);
                  const complete = cur >= max;
                  const rewards = extractRewardBadges(tk, ctx);
                  return `
                    <div class="cl-task-row ${complete ? 'is-complete' : ''}" style="padding:6px 8px;">
                      <div data-cl-toggle data-cl-char-id="${esc(ch.id)}" data-cl-task-id="${esc(tk.id)}" style="display:flex;align-items:center;gap:9px;flex:1;min-width:0;cursor:pointer;">
                        <span class="mono" style="display:inline-flex;align-items:center;justify-content:center;width:22px;height:22px;border-radius:6px;font-size:0.75rem;font-weight:800;flex-shrink:0;background:${complete ? '#22c55e' : 'rgba(148,163,184,0.14)'};color:${complete ? '#06120b' : '#f1f5f9'};border:1px solid ${complete ? '#4ade80' : 'rgba(148,163,184,0.28)'};">
                          ${complete ? '✓' : cur}
                        </span>
                        <div style="min-width:0;flex:1;">
                          <div style="font-size:0.82rem;font-weight:600;${complete ? 'text-decoration:line-through;opacity:0.62;' : ''}">${esc(tk.title)}</div>
                          <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;margin-top:2px;">
                            ${tk.notes ? `<span class="muted" style="font-size:0.7rem;">${esc(tk.notes)}</span>` : ''}
                            ${rewards.map((rw) => `<span class="pill" style="font-size:0.63rem;padding:1px 5px;border-color:rgba(250,204,21,0.32);color:#fde68a;">${esc(rw)}</span>`).join('')}
                          </div>
                        </div>
                      </div>
                      <div class="flex" style="gap:4px;flex-shrink:0;">
                        <button type="button" class="btn btn-xs mono ${complete ? 'btn-success' : ''}" data-cl-toggle data-cl-char-id="${esc(ch.id)}" data-cl-task-id="${esc(tk.id)}">${cur}/${max}</button>
                        <button type="button" class="btn btn-ghost btn-xs" data-delete-task="${esc(tk.id)}" title="${esc(t('Aufgabe löschen', 'Delete task'))}" style="opacity:0.6;">🗑</button>
                      </div>
                    </div>`;
                }).join('')}
              </div>
            </div>`;
        }).join('')}
      </div>
    </div>
  `;
}

function renderCustomEndgameDrawer(characters, allTasks, progress, ctx) {
  const t = getT(ctx);
  if (!ui.customCharId || !characters.some((c) => c.id === ui.customCharId)) {
    ui.customCharId = (characters.find((c) => c.isActive) || characters[0])?.id || null;
  }
  const activeCh = characters.find((c) => c.id === ui.customCharId) || characters[0] || null;

  const dailyAll = allTasks.filter((x) => String(x.cadence || '').toLowerCase() === 'daily');
  const weeklyAll = allTasks.filter((x) => String(x.cadence || '').toLowerCase() === 'weekly');
  const countDone = (list) => activeCh
    ? list.filter((tk) => Number(progress[`${activeCh.id}:${tk.id}`] || 0) >= Math.max(1, Number(tk.maxCount || 1))).length
    : 0;

  const dailyDone = countDone(dailyAll);
  const weeklyDone = countDone(weeklyAll);

  const filterTasks = (cadence) => allTasks.filter((tk) => {
    if (String(tk.cadence || '').toLowerCase() !== cadence) return false;
    if (ui.categoryFilter !== 'all' && normalizeCategory(tk) !== ui.categoryFilter) return false;
    return true;
  });

  const dailyTasks = ui.cadenceFilter === 'weekly' ? [] : filterTasks('daily');
  const weeklyTasks = ui.cadenceFilter === 'daily' ? [] : filterTasks('weekly');

  return `
    <div class="card" style="padding:12px 14px;">
      <div class="a2-mtx-drawer-head" data-toggle-custom-drawer>
        <div class="flex" style="gap:9px;flex-wrap:wrap;">
          <span style="font-size:0.85rem;color:var(--accent);">${ui.customDrawerOpen ? '▾' : '▸'}</span>
          <strong style="font-size:0.9rem;">${esc(t('Eigene & Endgame-Aufgaben', 'Custom & Endgame Tasks'))}</strong>
          <span class="pill mono" style="font-size:0.71rem;border-color:rgba(56,189,248,0.35);color:#7dd3fc;">☀ Daily ${dailyDone}/${dailyAll.length}</span>
          <span class="pill mono" style="font-size:0.71rem;border-color:rgba(192,132,252,0.35);color:#d8b4fe;">📅 Weekly ${weeklyDone}/${weeklyAll.length}</span>
        </div>
        <div class="flex" style="gap:6px;" onclick="event.stopPropagation()">
          <button type="button" class="btn btn-xs btn-primary" data-toggle-add-task>+ ${esc(t('Eigene Aufgabe', 'Add Custom Task'))}</button>
          <button type="button" class="btn btn-xs btn-ghost" data-toggle-custom-drawer>${ui.customDrawerOpen ? esc(t('Einklappen', 'Collapse')) : esc(t('Aufklappen', 'Expand'))}</button>
        </div>
      </div>

      ${ui.showAddTaskForm ? `
        <form data-add-task-form style="margin-top:12px;padding:12px;border-radius:10px;background:rgba(8,12,22,0.75);border:1px solid rgba(var(--accent-rgb,129,140,248),0.45);">
          <div class="flex-between" style="margin-bottom:9px;">
            <strong style="font-size:0.86rem;">+ ${esc(t('Neue Checklisten-Aufgabe hinzufügen', 'Add Custom Checklist Task'))}</strong>
            <button type="button" class="btn btn-ghost btn-xs" data-toggle-add-task>✕</button>
          </div>
          <div class="grid-3" style="margin-bottom:9px;">
            <div class="form-group">
              <label class="form-label">${esc(t('Titel', 'Task Title'))} *</label>
              <input class="input" name="title" required placeholder="${esc(t('z.B. Abyssal Forge: Ludra Clear', 'e.g. Abyssal Forge: Ludra Clear'))}" />
            </div>
            <div class="form-group">
              <label class="form-label">${esc(t('Rhythmus', 'Cadence'))}</label>
              <select class="select" name="cadence">
                <option value="daily">${esc(t('Täglich (Daily)', 'Daily'))}</option>
                <option value="weekly">${esc(t('Wöchentlich (Weekly)', 'Weekly'))}</option>
              </select>
            </div>
            <div class="form-group">
              <label class="form-label">${esc(t('Kategorie', 'Category'))}</label>
              <select class="select" name="category">
                ${CATEGORIES.map((c) => `<option value="${esc(c.id)}">${esc(t(c.de, c.en))}</option>`).join('')}
              </select>
            </div>
          </div>
          <div style="display:grid;grid-template-columns:120px 1fr auto;gap:9px;align-items:end;">
            <div class="form-group">
              <label class="form-label">${esc(t('Ziel-Anzahl', 'Max Count'))}</label>
              <input class="input mono" name="maxCount" type="number" min="1" max="30" value="1" />
            </div>
            <div class="form-group">
              <label class="form-label">${esc(t('Belohnung / Notiz', 'Reward / Notes'))}</label>
              <input class="input" name="notes" placeholder="${esc(t('z.B. Kinah, Empyrean Traces, AP…', 'e.g. Kinah, Empyrean Traces, AP…'))}" />
            </div>
            <button type="submit" class="btn btn-primary btn-sm">💾 ${esc(t('Speichern', 'Save Task'))}</button>
          </div>
        </form>` : ''}

      ${ui.customDrawerOpen ? `
        <div style="margin-top:12px;padding-top:10px;border-top:1px solid var(--border-subtle);">
          <div class="flex-between flex-wrap" style="gap:8px;margin-bottom:10px;">
            <div class="flex-wrap" style="gap:5px;">
              ${characters.map((ch) => {
                const col = getClassColor(ctx, ch.className);
                const sel = activeCh && activeCh.id === ch.id;
                return `
                  <button type="button" class="btn btn-xs ${sel ? 'btn-primary' : ''}" data-custom-char="${esc(ch.id)}" style="${sel ? '' : `border-color:${col}55;`}">
                    ${renderClassImg(ctx, ch.className, 14)}
                    <span>${esc(ch.name)}</span>
                  </button>`;
              }).join('')}
            </div>
            <div class="flex-wrap" style="gap:6px;">
              <div class="tabs">
                <button type="button" class="tab-btn ${ui.cadenceFilter === 'all' ? 'active' : ''}" data-cl-cadence="all">${esc(t('Alle', 'All'))}</button>
                <button type="button" class="tab-btn ${ui.cadenceFilter === 'daily' ? 'active' : ''}" data-cl-cadence="daily">☀ Daily</button>
                <button type="button" class="tab-btn ${ui.cadenceFilter === 'weekly' ? 'active' : ''}" data-cl-cadence="weekly">📅 Weekly</button>
              </div>
              <button type="button" class="btn btn-xs" data-cl-reset="daily">↻ ${esc(t('Daily Reset', 'Reset Daily'))}</button>
              <button type="button" class="btn btn-xs" data-cl-reset="weekly">↻ ${esc(t('Weekly Reset', 'Reset Weekly'))}</button>
            </div>
          </div>

          <div class="flex-wrap" style="gap:5px;margin-bottom:10px;">
            <button type="button" class="pill-btn ${ui.categoryFilter === 'all' ? 'active' : ''}" data-cl-cat="all">${esc(t('Alle Kategorien', 'All Categories'))}</button>
            ${CATEGORIES.map((cat) => `
              <button type="button" class="pill-btn ${ui.categoryFilter === cat.id ? 'active' : ''}" data-cl-cat="${esc(cat.id)}" style="${ui.categoryFilter === cat.id ? `border-color:${cat.color};` : ''}">
                ${cat.icon} ${esc(t(cat.de, cat.en))}
              </button>`).join('')}
          </div>

          ${activeCh
            ? `<div class="${ui.cadenceFilter === 'all' ? 'grid-2' : ''}" style="gap:14px;align-items:start;">
                 ${dailyTasks.length > 0 ? renderGroupedTaskList(activeCh, dailyTasks, progress, `☀ ${t('Tägliche Aufgaben', 'Daily Checklist')}`, '#38bdf8', ctx) : ''}
                 ${weeklyTasks.length > 0 ? renderGroupedTaskList(activeCh, weeklyTasks, progress, `📅 ${t('Wöchentliche Aufgaben', 'Weekly Checklist')}`, '#c084fc', ctx) : ''}
               </div>`
            : `<div class="empty-state">${esc(t('Noch kein Charakter vorhanden.', 'No characters available yet.'))}</div>`}
        </div>` : ''}
    </div>
  `;
}

// ==================== INLINE MODALS (EDIT CELL / ADD CHAR / SETTINGS) ====================

function findRowDef(rowId) {
  for (const grp of MATRIX_GROUPS) {
    const r = grp.rows.find((x) => x.id === rowId);
    if (r) return r;
  }
  return null;
}

function renderActiveModal(characters, store, allTasks, progress, nowMs, ctx) {
  const m = ui.modal;
  if (!m) return '';
  const t = getT(ctx);

  if (m.type === 'addChar') {
    const defServer = ctx.state?.myCharacter?.serverName || ctx.state?.settings?.defaultServer || 'Lumiel';
    const defRegion = String(ctx.state?.settings?.defaultRegion || 'eu').toLowerCase();
    return `
      <div class="a2-mtx-modal-backdrop" data-modal-backdrop>
        <div class="a2-mtx-modal" data-matrix-modal style="max-width:480px;">
          <div class="flex-between" style="margin-bottom:12px;">
            <strong style="font-size:0.96rem;">+ ${esc(t('Account-Charaktere verwalten', 'Add / Manage Account Characters'))}</strong>
            <button type="button" class="btn btn-ghost btn-xs" data-close-modal>✕</button>
          </div>
          ${characters.length > 0 ? `
            <div style="margin-bottom:12px;padding-bottom:12px;border-bottom:1px solid var(--border-subtle);">
              <div class="form-label" style="margin-bottom:6px;">
                ${esc(t('Meine Account-Charaktere', 'My Account Characters'))} (${characters.length})
              </div>
              <div class="a2-mtx-manage-list">
                ${characters.map((ch) => {
                  const ck = charStoreKey(ch);
                  const meta = [ch.className, ch.server, ch.level > 0 ? `Lv.${ch.level}` : ''].filter(Boolean).join(' · ');
                  return `
                    <div class="a2-mtx-manage-row">
                      <div class="flex" style="gap:8px;min-width:0;align-items:center;">
                        ${renderClassImg(ctx, ch.className, 20)}
                        <div style="min-width:0;">
                          <div style="font-size:0.82rem;font-weight:700;display:flex;align-items:center;gap:6px;">
                            <span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">${esc(ch.name)}</span>
                            ${ch.isActive ? `<span class="a2-mtx-live-dot" title="${esc(t('Aktiver Charakter', 'Active Character'))}"></span>` : ''}
                          </div>
                          ${meta ? `<div class="muted" style="font-size:0.68rem;">${esc(meta)}</div>` : ''}
                        </div>
                      </div>
                      <button type="button" class="btn btn-xs btn-ghost" data-remove-char="${esc(ck)}"
                        style="color:#fca5a5;border-color:rgba(239,68,68,0.35);flex-shrink:0;"
                        title="${esc(t(`${ch.name} aus Account-Charakteren entfernen`, `Remove ${ch.name} from My Account Characters`))}">
                        🗑 ${esc(t('Entfernen', 'Remove'))}
                      </button>
                    </div>`;
                }).join('')}
              </div>
            </div>
          ` : ''}
          <form data-add-char-form class="stack" style="gap:10px;">
            <div class="form-group">
              <label class="form-label">${esc(t('Neuer Charakter (Name)', 'Add Character (Name)'))} *</label>
              <input class="input" name="name" required minlength="2" maxlength="24" autofocus placeholder="${esc(t('z.B. Dein Twink-Name', 'e.g. Your alt name'))}" />
            </div>
            <div class="grid-2" style="gap:10px;">
              <div class="form-group">
                <label class="form-label">${esc(t('Klasse', 'Class'))}</label>
                <select class="select" name="className">
                  ${AION2_CLASSES.map((c) => `<option value="${esc(c)}">${esc(c)}</option>`).join('')}
                </select>
              </div>
              <div class="form-group">
                <label class="form-label">${esc(t('Level', 'Level'))}</label>
                <input class="input mono" name="level" type="number" min="1" max="80" value="45" />
              </div>
            </div>
            <div class="grid-2" style="gap:10px;">
              <div class="form-group">
                <label class="form-label">${esc(t('Server', 'Server'))}</label>
                <input class="input" name="server" value="${esc(defServer)}" />
              </div>
              <div class="form-group">
                <label class="form-label">${esc(t('Region', 'Region'))}</label>
                <select class="select" name="region">
                  ${['eu', 'nae', 'naw', 'la', 'as', 'kr', 'tw'].map((r) => `<option value="${r}" ${r === defRegion ? 'selected' : ''}>${r.toUpperCase()}</option>`).join('')}
                </select>
              </div>
            </div>
            <div class="form-group">
              <label class="form-label">${esc(t('Aktueller Standort (optional)', 'Current Location (optional)'))}</label>
              <input class="input" name="location" list="a2-zone-list" placeholder="${esc(t('z.B. Reshanta (Lower), Pandaemonium…', 'e.g. Reshanta (Lower), Pandaemonium…'))}" />
              <datalist id="a2-zone-list">
                ${AION2_ZONES.map((z) => `<option value="${esc(z)}"></option>`).join('')}
              </datalist>
            </div>
            <div class="flex-between" style="margin-top:6px;">
              <button type="button" class="btn btn-ghost btn-sm" data-close-modal>${esc(t('Schließen', 'Close'))}</button>
              <button type="submit" class="btn btn-primary btn-sm">✓ ${esc(t('Charakter hinzufügen', 'Add Character'))}</button>
            </div>
          </form>
        </div>
      </div>
    `;
  }

  if (m.type === 'settings') {
    const cap = Number(store.settings?.odyleCap || 840);
    const vg = store.settings?.visibleGroups || {};
    const hiddenChars = store.settings?.hiddenChars || {};
    return `
      <div class="a2-mtx-modal-backdrop" data-modal-backdrop>
        <div class="a2-mtx-modal" data-matrix-modal style="max-width:480px;">
          <div class="flex-between" style="margin-bottom:12px;">
            <strong style="font-size:0.96rem;">⚙ ${esc(t('Checklisten-Matrix Einstellungen', 'Checklist Matrix Settings'))}</strong>
            <button type="button" class="btn btn-ghost btn-xs" data-close-modal>✕</button>
          </div>
          <div class="stack" style="gap:12px;">
            <div>
              <div class="form-label" style="margin-bottom:6px;">${esc(t('Odyle-Energie Basis-Cap', 'Odyle Energy Base Cap'))}</div>
              <div class="flex" style="gap:8px;">
                <button type="button" class="btn btn-sm ${cap === 840 ? 'btn-primary' : ''}" data-set-odyle-cap="840">840 (${esc(t('Quai / Abo', 'Quai / Membership'))})</button>
                <button type="button" class="btn btn-sm ${cap === 560 ? 'btn-primary' : ''}" data-set-odyle-cap="560">560 (${esc(t('Standard', 'Free Tier'))})</button>
              </div>
            </div>

            <div>
              <div class="form-label" style="margin-bottom:6px;">${esc(t('Sichtbare Zeilen-Gruppen', 'Visible Row Groups'))}</div>
              <div class="flex-wrap" style="gap:6px;">
                ${MATRIX_GROUPS.map((g) => {
                  const on = vg[g.id] !== false;
                  return `<button type="button" class="pill-btn ${on ? 'active' : ''}" data-toggle-group="${esc(g.id)}" style="${on ? `border-color:${g.accent};` : 'opacity:0.55;'}">${on ? '✓' : '○'} ${esc(t(g.de, g.en))}</button>`;
                }).join('')}
              </div>
            </div>

            ${characters.length > 1 ? `
              <div>
                <div class="form-label" style="margin-bottom:6px;">${esc(t('Charakter-Spalten', 'Character Columns'))}</div>
                <div class="flex-wrap" style="gap:6px;">
                  ${characters.map((ch) => {
                    const ck = charStoreKey(ch);
                    const vis = !hiddenChars[ck];
                    return `
                      <button type="button" class="pill-btn ${vis ? 'active' : ''}" data-toggle-char-col="${esc(ck)}" style="${vis ? '' : 'opacity:0.5;'}">
                        ${renderClassImg(ctx, ch.className, 14)} ${esc(ch.name)} ${vis ? '✓' : ''}
                      </button>`;
                  }).join('')}
                </div>
              </div>` : ''}

            <div style="padding-top:10px;border-top:1px solid var(--border-subtle);display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:8px;">
              <div class="flex" style="gap:6px;">
                <button type="button" class="btn btn-xs" data-cl-reset="daily">↻ ${esc(t('Daily Reset', 'Reset Daily'))}</button>
                <button type="button" class="btn btn-xs" data-cl-reset="weekly">↻ ${esc(t('Weekly Reset', 'Reset Weekly'))}</button>
              </div>
              <button type="button" class="btn btn-primary btn-sm" data-close-modal>${esc(t('Fertig', 'Done'))}</button>
            </div>
          </div>
        </div>
      </div>
    `;
  }

  if (m.type === 'edit') {
    const ch = characters.find((c) => charStoreKey(c) === m.charKey);
    const row = findRowDef(m.rowId);
    if (!ch || !row) return '';
    const cell = getRowCellData(row, ch, store, allTasks, progress, nowMs);

    if (row.kind === 'currency') {
      const cur = Number(cell.value || 0);
      return `
        <div class="a2-mtx-modal-backdrop" data-modal-backdrop>
          <div class="a2-mtx-modal" data-matrix-modal>
            <div class="flex-between" style="margin-bottom:10px;">
              <div class="flex" style="gap:8px;">
                ${renderRowIcon(row.icon, 24)}
                <div>
                  <strong style="font-size:0.92rem;">${esc(t(row.de, row.en))}</strong>
                  <div class="muted" style="font-size:0.74rem;">${esc(ch.name)}</div>
                </div>
              </div>
              <button type="button" class="btn btn-ghost btn-xs" data-close-modal>✕</button>
            </div>
            <form data-edit-cell-form class="stack" style="gap:10px;">
              <input type="hidden" name="rowId" value="${esc(row.id)}" />
              <input type="hidden" name="charKey" value="${esc(m.charKey)}" />
              <div class="form-group">
                <label class="form-label">${esc(t('Aktueller Stand', 'Current Amount'))}</label>
                <input class="input mono" name="value" type="number" min="0" step="1" value="${cur}" autofocus />
              </div>
              <div class="a2-mtx-quick-chips">
                ${row.id === 'abyssPoints'
                  ? [10000, 50000, 100000, -10000].map((d) => `<button type="button" class="btn btn-xs mono" data-modal-nudge="${d}">${d > 0 ? `+${d / 1000}K` : `${d / 1000}K`}</button>`).join('')
                  : [100000, 1000000, 10000000, -1000000].map((d) => `<button type="button" class="btn btn-xs mono" data-modal-nudge="${d}">${d > 0 ? `+${d >= 1000000 ? `${d / 1000000}M` : `${d / 1000}K`}` : `${d / 1000000}M`}</button>`).join('')}
                <button type="button" class="btn btn-xs btn-ghost mono" data-modal-set="0">0</button>
              </div>
              <div class="flex-between" style="margin-top:6px;">
                <button type="button" class="btn btn-ghost btn-sm" data-close-modal>${esc(t('Abbrechen', 'Cancel'))}</button>
                <button type="submit" class="btn btn-primary btn-sm">💾 ${esc(t('Speichern', 'Save'))}</button>
              </div>
            </form>
          </div>
        </div>
      `;
    }

    if (row.kind === 'location') {
      return `
        <div class="a2-mtx-modal-backdrop" data-modal-backdrop>
          <div class="a2-mtx-modal" data-matrix-modal>
            <div class="flex-between" style="margin-bottom:10px;">
              <div class="flex" style="gap:8px;">
                ${renderRowIcon(row.icon, 24)}
                <div>
                  <strong style="font-size:0.92rem;">${esc(t('Standort bearbeiten', 'Edit Location'))}</strong>
                  <div class="muted" style="font-size:0.74rem;">${esc(ch.name)}</div>
                </div>
              </div>
              <button type="button" class="btn btn-ghost btn-xs" data-close-modal>✕</button>
            </div>
            <form data-edit-cell-form class="stack" style="gap:10px;">
              <input type="hidden" name="rowId" value="location" />
              <input type="hidden" name="charKey" value="${esc(m.charKey)}" />
              <div class="form-group">
                <label class="form-label">${esc(t('Zone / Gebiet', 'Zone / Area'))}</label>
                <input class="input" name="value" value="${esc(cell.value || '')}" autofocus placeholder="${esc(t('z.B. Reshanta (Lower)', 'e.g. Reshanta (Lower)'))}" />
              </div>
              <div class="a2-mtx-quick-chips">
                ${AION2_ZONES.slice(0, 10).map((z) => `<button type="button" class="btn btn-xs" data-modal-set-text="${esc(z)}">${esc(z)}</button>`).join('')}
              </div>
              <div class="flex-between" style="margin-top:6px;">
                <button type="button" class="btn btn-ghost btn-sm" data-close-modal>${esc(t('Abbrechen', 'Cancel'))}</button>
                <button type="submit" class="btn btn-primary btn-sm">💾 ${esc(t('Speichern', 'Save'))}</button>
              </div>
            </form>
          </div>
        </div>
      `;
    }

    if (row.kind === 'odyle') {
      return `
        <div class="a2-mtx-modal-backdrop" data-modal-backdrop>
          <div class="a2-mtx-modal" data-matrix-modal>
            <div class="flex-between" style="margin-bottom:10px;">
              <div class="flex" style="gap:8px;">
                ${renderRowIcon('odyle', 24)}
                <div>
                  <strong style="font-size:0.92rem;">${esc(t('Odyle-Energie', 'Odyle Energy'))}</strong>
                  <div class="muted" style="font-size:0.74rem;">${esc(ch.name)} · ${esc(t('+15 alle 3 Std.', '+15 every 3h'))}</div>
                </div>
              </div>
              <button type="button" class="btn btn-ghost btn-xs" data-close-modal>✕</button>
            </div>
            <form data-edit-cell-form class="stack" style="gap:10px;">
              <input type="hidden" name="rowId" value="odyle" />
              <input type="hidden" name="charKey" value="${esc(m.charKey)}" />
              <div class="grid-2" style="gap:10px;">
                <div class="form-group">
                  <label class="form-label">${esc(t('Basis-Odyle', 'Base Odyle'))} (0 – ${cell.cap})</label>
                  <input class="input mono" name="value" type="number" min="0" max="${cell.cap}" value="${cell.current}" autofocus />
                </div>
                <div class="form-group">
                  <label class="form-label" style="color:#7dd3fc;">${esc(t('Bonus-Überlauf (+)', 'Bonus Overflow (+)'))}</label>
                  <input class="input mono" name="bonus" type="number" min="0" max="2000" value="${cell.bonus}" />
                </div>
              </div>
              <div class="a2-mtx-quick-chips">
                <button type="button" class="btn btn-xs mono" data-modal-nudge="-80">−80</button>
                <button type="button" class="btn btn-xs mono" data-modal-nudge="-40">−40</button>
                <button type="button" class="btn btn-xs mono" data-modal-nudge="15">+15</button>
                <button type="button" class="btn btn-xs mono" data-modal-nudge="40">+40</button>
                <button type="button" class="btn btn-xs mono" data-modal-set="${cell.cap}">Cap (${cell.cap})</button>
                <button type="button" class="btn btn-xs mono" data-modal-set-bonus="350" style="border-color:rgba(56,189,248,0.45);color:#7dd3fc;">+350 Bonus</button>
                <button type="button" class="btn btn-xs btn-ghost mono" data-modal-set="0">0</button>
              </div>
              <div class="flex-between" style="margin-top:6px;">
                <button type="button" class="btn btn-ghost btn-sm" data-close-modal>${esc(t('Abbrechen', 'Cancel'))}</button>
                <button type="submit" class="btn btn-primary btn-sm">💾 ${esc(t('Speichern', 'Save'))}</button>
              </div>
            </form>
          </div>
        </div>
      `;
    }

    // Counter / Corridor inline edit modal
    return `
      <div class="a2-mtx-modal-backdrop" data-modal-backdrop>
        <div class="a2-mtx-modal" data-matrix-modal>
          <div class="flex-between" style="margin-bottom:10px;">
            <div class="flex" style="gap:8px;">
              ${renderRowIcon(row.icon, 24)}
              <div>
                <strong style="font-size:0.92rem;">${esc(t(row.de, row.en))}</strong>
                <div class="muted" style="font-size:0.74rem;">${esc(ch.name)} · ${esc(t(row.subDe, row.subEn))}</div>
              </div>
            </div>
            <button type="button" class="btn btn-ghost btn-xs" data-close-modal>✕</button>
          </div>
          <form data-edit-cell-form class="stack" style="gap:10px;">
            <input type="hidden" name="rowId" value="${esc(row.id)}" />
            <input type="hidden" name="charKey" value="${esc(m.charKey)}" />
            <div class="grid-2" style="gap:10px;">
              <div class="form-group">
                <label class="form-label">${esc(t('Aktuell', 'Current'))}</label>
                <input class="input mono" name="value" type="number" min="0" max="99" value="${cell.value}" autofocus />
              </div>
              <div class="form-group">
                <label class="form-label">${esc(t('Maximum', 'Max Cap'))}</label>
                <input class="input mono" name="max" type="number" min="1" max="99" value="${cell.max}" />
              </div>
            </div>
            <div class="a2-mtx-quick-chips">
              <button type="button" class="btn btn-xs mono" data-modal-set="0">0</button>
              <button type="button" class="btn btn-xs mono" data-modal-nudge="-1">−1</button>
              <button type="button" class="btn btn-xs mono" data-modal-nudge="1">+1</button>
              ${cell.max >= 5 ? `<button type="button" class="btn btn-xs mono" data-modal-nudge="2">+2</button>` : ''}
              <button type="button" class="btn btn-xs mono" data-modal-set="${cell.max}">Max (${cell.max})</button>
            </div>
            <div class="flex-between" style="margin-top:6px;">
              <button type="button" class="btn btn-ghost btn-sm" data-close-modal>${esc(t('Abbrechen', 'Cancel'))}</button>
              <button type="submit" class="btn btn-primary btn-sm">💾 ${esc(t('Speichern', 'Save'))}</button>
            </div>
          </form>
        </div>
      </div>
    `;
  }

  return '';
}

// ==================== MAIN DRAW ====================

function draw(container, ctx) {
  ensureMatrixStyles();

  const t = getT(ctx);
  const store = loadMatrixStore();
  const cl = ctx.state?.checklists || { characters: [], tasks: [], progress: {} };
  const allTasks = Array.isArray(cl.tasks) ? cl.tasks : [];
  const progress = cl.progress || {};
  const { characters } = resolveAccountCharacters(ctx);
  const hiddenChars = store.settings?.hiddenChars || {};
  const visibleChars = characters.filter((c) => !hiddenChars[charStoreKey(c)]);
  const effectiveChars = visibleChars.length > 0 ? visibleChars : characters;

  const nowMs = Date.now();
  const dailyCountdown = formatDailyHms(computeNextDailyResetMs(cl) - nowMs);
  const weeklyCountdown = formatWeeklyDHm(computeNextWeeklyResetMs(cl) - nowMs);

  const npcapLive = Boolean(ctx.state?.combat?.mode === 'npcap' && ctx.state?.combat?.active);
  const clLiveCount = Number.isFinite(Number(cl.liveTrackedCount))
    ? Number(cl.liveTrackedCount)
    : Object.values(progress).filter((v) => Number(v) > 0).length;
  const clLastSyncStr = (() => {
    const iso = cl.lastLiveSyncUtc || cl.lastAutoTrackedUtc || '';
    const ms = iso ? Date.parse(iso) : NaN;
    if (!Number.isFinite(ms)) return '';
    try {
      return new Date(ms).toLocaleTimeString(getLang(ctx) === 'en' ? 'en-US' : 'de-DE', {
        hour: '2-digit',
        minute: '2-digit'
      });
    } catch {
      return '';
    }
  })();
  const clHasLive = npcapLive || clLiveCount > 0;

  // Build visible groups & apply Completed filter (Show | Hide | Group)
  const vg = store.settings?.visibleGroups || {};
  const groupedCompletedRows = [];
  let hiddenCompletedCount = 0;

  const renderedGroupsHtml = MATRIX_GROUPS
    .filter((grp) => vg[grp.id] !== false)
    .map((grp) => {
      const keptRows = [];
      for (const row of grp.rows) {
        const isDoneRow = isRowCompletedForFilter(row, effectiveChars, store, allTasks, progress, nowMs);
        if (ui.completedMode === 'hide' && isDoneRow) {
          hiddenCompletedCount++;
          continue;
        }
        if (ui.completedMode === 'group' && isDoneRow) {
          groupedCompletedRows.push(row);
          continue;
        }
        keptRows.push(row);
      }

      if (keptRows.length === 0) return '';

      return `
        <tr class="a2-mtx-group-row">
          <td class="a2-mtx-sticky">
            <span class="a2-mtx-group-title" style="color:${grp.accent};">
              <span class="a2-mtx-group-bar" style="background:${grp.accent};"></span>
              ${esc(t(grp.de, grp.en))}
            </span>
          </td>
          ${effectiveChars.map(() => '<td></td>').join('')}
        </tr>
        ${keptRows.map((row) => `
          <tr class="a2-mtx-row">
            ${renderRowLabelCell(row, effectiveChars, store, allTasks, progress, nowMs, ctx)}
            ${effectiveChars.map((ch) => renderMatrixCell(row, ch, store, allTasks, progress, nowMs, ctx)).join('')}
          </tr>
        `).join('')}
      `;
    })
    .join('');

  const groupedCompletedSectionHtml = ui.completedMode === 'group' && groupedCompletedRows.length > 0
    ? `
      <tr class="a2-mtx-group-row" style="cursor:pointer;" data-toggle-completed-group>
        <td class="a2-mtx-sticky">
          <span class="a2-mtx-group-title" style="color:#4ade80;">
            <span class="a2-mtx-group-bar" style="background:#22c55e;"></span>
            ${ui.completedGroupOpen ? '▾' : '▸'} ${esc(t('ERLEDIGT', 'COMPLETED'))} (${groupedCompletedRows.length})
          </span>
        </td>
        ${effectiveChars.map(() => '<td></td>').join('')}
      </tr>
      ${ui.completedGroupOpen
        ? groupedCompletedRows.map((row) => `
            <tr class="a2-mtx-row" style="opacity:0.78;">
              ${renderRowLabelCell(row, effectiveChars, store, allTasks, progress, nowMs, ctx)}
              ${effectiveChars.map((ch) => renderMatrixCell(row, ch, store, allTasks, progress, nowMs, ctx)).join('')}
            </tr>
          `).join('')
        : ''}
    `
    : '';

  container.innerHTML = `
    <div data-checklists-root>
      <!-- Top Command Bar -->
      <div class="a2-mtx-topbar">
        <div class="a2-mtx-topbar-left">
          <div class="a2-mtx-seg-wrap">
            <span class="a2-mtx-seg-label">${esc(t('Erledigt', 'Completed'))}</span>
            <div class="a2-mtx-seg" role="group">
              <button type="button" class="${ui.completedMode === 'show' ? 'active' : ''}" data-completed-mode="show">${esc(t('Anzeigen', 'Show'))}</button>
              <button type="button" class="${ui.completedMode === 'hide' ? 'active' : ''}" data-completed-mode="hide">${esc(t('Ausblenden', 'Hide'))}${hiddenCompletedCount > 0 ? ` (${hiddenCompletedCount})` : ''}</button>
              <button type="button" class="${ui.completedMode === 'group' ? 'active' : ''}" data-completed-mode="group">${esc(t('Gruppieren', 'Group'))}</button>
            </div>
          </div>

          <div class="a2-mtx-reset-pill is-daily" title="${esc(t('Täglicher Reset: 07:00 UTC', 'Daily Reset: 07:00 UTC'))}">
            <span class="k">☀ ${esc(t('Daily', 'Daily'))}</span>
            <span class="v" data-cl-daily-reset>${dailyCountdown}</span>
          </div>

          <div class="a2-mtx-reset-pill is-weekly" title="${esc(t('Wöchentlicher Reset: Mittwoch 07:00 UTC', 'Weekly Reset: Wednesday 07:00 UTC'))}">
            <span class="k">📅 ${esc(t('Weekly', 'Weekly'))}</span>
            <span class="v" data-cl-weekly-reset>${weeklyCountdown}</span>
          </div>
        </div>

        <div class="a2-mtx-topbar-right">
          <span class="live-npcap-sync-pill ${clHasLive ? '' : 'is-idle'}" title="${esc(t('Synchronisiert Dungeons, Abyss, Arena, Bosse & Odyle 1:1 live über Npcap', 'Auto-syncs Dungeons, Abyss, Arena, Bosses & Odyle 1:1 live via Npcap'))}">
            <span class="dot ${clHasLive ? 'dot-online live-pulse' : 'dot-online'}" style="width:6px;height:6px;"></span>
            <span>📡 ${esc(t('Live Npcap Sync', 'Live Npcap Sync'))}<span class="mono">${clLiveCount > 0 ? ` · ${clLiveCount}` : ''}${clLastSyncStr ? ` · ${esc(clLastSyncStr)}` : ''}</span></span>
          </span>

          <button type="button" class="btn btn-sm btn-primary" data-open-add-char>+ ${esc(t('Charaktere verwalten', 'Add / Manage Characters'))}</button>
          <button type="button" class="btn btn-sm" data-open-settings title="${esc(t('Matrix-Einstellungen', 'Matrix Settings'))}">⚙ ${esc(t('Einstellungen', 'Settings'))}</button>
        </div>
      </div>

      <!-- Multi-Character Account Matrix -->
      ${effectiveChars.length === 0
        ? `<div class="card empty-state" style="margin-bottom:14px;">
            <div style="font-weight:800;font-size:0.96rem;margin-bottom:6px;">${esc(t('Noch kein Charakter synchronisiert', 'No account character detected yet'))}</div>
            <div class="muted" style="font-size:0.83rem;margin-bottom:12px;">${esc(t('Logge dich in Aion 2 ein oder füge deinen ersten Charakter manuell hinzu — alle Twinks erscheinen hier automatisch nebeneinander.', 'Log into Aion 2 or add your first character manually — all alts appear side-by-side here automatically.'))}</div>
            <button type="button" class="btn btn-primary btn-sm" data-open-add-char>+ ${esc(t('Charakter hinzufügen', 'Add Character'))}</button>
          </div>`
        : `<div class="a2-mtx-shell">
            <div class="a2-mtx-scroll" data-matrix-scroll>
              <table class="a2-matrix-table">
                <thead>
                  <tr>
                    <th class="a2-mtx-sticky">
                      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
                        <div>
                          <div style="font-size:0.84rem;font-weight:800;color:#f8fafc;">${esc(t('Account-Checkliste', 'Account Matrix'))}</div>
                          <div class="muted" style="font-size:0.7rem;font-weight:600;margin-top:2px;">${effectiveChars.length} ${esc(effectiveChars.length === 1 ? t('Charakter', 'Character') : t('Charaktere', 'Characters'))} · 07:00 UTC</div>
                        </div>
                        <span class="pill mono" style="font-size:0.66rem;border-color:rgba(251,191,36,0.32);color:#fde68a;">Σ ${esc(t('Gesamt', 'Totals'))}</span>
                      </div>
                    </th>
                    ${effectiveChars.map((ch) => {
                      const col = getClassColor(ctx, ch.className);
                      const seenStr = formatRelativeSeen(ch.lastSeenUtc, ch.isActive, npcapLive, ctx);
                      const lvlStr = ch.level > 0 ? `Lv. ${ch.level}` : esc(ch.className || 'Daeva');
                      const ck = charStoreKey(ch);
                      return `
                        <th class="a2-mtx-char-th ${ch.isActive ? 'is-active' : ''}" style="border-top:3px solid ${col};">
                          <div class="a2-mtx-char-head">
                            ${renderClassImg(ctx, ch.className, 28)}
                            <div class="a2-mtx-char-meta">
                              <div class="a2-mtx-char-name-row">
                                <span class="a2-mtx-char-name" title="${esc(`${ch.name} (${ch.className}${ch.server ? ` · ${ch.server}` : ''})`)}">${esc(ch.name)}</span>
                                ${ch.isActive ? `<span class="a2-mtx-live-dot" title="${esc(t('Aktiver Charakter', 'Active Character'))}"></span>` : ''}
                              </div>
                              <div class="a2-mtx-char-sub">${esc(lvlStr)} · ${esc(seenStr)}</div>
                            </div>
                            <button type="button" class="a2-mtx-char-del-btn" data-remove-char="${esc(ck)}"
                              title="${esc(t(`${ch.name} aus Account-Charakteren entfernen`, `Remove ${ch.name} from My Account Characters`))}">✕</button>
                          </div>
                        </th>`;
                    }).join('')}
                  </tr>
                </thead>
                <tbody>
                  ${renderedGroupsHtml}
                  ${groupedCompletedSectionHtml}
                </tbody>
              </table>
            </div>
            <div class="a2-mtx-hint-bar">
              <span>💡 ${esc(t('Linksklick: +1 / Umschalten · Rechtsklick: −1 / Odyle −40 · ✎: Exakt bearbeiten', 'Left-click: +1 / Toggle · Right-click: −1 / Odyle −40 · ✎: Inline edit'))}</span>
              <span class="mono">${esc(t('Odyle Cap:', 'Odyle Cap:'))} ${Number(store.settings?.odyleCap || 840)} · ${esc(t('Auto-Reset 07:00 UTC', 'Auto-Reset 07:00 UTC'))}</span>
            </div>
          </div>`}

      <!-- Optional Collapsible Custom & Endgame Tasks Section -->
      ${renderCustomEndgameDrawer(characters, allTasks, progress, ctx)}

      <!-- Active Inline Modal -->
      ${renderActiveModal(characters, store, allTasks, progress, nowMs, ctx)}
    </div>
  `;

  wireEvents(container, ctx, characters, store, allTasks, progress);
}

// ==================== EVENT WIRING ====================

function wireEvents(container, ctx, characters, store, allTasks, progress) {
  const t = getT(ctx);
  const charByKey = new Map(characters.map((c) => [charStoreKey(c), c]));

  const redrawKeepingScroll = () => {
    const prevWinY = typeof window !== 'undefined' ? window.scrollY : 0;
    const prevTop = container.scrollTop || 0;
    const prevLeft = container.querySelector('[data-matrix-scroll]')?.scrollLeft || 0;
    draw(container, ctx);
    container.scrollTop = prevTop;
    const sc = container.querySelector('[data-matrix-scroll]');
    if (sc) sc.scrollLeft = prevLeft;
    if (typeof window !== 'undefined' && Math.abs(window.scrollY - prevWinY) > 1) {
      window.scrollTo({ top: prevWinY, behavior: 'instant' });
    }
  };

  // Completed filter (Show | Hide | Group)
  container.querySelectorAll('[data-completed-mode]').forEach((btn) => {
    btn.onclick = () => {
      const mode = btn.getAttribute('data-completed-mode') || 'show';
      ui.completedMode = mode;
      store.settings.completedMode = mode;
      saveMatrixStore(store);
      redrawKeepingScroll();
    };
  });

  const toggleCompGrp = container.querySelector('[data-toggle-completed-group]');
  if (toggleCompGrp) {
    toggleCompGrp.onclick = () => {
      ui.completedGroupOpen = !ui.completedGroupOpen;
      redrawKeepingScroll();
    };
  }

  // Open Add Character / Settings modals
  container.querySelectorAll('[data-open-add-char]').forEach((btn) => {
    btn.onclick = () => {
      ui.modal = { type: 'addChar' };
      redrawKeepingScroll();
    };
  });

  container.querySelectorAll('[data-open-settings]').forEach((btn) => {
    btn.onclick = () => {
      ui.modal = { type: 'settings' };
      redrawKeepingScroll();
    };
  });

  // Close modal
  container.querySelectorAll('[data-close-modal]').forEach((btn) => {
    btn.onclick = () => {
      ui.modal = null;
      redrawKeepingScroll();
    };
  });
  const backdrop = container.querySelector('[data-modal-backdrop]');
  if (backdrop) {
    backdrop.onclick = (e) => {
      if (e.target === backdrop) {
        ui.modal = null;
        redrawKeepingScroll();
      }
    };
    const modalBox = backdrop.querySelector('[data-matrix-modal]');
    if (modalBox) {
      modalBox.onkeydown = (e) => {
        if (e.key === 'Escape') {
          ui.modal = null;
          redrawKeepingScroll();
        }
      };
    }
  }

  // Remove Character button (column header + Add / Manage Characters modal)
  container.querySelectorAll('[data-remove-char]').forEach((btn) => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      const ck = btn.getAttribute('data-remove-char') || '';
      const ch = charByKey.get(ck);
      if (!ch) return;

      const confirmMsg = t(
        `„${ch.name}“ wirklich aus „Meine Account-Charaktere“ und der Checklisten-Matrix entfernen?`,
        `Remove "${ch.name}" from My Account Characters and the Checklist Matrix?`
      );
      if (typeof window !== 'undefined' && typeof window.confirm === 'function' && !window.confirm(confirmMsg)) {
        return;
      }

      const targetKey = ch.rosterId || ch.id || ch.name;
      btn.disabled = true;
      try {
        const res = await fetch(`/api/me/roster/${encodeURIComponent(targetKey)}`, {
          method: 'DELETE',
          headers: { 'Accept': 'application/json' }
        });
        if (!res.ok) {
          throw new Error(`HTTP ${res.status}`);
        }
        const payload = await res.json().catch(() => null);

        // Clean local matrix cache for removed character
        if (store.chars && store.chars[ck]) delete store.chars[ck];
        if (store.settings?.hiddenChars && store.settings.hiddenChars[ck]) delete store.settings.hiddenChars[ck];
        saveMatrixStore(store);

        // Update local state immediately + sync fresh /api/me/roster & /api/checklists
        if (Array.isArray(payload?.roster) && ctx.state) {
          ctx.state.roster = payload.roster;
        } else if (Array.isArray(ctx.state?.roster)) {
          ctx.state.roster = ctx.state.roster.filter((r) => String(r.name || '').trim().toLowerCase() !== ck && String(r.id || '').trim().toLowerCase() !== String(targetKey).trim().toLowerCase());
        }
        if (Array.isArray(ctx.state?.checklists?.characters)) {
          ctx.state.checklists.characters = ctx.state.checklists.characters.filter((c) => String(c.name || '').trim().toLowerCase() !== ck);
        }

        await syncChecklistsState(ctx);
        if (typeof ctx.refreshAll === 'function') {
          ctx.refreshAll().catch(() => {});
        }
        ctx.notify?.(t(`🗑 ${ch.name} aus Account-Charakteren entfernt.`, `🗑 Removed ${ch.name} from Account Characters.`), 'info', 2800);
        redrawKeepingScroll();
      } catch (err) {
        btn.disabled = false;
        ctx.notify?.(err?.message || t('Charakter konnte nicht entfernt werden.', 'Failed to remove character.'), 'error');
      }
    };
  });

  // Inline edit pencil button
  container.querySelectorAll('[data-mtx-edit]').forEach((btn) => {
    btn.onclick = (e) => {
      e.stopPropagation();
      ui.modal = {
        type: 'edit',
        rowId: btn.getAttribute('data-row-id') || '',
        charKey: btn.getAttribute('data-char-key') || ''
      };
      redrawKeepingScroll();
    };
  });

  // Odyle quick -40 / +15 buttons
  container.querySelectorAll('[data-odyle-delta]').forEach((btn) => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      const delta = parseInt(btn.getAttribute('data-odyle-delta') || '0', 10);
      const ck = btn.getAttribute('data-char-key') || '';
      const ch = charByKey.get(ck);
      if (!ch || !delta) return;
      const cap = Number(store.settings?.odyleCap || 840);
      const rec = getOrCreateCharRecord(store, ch);
      const live = computeLiveOdyle(ch, rec, cap, Date.now());
      let nextBase = live.current;
      let nextBonus = live.bonus;
      if (delta < 0) {
        // Spend from base first, then bonus overflow
        let spend = -delta;
        const fromBase = Math.min(nextBase, spend);
        nextBase -= fromBase;
        spend -= fromBase;
        if (spend > 0) nextBonus = Math.max(0, nextBonus - spend);
      } else {
        nextBase = Math.min(cap, nextBase + delta);
      }
      const nowIso = new Date().toISOString();
      rec.odyleBase = nextBase;
      rec.odyleBonus = nextBonus;
      rec.odyleUpdatedMs = Date.now();
      saveMatrixStore(store);
      persistRosterResourcesOpportunistic(ch, { odyleEnergy: nextBase, odyleBonus: nextBonus, odyleUpdatedUtc: nowIso });
      redrawKeepingScroll();
    };
  });

  // Matrix cell left-click (+1 / toggle / edit) & right-click (-1 / -40)
  container.querySelectorAll('[data-mtx-cell]').forEach((td) => {
    const rowId = td.getAttribute('data-row-id') || '';
    const ck = td.getAttribute('data-char-key') || '';
    const row = findRowDef(rowId);
    const ch = charByKey.get(ck);
    if (!row || !ch) return;

    td.onclick = async (e) => {
      if (e.shiftKey || row.kind === 'currency' || row.kind === 'location' || row.kind === 'odyle') {
        ui.modal = { type: 'edit', rowId, charKey: ck };
        redrawKeepingScroll();
        return;
      }

      const cell = getRowCellData(row, ch, store, allTasks, progress, Date.now());
      if (row.kind === 'corridor') {
        const nextVal = cell.value >= cell.max ? 0 : 1;
        await setMatrixCounter(ch, row, nextVal, ctx, store, allTasks, progress);
        redrawKeepingScroll();
        return;
      }

      // Entries & Keys: fast 1-click +1 (if already at max, open inline edit so user never loses full count accidentally)
      if (cell.value < cell.max) {
        await setMatrixCounter(ch, row, cell.value + 1, ctx, store, allTasks, progress);
        redrawKeepingScroll();
      } else {
        ui.modal = { type: 'edit', rowId, charKey: ck };
        redrawKeepingScroll();
      }
    };

    td.oncontextmenu = async (e) => {
      e.preventDefault();
      if (row.kind === 'currency' || row.kind === 'location') {
        ui.modal = { type: 'edit', rowId, charKey: ck };
        redrawKeepingScroll();
        return;
      }
      if (row.kind === 'odyle') {
        const cap = Number(store.settings?.odyleCap || 840);
        const rec = getOrCreateCharRecord(store, ch);
        const live = computeLiveOdyle(ch, rec, cap, Date.now());
        let nextBase = live.current;
        let nextBonus = live.bonus;
        let spend = 40;
        const fromBase = Math.min(nextBase, spend);
        nextBase -= fromBase;
        spend -= fromBase;
        if (spend > 0) nextBonus = Math.max(0, nextBonus - spend);
        const nowIso = new Date().toISOString();
        rec.odyleBase = nextBase;
        rec.odyleBonus = nextBonus;
        rec.odyleUpdatedMs = Date.now();
        saveMatrixStore(store);
        persistRosterResourcesOpportunistic(ch, { odyleEnergy: nextBase, odyleBonus: nextBonus, odyleUpdatedUtc: nowIso });
        redrawKeepingScroll();
        return;
      }

      const cell = getRowCellData(row, ch, store, allTasks, progress, Date.now());
      const nextVal = Math.max(0, cell.value - 1);
      await setMatrixCounter(ch, row, nextVal, ctx, store, allTasks, progress);
      redrawKeepingScroll();
    };
  });

  // Inline Edit Cell Modal form & quick chips
  const editForm = container.querySelector('[data-edit-cell-form]');
  if (editForm) {
    const valInput = editForm.querySelector('input[name="value"]');
    const bonusInput = editForm.querySelector('input[name="bonus"]');
    editForm.querySelectorAll('[data-modal-nudge]').forEach((btn) => {
      btn.onclick = () => {
        if (!valInput) return;
        const delta = parseInt(btn.getAttribute('data-modal-nudge') || '0', 10);
        const cur = parseInt(valInput.value || '0', 10) || 0;
        const maxAttr = valInput.getAttribute('max');
        const next = Math.max(0, maxAttr ? Math.min(parseInt(maxAttr, 10), cur + delta) : (cur + delta));
        valInput.value = String(next);
      };
    });
    editForm.querySelectorAll('[data-modal-set]').forEach((btn) => {
      btn.onclick = () => {
        if (valInput) valInput.value = btn.getAttribute('data-modal-set') || '0';
      };
    });
    editForm.querySelectorAll('[data-modal-set-bonus]').forEach((btn) => {
      btn.onclick = () => {
        if (bonusInput) bonusInput.value = btn.getAttribute('data-modal-set-bonus') || '0';
      };
    });
    editForm.querySelectorAll('[data-modal-set-text]').forEach((btn) => {
      btn.onclick = () => {
        if (valInput) valInput.value = btn.getAttribute('data-modal-set-text') || '';
      };
    });

    editForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(editForm);
      const rowId = String(fd.get('rowId') || '');
      const ck = String(fd.get('charKey') || '');
      const row = findRowDef(rowId);
      const ch = charByKey.get(ck);
      if (!row || !ch) {
        ui.modal = null;
        redrawKeepingScroll();
        return;
      }

      const rec = getOrCreateCharRecord(store, ch);
      if (row.kind === 'currency') {
        const num = Math.max(0, Math.round(Number(fd.get('value') || 0) || 0));
        rec[row.field] = num;
        saveMatrixStore(store);
        persistRosterResourcesOpportunistic(ch, { [row.field]: num });
      } else if (row.kind === 'location') {
        const loc = String(fd.get('value') || '').trim();
        rec.location = loc;
        saveMatrixStore(store);
        persistRosterResourcesOpportunistic(ch, { location: loc, lastZone: loc });
      } else if (row.kind === 'odyle') {
        const cap = Number(store.settings?.odyleCap || 840);
        const baseVal = Math.max(0, Math.min(cap, Math.round(Number(fd.get('value') || 0) || 0)));
        const bonusVal = Math.max(0, Math.min(2000, Math.round(Number(fd.get('bonus') || 0) || 0)));
        const nowIso = new Date().toISOString();
        rec.odyleBase = baseVal;
        rec.odyleBonus = bonusVal;
        rec.odyleUpdatedMs = Date.now();
        saveMatrixStore(store);
        persistRosterResourcesOpportunistic(ch, { odyleEnergy: baseVal, odyleBonus: bonusVal, odyleUpdatedUtc: nowIso });
      } else {
        const maxVal = Math.max(1, Math.min(99, parseInt(String(fd.get('max') || row.defaultMax || 1), 10) || 1));
        const curVal = Math.max(0, Math.min(maxVal, parseInt(String(fd.get('value') || '0'), 10) || 0));
        rec.maxOverrides[row.id] = maxVal;
        await setMatrixCounter(ch, row, curVal, ctx, store, allTasks, progress);
      }

      ui.modal = null;
      redrawKeepingScroll();
    };
  }

  // Add Character modal form
  const addCharForm = container.querySelector('[data-add-char-form]');
  if (addCharForm) {
    addCharForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(addCharForm);
      const name = String(fd.get('name') || '').trim();
      const className = String(fd.get('className') || 'Gladiator').trim();
      const server = String(fd.get('server') || 'Lumiel').trim();
      const region = String(fd.get('region') || 'eu').trim().toLowerCase();
      const level = Math.max(1, Math.min(80, parseInt(String(fd.get('level') || '45'), 10) || 45));
      const location = String(fd.get('location') || '').trim();
      if (!name) return;

      try {
        await ctx.api.addCharacter({ name, className, server });
        const rec = getOrCreateCharRecord(store, { name });
        if (location) rec.location = location;
        saveMatrixStore(store);

        // Opportunistically also register in backend roster if supported
        fetch('/api/me/roster/resources', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ name, location, lastZone: location })
        }).catch(() => {});

        await syncChecklistsState(ctx);
        // Ensure level/region show up immediately if character only exists in checklist state
        const ck = name.toLowerCase();
        if (Array.isArray(ctx.state?.roster) && !ctx.state.roster.some((r) => String(r.name || '').toLowerCase() === ck)) {
          ctx.state.roster.push({
            id: `char-${ck}`,
            name,
            className,
            serverName: server,
            region,
            level,
            location,
            lastSeenUtc: new Date().toISOString()
          });
        }
        ui.modal = null;
        ctx.notify?.(t(`${name} zur Matrix hinzugefügt!`, `${name} added to matrix!`), 'success');
        redrawKeepingScroll();
      } catch (err) {
        ctx.notify?.(err?.message || t('Charakter konnte nicht hinzugefügt werden.', 'Failed to add character'), 'error');
      }
    };
  }

  // Settings modal actions
  container.querySelectorAll('[data-set-odyle-cap]').forEach((btn) => {
    btn.onclick = () => {
      const cap = parseInt(btn.getAttribute('data-set-odyle-cap') || '840', 10) === 560 ? 560 : 840;
      store.settings.odyleCap = cap;
      saveMatrixStore(store);
      redrawKeepingScroll();
    };
  });

  container.querySelectorAll('[data-toggle-group]').forEach((btn) => {
    btn.onclick = () => {
      const gid = btn.getAttribute('data-toggle-group') || '';
      if (!gid) return;
      store.settings.visibleGroups[gid] = store.settings.visibleGroups[gid] === false;
      saveMatrixStore(store);
      redrawKeepingScroll();
    };
  });

  container.querySelectorAll('[data-toggle-char-col]').forEach((btn) => {
    btn.onclick = () => {
      const ck = btn.getAttribute('data-toggle-char-col') || '';
      if (!ck) return;
      if (store.settings.hiddenChars[ck]) delete store.settings.hiddenChars[ck];
      else store.settings.hiddenChars[ck] = true;
      saveMatrixStore(store);
      redrawKeepingScroll();
    };
  });

  // Collapsible Custom & Endgame Tasks drawer
  container.querySelectorAll('[data-toggle-custom-drawer]').forEach((el) => {
    el.onclick = () => {
      ui.customDrawerOpen = !ui.customDrawerOpen;
      store.settings.customDrawerOpen = ui.customDrawerOpen;
      saveMatrixStore(store);
      redrawKeepingScroll();
    };
  });

  container.querySelectorAll('[data-custom-char]').forEach((btn) => {
    btn.onclick = () => {
      ui.customCharId = btn.getAttribute('data-custom-char');
      redrawKeepingScroll();
    };
  });

  container.querySelectorAll('[data-cl-cadence]').forEach((btn) => {
    btn.onclick = () => {
      ui.cadenceFilter = btn.getAttribute('data-cl-cadence') || 'all';
      redrawKeepingScroll();
    };
  });

  container.querySelectorAll('[data-cl-cat]').forEach((btn) => {
    btn.onclick = () => {
      ui.categoryFilter = btn.getAttribute('data-cl-cat') || 'all';
      redrawKeepingScroll();
    };
  });

  container.querySelectorAll('[data-toggle-add-task]').forEach((btn) => {
    btn.onclick = () => {
      ui.showAddTaskForm = !ui.showAddTaskForm;
      if (ui.showAddTaskForm) ui.customDrawerOpen = true;
      redrawKeepingScroll();
    };
  });

  const addTaskForm = container.querySelector('[data-add-task-form]');
  if (addTaskForm) {
    addTaskForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(addTaskForm);
      const payload = {
        title: String(fd.get('title') || '').trim(),
        cadence: String(fd.get('cadence') || 'daily'),
        category: String(fd.get('category') || 'Dungeons & Raids'),
        maxCount: Math.max(1, parseInt(String(fd.get('maxCount') || '1'), 10) || 1),
        notes: String(fd.get('notes') || '').trim()
      };
      if (!payload.title) return;
      try {
        await ctx.api.addTask(payload);
        await syncChecklistsState(ctx);
        ui.showAddTaskForm = false;
        ctx.notify?.(t('Aufgabe hinzugefügt!', 'Task added!'), 'success');
        redrawKeepingScroll();
      } catch (err) {
        ctx.notify?.(err?.message || t('Aufgabe konnte nicht hinzugefügt werden.', 'Add task failed'), 'error');
      }
    };
  }

  container.querySelectorAll('[data-delete-task]').forEach((btn) => {
    btn.onclick = async () => {
      const taskId = btn.getAttribute('data-delete-task');
      try {
        await ctx.api.deleteTask(taskId);
        await syncChecklistsState(ctx);
        ctx.notify?.(t('Aufgabe gelöscht.', 'Task deleted.'), 'info');
        redrawKeepingScroll();
      } catch (err) {
        ctx.notify?.(err?.message || t('Aufgabe konnte nicht gelöscht werden.', 'Delete task failed'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-cl-toggle]').forEach((el) => {
    el.onclick = async () => {
      const charId = el.getAttribute('data-cl-char-id') || '';
      const taskId = el.getAttribute('data-cl-task-id') || '';
      if (!charId || !taskId) return;
      try {
        const updated = await ctx.api.toggleChecklist(charId, taskId);
        if (updated && updated.characters && ctx.state) ctx.state.checklists = updated;
        else await syncChecklistsState(ctx);
        redrawKeepingScroll();
      } catch (err) {
        ctx.notify?.(err?.message || t('Status konnte nicht geändert werden.', 'Toggle failed'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-cl-reset]').forEach((btn) => {
    btn.onclick = async () => {
      const cadence = btn.getAttribute('data-cl-reset') || 'daily';
      try {
        const updated = await ctx.api.resetChecklists(cadence);
        if (updated && updated.characters && ctx.state) ctx.state.checklists = updated;
        else await syncChecklistsState(ctx);

        // Also reset matching local corridor/counter rows
        for (const rec of Object.values(store.chars || {})) {
          if (!rec?.counters) continue;
          for (const grp of MATRIX_GROUPS) {
            for (const row of grp.rows) {
              if (row.cadence === cadence && (row.kind === 'corridor' || row.kind === 'counter')) {
                rec.counters[row.id] = 0;
              }
            }
          }
        }
        saveMatrixStore(store);

        ctx.notify?.(
          cadence === 'weekly'
            ? t('Weekly Checklisten zurückgesetzt.', 'Weekly checklists reset.')
            : t('Daily Checklisten zurückgesetzt.', 'Daily checklists reset.'),
          'info'
        );
        redrawKeepingScroll();
      } catch (err) {
        ctx.notify?.(err?.message || t('Zurücksetzen fehlgeschlagen.', 'Reset failed'), 'error');
      }
    };
  });
}

// ==================== PUBLIC EXPORTS (VIEW CONTRACT) ====================

export function renderChecklists(container, ctx) {
  draw(container, ctx);
  syncChecklistsState(ctx)
    .then(() => {
      if (container.querySelector('[data-checklists-root]')) {
        updateChecklistsLive(container, ctx);
      }
    })
    .catch(() => {});
}

export function updateChecklistsLive(container, ctx) {
  if (!container || !container.querySelector('[data-checklists-root]')) return;

  // Never interrupt active modal or form input focus on live SSE frames
  if (ui.modal) return;
  const ae = document.activeElement;
  const addForm = container.querySelector('[data-add-task-form]');
  if (addForm && ae && addForm.contains(ae)) return;

  const prevWinY = typeof window !== 'undefined' ? window.scrollY : 0;
  const prevTop = container.scrollTop || 0;
  const prevLeft = container.querySelector('[data-matrix-scroll]')?.scrollLeft || 0;

  draw(container, ctx);

  container.scrollTop = prevTop;
  const sc = container.querySelector('[data-matrix-scroll]');
  if (sc) sc.scrollLeft = prevLeft;
  if (typeof window !== 'undefined' && Math.abs(window.scrollY - prevWinY) > 1) {
    window.scrollTo({ top: prevWinY, behavior: 'instant' });
  }
}
