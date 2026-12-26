// AetherLog v7.17 — Modern Field Bosses Table, Event Alerts & Drop Alerts
// Tab 1: Scannable Field Bosses Table (Zone filter pills w/ live counts, Faction expand toggle,
//        | Alerts on & | No alert grouped sections, Boss Crest Avatars w/ faction dot,
//        PlayNC CDN drop icons w/ rarity frames & tooltips, Map Pin location popover,
//        live ticking countdowns, freshness sync label, 1-click kill sync, iOS Alert switches).
// Tab 2: Event Alerts Table (| Alerts on & | No alert, per-event lead time, Sound + ▶ Test Play,
//        At start toggle, Windows/Overlay Popup toggle, master Alert toggle) + Alert Settings drawer
//        (Neural Voice, Volume 0-100%, Overlay Spawn Pop-ups + Test Spawn Popup) + Drop Alerts card.
// 100% bilingual DE / EN with zero mixed-language labels.

import {
  playAlertChime,
  setLiveVoiceVolume,
  getEffectiveVoiceVolume
} from '../state.js';

const WEEKDAYS_DE = ['So', 'Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa'];
const WEEKDAYS_EN = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const TIMER_CATEGORIES = ['Events', 'WorldBoss', 'FieldBoss', 'Custom'];
const KILL_SYNC_STORAGE_KEY = 'aetherlog_fieldboss_kills_v1';
const EVENT_PREFS_STORAGE_KEY = 'aetherlog_event_alert_prefs_v1';
const DROP_ALERTS_STORAGE_KEY = 'aetherlog_drop_alerts_v1';
const STYLE_ELEMENT_ID = 'aetherlog-timers-v717-styles';

const REGION_META = {
  altgard: { en: 'Altgard', de: 'Altgard', faction: 'Asmodian', bg: 'rgba(139,92,246,0.16)', border: 'rgba(167,139,250,0.42)', text: '#c4b5fd' },
  morheim: { en: 'Morheim', de: 'Morheim', faction: 'Asmodian', bg: 'rgba(244,63,94,0.15)', border: 'rgba(251,113,133,0.42)', text: '#fda4af' },
  verteron: { en: 'Verteron', de: 'Verteron', faction: 'Elyos', bg: 'rgba(56,189,248,0.14)', border: 'rgba(56,189,248,0.40)', text: '#7dd3fc' },
  eltnen: { en: 'Eltnen', de: 'Eltnen', faction: 'Elyos', bg: 'rgba(245,158,11,0.15)', border: 'rgba(251,191,36,0.42)', text: '#fde68a' },
  heiron: { en: 'Heiron', de: 'Heiron', faction: 'Elyos', bg: 'rgba(16,185,129,0.14)', border: 'rgba(52,211,153,0.40)', text: '#6ee7b7' },
  'lower-reshanta': { en: 'Lower Reshanta', de: 'Unteres Reshanta', faction: 'Shared', bg: 'rgba(99,102,241,0.16)', border: 'rgba(129,140,248,0.44)', text: '#c7d2fe' },
  'middle-reshanta': { en: 'Middle Reshanta', de: 'Mittleres Reshanta', faction: 'Shared', bg: 'rgba(249,115,22,0.16)', border: 'rgba(251,146,60,0.44)', text: '#fdba74' },
  global: { en: 'Global', de: 'Global', faction: 'Shared', bg: 'rgba(148,163,184,0.14)', border: 'rgba(148,163,184,0.34)', text: '#cbd5e1' }
};

const REGION_DISPLAY_ORDER = [
  'altgard',
  'morheim',
  'verteron',
  'eltnen',
  'heiron',
  'lower-reshanta',
  'middle-reshanta'
];

const GRADE_STYLE = {
  Heroic: { border: '#f97316', bg: 'linear-gradient(135deg, rgba(249,115,22,0.26), rgba(239,68,68,0.16))', text: '#fdba74', rank: 4 },
  Unique: { border: '#f59e0b', bg: 'linear-gradient(135deg, rgba(245,158,11,0.24), rgba(217,119,6,0.12))', text: '#fde68a', rank: 3 },
  Special: { border: '#38bdf8', bg: 'linear-gradient(135deg, rgba(56,189,248,0.22), rgba(14,165,233,0.10))', text: '#7dd3fc', rank: 2 },
  Rare: { border: '#22c55e', bg: 'linear-gradient(135deg, rgba(34,197,94,0.20), rgba(16,185,129,0.10))', text: '#86efac', rank: 1 },
  Common: { border: '#64748b', bg: 'rgba(100,116,139,0.16)', text: '#cbd5e1', rank: 0 }
};

const CURATED_DROP_SUGGESTIONS = [
  'Abyssal Claymore',
  'Abyssal Longsword',
  'Amplify Stone',
  'Abyssal Soulstone',
  'Heroic Theostone',
  'Superior Manastone',
  'Daevanion Crystal',
  'Stigma Shard',
  'Empyrean Trace',
  'Arcana of the Grail',
  'Arcana of the Aegis',
  "Kaira's Chestplate",
  "Nahma's Breastplate",
  "Gartua's Immortal Plate",
  "Lagta's Commander Plate",
  "Argo's Spirit Longbow",
  'Soul Codex',
  'Hidden Cube Key'
];

const EVENT_TAB_ORDER = [
  'tmr-shugo',
  'tmr-siege',
  'tmr-spacetime',
  'tmr-dim-inv',
  'tmr-arena',
  'tmr-daily-reset',
  'tmr-weekly-reset',
  'tmr-kaira',
  'tmr-wb-argo',
  'tmr-wb-executor-tamasa',
  'tmr-wb-executor-argo',
  'tmr-wb-executor-kaira',
  'tmr-wb-mid-siege-bosses',
  'tmr-nahma',
  'tmr-wb-enraged-nahma',
  'tmr-wb-prasada',
  'tmr-abyss-supply'
];

const ui = {
  tab: 'bosses', // bosses | events
  zoneFilter: 'all', // all | altgard | morheim | verteron | eltnen | heiron | lower-reshanta | middle-reshanta
  showOpposingFaction: false,
  search: '',
  sortBy: 'status', // status | name | region
  settingsOpen: false,
  pinnedPopoverBossId: null,
  timerModalOpen: false,
  editingTimerId: null,
  timerDraft: null,
  testingVoice: false,
  testingQueue: false,
  testingPopup: false,
  syncingLive: false,
  lastSyncedKey: '',
  lastNonZeroVolPct: 85,
  dropSearchInput: ''
};

// Persistent deduplication sets (survive re-mounts so alerts never double-fire)
const firedTimerAlerts = new Set();
const firedDropAlertIds = new Set();
const MAX_FIRED_ALERT_KEYS = 450;
let _customAudioCtx = null;

function injectTimersStyles() {
  if (typeof document === 'undefined') return;
  if (document.getElementById(STYLE_ELEMENT_ID)) return;
  const style = document.createElement('style');
  style.id = STYLE_ELEMENT_ID;
  style.textContent = `
    .a2t-root { display:flex; flex-direction:column; gap:12px; }
    .a2t-topbar {
      display:flex; align-items:center; justify-content:space-between; gap:12px; flex-wrap:wrap;
      padding:12px 16px; border-radius:14px;
      background:linear-gradient(180deg, rgba(18,26,43,0.92), rgba(11,16,28,0.95));
      border:1px solid rgba(148,163,184,0.14);
      box-shadow:inset 0 1px 0 rgba(255,255,255,0.05), 0 8px 24px rgba(0,0,0,0.22);
    }
    .a2t-tabs {
      display:inline-flex; align-items:center; gap:4px; padding:4px;
      background:rgba(7,10,18,0.72); border:1px solid rgba(148,163,184,0.14); border-radius:11px;
    }
    .a2t-tab-btn {
      display:inline-flex; align-items:center; gap:7px; padding:7px 14px; border-radius:8px;
      border:1px solid transparent; background:transparent; color:var(--text-secondary, #94a3b8);
      font-size:0.84rem; font-weight:700; cursor:pointer; transition:all 0.16s ease;
    }
    .a2t-tab-btn:hover { color:#f8fafc; background:rgba(148,163,184,0.08); }
    .a2t-tab-btn.active {
      color:#f8fafc;
      background:linear-gradient(180deg, rgba(var(--accent-rgb, 129,140,248),0.26), rgba(var(--accent-rgb, 129,140,248),0.14));
      border-color:rgba(var(--accent-rgb, 129,140,248),0.45);
      box-shadow:0 2px 10px rgba(var(--accent-rgb, 129,140,248),0.16);
    }
    .a2t-tab-count {
      font-family:var(--font-mono, monospace); font-size:0.71rem; font-weight:800;
      padding:1px 6px; border-radius:999px; background:rgba(15,23,42,0.75); color:#cbd5e1;
      border:1px solid rgba(148,163,184,0.18);
    }
    .a2t-tab-btn.active .a2t-tab-count { background:rgba(var(--accent-rgb, 129,140,248),0.24); color:#fff; border-color:rgba(var(--accent-rgb, 129,140,248),0.45); }
    .a2t-live-dot {
      width:7px; height:7px; border-radius:50%; background:#22c55e;
      box-shadow:0 0 8px #22c55e; display:inline-block; flex-shrink:0;
    }
    .a2t-server-pill {
      display:inline-flex; align-items:center; gap:7px; padding:6px 11px; border-radius:999px;
      background:rgba(15,23,42,0.84); border:1px solid rgba(148,163,184,0.18);
      font-size:0.79rem; font-weight:700; color:#e2e8f0;
    }
    .a2t-toolbar {
      display:flex; align-items:center; justify-content:space-between; gap:10px; flex-wrap:wrap;
      padding:10px 14px; border-radius:12px;
      background:rgba(13,19,34,0.78); border:1px solid rgba(148,163,184,0.12);
    }
    .a2t-toolbar-group { display:flex; align-items:center; gap:8px; flex-wrap:wrap; }
    .a2t-search-wrap { position:relative; min-width:220px; width:270px; max-width:100%; }
    .a2t-search-wrap input {
      width:100%; padding:7px 28px 7px 30px; border-radius:9px; font-size:0.81rem;
      background:rgba(7,11,20,0.85); border:1px solid rgba(148,163,184,0.18); color:#f8fafc;
      outline:none; transition:border-color 0.15s ease;
    }
    .a2t-search-wrap input:focus { border-color:rgba(var(--accent-rgb, 129,140,248),0.65); }
    .a2t-search-icon {
      position:absolute; left:9px; top:50%; transform:translateY(-50%);
      font-size:0.78rem; opacity:0.65; pointer-events:none;
    }
    .a2t-search-clear {
      position:absolute; right:6px; top:50%; transform:translateY(-50%);
      background:transparent; border:none; color:#94a3b8; cursor:pointer; font-size:0.76rem; padding:2px 4px;
    }
    .a2t-select {
      background:rgba(7,11,20,0.88); border:1px solid rgba(148,163,184,0.18); color:#e2e8f0;
      border-radius:8px; padding:6px 10px; font-size:0.79rem; font-weight:600; cursor:pointer; outline:none;
    }
    .a2t-select:focus { border-color:rgba(var(--accent-rgb, 129,140,248),0.65); }
    .a2t-select-xs { padding:4px 7px; font-size:0.75rem; border-radius:7px; }
    .a2t-zone-bar {
      display:flex; align-items:center; gap:6px; flex-wrap:wrap;
    }
    .a2t-zone-pill {
      display:inline-flex; align-items:center; gap:6px; padding:5px 11px; border-radius:999px;
      border:1px solid rgba(148,163,184,0.16); background:rgba(15,23,42,0.72);
      color:#cbd5e1; font-size:0.77rem; font-weight:650; cursor:pointer; transition:all 0.15s ease;
    }
    .a2t-zone-pill:hover { border-color:rgba(148,163,184,0.38); color:#fff; background:rgba(30,41,59,0.85); }
    .a2t-zone-pill.active {
      background:rgba(var(--accent-rgb, 129,140,248),0.2);
      border-color:rgba(var(--accent-rgb, 129,140,248),0.6); color:#fff;
    }
    .a2t-zone-pill .cnt {
      font-family:var(--font-mono, monospace); font-size:0.7rem; opacity:0.85;
      padding:0 5px; border-radius:999px; background:rgba(2,6,23,0.55);
    }
    .a2t-faction-expand {
      margin-left:auto; border-style:dashed; border-color:rgba(251,191,36,0.42); color:#fde68a;
      background:rgba(245,158,11,0.08);
    }
    .a2t-faction-expand.is-on {
      border-style:solid; background:rgba(245,158,11,0.18); border-color:rgba(251,191,36,0.7); color:#fef3c7;
    }
    .a2t-section-hdr {
      display:flex; align-items:center; justify-content:space-between; gap:8px;
      margin:8px 0 6px; padding-left:10px;
      border-left:3px solid var(--accent, #818cf8);
      font-size:0.8rem; font-weight:800; letter-spacing:0.03em; text-transform:uppercase;
      color:#e2e8f0;
    }
    .a2t-section-hdr.is-muted { border-left-color:rgba(148,163,184,0.4); color:#94a3b8; }
    .a2t-table-wrap {
      border-radius:13px; overflow:hidden;
      background:rgba(11,16,28,0.86);
      border:1px solid rgba(148,163,184,0.13);
      box-shadow:0 6px 20px rgba(0,0,0,0.2);
      overflow-x:auto;
    }
    .a2-boss-table {
      width:100%; border-collapse:collapse; font-size:0.82rem; min-width:780px;
    }
    .a2-boss-table thead th {
      text-align:left; padding:9px 12px; font-size:0.7rem; font-weight:800;
      text-transform:uppercase; letter-spacing:0.06em; color:#64748b;
      background:rgba(7,10,18,0.72); border-bottom:1px solid rgba(148,163,184,0.11);
      white-space:nowrap;
    }
    .a2-boss-table tbody tr {
      border-bottom:1px solid rgba(148,163,184,0.07);
      transition:background 0.14s ease;
    }
    .a2-boss-table tbody tr:last-child { border-bottom:none; }
    .a2-boss-table tbody tr:hover { background:rgba(30,41,59,0.42); }
    .a2-boss-table tbody tr.is-spawned {
      background:linear-gradient(90deg, rgba(16,185,129,0.12), rgba(11,16,28,0.35) 55%);
    }
    .a2-boss-table tbody td { padding:9px 12px; vertical-align:middle; }
    .a2t-boss-cell { display:flex; align-items:center; gap:10px; min-width:210px; }
    .a2t-boss-avatar {
      position:relative; width:38px; height:38px; border-radius:10px; flex-shrink:0;
      display:flex; align-items:center; justify-content:center;
      border:1px solid rgba(148,163,184,0.22); overflow:visible;
      box-shadow:inset 0 1px 0 rgba(255,255,255,0.12);
    }
    .a2t-fac-dot {
      position:absolute; right:-3px; bottom:-3px; width:11px; height:11px; border-radius:50%;
      border:2px solid #0b101c; box-shadow:0 0 6px rgba(0,0,0,0.65);
    }
    .a2t-boss-name { font-weight:750; font-size:0.86rem; color:#f8fafc; line-height:1.25; display:flex; align-items:center; gap:5px; }
    .a2t-boss-sub { font-size:0.73rem; color:#94a3b8; margin-top:2px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis; max-width:250px; }
    .a2t-region-pill {
      display:inline-flex; align-items:center; gap:5px; padding:3px 9px; border-radius:999px;
      font-size:0.72rem; font-weight:700; white-space:nowrap; border:1px solid transparent;
    }
    .a2t-status-cd {
      font-family:var(--font-mono, monospace); font-size:0.88rem; font-weight:800;
      color:#fbbf24; letter-spacing:0.01em; white-space:nowrap;
    }
    .a2t-status-cd.is-soon { color:#fb923c; }
    .a2t-status-spawned {
      display:inline-flex; align-items:center; gap:5px; padding:3px 9px; border-radius:999px;
      background:rgba(16,185,129,0.16); border:1px solid rgba(52,211,153,0.48);
      color:#4ade80; font-family:var(--font-mono, monospace); font-size:0.72rem; font-weight:800;
      letter-spacing:0.04em;
    }
    .a2t-status-sub { font-size:0.7rem; color:#64748b; margin-top:2px; font-family:var(--font-mono, monospace); }
    .a2t-sync-cell { display:flex; align-items:center; gap:6px; white-space:nowrap; }
    .a2t-sync-lbl { font-size:0.74rem; color:#94a3b8; }
    .a2t-sync-lbl.is-live { color:#86efac; }
    .a2t-sync-lbl.is-npcap { color:#c4b5fd; }
    .a2-drop-icons { display:flex; align-items:center; gap:5px; flex-wrap:nowrap; }
    .a2t-drop-sq {
      position:relative; width:30px; height:30px; border-radius:7px; overflow:hidden;
      display:inline-flex; align-items:center; justify-content:center;
      border:1px solid rgba(148,163,184,0.28); flex-shrink:0;
      transition:transform 0.14s ease, box-shadow 0.14s ease; cursor:help;
    }
    .a2t-drop-sq:hover { transform:translateY(-1px) scale(1.08); z-index:2; box-shadow:0 4px 12px rgba(0,0,0,0.45); }
    .a2t-drop-sq img { width:100%; height:100%; object-fit:cover; display:block; }
    .a2t-drop-fallback { font-size:0.65rem; font-weight:800; text-transform:uppercase; }
    .a2t-actions-cell { display:flex; align-items:center; justify-content:flex-end; gap:8px; white-space:nowrap; }
    .a2t-icon-btn {
      width:28px; height:28px; border-radius:8px; border:1px solid rgba(148,163,184,0.18);
      background:rgba(15,23,42,0.8); color:#cbd5e1; display:inline-flex; align-items:center;
      justify-content:center; cursor:pointer; font-size:0.78rem; transition:all 0.14s ease;
    }
    .a2t-icon-btn:hover { border-color:rgba(var(--accent-rgb, 129,140,248),0.55); color:#fff; background:rgba(30,41,59,0.9); }
    .a2t-icon-btn.is-active { border-color:rgba(var(--accent-rgb, 129,140,248),0.75); color:#fff; background:rgba(var(--accent-rgb, 129,140,248),0.22); }
    /* Sleek iOS-style Switch (.a2-switch) */
    .a2-switch {
      position:relative; display:inline-flex; align-items:center; cursor:pointer; user-select:none;
    }
    .a2-switch input { position:absolute; opacity:0; width:0; height:0; pointer-events:none; }
    .a2-switch-track {
      width:36px; height:20px; border-radius:999px; position:relative;
      background:rgba(51,65,85,0.85); border:1px solid rgba(148,163,184,0.22);
      transition:background 0.18s ease, border-color 0.18s ease;
    }
    .a2-switch-track::after {
      content:''; position:absolute; top:2px; left:2px; width:14px; height:14px; border-radius:50%;
      background:#e2e8f0; box-shadow:0 1px 3px rgba(0,0,0,0.45);
      transition:transform 0.18s cubic-bezier(0.22,1,0.36,1), background 0.18s ease;
    }
    .a2-switch input:checked + .a2-switch-track {
      background:linear-gradient(135deg, #22c55e, #10b981);
      border-color:rgba(74,222,128,0.65);
    }
    .a2-switch input:checked + .a2-switch-track::after {
      transform:translateX(16px); background:#fff;
    }
    .a2-switch.is-sm .a2-switch-track { width:31px; height:17px; }
    .a2-switch.is-sm .a2-switch-track::after { width:11px; height:11px; top:2px; left:2px; }
    .a2-switch.is-sm input:checked + .a2-switch-track::after { transform:translateX(14px); }
    /* Settings Drawer & Popover */
    .a2t-settings-drawer {
      padding:14px 16px; border-radius:13px;
      background:linear-gradient(135deg, rgba(17,24,39,0.96), rgba(11,16,28,0.98));
      border:1px solid rgba(var(--accent-rgb, 129,140,248),0.36);
      box-shadow:0 14px 36px rgba(0,0,0,0.35);
      display:flex; flex-direction:column; gap:12px;
    }
    .a2t-settings-row {
      display:flex; align-items:center; justify-content:space-between; gap:12px; flex-wrap:wrap;
      padding:8px 12px; border-radius:10px;
      background:rgba(7,11,20,0.62); border:1px solid rgba(148,163,184,0.11);
    }
    .a2t-map-popover {
      margin:8px 0 4px; padding:14px 16px; border-radius:13px;
      background:linear-gradient(135deg, rgba(15,23,42,0.97), rgba(10,15,28,0.98));
      border:1px solid rgba(var(--accent-rgb, 129,140,248),0.48);
      box-shadow:0 14px 32px rgba(0,0,0,0.38);
    }
    .a2t-event-icon {
      width:34px; height:34px; border-radius:9px; flex-shrink:0;
      display:flex; align-items:center; justify-content:center; font-size:1rem;
      border:1px solid rgba(148,163,184,0.22);
    }
    .a2t-sound-cell { display:inline-flex; align-items:center; gap:5px; }
    .a2t-play-btn {
      width:26px; height:26px; border-radius:7px; border:1px solid rgba(148,163,184,0.2);
      background:rgba(15,23,42,0.85); color:#e2e8f0; cursor:pointer; font-size:0.68rem;
      display:inline-flex; align-items:center; justify-content:center; transition:all 0.14s ease;
    }
    .a2t-play-btn:hover { background:rgba(var(--accent-rgb, 129,140,248),0.25); border-color:rgba(var(--accent-rgb, 129,140,248),0.6); color:#fff; }
    /* Drop Alerts Card */
    .a2t-drop-card {
      margin-top:6px; padding:16px 18px; border-radius:14px;
      background:linear-gradient(135deg, rgba(17,24,39,0.92), rgba(10,15,28,0.96));
      border:1px solid rgba(245,158,11,0.26);
      box-shadow:inset 0 1px 0 rgba(255,255,255,0.04), 0 8px 24px rgba(0,0,0,0.22);
      display:flex; flex-direction:column; gap:12px;
    }
    .a2t-watch-chips { display:flex; align-items:center; gap:7px; flex-wrap:wrap; }
    .a2t-watch-chip {
      display:inline-flex; align-items:center; gap:6px; padding:4px 9px; border-radius:999px;
      background:rgba(30,41,59,0.8); border:1px solid rgba(245,158,11,0.34);
      color:#fef3c7; font-size:0.75rem; font-weight:650;
    }
    .a2t-watch-chip button {
      background:transparent; border:none; color:#fca5a5; cursor:pointer; font-size:0.75rem;
      padding:0 2px; line-height:1;
    }
    .a2t-suggest-box {
      position:absolute; left:0; right:0; top:calc(100% + 4px); z-index:20;
      background:#0d1322; border:1px solid rgba(148,163,184,0.24); border-radius:10px;
      box-shadow:0 12px 28px rgba(0,0,0,0.5); max-height:185px; overflow-y:auto;
    }
    .a2t-suggest-item {
      width:100%; text-align:left; background:transparent; border:none; color:#e2e8f0;
      padding:7px 11px; font-size:0.79rem; cursor:pointer; display:flex; justify-content:space-between;
    }
    .a2t-suggest-item:hover { background:rgba(var(--accent-rgb, 129,140,248),0.2); color:#fff; }
  `;
  document.head.appendChild(style);
}

