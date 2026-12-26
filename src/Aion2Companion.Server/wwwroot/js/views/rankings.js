// AetherLog v7.20 — Global Combat Power Rankings, Fastest Climbers & Server-Wide Instance DPS Rankings
// Live data via /api/rankings (aion2index.com) & /api/rankings/dps (Multi-API: AbyssLogs/NotMeter + AetherLog Local),
// Direct 1-click Armory inspect & 100% DE/EN localization

import {
  renderClassIcon,
  classColor,
  escapeHtml,
  formatNumber
} from '../state.js';

const REGIONS = [
  { id: '', labelDe: 'Alle Regionen', labelEn: 'All regions', short: 'ALL' },
  { id: 'eu', labelDe: 'Europa', labelEn: 'Europe', short: 'EU' },
  { id: 'nae', labelDe: 'NA Ost', labelEn: 'NA East', short: 'NAE' },
  { id: 'naw', labelDe: 'NA West', labelEn: 'NA West', short: 'NAW' },
  { id: 'la', labelDe: 'Lateinamerika', labelEn: 'Latin America', short: 'LA' },
  { id: 'as', labelDe: 'Asien', labelEn: 'Asia', short: 'AS' }
];

const DPS_REGIONS = [
  { id: 'eu', labelDe: 'Europa', labelEn: 'Europe', short: 'EU' },
  { id: 'na', labelDe: 'NA', labelEn: 'NA', short: 'NA' },
  { id: 'asia', labelDe: 'Asien', labelEn: 'Asia', short: 'ASIA' },
  { id: 'kr', labelDe: 'KR', labelEn: 'KR', short: 'KR' },
  { id: 'tw', labelDe: 'TW', labelEn: 'TW', short: 'TW' }
];

const DPS_CATEGORIES = [
  { key: '', labelDe: 'Alle', labelEn: 'All' },
  { key: 'Transcendence', labelDe: 'Transzendenz', labelEn: 'Transcendence' },
  { key: 'Dungeon', labelDe: 'Dungeon', labelEn: 'Dungeon' },
  { key: 'Sanctuary', labelDe: 'Sanktuarium', labelEn: 'Sanctuary' },
  { key: 'Ascension Trial', labelDe: 'Aszensusritus', labelEn: 'Ascension Trial' }
];

const DPS_METERS = [
  { key: '', labelDe: 'Alle Meter', labelEn: 'All Meters' },
  { key: 'AbyssLogs', labelDe: 'AbyssLogs · NotMeter', labelEn: 'AbyssLogs · NotMeter' },
  { key: 'AetherLog', labelDe: 'AetherLog (Lokal)', labelEn: 'AetherLog (Local)' }
];

const DPS_DURATIONS = [
  { value: 10, labelDe: '≥ 10s', labelEn: '≥ 10s' },
  { value: 30, labelDe: '≥ 30s', labelEn: '≥ 30s' },
  { value: 0, labelDe: 'Alle', labelEn: 'All' }
];

const CLASSES = [
  { key: '', display: '', labelDe: 'Alle Klassen', labelEn: 'All classes' },
  { key: 'gladiator', display: 'Gladiator', labelDe: 'Gladiator', labelEn: 'Gladiator' },
  { key: 'templar', display: 'Templar', labelDe: 'Templer', labelEn: 'Templar' },
  { key: 'assassin', display: 'Assassin', labelDe: 'Assassine', labelEn: 'Assassin' },
  { key: 'ranger', display: 'Ranger', labelDe: 'Jäger', labelEn: 'Ranger' },
  { key: 'sorcerer', display: 'Sorcerer', labelDe: 'Zauberer', labelEn: 'Sorcerer' },
  { key: 'spiritmaster', display: 'Spiritmaster', labelDe: 'Beschwörer', labelEn: 'Spiritmaster' },
  { key: 'cleric', display: 'Cleric', labelDe: 'Kleriker', labelEn: 'Cleric' },
  { key: 'chanter', display: 'Chanter', labelDe: 'Kantor', labelEn: 'Chanter' },
  { key: 'brawler', display: 'Brawler', labelDe: 'Raufbold', labelEn: 'Brawler' }
];

const FACTIONS = [
  { key: '', labelDe: 'Alle Fraktionen', labelEn: 'All factions' },
  { key: 'elyos', labelDe: 'Elyos', labelEn: 'Elyos' },
  { key: 'asmodian', labelDe: 'Asmodier', labelEn: 'Asmodian' }
];

const ui = {
  initialized: false,
  mode: 'power', // 'power' | 'climbers' | 'dps'
  region: '',
  server: '',
  classKey: '',
  faction: '',
  nameFilter: '',
  page: 1,
  limit: 50,
  loading: false,
  error: null,
  data: null,
  servers: [],
  fetchSeq: 0,
  dps: {
    initialized: false,
    region: 'eu',
    category: '',
    dungeonId: '',
    bossMobCode: '',
    targetLabel: '',
    targetSearch: '',
    dropdownOpen: false,
    className: '',
    meter: '',
    minDurationSeconds: 10,
    limit: 50,
    nameFilter: '',
    loading: false,
    catalogLoading: false,
    error: null,
    data: null,
    catalog: null,
    catalogRegion: '',
    fetchSeq: 0,
    catalogSeq: 0
  }
};

let outsideClickHandler = null;

function isGerman(ctx) {
  const lang = ctx?.state?.settings?.language || (typeof window !== 'undefined' ? window.__aetherLang : '') || 'de';
  return String(lang).toLowerCase().startsWith('de');
}

function tr(ctx, de, en) {
  if (typeof ctx?.t === 'function') return ctx.t(de, en);
  return isGerman(ctx) ? de : en;
}

function fmtNum(ctx, val) {
  const n = Number(val);
  if (!Number.isFinite(n)) return '0';
  if (typeof ctx?.formatNumber === 'function') return ctx.formatNumber(n);
  return formatNumber(n);
}

function fmtCompactDamage(val, ctx) {
  const n = Number(val);
  if (!Number.isFinite(n) || n <= 0) return '—';
  const de = isGerman(ctx);
  if (n >= 1_000_000_000) return `${(n / 1_000_000_000).toFixed(2).replace('.', de ? ',' : '.')}B`;
  if (n >= 1_000_000) return `${(n / 1_000_000).toFixed(2).replace('.', de ? ',' : '.')}M`;
  if (n >= 10_000) return `${(n / 1_000).toFixed(1).replace('.', de ? ',' : '.')}K`;
  return fmtNum(ctx, Math.round(n));
}

function fmtDuration(seconds) {
  const s = Number(seconds);
  if (!Number.isFinite(s) || s <= 0) return '—';
  if (s < 60) return `${s.toFixed(1)}s`;
  const mins = Math.floor(s / 60);
  const rem = Math.round(s % 60);
  return `${mins}:${String(rem).padStart(2, '0')}`;
}

function formatRelativeIso(isoStr, ctx) {
  if (!isoStr) return '';
  const ts = Date.parse(isoStr);
  if (!Number.isFinite(ts)) return '';
  const diffSec = Math.max(0, Math.floor((Date.now() - ts) / 1000));
  if (diffSec < 60) return tr(ctx, 'gerade eben', 'just now');
  if (diffSec < 3600) {
    const m = Math.floor(diffSec / 60);
    return tr(ctx, `vor ${m} Min.`, `${m}m ago`);
  }
  if (diffSec < 86400) {
    const h = Math.floor(diffSec / 3600);
    return tr(ctx, `vor ${h} Std.`, `${h}h ago`);
  }
  const d = Math.floor(diffSec / 86400);
  return tr(ctx, `vor ${d} T.`, `${d}d ago`);
}

function matchesDpsCategory(itemCategory, selectedCategory) {
  if (!selectedCategory) return true;
  const cat = String(itemCategory || '').trim().toLowerCase();
  const sel = String(selectedCategory || '').trim().toLowerCase();
  if (!cat) return false;
  if (sel === 'sanctuary') {
    return cat === 'sanctuary' || cat === 'raid';
  }
  return cat === sel;
}

const CLASS_FALLBACK_COLORS = {
  templar: '#38bdf8',
  gladiator: '#60a5fa',
  assassin: '#f43f5e',
  ranger: '#4ade80',
  sorcerer: '#c084fc',
  spiritmaster: '#2dd4bf',
  elementalist: '#2dd4bf',
  cleric: '#facc15',
  chanter: '#f472b6',
  brawler: '#fb923c'
};

function normalizeRankingRegion(raw) {
  const r = String(raw || '').trim().toLowerCase();
  if (!r) return 'eu';
  if (r === 'europe' || r === 'eu') return 'eu';
  if (r === 'na-east' || r === 'na_east' || r === 'naev' || r === 'na' || r === 'nae') return 'nae';
  if (r === 'na-west' || r === 'na_west' || r === 'naw') return 'naw';
  if (r === 'sa' || r === 'latam' || r === 'latin-america' || r === 'south-america' || r === 'la') return 'la';
  if (r === 'asia' || r === 'as') return 'as';
  if (r === 'korea' || r === 'kr') return 'kr';
  if (r === 'taiwan' || r === 'tw') return 'tw';
  return r;
}

function resolveClassAccent(className, ctx) {
  const clean = String(className || '').trim();
  const key = clean.toLowerCase();
  const fromCtx = typeof ctx?.classColor === 'function' ? ctx.classColor(clean) : '';
  if (fromCtx && fromCtx !== '#94a3b8' && fromCtx !== '#64748b') return fromCtx;
  const fromState = classColor(clean);
  if (fromState && fromState !== '#94a3b8' && fromState !== '#64748b') return fromState;
  return CLASS_FALLBACK_COLORS[key] || '#38bdf8';
}

function classLabelLocalized(className, ctx) {
  const clean = String(className || '').trim();
  const match = CLASSES.find(
    (c) => c.display && (c.display.toLowerCase() === clean.toLowerCase() || c.key === clean.toLowerCase())
  );
  if (!match) return clean || '—';
  return isGerman(ctx) ? match.labelDe : match.labelEn;
}

function regionLabelLocalized(regionCode, fallback, ctx) {
  const r = String(regionCode || '').trim().toLowerCase();
  const hit = REGIONS.find((x) => x.id === r) || DPS_REGIONS.find((x) => x.id === r);
  if (!hit) return fallback || r.toUpperCase() || '—';
  return isGerman(ctx) ? hit.labelDe : hit.labelEn;
}

function formatUpdatedAgo(raw, ctx) {
  const s = String(raw || '').trim();
  if (!s) return '';
  if (!isGerman(ctx)) return s;
  if (s === 'just now') return 'gerade eben';
  const m = s.match(/^(\d+)([mhd])\s+ago$/i);
  if (m) {
    const unit = m[2].toLowerCase() === 'm' ? 'Min.' : m[2].toLowerCase() === 'h' ? 'Std.' : 'T.';
    return `vor ${m[1]} ${unit}`;
  }
  return s;
}

