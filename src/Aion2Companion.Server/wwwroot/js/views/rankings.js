// AetherLog v7.18 — Global Combat Power Rankings & Fastest Climbers Leaderboard
// Live data via /api/rankings (powered by aion2index.com), Direct 1-click Armory inspect & 100% DE/EN localization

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

const CLASSES = [
  { key: '', labelDe: 'Alle Klassen', labelEn: 'All classes' },
  { key: 'templar', display: 'Templar', labelDe: 'Templer', labelEn: 'Templar' },
  { key: 'gladiator', display: 'Gladiator', labelDe: 'Gladiator', labelEn: 'Gladiator' },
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
  mode: 'power', // 'power' | 'climbers'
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
  fetchSeq: 0
};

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
  const hit = REGIONS.find((x) => x.id === r);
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
  if (document.getElementById('aetherlog-rankings-styles-v717')) return;

  const style = document.createElement('style');
  style.id = 'aetherlog-rankings-styles-v717';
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
      max-width: 560px;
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

    .rk-source-meta {
      display: inline-flex;
      align-items: center;
      gap: 0.6rem;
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
    .rk-region-pills {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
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

    .rk-controls-row {
      display: grid;
      grid-template-columns: minmax(170px, 1fr) minmax(160px, 1fr) minmax(145px, 0.85fr) minmax(200px, 1.35fr) auto;
      gap: 0.55rem;
      align-items: center;
    }
    @media (max-width: 1024px) {
      .rk-controls-row {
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
      min-width: 740px;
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
      min-width: 190px;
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
      max-width: 210px;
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

function openCharacterInArmory(row, ctx) {
  const cleanName = String(row?.name || '').trim();
  if (!cleanName) return;

  const region = normalizeRankingRegion(row.region || ui.region || 'eu');
  const serverId = row.serverId ? String(row.serverId) : '';
  const serverSlug = String(row.serverSlug || '').trim();
  const serverName = String(row.serverName || serverSlug || '').trim();
  const factionLower = String(row.faction || '').toLowerCase();
  const raceId = row.raceId !== undefined && row.raceId !== null && row.raceId !== ''
    ? Number(row.raceId)
    : (factionLower === 'elyos' ? 1 : factionLower === 'asmodian' ? 2 : 0);

  const target = {
    name: cleanName,
    region,
    serverId,
    serverSlug,
    serverName,
    characterId: String(row.characterId || '').trim(),
    classKey: String(row.classKey || row.className || '').trim().toLowerCase(),
    className: String(row.className || '').trim(),
    raceId,
    faction: String(row.faction || '').trim(),
    level: Number(row.level || 0),
    combatPower: Number(row.combatPower || 0),
    itemLevel: Number(row.itemLevel || 0),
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

function updateTableBodyOnly(container, ctx) {
  const tbody = container.querySelector('[data-rk-tbody]');
  if (!tbody) return;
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

function draw(container, ctx) {
  ensureRankingsStyles();

  const totalRanked = ui.data?.totalRanked || ui.data?.filteredTotal || 0;
  const serversCount = ui.data?.serversCount || (ui.servers.length > 0 ? ui.servers.length : 106);
  const regionsCount = ui.data?.regionsCount || 5;
  const topRefreshLabel = tr(ctx, 'Stündlich', ui.data?.topRefresh || 'Hourly');
  const pages = Math.max(1, Number(ui.data?.pages) || 1);
  const filteredTotal = Number(ui.data?.filteredTotal) || 0;
  const visibleRows = getFilteredRows();
  const totalOnPage = Array.isArray(ui.data?.rows) ? ui.data.rows.length : 0;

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

  container.innerHTML = `
    <div class="rk-shell" data-rankings-root>
      <!-- Hero Banner -->
      <section class="rk-hero">
        <div class="rk-hero-copy">
          <span class="rk-hero-eyebrow">
            <span>🏆</span>
            <span>${tr(ctx, 'AION 2 GLOBALE RANGLISTE', 'AION 2 GLOBAL LEADERBOARD')}</span>
          </span>
          <h1 class="rk-hero-title">
            ${ui.mode === 'climbers'
              ? tr(ctx, 'Schnellste Aufsteiger', 'Fastest Climbers')
              : tr(ctx, 'Kampfkraft-Rangliste', 'Combat Power Rankings')}
          </h1>
          <p class="rk-hero-sub">
            ${ui.mode === 'climbers'
              ? tr(ctx, 'Wer in den letzten 7 Tagen am meisten Kampfkraft gewonnen hat — Klick auf einen Spieler öffnet direkt das Armory.', 'Who gained the most Combat Power over the last 7 days — click any player to inspect directly in Armory.')
              : tr(ctx, 'Live-Leaderboard über alle Regionen, Server, Klassen & Fraktionen — Klick auf einen Spieler öffnet direkt das Armory.', 'Live leaderboard across all regions, servers, classes & factions — click any player to inspect directly in Armory.')}
          </p>
        </div>

        <div class="rk-stats-grid">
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
        </div>
      </section>

      <!-- Mode Switch -->
      <div class="rk-mode-row">
        <div class="rk-segmented" role="tablist">
          <button type="button" class="rk-seg-btn ${ui.mode === 'power' ? 'is-active' : ''}" data-rk-mode="power">
            <span>⚔</span>
            <span>${tr(ctx, 'Kampfkraft', 'Combat Power')}</span>
          </button>
          <button type="button" class="rk-seg-btn ${ui.mode === 'climbers' ? 'is-active' : ''}" data-rk-mode="climbers">
            <span>📈</span>
            <span>${tr(ctx, 'Schnellste Aufsteiger', 'Fastest Climbers')}</span>
          </button>
        </div>

        <div class="rk-source-meta">
          <span class="rk-live-dot"></span>
          <span>${tr(ctx, 'Live-Daten via aion2index.com', 'Live data via aion2index.com')}</span>
          ${filteredTotal > 0 && ui.mode === 'power'
            ? `<span>·</span><strong style="color:var(--text-primary);">${fmtNum(ctx, filteredTotal)}</strong> <span>${tr(ctx, 'Treffer', 'matched')}</span>`
            : ''}
        </div>
      </div>

      <!-- Filter Bar -->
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

      <!-- Leaderboard Table -->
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
    </div>
  `;

  // Bind Mode Switch
  container.querySelectorAll('[data-rk-mode]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const next = btn.dataset.rkMode;
      if (!next || next === ui.mode) return;
      ui.mode = next;
      ui.page = 1;
      loadRankings(container, ctx);
    });
  });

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
    await loadRankings(container, ctx);
    return;
  }
  draw(container, ctx);
  if (!ui.data && !ui.loading) {
    await loadRankings(container, ctx);
  }
}