// ==================== HELPERS & STORAGE ====================

function getT(ctx) {
  if (typeof ctx?.t === 'function') return ctx.t;
  return (de, en) => (ctx?.state?.settings?.language === 'en' ? (en ?? de) : de);
}

function isEnLang(ctx) {
  return ctx?.state?.settings?.language === 'en';
}

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function recordFiredAlertKey(key) {
  if (firedTimerAlerts.size >= MAX_FIRED_ALERT_KEYS) {
    const first = firedTimerAlerts.values().next().value;
    if (first !== undefined) firedTimerAlerts.delete(first);
  }
  firedTimerAlerts.add(key);
}

function normalizeCategory(cat) {
  const raw = String(cat || '').trim().toLowerCase();
  if (raw === 'worldboss' || raw === 'world boss' || raw === 'boss' || raw === 'abyssboss') return 'WorldBoss';
  if (raw === 'fieldboss' || raw === 'field boss') return 'FieldBoss';
  if (raw === 'events' || raw === 'event' || raw === 'siege' || raw === 'reset') return 'Events';
  return 'Custom';
}

function categoryLabel(cat, t) {
  const norm = normalizeCategory(cat);
  if (norm === 'WorldBoss') return t('World- & Abyss-Boss', 'World & Abyss Boss');
  if (norm === 'FieldBoss') return t('Fieldboss', 'Field Boss');
  if (norm === 'Events') return t('Event', 'Event');
  return t('Benutzerdefiniert', 'Custom');
}

function defaultCategoryColor(cat) {
  const norm = normalizeCategory(cat);
  if (norm === 'WorldBoss') return '#c084fc';
  if (norm === 'FieldBoss') return '#f97316';
  if (norm === 'Events') return '#38bdf8';
  return '#818cf8';
}

function getActiveCharacterServerContext(ctx) {
  const me = ctx?.state?.myCharacter || null;
  const activeRoster = (ctx?.state?.roster || []).find((r) => r.isActive) || null;
  const settings = ctx?.state?.settings || {};
  const servers = Array.isArray(ctx?.state?.servers) ? ctx.state.servers : [];

  const charName = String(me?.name || me?.profile?.name || activeRoster?.name || '').trim();
  const region = String(me?.region || me?.profile?.region || activeRoster?.region || settings.defaultRegion || 'eu').toLowerCase().trim() || 'eu';
  let serverId = Number(me?.serverId || me?.profile?.serverId || activeRoster?.serverId || 0);
  let serverName = String(me?.serverName || me?.profile?.server || activeRoster?.serverName || settings.defaultServer || '').trim();
  let faction = String(me?.profile?.faction || me?.faction || activeRoster?.faction || '').trim();

  const matchedSrv = servers.find((s) =>
    (serverId > 0 && Number(s.id || 0) === serverId) ||
    (serverName && String(s.name || '').toLowerCase() === serverName.toLowerCase())
  );
  if (matchedSrv) {
    if (!serverId && Number(matchedSrv.id) > 0) serverId = Number(matchedSrv.id);
    if (!serverName && matchedSrv.name) serverName = matchedSrv.name;
    if (!faction && matchedSrv.faction) faction = matchedSrv.faction;
  }

  const facLower = faction.toLowerCase();
  const ownFaction = facLower.includes('elyos')
    ? 'Elyos'
    : 'Asmodian'; // Default to Asmodian zones when character faction is unset

  const regionNamesEn = { eu: 'Europe', nae: 'NA East', naw: 'NA West', la: 'South America', as: 'Asia', kr: 'Korea', tw: 'Taiwan' };
  const regionNamesDe = { eu: 'Europa', nae: 'NA Ost', naw: 'NA West', la: 'Südamerika', as: 'Asien', kr: 'Korea', tw: 'Taiwan' };

  return {
    charName,
    region,
    regionLabelEn: regionNamesEn[region] || region.toUpperCase(),
    regionLabelDe: regionNamesDe[region] || region.toUpperCase(),
    serverId,
    serverName: serverName || 'Lumiel',
    faction,
    ownFaction
  };
}

function detectBossRegionKey(item) {
  const rk = String(item?.regionKey || '').trim().toLowerCase();
  if (rk && REGION_META[rk]) return rk;

  const code = Number(item?.mobCode || 0);
  if (code >= 2400424 && code < 2500000) return 'morheim';
  if (code >= 2400000 && code < 2400424) return 'altgard';
  if (code >= 2100988 && code < 2200000) return 'heiron';
  if (code >= 2100178 && code < 2100988) return 'eltnen';
  if (code >= 2100000 && code < 2100178) return 'verteron';
  if (code === 2600084 || code === 2600150 || code === 2600387 || code === 2600096 || code === 2600097) return 'middle-reshanta';
  if (code >= 2600000 && code < 2700000) return 'lower-reshanta';

  const hay = `${item?.region || ''} ${item?.mapSpot || ''} ${item?.zone || ''} ${item?.name || ''}`.toLowerCase();
  if (hay.includes('morheim')) return 'morheim';
  if (hay.includes('altgard') || hay.includes('asmodian')) return 'altgard';
  if (hay.includes('heiron')) return 'heiron';
  if (hay.includes('eltnen')) return 'eltnen';
  if (hay.includes('verteron') || hay.includes('elyos')) return 'verteron';
  if (hay.includes('middle reshanta') || hay.includes('mittleres reshanta') || hay.includes('nahma') || hay.includes('prasada')) return 'middle-reshanta';
  if (hay.includes('reshanta') || hay.includes('abyss')) return 'lower-reshanta';
  return 'global';
}

function detectBossFaction(item) {
  const fac = String(item?.faction || '').trim().toLowerCase();
  if (fac === 'asmodian') return 'Asmodian';
  if (fac === 'elyos') return 'Elyos';
  if (fac === 'shared') return 'Shared';
  const rk = detectBossRegionKey(item);
  return REGION_META[rk]?.faction || 'Shared';
}

function getRegionLabel(regionKey, isEn) {
  const meta = REGION_META[regionKey] || REGION_META.global;
  return isEn ? meta.en : meta.de;
}

function formatCountdownPretty(sec) {
  const total = Math.max(0, Math.floor(Number(sec) || 0));
  const d = Math.floor(total / 86400);
  const h = Math.floor((total % 86400) / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  const pad = (v) => String(v).padStart(2, '0');
  if (d > 0) return `${d}d ${h}h ${pad(m)}m`;
  if (h > 0) return `${h}h ${pad(m)}m ${pad(s)}s`;
  return `${m}m ${pad(s)}s`;
}

function formatRelativeAge(tsMs, t) {
  if (!Number.isFinite(tsMs) || tsMs <= 0) return '';
  const diffSec = Math.max(0, Math.floor((Date.now() - tsMs) / 1000));
  if (diffSec < 60) return t('gerade eben', 'just now');
  const mins = Math.floor(diffSec / 60);
  if (mins < 60) return t(`vor ${mins} Min.`, `${mins}m ago`);
  const hrs = Math.floor(mins / 60);
  if (hrs < 24) return t(`vor ${hrs} Std.`, `${hrs}h ago`);
  const days = Math.floor(hrs / 24);
  return t(`vor ${days} T.`, `${days}d ago`);
}

function formatLocalTime(dateObj, lang) {
  if (!(dateObj instanceof Date) || Number.isNaN(dateObj.getTime())) return '--:--';
  const locale = lang === 'en' ? 'en-US' : 'de-DE';
  const now = new Date();
  if (dateObj.toDateString() === now.toDateString()) {
    return dateObj.toLocaleTimeString(locale, { hour: '2-digit', minute: '2-digit' });
  }
  return dateObj.toLocaleString(locale, { weekday: 'short', hour: '2-digit', minute: '2-digit' });
}

function parseIsoMs(iso) {
  if (!iso) return null;
  const ms = Date.parse(iso);
  return Number.isFinite(ms) ? ms : null;
}

// ==================== KILL-SYNC, EVENT PREFS & DROP ALERTS STORAGE ====================

function loadJsonStorage(key, fallback) {
  try {
    const raw = window.localStorage?.getItem(key);
    if (!raw) return fallback;
    const parsed = JSON.parse(raw);
    return parsed && typeof parsed === 'object' ? parsed : fallback;
  } catch {
    return fallback;
  }
}

function saveJsonStorage(key, value) {
  try {
    window.localStorage?.setItem(key, JSON.stringify(value));
  } catch {
    // ignore storage quota errors
  }
}

function loadKillSyncMap() {
  return loadJsonStorage(KILL_SYNC_STORAGE_KEY, {});
}

function getKillSyncEntry(timerId) {
  if (!timerId) return null;
  const entry = loadKillSyncMap()[timerId];
  return entry && Number.isFinite(entry.respawnAtMs) ? entry : null;
}

function setKillSyncEntry(timerId, killedAtMs, intervalHours, source = 'manual') {
  const map = loadKillSyncMap();
  const safeHours = Math.max(1, Number(intervalHours) || 4);
  const respawnAtMs = killedAtMs + safeHours * 3600_000;
  map[timerId] = { killedAtMs, respawnAtMs, intervalHours: safeHours, source };
  saveJsonStorage(KILL_SYNC_STORAGE_KEY, map);
  return map[timerId];
}

function clearKillSyncEntry(timerId) {
  const map = loadKillSyncMap();
  if (timerId in map) {
    delete map[timerId];
    saveJsonStorage(KILL_SYNC_STORAGE_KEY, map);
  }
}

function loadEventPrefsMap() {
  return loadJsonStorage(EVENT_PREFS_STORAGE_KEY, {});
}

function getEventPref(timerId, defaultLead = 5) {
  const map = loadEventPrefsMap();
  const saved = map[timerId] || {};
  return {
    leadMinutes: [3, 5, 10, 30].includes(Number(saved.leadMinutes)) ? Number(saved.leadMinutes) : ([3, 5, 10, 30].includes(defaultLead) ? defaultLead : 5),
    sound: ['voice', 'chime', 'bell', 'horn'].includes(saved.sound) ? saved.sound : 'voice',
    atStart: saved.atStart !== undefined ? Boolean(saved.atStart) : true,
    popup: saved.popup !== undefined ? Boolean(saved.popup) : true
  };
}

function updateEventPref(timerId, patch) {
  const map = loadEventPrefsMap();
  const cur = getEventPref(timerId);
  map[timerId] = { ...cur, ...patch };
  saveJsonStorage(EVENT_PREFS_STORAGE_KEY, map);
  return map[timerId];
}

function loadDropAlertsConfig() {
  const saved = loadJsonStorage(DROP_ALERTS_STORAGE_KEY, {});
  return {
    minGrade: ['off', 'Special', 'Unique', 'Heroic'].includes(saved.minGrade) ? saved.minGrade : 'Unique',
    sound: ['chime', 'bell', 'horn', 'voice'].includes(saved.sound) ? saved.sound : 'bell',
    watchItems: Array.isArray(saved.watchItems) ? saved.watchItems.filter((x) => typeof x === 'string' && x.trim()) : ['Amplify Stone', 'Abyssal Soulstone']
  };
}

function saveDropAlertsConfig(cfg) {
  saveJsonStorage(DROP_ALERTS_STORAGE_KEY, cfg);
}

// ==================== MULTI-SOUND GENERATOR (Chime / Bell / Horn / Voice) ====================

function playToneSound(kind, volumeOverride) {
  const vol = getEffectiveVoiceVolume(volumeOverride);
  if (vol <= 0.001) return;

  if (kind === 'chime') {
    playAlertChime(vol);
    return;
  }

  try {
    const AudioContextCtor = window.AudioContext || window.webkitAudioContext;
    if (!AudioContextCtor) return;
    if (!_customAudioCtx) _customAudioCtx = new AudioContextCtor();
    if (_customAudioCtx.state === 'suspended') {
      _customAudioCtx.resume().catch(() => {});
    }
    const now = _customAudioCtx.currentTime;
    const peak = Math.max(0.0005, 0.14 * vol);

    if (kind === 'bell') {
      // Bright harmonic crystal bell
      [1046.5, 1567.98, 2093.0].forEach((freq, idx) => {
        const osc = _customAudioCtx.createOscillator();
        const gain = _customAudioCtx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(freq, now + idx * 0.04);
        gain.gain.setValueAtTime(0.0001, now + idx * 0.04);
        gain.gain.exponentialRampToValueAtTime(peak / (idx + 1), now + idx * 0.04 + 0.015);
        gain.gain.exponentialRampToValueAtTime(0.0001, now + idx * 0.04 + 0.72);
        osc.connect(gain);
        gain.connect(_customAudioCtx.destination);
        osc.start(now + idx * 0.04);
        osc.stop(now + idx * 0.04 + 0.75);
      });
    } else if (kind === 'horn') {
      // Deep battle horn fifth
      [220.0, 329.63].forEach((freq, idx) => {
        const osc = _customAudioCtx.createOscillator();
        const filter = _customAudioCtx.createBiquadFilter();
        const gain = _customAudioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(freq, now);
        osc.frequency.linearRampToValueAtTime(freq * 1.015, now + 0.55);
        filter.type = 'lowpass';
        filter.frequency.setValueAtTime(920, now);
        gain.gain.setValueAtTime(0.0001, now);
        gain.gain.exponentialRampToValueAtTime(peak * (idx === 0 ? 0.85 : 0.55), now + 0.08);
        gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.68);
        osc.connect(filter);
        filter.connect(gain);
        gain.connect(_customAudioCtx.destination);
        osc.start(now);
        osc.stop(now + 0.72);
      });
    } else {
      playAlertChime(vol);
    }
  } catch {
    // ignore WebAudio autoplay blocks
  }
}