function ensureRankingsStyles() {
  if (typeof document === 'undefined') return;
  if (document.getElementById('aetherlog-rankings-styles-v720')) return;

  const oldStyle = document.getElementById('aetherlog-rankings-styles-v717');
  if (oldStyle) oldStyle.remove();

  const style = document.createElement('style');
  style.id = 'aetherlog-rankings-styles-v720';
  style.textContent = `
    .rk-shell {
      display: flex;
      flex-direction: column;
      gap: 1rem;
      animation: rkFadeIn 0.2s ease-out;
    }
    @keyframes rkFadeIn {
      from { opacity: 0; transform: translateY(4px); }
      to { opacity: 1; transform: translateY(0); }
    }

    /* Hero Banner */
    .rk-hero {
      position: relative;
      overflow: hidden;
      border-radius: 16px;
      border: 1px solid var(--border, rgba(148, 163, 184, 0.16));
      background:
        radial-gradient(680px 260px at 88% 12%, rgba(56, 189, 248, 0.14), transparent 70%),
        radial-gradient(520px 240px at 12% 100%, rgba(139, 92, 246, 0.12), transparent 68%),
        linear-gradient(180deg, rgba(18, 24, 38, 0.94) 0%, rgba(11, 15, 25, 0.96) 100%);
      padding: 1.35rem 1.5rem;
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 1.1rem;
      box-shadow: 0 12px 32px rgba(0, 0, 0, 0.34), inset 0 1px 0 rgba(255, 255, 255, 0.06);
    }
    .rk-hero.is-dps-mode {
      background:
        radial-gradient(680px 260px at 88% 12%, rgba(245, 158, 11, 0.14), transparent 70%),
        radial-gradient(520px 240px at 12% 100%, rgba(168, 85, 247, 0.16), transparent 68%),
        linear-gradient(180deg, rgba(18, 22, 38, 0.95) 0%, rgba(10, 14, 24, 0.97) 100%);
    }
    .rk-hero-copy {
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
      min-width: 240px;
      flex: 1 1 320px;
    }
    .rk-hero-eyebrow {
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      font-size: 0.7rem;
      font-weight: 700;
      letter-spacing: 0.12em;
      text-transform: uppercase;
      color: #38bdf8;
    }
    .rk-hero.is-dps-mode .rk-hero-eyebrow {
      color: #fbbf24;
    }
    .rk-hero-title {
      margin: 0;
      font-size: 1.55rem;
      font-weight: 800;
      letter-spacing: -0.02em;
      color: var(--text-primary, #f1f5f9);
      line-height: 1.18;
    }
    .rk-hero-sub {
      margin: 0;
      font-size: 0.84rem;
      color: var(--text-secondary, #94a3b8);
      max-width: 590px;
    }

    .rk-stats-grid {
      display: grid;
      grid-template-columns: repeat(4, minmax(118px, 1fr));
      gap: 0.65rem;
      flex: 0 1 auto;
    }
    @media (max-width: 960px) {
      .rk-stats-grid {
        grid-template-columns: repeat(2, minmax(130px, 1fr));
        width: 100%;
      }
    }
    .rk-stat-pill {
      border-radius: 12px;
      border: 1px solid rgba(255, 255, 255, 0.09);
      background: rgba(9, 13, 22, 0.72);
      padding: 0.65rem 0.9rem;
      display: flex;
      flex-direction: column;
      gap: 0.18rem;
      box-shadow: 0 8px 20px rgba(0, 0, 0, 0.25), inset 0 1px 0 rgba(255, 255, 255, 0.04);
    }
    .rk-stat-label {
      font-size: 0.65rem;
      font-weight: 700;
      letter-spacing: 0.1em;
      text-transform: uppercase;
      color: var(--text-muted, #7f8ea3);
      white-space: nowrap;
    }
    .rk-stat-val {
      font-family: var(--font-mono, ui-monospace, SFMono-Regular, Menlo, monospace);
      font-size: 1.2rem;
      font-weight: 700;
      color: var(--text-primary, #f8fafc);
      white-space: nowrap;
    }
    .rk-stat-val.accent {
      color: #38bdf8;
      text-shadow: 0 0 18px rgba(56, 189, 248, 0.28);
    }
    .rk-stat-val.gold {
      color: #fbbf24;
      text-shadow: 0 0 18px rgba(251, 191, 36, 0.3);
    }

    /* Mode Switch + Toolbar */
    .rk-mode-row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }
    .rk-segmented {
      display: inline-flex;
      flex-wrap: wrap;
      padding: 4px;
      border-radius: 12px;
      background: rgba(10, 14, 24, 0.82);
      border: 1px solid var(--border, rgba(148, 163, 184, 0.16));
      gap: 4px;
    }
    .rk-seg-btn {
      border: none;
      background: transparent;
      color: var(--text-secondary, #94a3b8);
      font-size: 0.84rem;
      font-weight: 600;
      padding: 0.5rem 1.05rem;
      border-radius: 9px;
      cursor: pointer;
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      transition: background 0.15s ease, color 0.15s ease, box-shadow 0.15s ease;
    }
    .rk-seg-btn:hover {
      color: var(--text-primary, #f1f5f9);
      background: rgba(255, 255, 255, 0.04);
    }
    .rk-seg-btn.is-active {
      color: #ffffff;
      background: linear-gradient(135deg, rgba(56, 189, 248, 0.26) 0%, rgba(129, 140, 248, 0.28) 100%);
      box-shadow: inset 0 0 0 1px rgba(56, 189, 248, 0.42), 0 4px 12px rgba(0, 0, 0, 0.25);
    }
    .rk-seg-btn.is-active.is-dps {
      background: linear-gradient(135deg, rgba(168, 85, 247, 0.34) 0%, rgba(245, 158, 11, 0.28) 100%);
      box-shadow: inset 0 0 0 1px rgba(251, 191, 36, 0.45), 0 4px 14px rgba(168, 85, 247, 0.22);
    }

    .rk-source-meta {
      display: inline-flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.55rem;
      font-size: 0.76rem;
      color: var(--text-secondary, #94a3b8);
    }
    .rk-live-dot {
      width: 7px;
      height: 7px;
      border-radius: 999px;
      background: #34d399;
      box-shadow: 0 0 0 3px rgba(52, 211, 153, 0.2);
      display: inline-block;
      flex-shrink: 0;
    }
    .rk-live-dot.is-offline {
      background: #fb7185;
      box-shadow: 0 0 0 3px rgba(251, 113, 133, 0.2);
    }

    /* Multi-API Source Status Strip */
    .rk-api-strip {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.5rem;
    }
    .rk-api-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      padding: 0.32rem 0.72rem;
      border-radius: 999px;
      font-size: 0.75rem;
      font-weight: 600;
      border: 1px solid rgba(148, 163, 184, 0.2);
      background: rgba(15, 23, 42, 0.65);
      color: var(--text-primary, #e2e8f0);
    }
    .rk-api-pill.is-abysslogs {
      border-color: rgba(168, 85, 247, 0.45);
      background: rgba(168, 85, 247, 0.14);
      color: #e9d5ff;
    }
    .rk-api-pill.is-aetherlog {
      border-color: rgba(16, 185, 129, 0.45);
      background: rgba(16, 185, 129, 0.14);
      color: #a7f3d0;
    }
    .rk-api-count {
      font-family: var(--font-mono, monospace);
      font-size: 0.7rem;
      padding: 1px 6px;
      border-radius: 999px;
      background: rgba(0, 0, 0, 0.34);
      color: #f8fafc;
    }

    /* Filter Card */
    .rk-filters {
      border-radius: 14px;
      border: 1px solid var(--border, rgba(148, 163, 184, 0.16));
      background: var(--bg-card, rgba(15, 20, 32, 0.88));
      padding: 0.9rem 1.05rem;
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }
    .rk-pills-bar {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.6rem;
    }
    .rk-region-pills {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
      align-items: center;
    }
    .rk-pill {
      border: 1px solid rgba(148, 163, 184, 0.18);
      background: rgba(15, 23, 42, 0.55);
      color: var(--text-secondary, #94a3b8);
      font-size: 0.78rem;
      font-weight: 600;
      padding: 0.4rem 0.78rem;
      border-radius: 999px;
      cursor: pointer;
      transition: all 0.14s ease;
    }
    .rk-pill:hover {
      border-color: rgba(56, 189, 248, 0.4);
      color: var(--text-primary, #f1f5f9);
    }
    .rk-pill.is-active {
      background: rgba(56, 189, 248, 0.16);
      border-color: rgba(56, 189, 248, 0.55);
      color: #e0f2fe;
      box-shadow: 0 0 14px rgba(56, 189, 248, 0.16);
    }
    .rk-pill.is-cat.is-active {
      background: rgba(168, 85, 247, 0.2);
      border-color: rgba(168, 85, 247, 0.6);
      color: #f3e8ff;
      box-shadow: 0 0 14px rgba(168, 85, 247, 0.18);
    }
    .rk-pill.is-dur {
      padding: 0.34rem 0.68rem;
      font-size: 0.74rem;
    }
    .rk-pill.is-dur.is-active {
      background: rgba(245, 158, 11, 0.18);
      border-color: rgba(245, 158, 11, 0.55);
      color: #fef3c7;
    }
    .rk-pill-label {
      font-size: 0.68rem;
      font-weight: 700;
      text-transform: uppercase;
      letter-spacing: 0.08em;
      color: var(--text-muted, #64748b);
      margin-right: 0.2rem;
    }

    .rk-controls-row {
      display: grid;
      grid-template-columns: minmax(170px, 1fr) minmax(160px, 1fr) minmax(145px, 0.85fr) minmax(200px, 1.35fr) auto;
      gap: 0.55rem;
      align-items: center;
    }
    .rk-dps-controls-row {
      display: grid;
      grid-template-columns: minmax(240px, 1.6fr) minmax(145px, 0.9fr) minmax(165px, 1fr) minmax(170px, 1.1fr) auto;
      gap: 0.55rem;
      align-items: center;
    }
    @media (max-width: 1120px) {
      .rk-controls-row,
      .rk-dps-controls-row {
        grid-template-columns: repeat(2, minmax(0, 1fr));
      }
    }
    .rk-select, .rk-input {
      height: 36px;
      border-radius: 10px;
      border: 1px solid rgba(148, 163, 184, 0.2);
      background: rgba(9, 13, 22, 0.85);
      color: var(--text-primary, #f1f5f9);
      font-size: 0.82rem;
      padding: 0 0.75rem;
      outline: none;
      width: 100%;
      box-sizing: border-box;
      transition: border-color 0.15s ease, box-shadow 0.15s ease;
    }
    .rk-select:focus, .rk-input:focus {
      border-color: rgba(56, 189, 248, 0.65);
      box-shadow: 0 0 0 3px rgba(56, 189, 248, 0.12);
    }
    .rk-search-wrap {
      position: relative;
      display: flex;
      align-items: center;
    }
    .rk-search-wrap .rk-input {
      padding-left: 2rem;
      padding-right: 1.9rem;
    }
    .rk-search-ico {
      position: absolute;
      left: 0.68rem;
      font-size: 0.82rem;
      opacity: 0.6;
      pointer-events: none;
    }
    .rk-search-clear {
      position: absolute;
      right: 0.45rem;
      border: none;
      background: transparent;
      color: var(--text-secondary, #94a3b8);
      cursor: pointer;
      font-size: 0.85rem;
      padding: 2px 5px;
      border-radius: 6px;
    }
    .rk-search-clear:hover {
      color: #fff;
      background: rgba(255, 255, 255, 0.08);
    }

    /* Searchable Instance / Boss Combobox */
    .rk-combo {
      position: relative;
      width: 100%;
    }
    .rk-combo-menu {
      position: absolute;
      top: calc(100% + 6px);
      left: 0;
      right: 0;
      min-width: 320px;
      max-height: 360px;
      overflow-y: auto;
      border-radius: 12px;
      border: 1px solid rgba(148, 163, 184, 0.25);
      background: rgba(11, 15, 26, 0.98);
      box-shadow: 0 18px 44px rgba(0, 0, 0, 0.58);
      z-index: 60;
      padding: 0.35rem;
    }
    .rk-combo-group-hdr {
      font-size: 0.65rem;
      font-weight: 800;
      letter-spacing: 0.1em;
      text-transform: uppercase;
      color: var(--text-muted, #64748b);
      padding: 0.45rem 0.6rem 0.25rem;
    }
    .rk-combo-opt {
      width: 100%;
      border: none;
      background: transparent;
      color: var(--text-primary, #f1f5f9);
      text-align: left;
      padding: 0.45rem 0.6rem;
      border-radius: 8px;
      cursor: pointer;
      display: flex;
      align-items: center;
      gap: 0.55rem;
      font-size: 0.8rem;
      transition: background 0.12s ease;
    }
    .rk-combo-opt:hover,
    .rk-combo-opt.is-selected {
      background: rgba(168, 85, 247, 0.2);
    }
    .rk-combo-thumb {
      width: 26px;
      height: 26px;
      border-radius: 6px;
      object-fit: cover;
      background: rgba(15, 23, 42, 0.9);
      border: 1px solid rgba(148, 163, 184, 0.2);
      flex-shrink: 0;
    }
    .rk-combo-opt-body {
      display: flex;
      flex-direction: column;
      min-width: 0;
      flex: 1;
    }
    .rk-combo-opt-title {
      font-weight: 600;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .rk-combo-opt-sub {
      font-size: 0.7rem;
      color: var(--text-muted, #94a3b8);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .rk-btn-icon {
      height: 36px;
      padding: 0 0.85rem;
      border-radius: 10px;
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: rgba(15, 23, 42, 0.75);
      color: var(--text-primary, #e2e8f0);
      font-size: 0.8rem;
      font-weight: 600;
      cursor: pointer;
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      white-space: nowrap;
      transition: all 0.14s ease;
    }
    .rk-btn-icon:hover {
      border-color: rgba(56, 189, 248, 0.5);
      background: rgba(56, 189, 248, 0.12);
    }

    /* Table Card */
    .rk-table-card {
      border-radius: 14px;
      border: 1px solid var(--border, rgba(148, 163, 184, 0.16));
      background: var(--bg-card, rgba(14, 19, 30, 0.92));
      overflow: hidden;
      box-shadow: 0 12px 28px rgba(0, 0, 0, 0.28);
    }
    .rk-table-scroll {
      overflow-x: auto;
    }
    .a2-rankings-table {
      width: 100%;
      border-collapse: collapse;
      min-width: 780px;
      font-size: 0.86rem;
    }
    .a2-rankings-table thead th {
      text-align: left;
      font-size: 0.69rem;
      font-weight: 700;
      letter-spacing: 0.09em;
      text-transform: uppercase;
      color: var(--text-muted, #7f8ea3);
      padding: 0.78rem 1rem;
      border-bottom: 1px solid rgba(148, 163, 184, 0.14);
      background: rgba(8, 12, 20, 0.55);
      white-space: nowrap;
    }
    .a2-rankings-table thead th.num,
    .a2-rankings-table tbody td.num {
      text-align: right;
    }
    .rk-row {
      border-bottom: 1px solid rgba(148, 163, 184, 0.08);
      cursor: pointer;
      transition: background 0.12s ease;
    }
    .rk-row:last-child {
      border-bottom: none;
    }
    .rk-row:hover {
      background: rgba(56, 189, 248, 0.08) !important;
    }
    .rk-row.is-rank-1 {
      background: linear-gradient(90deg, rgba(245, 196, 81, 0.14) 0%, rgba(245, 196, 81, 0.02) 48%, transparent 100%);
    }
    .rk-row.is-rank-2 {
      background: linear-gradient(90deg, rgba(203, 213, 225, 0.12) 0%, rgba(203, 213, 225, 0.02) 48%, transparent 100%);
    }
    .rk-row.is-rank-3 {
      background: linear-gradient(90deg, rgba(217, 138, 84, 0.13) 0%, rgba(217, 138, 84, 0.02) 48%, transparent 100%);
    }
    .a2-rankings-table tbody td {
      padding: 0.68rem 1rem;
      vertical-align: middle;
    }

    /* Metallic Rank Badges */
    .rk-rank-badge {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      min-width: 34px;
      height: 28px;
      padding: 0 7px;
      border-radius: 8px;
      font-family: var(--font-mono, monospace);
      font-size: 0.8rem;
      font-weight: 800;
      color: var(--text-secondary, #94a3b8);
    }
    .rk-rank-badge.medal-1 {
      background: linear-gradient(145deg, #fde68a 0%, #f59e0b 55%, #b45309 100%);
      color: #1c1304;
      box-shadow: 0 0 14px rgba(245, 158, 11, 0.45), inset 0 1px 0 rgba(255, 255, 255, 0.6);
    }
    .rk-rank-badge.medal-2 {
      background: linear-gradient(145deg, #f8fafc 0%, #cbd5e1 55%, #64748b 100%);
      color: #0f172a;
      box-shadow: 0 0 12px rgba(203, 213, 225, 0.35), inset 0 1px 0 rgba(255, 255, 255, 0.7);
    }
    .rk-rank-badge.medal-3 {
      background: linear-gradient(145deg, #fed7aa 0%, #d97706 55%, #7c2d12 100%);
      color: #1f0e05;
      box-shadow: 0 0 12px rgba(217, 119, 6, 0.36), inset 0 1px 0 rgba(255, 255, 255, 0.5);
    }

    /* Character Cell */
    .rk-char-cell {
      display: flex;
      align-items: center;
      gap: 0.72rem;
      min-width: 185px;
    }
    .rk-avatar {
      position: relative;
      width: 38px;
      height: 38px;
      border-radius: 999px;
      overflow: hidden;
      flex-shrink: 0;
      background: rgba(15, 23, 42, 0.9);
      display: grid;
      place-items: center;
      font-weight: 700;
      font-size: 0.78rem;
      color: #e2e8f0;
    }
    .rk-avatar img {
      width: 100%;
      height: 100%;
      object-fit: cover;
      display: block;
    }
    .rk-char-info {
      display: flex;
      flex-direction: column;
      gap: 0.14rem;
      min-width: 0;
    }
    .rk-char-name-row {
      display: flex;
      align-items: center;
      gap: 0.4rem;
    }
    .rk-char-name {
      font-weight: 700;
      font-size: 0.9rem;
      color: var(--text-primary, #f8fafc);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      max-width: 200px;
    }
    .rk-row:hover .rk-char-name {
      color: #38bdf8;
    }
    .rk-faction-dot {
      width: 7px;
      height: 7px;
      border-radius: 999px;
      flex-shrink: 0;
    }
    .rk-faction-dot.elyos {
      background: #60a5fa;
      box-shadow: 0 0 6px rgba(96, 165, 250, 0.7);
    }
    .rk-faction-dot.asmodian {
      background: #f43f5e;
      box-shadow: 0 0 6px rgba(244, 63, 94, 0.7);
    }
    .rk-char-class {
      display: inline-flex;
      align-items: center;
      gap: 0.32rem;
      font-size: 0.75rem;
      color: var(--text-secondary, #94a3b8);
    }

    /* Boss / Instance Cell */
    .rk-boss-cell {
      display: flex;
      align-items: center;
      gap: 0.65rem;
      min-width: 210px;
    }
    .rk-boss-portrait {
      width: 36px;
      height: 36px;
      border-radius: 9px;
      overflow: hidden;
      flex-shrink: 0;
      background: rgba(15, 23, 42, 0.92);
      border: 1px solid rgba(251, 191, 36, 0.28);
      display: grid;
      place-items: center;
      font-size: 0.9rem;
    }
    .rk-boss-portrait img {
      width: 100%;
      height: 100%;
      object-fit: cover;
      display: block;
    }
    .rk-boss-info {
      display: flex;
      flex-direction: column;
      gap: 0.16rem;
      min-width: 0;
    }
    .rk-boss-name {
      font-weight: 700;
      font-size: 0.85rem;
      color: var(--text-primary, #f1f5f9);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      max-width: 230px;
    }
    .rk-boss-sub {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.35rem;
      font-size: 0.72rem;
      color: var(--text-muted, #94a3b8);
    }
    .rk-tier-badge {
      font-size: 0.64rem;
      font-weight: 700;
      padding: 1px 6px;
      border-radius: 999px;
      border: 1px solid rgba(251, 191, 36, 0.35);
      background: rgba(251, 191, 36, 0.1);
      color: #fde68a;
      white-space: nowrap;
    }

    /* DPS Value & Meter Badges */
    .rk-dps-val {
      font-family: var(--font-mono, monospace);
      font-size: 0.96rem;
      font-weight: 800;
      color: #22d3ee;
      display: block;
      text-shadow: 0 0 14px rgba(34, 211, 238, 0.26);
    }
    .rk-dps-val.is-top {
      color: #fbbf24;
      text-shadow: 0 0 16px rgba(251, 191, 36, 0.34);
    }
    .rk-meter-stack {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      gap: 0.24rem;
    }
    .rk-meter-badge {
      display: inline-flex;
      align-items: center;
      gap: 0.3rem;
      font-size: 0.7rem;
      font-weight: 700;
      padding: 2px 8px;
      border-radius: 999px;
      white-space: nowrap;
      text-decoration: none;
    }
    .rk-meter-badge.is-abysslogs {
      border: 1px solid rgba(168, 85, 247, 0.48);
      background: rgba(168, 85, 247, 0.16);
      color: #e9d5ff;
    }
    .rk-meter-badge.is-aetherlog {
      border: 1px solid rgba(16, 185, 129, 0.5);
      background: rgba(16, 185, 129, 0.16);
      color: #a7f3d0;
    }
    .rk-verified-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.22rem;
      font-size: 0.65rem;
      font-weight: 700;
      color: #34d399;
      white-space: nowrap;
    }
    .rk-ext-link {
      color: inherit;
      text-decoration: none;
      opacity: 0.8;
      margin-left: 2px;
    }
    .rk-ext-link:hover {
      opacity: 1;
      text-decoration: underline;
    }

    .rk-server-name {
      font-weight: 600;
      color: var(--text-primary, #e2e8f0);
      display: block;
    }
    .rk-region-sub {
      font-size: 0.73rem;
      color: var(--text-muted, #7f8ea3);
      display: block;
    }
    .rk-lv-pill {
      font-family: var(--font-mono, monospace);
      font-size: 0.8rem;
      color: var(--text-secondary, #cbd5e1);
    }
    .rk-ilv {
      font-family: var(--font-mono, monospace);
      font-size: 0.86rem;
      font-weight: 600;
      color: var(--text-primary, #e2e8f0);
    }
    .rk-cp-val {
      font-family: var(--font-mono, monospace);
      font-size: 0.94rem;
      font-weight: 800;
      color: #22d3ee;
      display: block;
      text-shadow: 0 0 14px rgba(34, 211, 238, 0.22);
    }
    .rk-updated-sub {
      font-size: 0.7rem;
      color: var(--text-muted, #64748b);
      display: block;
    }
    .rk-delta-up {
      font-family: var(--font-mono, monospace);
      font-size: 0.84rem;
      font-weight: 700;
      color: #34d399;
      display: inline-flex;
      align-items: center;
      gap: 0.24rem;
      white-space: nowrap;
    }
    .rk-delta-down {
      font-family: var(--font-mono, monospace);
      font-size: 0.82rem;
      font-weight: 600;
      color: #fb7185;
      white-space: nowrap;
    }
    .rk-delta-flat {
      font-family: var(--font-mono, monospace);
      font-size: 0.8rem;
      color: var(--text-muted, #64748b);
    }
    .rk-drivers {
      display: flex;
      flex-wrap: wrap;
      justify-content: flex-end;
      gap: 0.25rem;
      margin-top: 0.2rem;
    }
    .rk-driver-chip {
      font-size: 0.65rem;
      font-weight: 600;
      padding: 1px 6px;
      border-radius: 999px;
      border: 1px solid rgba(56, 189, 248, 0.35);
      background: rgba(56, 189, 248, 0.1);
      color: #bae6fd;
    }

    /* Footer / Pagination */
    .rk-footer {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
      padding: 0.75rem 1rem;
      border-top: 1px solid rgba(148, 163, 184, 0.12);
      background: rgba(8, 12, 20, 0.45);
      font-size: 0.78rem;
      color: var(--text-secondary, #94a3b8);
    }
    .rk-pager {
      display: inline-flex;
      align-items: center;
      gap: 0.4rem;
    }
    .rk-pager-btn {
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: rgba(15, 23, 42, 0.75);
      color: var(--text-primary, #e2e8f0);
      font-size: 0.78rem;
      font-weight: 600;
      padding: 0.34rem 0.72rem;
      border-radius: 8px;
      cursor: pointer;
    }
    .rk-pager-btn:disabled {
      opacity: 0.4;
      cursor: not-allowed;
    }
    .rk-pager-btn:not(:disabled):hover {
      border-color: rgba(56, 189, 248, 0.55);
      background: rgba(56, 189, 248, 0.12);
    }
    .rk-empty-state {
      padding: 2.5rem 1.25rem;
      text-align: center;
      color: var(--text-secondary, #94a3b8);
      font-size: 0.88rem;
    }
    .rk-skeleton-bar {
      height: 14px;
      border-radius: 6px;
      background: linear-gradient(90deg, rgba(148, 163, 184, 0.08) 25%, rgba(148, 163, 184, 0.18) 50%, rgba(148, 163, 184, 0.08) 75%);
      background-size: 200% 100%;
      animation: rkShimmer 1.3s infinite linear;
    }
    @keyframes rkShimmer {
      0% { background-position: 200% 0; }
      100% { background-position: -200% 0; }
    }
  `;
  document.head.appendChild(style);
}

