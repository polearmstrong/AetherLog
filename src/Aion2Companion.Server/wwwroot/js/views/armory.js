// AetherLog v2 — Dedicated Armory View
// Exact In-Game Gear Tooltip (.a2-tooltip), Soul Binding Rate with Aion 2 Rarity Tiers,
// Title Collection Category Bars + Sync Info, In-Game Visual Daevanion Board, Real Class Icons & 100% EN/DE

import {
  rarityInfo,
  soulBindingTierInfo,
  renderClassIcon,
  getClassIconUrl,
  getPlayNcLang
} from '../state.js';
import {
  mountArmory3dViewer,
  destroyAllArmory3dViewers
} from '../components/armory3dViewer.js';

function ensureArmoryStyles() {
  if (typeof document === 'undefined') return;
  for (const legacyId of ['armory-v712-styles', 'armory-v713-styles', 'aetherlog-daev-ingame-v713', 'aetherlog-daev-rune-styles']) {
    const legacy = document.getElementById(legacyId);
    if (legacy) legacy.remove();
  }

  if (!document.getElementById('aetherlog-daev-rune-styles-v715')) {
    const shared = document.createElement('style');
    shared.id = 'aetherlog-daev-rune-styles-v715';
    shared.textContent = `
      /* AetherLog v7.15 — Square Beveled Rune-Stone Daevanion Tiles with In-Tile Stats */
      .daev-board-canvas .daev-rune-tile {
        position: absolute;
        transform: translate(-50%, -50%);
        width: 68px;
        height: 68px;
        display: flex;
        align-items: center;
        justify-content: center;
        padding: 0 !important;
        margin: 0 !important;
        border: none !important;
        border-radius: 10px !important;
        background: transparent !important;
        box-shadow: none !important;
        outline: none !important;
        overflow: visible !important;
        cursor: pointer;
        box-sizing: border-box;
        transition: transform 0.14s cubic-bezier(0.22, 1, 0.36, 1), filter 0.14s ease;
        font-family: inherit;
        user-select: none;
      }
      .daev-board-canvas .daev-rune-tile.daev-rune-start {
        width: 74px;
        height: 74px;
      }
      .daev-board-canvas .daev-rune-tile.daev-rune-keystone {
        width: 72px;
        height: 72px;
      }
      .daev-board-canvas .daev-rune-tile:hover {
        transform: translate(-50%, -50%) scale(1.09) !important;
        z-index: 28 !important;
      }
      .daev-board-canvas .daev-rune-tile.is-selected {
        z-index: 26 !important;
      }
      .daev-board-canvas .daev-rune-tile.is-selected .daev-rune-stone {
        box-shadow:
          0 0 0 2px #ffffff,
          0 0 18px rgba(56, 189, 248, 0.88),
          inset 0 1px 0 rgba(255, 255, 255, 0.35) !important;
      }

      .daev-rune-stone {
        position: relative;
        width: 100%;
        height: 100%;
        border-radius: 10px;
        padding: 4px 3px;
        box-sizing: border-box;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        background: linear-gradient(160deg, rgba(24, 32, 48, 0.96) 0%, rgba(10, 14, 24, 0.98) 100%);
        border: 1.5px solid var(--tile-border, rgba(148, 163, 184, 0.34));
        box-shadow:
          inset 0 1px 0 rgba(255, 255, 255, 0.12),
          inset 0 -2px 4px rgba(0, 0, 0, 0.68),
          0 4px 10px rgba(0, 0, 0, 0.64);
        transition: border-color 0.14s ease, box-shadow 0.14s ease, filter 0.14s ease, opacity 0.14s ease;
        overflow: hidden;
      }
      .daev-rune-start .daev-rune-stone {
        border-radius: 12px;
        border-width: 2px;
      }
      .daev-rune-keystone .daev-rune-stone {
        border-radius: 11px;
        border-width: 2px;
      }

      .daev-rune-watermark {
        position: absolute;
        inset: 0;
        display: grid;
        place-items: center;
        pointer-events: none;
        z-index: 1;
        opacity: 0.24;
        transition: opacity 0.16s ease, filter 0.16s ease;
      }
      .daev-rune-watermark svg {
        width: 78%;
        height: 78%;
        display: block;
      }
      .daev-rune-tile.is-active .daev-rune-watermark {
        opacity: 0.26;
        filter: drop-shadow(0 0 5px var(--tile-glow, rgba(56, 189, 248, 0.45)));
      }
      .daev-rune-tile.is-locked .daev-rune-watermark {
        opacity: 0.16;
        filter: grayscale(0.72) brightness(0.62);
      }
      .daev-board-canvas:not(.show-rune-labels) .daev-rune-in-body {
        display: none !important;
      }
      .daev-board-canvas:not(.show-rune-labels) .daev-rune-tile.is-active .daev-rune-watermark {
        opacity: 0.94;
      }
      .daev-board-canvas:not(.show-rune-labels) .daev-rune-tile.is-locked .daev-rune-watermark {
        opacity: 0.48;
      }

      .daev-rune-in-body {
        position: relative;
        z-index: 2;
        width: 100%;
        max-width: 100%;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        gap: 2px;
        text-align: center;
        pointer-events: none;
        padding: 0 2px;
        box-sizing: border-box;
      }
      .daev-rune-in-val {
        font-family: var(--font-mono);
        font-variant-numeric: tabular-nums;
        font-size: 11.5px;
        font-weight: 900;
        line-height: 1.05;
        letter-spacing: -0.02em;
        color: var(--tile-val-color, #f8fafc);
        text-shadow: 0 1px 3px rgba(0, 0, 0, 0.96), 0 0 8px rgba(0, 0, 0, 0.75);
        max-width: 100%;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .daev-rune-in-stat {
        font-size: 8px;
        font-weight: 800;
        line-height: 1.1;
        letter-spacing: 0.02em;
        text-transform: uppercase;
        color: var(--tile-stat-color, #cbd5e1);
        text-shadow: 0 1px 2px rgba(0, 0, 0, 0.96);
        max-width: 100%;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .daev-rune-in-skill {
        font-size: 8.5px;
        font-weight: 800;
        line-height: 1.12;
        letter-spacing: -0.01em;
        color: var(--tile-val-color, #fef3c7);
        text-shadow: 0 1px 3px rgba(0, 0, 0, 0.98);
        display: -webkit-box;
        -webkit-line-clamp: 2;
        -webkit-box-orient: vertical;
        overflow: hidden;
        word-break: break-word;
        max-width: 100%;
      }
      .daev-rune-in-pill {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        padding: 0 5px;
        min-height: 13px;
        border-radius: 999px;
        font-family: var(--font-mono);
        font-size: 8.5px;
        font-weight: 900;
        line-height: 1.15;
        color: #fffbeb;
        background: var(--tile-pill-bg, rgba(245, 158, 11, 0.32));
        border: 1px solid var(--tile-border, rgba(251, 191, 36, 0.72));
        text-shadow: 0 1px 2px rgba(0, 0, 0, 0.92);
        box-shadow: 0 1px 4px rgba(0, 0, 0, 0.55);
      }
      .daev-rune-in-star {
        font-size: 13px;
        line-height: 1;
        color: #fde047;
        text-shadow: 0 0 8px rgba(250, 204, 21, 0.85), 0 1px 2px rgba(0, 0, 0, 0.95);
      }
      .daev-rune-in-board {
        font-size: 8.5px;
        font-weight: 900;
        line-height: 1.08;
        letter-spacing: 0.02em;
        text-transform: uppercase;
        color: #fef08a;
        text-shadow: 0 1px 3px rgba(0, 0, 0, 0.96);
        max-width: 100%;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .daev-rune-in-start-tag {
        font-family: var(--font-mono);
        font-size: 7px;
        font-weight: 900;
        letter-spacing: 0.1em;
        color: #fde68a;
        padding: 0 4px;
        border-radius: 3px;
        background: rgba(250, 204, 21, 0.2);
        border: 1px solid rgba(250, 204, 21, 0.52);
        line-height: 1.3;
      }

      /* Active (Open) Luminous Rune Stone */
      .daev-rune-tile.is-active .daev-rune-stone {
        background: var(--tile-bg, linear-gradient(160deg, rgba(22, 44, 74, 0.96) 0%, rgba(9, 14, 26, 0.98) 100%));
        border-color: var(--tile-border, rgba(56, 189, 248, 0.85));
        box-shadow:
          0 0 14px var(--tile-glow, rgba(56, 189, 248, 0.55)),
          inset 0 1px 0 rgba(255, 255, 255, 0.24),
          inset 0 -2px 4px rgba(0, 0, 0, 0.55),
          0 4px 12px rgba(0, 0, 0, 0.68);
      }

      /* Locked Dark Stone */
      .daev-rune-tile.is-locked .daev-rune-stone {
        background: linear-gradient(160deg, rgba(16, 21, 33, 0.96) 0%, rgba(7, 10, 18, 0.99) 100%);
        border-color: rgba(100, 116, 139, 0.34);
        box-shadow:
          inset 0 1px 0 rgba(255, 255, 255, 0.05),
          inset 0 -2px 5px rgba(0, 0, 0, 0.8),
          0 3px 8px rgba(0, 0, 0, 0.6);
      }
      .daev-rune-tile.is-locked .daev-rune-in-val,
      .daev-rune-tile.is-locked .daev-rune-in-skill {
        color: #cbd5e1;
        opacity: 0.78;
      }
      .daev-rune-tile.is-locked .daev-rune-in-stat {
        color: #94a3b8;
        opacity: 0.72;
      }
      .daev-rune-tile.is-locked .daev-rune-in-pill {
        background: rgba(51, 65, 85, 0.55);
        border-color: rgba(100, 116, 139, 0.45);
        color: #cbd5e1;
      }
      .daev-rune-tile.is-locked:hover .daev-rune-stone {
        border-color: rgba(148, 163, 184, 0.72);
      }
      .daev-rune-tile.is-locked:hover .daev-rune-in-val,
      .daev-rune-tile.is-locked:hover .daev-rune-in-skill,
      .daev-rune-tile.is-locked:hover .daev-rune-in-stat {
        opacity: 1;
        color: #f1f5f9;
      }

      /* Pre-Builder Preview Diff States */
      .daev-rune-tile.is-added .daev-rune-stone {
        border-color: #4ade80 !important;
        box-shadow:
          0 0 16px rgba(74, 222, 128, 0.74),
          inset 0 1px 0 rgba(187, 247, 208, 0.34),
          0 4px 12px rgba(0, 0, 0, 0.7) !important;
      }
      .daev-rune-tile.is-removed .daev-rune-stone {
        border-color: #f87171 !important;
        border-style: dashed !important;
        box-shadow: 0 0 12px rgba(248, 113, 113, 0.48) !important;
      }
      .daev-rune-diff-badge {
        position: absolute;
        top: -5px;
        right: -5px;
        width: 16px;
        height: 16px;
        border-radius: 50%;
        display: grid;
        place-items: center;
        font-size: 10px;
        font-weight: 900;
        line-height: 1;
        z-index: 6;
        pointer-events: none;
        box-shadow: 0 2px 5px rgba(0, 0, 0, 0.78);
      }
      .daev-rune-diff-badge.is-add {
        background: #16a34a;
        color: #f0fdf4;
        border: 1px solid #86efac;
      }
      .daev-rune-diff-badge.is-rem {
        background: #b91c1c;
        color: #fef2f2;
        border: 1px solid #fca5a5;
      }
    `;
    document.head.appendChild(shared);
  }

  if (document.getElementById('armory-layout-styles')) return;
  const style = document.createElement('style');
  style.id = 'armory-layout-styles';
  style.textContent = `
    [data-armory-root] {
      width: 100%;
      max-width: 100%;
      min-width: 0;
      box-sizing: border-box;
      overflow-x: clip;
    }
    .armory-daev-grid,
    .armory-daev-grid.daev-layout-wide {
      display: grid !important;
      grid-template-columns: minmax(0, 1fr) 236px !important;
      gap: 12px !important;
      width: 100% !important;
      max-width: 100% !important;
      overflow: hidden !important;
      box-sizing: border-box !important;
      align-items: start;
    }
    .armory-daev-grid > *,
    .armory-daev-grid.daev-layout-wide > * {
      min-width: 0 !important;
      max-width: 100% !important;
      box-sizing: border-box !important;
    }
    .armory-daev-grid .daev-side-panel {
      width: 236px !important;
      max-width: 100% !important;
      min-width: 0 !important;
      display: flex;
      flex-direction: column;
      gap: 8px;
      font-size: 0.75rem;
      overflow: hidden;
      box-sizing: border-box;
    }
    .armory-daev-grid .daev-side-panel .card,
    .armory-daev-grid .daev-side-panel .daev-side-card {
      padding: 10px 11px;
      min-width: 0;
      max-width: 100%;
      overflow: hidden;
      box-sizing: border-box;
    }
    .armory-daev-grid .daev-bonus-chip {
      max-width: 100%;
      white-space: normal;
      word-break: break-word;
    }
    .armory-equip-3d-layout {
      display: grid;
      grid-template-columns: minmax(340px, 430px) minmax(0, 1fr);
      gap: 14px;
      align-items: start;
      width: 100%;
      max-width: 100%;
      box-sizing: border-box;
    }
    .armory-equip-3d-layout > * {
      min-width: 0;
    }
    .armory-equip-3d-layout.is-3d-hidden {
      grid-template-columns: 1fr;
    }
    .armory-overview-left-col .armory-studio-stage {
      position: relative;
      top: auto;
    }
    .armory-core-stats-grid {
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      gap: 5px;
    }
    .armory-equip-3d-layout.is-3d-hidden .armory-core-stats-grid {
      grid-template-columns: repeat(auto-fill, minmax(124px, 1fr));
    }
    .armory-overview-top-strip {
      display: grid;
      grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
      gap: 12px;
      margin-bottom: 12px;
      align-items: stretch;
    }
    .armory-overview-bottom-grid {
      display: grid;
      grid-template-columns: minmax(290px, 1fr) minmax(0, 1.35fr);
      gap: 12px;
      margin-top: 12px;
      align-items: start;
    }
    .daev-armory-fullscreen {
      position: fixed;
      inset: 0;
      z-index: 120;
      display: flex;
      flex-direction: column;
      background: #050811;
      padding: 10px 14px 14px;
      gap: 10px;
      box-sizing: border-box;
      overflow: hidden;
    }
    .daev-armory-fullscreen .daev-board-viewport {
      height: calc(100vh - 110px) !important;
      min-height: 560px !important;
      max-height: none !important;
    }
    @media (max-width: 1120px) {
      .armory-equip-3d-layout,
      .armory-overview-top-strip,
      .armory-overview-bottom-grid {
        grid-template-columns: 1fr;
      }
    }
    @media (max-width: 1040px) {
      .armory-daev-grid,
      .armory-daev-grid.daev-layout-wide {
        grid-template-columns: 1fr !important;
      }
      .armory-daev-grid .daev-side-panel {
        width: 100% !important;
      }
    }
  `;
  document.head.appendChild(style);
}

const REGIONS = [
  { id: 'eu', label: 'EU' },
  { id: 'nae', label: 'NAE' },
  { id: 'naw', label: 'NAW' },
  { id: 'la', label: 'SA' },
  { id: 'as', label: 'Asia' },
  { id: 'kr', label: 'KR' },
  { id: 'tw', label: 'TW' }
];

const ARCANA_SLOT_ORDER = [
  { pos: 41, key: 'Chalice', labelDe: 'Kelch', labelEn: 'Chalice', icon: '🏆' },
  { pos: 42, key: 'Parchment', labelDe: 'Pergament', labelEn: 'Parchment', icon: '📜' },
  { pos: 43, key: 'Compass', labelDe: 'Kompass', labelEn: 'Compass', icon: '🧭' },
  { pos: 44, key: 'Bell', labelDe: 'Glocke', labelEn: 'Bell', icon: '🔔' },
  { pos: 45, key: 'Mirror', labelDe: 'Spiegel', labelEn: 'Mirror', icon: '🪞' },
  { pos: 46, key: 'Scales', labelDe: 'Waage', labelEn: 'Scales', icon: '⚖' }
];

function strictRarity(raw) {
  const info = rarityInfo(raw);
  return {
    key: info.key,
    label: info.label,
    color: info.color,
    text: info.textColor,
    border: info.border,
    bg: info.bg
  };
}

function tierStyle(scoreOrTier) {
  const info = soulBindingTierInfo(scoreOrTier);
  return {
    key: info.key,
    label: info.label,
    color: info.textColor,
    rawColor: info.color,
    bg: info.bg,
    border: info.border
  };
}

function normalizeRegion(reg) {
  const r = String(reg || 'eu').toLowerCase().trim();
  if (r === 'naev') return 'nae';
  if (r === 'sa') return 'la';
  if (r === 'asia') return 'as';
  return REGIONS.some((x) => x.id === r) ? r : 'eu';
}

function esc(val) {
  return String(val ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function fmtNum(ctx, n) {
  const num = Number(n);
  if (!Number.isFinite(num)) return '0';
  return Math.round(num).toLocaleString(ctx?.state?.settings?.language === 'en' ? 'en-US' : 'de-DE');
}

function getClassColor(ctx, className) {
  if (ctx?.classColor) return ctx.classColor(className);
  return ctx?.state?.settings?.classColors?.[className] || '#60a5fa';
}

function isAccessorySlot(slot) {
  return /(ring|earring|necklace|bracelet|belt|amulet|ohrring|halskette|armband|gürtel)/i.test(String(slot || ''));
}

function factionBadge(faction) {
  const isElyos = String(faction || '').toLowerCase() === 'elyos';
  return `<span class="badge ${isElyos ? 'badge-elyos' : 'badge-asmodian'}" style="font-size:0.72em;padding:2px 8px;">${esc(faction || 'Asmodian')}</span>`;
}

function isDemoCharacter(ch) {
  if (!ch || typeof ch !== 'object') return false;
  const id = String(ch.id || '').trim().toLowerCase();
  const name = String(ch.name || '').trim().toLowerCase();
  const src = String(ch.source || '').trim().toLowerCase();
  if (id.startsWith('demo-') || id.startsWith('demo_')) return true;
  if (src === 'demo' || ch.isDemo === true) return true;
  if (name === 'vaeloria') return true;
  return false;
}

function renderAvatar(char, color, size = 64) {
  const url = String(char?.profileImageUrl || '').trim();
  const radius = size >= 56 ? 14 : size >= 36 ? 9 : 7;
  const fallbackIcon = renderClassIcon(char?.className || 'Gladiator', Math.round(size * 0.68));
  const fallbackStyle = `width:${size}px;height:${size}px;border-radius:${radius}px;display:inline-flex;align-items:center;justify-content:center;background:${color}1f;border:1.5px solid ${color}66;flex-shrink:0;`;
  if (!url) return `<div style="${fallbackStyle}">${fallbackIcon}</div>`;
  return `
    <div style="position:relative;width:${size}px;height:${size}px;flex-shrink:0;">
      <img src="${esc(url)}" alt="${esc(char?.name || '')}" referrerpolicy="no-referrer"
        style="width:${size}px;height:${size}px;border-radius:${radius}px;object-fit:cover;border:1.5px solid ${color}88;background:${color}18;display:block;"
        onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline-flex';" />
      <div style="${fallbackStyle}display:none;position:absolute;inset:0;">${fallbackIcon}</div>
    </div>`;
}

function computeItemLevel(c) {
  if (Number(c?.itemLevel) > 0) return Number(c.itemLevel);
  const eq = Array.isArray(c?.equipment) ? c.equipment : [];
  if (!eq.length) return 0;
  return eq.reduce((s, e) => s + Number(e.itemLevel || 0), 0);
}

// Word-boundary safe trim (NEVER slices mid-word and NEVER appends "...")
function trimAtWordBoundary(str, maxLen = 15) {
  const s = String(str || '').replace(/\s+/g, ' ').trim();
  if (s.length <= maxLen) return s;
  const cut = s.slice(0, maxLen);
  const lastSpace = cut.lastIndexOf(' ');
  return lastSpace >= Math.floor(maxLen * 0.45) ? cut.slice(0, lastSpace).trim() : cut.trim();
}

const DAEV_SHORT_STAT_MAP = [
  [/pvp-angriff/i, 'PVP-ANGR.'],
  [/pvp\s*attack(?:\s*power)?/i, 'PVP ATK'],
  [/pvp-vert/i, 'PVP-VERT.'],
  [/pvp\s*defense/i, 'PVP DEF'],
  [/pve-angriff/i, 'PVE-ANGR.'],
  [/pve\s*attack(?:\s*power)?/i, 'PVE ATK'],
  [/pve-vert/i, 'PVE-VERT.'],
  [/pve\s*defense/i, 'PVE DEF'],
  [/krit.*resist/i, 'KRIT-RES.'],
  [/crit(?:ical)?\s*(?:hit\s*)?resist/i, 'CRIT RES'],
  [/krit.*schaden/i, 'KRIT-SCH.'],
  [/crit(?:ical)?\s*damage(?:\s*boost)?/i, 'CRIT DMG'],
  [/krit.*treffer|krit.*rate|^krit$/i, 'KRIT'],
  [/crit(?:ical)?\s*(?:hit|rate)/i, 'CRIT'],
  [/boss-schaden/i, 'BOSS-SCH.'],
  [/boss\s*damage(?:\s*boost)?/i, 'BOSS DMG'],
  [/waffenschaden/i, 'WAFF.-SCH.'],
  [/weapon\s*damage(?:\s*boost)?/i, 'WPN DMG'],
  [/schadenstoleranz|schadensred/i, 'SCH.-RES.'],
  [/damage\s*tolerance|damage\s*reduction/i, 'DMG RES'],
  [/schadensverst|schadensbonus/i, 'SCHADEN+'],
  [/damage\s*boost/i, 'DMG+'],
  [/kampftempo|angriffstempo/i, 'TEMPO'],
  [/combat\s*speed|attack\s*speed/i, 'SPD'],
  [/wirkgeschwindigkeit|zaubertempo/i, 'ZAUB.-TMP'],
  [/cast(?:ing)?\s*speed/i, 'CAST SPD'],
  [/bewegungstempo/i, 'BEW.-TMP'],
  [/move(?:ment)?\s*speed/i, 'MOVE SPD'],
  [/abklingzeit/i, 'ABKL.'],
  [/cooldown/i, 'CD'],
  [/mehrfachtreffer/i, 'MEHRFACH'],
  [/multi-?hit(?:\s*chance)?/i, 'MULTI-HIT'],
  [/magieresist/i, 'M.RES.'],
  [/magic\s*resist(?:ance)?/i, 'M.RES'],
  [/magieverst/i, 'M.VERST.'],
  [/magic\s*boost/i, 'M.BOOST'],
  [/magieangriff/i, 'M.ANGR.'],
  [/magic\s*attack/i, 'M.ATK'],
  [/magiepräz/i, 'M.PRÄZ.'],
  [/magic\s*acc/i, 'M.ACC'],
  [/angriffskraft|angriffsbonus|^angriff$/i, 'ANGRIFF'],
  [/attack\s*(?:power|bonus)?/i, 'ATK'],
  [/präzision|genauigkeit/i, 'PRÄZ.'],
  [/accuracy/i, 'ACC'],
  [/verteidigung|abwehr/i, 'VERTEID.'],
  [/defense/i, 'DEF'],
  [/ausweichen/i, 'AUSW.'],
  [/evasion/i, 'EVA'],
  [/parieren/i, 'PARIEREN'],
  [/parry/i, 'PARRY'],
  [/block/i, 'BLOCK'],
  [/tp-regen|lp-regen/i, 'LP-REG.'],
  [/hp\s*regen/i, 'HP REG'],
  [/mp-regen/i, 'MP-REG.'],
  [/mp\s*regen/i, 'MP REG'],
  [/lebenspunkte|max\.?\s*tp|^tp$|^lp$/i, 'LP'],
  [/max\.?\s*hp|^hp$/i, 'HP'],
  [/max\.?\s*mp|^mp$|mana/i, 'MP'],
  [/ausdauer/i, 'AUSD.'],
  [/stamina/i, 'STAM'],
  [/heilung/i, 'HEIL.'],
  [/heal(?:ing)?/i, 'HEAL'],
  [/durchschlag/i, 'DURCH.'],
  [/penetrat/i, 'PEN']
];

function abbreviateDaevStat(rawStat, maxLen = 11) {
  const clean = String(rawStat || '').replace(/\s+/g, ' ').trim();
  if (!clean) return '';
  for (const [rx, label] of DAEV_SHORT_STAT_MAP) {
    if (rx.test(clean)) return label;
  }
  const stripped = clean
    .replace(/\b(bonus|increase|erhöhung|power|kraft|rate|chance)\b/gi, '')
    .replace(/\s+/g, ' ')
    .trim();
  return trimAtWordBoundary(stripped || clean, maxLen);
}

// Parse concise 2-line inside-node labels for In-Game Daevanion Tiles (never overflows, never uses "...")
function compactNodeCaption(node, boardTitle = '') {
  const eff = Array.isArray(node?.effects) && node.effects.length > 0 ? String(node.effects[0]).trim() : '';
  const typeStr = String(node?.type || '');
  const isStart = /start|origin|center/i.test(typeStr) || /\bstart\b/i.test(String(node?.name || ''));
  const isSkill = /skill|core|keystone/i.test(typeStr) || /lv\.?\s*\+/i.test(eff);

  if (isStart) {
    const cleanBoard = String(boardTitle || node?.name || 'Start')
      .replace(/empyrean\s*lord\s*/gi, '')
      .replace(/\(.*?\)/g, '')
      .replace(/\b(start|origin|node|board)\b/gi, '')
      .replace(/\s*[-–—:]\s*/g, ' ')
      .replace(/\s+/g, ' ')
      .trim();
    const label = trimAtWordBoundary(cleanBoard || 'Start', 12);
    return {
      text: label,
      line1: label,
      line2: label.toLowerCase() === 'start' ? '' : 'START',
      isSkill: false
    };
  }

  // Match "Abwärtsschlag Lv. +1", "Abklingzeit -1.5%", "Critical Hit +22", "Max HP +100"
  const m = eff.match(/^(.+?)\s*(?:Lv\.?\s*)?([+\-]\s*[\d.,]+%?)$/i);
  if (m) {
    const rawStat = m[1].replace(/\s*Lv\.?$/i, '').replace(/\s+/g, ' ').trim();
    const val = m[2].replace(/\s+/g, '');

    if (isSkill) {
      const skillLabel = trimAtWordBoundary(rawStat, 15);
      return {
        text: `${skillLabel} ${val}`,
        line1: skillLabel,
        line2: val,
        isSkill: true
      };
    }

    const shortStat = abbreviateDaevStat(rawStat, 11);
    const keyLabel = trimAtWordBoundary(rawStat, 14);
    return {
      text: `${val} ${shortStat}`,
      line1: val,
      line2: shortStat,
      keystoneLine1: keyLabel,
      keystoneLine2: val,
      isSkill: false
    };
  }

  if (eff) {
    const cleanEff = trimAtWordBoundary(eff.replace(/\s*[-–—]\s*/g, ' '), 13);
    return { text: cleanEff, line1: cleanEff, line2: '', isSkill };
  }

  const nm = String(node?.name || '')
    .replace(/empyrean\s*lord\s*/gi, '')
    .replace(/\b(empyrean|minor|major|node)\b/gi, '')
    .replace(/\s*[-–—:]\s*/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
  const cleanNm = trimAtWordBoundary(nm || 'Node', 12);
  return { text: cleanNm, line1: cleanNm, line2: '', isSkill };
}

function splitStatString(line) {
  const s = String(line || '').trim();
  const m = s.match(/^(.+?)\s*([+\-]?\d[\d.,]*%?)$/);
  if (m) return { name: m[1].replace(/[:\-]+$/, '').trim(), value: m[2].trim() };
  return { name: s, value: '' };
}

function parseBonusLevel(raw) {
  if (typeof raw === 'number' && Number.isFinite(raw)) return raw > 0 ? Math.round(raw) : 1;
  const s = String(raw ?? '').trim();
  if (!s) return 1;
  const m = s.match(/(\d+)/);
  if (m) {
    const n = Number(m[1]);
    if (Number.isFinite(n) && n > 0) return n;
  }
  return 1;
}

function extractSubSkills(item) {
  if (!item || typeof item !== 'object') return [];
  const candidates = [
    item.subSkills,
    item.subSkillList,
    item.passiveSkills,
    item.skillBonuses,
    item.SubSkills
  ];
  const rawList = candidates.find((arr) => Array.isArray(arr) && arr.length > 0) || [];
  const out = [];
  for (const entry of rawList) {
    if (!entry) continue;
    if (typeof entry === 'string') {
      const clean = entry.trim();
      if (!clean) continue;
      const m = clean.match(/^(.+?)\s*(?:Lv\.?\s*)?\+\s*(\d+)$/i);
      const skillName = m ? m[1].trim() : clean;
      if (!skillName) continue;
      const bonusLevel = m ? parseBonusLevel(m[2]) : 1;
      out.push({ skillId: 0, skillName, bonusLevel, iconUrl: '', isAdded: false });
      continue;
    }
    if (typeof entry !== 'object') continue;
    const skillName = String(entry.skillName ?? entry.name ?? entry.title ?? entry.SkillName ?? '').trim();
    if (!skillName) continue;
    const bonusLevel = parseBonusLevel(
      entry.bonusLevel ?? entry.level ?? entry.skillLevel ?? entry.value ?? entry.BonusLevel
    );
    const iconUrl = String(entry.iconUrl ?? entry.icon ?? entry.IconUrl ?? '').trim();
    const isAdded = Boolean(entry.isAdded ?? entry.added ?? entry.IsAdded);
    const skillId = Number(entry.skillId ?? entry.id ?? entry.SkillId ?? 0) || 0;
    out.push({ skillId, skillName, bonusLevel, iconUrl, isAdded });
  }
  return out;
}

const SPECIALTY_ROMAN = ['I', 'II', 'III', 'IV', 'V'];
const DEFAULT_SPEC_UNLOCK_LEVELS = [8, 8, 12, 16, 20];
const STIGMA_TIER_LABELS = ['+5', '+10', '+15', '+20'];
const STIGMA_UNLOCK_LEVELS = [5, 10, 15, 20];

function isStigmaSkill(sk, explicitIsStigma = false) {
  if (explicitIsStigma) return true;
  const cat = String(sk?.category || '').trim();
  return /^(dp|stigma)$/i.test(cat);
}

function computeUnlockedSpecialtySlots(sk, isStigma = false) {
  const lv = Number(sk?.skillLevel || 0);
  if (isStigma) {
    return STIGMA_UNLOCK_LEVELS.filter((req) => lv >= req).length;
  }
  const raw = sk?.unlockedSpecialtySlots;
  if (raw !== undefined && raw !== null && raw !== '') {
    const explicit = Number(raw);
    if (Number.isFinite(explicit) && explicit >= 0) {
      return Math.min(3, Math.max(0, Math.round(explicit)));
    }
  }
  if (lv >= 20) return 3;
  if (lv >= 12) return 2;
  if (lv >= 8) return 1;
  return 0;
}

function normalizeSkillSpecialties(sk, ctx, { isStigma = false } = {}) {
  const t = ctx?.t || ((de, en) => en);
  const stigma = isStigmaSkill(sk, isStigma);
  const maxSlots = stigma ? 4 : 5;
  const lv = Math.max(1, Number(sk?.skillLevel || 1));
  const rawList = Array.isArray(sk?.specialties) ? sk.specialties.filter((x) => x && typeof x === 'object') : [];
  const source = String(sk?.specialtySource || (rawList.length > 0 ? 'unlock-milestones' : 'synthesized')).trim().toLowerCase();
  const unlockedPickSlots = computeUnlockedSpecialtySlots(sk, stigma);

  const zeroBased = rawList.length > 0
    && rawList.some((x) => Number(x.slotIndex) === 0)
    && !rawList.some((x) => Number(x.slotIndex) === maxSlots);
  const bySlot = new Map();

  rawList.forEach((item, idx) => {
    let slotNum = null;
    if (stigma) {
      const uLv = Number(item.unlockLevel);
      const tierIdx = STIGMA_UNLOCK_LEVELS.indexOf(uLv);
      if (tierIdx >= 0) {
        slotNum = tierIdx + 1;
      }
    }
    if (slotNum === null) {
      const rawIdx = Number(item.slotIndex);
      if (Number.isFinite(rawIdx)) {
        const candidate = zeroBased ? rawIdx + 1 : rawIdx;
        if (candidate >= 1 && candidate <= maxSlots) slotNum = Math.round(candidate);
      }
    }
    if (slotNum === null && idx < maxSlots) {
      slotNum = idx + 1;
    }
    if (slotNum !== null && slotNum >= 1 && slotNum <= maxSlots && !bySlot.has(slotNum)) {
      bySlot.set(slotNum, item);
    }
  });

  const slots = [];
  for (let i = 1; i <= maxSlots; i++) {
    const pipLabel = stigma ? STIGMA_TIER_LABELS[i - 1] : SPECIALTY_ROMAN[i - 1];
    const defaultUnlock = stigma ? STIGMA_UNLOCK_LEVELS[i - 1] : DEFAULT_SPEC_UNLOCK_LEVELS[i - 1];
    const raw = bySlot.get(i);
    const parsedUnlock = Number(raw?.unlockLevel);
    const unlockLevel = stigma
      ? (STIGMA_UNLOCK_LEVELS.includes(parsedUnlock) ? parsedUnlock : defaultUnlock)
      : (Number.isFinite(parsedUnlock) && parsedUnlock > 0 ? Math.round(parsedUnlock) : defaultUnlock);
    const selected = Boolean(raw?.selected);
    const unlocked = raw && typeof raw.unlocked === 'boolean'
      ? (raw.unlocked || selected)
      : (selected || lv >= unlockLevel);
    const name = String(raw?.name || '').trim() || (
      stigma
        ? t(`Stigma-Stufe ${pipLabel}`, `Stigma Tier ${pipLabel}`)
        : t(`Spezialität ${pipLabel}`, `Specialty ${pipLabel}`)
    );
    const description = String(raw?.description || '').trim() || (
      stigma
        ? (unlocked
            ? t(`Freigeschaltet ab Stigma ${pipLabel} (aktuell Lv.${lv})`, `Unlocked at Stigma ${pipLabel} (current Lv.${lv})`)
            : t(`Wird auf Stigma ${pipLabel} freigeschaltet (aktuell Lv.${lv})`, `Unlocks at Stigma ${pipLabel} (current Lv.${lv})`))
        : (unlocked
            ? t(`Freigeschaltet ab Skill-Stufe ${unlockLevel} (aktuell Lv.${lv})`, `Unlocked at Skill Lv.${unlockLevel} (current Lv.${lv})`)
            : t(`Wird auf Skill-Stufe ${unlockLevel} freigeschaltet (aktuell Lv.${lv})`, `Unlocks at Skill Lv.${unlockLevel} (current Lv.${lv})`))
    );
    const iconUrl = String(raw?.iconUrl ?? raw?.icon ?? '').trim();
    const id = Number(raw?.id || 0) || 0;
    slots.push({
      slotIndex: i,
      roman: pipLabel,
      pipLabel,
      id,
      name,
      description,
      selected,
      unlocked,
      unlockLevel,
      iconUrl
    });
  }

  const selectedCount = slots.filter((s) => s.selected).length;
  const unlockedCount = slots.filter((s) => s.unlocked).length;
  const note = String(sk?.specialtyNote || '').trim();
  const observedMeta = sk?._observedMeta || null;
  const isObservedLive = source === 'observed-live' || source === 'observed' || source === 'npcap' || source === 'combat-db' || source === 'combat-history';
  const isKiskApi = source === 'kisk-api' || source === 'kisk-killmail';
  const isKiskMeta = source === 'kisk-meta' || source === 'meta' || source === 'community-meta';
  return {
    slots,
    isStigma: stigma,
    totalSlots: maxSlots,
    source,
    isLivePlayNc: source === 'plaync',
    isLocalSaved: source === 'local-saved',
    isObservedLive,
    isKiskApi,
    isKiskMeta,
    observedMeta,
    unlockedPickSlots,
    selectedCount,
    unlockedCount,
    skillLevel: lv,
    note
  };
}

// ==================== EXACT IN-GAME AION 2 GEAR TOOLTIP ====================

function renderInGameGearTooltip(item, ctx) {
  if (!item) return '';
  const t = ctx.t || ((de, en) => en);
  const r = strictRarity(item.rarity);
  const ench = Number(item.enchantLevel || 0);
  const exc = Number(item.exceedLevel || 0);
  const baseIlvl = Number(item.baseItemLevel || 0);
  const bonusIlvl = Number(item.bonusItemLevel || 0);
  const totalIlvl = Number(item.itemLevel || (baseIlvl + bonusIlvl) || 0);

  const mainStats = Array.isArray(item.mainStats) ? item.mainStats : [];
  const baseMainStats = mainStats.filter(s => !s.isExceed);
  const exceedMainStats = mainStats.filter(s => s.isExceed);

  const rawSubStats = Array.isArray(item.subStats) && item.subStats.length > 0
    ? item.subStats
    : (Array.isArray(item.bonusStats) ? item.bonusStats.map((line, i) => {
        const sp = splitStatString(line);
        return { id: i, name: sp.name, value: sp.value, isAdded: false };
      }) : []);

  const rawSubSkills = extractSubSkills(item);
  const hasSoulBindData = rawSubStats.length > 0 || rawSubSkills.length > 0;
  const setBonuses = Array.isArray(item.setBonuses) ? item.setBonuses.filter(Boolean) : [];

  const soulRate = Number(item.soulBindRate || 0);
  const detailedStones = Array.isArray(item.detailedManastones) && item.detailedManastones.length > 0
    ? item.detailedManastones
    : (Array.isArray(item.manastones) ? item.manastones.map((m, idx) => {
        const sp = splitStatString(m);
        return { name: sp.name, value: sp.value, grade: 'Rare', iconUrl: '', slotPos: idx + 1 };
      }) : []);

  const hasTheostone = Boolean(item.theostoneName);
  const theoRarity = strictRarity(item.theostoneGrade || 'Rare');
  const maxDiamonds = Math.max(5, exc);

  return `
    <div class="a2-tooltip-backdrop" data-close-gear-tooltip>
      <div class="a2-tooltip a2-tooltip-${r.key}" role="dialog" aria-modal="true">
        <!-- Rarity Gradient Header Banner -->
        <div class="a2-tooltip-header">
          <div style="min-width:0; flex:1;">
            <div style="display:flex; align-items:flex-start; gap:6px;">
              <span class="a2-tooltip-equipped-badge" title="${t('Ausgerüstet', 'Equipped')}">E</span>
              <div class="a2-tooltip-title">
                ${ench > 0 ? `+${ench} ` : ''}${esc(item.itemName)}
              </div>
            </div>
            <div class="a2-tooltip-ilvl">
              ${t('Item Level', 'Item Level')}
              ${baseIlvl > 0
                ? `<strong>${baseIlvl}</strong>${bonusIlvl > 0 ? `<span class="a2-tooltip-ilvl-bonus">(+${bonusIlvl})</span>` : ''}`
                : `<strong>${totalIlvl || '—'}</strong>`}
            </div>
            <div style="display:flex; align-items:center; gap:6px; margin-top:5px; font-size:0.72rem; color:rgba(255,255,255,0.82);">
              <span>${esc(item.weaponType || item.slot || '')}</span>
              <span style="opacity:0.5;">·</span>
              <span style="font-weight:700;">${r.label}</span>
              ${exc > 0 ? `<span style="opacity:0.5;">·</span><span style="color:#7dd3fc; font-weight:700;">Exceed +${exc}</span>` : ''}
            </div>
          </div>

          <!-- Right Icon + Glowing Cyan Exceed Diamonds -->
          <div class="a2-tooltip-icon-col">
            <div class="a2-tooltip-icon-frame">
              ${item.iconUrl
                ? `<img src="${esc(item.iconUrl)}" alt="${esc(item.itemName)}" referrerpolicy="no-referrer" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;font-size:1.35rem;color:${r.text};">◈</span>`
                : `<span style="font-size:1.35rem; color:${r.text};">◈</span>`}
            </div>
            ${exc > 0 ? `
              <div class="a2-exceed-diamonds" title="Exceed Level ${exc}">
                ${Array.from({ length: maxDiamonds }, (_, i) =>
                  `<span class="a2-exceed-diamond ${i < exc ? 'lit' : ''}">♦</span>`
                ).join('')}
              </div>` : ''}
          </div>

          <button type="button" data-close-gear-tooltip-btn
            style="position:absolute; top:6px; right:6px; width:22px; height:22px; border-radius:50%; border:none; background:rgba(0,0,0,0.45); color:#fff; cursor:pointer; font-size:0.75rem; display:grid; place-items:center;"
            aria-label="${t('Schließen', 'Close')}">✕</button>
        </div>

        <!-- Dark Stat Body -->
        <div class="a2-tooltip-body">
          <!-- Base Stats & Orange Exceed Stats -->
          ${(baseMainStats.length > 0 || exceedMainStats.length > 0) ? `
            <div class="a2-tooltip-section">
              ${baseMainStats.map(st => {
                const rawExtra = String(st.extra || '').trim();
                const hasExtra = rawExtra && rawExtra !== '0' && rawExtra !== '0%' && rawExtra !== '+0';
                const formattedExtra = hasExtra ? (rawExtra.startsWith('+') || rawExtra.startsWith('-') ? rawExtra : `+${rawExtra}`) : '';
                return `
                <div class="a2-stat-row">
                  <span class="a2-stat-name">${esc(st.name)}</span>
                  <span class="a2-stat-val">${esc(st.value)}${formattedExtra ? `<span style="color:#4ade80; font-size:0.9em;">(${esc(formattedExtra)})</span>` : ''}</span>
                </div>`;
              }).join('')}
              ${exceedMainStats.map(st => {
                const rawVal = String(st.value || '').trim();
                const rawExtra = String(st.extra || '').trim();
                const valIsZero = !rawVal || rawVal === '0' || rawVal === '0%' || rawVal === '+0';
                const extraIsNonZero = rawExtra && rawExtra !== '0' && rawExtra !== '0%' && rawExtra !== '+0';
                const displayVal = valIsZero && extraIsNonZero
                  ? rawExtra.replace(/^\+/, '')
                  : (extraIsNonZero ? `${rawVal} (${rawExtra})` : rawVal);
                return `
                <div class="a2-stat-row a2-stat-exceed">
                  <span class="a2-stat-name">♦ ${esc(st.name)}</span>
                  <span class="a2-stat-val">${esc(displayVal)}</span>
                </div>`;
              }).join('')}
            </div>
            <div class="a2-tooltip-divider"></div>
          ` : ''}

          <!-- Soul Binding Rate Section -->
          <div class="a2-tooltip-section">
            <div class="a2-soulbind-header">
              <span class="a2-soulbind-label">✦ Soul Binding Rate</span>
              <span class="a2-soulbind-pct">${soulRate > 0 ? `${soulRate.toFixed(1)}%` : (hasSoulBindData ? '100.0%' : '—')}</span>
            </div>
            <div class="a2-soulbind-bar">
              <div class="a2-soulbind-bar-fill" style="width:${Math.max(0, Math.min(100, soulRate > 0 ? soulRate : (hasSoulBindData ? 100 : 0)))}%;"></div>
            </div>
            ${rawSubStats.length > 0
              ? rawSubStats.map(sub => {
                  if (sub.isAdded) {
                    return `
                      <div class="a2-substat-added">
                        <span class="a2-stat-name">✦ ${esc(sub.name)}</span>
                        <span class="a2-stat-val">${esc(sub.value)}</span>
                      </div>`;
                  }
                  return `
                    <div class="a2-stat-row">
                      <span class="a2-stat-name">${esc(sub.name)}</span>
                      <span class="a2-stat-val">${esc(sub.value)}</span>
                    </div>`;
                }).join('')
              : (rawSubSkills.length === 0
                  ? (ui.deepHydrating
                      ? `<div style="font-size:0.75rem;color:#7dd3fc;">✦ ${t('Lade Soul Binding Details im Hintergrund…', 'Hydrating Soul Binding details in background…')}</div>`
                      : `<div class="muted" style="font-size:0.75rem;">${t('Keine Soul Binding Sub-Stats vorhanden.', 'No Soul Binding sub-stats available.')}</div>`)
                  : '')}

            ${rawSubSkills.length > 0 ? `
              <div style="margin-top:8px; padding-top:7px; border-top:1px dashed rgba(148,163,184,0.22); display:flex; flex-direction:column; gap:5px;">
                <div style="font-size:0.68rem; font-weight:700; text-transform:uppercase; letter-spacing:0.07em; color:#38bdf8;">
                  ✦ ${t('Passive Fertigkeiten (Soul Binding)', 'Passive Skills (Soul Binding)')} (${rawSubSkills.length})
                </div>
                ${rawSubSkills.map(sk => {
                  const rowClass = sk.isAdded ? 'a2-substat-added' : 'a2-stat-row';
                  return `
                    <div class="${rowClass}" style="align-items:center; gap:8px; padding:${sk.isAdded ? '5px 8px' : '4px 6px'}; border-radius:6px; background:${sk.isAdded ? '' : 'rgba(56,189,248,0.07)'};">
                      <div style="display:flex; align-items:center; gap:7px; min-width:0; flex:1;">
                        ${sk.iconUrl
                          ? `<img src="${esc(sk.iconUrl)}" alt="${esc(sk.skillName)}" referrerpolicy="no-referrer" style="width:20px; height:20px; border-radius:4px; border:1px solid ${sk.isAdded ? 'rgba(192,132,252,0.55)' : 'rgba(56,189,248,0.45)'}; object-fit:cover; flex-shrink:0;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;color:${sk.isAdded ? '#e9d5ff' : '#38bdf8'};font-size:0.85rem;flex-shrink:0;">✦</span>`
                          : `<span style="color:${sk.isAdded ? '#e9d5ff' : '#38bdf8'}; font-size:0.85rem; flex-shrink:0;">✦</span>`}
                        <span class="a2-stat-name" style="color:${sk.isAdded ? '#f3e8ff' : '#e0f2fe'}; font-weight:600; line-height:1.25; word-break:break-word;" title="${esc(sk.skillName)}">${esc(sk.skillName)}</span>
                      </div>
                      <span class="a2-stat-val mono" style="color:${sk.isAdded ? '#e9d5ff' : '#38bdf8'}; font-weight:800; flex-shrink:0;">+${sk.bonusLevel}</span>
                    </div>`;
                }).join('')}
              </div>
            ` : ''}
          </div>

          <!-- 2x2 Manastones / Soulstones Grid -->
          ${detailedStones.length > 0 ? `
            <div class="a2-tooltip-divider"></div>
            <div class="a2-tooltip-section">
              <div style="font-size:0.7rem; font-weight:700; text-transform:uppercase; letter-spacing:0.07em; color:var(--text-muted); margin-bottom:4px;">
                ${isAccessorySlot(item.slot) ? 'Soulstones' : 'Manastones'} (${detailedStones.length})
              </div>
              <div class="a2-manastone-grid">
                ${detailedStones.map(ms => {
                  const mr = strictRarity(ms.grade || 'Rare');
                  const stoneColor = mr.key === 'rare' ? '#4ade80' : mr.text;
                  return `
                    <div class="a2-manastone-cell" style="border-color:${mr.border};">
                      ${ms.iconUrl
                        ? `<img src="${esc(ms.iconUrl)}" class="a2-manastone-icon" referrerpolicy="no-referrer" onerror="this.style.display='none';" />`
                        : `<span style="color:${stoneColor}; font-size:0.9rem; flex-shrink:0;">◆</span>`}
                      <div style="min-width:0; line-height:1.2;">
                        <div style="font-size:0.73rem; font-weight:700; color:${stoneColor}; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;" title="${esc(ms.name)}">${esc(ms.name)}</div>
                        ${ms.value ? `<div class="mono" style="font-size:0.7rem; color:#e2e8f0;">${esc(ms.value)}</div>` : ''}
                      </div>
                    </div>`;
                }).join('')}
              </div>
            </div>
          ` : ''}

          <!-- Theostone Section -->
          ${hasTheostone ? `
            <div class="a2-tooltip-divider"></div>
            <div class="a2-tooltip-section">
              <div style="font-size:0.7rem; font-weight:700; text-transform:uppercase; letter-spacing:0.07em; color:var(--text-muted); margin-bottom:4px;">
                Theostone
              </div>
              <div class="a2-theostone-box" style="border-color:${theoRarity.border};">
                ${item.theostoneIconUrl
                  ? `<img src="${esc(item.theostoneIconUrl)}" class="a2-theostone-icon" referrerpolicy="no-referrer" onerror="this.style.display='none';" />`
                  : `<span style="font-size:1.25rem; color:${theoRarity.text};">✦</span>`}
                <div style="min-width:0; flex:1;">
                  <div style="font-weight:800; font-size:0.82rem; color:${theoRarity.text};">${esc(item.theostoneName)}</div>
                  ${item.theostoneDesc ? `<div style="font-size:0.74rem; color:#cbd5e1; margin-top:3px; line-height:1.4;">${esc(item.theostoneDesc)}</div>` : ''}
                </div>
              </div>
            </div>
          ` : ''}

          <!-- Set Bonus Section (Arcanas & Gear Sets) -->
          ${(item.setName || setBonuses.length > 0) ? `
            <div class="a2-tooltip-divider"></div>
            <div class="a2-tooltip-section">
              <div style="display:flex; align-items:center; justify-content:space-between; gap:6px; margin-bottom:4px;">
                <span style="font-size:0.72rem; font-weight:700; color:#fbbf24;">✦ ${esc(item.setName || t('Set-Bonus', 'Set Bonus'))}</span>
                ${Number(item.setEquippedCount || 0) > 0 ? `<span class="mono" style="font-size:0.7rem; color:#fde047; font-weight:700;">${item.setEquippedCount}/6</span>` : ''}
              </div>
              ${setBonuses.length > 0
                ? `<div style="display:flex; flex-direction:column; gap:3px; font-size:0.73rem; color:#cbd5e1;">
                    ${setBonuses.map((line) => `<div>• ${esc(line)}</div>`).join('')}
                  </div>`
                : ''}
            </div>
          ` : ''}
        </div>
      </div>
    </div>
  `;
}

const ui = {
  initialized: false,
  lastLangRev: -1,
  lastMyCharKey: '',
  profileTab: 'overview',
  resonanceMode: 'pve',
  expandedPieces: new Set(),
  expandedSkillKey: null,
  modalItem: null,
  // Search state
  keyword: '',
  region: 'eu',
  serverId: '',
  live: true,
  servers: [],
  searchOpen: false,
  searchLoading: false,
  searchSource: null,
  searchWarning: null,
  results: [],
  // Roster & Pinned
  roster: [],
  pinned: [],
  // Inspected character (Two-Phase Fast Load + Deep Background Hydration)
  inspectLoading: false,
  deepHydrating: false,
  deepWarning: null,
  inspectError: null,
  lastInspectTarget: null,
  inspectedChar: null,
  inspectedSource: null,
  inspectedWarning: null,
  // Daevanion interactive board state (Auto-Fit + Pan & Zoom + Fullscreen)
  selectedBoardId: null,
  boardLoading: false,
  boardCache: {},
  selectedNodeId: null,
  boardZoom: 0.9,
  boardPanX: 0,
  boardPanY: 0,
  boardAutoFitKey: '',
  boardUserAdjusted: false,
  boardLastBounds: null,
  boardFullscreen: false,
  boardShowLabels: true,
  // 3D Character Model Viewer (Beta, active by default next to Equipment)
  show3dModel: true,
  // External Intel Caches (Non-blocking async enrichment: Npcap Observed Specialties + kisk.app Character Intel)
  observedSpecCache: {},
  observedSpecLoading: false,
  kiskCharCache: {},
  kiskCharLoading: false,
  specialtyMetaCache: {},
  // Soul Binding Rate cache
  resonanceCache: {},
  // Compare state
  compareIds: [],
  compareDetails: {},
  // Legion Roster Modal state
  legionModal: {
    open: false,
    loading: false,
    refreshing: false,
    discovering: false,
    stopping: false,
    discovery: null,
    adding: false,
    batchOpen: false,
    batchImporting: false,
    batchText: '',
    batchResult: null,
    addInput: '',
    search: '',
    sortBy: 'cp',
    sortDir: 'desc',
    legionName: '',
    serverId: 0,
    serverName: '',
    region: 'eu',
    faction: '',
    data: null,
    error: null
  }
};

const LEGION_DISCOVERY_COOLDOWN_MS = 5 * 60 * 1000;
let _legionPollTimer = null;
let _legionPollInFlight = false;
let _legionSessionId = 0;
const _legionLastCompletedAt = new Map();
const _bgLegionScanState = new Map();
let _bgLegionPollTimer = null;

let _escListenerBound = false;
let _daevResizeBound = false;
let _inspectSeq = 0;
let _lastMount = { container: null, ctx: null };

function isPinned(id) {
  return ui.pinned.some((p) => p.id === id);
}

async function fetchJson(url, opts) {
  const res = await fetch(url, opts);
  const txt = await res.text();
  let data = null;
  if (txt) {
    try {
      data = JSON.parse(txt);
    } catch {
      data = { raw: txt };
    }
  }
  if (!res.ok) {
    const err = new Error(data?.error || data?.message || `HTTP ${res.status}`);
    err.status = res.status;
    err.payload = data;
    throw err;
  }
  return data;
}

async function fetchServers(ctx) {
  try {
    const data = ctx.api?.getServers
      ? await ctx.api.getServers(ui.region)
      : await fetchJson(`/api/armory/servers?region=${encodeURIComponent(ui.region)}&lang=${encodeURIComponent(getPlayNcLang())}`);
    ui.servers = Array.isArray(data) ? data : [];
  } catch {
    ui.servers = [];
  }
}

async function fetchRosterAndPinned(ctx) {
  try {
    const [rosterRes, pinnedRes] = await Promise.allSettled([
      ctx.api?.getRoster ? ctx.api.getRoster() : fetchJson('/api/me/roster'),
      ctx.api?.getPinned ? ctx.api.getPinned() : fetchJson('/api/armory/pinned')
    ]);
    if (rosterRes.status === 'fulfilled' && Array.isArray(rosterRes.value)) {
      ui.roster = rosterRes.value.filter((ch) => !isDemoCharacter(ch));
      if (ctx.state) ctx.state.roster = ui.roster;
    } else if (Array.isArray(ctx.state?.roster)) {
      ui.roster = ctx.state.roster.filter((ch) => !isDemoCharacter(ch));
    }
    if (pinnedRes.status === 'fulfilled' && Array.isArray(pinnedRes.value)) {
      ui.pinned = pinnedRes.value.filter((ch) => !isDemoCharacter(ch));
      if (ctx.state) ctx.state.pinned = ui.pinned;
    } else if (Array.isArray(ctx.state?.pinned)) {
      ui.pinned = ctx.state.pinned.filter((ch) => !isDemoCharacter(ch));
    }
  } catch {
    // ignore
  }
}

function isRateLimitMessage(msg, status) {
  if (Number(status) === 429) return true;
  return /429|rate\s*limit|too\s*many\s*requests|unavailable/i.test(String(msg || ''));
}

async function fetchCharacterDetail(id, region, serverId, live, ctx, { deep = true, fallbackName = '' } = {}) {
  const reg = normalizeRegion(region || ui.region || 'eu');
  const sid = serverId ? String(serverId) : '';
  const cleanName = String(fallbackName || '').trim();
  const lang = getPlayNcLang();
  if (ctx?.api?.getArmoryCharacter) {
    return await ctx.api.getArmoryCharacter({
      id: String(id),
      region: reg,
      serverId: sid,
      live: Boolean(live),
      deep: Boolean(deep),
      name: cleanName,
      fallbackName: cleanName,
      lang
    });
  }
  const params = new URLSearchParams({
    id: String(id),
    region: reg,
    live: String(Boolean(live)),
    deep: String(Boolean(deep)),
    lang
  });
  if (sid) params.set('serverId', sid);
  if (cleanName) params.set('name', cleanName);
  return await fetchJson(`/api/armory/character?${params.toString()}`);
}

function captureArmoryScroll(container) {
  const winY = typeof window !== 'undefined' ? window.scrollY : 0;
  const mainEl = container?.closest?.('main, .main-content, .content-area, #app-content');
  const mainY = mainEl ? mainEl.scrollTop : 0;
  const skillScrolls = {};
  container?.querySelectorAll?.('[data-skills-scroll]').forEach((el) => {
    skillScrolls[el.getAttribute('data-skills-scroll')] = el.scrollTop;
  });
  return { winY, mainY, skillScrolls };
}

function restoreArmoryScroll(container, snap) {
  if (!snap) return;
  const mainEl = container?.closest?.('main, .main-content, .content-area, #app-content');
  if (mainEl && snap.mainY) mainEl.scrollTop = snap.mainY;
  if (typeof window !== 'undefined' && snap.winY) {
    try { window.scrollTo(0, snap.winY); } catch {}
  }
  if (snap.skillScrolls) {
    container?.querySelectorAll?.('[data-skills-scroll]').forEach((el) => {
      const k = el.getAttribute('data-skills-scroll');
      if (snap.skillScrolls[k] !== undefined) el.scrollTop = snap.skillScrolls[k];
    });
  }
}

function drawPreservingArmoryState(container, ctx) {
  if (!container || !container.isConnected || !container.querySelector('[data-armory-root]')) return;
  const snap = captureArmoryScroll(container);
  draw(container, ctx);
  restoreArmoryScroll(container, snap);
}

function patchOpenModalItemFromChar(char) {
  if (!ui.modalItem || !char) return;
  const target = ui.modalItem;
  const pools = [
    ...(Array.isArray(char.equipment) ? char.equipment : []),
    ...(Array.isArray(char.arcanas) ? char.arcanas : [])
  ];
  const match = pools.find((it) =>
    (Number(target.slotPos || 0) > 0 && Number(it.slotPos || 0) === Number(target.slotPos)) ||
    (Number(target.itemId || 0) > 0 && Number(it.itemId || 0) === Number(target.itemId)) ||
    (target.itemName && it.itemName === target.itemName && target.slot === it.slot)
  );
  if (match) ui.modalItem = match;
}

function mergeHydratedCharacter(baseChar, deepChar) {
  if (!baseChar) return deepChar;
  if (!deepChar) return baseChar;
  return {
    ...baseChar,
    ...deepChar,
    skins: Array.isArray(deepChar.skins) && deepChar.skins.length > 0
      ? deepChar.skins
      : (Array.isArray(baseChar.skins) ? baseChar.skins : []),
    equipment: Array.isArray(deepChar.equipment) && deepChar.equipment.length > 0
      ? deepChar.equipment
      : (Array.isArray(baseChar.equipment) ? baseChar.equipment : []),
    arcanas: Array.isArray(deepChar.arcanas) && deepChar.arcanas.length > 0
      ? deepChar.arcanas
      : (Array.isArray(baseChar.arcanas) ? baseChar.arcanas : []),
    daevanionBoards: Array.isArray(deepChar.daevanionBoards) && deepChar.daevanionBoards.length > 0
      ? deepChar.daevanionBoards
      : (Array.isArray(baseChar.daevanionBoards) ? baseChar.daevanionBoards : [])
  };
}

function clearResonanceCacheForChar(charId) {
  if (!charId) return;
  const prefix = `${charId}:`;
  for (const key of Object.keys(ui.resonanceCache)) {
    if (key.startsWith(prefix)) delete ui.resonanceCache[key];
  }
}

function makeObservedSpecKey(char) {
  const reg = normalizeRegion(char?.region || ui.region || 'eu');
  const srv = String(char?.server || char?.serverName || char?.serverId || '').trim().toLowerCase();
  return `${reg}|${srv}|${String(char?.name || '').trim().toLowerCase()}|${String(char?.className || '').trim().toLowerCase()}`;
}

function makeKiskCharKey(char) {
  const reg = normalizeRegion(char?.region || ui.region || 'eu');
  const srv = String(char?.server || char?.serverName || char?.serverId || '').trim().toLowerCase();
  const nm = String(char?.name || '').trim().toLowerCase();
  return `${reg}|${srv}|${nm}`;
}

function toSkillBaseId(id) {
  const num = Number(id || 0);
  if (!Number.isFinite(num) || num <= 0) return 0;
  return num >= 10000000 ? Math.floor(num / 10000) * 10000 : num;
}

function buildObservedSkillLookup(observedPayload) {
  const byId = new Map();
  const byName = new Map();
  if (!observedPayload || typeof observedPayload !== 'object') return { byId, byName, totalObserved: 0 };

  const payloadSource = String(observedPayload.source || '').trim().toLowerCase();
  const entries = Array.isArray(observedPayload.skills)
    ? observedPayload.skills
    : Array.isArray(observedPayload.entries)
      ? observedPayload.entries
      : Array.isArray(observedPayload.observedSkills)
        ? observedPayload.observedSkills
        : [];

  for (const entry of entries) {
    if (!entry || typeof entry !== 'object') continue;
    const rawSlots = Array.isArray(entry.observedSpecialtySlots)
      ? entry.observedSpecialtySlots
      : Array.isArray(entry.observedSlots)
        ? entry.observedSlots
        : Array.isArray(entry.selectedSlots)
          ? entry.selectedSlots
          : Array.isArray(entry.slots)
            ? entry.slots
            : [];
    const slots = rawSlots
      .map((x) => Number(x))
      .filter((n) => Number.isFinite(n) && n >= 1 && n <= 5);
    const id = Number(entry.skillId || entry.baseSkillId || entry.skillCode || entry.id || 0);
    const baseId = toSkillBaseId(id);
    const name = String(entry.skillName || entry.name || '').trim().toLowerCase();
    const rawSource = String(entry.source || entry.evidenceSource || payloadSource || 'observed-live').trim().toLowerCase();
    const record = {
      slots: Array.from(new Set(slots)).sort((a, b) => a - b),
      casts: Number(entry.totalHits || entry.casts || entry.castCount || entry.observations || entry.count || 0),
      confidence: Number(entry.confidence || 0),
      source: rawSource,
      skillCode: Number(entry.skillCode || entry.lastSkillCode || 0),
      evidence: Array.isArray(entry.observedTraits)
        ? entry.observedTraits
        : Array.isArray(entry.evidence)
          ? entry.evidence
          : Array.isArray(entry.traits)
            ? entry.traits
            : (entry.note ? [String(entry.note)] : []),
      lastSeenUtc: entry.lastObservedUtc || entry.lastSeenUtc || entry.updatedAtUtc || ''
    };
    if (id > 0) byId.set(id, record);
    if (baseId > 0 && !byId.has(baseId)) byId.set(baseId, record);
    if (name) byName.set(name, record);
  }

  const picksMap = observedPayload.picksBySkillId || observedPayload.picks;
  if (picksMap && typeof picksMap === 'object' && !Array.isArray(picksMap)) {
    for (const [k, rawSlots] of Object.entries(picksMap)) {
      const id = Number(k);
      const baseId = toSkillBaseId(id);
      const slots = (Array.isArray(rawSlots) ? rawSlots : [])
        .map((x) => Number(x))
        .filter((n) => Number.isFinite(n) && n >= 1 && n <= 5);
      if (id > 0 && slots.length > 0) {
        const rec = {
          slots: Array.from(new Set(slots)).sort((a, b) => a - b),
          casts: 0,
          confidence: 0,
          source: payloadSource || 'observed-live',
          skillCode: 0,
          evidence: [],
          lastSeenUtc: ''
        };
        if (!byId.has(id)) byId.set(id, rec);
        if (baseId > 0 && !byId.has(baseId)) byId.set(baseId, rec);
      }
    }
  }

  return { byId, byName, totalObserved: Math.max(byId.size, byName.size, entries.length) };
}

function buildMetaSkillLookup(metaPayload) {
  const byId = new Map();
  const byName = new Map();
  if (!metaPayload || typeof metaPayload !== 'object') return { byId, byName };
  const list = Array.isArray(metaPayload.skills)
    ? metaPayload.skills
    : Array.isArray(metaPayload.picks)
      ? metaPayload.picks
      : Array.isArray(metaPayload.metaPicks)
        ? metaPayload.metaPicks
        : Array.isArray(metaPayload.topSkills)
          ? metaPayload.topSkills
          : [];
  for (const item of list) {
    if (!item || typeof item !== 'object') continue;
    const rawSlots = Array.isArray(item.topSpecialtySlots)
      ? item.topSpecialtySlots
      : Array.isArray(item.topSlots)
        ? item.topSlots
        : Array.isArray(item.recommendedSpecialtySlots)
          ? item.recommendedSpecialtySlots
          : Array.isArray(item.recommendedSlots)
            ? item.recommendedSlots
            : Array.isArray(item.selectedSlots)
              ? item.selectedSlots
              : (Number(item.slotIndex || item.slot) > 0 ? [Number(item.slotIndex || item.slot)] : []);
    const slots = rawSlots
      .map((x) => Number(x))
      .filter((n) => Number.isFinite(n) && n >= 1 && n <= 5);
    if (slots.length === 0) continue;
    const id = Number(item.skillId || item.skillCode || item.id || 0);
    const name = String(item.skillName || item.name || '').trim().toLowerCase();
    const rec = {
      slots: Array.from(new Set(slots)).sort((a, b) => a - b),
      pickRate: Number(item.pickRatePercent || item.pickRate || item.usageRate || 0),
      source: String(item.evidenceSource || item.source || 'kisk.app Meta')
    };
    if (id > 0) byId.set(id, rec);
    if (name) byName.set(name, rec);
  }
  return { byId, byName };
}

function applyObservedAndMetaSpecialtiesToChar(char, ctx) {
  if (!char || !Array.isArray(char.skills) || char.skills.length === 0) return false;
  const t = ctx?.t || ((de, en) => en);
  const obsKey = makeObservedSpecKey(char);
  const obsData = ui.observedSpecCache[obsKey];
  const metaData = ui.specialtyMetaCache[String(char.className || '').trim().toLowerCase()];

  const obsLookup = buildObservedSkillLookup(obsData);
  const metaLookup = buildMetaSkillLookup(metaData);

  let changed = false;
  for (const sk of char.skills) {
    if (!sk || typeof sk !== 'object') continue;
    if (isStigmaSkill(sk, false) || /passive/i.test(String(sk.category || ''))) continue;

    const src = String(sk.specialtySource || '').trim().toLowerCase();
    // Never overwrite official PlayNC Live flags if PlayNC returns them directly
    if (src === 'plaync') continue;

    const skId = Number(sk.id || 0);
    const skBaseId = toSkillBaseId(skId);
    const skName = String(sk.name || '').trim().toLowerCase();
    const obsMatch = (skId > 0 ? obsLookup.byId.get(skId) : null)
      || (skBaseId > 0 ? obsLookup.byId.get(skBaseId) : null)
      || (skName ? obsLookup.byName.get(skName) : null);
    const metaMatch = (skId > 0 ? metaLookup.byId.get(skId) : null)
      || (skBaseId > 0 ? metaLookup.byId.get(skBaseId) : null)
      || (skName ? metaLookup.byName.get(skName) : null);

    if (obsMatch && obsMatch.slots.length > 0) {
      const maxPicks = Math.max(1, computeUnlockedSpecialtySlots(sk, false));
      const picked = new Set(obsMatch.slots.slice(0, maxPicks));
      if (!Array.isArray(sk.specialties) || sk.specialties.length === 0) {
        sk.specialties = normalizeSkillSpecialties(sk, ctx).slots;
      }
      sk.specialties.forEach((sp) => {
        const idx = Number(sp.slotIndex);
        sp.selected = picked.has(idx) && Boolean(sp.unlocked || Number(sk.skillLevel || 1) >= Number(sp.unlockLevel || 8));
      });
      const fromKiskApi = /kisk/i.test(String(obsMatch.source || ''));
      sk.specialtySource = fromKiskApi ? 'kisk-api' : 'observed-live';
      sk._observedMeta = obsMatch;
      const evStr = obsMatch.evidence?.length ? ` (${obsMatch.evidence.slice(0, 3).join(', ')})` : '';
      const castStr = obsMatch.casts > 0 ? ` · ${obsMatch.casts}x` : '';
      sk.specialtyNote = fromKiskApi
        ? t(
            `🌐 Automatisch aus der kisk.app API-Datenbank (8-Digit Skill-Codes${castStr}${evStr}) synchronisiert.`,
            `🌐 Automatically synced from kisk.app API combat killmails (8-digit skill codes${castStr}${evStr}).`
          )
        : t(
            `📡 Automatisch aus In-Game-Kampfdaten (8-Digit Skill-Codes${castStr}${evStr}) synchronisiert — für alle sichtbar.`,
            `📡 Automatically synced from in-game combat logs (8-digit skill codes${castStr}${evStr}) — visible to everyone.`
          );
      changed = true;
    } else if (src !== 'observed-live' && src !== 'kisk-api' && src !== 'local-saved' && metaMatch && metaMatch.slots.length > 0) {
      const maxPicks = computeUnlockedSpecialtySlots(sk, false);
      if (maxPicks > 0) {
        const picked = new Set(metaMatch.slots.slice(0, maxPicks));
        if (!Array.isArray(sk.specialties) || sk.specialties.length === 0) {
          sk.specialties = normalizeSkillSpecialties(sk, ctx).slots;
        }
        sk.specialties.forEach((sp) => {
          const idx = Number(sp.slotIndex);
          sp.selected = picked.has(idx) && Boolean(sp.unlocked);
        });
        sk.specialtySource = 'kisk-meta';
        sk._observedMeta = metaMatch;
        const rateStr = metaMatch.pickRate > 0 ? ` (${Math.round(metaMatch.pickRate)}% Pick-Rate)` : '';
        sk.specialtyNote = t(
          `🌐 Community Meta Empfehlung${rateStr} — automatisch angezeigt, bis In-Game-Kampfdaten für diesen Spieler vorliegen.`,
          `🌐 Community Meta recommendation${rateStr} — automatically shown until in-game combat logs are recorded for this player.`
        );
        changed = true;
      }
    }
  }
  return changed;
}

async function enrichCharacterExternalIntel(seq, char, container, ctx) {
  if (!char || !char.name) return;
  const obsKey = makeObservedSpecKey(char);
  const kiskKey = makeKiskCharKey(char);
  const classKey = String(char.className || '').trim().toLowerCase();
  const reg = normalizeRegion(char.region || ui.region || 'eu');
  const server = String(char.server || char.serverName || '').trim();
  const name = String(char.name || '').trim();
  const className = String(char.className || '').trim();

  const tasks = [];

  if (ui.observedSpecCache[obsKey] === undefined) {
    ui.observedSpecLoading = true;
    const pObs = (ctx.api?.getObservedSpecialties
      ? ctx.api.getObservedSpecialties(name, className, reg, server)
      : fetchJson(`/api/specialties/observed?${new URLSearchParams({ name, className, region: reg, server }).toString()}`))
      .then((res) => { ui.observedSpecCache[obsKey] = res || null; })
      .catch(() => { ui.observedSpecCache[obsKey] = null; });
    tasks.push(pObs);
  }

  if (ui.kiskCharCache[kiskKey] === undefined) {
    ui.kiskCharLoading = true;
    const pKisk = (ctx.api?.getKiskCharacter
      ? ctx.api.getKiskCharacter(reg, server, name)
      : fetchJson(`/api/kisk/character?${new URLSearchParams({ region: reg, server, name }).toString()}`))
      .then((res) => { ui.kiskCharCache[kiskKey] = res || null; })
      .catch(() => { ui.kiskCharCache[kiskKey] = null; });
    tasks.push(pKisk);
  }

  if (classKey && ui.specialtyMetaCache[classKey] === undefined) {
    const pMeta = (ctx.api?.getSpecialtyMeta
      ? ctx.api.getSpecialtyMeta(className)
      : fetchJson(`/api/specialties/meta?${new URLSearchParams({ className }).toString()}`))
      .then((res) => { ui.specialtyMetaCache[classKey] = res || null; })
      .catch(() => { ui.specialtyMetaCache[classKey] = null; });
    tasks.push(pMeta);
  }

  if (tasks.length === 0) {
    if (applyObservedAndMetaSpecialtiesToChar(char, ctx) && seq === _inspectSeq && container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
    return;
  }

  await Promise.allSettled(tasks);
  if (seq !== _inspectSeq) return;

  ui.observedSpecLoading = false;
  ui.kiskCharLoading = false;

  if (ui.inspectedChar && String(ui.inspectedChar.name || '').toLowerCase() === name.toLowerCase()) {
    applyObservedAndMetaSpecialtiesToChar(ui.inspectedChar, ctx);
    if (container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
  }
}

function kiskGradeColor(grade) {
  const g = String(grade || '').toUpperCase().trim();
  if (g === 'BIS') return { text: '#fca5a5', bg: 'rgba(239,68,68,0.18)', border: 'rgba(239,68,68,0.55)' };
  if (g === 'S+' || g === 'S') return { text: '#fde047', bg: 'rgba(245,158,11,0.18)', border: 'rgba(245,158,11,0.55)' };
  if (g === 'A') return { text: '#7dd3fc', bg: 'rgba(56,189,248,0.18)', border: 'rgba(56,189,248,0.5)' };
  if (g === 'B') return { text: '#93c5fd', bg: 'rgba(96,165,250,0.16)', border: 'rgba(96,165,250,0.45)' };
  return { text: '#cbd5e1', bg: 'rgba(148,163,184,0.14)', border: 'rgba(148,163,184,0.35)' };
}

function renderKiskCharacterIntelCard(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const reg = normalizeRegion(c.region || ui.region || 'eu');
  const serverSlug = String(c.server || c.serverName || 'lumiel').trim().toLowerCase().replace(/\s+/g, '-');
  const fallbackProfileUrl = `https://kisk.app/c/${encodeURIComponent(reg)}/${encodeURIComponent(serverSlug)}/${encodeURIComponent(c.name || '')}`;
  const kiskKey = makeKiskCharKey(c);
  const intel = ui.kiskCharCache[kiskKey];
  const isLoading = ui.kiskCharLoading && intel === undefined;

  const profileUrl = String(intel?.pageUrl || intel?.profileUrl || intel?.characterUrl || fallbackProfileUrl);
  const sourceUrl = String(intel?.sourceUrl || 'https://kisk.app');
  const apiModeStr = String(intel?.apiMode || intel?.mode || '').toLowerCase();
  const sourceMode = intel?.isApiV1 || apiModeStr.includes('api-v1') || apiModeStr.includes('api_v1')
    ? 'API v1'
    : (intel?.isLive || intel?.available || intel?.found || intel?.gearScoreTier || intel?.gearGrade || intel?.gearScorePercent > 0 || intel?.pvpKills30d > 0
        ? 'Public Live'
        : t('Direktlink', 'Direct Link'));

  const gearGrade = intel?.gearScoreTier || intel?.gearGrade || intel?.grade || intel?.tier || '';
  const gearScore = Number(intel?.gearScorePercent ?? intel?.gearScore ?? intel?.score ?? 0);
  const kills = Number(intel?.pvpKills30d ?? intel?.kills ?? intel?.pvpKills ?? intel?.abyssKills ?? 0);
  const deaths = Number(intel?.pvpDeaths30d ?? intel?.deaths ?? intel?.pvpDeaths ?? 0);
  const assists = Number(intel?.pvpAssists30d ?? intel?.assists ?? 0);
  const kd = intel?.kdRatio !== undefined && intel?.kdRatio !== null
    ? Number(intel.kdRatio)
    : (kills > 0 ? (deaths > 0 ? kills / deaths : kills) : 0);
  const ap = Number(intel?.abyssPoints ?? intel?.ap ?? c.abyssRankPoints ?? 0);
  const battlesCount = Number(intel?.recentBattlesCount ?? intel?.battlesCount ?? (Array.isArray(intel?.recentBattles) ? intel.recentBattles.length : 0));
  const battleDmg = Number(intel?.battleDamage7d || 0);
  const rankLabel = intel?.rankTitle || intel?.abyssRank || (intel?.serverRank ? `#${intel.serverRank}` : '');
  const highlights = Array.isArray(intel?.gearHighlights) ? intel.gearHighlights.filter(Boolean).slice(0, 2) : [];
  const gc = kiskGradeColor(gearGrade);

  const hasLiveStats = Boolean(gearGrade || gearScore > 0 || kills > 0 || deaths > 0 || assists > 0 || battleDmg > 0 || battlesCount > 0 || rankLabel || highlights.length > 0);

  return `
    <div class="card armory-kisk-strip" style="padding:12px 14px;border-color:rgba(129,140,248,0.34);background:linear-gradient(135deg, rgba(30,27,75,0.42), rgba(11,16,30,0.92));display:flex;flex-direction:column;justify-content:space-between;gap:8px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          <span style="font-size:0.7em;text-transform:uppercase;letter-spacing:0.08em;color:#a5b4fc;font-weight:800;">🌐 kisk.app Gear & PvP Intel</span>
          <span class="badge" style="font-size:0.62em;padding:1px 6px;background:rgba(129,140,248,0.16);color:#c7d2fe;border:1px solid rgba(129,140,248,0.4);">${esc(sourceMode)}</span>
        </div>
        <a href="${esc(sourceUrl)}" target="_blank" rel="noopener noreferrer"
          style="font-size:0.71em;color:#93c5fd;text-decoration:none;font-weight:600;display:inline-flex;align-items:center;gap:4px;"
          title="https://kisk.app">
          Data from kisk.app ↗
        </a>
      </div>

      ${isLoading
        ? `<div style="display:flex;align-items:center;gap:8px;font-size:0.78em;color:var(--text-secondary);">
            <span class="legion-spinner" style="width:13px;height:13px;border-width:2px;"></span>
            <span>${t('Lade kisk.app Gear-Score & PvP-Historie…', 'Fetching kisk.app gear score & PvP history…')}</span>
          </div>`
        : hasLiveStats
          ? `<div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
              <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                ${(gearGrade || gearScore > 0) ? `
                  <span class="badge mono" style="background:${gc.bg};color:${gc.text};border:1px solid ${gc.border};font-size:0.75em;padding:3px 8px;">
                    ${gearGrade ? `<strong>${esc(gearGrade)}</strong>` : 'Gear'}${gearScore > 0 ? ` ${Math.round(gearScore)}%` : ''}
                  </span>` : ''}
                ${(kills > 0 || deaths > 0 || assists > 0) ? `
                  <span class="pill mono" style="font-size:0.72em;padding:2px 8px;border-color:rgba(248,113,113,0.35);" title="${t('30-Tage PvP (Kills/Tode/Assists)', '30d PvP (Kills/Deaths/Assists)')}">
                    ⚔ <strong style="color:#4ade80;">${fmtNum(ctx, kills)}</strong>/<span style="color:#f87171;">${fmtNum(ctx, deaths)}</span>${assists > 0 ? `/<span style="color:#7dd3fc;">${fmtNum(ctx, assists)}</span>` : ''}${kd > 0 ? ` · <strong style="color:#fde047;">${kd.toFixed(2)} K/D</strong>` : ''}
                  </span>` : ''}
                ${battleDmg > 0 ? `<span class="pill mono" style="font-size:0.72em;padding:2px 8px;color:#fbbf24;">🔥 ${fmtNum(ctx, battleDmg)} 7d Dmg</span>` : ''}
                ${battlesCount > 0 ? `<span class="pill mono" style="font-size:0.72em;padding:2px 8px;">🛡 ${battlesCount} ${t('Schlachten', 'Battles')}</span>` : ''}
                ${rankLabel ? `<span class="pill" style="font-size:0.72em;padding:2px 8px;color:#c4b5fd;">🏆 ${esc(rankLabel)}</span>` : ''}
                ${highlights.map((h) => `<span class="pill" style="font-size:0.7em;padding:2px 7px;color:#cbd5e1;">✦ ${esc(h)}</span>`).join('')}
                ${ap > 0 && !kills ? `<span class="pill mono" style="font-size:0.72em;padding:2px 8px;color:#7dd3fc;">${fmtNum(ctx, ap)} AP</span>` : ''}
              </div>
              <a href="${esc(profileUrl)}" target="_blank" rel="noopener noreferrer" class="btn btn-xs btn-ghost" style="border:1px solid rgba(129,140,248,0.42);color:#c7d2fe;text-decoration:none;">
                ${t('Auf kisk.app öffnen ↗', 'Open on kisk.app ↗')}
              </a>
            </div>`
          : `<div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
              <span style="font-size:0.75em;color:var(--text-secondary);">
                ${t('Noch kein öffentlicher kisk.app Killmail/Gear-Eintrag gefunden (optionales API-Token in Einstellungen).', 'No public kisk.app killmail/gear snapshot yet (optional API token available in Settings).')}
              </span>
              <a href="${esc(profileUrl)}" target="_blank" rel="noopener noreferrer" class="btn btn-xs btn-ghost" style="border:1px solid rgba(129,140,248,0.42);color:#c7d2fe;text-decoration:none;flex-shrink:0;">
                ${t('kisk.app Profil ↗', 'kisk.app Profile ↗')}
              </a>
            </div>`}
    </div>
  `;
}

async function hydrateCharacterDeep(seq, id, region, serverId, container, ctx, { fallbackName = '' } = {}) {
  ui.deepHydrating = true;
  ui.deepWarning = null;
  if (container?.querySelector?.('[data-armory-root]')) {
    drawPreservingArmoryState(container, ctx);
  }
  try {
    const deepRes = await fetchCharacterDetail(id, region, serverId, ui.live, ctx, { deep: true, fallbackName });
    if (seq !== _inspectSeq) return;
    if (deepRes?.character && !isDemoCharacter(deepRes.character)) {
      const merged = mergeHydratedCharacter(ui.inspectedChar, deepRes.character);
      ui.inspectedChar = merged;
      ui.compareDetails[merged.id] = merged;
      ui.inspectedSource = deepRes.source || ui.inspectedSource || 'plaync';
      if (deepRes.warning) {
        ui.deepWarning = deepRes.warning;
      } else {
        ui.inspectedWarning = null;
        ui.deepWarning = null;
      }
      clearResonanceCacheForChar(merged.id);
      applyObservedAndMetaSpecialtiesToChar(merged, ctx);
      patchOpenModalItemFromChar(merged);
    } else if (deepRes?.warning) {
      ui.deepWarning = deepRes.warning;
    }
  } catch (err) {
    if (seq !== _inspectSeq) return;
    ui.deepWarning = err?.message || ctx.t('Deep-Details konnten nicht nachgeladen werden.', 'Failed to hydrate deep item details.');
  } finally {
    if (seq === _inspectSeq) {
      ui.deepHydrating = false;
      if (container?.querySelector?.('[data-armory-root]')) {
        drawPreservingArmoryState(container, ctx);
      }
    }
  }
}

async function inspectCharacter(id, region, serverId, container, ctx, { silentLoading = false, deepOnly = false, fallbackName = '' } = {}) {
  if (!id && !fallbackName) return;
  const seq = ++_inspectSeq;
  const reg = normalizeRegion(region || ui.region || 'eu');
  const sid = serverId ? String(serverId) : '';
  const cleanFallbackName = String(fallbackName || '').trim();
  const effectiveId = String(id || cleanFallbackName);
  ui.lastInspectTarget = { id: effectiveId, region: reg, serverId: sid, name: cleanFallbackName };
  ui.inspectError = null;
  ui.deepWarning = null;

  if (deepOnly && ui.inspectedChar && String(ui.inspectedChar.id) === effectiveId) {
    await hydrateCharacterDeep(seq, effectiveId, reg, sid, container, ctx, { fallbackName: ui.inspectedChar.name || cleanFallbackName });
    return;
  }

  if (!silentLoading) {
    ui.inspectLoading = true;
    ui.deepHydrating = false;
    draw(container, ctx);
  }

  let fastLoaded = false;
  try {
    // Phase 1: Instant Fast Load (deep=false -> renders full Armory immediately <0.5s!)
    const fastRes = await fetchCharacterDetail(effectiveId, reg, sid, ui.live, ctx, { deep: false, fallbackName: cleanFallbackName });
    if (seq !== _inspectSeq) return;

    ui.inspectedSource = fastRes?.source || 'plaync';
    ui.inspectedWarning = fastRes?.warning || null;

    if (fastRes?.character && !isDemoCharacter(fastRes.character)) {
      const incoming = fastRes.character;
      const sameChar = Boolean(
        ui.inspectedChar && (
          (ui.inspectedChar.id && incoming.id && String(ui.inspectedChar.id) === String(incoming.id)) ||
          (ui.inspectedChar.name && incoming.name && ui.inspectedChar.name.toLowerCase() === incoming.name.toLowerCase() && Number(ui.inspectedChar.serverId || 0) === Number(incoming.serverId || 0))
        )
      );
      ui.inspectedChar = sameChar ? mergeHydratedCharacter(ui.inspectedChar, incoming) : incoming;
      ui.compareDetails[incoming.id] = ui.inspectedChar;
      if (!sameChar) {
        ui.selectedBoardId = null;
        ui.selectedNodeId = null;
        ui.boardAutoFitKey = '';
        ui.boardUserAdjusted = false;
        ui.expandedSkillKey = null;
        ui.expandedPieces = new Set();
        ui.modalItem = null;
      }
      ui.searchOpen = false;
      fastLoaded = true;
    } else if (fastRes?.warning || fastRes?.error) {
      ui.inspectError = {
        message: fastRes.warning || fastRes.error,
        isRateLimit: isRateLimitMessage(fastRes.warning || fastRes.error, 0),
        target: ui.lastInspectTarget
      };
    }
  } catch (err) {
    if (seq !== _inspectSeq) return;
    const msg = err?.message || ctx.t('Charakter konnte nicht geladen werden', 'Character load failed');
    ui.inspectError = {
      message: msg,
      isRateLimit: isRateLimitMessage(msg, err?.status),
      target: ui.lastInspectTarget
    };
    if (!silentLoading) {
      ctx.notify?.(msg, 'error');
    }
  } finally {
    if (seq === _inspectSeq) {
      ui.inspectLoading = false;
      if (container.querySelector('[data-armory-root]')) {
        if (silentLoading) drawPreservingArmoryState(container, ctx);
        else draw(container, ctx);
      }
    }
  }

  // Phase 2: Asynchronous Background Deep Hydration (deep=true -> patches Tooltips, Soul Binding & Arcanas in place!)
  if (fastLoaded && seq === _inspectSeq) {
    const c = ui.inspectedChar;
    const targetId = c?.id || effectiveId;
    const targetReg = normalizeRegion(c?.region || reg);
    const targetSid = c?.serverId ? String(c.serverId) : sid;
    const targetName = c?.name || cleanFallbackName;
    // Fire without blocking caller so UI is immediately interactive
    hydrateCharacterDeep(seq, targetId, targetReg, targetSid, container, ctx, { fallbackName: targetName });
    // Fire non-blocking external enrichment (Npcap Observed Specialties + kisk.app Character Intel)
    enrichCharacterExternalIntel(seq, c, container, ctx);
    // Fire non-blocking silent background Legion discovery scan if Auto-Scan is enabled (default ON)
    if (c?.legion && isLegionAutoScanEnabled(ctx)) {
      triggerSilentBackgroundLegionScan(c, container, ctx);
    }
  }
}

async function runSearch(container, ctx) {
  ui.searchLoading = true;
  ui.searchOpen = true;
  draw(container, ctx);
  try {
    const res = ctx.api?.searchArmory
      ? await ctx.api.searchArmory(ui.keyword || '', ui.region || 'eu', ui.serverId || '', Boolean(ui.live))
      : await fetchJson(`/api/armory/search?${new URLSearchParams({
          keyword: ui.keyword || '',
          region: ui.region || 'eu',
          serverId: ui.serverId || '',
          live: String(Boolean(ui.live)),
          lang: getPlayNcLang()
        }).toString()}`);
    ui.searchSource = res?.source || 'plaync';
    ui.searchWarning = res?.warning || null;
    ui.results = Array.isArray(res?.results) ? res.results.filter((ch) => !isDemoCharacter(ch)) : [];
  } catch (err) {
    ui.searchWarning = err?.message || ctx.t('Suche fehlgeschlagen', 'Search failed');
    ui.results = [];
  } finally {
    ui.searchLoading = false;
    if (container.querySelector('[data-armory-root]')) draw(container, ctx);
  }
}

async function loadDaevanionBoard(boardId, container, ctx) {
  const c = ui.inspectedChar;
  if (!c || !boardId) return;
  ui.selectedBoardId = Number(boardId);
  ui.selectedNodeId = null;
  ui.boardAutoFitKey = '';
  ui.boardUserAdjusted = false;
  const cacheKey = `${c.id}:${boardId}:${getPlayNcLang()}`;
  if (ui.boardCache[cacheKey]) {
    draw(container, ctx);
    return;
  }
  ui.boardLoading = true;
  draw(container, ctx);
  try {
    const reg = normalizeRegion(c.region || ui.region || 'eu');
    const data = ctx.api?.getDaevanionBoard
      ? await ctx.api.getDaevanionBoard({ id: c.id, region: reg, serverId: c.serverId || '', boardId })
      : await fetchJson(`/api/armory/daevanion?${new URLSearchParams({
          id: String(c.id),
          region: reg,
          serverId: String(c.serverId || ''),
          boardId: String(boardId),
          lang: getPlayNcLang()
        }).toString()}`);
    if (data) {
      ui.boardCache[cacheKey] = data;
    }
  } catch (err) {
    ctx.notify?.(err?.message || ctx.t('Daevanion-Board konnte nicht geladen werden', 'Daevanion board load failed'), 'warn');
  } finally {
    ui.boardLoading = false;
    if (container.querySelector('[data-armory-root]')) draw(container, ctx);
  }
}

async function loadSoulBindingMode(mode, container, ctx) {
  ui.resonanceMode = mode;
  const c = ui.inspectedChar;
  if (!c) {
    draw(container, ctx);
    return;
  }
  const existing = mode === 'pvp' ? c.resonancePvp : c.resonancePve;
  const cacheKey = `${c.id}:${mode}:${getPlayNcLang()}`;
  if (existing || ui.resonanceCache[cacheKey]) {
    draw(container, ctx);
    return;
  }
  draw(container, ctx);
  try {
    const reg = normalizeRegion(c.region || ui.region || 'eu');
    const report = ctx.api?.getResonance
      ? await ctx.api.getResonance({ id: c.id, region: reg, serverId: c.serverId || '', mode })
      : await fetchJson(`/api/armory/resonance?${new URLSearchParams({
          id: String(c.id),
          region: reg,
          serverId: String(c.serverId || ''),
          mode,
          lang: getPlayNcLang()
        }).toString()}`);
    if (report) {
      ui.resonanceCache[cacheKey] = report;
      if (container.querySelector('[data-armory-root]')) draw(container, ctx);
    }
  } catch {
    // fallback handled in renderer
  }
}

function isClashRunePiece(piece) {
  if (!piece) return false;
  if (piece.isRerollable === false) return true;
  if (String(piece.upgradeType || '').toLowerCase() === 'enchantonly') return true;
  const pos = Number(piece.slotPos || 0);
  if (pos === 23 || pos === 24) return true;
  const slot = String(piece.slot || '').toLowerCase();
  if (slot === 'rune1' || slot === 'rune2' || slot.includes('rune')) return true;
  const name = String(piece.itemName || '').toLowerCase();
  if (name.includes('clash rune') || name.includes('kampfrune')) return true;
  return pos >= 20 && name.includes('rune');
}

function getSoulBindingReport(c, mode, ctx) {
  if (!c) return null;
  const t = ctx.t || ((de, en) => en);
  const cacheKey = `${c.id}:${mode}:${getPlayNcLang()}`;
  if (ui.resonanceCache[cacheKey]) return ui.resonanceCache[cacheKey];
  const direct = mode === 'pvp' ? c.resonancePvp : c.resonancePve;
  if (direct && Array.isArray(direct.pieces) && direct.pieces.length > 0) return direct;

  const eq = Array.isArray(c.equipment) ? c.equipment : [];
  if (!eq.length) return direct || null;
  const pieces = eq.map((e) => {
    const r = strictRarity(e.rarity);
    const isRune = isClashRunePiece(e);
    if (isRune) {
      const ench = Number(e.enchantLevel || 0);
      const maxEnch = 15;
      const score = Math.max(20, Math.min(99, Math.round(35 + (Math.min(ench, maxEnch) / maxEnch) * 60)));
      const tierInfo = tierStyle(score);
      const stars = score >= 90 ? 5 : score >= 75 ? 4 : score >= 60 ? 3 : score >= 40 ? 2 : 1;
      return {
        slot: e.slot,
        slotPos: e.slotPos,
        itemName: e.itemName,
        rarity: r.label,
        iconUrl: e.iconUrl,
        enchantLevel: ench,
        exceedLevel: e.exceedLevel || 0,
        score,
        tier: tierInfo.label,
        stars,
        isRerollable: false,
        upgradeType: ench >= maxEnch ? 'Optimal' : 'EnchantOnly',
        currentLines: [t('Nur verstärkbar (nicht umrollbar)', 'Enchant-only Rune (not rerollable)')],
        idealLines: [],
        recommendation: ench >= maxEnch
          ? t(`Optimal — Clash Rune ist maximal verstärkt (+${ench}).`, `Optimal — Clash Rune is max enchanted (+${ench}).`)
          : t(`Nur verstärkbar (+${ench} → +${maxEnch}) — nicht umrollbar.`, `Enchant Only (+${ench} → +${maxEnch}) — not rerollable.`)
      };
    }
    const base = r.label === 'Heroic' ? 58 : r.label === 'Unique' ? 48 : 34;
    const bonus = Math.min(22, (Number(e.enchantLevel || 0) * 1.1) + (Number(e.exceedLevel || 0) * 3.5));
    const subBonus = Math.min(20, (Array.isArray(e.bonusStats) ? e.bonusStats.length : 0) * 5);
    const score = Math.max(15, Math.min(99, Math.round(base + bonus + subBonus)));
    const tierInfo = tierStyle(score);
    const stars = score >= 90 ? 5 : score >= 75 ? 4 : score >= 60 ? 3 : score >= 40 ? 2 : 1;
    return {
      slot: e.slot,
      slotPos: e.slotPos,
      itemName: e.itemName,
      rarity: r.label,
      iconUrl: e.iconUrl,
      enchantLevel: e.enchantLevel || 0,
      exceedLevel: e.exceedLevel || 0,
      score,
      tier: tierInfo.label,
      stars,
      upgradeType: score < 70 ? 'SoulBindReroll' : 'Optimal',
      currentLines: Array.isArray(e.bonusStats) ? e.bonusStats : [],
      idealLines: mode === 'pvp'
        ? ['PvP Damage', 'Critical Hit', 'Accuracy', 'Combat Speed']
        : ['Damage Boost', 'Combat Speed', 'Weapon Damage Boost', 'Multi-Hit Chance'],
      recommendation: score < 70
        ? t('Soul Binding Sub-Stats rerollen', 'Reroll Soul Binding sub-stats')
        : t('Starker Roll – Enchant/Exceed pushen', 'Strong roll — push Enchant/Exceed')
    };
  });
  const overallScore = Math.round(pieces.reduce((s, p) => s + p.score, 0) / pieces.length);
  const potentialScore = Math.min(99, overallScore + 12);
  const tier = tierStyle(overallScore).label;
  const upgradePriority = [...pieces]
    .filter((p) => !isClashRunePiece(p))
    .sort((a, b) => a.score - b.score)
    .slice(0, 3);
  return {
    mode,
    className: c.className,
    overallScore,
    potentialScore,
    tier,
    pieces,
    upgradePriority,
    arcanaAdvice: [],
    statRerollGuide: []
  };
}

function renderLegionBadge(legionName, { compact = false, serverId = '', serverName = '', region = '', faction = '' } = {}) {
  const clean = String(legionName || '').trim();
  if (!clean) return '';
  const lKey = makeLegionKey(clean, serverId, region || ui.region || 'eu');
  const bgState = _bgLegionScanState.get(lKey);
  const countChip = !compact && bgState?.memberCount > 0
    ? `<span class="mono" style="font-size:0.84em;opacity:0.86;padding:0 4px;border-radius:999px;background:rgba(56,189,248,0.16);color:#bae6fd;">${bgState.memberCount}</span>`
    : '';
  const liveDot = !compact && bgState?.running
    ? `<span class="legion-spinner" style="width:9px;height:9px;border-width:1.6px;" title="Background scan active"></span>`
    : '';
  return `
    <button type="button"
      class="legion-badge-btn${compact ? ' is-compact' : ''}"
      data-open-legion="${esc(clean)}"
      data-legion-server-id="${esc(serverId || '')}"
      data-legion-server-name="${esc(serverName || '')}"
      data-legion-region="${esc(region || '')}"
      data-legion-faction="${esc(faction || '')}"
      title="${esc(clean)} — Legion Roster">
      <span class="legion-badge-sword">⚔</span>
      <span>${esc(clean)}</span>
      ${countChip}
      ${liveDot}
      <span class="legion-badge-arrow">↗</span>
    </button>`;
}

function parseBatchMemberNames(raw) {
  const tokens = String(raw || '')
    .split(/[\r\n,;\t]+/)
    .map((s) => s.trim())
    .filter((s) => s.length >= 2);
  const seen = new Set();
  const out = [];
  for (const name of tokens) {
    const key = name.toLowerCase();
    if (!seen.has(key)) {
      seen.add(key);
      out.push(name);
    }
  }
  return out.slice(0, 60);
}

function legionSourceMeta(source, t) {
  const s = String(source || '').trim().toLowerCase();
  if (!s || s === 'armory' || s.includes('armory') || s.includes('plaync')) {
    return { label: 'Armory', bg: 'rgba(56,189,248,0.16)', color: '#7dd3fc', border: 'rgba(56,189,248,0.45)' };
  }
  if (s.includes('npcap') || s.includes('harvest') || s.includes('auto') || s.includes('3645') || s.includes('social')) {
    return { label: t('Npcap', 'Npcap'), bg: 'rgba(34,197,94,0.16)', color: '#4ade80', border: 'rgba(34,197,94,0.45)' };
  }
  if (s.includes('batch') || s.includes('import')) {
    return { label: t('Batch', 'Batch'), bg: 'rgba(129,140,248,0.16)', color: '#c7d2fe', border: 'rgba(129,140,248,0.42)' };
  }
  if (s.includes('manual') || s.includes('add')) {
    return { label: t('Manuell', 'Manual'), bg: 'rgba(245,158,11,0.15)', color: '#fbbf24', border: 'rgba(245,158,11,0.42)' };
  }
  if (s.includes('roster') || s.includes('pin') || s.includes('account')) {
    return { label: t('Roster', 'Roster'), bg: 'rgba(168,85,247,0.16)', color: '#d8b4fe', border: 'rgba(168,85,247,0.45)' };
  }
  return { label: 'Armory', bg: 'rgba(56,189,248,0.16)', color: '#7dd3fc', border: 'rgba(56,189,248,0.45)' };
}

function makeLegionKey(name, serverId, region) {
  return `${normalizeRegion(region || 'eu')}:${Number(serverId || 0)}:${String(name || '').trim().toLowerCase()}`;
}

function stopLegionDiscoveryPolling() {
  if (_legionPollTimer !== null) {
    clearInterval(_legionPollTimer);
    _legionPollTimer = null;
  }
  _legionPollInFlight = false;
}

function closeLegionModal(container, ctx, { redraw = true } = {}) {
  _legionSessionId += 1;
  stopLegionDiscoveryPolling();
  ui.legionModal.open = false;
  ui.legionModal.loading = false;
  ui.legionModal.discovering = false;
  ui.legionModal.refreshing = false;
  ui.legionModal.stopping = false;
  if (redraw && container && ctx && container.querySelector('[data-armory-root]')) {
    draw(container, ctx);
  }
}

function isLegionAutoScanEnabled(ctx) {
  const s = ctx?.state?.settings;
  if (!s || typeof s !== 'object') return true;
  if (typeof s.autoScanLegionOnArmory === 'boolean') return s.autoScanLegionOnArmory;
  if (typeof s.legionAutoScan === 'boolean') return s.legionAutoScan;
  return true;
}

function stopBackgroundLegionPoll() {
  if (_bgLegionPollTimer !== null) {
    clearInterval(_bgLegionPollTimer);
    _bgLegionPollTimer = null;
  }
}

async function triggerSilentBackgroundLegionScan(c, container, ctx, { force = false } = {}) {
  const legionName = String(c?.legion || '').trim();
  if (!legionName || !isLegionAutoScanEnabled(ctx)) return;
  const reg = normalizeRegion(c?.region || ui.region || 'eu');
  const srvId = Number(c?.serverId || 0);
  const key = makeLegionKey(legionName, srvId, reg);
  const now = Date.now();
  const prev = _bgLegionScanState.get(key);
  const lastDone = _legionLastCompletedAt.get(key) || 0;

  if (!force && ((now - lastDone) < LEGION_DISCOVERY_COOLDOWN_MS || (prev?.running && (now - (prev.startedAt || 0)) < LEGION_DISCOVERY_COOLDOWN_MS))) {
    // Still quietly refresh cached member count once if we don't have it yet
    if (!prev?.memberCount) {
      try {
        const roster = await fetchLegionRosterRaw(legionName, srvId || '', reg, ctx);
        const cnt = Number(roster?.memberCount || roster?.members?.length || 0);
        if (cnt > 0) {
          _bgLegionScanState.set(key, { ...(prev || {}), running: false, memberCount: cnt, updatedAt: Date.now() });
          if (container?.isConnected && container.querySelector('[data-armory-root]') && !ui.legionModal.open) {
            drawPreservingArmoryState(container, ctx);
          }
        }
      } catch {}
    }
    return;
  }

  _bgLegionScanState.set(key, { running: true, startedAt: now, memberCount: prev?.memberCount || 0 });
  if (container?.isConnected && container.querySelector('[data-armory-root]') && !ui.legionModal.open) {
    drawPreservingArmoryState(container, ctx);
  }

  const payload = {
    legionName,
    serverId: srvId,
    region: reg,
    faction: String(c?.faction || '').trim(),
    deepScan: false,
    background: true
  };

  try {
    const status = ctx.api?.startLegionDiscovery
      ? await ctx.api.startLegionDiscovery(payload)
      : ctx.api?.discoverLegion
        ? await ctx.api.discoverLegion(payload)
        : await fetchJson('/api/armory/legion/discover', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
          });

    const found = Number(status?.roster?.memberCount || status?.roster?.members?.length || status?.foundCount || prev?.memberCount || 0);
    const stillRunning = Boolean(status?.running);
    _bgLegionScanState.set(key, { running: stillRunning, startedAt: now, memberCount: found });
    if (!stillRunning && (status?.stage === 'completed' || status?.completedAtUtc)) {
      _legionLastCompletedAt.set(key, Date.now());
    }
    if (container?.isConnected && container.querySelector('[data-armory-root]') && !ui.legionModal.open) {
      drawPreservingArmoryState(container, ctx);
    }

    if (stillRunning) {
      stopBackgroundLegionPoll();
      let polls = 0;
      _bgLegionPollTimer = setInterval(async () => {
        polls += 1;
        if (polls > 25 || !container?.isConnected || !container.querySelector('[data-armory-root]')) {
          stopBackgroundLegionPoll();
          return;
        }
        try {
          const st = await fetchLegionDiscoveryStatusRaw(legionName, srvId, reg, ctx);
          const cnt = Number(st?.roster?.memberCount || st?.roster?.members?.length || st?.foundCount || _bgLegionScanState.get(key)?.memberCount || 0);
          const running = Boolean(st?.running);
          _bgLegionScanState.set(key, { running, startedAt: now, memberCount: cnt });
          if (!running) {
            stopBackgroundLegionPoll();
            if (st?.stage === 'completed' || st?.completedAtUtc) {
              _legionLastCompletedAt.set(key, Date.now());
            }
          }
          if (!ui.legionModal.open && container?.isConnected && container.querySelector('[data-armory-root]')) {
            drawPreservingArmoryState(container, ctx);
          }
        } catch {
          stopBackgroundLegionPoll();
        }
      }, 3500);
    }
  } catch {
    _bgLegionScanState.set(key, { running: false, startedAt: now, memberCount: prev?.memberCount || 0 });
    if (container?.isConnected && container.querySelector('[data-armory-root]') && !ui.legionModal.open) {
      drawPreservingArmoryState(container, ctx);
    }
  }
}

export function cleanupArmory() {
  _legionSessionId += 1;
  stopLegionDiscoveryPolling();
  stopBackgroundLegionPoll();
}

function drawPreservingLegionFocus(container, ctx) {
  if (!container || !container.isConnected || !container.querySelector('[data-armory-root]')) return;
  const active = document.activeElement;
  let focusSelector = null;
  let selStart = null;
  let selEnd = null;
  if (active && container.contains(active)) {
    for (const attr of ['data-legion-search', 'data-legion-add-input', 'data-legion-batch-textarea']) {
      if (active.hasAttribute(attr)) {
        focusSelector = `[${attr}]`;
        try {
          selStart = active.selectionStart;
          selEnd = active.selectionEnd;
        } catch {}
        break;
      }
    }
  }
  const bodyScroll = container.querySelector('.legion-modal-body')?.scrollTop || 0;
  const tableScroll = container.querySelector('.legion-roster-table-wrap')?.scrollTop || 0;

  draw(container, ctx);

  const newBody = container.querySelector('.legion-modal-body');
  if (newBody) newBody.scrollTop = bodyScroll;
  const newTable = container.querySelector('.legion-roster-table-wrap');
  if (newTable) newTable.scrollTop = tableScroll;

  if (focusSelector) {
    const el = container.querySelector(focusSelector);
    if (el) {
      try { el.focus({ preventScroll: true }); } catch { el.focus(); }
      if (selStart !== null && selEnd !== null) {
        try { el.setSelectionRange(selStart, selEnd); } catch {}
      }
    }
  }
}

function applyLegionDiscoveryStatus(status, initialKey) {
  if (!status || typeof status !== 'object') return;
  const lm = ui.legionModal;
  lm.discovery = status;
  lm.discovering = Boolean(status.running);
  if (status.serverName) lm.serverName = status.serverName;
  if (Number(status.serverId || 0) > 0) lm.serverId = Number(status.serverId);
  if (status.region) lm.region = normalizeRegion(status.region);
  if (status.faction) lm.faction = status.faction;
  if (status.roster && typeof status.roster === 'object') {
    lm.data = status.roster;
    if (status.roster.serverName) lm.serverName = status.roster.serverName;
    if (Number(status.roster.serverId || 0) > 0) lm.serverId = Number(status.roster.serverId);
    if (status.roster.faction) lm.faction = status.roster.faction;
  }
  if (!status.running) {
    lm.discovering = false;
    lm.refreshing = false;
    if (status.stage === 'error' && status.message) {
      lm.error = status.message;
    } else if (status.stage === 'completed' || status.completedAtUtc) {
      const now = Date.now();
      const resolvedKey = makeLegionKey(lm.legionName, lm.serverId, lm.region);
      _legionLastCompletedAt.set(resolvedKey, now);
      if (initialKey) _legionLastCompletedAt.set(initialKey, now);
    }
  }
}

async function fetchLegionDiscoveryStatusRaw(name, serverId, region, ctx) {
  if (ctx.api?.getLegionDiscoveryStatus) {
    return await ctx.api.getLegionDiscoveryStatus(name, serverId || '', region);
  }
  return await fetchJson(`/api/armory/legion/discover/status?${new URLSearchParams({
    name,
    serverId: String(serverId || ''),
    region
  }).toString()}`);
}

async function fetchLegionRosterRaw(name, serverId, region, ctx) {
  if (ctx.api?.getLegion) {
    return await ctx.api.getLegion(name, serverId || '', region);
  }
  return await fetchJson(`/api/armory/legion?${new URLSearchParams({
    name,
    serverId: String(serverId || ''),
    region
  }).toString()}`);
}

function startLegionDiscoveryPolling(sessionId, initialKey, container, ctx, { notifyOnComplete = false } = {}) {
  stopLegionDiscoveryPolling();
  const t = ctx.t || ((de, en) => en);

  _legionPollTimer = setInterval(async () => {
    const lm = ui.legionModal;
    if (sessionId !== _legionSessionId || !lm.open || !container || !container.isConnected || !container.querySelector('[data-armory-root]')) {
      stopLegionDiscoveryPolling();
      return;
    }
    if (_legionPollInFlight) return;
    _legionPollInFlight = true;

    try {
      const status = await fetchLegionDiscoveryStatusRaw(lm.legionName, lm.serverId, lm.region, ctx);
      if (sessionId !== _legionSessionId || !lm.open || !container.isConnected || !container.querySelector('[data-armory-root]')) {
        stopLegionDiscoveryPolling();
        return;
      }

      applyLegionDiscoveryStatus(status, initialKey);

      if (!status?.running) {
        stopLegionDiscoveryPolling();
        if (!status?.roster) {
          try {
            const roster = await fetchLegionRosterRaw(lm.legionName, lm.serverId, lm.region, ctx);
            if (roster && sessionId === _legionSessionId && lm.open) {
              lm.data = roster;
            }
          } catch {}
        }
        const totalFound = Number(status?.roster?.memberCount || lm.data?.members?.length || status?.foundCount || 0);
        const added = Number(status?.newMembersAdded || 0);
        if (status?.stage !== 'error' && (notifyOnComplete || added > 0)) {
          ctx.notify?.(
            added > 0
              ? t(`🔄 ${lm.legionName}: ${totalFound} Mitglieder geladen (+${added} neu über PlayNC Armory)!`, `🔄 ${lm.legionName}: ${totalFound} members loaded (+${added} new via PlayNC Armory)!`)
              : t(`🔄 Alle ${totalFound} Mitglieder von ${lm.legionName} über PlayNC Armory aktualisiert!`, `🔄 Refreshed all ${totalFound} ${lm.legionName} members via PlayNC Armory!`),
            'success',
            3400
          );
        }
      }

      drawPreservingLegionFocus(container, ctx);
    } catch {
      // keep polling transiently unless modal closed
    } finally {
      _legionPollInFlight = false;
    }
  }, 900);
}

async function triggerLegionDiscovery(sessionId, initialKey, container, ctx, { notifyOnComplete = false } = {}) {
  const t = ctx.t || ((de, en) => en);
  const lm = ui.legionModal;
  const payload = {
    legionName: lm.legionName,
    serverId: Number(lm.serverId || 0),
    region: lm.region,
    faction: lm.faction || '',
    deepScan: true
  };

  try {
    const status = ctx.api?.discoverLegion
      ? await ctx.api.discoverLegion(payload)
      : await fetchJson('/api/armory/legion/discover', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });

    if (sessionId !== _legionSessionId || !lm.open) return;
    applyLegionDiscoveryStatus(status, initialKey);
    drawPreservingLegionFocus(container, ctx);

    if (status?.running) {
      startLegionDiscoveryPolling(sessionId, initialKey, container, ctx, { notifyOnComplete });
    } else {
      stopLegionDiscoveryPolling();
      const totalFound = Number(status?.roster?.memberCount || lm.data?.members?.length || status?.foundCount || 0);
      const added = Number(status?.newMembersAdded || 0);
      if (notifyOnComplete && status?.stage !== 'error') {
        ctx.notify?.(
          added > 0
            ? t(`🔄 ${lm.legionName}: ${totalFound} Mitglieder geladen (+${added} neu)!`, `🔄 ${lm.legionName}: ${totalFound} members loaded (+${added} new)!`)
            : t(`🔄 Alle ${totalFound} Mitglieder von ${lm.legionName} aktualisiert!`, `🔄 Refreshed all ${totalFound} ${lm.legionName} members!`),
          'success',
          3200
        );
      }
    }
  } catch (err) {
    if (sessionId !== _legionSessionId || !lm.open) return;
    lm.discovering = false;
    lm.refreshing = false;
    if (notifyOnComplete) {
      ctx.notify?.(err?.message || t('Armory-Suche fehlgeschlagen.', 'Armory discovery failed.'), 'error');
    }
    drawPreservingLegionFocus(container, ctx);
  }
}

function normalizeClassBreakdown(roster) {
  const members = Array.isArray(roster?.members) ? roster.members : [];
  const rawMap = roster?.classBreakdown && typeof roster.classBreakdown === 'object' ? roster.classBreakdown : null;
  const counts = new Map();
  if (rawMap && Object.keys(rawMap).length > 0) {
    for (const [k, v] of Object.entries(rawMap)) {
      const n = Number(v || 0);
      if (k && n > 0) counts.set(k, n);
    }
  } else {
    for (const m of members) {
      const cls = String(m.className || 'Unknown').trim() || 'Unknown';
      counts.set(cls, (counts.get(cls) || 0) + 1);
    }
  }
  const total = Math.max(1, Array.from(counts.values()).reduce((a, b) => a + b, 0));
  return Array.from(counts.entries())
    .map(([className, count]) => ({ className, count, pct: (count / total) * 100 }))
    .sort((a, b) => b.count - a.count || a.className.localeCompare(b.className));
}

async function openLegionModal(opts, container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const lm = ui.legionModal;
  const cleanName = String(opts?.legionName || opts?.name || '').trim();
  if (!cleanName) return;

  _legionSessionId += 1;
  const sessionId = _legionSessionId;
  stopLegionDiscoveryPolling();

  const hasExplicitLoc = Boolean(Number(opts?.serverId || 0) || String(opts?.serverName || '').trim());
  let nextServerId = Number(opts?.serverId || (!hasExplicitLoc ? (ui.inspectedChar?.serverId || ctx.state?.myCharacter?.serverId) : 0) || 0);
  let nextServerName = String(opts?.serverName || (!hasExplicitLoc ? (ui.inspectedChar?.server || ctx.state?.myCharacter?.serverName) : '') || '').trim();
  const nextRegion = normalizeRegion(opts?.region || ui.inspectedChar?.region || ui.region || 'eu');
  const nextFaction = String(opts?.faction || (!hasExplicitLoc ? (ui.inspectedChar?.faction || ctx.state?.myCharacter?.profile?.faction) : '') || '').trim();

  const serverPool = Array.isArray(ui.servers) && ui.servers.length > 0 ? ui.servers : (Array.isArray(ctx.state?.servers) ? ctx.state.servers : []);
  if (!nextServerName && nextServerId > 0 && serverPool.length > 0) {
    const matchedSrv = serverPool.find((s) => Number(s.id) === nextServerId);
    if (matchedSrv?.name) nextServerName = matchedSrv.name;
  }
  if (!nextServerId && nextServerName && serverPool.length > 0) {
    const matchedByName = serverPool.find((s) => String(s.name || '').trim().toLowerCase() === nextServerName.toLowerCase());
    if (matchedByName?.id) nextServerId = Number(matchedByName.id);
  }

  const prevKey = makeLegionKey(lm.legionName, lm.serverId, lm.region);
  const initialKey = makeLegionKey(cleanName, nextServerId, nextRegion);
  const sameLegion = prevKey === initialKey && lm.data && String(lm.data.legionName || '').toLowerCase() === cleanName.toLowerCase();

  const autoScanEnabled = isLegionAutoScanEnabled(ctx);
  const lastCompleted = _legionLastCompletedAt.get(initialKey) || 0;
  const recentlyCompleted = (Date.now() - lastCompleted) < LEGION_DISCOVERY_COOLDOWN_MS;

  lm.open = true;
  lm.loading = true;
  lm.refreshing = false;
  lm.discovering = false;
  lm.stopping = false;
  lm.error = null;
  lm.batchResult = null;
  lm.search = '';
  lm.legionName = cleanName;
  lm.serverId = nextServerId;
  lm.serverName = nextServerName;
  lm.region = nextRegion;
  lm.faction = nextFaction;
  if (!sameLegion) {
    lm.data = null;
    lm.discovery = null;
  }

  if (autoScanEnabled && !recentlyCompleted) {
    lm.discovering = true;
    lm.discovery = {
      legionName: cleanName,
      serverId: nextServerId,
      serverName: nextServerName,
      region: nextRegion,
      faction: nextFaction,
      running: true,
      stage: 'harvesting',
      message: '',
      checkedCount: 0,
      totalCandidates: 0,
      foundCount: Array.isArray(lm.data?.members) ? lm.data.members.length : 0,
      newMembersAdded: 0,
      lastCheckedName: ''
    };
  }

  draw(container, ctx);

  // 1) Immediately fetch instant cached/PlayNC roster so the user can browse calmly right away
  try {
    const data = await fetchLegionRosterRaw(cleanName, lm.serverId || '', lm.region, ctx);
    if (sessionId !== _legionSessionId || !lm.open) return;
    if (data) {
      lm.data = data;
      if (data.serverName) lm.serverName = data.serverName;
      if (Number(data.serverId || 0) > 0) lm.serverId = Number(data.serverId);
      if (data.faction) lm.faction = data.faction;
      if (lm.discovery && lm.discovery.running && !lm.discovery.foundCount) {
        lm.discovery = { ...lm.discovery, foundCount: Array.isArray(data.members) ? data.members.length : Number(data.memberCount || 0) };
      }
    }
  } catch (err) {
    if (sessionId !== _legionSessionId || !lm.open) return;
    lm.error = err?.message || t('Legions-Datenbank konnte nicht geladen werden.', 'Failed to load Legion roster.');
  } finally {
    if (sessionId === _legionSessionId) {
      lm.loading = false;
      drawPreservingLegionFocus(container, ctx);
    }
  }

  if (sessionId !== _legionSessionId || !lm.open) return;

  // 2) Respect autoScanLegionOnArmory setting (default ON). Auto-start or attach to PlayNC background discovery when enabled.
  const resolvedKey = makeLegionKey(lm.legionName, lm.serverId, lm.region);
  const resolvedLastDone = Math.max(_legionLastCompletedAt.get(initialKey) || 0, _legionLastCompletedAt.get(resolvedKey) || 0);
  const isFresh = (Date.now() - resolvedLastDone) < LEGION_DISCOVERY_COOLDOWN_MS;

  if (autoScanEnabled && !isFresh) {
    await triggerLegionDiscovery(sessionId, resolvedKey, container, ctx, { notifyOnComplete: false });
  } else {
    // Passive probe ONLY: attach progress UI & Stop button if a background scan is already running on the server
    try {
      const status = await fetchLegionDiscoveryStatusRaw(lm.legionName, lm.serverId, lm.region, ctx);
      if (sessionId !== _legionSessionId || !lm.open) return;
      if (status?.running) {
        applyLegionDiscoveryStatus(status, resolvedKey);
        drawPreservingLegionFocus(container, ctx);
        startLegionDiscoveryPolling(sessionId, resolvedKey, container, ctx, { notifyOnComplete: false });
      }
    } catch {
      // ignore passive status probe failure
    }
  }
}

async function submitAddLegionMember(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const lm = ui.legionModal;
  const charName = String(lm.addInput || '').trim();
  if (!charName || lm.adding) return;

  lm.adding = true;
  lm.error = null;
  drawPreservingLegionFocus(container, ctx);

  try {
    const payload = {
      legionName: lm.legionName,
      characterName: charName,
      serverId: Number(lm.serverId || 0),
      region: lm.region
    };
    const res = ctx.api?.addLegionMember
      ? await ctx.api.addLegionMember(payload)
      : await fetchJson('/api/armory/legion/member', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });
    if (res?.roster) lm.data = res.roster;
    if (res?.added) {
      lm.addInput = '';
      ctx.notify?.(
        res.message || t(`✓ ${charName} zur Legion ${lm.legionName} hinzugefügt!`, `✓ Added ${charName} to Legion ${lm.legionName}!`),
        'success',
        3200
      );
    } else {
      ctx.notify?.(
        res?.message || t(`${charName} gehört nicht zu ${lm.legionName} oder wurde nicht gefunden.`, `${charName} was not found or belongs to a different Legion.`),
        'warn',
        3800
      );
    }
  } catch (err) {
    ctx.notify?.(err?.message || t('Mitglied konnte nicht hinzugefügt werden.', 'Failed to add member.'), 'error');
  } finally {
    lm.adding = false;
    drawPreservingLegionFocus(container, ctx);
  }
}

async function submitBatchImportLegionMembers(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const lm = ui.legionModal;
  const names = parseBatchMemberNames(lm.batchText);
  if (names.length === 0 || lm.batchImporting) {
    ctx.notify?.(t('Bitte mindestens einen Charakternamen einfügen.', 'Please paste at least one character name.'), 'warn');
    return;
  }

  lm.batchImporting = true;
  lm.batchResult = null;
  lm.error = null;
  drawPreservingLegionFocus(container, ctx);

  try {
    const payload = {
      legionName: lm.legionName,
      names,
      serverId: Number(lm.serverId || 0),
      region: lm.region
    };
    const res = ctx.api?.batchImportLegion
      ? await ctx.api.batchImportLegion(payload)
      : await fetchJson('/api/armory/legion/batch', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });
    if (res?.roster) lm.data = res.roster;
    lm.batchResult = res || null;
    if ((res?.addedCount || 0) > 0) {
      lm.batchText = '';
    }
    ctx.notify?.(
      t(
        `📋 Batch-Import fertig: ${res?.addedCount ?? 0} hinzugefügt, ${(res?.wrongLegionNames || []).length} falsche Legion, ${(res?.notFoundNames || []).length} nicht gefunden.`,
        `📋 Batch import complete: ${res?.addedCount ?? 0} added, ${(res?.wrongLegionNames || []).length} wrong legion, ${(res?.notFoundNames || []).length} not found.`
      ),
      (res?.addedCount || 0) > 0 ? 'success' : 'warn',
      4600
    );
  } catch (err) {
    ctx.notify?.(err?.message || t('Batch-Import fehlgeschlagen.', 'Batch import failed.'), 'error');
  } finally {
    lm.batchImporting = false;
    drawPreservingLegionFocus(container, ctx);
  }
}

async function startManualLegionScan(container, ctx) {
  const lm = ui.legionModal;
  if (!lm.legionName || lm.refreshing || lm.discovering || lm.discovery?.running) return;

  _legionSessionId += 1;
  const sessionId = _legionSessionId;
  stopLegionDiscoveryPolling();

  const key = makeLegionKey(lm.legionName, lm.serverId, lm.region);
  _legionLastCompletedAt.delete(key);

  lm.refreshing = true;
  lm.discovering = true;
  lm.stopping = false;
  lm.error = null;
  lm.discovery = {
    legionName: lm.legionName,
    serverId: lm.serverId,
    serverName: lm.serverName,
    region: lm.region,
    faction: lm.faction,
    running: true,
    stage: 'harvesting',
    message: '',
    checkedCount: 0,
    totalCandidates: 0,
    foundCount: Array.isArray(lm.data?.members) ? lm.data.members.length : Number(lm.data?.memberCount || 0),
    newMembersAdded: 0,
    lastCheckedName: ''
  };
  drawPreservingLegionFocus(container, ctx);

  await triggerLegionDiscovery(sessionId, key, container, ctx, { notifyOnComplete: true });
}

async function stopManualLegionScan(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const lm = ui.legionModal;
  if (!lm.legionName || lm.stopping) return;

  // Immediately detach polling & invalidate prior poll session so members stay rock-solid without flicker
  _legionSessionId += 1;
  const stopSessionId = _legionSessionId;
  stopLegionDiscoveryPolling();

  const existingCount = Array.isArray(lm.data?.members) ? lm.data.members.length : Number(lm.data?.memberCount || 0);
  lm.stopping = true;
  lm.discovering = false;
  lm.refreshing = false;
  lm.discovery = {
    ...(lm.discovery || {}),
    legionName: lm.legionName,
    serverId: lm.serverId,
    region: lm.region,
    running: false,
    stage: 'stopped',
    foundCount: Math.max(Number(lm.discovery?.foundCount || 0), existingCount)
  };
  drawPreservingLegionFocus(container, ctx);

  const payload = {
    legionName: lm.legionName,
    name: lm.legionName,
    serverId: Number(lm.serverId || 0),
    region: lm.region
  };

  try {
    const res = ctx.api?.stopLegionDiscovery
      ? await ctx.api.stopLegionDiscovery(payload)
      : await fetchJson('/api/armory/legion/discover/stop', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });

    if (stopSessionId !== _legionSessionId || !lm.open) return;

    if (res?.roster && typeof res.roster === 'object') {
      const incomingMembers = Array.isArray(res.roster.members) ? res.roster.members : [];
      if (incomingMembers.length >= existingCount || !lm.data) {
        lm.data = res.roster;
      }
    }
    const finalCount = Array.isArray(lm.data?.members) ? lm.data.members.length : Number(lm.data?.memberCount || existingCount);
    lm.discovery = {
      ...(lm.discovery || {}),
      ...(res && typeof res === 'object' ? res : {}),
      running: false,
      stage: 'stopped',
      foundCount: Math.max(Number(res?.foundCount || 0), finalCount)
    };
    ctx.notify?.(
      t(
        `⏹ Legions-Scan gestoppt — ${finalCount} Mitglieder bleiben sichtbar.`,
        `⏹ Legion scan stopped — ${finalCount} members kept visible.`
      ),
      'info',
      2800
    );
  } catch {
    if (stopSessionId !== _legionSessionId || !lm.open) return;
    ctx.notify?.(
      t('⏹ Legions-Scan lokal pausiert — gefundene Mitglieder bleiben sichtbar.', '⏹ Legion scan paused locally — discovered members kept visible.'),
      'info',
      2600
    );
  } finally {
    if (stopSessionId === _legionSessionId) {
      lm.stopping = false;
      lm.discovering = false;
      lm.refreshing = false;
      drawPreservingLegionFocus(container, ctx);
    }
  }
}

async function toggleLegionAutoScan(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const nextVal = !isLegionAutoScanEnabled(ctx);
  const baseSettings = ctx?.state?.settings && typeof ctx.state.settings === 'object'
    ? { ...ctx.state.settings }
    : {};
  const nextSettings = {
    ...baseSettings,
    autoScanLegionOnArmory: nextVal,
    legionAutoScan: nextVal
  };

  if (ctx.state) {
    ctx.state.settings = nextSettings;
  }
  if (!nextVal) {
    stopBackgroundLegionPoll();
  }
  if (ui.legionModal.open) {
    drawPreservingLegionFocus(container, ctx);
  } else {
    drawPreservingArmoryState(container, ctx);
  }

  try {
    if (typeof ctx.saveSettings === 'function') {
      await ctx.saveSettings(nextSettings, { silent: true, rerender: false });
    } else if (ctx.api?.saveSettings) {
      const saved = await ctx.api.saveSettings(nextSettings);
      if (saved && ctx.state) ctx.state.settings = { ...nextSettings, ...saved };
    } else {
      const saved = await fetchJson('/api/settings', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(nextSettings)
      });
      if (saved && ctx.state) ctx.state.settings = { ...nextSettings, ...saved };
    }
    ctx.notify?.(
      nextVal
        ? t('⚡ Legions Auto-Scan aktiviert (scannt im Hintergrund bei Armory-Aufruf).', '⚡ Legion Auto-Scan enabled (scans silently in background on Armory load).')
        : t('⏸ Legions Auto-Scan deaktiviert (nur noch manueller Scan).', '⏸ Legion Auto-Scan disabled (manual scan only).'),
      'success',
      2500
    );
    if (nextVal && !ui.legionModal.open && ui.inspectedChar?.legion) {
      triggerSilentBackgroundLegionScan(ui.inspectedChar, container, ctx);
    }
  } catch (err) {
    ctx.notify?.(err?.message || t('Auto-Scan Einstellung konnte nicht gespeichert werden.', 'Failed to save Auto-Scan setting.'), 'error');
  } finally {
    if (ui.legionModal.open) {
      drawPreservingLegionFocus(container, ctx);
    } else {
      drawPreservingArmoryState(container, ctx);
    }
  }
}

function renderLegionDiscoveryBanner(lm, members, serverName, regUpper, faction, t) {
  const disc = lm.discovery;
  const isRunning = Boolean(lm.discovering || lm.refreshing || disc?.running);
  const foundCount = Math.max(Number(disc?.foundCount || 0), members.length);
  const newAdded = Number(disc?.newMembersAdded || 0);
  const checked = Number(disc?.checkedCount || 0);
  const total = Number(disc?.totalCandidates || 0);
  const pct = total > 0 ? Math.min(100, Math.max(4, Math.round((checked / total) * 100))) : 0;
  const stage = String(disc?.stage || 'idle').toLowerCase();
  const lastChecked = String(disc?.lastCheckedName || '').trim();
  const factionLabel = faction ? ` (${faction})` : '';
  const locText = esc(`${lm.legionName} · ${regUpper} · ${serverName}${factionLabel}`);

  if (isRunning) {
    let stageText = t('Sammle Server-Kandidaten…', 'Gathering server candidates…');
    if (stage === 'scanning-armory') {
      stageText = lastChecked
        ? t(`Prüfe PlayNC Armory: ${lastChecked}…`, `Checking PlayNC Armory: ${lastChecked}…`)
        : t('Durchsuche PlayNC Armory…', 'Scanning PlayNC Armory…');
    } else if (stage === 'refreshing') {
      stageText = t('Aktualisiere Mitglieder…', 'Refreshing members…');
    } else if (disc?.message) {
      stageText = disc.message;
    }

    return `
      <div class="legion-discovery-banner" role="status" aria-live="polite">
        <div class="legion-discovery-head">
          <div class="legion-discovery-title">
            <span class="legion-spinner" aria-hidden="true"></span>
            <span>${t(`Durchsuche PlayNC Armory für ${locText}…`, `Scanning PlayNC Armory for ${locText}…`)}</span>
          </div>
          <span class="badge" style="background:rgba(56,189,248,0.18);color:#7dd3fc;border:1px solid rgba(56,189,248,0.48);font-size:0.74em;">
            ${t(`Gefunden: ${foundCount} Mitglieder`, `Found: ${foundCount} members`)}${newAdded > 0 ? ` <strong style="color:#4ade80;">(+${newAdded} ${t('neu', 'new')})</strong>` : ''}
          </span>
        </div>
        <div class="legion-discovery-progress">
          <div class="legion-discovery-bar${total === 0 ? ' is-indeterminate' : ''}" style="width:${total > 0 ? pct : 38}%;"></div>
        </div>
        <div class="legion-discovery-meta">
          <span class="legion-discovery-stage">${esc(stageText)}</span>
          <span class="mono">
            ${total > 0 ? `${checked} / ${total} (${pct}%)` : t('Suche Kandidaten…', 'Searching candidates…')}
          </span>
        </div>
      </div>`;
  }

  if (disc && (stage === 'stopped' || stage === 'cancelled' || stage === 'paused')) {
    return `
      <div class="legion-discovery-banner" style="padding:8px 12px;border-color:rgba(245,158,11,0.42);background:linear-gradient(135deg, rgba(245,158,11,0.12), rgba(15,23,42,0.88));">
        <div class="legion-discovery-head">
          <span style="font-size:0.78rem;font-weight:700;color:#fbbf24;">
            ⏹ ${t(`PlayNC Armory-Scan gestoppt (${locText})`, `PlayNC Armory scan stopped (${locText})`)}
          </span>
          <span class="mono" style="font-size:0.74rem;color:#cbd5e1;">
            ${t(`Sichtbar: ${foundCount} Mitglieder`, `Visible: ${foundCount} members`)}${checked > 0 ? ` · ${checked} ${t('geprüft', 'checked')}` : ''}
          </span>
        </div>
      </div>`;
  }

  if (disc && stage === 'completed') {
    return `
      <div class="legion-discovery-banner is-completed" style="padding:8px 12px;">
        <div class="legion-discovery-head">
          <span style="font-size:0.78rem;font-weight:700;color:#86efac;">
            ✓ ${t(`PlayNC Armory Scan abgeschlossen (${locText})`, `PlayNC Armory scan complete (${locText})`)}
          </span>
          <span class="mono" style="font-size:0.74rem;color:#cbd5e1;">
            ${t(`Gefunden: ${foundCount} Mitglieder`, `Found: ${foundCount} members`)}${newAdded > 0 ? ` · <strong style="color:#4ade80;">+${newAdded} ${t('neu', 'new')}</strong>` : ''}${checked > 0 ? ` · ${checked} ${t('geprüft', 'checked')}` : ''}
          </span>
        </div>
      </div>`;
  }

  return '';
}

function renderLegionModal(ctx) {
  const lm = ui.legionModal;
  if (!lm.open) return '';
  const t = ctx.t || ((de, en) => en);
  const isEn = ctx.state?.settings?.language === 'en';
  const roster = lm.data || {};
  const members = Array.isArray(roster.members) ? roster.members : [];
  const memberCount = Number(roster.memberCount || members.length || 0);
  const avgCp = Number(roster.averageCombatPower || (members.length > 0 ? Math.round(members.reduce((s, m) => s + Number(m.combatPower || 0), 0) / members.length) : 0));
  const avgIlvl = Number(roster.averageItemLevel || (members.length > 0 ? Math.round(members.reduce((s, m) => s + Number(m.itemLevel || 0), 0) / members.length) : 0));
  const faction = roster.faction || lm.faction || '';
  const serverName = roster.serverName || lm.serverName || (lm.serverId ? `Server #${lm.serverId}` : 'Lumiel');
  const regUpper = String(roster.region || lm.region || 'eu').toUpperCase();
  const autoHarvest = Boolean(roster.autoHarvestActive || (ctx.state?.combat?.mode === 'npcap' && ctx.state?.combat?.active));
  const classDist = normalizeClassBreakdown(roster);
  const parsedBatchCount = parseBatchMemberNames(lm.batchText).length;

  const q = String(lm.search || '').trim().toLowerCase();
  const filteredMembers = members.filter((m) => {
    if (!q) return true;
    return `${m.name || ''} ${m.className || ''} ${m.source || ''}`.toLowerCase().includes(q);
  });

  const dirMul = lm.sortDir === 'asc' ? 1 : -1;
  filteredMembers.sort((a, b) => {
    if (lm.sortBy === 'name') return dirMul * String(a.name || '').localeCompare(String(b.name || ''));
    if (lm.sortBy === 'class') return dirMul * String(a.className || '').localeCompare(String(b.className || ''));
    if (lm.sortBy === 'level') return dirMul * (Number(a.level || 0) - Number(b.level || 0));
    if (lm.sortBy === 'ilvl') return dirMul * (Number(a.itemLevel || 0) - Number(b.itemLevel || 0));
    return dirMul * (Number(a.combatPower || 0) - Number(b.combatPower || 0));
  });

  const sortArrow = (col) => (lm.sortBy === col ? (lm.sortDir === 'asc' ? ' ▲' : ' ▼') : '');
  const autoScanOn = isLegionAutoScanEnabled(ctx);
  const isScanning = Boolean(lm.discovering || lm.refreshing || lm.discovery?.running);
  const updatedStr = roster.lastUpdatedUtc
    ? new Date(roster.lastUpdatedUtc).toLocaleTimeString(isEn ? 'en-US' : 'de-DE', { hour: '2-digit', minute: '2-digit' })
    : '';

  return `
    <div class="legion-modal-backdrop" data-close-legion-modal>
      <div class="legion-modal" role="dialog" aria-modal="true" aria-label="${esc(lm.legionName)}">
        <!-- Header -->
        <div class="legion-modal-header">
          <div style="display:flex;align-items:center;gap:12px;min-width:0;flex:1;">
            <div class="legion-crest">⚔</div>
            <div style="min-width:0;">
              <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                <h3 style="margin:0;font-size:1.18rem;font-weight:800;letter-spacing:-0.01em;">${esc(roster.legionName || lm.legionName)}</h3>
                ${faction ? factionBadge(faction) : ''}
                <span class="pill" style="font-size:0.72em;">🌐 ${esc(serverName)} · ${esc(regUpper)}</span>
                <span class="badge ${autoHarvest ? 'badge-live' : 'badge-accent'}" style="font-size:0.7em;" title="${t('Sammelt Spieler derselben Legion automatisch per Npcap (0x3645) & Armory-Inspektionen in der lokalen Datenbank.', 'Automatically harvests players in this Legion via Npcap (0x3645) & Armory inspections into the persistent database.')}">
                  ${autoHarvest ? `🟢 ${t('Live Npcap Auto-Discovery', 'Live Npcap Auto-Discovery')}` : `📡 ${t('Npcap Auto-Discovery bereit', 'Npcap Auto-Discovery Ready')}`}
                </span>
              </div>
              <div class="muted" style="font-size:0.76em;margin-top:3px;">
                ${t('Multi-Source Legions-Datenbank (PlayNC + Npcap 0x3645 + Batch-Import)', 'Multi-Source Legion Database (PlayNC + Npcap 0x3645 + Batch Import)')}
                ${updatedStr ? ` · ${t('Stand', 'Updated')}: ${esc(updatedStr)}` : ''}
              </div>
            </div>
          </div>
          <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;flex-shrink:0;">
            <button type="button"
              class="btn btn-sm ${autoScanOn ? 'btn-success' : 'btn-ghost'}"
              data-legion-toggle-autoscan
              aria-pressed="${autoScanOn ? 'true' : 'false'}"
              style="border:1px solid ${autoScanOn ? 'rgba(34,197,94,0.55)' : 'var(--border-subtle)'};"
              title="${t('Wenn aktiviert, wird die Legion eines Spielers automatisch im Hintergrund beim Armory-Aufruf & Öffnen gescannt. Jederzeit manuell umschaltbar.', 'When enabled, a player\'s Legion is scanned automatically in the background on Armory inspect & modal open. Toggle off anytime for manual-only scans.')}">
              ${autoScanOn ? `⚡ ${t('Auto-Scan: AN', 'Auto-Scan: ON')}` : `⏸ ${t('Auto-Scan: AUS', 'Auto-Scan: OFF')}`}
            </button>
            ${isScanning
              ? `<button type="button" class="btn btn-sm btn-danger" data-legion-stop-scan ${lm.stopping ? 'disabled' : ''}
                  title="${t('Laufenden PlayNC Armory-Scan stoppen — alle bisher gefundenen Mitglieder bleiben sichtbar', 'Stop the running PlayNC Armory scan — all discovered members remain visible')}">
                  ⏹ ${lm.stopping ? t('Stoppe…', 'Stopping…') : t('Scan stoppen', 'Stop Scan')}
                </button>`
              : `<button type="button" class="btn btn-sm btn-primary" data-legion-start-scan ${lm.loading ? 'disabled' : ''}
                  title="${t('Manuellen PlayNC Armory-Scan starten, um Mitglieder dieser Legion auf diesem Server zu finden & aktualisieren', 'Start a manual PlayNC Armory scan to discover & refresh members of this Legion on this server')}">
                  ▶ ${t('Scan starten', 'Start Scan')}
                </button>`}
            <button type="button" class="btn btn-ghost btn-sm" data-close-legion-modal-btn aria-label="${t('Schließen', 'Close')}">✕</button>
          </div>
        </div>

        <div class="legion-modal-body">
          <!-- Live Armory Discovery Loading / Progress Banner -->
          ${renderLegionDiscoveryBanner(lm, members, serverName, regUpper, faction, t)}

          <!-- KPI Row -->
          <div class="legion-kpi-row">
            <div class="stat-box">
              <div class="stat-label">${t('Mitglieder', 'Members')}</div>
              <div class="stat-value" style="color:#a5b4fc;">${memberCount}</div>
            </div>
            <div class="stat-box">
              <div class="stat-label">${t('Ø Combat Power', 'Avg CP')}</div>
              <div class="stat-value" style="color:#38bdf8;">${avgCp > 0 ? fmtNum(ctx, avgCp) : '—'}</div>
            </div>
            <div class="stat-box">
              <div class="stat-label">${t('Ø Item Level', 'Avg iLvl')}</div>
              <div class="stat-value" style="color:#fbbf24;">${avgIlvl > 0 ? fmtNum(ctx, avgIlvl) : '—'}</div>
            </div>
            <div class="stat-box">
              <div class="stat-label">${t('Klassen-Vielfalt', 'Classes')}</div>
              <div class="stat-value" style="color:#4ade80;">${classDist.length}</div>
            </div>
          </div>

          <!-- Class Distribution Bar -->
          ${classDist.length > 0 ? `
            <div class="panel" style="padding:10px 12px;">
              <div style="font-size:0.72em;font-weight:700;text-transform:uppercase;letter-spacing:0.07em;color:var(--text-muted);margin-bottom:6px;">
                ${t('Klassenverteilung', 'Class Distribution')}
              </div>
              <div class="legion-class-bar">
                ${classDist.map((item) => {
                  const col = getClassColor(ctx, item.className);
                  return `<div style="width:${item.pct.toFixed(1)}%;background:${col};" title="${esc(item.className)}: ${item.count} (${Math.round(item.pct)}%)"></div>`;
                }).join('')}
              </div>
              <div style="display:flex;flex-wrap:wrap;gap:6px;margin-top:8px;">
                ${classDist.map((item) => {
                  const col = getClassColor(ctx, item.className);
                  return `
                    <span class="pill" style="display:inline-flex;align-items:center;gap:5px;border-color:${col}55;padding:2px 8px;font-size:0.74em;">
                      ${renderClassIcon(item.className, 16)}
                      <span style="color:${col};font-weight:700;">${esc(item.className)}</span>
                      <strong class="mono">${item.count}</strong>
                    </span>`;
                }).join('')}
              </div>
            </div>` : ''}

          <!-- Action Toolbar: Quick Add Member + Collapsible Batch Import -->
          <div class="panel" style="padding:10px 12px;display:flex;flex-direction:column;gap:9px;">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
              <form data-legion-add-form style="display:flex;align-items:center;gap:6px;flex:1;min-width:240px;">
                <input class="input" data-legion-add-input value="${esc(lm.addInput)}"
                  placeholder="${t('Spielername hinzufügen (prüft PlayNC)…', 'Add member name (verifies via PlayNC)…')}"
                  style="flex:1;padding:6px 10px;font-size:0.82em;" />
                <button type="submit" class="btn btn-primary btn-sm" ${lm.adding ? 'disabled' : ''}>
                  ${lm.adding ? t('Prüfe…', 'Checking…') : `+ ${t('Mitglied hinzufügen', 'Add Member')}`}
                </button>
              </form>
              <button type="button" class="btn btn-sm ${lm.batchOpen ? 'btn-primary' : ''}" data-legion-toggle-batch>
                📋 ${t('Batch-Import Mitglieder', 'Batch Import Members')} ${lm.batchOpen ? '▴' : '▾'}
              </button>
            </div>

            ${lm.batchOpen ? `
              <div class="legion-batch-panel">
                <div style="font-size:0.76em;color:var(--text-secondary);margin-bottom:6px;">
                  ${t(
                    'Füge bis zu 60 Spielernamen (aus dem Spiel-Roster oder Discord, getrennt durch Zeilenumbruch oder Komma) ein — alle passenden Mitglieder werden parallel in Sekunden gegen PlayNC verifiziert:',
                    'Paste up to 60 member names (from in-game roster or Discord, separated by newlines or commas) — all matching members are resolved in parallel against PlayNC in seconds:'
                  )}
                </div>
                <textarea class="input" data-legion-batch-textarea rows="4"
                  placeholder="${t('Spieler1\nSpieler2\nSpieler3, Spieler4…', 'Player1\nPlayer2\nPlayer3, Player4…')}"
                  style="width:100%;font-family:var(--font-mono);font-size:0.78em;resize:vertical;">${esc(lm.batchText)}</textarea>
                <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-top:7px;">
                  <span class="muted mono" data-legion-batch-count style="font-size:0.74em;">
                    ${parsedBatchCount} ${t('Namen erkannt (max. 60)', 'names ready (max 60)')}
                  </span>
                  <button type="button" class="btn btn-primary btn-sm" data-legion-batch-submit ${lm.batchImporting || parsedBatchCount === 0 ? 'disabled' : ''}>
                    ${lm.batchImporting ? `⏳ ${t('Löse über PlayNC auf…', 'Resolving via PlayNC…')}` : `⚡ ${t('Alle auflösen & importieren', 'Resolve & Import All')}`}
                  </button>
                </div>

                ${lm.batchResult ? `
                  <div class="legion-batch-summary">
                    <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:4px;">
                      <span class="badge badge-live">✓ ${t('Hinzugefügt', 'Added')}: <strong>${Number(lm.batchResult.addedCount || 0)}</strong></span>
                      ${(lm.batchResult.wrongLegionNames || []).length > 0 ? `<span class="badge" style="background:rgba(245,158,11,0.16);color:#fbbf24;border:1px solid rgba(245,158,11,0.45);">⚠ ${t('Andere Legion', 'Wrong Legion')}: <strong>${lm.batchResult.wrongLegionNames.length}</strong></span>` : ''}
                      ${(lm.batchResult.notFoundNames || []).length > 0 ? `<span class="badge badge-danger">✕ ${t('Nicht gefunden', 'Not Found')}: <strong>${lm.batchResult.notFoundNames.length}</strong></span>` : ''}
                    </div>
                    ${(lm.batchResult.wrongLegionNames || []).length > 0 ? `<div style="font-size:0.73em;color:#fde68a;">${t('Andere Legion:', 'Wrong Legion:')} ${esc(lm.batchResult.wrongLegionNames.join(', '))}</div>` : ''}
                    ${(lm.batchResult.notFoundNames || []).length > 0 ? `<div style="font-size:0.73em;color:#fca5a5;">${t('Nicht gefunden:', 'Not Found:')} ${esc(lm.batchResult.notFoundNames.join(', '))}</div>` : ''}
                  </div>` : ''}
              </div>` : ''}
          </div>

          <!-- In-Game Live Sync Hint Bar -->
          <div class="legion-tip-bar">
            <span style="flex-shrink:0;">💡</span>
            <span>
              ${t(
                'Tipp: Öffne im Spiel kurz das Legionsfenster (Taste G), während AetherLog läuft — alle ~50 Mitglieder werden automatisch erfasst und über die PlayNC Armory geladen (oder nutze Batch-Import).',
                'Tip: Open your Legion window (G) in Aion 2 while AetherLog is running to auto-capture all ~50 members and verify them via PlayNC Armory, or use Batch Import.'
              )}
            </span>
          </div>

          ${lm.error ? `<div class="alert-banner" style="border-color:rgba(239,68,68,0.5);background:rgba(239,68,68,0.12);color:#fca5a5;">⚠ ${esc(lm.error)}</div>` : ''}

          <!-- Search & Member Table -->
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
            <input class="input" data-legion-search value="${esc(lm.search)}"
              placeholder="🔍 ${t('Mitglied oder Klasse filtern…', 'Filter member or class…')}"
              style="max-width:300px;padding:5px 10px;font-size:0.8em;" />
            <span class="muted" style="font-size:0.75em;">
              ${t(`${filteredMembers.length} von ${members.length} Mitgliedern · Klicke einen Namen für Armory`, `${filteredMembers.length} of ${members.length} members · Click any name to inspect in Armory`)}
            </span>
          </div>

          ${(lm.loading || isScanning) && members.length === 0
            ? `<div class="empty-state" style="padding:2rem;display:flex;flex-direction:column;align-items:center;gap:10px;">
                <span class="legion-spinner" style="width:26px;height:26px;border-width:3px;"></span>
                <div>${lm.loading
                  ? t(`Lade Legions-Roster für ${lm.legionName} (${regUpper} · ${serverName})…`, `Loading Legion roster for ${lm.legionName} (${regUpper} · ${serverName})…`)
                  : t(`Suche Mitglieder von ${lm.legionName} (${regUpper} · ${serverName}) über die PlayNC Armory…`, `Searching PlayNC Armory for ${lm.legionName} (${regUpper} · ${serverName}) members…`)}</div>
              </div>`
            : filteredMembers.length === 0
              ? `<div class="empty-state" style="padding:1.6rem;">
                  ${members.length === 0
                    ? t('Noch keine Mitglieder im Cache. Klicke oben auf „▶ Scan starten“, öffne im Spiel das Legionsfenster (Taste G), nutze „+ Mitglied hinzufügen“ oder „📋 Batch-Import“.', 'No cached members yet. Click "▶ Start Scan" above, open your Legion window (G) in-game, use "+ Add Member", or "📋 Batch Import".')
                    : t('Keine Mitglieder entsprechen deinem Filter.', 'No members match your filter.')}
                </div>`
              : `<div class="table-wrap legion-roster-table-wrap">
                  <table class="table legion-roster-table">
                    <thead>
                      <tr>
                        <th class="legion-sort-th" data-legion-sort="name">${t('Mitglied', 'Member')}${sortArrow('name')}</th>
                        <th class="legion-sort-th" data-legion-sort="class">${t('Klasse', 'Class')}${sortArrow('class')}</th>
                        <th class="legion-sort-th" data-legion-sort="level" style="text-align:right;">Level${sortArrow('level')}</th>
                        <th class="legion-sort-th" data-legion-sort="cp" style="text-align:right;">CP${sortArrow('cp')}</th>
                        <th class="legion-sort-th" data-legion-sort="ilvl" style="text-align:right;">Item Level${sortArrow('ilvl')}</th>
                        <th style="text-align:right;">${t('Quelle', 'Source')}</th>
                      </tr>
                    </thead>
                    <tbody>
                      ${filteredMembers.map((m) => {
                        const col = getClassColor(ctx, m.className);
                        const src = legionSourceMeta(m.source, t);
                        const charId = m.characterId || m.id || m.name;
                        return `
                          <tr>
                            <td>
                              <button type="button" class="legion-member-link"
                                data-legion-inspect-member="${esc(charId)}"
                                data-legion-member-name="${esc(m.name)}"
                                data-legion-member-server="${esc(m.serverId || lm.serverId || '')}"
                                data-legion-member-region="${esc(m.region || lm.region || 'eu')}"
                                title="${t('In Armory inspizieren', 'Inspect in Armory')}">
                                ${renderAvatar({ name: m.name, className: m.className, profileImageUrl: m.profileImageUrl }, col, 28)}
                                <strong style="color:var(--text-primary);">${esc(m.name)}</strong>
                              </button>
                            </td>
                            <td>
                              <span style="display:inline-flex;align-items:center;gap:6px;">
                                ${renderClassIcon(m.className, 18)}
                                <span style="color:${col};font-weight:700;font-size:0.82em;">${esc(m.className || '—')}</span>
                              </span>
                            </td>
                            <td class="mono" style="text-align:right;">${Number(m.level || 45)}</td>
                            <td class="mono" style="text-align:right;font-weight:800;color:${col};">${Number(m.combatPower || 0) > 0 ? fmtNum(ctx, m.combatPower) : '—'}</td>
                            <td class="mono" style="text-align:right;color:#fbbf24;font-weight:700;">${Number(m.itemLevel || 0) > 0 ? fmtNum(ctx, m.itemLevel) : '—'}</td>
                            <td style="text-align:right;">
                              <span class="badge" style="background:${src.bg};color:${src.color};border:1px solid ${src.border};font-size:0.66em;padding:1px 6px;">${src.label}</span>
                            </td>
                          </tr>`;
                      }).join('')}
                    </tbody>
                  </table>
                </div>`}
        </div>
      </div>
    </div>
  `;
}

// ==================== SUB-TAB RENDERERS ====================

function renderRosterStrip(ctx) {
  const t = ctx.t || ((de, en) => en);
  const me = ctx.state?.myCharacter;
  const map = new Map();
  const list = [...(Array.isArray(ctx.state?.roster) ? ctx.state.roster : []), ...ui.roster];
  for (const item of list) {
    if (!item?.name || isDemoCharacter(item)) continue;
    const key = (item.id || item.name).toLowerCase();
    if (!map.has(key)) map.set(key, item);
  }
  if (me?.detected && me.name && !isDemoCharacter(me) && !isDemoCharacter(me.profile)) {
    const key = (me.profile?.id || me.name).toLowerCase();
    if (!map.has(key)) {
      map.set(key, {
        id: me.profile?.id || me.name,
        name: me.name,
        className: me.className || me.profile?.className || '',
        level: me.profile?.level || 45,
        faction: me.profile?.faction || 'Asmodian',
        serverId: me.serverId || me.profile?.serverId || 0,
        serverName: me.serverName || me.profile?.server || '',
        region: me.region || me.profile?.region || 'eu',
        combatPower: me.combatPower || me.profile?.combatPower || 0,
        itemLevel: me.profile?.itemLevel || 0,
        profileImageUrl: me.profile?.profileImageUrl || '',
        isActive: true
      });
    }
  }
  const roster = Array.from(map.values());

  return `
    <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
      <span style="font-size:0.72em;font-weight:700;text-transform:uppercase;letter-spacing:0.08em;color:var(--text-muted);margin-right:2px;">
        ✦ ${t('Meine Charaktere', 'My Characters')}
      </span>
      ${roster.length === 0
        ? `<span style="font-size:0.8em;color:var(--text-muted);">${t('Wird automatisch über PlayNC / Npcap erkannt…', 'Auto-detecting via PlayNC / Npcap…')}</span>`
        : roster.map((r) => {
            const col = getClassColor(ctx, r.className);
            const isViewing = ui.inspectedChar && (
              (ui.inspectedChar.id && r.id && ui.inspectedChar.id === r.id) ||
              (ui.inspectedChar.name && ui.inspectedChar.name.toLowerCase() === r.name.toLowerCase())
            );
            return `
              <button type="button"
                data-roster-select="${esc(r.id || r.name)}"
                data-roster-name="${esc(r.name)}"
                data-roster-region="${esc(r.region || 'eu')}"
                data-roster-server-id="${esc(r.serverId || '')}"
                style="
                  display:inline-flex;align-items:center;gap:8px;
                  padding:5px 10px 5px 6px;border-radius:10px;cursor:pointer;
                  background:${isViewing ? 'rgba(var(--accent-rgb), 0.16)' : 'rgba(var(--surface-2-rgb), 0.75)'};
                  border:1px solid ${isViewing ? 'rgba(var(--accent-rgb), 0.65)' : 'var(--border-subtle)'};
                  color:var(--text-primary);transition:all 0.15s ease;
                ">
                ${renderAvatar(r, col, 28)}
                <div style="text-align:left;line-height:1.2;">
                  <div style="display:flex;align-items:center;gap:5px;font-size:0.83em;font-weight:700;">
                    <span>${esc(r.name)}</span>
                    ${r.isActive ? `<span style="width:6px;height:6px;border-radius:50%;background:#22c55e;display:inline-block;" title="${t('Aktiver Charakter', 'Active Character')}"></span>` : ''}
                  </div>
                  <div style="font-size:0.71em;color:var(--text-secondary);display:flex;align-items:center;gap:4px;">
                    ${renderClassIcon(r.className, 13)}
                    <span style="color:${col};">${esc(r.className || 'Daeva')}</span> · ${esc(r.serverName || 'Lumiel')}
                    ${r.combatPower ? ` · <span class="mono">${fmtNum(ctx, r.combatPower)}</span>` : ''}
                  </div>
                </div>
              </button>`;
          }).join('')
      }
      ${ui.pinned.length > 0 ? `
        <span style="width:1px;height:20px;background:var(--border-subtle);margin:0 2px;"></span>
        <span style="font-size:0.72em;font-weight:700;text-transform:uppercase;letter-spacing:0.08em;color:var(--text-muted);">★ ${t('Gepinnt', 'Pinned')}</span>
        ${ui.pinned.filter((p) => !roster.some((r) => r.name.toLowerCase() === (p.name || '').toLowerCase())).slice(0, 6).map((p) => {
          const col = getClassColor(ctx, p.className);
          return `
            <span class="pill" style="display:inline-flex;align-items:center;gap:5px;border-color:${col}44;color:var(--text-primary);padding:3px 7px;">
              <button type="button"
                data-inspect-char="${esc(p.id)}"
                data-inspect-region="${esc(p.region || 'eu')}"
                data-inspect-server-id="${esc(p.serverId || '')}"
                style="background:none;border:none;color:inherit;cursor:pointer;display:inline-flex;align-items:center;gap:5px;padding:1px 2px;">
                ${renderClassIcon(p.className, 14)}
                <span style="color:${col};font-weight:700;">${esc(p.name)}</span>
                <span style="font-size:0.86em;color:var(--text-muted);">${esc(p.server || '')}</span>
              </button>
              ${p.legion ? renderLegionBadge(p.legion, { compact: true, serverId: p.serverId, serverName: p.server, region: p.region || ui.region, faction: p.faction }) : ''}
            </span>`;
        }).join('')}
      ` : ''}
    </div>
  `;
}

// ==================== AUTHENTIC IN-GAME TITLE CRESTS ====================

const TITLE_RX_LUDRA = /ludra|erste[rn]?\s*versiegler|first\s*sealer|versiegler|sealer\s*of|rahu|ketu|sanctuary|zuflucht|sanktuarium|tiamat|beritra|ereshkigal|first\s*clear|erstbezwinger|welterst|world\s*first|bakarma|kromede|tahabata|stormwing|sturmflügel|padmarashka|hyperion|katalam|dragon\s*lord|drachenlord/i;
const TITLE_RX_DIVINE = /divine|göttlich|empyrean|äther|aether|lord|gebieter|immortal|unsterblich|conqueror|eroberer|heroic|heldenhaft|legend|legende|sovereign|herrscher|seraph|archon|guardian\s*general|wächtergeneral|transcend|transzendenz|supreme|erhaben|ascended|aufgestiegen|celestial|himmlisch|shining|strahlend|eternal|ewig|mythic|mythisch|radiant/i;
const TITLE_RX_ABYSS = /abyss|commander|kommandant|governor|gouverneur|general|oberbefehlshaber|officer|offizier|star\s*officer|sternenoffizier|brigade|centurion|zenturio|warlord|kriegsherr|slayer|schlächter|executioner|henker|champion|duelist|duellant|rank\s*1|rang\s*1|blood|blut|crimson|purpur|shadow|schatten|rift|riss|pvp|arena/i;

function classifyInGameTitle(titleName, titleGrade, titlesArray) {
  const cleanName = String(titleName || '').trim();
  const list = Array.isArray(titlesArray) ? titlesArray : [];
  const matched = cleanName
    ? list.find((ti) => String(ti?.name || '').trim().toLowerCase() === cleanName.toLowerCase())
    : null;
  const resolvedGrade = matched?.grade || titleGrade || 'Common';
  const r = strictRarity(resolvedGrade);

  if (TITLE_RX_LUDRA.test(cleanName)) {
    return { tier: 'ludra', tag: 'SANCTUARY', rarity: r, matched };
  }
  if (TITLE_RX_DIVINE.test(cleanName) || r.key === 'heroic' || /legend|mythic/i.test(String(resolvedGrade))) {
    return { tier: 'divine', tag: r.key === 'heroic' ? 'HEROIC' : 'DIVINE', rarity: r, matched };
  }
  if (TITLE_RX_ABYSS.test(cleanName)) {
    return { tier: 'abyss', tag: 'ABYSS', rarity: r, matched };
  }
  if (r.key === 'unique') return { tier: 'unique', tag: r.label, rarity: r, matched };
  if (r.key === 'special') return { tier: 'special', tag: r.label, rarity: r, matched };
  if (r.key === 'rare') return { tier: 'rare', tag: r.label, rarity: r, matched };
  return { tier: 'common', tag: r.label, rarity: r, matched };
}

function renderTitleCrestEmblem(tier, size = 16) {
  if (tier === 'ludra') {
    return `<svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <path d="M12 2.2L15.4 8.2L22 9.4L16.8 14L18.2 20.6L12 17.2L5.8 20.6L7.2 14L2 9.4L8.6 8.2L12 2.2Z" stroke="#fbbf24" stroke-width="1.35" fill="rgba(249,115,22,0.38)"/>
      <polygon points="12,6.2 15.2,12 12,17.8 8.8,12" stroke="#fde047" stroke-width="1.2" fill="rgba(239,68,68,0.62)"/>
      <circle cx="12" cy="12" r="1.8" fill="#fffbeb"/>
    </svg>`;
  }
  if (tier === 'divine') {
    return `<svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <path d="M12 1.8L14.4 9.6L22.2 12L14.4 14.4L12 22.2L9.6 14.4L1.8 12L9.6 9.6L12 1.8Z" stroke="#fde047" stroke-width="1.4" fill="rgba(251,191,36,0.34)"/>
      <circle cx="12" cy="12" r="2.6" fill="#fffbeb"/>
    </svg>`;
  }
  if (tier === 'abyss') {
    return `<svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <path d="M4.5 19.5L18.5 5.5M19.5 19.5L5.5 5.5" stroke="#e9d5ff" stroke-width="1.8" stroke-linecap="round"/>
      <path d="M15.5 4.5H19.5V8.5M8.5 4.5H4.5V8.5" stroke="#fb7185" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/>
      <polygon points="12,8.5 15.2,12 12,15.5 8.8,12" fill="rgba(192,132,252,0.72)" stroke="#f5d0fe" stroke-width="1"/>
    </svg>`;
  }
  if (tier === 'unique') {
    return `<svg viewBox="0 0 20 20" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <polygon points="10,2 17,10 10,18 3,10" stroke="#fbbf24" stroke-width="1.5" fill="rgba(245,158,11,0.32)"/>
      <circle cx="10" cy="10" r="2.2" fill="#fef08a"/>
    </svg>`;
  }
  if (tier === 'special') {
    return `<svg viewBox="0 0 20 20" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <polygon points="10,2.5 16.5,10 10,17.5 3.5,10" stroke="#38bdf8" stroke-width="1.5" fill="rgba(56,189,248,0.28)"/>
      <circle cx="10" cy="10" r="2" fill="#bae6fd"/>
    </svg>`;
  }
  if (tier === 'rare') {
    return `<svg viewBox="0 0 20 20" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <polygon points="10,3 16,10 10,17 4,10" stroke="#34d399" stroke-width="1.5" fill="rgba(16,185,129,0.26)"/>
      <circle cx="10" cy="10" r="1.9" fill="#a7f3d0"/>
    </svg>`;
  }
  return `<svg viewBox="0 0 20 20" width="${size}" height="${size}" fill="none" aria-hidden="true">
    <polygon points="10,4 15,10 10,16 5,10" stroke="#94a3b8" stroke-width="1.4" fill="rgba(148,163,184,0.2)"/>
  </svg>`;
}

function renderInGameTitleCrest(titleName, titleGrade, titlesArray, opts = {}) {
  const cleanName = String(titleName || '').trim();
  if (!cleanName) return '';
  const size = opts.size || 'hero';
  const showGradeTag = Boolean(opts.showGradeTag);
  const info = classifyInGameTitle(cleanName, titleGrade, titlesArray);
  const iconSize = size === 'hero' ? 17 : size === 'compact' ? 13 : 15;
  const isPrestige = info.tier === 'ludra' || info.tier === 'divine' || info.tier === 'abyss';
  const rightWing = isPrestige && !showGradeTag && size !== 'compact'
    ? `<span class="a2-title-crest-wing-r" aria-hidden="true">${info.tier === 'ludra' ? '❖' : info.tier === 'divine' ? '✦' : '⚔'}</span>`
    : '';
  const tooltipStats = Array.isArray(info.matched?.equipStats) && info.matched.equipStats.length > 0
    ? ` — ${info.matched.equipStats.join(' · ')}`
    : '';

  return `
    <span class="a2-title-crest a2-title-crest--${info.tier} is-size-${size}" title="${esc(`${cleanName} (${info.tag})${tooltipStats}`)}">
      <span class="a2-title-crest-emblem">${renderTitleCrestEmblem(info.tier, iconSize)}</span>
      <span class="a2-title-crest-text">${esc(cleanName)}</span>
      ${rightWing}
      ${showGradeTag ? `<span class="a2-title-crest-tag">${esc(info.tag)}</span>` : ''}
    </span>`;
}

function renderHeroHeader(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const col = getClassColor(ctx, c.className);
  const pinned = isPinned(c.id);
  const ilvl = computeItemLevel(c);
  const inCompare = ui.compareIds.includes(c.id);
  const isMe = ctx.state?.myCharacter?.name?.toLowerCase() === String(c.name || '').toLowerCase();
  const autoScanOn = isLegionAutoScanEnabled(ctx);

  return `
    <div class="card hero-profile-banner" style="padding:16px 18px;margin-bottom:12px;border-top:2px solid ${col};background:linear-gradient(135deg, rgba(var(--surface-rgb), 0.92), rgba(var(--surface-2-rgb), 0.85));">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:16px;flex-wrap:wrap;">
        <div style="display:flex;align-items:center;gap:14px;min-width:0;flex:1;">
          ${renderAvatar(c, col, 64)}
          <div style="min-width:0;">
            ${c.title ? `<div style="margin-bottom:4px;max-width:100%;">${renderInGameTitleCrest(c.title, c.titleGrade, c.titles, { size: 'hero' })}</div>` : ''}
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:5px;">
              <h2 style="margin:0;font-size:1.35rem;font-weight:800;letter-spacing:-0.02em;">${esc(c.name)}</h2>
              <span class="badge" style="background:${col}1f;color:${col};border:1px solid ${col}55;font-weight:700;gap:5px;">
                ${renderClassIcon(c.className, 16)} ${esc(c.className)}
              </span>
              <span class="pill mono" style="font-weight:700;">Lv. ${Number(c.level || 45)}</span>
              ${factionBadge(c.faction)}
              ${isMe ? `<span class="badge badge-live" style="font-size:0.7em;">● ${t('Aktiv', 'Active')}</span>` : ''}
              ${ui.deepHydrating ? `<span class="badge" style="font-size:0.68em;background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.42);display:inline-flex;align-items:center;gap:5px;"><span class="legion-spinner" style="width:10px;height:10px;border-width:1.8px;"></span> ${t('Lade Tooltips & Soul Binding…', 'Hydrating tooltips & Soul Binding…')}</span>` : ''}
            </div>
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;font-size:0.82em;color:var(--text-secondary);">
              <span>🌐 <strong style="color:var(--text-primary);">${esc(c.server || 'Lumiel')}</strong> · ${esc(String(c.region || ui.region || 'EU').toUpperCase())}</span>
              ${c.legion ? `
                ${renderLegionBadge(c.legion, { serverId: c.serverId, serverName: c.server, region: c.region || ui.region, faction: c.faction })}
                <button type="button"
                  class="legion-autoscan-pill${autoScanOn ? ' is-on' : ''}"
                  data-legion-toggle-autoscan
                  aria-pressed="${autoScanOn ? 'true' : 'false'}"
                  title="${t('Automatischen Hintergrund-Scan der Legion beim Aufrufen der Armory ein-/ausschalten', 'Toggle automatic background Legion scan when viewing Armory profiles')}">
                  ${autoScanOn ? `⚡ ${t('Auto-Scan: AN', 'Auto-Scan: ON')}` : `⏸ ${t('Auto-Scan: AUS', 'Auto-Scan: OFF')}`}
                </button>` : ''}
              ${c.abyssRankTitle ? `<span>⚔ ${esc(c.abyssRankTitle)}${c.abyssRankPoints ? ` (${fmtNum(ctx, c.abyssRankPoints)} AP)` : ''}</span>` : ''}
              ${c.serverRank ? `<span>🏆 #${c.serverRank}</span>` : ''}
            </div>
          </div>
        </div>

        <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;">
          <div class="stat-kpi" style="padding:9px 14px;border-radius:11px;background:rgba(10,14,23,0.65);border:1px solid rgba(148,163,184,0.16);min-width:128px;text-align:right;">
            <div style="font-size:0.66em;font-weight:700;letter-spacing:0.1em;text-transform:uppercase;color:var(--text-muted);">COMBAT POWER</div>
            <div class="mono" style="font-size:1.28rem;font-weight:800;color:${col};line-height:1.15;margin-top:2px;">${fmtNum(ctx, c.combatPower)}</div>
          </div>
          <div class="stat-kpi" style="padding:9px 14px;border-radius:11px;background:rgba(10,14,23,0.65);border:1px solid rgba(245,158,11,0.28);min-width:110px;text-align:right;">
            <div style="font-size:0.66em;font-weight:700;letter-spacing:0.1em;text-transform:uppercase;color:var(--text-muted);">ITEM LEVEL</div>
            <div class="mono" style="font-size:1.28rem;font-weight:800;color:#fbbf24;line-height:1.15;margin-top:2px;">${ilvl > 0 ? fmtNum(ctx, ilvl) : '—'}</div>
          </div>
        </div>
      </div>

      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-top:12px;padding-top:10px;border-top:1px solid var(--border-subtle);">
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          ${[
            { id: 'overview', label: t('Übersicht', 'Overview') },
            { id: 'daevanion', label: `Daevanion (${(c.daevanionBoards || []).length})` },
            { id: 'upgrades', label: t('Soul Binding Rate', 'Soul Binding Rate') },
            { id: 'arcanas', label: `Arcanas (${(c.arcanas || []).length}/6)` },
            { id: 'skills', label: t('Skills & Stigmas', 'Skills & Stigmas') },
            { id: 'titles', label: `${t('Titel', 'Titles')}${c.titlesOwnedCount ? ` (${c.titlesOwnedCount})` : ''}` },
            { id: 'compare', label: `${t('Vergleich', 'Compare')}${ui.compareIds.length ? ` (${ui.compareIds.length})` : ''}` }
          ].map((tab) => `
            <button type="button" data-profile-tab="${tab.id}" class="btn btn-sm ${ui.profileTab === tab.id ? 'btn-primary' : 'btn-ghost'}"
              style="padding:5px 11px;font-size:0.8em;">
              ${tab.label}
            </button>
          `).join('')}
        </div>
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          <button type="button" class="btn btn-sm ${inCompare ? 'btn-primary' : 'btn-ghost'}" data-hero-compare="${esc(c.id)}" style="border:1px solid var(--border-subtle);">
            ⇄ ${inCompare ? t('Im Vergleich', 'Comparing') : t('Vergleichen', 'Compare')}
          </button>
          <button type="button" class="btn btn-sm btn-ghost" data-hero-refresh style="border:1px solid var(--border-subtle);" ${ui.inspectLoading ? 'disabled' : ''}>
            ↻ ${t('Aktualisieren', 'Refresh')}
          </button>
          <button type="button" class="btn btn-sm ${isMe ? 'btn-success' : 'btn-primary'}" data-set-active-char>
            ✨ ${isMe ? t('Aktiver Char', 'Active Char') : t('Als Aktiv setzen', 'Set Active')}
          </button>
          <button type="button" class="btn btn-sm btn-ghost" data-pin-char="${esc(c.id)}" style="border:1px solid var(--border-subtle);" title="${pinned ? t('Entpinnen', 'Unpin') : t('Pinnen', 'Pin')}">
            ${pinned ? '★' : '☆'}
          </button>
        </div>
      </div>
    </div>
  `;
}

function renderEquippedSkinsPanel(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const rawSkins = Array.isArray(c?.skins) ? c.skins.filter((s) => s && typeof s === 'object') : [];

  return `
    <div class="card" style="padding:14px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
        <div>
          <h4 style="font-size:0.92rem;margin:0;">👘 ${t('Ausgerüstete Skins', 'Equipped Skins')} (${rawSkins.length})</h4>
          <div style="font-size:0.72em;color:var(--text-muted);margin-top:2px;">${t('Live synchronisierte Kosmetik- & Waffen-Skins von PlayNC', 'Live-synced cosmetic armor, costume & weapon skins from PlayNC')}</div>
        </div>
        ${rawSkins.length > 0 ? `<span class="pill mono" style="font-size:0.7em;">${rawSkins.length} ${t('aktiv', 'equipped')}</span>` : ''}
      </div>
      ${rawSkins.length === 0
        ? `<div class="panel" style="padding:16px 14px;text-align:center;color:var(--text-muted);font-size:0.8em;border-style:dashed;">
            ✨ ${t('Dieser Charakter hat aktuell keine Skins ausgerüstet.', 'This character has no equipped skins right now.')}
          </div>`
        : `<div class="armory-skins-grid" style="display:grid;grid-template-columns:repeat(auto-fill, minmax(210px, 1fr));gap:8px;">
            ${rawSkins.map((sk) => {
              const name = String(sk.name || sk.itemName || '').trim() || t('Unbekannter Skin', 'Unknown Skin');
              const slotName = String(sk.slotName || sk.slot || (sk.slotPos ? `Slot #${sk.slotPos}` : 'Skin')).trim();
              const category = String(sk.category || '').trim();
              const iconUrl = String(sk.iconUrl || sk.icon || '').trim();
              const r = strictRarity(sk.rarity || sk.grade || 'Unique');
              return `
                <div class="skin-card rarity-${r.key} panel"
                  style="padding:9px 10px;border:1px solid ${r.border};background:${r.bg};display:flex;align-items:center;gap:10px;min-width:0;border-radius:10px;transition:transform 0.14s ease, border-color 0.14s ease;"
                  title="${esc(`${name} (${r.label}) — ${slotName}`)}">
                  <div style="position:relative;flex-shrink:0;">
                    ${iconUrl
                      ? `<img src="${esc(iconUrl)}" alt="${esc(name)}" referrerpolicy="no-referrer"
                          style="width:42px;height:42px;border-radius:8px;object-fit:cover;border:1.5px solid ${r.border};background:rgba(0,0,0,0.45);display:block;"
                          onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                        <div style="display:none;width:42px;height:42px;border-radius:8px;border:1.5px solid ${r.border};background:rgba(0,0,0,0.35);place-items:center;font-size:1.05em;color:${r.text};">👘</div>`
                      : `<div style="width:42px;height:42px;border-radius:8px;border:1.5px solid ${r.border};background:rgba(0,0,0,0.35);display:grid;place-items:center;font-size:1.05em;color:${r.text};">👘</div>`}
                  </div>
                  <div style="flex:1;min-width:0;">
                    <div style="display:flex;align-items:center;justify-content:space-between;gap:5px;margin-bottom:3px;flex-wrap:wrap;">
                      <span class="skin-slot-tag" style="font-size:0.65em;font-weight:700;text-transform:uppercase;letter-spacing:0.05em;padding:1px 6px;border-radius:4px;background:rgba(15,23,42,0.72);border:1px solid rgba(148,163,184,0.24);color:var(--text-secondary);max-width:100%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">
                        ${esc(slotName)}
                      </span>
                      <span class="badge" style="font-size:0.62em;padding:1px 5px;color:${r.text};border-color:${r.border};background:rgba(15,23,42,0.65);">
                        ${r.label}
                      </span>
                    </div>
                    <div style="font-weight:700;font-size:0.83em;color:${r.text};line-height:1.25;word-break:break-word;">
                      ${esc(name)}
                    </div>
                    ${category && category.toLowerCase() !== slotName.toLowerCase()
                      ? `<div style="font-size:0.67em;color:var(--text-muted);margin-top:2px;">${esc(category)}</div>`
                      : ''}
                  </div>
                </div>`;
            }).join('')}
          </div>`}
    </div>`;
}

function renderOverviewTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const apiStats = Array.isArray(c.stats) ? c.stats : [];
  const eq = Array.isArray(c.equipment) ? c.equipment : [];
  const res = getSoulBindingReport(c, ui.resonanceMode, ctx);
  const ts = tierStyle(res?.overallScore ?? res?.tier);
  const pw = c.petWing;

  const fallbackStats = [
    { name: t('Angriffskraft', 'Attack Power'), value: c.attackPower, subStats: [] },
    { name: t('Krit. Treffer', 'Critical Hit'), value: c.critRate, subStats: [] },
    { name: t('Präzision', 'Accuracy'), value: c.accuracy, subStats: [] },
    { name: 'Max HP', value: c.maxHp, subStats: [] },
    { name: t('Magieresistenz', 'Magic Resist'), value: c.magicResist, subStats: [] }
  ];
  const statList = apiStats.length > 0 ? apiStats : fallbackStats;

  return `
    <!-- Top Compact Summary Strip: Soul Binding Rate + kisk.app Gear/PvP Intel -->
    <div class="armory-overview-top-strip">
      ${res ? `
        <div class="card" style="padding:12px 14px;border-color:${ts.border};cursor:pointer;display:flex;flex-direction:column;justify-content:space-between;" data-profile-tab="upgrades">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:7px;">
            <div>
              <div style="font-size:0.7em;text-transform:uppercase;letter-spacing:0.08em;color:#22d3ee;font-weight:700;">Soul Binding Rate (${res.mode?.toUpperCase() || 'PVE'})</div>
              <div style="display:flex;align-items:baseline;gap:8px;margin-top:2px;">
                <span class="mono" style="font-size:1.4rem;font-weight:800;color:${ts.color};">${res.overallScore}%</span>
                <span class="badge" style="background:${ts.bg};color:${ts.color};border:1px solid ${ts.border};">${ts.label}</span>
                ${res.potentialScore > res.overallScore ? `<span style="font-size:0.75em;color:var(--text-muted);">→ ${t('Potenzial', 'Potential')} ${res.potentialScore}%</span>` : ''}
              </div>
            </div>
            <span style="font-size:0.76em;color:var(--accent);font-weight:600;">${t('Details →', 'Details →')}</span>
          </div>
          <div style="height:6px;border-radius:999px;background:rgba(148,163,184,0.14);overflow:hidden;">
            <div style="width:${Math.min(100, res.overallScore)}%;height:100%;background:linear-gradient(90deg,#94a3b8 0%,#60a5fa 42%,#38bdf8 62%,#f59e0b 78%,#ef4444 96%);"></div>
          </div>
        </div>` : `<div></div>`}
      ${renderKiskCharacterIntelCard(c, ctx)}
    </div>

    <!-- Main 2-Column Showcase: Dressing Room + Compact Core Attributes (Left) + Equipped Gear List (Right) -->
    <div class="armory-equip-3d-layout${ui.show3dModel ? '' : ' is-3d-hidden'}">
      <div class="armory-overview-left-col" style="display:flex;flex-direction:column;gap:10px;min-width:0;">
        ${ui.show3dModel ? `<div data-armory-3d-host style="min-width:0;"></div>` : ''}

        <div class="card armory-core-stats-card" style="padding:10px 12px;min-width:0;">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:7px;">
            <h4 style="font-size:0.82rem;margin:0;">📊 ${t('Charakterwerte', 'Core Attributes')}</h4>
            ${c.availableSkillPoints ? `<span class="pill mono" style="font-size:0.66rem;padding:1px 6px;">${c.availableSkillPoints} SP</span>` : ''}
          </div>
          <div class="armory-core-stats-grid">
            ${statList.map((st) => {
              const subs = Array.isArray(st.subStats) ? st.subStats : [];
              const statLabel = st.name || st.type || '';
              const statVal = fmtNum(ctx, st.value);
              const tip = subs.length > 0 ? `${statLabel}: ${statVal} — ${subs.join(' | ')}` : `${statLabel}: ${statVal}`;
              return `
                <div class="panel" style="padding:5px 7px;min-width:0;" title="${esc(tip)}">
                  <div style="font-size:0.66rem;line-height:1.18;color:var(--text-muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(statLabel)}</div>
                  <div class="mono" style="font-size:0.86rem;font-weight:700;line-height:1.22;margin-top:1px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${statVal}</div>
                </div>`;
            }).join('')}
          </div>
        </div>
      </div>

      <div class="card" style="padding:14px;min-width:0;">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
          <div>
            <h4 style="font-size:0.92rem;margin:0 0 2px;">⚔ ${t('Ausgerüstetes Gear', 'Equipped Gear')} (${eq.length})</h4>
            <div style="font-size:0.72em;color:var(--text-muted);">${t('Klicke ein Item für den exakten In-Game-Tooltip (Stats, Exceed, Soul Binding, Manastones & Theostone)', 'Click any item for the exact In-Game Tooltip (Stats, Exceed, Soul Binding, Manastones & Theostone)')}</div>
          </div>
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <button type="button"
              class="btn btn-xs ${ui.show3dModel ? 'btn-primary' : 'btn-ghost'}"
              data-toggle-3d-model
              aria-pressed="${ui.show3dModel ? 'true' : 'false'}"
              style="border:1px solid ${ui.show3dModel ? 'rgba(56,189,248,0.65)' : 'var(--border-subtle)'};font-weight:700;"
              title="${t('Dressing Room Charakter-Studio ein-/ausblenden', 'Toggle Dressing Room Character Studio')}">
              ✨ ${t('Dressing Room', 'Dressing Room')}
            </button>
            <span style="font-size:0.73em;color:var(--text-muted);">
              <span style="color:#ef4444;font-weight:700;">■ Heroic</span> ·
              <span style="color:#f59e0b;font-weight:700;">■ Unique</span> ·
              <span style="color:#38bdf8;font-weight:700;">■ Special</span>
            </span>
          </div>
        </div>
        ${eq.length === 0
          ? `<div style="padding:24px;text-align:center;color:var(--text-muted);">${t('Keine Ausrüstungsdaten verfügbar.', 'No equipment data available.')}</div>`
          : `<div class="grid-2" style="gap:8px;">
              ${eq.map((item, idx) => {
                const r = strictRarity(item.rarity);
                const stones = Array.isArray(item.detailedManastones) && item.detailedManastones.length > 0
                  ? item.detailedManastones.map(m => m.name)
                  : (Array.isArray(item.manastones) ? item.manastones : []);
                const subStats = Array.isArray(item.subStats) && item.subStats.length > 0
                  ? item.subStats
                  : (Array.isArray(item.bonusStats) ? item.bonusStats.map(b => ({ name: b, value: '', isAdded: false })) : []);
                const subSkills = extractSubSkills(item);
                const addedSub = subStats.find(s => s.isAdded);
                const acc = isAccessorySlot(item.slot);
                const ench = Number(item.enchantLevel || 0);
                const exc = Number(item.exceedLevel || 0);
                return `
                  <div class="panel" data-open-gear-idx="${idx}"
                    title="${t('Klicken für vollständigen In-Game Gear Tooltip', 'Click for full In-Game Gear Tooltip')}"
                    style="padding:9px 11px;border:1px solid ${r.border};background:${r.bg};display:flex;gap:10px;align-items:flex-start;cursor:pointer;transition:transform 0.12s ease, border-color 0.14s ease;">
                    <div style="position:relative;flex-shrink:0;display:flex;flex-direction:column;align-items:center;gap:3px;">
                      ${item.iconUrl
                        ? `<img src="${esc(item.iconUrl)}" alt="${esc(item.itemName)}" referrerpolicy="no-referrer"
                            style="width:44px;height:44px;border-radius:8px;object-fit:cover;border:1.5px solid ${r.border};background:rgba(0,0,0,0.45);"
                            onerror="this.style.display='none';" />`
                        : `<div style="width:44px;height:44px;border-radius:8px;border:1.5px solid ${r.border};background:rgba(0,0,0,0.35);display:grid;place-items:center;font-size:0.85em;color:${r.text};">◈</div>`}
                      ${exc > 0 ? `<div class="a2-exceed-diamonds" style="font-size:0.56rem;">${Array.from({ length: Math.min(5, exc) }, () => '<span class="a2-exceed-diamond lit">♦</span>').join('')}</div>` : ''}
                    </div>
                    <div style="flex:1;min-width:0;">
                      <div style="display:flex;align-items:center;justify-content:space-between;gap:5px;margin-bottom:2px;">
                        <span style="font-size:0.69em;text-transform:uppercase;letter-spacing:0.05em;color:var(--text-secondary);">${esc(item.weaponType || item.slot)}</span>
                        <div style="display:flex;align-items:center;gap:4px;">
                          ${item.soulBindRate ? `<span class="mono" style="font-size:0.68em;color:#fbbf24;font-weight:700;">${item.soulBindRate}%</span>` : ''}
                          ${item.itemLevel ? `<span class="pill mono" style="font-size:0.68em;padding:1px 6px;">iLvl ${item.baseItemLevel ? `${item.baseItemLevel}${item.bonusItemLevel ? `(+${item.bonusItemLevel})` : ''}` : item.itemLevel}</span>` : ''}
                        </div>
                      </div>
                      <div style="font-weight:700;font-size:0.86em;color:${r.text};line-height:1.25;margin-bottom:4px;word-break:break-word;">
                        ${ench > 0 ? `<span class="mono">+${ench}</span> ` : ''}${esc(item.itemName)}
                      </div>
                      ${addedSub ? `<div style="font-size:0.7em;padding:2px 6px;border-radius:4px;background:rgba(139,92,246,0.28);border:1px solid rgba(167,139,250,0.55);color:#e9d5ff;font-weight:700;margin-bottom:3px;display:inline-block;">✦ ${esc(addedSub.name)} ${esc(addedSub.value)}</div>` : ''}
                      ${subSkills.length > 0 ? `<div style="display:flex;flex-wrap:wrap;gap:4px;margin-bottom:4px;">${subSkills.map((sk) => `
                        <span style="display:inline-flex;align-items:center;gap:4px;font-size:0.68em;padding:2px 6px;border-radius:5px;background:${sk.isAdded ? 'rgba(139,92,246,0.22)' : 'rgba(56,189,248,0.14)'};border:1px solid ${sk.isAdded ? 'rgba(192,132,252,0.52)' : 'rgba(56,189,248,0.45)'};color:${sk.isAdded ? '#e9d5ff' : '#7dd3fc'};font-weight:700;max-width:100%;" title="${esc(sk.skillName)} +${sk.bonusLevel}">
                          ${sk.iconUrl
                            ? `<img src="${esc(sk.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:14px;height:14px;border-radius:3px;object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;">✦</span>`
                            : '<span>✦</span>'}
                          <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(sk.skillName)}</span>
                          <span class="mono" style="flex-shrink:0;">+${sk.bonusLevel}</span>
                        </span>`).join('')}</div>` : ''}
                      ${subStats.length > 0 ? `<div style="font-size:0.71em;color:var(--text-secondary);line-height:1.35;margin-bottom:3px;">${subStats.filter(s => !s.isAdded).slice(0, 3).map((b) => esc(b.value ? `${b.name} ${b.value}` : b.name)).join(' · ')}</div>` : ''}
                      ${stones.length > 0 ? `<div style="display:flex;flex-wrap:wrap;gap:3px;margin-top:3px;">${stones.slice(0, 4).map((m) => `<span class="pill" style="font-size:0.65em;padding:1px 5px;">${acc ? '◈' : '◆'} ${esc(m)}</span>`).join('')}</div>` : ''}
                      ${item.theostoneName ? `<div style="font-size:0.7em;color:#38bdf8;margin-top:3px;">✦ ${esc(item.theostoneName)}</div>` : ''}
                    </div>
                  </div>`;
              }).join('')}
            </div>`
        }
      </div>
    </div>

    <!-- Bottom Row: Wings & Pet (Left) and Equipped Skins (Right) -->
    ${pw && (pw.petName || pw.wingName) ? `
      <div class="armory-overview-bottom-grid">
        <div style="display:flex;flex-direction:column;gap:12px;min-width:0;">
          <div class="card" style="padding:14px;">
            <h4 style="font-size:0.9rem;margin-bottom:10px;">🪽 ${t('Flügel & Begleiter', 'Wings & Pet')}</h4>
            <div style="display:flex;flex-direction:column;gap:8px;">
              ${pw.wingName ? (() => {
                const wr = strictRarity(pw.wingGrade || 'Unique');
                return `
                  <div class="panel" style="padding:8px 10px;display:flex;align-items:center;gap:10px;border-color:${wr.border};background:${wr.bg};">
                    ${pw.wingIconUrl ? `<img src="${esc(pw.wingIconUrl)}" referrerpolicy="no-referrer" style="width:34px;height:34px;border-radius:8px;object-fit:cover;border:1px solid ${wr.border};" onerror="this.style.display='none';" />` : '<span style="font-size:1.3rem;">🪽</span>'}
                    <div style="min-width:0;">
                      <div style="font-size:0.7em;color:var(--text-muted);text-transform:uppercase;">${t('Flügel', 'Wings')} · ${wr.label}</div>
                      <div style="font-weight:700;font-size:0.88em;color:${wr.text};">${esc(pw.wingName)}</div>
                    </div>
                  </div>`;
              })() : ''}
              ${pw.petName ? `
                <div class="panel" style="padding:8px 10px;display:flex;align-items:center;gap:10px;">
                  ${pw.petIconUrl ? `<img src="${esc(pw.petIconUrl)}" referrerpolicy="no-referrer" style="width:34px;height:34px;border-radius:8px;object-fit:cover;border:1px solid var(--border-subtle);" onerror="this.style.display='none';" />` : '<span style="font-size:1.3rem;">🐾</span>'}
                  <div style="min-width:0;">
                    <div style="font-size:0.7em;color:var(--text-muted);text-transform:uppercase;">${t('Begleiter', 'Pet')}${pw.petLevel ? ` · Lv.${pw.petLevel}` : ''}</div>
                    <div style="font-weight:700;font-size:0.88em;">${esc(pw.petName)}</div>
                  </div>
                </div>` : ''}
            </div>
          </div>
        </div>

        <div style="min-width:0;">
          ${renderEquippedSkinsPanel(c, ctx)}
        </div>
      </div>` : `
      <div class="armory-overview-bottom-grid" style="grid-template-columns:1fr;">
        <div style="min-width:0;">
          ${renderEquippedSkinsPanel(c, ctx)}
        </div>
      </div>`}
  `;
}

function renderSoulBindingTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const res = getSoulBindingReport(c, ui.resonanceMode, ctx);
  if (!res) {
    return `<div class="card" style="padding:28px;text-align:center;color:var(--text-muted);">${t('Keine Soul Binding Rate Daten verfügbar.', 'No Soul Binding Rate data available.')}</div>`;
  }

  const ts = tierStyle(res.overallScore);
  const curPct = Math.max(0, Math.min(100, Number(res.overallScore || 0)));
  const potPct = Math.max(curPct, Math.min(100, Number(res.potentialScore || curPct)));
  const priority = Array.isArray(res.upgradePriority) ? res.upgradePriority.slice(0, 3) : [];
  const pieces = Array.isArray(res.pieces) ? res.pieces : [];
  const eq = Array.isArray(c.equipment) ? c.equipment : [];
  const eqByPos = new Map(eq.map((e, i) => [String(e.slotPos || e.slot), { item: e, idx: i }]));
  const eqBySlot = new Map(eq.map((e, i) => [String(e.slot || '').toLowerCase(), { item: e, idx: i }]));

  return `
    <!-- Soul Binding Rate Score & Aion 2 Rarity Tier Gauge Header Card -->
    <div class="card" style="padding:16px 18px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:14px;flex-wrap:wrap;margin-bottom:14px;">
        <div style="display:flex;align-items:center;gap:16px;flex-wrap:wrap;">
          <div style="display:flex;align-items:baseline;gap:10px;">
            <span class="mono" style="font-size:2.2rem;font-weight:900;color:${ts.color};line-height:1;">${res.overallScore}%</span>
            <span class="badge" style="background:${ts.bg};color:${ts.color};border:1px solid ${ts.border};font-size:0.88em;padding:4px 11px;">✦ ${ts.label}</span>
          </div>
          <div style="border-left:1px solid var(--border-subtle);padding-left:14px;">
            <div style="font-size:0.78em;font-weight:700;color:#22d3ee;">Soul Binding Rate · ${esc(c.className)}</div>
            <div style="font-size:0.76em;color:var(--text-secondary);">
              ${t('Aktuelle Rate', 'Current Rate')}: <strong class="mono">${res.overallScore}%</strong> ·
              ${t('Potenzial nach Rerolls', 'Potential after rerolls')}: <strong class="mono" style="color:#4ade80;">${res.potentialScore}%</strong>
            </div>
          </div>
        </div>
        <div class="lang-toggle" style="padding:2px;gap:2px;">
          <button type="button" data-res-mode="pve" class="lang-btn ${ui.resonanceMode === 'pve' ? 'active' : ''}" style="padding:5px 14px;font-size:0.8em;">⚔ PvE Meta</button>
          <button type="button" data-res-mode="pvp" class="lang-btn ${ui.resonanceMode === 'pvp' ? 'active' : ''}" style="padding:5px 14px;font-size:0.8em;">🛡 PvP Meta</button>
        </div>
      </div>

      <!-- Authentic Aion 2 Rarity Tier Gauge (Common -> Rare -> Special -> Unique -> Heroic) -->
      <div style="position:relative;padding:12px 0 6px;">
        <div style="position:relative;height:12px;border-radius:999px;background:linear-gradient(90deg, #64748b 0%, #64748b 39%, #2563eb 40%, #2563eb 59%, #0891b2 60%, #0891b2 74%, #d97706 75%, #d97706 89%, #dc2626 90%, #ef4444 100%);opacity:0.3;"></div>
        <div style="position:absolute;top:12px;left:0;height:12px;width:${potPct}%;border-radius:999px;background:rgba(74,222,128,0.28);border-right:2px dashed #4ade80;"></div>
        <div style="position:absolute;top:12px;left:0;height:12px;width:${curPct}%;border-radius:999px;background:linear-gradient(90deg, #94a3b8 0%, #60a5fa 44%, #38bdf8 65%, #f59e0b 82%, #ef4444 100%);box-shadow:0 0 12px ${ts.rawColor}66;"></div>
        <div style="position:absolute;top:5px;left:calc(${curPct}% - 10px);width:20px;height:26px;display:flex;flex-direction:column;align-items:center;pointer-events:none;">
          <div style="width:14px;height:14px;border-radius:50%;background:${ts.rawColor};border:2px solid #090d16;box-shadow:0 0 10px ${ts.rawColor};margin-top:6px;"></div>
        </div>
        <div style="display:grid;grid-template-columns:40fr 20fr 15fr 15fr 10fr;margin-top:8px;font-size:0.68em;font-weight:700;letter-spacing:0.06em;text-transform:uppercase;">
          <span style="color:#94a3b8;">Common <span class="mono" style="opacity:0.65;">0–39</span></span>
          <span style="color:#60a5fa;">Rare <span class="mono" style="opacity:0.65;">40–59</span></span>
          <span style="color:#38bdf8;">Special <span class="mono" style="opacity:0.65;">60–74</span></span>
          <span style="color:#fbbf24;">Unique <span class="mono" style="opacity:0.65;">75–89</span></span>
          <span style="color:#f87171;text-align:right;">Heroic <span class="mono" style="opacity:0.65;">90+</span></span>
        </div>
      </div>
    </div>

    <!-- Upgrade Priority Strip (Top 3 Pieces) -->
    ${priority.length > 0 ? `
      <div class="card" style="padding:14px 16px;margin-bottom:12px;border-color:rgba(245,158,11,0.3);">
        <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:10px;">
          <h4 style="font-size:0.9rem;">🔥 ${t('Upgrade-Priorität (Top 3 Reroll-Ziele)', 'Upgrade Priority (Top 3 Reroll Targets)')}</h4>
          <span style="font-size:0.75em;color:var(--text-muted);">${t('Größter DPS/CP-Gewinn pro Kinah', 'Highest DPS/CP gain per Kinah')}</span>
        </div>
        <div class="grid-3" style="gap:10px;">
          ${priority.map((p, idx) => {
            const r = strictRarity(p.rarity);
            const pts = tierStyle(p.score);
            return `
              <div class="panel" style="padding:10px 12px;border-left:3px solid ${r.color};">
                <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:5px;">
                  <span class="badge" style="background:rgba(245,158,11,0.16);color:#fbbf24;border:1px solid rgba(245,158,11,0.4);font-size:0.7em;">#${idx + 1} ${esc(p.slot)}</span>
                  <span class="badge mono" style="background:${pts.bg};color:${pts.color};border:1px solid ${pts.border};font-size:0.72em;">${p.score}% ${pts.label}</span>
                </div>
                <div style="display:flex;align-items:center;gap:8px;margin-bottom:6px;">
                  ${p.iconUrl ? `<img src="${esc(p.iconUrl)}" referrerpolicy="no-referrer" style="width:30px;height:30px;border-radius:6px;border:1px solid ${r.border};object-fit:cover;" onerror="this.style.display='none';" />` : ''}
                  <div style="font-weight:700;font-size:0.84em;color:${r.text};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(p.itemName)}</div>
                </div>
                ${p.recommendation ? `<div style="font-size:0.76em;color:var(--text-primary);margin-bottom:5px;">→ ${esc(p.recommendation)}</div>` : ''}
                ${Array.isArray(p.idealLines) && p.idealLines.length > 0 ? `
                  <div style="display:flex;flex-wrap:wrap;gap:4px;">
                    ${p.idealLines.slice(0, 3).map((l) => `<span class="pill" style="font-size:0.68em;color:#4ade80;border-color:rgba(74,222,128,0.35);">✦ ${esc(l)}</span>`).join('')}
                  </div>` : ''}
              </div>`;
          }).join('')}
        </div>
      </div>` : ''}

    <!-- 4-Column Gear Soul Binding Rate Grid -->
    <div class="card" style="padding:14px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
        <h4 style="font-size:0.9rem;">💎 ${t('Soul Binding Rate pro Ausrüstungsteil', 'Soul Binding Rate per Gear Piece')}</h4>
        <span style="font-size:0.74em;color:var(--text-muted);">${pieces.length} ${t('Teile bewertet', 'pieces evaluated')}</span>
      </div>
      <div class="grid-4" style="gap:9px;">
        ${pieces.map((p, idx) => {
          const r = strictRarity(p.rarity);
          const pts = tierStyle(p.score);
          const key = `${p.slotPos || p.slot || idx}`;
          const expanded = ui.expandedPieces.has(key);
          const stars = Math.max(1, Math.min(5, Number(p.stars || (p.score >= 90 ? 5 : p.score >= 75 ? 4 : p.score >= 60 ? 3 : p.score >= 40 ? 2 : 1))));
          const starStr = '★'.repeat(stars) + '☆'.repeat(5 - stars);
          const eqMatch = eqByPos.get(String(p.slotPos)) || eqBySlot.get(String(p.slot || '').toLowerCase());
          const eqItem = eqMatch?.item;
          const eqIdx = eqMatch?.idx;
          const stones = Array.isArray(eqItem?.manastones) ? eqItem.manastones : [];
          const eqSubSkills = extractSubSkills(eqItem);
          const acc = isAccessorySlot(p.slot);
          const curLines = (Array.isArray(p.currentLines) && p.currentLines.length > 0)
            ? p.currentLines
            : (Array.isArray(eqItem?.bonusStats) ? eqItem.bonusStats : []);
          const idealLines = Array.isArray(p.idealLines) ? p.idealLines : [];
          const isRune = isClashRunePiece(p);

          return `
            <div class="panel" data-toggle-piece="${esc(key)}" style="
              padding:10px 11px;cursor:pointer;
              border:1px solid ${expanded ? r.color : r.border};
              background:${r.bg};
              transition:border-color 0.15s ease, transform 0.12s ease;
            ">
              <div style="display:flex;align-items:flex-start;gap:9px;margin-bottom:7px;">
                <div style="position:relative;flex-shrink:0;">
                  ${p.iconUrl
                    ? `<img src="${esc(p.iconUrl)}" alt="${esc(p.itemName)}" referrerpolicy="no-referrer"
                        style="width:40px;height:40px;border-radius:8px;object-fit:cover;border:1px solid ${r.border};background:rgba(0,0,0,0.45);display:block;"
                        onerror="this.style.display='none';" />`
                    : `<div style="width:40px;height:40px;border-radius:8px;border:1px solid ${r.border};background:rgba(0,0,0,0.35);display:grid;place-items:center;color:${r.text};">◈</div>`}
                  ${Number(p.exceedLevel || 0) > 0
                    ? `<span class="mono" style="position:absolute;top:-5px;right:-5px;font-size:0.65em;font-weight:800;padding:1px 4px;border-radius:4px;background:#38bdf8;color:#090b12;box-shadow:0 2px 6px rgba(0,0,0,0.45);">♦${p.exceedLevel}</span>`
                    : Number(p.enchantLevel || 0) > 0
                      ? `<span class="mono" style="position:absolute;top:-5px;right:-5px;font-size:0.65em;font-weight:800;padding:1px 4px;border-radius:4px;background:rgba(15,23,42,0.92);color:${r.text};border:1px solid ${r.border};">+${p.enchantLevel}</span>`
                      : ''}
                </div>
                <div style="flex:1;min-width:0;">
                  <div style="font-weight:700;font-size:0.82em;color:${r.text};line-height:1.25;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;">${esc(p.itemName)}</div>
                  <div style="font-size:0.69em;color:var(--text-secondary);margin-top:2px;display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
                    <span>${esc(p.slot)} · <span style="color:${r.text};font-weight:600;">${r.label}</span></span>
                    ${isRune ? `<span class="badge" style="background:rgba(251,146,60,0.16);color:#fb923c;border:1px solid rgba(251,146,60,0.52);font-size:0.86em;padding:0px 5px;">⚒ ${t('Nur Enchant', 'Enchant Only')}</span>` : ''}
                  </div>
                </div>
              </div>

              <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
                <span style="color:${pts.color};font-size:0.78em;letter-spacing:1px;">${starStr}</span>
                <span class="badge mono" style="background:${pts.bg};color:${pts.color};border:1px solid ${pts.border};font-size:0.71em;padding:2px 7px;">
                  ${p.score}% ${pts.label}
                </span>
              </div>

              ${expanded ? `
                <div style="margin-top:9px;padding-top:8px;border-top:1px solid rgba(148,163,184,0.16);font-size:0.74em;display:flex;flex-direction:column;gap:6px;">
                  ${!isRune && eqItem?.soulBindRate ? `<div style="color:#22d3ee;">Soul Binding Rate: <strong class="mono" style="color:#fbbf24;">${Number(eqItem.soulBindRate).toFixed(1)}%</strong></div>` : ''}
                  ${isRune
                    ? `<div style="color:#fdba74;font-weight:600;">⚒ ${t('Clash Rune — Nur verstärkbar (keine Soul Binding Rerolls möglich)', 'Clash Rune — Enchant Only (cannot be Soul Binding stat-rerolled)')}</div>`
                    : `<div>
                        <div style="font-size:0.85em;font-weight:700;color:var(--text-muted);text-transform:uppercase;margin-bottom:2px;">${t('Soul Binding Linien', 'Soul Binding Lines')}</div>
                        ${curLines.length > 0
                          ? curLines.map((l) => `<div style="color:var(--text-primary);">• ${esc(l)}</div>`).join('')
                          : `<div style="color:var(--text-muted);">${t('Keine Sub-Stats erkannt', 'No sub-stats detected')}</div>`}
                      </div>`}
                  ${!isRune && eqSubSkills.length > 0 ? `
                    <div>
                      <div style="font-size:0.85em;font-weight:700;color:#38bdf8;text-transform:uppercase;margin-bottom:3px;">✦ ${t('Passive Fertigkeiten', 'Passive Skills')} (${eqSubSkills.length})</div>
                      <div style="display:flex;flex-direction:column;gap:3px;">
                        ${eqSubSkills.map((sk) => `
                          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;padding:3px 6px;border-radius:5px;background:${sk.isAdded ? 'rgba(139,92,246,0.18)' : 'rgba(56,189,248,0.08)'};border:1px solid ${sk.isAdded ? 'rgba(192,132,252,0.38)' : 'rgba(56,189,248,0.28)'};">
                            <span style="display:inline-flex;align-items:center;gap:5px;min-width:0;">
                              ${sk.iconUrl
                                ? `<img src="${esc(sk.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:15px;height:15px;border-radius:3px;object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;color:#38bdf8;">✦</span>`
                                : '<span style="color:#38bdf8;">✦</span>'}
                              <span style="color:#e0f2fe;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(sk.skillName)}</span>
                            </span>
                            <span class="mono" style="color:${sk.isAdded ? '#e9d5ff' : '#38bdf8'};font-weight:800;flex-shrink:0;">+${sk.bonusLevel}</span>
                          </div>`).join('')}
                      </div>
                    </div>` : ''}
                  ${!isRune && idealLines.length > 0 ? `
                    <div>
                      <div style="font-size:0.85em;font-weight:700;color:#4ade80;text-transform:uppercase;margin-bottom:2px;">${t('Ziel-Rerolls', 'Target Rerolls')}</div>
                      <div style="color:#86efac;">${idealLines.map((l) => esc(l)).join(' · ')}</div>
                    </div>` : ''}
                  ${stones.length > 0 ? `
                    <div>
                      <div style="font-size:0.85em;font-weight:700;color:var(--text-muted);text-transform:uppercase;margin-bottom:2px;">${acc ? 'Soulstones' : 'Manastones'}</div>
                      <div style="display:flex;flex-wrap:wrap;gap:3px;">
                        ${stones.map((s) => `<span class="pill" style="font-size:0.86em;padding:1px 6px;">${acc ? '◈' : '◆'} ${esc(s)}</span>`).join('')}
                      </div>
                    </div>` : ''}
                  ${p.recommendation ? `<div style="color:#fbbf24;">💡 ${esc(p.recommendation)}</div>` : ''}
                  ${eqIdx !== undefined ? `<button type="button" class="btn btn-xs btn-primary" data-open-gear-idx="${eqIdx}" style="margin-top:2px;">🔍 ${t('In-Game Tooltip öffnen', 'Open In-Game Tooltip')}</button>` : ''}
                </div>` : `
                <div style="margin-top:6px;font-size:0.69em;color:var(--text-muted);display:flex;justify-content:space-between;">
                  <span>${isRune ? `⚒ ${t('Nur Enchant', 'Enchant Only')} (+${Number(p.enchantLevel || 0)})` : `${curLines.length} ${t('Linien', 'lines')} · ${stones.length} ${t('Steine', 'stones')}${eqSubSkills.length > 0 ? ` · <span style="color:#7dd3fc;">✦ ${eqSubSkills.length}</span>` : ''}`}</span>
                  <span>▾ ${t('Details', 'Details')}</span>
                </div>`}
            </div>`;
        }).join('')}
      </div>
    </div>

    ${Array.isArray(res.statRerollGuide) && res.statRerollGuide.length > 0 ? `
      <div class="card" style="padding:13px 16px;">
        <h4 style="font-size:0.88rem;margin-bottom:8px;">📋 ${t('Stat-Reroll Leitfaden', 'Stat Reroll Guide')} (${esc(res.mode?.toUpperCase() || 'PVE')})</h4>
        <div style="display:flex;flex-direction:column;gap:5px;font-size:0.82em;color:var(--text-secondary);">
          ${res.statRerollGuide.map((line) => `<div>• ${esc(line)}</div>`).join('')}
        </div>
      </div>` : ''}
  `;
}

function renderArcanasTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const arcanas = Array.isArray(c.arcanas) ? c.arcanas.filter(Boolean) : [];
  const res = getSoulBindingReport(c, ui.resonanceMode, ctx);

  // Strict non-duplicating slot matching across all 6 Arcana slots (pos 41..46 or slot name)
  const usedItems = new Set();
  const slots = ARCANA_SLOT_ORDER.map((meta) => {
    const match = arcanas.find((a) => !usedItems.has(a) && Number(a.slotPos) === meta.pos)
      || arcanas.find((a) => {
        if (usedItems.has(a)) return false;
        const sl = String(a.slot || '').toLowerCase();
        return sl.includes(meta.key.toLowerCase()) || sl.includes(meta.labelDe.toLowerCase()) || sl.includes(meta.labelEn.toLowerCase());
      })
      || null;
    if (match) usedItems.add(match);
    return { meta, item: match };
  });
  const unmatched = arcanas.filter((a) => !usedItems.has(a));
  for (const extra of unmatched) {
    const emptySlot = slots.find((s) => !s.item);
    if (emptySlot) emptySlot.item = extra;
  }

  const setMap = new Map();
  for (const a of arcanas) {
    if (!a?.setName) continue;
    if (!setMap.has(a.setName)) {
      setMap.set(a.setName, {
        name: a.setName,
        count: Number(a.setEquippedCount || 0) || arcanas.filter((x) => x.setName === a.setName).length,
        bonuses: Array.isArray(a.setBonuses) ? a.setBonuses : []
      });
    }
  }
  const activeSets = Array.from(setMap.values());

  return `
    <div class="card" style="padding:14px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;">
        <div>
          <h4 style="font-size:0.94rem;margin-bottom:4px;">🃏 ${t('Aktive Arkana-Set-Boni', 'Active Arcana Set Bonuses')}</h4>
          ${activeSets.length > 0
            ? `<div style="display:flex;flex-wrap:wrap;gap:8px;margin-top:6px;">
                ${activeSets.map((s) => `
                  <div class="panel" style="padding:7px 11px;border-color:rgba(245,158,11,0.42);background:rgba(245,158,11,0.08);">
                    <div style="display:flex;align-items:center;gap:6px;margin-bottom:2px;">
                      <strong style="color:#fbbf24;font-size:0.86em;">${esc(s.name)}</strong>
                      <span class="badge mono" style="background:rgba(245,158,11,0.2);color:#fde047;border:1px solid rgba(245,158,11,0.5);">${s.count}/6</span>
                    </div>
                    ${s.bonuses.length > 0 ? `<div style="font-size:0.75em;color:var(--text-secondary);">${s.bonuses.map((b) => esc(b)).join(' · ')}</div>` : ''}
                  </div>`).join('')}
              </div>`
            : `<div style="font-size:0.82em;color:var(--text-muted);">${t('Keine aktiven Arkana-Set-Boni erkannt.', 'No active Arcana set bonuses detected.')}</div>`}
        </div>
        <button type="button" class="btn btn-primary btn-sm" data-open-prebuilder-arcanas>
          🧪 ${t('Im Pre-Builder planen', 'Plan in Pre-Builder')}
        </button>
      </div>
    </div>

    <div class="grid-3" style="gap:10px;margin-bottom:12px;">
      ${slots.map(({ meta, item }) => {
        if (!item) {
          return `
            <div class="card" style="padding:14px;opacity:0.6;border-style:dashed;">
              <div style="font-size:0.76em;text-transform:uppercase;letter-spacing:0.06em;color:var(--text-muted);margin-bottom:4px;">
                ${meta.icon} ${t(meta.labelDe, meta.labelEn)}
              </div>
              <div style="font-size:0.84em;color:var(--text-muted);">${t('Kein Arkana ausgerüstet', 'Empty Arcana slot')}</div>
            </div>`;
        }
        const r = strictRarity(item.rarity);
        const arcanaIdx = arcanas.indexOf(item);
        const subSkills = extractSubSkills(item);
        const structuredSubStats = Array.isArray(item.subStats) && item.subStats.length > 0
          ? item.subStats
          : (Array.isArray(item.bonusStats) ? item.bonusStats.map((line) => {
              const sp = splitStatString(line);
              return { name: sp.name, value: sp.value, isAdded: false };
            }) : []);
        const mainStats = Array.isArray(item.mainStats) ? item.mainStats : [];
        const exc = Number(item.exceedLevel || 0);
        const ench = Number(item.enchantLevel || 0);
        const soulRate = Number(item.soulBindRate || 0);
        return `
          <div class="card" ${arcanaIdx >= 0 ? `data-open-arcana-idx="${arcanaIdx}"` : ''}
            title="${t('Klicken für vollständigen Soul Binding In-Game Tooltip', 'Click for full Soul Binding In-Game Tooltip')}"
            style="padding:13px 14px;border:1px solid ${r.border};background:${r.bg};display:flex;flex-direction:column;${arcanaIdx >= 0 ? 'cursor:pointer;transition:transform 0.12s ease, border-color 0.14s ease;' : ''}">
            <div style="display:flex;align-items:flex-start;gap:10px;margin-bottom:8px;">
              <div style="display:flex;flex-direction:column;align-items:center;gap:3px;flex-shrink:0;">
                ${item.iconUrl
                  ? `<img src="${esc(item.iconUrl)}" alt="${esc(item.itemName)}" referrerpolicy="no-referrer"
                      style="width:44px;height:44px;border-radius:9px;object-fit:cover;border:1.5px solid ${r.border};background:rgba(0,0,0,0.45);display:block;"
                      onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                    <div style="display:none;width:44px;height:44px;border-radius:9px;border:1.5px solid ${r.border};place-items:center;font-size:1.2rem;background:rgba(0,0,0,0.35);">${meta.icon}</div>`
                  : `<div style="width:44px;height:44px;border-radius:9px;border:1.5px solid ${r.border};display:grid;place-items:center;font-size:1.2rem;background:rgba(0,0,0,0.35);">${meta.icon}</div>`}
                ${exc > 0 ? `<div class="a2-exceed-diamonds" style="font-size:0.55rem;">${Array.from({ length: Math.min(5, exc) }, () => '<span class="a2-exceed-diamond lit">♦</span>').join('')}</div>` : ''}
              </div>
              <div style="flex:1;min-width:0;">
                <div style="display:flex;align-items:center;justify-content:space-between;gap:5px;flex-wrap:wrap;">
                  <span style="font-size:0.7em;text-transform:uppercase;letter-spacing:0.06em;color:var(--text-secondary);">${meta.icon} ${t(meta.labelDe, meta.labelEn)}</span>
                  <div style="display:flex;gap:4px;align-items:center;">
                    ${soulRate > 0 ? `<span class="mono" style="font-size:0.68em;color:#fbbf24;font-weight:700;" title="Soul Binding Rate">${soulRate}%</span>` : ''}
                    ${ench > 0 ? `<span class="badge mono" style="color:${r.text};border-color:${r.border};padding:1px 6px;font-size:0.7em;">+${ench}</span>` : ''}
                    <span class="badge" style="color:${r.text};border-color:${r.border};padding:1px 6px;font-size:0.68em;">${r.label}</span>
                  </div>
                </div>
                <div style="font-weight:700;font-size:0.88em;color:${r.text};margin-top:2px;line-height:1.25;word-break:break-word;">${esc(item.itemName)}</div>
                ${item.setName ? `<div style="font-size:0.72em;color:#fbbf24;margin-top:2px;">✦ Set: ${esc(item.setName)}</div>` : ''}
              </div>
            </div>

            ${(mainStats.length > 0 || structuredSubStats.length > 0) ? `
              <div style="margin-bottom:7px;padding-top:6px;border-top:1px solid rgba(148,163,184,0.14);">
                <div style="font-size:0.68em;text-transform:uppercase;letter-spacing:0.06em;color:var(--text-muted);margin-bottom:4px;">${t('Gerollte Sub-Stats', 'Rolled Sub-Stats')}</div>
                <div style="display:flex;flex-wrap:wrap;gap:4px;">
                  ${mainStats.map((st) => `<span class="pill" style="font-size:0.71em;padding:2px 7px;border-color:rgba(148,163,184,0.34);">${esc(st.name)}${st.value ? ` <strong class="mono">${esc(st.value)}</strong>` : ''}</span>`).join('')}
                  ${structuredSubStats.map((st) => {
                    const label = st.value ? `${st.name} ${st.value}` : st.name;
                    return st.isAdded
                      ? `<span class="pill" style="font-size:0.71em;padding:2px 7px;background:rgba(139,92,246,0.24);border-color:rgba(192,132,252,0.52);color:#e9d5ff;font-weight:700;">✦ ${esc(label)}</span>`
                      : `<span class="pill" style="font-size:0.71em;padding:2px 7px;">${esc(label)}</span>`;
                  }).join('')}
                </div>
              </div>` : (ui.deepHydrating ? `
              <div style="margin-bottom:7px;padding-top:6px;border-top:1px solid rgba(148,163,184,0.14);font-size:0.72em;color:#7dd3fc;">
                ✦ ${t('Lade Arkana Sub-Stats…', 'Hydrating Arcana sub-stats…')}
              </div>` : '')}

            <div style="padding-top:6px;border-top:1px solid rgba(148,163,184,0.14);margin-top:auto;">
              <div style="font-size:0.68em;text-transform:uppercase;letter-spacing:0.06em;color:var(--text-muted);margin-bottom:4px;">${t('Gerollte Skill-Level Boni', 'Rolled Skill Level Bonuses')}${subSkills.length > 0 ? ` (${subSkills.length})` : ''}</div>
              ${subSkills.length > 0
                ? `<div style="display:flex;flex-direction:column;gap:4px;">
                    ${subSkills.map((sk) => `
                      <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;padding:4px 7px;border-radius:7px;background:${sk.isAdded ? 'rgba(139,92,246,0.16)' : 'rgba(10,14,23,0.55)'};border:1px solid ${sk.isAdded ? 'rgba(192,132,252,0.42)' : 'rgba(74,222,128,0.28)'};">
                        <div style="display:flex;align-items:center;gap:6px;min-width:0;">
                          ${sk.iconUrl
                            ? `<img src="${esc(sk.iconUrl)}" alt="${esc(sk.skillName)}" referrerpolicy="no-referrer" class="skill-icon-sm" style="width:20px;height:20px;border-radius:4px;object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;color:#4ade80;font-size:0.85em;flex-shrink:0;">✦</span>`
                            : `<span style="color:${sk.isAdded ? '#e9d5ff' : '#4ade80'};font-size:0.85em;flex-shrink:0;">✦</span>`}
                          <span style="font-size:0.8em;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(sk.skillName)}">${esc(sk.skillName)}</span>
                        </div>
                        <span class="mono" style="font-size:0.78em;font-weight:800;color:${sk.isAdded ? '#e9d5ff' : '#4ade80'};flex-shrink:0;">+${sk.bonusLevel}</span>
                      </div>`).join('')}
                  </div>`
                : `<div style="font-size:0.76em;color:var(--text-muted);">${ui.deepHydrating ? t('Lade Skill-Boni…', 'Loading skill bonuses…') : t('Keine Skill-Boni gerollt', 'No skill bonuses rolled')}</div>`}
              <div style="margin-top:7px;font-size:0.68em;color:var(--text-muted);display:flex;justify-content:flex-end;">
                <span>🔍 ${t('Klicken für Soul Binding Tooltip', 'Click for Soul Binding tooltip')}</span>
              </div>
            </div>
          </div>`;
      }).join('')}
    </div>

    <div class="card" style="padding:14px 16px;">
      <h4 style="font-size:0.9rem;margin-bottom:8px;">✦ ${t('Meta Arkana Roll-Berater', 'Meta Arcana Roll Advisor')} (${esc(c.className)})</h4>
      ${Array.isArray(res?.arcanaAdvice) && res.arcanaAdvice.length > 0
        ? `<div style="display:flex;flex-direction:column;gap:5px;font-size:0.82em;color:var(--text-secondary);">
            ${res.arcanaAdvice.map((tip) => `<div>• ${esc(tip)}</div>`).join('')}
          </div>`
        : `<div style="font-size:0.82em;color:var(--text-secondary);">
            ${t('Empfohlen: 4pc Punishing Overture + 2pc Vigor/Magic mit +2/+3 auf deine Haupt-DPS-Skills.', 'Recommended: 4pc Punishing Overture + 2pc Vigor/Magic rolling +2/+3 on your primary DPS skills.')}
          </div>`}
    </div>
  `;
}

function getSpecialtySourceBadge(specInfo, t, { compact = false } = {}) {
  const isStigma = Boolean(specInfo?.isStigma);
  if (specInfo.isLivePlayNc) {
    return {
      style: 'background:rgba(34,197,94,0.16);color:#86efac;border:1px solid rgba(34,197,94,0.42);',
      label: '✓ PlayNC Live',
      shortLabel: '✓ PlayNC'
    };
  }
  if (specInfo.isObservedLive) {
    return {
      style: 'background:rgba(16,185,129,0.2);color:#6ee7b7;border:1px solid rgba(52,211,153,0.58);',
      label: compact
        ? '📡 In-Game DB (Live)'
        : `📡 In-Game DB (Live) (${specInfo.selectedCount}/${Math.max(specInfo.unlockedPickSlots, specInfo.selectedCount)})`,
      shortLabel: '📡 In-Game DB'
    };
  }
  if (specInfo.isKiskApi) {
    return {
      style: 'background:rgba(56,189,248,0.2);color:#7dd3fc;border:1px solid rgba(56,189,248,0.58);',
      label: compact
        ? '🌐 kisk.app API'
        : `🌐 kisk.app API (${specInfo.selectedCount}/${Math.max(specInfo.unlockedPickSlots, specInfo.selectedCount)})`,
      shortLabel: '🌐 kisk.app API'
    };
  }
  if (specInfo.isKiskMeta) {
    return {
      style: 'background:rgba(129,140,248,0.18);color:#c7d2fe;border:1px solid rgba(129,140,248,0.52);',
      label: compact
        ? '🌐 Community Meta'
        : `🌐 Community Meta (${specInfo.selectedCount}/${Math.max(specInfo.unlockedPickSlots, specInfo.selectedCount)})`,
      shortLabel: '🌐 Community Meta'
    };
  }
  if (specInfo.isLocalSaved) {
    return {
      style: 'background:rgba(245,158,11,0.16);color:#fde047;border:1px solid rgba(251,191,36,0.45);',
      label: `★ ${t('Manuell', 'Manual')} (${specInfo.selectedCount}/${Math.max(specInfo.unlockedPickSlots, specInfo.selectedCount)})`,
      shortLabel: `★ ${t('Manuell', 'Manual')}`
    };
  }
  if (isStigma) {
    return {
      style: 'background:rgba(168,85,247,0.16);color:#e9d5ff;border:1px solid rgba(168,85,247,0.45);',
      label: `✦ ${t('4 Stigma-Stufen', '4 Stigma Tiers')}`,
      shortLabel: `✦ ${t('4 Stufen', '4 Tiers')}`
    };
  }
  return {
    style: 'background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.38);',
    label: `📡 ${t('Auto-Sync DB', 'Auto-Sync DB')}`,
    shortLabel: '📡 Auto-Sync'
  };
}

function renderSkillSpecialtyDrawer(sk, specInfo, accent, t) {
  const isStigma = Boolean(specInfo?.isStigma);
  const srcBadge = getSpecialtySourceBadge(specInfo, t);
  const obsMeta = specInfo.observedMeta;
  const isAutoLive = specInfo.isObservedLive || specInfo.isKiskApi;

  return `
    <div class="skill-spec-drawer">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;padding-bottom:7px;border-bottom:1px solid rgba(148,163,184,0.16);">
        <div style="display:flex;align-items:center;gap:7px;min-width:0;flex-wrap:wrap;">
          <span style="color:#fbbf24;font-size:0.88em;">✦</span>
          <strong style="font-size:0.82em;color:var(--text-primary);">
            ${isStigma
              ? t('4 Stigma-Spezialitäten (+5 / +10 / +15 / +20)', '4 Stigma Specialties (+5 / +10 / +15 / +20)')
              : t('5 Skill-Spezialitäten', '5 Skill Specialties')}
          </strong>
          <span class="pill mono" style="font-size:0.69em;padding:2px 7px;">
            ${isStigma
              ? `${specInfo.unlockedCount}/4 ${t('Stufen frei', 'Tiers Unlocked')}`
              : (specInfo.selectedCount > 0
                  ? `${specInfo.selectedCount}/${Math.max(specInfo.unlockedPickSlots, specInfo.selectedCount)} ${t('Aktiv', 'Active')}`
                  : `${specInfo.unlockedPickSlots}/3 ${t('Slots frei', 'Slots Open')}`)}
          </span>
        </div>
        <span class="badge" style="font-size:0.68em;padding:2px 8px;${srcBadge.style}">
          ${srcBadge.label}
        </span>
      </div>

      ${(isAutoLive && obsMeta && (obsMeta.casts > 0 || obsMeta.skillCode > 0 || obsMeta.evidence?.length > 0)) ? `
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;margin-top:7px;padding:5px 8px;border-radius:6px;background:${specInfo.isKiskApi ? 'rgba(56,189,248,0.1)' : 'rgba(16,185,129,0.1)'};border:1px solid ${specInfo.isKiskApi ? 'rgba(56,189,248,0.34)' : 'rgba(52,211,153,0.34)'};font-size:0.69em;color:${specInfo.isKiskApi ? '#bae6fd' : '#a7f3d0'};">
          <span>${specInfo.isKiskApi ? '🌐' : '📡'} <strong>${specInfo.isKiskApi ? 'kisk.app API' : t('In-Game Kampfdaten-DB', 'In-Game Combat DB')}:</strong></span>
          ${obsMeta.casts > 0 ? `<span class="pill mono" style="font-size:0.92em;padding:1px 6px;border-color:rgba(52,211,153,0.45);">${obsMeta.casts}x ${t('erkannt', 'observed')}</span>` : ''}
          ${obsMeta.skillCode > 0 ? `<span class="pill mono" style="font-size:0.92em;padding:1px 6px;border-color:rgba(56,189,248,0.45);">#${obsMeta.skillCode}</span>` : ''}
          ${(obsMeta.evidence || []).slice(0, 4).map((ev) => `<span class="pill" style="font-size:0.92em;padding:1px 6px;border-color:rgba(52,211,153,0.35);color:#d1fae5;">✦ ${esc(ev)}</span>`).join('')}
        </div>` : ''}

      <div class="skill-spec-drawer-list">
        ${specInfo.slots.map((sp) => {
          const stateCls = sp.selected ? 'is-selected' : (sp.unlocked ? 'is-unlocked' : 'is-locked');
          const nameColor = sp.selected ? (specInfo.isObservedLive ? '#a7f3d0' : specInfo.isKiskApi ? '#bae6fd' : '#fef08a') : (sp.unlocked ? 'var(--text-primary)' : 'var(--text-muted)');
          const selectedTag = specInfo.isObservedLive
            ? '📡 In-Game DB'
            : specInfo.isKiskApi
              ? '🌐 kisk.app API'
              : specInfo.isKiskMeta
                ? '🌐 Meta'
                : `✓ ${t('Aktiv', 'Active')}`;
          const badgeColors = specInfo.isObservedLive
            ? 'background:rgba(16,185,129,0.22);color:#6ee7b7;border:1px solid rgba(52,211,153,0.6);'
            : specInfo.isKiskApi
              ? 'background:rgba(56,189,248,0.22);color:#7dd3fc;border:1px solid rgba(56,189,248,0.6);'
              : specInfo.isKiskMeta
                ? 'background:rgba(129,140,248,0.22);color:#c7d2fe;border:1px solid rgba(129,140,248,0.6);'
                : 'background:rgba(245,158,11,0.24);color:#fde047;border:1px solid rgba(251,191,36,0.65);';
          const statusBadge = sp.selected
            ? `<span class="badge" style="${badgeColors}font-size:0.64em;padding:2px 7px;">${selectedTag}</span>`
            : (sp.unlocked
                ? `<span class="badge" style="background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.38);font-size:0.64em;padding:1px 6px;">${isStigma ? `✓ ${t('Aktiv', 'Active')}` : t('Freigeschaltet', 'Unlocked')}</span>`
                : `<span class="badge" style="background:rgba(148,163,184,0.1);color:#94a3b8;border:1px solid rgba(148,163,184,0.24);font-size:0.64em;padding:1px 6px;">🔒 ${isStigma ? `+${sp.unlockLevel}` : `Lv.${sp.unlockLevel}`}</span>`);
          return `
            <div class="skill-spec-item ${stateCls}">
              <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
                <div style="display:flex;align-items:center;gap:6px;min-width:0;">
                  <span class="skill-spec-pip ${stateCls}${isStigma ? ' is-stigma' : ''}">${esc(sp.pipLabel || sp.roman)}</span>
                  ${sp.iconUrl
                    ? `<img src="${esc(sp.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:22px;height:22px;border-radius:5px;object-fit:cover;border:1px solid rgba(148,163,184,0.3);flex-shrink:0;" onerror="this.style.display='none';" />`
                    : ''}
                  <span style="font-size:0.78em;font-weight:700;color:${nameColor};line-height:1.25;word-break:break-word;">${esc(sp.name)}</span>
                </div>
                <span class="mono" style="font-size:0.67em;color:${sp.unlocked || sp.selected ? '#cbd5e1' : '#64748b'};font-weight:700;flex-shrink:0;">${isStigma ? `+${sp.unlockLevel}` : `Lv.${sp.unlockLevel}`}</span>
              </div>
              <div style="font-size:0.72em;color:var(--text-secondary);line-height:1.38;">${esc(sp.description)}</div>
              <div style="display:flex;align-items:center;justify-content:flex-end;margin-top:auto;padding-top:2px;">
                ${statusBadge}
              </div>
            </div>`;
        }).join('')}
      </div>

      ${(!specInfo.isLivePlayNc || specInfo.note) ? `
        <div style="display:flex;align-items:flex-start;gap:7px;margin-top:9px;padding:7px 9px;border-radius:7px;background:${specInfo.isObservedLive ? 'rgba(16,185,129,0.09)' : specInfo.isKiskApi ? 'rgba(56,189,248,0.1)' : specInfo.isKiskMeta ? 'rgba(129,140,248,0.1)' : 'rgba(56,189,248,0.08)'};border:1px solid ${specInfo.isObservedLive ? 'rgba(52,211,153,0.34)' : specInfo.isKiskApi ? 'rgba(56,189,248,0.36)' : specInfo.isKiskMeta ? 'rgba(129,140,248,0.34)' : 'rgba(56,189,248,0.26)'};font-size:0.7em;color:${specInfo.isObservedLive ? '#a7f3d0' : specInfo.isKiskApi ? '#bae6fd' : specInfo.isKiskMeta ? '#c7d2fe' : '#bae6fd'};line-height:1.42;">
          <span style="flex-shrink:0;">${specInfo.isObservedLive ? '📡' : (specInfo.isKiskApi || specInfo.isKiskMeta) ? '🌐' : 'ℹ'}</span>
          <span>
            ${specInfo.note
              ? esc(specInfo.note)
              : isStigma
                ? t(
                    `Stigmas besitzen exakt 4 Spezialitäts-Stufen (+5 / +10 / +15 / +20). Angezeigt für aktuelles Stigma Lv.${specInfo.skillLevel}.`,
                    `Stigmas have strictly 4 specialty tiers (+5 / +10 / +15 / +20). Shown for current Stigma Lv.${specInfo.skillLevel}.`
                  )
                : t(
                    `Skill-Specialties werden automatisch über In-Game-Kampfdaten (8-Digit Skill-Codes) & die kisk.app API-Datenbank bezogen — kein lokales Speichern nötig.`,
                    `Skill Specialties are automatically synced from in-game combat logs (8-digit skill codes) & the kisk.app API database — no manual local saving required.`
                  )}
          </span>
        </div>` : ''}
    </div>`;
}

function renderSkillsTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const col = getClassColor(ctx, c.className);
  const allSkills = Array.isArray(c.skills) ? c.skills : [];

  const stigmaSkills = Array.isArray(c.stigmaSkills) && c.stigmaSkills.length > 0
    ? c.stigmaSkills
    : allSkills.filter((s) => /^(dp|stigma)$/i.test(String(s.category || '')));
  const equippedStigmas = stigmaSkills.filter((s) => s.equipped && Number(s.skillLevel || 0) > 0);
  const unequippedStigmas = stigmaSkills.filter((s) => !(s.equipped && Number(s.skillLevel || 0) > 0));
  const stigmaStrings = Array.isArray(c.stigmas) ? c.stigmas : [];

  const nonStigma = allSkills.filter((s) => !/^(dp|stigma)$/i.test(String(s.category || '')));
  const passiveSkills = nonStigma.filter((s) => /passive/i.test(String(s.category || '')));
  const activeSkills = nonStigma.filter((s) => !/passive/i.test(String(s.category || '')));
  const observedLiveSkillCount = activeSkills.filter((s) =>
    ['observed-live', 'observed', 'npcap', 'combat-db', 'combat-history'].includes(String(s.specialtySource || '').toLowerCase())
  ).length;
  const kiskApiSkillCount = activeSkills.filter((s) =>
    ['kisk-api', 'kisk-killmail'].includes(String(s.specialtySource || '').toLowerCase())
  ).length;
  const kiskMetaSkillCount = activeSkills.filter((s) =>
    ['kisk-meta', 'meta', 'community-meta'].includes(String(s.specialtySource || '').toLowerCase())
  ).length;
  const autoDetectedTotal = observedLiveSkillCount + kiskApiSkillCount;

  const renderSkillCard = (sk, accent, { isStigma = false, isPassive = false, group = 'active', idx = 0 } = {}) => {
    const stigmaFlag = isStigmaSkill(sk, isStigma);
    const hasApiSpecs = Array.isArray(sk.specialties) && sk.specialties.length > 0;
    const showSpecialties = !isPassive
      ? (stigmaFlag ? (hasApiSpecs || Boolean(sk.equipped) || Number(sk.skillLevel || 0) > 0) : true)
      : hasApiSpecs;
    const skillKey = `${group}:${sk.id || sk.name || idx}:${idx}`;
    const isExpanded = showSpecialties && ui.expandedSkillKey === skillKey;
    const specInfo = showSpecialties ? normalizeSkillSpecialties(sk, ctx, { isStigma: stigmaFlag }) : null;
    const srcBadge = specInfo ? getSpecialtySourceBadge(specInfo, t, { compact: true }) : null;
    const showCompactSourcePill = Boolean(
      specInfo && !specInfo.isStigma && (specInfo.isLivePlayNc || specInfo.isObservedLive || specInfo.isKiskApi || specInfo.isKiskMeta)
    );

    return `
      <div class="panel${showSpecialties ? ' has-skill-specs' : ''}${isExpanded ? ' is-spec-open' : ''}"
        style="padding:9px 11px;min-width:0;border-color:${isExpanded ? '#fbbf24' : (sk.equipped ? `${accent}55` : 'var(--border-subtle)')};background:${sk.equipped ? `${accent}12` : 'rgba(var(--surface-2-rgb),0.55)'};transition:border-color 0.14s ease, background 0.14s ease;">
        <div ${showSpecialties ? `data-toggle-skill-spec="${esc(skillKey)}" role="button" tabindex="0" aria-expanded="${isExpanded ? 'true' : 'false'}"` : ''}
          style="display:flex;flex-direction:column;gap:6px;${showSpecialties ? 'cursor:pointer;' : ''}"
          title="${showSpecialties ? esc(stigmaFlag ? t('Klicken für 4 Stigma-Stufen (+5 / +10 / +15 / +20)', 'Click to view 4 Stigma tiers (+5 / +10 / +15 / +20)') : t('Klicken für 5 Skill-Spezialitäten & Datenbank-Details', 'Click to view all 5 Skill Specialties & DB details')) : ''}">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;min-width:0;">
            <div style="display:flex;align-items:center;gap:8px;min-width:0;">
              ${sk.iconUrl
                ? `<img src="${esc(sk.iconUrl)}" alt="${esc(sk.name)}" referrerpolicy="no-referrer"
                    style="width:30px;height:30px;border-radius:6px;object-fit:cover;border:1px solid ${accent}66;background:rgba(0,0,0,0.4);flex-shrink:0;"
                    onerror="this.style.display='none';" />`
                : `<div style="width:30px;height:30px;border-radius:6px;border:1px solid ${accent}44;background:${accent}18;display:grid;place-items:center;font-size:0.75em;color:${accent};flex-shrink:0;">${stigmaFlag ? '✦' : '⚡'}</div>`}
              <div style="min-width:0;">
                <div style="font-size:0.84em;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(sk.name)}</div>
                <div style="font-size:0.7em;color:var(--text-muted);">${esc(sk.category || (stigmaFlag ? 'Stigma' : 'Active'))}${sk.equipped ? ` · ${t('Ausgerüstet', 'Equipped')}` : ''}</div>
              </div>
            </div>
            <div style="display:flex;align-items:center;gap:6px;flex-shrink:0;">
              <span class="badge mono" style="background:${accent}20;color:${accent};border:1px solid ${accent}50;font-size:0.74em;padding:2px 7px;">
                Lv.${Number(sk.skillLevel || 1)}
              </span>
              ${showSpecialties ? `<span style="font-size:0.74em;color:${isExpanded ? '#fbbf24' : 'var(--text-muted)'};">${isExpanded ? '▴' : '▾'}</span>` : ''}
            </div>
          </div>

          ${showSpecialties && specInfo ? `
            <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;flex-wrap:wrap;padding-top:5px;border-top:1px dashed rgba(148,163,184,0.16);">
              <div class="skill-spec-row" style="margin-top:0;">
                ${specInfo.slots.map((sp) => {
                  const stateCls = sp.selected ? 'is-selected' : (sp.unlocked ? 'is-unlocked' : 'is-locked');
                  const stateLabel = sp.selected
                    ? (specInfo.isObservedLive ? '📡 In-Game DB (Live)' : specInfo.isKiskApi ? '🌐 kisk.app API' : specInfo.isKiskMeta ? '🌐 Community Meta' : t('✓ Aktiv', '✓ Active'))
                    : (sp.unlocked ? t('Freigeschaltet', 'Unlocked') : t('Gesperrt', 'Locked'));
                  const lvlText = specInfo.isStigma ? `+${sp.unlockLevel}` : `Lv.${sp.unlockLevel}`;
                  const pipTitle = `${sp.pipLabel}. ${sp.name} (${lvlText}) — ${stateLabel}${sp.description ? `\n${sp.description}` : ''}`;
                  const extraStyle = sp.selected && specInfo.isObservedLive
                    ? 'border-color:rgba(52,211,153,0.88);background:rgba(16,185,129,0.28);color:#6ee7b7;'
                    : sp.selected && specInfo.isKiskApi
                      ? 'border-color:rgba(56,189,248,0.88);background:rgba(56,189,248,0.26);color:#7dd3fc;'
                      : sp.selected && specInfo.isKiskMeta
                        ? 'border-color:rgba(129,140,248,0.85);background:rgba(129,140,248,0.24);color:#c7d2fe;'
                        : '';
                  return `<span class="skill-spec-pip ${stateCls}${specInfo.isStigma ? ' is-stigma' : ''}" style="${extraStyle}" title="${esc(pipTitle)}">${esc(sp.pipLabel)}</span>`;
                }).join('')}
              </div>
              <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
                ${showCompactSourcePill && srcBadge ? `<span class="badge" style="font-size:0.61em;padding:1px 6px;${srcBadge.style}">${srcBadge.shortLabel}</span>` : ''}
                <span class="mono" style="font-size:0.68em;color:${specInfo.isObservedLive ? '#6ee7b7' : specInfo.isKiskApi ? '#7dd3fc' : specInfo.isKiskMeta ? '#c7d2fe' : specInfo.selectedCount > 0 ? '#fde047' : 'var(--text-muted)'};font-weight:${specInfo.selectedCount > 0 ? '700' : '500'};">
                  ${specInfo.isStigma
                    ? (specInfo.selectedCount > 0
                        ? `★ ${specInfo.selectedCount}/4 ${t('Aktiv', 'Active')}`
                        : `${specInfo.unlockedCount}/4 ${t('Stufen', 'Tiers')}`)
                    : (specInfo.selectedCount > 0
                        ? `${specInfo.selectedCount}/${Math.max(specInfo.unlockedPickSlots, specInfo.selectedCount)}`
                        : `${specInfo.unlockedPickSlots}/3 ${t('Slots', 'Slots')}`)}
                </span>
              </div>
            </div>` : ''}
        </div>
        ${isExpanded && specInfo ? renderSkillSpecialtyDrawer(sk, specInfo, accent, t) : ''}
      </div>
    `;
  };

  return `
    <div class="card" style="padding:14px 16px;margin-bottom:12px;border-left:3px solid #f59e0b;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
        <div style="min-width:0;">
          <h4 style="font-size:0.94rem;">✨ ${t('Ausgerüstete Stigmas', 'Equipped Stigmas')} (${equippedStigmas.length || stigmaStrings.length})</h4>
          <div style="font-size:0.76em;color:var(--text-muted);">${t('Direkt aus PlayNC DP/Stigma-Slots synchronisiert · Klicke ein Stigma für seine 4 Stufen (+5 / +10 / +15 / +20)', 'Synced live from PlayNC DP/Stigma slots · Click any stigma to inspect its 4 tiers (+5 / +10 / +15 / +20)')}</div>
        </div>
        ${c.availableSkillPoints ? `<span class="pill mono">${t('Skillpunkte-Budget', 'Skill Points Budget')}: <strong>${c.availableSkillPoints}</strong></span>` : ''}
      </div>
      ${equippedStigmas.length > 0
        ? `<div class="grid-3" style="gap:8px;align-items:start;">
            ${equippedStigmas.map((sk, idx) => renderSkillCard(sk, '#f59e0b', { isStigma: true, group: 'stigma-eq', idx })).join('')}
          </div>`
        : stigmaStrings.length > 0
          ? `<div style="display:flex;flex-wrap:wrap;gap:6px;">
              ${stigmaStrings.map((s) => `<span class="badge" style="background:rgba(245,158,11,0.14);color:#fbbf24;border:1px solid rgba(245,158,11,0.45);padding:4px 10px;">✨ ${esc(s)}</span>`).join('')}
            </div>`
          : `<div style="font-size:0.84em;color:var(--text-muted);">${t('Keine ausgerüsteten Stigmas gefunden.', 'No equipped stigmas found.')}</div>`}
      ${unequippedStigmas.length > 0 ? `
        <details style="margin-top:10px;">
          <summary style="cursor:pointer;font-size:0.78em;color:var(--text-secondary);">${t(`Weitere verfügbare Stigmas anzeigen (${unequippedStigmas.length})`, `Show other available stigmas (${unequippedStigmas.length})`)}</summary>
          <div class="grid-3" style="gap:7px;margin-top:8px;align-items:start;">
            ${unequippedStigmas.map((sk, idx) => renderSkillCard(sk, '#94a3b8', { isStigma: true, group: 'stigma-un', idx })).join('')}
          </div>
        </details>` : ''}
    </div>

    <div class="grid-2" style="gap:12px;align-items:start;">
      <div class="card" style="padding:14px 16px;min-width:0;overflow:hidden;">
        <div class="armory-skills-header" style="display:flex;align-items:center;justify-content:space-between;gap:6px 12px;flex-wrap:wrap;min-width:0;padding-right:4px;margin-bottom:8px;">
          <h4 style="font-size:0.92rem;margin:0;white-space:nowrap;">⚡ ${t('Aktive Skills', 'Active Skills')} (${activeSkills.length})</h4>
          <div class="skill-spec-legend" style="display:flex;align-items:center;gap:6px 10px;font-size:0.7em;color:var(--text-muted);flex-wrap:wrap;min-width:0;max-width:100%;">
            <span style="white-space:nowrap;"><span style="color:#34d399;font-weight:800;">■</span> In-Game DB</span>
            <span style="white-space:nowrap;"><span style="color:#818cf8;font-weight:800;">■</span> Meta</span>
            <span style="white-space:nowrap;"><span style="color:#38bdf8;font-weight:800;">■</span> ${t('Frei', 'Unlocked')}</span>
            <span style="white-space:nowrap;"><span style="color:#64748b;font-weight:800;">■</span> ${t('Gesperrt', 'Locked')}</span>
          </div>
        </div>
        <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:9px;padding:7px 10px;border-radius:8px;background:${autoDetectedTotal > 0 ? 'rgba(16,185,129,0.09)' : 'rgba(56,189,248,0.08)'};border:1px solid ${autoDetectedTotal > 0 ? 'rgba(52,211,153,0.34)' : 'rgba(56,189,248,0.26)'};font-size:0.72em;">
          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;line-height:1.38;color:${autoDetectedTotal > 0 ? '#a7f3d0' : '#bae6fd'};">
            <span>📡 ${t('Skill-Specialties automatisch aus In-Game-Kampfdaten (8-Digit Skill-Codes) & kisk.app Datenbank synchronisiert', 'Skill Specialties automatically synced from In-Game Combat Logs (8-digit skill codes) & kisk.app Database')}</span>
          </div>
          <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
            ${observedLiveSkillCount > 0 ? `<span class="badge" style="font-size:0.88em;padding:1px 7px;background:rgba(16,185,129,0.2);color:#6ee7b7;border:1px solid rgba(52,211,153,0.52);">📡 ${observedLiveSkillCount} In-Game DB (Live)</span>` : ''}
            ${kiskApiSkillCount > 0 ? `<span class="badge" style="font-size:0.88em;padding:1px 7px;background:rgba(56,189,248,0.2);color:#7dd3fc;border:1px solid rgba(56,189,248,0.52);">🌐 ${kiskApiSkillCount} kisk.app API</span>` : ''}
            ${kiskMetaSkillCount > 0 ? `<span class="badge" style="font-size:0.88em;padding:1px 7px;background:rgba(129,140,248,0.18);color:#c7d2fe;border:1px solid rgba(129,140,248,0.48);">🌐 ${kiskMetaSkillCount} Community Meta</span>` : ''}
            ${ui.observedSpecLoading ? `<span class="pill" style="font-size:0.86em;padding:1px 7px;color:#7dd3fc;">⟳ Sync…</span>` : ''}
          </div>
        </div>
        ${activeSkills.length > 0
          ? `<div data-skills-scroll="active" style="display:flex;flex-direction:column;gap:7px;max-height:560px;overflow-y:auto;padding-right:4px;">
              ${activeSkills.map((sk, idx) => renderSkillCard(sk, col, { isStigma: false, isPassive: false, group: 'active', idx })).join('')}
            </div>`
          : `<div style="font-size:0.84em;color:var(--text-muted);">${t('Keine aktiven Skills verfügbar.', 'No active skills available.')}</div>`}
      </div>
      <div class="card" style="padding:14px 16px;min-width:0;overflow:hidden;">
        <h4 style="font-size:0.92rem;margin-bottom:10px;">🛡 ${t('Passive Skills', 'Passive Skills')} (${passiveSkills.length})</h4>
        ${passiveSkills.length > 0
          ? `<div data-skills-scroll="passive" style="display:flex;flex-direction:column;gap:6px;max-height:560px;overflow-y:auto;padding-right:4px;">
              ${passiveSkills.map((sk, idx) => renderSkillCard(sk, '#38bdf8', { isStigma: false, isPassive: true, group: 'passive', idx })).join('')}
            </div>`
          : `<div style="font-size:0.84em;color:var(--text-muted);">${t('Keine passiven Skills verfügbar.', 'No passive skills available.')}</div>`}
      </div>
    </div>
  `;
}

let _activeDaevGraph = null;

function getValidDaevanionIconUrl(node) {
  const raw = String(node?.iconUrl || '').trim();
  if (!raw || /UT_FWindow_Daevanion_Node_/i.test(raw)) {
    return '';
  }
  return /^https?:\/\/[^/]*playnccdn\.com\//i.test(raw) ? raw : '';
}

function renderDaevanionRuneSvg(node, tier, open, nr, size = 30) {
  const isStart = tier === 'start';
  const isHeroic = nr.key === 'heroic';
  const isUnique = nr.key === 'unique';
  const isSpecialOrRare = nr.key === 'special' || nr.key === 'rare';
  const c = open
    ? (isStart ? '#fde047' : isHeroic ? '#fb923c' : isUnique ? '#60a5fa' : isSpecialOrRare ? '#34d399' : '#e2e8f0')
    : '#64748b';
  const glow = open
    ? (isStart ? '#f59e0b' : isHeroic ? '#ef4444' : isUnique ? '#38bdf8' : isSpecialOrRare ? '#10b981' : '#94a3b8')
    : '#334155';

  if (isStart) {
    return `<svg viewBox="0 0 36 36" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <rect x="4" y="4" width="28" height="28" rx="4" stroke="${c}" stroke-width="1.6" fill="${glow}22"/>
      <polygon points="18,6 22.2,13.8 30,18 22.2,22.2 18,30 13.8,22.2 6,18 13.8,13.8" stroke="${c}" stroke-width="1.6" fill="${c}40"/>
      <circle cx="18" cy="18" r="3.4" fill="${c}"/>
    </svg>`;
  }
  if (isHeroic) {
    return `<svg viewBox="0 0 36 36" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <polygon points="18,4 29,11 29,25 18,32 7,25 7,11" stroke="${c}" stroke-width="1.6" fill="${glow}24"/>
      <polygon points="18,8.5 23.5,18 18,27.5 12.5,18" stroke="${c}" stroke-width="1.5" fill="${c}45"/>
      <circle cx="18" cy="18" r="3.2" fill="${c}"/>
    </svg>`;
  }
  if (isUnique) {
    return `<svg viewBox="0 0 36 36" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <polygon points="18,5 30,18 18,31 6,18" stroke="${c}" stroke-width="1.7" fill="${glow}24"/>
      <polygon points="18,10 25,18 18,26 11,18" stroke="${c}" stroke-width="1.4" fill="${c}38"/>
      <circle cx="18" cy="18" r="2.8" fill="${c}"/>
    </svg>`;
  }
  if (isSpecialOrRare) {
    return `<svg viewBox="0 0 36 36" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <polygon points="18,6 28,18 18,30 8,18" stroke="${c}" stroke-width="1.6" fill="${glow}22"/>
      <circle cx="18" cy="18" r="3.6" stroke="${c}" stroke-width="1.4" fill="${c}44"/>
    </svg>`;
  }
  return `<svg viewBox="0 0 36 36" width="${size}" height="${size}" fill="none" aria-hidden="true">
    <polygon points="18,8 27,18 18,28 9,18" stroke="${c}" stroke-width="1.5" fill="${glow}1e"/>
    <circle cx="18" cy="18" r="2.6" fill="${c}"/>
  </svg>`;
}

function classifyDaevNode(node, isStart, cap) {
  if (isStart) return 'start';
  const nr = strictRarity(node.grade);
  const typeStr = String(node.type || '');
  const effectsStr = Array.isArray(node.effects) ? node.effects.join(' ') : '';
  const isSkillOrCore = cap.isSkill || /skill|core|keystone|legend|empyrean/i.test(typeStr) || /lv\.?\s*\+/i.test(effectsStr);
  if (isSkillOrCore || nr.key === 'heroic' || nr.key === 'unique') return 'keystone';
  if (nr.key === 'special' || nr.key === 'rare' || (Array.isArray(node.effects) && node.effects.length >= 2)) return 'major';
  return 'minor';
}

function buildDaevanionBoardGraph(detail, boardTitle = '') {
  const rawNodes = Array.isArray(detail?.nodes)
    ? detail.nodes.filter((n) => n && String(n.type || '').toLowerCase() !== 'none')
    : [];
  if (rawNodes.length === 0) return null;

  const minR = Math.min(...rawNodes.map((n) => Number(n.row || 0)));
  const maxR = Math.max(...rawNodes.map((n) => Number(n.row || 0)));
  const minC = Math.min(...rawNodes.map((n) => Number(n.col || 0)));
  const maxC = Math.max(...rawNodes.map((n) => Number(n.col || 0)));

  const STRIDE_X = 78;
  const STRIDE_Y = 78;
  const PAD = 58;
  const normNodes = rawNodes.map((n) => {
    const r = Number(n.row || 0) - minR;
    const col = Number(n.col || 0) - minC;
    return {
      ...n,
      _r: r,
      _c: col,
      _x: PAD + col * STRIDE_X,
      _y: PAD + r * STRIDE_Y,
      _cap: compactNodeCaption(n, boardTitle || detail?.boardName || '')
    };
  });

  const boardW = Math.max(260, PAD * 2 + (maxC - minC) * STRIDE_X);
  const boardH = Math.max(260, PAD * 2 + (maxR - minR) * STRIDE_Y);

  // Identify Start / Origin node
  const centerR = (maxR - minR) / 2;
  const centerC = (maxC - minC) / 2;
  let startNode = normNodes.find((n) => /start|origin|center/i.test(String(n.type || '')))
    || normNodes.find((n) => /start|origin/i.test(String(n.name || '')));
  if (!startNode) {
    const openPool = normNodes.filter((n) => n.open);
    const pool = openPool.length > 0 ? openPool : normNodes;
    startNode = pool.reduce((best, cur) => {
      const dCur = Math.hypot(cur._r - centerR, cur._c - centerC);
      const dBest = best ? Math.hypot(best._r - centerR, best._c - centerC) : Infinity;
      return dCur < dBest ? cur : best;
    }, null);
  }

  const nodeById = new Map();
  for (const n of normNodes) {
    n._isStart = Boolean(startNode && Number(n.nodeId) === Number(startNode.nodeId));
    n._tier = classifyDaevNode(n, n._isStart, n._cap);
    nodeById.set(Number(n.nodeId), n);
  }

  const coordMap = new Map(normNodes.map((n) => [`${n._r}:${n._c}`, n]));
  const edges = [];
  const adj = new Map();
  const activeAdj = new Map();
  const pushAdj = (map, aId, bId, edge) => {
    if (!map.has(aId)) map.set(aId, []);
    map.get(aId).push({ to: bId, edge });
  };

  for (const n of normNodes) {
    const right = coordMap.get(`${n._r}:${n._c + 1}`);
    const down = coordMap.get(`${n._r + 1}:${n._c}`);
    const left = coordMap.get(`${n._r}:${n._c - 1}`);
    const diagSE = coordMap.get(`${n._r + 1}:${n._c + 1}`);
    const diagSW = coordMap.get(`${n._r + 1}:${n._c - 1}`);
    const candidates = [];
    if (right) candidates.push(right);
    if (down) candidates.push(down);
    if (diagSE && !right && !down) candidates.push(diagSE);
    if (diagSW && !left && !down) candidates.push(diagSW);

    for (const target of candidates) {
      const aId = Number(n.nodeId);
      const bId = Number(target.nodeId);
      const bothOpen = Boolean(n.open && target.open);
      const frontier = !bothOpen && Boolean(n.open || target.open);
      const edge = { a: n, b: target, aId, bId, bothOpen, frontier };
      edges.push(edge);
      pushAdj(adj, aId, bId, edge);
      pushAdj(adj, bId, aId, edge);
      if (bothOpen) {
        pushAdj(activeAdj, aId, bId, edge);
        pushAdj(activeAdj, bId, aId, edge);
      }
    }
  }

  // BFS from Start along active edges for hover road tracing
  const bfsParentEdge = new Map();
  const bfsParentNode = new Map();
  if (startNode && startNode.open) {
    const startId = Number(startNode.nodeId);
    const visited = new Set([startId]);
    const queue = [startId];
    while (queue.length > 0) {
      const cur = queue.shift();
      const neighbors = activeAdj.get(cur) || [];
      for (const { to, edge } of neighbors) {
        if (!visited.has(to)) {
          visited.add(to);
          bfsParentNode.set(to, cur);
          bfsParentEdge.set(to, edge);
          queue.push(to);
        }
      }
    }
  }

  const activeCount = normNodes.filter((n) => n.open).length;
  return {
    normNodes,
    edges,
    boardW,
    boardH,
    startNode,
    nodeById,
    adj,
    bfsParentNode,
    bfsParentEdge,
    activeCount,
    totalCount: normNodes.length
  };
}

function renderOfficialRuneDaevTile(node, nr, boardTitle = '') {
  const tier = node._tier;
  const open = Boolean(node.open);
  const cap = node._cap || compactNodeCaption(node, boardTitle);

  const isStart = tier === 'start';
  const isHeroic = nr.key === 'heroic';
  const isUnique = nr.key === 'unique';
  const isSpecialOrRare = nr.key === 'special' || nr.key === 'rare';

  const borderCol = isStart
    ? 'rgba(251, 191, 36, 0.94)'
    : isHeroic
      ? 'rgba(249, 115, 22, 0.92)'
      : isUnique
        ? 'rgba(56, 189, 248, 0.9)'
        : isSpecialOrRare
          ? 'rgba(52, 211, 153, 0.85)'
          : 'rgba(212, 180, 118, 0.65)';

  const bgGrad = isStart
    ? 'radial-gradient(circle at 50% 35%, rgba(251, 191, 36, 0.34), rgba(20, 14, 7, 0.96) 74%)'
    : isHeroic
      ? 'radial-gradient(circle at 50% 35%, rgba(234, 88, 12, 0.38), rgba(18, 12, 16, 0.97) 75%)'
      : isUnique
        ? 'radial-gradient(circle at 50% 35%, rgba(14, 116, 144, 0.4), rgba(10, 16, 28, 0.97) 75%)'
        : isSpecialOrRare
          ? 'radial-gradient(circle at 50% 35%, rgba(16, 185, 129, 0.32), rgba(10, 20, 22, 0.97) 75%)'
          : 'radial-gradient(circle at 50% 35%, rgba(212, 180, 118, 0.2), rgba(12, 15, 22, 0.97) 75%)';

  const valColor = isStart
    ? '#fef08a'
    : isHeroic
      ? '#fed7aa'
      : isUnique
        ? '#e0f2fe'
        : isSpecialOrRare
          ? '#d1fae5'
          : '#f8fafc';

  const statColor = isStart
    ? '#fde68a'
    : isHeroic
      ? '#fdba74'
      : isUnique
        ? '#7dd3fc'
        : isSpecialOrRare
          ? '#6ee7b7'
          : '#cbd5e1';

  const pillBg = isHeroic
    ? 'rgba(234, 88, 12, 0.38)'
    : isUnique
      ? 'rgba(14, 116, 144, 0.42)'
      : 'rgba(245, 158, 11, 0.34)';

  const runeSvg = renderDaevanionRuneSvg(node, tier, open, nr, isStart ? 46 : isHeroic ? 44 : 40);

  let inTileHtml = '';
  if (isStart) {
    const boardShort = trimAtWordBoundary(cap.line1 || boardTitle || 'Start', 10);
    inTileHtml = `
      <span class="daev-rune-in-star">★</span>
      <span class="daev-rune-in-board">${esc(boardShort)}</span>
      <span class="daev-rune-in-start-tag">START</span>`;
  } else if (cap.isSkill) {
    const skillName = trimAtWordBoundary(cap.line1 || node.name || 'Skill', 20);
    const pillVal = cap.line2 || '+1';
    inTileHtml = `
      <span class="daev-rune-in-skill">${esc(skillName)}</span>
      <span class="daev-rune-in-pill">${esc(pillVal)}</span>`;
  } else if (cap.line1 && cap.line2) {
    inTileHtml = `
      <span class="daev-rune-in-val">${esc(cap.line1)}</span>
      <span class="daev-rune-in-stat">${esc(cap.line2)}</span>`;
  } else {
    const single = cap.line1 || cap.text || 'Node';
    inTileHtml = `<span class="daev-rune-in-skill">${esc(single)}</span>`;
  }

  return `
    <span class="daev-rune-stone" style="--tile-border:${borderCol};--tile-bg:${bgGrad};--tile-val-color:${valColor};--tile-stat-color:${statColor};--tile-pill-bg:${pillBg};">
      <span class="daev-rune-watermark" aria-hidden="true">${runeSvg}</span>
      <span class="daev-rune-in-body">${inTileHtml}</span>
    </span>
  `;
}

function renderArmoryConstellationBoard(detail, ctx, boardKey, boardTitle = '') {
  const graph = buildDaevanionBoardGraph(detail, boardTitle);
  _activeDaevGraph = graph;
  if (!graph) {
    return `<div style="padding:36px;text-align:center;color:var(--text-muted);">${ctx.t('Keine Nodes in diesem Board gefunden.', 'No nodes found in this board.')}</div>`;
  }

  const { normNodes, edges, boardW, boardH } = graph;
  const inactiveEdges = edges.filter((e) => !e.bothOpen);
  const activeEdges = edges.filter((e) => e.bothOpen);

  // Compute an immediate sensible initial estimate so first paint is already close before rAF exact-fit
  let zoom = Number(ui.boardZoom || 0.9);
  let panX = Number(ui.boardPanX || 0);
  let panY = Number(ui.boardPanY || 0);
  if (ui.boardAutoFitKey !== boardKey) {
    const estW = 940;
    const estH = 680;
    zoom = Math.max(0.42, Math.min(1.45, Math.min((estW - 28) / boardW, (estH - 28) / boardH)));
    panX = Math.round((estW - boardW * zoom) / 2);
    panY = Math.round((estH - boardH * zoom) / 2);
  }

  return `
    <div class="daev-board-viewport"
      data-daev-viewport
      data-daev-board-key="${esc(boardKey)}"
      data-daev-board-w="${boardW}"
      data-daev-board-h="${boardH}"
      style="position:relative;width:100%;height:clamp(600px, 74vh, 800px);min-height:600px;overflow:hidden;padding:0;user-select:none;touch-action:none;">
      <div class="daev-board-canvas${ui.boardShowLabels ? ' show-rune-labels' : ''}"
        data-daev-canvas
        style="position:absolute;top:0;left:0;margin:0;width:${boardW}px;height:${boardH}px;transform:translate(${panX}px, ${panY}px) scale(${zoom});transform-origin:0 0;transition:none;">
        <svg class="daev-svg-edges" width="${boardW}" height="${boardH}" viewBox="0 0 ${boardW} ${boardH}" style="z-index:1;">
          <defs>
            <linearGradient id="daevPathGrad" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" stop-color="#38bdf8" />
              <stop offset="50%" stop-color="#60a5fa" />
              <stop offset="100%" stop-color="#818cf8" />
            </linearGradient>
            <linearGradient id="daevPathHoverGrad" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" stop-color="#e0f2fe" />
              <stop offset="50%" stop-color="#38bdf8" />
              <stop offset="100%" stop-color="#c4b5fd" />
            </linearGradient>
            <filter id="daevGlowBlur" x="-30%" y="-30%" width="160%" height="160%">
              <feGaussianBlur stdDeviation="3.2" result="blur" />
            </filter>
          </defs>

          <!-- Layer 1: Ultra-subtle Unskilled Lattice & Frontier Dashed Edges -->
          <g class="daev-layer-inactive">
            ${inactiveEdges.map((e) => e.frontier
              ? `<line class="daev-path-inactive" x1="${e.a._x}" y1="${e.a._y}" x2="${e.b._x}" y2="${e.b._y}" style="stroke:rgba(129,140,248,0.38);stroke-width:2.0;" stroke-dasharray="4 4" stroke-linecap="round" />`
              : `<line class="daev-path-inactive" x1="${e.a._x}" y1="${e.a._y}" x2="${e.b._x}" y2="${e.b._y}" style="stroke:rgba(148,163,184,0.18);stroke-width:1.4;" stroke-linecap="round" />`
            ).join('')}
          </g>

          <!-- Layer 2: Skilled Active Roads — Outer Luminous Cyan/Indigo Glow -->
          <g class="daev-layer-active-glow">
            ${activeEdges.map((e) =>
              `<line class="daev-path-glow" x1="${e.a._x}" y1="${e.a._y}" x2="${e.b._x}" y2="${e.b._y}" style="stroke:#38bdf8;stroke-width:6.8;stroke-opacity:0.32;" stroke-linecap="round" filter="url(#daevGlowBlur)" />`
            ).join('')}
          </g>

          <!-- Layer 3: Skilled Active Roads — Razor-Sharp Inner Bright Core -->
          <g class="daev-layer-active-core">
            ${activeEdges.map((e) =>
              `<line class="daev-path-core" x1="${e.a._x}" y1="${e.a._y}" x2="${e.b._x}" y2="${e.b._y}" style="stroke:url(#daevPathGrad);stroke-width:2.8;stroke-opacity:0.96;" stroke-linecap="round" />
               <line x1="${e.a._x}" y1="${e.a._y}" x2="${e.b._x}" y2="${e.b._y}" style="stroke:rgba(224,242,254,0.55);stroke-width:1.0;" stroke-linecap="round" />`
            ).join('')}
          </g>

          <!-- Layer 4: Dynamic Hover / Selected Path Highlight -->
          <g data-daev-highlight-layer></g>
        </svg>

        ${normNodes.map((node) => {
          const nr = strictRarity(node.grade);
          const isSel = Number(ui.selectedNodeId) === Number(node.nodeId);
          const stateCls = node.open ? 'is-active' : 'is-locked';
          const isKeystone = node._tier === 'keystone';
          const isStart = node._tier === 'start';
          const glowCol = isStart
            ? 'rgba(251,191,36,0.72)'
            : isKeystone && nr.key === 'heroic'
              ? 'rgba(239,68,68,0.72)'
              : isKeystone
                ? 'rgba(245,158,11,0.7)'
                : `${nr.color}aa`;
          return `
            <button type="button"
              data-daev-node="${esc(node.nodeId)}"
              data-daev-node-id="${esc(node.nodeId)}"
              class="daev-rune-tile daev-rune-${node._tier} daev-grade-${nr.key} daev-tier-${node._tier} ${stateCls} ${isKeystone ? 'is-skill is-keystone' : ''} ${isSel ? 'is-selected' : ''}"
              style="left:${node._x}px; top:${node._y}px; --tile-glow:${glowCol}; --node-glow:${glowCol}; --node-color:${nr.color}; z-index:${isStart ? 6 : isKeystone ? 5 : (node.open ? 4 : 2)};">
              ${renderOfficialRuneDaevTile(node, nr, boardTitle || detail?.boardName || '')}
            </button>`;
        }).join('')}
      </div>

      <!-- Floating Hover Tooltip Card (Updated dynamically at 60fps without re-rendering DOM) -->
      <div class="daev-hover-card" data-daev-hover-card style="display:none;pointer-events:none;"></div>
    </div>
  `;
}

function applyDaevanionTransform(viewport, { updateReadout = true } = {}) {
  if (!viewport) return;
  const canvas = viewport.querySelector('[data-daev-canvas]');
  if (!canvas) return;
  const z = Math.max(0.32, Math.min(1.85, Number(ui.boardZoom || 0.9)));
  const px = Math.round(Number(ui.boardPanX || 0));
  const py = Math.round(Number(ui.boardPanY || 0));
  canvas.style.transform = `translate(${px}px, ${py}px) scale(${z})`;
  if (updateReadout) {
    const readout = viewport.closest('.card, .daev-armory-fullscreen')?.querySelector('[data-daev-zoom-readout]');
    if (readout) readout.textContent = `${Math.round(z * 100)}%`;
  }
}

function fitDaevanionViewport(viewport, { markFitted = true } = {}) {
  if (!viewport) return;
  const boardW = Number(viewport.getAttribute('data-daev-board-w') || 0);
  const boardH = Number(viewport.getAttribute('data-daev-board-h') || 0);
  const boardKey = viewport.getAttribute('data-daev-board-key') || '';
  if (!boardW || !boardH) return;
  const vw = viewport.clientWidth || 940;
  const vh = viewport.clientHeight || 680;
  const padX = 24;
  const padY = 24;
  const fitZoom = Math.max(0.4, Math.min(1.45, Math.min((vw - padX) / boardW, (vh - padY) / boardH)));
  ui.boardZoom = Math.round(fitZoom * 1000) / 1000;
  ui.boardPanX = Math.round((vw - boardW * ui.boardZoom) / 2);
  ui.boardPanY = Math.round((vh - boardH * ui.boardZoom) / 2);
  if (markFitted) {
    ui.boardAutoFitKey = boardKey;
    ui.boardUserAdjusted = false;
  }
  applyDaevanionTransform(viewport, { updateReadout: true });
}

function renderDaevHoverPath(viewport, nodeId) {
  const layer = viewport?.querySelector('[data-daev-highlight-layer]');
  if (!layer) return;
  if (!nodeId || !_activeDaevGraph) {
    layer.innerHTML = '';
    return;
  }
  const id = Number(nodeId);
  const node = _activeDaevGraph.nodeById.get(id);
  if (!node) {
    layer.innerHTML = '';
    return;
  }

  const edgesToHighlight = [];
  if (node.open && _activeDaevGraph.bfsParentEdge.has(id)) {
    let cur = id;
    let guard = 0;
    while (_activeDaevGraph.bfsParentEdge.has(cur) && guard++ < 300) {
      edgesToHighlight.push(_activeDaevGraph.bfsParentEdge.get(cur));
      cur = _activeDaevGraph.bfsParentNode.get(cur);
    }
  } else {
    const incident = _activeDaevGraph.adj.get(id) || [];
    for (const item of incident) edgesToHighlight.push(item.edge);
  }

  if (edgesToHighlight.length === 0) {
    layer.innerHTML = '';
    return;
  }

  layer.innerHTML = edgesToHighlight.map((e) => `
    <line x1="${e.a._x}" y1="${e.a._y}" x2="${e.b._x}" y2="${e.b._y}"
      stroke="${node.open ? 'url(#daevPathHoverGrad)' : '#fbbf24'}" stroke-width="8" stroke-opacity="0.34" stroke-linecap="round" filter="url(#daevGlowBlur)" />
    <line x1="${e.a._x}" y1="${e.a._y}" x2="${e.b._x}" y2="${e.b._y}"
      stroke="${node.open ? '#e0f2fe' : '#fde047'}" stroke-width="3" stroke-opacity="0.98" stroke-linecap="round" />
  `).join('');
}

function bindDaevanionInteractions(container, ctx) {
  const viewport = container.querySelector('[data-daev-viewport]');
  if (!viewport) return;
  const t = ctx.t || ((de, en) => en);
  const boardKey = viewport.getAttribute('data-daev-board-key') || '';

  // Instant Auto-Fit on Open, Board Switch, or Tab Return (unless user manually panned/zoomed)
  if (ui.boardAutoFitKey !== boardKey || !ui.boardUserAdjusted) {
    requestAnimationFrame(() => {
      if (viewport.isConnected) {
        fitDaevanionViewport(viewport, { markFitted: true });
      }
    });
  } else {
    applyDaevanionTransform(viewport, { updateReadout: true });
  }

  // Highlight selected node path if one is selected
  if (ui.selectedNodeId) {
    renderDaevHoverPath(viewport, ui.selectedNodeId);
  }

  // Fit button
  container.querySelector('[data-armory-daev-fit]')?.addEventListener('click', () => {
    fitDaevanionViewport(viewport, { markFitted: true });
  });

  // In-tile stat text toggle pill (default ON so node stats are immediately readable inside every square tile)
  container.querySelectorAll('[data-armory-daev-labels]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.boardShowLabels = !ui.boardShowLabels;
      const canvas = viewport.querySelector('[data-daev-canvas]');
      if (canvas) canvas.classList.toggle('show-rune-labels', ui.boardShowLabels);
      container.querySelectorAll('[data-armory-daev-labels]').forEach((b) => {
        b.classList.toggle('btn-primary', ui.boardShowLabels);
        b.classList.toggle('btn-ghost', !ui.boardShowLabels);
        b.setAttribute('aria-pressed', ui.boardShowLabels ? 'true' : 'false');
        b.style.borderColor = ui.boardShowLabels ? 'rgba(56,189,248,0.65)' : 'var(--border-subtle)';
      });
    });
  });

  // Zoom +/- buttons around viewport center (smooth live transform, no DOM teardown)
  container.querySelectorAll('[data-armory-daev-zoom]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const delta = Number(btn.getAttribute('data-armory-daev-zoom') || 0);
      const oldZ = Number(ui.boardZoom || 0.7);
      const newZ = Math.max(0.3, Math.min(1.85, Math.round((oldZ + delta) * 100) / 100));
      if (newZ === oldZ) return;
      const cx = viewport.clientWidth / 2;
      const cy = viewport.clientHeight / 2;
      const worldX = (cx - ui.boardPanX) / oldZ;
      const worldY = (cy - ui.boardPanY) / oldZ;
      ui.boardZoom = newZ;
      ui.boardPanX = Math.round(cx - worldX * newZ);
      ui.boardPanY = Math.round(cy - worldY * newZ);
      ui.boardUserAdjusted = true;
      applyDaevanionTransform(viewport, { updateReadout: true });
    });
  });

  // Smooth Wheel Zoom toward cursor
  viewport.addEventListener('wheel', (e) => {
    e.preventDefault();
    const rect = viewport.getBoundingClientRect();
    const mx = e.clientX - rect.left;
    const my = e.clientY - rect.top;
    const oldZ = Number(ui.boardZoom || 0.7);
    const factor = e.deltaY < 0 ? 1.12 : 0.89;
    const newZ = Math.max(0.3, Math.min(1.85, Math.round(oldZ * factor * 1000) / 1000));
    if (newZ === oldZ) return;
    const worldX = (mx - ui.boardPanX) / oldZ;
    const worldY = (my - ui.boardPanY) / oldZ;
    ui.boardZoom = newZ;
    ui.boardPanX = Math.round(mx - worldX * newZ);
    ui.boardPanY = Math.round(my - worldY * newZ);
    ui.boardUserAdjusted = true;
    applyDaevanionTransform(viewport, { updateReadout: true });
  }, { passive: false });

  // Drag-to-Pan with click threshold so node clicks stay snappy
  let dragging = false;
  let dragged = false;
  let startX = 0;
  let startY = 0;
  let origPanX = 0;
  let origPanY = 0;

  viewport.addEventListener('pointerdown', (e) => {
    if (e.button !== 0) return;
    dragging = true;
    dragged = false;
    startX = e.clientX;
    startY = e.clientY;
    origPanX = Number(ui.boardPanX || 0);
    origPanY = Number(ui.boardPanY || 0);
    viewport.classList.add('is-panning');
  });

  viewport.addEventListener('pointermove', (e) => {
    if (!dragging) return;
    const dx = e.clientX - startX;
    const dy = e.clientY - startY;
    if (!dragged && Math.hypot(dx, dy) > 5) dragged = true;
    if (!dragged) return;
    ui.boardPanX = origPanX + dx;
    ui.boardPanY = origPanY + dy;
    ui.boardUserAdjusted = true;
    applyDaevanionTransform(viewport, { updateReadout: false });
  });

  const endDrag = () => {
    if (!dragging) return;
    dragging = false;
    viewport.classList.remove('is-panning');
  };
  viewport.addEventListener('pointerup', endDrag);
  viewport.addEventListener('pointercancel', endDrag);
  viewport.addEventListener('pointerleave', endDrag);

  // Node Hover Card + Active Road Highlight + Node Click
  const hoverCard = viewport.querySelector('[data-daev-hover-card]');
  const tierLabels = {
    start: t('Start-Node', 'Start Node'),
    keystone: t('Keystone / Skill', 'Keystone / Skill'),
    major: t('Major Stat', 'Major Stat'),
    minor: t('Minor Node', 'Minor Node')
  };

  viewport.querySelectorAll('[data-daev-node]').forEach((btn) => {
    const nodeId = Number(btn.getAttribute('data-daev-node'));

    btn.addEventListener('mouseenter', () => {
      renderDaevHoverPath(viewport, nodeId);
      const node = _activeDaevGraph?.nodeById?.get(nodeId);
      if (!hoverCard || !node) return;
      const nr = strictRarity(node.grade);
      const effects = Array.isArray(node.effects) ? node.effects : [];
      const iconUrl = getValidDaevanionIconUrl(node);
      const hoverGlyph = iconUrl
        ? `<img src="${esc(iconUrl)}" referrerpolicy="no-referrer" alt="" style="width:24px;height:24px;object-fit:contain;border-radius:5px;background:rgba(15,23,42,0.85);border:1px solid ${nr.border};padding:1px;flex-shrink:0;" onerror="this.style.display='none';" />`
        : `<span style="width:24px;height:24px;border-radius:5px;background:rgba(15,23,42,0.85);border:1px solid ${nr.border};display:grid;place-items:center;flex-shrink:0;">${renderDaevanionRuneSvg(node, node._tier, Boolean(node.open), nr, 18)}</span>`;
      hoverCard.innerHTML = `
        <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:4px;">
          <div style="display:flex;align-items:center;gap:6px;min-width:0;">
            ${hoverGlyph}
            <strong style="font-size:0.84rem;color:${node._tier === 'start' ? '#fde047' : nr.text};line-height:1.2;word-break:break-word;">${esc(node.name || `Node #${node.nodeId}`)}</strong>
          </div>
          <span class="badge" style="font-size:0.62rem;padding:1px 6px;flex-shrink:0;background:${node.open ? 'rgba(56,189,248,0.18)' : 'rgba(148,163,184,0.14)'};color:${node.open ? '#7dd3fc' : '#94a3b8'};border:1px solid ${node.open ? 'rgba(56,189,248,0.48)' : 'rgba(148,163,184,0.3)'};">
            ${node.open ? t('Aktiv', 'Active') : t('Gesperrt', 'Locked')}
          </span>
        </div>
        <div style="font-size:0.7rem;color:var(--text-secondary);margin-bottom:${effects.length ? '6px' : '0'};">
          ${esc(tierLabels[node._tier] || node.type)} · ${nr.label} · (${node.row},${node.col})
        </div>
        ${effects.length > 0
          ? `<div style="display:flex;flex-direction:column;gap:2px;font-size:0.76rem;color:#86efac;white-space:normal;word-break:break-word;">
              ${effects.map((ef) => `<div>✦ ${esc(ef)}</div>`).join('')}
            </div>`
          : `<div style="font-size:0.72rem;color:var(--text-muted);">${t('Klicken zum Inspizieren', 'Click to inspect')}</div>`}
      `;
      hoverCard.style.display = 'block';
      const vRect = viewport.getBoundingClientRect();
      const bRect = btn.getBoundingClientRect();
      const cardW = 264;
      const cardH = hoverCard.offsetHeight || 100;
      let left = bRect.right - vRect.left + 12;
      if (left + cardW > vRect.width - 10) {
        left = Math.max(10, bRect.left - vRect.left - cardW - 12);
      }
      let top = bRect.top - vRect.top - 10;
      top = Math.max(10, Math.min(vRect.height - cardH - 10, top));
      hoverCard.style.left = `${Math.round(left)}px`;
      hoverCard.style.top = `${Math.round(top)}px`;
    });

    btn.addEventListener('mouseleave', () => {
      if (hoverCard) hoverCard.style.display = 'none';
      renderDaevHoverPath(viewport, ui.selectedNodeId || null);
    });

    btn.addEventListener('click', (e) => {
      if (dragged) {
        e.preventDefault();
        e.stopPropagation();
        return;
      }
      ui.selectedNodeId = nodeId;
      draw(container, ctx);
    });
  });

  // Bind single global resize listener to keep auto-fitted boards crisp on window resize
  if (!_daevResizeBound && typeof window !== 'undefined') {
    _daevResizeBound = true;
    let resizeTimer = null;
    window.addEventListener('resize', () => {
      if (resizeTimer) clearTimeout(resizeTimer);
      resizeTimer = setTimeout(() => {
        if (ui.profileTab !== 'daevanion' || ui.boardUserAdjusted) return;
        const vp = _lastMount.container?.querySelector?.('[data-daev-viewport]');
        if (vp && vp.isConnected) {
          fitDaevanionViewport(vp, { markFitted: false });
        }
      }, 120);
    });
  }
}

function renderDaevanionTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const boards = Array.isArray(c.daevanionBoards) ? c.daevanionBoards : [];
  const activeBoardId = ui.selectedBoardId || (boards[0]?.id ?? null);
  const boardKey = activeBoardId ? `${c.id}:${activeBoardId}:${getPlayNcLang()}` : '';
  const detail = activeBoardId ? ui.boardCache[boardKey] : null;
  const nodes = Array.isArray(detail?.nodes) ? detail.nodes : [];
  const inspectedNode = nodes.find((n) => Number(n.nodeId) === Number(ui.selectedNodeId)) || nodes.find((n) => n.open && n.effects?.length) || null;
  const activeNodeCount = nodes.filter((n) => n && String(n.type || '').toLowerCase() !== 'none' && n.open).length;
  const totalNodeCount = nodes.filter((n) => n && String(n.type || '').toLowerCase() !== 'none').length;
  const skillEffects = Array.isArray(detail?.openSkillEffects) ? detail.openSkillEffects : [];
  const statEffects = Array.isArray(detail?.openStatEffects) ? detail.openStatEffects : [];
  const boardTitle = detail?.boardName || boards.find((b) => Number(b.id) === Number(activeBoardId))?.name || `Board #${activeBoardId}`;

  const toolbarControlsHtml = `
    <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
      <span style="display:inline-flex;align-items:center;gap:7px;font-size:0.68em;color:var(--text-muted);margin-right:4px;flex-wrap:wrap;">
        <span style="white-space:nowrap;"><span style="color:#fbbf24;">★</span> Start</span>
        <span style="white-space:nowrap;"><span style="color:#fbbf24;">⬡</span> Keystone</span>
        <span style="white-space:nowrap;"><span style="color:#38bdf8;">━</span> ${t('Geskillter Pfad', 'Skilled Path')}</span>
      </span>
      <button type="button" class="btn btn-xs ${ui.boardShowLabels ? 'btn-primary' : 'btn-ghost'}" data-armory-daev-labels aria-pressed="${ui.boardShowLabels ? 'true' : 'false'}" style="border:1px solid ${ui.boardShowLabels ? 'rgba(56,189,248,0.65)' : 'var(--border-subtle)'};" title="${t('Stat-Texte direkt in den Runen-Kacheln ein-/ausblenden', 'Toggle stat text inside rune tiles')}">🏷 ${t('Texte', 'Labels')}</button>
      <button type="button" class="btn btn-xs btn-primary" data-armory-daev-fit title="${t('Gesamtes Board automatisch einpassen & zentrieren', 'Auto-fit & center 100% of board')}">⊡ ${t('Fit', 'Fit')}</button>
      <button type="button" class="btn btn-xs" data-armory-daev-zoom="-0.15" title="${t('Herauszoomen', 'Zoom out')}">−</button>
      <span class="mono muted" data-daev-zoom-readout style="font-size:0.74em;min-width:38px;text-align:center;">${Math.round((ui.boardZoom || 0.9) * 100)}%</span>
      <button type="button" class="btn btn-xs" data-armory-daev-zoom="0.15" title="${t('Hineinzoomen', 'Zoom in')}">+</button>
      <button type="button" class="btn btn-xs ${ui.boardFullscreen ? 'btn-danger' : 'btn-ghost'}" data-armory-daev-fullscreen style="border:1px solid var(--border-subtle);" title="${t('Vollbild / Theater-Modus umschalten', 'Toggle Fullscreen / Theater Mode')}">
        ${ui.boardFullscreen ? `✕ ${t('Schließen', 'Exit')}` : `⛶ ${t('Vollbild', 'Fullscreen')}`}
      </button>
    </div>
  `;

  const sidePanelHtml = `
    <aside class="daev-side-panel">
      <div class="card daev-side-card">
        <h4 style="margin:0 0 6px;">🔎 ${t('Node-Inspektor', 'Node Inspector')}</h4>
        ${inspectedNode ? (() => {
          const nr = strictRarity(inspectedNode.grade);
          const inspIcon = getValidDaevanionIconUrl(inspectedNode);
          const inspTier = inspectedNode._tier || (/\bstart\b/i.test(String(inspectedNode.type || inspectedNode.name || '')) ? 'start' : 'minor');
          return `
            <div style="display:flex;align-items:center;gap:7px;margin-bottom:6px;">
              ${inspIcon
                ? `<img src="${esc(inspIcon)}" referrerpolicy="no-referrer" alt="" style="width:32px;height:32px;border-radius:7px;border:1px solid ${nr.border};background:rgba(12,18,32,0.9);padding:2px;object-fit:contain;flex-shrink:0;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                   <span style="width:32px;height:32px;border-radius:7px;border:1px solid ${nr.border};background:rgba(12,18,32,0.9);display:none;place-items:center;flex-shrink:0;">${renderDaevanionRuneSvg(inspectedNode, inspTier, Boolean(inspectedNode.open), nr, 22)}</span>`
                : `<span style="width:32px;height:32px;border-radius:7px;border:1px solid ${nr.border};background:rgba(12,18,32,0.9);display:grid;place-items:center;flex-shrink:0;">${renderDaevanionRuneSvg(inspectedNode, inspTier, Boolean(inspectedNode.open), nr, 22)}</span>`}
              <div style="min-width:0;">
                <div style="font-weight:700;font-size:0.8rem;color:${nr.text};line-height:1.2;word-break:break-word;">${esc(inspectedNode.name || `Node #${inspectedNode.nodeId}`)}</div>
                <div style="font-size:0.68rem;color:var(--text-secondary);margin-top:1px;">
                  ${nr.label} · (${inspectedNode.row},${inspectedNode.col}) ·
                  <strong style="color:${inspectedNode.open ? '#4ade80' : '#94a3b8'};">${inspectedNode.open ? t('Aktiv', 'Active') : t('Gesperrt', 'Locked')}</strong>
                </div>
              </div>
            </div>
            ${Array.isArray(inspectedNode.effects) && inspectedNode.effects.length > 0
              ? `<div style="display:flex;flex-direction:column;gap:3px;font-size:0.74rem;padding-top:5px;border-top:1px solid rgba(148,163,184,0.14);white-space:normal;word-break:break-word;">
                  ${inspectedNode.effects.map((ef) => `<div style="color:#86efac;line-height:1.3;">✦ ${esc(ef)}</div>`).join('')}
                </div>`
              : `<div style="font-size:0.72rem;color:var(--text-muted);">${t('Keine Effektdetails für diesen Node.', 'No effect details for this node.')}</div>`}
          `;
        })() : `<div style="font-size:0.72rem;color:var(--text-muted);">${t('Hover für Pfad-Vorschau oder Klick für Details.', 'Hover to trace path or click any node to inspect.')}</div>`}
      </div>

      ${detail && (skillEffects.length > 0 || statEffects.length > 0) ? `
        <div class="card daev-side-card">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:6px;">
            <h4 style="margin:0;">✦ ${t('Aktive Board-Boni', 'Active Bonuses')}</h4>
            <span class="mono muted" style="font-size:0.66rem;">${skillEffects.length + statEffects.length}</span>
          </div>

          ${skillEffects.length > 0 ? `
            <details open style="margin-bottom:${statEffects.length > 0 ? '6px' : '0'};">
              <summary style="cursor:pointer;font-size:0.68rem;text-transform:uppercase;color:#fbbf24;font-weight:700;letter-spacing:0.04em;margin-bottom:4px;user-select:none;">
                ⚡ ${t('Skills', 'Skills')} (${skillEffects.length})
              </summary>
              <div class="daev-bonus-chips">
                ${skillEffects.map((e) => `<span class="daev-bonus-chip" style="border-color:rgba(245,158,11,0.42);color:#fde68a;">⚡ ${esc(e)}</span>`).join('')}
              </div>
            </details>` : ''}

          ${statEffects.length > 0 ? `
            <details ${statEffects.length <= 10 ? 'open' : ''}>
              <summary style="cursor:pointer;font-size:0.68rem;text-transform:uppercase;color:#5eead4;font-weight:700;letter-spacing:0.04em;margin-bottom:4px;user-select:none;">
                ◈ ${t('Stats', 'Stats')} (${statEffects.length})
              </summary>
              <div class="daev-bonus-chips">
                ${statEffects.map((e) => `<span class="daev-bonus-chip">${esc(e)}</span>`).join('')}
              </div>
            </details>` : ''}
        </div>` : ''}
    </aside>
  `;

  if (ui.boardFullscreen && activeBoardId) {
    return `
      <div class="daev-armory-fullscreen">
        <div class="daev-board-toolbar daev-toolbar" style="margin-bottom:0;">
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;min-width:0;">
            <strong style="font-size:0.9rem;">💠 ${esc(boardTitle)}</strong>
            ${totalNodeCount > 0 ? `<span class="pill mono" style="font-size:0.7em;color:#7dd3fc;border-color:rgba(56,189,248,0.4);">${activeNodeCount}/${totalNodeCount} ${t('aktiv', 'active')}</span>` : ''}
            <div style="display:flex;align-items:center;gap:4px;flex-wrap:wrap;">
              ${boards.map((bd) => {
                const selected = Number(activeBoardId) === Number(bd.id);
                return `<button type="button" data-daev-board="${esc(bd.id)}" class="btn btn-xs ${selected ? 'btn-primary' : 'btn-ghost'}" style="${selected ? '' : 'border:1px solid var(--border-subtle);'}">${esc(bd.name)}</button>`;
              }).join('')}
            </div>
          </div>
          ${toolbarControlsHtml}
        </div>
        <div class="armory-daev-grid daev-layout-wide" style="flex:1;min-height:0;">
          <div style="min-width:0;">
            ${ui.boardLoading
              ? `<div style="padding:64px;text-align:center;color:var(--text-secondary);">${t('Lade Daevanion-Konstellation von PlayNC…', 'Loading Daevanion constellation from PlayNC…')}</div>`
              : detail ? renderArmoryConstellationBoard(detail, ctx, boardKey, boardTitle) : ''}
          </div>
          ${sidePanelHtml}
        </div>
      </div>
    `;
  }

  return `
    <div class="card" style="padding:11px 14px;margin-bottom:10px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:8px;">
        <div>
          <h4 style="font-size:0.92rem;margin:0 0 2px;">💠 ${t('Empyrean Lord Daevanion-Boards', 'Empyrean Lord Daevanion Boards')}</h4>
          <div style="font-size:0.74em;color:var(--text-muted);">${t('Klicke ein Board an — alle Nodes, Labels & geskillten Pfade werden automatisch eingepasst.', 'Click any board — all nodes, labels & skilled paths auto-fit cleanly.')}</div>
        </div>
        <button type="button" class="btn btn-primary btn-sm" data-open-prebuilder-daevanion>
          🧪 ${t('Im Daevanion Pre-Builder testen', 'Test in Daevanion Pre-Builder')}
        </button>
      </div>
      ${boards.length === 0
        ? `<div style="font-size:0.84em;color:var(--text-muted);">${t('Keine Daevanion-Boards für diesen Charakter gefunden.', 'No Daevanion boards found for this character.')}</div>`
        : `<div style="display:grid;grid-template-columns:repeat(auto-fit,minmax(148px,1fr));gap:7px;">
            ${boards.map((bd) => {
              const pct = Math.max(0, Math.min(100, Number(bd.openPercent ?? (bd.totalNodeCount > 0 ? Math.round((bd.openNodeCount / bd.totalNodeCount) * 100) : 0))));
              const selected = Number(activeBoardId) === Number(bd.id);
              return `
                <button type="button" data-daev-board="${esc(bd.id)}" style="
                  text-align:left;padding:7px 9px;border-radius:9px;cursor:pointer;
                  background:${selected ? 'rgba(45,212,191,0.14)' : 'rgba(var(--surface-2-rgb),0.7)'};
                  border:1px solid ${selected ? '#2dd4bf' : 'var(--border-subtle)'};
                  color:var(--text-primary);transition:all 0.15s ease;
                ">
                  <div style="display:flex;align-items:center;gap:7px;margin-bottom:5px;">
                    ${bd.iconUrl ? `<img src="${esc(bd.iconUrl)}" referrerpolicy="no-referrer" style="width:22px;height:22px;border-radius:5px;object-fit:cover;" onerror="this.style.display='none';" />` : '<span>💠</span>'}
                    <div style="min-width:0;flex:1;">
                      <div style="font-weight:700;font-size:0.8em;color:${selected ? '#5eead4' : 'var(--text-primary)'};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(bd.name)}</div>
                      <div class="mono" style="font-size:0.69em;color:var(--text-secondary);">${bd.openNodeCount || 0}/${bd.totalNodeCount || 0} (${pct}%)</div>
                    </div>
                  </div>
                  <div style="height:4px;border-radius:999px;background:rgba(148,163,184,0.16);overflow:hidden;">
                    <div style="width:${pct}%;height:100%;background:linear-gradient(90deg,#14b8a6,#5eead4);"></div>
                  </div>
                </button>`;
            }).join('')}
          </div>`}
    </div>

    ${activeBoardId ? `
      <div class="armory-daev-grid daev-layout-wide">
        <div class="card" style="padding:11px 12px;min-width:0;">
          <div class="daev-board-toolbar daev-toolbar" style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:8px;">
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;min-width:0;">
              <h4 style="font-size:0.88rem;margin:0;">${esc(boardTitle)}</h4>
              ${totalNodeCount > 0 ? `<span class="pill mono" style="font-size:0.7em;color:#7dd3fc;border-color:rgba(56,189,248,0.4);">${activeNodeCount}/${totalNodeCount} ${t('aktiv', 'active')}</span>` : ''}
            </div>
            ${toolbarControlsHtml}
          </div>
          ${ui.boardLoading
            ? `<div style="padding:64px;text-align:center;color:var(--text-secondary);">${t('Lade Daevanion-Konstellation von PlayNC…', 'Loading Daevanion constellation from PlayNC…')}</div>`
            : !detail
              ? `<div style="padding:44px;text-align:center;">
                  <button type="button" class="btn btn-primary btn-sm" data-daev-board="${esc(activeBoardId)}">💠 ${t('Board jetzt laden', 'Load Board Now')}</button>
                </div>`
              : renderArmoryConstellationBoard(detail, ctx, boardKey, boardTitle)}
        </div>

        ${sidePanelHtml}
      </div>` : ''}
  `;
}

function renderTitlesTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const owned = Number(c.titlesOwnedCount || 0);
  const total = Number(c.titlesTotalCount || 0);
  const pct = total > 0 ? Math.round((owned / total) * 100) : 0;
  const titles = Array.isArray(c.titles) ? c.titles : [];
  const apiCats = Array.isArray(c.titleCategories) ? c.titleCategories : [];

  const groups = [
    { key: 'Attack', labelDe: 'Angriff-Titel', labelEn: 'Attack Titles', icon: '⚔', color: '#ef4444' },
    { key: 'Defense', labelDe: 'Verteidigung-Titel', labelEn: 'Defense Titles', icon: '🛡', color: '#38bdf8' },
    { key: 'Etc', labelDe: 'Sonstige Titel', labelEn: 'Misc / Etc Titles', icon: '✦', color: '#f59e0b' }
  ];

  const syncNote = c.titleSyncNote || t(
    'Hinweis: Die PlayNC Web-API zählt Basis-Kodex-Titel (Attack / Defense / Etc). Saisonale & Event-Titel (z. B. Transcendence Season) werden nur direkt im Spiel gezählt.',
    'Info: PlayNC Web API reports base Codex titles (Attack / Defense / Etc). Seasonal & event titles (e.g. Transcendence Season) are tracked in-game only.'
  );

  return `
    <div class="card" style="padding:15px 18px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:10px;">
        <div>
          <h4 style="font-size:0.95rem;">🏆 ${t('Titel-Sammlung', 'Title Collection')}</h4>
          ${c.title ? `<div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;font-size:0.8em;color:var(--text-secondary);margin-top:5px;"><span>${t('Aktiver Anzeige-Titel', 'Active Display Title')}:</span> ${renderInGameTitleCrest(c.title, c.titleGrade, titles, { size: 'compact' })}</div>` : ''}
        </div>
        <div style="text-align:right;">
          <div class="mono" style="font-size:1.28rem;font-weight:800;">${owned} <span style="color:var(--text-muted);font-size:0.72em;">/ ${total || '?'}</span></div>
          ${total > 0 ? `<div style="font-size:0.73em;color:#4ade80;">${pct}% ${t('freigeschaltet', 'unlocked')}</div>` : ''}
        </div>
      </div>

      ${total > 0 ? `
        <div style="height:8px;border-radius:999px;background:rgba(148,163,184,0.14);overflow:hidden;margin-bottom:12px;">
          <div style="width:${pct}%;height:100%;background:linear-gradient(90deg, var(--accent), #fbbf24);"></div>
        </div>` : ''}

      <!-- Attack / Defense / Etc Category Progress Bars -->
      <div class="grid-3" style="gap:9px;margin-bottom:11px;">
        ${groups.map(g => {
          const catObj = apiCats.find(x => String(x.category || '').toLowerCase() === g.key.toLowerCase());
          const cOwned = catObj ? Number(catObj.ownedCount || 0) : titles.filter(ti => String(ti.equipCategory || 'Etc').toLowerCase() === g.key.toLowerCase()).length;
          const cTotal = catObj ? Number(catObj.totalCount || 0) : 0;
          const cPct = catObj && catObj.ownedPercent !== undefined
            ? Math.round(Number(catObj.ownedPercent))
            : (cTotal > 0 ? Math.round((cOwned / cTotal) * 100) : 0);
          return `
            <div class="panel" style="padding:8px 11px;border-left:3px solid ${g.color};">
              <div style="display:flex;align-items:center;justify-content:space-between;font-size:0.78em;margin-bottom:5px;">
                <span style="font-weight:700;">${g.icon} ${t(g.labelDe, g.labelEn)}</span>
                <span class="mono" style="color:${g.color};font-weight:700;">${cOwned}${cTotal > 0 ? `/${cTotal}` : ''}</span>
              </div>
              <div style="height:5px;border-radius:999px;background:rgba(148,163,184,0.16);overflow:hidden;">
                <div style="width:${Math.min(100, cPct)}%;height:100%;background:${g.color};"></div>
              </div>
            </div>`;
        }).join('')}
      </div>

      <!-- Crisp Info Badge: PlayNC Web API vs In-Game Seasonal Titles -->
      <div style="display:flex;align-items:flex-start;gap:8px;padding:8px 11px;border-radius:8px;background:rgba(56,189,248,0.09);border:1px solid rgba(56,189,248,0.32);font-size:0.76em;color:#bae6fd;">
        <span style="flex-shrink:0;">ℹ</span>
        <span>${esc(syncNote)}</span>
      </div>
    </div>

    <div class="grid-3" style="gap:12px;">
      ${groups.map((g) => {
        const list = titles.filter((ti) => String(ti.equipCategory || 'Etc').toLowerCase() === g.key.toLowerCase());
        return `
          <div class="card" style="padding:14px;border-top:2px solid ${g.color};">
            <h4 style="font-size:0.9rem;margin-bottom:10px;">${g.icon} ${t(g.labelDe, g.labelEn)} (${list.length})</h4>
            ${list.length === 0
              ? `<div style="font-size:0.8em;color:var(--text-muted);">${t('Kein Titel in dieser Kategorie ausgerüstet.', 'No title equipped in this category.')}</div>`
              : `<div style="display:flex;flex-direction:column;gap:8px;">
                  ${list.map((ti) => {
                    const isEquippedDisplay = Boolean(c.title && String(ti.name || '').trim().toLowerCase() === String(c.title).trim().toLowerCase());
                    const equipStats = Array.isArray(ti.equipStats) ? ti.equipStats.filter(Boolean) : [];
                    const ownedStats = Array.isArray(ti.ownedStats) ? ti.ownedStats.filter(Boolean) : (Array.isArray(ti.bonusStats) ? ti.bonusStats.filter(Boolean) : []);
                    return `
                      <div class="a2-title-card${isEquippedDisplay ? ' is-equipped' : ''}">
                        ${renderInGameTitleCrest(ti.name, ti.grade || 'Unique', titles, { size: 'card', showGradeTag: true })}
                        ${equipStats.length > 0
                          ? `<div class="a2-title-card-stats">
                              ${equipStats.map((st) => `<div class="a2-title-card-stat-row"><span style="color:#fbbf24;">✦</span><span>${esc(st)}</span></div>`).join('')}
                            </div>`
                          : ''}
                        ${ownedStats.length > 0
                          ? `<div class="a2-title-card-stats" style="color:#86efac;">
                              ${ownedStats.map((st) => `<div class="a2-title-card-stat-row"><span>◈</span><span>${esc(st)}</span></div>`).join('')}
                            </div>`
                          : ''}
                        ${(isEquippedDisplay || ti.ownedPercent) ? `
                          <div class="a2-title-card-foot">
                            ${isEquippedDisplay ? `<span style="color:#fde047;font-weight:700;">★ ${t('Angezeigt', 'Displayed')}</span>` : `<span></span>`}
                            ${ti.ownedPercent ? `<span>${t('Besitzrate', 'Owned by')}: <strong class="mono" style="color:var(--text-secondary);">${ti.ownedPercent}%</strong></span>` : ''}
                          </div>` : ''}
                      </div>`;
                  }).join('')}
                </div>`}
          </div>`;
      }).join('')}
    </div>
  `;
}

function renderCompareTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const poolMap = new Map();
  const addCand = (ch) => {
    if ((!ch?.id && !ch?.name) || isDemoCharacter(ch)) return;
    const id = ch.id || ch.name;
    if (!poolMap.has(id)) poolMap.set(id, ch);
  };
  if (c) addCand(c);
  for (const r of ui.roster) addCand(r);
  for (const p of ui.pinned) addCand(p);
  for (const s of ui.results) addCand(s);
  const candidates = Array.from(poolMap.values());

  const idA = ui.compareIds[0] || c?.id || '';
  const idB = ui.compareIds[1] || '';
  const a = ui.compareDetails[idA] || (c?.id === idA ? c : poolMap.get(idA));
  const b = ui.compareDetails[idB] || (c?.id === idB ? c : poolMap.get(idB));

  const renderRows = () => {
    if (!a || !b) {
      return `<div style="padding:26px;text-align:center;color:var(--text-muted);">${t('Wähle oben zwei Charaktere aus (oder suche einen zweiten Spieler und klicke "Vergleichen").', 'Pick two characters above (or search another player and click "Compare").')}</div>`;
    }
    const colA = getClassColor(ctx, a.className);
    const colB = getClassColor(ctx, b.className);
    const resA = getSoulBindingReport(a, 'pve', ctx)?.overallScore || 0;
    const resB = getSoulBindingReport(b, 'pve', ctx)?.overallScore || 0;
    const rows = [
      { label: 'Combat Power', va: a.combatPower || 0, vb: b.combatPower || 0 },
      { label: 'Item Level', va: computeItemLevel(a), vb: computeItemLevel(b) },
      { label: 'Soul Binding Rate (PvE)', va: resA, vb: resB, suffix: '%' },
      { label: 'Level', va: a.level || 0, vb: b.level || 0 },
      { label: t('Angriffskraft', 'Attack Power'), va: a.attackPower || 0, vb: b.attackPower || 0 },
      { label: t('Krit. Treffer', 'Critical Hit'), va: a.critRate || 0, vb: b.critRate || 0 },
      { label: 'Max HP', va: a.maxHp || 0, vb: b.maxHp || 0 },
      { label: t('Titel gesammelt', 'Titles Owned'), va: a.titlesOwnedCount || 0, vb: b.titlesOwnedCount || 0 }
    ];
    return `
      <div style="overflow-x:auto;">
        <table class="table" style="width:100%;">
          <thead>
            <tr>
              <th>${t('Metrik', 'Metric')}</th>
              <th style="text-align:right;color:${colA};">${renderClassIcon(a.className, 16)} ${esc(a.name)} (${esc(a.className || '')})</th>
              <th style="text-align:center;">Δ</th>
              <th style="text-align:left;color:${colB};">${renderClassIcon(b.className, 16)} ${esc(b.name)} (${esc(b.className || '')})</th>
            </tr>
          </thead>
          <tbody>
            ${rows.map((r) => {
              const diff = Number(r.va) - Number(r.vb);
              const dCol = diff > 0 ? '#4ade80' : diff < 0 ? '#f87171' : '#94a3b8';
              const suf = r.suffix || '';
              return `
                <tr>
                  <td>${r.label}</td>
                  <td class="mono" style="text-align:right;font-weight:${diff > 0 ? '800' : '500'};">${fmtNum(ctx, r.va)}${suf}</td>
                  <td class="mono" style="text-align:center;color:${dCol};font-size:0.86em;">${diff === 0 ? '0' : `${diff > 0 ? '+' : ''}${fmtNum(ctx, diff)}${suf}`}</td>
                  <td class="mono" style="text-align:left;font-weight:${diff < 0 ? '800' : '500'};">${fmtNum(ctx, r.vb)}${suf}</td>
                </tr>`;
            }).join('')}
          </tbody>
        </table>
      </div>`;
  };

  return `
    <div class="card" style="padding:15px 16px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:12px;">
        <h4 style="font-size:0.94rem;">⇄ ${t('Charakter-Vergleich', 'Character Comparison')}</h4>
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          <select class="select" data-compare-slot="0" style="min-width:170px;">
            <option value="">— ${t('Charakter A', 'Character A')} —</option>
            ${candidates.map((x) => `<option value="${esc(x.id || x.name)}" ${String(idA) === String(x.id || x.name) ? 'selected' : ''}>${esc(x.name)} (${esc(x.className || '')})</option>`).join('')}
          </select>
          <span style="color:var(--text-muted);font-weight:700;">VS</span>
          <select class="select" data-compare-slot="1" style="min-width:170px;">
            <option value="">— ${t('Charakter B', 'Character B')} —</option>
            ${candidates.map((x) => `<option value="${esc(x.id || x.name)}" ${String(idB) === String(x.id || x.name) ? 'selected' : ''}>${esc(x.name)} (${esc(x.className || '')})</option>`).join('')}
          </select>
        </div>
      </div>
      ${renderRows()}
    </div>
  `;
}

// ==================== MAIN DRAW & EVENT BINDING ====================

function draw(container, ctx) {
  ensureArmoryStyles();
  destroyAllArmory3dViewers();
  const t = ctx.t || ((de, en) => en);
  const c = ui.inspectedChar;

  container.innerHTML = `
    <div data-armory-root>
      ${renderRosterStrip(ctx)}

      <!-- Compact Search Bar -->
      <div class="card" style="padding:10px 12px;margin-bottom:12px;">
        <form data-armory-search-form class="armory-search-grid">
          <input class="input" name="keyword" value="${esc(ui.keyword)}" placeholder="${t('Charaktername suchen…', 'Search character name…')}" />
          <select class="select" name="region">
            ${REGIONS.map((r) => `<option value="${r.id}" ${ui.region === r.id ? 'selected' : ''}>${r.label}</option>`).join('')}
          </select>
          <select class="select" name="serverId">
            <option value="">${t('Alle Server', 'All Servers')}</option>
            ${ui.servers.map((s) => `<option value="${esc(s.id || s.name)}" ${String(ui.serverId) === String(s.id || s.name) ? 'selected' : ''}>${esc(s.name)}</option>`).join('')}
          </select>
          <button type="submit" class="btn btn-primary btn-sm" ${ui.searchLoading ? 'disabled' : ''}>
            ${ui.searchLoading ? t('Suche…', 'Searching…') : `🔍 ${t('Suchen', 'Search')}`}
          </button>
        </form>

        ${ui.searchOpen ? `
          <div style="margin-top:10px;padding-top:10px;border-top:1px solid var(--border-subtle);">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:8px;">
              <span style="font-size:0.78em;font-weight:700;color:var(--text-secondary);display:inline-flex;align-items:center;gap:8px;flex-wrap:wrap;">
                <span>${t('Suchergebnisse', 'Search Results')} (${ui.results.length})</span>
                ${ui.searchWarning ? `<span style="color:#fbbf24;">⚠ ${esc(ui.searchWarning)}</span>` : ''}
              </span>
              <div style="display:flex;align-items:center;gap:6px;">
                ${ui.searchWarning ? `<button type="button" class="btn btn-primary btn-xs" data-retry-search ${ui.searchLoading ? 'disabled' : ''}>↻ ${t('Erneut versuchen', 'Retry')}</button>` : ''}
                <button type="button" class="btn btn-ghost btn-xs" data-close-search>✕ ${t('Schließen', 'Close')}</button>
              </div>
            </div>
            ${ui.searchLoading
              ? `<div style="padding:16px;text-align:center;color:var(--text-muted);">${t('Durchsuche PlayNC Live Armory…', 'Searching PlayNC Live Armory…')}</div>`
              : ui.results.length === 0
                ? `<div style="padding:14px;text-align:center;color:var(--text-muted);font-size:0.84em;">${t('Keine Charaktere gefunden.', 'No characters found.')}</div>`
                : `<div class="grid-3" style="gap:8px;max-height:280px;overflow-y:auto;">
                    ${ui.results.map((r) => {
                      const col = getClassColor(ctx, r.className);
                      const pinned = isPinned(r.id);
                      return `
                        <div class="panel" style="padding:8px 10px;border-left:3px solid ${col};display:flex;align-items:center;justify-content:space-between;gap:8px;">
                          <div style="display:flex;align-items:center;gap:8px;min-width:0;cursor:pointer;flex:1;"
                            data-inspect-char="${esc(r.id)}" data-inspect-region="${esc(r.region || ui.region)}" data-inspect-server-id="${esc(r.serverId || '')}">
                            ${renderAvatar(r, col, 34)}
                            <div style="min-width:0;">
                              <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                                <span style="font-weight:700;font-size:0.86em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(r.name)}</span>
                                ${r.legion ? renderLegionBadge(r.legion, { compact: true, serverId: r.serverId, serverName: r.server, region: r.region || ui.region, faction: r.faction }) : ''}
                              </div>
                              <div style="font-size:0.72em;color:var(--text-secondary);display:flex;align-items:center;gap:4px;margin-top:2px;">
                                ${renderClassIcon(r.className, 13)}
                                <span>${esc(r.className)} · Lv.${r.level || 45} · ${esc(r.server || '')}</span>
                              </div>
                            </div>
                          </div>
                          <div style="display:flex;gap:4px;flex-shrink:0;">
                            <button type="button" class="btn btn-primary btn-xs" data-inspect-char="${esc(r.id)}" data-inspect-region="${esc(r.region || ui.region)}" data-inspect-server-id="${esc(r.serverId || '')}">👁</button>
                            <button type="button" class="btn btn-ghost btn-xs" data-pin-char="${esc(r.id)}">${pinned ? '★' : '☆'}</button>
                          </div>
                        </div>`;
                    }).join('')}
                  </div>`
            }
          </div>` : ''}
      </div>

      ${ui.inspectLoading && !c
        ? `<div class="card" style="padding:44px;text-align:center;color:var(--text-secondary);">✦ ${t('Lade Live Charakter-Profil von PlayNC…', 'Loading live character profile from PlayNC…')}</div>`
        : !c
          ? (ui.inspectError
              ? `<div class="card" style="padding:28px 24px;text-align:center;border-color:rgba(245,158,11,0.5);background:linear-gradient(145deg, rgba(245,158,11,0.08), rgba(15,23,42,0.92));">
                  <div style="font-size:1.05rem;font-weight:800;color:#fbbf24;margin-bottom:6px;">
                    ⚠ ${ui.inspectError.isRateLimit
                      ? t('PlayNC Armory kurzzeitig ausgelastet (HTTP 429)', 'PlayNC Armory temporarily rate-limited (HTTP 429)')
                      : t('PlayNC Charakter-Abruf fehlgeschlagen', 'PlayNC Character Load Failed')}
                  </div>
                  <div style="font-size:0.84em;color:var(--text-secondary);max-width:560px;margin:0 auto 14px;">${esc(ui.inspectError.message)}</div>
                  <button type="button" class="btn btn-primary btn-sm" data-retry-inspect ${ui.inspectLoading ? 'disabled' : ''}>
                    ↻ ${t('Erneut versuchen', 'Retry')}
                  </button>
                </div>`
              : `<div class="card" style="padding:40px;text-align:center;color:var(--text-secondary);">
                  <div style="font-size:1.05rem;font-weight:700;margin-bottom:6px;">🛡 AetherLog Armory</div>
                  <div style="font-size:0.86em;">${t('Wähle oben einen deiner Charaktere aus oder suche einen beliebigen Spieler weltweit.', 'Select one of your characters above or search any player worldwide.')}</div>
                </div>`)
          : `
            ${renderHeroHeader(c, ctx)}
            ${(ui.inspectError || ui.inspectedWarning || ui.deepWarning) ? `
              <div class="card" style="padding:9px 14px;margin-bottom:10px;border-color:rgba(245,158,11,0.48);background:rgba(245,158,11,0.09);color:#fde68a;font-size:0.82em;display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;">
                <span>⚠ ${esc(ui.inspectError?.message || ui.inspectedWarning || ui.deepWarning)}</span>
                <div style="display:flex;align-items:center;gap:6px;flex-shrink:0;">
                  ${ui.deepWarning && !ui.inspectError && !ui.inspectedWarning
                    ? `<button type="button" class="btn btn-primary btn-xs" data-retry-deep ${ui.deepHydrating ? 'disabled' : ''}>↻ ${t('Details neu laden', 'Retry Deep Load')}</button>`
                    : `<button type="button" class="btn btn-primary btn-xs" data-retry-inspect ${ui.inspectLoading ? 'disabled' : ''}>↻ ${t('Erneut versuchen', 'Retry')}</button>`}
                </div>
              </div>` : ''}
            ${ui.profileTab === 'overview' ? renderOverviewTab(c, ctx) : ''}
            ${ui.profileTab === 'daevanion' ? renderDaevanionTab(c, ctx) : ''}
            ${ui.profileTab === 'upgrades' ? renderSoulBindingTab(c, ctx) : ''}
            ${ui.profileTab === 'arcanas' ? renderArcanasTab(c, ctx) : ''}
            ${ui.profileTab === 'skills' ? renderSkillsTab(c, ctx) : ''}
            ${ui.profileTab === 'titles' ? renderTitlesTab(c, ctx) : ''}
            ${ui.profileTab === 'compare' ? renderCompareTab(c, ctx) : ''}
          `
      }

      ${ui.modalItem ? renderInGameGearTooltip(ui.modalItem, ctx) : ''}
      ${ui.legionModal.open ? renderLegionModal(ctx) : ''}
    </div>
  `;

  _lastMount = { container, ctx };
  if (!_escListenerBound && typeof window !== 'undefined') {
    _escListenerBound = true;
    window.addEventListener('keydown', (e) => {
      if (e.key !== 'Escape') return;
      if (ui.modalItem) {
        ui.modalItem = null;
        if (_lastMount.container && _lastMount.ctx && _lastMount.container.querySelector('[data-armory-root]')) {
          draw(_lastMount.container, _lastMount.ctx);
        }
      } else if (ui.boardFullscreen) {
        ui.boardFullscreen = false;
        ui.boardAutoFitKey = '';
        ui.boardUserAdjusted = false;
        if (_lastMount.container && _lastMount.ctx && _lastMount.container.querySelector('[data-armory-root]')) {
          draw(_lastMount.container, _lastMount.ctx);
        }
      } else if (ui.legionModal.open) {
        closeLegionModal(_lastMount.container, _lastMount.ctx);
      }
    });
  }

  bindEvents(container, ctx);
}

function bindEvents(container, ctx) {
  const t = ctx.t || ((de, en) => en);

  // Mount QuestLog-style Dressing Room Character Studio when Overview tab & toggle active
  const viewerHost = container.querySelector('[data-armory-3d-host]');
  if (viewerHost && ui.show3dModel && ui.inspectedChar) {
    const c3d = ui.inspectedChar;
    const charDetail = {
      ...c3d,
      equipment: Array.isArray(c3d.equipment) ? c3d.equipment : [],
      equippedSkins: Array.isArray(c3d.equippedSkins) && c3d.equippedSkins.length > 0
        ? c3d.equippedSkins
        : (Array.isArray(c3d.skins) ? c3d.skins : []),
      skins: Array.isArray(c3d.skins) ? c3d.skins : (Array.isArray(c3d.equippedSkins) ? c3d.equippedSkins : []),
      petWing: c3d.petWing || null,
      profileImageUrl: c3d.profileImageUrl || '',
      className: c3d.className || '',
      race: c3d.race || c3d.faction || '',
      faction: c3d.faction || c3d.race || '',
      combatPower: Number(c3d.combatPower || 0),
      itemLevel: computeItemLevel(c3d)
    };
    mountArmory3dViewer(viewerHost, charDetail, {
      t,
      classColor: getClassColor(ctx, charDetail.className),
      fmtNum: (n) => fmtNum(ctx, n),
      onSelectEquipment: (idx) => {
        const card = container.querySelector(`[data-open-gear-idx="${idx}"]`);
        if (card) {
          card.scrollIntoView({ behavior: 'smooth', block: 'center' });
          card.style.outline = '2px solid #38bdf8';
          setTimeout(() => { if (card) card.style.outline = ''; }, 1400);
        }
      },
      onOpenWeaponTooltip: (idx) => {
        const item = ui.inspectedChar?.equipment?.[idx];
        if (item) {
          ui.modalItem = item;
          draw(container, ctx);
        }
      }
    });
  }

  // Toggle 3D Character Model Viewer
  container.querySelector('[data-toggle-3d-model]')?.addEventListener('click', () => {
    ui.show3dModel = !ui.show3dModel;
    drawPreservingArmoryState(container, ctx);
  });

  // Toggle Daevanion Fullscreen / Theater Mode
  container.querySelector('[data-armory-daev-fullscreen]')?.addEventListener('click', () => {
    ui.boardFullscreen = !ui.boardFullscreen;
    ui.boardAutoFitKey = '';
    ui.boardUserAdjusted = false;
    draw(container, ctx);
  });

  // Open Exact In-Game Gear Tooltip modal (Equipment & Arcanas)
  container.querySelectorAll('[data-open-gear-idx]').forEach((el) => {
    el.addEventListener('click', (e) => {
      e.stopPropagation();
      const idx = Number(el.getAttribute('data-open-gear-idx'));
      const item = ui.inspectedChar?.equipment?.[idx];
      if (item) {
        ui.modalItem = item;
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-open-arcana-idx]').forEach((el) => {
    el.addEventListener('click', (e) => {
      e.stopPropagation();
      const idx = Number(el.getAttribute('data-open-arcana-idx'));
      const item = ui.inspectedChar?.arcanas?.[idx];
      if (item) {
        ui.modalItem = item;
        draw(container, ctx);
      }
    });
  });

  // Toggle Skill Specialties Detail Drawer (preserving skills list scroll positions)
  const toggleSkillSpec = (key) => {
    if (!key) return;
    const scrollPositions = {};
    container.querySelectorAll('[data-skills-scroll]').forEach((sc) => {
      scrollPositions[sc.getAttribute('data-skills-scroll')] = sc.scrollTop;
    });
    ui.expandedSkillKey = ui.expandedSkillKey === key ? null : key;
    draw(container, ctx);
    container.querySelectorAll('[data-skills-scroll]').forEach((sc) => {
      const k = sc.getAttribute('data-skills-scroll');
      if (scrollPositions[k] !== undefined) sc.scrollTop = scrollPositions[k];
    });
  };

  container.querySelectorAll('[data-toggle-skill-spec]').forEach((el) => {
    el.addEventListener('click', (e) => {
      e.stopPropagation();
      toggleSkillSpec(el.getAttribute('data-toggle-skill-spec'));
    });
    el.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        toggleSkillSpec(el.getAttribute('data-toggle-skill-spec'));
      }
    });
  });

  // Toggle Local Skill Specialty Pick (100% local persistence in data/character-specialties.json)
  const handlePickSkillSpecialty = async (el) => {
    const ch = ui.inspectedChar;
    if (!ch || !Array.isArray(ch.skills)) return;
    const skillId = Number(el.getAttribute('data-skill-id') || 0);
    const skillName = String(el.getAttribute('data-skill-name') || '').trim();
    const slotIndex = Number(el.getAttribute('data-slot-index') || 0);
    if (!slotIndex || slotIndex < 1 || slotIndex > 5) return;

    const sk = ch.skills.find((s) =>
      (skillId > 0 && Number(s.id || 0) === skillId) ||
      (skillName && String(s.name || '').trim().toLowerCase() === skillName.toLowerCase())
    );
    if (!sk) return;
    if (!Array.isArray(sk.specialties) || sk.specialties.length === 0) {
      sk.specialties = normalizeSkillSpecialties(sk, ctx).slots;
    }

    const targetSlot = sk.specialties.find((sp) => Number(sp.slotIndex) === slotIndex);
    if (!targetSlot || !targetSlot.unlocked) return;

    const maxPicks = computeUnlockedSpecialtySlots(sk, false);
    if (maxPicks <= 0) return;

    const currentlySelected = sk.specialties
      .filter((sp) => sp.selected)
      .map((sp) => Number(sp.slotIndex));

    let nextSelected;
    let replacedSlot = null;
    if (currentlySelected.includes(slotIndex)) {
      nextSelected = currentlySelected.filter((idx) => idx !== slotIndex);
    } else {
      nextSelected = [...currentlySelected];
      while (nextSelected.length >= maxPicks) {
        replacedSlot = nextSelected.shift();
      }
      nextSelected.push(slotIndex);
      nextSelected.sort((a, b) => a - b);
    }

    const nextSet = new Set(nextSelected);
    sk.specialties.forEach((sp) => {
      sp.selected = nextSet.has(Number(sp.slotIndex));
    });
    sk.specialtySource = nextSelected.length > 0 ? 'local-saved' : 'unlock-milestones';
    sk.specialtyNote = nextSelected.length > 0
      ? t(
          `Lokal gespeicherte Specialty-Auswahl (${nextSelected.length}/${maxPicks} aktiv) — klicke auf eine freigeschaltete Option zum Ändern.`,
          `Locally saved specialty selection (${nextSelected.length}/${maxPicks} active) — click any unlocked option to toggle.`
        )
      : t(
          'PlayNC liefert nur Skill-Stufen (Lv.8=1 Slot, Lv.12=2, Lv.16=5. Option, Lv.20=3 Slots) — klicke freigeschaltete Optionen an, um deine Auswahl lokal zu speichern.',
          'PlayNC only exposes skill levels (Lv.8=1 slot, Lv.12=2, Lv.16=5th option, Lv.20=3 slots) — click unlocked options to save your picks locally.'
        );

    const scrollPositions = {};
    container.querySelectorAll('[data-skills-scroll]').forEach((sc) => {
      scrollPositions[sc.getAttribute('data-skills-scroll')] = sc.scrollTop;
    });
    draw(container, ctx);
    container.querySelectorAll('[data-skills-scroll]').forEach((sc) => {
      const k = sc.getAttribute('data-skills-scroll');
      if (scrollPositions[k] !== undefined) sc.scrollTop = scrollPositions[k];
    });

    const notifyFn = ctx.toast || ctx.notify;
    try {
      const payload = {
        region: ch.region || ui.region || 'eu',
        serverId: Number(ch.serverId || 0),
        characterId: ch.id,
        characterName: ch.name || '',
        skillId: Number(sk.id || 0) || null,
        skillName: sk.name || '',
        selectedSlots: nextSelected
      };
      if (ctx.api?.saveCharacterSpecialties) {
        await ctx.api.saveCharacterSpecialties(payload);
      } else {
        await fetchJson('/api/armory/specialties', {
          method: 'PUT',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });
      }
      if (replacedSlot !== null) {
        notifyFn?.(
          t(
            `${sk.name}: Max. ${maxPicks} aktiv — Slot ${SPECIALTY_ROMAN[replacedSlot - 1] || replacedSlot} ersetzt (lokal gespeichert)`,
            `${sk.name}: Max ${maxPicks} active — replaced slot ${SPECIALTY_ROMAN[replacedSlot - 1] || replacedSlot} (saved locally)`
          ),
          'info'
        );
      }
    } catch (err) {
      notifyFn?.(t(`Speichern fehlgeschlagen: ${err.message}`, `Failed to save: ${err.message}`), 'error');
    }
  };

  container.querySelectorAll('[data-pick-skill-spec]').forEach((el) => {
    el.addEventListener('click', (e) => {
      e.stopPropagation();
      handlePickSkillSpecialty(el);
    });
    el.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        e.stopPropagation();
        handlePickSkillSpecialty(el);
      }
    });
  });

  // Reset all locally saved specialties for the currently viewed character
  container.querySelector('[data-reset-char-specialties]')?.addEventListener('click', async (e) => {
    e.stopPropagation();
    const ch = ui.inspectedChar;
    if (!ch) return;
    if (Array.isArray(ch.skills)) {
      ch.skills.forEach((sk) => {
        if (!Array.isArray(sk.specialties)) return;
        const src = String(sk.specialtySource || '').toLowerCase();
        if (src === 'plaync' || src === 'observed-live' || src === 'kisk-meta') return;
        sk.specialties.forEach((sp) => { sp.selected = false; });
        sk.specialtySource = 'unlock-milestones';
        sk.specialtyNote = t(
          'PlayNC liefert nur Skill-Stufen (Lv.8=1 Slot, Lv.12=2, Lv.16=5. Option, Lv.20=3 Slots) — klicke freigeschaltete Optionen an, um deine Auswahl lokal zu speichern.',
          'PlayNC only exposes skill levels (Lv.8=1 slot, Lv.12=2, Lv.16=5th option, Lv.20=3 slots) — click unlocked options to save your picks locally.'
        );
      });
      applyObservedAndMetaSpecialtiesToChar(ch, ctx);
    }
    const scrollPositions = {};
    container.querySelectorAll('[data-skills-scroll]').forEach((sc) => {
      scrollPositions[sc.getAttribute('data-skills-scroll')] = sc.scrollTop;
    });
    draw(container, ctx);
    container.querySelectorAll('[data-skills-scroll]').forEach((sc) => {
      const k = sc.getAttribute('data-skills-scroll');
      if (scrollPositions[k] !== undefined) sc.scrollTop = scrollPositions[k];
    });
    const notifyFn = ctx.toast || ctx.notify;
    try {
      const reg = ch.region || ui.region || 'eu';
      const sid = ch.serverId || 0;
      if (ctx.api?.resetCharacterSpecialties) {
        await ctx.api.resetCharacterSpecialties(ch.id, reg, sid);
      } else {
        await fetchJson(`/api/armory/specialties?${new URLSearchParams({ id: String(ch.id || ''), region: reg, serverId: String(sid) }).toString()}`, { method: 'DELETE' });
      }
      notifyFn?.(
        t(`Lokale Specialty-Auswahl für ${ch.name} zurückgesetzt`, `Reset local specialty picks for ${ch.name}`),
        'info'
      );
    } catch (err) {
      notifyFn?.(t(`Zurücksetzen fehlgeschlagen: ${err.message}`, `Reset failed: ${err.message}`), 'error');
    }
  });

  // Close In-Game Gear Tooltip modal
  container.querySelector('[data-close-gear-tooltip]')?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget) {
      ui.modalItem = null;
      draw(container, ctx);
    }
  });
  container.querySelector('[data-close-gear-tooltip-btn]')?.addEventListener('click', () => {
    ui.modalItem = null;
    draw(container, ctx);
  });

  // Open Clickable Legion Roster Modal
  container.querySelectorAll('[data-open-legion]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const legionName = btn.getAttribute('data-open-legion') || '';
      const serverId = Number(btn.getAttribute('data-legion-server-id') || 0);
      const serverName = btn.getAttribute('data-legion-server-name') || '';
      const region = btn.getAttribute('data-legion-region') || ui.region;
      const faction = btn.getAttribute('data-legion-faction') || '';
      openLegionModal({ legionName, serverId, serverName, region, faction }, container, ctx);
    });
  });

  // Legion Modal Controls
  container.querySelector('[data-close-legion-modal]')?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget) {
      closeLegionModal(container, ctx);
    }
  });
  container.querySelector('[data-close-legion-modal-btn]')?.addEventListener('click', () => {
    closeLegionModal(container, ctx);
  });
  container.querySelectorAll('[data-legion-toggle-autoscan]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      toggleLegionAutoScan(container, ctx);
    });
  });
  container.querySelector('[data-legion-start-scan]')?.addEventListener('click', () => {
    startManualLegionScan(container, ctx);
  });
  container.querySelector('[data-legion-stop-scan]')?.addEventListener('click', () => {
    stopManualLegionScan(container, ctx);
  });
  container.querySelector('[data-legion-add-input]')?.addEventListener('input', (e) => {
    ui.legionModal.addInput = e.target.value || '';
  });
  container.querySelector('[data-legion-add-form]')?.addEventListener('submit', (e) => {
    e.preventDefault();
    submitAddLegionMember(container, ctx);
  });
  container.querySelector('[data-legion-toggle-batch]')?.addEventListener('click', () => {
    ui.legionModal.batchOpen = !ui.legionModal.batchOpen;
    drawPreservingLegionFocus(container, ctx);
  });
  container.querySelector('[data-legion-batch-textarea]')?.addEventListener('input', (e) => {
    ui.legionModal.batchText = e.target.value || '';
    const cnt = parseBatchMemberNames(ui.legionModal.batchText).length;
    const countEl = container.querySelector('[data-legion-batch-count]');
    if (countEl) countEl.textContent = `${cnt} ${t('Namen erkannt (max. 60)', 'names ready (max 60)')}`;
    const subBtn = container.querySelector('[data-legion-batch-submit]');
    if (subBtn) subBtn.disabled = ui.legionModal.batchImporting || cnt === 0;
  });
  container.querySelector('[data-legion-batch-submit]')?.addEventListener('click', () => {
    submitBatchImportLegionMembers(container, ctx);
  });
  container.querySelector('[data-legion-search]')?.addEventListener('input', (e) => {
    ui.legionModal.search = e.target.value || '';
    drawPreservingLegionFocus(container, ctx);
  });
  container.querySelectorAll('[data-legion-sort]').forEach((th) => {
    th.addEventListener('click', () => {
      const col = th.getAttribute('data-legion-sort');
      if (!col) return;
      if (ui.legionModal.sortBy === col) {
        ui.legionModal.sortDir = ui.legionModal.sortDir === 'desc' ? 'asc' : 'desc';
      } else {
        ui.legionModal.sortBy = col;
        ui.legionModal.sortDir = (col === 'name' || col === 'class') ? 'asc' : 'desc';
      }
      drawPreservingLegionFocus(container, ctx);
    });
  });
  container.querySelectorAll('[data-legion-inspect-member]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const memberName = (btn.getAttribute('data-legion-member-name') || '').trim();
      const rawId = (btn.getAttribute('data-legion-inspect-member') || '').trim();
      const id = rawId || memberName;
      const srv = btn.getAttribute('data-legion-member-server') || '';
      const reg = btn.getAttribute('data-legion-member-region') || ui.region;
      if (!id) return;
      closeLegionModal(container, ctx, { redraw: false });
      inspectCharacter(id, reg, srv, container, ctx, { fallbackName: memberName });
    });
  });

  // Search form
  const form = container.querySelector('[data-armory-search-form]');
  if (form) {
    form.addEventListener('submit', (e) => {
      e.preventDefault();
      ui.keyword = form.elements.keyword?.value?.trim() || '';
      ui.region = normalizeRegion(form.elements.region?.value || ui.region);
      ui.serverId = form.elements.serverId?.value || '';
      runSearch(container, ctx);
    });
    form.elements.region?.addEventListener('change', async (e) => {
      ui.region = normalizeRegion(e.target.value);
      ui.serverId = '';
      await fetchServers(ctx);
      draw(container, ctx);
    });
  }

  container.querySelector('[data-close-search]')?.addEventListener('click', () => {
    ui.searchOpen = false;
    draw(container, ctx);
  });

  container.querySelector('[data-retry-search]')?.addEventListener('click', () => {
    runSearch(container, ctx);
  });

  container.querySelector('[data-retry-inspect]')?.addEventListener('click', () => {
    const tgt = ui.inspectError?.target || ui.lastInspectTarget || (ui.inspectedChar ? {
      id: ui.inspectedChar.id,
      region: ui.inspectedChar.region || ui.region,
      serverId: ui.inspectedChar.serverId || '',
      name: ui.inspectedChar.name || ''
    } : null);
    if (tgt?.id || tgt?.name) {
      inspectCharacter(tgt.id || tgt.name, tgt.region, tgt.serverId, container, ctx, { fallbackName: tgt.name || '' });
    }
  });

  container.querySelector('[data-retry-deep]')?.addEventListener('click', () => {
    const c = ui.inspectedChar;
    if (c?.id) {
      inspectCharacter(c.id, c.region || ui.region, c.serverId || '', container, ctx, { deepOnly: true });
    }
  });

  container.querySelectorAll('[data-roster-select]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const id = btn.getAttribute('data-roster-select');
      const region = btn.getAttribute('data-roster-region') || ui.region;
      const serverId = btn.getAttribute('data-roster-server-id') || '';
      inspectCharacter(id, region, serverId, container, ctx);
    });
  });

  container.querySelectorAll('[data-inspect-char]').forEach((el) => {
    el.addEventListener('click', () => {
      const id = el.getAttribute('data-inspect-char');
      const region = el.getAttribute('data-inspect-region') || ui.region;
      const serverId = el.getAttribute('data-inspect-server-id') || '';
      inspectCharacter(id, region, serverId, container, ctx);
    });
  });

  container.querySelectorAll('[data-profile-tab]').forEach((el) => {
    el.addEventListener('click', () => {
      const tab = el.getAttribute('data-profile-tab');
      if (!tab) return;
      ui.profileTab = tab;
      if (tab === 'daevanion' && ui.inspectedChar?.daevanionBoards?.length && !ui.selectedBoardId) {
        loadDaevanionBoard(ui.inspectedChar.daevanionBoards[0].id, container, ctx);
        return;
      }
      draw(container, ctx);
    });
  });

  container.querySelector('[data-hero-refresh]')?.addEventListener('click', async () => {
    const c = ui.inspectedChar;
    if (!c) return;
    ui.resonanceCache = {};
    ui.boardCache = {};
    delete ui.observedSpecCache[makeObservedSpecKey(c)];
    delete ui.kiskCharCache[makeKiskCharKey(c)];
    await inspectCharacter(c.id, c.region || ui.region, c.serverId || '', container, ctx, { fallbackName: c.name || '' });
    ctx.notify?.(t(`${c.name} live von PlayNC aktualisiert.`, `${c.name} refreshed live from PlayNC.`), 'success', 2400);
  });

  container.querySelector('[data-set-active-char]')?.addEventListener('click', async () => {
    const c = ui.inspectedChar;
    if (!c) return;
    try {
      const payload = {
        id: c.id,
        name: c.name,
        region: normalizeRegion(c.region || ui.region),
        serverId: Number(c.serverId || 0),
        serverName: c.server || ''
      };
      const updated = ctx.api?.bindMe
        ? await ctx.api.bindMe(payload)
        : await fetchJson('/api/me/bind', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) });
      if (updated && ctx.state) ctx.state.myCharacter = updated;
      await fetchRosterAndPinned(ctx);
      ctx.syncChrome?.();
      ctx.notify?.(t(`✨ ${c.name} als aktiver Charakter gesetzt!`, `✨ ${c.name} set as active character!`), 'success');
      draw(container, ctx);
    } catch (err) {
      ctx.notify?.(err?.message || t('Konnte aktiven Charakter nicht setzen', 'Failed to set active character'), 'error');
    }
  });

  container.querySelector('[data-hero-compare]')?.addEventListener('click', () => {
    const c = ui.inspectedChar;
    if (!c) return;
    ui.compareDetails[c.id] = c;
    if (!ui.compareIds.includes(c.id)) {
      if (ui.compareIds.length >= 2) ui.compareIds = [ui.compareIds[1], c.id];
      else ui.compareIds.push(c.id);
    }
    ui.profileTab = 'compare';
    draw(container, ctx);
  });

  container.querySelectorAll('[data-pin-char]').forEach((btn) => {
    btn.addEventListener('click', async (e) => {
      e.stopPropagation();
      const id = btn.getAttribute('data-pin-char');
      const target = ui.inspectedChar?.id === id
        ? ui.inspectedChar
        : ui.results.find((r) => r.id === id) || ui.pinned.find((p) => p.id === id);
      if (!target) return;
      try {
        if (isPinned(id)) {
          if (ctx.api?.unpinCharacter) await ctx.api.unpinCharacter(id);
          else await fetch(`/api/armory/pinned/${encodeURIComponent(id)}`, { method: 'DELETE' });
          ui.pinned = ui.pinned.filter((p) => p.id !== id);
          ctx.notify?.(t(`${target.name} entpinnt.`, `Unpinned ${target.name}.`), 'info', 2000);
        } else {
          const payload = {
            id: target.id,
            name: target.name,
            server: target.server || '',
            serverId: Number(target.serverId || 0),
            region: normalizeRegion(target.region || ui.region),
            faction: target.faction || 'Asmodian',
            className: target.className || '',
            level: target.level || 45,
            combatPower: target.combatPower || 0,
            legion: target.legion || '',
            serverRank: target.serverRank || 0,
            profileImageUrl: target.profileImageUrl || ''
          };
          if (ctx.api?.pinCharacter) await ctx.api.pinCharacter(payload);
          else await fetchJson('/api/armory/pinned', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) });
          await fetchRosterAndPinned(ctx);
          ctx.notify?.(t(`★ ${target.name} gepinnt!`, `★ Pinned ${target.name}!`), 'success', 2000);
        }
        if (ctx.state) ctx.state.pinned = ui.pinned;
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Pinnen fehlgeschlagen', 'Pin failed'), 'error');
      }
    });
  });

  container.querySelectorAll('[data-res-mode]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const m = btn.getAttribute('data-res-mode');
      if (m && m !== ui.resonanceMode) loadSoulBindingMode(m, container, ctx);
    });
  });

  container.querySelectorAll('[data-toggle-piece]').forEach((card) => {
    card.addEventListener('click', () => {
      const k = card.getAttribute('data-toggle-piece');
      if (!k) return;
      if (ui.expandedPieces.has(k)) ui.expandedPieces.delete(k);
      else ui.expandedPieces.add(k);
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-daev-board]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const bid = btn.getAttribute('data-daev-board');
      if (bid) loadDaevanionBoard(Number(bid), container, ctx);
    });
  });

  bindDaevanionInteractions(container, ctx);

  container.querySelector('[data-open-prebuilder-arcanas]')?.addEventListener('click', () => {
    if (ctx.state) ctx.state.prebuilderInitialTab = 'arcanas';
    ctx.navigate?.('prebuilder');
  });
  container.querySelector('[data-open-prebuilder-daevanion]')?.addEventListener('click', () => {
    if (ctx.state) ctx.state.prebuilderInitialTab = 'daevanion';
    ctx.navigate?.('prebuilder');
  });

  container.querySelectorAll('[data-compare-slot]').forEach((sel) => {
    sel.addEventListener('change', async (e) => {
      const slotIdx = Number(sel.getAttribute('data-compare-slot'));
      const val = e.target.value;
      ui.compareIds[slotIdx] = val;
      if (val && !ui.compareDetails[val]) {
        const cand = ui.roster.find((x) => (x.id || x.name) === val)
          || ui.pinned.find((x) => x.id === val)
          || ui.results.find((x) => x.id === val);
        if (cand) {
          try {
            const res = await fetchCharacterDetail(cand.id || cand.name, cand.region || ui.region, cand.serverId || '', true, ctx);
            if (res?.character) ui.compareDetails[val] = res.character;
          } catch {}
        }
      }
      draw(container, ctx);
    });
  });
}

export async function renderArmory(container, ctx) {
  if (!container) return;

  const langRev = ctx.state?.languageRevision || 0;
  if (ui.initialized && ui.lastLangRev !== langRev) {
    // Language changed -> clear all cached character/board/soul-binding payloads and re-fetch in target language!
    ui.lastLangRev = langRev;
    ui.boardCache = {};
    ui.resonanceCache = {};
    ui.compareDetails = {};
    ui.modalItem = null;
    fetchServers(ctx).catch(() => {});
    if (ui.inspectedChar?.id) {
      const targetId = ui.inspectedChar.id;
      const targetReg = ui.inspectedChar.region || ui.region;
      const targetSrv = ui.inspectedChar.serverId || '';
      ui.inspectedChar = ctx.state?.myCharacter?.profile || null;
      await inspectCharacter(targetId, targetReg, targetSrv, container, ctx, { silentLoading: Boolean(ui.inspectedChar) });
      if (ui.profileTab === 'daevanion' && ui.inspectedChar?.daevanionBoards?.length && container.querySelector('[data-armory-root]')) {
        await loadDaevanionBoard(ui.inspectedChar.daevanionBoards[0].id, container, ctx);
      }
      return;
    }
  }

  // Handle Ctrl+K Armory Quick Search
  if (ctx.state?.armoryQuickSearch) {
    ui.keyword = ctx.state.armoryQuickSearch;
    ctx.state.armoryQuickSearch = null;
    if (!ui.initialized) {
      ui.initialized = true;
      ui.lastLangRev = langRev;
      await Promise.all([fetchServers(ctx), fetchRosterAndPinned(ctx)]);
    }
    await runSearch(container, ctx);
    return;
  }

  const requestedId = ctx.state?.selectedArmoryCharacterId;
  const requestedServerId = ctx.state?.selectedArmoryServerId;
  const requestedRegion = ctx.state?.selectedArmoryRegion;

  if (requestedRegion) {
    ui.region = normalizeRegion(requestedRegion);
    ctx.state.selectedArmoryRegion = null;
  }
  if (requestedServerId && !requestedId) {
    ui.serverId = String(requestedServerId);
    ctx.state.selectedArmoryServerId = null;
  }

  if (!ui.initialized) {
    ui.initialized = true;
    ui.lastLangRev = langRev;
    ui.region = normalizeRegion(ctx.state?.myCharacter?.region || ctx.state?.settings?.defaultRegion || 'eu');

    const myProfile = ctx.state?.myCharacter?.profile;
    if (myProfile && !isDemoCharacter(myProfile) && !requestedId) {
      ui.inspectedChar = myProfile;
      ui.inspectedSource = 'plaync';
      ui.compareDetails[myProfile.id] = myProfile;
      ui.lastMyCharKey = `${myProfile.id || myProfile.name || ''}:${myProfile.serverId || ''}`;
    }

    draw(container, ctx);
    await Promise.all([fetchServers(ctx), fetchRosterAndPinned(ctx)]);

    if (requestedId) {
      ctx.state.selectedArmoryCharacterId = null;
      ctx.state.selectedArmoryServerId = null;
      await inspectCharacter(requestedId, ui.region, requestedServerId || '', container, ctx);
      if (ctx.state?.openLegionModal?.legionName) {
        const reqLegion = ctx.state.openLegionModal;
        ctx.state.openLegionModal = null;
        openLegionModal(reqLegion, container, ctx);
      }
      return;
    }

    if (ui.inspectedChar) {
      const needsDeep = !ui.inspectedChar.resonancePve || !(ui.inspectedChar.arcanas?.length) || !Array.isArray(ui.inspectedChar.skins);
      if (needsDeep && ui.inspectedChar.id) {
        inspectCharacter(ui.inspectedChar.id, ui.inspectedChar.region || ui.region, ui.inspectedChar.serverId || '', container, ctx, { silentLoading: true, deepOnly: true });
      }
      enrichCharacterExternalIntel(_inspectSeq, ui.inspectedChar, container, ctx);
      if (ctx.state?.openLegionModal?.legionName) {
        const reqLegion = ctx.state.openLegionModal;
        ctx.state.openLegionModal = null;
        openLegionModal(reqLegion, container, ctx);
        return;
      }
      draw(container, ctx);
      return;
    }

    const first = ui.roster.find((r) => r.isActive) || ui.roster[0];
    if (first) {
      await inspectCharacter(first.id || first.name, first.region || ui.region, first.serverId || '', container, ctx);
      if (ctx.state?.openLegionModal?.legionName) {
        const reqLegion = ctx.state.openLegionModal;
        ctx.state.openLegionModal = null;
        openLegionModal(reqLegion, container, ctx);
      }
      return;
    }

    draw(container, ctx);
    return;
  }

  if (requestedId) {
    ctx.state.selectedArmoryCharacterId = null;
    ctx.state.selectedArmoryServerId = null;
    await inspectCharacter(requestedId, ui.region, requestedServerId || '', container, ctx);
    if (ctx.state?.openLegionModal?.legionName) {
      const reqLegion = ctx.state.openLegionModal;
      ctx.state.openLegionModal = null;
      openLegionModal(reqLegion, container, ctx);
    }
    return;
  }

  if (Array.isArray(ctx.state?.roster) && ctx.state.roster.length > 0) {
    ui.roster = ctx.state.roster.filter((ch) => !isDemoCharacter(ch));
  }
  const curMeProf = ctx.state?.myCharacter?.profile;
  const curMeKey = curMeProf && !isDemoCharacter(curMeProf) ? `${curMeProf.id || curMeProf.name || ''}:${curMeProf.serverId || ''}` : '';
  if (curMeKey && curMeKey !== ui.lastMyCharKey) {
    const prevKey = ui.lastMyCharKey;
    ui.lastMyCharKey = curMeKey;
    const viewingOldMe = !ui.inspectedChar || `${ui.inspectedChar.id || ui.inspectedChar.name || ''}:${ui.inspectedChar.serverId || ''}` === prevKey;
    if (viewingOldMe) {
      ui.inspectedChar = curMeProf;
      ui.compareDetails[curMeProf.id] = curMeProf;
      ui.selectedBoardId = null;
      ui.selectedNodeId = null;
      ui.boardAutoFitKey = '';
      ui.boardUserAdjusted = false;
    }
  }
  if (ctx.state?.openLegionModal?.legionName) {
    const reqLegion = ctx.state.openLegionModal;
    ctx.state.openLegionModal = null;
    draw(container, ctx);
    openLegionModal(reqLegion, container, ctx);
    return;
  }
  draw(container, ctx);
}