// Strictly route ALL voice alerts through the shared FIFO sequential queue (ctx.speakAlert).
async function speakNaturalAlert(ctx, text, { force = false } = {}) {
  const cleanText = String(text || '').trim();
  if (!cleanText) return false;

  const lang = ctx?.state?.settings?.language === 'en' ? 'en' : 'de';
  const voice = ctx?.state?.settings?.preferredVoice || ctx?.state?.settings?.voiceName || (lang === 'en' ? 'en-US-AriaNeural' : 'de-DE-KatjaNeural');

  if (typeof ctx?.speakAlert === 'function') {
    try { return await ctx.speakAlert(cleanText, { lang, voice, force }); } catch { return false; }
  }
  if (typeof ctx?.speakVoiceAlert === 'function') {
    try { return await ctx.speakVoiceAlert(cleanText, { lang, voice, force }); } catch { return false; }
  }
  return false;
}

// ==================== OCCURRENCE COMPUTATION ====================

function isKillSyncSupported(timer) {
  const norm = normalizeCategory(timer?.category);
  return norm === 'FieldBoss' || (norm === 'WorldBoss' && timer?.scheduleType === 'interval_hours');
}

function computeOcc(ctx, timer, now) {
  const nowDate = now instanceof Date ? now : new Date(now);
  const nowMs = nowDate.getTime();
  const localEntry = getKillSyncEntry(timer?.id);
  const serverKilledMs = parseIsoMs(timer?.lastKilledUtc);
  const serverObservedMs = parseIsoMs(timer?.lastObservedUtc);
  const durationMin = Math.max(1, Number(timer?.openDurationMinutes || timer?.durationMinutes) || 20);
  const durationMs = durationMin * 60_000;

  // Priority 1: Live per-server `nextSpawnUtc` whenever present & valid
  const nextSpawnMs = parseIsoMs(timer?.nextSpawnUtc);
  const liveValidityFloorMs = nowMs - Math.max(20 * 60_000, durationMs);
  if (nextSpawnMs !== null && nextSpawnMs > liveValidityFloorMs) {
    const rawSrc = String(timer?.spawnSource || 'live-server').toLowerCase();
    const isManualMatch = Boolean(
      localEntry &&
      localEntry.source === 'manual' &&
      Number.isFinite(localEntry.respawnAtMs) &&
      Math.abs(localEntry.respawnAtMs - nextSpawnMs) <= 15_000
    );
    const spawnSource = isManualMatch
      ? 'manual'
      : (rawSrc === 'npcap-kill' || rawSrc === 'npcap')
        ? 'npcap-kill'
        : rawSrc === 'schedule'
          ? 'schedule'
          : 'live-server';

    const observedMs = isManualMatch
      ? localEntry?.killedAtMs ?? serverObservedMs
      : (serverObservedMs ?? serverKilledMs ?? localEntry?.killedAtMs ?? null);

    if (nowMs >= nextSpawnMs && nowMs < nextSpawnMs + durationMs) {
      const remainingSec = Math.max(0, Math.ceil((nextSpawnMs + durationMs - nowMs) / 1000));
      const elapsedPct = Math.min(100, Math.max(0, ((nowMs - nextSpawnMs) / durationMs) * 100));
      return {
        isActive: true,
        secondsRemaining: remainingSec,
        nextAt: new Date(nextSpawnMs),
        endsAt: new Date(nextSpawnMs + durationMs),
        formattedCountdown: formatCountdownPretty(remainingSec),
        progressPercent: elapsedPct,
        isKillSynced: spawnSource === 'npcap-kill' || spawnSource === 'manual',
        killedAtMs: serverKilledMs ?? localEntry?.killedAtMs ?? null,
        observedAtMs: observedMs,
        spawnSource
      };
    }

    if (nextSpawnMs > nowMs) {
      const remainingSec = Math.max(0, Math.ceil((nextSpawnMs - nowMs) / 1000));
      const intervalSec = Math.max(1, Number(timer?.intervalHours) || 4) * 3600;
      const progressPercent = Math.min(100, Math.max(0, (1 - remainingSec / intervalSec) * 100));
      return {
        isActive: false,
        secondsRemaining: remainingSec,
        nextAt: new Date(nextSpawnMs),
        endsAt: new Date(nextSpawnMs + durationMs),
        formattedCountdown: formatCountdownPretty(remainingSec),
        progressPercent,
        isKillSynced: spawnSource === 'npcap-kill' || spawnSource === 'manual',
        killedAtMs: serverKilledMs ?? localEntry?.killedAtMs ?? null,
        observedAtMs: observedMs,
        spawnSource
      };
    }
  }

  let effectiveKilledMs = null;
  let killSyncSource = null;

  if (serverKilledMs !== null && localEntry && Number.isFinite(localEntry.killedAtMs)) {
    if (Math.abs(localEntry.killedAtMs - serverKilledMs) <= 10_000) {
      effectiveKilledMs = localEntry.killedAtMs;
      killSyncSource = localEntry.source === 'npcap' ? 'npcap' : 'manual';
    } else if (serverKilledMs > localEntry.killedAtMs) {
      effectiveKilledMs = serverKilledMs;
      killSyncSource = 'npcap';
    } else {
      effectiveKilledMs = localEntry.killedAtMs;
      killSyncSource = localEntry.source === 'npcap' ? 'npcap' : 'manual';
    }
  } else if (serverKilledMs !== null) {
    effectiveKilledMs = serverKilledMs;
    killSyncSource = 'npcap';
  } else if (localEntry && Number.isFinite(localEntry.killedAtMs)) {
    effectiveKilledMs = localEntry.killedAtMs;
    killSyncSource = localEntry.source === 'npcap' ? 'npcap' : 'manual';
  }

  if (effectiveKilledMs !== null && isKillSyncSupported(timer)) {
    const intervalH = Math.max(1, Number(timer?.intervalHours) || Number(localEntry?.intervalHours) || 4);
    const intervalMs = intervalH * 3600_000;
    const spawnSource = killSyncSource === 'npcap' ? 'npcap-kill' : 'manual';

    let spawnMs = effectiveKilledMs + intervalMs;
    if (nowMs >= spawnMs + durationMs) {
      const elapsedCycles = Math.floor((nowMs - spawnMs) / intervalMs) + 1;
      spawnMs += elapsedCycles * intervalMs;
    }

    if (nowMs >= spawnMs && nowMs < spawnMs + durationMs) {
      const remainingSec = Math.max(0, Math.ceil((spawnMs + durationMs - nowMs) / 1000));
      return {
        isActive: true,
        secondsRemaining: remainingSec,
        nextAt: new Date(spawnMs),
        endsAt: new Date(spawnMs + durationMs),
        formattedCountdown: formatCountdownPretty(remainingSec),
        progressPercent: Math.min(100, Math.max(0, ((nowMs - spawnMs) / durationMs) * 100)),
        isKillSynced: true,
        killedAtMs: effectiveKilledMs,
        observedAtMs: effectiveKilledMs,
        spawnSource
      };
    }

    const remainingSec = Math.max(0, Math.ceil((spawnMs - nowMs) / 1000));
    return {
      isActive: false,
      secondsRemaining: remainingSec,
      nextAt: new Date(spawnMs),
      endsAt: new Date(spawnMs + durationMs),
      formattedCountdown: formatCountdownPretty(remainingSec),
      progressPercent: Math.min(100, Math.max(0, (1 - remainingSec / (intervalMs / 1000)) * 100)),
      isKillSynced: true,
      killedAtMs: effectiveKilledMs,
      observedAtMs: effectiveKilledMs,
      spawnSource
    };
  }

  if (ctx?.computeNextOccurrence) {
    const base = ctx.computeNextOccurrence(timer, nowDate);
    return {
      ...base,
      formattedCountdown: formatCountdownPretty(base.secondsRemaining),
      isKillSynced: effectiveKilledMs !== null,
      killedAtMs: effectiveKilledMs,
      observedAtMs: serverObservedMs ?? effectiveKilledMs,
      spawnSource: base.spawnSource || 'schedule'
    };
  }

  return {
    isActive: false,
    secondsRemaining: 3600,
    nextAt: new Date(nowMs + 3600_000),
    endsAt: new Date(nowMs + 4800_000),
    formattedCountdown: '1h 00m 00s',
    progressPercent: 0,
    isKillSynced: false,
    killedAtMs: null,
    observedAtMs: null,
    spawnSource: 'schedule'
  };
}

// ==================== VISUAL BOSS PORTRAIT CREST & EVENT ICONS ====================

function renderBossPortraitHtml(item, regionKey, faction) {
  const isWorld = normalizeCategory(item.category) === 'WorldBoss';
  const isEndgame = Number(item.intervalHours) >= 8 || Number(item.level) >= 61;
  const facColor = faction === 'Asmodian' ? '#a855f7' : (faction === 'Elyos' ? '#fbbf24' : '#38bdf8');
  const bgStyle = isWorld
    ? 'background:linear-gradient(135deg, rgba(168,85,247,0.34), rgba(244,63,94,0.22));border-color:rgba(192,132,252,0.52);'
    : isEndgame
      ? 'background:linear-gradient(135deg, rgba(239,68,68,0.28), rgba(249,115,22,0.18));border-color:rgba(251,146,60,0.5);'
      : faction === 'Elyos'
        ? 'background:linear-gradient(135deg, rgba(56,189,248,0.22), rgba(245,158,11,0.16));border-color:rgba(251,191,36,0.38);'
        : 'background:linear-gradient(135deg, rgba(139,92,246,0.24), rgba(30,41,59,0.85));border-color:rgba(167,139,250,0.38);';

  const emblemColor = isWorld ? '#e9d5ff' : (isEndgame ? '#fed7aa' : (faction === 'Elyos' ? '#fef08a' : '#ddd6fe'));
  const svgEmblem = isWorld
    ? `<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="${emblemColor}" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M12 2l3 6 6-2-3 8 2 7-8-3-8 3 2-7-3-8 6 2 3-6z"/></svg>`
    : isEndgame
      ? `<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="${emblemColor}" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3l7 4v5c0 4.5-3 7.8-7 9-4-1.2-7-4.5-7-9V7l7-4z"/><path d="M9 11l3 3 3-3"/></svg>`
      : `<svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="${emblemColor}" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="11" r="6"/><path d="M9 17l-2 4h10l-2-4"/><path d="M9.5 10.5h.01M14.5 10.5h.01"/></svg>`;

  const facTitle = faction === 'Asmodian' ? 'Asmodian' : (faction === 'Elyos' ? 'Elyos' : 'Reshanta / Abyss');
  return `
    <div class="a2t-boss-avatar" style="${bgStyle}" title="${esc(item.name)} · ${esc(facTitle)}">
      ${svgEmblem}
      <span class="a2t-fac-dot" style="background:${facColor};" title="${esc(facTitle)}"></span>
    </div>
  `;
}

function getEventIconMeta(item) {
  const id = String(item?.id || '').toLowerCase();
  if (id === 'tmr-shugo') return { glyph: '🦊', bg: 'rgba(250,204,21,0.16)', border: 'rgba(250,204,21,0.45)' };
  if (id === 'tmr-siege') return { glyph: '⚔️', bg: 'rgba(239,68,68,0.16)', border: 'rgba(248,113,113,0.45)' };
  if (id === 'tmr-spacetime') return { glyph: '🌀', bg: 'rgba(56,189,248,0.16)', border: 'rgba(56,189,248,0.45)' };
  if (id === 'tmr-dim-inv') return { glyph: '🔮', bg: 'rgba(168,85,247,0.18)', border: 'rgba(192,132,252,0.45)' };
  if (id === 'tmr-arena') return { glyph: '🛡️', bg: 'rgba(244,63,94,0.16)', border: 'rgba(251,113,133,0.45)' };
  if (id === 'tmr-daily-reset') return { glyph: '🌅', bg: 'rgba(20,184,166,0.16)', border: 'rgba(45,212,191,0.45)' };
  if (id === 'tmr-weekly-reset') return { glyph: '📅', bg: 'rgba(34,197,94,0.16)', border: 'rgba(74,222,128,0.45)' };
  if (id === 'tmr-kaira' || id === 'tmr-wb-executor-kaira') return { glyph: '👁️', bg: 'rgba(192,132,252,0.18)', border: 'rgba(192,132,252,0.48)' };
  if (id === 'tmr-wb-argo' || id === 'tmr-wb-executor-argo') return { glyph: '🌬️', bg: 'rgba(56,189,248,0.16)', border: 'rgba(56,189,248,0.48)' };
  if (id.includes('nahma')) return { glyph: '👑', bg: 'rgba(249,115,22,0.18)', border: 'rgba(251,146,60,0.5)' };
  if (id.includes('siege') || id.includes('executor')) return { glyph: '🏰', bg: 'rgba(244,63,94,0.18)', border: 'rgba(251,113,133,0.5)' };
  if (id === 'tmr-abyss-supply') return { glyph: '📦', bg: 'rgba(45,212,191,0.16)', border: 'rgba(45,212,191,0.45)' };
  return { glyph: '⏳', bg: 'rgba(129,140,248,0.16)', border: 'rgba(129,140,248,0.45)' };
}

function renderDropIconsHtml(item, t) {
  const drops = Array.isArray(item?.drops) && item.drops.length > 0
    ? item.drops.slice(0, 5)
    : (Array.isArray(item?.dropIcons) ? item.dropIcons.slice(0, 5).map((url, idx) => ({
        name: item?.dropNames?.[idx] || t('Boss-Drop', 'Boss Drop'),
        iconUrl: url,
        grade: idx < 2 ? 'Heroic' : 'Unique'
      })) : []);

  if (drops.length === 0) {
    return `<span class="muted" style="font-size:0.74rem;">—</span>`;
  }

  return `
    <div class="a2-drop-icons">
      ${drops.map((d) => {
        const gradeKey = GRADE_STYLE[d.grade] ? d.grade : 'Unique';
        const gs = GRADE_STYLE[gradeKey];
        const gradeLocalized = gradeKey === 'Heroic'
          ? t('Heroisch', 'Heroic')
          : gradeKey === 'Unique'
            ? t('Einzigartig', 'Unique')
            : gradeKey === 'Special'
              ? t('Spezial', 'Special')
              : t('Selten', 'Rare');
        const label = d.name || t('Boss-Drop', 'Boss Drop');
        const initials = label.split(/\s+/).map((w) => w[0] || '').join('').slice(0, 2).toUpperCase() || 'IT';
        return `
          <span class="a2t-drop-sq" style="border-color:${gs.border};background:${gs.bg};" title="${esc(`${label} (${gradeLocalized})`)}">
            ${d.iconUrl
              ? `<img src="${esc(d.iconUrl)}" alt="${esc(label)}" loading="lazy" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span class="a2t-drop-fallback" style="display:none;color:${gs.text};">${esc(initials)}</span>`
              : `<span class="a2t-drop-fallback" style="color:${gs.text};">${esc(initials)}</span>`}
          </span>
        `;
      }).join('')}
    </div>
  `;
}

// ==================== DATA SELECTION FOR TAB 1 (BOSSES) & TAB 2 (EVENTS) ====================