// ==================== API FETCHERS ====================

async function fetchRankingsFromServer(ctx) {
  const params = {
    region: ui.region || undefined,
    server: ui.server || undefined,
    class: ui.classKey || undefined,
    faction: ui.faction || undefined,
    mode: ui.mode || 'power',
    page: ui.page,
    limit: ui.limit
  };

  if (typeof ctx?.api?.getRankings === 'function') {
    return ctx.api.getRankings(params);
  }

  const usp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== '') usp.set(k, String(v));
  }
  const res = await fetch(`/api/rankings?${usp.toString()}`, {
    headers: { Accept: 'application/json' }
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.json();
}

async function fetchDpsCatalogFromServer(region, ctx) {
  if (typeof ctx?.api?.getDpsRankingsCatalog === 'function') {
    return ctx.api.getDpsRankingsCatalog(region);
  }
  if (typeof ctx?.api?.getInstanceDpsCatalog === 'function') {
    return ctx.api.getInstanceDpsCatalog(region);
  }
  const usp = new URLSearchParams();
  if (region) usp.set('region', region);
  const res = await fetch(`/api/rankings/dps/catalog?${usp.toString()}`, {
    headers: { Accept: 'application/json' }
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.json();
}

async function fetchDpsRankingsFromServer(ctx) {
  const d = ui.dps;
  const params = {
    region: d.region || 'eu',
    dungeonId: d.dungeonId || undefined,
    bossMobCode: d.bossMobCode || undefined,
    className: d.className || undefined,
    class: d.className || undefined,
    meter: d.meter || undefined,
    minDurationSeconds: d.minDurationSeconds,
    limit: d.limit
  };

  if (typeof ctx?.api?.getDpsRankings === 'function') {
    return ctx.api.getDpsRankings(params);
  }
  if (typeof ctx?.api?.getInstanceDpsRankings === 'function') {
    return ctx.api.getInstanceDpsRankings(params);
  }

  const usp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== '') usp.set(k, String(v));
  }
  const res = await fetch(`/api/rankings/dps?${usp.toString()}`, {
    headers: { Accept: 'application/json' }
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.json();
}

async function loadRankings(container, ctx) {
  const seq = ++ui.fetchSeq;
  ui.loading = true;
  ui.error = null;
  draw(container, ctx);

  try {
    const res = await fetchRankingsFromServer(ctx);
    if (seq !== ui.fetchSeq) return;
    ui.data = res || null;
    if (Array.isArray(res?.servers) && res.servers.length > 0) {
      ui.servers = res.servers;
    }
    if (res?.error) {
      ui.error = res.error;
    }
  } catch (err) {
    if (seq !== ui.fetchSeq) return;
    ui.error = err?.message || tr(ctx, 'Rangliste konnte nicht geladen werden.', 'Failed to load rankings.');
  } finally {
    if (seq === ui.fetchSeq) {
      ui.loading = false;
      draw(container, ctx);
    }
  }
}

async function loadDpsCatalog(container, ctx, force = false) {
  const d = ui.dps;
  if (!force && d.catalog && d.catalogRegion === d.region) return;
  const seq = ++d.catalogSeq;
  d.catalogLoading = true;

  try {
    const res = await fetchDpsCatalogFromServer(d.region, ctx);
    if (seq !== d.catalogSeq) return;
    d.catalog = res || null;
    d.catalogRegion = d.region;
  } catch {
    // Non-fatal; table still loads
  } finally {
    if (seq === d.catalogSeq) {
      d.catalogLoading = false;
      if (ui.mode === 'dps') draw(container, ctx);
    }
  }
}

async function loadDpsRankings(container, ctx) {
  const d = ui.dps;
  const seq = ++d.fetchSeq;
  d.loading = true;
  d.error = null;
  draw(container, ctx);

  const catalogPromise = (!d.catalog || d.catalogRegion !== d.region)
    ? loadDpsCatalog(container, ctx)
    : Promise.resolve();

  try {
    const [res] = await Promise.all([fetchDpsRankingsFromServer(ctx), catalogPromise]);
    if (seq !== d.fetchSeq) return;
    d.data = res || null;
    if (res?.error && (!Array.isArray(res?.entries) || res.entries.length === 0)) {
      d.error = res.error;
    }
  } catch (err) {
    if (seq !== d.fetchSeq) return;
    d.error = err?.message || tr(ctx, 'Instanz-DPS-Rangliste konnte nicht geladen werden.', 'Failed to load Instance DPS rankings.');
  } finally {
    if (seq === d.fetchSeq) {
      d.loading = false;
      draw(container, ctx);
    }
  }
}

// ==================== ARMORY DIRECT NAVIGATION ====================

function openCharacterInArmory(row, ctx) {
  const cleanName = String(row?.name || row?.playerName || '').trim();
  if (!cleanName) return;

  const region = normalizeRankingRegion(row.armoryRegion || row.region || (ui.mode === 'dps' ? ui.dps.region : ui.region) || 'eu');
  const serverId = row.serverId ? String(row.serverId) : '';
  const serverSlug = String(row.serverSlug || '').trim();
  const serverName = String(row.serverName || serverSlug || '').trim();
  const factionLower = String(row.faction || '').toLowerCase();
  const raceId = row.raceId !== undefined && row.raceId !== null && row.raceId !== ''
    ? Number(row.raceId)
    : (factionLower === 'elyos' ? 1 : factionLower === 'asmodian' ? 2 : 0);

  const clsName = String(row.className || row.classHint || '').trim();
  const target = {
    name: cleanName,
    region,
    serverId,
    serverSlug,
    serverName,
    characterId: String(row.characterId || '').trim(),
    classKey: String(row.classKey || clsName).trim().toLowerCase(),
    className: clsName,
    raceId,
    faction: String(row.faction || '').trim(),
    level: Number(row.level || 0),
    combatPower: Number(row.combatPower || 0),
    itemLevel: Number(row.itemLevel || row.gearScore || 0),
    profileImage: String(row.profileImage || '').trim()
  };

  if (typeof window !== 'undefined') {
    window.__aetherPendingArmoryDirect = target;
    try {
      window.dispatchEvent(new CustomEvent('aetherlog:armory-direct', { detail: target }));
    } catch {}
  }

  if (ctx?.state) {
    // Explicitly clear quick-search so Armory NEVER drops into the search bar!
    ctx.state.armoryQuickSearch = null;
    ctx.state.selectedArmoryCharacterId = target.characterId || target.name;
    ctx.state.selectedArmoryServerId = target.serverId || target.serverSlug || target.serverName || null;
    ctx.state.selectedArmoryRegion = target.region;
  }

  if (typeof ctx?.navigate === 'function') {
    ctx.navigate('armory', {
      directCharacter: target,
      characterId: target.characterId || target.name,
      serverId: target.serverId || target.serverSlug || target.serverName || undefined,
      region: target.region
    });
  } else if (typeof ctx?.openCharacterInArmory === 'function') {
    ctx.openCharacterInArmory(target);
  }
}

// ==================== FILTERING HELPERS ====================

function getFilteredRows() {
  const rows = Array.isArray(ui.data?.rows) ? ui.data.rows : [];
  const q = ui.nameFilter.trim().toLowerCase();
  if (!q) return rows;
  return rows.filter((r) => {
    const name = String(r.name || '').toLowerCase();
    const srv = String(r.serverName || '').toLowerCase();
    const cls = String(r.className || '').toLowerCase();
    return name.includes(q) || srv.includes(q) || cls.includes(q);
  });
}

function getFilteredDpsRows() {
  const raw = Array.isArray(ui.dps.data?.entries)
    ? ui.dps.data.entries
    : (Array.isArray(ui.dps.data?.rows) ? ui.dps.data.rows : []);

  const cat = ui.dps.category;
  const q = ui.dps.nameFilter.trim().toLowerCase();

  return raw.filter((r) => {
    if (cat && !ui.dps.dungeonId && !ui.dps.bossMobCode) {
      if (!matchesDpsCategory(r.category, cat)) return false;
    }
    if (!q) return true;
    const player = String(r.playerName || '').toLowerCase();
    const boss = String(r.bossName || '').toLowerCase();
    const dungeon = String(r.dungeonName || '').toLowerCase();
    const cls = String(r.className || r.classHint || '').toLowerCase();
    const meter = String(r.meterBadge || r.meter || '').toLowerCase();
    return player.includes(q) || boss.includes(q) || dungeon.includes(q) || cls.includes(q) || meter.includes(q);
  });
}

function getFilteredCatalogOptions() {
  const cat = ui.dps.category;
  const q = ui.dps.targetSearch.trim().toLowerCase();
  const allDungeons = Array.isArray(ui.dps.catalog?.dungeons) ? ui.dps.catalog.dungeons : [];
  const allBosses = Array.isArray(ui.dps.catalog?.bosses) ? ui.dps.catalog.bosses : [];

  const dungeons = allDungeons
    .filter((d) => matchesDpsCategory(d.category, cat))
    .filter((d) => !q || String(d.display || d.name || '').toLowerCase().includes(q) || String(d.category || '').toLowerCase().includes(q))
    .slice(0, 28);

  const bosses = allBosses
    .filter((b) => matchesDpsCategory(b.category, cat))
    .filter((b) => {
      if (!q) return true;
      return String(b.name || '').toLowerCase().includes(q)
        || String(b.dungeonDisplay || b.dungeonName || '').toLowerCase().includes(q)
        || String(b.tier || '').toLowerCase().includes(q);
    })
    .slice(0, 42);

  return { dungeons, bosses };
}

// ==================== RENDER HELPERS ====================

function renderRankBadge(rank) {
  const n = Number(rank) || 0;
  if (n === 1) return `<span class="rk-rank-badge medal-1">#1</span>`;
  if (n === 2) return `<span class="rk-rank-badge medal-2">#2</span>`;
  if (n === 3) return `<span class="rk-rank-badge medal-3">#3</span>`;
  return `<span class="rk-rank-badge">#${n}</span>`;
}

function renderRowsHtml(ctx) {
  if (ui.loading && !ui.data) {
    return Array.from({ length: 10 }, () => `
      <tr class="rk-row">
        <td><div class="rk-skeleton-bar" style="width:28px;"></div></td>
        <td><div class="rk-skeleton-bar" style="width:170px;"></div></td>
        <td><div class="rk-skeleton-bar" style="width:96px;"></div></td>
        <td><div class="rk-skeleton-bar" style="width:32px;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:52px;margin-left:auto;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:76px;margin-left:auto;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:68px;margin-left:auto;"></div></td>
      </tr>
    `).join('');
  }

  const rows = getFilteredRows();
  if (rows.length === 0) {
    const msg = ui.error
      ? escapeHtml(ui.error)
      : ui.nameFilter.trim()
        ? tr(ctx, `Keine Spieler auf dieser Seite passen zu „${escapeHtml(ui.nameFilter.trim())}“.`, `No players on this page match "${escapeHtml(ui.nameFilter.trim())}".`)
        : tr(ctx, 'Keine Ranglisten-Einträge für diese Filter gefunden.', 'No ranked players found for these filters.');
    return `
      <tr>
        <td colspan="7" class="rk-empty-state">${msg}</td>
      </tr>
    `;
  }

  return rows.map((row, idx) => {
    const rankNum = Number(row.rank) || ((ui.page - 1) * ui.limit + idx + 1);
    const rankClass = rankNum === 1 ? 'is-rank-1' : rankNum === 2 ? 'is-rank-2' : rankNum === 3 ? 'is-rank-3' : '';
    const clsName = row.className || row.classKey || 'Gladiator';
    const clsAccent = resolveClassAccent(clsName, ctx);
    const factionLower = String(row.faction || '').toLowerCase();
    const factionDot = factionLower === 'elyos'
      ? `<span class="rk-faction-dot elyos" title="Elyos"></span>`
      : factionLower === 'asmodian'
        ? `<span class="rk-faction-dot asmodian" title="${tr(ctx, 'Asmodier', 'Asmodian')}"></span>`
        : '';
    const initials = escapeHtml((row.name || '?').slice(0, 2).toUpperCase());
    const avatarInner = row.profileImage
      ? `<img src="${escapeHtml(row.profileImage)}" alt="" loading="lazy" onerror="this.remove();" />`
      : initials;

    const delta = Number(row.delta7d) || 0;
    const deltaHtml = delta > 0
      ? `<span class="rk-delta-up">▲ +${fmtNum(ctx, delta)}</span>`
      : delta < 0
        ? `<span class="rk-delta-down">▼ ${fmtNum(ctx, delta)}</span>`
        : `<span class="rk-delta-flat">—</span>`;

    const drivers = Array.isArray(row.gainDrivers) && row.gainDrivers.length > 0
      ? `<div class="rk-drivers">${row.gainDrivers.map((d) => `<span class="rk-driver-chip">${escapeHtml(d)}</span>`).join('')}</div>`
      : '';

    const updatedAgo = formatUpdatedAgo(row.updatedAgo, ctx);
    const regionText = regionLabelLocalized(row.region, row.regionLabel, ctx);

    return `
      <tr class="rk-row ${rankClass}" data-rk-idx="${idx}" title="${tr(ctx, 'Klicken, um im Armory zu öffnen', 'Click to inspect in Armory')}">
        <td>${renderRankBadge(rankNum)}</td>
        <td>
          <div class="rk-char-cell">
            <div class="rk-avatar" style="box-shadow:0 0 0 2px ${escapeHtml(clsAccent)};">
              ${avatarInner}
            </div>
            <div class="rk-char-info">
              <div class="rk-char-name-row">
                <span class="rk-char-name">${escapeHtml(row.name || '—')}</span>
                ${factionDot}
              </div>
              <span class="rk-char-class">
                ${renderClassIcon(clsName, 16)}
                <span>${escapeHtml(classLabelLocalized(clsName, ctx))}</span>
              </span>
            </div>
          </div>
        </td>
        <td>
          <span class="rk-server-name">${escapeHtml(row.serverName || '—')}</span>
          <span class="rk-region-sub">${escapeHtml(regionText)}</span>
        </td>
        <td><span class="rk-lv-pill">${row.level ? `Lv. ${row.level}` : '—'}</span></td>
        <td class="num"><span class="rk-ilv">${row.itemLevel ? fmtNum(ctx, row.itemLevel) : '—'}</span></td>
        <td class="num">
          <span class="rk-cp-val">${row.combatPower ? fmtNum(ctx, row.combatPower) : '—'}</span>
          ${updatedAgo ? `<span class="rk-updated-sub">${escapeHtml(updatedAgo)}</span>` : ''}
        </td>
        <td class="num">
          ${deltaHtml}
          ${drivers}
        </td>
      </tr>
    `;
  }).join('');
}

function renderDpsRowsHtml(ctx) {
  if (ui.dps.loading && !ui.dps.data) {
    return Array.from({ length: 10 }, () => `
      <tr class="rk-row">
        <td><div class="rk-skeleton-bar" style="width:28px;"></div></td>
        <td><div class="rk-skeleton-bar" style="width:165px;"></div></td>
        <td><div class="rk-skeleton-bar" style="width:190px;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:76px;margin-left:auto;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:62px;margin-left:auto;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:46px;margin-left:auto;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:68px;margin-left:auto;"></div></td>
        <td class="num"><div class="rk-skeleton-bar" style="width:110px;margin-left:auto;"></div></td>
      </tr>
    `).join('');
  }

  const rows = getFilteredDpsRows();
  if (rows.length === 0) {
    const msg = ui.dps.error
      ? escapeHtml(ui.dps.error)
      : ui.dps.meter === 'AetherLog'
        ? tr(
            ctx,
            'Keine lokalen AetherLog Boss-Kills für diese Filter archiviert. Schließe einen Boss-Kampf im Live-Combat-Meter ab, um hier zu erscheinen.',
            'No local AetherLog boss kills archived for these filters. Complete a boss fight in the Live Combat Meter to appear here.'
          )
        : ui.dps.nameFilter.trim()
          ? tr(ctx, `Keine Parses passen zu „${escapeHtml(ui.dps.nameFilter.trim())}“.`, `No parses match "${escapeHtml(ui.dps.nameFilter.trim())}".`)
          : tr(ctx, 'Keine Instanz-DPS-Parses für diese Filter gefunden.', 'No Instance DPS parses found for these filters.');
    return `
      <tr>
        <td colspan="8" class="rk-empty-state">${msg}</td>
      </tr>
    `;
  }

  return rows.map((row, idx) => {
    const rankNum = idx + 1;
    const rankClass = rankNum === 1 ? 'is-rank-1' : rankNum === 2 ? 'is-rank-2' : rankNum === 3 ? 'is-rank-3' : '';
    const clsName = row.className || row.classHint || 'Gladiator';
    const clsAccent = resolveClassAccent(clsName, ctx);
    const initials = escapeHtml((row.playerName || '?').slice(0, 2).toUpperCase());

    const bossTitle = row.bossName || row.dungeonName || tr(ctx, 'Instanz-Boss', 'Instance Boss');
    const dungeonSub = row.dungeonName && row.dungeonName !== bossTitle ? row.dungeonName : (row.category || '');
    const tierBadge = row.dungeonTier ? `<span class="rk-tier-badge">${escapeHtml(row.dungeonTier)}</span>` : '';
    const bossThumb = row.bossIconUrl
      ? `<img src="${escapeHtml(row.bossIconUrl)}" alt="" loading="lazy" onerror="this.remove();" />`
      : '👹';

    const dpsVal = Math.round(Number(row.dps) || 0);
    const totalDmg = Number(row.totalDamage) || 0;
    const durText = fmtDuration(row.combatDuration);
    const whenText = formatRelativeIso(row.createdAt, ctx);

    const cp = Number(row.combatPower) || 0;
    const gs = Number(row.gearScore) || 0;
    const cpGsHtml = cp > 0 || gs > 0
      ? `<span class="rk-ilv">${cp > 0 ? fmtNum(ctx, cp) : '—'}</span>${gs > 0 ? `<span class="rk-updated-sub">GS ${fmtNum(ctx, gs)}</span>` : ''}`
      : `<span class="rk-delta-flat">—</span>`;

    const isAether = String(row.meter || '').toLowerCase() === 'aetherlog';
    const meterClass = isAether ? 'is-aetherlog' : 'is-abysslogs';
    const meterLabel = isAether
      ? tr(ctx, 'AetherLog (Lokal)', 'AetherLog (Local)')
      : 'AbyssLogs · NotMeter';

    const extLink = row.encounterUrl
      ? `<a class="rk-ext-link" href="${escapeHtml(row.encounterUrl)}" target="_blank" rel="noopener noreferrer" data-rk-ext-link title="${tr(ctx, 'Parse auf AbyssLogs öffnen', 'Open parse on AbyssLogs')}">↗</a>`
      : '';

    const verifiedHtml = row.verified
      ? `<span class="rk-verified-pill" title="${tr(ctx, 'Verifizierter Boss-Kill', 'Verified boss parse')}">🛡 ✓ ${tr(ctx, 'Verifiziert', 'Verified')}</span>`
      : (whenText ? `<span class="rk-updated-sub">${escapeHtml(whenText)}</span>` : '');

    return `
      <tr class="rk-row ${rankClass}" data-rk-dps-idx="${idx}" title="${tr(ctx, 'Klicken, um Spieler im Armory zu öffnen', 'Click to inspect player in Armory')}">
        <td>${renderRankBadge(rankNum)}</td>
        <td>
          <div class="rk-char-cell">
            <div class="rk-avatar" style="box-shadow:0 0 0 2px ${escapeHtml(clsAccent)};">
              ${initials}
            </div>
            <div class="rk-char-info">
              <div class="rk-char-name-row">
                <span class="rk-char-name">${escapeHtml(row.playerName || '—')}</span>
              </div>
              <span class="rk-char-class">
                ${renderClassIcon(clsName, 16)}
                <span>${escapeHtml(classLabelLocalized(clsName, ctx))}</span>
                ${row.serverName ? `<span>· ${escapeHtml(row.serverName)}</span>` : ''}
              </span>
            </div>
          </div>
        </td>
        <td>
          <div class="rk-boss-cell">
            <div class="rk-boss-portrait">${bossThumb}</div>
            <div class="rk-boss-info">
              <span class="rk-boss-name">${escapeHtml(bossTitle)}</span>
              <span class="rk-boss-sub">
                ${dungeonSub ? `<span>${escapeHtml(dungeonSub)}</span>` : ''}
                ${tierBadge}
              </span>
            </div>
          </div>
        </td>
        <td class="num">
          <span class="rk-dps-val ${rankNum <= 3 ? 'is-top' : ''}">${fmtNum(ctx, dpsVal)}</span>
          ${whenText && row.verified ? `<span class="rk-updated-sub">${escapeHtml(whenText)}</span>` : ''}
        </td>
        <td class="num" title="${totalDmg > 0 ? escapeHtml(fmtNum(ctx, totalDmg)) : ''}">
          <span class="rk-ilv">${fmtCompactDamage(totalDmg, ctx)}</span>
        </td>
        <td class="num">
          <span class="rk-lv-pill">${escapeHtml(durText)}</span>
        </td>
        <td class="num">
          ${cpGsHtml}
        </td>
        <td class="num">
          <div class="rk-meter-stack">
            <span class="rk-meter-badge ${meterClass}">
              <span>${escapeHtml(meterLabel)}</span>
              ${extLink}
            </span>
            ${verifiedHtml}
          </div>
        </td>
      </tr>
    `;
  }).join('');
}

function renderComboMenuHtml(ctx) {
  const { dungeons, bosses } = getFilteredCatalogOptions();
  const hasSelection = Boolean(ui.dps.dungeonId || ui.dps.bossMobCode);

  const allOpt = `
    <button type="button" class="rk-combo-opt ${!hasSelection ? 'is-selected' : ''}" data-rk-pick-clear>
      <span style="width:26px;text-align:center;font-size:0.95rem;">🌐</span>
      <span class="rk-combo-opt-body">
        <span class="rk-combo-opt-title">${tr(ctx, 'Alle Instanzen & Bosse', 'All Instances & Bosses')}</span>
        <span class="rk-combo-opt-sub">${tr(ctx, 'Serverweite Top-Parses', 'Server-wide top parses')}</span>
      </span>
    </button>
  `;

  const dungeonHtml = dungeons.length > 0
    ? `<div class="rk-combo-group-hdr">${tr(ctx, 'Instanzen', 'Instances')} (${dungeons.length})</div>` +
      dungeons.map((d) => {
        const selected = String(ui.dps.dungeonId) === String(d.id) && !ui.dps.bossMobCode;
        return `
          <button type="button" class="rk-combo-opt ${selected ? 'is-selected' : ''}" data-rk-pick-dungeon="${d.id}" data-rk-pick-label="${escapeHtml(d.display || d.name)}">
            ${d.bossIconUrl ? `<img class="rk-combo-thumb" src="${escapeHtml(d.bossIconUrl)}" alt="" loading="lazy" onerror="this.style.display='none';" />` : ''}
            <span class="rk-combo-opt-body">
              <span class="rk-combo-opt-title">${escapeHtml(d.display || d.name)}</span>
              <span class="rk-combo-opt-sub">${escapeHtml(d.category || '')}${d.bossCount ? ` · ${d.bossCount} ${d.bossCount === 1 ? 'Boss' : tr(ctx, 'Bosse', 'Bosses')}` : ''}</span>
            </span>
          </button>
        `;
      }).join('')
    : '';

  const bossHtml = bosses.length > 0
    ? `<div class="rk-combo-group-hdr">${tr(ctx, 'Bosse', 'Bosses')} (${bosses.length})</div>` +
      bosses.map((b) => {
        const selected = String(ui.dps.bossMobCode) === String(b.mobCode);
        const label = b.tier ? `${b.name} (${b.tier})` : b.name;
        return `
          <button type="button" class="rk-combo-opt ${selected ? 'is-selected' : ''}" data-rk-pick-boss="${b.mobCode}" data-rk-pick-label="${escapeHtml(label)}">
            ${b.bossIconUrl ? `<img class="rk-combo-thumb" src="${escapeHtml(b.bossIconUrl)}" alt="" loading="lazy" onerror="this.style.display='none';" />` : ''}
            <span class="rk-combo-opt-body">
              <span class="rk-combo-opt-title">${escapeHtml(b.name)}</span>
              <span class="rk-combo-opt-sub">${escapeHtml(b.dungeonDisplay || b.dungeonName || b.category || '')}${b.tier && !String(b.dungeonDisplay || '').includes(b.tier) ? ` · ${escapeHtml(b.tier)}` : ''}</span>
            </span>
          </button>
        `;
      }).join('')
    : '';

  const emptyNote = dungeons.length === 0 && bosses.length === 0
    ? `<div style="padding:0.75rem;text-align:center;font-size:0.78rem;color:var(--text-muted);">${
        ui.dps.catalogLoading
          ? tr(ctx, 'Lade Instanz-Katalog…', 'Loading instance catalog…')
          : tr(ctx, 'Keine passende Instanz oder kein Boss gefunden.', 'No matching instance or boss found.')
      }</div>`
    : '';

  return allOpt + dungeonHtml + bossHtml + emptyNote;
}

function updateTableBodyOnly(container, ctx) {
  const tbody = container.querySelector('[data-rk-tbody]');
  if (!tbody) return;

  if (ui.mode === 'dps') {
    tbody.innerHTML = renderDpsRowsHtml(ctx);
    bindDpsRowClicks(container, ctx);

    const countEl = container.querySelector('[data-rk-visible-count]');
    if (countEl) {
      const visible = getFilteredDpsRows().length;
      const totalLoaded = Array.isArray(ui.dps.data?.entries) ? ui.dps.data.entries.length : 0;
      countEl.textContent = ui.dps.nameFilter.trim()
        ? tr(ctx, `${visible} von ${totalLoaded} Parses gefiltert · Klick öffnet Armory`, `Filtered ${visible} of ${totalLoaded} parses · Click any player to open Armory`)
        : tr(ctx, `${visible} Parses angezeigt · Klick auf Spieler öffnet Armory`, `Showing ${visible} parses · Click any player to open Armory`);
    }
    return;
  }

  tbody.innerHTML = renderRowsHtml(ctx);
  bindRowClicks(container, ctx);

  const countEl = container.querySelector('[data-rk-visible-count]');
  if (countEl) {
    const visible = getFilteredRows().length;
    const totalOnPage = Array.isArray(ui.data?.rows) ? ui.data.rows.length : 0;
    countEl.textContent = ui.nameFilter.trim()
      ? tr(ctx, `${visible} von ${totalOnPage} auf dieser Seite gefiltert`, `Filtered ${visible} of ${totalOnPage} on this page`)
      : tr(ctx, `${totalOnPage} Spieler angezeigt · Klick öffnet Armory`, `Showing ${totalOnPage} players · Click any row to open Armory`);
  }
}

function bindRowClicks(container, ctx) {
  const filtered = getFilteredRows();
  container.querySelectorAll('[data-rk-idx]').forEach((trEl) => {
    trEl.addEventListener('click', () => {
      const idx = Number(trEl.dataset.rkIdx);
      const row = filtered[idx];
      if (row) openCharacterInArmory(row, ctx);
    });
  });
}

function bindDpsRowClicks(container, ctx) {
  const filtered = getFilteredDpsRows();
  container.querySelectorAll('[data-rk-ext-link]').forEach((link) => {
    link.addEventListener('click', (e) => {
      e.stopPropagation();
    });
  });
  container.querySelectorAll('[data-rk-dps-idx]').forEach((trEl) => {
    trEl.addEventListener('click', () => {
      const idx = Number(trEl.dataset.rkDpsIdx);
      const row = filtered[idx];
      if (row) openCharacterInArmory(row, ctx);
    });
  });
}

function bindComboMenuEvents(container, ctx) {
  const menu = container.querySelector('[data-rk-combo-menu]');
  if (!menu) return;

  menu.querySelector('[data-rk-pick-clear]')?.addEventListener('click', (e) => {
    e.stopPropagation();
    ui.dps.dungeonId = '';
    ui.dps.bossMobCode = '';
    ui.dps.targetLabel = '';
    ui.dps.targetSearch = '';
    ui.dps.dropdownOpen = false;
    loadDpsRankings(container, ctx);
  });

  menu.querySelectorAll('[data-rk-pick-dungeon]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      ui.dps.dungeonId = btn.dataset.rkPickDungeon || '';
      ui.dps.bossMobCode = '';
      ui.dps.targetLabel = btn.dataset.rkPickLabel || '';
      ui.dps.targetSearch = '';
      ui.dps.dropdownOpen = false;
      loadDpsRankings(container, ctx);
    });
  });

  menu.querySelectorAll('[data-rk-pick-boss]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      ui.dps.bossMobCode = btn.dataset.rkPickBoss || '';
      ui.dps.dungeonId = '';
      ui.dps.targetLabel = btn.dataset.rkPickLabel || '';
      ui.dps.targetSearch = '';
      ui.dps.dropdownOpen = false;
      loadDpsRankings(container, ctx);
    });
  });
}

