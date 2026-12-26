// AetherLog — QuestLog-Inspired Dressing Room Character Studio
// Pure browser ES module driven 100% by real PlayNC API character assets (HD Portrait, Gear, Skins, Wings & Pet).
// Features selectable Studio/Abyss/Sanctum lighting presets, interactive 3D studio depth tilt & specular sheen,
// flanking Paperdoll equipment overlay with In-Game item hover tooltips & smooth Equipment-list highlight scroll.

import { rarityInfo, renderClassIcon } from '../state.js';

const STUDIO_STATE_CACHE = new Map();
const ACTIVE_CONTROLLERS = new Set();

const PRESETS = {
  studio: {
    id: 'studio',
    labelDe: 'Studio',
    labelEn: 'Studio',
    bgTop: '#1b1f2a',
    bgMid: '#12151e',
    bgBot: '#090b11',
    spotRgb: [226, 232, 240],
    rimRgb: [148, 163, 184],
    moteRgb: [203, 213, 225],
    spotAlpha: 0.16,
    rimAlpha: 0.14,
    cardBg: '#10131c'
  },
  abyss: {
    id: 'abyss',
    labelDe: 'Abyss',
    labelEn: 'Abyss',
    bgTop: '#231333',
    bgMid: '#130c20',
    bgBot: '#08050f',
    spotRgb: [192, 132, 252],
    rimRgb: [239, 68, 68],
    moteRgb: [216, 180, 254],
    spotAlpha: 0.22,
    rimAlpha: 0.22,
    cardBg: '#120b1d'
  },
  sanctum: {
    id: 'sanctum',
    labelDe: 'Sanctum',
    labelEn: 'Sanctum',
    bgTop: '#242336',
    bgMid: '#141726',
    bgBot: '#090c16',
    spotRgb: [253, 224, 71],
    rimRgb: [56, 189, 248],
    moteRgb: [254, 240, 138],
    spotAlpha: 0.2,
    rimAlpha: 0.18,
    cardBg: '#111524'
  }
};