function getBossItems(ctx, now) {
  const all = Array.isArray(ctx.state?.timers) ? ctx.state.timers : [];
  const srvCtx = getActiveCharacterServerContext(ctx);
  const ownFac = srvCtx.ownFaction; // 'Asmodian' | 'Elyos'

  // Field Bosses + World/Abyss Bosses appear in the Field Bosses table
  const allBosses = all.filter((tm) => {
    const cat = normalizeCategory(tm.category);
    return cat === 'FieldBoss' || cat === 'WorldBoss';
  });

  // Faction scope: own faction + Shared Abyss by default; include opposing faction when toggle is ON
  const factionScoped = allBosses.filter((tm) => {
    const fac = detectBossFaction(tm);
    if (ui.showOpposingFaction) return true;
    return fac === 'Shared' || fac === ownFac;
  });

  // Live counts per zone pill
  const zoneCounts = {};
  for (const rk of REGION_DISPLAY_ORDER) zoneCounts[rk] = 0;
  for (const tm of factionScoped) {
    const rk = detectBossRegionKey(tm);
    if (rk in zoneCounts) zoneCounts[rk] += 1;
  }

  // Filter by selected zone pill
  const zoneScoped = ui.zoneFilter !== 'all'
    ? factionScoped.filter((tm) => detectBossRegionKey(tm) === ui.zoneFilter)
    : factionScoped;

  // Search matches boss name, map spot, region, mobCode, AND drop item names
  const q = (ui.search || '').trim().toLowerCase();
  const searched = q
    ? zoneScoped.filter((tm) => {
        const dropText = Array.isArray(tm.drops)
          ? tm.drops.map((d) => `${d.name || ''} ${d.nameEn || ''} ${d.nameDe || ''}`).join(' ')
          : (Array.isArray(tm.dropNames) ? tm.dropNames.join(' ') : '');
        const hay = `${tm.name || ''} ${tm.mapSpot || ''} ${tm.zone || ''} ${tm.region || ''} ${tm.notes || ''} ${tm.mobCode || ''} ${dropText}`.toLowerCase();
        return hay.includes(q);
      })
    : zoneScoped;

  const isEn = isEnLang(ctx);
  const enriched = searched.map((item) => ({
    item,
    occ: computeOcc(ctx, item, now),
    regionKey: detectBossRegionKey(item),
    faction: detectBossFaction(item),
    regionLabel: getRegionLabel(detectBossRegionKey(item), isEn),
    // On Field Bosses tab, `favorite` represents active tracked alert (moves cleanly between Alerts on / No alert)
    alertOn: Boolean(item.favorite)
  }));

  const sortList = (arr) => arr.sort((a, b) => {
    if (ui.sortBy === 'name') {
      return String(a.item.name || '').localeCompare(String(b.item.name || ''));
    }
    if (ui.sortBy === 'region') {
      const rCmp = a.regionLabel.localeCompare(b.regionLabel);
      if (rCmp !== 0) return rCmp;
      return a.occ.secondsRemaining - b.occ.secondsRemaining;
    }
    // Default: status (SPAWNED first, then soonest countdown)
    if (a.occ.isActive !== b.occ.isActive) return a.occ.isActive ? -1 : 1;
    return a.occ.secondsRemaining - b.occ.secondsRemaining;
  });

  const alertsOn = sortList(enriched.filter((e) => e.alertOn));
  const noAlert = sortList(enriched.filter((e) => !e.alertOn));
  const spawnedCount = factionScoped.reduce((acc, tm) => acc + (computeOcc(ctx, tm, now).isActive ? 1 : 0), 0);

  return {
    totalBosses: factionScoped.length,
    zoneCounts,
    alertsOn,
    noAlert,
    spawnedCount,
    ownFaction: ownFac
  };
}

function getEventAlertItems(ctx, now) {
  const all = Array.isArray(ctx.state?.timers) ? ctx.state.timers : [];
  // Include all Events + WorldBosses + Custom timers in Event Alerts (so Shugo, Artifact Siege,
  // Spacetime Rift, Dimensional Invasion, Battlefield, Daily/Weekly Reset, Watcher Kaira, Argo,
  // Siege Bosses, Middle Reshanta Siege Bosses, Guardian Lord Nahma are all managed here!)
  const candidates = all.filter((tm) => {
    const cat = normalizeCategory(tm.category);
    return cat === 'Events' || cat === 'WorldBoss' || cat === 'Custom';
  });

  const orderIdx = (id) => {
    const i = EVENT_TAB_ORDER.indexOf(String(id || '').toLowerCase());
    return i >= 0 ? i : 999;
  };

  const mapped = candidates.map((item) => ({
    item,
    occ: computeOcc(ctx, item, now),
    alertOn: Boolean(item.alertEnabled)
  }));

  const sortEvents = (arr) => arr.sort((a, b) => {
    if (a.occ.isActive !== b.occ.isActive) return a.occ.isActive ? -1 : 1;
    const oa = orderIdx(a.item.id);
    const ob = orderIdx(b.item.id);
    if (oa !== ob) return oa - ob;
    return a.occ.secondsRemaining - b.occ.secondsRemaining;
  });

  return {
    totalEvents: mapped.length,
    alertsOn: sortEvents(mapped.filter((x) => x.alertOn)),
    noAlert: sortEvents(mapped.filter((x) => !x.alertOn))
  };
}

// ==================== RENDERERS ====================

function renderAlertSettingsDrawer(ctx) {
  if (!ui.settingsOpen) return '';
  const t = getT(ctx);
  const s = ctx.state?.settings || {};
  const ov = s.overlay || {};
  const isEn = s.language === 'en';
  const voiceOn = s.voiceAlertsEnabled !== false;
  const soundOn = s.soundAlertsEnabled !== false;
  const volPct = Math.round(getEffectiveVoiceVolume(s.voiceVolume) * 100);
  const volIcon = volPct === 0 ? '🔇' : volPct < 50 ? '🔉' : '🔊';
  const voiceBadge = isEn ? 'Neural Voice (Aria / Guy EN)' : 'Neural-Stimme (Katja / Conrad DE)';

  const popEnabled = ov.timerPopupEnabled !== false;
  const leadSec = Number(ov.timerPopupLeadSeconds) || 180;
  const staySec = Number(ov.timerPopupStayAfterSpawnSeconds) || 45;
  const showField = ov.timerPopupFieldBosses !== false;
  const showWorld = ov.timerPopupWorldBosses !== false;
  const showEvents = ov.timerPopupEvents !== false;
  const dis = popEnabled ? '' : 'disabled';

  return `
    <div class="a2t-settings-drawer" data-alert-settings-drawer>
      <div class="flex-between flex-wrap" style="gap:8px;">
        <div style="display:flex;align-items:center;gap:8px;">
          <strong style="font-size:0.9rem;color:#f8fafc;">⚙ ${t('Alarm- & Overlay-Einstellungen', 'Alert & Overlay Settings')}</strong>
          <span class="badge badge-accent" style="font-size:0.69rem;">🎙 ${voiceBadge}</span>
        </div>
        <div style="display:flex;align-items:center;gap:6px;">
          <button type="button" class="btn btn-primary btn-xs" data-open-new-timer>+ ${t('Neuer Timer', 'New Timer')}</button>
          <button type="button" class="btn btn-ghost btn-xs" data-toggle-alert-settings>✕</button>
        </div>
      </div>

      <!-- Row 1: Neural Voice, Chime & Volume -->
      <div class="a2t-settings-row">
        <div style="display:flex;align-items:center;gap:14px;flex-wrap:wrap;">
          <label style="display:inline-flex;align-items:center;gap:8px;cursor:pointer;">
            <span class="a2-switch is-sm"><input type="checkbox" data-voice-toggle ${voiceOn ? 'checked' : ''} /><span class="a2-switch-track"></span></span>
            <span style="font-size:0.8rem;font-weight:700;">🗣 ${t('Natürliche Sprach-Alerts', 'Natural Voice Alerts')}</span>
          </label>
          <label style="display:inline-flex;align-items:center;gap:8px;cursor:pointer;">
            <span class="a2-switch is-sm"><input type="checkbox" data-sound-toggle ${soundOn ? 'checked' : ''} /><span class="a2-switch-track"></span></span>
            <span style="font-size:0.8rem;font-weight:650;">🔔 ${t('Signalton', 'Chime')}</span>
          </label>
          <div style="display:inline-flex;align-items:center;gap:6px;padding:3px 9px;border-radius:999px;background:rgba(15,23,42,0.85);border:1px solid rgba(var(--accent-rgb,129,140,248),0.35);">
            <button type="button" class="btn btn-ghost btn-xs" data-timers-voice-mute style="padding:0 2px;min-height:auto;" title="${t('Stummschalten / Ton an', 'Mute / Unmute')}">
              <span data-timers-voice-icon>${volIcon}</span>
            </button>
            <input type="range" min="0" max="100" step="1" value="${volPct}" data-timers-voice-volume aria-label="${t('Sprach-Lautstärke', 'Voice Volume')}" style="width:82px;accent-color:var(--accent);cursor:pointer;" />
            <span class="mono" data-timers-voice-pct style="font-size:0.74rem;font-weight:800;min-width:34px;text-align:right;color:${volPct === 0 ? '#f87171' : '#f8fafc'};">${volPct}%</span>
          </div>
        </div>
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          <button type="button" class="btn btn-xs" data-test-voice ${ui.testingVoice || ui.testingQueue ? 'disabled' : ''}>
            🔊 ${ui.testingVoice ? t('Spiele ab…', 'Speaking…') : t('Stimme testen', 'Test Voice')}
          </button>
          <button type="button" class="btn btn-xs" data-test-voice-queue ${ui.testingVoice || ui.testingQueue ? 'disabled' : ''}>
            📋 ${ui.testingQueue ? t('Queue läuft…', 'Playing Queue…') : t('2 Alerts testen', 'Test 2-Alert Queue')}
          </button>
        </div>
      </div>

      <!-- Row 2: Overlay Spawn Popups -->
      <div class="a2t-settings-row" style="border-color:${popEnabled ? 'rgba(245,158,11,0.32)' : 'rgba(148,163,184,0.12)'};">
        <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;">
          <label style="display:inline-flex;align-items:center;gap:8px;cursor:pointer;">
            <span class="a2-switch is-sm"><input type="checkbox" data-timer-popup-bool="timerPopupEnabled" ${popEnabled ? 'checked' : ''} /><span class="a2-switch-track"></span></span>
            <span style="font-size:0.8rem;font-weight:700;">🪟 ${t('Overlay Spawn-Popups', 'Overlay Spawn Popups')}</span>
          </label>
          <div style="display:inline-flex;align-items:center;gap:7px;flex-wrap:wrap;font-size:0.76rem;${popEnabled ? '' : 'opacity:0.45;'}">
            <span class="muted">${t('Vorlauf:', 'Lead:')}</span>
            <select class="a2t-select a2t-select-xs" data-timer-popup-num="timerPopupLeadSeconds" ${dis}>
              <option value="60" ${leadSec === 60 ? 'selected' : ''}>1 ${t('Min.', 'min')}</option>
              <option value="180" ${leadSec === 180 ? 'selected' : ''}>3 ${t('Min.', 'min')}</option>
              <option value="300" ${leadSec === 300 ? 'selected' : ''}>5 ${t('Min.', 'min')}</option>
              <option value="600" ${leadSec === 600 ? 'selected' : ''}>10 ${t('Min.', 'min')}</option>
            </select>
            <span class="muted">${t('Anzeigedauer:', 'Stay:')}</span>
            <select class="a2t-select a2t-select-xs" data-timer-popup-num="timerPopupStayAfterSpawnSeconds" ${dis}>
              <option value="30" ${staySec === 30 ? 'selected' : ''}>30s</option>
              <option value="45" ${staySec === 45 ? 'selected' : ''}>45s</option>
              <option value="60" ${staySec === 60 ? 'selected' : ''}>60s</option>
            </select>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.72rem;">
              <input type="checkbox" data-timer-popup-bool="timerPopupFieldBosses" ${showField ? 'checked' : ''} ${dis} />
              <span>👹 ${t('Fieldbosse', 'Field Bosses')}</span>
            </label>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.72rem;">
              <input type="checkbox" data-timer-popup-bool="timerPopupWorldBosses" ${showWorld ? 'checked' : ''} ${dis} />
              <span>👑 ${t('World-Bosse', 'World Bosses')}</span>
            </label>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.72rem;">
              <input type="checkbox" data-timer-popup-bool="timerPopupEvents" ${showEvents ? 'checked' : ''} ${dis} />
              <span>🌐 ${t('Events', 'Events')}</span>
            </label>
          </div>
        </div>
        <button type="button" class="btn btn-xs" data-test-timer-popup ${ui.testingPopup ? 'disabled' : ''} style="border-color:rgba(245,158,11,0.55);color:#fde68a;">
          🔔 ${ui.testingPopup ? t('Sende Popup…', 'Sending Popup…') : t('Spawn-Popup testen', 'Test Spawn Popup')}
        </button>
      </div>
    </div>
  `;
}

function renderTimerModalHtml(ctx) {
  const t = getT(ctx);
  if (!ui.timerModalOpen || !ui.timerDraft) return '';
  const d = ui.timerDraft;
  const st = d.scheduleType || 'hourly';
  const normCat = normalizeCategory(d.category);
  const isEn = isEnLang(ctx);
  const dayNames = isEn ? WEEKDAYS_EN : WEEKDAYS_DE;
  const selectedDays = new Set(Array.isArray(d.daysOfWeek) ? d.daysOfWeek.map(Number) : []);

  return `
    <div class="card" style="border-color:rgba(var(--accent-rgb),0.55);padding:14px 16px;">
      <div class="flex-between" style="margin-bottom:10px;">
        <h3 class="card-title">${ui.editingTimerId ? t('Timer bearbeiten', 'Edit Timer') : t('Neuen Timer erstellen', 'Create New Timer')}</h3>
        <button type="button" class="btn btn-ghost btn-xs" data-close-timer-form>✕</button>
      </div>
      <form data-timer-form class="stack">
        <div class="grid-3">
          <div class="form-group">
            <label class="form-label">${t('Name', 'Name')} *</label>
            <input class="input" name="name" required value="${esc(d.name)}" placeholder="${t('z.B. Immortal Gartua', 'e.g. Immortal Gartua')}" />
          </div>
          <div class="form-group">
            <label class="form-label">${t('Kategorie', 'Category')}</label>
            <select class="select" name="category">
              ${TIMER_CATEGORIES.map((cat) => `<option value="${cat}" ${normCat === cat ? 'selected' : ''}>${esc(categoryLabel(cat, t))}</option>`).join('')}
            </select>
          </div>
          <div class="form-group">
            <label class="form-label">${t('Zone / Gebiet', 'Zone / Area')}</label>
            <input class="input" name="zone" value="${esc(d.zone)}" placeholder="${t('z.B. Morheim / Lower Reshanta', 'e.g. Morheim / Lower Reshanta')}" />
          </div>
        </div>
        <div class="grid-3">
          <div class="form-group">
            <label class="form-label">${t('Zeitplan-Typ', 'Schedule Type')}</label>
            <select class="select" name="scheduleType" data-timer-schedule-type>
              <option value="hourly" ${st === 'hourly' ? 'selected' : ''}>${t('Stündlich (Minute :MM)', 'Hourly (Minute :MM)')}</option>
              <option value="interval_hours" ${st === 'interval_hours' ? 'selected' : ''}>${t('Alle X Stunden / Respawn (UTC)', 'Every X Hours / Respawn (UTC)')}</option>
              <option value="daily_utc" ${st === 'daily_utc' ? 'selected' : ''}>${t('Täglich (UTC Uhrzeit)', 'Daily (UTC Time)')}</option>
              <option value="weekly_utc" ${st === 'weekly_utc' ? 'selected' : ''}>${t('Wöchentlich (Wochentage + UTC)', 'Weekly (Days + UTC)')}</option>
            </select>
          </div>
          <div class="form-group">
            <label class="form-label">${t('Minute (0-59)', 'Minute (0-59)')}</label>
            <input class="input mono" name="minuteOfHour" type="number" min="0" max="59" value="${Number(d.minuteOfHour || 0)}" />
          </div>
          <div class="form-group">
            <label class="form-label">${t('Dauer (Minuten)', 'Duration (Minutes)')}</label>
            <input class="input mono" name="durationMinutes" type="number" min="1" max="360" value="${Number(d.durationMinutes || 20)}" />
          </div>
        </div>
        <div class="grid-3">
          ${st === 'interval_hours' ? `
            <div class="form-group">
              <label class="form-label">${t('Intervall / Respawn (Stunden)', 'Interval / Respawn (Hours)')}</label>
              <input class="input mono" name="intervalHours" type="number" min="1" max="48" value="${Number(d.intervalHours || 4)}" />
            </div>` : ''}
          ${st !== 'hourly' ? `
            <div class="form-group">
              <label class="form-label">${t('Start-Stunde (UTC 0-23)', 'Anchor Hour (UTC 0-23)')}</label>
              <input class="input mono" name="anchorHourUtc" type="number" min="0" max="23" value="${Number(d.anchorHourUtc || 0)}" />
            </div>` : ''}
          <div class="form-group">
            <label class="form-label">${t('Akzentfarbe', 'Accent Color')}</label>
            <input type="color" name="color" value="${esc(d.color || '#818cf8')}" style="width:100%;height:36px;" />
          </div>
        </div>
        ${st === 'weekly_utc' ? `
          <div class="form-group">
            <label class="form-label">${t('Wochentage (UTC)', 'Days of Week (UTC)')}</label>
            <div class="flex-wrap">
              ${dayNames.map((label, idx) => `
                <label class="pill" style="cursor:pointer;">
                  <input type="checkbox" name="daysOfWeek" value="${idx}" ${selectedDays.has(idx) ? 'checked' : ''} />
                  <span>${label}</span>
                </label>`).join('')}
            </div>
          </div>` : ''}
        <div class="form-group">
          <label class="form-label">${t('Notizen / Belohnungen', 'Notes / Rewards')}</label>
          <input class="input" name="notes" value="${esc(d.notes)}" placeholder="${t('z.B. Heroic-Gear, Amplify Stones & Soulstones', 'e.g. Heroic Gear, Amplify Stones & Soulstones')}" />
        </div>
        <div class="flex-between flex-wrap">
          <div class="flex gap-md flex-wrap">
            <label style="display:inline-flex;align-items:center;gap:8px;cursor:pointer;">
              <span class="a2-switch is-sm"><input type="checkbox" name="alertEnabled" ${d.alertEnabled !== false ? 'checked' : ''} /><span class="a2-switch-track"></span></span>
              <span>🔔 ${t('Alarm aktiv', 'Alert enabled')}</span>
            </label>
            <label style="display:inline-flex;align-items:center;gap:8px;cursor:pointer;">
              <span class="a2-switch is-sm"><input type="checkbox" name="favorite" ${d.favorite ? 'checked' : ''} /><span class="a2-switch-track"></span></span>
              <span>★ ${t('Im Fieldboss-Overlay anpinnen', 'Pin to Boss Overlay')}</span>
            </label>
          </div>
          <div class="flex gap-sm">
            <button type="button" class="btn btn-ghost" data-close-timer-form>${t('Abbrechen', 'Cancel')}</button>
            <button type="submit" class="btn btn-primary btn-cta">💾 ${t('Timer speichern', 'Save Timer')}</button>
          </div>
        </div>
      </form>
    </div>
  `;
}

