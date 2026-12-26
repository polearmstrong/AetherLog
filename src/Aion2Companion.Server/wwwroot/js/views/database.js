// AetherLog v7.18 — Aion 2 Wiki & Database View
// Landing Hub (Hero Search + Category Grid) & Category Browser (Collapsible Tree, Grade Filters,
// List/Grid Toggle, Pagination, Real PlayNC CDN Icons, Strict Aion 2 Rarity Colors & Detail Modal)
// 100% Real Client-Extracted & PlayNC-Verified Aion 2 Data (Zero Fabrication) · Full DE & EN

import { escapeHtml, getPlayNcLang, getShortLang } from '../state.js';

const PAGE_SIZE = 40;
const MAX_CACHE_ENTRIES = 120;

const ui = {
  mode: 'hub', // 'hub' | 'browse'
  lang: '',
  categoriesData: null,
  categoriesLoading: false,
  categoriesError: '',
  category: 'items',
  subCategory: 'all',
  query: '',
  hubQuery: '',
  hubResults: null,
  hubSearching: false,
  grade: 'all',
  viewMode: 'list', // 'list' | 'grid'
  page: 1,
  browseData: null,
  browseLoading: false,
  browseError: '',
  expandedCats: new Set(['items', 'skills', 'npcs']),
  selectedItem: null,
  wikiLookup: null,
  wikiLookupLoading: false,
  debounceTimer: null,
  hubDebounceTimer: null,
  browseSeq: 0,
  hubSeq: 0,
  cache: new Map(),
  langListenerAttached: false,
  activeContainer: null,
  activeCtx: null
};

// Strict Official Aion 2 Rarity Colors for Wiki & Database
// Heroic: red-orange (#ef4444 / #f97316), Unique: gold (#f59e0b),
// Special: cyan (#38bdf8), Rare: green (#22c55e / #4ade80), Common: grey (#94a3b8)
function dbGradeStyle(gradeRaw, isEn = false) {
  const key = String(gradeRaw || 'common').trim().toLowerCase();
  if (key === 'heroic' || key === 'epic' || key === 'mythic') {
    return {
      key: 'heroic',
      label: isEn ? 'Heroic' : 'Legendär',
      color: '#ef4444',
      accent: '#f97316',
      text: '#f87171',
      bg: 'rgba(239, 68, 68, 0.14)',
      border: 'rgba(239, 68, 68, 0.56)',
      glow: 'rgba(249, 115, 22, 0.25)'
    };
  }
  if (key === 'unique' || key === 'fabled') {
    return {
      key: 'unique',
      label: isEn ? 'Unique' : 'Einzigartig',
      color: '#f59e0b',
      accent: '#fbbf24',
      text: '#fbbf24',
      bg: 'rgba(245, 158, 11, 0.14)',
      border: 'rgba(245, 158, 11, 0.55)',
      glow: 'rgba(245, 158, 11, 0.22)'
    };
  }
  if (key === 'special' || key === 'legend' || key === 'legendary') {
    return {
      key: 'special',
      label: isEn ? 'Special' : 'Spezial',
      color: '#38bdf8',
      accent: '#7dd3fc',
      text: '#7dd3fc',
      bg: 'rgba(56, 189, 248, 0.14)',
      border: 'rgba(56, 189, 248, 0.54)',
      glow: 'rgba(56, 189, 248, 0.22)'
    };
  }
  if (key === 'rare' || key === 'superior') {
    return {
      key: 'rare',
      label: isEn ? 'Rare' : 'Selten',
      color: '#22c55e',
      accent: '#4ade80',
      text: '#4ade80',
      bg: 'rgba(34, 197, 94, 0.14)',
      border: 'rgba(34, 197, 94, 0.52)',
      glow: 'rgba(74, 222, 128, 0.2)'
    };
  }
  return {
    key: 'common',
    label: isEn ? 'Common' : 'Gewöhnlich',
    color: '#94a3b8',
    accent: '#cbd5e1',
    text: '#cbd5e1',
    bg: 'rgba(148, 163, 184, 0.10)',
    border: 'rgba(148, 163, 184, 0.36)',
    glow: 'rgba(148, 163, 184, 0.12)'
  };
}

function isEnglish(ctx) {
  const lang = ctx?.state?.settings?.language || getShortLang();
  return String(lang).toLowerCase().startsWith('en');
}

function tr(ctx, de, en) {
  return isEnglish(ctx) ? en : de;
}

function fmtInt(ctx, num) {
  const n = Number(num);
  if (!Number.isFinite(n)) return '0';
  return Math.round(n).toLocaleString(isEnglish(ctx) ? 'en-US' : 'de-DE');
}

function getCategoryEmoji(catId) {
  const map = {
    items: '⚔️',
    currency: '🪙',
    'item-sets': '🛡️',
    skills: '✨',
    npcs: '👹',
    titles: '👑',
    skins: '👘',
    wings: '🪽',
    pets: '🐾',
    gatherables: '💎',
    arcana: '🃏',
    theostones: '🔮',
    pantheon: '🏛️',
    missions: '📜',
    'daeva-passes': '🎟️',
    'status-effects': '🔥',
    dungeons: '🏰',
    regions: '🗺️',
    'daevanion-boards': '🌌'
  };
  return map[catId] || '📚';
}

function getCategoryLabel(catId, isEn) {
  const cat = ui.categoriesData?.categories?.find((c) => c.id === catId);
  if (cat) return isEn ? (cat.labelEn || cat.label) : (cat.labelDe || cat.label);
  if (catId === 'all') return isEn ? 'All Categories' : 'Alle Kategorien';
  return catId;
}

function cacheSet(key, value) {
  if (ui.cache.size >= MAX_CACHE_ENTRIES) {
    const firstKey = ui.cache.keys().next().value;
    if (firstKey !== undefined) ui.cache.delete(firstKey);
  }
  ui.cache.set(key, value);
}