function renderDpsSourcePillsHtml(ctx) {
  const sources = Array.isArray(ui.dps.data?.sources) && ui.dps.data.sources.length > 0
    ? ui.dps.data.sources
    : [
        { id: 'abysslogs', name: 'AbyssLogs API', meters: 'AbyssLogs · NotMeter', status: 'live', count: null },
        { id: 'aetherlog', name: 'AetherLog Local Logs', meters: 'AetherLog', status: 'live', count: null }
      ];

  return sources.map((src) => {
    const isAbyss = src.id === 'abysslogs';
    const online = src.status !== 'offline';
    const cls = isAbyss ? 'is-abysslogs' : 'is-aetherlog';
    const label = isAbyss
      ? 'AbyssLogs · NotMeter'
      : tr(ctx, 'AetherLog (Lokal)', 'AetherLog');
    const countBadge = src.count !== null && src.count !== undefined
      ? `<span class="rk-api-count">${fmtNum(ctx, src.count)}</span>`
      : '';
    const statusText = online ? '' : `<span style="opacity:0.75;">(${tr(ctx, 'Offline', 'Offline')})</span>`;

    return `
      <span class="rk-api-pill ${cls}" title="${escapeHtml(src.name || label)}">
        <span class="rk-live-dot ${online ? '' : 'is-offline'}"></span>
        <span>${escapeHtml(label)}</span>
        ${statusText}
        ${countBadge}
      </span>
    `;
  }).join('');
}