function renderBossLocationPopover(ctx) {
  if (!ui.pinnedPopoverBossId) return '';
  const t = getT(ctx);
  const isEn = isEnLang(ctx);
  const item = (ctx.state?.timers || []).find((x) => x.id === ui.pinnedPopoverBossId);
  if (!item) return '';

  const rk = detectBossRegionKey(item);
  const rm = REGION_META[rk] || REGION_META.global;
  const occ = computeOcc(ctx, item, new Date());
  const drops = Array.isArray(item.drops) ? item.drops : [];

  return `
    <div class="a2t-map-popover" data-boss-map-popover>
      <div class="flex-between flex-wrap" style="gap:10px;margin-bottom:10px;">
        <div style="display:flex;align-items:center;gap:10px;">
          ${renderBossPortraitHtml(item, rk, detectBossFaction(item))}
          <div>
            <div style="font-size:0.95rem;font-weight:800;color:#fff;display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
              <span>${esc(item.name)}</span>
              ${item.level > 0 ? `<span class="badge" style="font-size:0.68rem;">Lv. ${Number(item.level)}</span>` : ''}
              <span class="a2t-region-pill" style="background:${rm.bg};border-color:${rm.border};color:${rm.text};">${esc(isEn ? rm.en : rm.de)}</span>
            </div>
            <div style="font-size:0.78rem;color:#cbd5e1;margin-top:2px;">
              📍 <strong>${esc(item.mapSpot || item.zone || (isEn ? rm.en : rm.de))}</strong>
              ${item.coords ? ` · <span class="mono" style="color:#7dd3fc;">${esc(item.coords)}</span>` : ''}
              ${item.mobCode > 0 ? ` · <span class="mono muted">#${Number(item.mobCode)}</span>` : ''}
            </div>
          </div>
        </div>
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          ${isKillSyncSupported(item) ? `
            <button type="button" class="btn btn-xs" data-timer-mark-killed="${esc(item.id)}" style="border-color:rgba(249,115,22,0.5);color:#fed7aa;">
              ☠ ${t('Jetzt besiegt', 'Mark Killed Now')}
            </button>
            ${occ.isKillSynced ? `<button type="button" class="btn btn-ghost btn-xs" data-timer-reset-kill="${esc(item.id)}">↺ ${t('Reset', 'Reset')}</button>` : ''}
          ` : ''}
          <button type="button" class="btn btn-ghost btn-xs" data-timer-edit="${esc(item.id)}">✎ ${t('Bearbeiten', 'Edit')}</button>
          <button type="button" class="btn btn-ghost btn-xs" data-close-map-popover>✕</button>
        </div>
      </div>

      ${drops.length > 0 ? `
        <div style="display:flex;flex-wrap:wrap;gap:8px;margin-top:8px;">
          ${drops.map((d) => {
            const gs = GRADE_STYLE[d.grade] || GRADE_STYLE.Unique;
            return `
              <div style="display:inline-flex;align-items:center;gap:7px;padding:4px 9px 4px 5px;border-radius:8px;background:rgba(7,11,20,0.75);border:1px solid ${gs.border}55;">
                <span class="a2t-drop-sq" style="width:24px;height:24px;border-color:${gs.border};background:${gs.bg};">
                  ${d.iconUrl ? `<img src="${esc(d.iconUrl)}" alt="${esc(d.name)}" loading="lazy" onerror="this.style.display='none'" />` : ''}
                </span>
                <span style="font-size:0.75rem;font-weight:650;color:${gs.text};">${esc(d.name)}</span>
              </div>
            `;
          }).join('')}
        </div>
      ` : ''}
    </div>
  `;
}

function renderBossTableRows(rows, ctx) {
  const t = getT(ctx);
  const lang = isEnLang(ctx) ? 'en' : 'de';
  const isEn = lang === 'en';

  return rows.map(({ item, occ, regionKey, faction, regionLabel, alertOn }) => {
    const rm = REGION_META[regionKey] || REGION_META.global;
    const isSoon = !occ.isActive && occ.secondsRemaining <= 600;
    const lvText = Number(item.level) > 0 ? `Lv. ${Number(item.level)}` : (normalizeCategory(item.category) === 'WorldBoss' ? 'Lv. 62' : 'Lv. 55');
    const spotRaw = String(item.mapSpot || item.zone || regionLabel);
    const spotShort = spotRaw.includes('·') ? spotRaw.split('·').slice(1).join('·').trim() : spotRaw;

    const ageStr = formatRelativeAge(occ.observedAtMs, t);
    let syncHtml = `<span class="a2t-sync-lbl">🕒 ${t('Zeitplan', 'Schedule')}</span>`;
    if (occ.spawnSource === 'live-server') {
      syncHtml = `<span class="a2t-sync-lbl is-live" title="${t('Live per Server-Respawn synchronisiert', 'Synced live from per-server respawn data')}">🟢 ${t('Live', 'Live')}${ageStr ? ` · ${esc(ageStr)}` : ''}</span>`;
    } else if (occ.spawnSource === 'npcap-kill') {
      syncHtml = `<span class="a2t-sync-lbl is-npcap" title="${t('Live per Npcap 0x8D04 Boss-Kill erkannt', 'Detected live via Npcap 0x8D04 boss kill')}">☠ ${t('Npcap', 'Npcap')}${ageStr ? ` · ${esc(ageStr)}` : ''}</span>`;
    } else if (occ.spawnSource === 'manual') {
      syncHtml = `<span class="a2t-sync-lbl is-live">☠ ${t('Manuell', 'Manual')}${ageStr ? ` · ${esc(ageStr)}` : ''}</span>`;
    }

    const pinOpen = ui.pinnedPopoverBossId === item.id;

    return `
      <tr class="${occ.isActive ? 'is-spawned' : ''}" data-timer-id="${esc(item.id)}" data-row-kind="boss">
        <td>
          <div class="a2t-boss-cell">
            ${renderBossPortraitHtml(item, regionKey, faction)}
            <div style="min-width:0;">
              <div class="a2t-boss-name">
                <span>${esc(item.name)}</span>
                ${alertOn ? `<span style="color:#fbbf24;font-size:0.72rem;" title="${t('Im Overlay angepinnt', 'Pinned to Overlay')}">★</span>` : ''}
              </div>
              <div class="a2t-boss-sub" title="${esc(`${lvText} · ${spotRaw}`)}">${esc(lvText)} · ${esc(spotShort)}</div>
            </div>
          </div>
        </td>
        <td>
          <span class="a2t-region-pill" style="background:${rm.bg};border-color:${rm.border};color:${rm.text};">
            ${esc(regionLabel)}
          </span>
        </td>
        <td>
          <div data-timer-status-wrap>
            ${occ.isActive
              ? `<span class="a2t-status-spawned">● ${t('GESPAWNT', 'SPAWNED')}</span><div class="a2t-status-sub" data-timer-countdown>${esc(occ.formattedCountdown)}</div>`
              : `<div class="a2t-status-cd ${isSoon ? 'is-soon' : ''}" data-timer-countdown>${esc(occ.formattedCountdown)}</div><div class="a2t-status-sub" data-timer-next>${esc(formatLocalTime(occ.nextAt, lang))} · ${item.intervalHours || 4}h</div>`}
          </div>
        </td>
        <td>
          <div class="a2t-sync-cell">
            ${syncHtml}
            ${isKillSyncSupported(item) ? `
              <button type="button" class="a2t-icon-btn" style="width:24px;height:24px;font-size:0.7rem;" data-timer-mark-killed="${esc(item.id)}" title="${t('Boss gerade besiegt — Respawn ab jetzt starten', 'Mark boss killed now — start respawn timer from now')}">☠</button>
            ` : ''}
          </div>
        </td>
        <td>
          ${renderDropIconsHtml(item, t)}
        </td>
        <td>
          <div class="a2t-actions-cell">
            <button type="button" class="a2t-icon-btn ${pinOpen ? 'is-active' : ''}" data-boss-map-pin="${esc(item.id)}" title="${t('Standort & Drops anzeigen', 'Show location coordinates & drops')}">📍</button>
            <label class="a2-switch" title="${alertOn ? t('Alarm deaktivieren', 'Disable alert') : t('Alarm aktivieren & im Overlay anpinnen', 'Enable alert & pin to overlay')}">
              <input type="checkbox" data-boss-alert-switch="${esc(item.id)}" ${alertOn ? 'checked' : ''} />
              <span class="a2-switch-track"></span>
            </label>
          </div>
        </td>
      </tr>
    `;
  }).join('');
}

function renderBossGroupTable(title, count, rows, isMuted, ctx) {
  const t = getT(ctx);
  if (rows.length === 0) return '';
  return `
    <div>
      <div class="a2t-section-hdr ${isMuted ? 'is-muted' : ''}">
        <span>${esc(title)} (${count})</span>
      </div>
      <div class="a2t-table-wrap">
        <table class="a2-boss-table">
          <thead>
            <tr>
              <th>${t('Boss', 'Boss')}</th>
              <th>${t('Region', 'Region')}</th>
              <th>${t('Status', 'Status')}</th>
              <th>${t('Letzter Sync', 'Last Read / Sync')}</th>
              <th>${t('Drops', 'Drops')}</th>
              <th style="text-align:right;">${t('Aktionen', 'Alert')}</th>
            </tr>
          </thead>
          <tbody>
            ${renderBossTableRows(rows, ctx)}
          </tbody>
        </table>
      </div>
    </div>
  `;
}

function renderFieldBossesTab(ctx, now) {
  const t = getT(ctx);
  const isEn = isEnLang(ctx);
  const srvCtx = getActiveCharacterServerContext(ctx);
  const leadMin = Math.max(1, Number(ctx.state?.settings?.alertLeadMinutes) || 5);
  const bossData = getBossItems(ctx, now);

  // Visible zone pills according to own faction + optional opposing faction expand
  const visibleZones = REGION_DISPLAY_ORDER.filter((rk) => {
    const meta = REGION_META[rk];
    if (!meta) return false;
    if (meta.faction === 'Shared') return true;
    if (ui.showOpposingFaction) return true;
    return meta.faction === bossData.ownFaction;
  });

  const opposingFactionLabel = bossData.ownFaction === 'Asmodian' ? 'Elyos' : 'Asmodian';
  const totalMatches = bossData.alertsOn.length + bossData.noAlert.length;

  return `
    <!-- Toolbar: Server Badge, Lead Time, Search, Sort -->
    <div class="a2t-toolbar">
      <div class="a2t-toolbar-group">
        <span class="a2t-server-pill" title="${t('Aktiver synchronisierter Server', 'Active synced server')}">
          <span class="a2t-live-dot"></span>
          <span>${esc(srvCtx.serverName)} · ${esc(isEn ? srvCtx.regionLabelEn : srvCtx.regionLabelDe)}</span>
        </span>
        <div style="display:inline-flex;align-items:center;gap:6px;">
          <span class="muted" style="font-size:0.76rem;font-weight:650;">${t('Vorlauf:', 'Alert:')}</span>
          <select class="a2t-select" data-lead-min>
            ${[3, 5, 10, 15].map((m) => `<option value="${m}" ${leadMin === m ? 'selected' : ''}>${t(`${m} Min. vorher`, `${m} min before`)}</option>`).join('')}
          </select>
        </div>
      </div>

      <div class="a2t-toolbar-group">
        <div class="a2t-search-wrap">
          <span class="a2t-search-icon">🔍</span>
          <input
            type="text"
            data-timer-search
            value="${esc(ui.search)}"
            placeholder="${t('Bosse oder Drops suchen…', 'Search bosses or drops…')}"
          />
          ${ui.search ? `<button type="button" class="a2t-search-clear" data-clear-timer-search title="${t('Suche leeren', 'Clear search')}">✕</button>` : ''}
        </div>
        <div style="display:inline-flex;align-items:center;gap:6px;">
          <span class="muted" style="font-size:0.76rem;font-weight:650;">${t('Sortieren:', 'Sort:')}</span>
          <select class="a2t-select" data-boss-sort>
            <option value="status" ${ui.sortBy === 'status' ? 'selected' : ''}>${t('Status', 'Status')}</option>
            <option value="name" ${ui.sortBy === 'name' ? 'selected' : ''}>${t('Name', 'Name')}</option>
            <option value="region" ${ui.sortBy === 'region' ? 'selected' : ''}>${t('Region', 'Region')}</option>
          </select>
        </div>
      </div>
    </div>

    <!-- Zone Filter Pills with Live Counts + Opposing Faction Expand Toggle -->
    <div class="a2t-zone-bar">
      <button type="button" class="a2t-zone-pill ${ui.zoneFilter === 'all' ? 'active' : ''}" data-timer-zone-filter="all">
        <span>${t('Alle', 'All')}</span>
        <span class="cnt">${bossData.totalBosses}</span>
      </button>
      ${visibleZones.map((rk) => {
        const rm = REGION_META[rk];
        const cnt = bossData.zoneCounts[rk] || 0;
        const active = ui.zoneFilter === rk;
        return `
          <button type="button" class="a2t-zone-pill ${active ? 'active' : ''}" data-timer-zone-filter="${rk}"
            style="${active ? '' : `border-color:${rm.border};`}">
            <span style="width:6px;height:6px;border-radius:50%;background:${rm.text};"></span>
            <span>${esc(isEn ? rm.en : rm.de)}</span>
            <span class="cnt">${cnt}</span>
          </button>
        `;
      }).join('')}
      <button type="button" class="a2t-zone-pill a2t-faction-expand ${ui.showOpposingFaction ? 'is-on' : ''}" data-toggle-opposing-faction
        title="${t(`Auch ${opposingFactionLabel}-Zonen anzeigen`, `Also show ${opposingFactionLabel} zones`)}">
        <span>${ui.showOpposingFaction ? `✓ ${opposingFactionLabel}` : `+ ${opposingFactionLabel}`}</span>
      </button>
    </div>

    ${renderBossLocationPopover(ctx)}

    <div data-bosses-tables>
      ${totalMatches === 0 ? `
        <div class="empty-state" style="padding:28px;">
          <div style="font-weight:700;margin-bottom:4px;">${t('Keine passenden Fieldbosse gefunden', 'No matching field bosses found')}</div>
          <div class="muted" style="font-size:0.81rem;">${t('Passe den Suchbegriff oder den Zonen-Filter an.', 'Adjust your search term or zone filter.')}</div>
        </div>
      ` : `
        ${renderBossGroupTable(t('Alarme aktiv', 'Alerts on'), bossData.alertsOn.length, bossData.alertsOn, false, ctx)}
        ${renderBossGroupTable(t('Kein Alarm', 'No alert'), bossData.noAlert.length, bossData.noAlert, true, ctx)}
      `}
    </div>
  `;
}

// ==================== TAB 2: EVENT ALERTS + DROP ALERTS ====================

function renderEventTableRows(rows, ctx) {
  const t = getT(ctx);
  const globalLead = Math.max(1, Number(ctx.state?.settings?.alertLeadMinutes) || 5);

  return rows.map(({ item, occ, alertOn }) => {
    const pref = getEventPref(item.id, globalLead);
    const iconMeta = getEventIconMeta(item);
    const openMin = Math.max(1, Number(item.openDurationMinutes || item.durationMinutes) || 15);
    const openLabel = openMin >= 60
      ? t(`${Math.round(openMin / 60)} Std. geöffnet`, `Open for ${Math.round(openMin / 60)}h`)
      : t(`${openMin} Min. geöffnet`, `Open for ${openMin} minutes`);

    return `
      <tr class="${occ.isActive ? 'is-spawned' : ''}" data-timer-id="${esc(item.id)}" data-row-kind="event">
        <td>
          <div style="display:flex;align-items:center;gap:10px;min-width:210px;">
            <span class="a2t-event-icon" style="background:${iconMeta.bg};border-color:${iconMeta.border};">${iconMeta.glyph}</span>
            <div style="min-width:0;">
              <div style="font-weight:750;font-size:0.85rem;color:#f8fafc;">${esc(item.name)}</div>
              <div style="font-size:0.72rem;color:#94a3b8;margin-top:2px;">${esc(openLabel)}</div>
            </div>
          </div>
        </td>
        <td>
          <div data-timer-status-wrap>
            ${occ.isActive
              ? `<span class="a2t-status-spawned">● ${t('Offen, schließt in', 'Open, closes in')} <span data-timer-countdown>${esc(occ.formattedCountdown)}</span></span>`
              : `<div class="a2t-status-cd ${occ.secondsRemaining <= 600 ? 'is-soon' : ''}" data-timer-countdown>${esc(occ.formattedCountdown)}</div>`}
          </div>
        </td>
        <td>
          <select class="a2t-select a2t-select-xs" data-event-pref-lead="${esc(item.id)}">
            ${[3, 5, 10, 30].map((m) => `<option value="${m}" ${pref.leadMinutes === m ? 'selected' : ''}>${m} ${t('Min.', 'min')}</option>`).join('')}
          </select>
        </td>
        <td>
          <div class="a2t-sound-cell">
            <select class="a2t-select a2t-select-xs" data-event-pref-sound="${esc(item.id)}">
              <option value="voice" ${pref.sound === 'voice' ? 'selected' : ''}>${t('Stimme', 'Voice')}</option>
              <option value="chime" ${pref.sound === 'chime' ? 'selected' : ''}>${t('Chime', 'Chime')}</option>
              <option value="bell" ${pref.sound === 'bell' ? 'selected' : ''}>${t('Glocke', 'Bell')}</option>
              <option value="horn" ${pref.sound === 'horn' ? 'selected' : ''}>${t('Horn', 'Horn')}</option>
            </select>
            <button type="button" class="a2t-play-btn" data-event-test-sound="${esc(item.id)}" title="${t('Ton testen', 'Test Play')}">▶</button>
          </div>
        </td>
        <td style="text-align:center;">
          <label class="a2-switch is-sm" title="${t('Auch beim Start benachrichtigen', 'Notify again at event start')}">
            <input type="checkbox" data-event-pref-bool="atStart" data-event-id="${esc(item.id)}" ${pref.atStart ? 'checked' : ''} />
            <span class="a2-switch-track"></span>
          </label>
        </td>
        <td style="text-align:center;">
          <label class="a2-switch is-sm" title="${t('Windows- & Overlay-Popup anzeigen', 'Show Windows / Overlay Popup')}">
            <input type="checkbox" data-event-pref-bool="popup" data-event-id="${esc(item.id)}" ${pref.popup ? 'checked' : ''} />
            <span class="a2-switch-track"></span>
          </label>
        </td>
        <td style="text-align:right;">
          <label class="a2-switch" title="${alertOn ? t('Event-Alarm deaktivieren', 'Disable event alert') : t('Event-Alarm aktivieren', 'Enable event alert')}">
            <input type="checkbox" data-event-master-switch="${esc(item.id)}" ${alertOn ? 'checked' : ''} />
            <span class="a2-switch-track"></span>
          </label>
        </td>
      </tr>
    `;
  }).join('');
}

function renderEventGroupTable(title, count, rows, isMuted, ctx) {
  const t = getT(ctx);
  if (rows.length === 0) return '';
  return `
    <div>
      <div class="a2t-section-hdr ${isMuted ? 'is-muted' : ''}">
        <span>${esc(title)} (${count})</span>
      </div>
      <div class="a2t-table-wrap">
        <table class="a2-boss-table">
          <thead>
            <tr>
              <th>${t('Event', 'Event')}</th>
              <th>${t('Nächstes in', 'Next in')}</th>
              <th>${t('Warnen vor', 'Alert me')}</th>
              <th>${t('Ton', 'Sound')}</th>
              <th style="text-align:center;">${t('Zum Start', 'At start')}</th>
              <th style="text-align:center;">${t('Popup', 'Popup')}</th>
              <th style="text-align:right;">${t('Alarm', 'Alert')}</th>
            </tr>
          </thead>
          <tbody>
            ${renderEventTableRows(rows, ctx)}
          </tbody>
        </table>
      </div>
    </div>
  `;
}

function collectWatchItemSuggestions(ctx) {
  const set = new Set(CURATED_DROP_SUGGESTIONS);
  const timers = Array.isArray(ctx.state?.timers) ? ctx.state.timers : [];
  for (const tm of timers) {
    if (Array.isArray(tm.drops)) {
      for (const d of tm.drops) {
        if (d?.name) set.add(d.name);
      }
    } else if (Array.isArray(tm.dropNames)) {
      for (const n of tm.dropNames) {
        if (n) set.add(n);
      }
    }
  }
  return Array.from(set);
}

function renderDropAlertsCard(ctx) {
  const t = getT(ctx);
  const cfg = loadDropAlertsConfig();
  const q = (ui.dropSearchInput || '').trim().toLowerCase();
  const allSuggestions = collectWatchItemSuggestions(ctx);
  const filteredSuggestions = q
    ? allSuggestions
        .filter((name) => name.toLowerCase().includes(q) && !cfg.watchItems.some((w) => w.toLowerCase() === name.toLowerCase()))
        .slice(0, 7)
    : [];

  const isActive = cfg.minGrade !== 'off' || cfg.watchItems.length > 0;

  return `
    <div class="a2t-drop-card" data-drop-alerts-card>
      <div class="flex-between flex-wrap" style="gap:10px;">
        <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;">
          <span style="font-size:1.05rem;">📦</span>
          <div>
            <div style="font-weight:800;font-size:0.92rem;color:#f8fafc;display:flex;align-items:center;gap:8px;">
              <span>${t('Drop-Alarme', 'Drop Alerts')}</span>
              <span class="badge ${isActive ? 'badge-live' : 'badge-idle'}" style="font-size:0.68rem;">
                ${isActive ? t('Aktiv · Überwacht Live-Npcap-Loot', 'Active · Monitoring Live Npcap Loot') : t('Pausiert', 'Paused')}
              </span>
            </div>
            <div class="muted" style="font-size:0.75rem;margin-top:2px;">
              ${t('Spielt sofort einen Signalton & Toast ab, sobald ein Live-Npcap-Drop deine Seltenheit oder ein beobachtetes Item trifft.', 'Immediately plays a sound & toast when a live Npcap drop matches your grade filter or watched item list.')}
            </div>
          </div>
        </div>
        <button type="button" class="btn btn-xs" data-test-drop-alert style="border-color:rgba(245,158,11,0.5);color:#fde68a;">
          ▶ ${t('Drop-Alarm testen', 'Test Drop Alert')}
        </button>
      </div>

      <div style="display:flex;align-items:center;gap:12px;flex-wrap:wrap;">
        <div style="display:inline-flex;align-items:center;gap:7px;">
          <span class="muted" style="font-size:0.77rem;font-weight:700;">${t('Mindest-Grad:', 'Grade Filter:')}</span>
          <select class="a2t-select" data-drop-min-grade>
            <option value="off" ${cfg.minGrade === 'off' ? 'selected' : ''}>${t('Aus', 'Off')}</option>
            <option value="Special" ${cfg.minGrade === 'Special' ? 'selected' : ''}>${t('Spezial+', 'Special+')}</option>
            <option value="Unique" ${cfg.minGrade === 'Unique' ? 'selected' : ''}>${t('Einzigartig+', 'Unique+')}</option>
            <option value="Heroic" ${cfg.minGrade === 'Heroic' ? 'selected' : ''}>${t('Nur Heroisch', 'Heroic only')}</option>
          </select>
        </div>

        <div style="display:inline-flex;align-items:center;gap:7px;">
          <span class="muted" style="font-size:0.77rem;font-weight:700;">${t('Signal:', 'Sound:')}</span>
          <select class="a2t-select" data-drop-sound>
            <option value="chime" ${cfg.sound === 'chime' ? 'selected' : ''}>${t('Chime', 'Chime')}</option>
            <option value="bell" ${cfg.sound === 'bell' ? 'selected' : ''}>${t('Glocke', 'Bell')}</option>
            <option value="horn" ${cfg.sound === 'horn' ? 'selected' : ''}>${t('Horn', 'Horn')}</option>
            <option value="voice" ${cfg.sound === 'voice' ? 'selected' : ''}>${t('Stimme', 'Voice')}</option>
          </select>
        </div>

        <div style="position:relative;flex:1;min-width:230px;max-width:360px;">
          <div style="display:flex;gap:6px;">
            <input
              type="text"
              class="input"
              data-drop-watch-input
              value="${esc(ui.dropSearchInput)}"
              placeholder="${t('Item beobachten (z.B. Amplify Stone, Kaira)…', 'Watch item (e.g. Amplify Stone, Kaira)…')}"
              style="padding:6px 10px;font-size:0.79rem;"
            />
            <button type="button" class="btn btn-primary btn-xs" data-drop-watch-add>+ ${t('Hinzufügen', 'Add')}</button>
          </div>
          ${filteredSuggestions.length > 0 ? `
            <div class="a2t-suggest-box">
              ${filteredSuggestions.map((s) => `
                <button type="button" class="a2t-suggest-item" data-drop-suggest="${esc(s)}">
                  <span>${esc(s)}</span>
                  <span style="color:#fbbf24;font-size:0.72rem;">+ ${t('Hinzufügen', 'Add')}</span>
                </button>
              `).join('')}
            </div>
          ` : ''}
        </div>
      </div>

      <div class="a2t-watch-chips">
        <span class="muted" style="font-size:0.75rem;font-weight:700;">${t('Beobachtete Items:', 'Watched Items:')}</span>
        ${cfg.watchItems.length === 0
          ? `<span class="muted" style="font-size:0.75rem;">${t('Noch keine Items hinzugefügt.', 'No watched items added yet.')}</span>`
          : cfg.watchItems.map((name) => `
              <span class="a2t-watch-chip">
                <span>✦ ${esc(name)}</span>
                <button type="button" data-drop-watch-remove="${esc(name)}" title="${t('Entfernen', 'Remove')}">✕</button>
              </span>
            `).join('')}
      </div>
    </div>
  `;
}

function renderEventAlertsTab(ctx, now) {
  const t = getT(ctx);
  const evData = getEventAlertItems(ctx, now);

  return `
    <div style="display:flex;flex-direction:column;gap:12px;">
      ${renderEventGroupTable(t('Alarme aktiv', 'Alerts on'), evData.alertsOn.length, evData.alertsOn, false, ctx)}
      ${renderEventGroupTable(t('Kein Alarm', 'No alert'), evData.noAlert.length, evData.noAlert, true, ctx)}
      ${renderDropAlertsCard(ctx)}
    </div>
  `;
}

// ==================== MAIN DRAW ====================

function defaultTimerDraft() {
  const defaultCat = ui.tab === 'bosses' ? 'FieldBoss' : 'Events';
  return {
    id: '',
    name: '',
    category: defaultCat,
    zone: '',
    scheduleType: defaultCat === 'FieldBoss' ? 'interval_hours' : 'hourly',
    minuteOfHour: 0,
    intervalHours: defaultCat === 'FieldBoss' ? 4 : 3,
    anchorHourUtc: 0,
    daysOfWeek: [4, 6],
    durationMinutes: defaultCat === 'FieldBoss' ? 20 : 15,
    alertEnabled: true,
    favorite: ui.tab === 'bosses',
    color: defaultCategoryColor(defaultCat),
    notes: ''
  };
}

function draw(container, ctx) {
  injectTimersStyles();
  const t = getT(ctx);
  const now = new Date();
  const bossSummary = getBossItems(ctx, now);
  const eventSummary = getEventAlertItems(ctx, now);

  container.innerHTML = `
    <div class="a2t-root" data-timers-root>
      <div class="a2t-topbar">
        <div style="display:flex;align-items:center;gap:14px;flex-wrap:wrap;">
          <div>
            <h1 class="view-title" style="margin:0;font-size:1.28rem;">⏳ ${t('Boss- & Event-Timer', 'Boss & Event Timers')}</h1>
            <p class="view-subtitle" style="margin:2px 0 0;font-size:0.78rem;">${t('Live Fieldboss-Respawns, Event-Alarme & Npcap Drop-Alarme', 'Live field boss respawns, event alerts & Npcap drop alerts')}</p>
          </div>
          <div class="a2t-tabs" role="tablist">
            <button type="button" class="a2t-tab-btn ${ui.tab === 'bosses' ? 'active' : ''}" data-timer-tab="bosses">
              <span>👹 ${t('Fieldbosse', 'Field Bosses')}</span>
              <span class="a2t-tab-count">${bossSummary.totalBosses}</span>
              ${bossSummary.spawnedCount > 0 ? `<span class="badge badge-live" style="font-size:0.66rem;padding:1px 6px;">${bossSummary.spawnedCount} ${t('LIVE', 'LIVE')}</span>` : ''}
            </button>
            <button type="button" class="a2t-tab-btn ${ui.tab === 'events' ? 'active' : ''}" data-timer-tab="events">
              <span>🔔 ${t('Event-Alarme', 'Event Alerts')}</span>
              <span class="a2t-tab-count">${eventSummary.alertsOn.length}/${eventSummary.totalEvents}</span>
            </button>
          </div>
        </div>

        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          <button type="button" class="btn btn-sm" data-sync-live-timers ${ui.syncingLive ? 'disabled' : ''}>
            🔄 ${ui.syncingLive ? t('Synchronisiere…', 'Syncing…') : t('Live-Sync', 'Sync Live')}
          </button>
          <button type="button" class="btn btn-sm ${ui.settingsOpen ? 'btn-primary' : ''}" data-toggle-alert-settings>
            ⚙ ${t('Alarm-Einstellungen', 'Alert settings')}
          </button>
        </div>
      </div>

      ${renderAlertSettingsDrawer(ctx)}
      ${renderTimerModalHtml(ctx)}

      <div data-timers-tab-body>
        ${ui.tab === 'bosses' ? renderFieldBossesTab(ctx, now) : renderEventAlertsTab(ctx, now)}
      </div>
    </div>
  `;

  wireEvents(container, ctx);
}

function rerenderBossTablesOnly(container, ctx) {
  const host = container.querySelector('[data-bosses-tables]');
  if (!host) {
    draw(container, ctx);
    return;
  }
  const t = getT(ctx);
  const bossData = getBossItems(ctx, new Date());
  const totalMatches = bossData.alertsOn.length + bossData.noAlert.length;
  host.innerHTML = totalMatches === 0
    ? `
      <div class="empty-state" style="padding:28px;">
        <div style="font-weight:700;margin-bottom:4px;">${t('Keine passenden Fieldbosse gefunden', 'No matching field bosses found')}</div>
        <div class="muted" style="font-size:0.81rem;">${t('Passe den Suchbegriff oder den Zonen-Filter an.', 'Adjust your search term or zone filter.')}</div>
      </div>`
    : `
      ${renderBossGroupTable(t('Alarme aktiv', 'Alerts on'), bossData.alertsOn.length, bossData.alertsOn, false, ctx)}
      ${renderBossGroupTable(t('Kein Alarm', 'No alert'), bossData.noAlert.length, bossData.noAlert, true, ctx)}
    `;
  wireRowActions(container, ctx);
}

// ==================== API SYNC & EVENT WIRING ====================

async function syncTimersState(ctx) {
  const playNcLang = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';
  const srvCtx = getActiveCharacterServerContext(ctx);
  const list = ctx.api?.getTimers
    ? await ctx.api.getTimers(playNcLang, srvCtx.region, srvCtx.serverId || '')
    : await fetch(`/api/timers?${new URLSearchParams({
        lang: playNcLang,
        region: srvCtx.region,
        ...(srvCtx.serverId ? { serverId: String(srvCtx.serverId) } : {})
      }).toString()}`).then((r) => r.json());
  if (ctx.state) ctx.state.timers = Array.isArray(list) ? list : [];
  ui.lastSyncedKey = `${playNcLang}:${srvCtx.region}:${srvCtx.serverId}`;
  return ctx.state?.timers || [];
}

async function handleSyncLiveTimers(container, ctx) {
  const t = getT(ctx);
  if (ui.syncingLive) return;
  const srvCtx = getActiveCharacterServerContext(ctx);
  ui.syncingLive = true;
  draw(container, ctx);
  try {
    if (ctx.api?.syncLiveTimers) {
      await ctx.api.syncLiveTimers(srvCtx.region);
    } else {
      await fetch(`/api/timers/sync-live?region=${encodeURIComponent(srvCtx.region)}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ region: srvCtx.region })
      });
    }
    const list = await syncTimersState(ctx);
    const nowMs = Date.now();
    const liveCount = list.filter((tm) => {
      const ms = parseIsoMs(tm?.nextSpawnUtc);
      return ms !== null && ms > nowMs - 20 * 60_000 && tm.spawnSource === 'live-server';
    }).length;
    ctx.notify?.(
      t(
        `🔄 Live-Timer für ${srvCtx.serverName} synchronisiert (${liveCount} Live-Bosse).`,
        `🔄 Synced live timers for ${srvCtx.serverName} (${liveCount} live bosses).`
      ),
      'success',
      3200
    );
  } catch (err) {
    ctx.notify?.(err?.message || t('Live-Sync fehlgeschlagen.', 'Live timer sync failed.'), 'warn');
  } finally {
    ui.syncingLive = false;
    if (container.querySelector('[data-timers-root]')) draw(container, ctx);
  }
}