async function fetchCategoriesApi(ctx, langCode) {
  if (ctx?.api?.getDatabaseCategories) {
    return await ctx.api.getDatabaseCategories(langCode);
  }
  const res = await fetch(`/api/database/categories?lang=${encodeURIComponent(langCode)}`, {
    headers: { Accept: 'application/json' }
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json();
}

async function fetchBrowseApi(ctx, params) {
  if (ctx?.api?.browseDatabase) {
    return await ctx.api.browseDatabase(params);
  }
  const usp = new URLSearchParams();
  for (const [k, v] of Object.entries(params || {})) {
    if (v !== undefined && v !== null && v !== '') usp.set(k, String(v));
  }
  const res = await fetch(`/api/database/browse?${usp.toString()}`, {
    headers: { Accept: 'application/json' }
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json();
}

async function fetchLiveWikiApi(query) {
  const res = await fetch(`/api/wiki/search?q=${encodeURIComponent(query)}&limit=4`, {
    headers: { Accept: 'application/json' }
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json();
}

function ensureDatabaseStyles() {
  if (typeof document === 'undefined') return;
  if (document.getElementById('aetherlog-wiki-db-styles')) return;
  const style = document.createElement('style');
  style.id = 'aetherlog-wiki-db-styles';
  style.textContent = `
    .db-root {
      display: flex;
      flex-direction: column;
      gap: var(--card-gap, 0.85rem);
      width: 100%;
      min-width: 0;
      box-sizing: border-box;
    }

    /* Hero Search Hub */
    .db-hero {
      position: relative;
      display: flex;
      flex-direction: column;
      align-items: center;
      text-align: center;
      gap: 0.78rem;
      padding: 1.55rem 1.25rem 1.35rem;
      border-radius: calc(var(--radius, 10px) + 4px);
      background:
        radial-gradient(ellipse 74% 88% at 50% -10%, rgba(var(--accent-rgb, 129, 140, 248), 0.19), transparent 72%),
        linear-gradient(180deg, rgba(16, 22, 36, 0.94) 0%, rgba(10, 14, 24, 0.97) 100%);
      border: 1px solid rgba(var(--accent-rgb, 129, 140, 248), 0.28);
      box-shadow: 0 12px 32px rgba(0, 0, 0, 0.34);
      overflow: visible;
    }
    .db-hero-kicker {
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      padding: 0.22rem 0.72rem;
      border-radius: 999px;
      font-size: 0.72rem;
      font-weight: 700;
      letter-spacing: 0.04em;
      text-transform: uppercase;
      color: var(--accent, #818cf8);
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.12);
      border: 1px solid rgba(var(--accent-rgb, 129, 140, 248), 0.32);
    }
    .db-hero-title {
      margin: 0;
      font-size: clamp(1.32rem, 2.3vw, 1.85rem);
      font-weight: 800;
      letter-spacing: -0.02em;
      color: var(--text-primary, #f8fafc);
    }
    .db-hero-sub {
      margin: 0;
      max-width: 680px;
      font-size: 0.84rem;
      color: var(--text-secondary, #94a3b8);
      line-height: 1.45;
    }
    .db-hero-search-wrap {
      position: relative;
      width: 100%;
      max-width: 680px;
      z-index: 30;
    }
    .db-search-box {
      display: flex;
      align-items: center;
      gap: 0.55rem;
      width: 100%;
      padding: 0.52rem 0.78rem;
      border-radius: 12px;
      background: rgba(7, 10, 19, 0.92);
      border: 1.5px solid rgba(148, 163, 184, 0.28);
      box-shadow: inset 0 1px 3px rgba(0, 0, 0, 0.5), 0 6px 20px rgba(0, 0, 0, 0.28);
      transition: border-color 0.16s ease, box-shadow 0.16s ease;
    }
    .db-search-box:focus-within {
      border-color: rgba(var(--accent-rgb, 129, 140, 248), 0.82);
      box-shadow: 0 0 0 3px rgba(var(--accent-rgb, 129, 140, 248), 0.16), 0 8px 24px rgba(0, 0, 0, 0.35);
    }
    .db-search-input {
      flex: 1;
      min-width: 0;
      border: none;
      outline: none;
      background: transparent;
      color: var(--text-primary, #f8fafc);
      font-size: 0.92rem;
      font-family: inherit;
    }
    .db-search-input::placeholder {
      color: var(--text-muted, #64748b);
    }
    .db-search-clear {
      border: none;
      background: rgba(148, 163, 184, 0.16);
      color: var(--text-secondary, #cbd5e1);
      width: 24px;
      height: 24px;
      border-radius: 50%;
      cursor: pointer;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      font-size: 0.75rem;
      transition: background 0.14s ease, color 0.14s ease;
    }
    .db-search-clear:hover {
      background: rgba(239, 68, 68, 0.24);
      color: #fca5a5;
    }
    .db-quick-chips {
      display: flex;
      flex-wrap: wrap;
      justify-content: center;
      gap: 0.36rem;
      max-width: 720px;
    }
    .db-quick-chip {
      border: 1px solid rgba(148, 163, 184, 0.24);
      background: rgba(15, 23, 42, 0.72);
      color: var(--text-secondary, #cbd5e1);
      border-radius: 999px;
      padding: 0.2rem 0.62rem;
      font-size: 0.73rem;
      font-weight: 600;
      cursor: pointer;
      transition: border-color 0.14s ease, color 0.14s ease, transform 0.14s ease, background 0.14s ease;
    }
    .db-quick-chip:hover {
      border-color: rgba(var(--accent-rgb, 129, 140, 248), 0.65);
      color: var(--text-primary, #f8fafc);
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.16);
      transform: translateY(-1px);
    }

    /* Hub Instant Search Dropdown */
    .db-instant-panel {
      position: absolute;
      top: calc(100% + 6px);
      left: 0;
      right: 0;
      background: rgba(11, 15, 26, 0.99);
      border: 1px solid rgba(var(--accent-rgb, 129, 140, 248), 0.45);
      border-radius: 12px;
      box-shadow: 0 20px 44px rgba(0, 0, 0, 0.68);
      max-height: 410px;
      overflow-y: auto;
      text-align: left;
      z-index: 50;
    }
    .db-instant-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 0.5rem 0.78rem;
      border-bottom: 1px solid rgba(148, 163, 184, 0.14);
      font-size: 0.74rem;
      color: var(--text-secondary, #94a3b8);
    }
    .db-instant-row {
      display: flex;
      align-items: center;
      gap: 0.62rem;
      width: 100%;
      padding: 0.48rem 0.78rem;
      border: none;
      border-bottom: 1px solid rgba(148, 163, 184, 0.08);
      background: transparent;
      color: var(--text-primary, #f8fafc);
      text-align: left;
      cursor: pointer;
      transition: background 0.12s ease;
    }
    .db-instant-row:hover {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.14);
    }

    /* Hub Category Cards */
    .db-hub-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(235px, 1fr));
      gap: var(--card-gap, 0.75rem);
    }
    .db-cat-card {
      position: relative;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      padding: var(--density-pad, 0.85rem);
      border-radius: var(--radius, 10px);
      background: linear-gradient(160deg, rgba(19, 25, 40, 0.92) 0%, rgba(11, 15, 25, 0.96) 100%);
      border: 1px solid rgba(148, 163, 184, 0.18);
      color: var(--text-primary, #f8fafc);
      text-align: left;
      cursor: pointer;
      transition: transform 0.16s cubic-bezier(0.22, 1, 0.36, 1), border-color 0.16s ease, box-shadow 0.16s ease, background 0.16s ease;
      overflow: hidden;
    }
    .db-cat-card::before {
      content: '';
      position: absolute;
      inset: 0 0 auto 0;
      height: 2px;
      background: var(--cat-accent, #818cf8);
      opacity: 0.55;
      transition: opacity 0.16s ease;
    }
    .db-cat-card:hover {
      transform: translateY(-2px);
      border-color: color-mix(in srgb, var(--cat-accent, #818cf8) 65%, transparent);
      box-shadow: 0 10px 26px rgba(0, 0, 0, 0.42), 0 0 0 1px color-mix(in srgb, var(--cat-accent, #818cf8) 28%, transparent);
      background: linear-gradient(160deg, rgba(25, 33, 52, 0.96) 0%, rgba(13, 18, 30, 0.98) 100%);
    }
    .db-cat-card:hover::before {
      opacity: 1;
    }
    .db-cat-head {
      display: flex;
      align-items: center;
      gap: 0.65rem;
    }
    .db-cat-icon-frame {
      width: 38px;
      height: 38px;
      border-radius: 9px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
      background: rgba(7, 10, 18, 0.85);
      border: 1px solid color-mix(in srgb, var(--cat-accent, #818cf8) 45%, rgba(148, 163, 184, 0.25));
      overflow: hidden;
      font-size: 1.15rem;
    }
    .db-cat-icon-frame img {
      width: 32px;
      height: 32px;
      object-fit: contain;
      display: block;
    }
    .db-cat-count {
      margin-left: auto;
      font-family: var(--font-mono, monospace);
      font-size: 0.74rem;
      font-weight: 700;
      padding: 0.14rem 0.48rem;
      border-radius: 999px;
      background: rgba(15, 23, 42, 0.9);
      border: 1px solid rgba(148, 163, 184, 0.22);
      color: var(--cat-accent, #93c5fd);
      flex-shrink: 0;
    }
    .db-cat-desc {
      font-size: 0.75rem;
      line-height: 1.4;
      color: var(--text-secondary, #94a3b8);
      display: -webkit-box;
      -webkit-line-clamp: 2;
      -webkit-box-orient: vertical;
      overflow: hidden;
    }
    .db-cat-subchips {
      display: flex;
      flex-wrap: wrap;
      gap: 0.28rem;
      margin-top: auto;
      padding-top: 0.22rem;
    }
    .db-cat-subchip {
      border: 1px solid rgba(148, 163, 184, 0.2);
      background: rgba(7, 11, 20, 0.75);
      color: var(--text-secondary, #cbd5e1);
      border-radius: 6px;
      padding: 0.12rem 0.42rem;
      font-size: 0.68rem;
      font-weight: 600;
      cursor: pointer;
      transition: border-color 0.14s ease, color 0.14s ease, background 0.14s ease;
    }
    .db-cat-subchip:hover {
      border-color: var(--cat-accent, #818cf8);
      color: #ffffff;
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.2);
    }
    .db-cat-source {
      font-size: 0.65rem;
      color: var(--text-muted, #64748b);
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.4rem;
      margin-top: 0.1rem;
    }

    /* Category Browser Layout */
    .db-browser-topbar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      flex-wrap: wrap;
      gap: 0.6rem;
      padding: 0.55rem 0.8rem;
      border-radius: var(--radius, 10px);
      background: rgba(15, 20, 34, 0.9);
      border: 1px solid rgba(148, 163, 184, 0.18);
    }
    .db-browser-layout {
      display: grid;
      grid-template-columns: 248px minmax(0, 1fr);
      gap: var(--card-gap, 0.8rem);
      align-items: start;
    }
    .db-tree {
      position: sticky;
      top: 12px;
      max-height: calc(100vh - 110px);
      overflow-y: auto;
      padding: 0.55rem;
      border-radius: var(--radius, 10px);
      background: rgba(13, 18, 30, 0.92);
      border: 1px solid rgba(148, 163, 184, 0.18);
      display: flex;
      flex-direction: column;
      gap: 2px;
    }
    .db-tree-group {
      display: flex;
      flex-direction: column;
    }
    .db-tree-row {
      display: flex;
      align-items: center;
      gap: 0.4rem;
      width: 100%;
      padding: 0.36rem 0.46rem;
      border-radius: 7px;
      border: 1px solid transparent;
      background: transparent;
      color: var(--text-secondary, #cbd5e1);
      font-size: 0.78rem;
      font-weight: 600;
      text-align: left;
      cursor: pointer;
      transition: background 0.12s ease, color 0.12s ease, border-color 0.12s ease;
    }
    .db-tree-row:hover {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.1);
      color: var(--text-primary, #f8fafc);
    }
    .db-tree-row.active {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.18);
      border-color: rgba(var(--accent-rgb, 129, 140, 248), 0.45);
      color: #ffffff;
    }
    .db-tree-chevron {
      width: 16px;
      height: 16px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      font-size: 0.65rem;
      color: var(--text-muted, #64748b);
      flex-shrink: 0;
    }
    .db-tree-count {
      margin-left: auto;
      font-family: var(--font-mono, monospace);
      font-size: 0.68rem;
      color: var(--text-muted, #64748b);
      flex-shrink: 0;
    }
    .db-tree-children {
      display: flex;
      flex-direction: column;
      gap: 1px;
      margin: 2px 0 4px 14px;
      padding-left: 8px;
      border-left: 1px solid rgba(148, 163, 184, 0.16);
    }
    .db-tree-sub {
      display: flex;
      align-items: center;
      gap: 0.4rem;
      width: 100%;
      padding: 0.27rem 0.45rem;
      border-radius: 6px;
      border: none;
      background: transparent;
      color: var(--text-secondary, #94a3b8);
      font-size: 0.74rem;
      text-align: left;
      cursor: pointer;
      transition: background 0.12s ease, color 0.12s ease;
    }
    .db-tree-sub:hover {
      background: rgba(148, 163, 184, 0.1);
      color: var(--text-primary, #f8fafc);
    }
    .db-tree-sub.active {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.2);
      color: #ffffff;
      font-weight: 700;
    }

    /* Filter Toolbar */
    .db-main-col {
      display: flex;
      flex-direction: column;
      gap: 0.65rem;
      min-width: 0;
    }
    .db-toolbar {
      display: flex;
      flex-direction: column;
      gap: 0.55rem;
      padding: 0.68rem 0.8rem;
      border-radius: var(--radius, 10px);
      background: rgba(14, 19, 32, 0.92);
      border: 1px solid rgba(148, 163, 184, 0.18);
    }
    .db-toolbar-row {
      display: flex;
      align-items: center;
      flex-wrap: wrap;
      gap: 0.5rem;
    }
    .db-grade-pills {
      display: flex;
      align-items: center;
      flex-wrap: wrap;
      gap: 0.34rem;
    }
    .db-grade-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.32rem;
      padding: 0.24rem 0.58rem;
      border-radius: 999px;
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: rgba(9, 13, 24, 0.82);
      color: var(--text-secondary, #cbd5e1);
      font-size: 0.73rem;
      font-weight: 700;
      cursor: pointer;
      transition: border-color 0.14s ease, background 0.14s ease, transform 0.12s ease;
    }
    .db-grade-pill:hover {
      transform: translateY(-1px);
      border-color: var(--g-color, rgba(var(--accent-rgb, 129, 140, 248), 0.6));
    }
    .db-grade-pill.active {
      background: var(--g-bg, rgba(var(--accent-rgb, 129, 140, 248), 0.2));
      border-color: var(--g-color, var(--accent, #818cf8));
      color: var(--g-text, #ffffff);
      box-shadow: 0 0 12px var(--g-glow, rgba(var(--accent-rgb, 129, 140, 248), 0.22));
    }
    .db-grade-dot {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      background: var(--g-color, #94a3b8);
      flex-shrink: 0;
    }
    .db-view-toggle {
      display: inline-flex;
      border-radius: 8px;
      overflow: hidden;
      border: 1px solid rgba(148, 163, 184, 0.24);
      background: rgba(7, 10, 18, 0.85);
      margin-left: auto;
    }
    .db-view-btn {
      border: none;
      background: transparent;
      color: var(--text-secondary, #94a3b8);
      padding: 0.28rem 0.62rem;
      font-size: 0.74rem;
      font-weight: 700;
      cursor: pointer;
      transition: background 0.12s ease, color 0.12s ease;
    }
    .db-view-btn.active {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.26);
      color: #ffffff;
    }

    /* Item Icon Frame */
    .db-icon-box {
      position: relative;
      width: 40px;
      height: 40px;
      border-radius: 9px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
      background:
        radial-gradient(circle at 50% 35%, var(--g-bg, rgba(148, 163, 184, 0.14)), transparent 74%),
        linear-gradient(155deg, rgba(20, 27, 44, 0.96), rgba(8, 11, 20, 0.99));
      border: 1.5px solid var(--g-border, rgba(148, 163, 184, 0.35));
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.1), 0 0 12px var(--g-glow, transparent);
      overflow: hidden;
      padding: 2px;
    }
    .db-icon-box.lg {
      width: 48px;
      height: 48px;
      border-radius: 10px;
      padding: 2px;
    }
    .db-icon-box.xl {
      width: 62px;
      height: 62px;
      border-radius: 12px;
      border-width: 2px;
      padding: 3px;
    }
    .db-icon-box img {
      width: 100%;
      height: 100%;
      object-fit: contain;
      display: block;
      border-radius: 6px;
      image-rendering: -webkit-optimize-contrast;
      filter: drop-shadow(0 2px 5px rgba(0, 0, 0, 0.55));
    }
    .db-icon-fallback {
      font-size: 1.05rem;
      line-height: 1;
      opacity: 0.9;
    }
    .db-variant-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.2rem;
      padding: 0.1rem 0.42rem;
      border-radius: 999px;
      font-family: var(--font-mono, monospace);
      font-size: 0.65rem;
      font-weight: 800;
      color: #cbd5e1;
      background: rgba(148, 163, 184, 0.14);
      border: 1px solid rgba(148, 163, 184, 0.32);
      white-space: nowrap;
      flex-shrink: 0;
    }

    /* List Rows */
    .db-list {
      display: flex;
      flex-direction: column;
      gap: 4px;
    }
    .db-list-row {
      display: grid;
      grid-template-columns: 42px minmax(0, 1.8fr) minmax(0, 1fr) auto auto;
      align-items: center;
      gap: 0.65rem;
      padding: 0.44rem 0.68rem;
      border-radius: 9px;
      background: rgba(14, 19, 32, 0.86);
      border: 1px solid rgba(148, 163, 184, 0.14);
      color: var(--text-primary, #f8fafc);
      text-align: left;
      cursor: pointer;
      transition: background 0.13s ease, border-color 0.13s ease, transform 0.12s ease;
    }
    .db-list-row:hover {
      background: rgba(22, 30, 48, 0.96);
      border-color: var(--g-border, rgba(var(--accent-rgb, 129, 140, 248), 0.48));
      box-shadow: 0 4px 16px var(--g-glow, rgba(0, 0, 0, 0.25));
      transform: translateX(2px);
    }
    .db-item-name {
      font-weight: 700;
      font-size: 0.84rem;
      color: var(--g-text, #f8fafc);
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    .db-item-alt {
      font-size: 0.7rem;
      color: var(--text-muted, #64748b);
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    .db-grade-badge {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      padding: 0.14rem 0.48rem;
      border-radius: 999px;
      font-size: 0.68rem;
      font-weight: 800;
      letter-spacing: 0.02em;
      color: var(--g-text, #cbd5e1);
      background: var(--g-bg, rgba(148, 163, 184, 0.12));
      border: 1px solid var(--g-border, rgba(148, 163, 184, 0.35));
      white-space: nowrap;
    }

    /* Grid Cards */
    .db-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(225px, 1fr));
      gap: var(--card-gap, 0.65rem);
    }
    .db-grid-card {
      display: flex;
      flex-direction: column;
      gap: 0.48rem;
      padding: 0.68rem;
      border-radius: 10px;
      background: linear-gradient(160deg, rgba(17, 23, 38, 0.92), rgba(10, 14, 24, 0.96));
      border: 1px solid rgba(148, 163, 184, 0.16);
      color: var(--text-primary, #f8fafc);
      text-align: left;
      cursor: pointer;
      transition: transform 0.15s ease, border-color 0.15s ease, box-shadow 0.15s ease;
    }
    .db-grid-card:hover {
      transform: translateY(-2px);
      border-color: var(--g-border, rgba(var(--accent-rgb, 129, 140, 248), 0.55));
      box-shadow: 0 8px 22px rgba(0, 0, 0, 0.38), 0 0 16px var(--g-glow, transparent);
    }

    /* Pagination */
    .db-pagination {
      display: flex;
      align-items: center;
      justify-content: center;
      flex-wrap: wrap;
      gap: 0.3rem;
      padding: 0.45rem 0 0.2rem;
    }
    .db-page-btn {
      min-width: 32px;
      height: 30px;
      padding: 0 0.55rem;
      border-radius: 7px;
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: rgba(13, 18, 30, 0.88);
      color: var(--text-secondary, #cbd5e1);
      font-family: var(--font-mono, monospace);
      font-size: 0.76rem;
      font-weight: 700;
      cursor: pointer;
      transition: border-color 0.13s ease, background 0.13s ease, color 0.13s ease;
    }
    .db-page-btn:hover:not(:disabled) {
      border-color: rgba(var(--accent-rgb, 129, 140, 248), 0.65);
      color: #ffffff;
    }
    .db-page-btn.active {
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.28);
      border-color: var(--accent, #818cf8);
      color: #ffffff;
    }
    .db-page-btn:disabled {
      opacity: 0.4;
      cursor: not-allowed;
    }

    /* Detail Modal */
    .db-modal-backdrop {
      position: fixed;
      inset: 0;
      z-index: 160;
      background: rgba(4, 6, 13, 0.74);
      backdrop-filter: blur(5px);
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 1rem;
      animation: dbFadeIn 0.14s ease-out;
    }
    @keyframes dbFadeIn {
      from { opacity: 0; }
      to { opacity: 1; }
    }
    .db-modal {
      width: 100%;
      max-width: 620px;
      max-height: 86vh;
      overflow-y: auto;
      border-radius: 14px;
      background: linear-gradient(175deg, rgba(18, 24, 39, 0.98) 0%, rgba(10, 14, 24, 0.99) 100%);
      border: 1.5px solid var(--g-border, rgba(148, 163, 184, 0.38));
      box-shadow: 0 24px 64px rgba(0, 0, 0, 0.72), 0 0 30px var(--g-glow, transparent);
      color: var(--text-primary, #f8fafc);
    }
    .db-modal-header {
      display: flex;
      align-items: flex-start;
      gap: 0.85rem;
      padding: 1.05rem 1.15rem;
      border-bottom: 1px solid rgba(148, 163, 184, 0.16);
      background: linear-gradient(120deg, var(--g-bg, rgba(148, 163, 184, 0.1)), transparent 70%);
    }
    .db-modal-body {
      padding: 1rem 1.15rem 1.15rem;
      display: flex;
      flex-direction: column;
      gap: 0.9rem;
    }
    .db-meta-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(175px, 1fr));
      gap: 0.45rem;
    }
    .db-meta-cell {
      padding: 0.48rem 0.62rem;
      border-radius: 8px;
      background: rgba(8, 12, 22, 0.78);
      border: 1px solid rgba(148, 163, 184, 0.14);
    }
    .db-meta-label {
      font-size: 0.66rem;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: var(--text-muted, #64748b);
      margin-bottom: 0.15rem;
    }
    .db-meta-val {
      font-size: 0.8rem;
      font-weight: 700;
      color: var(--text-primary, #f1f5f9);
      word-break: break-word;
    }
    .db-related-list {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(230px, 1fr));
      gap: 0.4rem;
    }
    .db-related-chip {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      padding: 0.36rem 0.5rem;
      border-radius: 8px;
      background: rgba(9, 13, 24, 0.85);
      border: 1px solid rgba(148, 163, 184, 0.18);
      color: var(--text-primary, #f8fafc);
      text-align: left;
      cursor: pointer;
      transition: border-color 0.14s ease, background 0.14s ease;
    }
    .db-related-chip:hover {
      border-color: var(--g-border, var(--accent, #818cf8));
      background: rgba(22, 30, 48, 0.95);
    }

    @media (max-width: 960px) {
      .db-browser-layout {
        grid-template-columns: 1fr;
      }
      .db-tree {
        position: static;
        max-height: 240px;
      }
      .db-list-row {
        grid-template-columns: 38px minmax(0, 1fr) auto;
      }
      .db-list-hide-sm {
        display: none;
      }
    }
  `;
  document.head.appendChild(style);
}

function getVariantCount(item) {
  if (!item || typeof item !== 'object') return 1;
  const direct = Number(item.variantCount ?? item.variantsCount ?? item.duplicateCount ?? 0);
  if (Number.isFinite(direct) && direct > 1) return Math.round(direct);
  if (Array.isArray(item.variantIds) && item.variantIds.length > 1) return item.variantIds.length;
  const metaVariants = Number(item.meta?.Variants ?? item.meta?.Varianten ?? 0);
  if (Number.isFinite(metaVariants) && metaVariants > 1) return Math.round(metaVariants);
  return 1;
}

function renderVariantBadge(item, isEn, verbose = false) {
  const count = getVariantCount(item);
  if (count <= 1) return '';
  const title = isEn ? `${count} deduplicated variants` : `${count} zusammengefasste Varianten`;
  const text = verbose ? (isEn ? `${count} variants` : `${count} Varianten`) : `×${count}`;
  return `<span class="db-variant-pill" title="${escapeHtml(title)}">${escapeHtml(text)}</span>`;
}

function renderIconBox(item, sizeClass = '') {
  const gs = dbGradeStyle(item?.grade, false);
  const emoji = getCategoryEmoji(item?.subCategory === 'currency' ? 'currency' : item?.category);
  const url = String(item?.iconUrl || item?.classIconUrl || '').trim();
  const styleVars = `--g-border:${gs.border};--g-glow:${gs.glow};--g-bg:${gs.bg};`;
  if (!url) {
    return `<div class="db-icon-box ${sizeClass}" style="${styleVars}"><span class="db-icon-fallback">${emoji}</span></div>`;
  }
  return `
    <div class="db-icon-box ${sizeClass}" style="${styleVars}" data-has-cdn-icon="true">
      <img src="${escapeHtml(url)}" alt="${escapeHtml(item?.name || '')}" loading="lazy" decoding="async" referrerpolicy="no-referrer"
        onerror="const p=this.parentElement;this.remove();if(p&&!p.querySelector('.db-icon-fallback')){const s=document.createElement('span');s.className='db-icon-fallback';s.textContent=p.dataset.fallbackEmoji||'📚';p.appendChild(s);}" />
    </div>
  `.replace('data-has-cdn-icon="true"', `data-has-cdn-icon="true" data-fallback-emoji="${escapeHtml(emoji)}"`);
}

function buildPaginationPages(current, total) {
  if (total <= 7) {
    return Array.from({ length: total }, (_, i) => i + 1);
  }
  const pages = [1];
  const start = Math.max(2, current - 1);
  const end = Math.min(total - 1, current + 1);
  if (start > 2) pages.push('...');
  for (let p = start; p <= end; p++) pages.push(p);
  if (end < total - 1) pages.push('...');
  pages.push(total);
  return pages;
}

async function ensureCategoriesLoaded(ctx, force = false) {
  const langShort = isEnglish(ctx) ? 'en' : 'de';
  const langCode = getPlayNcLang();
  const cacheKey = `cats:${langShort}`;

  if (!force && ui.categoriesData && ui.lang === langShort) {
    return ui.categoriesData;
  }

  // Check state pre-warmed categories or local cache
  if (!force && ui.cache.has(cacheKey)) {
    ui.categoriesData = ui.cache.get(cacheKey);
    ui.lang = langShort;
    return ui.categoriesData;
  }

  if (!force && ctx?.state?.databaseCategories?.categories?.length &&
      String(ctx.state.databaseCategories.language || '').toLowerCase() === langShort) {
    ui.categoriesData = ctx.state.databaseCategories;
    ui.lang = langShort;
    cacheSet(cacheKey, ui.categoriesData);
    return ui.categoriesData;
  }

  ui.categoriesLoading = true;
  ui.categoriesError = '';
  try {
    const data = await fetchCategoriesApi(ctx, langCode);
    if (data && Array.isArray(data.categories)) {
      ui.categoriesData = data;
      ui.lang = langShort;
      cacheSet(cacheKey, data);
      if (ctx?.state) ctx.state.databaseCategories = data;
    }
  } catch (err) {
    ui.categoriesError = err?.message || tr(ctx, 'Datenbank-Kategorien konnten nicht geladen werden.', 'Failed to load database categories.');
  } finally {
    ui.categoriesLoading = false;
  }
  return ui.categoriesData;
}

async function loadBrowseResults(container, ctx) {
  const langShort = isEnglish(ctx) ? 'en' : 'de';
  const langCode = getPlayNcLang();
  const key = `${langShort}|${ui.category}|${ui.subCategory}|${ui.query.trim().toLowerCase()}|${ui.grade}|${ui.page}|${PAGE_SIZE}`;

  if (ui.cache.has(key)) {
    ui.browseData = ui.cache.get(key);
    ui.browseLoading = false;
    ui.browseError = '';
    paint(container, ctx);
    return;
  }

  const seq = ++ui.browseSeq;
  ui.browseLoading = true;
  ui.browseError = '';
  paint(container, ctx);

  try {
    const data = await fetchBrowseApi(ctx, {
      category: ui.category,
      subCategory: ui.subCategory,
      q: ui.query.trim(),
      grade: ui.grade,
      lang: langCode,
      page: ui.page,
      pageSize: PAGE_SIZE
    });
    if (seq !== ui.browseSeq) return;
    ui.browseData = data;
    cacheSet(key, data);
  } catch (err) {
    if (seq !== ui.browseSeq) return;
    ui.browseError = err?.message || tr(ctx, 'Fehler beim Laden der Einträge.', 'Failed to load database entries.');
  } finally {
    if (seq === ui.browseSeq) {
      ui.browseLoading = false;
      paint(container, ctx);
    }
  }
}

async function loadHubInstantSearch(container, ctx) {
  const q = ui.hubQuery.trim();
  if (q.length < 2) {
    ui.hubResults = null;
    ui.hubSearching = false;
    paintHubInstantOnly(container, ctx);
    return;
  }

  const langShort = isEnglish(ctx) ? 'en' : 'de';
  const langCode = getPlayNcLang();
  const key = `hub|${langShort}|${q.toLowerCase()}`;
  if (ui.cache.has(key)) {
    ui.hubResults = ui.cache.get(key);
    ui.hubSearching = false;
    paintHubInstantOnly(container, ctx);
    return;
  }

  const seq = ++ui.hubSeq;
  ui.hubSearching = true;
  paintHubInstantOnly(container, ctx);

  try {
    const data = await fetchBrowseApi(ctx, {
      category: 'all',
      subCategory: 'all',
      q,
      grade: 'all',
      lang: langCode,
      page: 1,
      pageSize: 12
    });
    if (seq !== ui.hubSeq) return;
    ui.hubResults = data;
    cacheSet(key, data);
  } catch {
    if (seq !== ui.hubSeq) return;
    ui.hubResults = { items: [], totalCount: 0 };
  } finally {
    if (seq === ui.hubSeq) {
      ui.hubSearching = false;
      paintHubInstantOnly(container, ctx);
    }
  }
}

function openCategory(categoryId, subCategoryId, container, ctx, initialQuery = '') {
  ui.mode = 'browse';
  ui.category = categoryId || 'all';
  ui.subCategory = subCategoryId || 'all';
  ui.query = initialQuery || '';
  ui.grade = 'all';
  ui.page = 1;
  if (categoryId && categoryId !== 'all') {
    ui.expandedCats.add(categoryId);
  }
  loadBrowseResults(container, ctx);
}

function renderHubInstantHtml(ctx) {
  const q = ui.hubQuery.trim();
  if (q.length < 2) return '';
  const isEn = isEnglish(ctx);

  if (ui.hubSearching && !ui.hubResults) {
    return `
      <div class="db-instant-panel">
        <div class="db-instant-head">
          <span>${tr(ctx, 'Durchsuche Aion 2 Katalog…', 'Searching Aion 2 catalog…')}</span>
        </div>
      </div>
    `;
  }

  const items = ui.hubResults?.items || [];
  const total = Number(ui.hubResults?.totalCount || 0);

  return `
    <div class="db-instant-panel">
      <div class="db-instant-head">
        <span>
          ${total > 0
            ? tr(ctx, `${fmtInt(ctx, total)} verifizierte Treffer für „${q}“`, `${fmtInt(ctx, total)} verified matches for "${q}"`)
            : tr(ctx, `Keine Treffer für „${q}“`, `No matches for "${q}"`)}
        </span>
        ${total > 0 ? `
          <button type="button" class="btn btn-xs btn-primary" data-db-view-all-search>
            ${tr(ctx, 'Alle anzeigen →', 'View all →')}
          </button>
        ` : ''}
      </div>
      ${items.map((item, idx) => {
        const gs = dbGradeStyle(item.grade, isEn);
        const catLabel = getCategoryLabel(item.category, isEn);
        const altName = isEn ? (item.nameDe !== item.nameEn ? item.nameDe : '') : (item.nameEn !== item.nameDe ? item.nameEn : '');
        return `
          <button type="button" class="db-instant-row" data-db-instant-idx="${idx}" style="--g-text:${gs.text};--g-border:${gs.border};--g-bg:${gs.bg};--g-glow:${gs.glow};">
            ${renderIconBox(item)}
            <div style="min-width:0;flex:1;">
              <div class="flex gap-sm" style="align-items:center;">
                <div class="db-item-name">${escapeHtml(item.name)}</div>
                ${renderVariantBadge(item, isEn, false)}
              </div>
              <div class="db-item-alt">
                ${escapeHtml(catLabel)}${item.subCategoryLabel ? ` · ${escapeHtml(item.subCategoryLabel)}` : ''}${altName ? ` · ${escapeHtml(altName)}` : ''}
              </div>
            </div>
            <span class="db-grade-badge">${escapeHtml(gs.label)}</span>
          </button>
        `;
      }).join('')}
    </div>
  `;
}

function paintHubInstantOnly(container, ctx) {
  const slot = container.querySelector('[data-db-instant-slot]');
  if (!slot) return;
  slot.innerHTML = renderHubInstantHtml(ctx);
  wireHubInstantEvents(container, ctx);
}

function renderLandingHubHtml(ctx) {
  const isEn = isEnglish(ctx);
  const data = ui.categoriesData;
  const cats = Array.isArray(data?.categories) ? data.categories : [];
  const totalRecords = Number(data?.totalRecords || 0);

  const quickQueries = [
    'Ludra',
    'Dragon Lord',
    'Kromede',
    'Arcana',
    'Theostone',
    'Nahma',
    'Daevanion',
    'Wings'
  ];

  return `
    <div class="db-hero">
      <div class="db-hero-kicker">
        <span>📚</span>
        <span>${tr(ctx, 'Aion 2 Wiki & Datenbank', 'Aion 2 Wiki & Database')}</span>
        ${totalRecords > 0 ? `<span>· ${fmtInt(ctx, totalRecords)} ${tr(ctx, 'verifizierte Einträge', 'verified entries')}</span>` : ''}
      </div>
      <h1 class="db-hero-title">${tr(ctx, 'Aion 2 Datenbank durchsuchen', 'Search the Aion 2 Database')}</h1>
      <p class="db-hero-sub">
        ${tr(
          ctx,
          'Durchsuche echte PlayNC Client-Items, Item-Sets, Skills, NPCs, Bosse, Titel, Skins, Flügel, Pets, Arkana, Dungeons & Daevanion-Tafeln — 100 % verifizierte Aion 2 Daten auf Deutsch & Englisch.',
          'Search real PlayNC client items, item sets, skills, NPCs, bosses, titles, skins, wings, pets, arcana, dungeons & Daevanion boards — 100% verified Aion 2 data in English & German.'
        )}
      </p>

      <div class="db-hero-search-wrap">
        <div class="db-search-box">
          <span style="font-size:1rem;opacity:0.75;">🔍</span>
          <input type="text" class="db-search-input" data-db-hub-search
            value="${escapeHtml(ui.hubQuery)}"
            placeholder="${tr(ctx, 'Nach Item, Skill, Boss, Titel, Skin oder ID suchen (DE & EN)…', 'Search any item, skill, boss, title, skin, or ID (EN & DE)…')}"
            autocomplete="off" />
          ${ui.hubQuery ? `<button type="button" class="db-search-clear" data-db-hub-clear title="${tr(ctx, 'Leeren', 'Clear')}">✕</button>` : ''}
          <button type="button" class="btn btn-xs btn-primary" data-db-hub-submit>
            ${tr(ctx, 'Suchen', 'Search')}
          </button>
        </div>
        <div data-db-instant-slot>${renderHubInstantHtml(ctx)}</div>
      </div>

      <div class="db-quick-chips">
        ${quickQueries.map((q) => `<button type="button" class="db-quick-chip" data-db-quick="${escapeHtml(q)}">${escapeHtml(q)}</button>`).join('')}
      </div>
    </div>

    ${ui.categoriesError ? `
      <div class="card" style="border-color:rgba(239,68,68,0.45);color:#fca5a5;">
        ⚠ ${escapeHtml(ui.categoriesError)}
      </div>
    ` : ''}

    ${ui.categoriesLoading && cats.length === 0 ? `
      <div class="db-hub-grid">
        ${Array.from({ length: 12 }).map(() => `<div class="card skeleton-shimmer" style="height:126px;"></div>`).join('')}
      </div>
    ` : `
      <div class="db-hub-grid">
        ${cats.map((cat) => {
          const subs = (cat.subCategories || []).filter((s) => s.id !== 'all' && Number(s.count) > 0).slice(0, 6);
          const accent = cat.accent || '#818cf8';
          return `
            <div class="db-cat-card" role="button" tabindex="0" data-db-open-cat="${escapeHtml(cat.id)}" style="--cat-accent:${escapeHtml(accent)};">
              <div class="db-cat-head">
                <div class="db-cat-icon-frame">
                  ${cat.iconUrl
                    ? `<img src="${escapeHtml(cat.iconUrl)}" alt="" loading="lazy" referrerpolicy="no-referrer"
                        onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" />
                       <span style="display:none;">${escapeHtml(cat.icon || getCategoryEmoji(cat.id))}</span>`
                    : `<span>${escapeHtml(cat.icon || getCategoryEmoji(cat.id))}</span>`}
                </div>
                <div style="min-width:0;flex:1;">
                  <div style="font-weight:800;font-size:0.9rem;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">
                    ${escapeHtml(isEn ? (cat.labelEn || cat.label) : (cat.labelDe || cat.label))}
                  </div>
                </div>
                <span class="db-cat-count">${fmtInt(ctx, cat.count)}</span>
              </div>
              <div class="db-cat-desc">${escapeHtml(cat.description || '')}</div>
              ${subs.length > 0 ? `
                <div class="db-cat-subchips">
                  ${subs.map((sub) => `
                    <button type="button" class="db-cat-subchip" data-db-open-sub="${escapeHtml(cat.id)}::${escapeHtml(sub.id)}">
                      ${escapeHtml(isEn ? (sub.labelEn || sub.label) : (sub.labelDe || sub.label))}
                    </button>
                  `).join('')}
                </div>
              ` : ''}
              <div class="db-cat-source">
                <span>✓ ${escapeHtml(cat.source || 'Aion 2 Client Catalog')}</span>
                <span style="color:var(--cat-accent);font-weight:700;">→</span>
              </div>
            </div>
          `;
        }).join('')}
      </div>
    `}
  `;
}

function renderBrowserHtml(ctx) {
  const isEn = isEnglish(ctx);
  const cats = ui.categoriesData?.categories || [];
  const activeCatObj = cats.find((c) => c.id === ui.category);
  const activeSubObj = activeCatObj?.subCategories?.find((s) => s.id === ui.subCategory);
  const browse = ui.browseData;
  const items = Array.isArray(browse?.items) ? browse.items : [];
  const totalCount = Number(browse?.totalCount || 0);
  const totalPages = Math.max(1, Number(browse?.totalPages || 1));
  const curPage = Math.min(totalPages, Math.max(1, Number(browse?.page || ui.page)));
  const gc = browse?.gradeCounts || {};

  const startIdx = totalCount === 0 ? 0 : (curPage - 1) * PAGE_SIZE + 1;
  const endIdx = Math.min(totalCount, curPage * PAGE_SIZE);

  const grades = [
    { id: 'all', label: tr(ctx, 'Alle', 'All'), count: gc.all ?? totalCount, color: '#818cf8', text: '#e0e7ff', bg: 'rgba(129,140,248,0.2)', glow: 'rgba(129,140,248,0.25)' },
    { id: 'heroic', ...dbGradeStyle('heroic', isEn), count: gc.heroic ?? 0 },
    { id: 'unique', ...dbGradeStyle('unique', isEn), count: gc.unique ?? 0 },
    { id: 'special', ...dbGradeStyle('special', isEn), count: gc.special ?? 0 },
    { id: 'rare', ...dbGradeStyle('rare', isEn), count: gc.rare ?? 0 },
    { id: 'common', ...dbGradeStyle('common', isEn), count: gc.common ?? 0 }
  ];

  const pageNums = buildPaginationPages(curPage, totalPages);

  return `
    <div class="db-browser-topbar">
      <div class="flex gap-sm" style="align-items:center;flex-wrap:wrap;">
        <button type="button" class="btn btn-xs" data-db-back-hub>
          ← ${tr(ctx, 'Datenbank-Übersicht', 'Database Hub')}
        </button>
        <span class="muted">/</span>
        <strong style="font-size:0.9rem;">
          ${escapeHtml(getCategoryEmoji(ui.category))} ${escapeHtml(getCategoryLabel(ui.category, isEn))}
        </strong>
        ${activeSubObj && ui.subCategory !== 'all' ? `
          <span class="muted">/</span>
          <span class="badge" style="background:rgba(var(--accent-rgb,129,140,248),0.16);border-color:rgba(var(--accent-rgb,129,140,248),0.4);">
            ${escapeHtml(isEn ? (activeSubObj.labelEn || activeSubObj.label) : (activeSubObj.labelDe || activeSubObj.label))}
          </span>
        ` : ''}
      </div>
      <div class="flex gap-sm" style="align-items:center;font-size:0.74rem;color:var(--text-secondary);">
        <span>✓ ${escapeHtml(activeCatObj?.source || 'Aion 2 Client Catalog')}</span>
        <span class="mono" style="color:var(--text-primary);font-weight:700;">
          ${fmtInt(ctx, totalCount)} ${tr(ctx, 'Einträge', 'entries')}
        </span>
      </div>
    </div>

    <div class="db-browser-layout">
      <!-- Left Collapsible Nested Category Tree -->
      <aside class="db-tree" aria-label="${tr(ctx, 'Kategorien', 'Categories')}">
        <button type="button" class="db-tree-row ${ui.category === 'all' ? 'active' : ''}" data-db-tree-cat="all">
          <span class="db-tree-chevron">❖</span>
          <span>${tr(ctx, 'Alle Kategorien', 'All Categories')}</span>
          <span class="db-tree-count">${fmtInt(ctx, ui.categoriesData?.totalRecords || 0)}</span>
        </button>

        ${cats.map((cat) => {
          const subs = Array.isArray(cat.subCategories) ? cat.subCategories : [];
          const hasSubs = subs.length > 0;
          const isExpanded = hasSubs && ui.expandedCats.has(cat.id);
          const isCatActive = ui.category === cat.id && (ui.subCategory === 'all' || !hasSubs);
          return `
            <div class="db-tree-group">
              <button type="button" class="db-tree-row ${isCatActive ? 'active' : ''}" data-db-tree-cat="${escapeHtml(cat.id)}">
                <span class="db-tree-chevron" ${hasSubs ? `data-db-tree-toggle="${escapeHtml(cat.id)}"` : ''}>
                  ${hasSubs ? (isExpanded ? '▾' : '▸') : '·'}
                </span>
                <span style="font-size:0.85rem;">${escapeHtml(cat.icon || getCategoryEmoji(cat.id))}</span>
                <span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">
                  ${escapeHtml(isEn ? (cat.labelEn || cat.label) : (cat.labelDe || cat.label))}
                </span>
                <span class="db-tree-count">${fmtInt(ctx, cat.count)}</span>
              </button>
              ${isExpanded ? `
                <div class="db-tree-children">
                  ${subs.map((sub) => {
                    const subActive = ui.category === cat.id && ui.subCategory === sub.id;
                    return `
                      <button type="button" class="db-tree-sub ${subActive ? 'active' : ''}" data-db-tree-sub="${escapeHtml(cat.id)}::${escapeHtml(sub.id)}">
                        <span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">
                          ${escapeHtml(isEn ? (sub.labelEn || sub.label) : (sub.labelDe || sub.label))}
                        </span>
                        <span class="db-tree-count">${fmtInt(ctx, sub.count)}</span>
                      </button>
                    `;
                  }).join('')}
                </div>
              ` : ''}
            </div>
          `;
        }).join('')}
      </aside>

      <!-- Right Filter Bar + Results + Pagination -->
      <section class="db-main-col">
        <div class="db-toolbar">
          <div class="db-toolbar-row">
            <div class="db-search-box" style="flex:1;min-width:220px;padding:0.38rem 0.65rem;">
              <span style="opacity:0.7;">🔍</span>
              <input type="text" class="db-search-input" style="font-size:0.84rem;" data-db-browse-search
                value="${escapeHtml(ui.query)}"
                placeholder="${tr(ctx, 'Nach Name (DE/EN) oder ID filtern…', 'Filter by name (EN/DE) or ID…')}"
                autocomplete="off" />
              ${ui.query ? `<button type="button" class="db-search-clear" data-db-browse-clear title="${tr(ctx, 'Leeren', 'Clear')}">✕</button>` : ''}
            </div>

            <div class="db-view-toggle" role="group" aria-label="${tr(ctx, 'Ansicht', 'View Mode')}">
              <button type="button" class="db-view-btn ${ui.viewMode === 'list' ? 'active' : ''}" data-db-view="list">
                ☰ ${tr(ctx, 'Liste', 'List')}
              </button>
              <button type="button" class="db-view-btn ${ui.viewMode === 'grid' ? 'active' : ''}" data-db-view="grid">
                ⊞ ${tr(ctx, 'Raster', 'Grid')}
              </button>
            </div>
          </div>

          <div class="db-toolbar-row" style="justify-content:space-between;">
            <div class="db-grade-pills">
              ${grades.map((g) => `
                <button type="button" class="db-grade-pill ${ui.grade === g.id ? 'active' : ''}" data-db-grade="${escapeHtml(g.id)}"
                  style="--g-color:${g.color};--g-text:${g.text};--g-bg:${g.bg};--g-glow:${g.glow};">
                  ${g.id !== 'all' ? `<span class="db-grade-dot"></span>` : ''}
                  <span>${escapeHtml(g.label)}</span>
                  <span class="mono" style="opacity:0.75;font-size:0.68rem;">${fmtInt(ctx, g.count)}</span>
                </button>
              `).join('')}
            </div>

            <div class="muted mono" style="font-size:0.73rem;margin-left:auto;">
              ${totalCount > 0
                ? tr(ctx, `Zeige ${fmtInt(ctx, startIdx)}–${fmtInt(ctx, endIdx)} von ${fmtInt(ctx, totalCount)}`, `Showing ${fmtInt(ctx, startIdx)}–${fmtInt(ctx, endIdx)} of ${fmtInt(ctx, totalCount)}`)
                : tr(ctx, '0 Einträge', '0 entries')}
            </div>
          </div>
        </div>

        ${ui.browseError ? `
          <div class="card" style="border-color:rgba(239,68,68,0.45);color:#fca5a5;">
            ⚠ ${escapeHtml(ui.browseError)}
          </div>
        ` : ''}

        ${ui.browseLoading && items.length === 0 ? `
          <div class="db-list">
            ${Array.from({ length: 10 }).map(() => `<div class="card skeleton-shimmer" style="height:50px;"></div>`).join('')}
          </div>
        ` : items.length === 0 ? `
          <div class="card" style="text-align:center;padding:2.2rem 1rem;">
            <div style="font-size:1.8rem;margin-bottom:0.4rem;">🔎</div>
            <div style="font-weight:700;margin-bottom:0.3rem;">${tr(ctx, 'Keine passenden Einträge gefunden', 'No matching entries found')}</div>
            <div class="muted" style="font-size:0.8rem;">
              ${tr(ctx, 'Passe Suchbegriff, Qualität oder Kategorie an.', 'Try adjusting your search query, grade filter, or category.')}
            </div>
          </div>
        ` : ui.viewMode === 'list' ? `
          <div class="db-list" style="${ui.browseLoading ? 'opacity:0.6;pointer-events:none;' : ''}">
            ${items.map((item, idx) => {
              const gs = dbGradeStyle(item.grade, isEn);
              const altName = isEn ? (item.nameDe && item.nameDe !== item.nameEn ? item.nameDe : '') : (item.nameEn && item.nameEn !== item.nameDe ? item.nameEn : '');
              return `
                <button type="button" class="db-list-row" data-db-item-idx="${idx}"
                  style="--g-text:${gs.text};--g-border:${gs.border};--g-bg:${gs.bg};--g-glow:${gs.glow};">
                  ${renderIconBox(item)}
                  <div style="min-width:0;">
                    <div class="flex gap-sm" style="align-items:center;">
                      <div class="db-item-name">${escapeHtml(item.name)}</div>
                      ${renderVariantBadge(item, isEn, false)}
                    </div>
                    <div class="db-item-alt">
                      ${escapeHtml(altName || item.sourceLocation || item.summary || '')}
                    </div>
                  </div>
                  <div class="db-list-hide-sm" style="min-width:0;font-size:0.75rem;color:var(--text-secondary);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">
                    ${escapeHtml(item.subCategoryLabel || getCategoryLabel(item.category, isEn))}
                  </div>
                  <span class="db-grade-badge">${escapeHtml(gs.label)}</span>
                  <span class="mono muted db-list-hide-sm" style="font-size:0.7rem;">#${escapeHtml(item.id)}</span>
                </button>
              `;
            }).join('')}
          </div>
        ` : `
          <div class="db-grid" style="${ui.browseLoading ? 'opacity:0.6;pointer-events:none;' : ''}">
            ${items.map((item, idx) => {
              const gs = dbGradeStyle(item.grade, isEn);
              return `
                <button type="button" class="db-grid-card" data-db-item-idx="${idx}"
                  style="--g-text:${gs.text};--g-border:${gs.border};--g-bg:${gs.bg};--g-glow:${gs.glow};">
                  <div class="flex gap-sm" style="align-items:center;">
                    ${renderIconBox(item, 'lg')}
                    <div style="min-width:0;flex:1;">
                      <div class="db-item-name" style="white-space:normal;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;">
                        ${escapeHtml(item.name)}
                      </div>
                      <div class="db-item-alt">${escapeHtml(item.subCategoryLabel || '')}</div>
                    </div>
                  </div>
                  <div class="flex" style="align-items:center;justify-content:space-between;gap:0.4rem;margin-top:auto;padding-top:0.2rem;">
                    <div class="flex gap-sm" style="align-items:center;">
                      <span class="db-grade-badge">${escapeHtml(gs.label)}</span>
                      ${renderVariantBadge(item, isEn, false)}
                    </div>
                    <span class="mono muted" style="font-size:0.68rem;">#${escapeHtml(item.id)}</span>
                  </div>
                </button>
              `;
            }).join('')}
          </div>
        `}

        ${totalPages > 1 ? `
          <div class="db-pagination" role="navigation" aria-label="Pagination">
            <button type="button" class="db-page-btn" data-db-page="${curPage - 1}" ${curPage <= 1 ? 'disabled' : ''}>‹</button>
            ${pageNums.map((p) => p === '...'
              ? `<span class="muted" style="padding:0 0.25rem;">…</span>`
              : `<button type="button" class="db-page-btn ${p === curPage ? 'active' : ''}" data-db-page="${p}">${p}</button>`
            ).join('')}
            <button type="button" class="db-page-btn" data-db-page="${curPage + 1}" ${curPage >= totalPages ? 'disabled' : ''}>›</button>
          </div>
        ` : ''}
      </section>
    </div>
  `;
}

function renderDetailModalHtml(ctx) {
  const item = ui.selectedItem;
  if (!item) return '';
  const isEn = isEnglish(ctx);
  const gs = dbGradeStyle(item.grade, isEn);
  const metaEntries = item.meta && typeof item.meta === 'object' ? Object.entries(item.meta) : [];
  const related = Array.isArray(item.relatedItems) ? item.relatedItems : [];

  return `
    <div class="db-modal-backdrop" data-db-modal-close>
      <div class="db-modal" role="dialog" aria-modal="true"
        style="--g-text:${gs.text};--g-border:${gs.border};--g-bg:${gs.bg};--g-glow:${gs.glow};">
        <div class="db-modal-header">
          ${renderIconBox(item, 'xl')}
          <div style="min-width:0;flex:1;">
            <div class="flex gap-sm" style="align-items:center;flex-wrap:wrap;margin-bottom:0.25rem;">
              <span class="db-grade-badge">${escapeHtml(gs.label)}</span>
              <span class="badge" style="font-size:0.68rem;">${escapeHtml(getCategoryLabel(item.category, isEn))}</span>
              ${renderVariantBadge(item, isEn, true)}
              ${item.tradable === true ? `<span class="badge" style="font-size:0.68rem;color:#4ade80;border-color:rgba(74,222,128,0.4);">${tr(ctx, 'Handelbar', 'Tradable')}</span>` : ''}
              ${item.tradable === false ? `<span class="badge" style="font-size:0.68rem;color:#fbbf24;border-color:rgba(251,191,36,0.35);">${tr(ctx, 'Gebunden', 'Bound')}</span>` : ''}
            </div>
            <h2 style="margin:0;font-size:1.12rem;font-weight:800;color:${gs.text};line-height:1.25;">
              ${escapeHtml(item.name)}
            </h2>
            <div style="margin-top:0.28rem;font-size:0.75rem;color:var(--text-secondary);display:flex;flex-wrap:wrap;gap:0.65rem;">
              ${item.nameEn ? `<span><strong>EN:</strong> ${escapeHtml(item.nameEn)}</span>` : ''}
              ${item.nameDe ? `<span><strong>DE:</strong> ${escapeHtml(item.nameDe)}</span>` : ''}
            </div>
          </div>
          <button type="button" class="btn btn-xs" data-db-modal-close-btn title="${tr(ctx, 'Schließen', 'Close')}">✕</button>
        </div>

        <div class="db-modal-body">
          ${item.description ? `
            <div style="font-size:0.82rem;line-height:1.5;color:var(--text-secondary);padding:0.6rem 0.72rem;border-radius:9px;background:rgba(7,10,19,0.75);border:1px solid rgba(148,163,184,0.14);">
              ${escapeHtml(item.description)}
            </div>
          ` : ''}

          ${metaEntries.length > 0 ? `
            <div>
              <div style="font-size:0.72rem;font-weight:800;text-transform:uppercase;letter-spacing:0.05em;color:var(--text-muted);margin-bottom:0.42rem;">
                ${tr(ctx, 'Verifizierte Eigenschaften', 'Verified Properties')}
              </div>
              <div class="db-meta-grid">
                ${metaEntries.map(([k, v]) => `
                  <div class="db-meta-cell">
                    <div class="db-meta-label">${escapeHtml(k)}</div>
                    <div class="db-meta-val">${escapeHtml(v)}</div>
                  </div>
                `).join('')}
              </div>
            </div>
          ` : ''}

          ${related.length > 0 ? `
            <div>
              <div style="font-size:0.72rem;font-weight:800;text-transform:uppercase;letter-spacing:0.05em;color:var(--text-muted);margin-bottom:0.42rem;">
                ${tr(ctx, `Verknüpfte Einträge (${related.length})`, `Linked Entries (${related.length})`)}
              </div>
              <div class="db-related-list">
                ${related.map((rel) => {
                  const rgs = dbGradeStyle(rel.grade, isEn);
                  return `
                    <button type="button" class="db-related-chip" data-db-related-search="${escapeHtml(rel.nameEn || rel.name)}"
                      style="--g-text:${rgs.text};--g-border:${rgs.border};--g-bg:${rgs.bg};--g-glow:${rgs.glow};">
                      ${renderIconBox({ iconUrl: rel.iconUrl, grade: rel.grade, category: item.category })}
                      <div style="min-width:0;flex:1;">
                        <div class="db-item-name" style="font-size:0.76rem;">${escapeHtml(rel.name)}</div>
                        <div class="db-item-alt">${escapeHtml(rel.subLabel || `#${rel.id}`)}</div>
                      </div>
                    </button>
                  `;
                }).join('')}
              </div>
            </div>
          ` : ''}

          <div style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:0.5rem;padding-top:0.5rem;border-top:1px solid rgba(148,163,184,0.14);">
            <span class="muted" style="font-size:0.72rem;">
              ✓ ${tr(ctx, 'Quelle', 'Source')}: <strong style="color:var(--text-secondary);">${escapeHtml(item.source || 'Aion 2 Client Catalog')}</strong>
            </span>
            <div class="flex gap-sm">
              <button type="button" class="btn btn-xs" data-db-copy-id="${escapeHtml(item.id)}">
                📋 ${tr(ctx, 'ID kopieren', 'Copy ID')}
              </button>
              <button type="button" class="btn btn-xs btn-primary" data-db-wiki-lookup="${escapeHtml(item.nameEn || item.name)}" ${ui.wikiLookupLoading ? 'disabled' : ''}>
                🌐 ${ui.wikiLookupLoading ? tr(ctx, 'Suche Wiki…', 'Searching Wiki…') : tr(ctx, 'Live Wiki suchen', 'Search Live Wiki')}
              </button>
            </div>
          </div>

          ${ui.wikiLookup ? `
            <div style="padding:0.65rem 0.75rem;border-radius:9px;background:rgba(8,12,24,0.86);border:1px solid rgba(56,189,248,0.32);">
              <div style="font-size:0.72rem;font-weight:800;color:#7dd3fc;margin-bottom:0.4rem;">
                🌐 aion2.fandom.com (${ui.wikiLookup.results?.length || 0})
              </div>
              ${(ui.wikiLookup.results || []).length === 0
                ? `<div class="muted" style="font-size:0.76rem;">${tr(ctx, 'Kein passender Live-Wiki-Artikel gefunden.', 'No matching live Wiki article found.')}</div>`
                : ui.wikiLookup.results.map((w) => `
                  <div style="padding:0.35rem 0;border-bottom:1px solid rgba(148,163,184,0.1);">
                    <a href="${escapeHtml(w.url)}" target="_blank" rel="noopener noreferrer" style="color:#93c5fd;font-weight:700;font-size:0.8rem;text-decoration:none;">
                      ${escapeHtml(w.title)} ↗
                    </a>
                    ${w.snippet ? `<div class="muted" style="font-size:0.72rem;margin-top:0.12rem;">${escapeHtml(w.snippet)}</div>` : ''}
                  </div>
                `).join('')}
            </div>
          ` : ''}
        </div>
      </div>
    </div>
  `;
}

function wireHubInstantEvents(container, ctx) {
  container.querySelector('[data-db-view-all-search]')?.addEventListener('click', () => {
    const q = ui.hubQuery.trim();
    openCategory('all', 'all', container, ctx, q);
  });

  container.querySelectorAll('[data-db-instant-idx]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const idx = Number(btn.dataset.dbInstantIdx);
      const item = ui.hubResults?.items?.[idx];
      if (!item) return;
      ui.selectedItem = item;
      ui.wikiLookup = null;
      ui.wikiLookupLoading = false;
      paint(container, ctx);
    });
  });
}

function wireEvents(container, ctx) {
  // Hub events
  const hubInput = container.querySelector('[data-db-hub-search]');
  if (hubInput) {
    hubInput.addEventListener('input', (e) => {
      ui.hubQuery = e.target.value || '';
      clearTimeout(ui.hubDebounceTimer);
      ui.hubDebounceTimer = setTimeout(() => {
        loadHubInstantSearch(container, ctx);
      }, 150);
    });
    hubInput.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' && ui.hubQuery.trim()) {
        openCategory('all', 'all', container, ctx, ui.hubQuery.trim());
      } else if (e.key === 'Escape' && ui.hubQuery) {
        ui.hubQuery = '';
        ui.hubResults = null;
        paint(container, ctx);
      }
    });
  }

  container.querySelector('[data-db-hub-clear]')?.addEventListener('click', () => {
    ui.hubQuery = '';
    ui.hubResults = null;
    paint(container, ctx);
    container.querySelector('[data-db-hub-search]')?.focus();
  });

  container.querySelector('[data-db-hub-submit]')?.addEventListener('click', () => {
    const q = ui.hubQuery.trim();
    if (q) {
      openCategory('all', 'all', container, ctx, q);
    } else {
      openCategory('items', 'all', container, ctx, '');
    }
  });

  container.querySelectorAll('[data-db-quick]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const q = btn.dataset.dbQuick || '';
      ui.hubQuery = q;
      openCategory('all', 'all', container, ctx, q);
    });
  });

  container.querySelectorAll('[data-db-open-sub]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const [catId, subId] = (btn.dataset.dbOpenSub || '').split('::');
      if (catId) openCategory(catId, subId || 'all', container, ctx, '');
    });
  });

  container.querySelectorAll('[data-db-open-cat]').forEach((card) => {
    const activate = () => {
      const catId = card.dataset.dbOpenCat;
      if (catId) openCategory(catId, 'all', container, ctx, '');
    };
    card.addEventListener('click', activate);
    card.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        activate();
      }
    });
  });

  wireHubInstantEvents(container, ctx);

  // Browser events
  container.querySelector('[data-db-back-hub]')?.addEventListener('click', () => {
    ui.mode = 'hub';
    ui.selectedItem = null;
    paint(container, ctx);
  });

  container.querySelectorAll('[data-db-tree-toggle]').forEach((chev) => {
    chev.addEventListener('click', (e) => {
      e.stopPropagation();
      const catId = chev.dataset.dbTreeToggle;
      if (!catId) return;
      if (ui.expandedCats.has(catId)) ui.expandedCats.delete(catId);
      else ui.expandedCats.add(catId);
      paint(container, ctx);
    });
  });

  container.querySelectorAll('[data-db-tree-cat]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const catId = btn.dataset.dbTreeCat || 'all';
      if (catId !== 'all') {
        if (ui.category === catId && ui.subCategory === 'all') {
          if (ui.expandedCats.has(catId)) ui.expandedCats.delete(catId);
          else ui.expandedCats.add(catId);
          paint(container, ctx);
          return;
        }
        ui.expandedCats.add(catId);
      }
      ui.category = catId;
      ui.subCategory = 'all';
      ui.grade = 'all';
      ui.page = 1;
      loadBrowseResults(container, ctx);
    });
  });

  container.querySelectorAll('[data-db-tree-sub]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const [catId, subId] = (btn.dataset.dbTreeSub || '').split('::');
      if (!catId) return;
      ui.category = catId;
      ui.subCategory = subId || 'all';
      ui.page = 1;
      ui.expandedCats.add(catId);
      loadBrowseResults(container, ctx);
    });
  });

  const browseInput = container.querySelector('[data-db-browse-search]');
  if (browseInput) {
    browseInput.addEventListener('input', (e) => {
      ui.query = e.target.value || '';
      ui.page = 1;
      clearTimeout(ui.debounceTimer);
      ui.debounceTimer = setTimeout(() => {
        loadBrowseResults(container, ctx);
      }, 150);
    });
  }

  container.querySelector('[data-db-browse-clear]')?.addEventListener('click', () => {
    ui.query = '';
    ui.page = 1;
    loadBrowseResults(container, ctx);
  });

  container.querySelectorAll('[data-db-grade]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const g = btn.dataset.dbGrade || 'all';
      if (ui.grade === g) return;
      ui.grade = g;
      ui.page = 1;
      loadBrowseResults(container, ctx);
    });
  });

  container.querySelectorAll('[data-db-view]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const vm = btn.dataset.dbView === 'grid' ? 'grid' : 'list';
      if (ui.viewMode === vm) return;
      ui.viewMode = vm;
      paint(container, ctx);
    });
  });

  container.querySelectorAll('[data-db-page]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const target = Number(btn.dataset.dbPage);
      if (!Number.isFinite(target) || target < 1 || target === ui.page) return;
      ui.page = target;
      loadBrowseResults(container, ctx);
      container.scrollIntoView({ behavior: 'smooth', block: 'start' });
    });
  });

  container.querySelectorAll('[data-db-item-idx]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const idx = Number(btn.dataset.dbItemIdx);
      const item = ui.browseData?.items?.[idx];
      if (!item) return;
      ui.selectedItem = item;
      ui.wikiLookup = null;
      ui.wikiLookupLoading = false;
      paint(container, ctx);
    });
  });

  // Modal events
  const closeModal = () => {
    ui.selectedItem = null;
    ui.wikiLookup = null;
    ui.wikiLookupLoading = false;
    paint(container, ctx);
  };

  container.querySelector('[data-db-modal-close]')?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget) closeModal();
  });
  container.querySelector('[data-db-modal-close-btn]')?.addEventListener('click', closeModal);

  container.querySelector('[data-db-copy-id]')?.addEventListener('click', async (e) => {
    const idVal = e.currentTarget.dataset.dbCopyId || '';
    try {
      await navigator.clipboard.writeText(idVal);
      ctx?.notify?.(tr(ctx, `ID ${idVal} kopiert`, `Copied ID ${idVal}`), 'success', 1800);
    } catch {
      ctx?.notify?.(`ID: ${idVal}`, 'info', 2000);
    }
  });

  container.querySelectorAll('[data-db-related-search]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const q = btn.dataset.dbRelatedSearch || '';
      ui.selectedItem = null;
      ui.wikiLookup = null;
      openCategory('all', 'all', container, ctx, q);
    });
  });

  container.querySelector('[data-db-wiki-lookup]')?.addEventListener('click', async (e) => {
    const q = e.currentTarget.dataset.dbWikiLookup || '';
    if (!q || ui.wikiLookupLoading) return;
    ui.wikiLookupLoading = true;
    paint(container, ctx);
    try {
      ui.wikiLookup = await fetchLiveWikiApi(q);
    } catch {
      ui.wikiLookup = { results: [] };
    } finally {
      ui.wikiLookupLoading = false;
      paint(container, ctx);
    }
  });
}

function paint(container, ctx) {
  if (!container) return;
  const activeEl = document.activeElement;
  const focusedSel = activeEl?.hasAttribute('data-db-hub-search')
    ? '[data-db-hub-search]'
    : activeEl?.hasAttribute('data-db-browse-search')
      ? '[data-db-browse-search]'
      : null;
  const selStart = focusedSel && typeof activeEl.selectionStart === 'number' ? activeEl.selectionStart : null;

  container.innerHTML = `
    <div class="db-root" data-database-root>
      ${ui.mode === 'hub' ? renderLandingHubHtml(ctx) : renderBrowserHtml(ctx)}
      ${renderDetailModalHtml(ctx)}
    </div>
  `;

  wireEvents(container, ctx);

  if (focusedSel) {
    const restored = container.querySelector(focusedSel);
    if (restored) {
      restored.focus();
      if (selStart !== null) {
        try { restored.setSelectionRange(selStart, selStart); } catch {}
      }
    }
  }
}

function attachGlobalListenersOnce() {
  if (ui.langListenerAttached || typeof window === 'undefined') return;
  ui.langListenerAttached = true;

  window.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && ui.selectedItem && ui.activeContainer?.querySelector('[data-database-root]')) {
      ui.selectedItem = null;
      ui.wikiLookup = null;
      paint(ui.activeContainer, ui.activeCtx);
    }
  });

  window.addEventListener('aetherlog:language-changed', () => {
    ui.cache.clear();
    ui.categoriesData = null;
    ui.browseData = null;
    ui.hubResults = null;
    ui.selectedItem = null;
    if (ui.activeContainer && ui.activeCtx && ui.activeContainer.querySelector('[data-database-root]')) {
      renderDatabase(ui.activeContainer, ui.activeCtx);
    }
  });
}

export async function renderDatabase(container, ctx) {
  ensureDatabaseStyles();
  attachGlobalListenersOnce();
  ui.activeContainer = container;
  ui.activeCtx = ctx;

  const langShort = isEnglish(ctx) ? 'en' : 'de';
  if (ui.lang && ui.lang !== langShort) {
    ui.cache.clear();
    ui.categoriesData = null;
    ui.browseData = null;
    ui.hubResults = null;
    ui.selectedItem = null;
  }

  // Paint immediately (instant <20ms render with cached data or sleek skeleton)
  paint(container, ctx);

  await ensureCategoriesLoaded(ctx);
  if (!container.querySelector('[data-database-root]')) return;
  paint(container, ctx);

  if (ui.mode === 'browse') {
    await loadBrowseResults(container, ctx);
  }
}