function esc(val) {
  return String(val ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function clamp(v, lo, hi) {
  return Math.max(lo, Math.min(hi, v));
}

function hexToRgb(hex) {
  const clean = String(hex || '#60a5fa').replace('#', '').trim();
  const full = clean.length === 3
    ? clean.split('').map((c) => c + c).join('')
    : clean.padEnd(6, '0').slice(0, 6);
  const num = parseInt(full, 16);
  if (!Number.isFinite(num)) return [96, 165, 250];
  return [(num >> 16) & 255, (num >> 8) & 255, num & 255];
}

function rgbCss(rgb, alpha = 1) {
  if (alpha >= 0.995) return `rgb(${rgb[0]},${rgb[1]},${rgb[2]})`;
  return `rgba(${rgb[0]},${rgb[1]},${rgb[2]},${alpha.toFixed(3)})`;
}

// Exact Aion 2 Dressing Room Paperdoll rarity colors:
// Heroic Red #ef4444, Unique Gold #f59e0b, Special Blue #38bdf8, Rare Green #22c55e, Common Slate #94a3b8
function slotRarityMeta(rawRarity) {
  const raw = String(rawRarity || 'Common').trim().toLowerCase();
  if (raw === 'heroic' || raw === 'epic' || raw === 'mythic') {
    return {
      key: 'heroic',
      label: 'Heroic',
      hex: '#ef4444',
      text: '#f87171',
      border: 'rgba(239, 68, 68, 0.78)',
      bg: 'rgba(239, 68, 68, 0.15)',
      glow: 'rgba(239, 68, 68, 0.34)',
      headerGrad: 'linear-gradient(135deg, rgba(185,28,28,0.92), rgba(69,10,10,0.96))',
      rank: 4
    };
  }
  if (raw === 'unique' || raw === 'fabled' || raw === 'radiant') {
    return {
      key: 'unique',
      label: 'Unique',
      hex: '#f59e0b',
      text: '#fbbf24',
      border: 'rgba(245, 158, 11, 0.78)',
      bg: 'rgba(245, 158, 11, 0.15)',
      glow: 'rgba(245, 158, 11, 0.32)',
      headerGrad: 'linear-gradient(135deg, rgba(180,83,9,0.92), rgba(69,26,3,0.96))',
      rank: 3
    };
  }
  if (raw === 'special' || raw === 'legend' || raw === 'legendary' || raw === 'strong') {
    return {
      key: 'special',
      label: 'Special',
      hex: '#38bdf8',
      text: '#7dd3fc',
      border: 'rgba(56, 189, 248, 0.72)',
      bg: 'rgba(56, 189, 248, 0.14)',
      glow: 'rgba(56, 189, 248, 0.28)',
      headerGrad: 'linear-gradient(135deg, rgba(3,105,161,0.92), rgba(8,47,73,0.96))',
      rank: 2
    };
  }
  if (raw === 'rare' || raw === 'superior' || raw === 'stirring') {
    return {
      key: 'rare',
      label: 'Rare',
      hex: '#22c55e',
      text: '#4ade80',
      border: 'rgba(34, 197, 94, 0.68)',
      bg: 'rgba(34, 197, 94, 0.13)',
      glow: 'rgba(34, 197, 94, 0.24)',
      headerGrad: 'linear-gradient(135deg, rgba(21,128,61,0.92), rgba(5,46,22,0.96))',
      rank: 1
    };
  }
  const fallback = rarityInfo(rawRarity);
  return {
    key: fallback.key || 'common',
    label: fallback.label || 'Common',
    hex: '#94a3b8',
    text: '#cbd5e1',
    border: 'rgba(148, 163, 184, 0.45)',
    bg: 'rgba(148, 163, 184, 0.1)',
    glow: 'rgba(148, 163, 184, 0.18)',
    headerGrad: 'linear-gradient(135deg, rgba(51,65,85,0.92), rgba(15,23,42,0.96))',
    rank: 0
  };
}

function normalizeClassKey(rawClass) {
  const s = String(rawClass || '').toLowerCase();
  if (/gladiator|검성/.test(s)) return 'Gladiator';
  if (/templar|수호성|templer/.test(s)) return 'Templar';
  if (/assassin|살성|assassine/.test(s)) return 'Assassin';
  if (/ranger|궁성|jäger|waldläufer/.test(s)) return 'Ranger';
  if (/sorcerer|마도성|zauberer/.test(s)) return 'Sorcerer';
  if (/spiritmaster|정령성|beschwörer|elementalist/.test(s)) return 'Spiritmaster';
  if (/cleric|치유성|kleriker/.test(s)) return 'Cleric';
  if (/chanter|호법성|kantor/.test(s)) return 'Chanter';
  if (/brawler|격투|raufer|raufbold|fighter|martial/.test(s)) return 'Brawler';
  return 'Gladiator';
}

function ensureDressingRoomStyles() {
  if (typeof document === 'undefined' || document.getElementById('armory-dressing-room-styles')) return;
  const style = document.createElement('style');
  style.id = 'armory-dressing-room-styles';
  style.textContent = `
    .armory-studio-stage {
      position: sticky;
      top: 64px;
      display: flex;
      flex-direction: column;
      border-radius: 14px;
      overflow: hidden;
      border: 1px solid rgba(148, 163, 184, 0.22);
      background: #0b0e16;
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.06), 0 16px 40px rgba(0, 0, 0, 0.52);
      user-select: none;
    }
    .armory-studio-toolbar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 6px;
      flex-wrap: wrap;
      padding: 7px 9px;
      background: rgba(11, 14, 22, 0.94);
      border-bottom: 1px solid rgba(148, 163, 184, 0.14);
      z-index: 4;
    }
    .armory-studio-presets,
    .armory-studio-actions {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      flex-wrap: wrap;
    }
    .armory-studio-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 3px;
      padding: 3px 7px;
      min-height: 24px;
      border-radius: 6px;
      border: 1px solid rgba(148, 163, 184, 0.2);
      background: rgba(20, 25, 38, 0.88);
      color: #94a3b8;
      font-family: var(--font-sans, system-ui, sans-serif);
      font-size: 0.68rem;
      font-weight: 600;
      line-height: 1;
      cursor: pointer;
      transition: border-color 0.14s ease, background 0.14s ease, color 0.14s ease;
    }
    .armory-studio-btn:hover {
      border-color: rgba(148, 163, 184, 0.48);
      color: #f8fafc;
      background: rgba(36, 44, 64, 0.92);
    }
    .armory-studio-btn.active {
      border-color: rgba(56, 189, 248, 0.72);
      color: #e0f2fe;
      background: rgba(56, 189, 248, 0.18);
      box-shadow: 0 0 10px rgba(56, 189, 248, 0.14);
    }
    .armory-studio-viewport {
      position: relative;
      min-height: 374px;
      display: flex;
      flex-direction: column;
      justify-content: center;
      overflow: hidden;
      cursor: grab;
      touch-action: none;
    }
    .armory-studio-viewport.is-dragging {
      cursor: grabbing;
    }
    .armory-studio-bg-canvas {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      display: block;
      pointer-events: none;
      z-index: 0;
    }
    .armory-studio-hud-top {
      position: absolute;
      top: 8px;
      left: 10px;
      right: 10px;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 6px;
      pointer-events: none;
      z-index: 3;
    }
    .armory-studio-chip-top {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 2px 7px;
      border-radius: 999px;
      font-size: 0.62rem;
      font-weight: 700;
      letter-spacing: 0.03em;
      background: rgba(9, 12, 20, 0.72);
      border: 1px solid rgba(148, 163, 184, 0.24);
      color: #cbd5e1;
      backdrop-filter: blur(6px);
      white-space: nowrap;
    }
    .armory-studio-stage .armory-studio-center {
      position: relative;
      z-index: 2;
      display: grid;
      grid-template-columns: 48px minmax(0, 1fr) 48px;
      align-items: center;
      gap: 8px;
      padding: 34px 10px 24px;
      min-height: 368px;
      width: 100%;
      box-sizing: border-box;
      perspective: 920px;
      overflow: visible;
    }
    .armory-studio-stage .armory-studio-center.is-clean-portrait {
      grid-template-columns: minmax(0, 1fr);
      padding: 34px 18px 26px;
    }
    .armory-studio-stage .armory-studio-center.is-clean-portrait .armory-paperdoll-col {
      display: none;
    }
    .armory-studio-stage .armory-paperdoll-col {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 6px;
      z-index: 3;
    }
    .armory-studio-stage .armory-paperdoll-col.is-right {
      gap: 5px;
    }
    .armory-studio-stage .armory-paperdoll-slot {
      position: relative;
      width: 44px;
      height: 44px;
      padding: 0;
      border-radius: 9px;
      border: 1.5px solid rgba(148, 163, 184, 0.26);
      background: rgba(11, 15, 24, 0.84);
      display: flex;
      align-items: center;
      justify-content: center;
      cursor: pointer;
      transition: transform 0.14s ease, box-shadow 0.16s ease, border-color 0.16s ease;
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.08), 0 4px 10px rgba(0, 0, 0, 0.42);
      overflow: visible;
    }
    .armory-studio-stage .armory-paperdoll-col.is-right .armory-paperdoll-slot {
      width: 40px;
      height: 40px;
      border-radius: 8px;
    }
    .armory-studio-stage .armory-paperdoll-slot:hover,
    .armory-studio-stage .armory-paperdoll-slot:focus-visible {
      transform: translateY(-1px) scale(1.07);
      z-index: 6;
      outline: none;
    }
    .armory-studio-stage .armory-paperdoll-slot.is-empty {
      border-style: dashed;
      border-color: rgba(148, 163, 184, 0.2);
      background: rgba(10, 13, 22, 0.48);
      cursor: default;
      opacity: 0.62;
    }
    .armory-studio-stage .armory-paperdoll-slot.is-empty:hover {
      transform: none;
    }
    .armory-studio-stage .armory-paperdoll-slot.is-selected {
      box-shadow: 0 0 0 2px #f8fafc, 0 0 16px rgba(56, 189, 248, 0.65) !important;
    }
    .armory-paperdoll-icon-wrap {
      width: 100%;
      height: 100%;
      border-radius: 7px;
      overflow: hidden;
      display: grid;
      place-items: center;
      background: radial-gradient(circle at 50% 35%, rgba(255,255,255,0.06), rgba(6,9,16,0.92));
    }
    .armory-paperdoll-icon-wrap img {
      width: 100%;
      height: 100%;
      object-fit: cover;
      display: block;
    }
    .armory-paperdoll-glyph {
      font-size: 0.95rem;
      line-height: 1;
      opacity: 0.72;
      pointer-events: none;
    }
    .armory-paperdoll-enchant {
      position: absolute;
      top: -5px;
      right: -5px;
      padding: 1px 4px;
      border-radius: 5px;
      background: rgba(6, 9, 17, 0.94);
      border: 1px solid rgba(251, 191, 36, 0.62);
      color: #fde68a;
      font-family: var(--font-mono, ui-monospace, monospace);
      font-size: 0.57rem;
      font-weight: 800;
      line-height: 1.15;
      pointer-events: none;
      box-shadow: 0 2px 6px rgba(0, 0, 0, 0.65);
    }
    .armory-paperdoll-subbadge {
      position: absolute;
      bottom: -4px;
      left: -4px;
      padding: 0 3px;
      border-radius: 4px;
      background: rgba(7, 11, 20, 0.92);
      border: 1px solid rgba(56, 189, 248, 0.6);
      color: #7dd3fc;
      font-family: var(--font-mono, ui-monospace, monospace);
      font-size: 0.54rem;
      font-weight: 800;
      line-height: 1.25;
      pointer-events: none;
    }
    .armory-paperdoll-count {
      position: absolute;
      bottom: -4px;
      right: -4px;
      padding: 0 3px;
      border-radius: 4px;
      background: rgba(15, 23, 42, 0.94);
      border: 1px solid rgba(148, 163, 184, 0.45);
      color: #e2e8f0;
      font-family: var(--font-mono, ui-monospace, monospace);
      font-size: 0.54rem;
      font-weight: 700;
      line-height: 1.25;
      pointer-events: none;
    }
    .armory-studio-showcase {
      position: relative;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      perspective: 920px;
      min-width: 0;
      width: 100%;
    }
    .armory-studio-card-3d {
      position: relative;
      width: 100%;
      max-width: 224px;
      aspect-ratio: 3 / 4;
      transform-style: preserve-3d;
      will-change: transform;
      display: flex;
      align-items: center;
      justify-content: center;
    }
    .armory-studio-stage .armory-studio-center.is-clean-portrait .armory-studio-card-3d {
      max-width: 272px;
    }
    .armory-studio-halo {
      position: absolute;
      inset: -14px -18px -8px;
      border-radius: 26px;
      pointer-events: none;
      filter: blur(22px);
      opacity: 0.58;
      transform: translateZ(-24px);
    }
    .armory-studio-portrait-frame {
      position: relative;
      width: 100%;
      height: 100%;
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      border-radius: 16px;
      overflow: hidden;
      border: 1px solid rgba(255, 255, 255, 0.14);
      box-shadow:
        0 20px 38px rgba(0, 0, 0, 0.62),
        0 0 28px rgba(0, 0, 0, 0.35),
        inset 0 1px 0 rgba(255, 255, 255, 0.16);
      background: #10131c;
      transform: translateZ(8px);
    }
    .armory-studio-portrait-media {
      position: relative;
      flex: 1 1 auto;
      min-height: 0;
      width: 100%;
      overflow: hidden;
      display: flex;
      align-items: stretch;
      justify-content: center;
      background: linear-gradient(180deg, rgba(16, 19, 28, 0.32) 0%, #090c15 100%);
    }
    .armory-studio-portrait-img {
      width: 100%;
      height: 100%;
      object-fit: cover;
      object-position: center top;
      display: block;
      pointer-events: none;
      user-select: none;
      -webkit-user-drag: none;
    }
    .armory-studio-portrait-fallback {
      width: 100%;
      height: 100%;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 10px;
      padding: 18px;
      text-align: center;
      box-sizing: border-box;
    }
    .armory-studio-portrait-nameplate {
      position: relative;
      z-index: 2;
      flex-shrink: 0;
      display: flex;
      align-items: center;
      gap: 8px;
      padding: 7px 10px;
      background: linear-gradient(180deg, rgba(11, 15, 25, 0.94) 0%, rgba(6, 9, 17, 0.99) 100%);
      border-top: 1px solid rgba(255, 255, 255, 0.11);
      box-sizing: border-box;
    }
    .armory-studio-portrait-nameplate-icon {
      width: 28px;
      height: 28px;
      border-radius: 7px;
      display: grid;
      place-items: center;
      flex-shrink: 0;
      background: rgba(15, 23, 42, 0.9);
      border: 1px solid rgba(148, 163, 184, 0.32);
      overflow: hidden;
    }
    .armory-studio-portrait-nameplate-meta {
      min-width: 0;
      flex: 1;
      display: flex;
      flex-direction: column;
      gap: 1px;
      text-align: left;
    }
    .armory-studio-portrait-name {
      font-size: 0.77rem;
      font-weight: 800;
      line-height: 1.18;
      color: #f8fafc;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      text-shadow: 0 1px 2px rgba(0, 0, 0, 0.85);
    }
    .armory-studio-portrait-sub {
      font-size: 0.64rem;
      font-weight: 600;
      line-height: 1.18;
      color: #cbd5e1;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .armory-studio-vignette {
      position: absolute;
      inset: 0;
      pointer-events: none;
      background:
        linear-gradient(180deg, rgba(8, 10, 16, 0.14) 0%, rgba(8, 10, 16, 0) 18%, rgba(8, 10, 16, 0) 74%, rgba(7, 9, 15, 0.88) 100%),
        radial-gradient(ellipse 85% 90% at 50% 38%, transparent 62%, rgba(5, 7, 13, 0.45) 100%);
    }
    .armory-studio-sheen {
      position: absolute;
      inset: 0;
      pointer-events: none;
      mix-blend-mode: screen;
      opacity: 0.42;
    }
    .armory-studio-floor-shadow {
      width: 78%;
      height: 18px;
      margin-top: -4px;
      border-radius: 50%;
      pointer-events: none;
      filter: blur(5px);
      opacity: 0.85;
    }
    .armory-studio-hint {
      position: absolute;
      bottom: 6px;
      left: 0;
      right: 0;
      text-align: center;
      font-size: 0.61rem;
      color: rgba(148, 163, 184, 0.72);
      pointer-events: none;
      z-index: 3;
      letter-spacing: 0.02em;
    }
    .armory-studio-pedestal {
      position: relative;
      z-index: 3;
      padding: 10px 11px 11px;
      background: linear-gradient(180deg, rgba(11, 14, 22, 0.96) 0%, rgba(7, 10, 17, 0.99) 100%);
      border-top: 1px solid rgba(148, 163, 184, 0.15);
      display: flex;
      flex-direction: column;
      gap: 7px;
    }
    .armory-studio-ped-row {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      min-width: 0;
    }
    .armory-studio-mode-toggle {
      display: inline-flex;
      align-items: center;
      padding: 2px;
      border-radius: 7px;
      background: rgba(15, 23, 42, 0.9);
      border: 1px solid rgba(148, 163, 184, 0.2);
      flex-shrink: 0;
    }
    .armory-studio-mode-btn {
      padding: 2px 7px;
      border: none;
      border-radius: 5px;
      background: transparent;
      color: #94a3b8;
      font-size: 0.63rem;
      font-weight: 700;
      cursor: pointer;
      transition: background 0.14s ease, color 0.14s ease;
      white-space: nowrap;
    }
    .armory-studio-mode-btn:hover {
      color: #e2e8f0;
    }
    .armory-studio-mode-btn.active {
      background: rgba(56, 189, 248, 0.2);
      color: #e0f2fe;
    }
    .armory-studio-chips {
      display: flex;
      align-items: center;
      gap: 5px;
      flex-wrap: wrap;
      min-width: 0;
    }
    .armory-studio-chip {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      padding: 3px 7px;
      border-radius: 7px;
      background: rgba(15, 20, 32, 0.88);
      border: 1px solid rgba(148, 163, 184, 0.24);
      color: #e2e8f0;
      font-size: 0.65rem;
      font-weight: 600;
      max-width: 100%;
      min-width: 0;
      cursor: pointer;
      transition: border-color 0.14s ease, background 0.14s ease;
    }
    .armory-studio-chip:hover {
      background: rgba(30, 41, 59, 0.92);
    }
    .armory-studio-chip img {
      width: 15px;
      height: 15px;
      border-radius: 3px;
      object-fit: cover;
      flex-shrink: 0;
    }
    .armory-studio-chip-label {
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    div.armory-studio-tooltip {
      position: fixed;
      z-index: 9999;
      width: 274px;
      max-width: calc(100vw - 24px);
      padding: 0;
      border-radius: 11px;
      overflow: hidden;
      background: rgba(9, 12, 21, 0.97);
      border: 1px solid rgba(148, 163, 184, 0.35);
      box-shadow: 0 18px 42px rgba(0, 0, 0, 0.72), 0 0 0 1px rgba(255, 255, 255, 0.04) inset;
      color: #e2e8f0;
      pointer-events: none;
      opacity: 0;
      transform: translateY(3px);
      transition: opacity 0.1s ease, transform 0.1s ease;
      font-family: var(--font-sans, system-ui, sans-serif);
    }
    div.armory-studio-tooltip.is-visible {
      opacity: 1;
      transform: translateY(0);
    }
    .armory-studio-tt-head {
      padding: 9px 10px;
      display: flex;
      align-items: center;
      gap: 9px;
      border-bottom: 1px solid rgba(255, 255, 255, 0.12);
    }
    .armory-studio-tt-icon {
      width: 36px;
      height: 36px;
      border-radius: 7px;
      overflow: hidden;
      flex-shrink: 0;
      border: 1.5px solid rgba(255, 255, 255, 0.25);
      background: rgba(0, 0, 0, 0.45);
      display: grid;
      place-items: center;
    }
    .armory-studio-tt-icon img {
      width: 100%;
      height: 100%;
      object-fit: cover;
      display: block;
    }
    .armory-studio-tt-body {
      padding: 8px 10px 9px;
      display: flex;
      flex-direction: column;
      gap: 5px;
      font-size: 0.72rem;
    }
    .armory-studio-tt-row {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      gap: 8px;
      line-height: 1.3;
    }
    .armory-studio-tt-div {
      height: 1px;
      background: rgba(148, 163, 184, 0.16);
      margin: 2px 0;
    }
    .armory-studio-tt-foot {
      padding: 5px 10px;
      background: rgba(15, 23, 42, 0.78);
      border-top: 1px solid rgba(148, 163, 184, 0.12);
      font-size: 0.63rem;
      color: #94a3b8;
      display: flex;
      justify-content: space-between;
      gap: 6px;
    }
    @keyframes armoryStudioGearPulse {
      0% { box-shadow: 0 0 0 0 rgba(56, 189, 248, 0.85), 0 0 22px rgba(56, 189, 248, 0.55); transform: scale(1.012); }
      55% { box-shadow: 0 0 0 5px rgba(56, 189, 248, 0.18), 0 0 24px rgba(56, 189, 248, 0.35); transform: scale(1.005); }
      100% { box-shadow: 0 0 0 0 rgba(56, 189, 248, 0); transform: scale(1); }
    }
    .armory-studio-gear-highlight {
      animation: armoryStudioGearPulse 1.15s ease-out 2;
      outline: 1.5px solid rgba(56, 189, 248, 0.85);
      outline-offset: 1px;
    }
    @media (max-width: 1080px) {
      .armory-studio-stage {
        position: relative;
        top: 0;
      }
    }
  `;
  document.head.appendChild(style);
}

// ==================== EQUIPMENT & PAPERDOLL MAPPING ====================

function getSkinsList(character) {
  if (Array.isArray(character?.skins) && character.skins.length > 0) return character.skins;
  if (Array.isArray(character?.equippedSkins) && character.equippedSkins.length > 0) return character.equippedSkins;
  return [];
}

function findMatchingSkin(skins, slotPosList, regex) {
  if (!Array.isArray(skins) || skins.length === 0) return null;
  for (const sk of skins) {
    if (!sk) continue;
    const pos = Number(sk.slotPos || 0);
    const name = `${sk.slotName || ''} ${sk.category || ''}`;
    if (slotPosList.includes(pos) || (regex && regex.test(name))) {
      return sk;
    }
  }
  return null;
}

function buildPaperdollSlots(character, t) {
  const eq = Array.isArray(character?.equipment) ? character.equipment : [];
  const skins = getSkinsList(character);
  const used = new Set();

  const pickOne = (posList, rx, excludeRx = null) => {
    // 1. Exact slotPos match first
    for (let i = 0; i < eq.length; i++) {
      if (used.has(i) || !eq[i]) continue;
      const pos = Number(eq[i].slotPos || 0);
      if (pos > 0 && posList.includes(pos)) {
        used.add(i);
        return { item: eq[i], idx: i };
      }
    }
    // 2. Fallback slot text match
    for (let i = 0; i < eq.length; i++) {
      if (used.has(i) || !eq[i]) continue;
      const s = `${eq[i].slot || ''} ${eq[i].weaponType || ''}`;
      if (excludeRx && excludeRx.test(s)) continue;
      if (rx && rx.test(s)) {
        used.add(i);
        return { item: eq[i], idx: i };
      }
    }
    return null;
  };

  const pickMany = (posList, rx) => {
    const found = [];
    for (let i = 0; i < eq.length; i++) {
      if (used.has(i) || !eq[i]) continue;
      const pos = Number(eq[i].slotPos || 0);
      const s = `${eq[i].slot || ''} ${eq[i].weaponType || ''}`;
      if ((pos > 0 && posList.includes(pos)) || (rx && rx.test(s))) {
        used.add(i);
        found.push({ item: eq[i], idx: i });
      }
    }
    // Sort highest rarity / itemLevel first so the best piece leads the slot icon
    found.sort((a, b) => {
      const ra = slotRarityMeta(a.item?.rarity).rank;
      const rb = slotRarityMeta(b.item?.rarity).rank;
      if (rb !== ra) return rb - ra;
      return Number(b.item?.itemLevel || 0) - Number(a.item?.itemLevel || 0);
    });
    return found;
  };

  const helm = pickOne([3], /helm|head|hat|kopf/i);
  const shoulders = pickOne([4], /shoulder|pauldron|schulter/i);
  const chest = pickOne([5], /torso|chest|top|brust|armor|breastplate|cuirass|robe/i);
  const gloves = pickOne([7], /glove|hand|gauntlet|handschuh/i);
  const legs = pickOne([6], /pant|leg|greave|hose|bein/i);
  const boots = pickOne([8], /boot|shoe|feet|stiefel|schuh/i);

  const mainHand = pickOne([1], /main|weapon|waffe|right/i, /sub|off|shield|guard|nebenhand|schild/i);
  let offHand = pickOne([2], /sub|off|shield|guard|nebenhand|schild/i);
  let offHandIsCape = false;
  if (!offHand) {
    const cape = pickOne([19], /cape|cloak|umhang/i);
    if (cape) {
      offHand = cape;
      offHandIsCape = true;
    }
  }

  const necklace = pickOne([10], /neck|halskette/i);
  const earrings = pickMany([11, 12], /ear|ohrring/i);
  const ringsBelt = pickMany([13, 14, 17, 15, 16, 22], /ring|belt|gürtel|waist|bracelet|armband|amulet|talisman/i);

  const pw = character?.petWing || null;
  const wingSkin = findMatchingSkin(skins, [99], /wing|flügel/i);
  const hasWings = Boolean(pw?.wingName || pw?.wingIconUrl || wingSkin);
  const hasPet = Boolean(pw?.petName || pw?.petIconUrl);

  const leftSlots = [
    {
      key: 'helm',
      label: t('Helm', 'Helm'),
      glyph: '⛑',
      kind: 'gear',
      primary: helm,
      extras: [],
      skin: findMatchingSkin(skins, [3], /helm|head|hat|kopf/i)
    },
    {
      key: 'shoulders',
      label: t('Schultern', 'Shoulders'),
      glyph: '🛡',
      kind: 'gear',
      primary: shoulders,
      extras: [],
      skin: findMatchingSkin(skins, [4], /shoulder|pauldron|schulter/i)
    },
    {
      key: 'chest',
      label: t('Brust / Rüstung', 'Chest / Armor'),
      glyph: '❖',
      kind: 'gear',
      primary: chest,
      extras: [],
      skin: findMatchingSkin(skins, [5], /torso|chest|top|armor|costume|outfit|brust/i)
    },
    {
      key: 'gloves',
      label: t('Handschuhe', 'Gloves'),
      glyph: '🧤',
      kind: 'gear',
      primary: gloves,
      extras: [],
      skin: findMatchingSkin(skins, [7], /glove|hand|gauntlet/i)
    },
    {
      key: 'legs',
      label: t('Beine', 'Legs'),
      glyph: '👖',
      kind: 'gear',
      primary: legs,
      extras: [],
      skin: findMatchingSkin(skins, [6], /pant|leg|greave/i)
    },
    {
      key: 'boots',
      label: t('Stiefel', 'Boots'),
      glyph: '🥾',
      kind: 'gear',
      primary: boots,
      extras: [],
      skin: findMatchingSkin(skins, [8], /boot|shoe|feet/i)
    }
  ];

  const rightSlots = [
    {
      key: 'mainHand',
      label: t('Hauptwaffe', 'Main-Hand'),
      glyph: '⚔',
      kind: 'gear',
      primary: mainHand,
      extras: [],
      skin: findMatchingSkin(skins, [1], /main|weapon|waffe/i)
    },
    {
      key: 'offHand',
      label: offHandIsCape ? t('Umhang', 'Cape') : t('Nebenhand', 'Off-Hand'),
      glyph: offHandIsCape ? '🧣' : '⛨',
      kind: 'gear',
      primary: offHand,
      extras: [],
      skin: findMatchingSkin(skins, [2, 19], /sub|off|shield|cape|cloak/i)
    },
    {
      key: 'wings',
      label: t('Flügel', 'Wings'),
      glyph: '🪽',
      kind: 'wing',
      wing: hasWings
        ? {
            name: pw?.wingName || wingSkin?.name || t('Daeva-Flügel', 'Daeva Wings'),
            grade: pw?.wingGrade || wingSkin?.rarity || 'Unique',
            iconUrl: pw?.wingIconUrl || wingSkin?.iconUrl || '',
            skinName: pw?.wingName && wingSkin?.name && wingSkin.name !== pw.wingName ? wingSkin.name : ''
          }
        : null
    },
    {
      key: 'pet',
      label: t('Begleiter', 'Pet'),
      glyph: '🐾',
      kind: 'pet',
      pet: hasPet
        ? {
            name: pw?.petName || t('Begleiter', 'Pet'),
            level: Number(pw?.petLevel || 0),
            iconUrl: pw?.petIconUrl || ''
          }
        : null
    },
    {
      key: 'necklace',
      label: t('Halskette', 'Necklace'),
      glyph: '📿',
      kind: 'gear',
      primary: necklace,
      extras: []
    },
    {
      key: 'earrings',
      label: t('Ohrringe', 'Earrings'),
      glyph: '✦',
      kind: 'gear',
      primary: earrings[0] || null,
      extras: earrings.slice(1)
    },
    {
      key: 'ringsBelt',
      label: t('Ringe / Gürtel', 'Rings / Belt'),
      glyph: '💍',
      kind: 'gear',
      primary: ringsBelt[0] || null,
      extras: ringsBelt.slice(1)
    }
  ];

  return { leftSlots, rightSlots, mainHand };
}

function analyzeCharacterSummary(character, classColorHex) {
  const classKey = normalizeClassKey(character?.className);
  const factionRaw = String(character?.faction || character?.race || '').toLowerCase();
  const isElyos = factionRaw.includes('elyos') || factionRaw.includes('천족');
  const eq = Array.isArray(character?.equipment) ? character.equipment : [];

  const counts = { heroic: 0, unique: 0, special: 0, rare: 0, common: 0 };
  let enchantSum = 0;
  let enchantCount = 0;
  let exceedSum = 0;

  for (const item of eq) {
    if (!item) continue;
    const r = slotRarityMeta(item.rarity);
    if (counts[r.key] !== undefined) counts[r.key] += 1;
    const ench = Number(item.enchantLevel || 0);
    if (ench > 0) {
      enchantSum += ench;
      enchantCount += 1;
    }
    exceedSum += Number(item.exceedLevel || 0);
  }

  let dominantKey = 'rare';
  if (counts.heroic >= 2 || (counts.heroic >= 1 && counts.heroic >= counts.unique)) {
    dominantKey = 'heroic';
  } else if (counts.unique >= 1 && counts.unique >= counts.special) {
    dominantKey = 'unique';
  } else if (counts.special >= 1) {
    dominantKey = 'special';
  } else if (counts.rare === 0 && eq.length === 0) {
    dominantKey = 'common';
  }

  const dominantRarity = slotRarityMeta(dominantKey);
  const avgEnchant = enchantCount > 0 ? Math.round((enchantSum / enchantCount) * 10) / 10 : 0;
  const ilvl = Number(character?.itemLevel || 0)
    || eq.reduce((s, e) => s + Number(e?.itemLevel || 0), 0);

  return {
    classKey,
    isElyos,
    factionLabel: isElyos ? 'Elyos' : 'Asmodian',
    dominantRarity,
    rarityRgb: hexToRgb(dominantRarity.hex),
    classRgb: hexToRgb(classColorHex || dominantRarity.hex),
    avgEnchant,
    exceedSum,
    ilvl,
    eqCount: eq.length
  };
}

// ==================== SLOT RENDERING & IN-GAME HOVER TOOLTIP ====================

function renderPaperdollSlotHtml(slot) {
  if (slot.kind === 'wing') {
    const w = slot.wing;
    if (!w) {
      return `
        <button type="button" class="armory-paperdoll-slot is-empty" data-slot-key="${esc(slot.key)}" title="${esc(slot.label)}">
          <div class="armory-paperdoll-icon-wrap"><span class="armory-paperdoll-glyph">${slot.glyph}</span></div>
        </button>`;
    }
    const r = slotRarityMeta(w.grade);
    return `
      <button type="button" class="armory-paperdoll-slot rarity-${esc(r.key)}" data-rarity="${esc(r.key)}" data-slot-key="${esc(slot.key)}"
        aria-label="${esc(slot.label)}: ${esc(w.name)}"
        style="border-color:${r.border};background:${r.bg};box-shadow:inset 0 0 12px ${r.glow}, 0 4px 12px rgba(0,0,0,0.45);">
        <div class="armory-paperdoll-icon-wrap">
          ${w.iconUrl
            ? `<img src="${esc(w.iconUrl)}" alt="${esc(w.name)}" referrerpolicy="no-referrer"
                onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" />
               <span class="armory-paperdoll-glyph" style="display:none;color:${r.text};">${slot.glyph}</span>`
            : `<span class="armory-paperdoll-glyph" style="color:${r.text};">${slot.glyph}</span>`}
        </div>
      </button>`;
  }

  if (slot.kind === 'pet') {
    const p = slot.pet;
    if (!p) {
      return `
        <button type="button" class="armory-paperdoll-slot is-empty" data-slot-key="${esc(slot.key)}" title="${esc(slot.label)}">
          <div class="armory-paperdoll-icon-wrap"><span class="armory-paperdoll-glyph">${slot.glyph}</span></div>
        </button>`;
    }
    return `
      <button type="button" class="armory-paperdoll-slot" data-slot-key="${esc(slot.key)}"
        aria-label="${esc(slot.label)}: ${esc(p.name)}"
        style="border-color:rgba(56,189,248,0.58);background:rgba(56,189,248,0.12);box-shadow:inset 0 0 10px rgba(56,189,248,0.2), 0 4px 12px rgba(0,0,0,0.45);">
        <div class="armory-paperdoll-icon-wrap">
          ${p.iconUrl
            ? `<img src="${esc(p.iconUrl)}" alt="${esc(p.name)}" referrerpolicy="no-referrer"
                onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" />
               <span class="armory-paperdoll-glyph" style="display:none;color:#7dd3fc;">${slot.glyph}</span>`
            : `<span class="armory-paperdoll-glyph" style="color:#7dd3fc;">${slot.glyph}</span>`}
        </div>
        ${p.level > 0 ? `<span class="armory-paperdoll-subbadge">Lv${p.level}</span>` : ''}
      </button>`;
  }

  const entry = slot.primary;
  if (!entry || !entry.item) {
    return `
      <button type="button" class="armory-paperdoll-slot is-empty" data-slot-key="${esc(slot.key)}" title="${esc(slot.label)}">
        <div class="armory-paperdoll-icon-wrap"><span class="armory-paperdoll-glyph">${slot.glyph}</span></div>
      </button>`;
  }

  const item = entry.item;
  const r = slotRarityMeta(item.rarity);
  const iconUrl = String(item.iconUrl || slot.skin?.iconUrl || '').trim();
  const ench = Number(item.enchantLevel || 0);
  const exc = Number(item.exceedLevel || 0);
  const totalCount = 1 + (Array.isArray(slot.extras) ? slot.extras.length : 0);

  return `
    <button type="button" class="armory-paperdoll-slot rarity-${esc(r.key)}"
      data-rarity="${esc(r.key)}"
      data-slot-key="${esc(slot.key)}"
      data-slot-gear-idx="${entry.idx}"
      aria-label="${esc(slot.label)}: ${esc(item.itemName)}"
      style="border-color:${r.border};background:${r.bg};box-shadow:inset 0 0 12px ${r.glow}, 0 4px 12px rgba(0,0,0,0.48);">
      <div class="armory-paperdoll-icon-wrap">
        ${iconUrl
          ? `<img src="${esc(iconUrl)}" alt="${esc(item.itemName)}" referrerpolicy="no-referrer"
              onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" />
             <span class="armory-paperdoll-glyph" style="display:none;color:${r.text};">${slot.glyph}</span>`
          : `<span class="armory-paperdoll-glyph" style="color:${r.text};">${slot.glyph}</span>`}
      </div>
      ${ench > 0 ? `<span class="armory-paperdoll-enchant">+${ench}</span>` : ''}
      ${exc > 0 ? `<span class="armory-paperdoll-subbadge">♦${exc}</span>` : ''}
      ${totalCount > 1 ? `<span class="armory-paperdoll-count">×${totalCount}</span>` : ''}
    </button>`;
}

function renderSlotTooltipHtml(slot, vis, t) {
  if (!slot) return '';

  if (slot.kind === 'wing' && slot.wing) {
    const w = slot.wing;
    const r = slotRarityMeta(w.grade);
    return `
      <div class="armory-studio-tt-head" style="background:${r.headerGrad};">
        <div class="armory-studio-tt-icon" style="border-color:${r.border};">
          ${w.iconUrl
            ? `<img src="${esc(w.iconUrl)}" alt="" referrerpolicy="no-referrer" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;color:${r.text};">🪽</span>`
            : `<span style="color:${r.text};">🪽</span>`}
        </div>
        <div style="min-width:0;flex:1;">
          <div style="font-weight:800;font-size:0.8rem;color:#ffffff;line-height:1.22;word-break:break-word;">${esc(w.name)}</div>
          <div style="font-size:0.68rem;color:rgba(255,255,255,0.82);margin-top:2px;">${esc(slot.label)} · ${esc(r.label)}</div>
        </div>
      </div>
      <div class="armory-studio-tt-body">
        <div class="armory-studio-tt-row">
          <span style="color:#94a3b8;">${t('Fraktion', 'Faction')}</span>
          <span style="color:${vis.isElyos ? '#fde68a' : '#d8b4fe'};font-weight:700;">${esc(vis.factionLabel)}</span>
        </div>
        ${w.skinName ? `
          <div class="armory-studio-tt-row">
            <span style="color:#94a3b8;">${t('Flügel-Skin', 'Wing Skin')}</span>
            <span style="color:#7dd3fc;font-weight:600;text-align:right;">${esc(w.skinName)}</span>
          </div>` : ''}
      </div>
      <div class="armory-studio-tt-foot">
        <span>${t('Klicken: Zu Flügel & Begleiter scrollen', 'Click: Scroll to Wings & Pet')}</span>
      </div>`;
  }

  if (slot.kind === 'pet' && slot.pet) {
    const p = slot.pet;
    return `
      <div class="armory-studio-tt-head" style="background:linear-gradient(135deg, rgba(14,116,144,0.9), rgba(15,23,42,0.96));">
        <div class="armory-studio-tt-icon" style="border-color:rgba(56,189,248,0.65);">
          ${p.iconUrl
            ? `<img src="${esc(p.iconUrl)}" alt="" referrerpolicy="no-referrer" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;color:#7dd3fc;">🐾</span>`
            : '<span style="color:#7dd3fc;">🐾</span>'}
        </div>
        <div style="min-width:0;flex:1;">
          <div style="font-weight:800;font-size:0.8rem;color:#ffffff;line-height:1.22;word-break:break-word;">${esc(p.name)}</div>
          <div style="font-size:0.68rem;color:rgba(255,255,255,0.82);margin-top:2px;">${esc(slot.label)}${p.level > 0 ? ` · Lv.${p.level}` : ''}</div>
        </div>
      </div>
      <div class="armory-studio-tt-foot">
        <span>${t('Klicken: Zu Flügel & Begleiter scrollen', 'Click: Scroll to Wings & Pet')}</span>
      </div>`;
  }

  const item = slot.primary?.item;
  if (!item) return '';

  const r = slotRarityMeta(item.rarity);
  const ench = Number(item.enchantLevel || 0);
  const exc = Number(item.exceedLevel || 0);
  const baseIlvl = Number(item.baseItemLevel || 0);
  const bonusIlvl = Number(item.bonusItemLevel || 0);
  const totalIlvl = Number(item.itemLevel || (baseIlvl + bonusIlvl) || 0);
  const soulRate = Number(item.soulBindRate || 0);
  const iconUrl = String(item.iconUrl || slot.skin?.iconUrl || '').trim();

  const mainStats = Array.isArray(item.mainStats) ? item.mainStats : [];
  const subStats = Array.isArray(item.subStats) && item.subStats.length > 0
    ? item.subStats
    : (Array.isArray(item.bonusStats) ? item.bonusStats.map((line) => ({ name: String(line), value: '', isAdded: false })) : []);
  const subSkills = Array.isArray(item.subSkills) ? item.subSkills : [];
  const extras = Array.isArray(slot.extras) ? slot.extras : [];

  const ilvlDisplay = baseIlvl > 0
    ? `${baseIlvl}${bonusIlvl > 0 ? ` <span style="color:#4ade80;">(+${bonusIlvl})</span>` : ''}`
    : (totalIlvl > 0 ? String(totalIlvl) : '—');

  return `
    <div class="armory-studio-tt-head" style="background:${r.headerGrad};">
      <div class="armory-studio-tt-icon" style="border-color:${r.border};">
        ${iconUrl
          ? `<img src="${esc(iconUrl)}" alt="" referrerpolicy="no-referrer" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline';" /><span style="display:none;color:${r.text};">${slot.glyph}</span>`
          : `<span style="color:${r.text};">${slot.glyph}</span>`}
      </div>
      <div style="min-width:0;flex:1;">
        <div style="font-weight:800;font-size:0.8rem;color:#ffffff;line-height:1.22;word-break:break-word;">
          ${ench > 0 ? `<span class="mono" style="color:#fde68a;">+${ench}</span> ` : ''}${esc(item.itemName)}
        </div>
        <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;font-size:0.67rem;color:rgba(255,255,255,0.85);margin-top:2px;">
          <span style="font-weight:700;">${esc(r.label)}</span>
          <span style="opacity:0.55;">·</span>
          <span>${esc(item.weaponType || item.slot || slot.label)}</span>
          <span style="opacity:0.55;">·</span>
          <span class="mono">iLvl ${ilvlDisplay}</span>
        </div>
      </div>
    </div>

    <div class="armory-studio-tt-body">
      ${(exc > 0 || soulRate > 0) ? `
        <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;font-size:0.69rem;">
          ${exc > 0
            ? `<span style="color:#7dd3fc;font-weight:700;">${'♦'.repeat(Math.min(5, exc))} Exceed +${exc}</span>`
            : '<span></span>'}
          ${soulRate > 0
            ? `<span class="mono" style="color:#fbbf24;font-weight:700;">✦ Soulbind ${soulRate.toFixed(soulRate % 1 ? 1 : 0)}%</span>`
            : ''}
        </div>` : ''}

      ${mainStats.length > 0 ? `
        <div class="armory-studio-tt-div"></div>
        ${mainStats.slice(0, 4).map((st) => {
          const isExc = Boolean(st.isExceed);
          const rawVal = String(st.value || '').trim();
          const rawExtra = String(st.extra || '').trim();
          const hasExtra = rawExtra && rawExtra !== '0' && rawExtra !== '0%' && rawExtra !== '+0';
          const valText = (!rawVal || rawVal === '0') && hasExtra
            ? rawExtra.replace(/^\+/, '')
            : `${rawVal}${hasExtra ? ` (${rawExtra.startsWith('+') || rawExtra.startsWith('-') ? rawExtra : `+${rawExtra}`})` : ''}`;
          return `
            <div class="armory-studio-tt-row" style="color:${isExc ? '#fb923c' : '#e2e8f0'};">
              <span style="color:${isExc ? '#fb923c' : '#cbd5e1'};">${isExc ? '♦ ' : ''}${esc(st.name)}</span>
              <span class="mono" style="font-weight:700;text-align:right;">${esc(valText)}</span>
            </div>`;
        }).join('')}` : ''}

      ${subStats.length > 0 ? `
        <div class="armory-studio-tt-div"></div>
        ${subStats.slice(0, 4).map((sub) => `
          <div class="armory-studio-tt-row" style="color:${sub.isAdded ? '#e9d5ff' : '#cbd5e1'};">
            <span>${sub.isAdded ? '✦ ' : ''}${esc(sub.name)}</span>
            ${sub.value ? `<span class="mono" style="font-weight:700;color:${sub.isAdded ? '#d8b4fe' : '#f8fafc'};">${esc(sub.value)}</span>` : ''}
          </div>`).join('')}` : ''}

      ${subSkills.length > 0 ? `
        <div class="armory-studio-tt-div"></div>
        ${subSkills.slice(0, 2).map((sk) => {
          const skName = sk.skillName || sk.name || '';
          const lv = Number(sk.bonusLevel || sk.level || 1);
          return skName ? `
            <div class="armory-studio-tt-row" style="color:#7dd3fc;">
              <span>✦ ${esc(skName)}</span>
              <span class="mono" style="font-weight:800;">+${lv}</span>
            </div>` : '';
        }).join('')}` : ''}

      ${item.theostoneName ? `
        <div class="armory-studio-tt-div"></div>
        <div style="font-size:0.69rem;color:#38bdf8;font-weight:600;">✦ ${esc(item.theostoneName)}</div>` : ''}

      ${slot.skin?.name ? `
        <div style="font-size:0.67rem;color:#a5b4fc;">🎨 ${t('Skin', 'Skin')}: ${esc(slot.skin.name)}</div>` : ''}

      ${extras.length > 0 ? `
        <div class="armory-studio-tt-div"></div>
        <div style="font-size:0.65rem;color:#94a3b8;font-weight:700;text-transform:uppercase;letter-spacing:0.05em;">
          ${t('Weitere Slots', 'Additional Equipped')} (${extras.length})
        </div>
        ${extras.slice(0, 4).map((ex) => {
          const er = slotRarityMeta(ex.item?.rarity);
          const eEnch = Number(ex.item?.enchantLevel || 0);
          return `
            <div class="armory-studio-tt-row" style="font-size:0.68rem;">
              <span style="color:${er.text};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${eEnch > 0 ? `+${eEnch} ` : ''}${esc(ex.item?.itemName || '')}</span>
              <span class="mono" style="color:#94a3b8;flex-shrink:0;">${ex.item?.itemLevel ? `iLvl ${ex.item.itemLevel}` : ''}</span>
            </div>`;
        }).join('')}` : ''}
    </div>

    <div class="armory-studio-tt-foot">
      <span>${t('Klicken: In Gear-Liste hervorheben', 'Click: Highlight in Equipment list')}</span>
      <span style="color:#7dd3fc;">Shift+Click: ⓘ</span>
    </div>`;
}

// ==================== AMBIENT STUDIO LIGHTING & AETHER MOTES CANVAS ====================

function createStudioMotes(count) {
  const motes = [];
  for (let i = 0; i < count; i++) {
    motes.push({
      x: Math.random(),
      y: Math.random(),
      r: 0.9 + Math.random() * 2.2,
      vy: 0.018 + Math.random() * 0.036,
      vx: (Math.random() - 0.5) * 0.012,
      phase: Math.random() * Math.PI * 2,
      useRarity: Math.random() < 0.42
    });
  }
  return motes;
}

function renderStudioBackdrop(ctx2d, w, h, preset, vis, rotY, rotX, motes, time) {
  ctx2d.clearRect(0, 0, w, h);

  // 1. Clean matte studio cyclorama base gradient
  const baseGrad = ctx2d.createLinearGradient(0, 0, 0, h);
  baseGrad.addColorStop(0, preset.bgTop);
  baseGrad.addColorStop(0.54, preset.bgMid);
  baseGrad.addColorStop(1, preset.bgBot);
  ctx2d.fillStyle = baseGrad;
  ctx2d.fillRect(0, 0, w, h);

  // Subtle parallax offset linked to 3D tilt angle
  const shiftX = (rotY / 20) * w * 0.09;
  const shiftY = (rotX / 14) * h * 0.06;

  // 2. Soft overhead studio spotlight cone
  const spotX = w * 0.5 - shiftX * 0.8;
  const spotY = h * 0.14 - shiftY * 0.5;
  const spotGrad = ctx2d.createRadialGradient(spotX, spotY, 8, w * 0.5, h * 0.36, Math.max(w, h) * 0.72);
  spotGrad.addColorStop(0, rgbCss(preset.spotRgb, preset.spotAlpha));
  spotGrad.addColorStop(0.45, rgbCss(preset.spotRgb, preset.spotAlpha * 0.34));
  spotGrad.addColorStop(1, 'rgba(0,0,0,0)');
  ctx2d.fillStyle = spotGrad;
  ctx2d.fillRect(0, 0, w, h);

  // 3. Soft Heroic / Unique / Special rarity aura halo behind centerpiece character
  const pulse = 0.88 + 0.12 * Math.sin(time * 1.9);
  const haloX = w * 0.5 + shiftX * 0.55;
  const haloY = h * 0.48 + shiftY * 0.45;
  const haloRad = Math.min(w, h) * 0.52;
  const haloGrad = ctx2d.createRadialGradient(haloX, haloY, 10, haloX, haloY, haloRad);
  haloGrad.addColorStop(0, rgbCss(vis.rarityRgb, 0.22 * pulse));
  haloGrad.addColorStop(0.5, rgbCss(preset.rimRgb, preset.rimAlpha * pulse));
  haloGrad.addColorStop(1, 'rgba(0,0,0,0)');
  ctx2d.fillStyle = haloGrad;
  ctx2d.fillRect(0, 0, w, h);

  // 4. Subtle studio floor horizon curve & rim glow
  const floorY = h * 0.86;
  const floorGrad = ctx2d.createRadialGradient(w * 0.5, floorY, 6, w * 0.5, floorY, w * 0.48);
  floorGrad.addColorStop(0, rgbCss(vis.rarityRgb, 0.16));
  floorGrad.addColorStop(0.6, rgbCss(preset.rimRgb, 0.08));
  floorGrad.addColorStop(1, 'rgba(0,0,0,0)');
  ctx2d.fillStyle = floorGrad;
  ctx2d.fillRect(0, floorY - 46, w, 92);

  // 5. Delicate floating Aether motes
  for (const m of motes) {
    const yNorm = ((m.y - time * m.vy) % 1 + 1) % 1;
    const xNorm = ((m.x + Math.sin(time * 0.65 + m.phase) * 0.025 + time * m.vx) % 1 + 1) % 1;
    const px = xNorm * w + shiftX * 0.35;
    const py = yNorm * h + shiftY * 0.25;
    const fade = Math.sin(yNorm * Math.PI);
    const twinkle = 0.55 + 0.45 * Math.sin(time * 2.4 + m.phase);
    const alpha = clamp(fade * twinkle * 0.52, 0, 0.65);
    if (alpha <= 0.02) continue;

    const col = m.useRarity ? vis.rarityRgb : preset.moteRgb;
    const g = ctx2d.createRadialGradient(px, py, 0, px, py, m.r * 2.6);
    g.addColorStop(0, rgbCss([255, 255, 255], alpha));
    g.addColorStop(0.45, rgbCss(col, alpha * 0.72));
    g.addColorStop(1, 'rgba(0,0,0,0)');
    ctx2d.fillStyle = g;
    ctx2d.beginPath();
    ctx2d.arc(px, py, m.r * 2.6, 0, Math.PI * 2);
    ctx2d.fill();
  }
}

// ==================== PUBLIC MOUNT & LIFECYCLE API ====================

export function unmountArmory3dViewer(hostEl) {
  for (const ctrl of Array.from(ACTIVE_CONTROLLERS)) {
    if (!hostEl || ctrl.hostEl === hostEl || !ctrl.hostEl?.isConnected) {
      try { ctrl.destroy(); } catch {}
      ACTIVE_CONTROLLERS.delete(ctrl);
    }
  }
}

export function destroyAllArmory3dViewers() {
  for (const ctrl of Array.from(ACTIVE_CONTROLLERS)) {
    try { ctrl.destroy(); } catch {}
  }
  ACTIVE_CONTROLLERS.clear();
}

export function mountArmory3dViewer(hostEl, character, opts = {}) {
  if (!hostEl || !character) return null;

  ensureDressingRoomStyles();

  // Clean up stale or duplicate controllers for this host
  for (const ctrl of Array.from(ACTIVE_CONTROLLERS)) {
    if (!ctrl.hostEl || !ctrl.hostEl.isConnected || ctrl.hostEl === hostEl) {
      try { ctrl.destroy(); } catch {}
      ACTIVE_CONTROLLERS.delete(ctrl);
    }
  }

  const t = typeof opts?.t === 'function' ? opts.t : ((de, en) => en);
  const resolvedClassColor = typeof opts?.classColor === 'function'
    ? opts.classColor(character.className)
    : (typeof opts?.classColor === 'string' && opts.classColor ? opts.classColor : '#60a5fa');
  const fmtNum = typeof opts?.fmtNum === 'function'
    ? opts.fmtNum
    : ((n) => Math.round(Number(n) || 0).toLocaleString());
  const onOpenWeaponTooltip = typeof opts?.onOpenWeaponTooltip === 'function' ? opts.onOpenWeaponTooltip : null;

  const vis = analyzeCharacterSummary(character, resolvedClassColor);
  const paperdoll = buildPaperdollSlots(character, t);
  const allSlotsByKey = new Map();
  for (const s of [...paperdoll.leftSlots, ...paperdoll.rightSlots]) {
    allSlotsByKey.set(s.key, s);
  }

  const cacheKey = String(character.id || character.name || 'default');
  const saved = STUDIO_STATE_CACHE.get(cacheKey);
  const state = {
    preset: saved && PRESETS[saved.preset] ? saved.preset : 'studio',
    zoom: saved ? clamp(Number(saved.zoom || 1), 0.8, 1.45) : 1.0,
    autoTilt: saved ? Boolean(saved.autoTilt) : true,
    viewMode: saved?.viewMode === 'clean' ? 'clean' : 'paperdoll',
    targetRotY: saved ? clamp(Number(saved.targetRotY || 0), -20, 20) : 0,
    targetRotX: saved ? clamp(Number(saved.targetRotX || 0), -14, 14) : 0,
    rotY: 0,
    rotX: 0
  };
  STUDIO_STATE_CACHE.set(cacheKey, state);

  const portraitUrl = String(character?.profileImageUrl || '').trim();
  const mainWeaponEntry = paperdoll.mainHand;
  const mainWeapon = mainWeaponEntry?.item || null;
  const mainWeaponRarity = mainWeapon ? slotRarityMeta(mainWeapon.rarity) : null;
  const pw = character?.petWing || null;
  const wingLabel = pw?.wingName || (vis.isElyos ? t('Elyos Flügel', 'Elyos Wings') : t('Asmodier Flügel', 'Asmodian Wings'));
  const wingRarity = slotRarityMeta(pw?.wingGrade || (vis.isElyos ? 'Unique' : 'Heroic'));
  const wingIconUrl = String(pw?.wingIconUrl || '').trim();

  const motes = createStudioMotes(28);
  const presetObj = () => PRESETS[state.preset] || PRESETS.studio;

  hostEl.innerHTML = `
    <div class="armory-3d-stage armory-studio-stage" data-studio-stage data-preset="${esc(state.preset)}" style="border-color:${vis.dominantRarity.hex}44;">
      <!-- Top Studio Lighting & Controls Toolbar -->
      <div class="armory-studio-toolbar">
        <div class="armory-studio-presets" role="group" aria-label="${esc(t('Studio-Beleuchtung', 'Studio Lighting'))}">
          ${Object.values(PRESETS).map((p) => `
            <button type="button" class="armory-studio-btn ${state.preset === p.id ? 'active' : ''}" data-studio-preset="${p.id}">
              ${esc(t(p.labelDe, p.labelEn))}
            </button>`).join('')}
        </div>
        <div class="armory-studio-actions">
          <button type="button" class="armory-studio-btn" data-studio-zoom="-0.1" title="${esc(t('Herauszoomen', 'Zoom out'))}">−</button>
          <button type="button" class="armory-studio-btn" data-studio-zoom="0.1" title="${esc(t('Hineinzoomen', 'Zoom in'))}">+</button>
          <button type="button" class="armory-studio-btn ${state.autoTilt ? 'active' : ''}" data-studio-autotilt
            title="${esc(t('Sanfte 3D-Tilt-Animation umschalten', 'Toggle smooth 3D-Tilt animation'))}">
            ↻ ${esc(t('3D-Tilt', '3D-Tilt'))}
          </button>
          <button type="button" class="armory-studio-btn" data-studio-reset title="${esc(t('Ansicht zurücksetzen', 'Reset view'))}">
            ⌖ ${esc(t('Reset', 'Reset'))}
          </button>
        </div>
      </div>

      <!-- Interactive Dressing Room Studio Stage -->
      <div class="armory-studio-viewport" data-studio-viewport>
        <canvas class="armory-studio-bg-canvas" data-studio-canvas></canvas>

        <!-- Minimal Top Studio HUD -->
        <div class="armory-studio-hud-top">
          <span class="armory-studio-chip-top" style="color:#e2e8f0;">
            ✦ ${esc(t('Dressing Room', 'Dressing Room'))}
          </span>
          <span class="armory-studio-chip-top" style="border-color:${vis.dominantRarity.hex}66;color:${vis.dominantRarity.text};">
            ✦ ${esc(vis.dominantRarity.label)}${vis.avgEnchant > 0 ? ` · Ø +${vis.avgEnchant}` : ''}${vis.exceedSum > 0 ? ` · ♦${vis.exceedSum}` : ''}
          </span>
        </div>

        <!-- Flanking Paperdoll Columns + Proportional 3D Portrait Centerpiece -->
        <div class="armory-studio-center ${state.viewMode === 'clean' ? 'is-clean-portrait' : ''}" data-studio-grid>
          <div class="armory-paperdoll-col is-left" aria-label="${esc(t('Rüstung', 'Armor'))}">
            ${paperdoll.leftSlots.map(renderPaperdollSlotHtml).join('')}
          </div>

          <div class="armory-studio-showcase">
            <div class="armory-studio-card-3d" data-studio-card>
              <div class="armory-studio-halo" style="background:radial-gradient(circle at 50% 42%, ${vis.dominantRarity.hex}66, ${resolvedClassColor}33 55%, transparent 75%);"></div>
              <div class="armory-studio-portrait-frame" data-studio-frame style="background:${presetObj().cardBg};border-color:${vis.dominantRarity.hex}55;">
                <div class="armory-studio-portrait-media">
                  ${portraitUrl
                    ? `<img class="armory-studio-portrait-img" src="${esc(portraitUrl)}" alt="${esc(character.name)}" referrerpolicy="no-referrer"
                        onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='flex';" />
                       <div class="armory-studio-portrait-fallback" style="display:none;background:radial-gradient(ellipse at 50% 35%, ${resolvedClassColor}26, #0a0d16 78%);">
                         <div style="width:64px;height:64px;border-radius:16px;display:grid;place-items:center;background:${resolvedClassColor}22;border:1.5px solid ${resolvedClassColor}88;box-shadow:0 0 20px ${resolvedClassColor}44;">
                           ${renderClassIcon(vis.classKey, 40)}
                         </div>
                         <div style="font-size:0.86rem;font-weight:800;color:#f8fafc;">${esc(character.name)}</div>
                         <div style="font-size:0.68rem;color:#94a3b8;">${esc(character.className || vis.classKey)} · ${esc(vis.factionLabel)}</div>
                       </div>`
                    : `<div class="armory-studio-portrait-fallback" style="background:radial-gradient(ellipse at 50% 35%, ${resolvedClassColor}26, #0a0d16 78%);">
                         <div style="width:64px;height:64px;border-radius:16px;display:grid;place-items:center;background:${resolvedClassColor}22;border:1.5px solid ${resolvedClassColor}88;box-shadow:0 0 20px ${resolvedClassColor}44;">
                           ${renderClassIcon(vis.classKey, 40)}
                         </div>
                         <div style="font-size:0.86rem;font-weight:800;color:#f8fafc;">${esc(character.name)}</div>
                         <div style="font-size:0.68rem;color:#94a3b8;">${esc(character.className || vis.classKey)} · ${esc(vis.factionLabel)}</div>
                       </div>`}
                  <div class="armory-studio-vignette"></div>
                </div>
                <div class="armory-studio-portrait-nameplate" style="border-top-color:${vis.dominantRarity.hex}38;">
                  <div class="armory-studio-portrait-nameplate-icon" style="border-color:${resolvedClassColor}66;background:${resolvedClassColor}1a;">
                    ${renderClassIcon(vis.classKey, 20)}
                  </div>
                  <div class="armory-studio-portrait-nameplate-meta">
                    <div class="armory-studio-portrait-name">${esc(character.name)}</div>
                    <div class="armory-studio-portrait-sub">
                      <span style="color:${resolvedClassColor};font-weight:700;">${esc(character.className || vis.classKey)}</span>
                      <span> · Lv.${Number(character.level || 45)}</span>
                    </div>
                  </div>
                </div>
                <div class="armory-studio-sheen" data-studio-sheen></div>
              </div>
            </div>
            <div class="armory-studio-floor-shadow" data-studio-shadow
              style="background:radial-gradient(ellipse at 50% 50%, ${vis.dominantRarity.hex}55, rgba(0,0,0,0.85) 68%, transparent 100%);"></div>
          </div>

          <div class="armory-paperdoll-col is-right" aria-label="${esc(t('Waffen, Flügel & Schmuck', 'Weapons, Wings & Accessories'))}">
            ${paperdoll.rightSlots.map(renderPaperdollSlotHtml).join('')}
          </div>
        </div>

        <div class="armory-studio-hint">
          ${esc(t('Ziehen: 3D-Tilt · Mausrad: Zoom · Slot klicken: Gear hervorheben', 'Drag: 3D-Tilt · Wheel: Zoom · Click slot: Highlight Gear'))}
        </div>
      </div>

      <!-- Bottom Studio Pedestal Info Bar -->
      <div class="armory-studio-pedestal">
        <div class="armory-studio-ped-row">
          <div style="min-width:0;flex:1;">
            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
              <strong style="font-size:0.9rem;color:var(--text-primary,#f8fafc);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(character.name)}</strong>
              <span class="badge ${vis.isElyos ? 'badge-elyos' : 'badge-asmodian'}" style="font-size:0.6rem;padding:1px 6px;">${esc(vis.factionLabel)}</span>
            </div>
            <div style="display:flex;align-items:center;gap:5px;font-size:0.71rem;color:var(--text-secondary,#cbd5e1);margin-top:2px;">
              ${renderClassIcon(vis.classKey, 14)}
              <span style="color:${resolvedClassColor};font-weight:700;">${esc(character.className || vis.classKey)}</span>
              <span>· Lv.${Number(character.level || 45)}</span>
            </div>
          </div>
          <div style="text-align:right;flex-shrink:0;">
            <div class="mono" style="font-size:0.86rem;font-weight:800;color:${resolvedClassColor};line-height:1.15;">
              ${fmtNum(character.combatPower)} <span style="font-size:0.62rem;color:var(--text-muted,#94a3b8);font-weight:600;">CP</span>
            </div>
            <div class="mono" style="font-size:0.74rem;font-weight:700;color:#fbbf24;line-height:1.2;">
              ${vis.ilvl > 0 ? fmtNum(vis.ilvl) : '—'} <span style="font-size:0.62rem;color:var(--text-muted,#94a3b8);font-weight:600;">iLvl</span>
            </div>
          </div>
        </div>

        <div class="armory-studio-ped-row" style="gap:6px;flex-wrap:wrap;">
          <div class="armory-studio-chips" style="flex:1;min-width:0;">
            ${mainWeapon ? `
              <button type="button" class="armory-studio-chip" data-studio-weapon-chip="${mainWeaponEntry.idx}"
                title="${esc(mainWeapon.itemName)}"
                style="border-color:${mainWeaponRarity.border};color:${mainWeaponRarity.text};">
                ${mainWeapon.iconUrl
                  ? `<img src="${esc(mainWeapon.iconUrl)}" alt="" referrerpolicy="no-referrer" onerror="this.style.display='none';" />`
                  : '<span>⚔</span>'}
                <span class="armory-studio-chip-label">${mainWeapon.enchantLevel > 0 ? `+${mainWeapon.enchantLevel} ` : ''}${esc(mainWeapon.itemName)}</span>
              </button>` : ''}
            <button type="button" class="armory-studio-chip" data-studio-wing-chip
              title="${esc(wingLabel)}"
              style="border-color:${wingRarity.border};color:${wingRarity.text};">
              ${wingIconUrl
                ? `<img src="${esc(wingIconUrl)}" alt="" referrerpolicy="no-referrer" onerror="this.style.display='none';" />`
                : '<span>🪽</span>'}
              <span class="armory-studio-chip-label">${esc(wingLabel)}</span>
            </button>
          </div>

          <div class="armory-studio-mode-toggle" role="group" aria-label="${esc(t('Studio-Ansicht', 'Studio View'))}">
            <button type="button" class="armory-studio-mode-btn ${state.viewMode === 'paperdoll' ? 'active' : ''}" data-studio-mode="paperdoll">
              ${esc(t('Studio + Paperdoll', 'Studio + Paperdoll'))}
            </button>
            <button type="button" class="armory-studio-mode-btn ${state.viewMode === 'clean' ? 'active' : ''}" data-studio-mode="clean">
              ${esc(t('Clean Portrait', 'Clean Portrait'))}
            </button>
          </div>
        </div>
      </div>
    </div>
  `;

  const stageEl = hostEl.querySelector('[data-studio-stage]');
  const viewportEl = hostEl.querySelector('[data-studio-viewport]');
  const canvas = hostEl.querySelector('[data-studio-canvas]');
  const ctx2d = canvas?.getContext('2d');
  const cardEl = hostEl.querySelector('[data-studio-card]');
  const frameEl = hostEl.querySelector('[data-studio-frame]');
  const sheenEl = hostEl.querySelector('[data-studio-sheen]');
  const shadowEl = hostEl.querySelector('[data-studio-shadow]');
  const gridEl = hostEl.querySelector('[data-studio-grid]');

  if (!viewportEl || !canvas || !ctx2d || !cardEl) return null;

  // Floating In-Game Item Tooltip (attached to body so never clipped by stage overflow)
  const tooltipEl = document.createElement('div');
  tooltipEl.className = 'armory-studio-tooltip';
  tooltipEl.setAttribute('role', 'tooltip');
  document.body.appendChild(tooltipEl);

  let destroyed = false;
  let rafId = 0;
  let lastTs = performance.now();
  let animTime = 0;
  let viewW = 360;
  let viewH = 380;

  let dragging = false;
  let pointerStartX = 0;
  let pointerStartY = 0;
  let dragStartRotY = 0;
  let dragStartRotX = 0;
  let hoverRotY = 0;
  let hoverRotX = 0;
  let isHoveringStage = false;
  let highlightTimer = 0;
  let selectedSlotTimer = 0;

  const resizeCanvas = () => {
    if (!canvas.isConnected) return;
    const rect = viewportEl.getBoundingClientRect();
    const w = Math.max(240, Math.round(rect.width || hostEl.clientWidth || 360));
    const h = Math.max(320, Math.round(rect.height || 380));
    const dpr = Math.min(2, window.devicePixelRatio || 1);
    viewW = w;
    viewH = h;
    if (canvas.width !== Math.round(w * dpr) || canvas.height !== Math.round(h * dpr)) {
      canvas.width = Math.round(w * dpr);
      canvas.height = Math.round(h * dpr);
      ctx2d.setTransform(dpr, 0, 0, dpr, 0, 0);
    }
  };

  let resizeObs = null;
  if (typeof ResizeObserver !== 'undefined') {
    resizeObs = new ResizeObserver(() => resizeCanvas());
    resizeObs.observe(viewportEl);
  }
  resizeCanvas();

  // Smart viewport-clamped floating tooltip positioning
  const showSlotTooltip = (slotEl, slotData) => {
    if (destroyed || !slotData) return;
    const html = renderSlotTooltipHtml(slotData, vis, t);
    if (!html) return;
    tooltipEl.innerHTML = html;
    tooltipEl.classList.add('is-visible');

    const rect = slotEl.getBoundingClientRect();
    const ttW = tooltipEl.offsetWidth || 274;
    const ttH = tooltipEl.offsetHeight || 180;
    const margin = 10;

    let left = rect.right + margin;
    if (left + ttW > window.innerWidth - 12) {
      left = rect.left - ttW - margin;
    }
    left = clamp(left, 10, Math.max(10, window.innerWidth - ttW - 10));

    let top = rect.top + rect.height * 0.5 - ttH * 0.35;
    top = clamp(top, 10, Math.max(10, window.innerHeight - ttH - 10));

    tooltipEl.style.left = `${Math.round(left)}px`;
    tooltipEl.style.top = `${Math.round(top)}px`;
  };

  const hideSlotTooltip = () => {
    tooltipEl.classList.remove('is-visible');
  };

  // Smooth scroll & highlight target item in right-side Equipment list
  const highlightEquipmentItem = (gearIdx, slotBtn = null) => {
    const scope = hostEl.closest('.armory-equip-3d-layout') || document;
    const target = scope.querySelector(`[data-open-gear-idx="${gearIdx}"]`);
    if (target) {
      scope.querySelectorAll('.armory-studio-gear-highlight').forEach((el) => {
        el.classList.remove('armory-studio-gear-highlight');
      });
      target.scrollIntoView({ behavior: 'smooth', block: 'center', inline: 'nearest' });
      void target.offsetWidth;
      target.classList.add('armory-studio-gear-highlight');
      clearTimeout(highlightTimer);
      highlightTimer = setTimeout(() => {
        target.classList.remove('armory-studio-gear-highlight');
      }, 2400);
    }
    if (slotBtn) {
      hostEl.querySelectorAll('.armory-paperdoll-slot.is-selected').forEach((b) => b.classList.remove('is-selected'));
      slotBtn.classList.add('is-selected');
      clearTimeout(selectedSlotTimer);
      selectedSlotTimer = setTimeout(() => {
        slotBtn.classList.remove('is-selected');
      }, 1800);
    }
  };

  const scrollToWingsPetSection = () => {
    const bottomGrid = hostEl.closest('.card, section, main, #view-root, body')?.querySelector('.armory-overview-bottom-grid')
      || document.querySelector('.armory-overview-bottom-grid');
    if (bottomGrid) {
      bottomGrid.scrollIntoView({ behavior: 'smooth', block: 'center', inline: 'nearest' });
    }
  };

  // Bind Paperdoll slot hover & click interactions
  hostEl.querySelectorAll('.armory-paperdoll-slot').forEach((btn) => {
    const key = btn.getAttribute('data-slot-key');
    const slotData = allSlotsByKey.get(key);
    if (!slotData || btn.classList.contains('is-empty')) return;

    btn.addEventListener('mouseenter', () => showSlotTooltip(btn, slotData));
    btn.addEventListener('focus', () => showSlotTooltip(btn, slotData));
    btn.addEventListener('mouseleave', hideSlotTooltip);
    btn.addEventListener('blur', hideSlotTooltip);
    btn.addEventListener('pointerdown', (e) => e.stopPropagation());
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      hideSlotTooltip();
      if (slotData.kind === 'wing' || slotData.kind === 'pet') {
        scrollToWingsPetSection();
        return;
      }
      const gearIdx = Number(btn.getAttribute('data-slot-gear-idx'));
      if (!Number.isFinite(gearIdx) || gearIdx < 0) return;
      if (e.shiftKey && onOpenWeaponTooltip) {
        onOpenWeaponTooltip(gearIdx);
      } else {
        highlightEquipmentItem(gearIdx, btn);
      }
    });
  });

  // Interactive 3D studio tilt via pointer drag + subtle hover parallax + scroll zoom
  const onPointerDown = (e) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;
    if (e.target.closest('.armory-paperdoll-slot, button')) return;
    dragging = true;
    pointerStartX = e.clientX;
    pointerStartY = e.clientY;
    dragStartRotY = state.targetRotY;
    dragStartRotX = state.targetRotX;
    viewportEl.classList.add('is-dragging');
    try { viewportEl.setPointerCapture(e.pointerId); } catch {}
  };

  const onPointerMove = (e) => {
    if (dragging) {
      const dx = e.clientX - pointerStartX;
      const dy = e.clientY - pointerStartY;
      state.targetRotY = clamp(dragStartRotY + dx * 0.14, -20, 20);
      state.targetRotX = clamp(dragStartRotX - dy * 0.1, -14, 14);
      return;
    }
    const rect = viewportEl.getBoundingClientRect();
    if (rect.width > 0 && rect.height > 0) {
      const nx = ((e.clientX - rect.left) / rect.width - 0.5) * 2;
      const ny = ((e.clientY - rect.top) / rect.height - 0.5) * 2;
      isHoveringStage = true;
      hoverRotY = clamp(nx * 6.5, -7, 7);
      hoverRotX = clamp(-ny * 4.5, -5, 5);
    }
  };

  const onPointerUp = (e) => {
    if (!dragging) return;
    dragging = false;
    viewportEl.classList.remove('is-dragging');
    try { viewportEl.releasePointerCapture(e.pointerId); } catch {}
  };

  const onPointerLeave = () => {
    isHoveringStage = false;
    hoverRotY = 0;
    hoverRotX = 0;
  };

  const onWheel = (e) => {
    e.preventDefault();
    const delta = e.deltaY < 0 ? 0.08 : -0.08;
    state.zoom = clamp(Math.round((state.zoom + delta) * 100) / 100, 0.8, 1.45);
  };

  viewportEl.addEventListener('pointerdown', onPointerDown);
  viewportEl.addEventListener('pointermove', onPointerMove);
  viewportEl.addEventListener('pointerup', onPointerUp);
  viewportEl.addEventListener('pointercancel', onPointerUp);
  viewportEl.addEventListener('pointerleave', onPointerLeave);
  viewportEl.addEventListener('wheel', onWheel, { passive: false });
  window.addEventListener('scroll', hideSlotTooltip, { passive: true, capture: true });

  // Toolbar controls: Lighting Presets, Zoom, 3D-Tilt / Auto, Reset
  const syncPresetButtons = () => {
    if (stageEl) stageEl.setAttribute('data-preset', state.preset);
    hostEl.querySelectorAll('[data-studio-preset]').forEach((b) => {
      b.classList.toggle('active', b.getAttribute('data-studio-preset') === state.preset);
    });
    if (frameEl) frameEl.style.background = presetObj().cardBg;
  };

  hostEl.querySelectorAll('[data-studio-preset]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const id = btn.getAttribute('data-studio-preset');
      if (id && PRESETS[id]) {
        state.preset = id;
        syncPresetButtons();
      }
    });
  });

  const autoBtn = hostEl.querySelector('[data-studio-autotilt]');
  const syncAutoBtn = () => {
    if (autoBtn) autoBtn.classList.toggle('active', state.autoTilt);
  };
  autoBtn?.addEventListener('click', () => {
    state.autoTilt = !state.autoTilt;
    syncAutoBtn();
  });

  hostEl.querySelectorAll('[data-studio-zoom]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const d = Number(btn.getAttribute('data-studio-zoom') || 0);
      state.zoom = clamp(Math.round((state.zoom + d) * 100) / 100, 0.8, 1.45);
    });
  });

  const resetView = () => {
    state.zoom = 1.0;
    state.targetRotY = 0;
    state.targetRotX = 0;
    hoverRotY = 0;
    hoverRotX = 0;
  };
  hostEl.querySelector('[data-studio-reset]')?.addEventListener('click', resetView);

  // Pedestal mode toggle: Studio + Paperdoll vs Clean Portrait
  const syncModeUI = () => {
    const isClean = state.viewMode === 'clean';
    gridEl?.classList.toggle('is-clean-portrait', isClean);
    hostEl.querySelectorAll('[data-studio-mode]').forEach((b) => {
      b.classList.toggle('active', b.getAttribute('data-studio-mode') === state.viewMode);
    });
    hideSlotTooltip();
  };

  hostEl.querySelectorAll('[data-studio-mode]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const mode = btn.getAttribute('data-studio-mode');
      if (mode === 'paperdoll' || mode === 'clean') {
        state.viewMode = mode;
        syncModeUI();
      }
    });
  });

  // Pedestal quick chips
  hostEl.querySelector('[data-studio-weapon-chip]')?.addEventListener('click', (e) => {
    const idx = Number(e.currentTarget.getAttribute('data-studio-weapon-chip'));
    if (Number.isFinite(idx) && idx >= 0) {
      if (onOpenWeaponTooltip) {
        onOpenWeaponTooltip(idx);
      } else {
        highlightEquipmentItem(idx);
      }
    }
  });
  hostEl.querySelector('[data-studio-wing-chip]')?.addEventListener('click', scrollToWingsPetSection);

  // Main 60fps studio lighting & smooth 3D parallax animation loop
  const tick = (now) => {
    if (destroyed || !canvas.isConnected) {
      controller.destroy();
      return;
    }
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTs) / 1000));
    lastTs = now;
    animTime += dt;

    let goalY = state.targetRotY;
    let goalX = state.targetRotX;
    if (!dragging) {
      if (isHoveringStage) {
        goalY = clamp(state.targetRotY + hoverRotY, -20, 20);
        goalX = clamp(state.targetRotX + hoverRotX, -14, 14);
      } else if (state.autoTilt) {
        goalY = clamp(state.targetRotY + Math.sin(animTime * 0.82) * 5.8, -20, 20);
        goalX = clamp(state.targetRotX + Math.cos(animTime * 0.61) * 2.2, -14, 14);
      }
    }

    const smooth = 1 - Math.exp(-dt * 9.5);
    state.rotY += (goalY - state.rotY) * smooth;
    state.rotX += (goalX - state.rotX) * smooth;

    const floatY = state.autoTilt && !dragging ? Math.sin(animTime * 1.45) * 2.2 : 0;
    cardEl.style.transform =
      `translate3d(0, ${floatY.toFixed(2)}px, 0) rotateX(${state.rotX.toFixed(2)}deg) rotateY(${state.rotY.toFixed(2)}deg) scale(${state.zoom.toFixed(3)})`;

    if (sheenEl) {
      const sx = clamp(50 - state.rotY * 2.1, 10, 90);
      const sy = clamp(24 + state.rotX * 2.2, 6, 85);
      sheenEl.style.background =
        `radial-gradient(circle 150px at ${sx.toFixed(1)}% ${sy.toFixed(1)}%, rgba(255,255,255,0.22), rgba(255,255,255,0.05) 45%, transparent 74%)`;
    }
    if (shadowEl) {
      const shShift = (-state.rotY * 0.45).toFixed(1);
      const shScale = clamp(state.zoom * 0.96, 0.82, 1.24).toFixed(3);
      shadowEl.style.transform = `translateX(${shShift}px) scale(${shScale})`;
    }

    renderStudioBackdrop(ctx2d, viewW, viewH, presetObj(), vis, state.rotY, state.rotX, motes, animTime);
    rafId = requestAnimationFrame(tick);
  };

  const controller = {
    hostEl,
    destroy() {
      if (destroyed) return;
      destroyed = true;
      if (rafId) cancelAnimationFrame(rafId);
      clearTimeout(highlightTimer);
      clearTimeout(selectedSlotTimer);
      if (resizeObs) {
        try { resizeObs.disconnect(); } catch {}
      }
      viewportEl.removeEventListener('pointerdown', onPointerDown);
      viewportEl.removeEventListener('pointermove', onPointerMove);
      viewportEl.removeEventListener('pointerup', onPointerUp);
      viewportEl.removeEventListener('pointercancel', onPointerUp);
      viewportEl.removeEventListener('pointerleave', onPointerLeave);
      viewportEl.removeEventListener('wheel', onWheel);
      window.removeEventListener('scroll', hideSlotTooltip, { capture: true });
      if (tooltipEl.parentNode) tooltipEl.parentNode.removeChild(tooltipEl);
      ACTIVE_CONTROLLERS.delete(controller);
    },
    resetCamera() {
      resetView();
    },
    setAutoRotate(on) {
      state.autoTilt = Boolean(on);
      syncAutoBtn();
    },
    setPreset(presetId) {
      if (PRESETS[presetId]) {
        state.preset = presetId;
        syncPresetButtons();
      }
    },
    setViewMode(mode) {
      if (mode === 'paperdoll' || mode === 'clean') {
        state.viewMode = mode;
        syncModeUI();
      }
    }
  };

  ACTIVE_CONTROLLERS.add(controller);
  rafId = requestAnimationFrame(tick);
  return controller;
}