function wireRowActions(container, ctx) {
  const t = getT(ctx);
  const lang = isEnLang(ctx) ? 'en' : 'de';

  // Boss Alert iOS Switch (toggles favorite + alertEnabled via existing API)
  container.querySelectorAll('[data-boss-alert-switch]').forEach((inp) => {
    inp.addEventListener('change', async () => {
      const id = inp.getAttribute('data-boss-alert-switch');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      const nextVal = Boolean(inp.checked);
      item.favorite = nextVal;
      item.alertEnabled = nextVal;
      try {
        await ctx.api.updateTimer(id, { ...item, favorite: nextVal, alertEnabled: nextVal });
        await syncTimersState(ctx);
        ctx.notify?.(
          nextVal
            ? t(`🔔 Alarm & Overlay-Pin für ${item.name} aktiviert.`, `🔔 Alert & Overlay pin enabled for ${item.name}.`)
            : t(`🔕 Alarm für ${item.name} deaktiviert.`, `🔕 Alert disabled for ${item.name}.`),
          'info',
          2200
        );
      } catch (err) {
        ctx.notify?.(err?.message || t('Aktualisierung fehlgeschlagen.', 'Update failed.'), 'error');
      }
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    });
  });

  // Boss Map Pin Popover Toggle
  container.querySelectorAll('[data-boss-map-pin]').forEach((btn) => {
    btn.onclick = () => {
      const id = btn.getAttribute('data-boss-map-pin');
      ui.pinnedPopoverBossId = ui.pinnedPopoverBossId === id ? null : id;
      draw(container, ctx);
    };
  });

  container.querySelector('[data-close-map-popover]')?.addEventListener('click', () => {
    ui.pinnedPopoverBossId = null;
    draw(container, ctx);
  });

  // 1-Click Mark Killed Now
  container.querySelectorAll('[data-timer-mark-killed]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-mark-killed');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;

      const nowMs = Date.now();
      const intervalH = Math.max(1, Number(item.intervalHours) || 4);
      const entry = setKillSyncEntry(item.id, nowMs, intervalH, 'manual');
      const durationMin = Math.max(1, Number(item.durationMinutes) || 20);
      const anchorDate = new Date(nowMs - (durationMin + 1) * 60_000);
      const payload = {
        ...item,
        scheduleType: 'interval_hours',
        intervalHours: intervalH,
        anchorHourUtc: anchorDate.getUTCHours(),
        minuteOfHour: anchorDate.getUTCMinutes(),
        lastKilledUtc: new Date(nowMs).toISOString()
      };

      try {
        await ctx.api.updateTimer(id, payload);
        await syncTimersState(ctx);
      } catch {
        // Local kill-sync remains active
      }

      const respawnStr = formatLocalTime(new Date(entry.respawnAtMs), lang);
      ctx.notify?.(
        t(
          `☠ ${item.name} als besiegt markiert! Nächster Respawn: ${respawnStr} (${intervalH} Std.).`,
          `☠ ${item.name} marked killed! Next respawn synced for ${respawnStr} (${intervalH}h).`
        ),
        'success',
        3400
      );
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-reset-kill]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-reset-kill');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      clearKillSyncEntry(id);
      if (item && item.lastKilledUtc) {
        try {
          await ctx.api.updateTimer(id, { ...item, lastKilledUtc: '' });
          await syncTimersState(ctx);
        } catch {
          item.lastKilledUtc = '';
        }
      }
      ctx.notify?.(
        t(`↺ Respawn-Sync für ${item?.name || 'Boss'} zurückgesetzt.`, `↺ Cleared respawn sync for ${item?.name || 'boss'}.`),
        'info',
        2200
      );
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-edit]').forEach((btn) => {
    btn.onclick = () => {
      const id = btn.getAttribute('data-timer-edit');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      ui.editingTimerId = item.id;
      ui.timerDraft = { ...defaultTimerDraft(), ...item, category: normalizeCategory(item.category) };
      ui.timerModalOpen = true;
      draw(container, ctx);
    };
  });

  // Event Alerts per-row controls
  container.querySelectorAll('[data-event-pref-lead]').forEach((sel) => {
    sel.addEventListener('change', () => {
      const id = sel.getAttribute('data-event-pref-lead');
      const val = parseInt(sel.value, 10) || 5;
      updateEventPref(id, { leadMinutes: val });
    });
  });

  container.querySelectorAll('[data-event-pref-sound]').forEach((sel) => {
    sel.addEventListener('change', () => {
      const id = sel.getAttribute('data-event-pref-sound');
      updateEventPref(id, { sound: sel.value || 'voice' });
    });
  });

  container.querySelectorAll('[data-event-test-sound]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-event-test-sound');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      const pref = getEventPref(id, Number(ctx.state?.settings?.alertLeadMinutes) || 5);
      const vol = getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume);
      if (vol <= 0.001) {
        ctx.notify?.(t('🔇 Lautstärke steht auf 0% (Stumm).', '🔇 Alert volume is muted (0%).'), 'warn', 2400);
        return;
      }
      if (pref.sound === 'voice') {
        const msg = t(
          `${item.name} startet in ${pref.leadMinutes} Minuten.`,
          `${item.name} starts in ${pref.leadMinutes} minutes.`
        );
        ctx.notify?.(`🔊 ${msg}`, 'info', 2600);
        await speakNaturalAlert(ctx, msg, { force: true });
      } else {
        playToneSound(pref.sound, vol);
        const soundNameDe = pref.sound === 'bell' ? 'Glocke' : (pref.sound === 'horn' ? 'Horn' : 'Chime');
        const soundNameEn = pref.sound === 'bell' ? 'Bell' : (pref.sound === 'horn' ? 'Horn' : 'Chime');
        ctx.notify?.(
          t(`🔔 Test-Signal (${soundNameDe}) für ${item.name}`, `🔔 Test sound (${soundNameEn}) for ${item.name}`),
          'info',
          2000
        );
      }
    };
  });

  container.querySelectorAll('[data-event-pref-bool]').forEach((inp) => {
    inp.addEventListener('change', () => {
      const key = inp.getAttribute('data-event-pref-bool');
      const id = inp.getAttribute('data-event-id');
      if (!key || !id) return;
      updateEventPref(id, { [key]: Boolean(inp.checked) });
    });
  });

  container.querySelectorAll('[data-event-master-switch]').forEach((inp) => {
    inp.addEventListener('change', async () => {
      const id = inp.getAttribute('data-event-master-switch');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      const nextVal = Boolean(inp.checked);
      item.alertEnabled = nextVal;
      try {
        await ctx.api.updateTimer(id, { ...item, alertEnabled: nextVal });
        await syncTimersState(ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Aktualisierung fehlgeschlagen.', 'Update failed.'), 'error');
      }
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    });
  });
}