// ==================== MAIN DRAW ====================

function draw(container, ctx) {
  ensureRankingsStyles();

  if (outsideClickHandler) {
    document.removeEventListener('click', outsideClickHandler);
    outsideClickHandler = null;
  }

  const isDps = ui.mode === 'dps';

  // Stats for Power/Climbers mode
  const totalRanked = ui.data?.totalRanked || ui.data?.filteredTotal || 0;
  const serversCount = ui.data?.serversCount || (ui.servers.length > 0 ? ui.servers.length : 106);
  const regionsCount = ui.data?.regionsCount || 5;
  const topRefreshLabel = tr(ctx, 'Stündlich', ui.data?.topRefresh || 'Hourly');
  const pages = Math.max(1, Number(ui.data?.pages) || 1);
  const filteredTotal = Number(ui.data?.filteredTotal) || 0;
  const visibleRows = getFilteredRows();
  const totalOnPage = Array.isArray(ui.data?.rows) ? ui.data.rows.length : 0;

  // Stats for Instance DPS mode
  const dpsVisibleRows = isDps ? getFilteredDpsRows() : [];
  const dpsTopDps = dpsVisibleRows.length > 0 ? Math.round(Number(dpsVisibleRows[0].dps) || 0) : 0;
  const dpsIndexedTotal = Number(ui.dps.data?.abyssLogsTotal) || Number(ui.dps.data?.total) || 0;
  const dpsBossesCount = Number(ui.dps.catalog?.bossesCount) || (Array.isArray(ui.dps.catalog?.bosses) ? ui.dps.catalog.bosses.length : 0);
  const dpsDungeonsCount = Number(ui.dps.catalog?.dungeonsCount) || (Array.isArray(ui.dps.catalog?.dungeons) ? ui.dps.catalog.dungeons.length : 0);
  const dpsSources = Array.isArray(ui.dps.data?.sources) ? ui.dps.data.sources : [];
  const liveSourcesCount = dpsSources.length > 0 ? dpsSources.filter((s) => s.status === 'live').length : 2;
  const totalSourcesCount = dpsSources.length > 0 ? dpsSources.length : 2;

  const heroEyebrow = isDps
    ? `<span>⚔</span><span>${tr(ctx, 'MULTI-API INSTANZ-DPS-RANGLISTE', 'MULTI-API INSTANCE DPS LEADERBOARD')}</span>`
    : `<span>🏆</span><span>${tr(ctx, 'AION 2 GLOBALE RANGLISTE', 'AION 2 GLOBAL LEADERBOARD')}</span>`;

  const heroTitle = isDps
    ? tr(ctx, 'Instanz-DPS-Rangliste', 'Instance DPS Rankings')
    : ui.mode === 'climbers'
      ? tr(ctx, 'Schnellste Aufsteiger', 'Fastest Climbers')
      : tr(ctx, 'Kampfkraft-Rangliste', 'Combat Power Rankings');

  const heroSub = isDps
    ? tr(
        ctx,
        'Serverweite Boss-DPS-Parses aus AbyssLogs / NotMeter & lokalen AetherLog Boss-Kills — Klick auf einen Spieler öffnet direkt das Armory.',
        'Server-wide boss DPS parses from AbyssLogs / NotMeter & local AetherLog clears — click any player to inspect directly in Armory.'
      )
    : ui.mode === 'climbers'
      ? tr(ctx, 'Wer in den letzten 7 Tagen am meisten Kampfkraft gewonnen hat — Klick auf einen Spieler öffnet direkt das Armory.', 'Who gained the most Combat Power over the last 7 days — click any player to inspect directly in Armory.')
      : tr(ctx, 'Live-Leaderboard über alle Regionen, Server, Klassen & Fraktionen — Klick auf einen Spieler öffnet direkt das Armory.', 'Live leaderboard across all regions, servers, classes & factions — click any player to inspect directly in Armory.');

  const heroStatsHtml = isDps
    ? `
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'INDEXIERTE PARSES', 'INDEXED PARSES')}</span>
        <span class="rk-stat-val accent">${dpsIndexedTotal > 0 ? fmtNum(ctx, dpsIndexedTotal) : '—'}</span>
      </div>
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'TOP DPS', 'TOP DPS')}</span>
        <span class="rk-stat-val gold">${dpsTopDps > 0 ? fmtNum(ctx, dpsTopDps) : '—'}</span>
      </div>
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'INSTANZEN / BOSSE', 'INSTANCES / BOSSES')}</span>
        <span class="rk-stat-val">${dpsDungeonsCount > 0 || dpsBossesCount > 0 ? `${dpsDungeonsCount} / ${dpsBossesCount}` : '—'}</span>
      </div>
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'AKTIVE QUELLEN', 'ACTIVE FEEDS')}</span>
        <span class="rk-stat-val">${liveSourcesCount} / ${totalSourcesCount} Live</span>
      </div>
    `
    : `
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'GELISTETE DAEVAS', 'RANKED DAEVAS')}</span>
        <span class="rk-stat-val accent">${totalRanked > 0 ? fmtNum(ctx, totalRanked) : '—'}</span>
      </div>
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'SERVER', 'SERVERS')}</span>
        <span class="rk-stat-val">${fmtNum(ctx, serversCount)}</span>
      </div>
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'REGIONEN', 'REGIONS')}</span>
        <span class="rk-stat-val">${fmtNum(ctx, regionsCount)}</span>
      </div>
      <div class="rk-stat-pill">
        <span class="rk-stat-label">${tr(ctx, 'TOP-UPDATE', 'TOP REFRESH')}</span>
        <span class="rk-stat-val">${escapeHtml(topRefreshLabel)}</span>
      </div>
    `;

  const serverOptions = (ui.servers || [])
    .filter((s) => !ui.region || String(s.region || '').toLowerCase() === ui.region)
    .map((s) => {
      const val = String(s.id || s.slug || s.name);
      const selected = ui.server === val ? 'selected' : '';
      const suffix = !ui.region && s.region ? ` (${String(s.region).toUpperCase()})` : '';
      const facTag = s.faction ? ` · ${s.faction === 'Asmodian' ? tr(ctx, 'Asmo', 'Asmo') : 'Elyos'}` : '';
      return `<option value="${escapeHtml(val)}" ${selected}>${escapeHtml(s.name + suffix + facTag)}</option>`;
    })
    .join('');

  const dpsFilterSectionHtml = `
    <section class="rk-filters">
      <div class="rk-pills-bar">
        <div class="rk-region-pills">
          <span class="rk-pill-label">${tr(ctx, 'Region', 'Region')}</span>
          ${DPS_REGIONS.map((r) => `
            <button type="button" class="rk-pill ${ui.dps.region === r.id ? 'is-active' : ''}" data-rk-dps-region="${r.id}">
              ${escapeHtml(isGerman(ctx) ? r.labelDe : r.labelEn)}
            </button>
          `).join('')}
        </div>

        <div class="rk-region-pills">
          <span class="rk-pill-label">${tr(ctx, 'Mindestdauer', 'Min Duration')}</span>
          ${DPS_DURATIONS.map((dur) => `
            <button type="button" class="rk-pill is-dur ${ui.dps.minDurationSeconds === dur.value ? 'is-active' : ''}" data-rk-dps-duration="${dur.value}">
              ${escapeHtml(isGerman(ctx) ? dur.labelDe : dur.labelEn)}
            </button>
          `).join('')}
        </div>
      </div>

      <div class="rk-region-pills">
        <span class="rk-pill-label">${tr(ctx, 'Kategorie', 'Category')}</span>
        ${DPS_CATEGORIES.map((c) => `
          <button type="button" class="rk-pill is-cat ${ui.dps.category === c.key ? 'is-active' : ''}" data-rk-dps-category="${escapeHtml(c.key)}">
            ${escapeHtml(isGerman(ctx) ? c.labelDe : c.labelEn)}
          </button>
        `).join('')}
      </div>

      <div class="rk-dps-controls-row">
        <!-- Searchable Instance / Boss Dropdown -->
        <div class="rk-combo" data-rk-combo>
          <div class="rk-search-wrap">
            <span class="rk-search-ico">🏰</span>
            <input
              type="text"
              class="rk-input"
              data-rk-combo-input
              value="${escapeHtml(ui.dps.dropdownOpen ? ui.dps.targetSearch : (ui.dps.targetLabel || ''))}"
              placeholder="${tr(ctx, 'Instanz oder Boss suchen…', 'Search instance or boss…')}"
              autocomplete="off"
            />
            ${(ui.dps.dungeonId || ui.dps.bossMobCode || ui.dps.targetSearch)
              ? `<button type="button" class="rk-search-clear" data-rk-combo-clear title="${tr(ctx, 'Auswahl zurücksetzen', 'Clear selection')}">✕</button>`
              : ''}
          </div>
          ${ui.dps.dropdownOpen ? `<div class="rk-combo-menu" data-rk-combo-menu>${renderComboMenuHtml(ctx)}</div>` : ''}
        </div>

        <select class="rk-select" data-rk-dps-class aria-label="${tr(ctx, 'Klasse', 'Class')}">
          ${CLASSES.map((c) => `
            <option value="${escapeHtml(c.display)}" ${ui.dps.className === c.display ? 'selected' : ''}>
              ${escapeHtml(isGerman(ctx) ? c.labelDe : c.labelEn)}
            </option>
          `).join('')}
        </select>

        <select class="rk-select" data-rk-dps-meter aria-label="${tr(ctx, 'DPS-Meter', 'DPS Meter')}">
          ${DPS_METERS.map((m) => `
            <option value="${escapeHtml(m.key)}" ${ui.dps.meter === m.key ? 'selected' : ''}>
              ${escapeHtml(isGerman(ctx) ? m.labelDe : m.labelEn)}
            </option>
          `).join('')}
        </select>

        <div class="rk-search-wrap">
          <span class="rk-search-ico">🔍</span>
          <input
            type="text"
            class="rk-input"
            data-rk-search
            value="${escapeHtml(ui.dps.nameFilter)}"
            placeholder="${tr(ctx, 'Spieler oder Boss filtern…', 'Filter player or boss…')}"
          />
          ${ui.dps.nameFilter ? `<button type="button" class="rk-search-clear" data-rk-clear-search title="${tr(ctx, 'Zurücksetzen', 'Clear')}">✕</button>` : ''}
        </div>

        <button type="button" class="rk-btn-icon" data-rk-refresh ${ui.dps.loading ? 'disabled' : ''}>
          <span>${ui.dps.loading ? '⏳' : '↻'}</span>
          <span>${tr(ctx, 'Aktualisieren', 'Refresh')}</span>
        </button>
      </div>
    </section>
  `;

  const powerFilterSectionHtml = `
    <section class="rk-filters">
      <div class="rk-region-pills">
        ${REGIONS.map((r) => `
          <button type="button" class="rk-pill ${ui.region === r.id ? 'is-active' : ''}" data-rk-region="${r.id}">
            ${escapeHtml(isGerman(ctx) ? r.labelDe : r.labelEn)}
          </button>
        `).join('')}
      </div>

      <div class="rk-controls-row">
        <select class="rk-select" data-rk-server aria-label="${tr(ctx, 'Server', 'Server')}">
          <option value="">${tr(ctx, 'Alle Server', 'All servers')}</option>
          ${serverOptions}
        </select>

        <select class="rk-select" data-rk-class aria-label="${tr(ctx, 'Klasse', 'Class')}">
          ${CLASSES.map((c) => `
            <option value="${c.key}" ${ui.classKey === c.key ? 'selected' : ''}>
              ${escapeHtml(isGerman(ctx) ? c.labelDe : c.labelEn)}
            </option>
          `).join('')}
        </select>

        <select class="rk-select" data-rk-faction aria-label="${tr(ctx, 'Fraktion', 'Faction')}">
          ${FACTIONS.map((f) => `
            <option value="${f.key}" ${ui.faction === f.key ? 'selected' : ''}>
              ${escapeHtml(isGerman(ctx) ? f.labelDe : f.labelEn)}
            </option>
          `).join('')}
        </select>

        <div class="rk-search-wrap">
          <span class="rk-search-ico">🔍</span>
          <input
            type="text"
            class="rk-input"
            data-rk-search
            value="${escapeHtml(ui.nameFilter)}"
            placeholder="${tr(ctx, 'Spieler, Server oder Klasse filtern…', 'Filter player, server, or class…')}"
          />
          ${ui.nameFilter ? `<button type="button" class="rk-search-clear" data-rk-clear-search title="${tr(ctx, 'Zurücksetzen', 'Clear')}">✕</button>` : ''}
        </div>

        <button type="button" class="rk-btn-icon" data-rk-refresh ${ui.loading ? 'disabled' : ''}>
          <span>${ui.loading ? '⏳' : '↻'}</span>
          <span>${tr(ctx, 'Aktualisieren', 'Refresh')}</span>
        </button>
      </div>
    </section>
  `;

  const tableSectionHtml = isDps
    ? `
      <section class="rk-table-card">
        <div class="rk-table-scroll">
          <table class="a2-rankings-table">
            <thead>
              <tr>
                <th style="width:66px;">#</th>
                <th>${tr(ctx, 'Spieler', 'Player')}</th>
                <th>${tr(ctx, 'Boss / Instanz', 'Boss / Instance')}</th>
                <th class="num" style="width:128px;">DPS</th>
                <th class="num" style="width:108px;">${tr(ctx, 'Gesamtschaden', 'Total Dmg')}</th>
                <th class="num" style="width:86px;">${tr(ctx, 'Dauer', 'Duration')}</th>
                <th class="num" style="width:118px;">${tr(ctx, 'KK / GS', 'CP / GS')}</th>
                <th class="num" style="width:168px;">${tr(ctx, 'DPS-Meter', 'DPS Meter')}</th>
              </tr>
            </thead>
            <tbody data-rk-tbody style="opacity:${ui.dps.loading ? '0.6' : '1'}; transition: opacity 0.15s ease;">
              ${renderDpsRowsHtml(ctx)}
            </tbody>
          </table>
        </div>

        <div class="rk-footer">
          <span data-rk-visible-count>
            ${tr(
              ctx,
              `${dpsVisibleRows.length} Parses angezeigt · Klick auf Spieler öffnet Armory`,
              `Showing ${dpsVisibleRows.length} parses · Click any player to open Armory`
            )}
          </span>
          <span style="font-size:0.74rem;color:var(--text-muted);">
            ${tr(ctx, 'Echte Live-Daten · 0 Fake-Parses', 'Real live parses · Zero fabricated data')}
          </span>
        </div>
      </section>
    `
    : `
      <section class="rk-table-card">
        <div class="rk-table-scroll">
          <table class="a2-rankings-table">
            <thead>
              <tr>
                <th style="width:68px;">#</th>
                <th>${tr(ctx, 'Charakter', 'Character')}</th>
                <th>${tr(ctx, 'Server', 'Server')}</th>
                <th style="width:78px;">${tr(ctx, 'Stufe', 'Lv')}</th>
                <th class="num" style="width:110px;">${tr(ctx, 'Item-Stufe', 'Item Lv')}</th>
                <th class="num" style="width:150px;">${tr(ctx, 'Kampfkraft', 'Combat Power')}</th>
                <th class="num" style="width:155px;">${ui.mode === 'climbers' ? tr(ctx, '7-Tage-Zuwachs', '7d Gain') : tr(ctx, '7 Tage', '7 Days')}</th>
              </tr>
            </thead>
            <tbody data-rk-tbody style="opacity:${ui.loading ? '0.6' : '1'}; transition: opacity 0.15s ease;">
              ${renderRowsHtml(ctx)}
            </tbody>
          </table>
        </div>

        <div class="rk-footer">
          <span data-rk-visible-count>
            ${ui.nameFilter.trim()
              ? tr(ctx, `${visibleRows.length} von ${totalOnPage} auf dieser Seite gefiltert`, `Filtered ${visibleRows.length} of ${totalOnPage} on this page`)
              : tr(ctx, `${totalOnPage} Spieler angezeigt · Klick öffnet Armory`, `Showing ${totalOnPage} players · Click any row to open Armory`)}
          </span>

          <div class="rk-pager">
            <button type="button" class="rk-pager-btn" data-rk-page-prev ${ui.page <= 1 || ui.loading ? 'disabled' : ''}>
              ← ${tr(ctx, 'Zurück', 'Prev')}
            </button>
            <span class="mono" style="padding:0 0.45rem;">
              ${tr(ctx, `Seite ${fmtNum(ctx, ui.page)} / ${fmtNum(ctx, pages)}`, `Page ${fmtNum(ctx, ui.page)} / ${fmtNum(ctx, pages)}`)}
            </span>
            <button type="button" class="rk-pager-btn" data-rk-page-next ${ui.page >= pages || ui.loading ? 'disabled' : ''}>
              ${tr(ctx, 'Weiter', 'Next')} →
            </button>
          </div>
        </div>
      </section>
    `;

  container.innerHTML = `
    <div class="rk-shell" data-rankings-root>
      <!-- Hero Banner -->
      <section class="rk-hero ${isDps ? 'is-dps-mode' : ''}">
        <div class="rk-hero-copy">
          <span class="rk-hero-eyebrow">${heroEyebrow}</span>
          <h1 class="rk-hero-title">${heroTitle}</h1>
          <p class="rk-hero-sub">${heroSub}</p>
        </div>

        <div class="rk-stats-grid">
          ${heroStatsHtml}
        </div>
      </section>

      <!-- Mode Switch + Source Attribution -->
      <div class="rk-mode-row">
        <div class="rk-segmented" role="tablist">
          <button type="button" class="rk-seg-btn ${ui.mode === 'power' ? 'is-active' : ''}" data-rk-mode="power">
            <span>🏆</span>
            <span>${tr(ctx, 'Kampfkraft', 'Combat Power')}</span>
          </button>
          <button type="button" class="rk-seg-btn ${ui.mode === 'climbers' ? 'is-active' : ''}" data-rk-mode="climbers">
            <span>📈</span>
            <span>${tr(ctx, 'Schnellste Aufsteiger', 'Fastest Climbers')}</span>
          </button>
          <button type="button" class="rk-seg-btn ${ui.mode === 'dps' ? 'is-active is-dps' : ''}" data-rk-mode="dps">
            <span>⚔</span>
            <span>${tr(ctx, 'Instanz-DPS', 'Instance DPS')}</span>
          </button>
        </div>

        ${isDps
          ? `<div class="rk-api-strip">${renderDpsSourcePillsHtml(ctx)}</div>`
          : `
            <div class="rk-source-meta">
              <span class="rk-live-dot"></span>
              <span>${tr(ctx, 'Live-Daten via aion2index.com', 'Live data via aion2index.com')}</span>
              ${filteredTotal > 0 && ui.mode === 'power'
                ? `<span>·</span><strong style="color:var(--text-primary);">${fmtNum(ctx, filteredTotal)}</strong> <span>${tr(ctx, 'Treffer', 'matched')}</span>`
                : ''}
            </div>
          `}
      </div>

      <!-- Filter Bar -->
      ${isDps ? dpsFilterSectionHtml : powerFilterSectionHtml}

      <!-- Leaderboard Table -->
      ${tableSectionHtml}
    </div>
  `;

  // Bind Mode Switch
  container.querySelectorAll('[data-rk-mode]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const next = btn.dataset.rkMode;
      if (!next || next === ui.mode) return;
      ui.mode = next;
      ui.dps.dropdownOpen = false;
      if (next === 'dps') {
        if (!ui.dps.initialized) {
          ui.dps.initialized = true;
          loadDpsRankings(container, ctx);
        } else {
          draw(container, ctx);
          if (!ui.dps.data && !ui.dps.loading) {
            loadDpsRankings(container, ctx);
          }
        }
      } else {
        ui.page = 1;
        loadRankings(container, ctx);
      }
    });
  });

  if (isDps) {
    // Bind DPS Region Pills
    container.querySelectorAll('[data-rk-dps-region]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const next = btn.dataset.rkDpsRegion || 'eu';
        if (next === ui.dps.region) return;
        ui.dps.region = next;
        ui.dps.dungeonId = '';
        ui.dps.bossMobCode = '';
        ui.dps.targetLabel = '';
        ui.dps.targetSearch = '';
        ui.dps.dropdownOpen = false;
        loadDpsRankings(container, ctx);
      });
    });

    // Bind DPS Duration Pills
    container.querySelectorAll('[data-rk-dps-duration]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const next = Number(btn.dataset.rkDpsDuration);
        if (!Number.isFinite(next) || next === ui.dps.minDurationSeconds) return;
        ui.dps.minDurationSeconds = next;
        loadDpsRankings(container, ctx);
      });
    });

    // Bind DPS Category Pills
    container.querySelectorAll('[data-rk-dps-category]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const next = btn.dataset.rkDpsCategory ?? '';
        if (next === ui.dps.category) return;
        ui.dps.category = next;
        if (ui.dps.dungeonId || ui.dps.bossMobCode) {
          ui.dps.dungeonId = '';
          ui.dps.bossMobCode = '';
          ui.dps.targetLabel = '';
          loadDpsRankings(container, ctx);
        } else {
          draw(container, ctx);
        }
      });
    });

    // Bind Searchable Instance / Boss Combobox
    const comboWrap = container.querySelector('[data-rk-combo]');
    const comboInput = container.querySelector('[data-rk-combo-input]');
    comboInput?.addEventListener('focus', () => {
      if (!ui.dps.dropdownOpen) {
        ui.dps.dropdownOpen = true;
        ui.dps.targetSearch = '';
        draw(container, ctx);
        const refreshedInput = container.querySelector('[data-rk-combo-input]');
        refreshedInput?.focus();
      }
    });
    comboInput?.addEventListener('input', (e) => {
      ui.dps.targetSearch = e.target.value || '';
      if (!ui.dps.dropdownOpen) {
        ui.dps.dropdownOpen = true;
        draw(container, ctx);
        const refreshedInput = container.querySelector('[data-rk-combo-input]');
        if (refreshedInput) {
          refreshedInput.focus();
          refreshedInput.setSelectionRange(ui.dps.targetSearch.length, ui.dps.targetSearch.length);
        }
        return;
      }
      const menu = container.querySelector('[data-rk-combo-menu]');
      if (menu) {
        menu.innerHTML = renderComboMenuHtml(ctx);
        bindComboMenuEvents(container, ctx);
      }
    });
    container.querySelector('[data-rk-combo-clear]')?.addEventListener('click', (e) => {
      e.stopPropagation();
      const hadTarget = Boolean(ui.dps.dungeonId || ui.dps.bossMobCode);
      ui.dps.dungeonId = '';
      ui.dps.bossMobCode = '';
      ui.dps.targetLabel = '';
      ui.dps.targetSearch = '';
      ui.dps.dropdownOpen = false;
      if (hadTarget) {
        loadDpsRankings(container, ctx);
      } else {
        draw(container, ctx);
      }
    });

    bindComboMenuEvents(container, ctx);

    if (ui.dps.dropdownOpen && comboWrap) {
      outsideClickHandler = (ev) => {
        if (!comboWrap.contains(ev.target)) {
          ui.dps.dropdownOpen = false;
          ui.dps.targetSearch = '';
          draw(container, ctx);
        }
      };
      setTimeout(() => {
        if (outsideClickHandler) document.addEventListener('click', outsideClickHandler);
      }, 0);
    }

    // Bind Class & Meter Selects
    container.querySelector('[data-rk-dps-class]')?.addEventListener('change', (e) => {
      ui.dps.className = e.target.value || '';
      loadDpsRankings(container, ctx);
    });
    container.querySelector('[data-rk-dps-meter]')?.addEventListener('change', (e) => {
      ui.dps.meter = e.target.value || '';
      loadDpsRankings(container, ctx);
    });

    // Instant Player/Boss Name Filter
    container.querySelector('[data-rk-search]')?.addEventListener('input', (e) => {
      ui.dps.nameFilter = e.target.value || '';
      updateTableBodyOnly(container, ctx);
    });
    container.querySelector('[data-rk-clear-search]')?.addEventListener('click', () => {
      ui.dps.nameFilter = '';
      draw(container, ctx);
      container.querySelector('[data-rk-search]')?.focus();
    });

    // Refresh
    container.querySelector('[data-rk-refresh]')?.addEventListener('click', () => {
      loadDpsRankings(container, ctx);
    });

    bindDpsRowClicks(container, ctx);
    return;
  }

  // ===== Power / Climbers Bindings =====

  // Bind Region Pills
  container.querySelectorAll('[data-rk-region]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const next = btn.dataset.rkRegion ?? '';
      if (next === ui.region) return;
      ui.region = next;
      ui.server = ''; // reset server when switching region
      ui.page = 1;
      loadRankings(container, ctx);
    });
  });

  // Bind Selects
  container.querySelector('[data-rk-server]')?.addEventListener('change', (e) => {
    ui.server = e.target.value || '';
    ui.page = 1;
    loadRankings(container, ctx);
  });
  container.querySelector('[data-rk-class]')?.addEventListener('change', (e) => {
    ui.classKey = e.target.value || '';
    ui.page = 1;
    loadRankings(container, ctx);
  });
  container.querySelector('[data-rk-faction]')?.addEventListener('change', (e) => {
    ui.faction = e.target.value || '';
    ui.page = 1;
    loadRankings(container, ctx);
  });

  // Instant Name Filter (updates tbody in place without losing focus)
  const searchInput = container.querySelector('[data-rk-search]');
  searchInput?.addEventListener('input', (e) => {
    ui.nameFilter = e.target.value || '';
    updateTableBodyOnly(container, ctx);
  });
  container.querySelector('[data-rk-clear-search]')?.addEventListener('click', () => {
    ui.nameFilter = '';
    draw(container, ctx);
    container.querySelector('[data-rk-search]')?.focus();
  });

  // Refresh & Pagination
  container.querySelector('[data-rk-refresh]')?.addEventListener('click', () => {
    loadRankings(container, ctx);
  });
  container.querySelector('[data-rk-page-prev]')?.addEventListener('click', () => {
    if (ui.page > 1) {
      ui.page -= 1;
      loadRankings(container, ctx);
    }
  });
  container.querySelector('[data-rk-page-next]')?.addEventListener('click', () => {
    if (ui.page < pages) {
      ui.page += 1;
      loadRankings(container, ctx);
    }
  });

  bindRowClicks(container, ctx);
}

export async function renderRankings(container, ctx) {
  if (!container) return;
  if (!ui.initialized) {
    ui.initialized = true;
    if (ui.mode === 'dps') {
      ui.dps.initialized = true;
      await loadDpsRankings(container, ctx);
    } else {
      await loadRankings(container, ctx);
    }
    return;
  }
  draw(container, ctx);
  if (ui.mode === 'dps') {
    if (!ui.dps.data && !ui.dps.loading) {
      await loadDpsRankings(container, ctx);
    }
  } else if (!ui.data && !ui.loading) {
    await loadRankings(container, ctx);
  }
}