function wireDropAlertsCard(container, ctx) {
  const t = getT(ctx);

  container.querySelector('[data-drop-min-grade]')?.addEventListener('change', (e) => {
    const cfg = loadDropAlertsConfig();
    cfg.minGrade = e.target.value || 'off';
    saveDropAlertsConfig(cfg);
    draw(container, ctx);
  });

  container.querySelector('[data-drop-sound]')?.addEventListener('change', (e) => {
    const cfg = loadDropAlertsConfig();
    cfg.sound = e.target.value || 'bell';
    saveDropAlertsConfig(cfg);
  });

  const addWatchItem = (rawName) => {
    const clean = String(rawName || '').trim();
    if (!clean) return;
    const cfg = loadDropAlertsConfig();
    if (!cfg.watchItems.some((w) => w.toLowerCase() === clean.toLowerCase())) {
      cfg.watchItems.push(clean);
      saveDropAlertsConfig(cfg);
    }
    ui.dropSearchInput = '';
    draw(container, ctx);
  };

  const watchInput = container.querySelector('[data-drop-watch-input]');
  if (watchInput) {
    watchInput.addEventListener('input', (e) => {
      const pos = e.target.selectionStart ?? e.target.value.length;
      ui.dropSearchInput = String(e.target.value || '');
      draw(container, ctx);
      const nextEl = container.querySelector('[data-drop-watch-input]');
      if (nextEl) {
        nextEl.focus();
        try { nextEl.setSelectionRange(pos, pos); } catch {}
      }
    });
    watchInput.addEventListener('keydown', (e) => {
      if (e.key === 'Enter') {
        e.preventDefault();
        addWatchItem(watchInput.value);
      }
    });
  }

  container.querySelector('[data-drop-watch-add]')?.addEventListener('click', () => {
    const el = container.querySelector('[data-drop-watch-input]');
    addWatchItem(el?.value || ui.dropSearchInput);
  });

  container.querySelectorAll('[data-drop-suggest]').forEach((btn) => {
    btn.onclick = () => addWatchItem(btn.getAttribute('data-drop-suggest'));
  });

  container.querySelectorAll('[data-drop-watch-remove]').forEach((btn) => {
    btn.onclick = () => {
      const target = String(btn.getAttribute('data-drop-watch-remove') || '').toLowerCase();
      const cfg = loadDropAlertsConfig();
      cfg.watchItems = cfg.watchItems.filter((w) => w.toLowerCase() !== target);
      saveDropAlertsConfig(cfg);
      draw(container, ctx);
    };
  });

  container.querySelector('[data-test-drop-alert]')?.addEventListener('click', async () => {
    const cfg = loadDropAlertsConfig();
    const sampleItem = cfg.watchItems[0] || "Kaira's Chestplate";
    const sampleGrade = cfg.minGrade === 'Heroic' ? 'Heroic' : 'Unique';
    await triggerDropAlertNotification(ctx, { name: sampleItem, grade: sampleGrade, isTest: true });
  });
}

function wireEvents(container, ctx) {
  const t = getT(ctx);

  container.querySelector('[data-sync-live-timers]')?.addEventListener('click', () => {
    handleSyncLiveTimers(container, ctx);
  });

  container.querySelectorAll('[data-toggle-alert-settings]').forEach((btn) => {
    btn.onclick = () => {
      ui.settingsOpen = !ui.settingsOpen;
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-tab]').forEach((btn) => {
    btn.onclick = () => {
      ui.tab = btn.getAttribute('data-timer-tab') || 'bosses';
      ui.pinnedPopoverBossId = null;
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-zone-filter]').forEach((btn) => {
    btn.onclick = () => {
      ui.zoneFilter = btn.getAttribute('data-timer-zone-filter') || 'all';
      ui.pinnedPopoverBossId = null;
      draw(container, ctx);
    };
  });

  container.querySelector('[data-toggle-opposing-faction]')?.addEventListener('click', () => {
    ui.showOpposingFaction = !ui.showOpposingFaction;
    if (!ui.showOpposingFaction) {
      const srvCtx = getActiveCharacterServerContext(ctx);
      const rm = REGION_META[ui.zoneFilter];
      if (rm && rm.faction !== 'Shared' && rm.faction !== srvCtx.ownFaction) {
        ui.zoneFilter = 'all';
      }
    }
    draw(container, ctx);
  });

  container.querySelector('[data-boss-sort]')?.addEventListener('change', (e) => {
    ui.sortBy = e.target.value || 'status';
    rerenderBossTablesOnly(container, ctx);
  });

  const searchInput = container.querySelector('[data-timer-search]');
  if (searchInput) {
    searchInput.addEventListener('input', (e) => {
      const hadClear = Boolean(ui.search);
      ui.search = String(e.target.value || '');
      const hasClear = Boolean(ui.search);
      if (hadClear !== hasClear) {
        const pos = e.target.selectionStart ?? ui.search.length;
        draw(container, ctx);
        const nextInput = container.querySelector('[data-timer-search]');
        if (nextInput) {
          nextInput.focus();
          try { nextInput.setSelectionRange(pos, pos); } catch {}
        }
      } else {
        rerenderBossTablesOnly(container, ctx);
      }
    });
  }

  container.querySelector('[data-clear-timer-search]')?.addEventListener('click', () => {
    ui.search = '';
    draw(container, ctx);
    container.querySelector('[data-timer-search]')?.focus();
  });

  // Global Lead Time, Voice & Sound settings
  container.querySelector('[data-lead-min]')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.alertLeadMinutes = Math.max(1, parseInt(e.target.value, 10) || 5);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  });

  container.querySelector('[data-voice-toggle]')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.voiceAlertsEnabled = Boolean(e.target.checked);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  });

  container.querySelector('[data-sound-toggle]')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.soundAlertsEnabled = Boolean(e.target.checked);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  });

  // Overlay Spawn Popup settings
  const persistOverlayPopupPatch = async (patch) => {
    const next = structuredClone(ctx.state.settings);
    if (!next.overlay) next.overlay = {};
    Object.assign(next.overlay, patch);
    ctx.state.settings = next;
    try {
      const res = ctx.api?.saveOverlaySettings ? await ctx.api.saveOverlaySettings(patch) : null;
      if (res?.settings) ctx.state.settings = res.settings;
      else if (res?.overlay && ctx.state.settings) ctx.state.settings.overlay = res.overlay;
      else if (!res) await ctx.saveSettings?.(next, { silent: true, rerender: false });
      ctx.syncChrome?.();
    } catch {
      await ctx.saveSettings?.(next, { silent: true, rerender: false });
    }
  };

  container.querySelectorAll('[data-timer-popup-bool]').forEach((chk) => {
    chk.addEventListener('change', async () => {
      const key = chk.getAttribute('data-timer-popup-bool');
      if (!key) return;
      await persistOverlayPopupPatch({ [key]: Boolean(chk.checked) });
      if (key === 'timerPopupEnabled') draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-timer-popup-num]').forEach((sel) => {
    sel.addEventListener('change', async () => {
      const key = sel.getAttribute('data-timer-popup-num');
      if (!key) return;
      const val = Math.max(1, parseInt(sel.value, 10) || (key === 'timerPopupLeadSeconds' ? 180 : 45));
      await persistOverlayPopupPatch({ [key]: val });
    });
  });

  container.querySelector('[data-test-timer-popup]')?.addEventListener('click', async () => {
    if (ui.testingPopup) return;
    ui.testingPopup = true;
    draw(container, ctx);
    const category = ui.tab === 'events' ? 'event' : 'field-boss';
    try {
      const res = ctx.api?.testTimerPopup
        ? await ctx.api.testTimerPopup({ category })
        : await fetch('/api/timers/test-popup', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ category })
          }).then((r) => {
            if (!r.ok) throw new Error(`HTTP ${r.status}`);
            return r.json().catch(() => ({ ok: true }));
          });
      const title = res?.title || res?.event?.title || t('Test Spawn-Popup', 'Test Spawn Popup');
      ctx.notify?.(
        t(`🔔 Overlay Spawn-Popup gesendet: ${title}`, `🔔 Overlay Spawn Popup triggered: ${title}`),
        'success',
        3400
      );
    } catch (err) {
      ctx.notify?.(err?.message || t('Spawn-Popup Test fehlgeschlagen.', 'Test Spawn Popup failed.'), 'error');
    } finally {
      ui.testingPopup = false;
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    }
  });

  // Inline TTS Voice Volume slider
  const volSlider = container.querySelector('[data-timers-voice-volume]');
  const syncInlineVolUi = (pct) => {
    const clampedPct = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
    const icon = clampedPct === 0 ? '🔇' : clampedPct < 50 ? '🔉' : '🔊';
    const icEl = container.querySelector('[data-timers-voice-icon]');
    const pctEl = container.querySelector('[data-timers-voice-pct]');
    if (icEl) icEl.textContent = icon;
    if (pctEl) {
      pctEl.textContent = `${clampedPct}%`;
      pctEl.style.color = clampedPct === 0 ? '#f87171' : '#f8fafc';
    }
    if (volSlider && Number(volSlider.value) !== clampedPct) volSlider.value = String(clampedPct);
  };
  if (volSlider) {
    volSlider.addEventListener('input', () => {
      const pct = Math.max(0, Math.min(100, Number(volSlider.value) || 0));
      if (pct > 0) ui.lastNonZeroVolPct = pct;
      setLiveVoiceVolume(pct / 100);
      syncInlineVolUi(pct);
    });
    volSlider.addEventListener('change', async () => {
      const pct = Math.max(0, Math.min(100, Number(volSlider.value) || 0));
      const next = structuredClone(ctx.state.settings);
      next.voiceVolume = Math.round(pct) / 100;
      setLiveVoiceVolume(next.voiceVolume);
      await ctx.saveSettings?.(next, { silent: true, rerender: false });
    });
  }

  container.querySelector('[data-timers-voice-mute]')?.addEventListener('click', async () => {
    const curPct = Math.round(getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume) * 100);
    const targetPct = curPct > 0 ? 0 : (ui.lastNonZeroVolPct || 85);
    if (curPct > 0) ui.lastNonZeroVolPct = curPct;
    const next = structuredClone(ctx.state.settings);
    next.voiceVolume = targetPct / 100;
    setLiveVoiceVolume(next.voiceVolume);
    syncInlineVolUi(targetPct);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  });

  container.querySelector('[data-test-voice]')?.addEventListener('click', async () => {
    if (ui.testingVoice || ui.testingQueue) return;
    const vol = getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume);
    if (vol <= 0.001) {
      ctx.notify?.(t('🔇 Sprach-Lautstärke steht auf 0% (Stumm).', '🔇 Voice volume is muted (0%).'), 'warn', 2600);
      return;
    }
    const leadMin = Math.max(1, Number(ctx.state?.settings?.alertLeadMinutes) || 5);
    const msg = t(`Watcher Kaira startet in ${leadMin} Minuten.`, `Watcher Kaira starts in ${leadMin} minutes.`);
    ui.testingVoice = true;
    draw(container, ctx);
    try {
      if (ctx.state?.settings?.soundAlertsEnabled) playAlertChime(vol);
      ctx.notify?.(`🔊 ${Math.round(vol * 100)}% · ${msg}`, 'info', 3000);
      await speakNaturalAlert(ctx, msg, { force: true });
    } finally {
      ui.testingVoice = false;
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    }
  });

  container.querySelector('[data-test-voice-queue]')?.addEventListener('click', async () => {
    if (ui.testingVoice || ui.testingQueue) return;
    const vol = getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume);
    if (vol <= 0.001) {
      ctx.notify?.(t('🔇 Sprach-Lautstärke steht auf 0% (Stumm).', '🔇 Voice volume is muted (0%).'), 'warn', 2600);
      return;
    }
    const leadMin = Math.max(1, Number(ctx.state?.settings?.alertLeadMinutes) || 5);
    const msg1 = t(`Alert 1: Shugo Festival startet in ${leadMin} Minuten.`, `Alert 1: Shugo Festival starts in ${leadMin} minutes.`);
    const msg2 = t('Alert 2: Guardian Lord Nahma ist jetzt im Abyss aktiv.', 'Alert 2: Guardian Lord Nahma is now active in the Abyss.');
    ui.testingQueue = true;
    draw(container, ctx);
    try {
      if (ctx.state?.settings?.soundAlertsEnabled) playAlertChime(vol);
      ctx.notify?.(
        t('📋 2 Alerts eingereiht — spielen strikt nacheinander ab!', '📋 Queued 2 alerts — playing strictly sequentially!'),
        'info',
        3800
      );
      await Promise.all([
        speakNaturalAlert(ctx, msg1, { force: true }),
        speakNaturalAlert(ctx, msg2, { force: true })
      ]);
    } finally {
      ui.testingQueue = false;
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    }
  });

  // New / Edit Timer Modal
  container.querySelector('[data-open-new-timer]')?.addEventListener('click', () => {
    ui.editingTimerId = null;
    ui.timerDraft = defaultTimerDraft();
    ui.timerModalOpen = true;
    draw(container, ctx);
  });

  container.querySelectorAll('[data-close-timer-form]').forEach((btn) => {
    btn.onclick = () => {
      ui.timerModalOpen = false;
      ui.editingTimerId = null;
      ui.timerDraft = null;
      draw(container, ctx);
    };
  });

  const schedSel = container.querySelector('[data-timer-schedule-type]');
  if (schedSel) {
    schedSel.onchange = (e) => {
      const form = container.querySelector('[data-timer-form]');
      if (form && ui.timerDraft) {
        const fd = new FormData(form);
        ui.timerDraft = {
          ...ui.timerDraft,
          name: String(fd.get('name') || ''),
          category: normalizeCategory(fd.get('category') || 'Events'),
          zone: String(fd.get('zone') || ''),
          scheduleType: e.target.value,
          minuteOfHour: parseInt(String(fd.get('minuteOfHour') || '0'), 10) || 0,
          intervalHours: parseInt(String(fd.get('intervalHours') || ui.timerDraft.intervalHours || '4'), 10) || 4,
          anchorHourUtc: parseInt(String(fd.get('anchorHourUtc') || ui.timerDraft.anchorHourUtc || '0'), 10) || 0,
          durationMinutes: parseInt(String(fd.get('durationMinutes') || '20'), 10) || 20,
          color: String(fd.get('color') || '#818cf8'),
          notes: String(fd.get('notes') || ''),
          alertEnabled: fd.get('alertEnabled') === 'on',
          favorite: fd.get('favorite') === 'on'
        };
      }
      draw(container, ctx);
    };
  }

  const timerForm = container.querySelector('[data-timer-form]');
  if (timerForm) {
    timerForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(timerForm);
      const days = fd.getAll('daysOfWeek').map((v) => parseInt(String(v), 10)).filter((n) => !Number.isNaN(n));
      const payload = {
        ...(ui.editingTimerId ? { id: ui.editingTimerId } : {}),
        name: String(fd.get('name') || '').trim(),
        category: normalizeCategory(fd.get('category') || 'Events'),
        zone: String(fd.get('zone') || '').trim(),
        scheduleType: String(fd.get('scheduleType') || 'hourly'),
        minuteOfHour: Math.max(0, Math.min(59, parseInt(String(fd.get('minuteOfHour') || '0'), 10) || 0)),
        intervalHours: Math.max(1, Math.min(48, parseInt(String(fd.get('intervalHours') || '4'), 10) || 4)),
        anchorHourUtc: Math.max(0, Math.min(23, parseInt(String(fd.get('anchorHourUtc') || '0'), 10) || 0)),
        daysOfWeek: days.length ? days : [4, 6],
        durationMinutes: Math.max(1, parseInt(String(fd.get('durationMinutes') || '20'), 10) || 20),
        alertEnabled: fd.get('alertEnabled') === 'on',
        favorite: fd.get('favorite') === 'on',
        color: String(fd.get('color') || '#818cf8'),
        notes: String(fd.get('notes') || '').trim()
      };
      if (!payload.name) return;
      try {
        if (ui.editingTimerId) {
          await ctx.api.updateTimer(ui.editingTimerId, payload);
          ctx.notify?.(t('Timer aktualisiert!', 'Timer updated!'), 'success');
        } else {
          await ctx.api.createTimer(payload);
          ctx.notify?.(t('Neuer Timer erstellt!', 'New timer created!'), 'success');
        }
        await syncTimersState(ctx);
        ui.timerModalOpen = false;
        ui.editingTimerId = null;
        ui.timerDraft = null;
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Timer konnte nicht gespeichert werden.', 'Timer save failed.'), 'error');
      }
    };
  }

  wireRowActions(container, ctx);
  wireDropAlertsCard(container, ctx);
}

// ==================== LIVE DROP ALERTS & TIMER ALERT ENGINE ====================

async function triggerDropAlertNotification(ctx, { name, grade, isTest = false }) {
  const t = getT(ctx);
  const cfg = loadDropAlertsConfig();
  const vol = getEffectiveVoiceVolume(ctx?.state?.settings?.voiceVolume);
  const gradeLabel = grade === 'Heroic'
    ? t('Heroisch', 'Heroic')
    : grade === 'Unique'
      ? t('Einzigartig', 'Unique')
      : grade === 'Special'
        ? t('Spezial', 'Special')
        : grade || t('Drop', 'Drop');

  const msg = isTest
    ? t(`📦 [Test] Drop-Alarm: ${name} (${gradeLabel})`, `📦 [Test] Drop Alert: ${name} (${gradeLabel})`)
    : t(`📦 Seltener Drop: ${name} (${gradeLabel})`, `📦 Notable Drop: ${name} (${gradeLabel})`);

  if (cfg.sound === 'voice') {
    await speakNaturalAlert(ctx, t(`Drop-Alarm: ${name}`, `Drop alert: ${name}`), { force: isTest });
  } else {
    playToneSound(cfg.sound, vol);
  }
  ctx?.notify?.(msg, 'success', 4800);
}

function evaluateDropAlertCandidate(ctx, lootItem) {
  if (!lootItem) return;
  const itemName = String(lootItem.itemName || lootItem.name || '').trim();
  if (!itemName) return;
  const lootKey = String(lootItem.id || `${itemName}:${lootItem.timestampUtc || ''}`);
  if (firedDropAlertIds.has(lootKey)) return;

  const cfg = loadDropAlertsConfig();
  const itemGrade = String(lootItem.rarity || lootItem.grade || 'Common');
  const itemRank = GRADE_STYLE[itemGrade]?.rank ?? 0;
  const minRank = cfg.minGrade === 'off' ? 99 : (GRADE_STYLE[cfg.minGrade]?.rank ?? 99);
  const watchMatch = cfg.watchItems.some((w) => itemName.toLowerCase().includes(w.toLowerCase()));

  if (itemRank >= minRank || watchMatch) {
    if (firedDropAlertIds.size > 300) {
      const first = firedDropAlertIds.values().next().value;
      if (first !== undefined) firedDropAlertIds.delete(first);
    }
    firedDropAlertIds.add(lootKey);
    triggerDropAlertNotification(ctx, { name: itemName, grade: itemGrade, isTest: false });
  }
}

function evaluateTimerAlertsDeduplicated(ctx, timers, now) {
  const s = ctx?.state?.settings;
  if (!s) return;
  const soundOn = Boolean(s.soundAlertsEnabled);
  const voiceOn = Boolean(s.voiceAlertsEnabled);
  if (!soundOn && !voiceOn) return;

  const t = getT(ctx);
  const lang = s.language === 'en' ? 'en' : 'de';
  const globalLead = Math.max(1, Number(s.alertLeadMinutes) || 5);
  const sharedFired = ctx?.state?.firedAlerts instanceof Set ? ctx.state.firedAlerts : null;

  const ordered = [...timers].sort((a, b) => {
    if (Boolean(a.favorite) !== Boolean(b.favorite)) return a.favorite ? -1 : 1;
    return String(a.name || '').localeCompare(String(b.name || ''));
  });

  const dueEvents = [];

  for (const timer of ordered) {
    if (!timer || !timer.id) continue;
    const isBoss = normalizeCategory(timer.category) === 'FieldBoss';
    const isAlertActive = isBoss ? Boolean(timer.favorite && timer.alertEnabled) : Boolean(timer.alertEnabled);
    if (!isAlertActive) continue;

    const occ = computeOcc(ctx, timer, now);
    if (!(occ?.nextAt instanceof Date) || Number.isNaN(occ.nextAt.getTime())) continue;

    const pref = getEventPref(timer.id, globalLead);
    const leadMin = isBoss ? globalLead : pref.leadMinutes;
    const leadSec = leadMin * 60;
    const triggerMs = occ.nextAt.getTime();
    const nextTriggerEpochMinute = Math.floor(triggerMs / 60_000);

    // 1) Lead warning
    if (!occ.isActive && occ.secondsRemaining <= leadSec && occ.secondsRemaining > Math.max(0, leadSec - 3)) {
      const minuteKey = `${timer.id}:${nextTriggerEpochMinute}:lead`;
      const appKey = `${timer.id}:lead:${nextTriggerEpochMinute}`;
      if (!firedTimerAlerts.has(minuteKey) && !sharedFired?.has(appKey)) {
        recordFiredAlertKey(minuteKey);
        sharedFired?.add(appKey);
        dueEvents.push({
          timer,
          pref,
          spoken: lang === 'en'
            ? `${timer.name} starts in ${leadMin} minutes.`
            : `Achtung, ${timer.name} startet in ${leadMin} Minuten.`,
          toast: t(
            `⏰ ${timer.name} startet in ${leadMin} Min. (${timer.mapSpot || timer.zone || categoryLabel(timer.category, t)})`,
            `⏰ ${timer.name} starts in ${leadMin} min (${timer.mapSpot || timer.zone || categoryLabel(timer.category, t)})`
          ),
          tone: 'warn'
        });
      }
    }

    // 2) At-start alert
    if (occ.isActive && (isBoss || pref.atStart)) {
      const elapsedSec = (now.getTime() - triggerMs) / 1000;
      if (elapsedSec >= 0 && elapsedSec <= 3) {
        const minuteKey = `${timer.id}:${nextTriggerEpochMinute}:start`;
        const appKey = `${timer.id}:start:${nextTriggerEpochMinute}`;
        if (!firedTimerAlerts.has(minuteKey) && !sharedFired?.has(appKey)) {
          recordFiredAlertKey(minuteKey);
          sharedFired?.add(appKey);
          dueEvents.push({
            timer,
            pref,
            spoken: lang === 'en' ? `${timer.name} is now active.` : `${timer.name} ist jetzt aktiv.`,
            toast: t(`🔔 ${timer.name} ist jetzt aktiv!`, `🔔 ${timer.name} is now active!`),
            tone: 'success'
          });
        }
      }
    }
  }

  if (dueEvents.length === 0) return;

  for (const ev of dueEvents) {
    if (ev.pref.sound === 'voice') {
      if (soundOn) playAlertChime();
      if (voiceOn) speakNaturalAlert(ctx, ev.spoken);
    } else if (soundOn) {
      playToneSound(ev.pref.sound);
    }
    ctx.notify?.(ev.toast, ev.tone, 5800);

    if (ev.pref.popup && ctx?.state?.settings?.overlay?.timerPopupEnabled !== false) {
      try {
        fetch('/api/timers/popup', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            title: ev.timer.name,
            category: normalizeCategory(ev.timer.category) === 'Events' ? 'event' : 'field-boss',
            zone: ev.timer.mapSpot || ev.timer.zone || '',
            remainingSeconds: Math.max(0, ev.pref.leadMinutes * 60)
          })
        }).catch(() => {});
      } catch {}
    }
  }
}

// ==================== PUBLIC EXPORTS ====================

export function renderTimers(container, ctx) {
  // Expose live drop evaluator hook for Npcap SSE loot integrations
  if (typeof window !== 'undefined') {
    window.__aetherEvaluateDropAlert = (lootItem) => evaluateDropAlertCandidate(ctx, lootItem);
  }

  draw(container, ctx);

  const playNcLang = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';
  const srvCtx = getActiveCharacterServerContext(ctx);
  const key = `${playNcLang}:${srvCtx.region}:${srvCtx.serverId}`;
  if (ui.lastSyncedKey !== key) {
    syncTimersState(ctx)
      .then(() => {
        if (container.querySelector('[data-timers-root]')) draw(container, ctx);
      })
      .catch(() => {});
  }
}

export function tickTimers(container, ctx) {
  if (!container) return;
  const timers = Array.isArray(ctx?.state?.timers) ? ctx.state.timers : [];
  if (!timers.length) return;
  const lang = isEnLang(ctx) ? 'en' : 'de';
  const t = getT(ctx);
  const now = new Date();

  evaluateTimerAlertsDeduplicated(ctx, timers, now);

  // Check any newly arrived abyss/Npcap loot in shared state for Drop Alerts
  const recentLoot = ctx?.state?.abyssLoot?.recentLoot || ctx?.state?.pvp?.recentLoot;
  if (Array.isArray(recentLoot) && recentLoot.length > 0) {
    const newest = recentLoot[0];
    const ts = parseIsoMs(newest?.timestampUtc);
    if (ts && (Date.now() - ts) < 12_000) {
      evaluateDropAlertCandidate(ctx, newest);
    }
  }

  const byId = new Map(timers.map((item) => [item.id, item]));
  container.querySelectorAll('tr[data-timer-id]').forEach((row) => {
    const id = row.getAttribute('data-timer-id');
    const kind = row.getAttribute('data-row-kind') || 'boss';
    const item = byId.get(id);
    if (!item) return;

    const occ = computeOcc(ctx, item, now);
    const wasSpawned = row.classList.contains('is-spawned');

    if (wasSpawned !== occ.isActive) {
      row.classList.toggle('is-spawned', occ.isActive);
      const wrap = row.querySelector('[data-timer-status-wrap]');
      if (wrap) {
        if (kind === 'event') {
          wrap.innerHTML = occ.isActive
            ? `<span class="a2t-status-spawned">● ${t('Offen, schließt in', 'Open, closes in')} <span data-timer-countdown>${esc(occ.formattedCountdown)}</span></span>`
            : `<div class="a2t-status-cd ${occ.secondsRemaining <= 600 ? 'is-soon' : ''}" data-timer-countdown>${esc(occ.formattedCountdown)}</div>`;
        } else {
          wrap.innerHTML = occ.isActive
            ? `<span class="a2t-status-spawned">● ${t('GESPAWNT', 'SPAWNED')}</span><div class="a2t-status-sub" data-timer-countdown>${esc(occ.formattedCountdown)}</div>`
            : `<div class="a2t-status-cd ${occ.secondsRemaining <= 600 ? 'is-soon' : ''}" data-timer-countdown>${esc(occ.formattedCountdown)}</div><div class="a2t-status-sub" data-timer-next>${esc(formatLocalTime(occ.nextAt, lang))} · ${item.intervalHours || 4}h</div>`;
        }
      }
      return;
    }

    const cdEl = row.querySelector('[data-timer-countdown]');
    if (cdEl) {
      cdEl.textContent = occ.formattedCountdown;
      if (!occ.isActive) {
        cdEl.classList.toggle('is-soon', occ.secondsRemaining <= 600);
      }
    }

    const nextEl = row.querySelector('[data-timer-next]');
    if (nextEl && !occ.isActive && kind === 'boss') {
      nextEl.textContent = `${formatLocalTime(occ.nextAt, lang)} · ${item.intervalHours || 4}h`;
    }
  });
}

export function syncTimersVoiceVolume(container, ctx) {
  if (!container) return;
  const pct = Math.max(0, Math.min(100, Math.round(getEffectiveVoiceVolume(ctx?.state?.settings?.voiceVolume) * 100)));
  if (pct > 0) ui.lastNonZeroVolPct = pct;
  const icon = pct === 0 ? '🔇' : pct < 50 ? '🔉' : '🔊';
  const slider = container.querySelector('[data-timers-voice-volume]');
  const icEl = container.querySelector('[data-timers-voice-icon]');
  const pctEl = container.querySelector('[data-timers-voice-pct]');
  if (slider && Number(slider.value) !== pct) slider.value = String(pct);
  if (icEl) icEl.textContent = icon;
  if (pctEl) {
    pctEl.textContent = `${pct}%`;
    pctEl.style.color = pct === 0 ? '#f87171' : '#f8fafc';
  }
}
