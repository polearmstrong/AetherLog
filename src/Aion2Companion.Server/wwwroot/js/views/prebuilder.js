// AetherLog — Soul Binding Rate & Character Pre-Builder
// Official In-Game Square Rune-Stone Daevanion Board (Real PlayNC Rune Sprites, Optional Labels, Dual-Layer Cyan/Indigo Roads, Live vs Pre-Build diff),
// Skill Points Budget, Exact In-Game 6-Slot Arcana Deck Planner (Per-Card Skill Pools, No Stigmas, Slot Empyrean Lords, Rarity Roll Caps),
// kisk.app Class Meta & Observed Skill Specialties Benchmark Bar, Aion 2 Rarity Tiers & 100% EN/DE Localization

import {
  rarityInfo,
  soulBindingTierInfo,
  renderClassIcon,
  getPlayNcLang
} from '../state.js';

function ensurePreBuilderDaevStyles() {
  if (typeof document === 'undefined') return;
  for (const legacyId of ['aetherlog-daev-ingame-v713', 'aetherlog-daev-rune-styles', 'aetherlog-daev-rune-styles-v715']) {
    const legacy = document.getElementById(legacyId);
    if (legacy) legacy.remove();
  }
  if (!document.getElementById('aetherlog-daev-rune-styles-v717')) {
    const shared = document.createElement('style');
    shared.id = 'aetherlog-daev-rune-styles-v717';
    shared.textContent = `
      /* AetherLog v7.17 — High-Legibility Square Beveled Rune-Stone Daevanion Tiles + Real Skill Icon Backdrops */
      .daev-board-canvas .daev-rune-tile {
        position: absolute;
        transform: translate(-50%, -50%);
        width: 72px;
        height: 72px;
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
      .daev-board-canvas .daev-rune-tile.daev-rune-start { width: 78px; height: 78px; }
      .daev-board-canvas .daev-rune-tile.daev-rune-keystone { width: 76px; height: 76px; }
      .daev-board-canvas .daev-rune-tile:hover { transform: translate(-50%, -50%) scale(1.1) !important; z-index: 28 !important; }
      .daev-board-canvas .daev-rune-tile.is-selected { z-index: 26 !important; }
      .daev-board-canvas .daev-rune-tile.is-selected .daev-rune-stone {
        box-shadow: 0 0 0 2px #ffffff, 0 0 18px rgba(56, 189, 248, 0.88), inset 0 1px 0 rgba(255, 255, 255, 0.35) !important;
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
        background: linear-gradient(160deg, rgba(22, 30, 46, 0.97) 0%, rgba(9, 13, 23, 0.99) 100%);
        border: 1.6px solid var(--tile-border, rgba(148, 163, 184, 0.38));
        box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.14), inset 0 -2px 4px rgba(0, 0, 0, 0.72), 0 4px 10px rgba(0, 0, 0, 0.66);
        transition: border-color 0.14s ease, box-shadow 0.14s ease, filter 0.14s ease, opacity 0.14s ease;
        overflow: hidden;
      }
      .daev-rune-start .daev-rune-stone { border-radius: 12px; border-width: 2px; }
      .daev-rune-keystone .daev-rune-stone { border-radius: 11px; border-width: 2px; }
      .daev-rune-skill-bg {
        position: absolute;
        inset: 1px;
        width: calc(100% - 2px);
        height: calc(100% - 2px);
        object-fit: cover;
        border-radius: 8px;
        z-index: 1;
        pointer-events: none;
        opacity: 0.9;
        transition: opacity 0.16s ease, filter 0.16s ease;
      }
      .daev-rune-tile.is-locked .daev-rune-skill-bg { opacity: 0.5; filter: grayscale(0.55) brightness(0.68); }
      .daev-rune-tile.is-locked:hover .daev-rune-skill-bg { opacity: 0.84; filter: grayscale(0.15) brightness(0.92); }
      .daev-rune-skill-scrim {
        position: absolute;
        inset: 0;
        z-index: 2;
        pointer-events: none;
        background: linear-gradient(180deg, rgba(6, 10, 20, 0.16) 0%, rgba(6, 10, 20, 0.58) 54%, rgba(5, 8, 16, 0.92) 100%);
      }
      .daev-board-canvas:not(.show-rune-labels) .daev-rune-skill-scrim {
        background: linear-gradient(180deg, rgba(6, 10, 20, 0.04) 0%, rgba(6, 10, 20, 0.22) 100%);
      }
      .daev-rune-watermark {
        position: absolute; inset: 0; display: grid; place-items: center; pointer-events: none; z-index: 1; opacity: 0.2;
        transition: opacity 0.16s ease, filter 0.16s ease;
      }
      .daev-rune-watermark svg { width: 78%; height: 78%; display: block; }
      .daev-rune-tile.is-active .daev-rune-watermark { opacity: 0.22; filter: drop-shadow(0 0 5px var(--tile-glow, rgba(56, 189, 248, 0.45))); }
      .daev-rune-tile.is-locked .daev-rune-watermark { opacity: 0.14; filter: grayscale(0.72) brightness(0.62); }
      .daev-board-canvas:not(.show-rune-labels) .daev-rune-in-body { display: none !important; }
      .daev-board-canvas:not(.show-rune-labels) .daev-rune-tile.is-active .daev-rune-watermark { opacity: 0.94; }
      .daev-board-canvas:not(.show-rune-labels) .daev-rune-tile.is-locked .daev-rune-watermark { opacity: 0.48; }
      .daev-rune-in-body {
        position: relative; z-index: 3; width: 100%; max-width: 100%; display: flex; flex-direction: column;
        align-items: center; justify-content: center; gap: 2px; text-align: center; pointer-events: none; padding: 0 2px; box-sizing: border-box;
      }
      .daev-rune-stone.has-skill-icon .daev-rune-in-body { height: 100%; justify-content: flex-end; padding-bottom: 2px; }
      .daev-rune-in-val {
        font-family: var(--font-mono); font-variant-numeric: tabular-nums; font-size: 13.5px; font-weight: 900; line-height: 1.05;
        letter-spacing: -0.02em; color: var(--tile-val-color, #ffffff); text-shadow: 0 1px 2px rgba(0,0,0,1), 0 0 7px rgba(0,0,0,0.92);
        max-width: 100%; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
      }
      .daev-rune-in-stat {
        font-size: 9.5px; font-weight: 800; line-height: 1.08; letter-spacing: 0.015em; text-transform: uppercase;
        color: var(--tile-stat-color, #e2e8f0); text-shadow: 0 1px 3px rgba(0,0,0,1); max-width: 100%; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
      }
      .daev-rune-in-skill {
        font-size: 9.8px; font-weight: 900; line-height: 1.08; letter-spacing: -0.01em; color: #ffffff;
        text-shadow: -1px -1px 0 rgba(0,0,0,0.95), 1px -1px 0 rgba(0,0,0,0.95), -1px 1px 0 rgba(0,0,0,0.95), 1px 1px 0 rgba(0,0,0,0.95), 0 2px 4px rgba(0,0,0,0.98);
        display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; word-break: break-word; max-width: 100%;
      }
      .daev-rune-in-pill {
        display: inline-flex; align-items: center; justify-content: center; padding: 1px 6px; min-height: 15px; border-radius: 999px;
        font-family: var(--font-mono); font-size: 9.5px; font-weight: 900; line-height: 1.1; color: #ecfeff;
        background: var(--tile-pill-bg, rgba(8, 51, 68, 0.9)); border: 1px solid var(--tile-border, rgba(56, 189, 248, 0.85));
        text-shadow: 0 1px 2px rgba(0,0,0,0.95); box-shadow: 0 1px 5px rgba(0,0,0,0.72);
      }
      .daev-rune-in-star { font-size: 14px; line-height: 1; color: #fde047; text-shadow: 0 0 8px rgba(250, 204, 21, 0.85), 0 1px 2px rgba(0,0,0,0.95); }
      .daev-rune-in-board { font-size: 9.5px; font-weight: 900; line-height: 1.08; letter-spacing: 0.02em; text-transform: uppercase; color: #fef08a; text-shadow: 0 1px 3px rgba(0,0,0,0.98); max-width: 100%; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
      .daev-rune-in-start-tag { font-family: var(--font-mono); font-size: 7.5px; font-weight: 900; letter-spacing: 0.1em; color: #fde68a; padding: 0 4px; border-radius: 3px; background: rgba(250,204,21,0.22); border: 1px solid rgba(250,204,21,0.58); line-height: 1.3; }
      .daev-rune-tile.is-active .daev-rune-stone {
        background: var(--tile-bg, linear-gradient(160deg, rgba(22, 44, 74, 0.96) 0%, rgba(9, 14, 26, 0.98) 100%));
        border-color: var(--tile-border, rgba(56, 189, 248, 0.88));
        box-shadow: 0 0 15px var(--tile-glow, rgba(56, 189, 248, 0.58)), inset 0 1px 0 rgba(255,255,255,0.26), inset 0 -2px 4px rgba(0,0,0,0.55), 0 4px 12px rgba(0,0,0,0.68);
      }
      .daev-rune-tile.is-locked .daev-rune-stone {
        background: linear-gradient(160deg, rgba(16, 22, 35, 0.96) 0%, rgba(7, 10, 18, 0.99) 100%);
        border-color: rgba(100, 116, 139, 0.4);
        box-shadow: inset 0 1px 0 rgba(255,255,255,0.06), inset 0 -2px 5px rgba(0,0,0,0.8), 0 3px 8px rgba(0,0,0,0.6);
      }
      .daev-rune-tile.is-locked .daev-rune-in-val, .daev-rune-tile.is-locked .daev-rune-in-skill { color: #e2e8f0; opacity: 0.88; }
      .daev-rune-tile.is-locked .daev-rune-in-stat { color: #cbd5e1; opacity: 0.82; }
      .daev-rune-tile.is-locked .daev-rune-in-pill { background: rgba(30, 41, 59, 0.85); border-color: rgba(148, 163, 184, 0.52); color: #e2e8f0; }
      .daev-rune-tile.is-locked:hover .daev-rune-stone { border-color: rgba(148, 163, 184, 0.78); }
      .daev-rune-tile.is-locked:hover .daev-rune-in-val, .daev-rune-tile.is-locked:hover .daev-rune-in-skill, .daev-rune-tile.is-locked:hover .daev-rune-in-stat { opacity: 1; color: #ffffff; }
      .daev-rune-tile.is-added .daev-rune-stone { border-color: #4ade80 !important; box-shadow: 0 0 16px rgba(74, 222, 128, 0.74), inset 0 1px 0 rgba(187, 247, 208, 0.34), 0 4px 12px rgba(0, 0, 0, 0.7) !important; }
      .daev-rune-tile.is-removed .daev-rune-stone { border-color: #f87171 !important; border-style: dashed !important; box-shadow: 0 0 12px rgba(248, 113, 113, 0.48) !important; }
      .daev-rune-diff-badge { position: absolute; top: -5px; right: -5px; width: 16px; height: 16px; border-radius: 50%; display: grid; place-items: center; font-size: 10px; font-weight: 900; line-height: 1; z-index: 6; pointer-events: none; box-shadow: 0 2px 5px rgba(0, 0, 0, 0.78); }
      .daev-rune-diff-badge.is-add { background: #16a34a; color: #f0fdf4; border: 1px solid #86efac; }
      .daev-rune-diff-badge.is-rem { background: #b91c1c; color: #fef2f2; border: 1px solid #fca5a5; }

      .daev-all-boards-totals {
        margin-top: 12px; padding: 14px 16px; border-radius: 12px;
        background: linear-gradient(160deg, rgba(13, 19, 32, 0.96) 0%, rgba(8, 12, 22, 0.98) 100%);
        border: 1px solid rgba(56, 189, 248, 0.24);
        box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.05), 0 8px 24px rgba(0, 0, 0, 0.34);
      }
      .daev-totals-stats-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(175px, 1fr)); gap: 6px; }
      .daev-totals-stat-pill {
        display: flex; align-items: center; justify-content: space-between; gap: 8px; padding: 6px 10px; border-radius: 8px;
        background: rgba(15, 23, 42, 0.76); border: 1px solid rgba(148, 163, 184, 0.16); font-size: 0.76rem; min-width: 0;
      }
      .daev-totals-skills-grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; }
      .daev-totals-skill-item {
        display: flex; align-items: center; gap: 8px; padding: 6px 9px; border-radius: 9px;
        background: rgba(15, 23, 42, 0.82); border: 1px solid rgba(56, 189, 248, 0.28); min-width: 0;
      }
      @media (max-width: 1120px) { .daev-totals-skills-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
      @media (max-width: 640px) { .daev-totals-skills-grid { grid-template-columns: 1fr; } }

      .a2-arcana-tarot-grid { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px; align-items: stretch; }
      @media (max-width: 1340px) { .a2-arcana-tarot-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); } }
      @media (max-width: 760px) { .a2-arcana-tarot-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
      @media (max-width: 500px) { .a2-arcana-tarot-grid { grid-template-columns: 1fr; } }
      .a2-arcana-tarot-card {
        position: relative; display: flex; flex-direction: column; border-radius: 13px;
        background: linear-gradient(180deg, rgba(20, 24, 38, 0.97) 0%, rgba(11, 14, 24, 0.99) 52%, rgba(9, 12, 20, 1) 100%);
        border: 1px solid var(--arc-border, rgba(212, 175, 95, 0.34));
        box-shadow: inset 0 1px 0 rgba(255, 235, 180, 0.12), 0 10px 26px rgba(0, 0, 0, 0.45);
        overflow: hidden; transition: transform 0.16s cubic-bezier(0.22, 1, 0.36, 1), border-color 0.16s ease, box-shadow 0.16s ease; min-width: 0;
      }
      .a2-arcana-tarot-card:hover {
        transform: translateY(-3px); border-color: var(--arc-hover-border, rgba(251, 191, 36, 0.72));
        box-shadow: inset 0 1px 0 rgba(255, 240, 200, 0.22), 0 14px 32px rgba(0, 0, 0, 0.56), 0 0 18px var(--arc-glow, rgba(245, 158, 11, 0.18));
      }
      .a2-arcana-tarot-card.is-selected { border-color: #38bdf8; box-shadow: 0 0 0 1.5px rgba(56, 189, 248, 0.78), 0 12px 28px rgba(0, 0, 0, 0.56); }
      .a2-arcana-tarot-art-wrap {
        position: relative; padding: 14px 12px 10px; display: flex; align-items: center; justify-content: center;
        background: radial-gradient(circle at 50% 42%, var(--arc-radial, rgba(245, 158, 11, 0.22)) 0%, rgba(10, 13, 22, 0.92) 74%);
        border-bottom: 1px solid rgba(251, 191, 36, 0.14); min-height: 124px;
      }
      .a2-arcana-tarot-frame {
        position: relative; width: 76px; height: 98px; border-radius: 8px; padding: 3px;
        background: linear-gradient(155deg, #f7dd94 0%, #b8842e 45%, #f2cf78 100%);
        box-shadow: 0 8px 20px rgba(0, 0, 0, 0.72), 0 0 14px var(--arc-glow, rgba(245, 158, 11, 0.24));
        transform: rotate(-3.2deg); transition: transform 0.22s cubic-bezier(0.22, 1, 0.36, 1);
      }
      .a2-arcana-tarot-card:hover .a2-arcana-tarot-frame { transform: rotate(0deg) scale(1.04); }
      .a2-arcana-tarot-frame-inner {
        position: relative; width: 100%; height: 100%; border-radius: 5px; overflow: hidden;
        background: radial-gradient(circle at 50% 35%, #272235 0%, #0d0f1a 100%); border: 1px solid rgba(255, 243, 199, 0.42);
        display: grid; place-items: center;
      }
      .a2-arcana-tarot-frame-inner img { width: 100%; height: 100%; object-fit: cover; display: block; }
      .a2-arcana-tarot-vignette { position: absolute; inset: 0; pointer-events: none; background: radial-gradient(circle at 50% 42%, transparent 48%, rgba(6, 8, 16, 0.62) 100%); }
      .a2-arcana-enchant-badge {
        position: absolute; top: 8px; right: 9px; padding: 1px 6px; border-radius: 6px; font-family: var(--font-mono); font-size: 0.71rem; font-weight: 900;
        color: #fef3c7; background: linear-gradient(135deg, rgba(180, 83, 9, 0.92), rgba(120, 53, 15, 0.96)); border: 1px solid rgba(253, 224, 71, 0.7);
        box-shadow: 0 2px 8px rgba(0, 0, 0, 0.62); z-index: 3;
      }
      .a2-arcana-slot-corner {
        position: absolute; top: 8px; left: 9px; font-size: 0.62rem; font-weight: 800; letter-spacing: 0.06em; text-transform: uppercase;
        color: #cbd5e1; background: rgba(9, 13, 24, 0.78); border: 1px solid rgba(148, 163, 184, 0.28); border-radius: 5px; padding: 1px 5px; z-index: 3;
      }
      .a2-arcana-tarot-body { padding: 9px 10px 8px; display: flex; flex-direction: column; gap: 6px; flex: 1; min-width: 0; }
      .a2-arcana-tarot-title {
        font-size: 0.72rem; font-weight: 900; letter-spacing: 0.055em; text-transform: uppercase; text-align: center; color: #f3d08a;
        line-height: 1.22; text-shadow: 0 1px 4px rgba(0, 0, 0, 0.85); min-height: 2.4em; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden;
      }
      .a2-arcana-tarot-chips { display: flex; align-items: center; justify-content: center; gap: 4px; flex-wrap: wrap; }
      .a2-arcana-tarot-chip {
        font-size: 0.62rem; padding: 1px 6px; border-radius: 999px; background: rgba(251, 191, 36, 0.1);
        border: 1px solid rgba(251, 191, 36, 0.28); color: #fde68a; max-width: 100%; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
      }
      .a2-arcana-diamond-meter {
        display: flex; align-items: center; justify-content: center; gap: 6px; padding: 4px 6px; border-radius: 7px;
        background: rgba(15, 23, 42, 0.72); border: 1px solid rgba(148, 163, 184, 0.14); font-size: 0.65rem; font-weight: 700; color: #cbd5e1;
      }
      .a2-arcana-diamonds { display: inline-flex; align-items: center; gap: 2px; font-size: 0.76rem; line-height: 1; }
      .a2-arcana-diamonds .is-lit { color: #fbbf24; text-shadow: 0 0 6px rgba(251, 191, 36, 0.65); }
      .a2-arcana-diamonds .is-dim { color: rgba(148, 163, 184, 0.28); }
      .a2-arcana-skill-list { display: flex; flex-direction: column; gap: 4px; margin-top: 2px; }
      .a2-arcana-skill-row {
        display: flex; align-items: center; justify-content: space-between; gap: 5px; padding: 4px 6px; border-radius: 7px;
        background: rgba(15, 23, 42, 0.74); border: 1px solid rgba(148, 163, 184, 0.16); min-width: 0;
        transition: opacity 0.14s ease, border-color 0.14s ease, background 0.14s ease;
      }
      .a2-arcana-skill-row.is-meta { background: linear-gradient(90deg, rgba(16, 185, 129, 0.16) 0%, rgba(14, 116, 144, 0.14) 100%); border-color: rgba(52, 211, 153, 0.44); }
      .a2-arcana-skill-row.is-offmeta { opacity: 0.56; }
      .a2-arcana-skill-row.is-empty { opacity: 0.34; border-style: dashed; }
      .a2-arcana-level-pips { display: inline-flex; align-items: center; gap: 2px; flex-shrink: 0; }
      .a2-arcana-level-pip { width: 8px; height: 4px; border-radius: 2px; background: rgba(148, 163, 184, 0.2); }
      .a2-arcana-level-pip.is-on { background: #38bdf8; box-shadow: 0 0 5px rgba(56, 189, 248, 0.7); }
      .a2-arcana-skill-row.is-meta .a2-arcana-level-pip.is-on { background: #34d399; box-shadow: 0 0 5px rgba(52, 211, 153, 0.7); }
      .a2-arcana-verdict {
        padding: 7px 10px; font-size: 0.71rem; font-weight: 800; letter-spacing: 0.02em; text-align: center;
        border-top: 1px solid rgba(148, 163, 184, 0.14); display: flex; align-items: center; justify-content: center; gap: 5px;
      }
      .a2-arcana-verdict--meta { background: linear-gradient(90deg, rgba(16, 185, 129, 0.2), rgba(5, 150, 105, 0.14)); color: #6ee7b7; border-top-color: rgba(52, 211, 153, 0.38); }
      .a2-arcana-verdict--keep { background: linear-gradient(90deg, rgba(71, 85, 105, 0.32), rgba(30, 41, 59, 0.34)); color: #cbd5e1; border-top-color: rgba(148, 163, 184, 0.26); }
      .a2-arcana-verdict--craft { background: linear-gradient(90deg, rgba(220, 38, 38, 0.24), rgba(153, 27, 27, 0.18)); color: #fca5a5; border-top-color: rgba(248, 113, 113, 0.42); }
    `;
    document.head.appendChild(shared);
  }
  for (const oldPbId of ['aetherlog-pb-styles-v717', 'aetherlog-pb-styles-v718']) {
    const oldPbStyle = document.getElementById(oldPbId);
    if (oldPbStyle) oldPbStyle.remove();
  }
  if (document.getElementById('aetherlog-pb-styles-v719')) return;
  const style = document.createElement('style');
  style.id = 'aetherlog-pb-styles-v719';
  style.textContent = `
    /* AetherLog v7.19 — Pre-Builder Sleek Top Progress Bar, Active-Skill Specialties & 1:1 Authentic In-Game Title Styles (ZERO Emojis) */
    .pb-sync-bar {
      position: relative;
      height: 3px;
      border-radius: 999px;
      background: rgba(56, 189, 248, 0.14);
      overflow: hidden;
      margin-bottom: 8px;
    }
    .pb-sync-bar-fill {
      position: absolute;
      inset: 0 auto 0 0;
      width: 38%;
      border-radius: 999px;
      background: linear-gradient(90deg, transparent, #38bdf8, #818cf8, transparent);
      animation: pbSyncSlide 1.15s ease-in-out infinite;
    }
    @keyframes pbSyncSlide {
      0% { transform: translateX(-110%); }
      100% { transform: translateX(310%); }
    }
    .pb-spec-row {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 6px;
      padding-top: 6px;
      margin-top: 6px;
      border-top: 1px solid rgba(148, 163, 184, 0.12);
    }
    .pb-spec-pips { display: flex; align-items: center; gap: 4px; flex-wrap: wrap; }
    .pb-spec-btn {
      display: inline-flex; align-items: center; justify-content: center; gap: 3px; min-width: 28px; height: 24px;
      padding: 0 6px; border-radius: 6px; border: 1px solid rgba(148, 163, 184, 0.28); background: rgba(15, 23, 42, 0.72);
      color: #cbd5e1; font-family: var(--font-mono, ui-monospace, monospace); font-size: 0.7rem; font-weight: 800; cursor: pointer;
      transition: transform 0.12s ease, border-color 0.14s ease, background 0.14s ease, color 0.14s ease, box-shadow 0.14s ease;
    }
    .pb-spec-btn.is-unlocked:hover { transform: translateY(-1px); border-color: rgba(56, 189, 248, 0.75); color: #e0f2fe; background: rgba(56, 189, 248, 0.18); }
    .pb-spec-btn.is-selected { border-color: rgba(251, 191, 36, 0.85); background: linear-gradient(135deg, rgba(245, 158, 11, 0.34), rgba(217, 119, 6, 0.22)); color: #fef08a; box-shadow: 0 0 10px rgba(245, 158, 11, 0.32); }
    .pb-spec-btn.is-selected:hover { border-color: #fde047; transform: translateY(-1px); }
    .pb-spec-btn.is-locked { opacity: 0.44; cursor: not-allowed; border-style: dashed; border-color: rgba(100, 116, 139, 0.35); color: #64748b; }
    .pb-spec-drawer { margin-top: 7px; padding: 7px 8px; border-radius: 7px; background: rgba(9, 14, 24, 0.78); border: 1px solid rgba(56, 189, 248, 0.22); display: flex; flex-direction: column; gap: 4px; }
    .pb-spec-drawer-item { display: flex; align-items: center; justify-content: space-between; gap: 7px; width: 100%; padding: 5px 7px; border-radius: 6px; border: 1px solid rgba(148, 163, 184, 0.18); background: rgba(15, 23, 42, 0.65); color: var(--text-primary); text-align: left; cursor: pointer; transition: border-color 0.12s ease, background 0.12s ease; }
    .pb-spec-drawer-item.is-selected { border-color: rgba(251, 191, 36, 0.68); background: rgba(245, 158, 11, 0.14); }
    .pb-spec-drawer-item.is-unlocked:hover { border-color: rgba(56, 189, 248, 0.55); background: rgba(56, 189, 248, 0.1); }
    .pb-spec-drawer-item.is-locked { opacity: 0.48; cursor: not-allowed; }
    /* Authentic Aion 2 1:1 In-Game Title Styles (v7.19): 3 Overlapping-Emblem Banners, 2 Notched Plaques & Frameless Text — ZERO Emojis */
    .a2-title-banner {
      position: relative; display: inline-flex; align-items: center; justify-content: center; gap: 6px;
      min-height: 28px; padding: 3px 15px 3px 13px; margin: 2px 11px;
      border-radius: 4px; vertical-align: middle; max-width: calc(100% - 22px); box-sizing: border-box;
      border: 1.5px solid var(--tb-border, #d4a24c);
      background: var(--tb-bg, linear-gradient(180deg, #422c14 0%, #26180b 48%, #150c05 100%));
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.2), inset 0 -1px 0 rgba(0, 0, 0, 0.72), 0 3px 12px rgba(0, 0, 0, 0.65), 0 0 15px var(--tb-glow, rgba(217, 148, 45, 0.3));
      overflow: visible !important; isolation: isolate;
    }
    .a2-title-banner::before {
      content: '' !important; position: absolute; inset: 2px; border-radius: 2.5px;
      border: 1px solid var(--tb-inner, rgba(253, 224, 130, 0.44)); pointer-events: none; z-index: 0;
    }
    .a2-title-banner::after {
      content: '' !important; position: absolute; inset: 1px; border-radius: 3px;
      background: var(--tb-sheen, linear-gradient(106deg, transparent 6%, rgba(245, 180, 60, 0.14) 20%, rgba(254, 240, 138, 0.24) 27%, transparent 40%, rgba(251, 191, 36, 0.12) 64%, transparent 84%));
      pointer-events: none; z-index: 0;
    }
    .a2-title-banner.is-size-compact { min-height: 24px; padding: 2px 12px 2px 11px; margin: 2px 10px; gap: 5px; max-width: calc(100% - 20px); }
    .a2-title-banner-icon {
      position: relative; z-index: 3; display: inline-flex; align-items: center; justify-content: center; flex-shrink: 0; line-height: 0; pointer-events: none;
      filter: drop-shadow(0 2px 5px rgba(0, 0, 0, 0.82)) drop-shadow(0 0 6px var(--tb-icon-glow, rgba(56, 189, 248, 0.44)));
    }
    .a2-title-banner-icon--left { margin-left: -18px; margin-top: -3px; margin-bottom: -3px; }
    .a2-title-banner-icon--right { margin-right: -20px; margin-top: -4px; margin-bottom: -4px; }
    .a2-title-banner-text {
      position: relative; z-index: 2;
      font-family: Georgia, 'Palatino Linotype', 'Book Antiqua', 'Times New Roman', serif;
      font-size: 0.82rem; font-weight: 800; letter-spacing: 0.02em; line-height: 1.18;
      color: var(--tb-text, #fb923c);
      text-shadow: -1px -1px 0 var(--tb-stroke, #170802), 1px -1px 0 var(--tb-stroke, #170802), -1px 1px 0 var(--tb-stroke, #170802), 1px 1px 0 var(--tb-stroke, #170802), 0 2px 5px rgba(0, 0, 0, 0.92), 0 0 9px var(--tb-text-glow, rgba(249, 115, 22, 0.34));
      white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
    }
    .a2-title-banner.is-size-compact .a2-title-banner-text { font-size: 0.77rem; }
    .a2-title-banner--transcendence {
      --tb-border: #d4a24c; --tb-inner: rgba(253, 224, 130, 0.45);
      --tb-bg: linear-gradient(180deg, #422c14 0%, #26180b 48%, #150c05 100%);
      --tb-sheen: linear-gradient(106deg, transparent 6%, rgba(245, 180, 60, 0.14) 20%, rgba(254, 240, 138, 0.26) 27%, transparent 40%, rgba(251, 191, 36, 0.12) 64%, transparent 84%);
      --tb-text: #fb923c; --tb-stroke: #170802; --tb-text-glow: rgba(249, 115, 22, 0.36); --tb-glow: rgba(217, 148, 45, 0.3); --tb-icon-glow: rgba(56, 189, 248, 0.48);
    }
    .a2-title-banner--abyss-marshal {
      --tb-border: #c4b5e8; --tb-inner: rgba(233, 213, 255, 0.42);
      --tb-bg: linear-gradient(180deg, #31234a 0%, #1d1430 50%, #100b1d 100%);
      --tb-sheen: linear-gradient(108deg, transparent 8%, rgba(216, 180, 254, 0.14) 24%, rgba(255, 255, 255, 0.22) 32%, transparent 46%, rgba(192, 132, 252, 0.16) 70%, transparent 88%);
      --tb-text: #f1f5ff; --tb-stroke: #120820; --tb-text-glow: rgba(216, 180, 254, 0.42); --tb-glow: rgba(168, 85, 247, 0.34); --tb-icon-glow: rgba(232, 121, 249, 0.52);
    }
    .a2-title-banner--winter-event {
      --tb-border: #d9b05b; --tb-inner: rgba(253, 230, 138, 0.38);
      --tb-bg: linear-gradient(92deg, #43121b 0%, #271a19 18%, #133226 50%, #271a19 82%, #43121b 100%);
      --tb-sheen: linear-gradient(108deg, transparent 10%, rgba(94, 234, 212, 0.12) 30%, rgba(254, 240, 138, 0.18) 44%, transparent 60%, rgba(248, 113, 113, 0.14) 80%, transparent 94%);
      --tb-text: #5eead4; --tb-stroke: #071c16; --tb-text-glow: rgba(94, 234, 212, 0.34); --tb-glow: rgba(217, 176, 91, 0.28); --tb-icon-glow: rgba(251, 191, 36, 0.46);
    }
    .a2-title-plaque {
      --plaque-bg: #3b2326; --plaque-bg-end: #241316; --plaque-border: #d88c8c; --plaque-inner-border: rgba(216, 140, 140, 0.64);
      --plaque-text: #22e5d3; --plaque-stroke: #07191c; --plaque-glow: rgba(216, 140, 140, 0.32);
      position: relative; display: inline-flex; align-items: center; padding: 2px !important; background: var(--plaque-border) !important;
      clip-path: polygon(7px 0, calc(100% - 7px) 0, 100% 7px, 100% calc(100% - 7px), calc(100% - 7px) 100%, 7px 100%, 0 calc(100% - 7px), 0 7px);
      filter: drop-shadow(0 2px 6px rgba(0, 0, 0, 0.6)) drop-shadow(0 0 8px var(--plaque-glow)); vertical-align: middle; max-width: 100%; box-sizing: border-box;
    }
    .a2-title-plaque::before, .a2-title-plaque::after { content: none !important; display: none !important; }
    .a2-title-plaque-inner {
      display: inline-flex; align-items: center; justify-content: center; gap: 5px; padding: 3px 12px;
      background: linear-gradient(180deg, var(--plaque-bg) 0%, var(--plaque-bg-end) 100%);
      box-shadow: inset 0 0 0 1px var(--plaque-inner-border), inset 0 1px 0 rgba(255, 255, 255, 0.12), inset 0 -1px 0 rgba(0, 0, 0, 0.5);
      clip-path: polygon(6px 0, calc(100% - 6px) 0, 100% 6px, 100% calc(100% - 6px), calc(100% - 6px) 100%, 6px 100%, 0 calc(100% - 6px), 0 6px);
    }
    .a2-title-plaque-text {
      font-family: Georgia, 'Palatino Linotype', 'Book Antiqua', 'Times New Roman', serif !important;
      font-size: 0.78rem; font-weight: 800; letter-spacing: 0.02em; line-height: 1.18; color: var(--plaque-text) !important;
      text-shadow: -1px -1px 0 var(--plaque-stroke, #07191c), 1px -1px 0 var(--plaque-stroke, #07191c), -1px 1px 0 var(--plaque-stroke, #07191c), 1px 1px 0 var(--plaque-stroke, #07191c), 0 2px 4px rgba(0,0,0,0.9) !important;
      white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
    }
    .a2-title-plaque--divine { --plaque-bg:#3b2326; --plaque-bg-end:#241316; --plaque-border:#d88c8c; --plaque-inner-border:rgba(216,140,140,0.64); --plaque-text:#22e5d3; --plaque-stroke:#07191c; --plaque-glow:rgba(216,140,140,0.32); }
    .a2-title-plaque--gold, .a2-title-plaque--unique, .a2-title-plaque--heroic { --plaque-bg:#24221a; --plaque-bg-end:#161510; --plaque-border:#c8a962; --plaque-inner-border:rgba(200,169,98,0.58); --plaque-text:#efe0b0; --plaque-stroke:#171307; --plaque-glow:rgba(200,169,98,0.28); }
    .a2-title-frameless {
      display: inline-flex; align-items: center; gap: 5px; padding: 2px 3px; background: transparent !important; border: none !important; box-shadow: none !important;
      font-family: Georgia, 'Palatino Linotype', 'Book Antiqua', 'Times New Roman', serif;
      font-size: 0.84rem; font-weight: 800; letter-spacing: 0.02em; line-height: 1.22;
      color: var(--tf-color, #5eead4) !important;
      text-shadow: -1px -1px 0 rgba(4,10,16,0.96), 1px -1px 0 rgba(4,10,16,0.96), -1px 1px 0 rgba(4,10,16,0.96), 1px 1px 0 rgba(4,10,16,0.96), 0 0 11px var(--tf-glow, rgba(45,212,191,0.48)) !important;
      vertical-align: middle; max-width: 100%;
    }
    .a2-title-frameless--rare { --tf-color: #6ee7b7; --tf-glow: rgba(52, 211, 153, 0.44); }
    .a2-title-frameless--special { --tf-color: #5eead4; --tf-glow: rgba(45, 212, 191, 0.5); }
    .a2-title-frameless--legend { --tf-color: #38bdf8; --tf-glow: rgba(56, 189, 248, 0.48); }
    .a2-title-frameless--common { --tf-color: #67e8f9; --tf-glow: rgba(56, 189, 248, 0.44); }
  `;
  document.head.appendChild(style);
}

function resolveEffectiveLang(ctx) {
  const fromCtx = ctx?.state?.settings?.language;
  const fromWin = typeof window !== 'undefined' ? window.__aetherLang : '';
  let fromLs = '';
  try {
    if (typeof localStorage !== 'undefined') fromLs = localStorage.getItem('aetherlog.lang') || '';
  } catch {}
  const fromState = getPlayNcLang();
  const raw = String(fromCtx || fromWin || fromLs || fromState || 'de').trim().toLowerCase();
  return raw.startsWith('en') ? 'en' : 'de';
}

function resolvePlayNcLang(ctx) {
  return resolveEffectiveLang(ctx) === 'en' ? 'en-US' : 'de-DE';
}

const PB_TITLE_RX_WINTER = /winter|holiday|christmas|solorius|festival|festtag|weihnacht|snowfall|schnee|neujahr|new\s*year|feiertag|202\d\s+winter|frost|yule/i;
const PB_TITLE_RX_ABYSS_MARSHAL = /abyss\s*\[?season|marshal|marschall|commander|kommandant|oberbefehlshaber|governor|gouverneur|statthalter|supreme|erhaben|great\s*general|großgeneral|\bgeneral\b|star\s*officer|sternenoffizier|guardian\s*general|wächtergeneral|warlord|kriegsherr/i;
const PB_TITLE_RX_TRANSCENDENCE = /transcendence|transzendenz|\[season\s*\d+\]|\[saison\s*\d+\]|season\s*\d+\s*(conqueror|champion|master|clear|hero|legend|sanctuary|transcend)/i;
const PB_TITLE_RX_PLAQUE_DIVINE = /divine\s*skill|himmlische\s*kunst|g[öo]ttliche|divine|ludra|first\s*sealer|erste[rn]?\s*versiegler|world\s*first|welterst|first\s*clear|erstbezwinger/i;
const PB_TITLE_RX_PLAQUE_GOLD = /guiding\s*light|leitlicht|empyrean|sovereign|herrscher|immortal|unsterblich|conqueror|eroberer|sanctuary|sanktuarium|dragon\s*lord|drachenlord/i;
const PB_TITLE_RX_FRAMELESS = /vanguard\s+of\s+atreia|dweller\s+of\s+the\s+abyssal\s+forge/i;
const PB_TITLE_RX_STRIP_EMOJI = /[\u{1F300}-\u{1FAFF}\u{2600}-\u{27BF}\uFE0E\uFE0F]/gu;

let _pbTitleSvgUid = 0;

function sanitizePbTitleText(raw) {
  return String(raw || '').replace(PB_TITLE_RX_STRIP_EMOJI, '').replace(/\s{2,}/g, ' ').trim();
}

function classifyPbInGameTitle(titleName, titleGrade, titlesArray) {
  const cleanName = sanitizePbTitleText(titleName);
  const matched = Array.isArray(titlesArray)
    ? titlesArray.find((ti) => sanitizePbTitleText(ti?.name).toLowerCase() === cleanName.toLowerCase())
    : null;
  const resolvedGrade = matched?.grade || titleGrade || 'Common';
  const r = strictRarity(resolvedGrade);

  if (PB_TITLE_RX_WINTER.test(cleanName)) return { style: 'banner', variant: 'winter-event', tag: 'EVENT', rarity: r, matched };
  if (PB_TITLE_RX_ABYSS_MARSHAL.test(cleanName)) return { style: 'banner', variant: 'abyss-marshal', tag: 'ABYSS', rarity: r, matched };
  if (PB_TITLE_RX_TRANSCENDENCE.test(cleanName)) return { style: 'banner', variant: 'transcendence', tag: 'SEASON', rarity: r, matched };
  if (PB_TITLE_RX_FRAMELESS.test(cleanName)) return { style: 'frameless', variant: r.key, tag: r.label, rarity: r, matched };
  if (PB_TITLE_RX_PLAQUE_DIVINE.test(cleanName) || /mythic/i.test(String(resolvedGrade))) return { style: 'plaque', variant: 'divine', tag: 'DIVINE', rarity: r, matched };
  if (PB_TITLE_RX_PLAQUE_GOLD.test(cleanName) || r.key === 'heroic' || r.key === 'unique') return { style: 'plaque', variant: 'gold', tag: r.label, rarity: r, matched };
  const framelessVar = /legend/i.test(String(resolvedGrade)) ? 'legend' : r.key;
  return { style: 'frameless', variant: framelessVar, tag: r.label, rarity: r, matched };
}

function renderPbBannerSvg(variant, side) {
  const uid = ++_pbTitleSvgUid;
  if (variant === 'transcendence') {
    if (side === 'left') {
      return `<svg viewBox="0 0 28 32" width="20" height="23" fill="none" aria-hidden="true">
        <defs>
          <radialGradient id="pbtj_${uid}" cx="42%" cy="34%" r="64%">
            <stop offset="0%" stop-color="#f0f9ff"/><stop offset="32%" stop-color="#38bdf8"/><stop offset="72%" stop-color="#0284c7"/><stop offset="100%" stop-color="#1e3a8a"/>
          </radialGradient>
          <linearGradient id="pbtg_${uid}" x1="14" y1="1" x2="14" y2="31" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#fef08a"/><stop offset="48%" stop-color="#d4a24c"/><stop offset="100%" stop-color="#7c4d12"/>
          </linearGradient>
        </defs>
        <path d="M14 1.2L22.8 13.8C25.2 17.4 25.4 22.4 22.6 26.2C20.2 29.2 17.2 30.8 14 30.8C10.8 30.8 7.8 29.2 5.4 26.2C2.6 22.4 2.8 17.4 5.2 13.8L14 1.2Z" fill="#2b1b0a" stroke="url(#pbtg_${uid})" stroke-width="1.6"/>
        <path d="M14 3.6C14 3.6 21.8 13.6 21.8 19.6C21.8 24.4 18.4 28.2 14 28.2C9.6 28.2 6.2 24.4 6.2 19.6C6.2 13.6 14 3.6 14 3.6Z" fill="url(#pbtj_${uid})" stroke="#fde68a" stroke-width="1.05"/>
        <path d="M14 6.5L18.4 17.6L14 25.8L9.6 17.6L14 6.5Z" fill="rgba(224,242,254,0.28)"/>
        <path d="M11.6 11.4C9.8 14.3 9 17.1 9.6 19.8" stroke="#ffffff" stroke-width="1.5" stroke-linecap="round" opacity="0.92"/>
        <path d="M5.4 19.5L2.4 20.8L5.8 22.4M22.6 19.5L25.6 20.8L22.2 22.4" stroke="#f6c76b" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round"/>
      </svg>`;
    }
    return `<svg viewBox="0 0 40 28" width="28" height="21" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="pbtw_${uid}" x1="3" y1="22" x2="37" y2="3" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#0369a1"/><stop offset="38%" stop-color="#38bdf8"/><stop offset="76%" stop-color="#bae6fd"/><stop offset="100%" stop-color="#f0f9ff"/>
        </linearGradient>
        <linearGradient id="pbtwg_${uid}" x1="2" y1="20" x2="34" y2="4" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#92400e"/><stop offset="50%" stop-color="#f5c451"/><stop offset="100%" stop-color="#fef08a"/>
        </linearGradient>
      </defs>
      <path d="M2.5 20.8C9.2 19.4 16.4 14.2 25.4 3.4C29.4 2.2 34.4 1.8 38.2 2.5C34.8 7.4 29.8 11.4 24.4 13.8C29 12.6 33.4 11.1 36.6 9.5C32.4 14.6 25.8 18.2 18.4 19.8C22.8 19.5 27 18.6 30.8 17.2C25.4 21.8 16.8 24.1 6.2 23.4L2.5 20.8Z" fill="url(#pbtw_${uid})" stroke="url(#pbtwg_${uid})" stroke-width="1.35" stroke-linejoin="round"/>
      <path d="M6.4 19.6C13.8 17.1 21.4 12.2 29.2 5.4" stroke="#fef08a" stroke-width="1.25" stroke-linecap="round"/>
      <path d="M3.2 19.2L7.8 16.6L6.6 22.8Z" fill="#f5c451" stroke="#fef08a" stroke-width="0.8"/>
    </svg>`;
  }
  if (variant === 'abyss-marshal') {
    if (side === 'left') {
      return `<svg viewBox="0 0 30 30" width="21" height="21" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="pbamg_${uid}" x1="15" y1="2" x2="15" y2="28" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#ffffff"/><stop offset="32%" stop-color="#e879f9"/><stop offset="68%" stop-color="#9333ea"/><stop offset="100%" stop-color="#3b0764"/>
          </linearGradient>
          <linearGradient id="pbams_${uid}" x1="15" y1="1" x2="15" y2="29" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#f8fafc"/><stop offset="50%" stop-color="#cbd5e1"/><stop offset="100%" stop-color="#64748b"/>
          </linearGradient>
        </defs>
        <polygon points="15,1.4 27.6,15 15,28.6 2.4,15" fill="#1b102d" stroke="url(#pbams_${uid})" stroke-width="1.6"/>
        <polygon points="15,4.2 24.4,15 15,25.8 5.6,15" fill="url(#pbamg_${uid})" stroke="#f5d0fe" stroke-width="1"/>
        <polygon points="15,7.8 20.6,15 15,22.2 9.4,15" fill="rgba(255,255,255,0.3)" stroke="#ffffff" stroke-width="0.85"/>
        <path d="M15 10.6L16.4 13.6L19.4 15L16.4 16.4L15 19.4L13.6 16.4L10.6 15L13.6 13.6Z" fill="#ffffff"/>
      </svg>`;
    }
    return `<svg viewBox="0 0 40 28" width="28" height="21" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="pbamw_${uid}" x1="2" y1="22" x2="38" y2="3" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#ffffff"/><stop offset="44%" stop-color="#f5d0fe"/><stop offset="76%" stop-color="#d946ef"/><stop offset="100%" stop-color="#a21caf"/>
        </linearGradient>
      </defs>
      <path d="M2.5 20.8C9.2 19.3 16.6 14 25.6 3.2C29.6 2.1 34.4 1.8 38.2 2.6C34.8 7.6 29.8 11.6 24.4 14C29 12.8 33.4 11.3 36.4 9.7C32.2 14.8 25.6 18.4 18.2 20C22.6 19.7 26.8 18.7 30.6 17.3C25.2 22 16.6 24.2 6.2 23.4L2.5 20.8Z" fill="url(#pbamw_${uid})" stroke="#e2e8f0" stroke-width="1.2" stroke-linejoin="round"/>
      <path d="M6.4 19.6C14 17 21.6 12 29.2 5.4" stroke="#ffffff" stroke-width="1.2" stroke-linecap="round" opacity="0.92"/>
      <path d="M3.2 19.2L7.8 16.8L6.6 22.8Z" fill="#e2e8f0" stroke="#ffffff" stroke-width="0.8"/>
    </svg>`;
  }
  if (side === 'left') {
    return `<svg viewBox="0 0 32 30" width="23" height="21" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="pbwb_${uid}" x1="8" y1="9" x2="14" y2="25" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#fef08a"/><stop offset="48%" stop-color="#eab308"/><stop offset="100%" stop-color="#92400e"/>
        </linearGradient>
        <linearGradient id="pbwr_${uid}" x1="16" y1="4" x2="16" y2="14" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#f87171"/><stop offset="52%" stop-color="#dc2626"/><stop offset="100%" stop-color="#7f1d1d"/>
        </linearGradient>
      </defs>
      <path d="M7.5 11.4C4.2 10.2 2.4 12.4 4.2 15.2C5.4 16.2 7.2 15.4 8.6 14Z" fill="#15803d" stroke="#4ade80" stroke-width="0.7"/>
      <path d="M24.5 11.4C27.8 10.2 29.6 12.4 27.8 15.2C26.6 16.2 24.8 15.4 23.4 14Z" fill="#15803d" stroke="#4ade80" stroke-width="0.7"/>
      <path d="M12.6 10.2C8.6 11.3 6.2 15 5.2 20.4L14.8 23C15.8 18 15.3 13.4 12.6 10.2Z" fill="url(#pbwb_${uid})" stroke="#fef08a" stroke-width="1.15" stroke-linejoin="round"/>
      <path d="M19.4 10.2C23.4 11.3 25.8 15 26.8 20.4L17.2 23C16.2 18 16.7 13.4 19.4 10.2Z" fill="url(#pbwb_${uid})" stroke="#fef08a" stroke-width="1.15" stroke-linejoin="round"/>
      <circle cx="9.8" cy="23.1" r="1.9" fill="#fde047" stroke="#92400e" stroke-width="0.8"/>
      <circle cx="22.2" cy="23.1" r="1.9" fill="#fde047" stroke="#92400e" stroke-width="0.8"/>
      <path d="M16 9.2C12.8 5.2 8.2 5.6 9 9.2C9.8 11.8 13.4 10.8 16 9.2ZM16 9.2C19.2 5.2 23.8 5.6 23 9.2C22.2 11.8 18.6 10.8 16 9.2Z" fill="url(#pbwr_${uid})" stroke="#fecaca" stroke-width="0.95" stroke-linejoin="round"/>
      <circle cx="16" cy="9.2" r="2.1" fill="#dc2626" stroke="#fde68a" stroke-width="0.9"/>
    </svg>`;
  }
  return `<svg viewBox="0 0 28 30" width="21" height="22" fill="none" aria-hidden="true">
    <defs>
      <radialGradient id="pbwo_${uid}" cx="38%" cy="34%" r="65%">
        <stop offset="0%" stop-color="#fca5a5"/><stop offset="42%" stop-color="#dc2626"/><stop offset="85%" stop-color="#7f1d1d"/><stop offset="100%" stop-color="#450a0a"/>
      </radialGradient>
    </defs>
    <circle cx="14" cy="3.2" r="1.8" stroke="#fde047" stroke-width="1.2"/>
    <rect x="11" y="4.8" width="6" height="3.4" rx="1" fill="#eab308" stroke="#fef08a" stroke-width="0.85"/>
    <circle cx="14" cy="17.8" r="9.4" fill="url(#pbwo_${uid})" stroke="#f5c451" stroke-width="1.45"/>
    <path d="M14 11.4V24.2M7.6 17.8H20.4M9.6 13.4L18.4 22.2M18.4 13.4L9.6 22.2" stroke="#fef08a" stroke-width="1.15" stroke-linecap="round" opacity="0.9"/>
    <circle cx="14" cy="17.8" r="2.1" fill="#ffffff" stroke="#fde047" stroke-width="0.8"/>
  </svg>`;
}

function renderPbTitlePlaque(titleName, titleGrade, titlesArray) {
  const cleanName = sanitizePbTitleText(titleName);
  if (!cleanName) return '';
  const info = classifyPbInGameTitle(cleanName, titleGrade, titlesArray);
  const tip = esc(`${cleanName} (${info.tag})`);
  if (info.style === 'banner') {
    return `<span class="a2-title-banner a2-title-banner--${info.variant} is-size-compact" title="${tip}">
      <span class="a2-title-banner-icon a2-title-banner-icon--left">${renderPbBannerSvg(info.variant, 'left')}</span>
      <span class="a2-title-banner-text">${esc(cleanName)}</span>
      <span class="a2-title-banner-icon a2-title-banner-icon--right">${renderPbBannerSvg(info.variant, 'right')}</span>
    </span>`;
  }
  if (info.style === 'plaque') {
    return `<span class="a2-title-plaque a2-title-plaque--${info.variant} is-size-compact" title="${tip}"><span class="a2-title-plaque-inner"><span class="a2-title-plaque-text">${esc(cleanName)}</span></span></span>`;
  }
  return `<span class="a2-title-frameless a2-title-frameless--${info.variant}" title="${tip}">${esc(cleanName)}</span>`;
}

const AION2_CLASS_LABELS = {
  Gladiator: { de: 'Gladiator', en: 'Gladiator', color: '#60a5fa' },
  Templar: { de: 'Templer', en: 'Templar', color: '#38bdf8' },
  Assassin: { de: 'Assassine', en: 'Assassin', color: '#f43f5e' },
  Ranger: { de: 'Jäger', en: 'Ranger', color: '#4ade80' },
  Sorcerer: { de: 'Zauberer', en: 'Sorcerer', color: '#c084fc' },
  Spiritmaster: { de: 'Beschwörer', en: 'Spiritmaster', color: '#2dd4bf' },
  Cleric: { de: 'Kleriker', en: 'Cleric', color: '#facc15' },
  Chanter: { de: 'Kantor', en: 'Chanter', color: '#f472b6' },
  Brawler: { de: 'Raufbold', en: 'Brawler', color: '#fb923c' }
};

function pbClassLabel(cls, ctx) {
  const meta = AION2_CLASS_LABELS[cls];
  if (!meta) return cls || 'Gladiator';
  return resolveEffectiveLang(ctx) === 'en' ? meta.en : meta.de;
}

function pbClassColor(cls, ctx) {
  const fromCtx = typeof ctx?.classColor === 'function' ? ctx.classColor(cls) : '';
  if (fromCtx && fromCtx !== '#94a3b8' && fromCtx !== '#64748b') return fromCtx;
  return AION2_CLASS_LABELS[cls]?.color || '#38bdf8';
}

const AION2_CLASSES = [
  'Gladiator',
  'Templar',
  'Assassin',
  'Ranger',
  'Sorcerer',
  'Spiritmaster',
  'Cleric',
  'Chanter',
  'Brawler'
];

const EMPYREAN_BOARDS = [
  { id: 11, name: 'Nezekan', roleDe: 'Macht & Verteidigung', roleEn: 'Might & Defense', color: '#ef4444' },
  { id: 12, name: 'Zikel', roleDe: 'Zerstörung & Krit', roleEn: 'Destruction & Crit', color: '#f97316' },
  { id: 13, name: 'Vaizel', roleDe: 'Freiheit & Tempo', roleEn: 'Freedom & Speed', color: '#38bdf8' },
  { id: 14, name: 'Triniel', roleDe: 'Präzision & Tod', roleEn: 'Precision & Death', color: '#a78bfa' },
  { id: 15, name: 'Ariel', roleDe: 'Licht & Fokus', roleEn: 'Light & Focus', color: '#fbbf24' },
  { id: 16, name: 'Azphel', roleDe: 'Schatten & Durchschlag', roleEn: 'Shadow & Penetrate', color: '#f43f5e' },
  { id: 17, name: 'Marchutan', roleDe: 'Schicksal & Aether', roleEn: 'Fate & Aether', color: '#2dd4bf' }
];

const EMPYREAN_LORD_STATS = [
  'Time [Siel]',
  'Space [Israphel]',
  'Life [Yustiel]',
  'Destiny [Marchutan]',
  'Freedom [Vaizel]',
  'Death [Triniel]',
  'Justice [Nezekan]',
  'Destruction [Zikel]',
  'Illusion [Kaisinel]',
  'Wisdom [Lumiel]'
];

const ARCANA_SUBSTAT_PRESETS = [
  'Attack',
  'Damage Boost',
  'Boss Damage Boost',
  'Critical Hit',
  'Critical Damage Boost',
  'Combat Speed',
  'Accuracy',
  'Multi-Hit Chance',
  'Defense',
  'HP',
  'PvP Attack',
  'PvP Defense'
];

const ARCANA_MAX_ROLLS_BY_RARITY = {
  common: 1,
  rare: 2,
  special: 3,
  unique: 4,
  heroic: 5
};

const ARCANA_SLOTS = [
  {
    idx: 0, pos: 41, key: 'Chalice', labelDe: 'Kelch', labelEn: 'Chalice', icon: '🏆',
    poolType: 'all',
    poolBadgeDe: 'Alle regulären Skills · Keine Stigmas',
    poolBadgeEn: 'All Regular Skills · No Stigmas',
    lordHintDe: 'Zeit / Raum',
    lordHintEn: 'Time / Space',
    maxLordStats: 1,
    isHalfValueLord: false,
    allowedLords: ['Time [Siel]', 'Space [Israphel]'],
    defaultStat: { name: 'Space [Israphel]', value: 20, extra: 10, unit: '' }
  },
  {
    idx: 1, pos: 42, key: 'Parchment', labelDe: 'Pergament', labelEn: 'Parchment', icon: '📜',
    poolType: 'activeA',
    poolBadgeDe: 'Aktiv-Pool A',
    poolBadgeEn: 'Active Pool A',
    lordHintDe: 'Leben / Schicksal',
    lordHintEn: 'Life / Destiny',
    maxLordStats: 1,
    isHalfValueLord: false,
    allowedLords: ['Life [Yustiel]', 'Destiny [Marchutan]'],
    defaultStat: { name: 'Destiny [Marchutan]', value: 20, extra: 10, unit: '' }
  },
  {
    idx: 2, pos: 43, key: 'Compass', labelDe: 'Kompass', labelEn: 'Compass', icon: '🧭',
    poolType: 'activeB',
    poolBadgeDe: 'Aktiv-Pool B',
    poolBadgeEn: 'Active Pool B',
    lordHintDe: 'Freiheit / Tod',
    lordHintEn: 'Freedom / Death',
    maxLordStats: 1,
    isHalfValueLord: false,
    allowedLords: ['Freedom [Vaizel]', 'Death [Triniel]'],
    defaultStat: { name: 'Death [Triniel]', value: 20, extra: 5, unit: '' }
  },
  {
    idx: 3, pos: 44, key: 'Bell', labelDe: 'Glocke', labelEn: 'Bell', icon: '🔔',
    poolType: 'passiveA',
    poolBadgeDe: 'Passiv-Pool A',
    poolBadgeEn: 'Passive Pool A',
    lordHintDe: 'Gerechtigkeit / Zerstörung',
    lordHintEn: 'Justice / Destruction',
    maxLordStats: 1,
    isHalfValueLord: false,
    allowedLords: ['Justice [Nezekan]', 'Destruction [Zikel]'],
    defaultStat: { name: 'Destruction [Zikel]', value: 20, extra: 10, unit: '' }
  },
  {
    idx: 4, pos: 45, key: 'Mirror', labelDe: 'Spiegel', labelEn: 'Mirror', icon: '🪞',
    poolType: 'passiveB',
    poolBadgeDe: 'Passiv-Pool B',
    poolBadgeEn: 'Passive Pool B',
    lordHintDe: 'Illusion / Weisheit',
    lordHintEn: 'Illusion / Wisdom',
    maxLordStats: 1,
    isHalfValueLord: false,
    allowedLords: ['Illusion [Kaisinel]', 'Wisdom [Lumiel]'],
    defaultStat: { name: 'Wisdom [Lumiel]', value: 20, extra: 5, unit: '' }
  },
  {
    idx: 5, pos: 46, key: 'Scales', labelDe: 'Waage', labelEn: 'Scales', icon: '⚖',
    poolType: 'scalesHybrid',
    poolBadgeDe: 'S2 Hybrid-Pool · Keine Stigmas',
    poolBadgeEn: 'S2 Hybrid Pool · No Stigmas',
    lordHintDe: 'Beliebige 2× ½ Lord',
    lordHintEn: 'Any 2× ½ Lord',
    maxLordStats: 2,
    isHalfValueLord: true,
    allowedLords: EMPYREAN_LORD_STATS,
    defaultStat: { name: 'Destruction [Zikel]', value: 10, extra: 5, unit: '' },
    defaultSecondStat: { name: 'Death [Triniel]', value: 10, extra: 5, unit: '' }
  }
];

const ARCANA_STAT_PRESETS = [
  ...EMPYREAN_LORD_STATS,
  ...ARCANA_SUBSTAT_PRESETS
];

// Authentic in-game Aion 2 per-slot Arcana skill pool overrides across all 9 classes
// Chalice (#41) = All Regular (Active + Passive, no Stigmas)
// Parchment (#42) = Active Pool A (6 core Active skills)
// Compass (#43) = Active Pool B (remaining 6 Active skills)
// Bell (#44) = Passive Pool A (first 5 Passive skills)
// Mirror (#45) = Passive Pool B (remaining 5 Passive skills)
// Scales (#46) = Season 2 Hybrid Regular Pool (Active + Passive, no Stigmas; 2 half-value Empyrean Lord stats)
const CLASS_ARCANA_POOLS = {
  Gladiator: {
    parchment: ['Overhead Slam', 'Ankle Slice', 'Aerial Snare', 'Ruinous Blow', 'Severe Precision Cut', 'Body Smash'],
    parchmentIds: [11170000, 11200000, 11300000, 11100000, 11020000, 11420000],
    compass: ['Rush Strike', 'Rending Blow', 'Sword Aura Rampage', 'Crushing Wave', 'Mocking Blade', 'Wave Armor'],
    compassIds: [11360000, 11010000, 11280000, 11050000, 11290000, 11410000],
    bell: ['Attack Preparation', 'Survival Stance', 'Blood Absorption', 'Survival Willpower', 'Fury', 'Protection Armor'],
    bellIds: [11750000, 11710000, 11730000, 11790000, 11720000],
    mirror: ['Identify Weakness', 'Murderous Burst', 'Experienced Counterstrike', 'Impact Hit', 'Destructive Impulse'],
    mirrorIds: [11740000, 11800000, 11780000, 11760000, 11770000]
  },
  Templar: {
    parchment: ['Judgment', 'Punishing Strike', 'Shield Smite', 'Debilitating Smash', 'Punishment', 'Vicious Strike'],
    parchmentIds: [12240000, 12060000, 12100000, 12270000, 12090000, 12010000],
    compass: ['Shield Rush', 'Executing Blade', 'Blade Storm', 'Comrade in Arms', 'Warding Strike', 'Flash Rampage'],
    compassIds: [12430000, 12410000, 12420000, 12250000, 12350000, 12340000],
    bell: ['Enhance Health', 'Warding Shield', 'Punishing Benediction', 'Ironclad Defense', 'Guarding Seal'],
    bellIds: [12710000, 12720000, 12730000, 12740000, 12750000],
    mirror: ['Impact Hit', 'Insulting Roar', 'Fury', 'Survival Willpower', 'Block Pain'],
    mirrorIds: [12760000, 12770000, 12780000, 12790000, 12800000]
  },
  Assassin: {
    parchment: ['Heart Gore', 'Ambush', 'Shadowstrike', 'Savage Fang', 'Insignia Explosion', 'Quick Slice'],
    parchmentIds: [13350000, 13060000, 13070000, 13270000, 13130000, 13010000],
    compass: ['Spiral Slice', 'Storm Slice', 'Storm Rampage', 'Dark Strike', 'Shadowstep', 'Whirlwind Slice'],
    compassIds: [13280000, 13330000, 13340000, 13380000, 13140000, 13210000],
    bell: ['Heightened Sixth Sense', 'Exploit Weakness', 'Apply Poison', 'Rear Smite', 'Assault Stance'],
    bellIds: [13710000, 13720000, 13730000, 13740000, 13750000],
    mirror: ['Impact Hit', 'Ambush Stance', 'Defense Break', 'Revitalization Contract', 'Determination'],
    mirrorIds: [13760000, 13770000, 13780000, 13790000, 13800000]
  },
  Ranger: {
    parchment: ['Snipe', 'Rapid Fire', 'Spiral Arrow', 'Drill Dart', 'Griffon Arrow', 'Marking Shot'],
    parchmentIds: [14020000, 14030000, 14040000, 14050000, 14060000, 14090000],
    compass: ['Deadshot', 'Gale Arrow', 'Tempest Arrow', 'Burst Arrow', 'Arrow Storm', 'Explosive Arrow'],
    compassIds: [14010000, 14110000, 14100000, 14080000, 14270000, 14230000],
    bell: ['Vigilant Eye', 'Concentrated Fire', 'Wind Vigor', 'Focused Eye', "Hunter's Resolve"],
    bellIds: [14710000, 14720000, 14730000, 14740000, 14750000],
    mirror: ['Unyielding Resolve', 'Rooting Eye', 'Melee Fire', 'Revitalization Contract', "Hunter's Soul"],
    mirrorIds: [14760000, 14770000, 14780000, 14790000, 14800000]
  },
  Sorcerer: {
    parchment: ['Firestorm', 'Blaze', 'Wish of Concentration', 'Hellfire', 'Firebomb', 'Flame Arrow'],
    parchmentIds: [15040000, 15050000, 15310000, 15060000, 15020000, 15210000],
    compass: ['Glacial Smite', 'Cold Wave', 'Ice Chain', 'Cold Storm', 'Pyroclasm', 'Delayed Explosion'],
    compassIds: [15120000, 15100000, 15090000, 15200000, 15250000, 15320000],
    bell: ['Fire Mark', 'Robe of Earth', 'Cold Snap', 'Robe of Flame', 'Robe of Cold'],
    bellIds: [15710000, 15720000, 15730000, 15740000, 15750000],
    mirror: ['Absorb Essence', 'Grace of Resistance', 'Grace of Enhancement', 'Revitalization Contract', 'Vitality Evaporation'],
    mirrorIds: [15760000, 15770000, 15780000, 15790000, 15800000]
  },
  Spiritmaster: {
    parchment: ['Cold Shock', 'Vacuum Explosion', 'Earth Tremor', 'Combustion', 'Ashy Call', 'Siphon'],
    parchmentIds: [16010000, 16020000, 16030000, 16040000, 16050000, 16060000],
    compass: ["Soul's Cry", 'Curse of Despair', 'Cursed Cloud', 'Jointstrike: Corrode', 'Elemental Fusion', 'Rapid Scattershot'],
    compassIds: [16070000, 16210000, 16220000, 16150000, 16300000, 16340000],
    bell: ['Spirit Strike', 'Spirit Protection', "Spirit's Descent", 'Corrode', 'Spirit Revitalization'],
    bellIds: [16710000, 16720000, 16730000, 16740000, 16750000],
    mirror: ['Mental Focus', 'Spirit Communion', 'Element Unification', 'Revitalization Contract', 'Consecutive Countercurrent'],
    mirrorIds: [16760000, 16770000, 16780000, 16790000, 16800000]
  },
  Cleric: {
    parchment: ['Radiant Recovery', 'Condemnation', "Earth's Retribution", 'Healing Light', 'Chain of Torment', 'Divine Punishment'],
    parchmentIds: [17120000, 17350000, 17010000, 17100000, 17070000, 17050000],
    compass: ['Judgment Thunder', 'Divine Aura', 'Light of Regeneration', 'Thunder and Lightning', 'Discharge', 'Power Burst'],
    compassIds: [17040000, 17150000, 17090000, 17020000, 17030000, 17280000],
    bell: ['Warm Benediction', "Empyrean Lords' Benediction", "Empyrean Lord's Grace", 'Healing Enhancement', 'Immortal Veil'],
    bellIds: [17710000, 17720000, 17730000, 17740000, 17750000],
    mirror: ['Heal Block', 'Prayer of Concentration', "Earth's Grace", 'Survival Willpower', 'Radiant Benediction'],
    mirrorIds: [17760000, 17770000, 17780000, 17790000, 17800000]
  },
  Chanter: {
    parchment: ['Dark Crush', 'Resonance Crush', 'Bolt Crush', 'Incandescent Blow', 'Bursting Blow', 'Impactful Crush'],
    parchmentIds: [18100000, 18020000, 18030000, 18040000, 18050000, 18060000],
    compass: ['Crushing Blow', 'Wave Blow', 'Rushing Smash', 'Power of the Storm', 'Gust Rampage', 'Spinning Strike'],
    compassIds: [18070000, 18080000, 18090000, 18250000, 18300000, 18290000],
    bell: ['Blessing of Life', 'Crossguard', 'Protection Circle', 'Inspiring Spell', 'Attack Preparation'],
    bellIds: [18710000, 18720000, 18730000, 18740000, 18750000],
    mirror: ['Impact Hit', 'Raging Spell', "Earth's Promise", 'Survival Willpower', "Wind's Promise"],
    mirrorIds: [18760000, 18770000, 18780000, 18790000, 18800000]
  },
  Brawler: {
    parchment: ['Flurry', 'Torrent', 'Beatdown', 'Roundhouse', 'Cross Hook', 'Haymaker'],
    parchmentIds: [19010000, 19020000, 19030000, 19040000, 19050000, 19060000],
    compass: ['Whirlwind', 'Ground Smash', 'Relentless Kick', 'Ascending Blow', 'Exploding Fist', 'Typhoon Flurry'],
    compassIds: [19070000, 19090000, 19110000, 19160000, 19200000, 19250000],
    bell: ['Hold the Line', 'Shatter Frontline', 'Mental Conversion', 'Dominance', 'Rampage Boost'],
    bellIds: [19710000, 19720000, 19730000, 19740000, 19750000],
    mirror: ['Impact Hit', 'Massive Rage', 'Impact Blow', 'Revitalization Contract', 'Lightweight'],
    mirrorIds: [19760000, 19770000, 19780000, 19790000, 19800000]
  }
};

const ARCANA_SETS = {
  'Punishing Overture': {
    color: '#ef4444',
    twoPcDe: '+5% PvE-Schadenstoleranz',
    twoPcEn: '+5% PvE Damage Tolerance',
    fourPcDe: '+100 PvE-Angriff, +5% Boss-Schadensverstärkung ab 70% HP',
    fourPcEn: '+100 PvE Attack, +5% Boss Damage Boost when HP is 70% or more'
  },
  'Magic Armor': {
    color: '#38bdf8',
    twoPcDe: 'Stellt 1.500 MP bei ≤20% MP wieder her (30s CD)',
    twoPcEn: 'Restores 1,500 MP when MP is 20% or less [Cooldown: 30s]',
    fourPcDe: '+1.000 PvE-Verteidigung ab 50% MP',
    fourPcEn: '+1,000 PvE Defense when MP is 50% or more'
  },
  'Vigor': {
    color: '#f59e0b',
    twoPcDe: 'Kampftempo +4% & Krit. Treffer +80',
    twoPcEn: 'Combat Speed +4% & Critical Hit +80',
    fourPcDe: 'Ausdauer-Regeneration +20% & Waffenschaden +7%',
    fourPcEn: 'Stamina Regen +20% & Weapon Damage +7%'
  },
  'Magic': {
    color: '#a78bfa',
    twoPcDe: 'Magieverstärkung +6% & Wirkgeschwindigkeit +4%',
    twoPcEn: 'Magic Boost +6% & Cast Speed +4%',
    fourPcDe: 'Elementarschaden +10% & MP-Kosten -12%',
    fourPcEn: 'Elemental Damage +10% & MP Cost -12%'
  },
  'Protected Soul': {
    color: '#2dd4bf',
    twoPcDe: 'Max HP +1.800 & PvP-Verteidigung +5%',
    twoPcEn: 'Max HP +1,800 & PvP Defense +5%',
    fourPcDe: 'Schadensreduktion +8% & Krit-Resistenz +120',
    fourPcEn: 'Damage Reduction +8% & Crit Resist +120'
  }
};

// Authentic Aion 2 skill lists per class (12 Active + 10 Passive + Stigma skills)
const CLASS_DEFAULT_SKILLS = {
  Gladiator: [
    // Active Pool A (Parchment #42)
    { id: 11170000, name: 'Overhead Slam', category: 'Active', base: 14, icon: 'ICON_GL_SKILL_001' },
    { id: 11200000, name: 'Ankle Slice', category: 'Active', base: 12, icon: 'ICON_GL_SKILL_002' },
    { id: 11300000, name: 'Aerial Snare', category: 'Active', base: 12, icon: 'ICON_GL_SKILL_003' },
    { id: 11100000, name: 'Ruinous Blow', category: 'Active', base: 14, icon: 'ICON_GL_SKILL_004' },
    { id: 11020000, name: 'Severe Precision Cut', category: 'Active', base: 12, icon: 'ICON_GL_SKILL_005' },
    { id: 11420000, name: 'Body Smash', category: 'Active', base: 11, icon: 'ICON_GL_SKILL_006' },
    // Active Pool B (Compass #43)
    { id: 11360000, name: 'Rush Strike', category: 'Active', base: 13, icon: 'ICON_GL_SKILL_007' },
    { id: 11010000, name: 'Rending Blow', category: 'Active', base: 15, icon: 'ICON_GL_SKILL_008' },
    { id: 11280000, name: 'Sword Aura Rampage', category: 'Active', base: 12, icon: 'ICON_GL_SKILL_009' },
    { id: 11050000, name: 'Crushing Wave', category: 'Active', base: 12, icon: 'ICON_GL_SKILL_010' },
    { id: 11290000, name: 'Mocking Blade', category: 'Active', base: 10, icon: 'ICON_GL_SKILL_011' },
    { id: 11410000, name: 'Wave Armor', category: 'Active', base: 10, icon: 'ICON_GL_SKILL_012' },
    // Passive Pool A (Bell #44)
    { id: 11750000, name: 'Attack Preparation', category: 'Passive', base: 14, icon: 'ICON_GL_SKILL_Passive_001' },
    { id: 11710000, name: 'Survival Stance', category: 'Passive', base: 12, icon: 'ICON_GL_SKILL_Passive_002' },
    { id: 11730000, name: 'Blood Absorption', category: 'Passive', base: 12, icon: 'ICON_GL_SKILL_Passive_003' },
    { id: 11790000, name: 'Survival Willpower', category: 'Passive', base: 12, icon: 'ICON_GL_SKILL_Passive_004' },
    { id: 11720000, name: 'Fury', category: 'Passive', base: 13, icon: 'ICON_GL_SKILL_Passive_005' },
    // Passive Pool B (Mirror #45)
    { id: 11740000, name: 'Identify Weakness', category: 'Passive', base: 14, icon: 'ICON_GL_SKILL_Passive_006' },
    { id: 11800000, name: 'Murderous Burst', category: 'Passive', base: 13, icon: 'ICON_GL_SKILL_Passive_007' },
    { id: 11780000, name: 'Experienced Counterstrike', category: 'Passive', base: 12, icon: 'ICON_GL_SKILL_Passive_008' },
    { id: 11760000, name: 'Impact Hit', category: 'Passive', base: 15, icon: 'ICON_GL_SKILL_Passive_009' },
    { id: 11770000, name: 'Destructive Impulse', category: 'Passive', base: 14, icon: 'ICON_GL_SKILL_Passive_010' },
    // Stigmas (NEVER roll on Arcanas)
    { id: 11400000, name: 'Lunge Stance', category: 'Stigma', base: 20, icon: 'ICON_GL_SKILL_010' },
    { id: 11250000, name: "Zikel's Blessing", category: 'Stigma', base: 18, icon: 'ICON_GL_SKILL_011' },
    { id: 11310000, name: 'Doom Advent', category: 'Stigma', base: 16, icon: 'ICON_GL_SKILL_012' }
  ],
  Templar: [
    { id: 12240000, name: 'Judgment', category: 'Active', base: 14, icon: 'ICON_TE_SKILL_001' },
    { id: 12060000, name: 'Punishing Strike', category: 'Active', base: 14, icon: 'ICON_TE_SKILL_002' },
    { id: 12100000, name: 'Shield Smite', category: 'Active', base: 13, icon: 'ICON_TE_SKILL_003' },
    { id: 12270000, name: 'Debilitating Smash', category: 'Active', base: 12, icon: 'ICON_TE_SKILL_004' },
    { id: 12090000, name: 'Punishment', category: 'Active', base: 12, icon: 'ICON_TE_SKILL_005' },
    { id: 12010000, name: 'Vicious Strike', category: 'Active', base: 11, icon: 'ICON_TE_SKILL_006' },
    { id: 12430000, name: 'Shield Rush', category: 'Active', base: 13, icon: 'ICON_TE_SKILL_007' },
    { id: 12410000, name: 'Executing Blade', category: 'Active', base: 13, icon: 'ICON_TE_SKILL_008' },
    { id: 12420000, name: 'Blade Storm', category: 'Active', base: 12, icon: 'ICON_TE_SKILL_009' },
    { id: 12250000, name: 'Comrade in Arms', category: 'Active', base: 12, icon: 'ICON_TE_SKILL_010' },
    { id: 12350000, name: 'Warding Strike', category: 'Active', base: 11, icon: 'ICON_TE_SKILL_011' },
    { id: 12340000, name: 'Flash Rampage', category: 'Active', base: 10, icon: 'ICON_TE_SKILL_012' },
    { id: 12710000, name: 'Enhance Health', category: 'Passive', base: 14, icon: 'ICON_TE_SKILL_Passive_001' },
    { id: 12720000, name: 'Warding Shield', category: 'Passive', base: 13, icon: 'ICON_TE_SKILL_Passive_002' },
    { id: 12730000, name: 'Punishing Benediction', category: 'Passive', base: 12, icon: 'ICON_TE_SKILL_Passive_003' },
    { id: 12740000, name: 'Ironclad Defense', category: 'Passive', base: 13, icon: 'ICON_TE_SKILL_Passive_004' },
    { id: 12750000, name: 'Guarding Seal', category: 'Passive', base: 12, icon: 'ICON_TE_SKILL_Passive_005' },
    { id: 12760000, name: 'Impact Hit', category: 'Passive', base: 14, icon: 'ICON_TE_SKILL_Passive_006' },
    { id: 12770000, name: 'Insulting Roar', category: 'Passive', base: 11, icon: 'ICON_TE_SKILL_Passive_007' },
    { id: 12780000, name: 'Fury', category: 'Passive', base: 13, icon: 'ICON_TE_SKILL_Passive_008' },
    { id: 12790000, name: 'Survival Willpower', category: 'Passive', base: 12, icon: 'ICON_TE_SKILL_Passive_009' },
    { id: 12800000, name: 'Block Pain', category: 'Passive', base: 12, icon: 'ICON_TE_SKILL_Passive_010' },
    { id: 12320000, name: "Nezekan's Shield", category: 'Stigma', base: 20, icon: 'ICON_TE_SKILL_010' },
    { id: 12310000, name: "Empyrean Lord's Punishment", category: 'Stigma', base: 18, icon: 'ICON_TE_SKILL_011' }
  ],
  Assassin: [
    { id: 13350000, name: 'Heart Gore', category: 'Active', base: 15, icon: 'ICON_AS_SKILL_001' },
    { id: 13060000, name: 'Ambush', category: 'Active', base: 14, icon: 'ICON_AS_SKILL_002' },
    { id: 13070000, name: 'Shadowstrike', category: 'Active', base: 14, icon: 'ICON_AS_SKILL_003' },
    { id: 13270000, name: 'Savage Fang', category: 'Active', base: 13, icon: 'ICON_AS_SKILL_004' },
    { id: 13130000, name: 'Insignia Explosion', category: 'Active', base: 13, icon: 'ICON_AS_SKILL_005' },
    { id: 13010000, name: 'Quick Slice', category: 'Active', base: 12, icon: 'ICON_AS_SKILL_006' },
    { id: 13280000, name: 'Spiral Slice', category: 'Active', base: 13, icon: 'ICON_AS_SKILL_007' },
    { id: 13330000, name: 'Storm Slice', category: 'Active', base: 13, icon: 'ICON_AS_SKILL_008' },
    { id: 13340000, name: 'Storm Rampage', category: 'Active', base: 12, icon: 'ICON_AS_SKILL_009' },
    { id: 13380000, name: 'Dark Strike', category: 'Active', base: 12, icon: 'ICON_AS_SKILL_010' },
    { id: 13140000, name: 'Shadowstep', category: 'Active', base: 11, icon: 'ICON_AS_SKILL_011' },
    { id: 13210000, name: 'Whirlwind Slice', category: 'Active', base: 11, icon: 'ICON_AS_SKILL_012' },
    { id: 13710000, name: 'Heightened Sixth Sense', category: 'Passive', base: 14, icon: 'ICON_AS_SKILL_Passive_001' },
    { id: 13720000, name: 'Exploit Weakness', category: 'Passive', base: 14, icon: 'ICON_AS_SKILL_Passive_002' },
    { id: 13730000, name: 'Apply Poison', category: 'Passive', base: 13, icon: 'ICON_AS_SKILL_Passive_003' },
    { id: 13740000, name: 'Rear Smite', category: 'Passive', base: 14, icon: 'ICON_AS_SKILL_Passive_004' },
    { id: 13750000, name: 'Assault Stance', category: 'Passive', base: 13, icon: 'ICON_AS_SKILL_Passive_005' },
    { id: 13760000, name: 'Impact Hit', category: 'Passive', base: 14, icon: 'ICON_AS_SKILL_Passive_006' },
    { id: 13770000, name: 'Ambush Stance', category: 'Passive', base: 13, icon: 'ICON_AS_SKILL_Passive_007' },
    { id: 13780000, name: 'Defense Break', category: 'Passive', base: 13, icon: 'ICON_AS_SKILL_Passive_008' },
    { id: 13790000, name: 'Revitalization Contract', category: 'Passive', base: 11, icon: 'ICON_AS_SKILL_Passive_009' },
    { id: 13800000, name: 'Determination', category: 'Passive', base: 12, icon: 'ICON_AS_SKILL_Passive_010' },
    { id: 13180000, name: 'Shadow Walk', category: 'Stigma', base: 20, icon: 'ICON_AS_SKILL_010' },
    { id: 13300000, name: "Triniel's Dagger", category: 'Stigma', base: 18, icon: 'ICON_AS_SKILL_011' }
  ],
  Ranger: [
    { id: 14020000, name: 'Snipe', category: 'Active', base: 14, icon: 'ICON_RA_SKILL_001' },
    { id: 14030000, name: 'Rapid Fire', category: 'Active', base: 14, icon: 'ICON_RA_SKILL_002' },
    { id: 14040000, name: 'Spiral Arrow', category: 'Active', base: 13, icon: 'ICON_RA_SKILL_003' },
    { id: 14050000, name: 'Drill Dart', category: 'Active', base: 12, icon: 'ICON_RA_SKILL_004' },
    { id: 14060000, name: 'Griffon Arrow', category: 'Active', base: 13, icon: 'ICON_RA_SKILL_005' },
    { id: 14090000, name: 'Marking Shot', category: 'Active', base: 12, icon: 'ICON_RA_SKILL_006' },
    { id: 14010000, name: 'Deadshot', category: 'Active', base: 15, icon: 'ICON_RA_SKILL_007' },
    { id: 14110000, name: 'Gale Arrow', category: 'Active', base: 14, icon: 'ICON_RA_SKILL_008' },
    { id: 14100000, name: 'Tempest Arrow', category: 'Active', base: 13, icon: 'ICON_RA_SKILL_009' },
    { id: 14080000, name: 'Burst Arrow', category: 'Active', base: 12, icon: 'ICON_RA_SKILL_010' },
    { id: 14270000, name: 'Arrow Storm', category: 'Active', base: 13, icon: 'ICON_RA_SKILL_011' },
    { id: 14230000, name: 'Explosive Arrow', category: 'Active', base: 12, icon: 'ICON_RA_SKILL_012' },
    { id: 14710000, name: 'Vigilant Eye', category: 'Passive', base: 14, icon: 'ICON_RA_SKILL_Passive_001' },
    { id: 14720000, name: 'Concentrated Fire', category: 'Passive', base: 14, icon: 'ICON_RA_SKILL_Passive_002' },
    { id: 14730000, name: 'Wind Vigor', category: 'Passive', base: 13, icon: 'ICON_RA_SKILL_Passive_003' },
    { id: 14740000, name: 'Focused Eye', category: 'Passive', base: 13, icon: 'ICON_RA_SKILL_Passive_004' },
    { id: 14750000, name: "Hunter's Resolve", category: 'Passive', base: 13, icon: 'ICON_RA_SKILL_Passive_005' },
    { id: 14760000, name: 'Unyielding Resolve', category: 'Passive', base: 12, icon: 'ICON_RA_SKILL_Passive_006' },
    { id: 14770000, name: 'Rooting Eye', category: 'Passive', base: 12, icon: 'ICON_RA_SKILL_Passive_007' },
    { id: 14780000, name: 'Melee Fire', category: 'Passive', base: 11, icon: 'ICON_RA_SKILL_Passive_008' },
    { id: 14790000, name: 'Revitalization Contract', category: 'Passive', base: 11, icon: 'ICON_RA_SKILL_Passive_009' },
    { id: 14800000, name: "Hunter's Soul", category: 'Passive', base: 14, icon: 'ICON_RA_SKILL_Passive_010' },
    { id: 14310000, name: "Vaizel's Authority", category: 'Stigma', base: 20, icon: 'ICON_RA_SKILL_010' },
    { id: 14290000, name: 'Arrow of Space-time', category: 'Stigma', base: 18, icon: 'ICON_RA_SKILL_011' }
  ],
  Sorcerer: [
    { id: 15040000, name: 'Firestorm', category: 'Active', base: 15, icon: 'ICON_SO_SKILL_001' },
    { id: 15050000, name: 'Blaze', category: 'Active', base: 14, icon: 'ICON_SO_SKILL_002' },
    { id: 15310000, name: 'Wish of Concentration', category: 'Active', base: 14, icon: 'ICON_SO_SKILL_003' },
    { id: 15060000, name: 'Hellfire', category: 'Active', base: 14, icon: 'ICON_SO_SKILL_004' },
    { id: 15020000, name: 'Firebomb', category: 'Active', base: 13, icon: 'ICON_SO_SKILL_005' },
    { id: 15210000, name: 'Flame Arrow', category: 'Active', base: 12, icon: 'ICON_SO_SKILL_006' },
    { id: 15120000, name: 'Glacial Smite', category: 'Active', base: 14, icon: 'ICON_SO_SKILL_007' },
    { id: 15100000, name: 'Cold Wave', category: 'Active', base: 13, icon: 'ICON_SO_SKILL_008' },
    { id: 15090000, name: 'Ice Chain', category: 'Active', base: 12, icon: 'ICON_SO_SKILL_009' },
    { id: 15200000, name: 'Cold Storm', category: 'Active', base: 13, icon: 'ICON_SO_SKILL_010' },
    { id: 15250000, name: 'Pyroclasm', category: 'Active', base: 14, icon: 'ICON_SO_SKILL_011' },
    { id: 15320000, name: 'Delayed Explosion', category: 'Active', base: 12, icon: 'ICON_SO_SKILL_012' },
    { id: 15710000, name: 'Fire Mark', category: 'Passive', base: 14, icon: 'ICON_SO_SKILL_Passive_001' },
    { id: 15720000, name: 'Robe of Earth', category: 'Passive', base: 12, icon: 'ICON_SO_SKILL_Passive_002' },
    { id: 15730000, name: 'Cold Snap', category: 'Passive', base: 13, icon: 'ICON_SO_SKILL_Passive_003' },
    { id: 15740000, name: 'Robe of Flame', category: 'Passive', base: 14, icon: 'ICON_SO_SKILL_Passive_004' },
    { id: 15750000, name: 'Robe of Cold', category: 'Passive', base: 12, icon: 'ICON_SO_SKILL_Passive_005' },
    { id: 15760000, name: 'Absorb Essence', category: 'Passive', base: 12, icon: 'ICON_SO_SKILL_Passive_006' },
    { id: 15770000, name: 'Grace of Resistance', category: 'Passive', base: 11, icon: 'ICON_SO_SKILL_Passive_007' },
    { id: 15780000, name: 'Grace of Enhancement', category: 'Passive', base: 14, icon: 'ICON_SO_SKILL_Passive_008' },
    { id: 15790000, name: 'Revitalization Contract', category: 'Passive', base: 11, icon: 'ICON_SO_SKILL_Passive_009' },
    { id: 15800000, name: 'Vitality Evaporation', category: 'Passive', base: 13, icon: 'ICON_SO_SKILL_Passive_010' },
    { id: 15180000, name: "Vaizel's Wisdom", category: 'Stigma', base: 20, icon: 'ICON_SO_SKILL_010' },
    { id: 15380000, name: "Lumiel's Authority", category: 'Stigma', base: 18, icon: 'ICON_SO_SKILL_011' }
  ],
  Spiritmaster: [
    { id: 16010000, name: 'Cold Shock', category: 'Active', base: 14, icon: 'ICON_EL_SKILL_001' },
    { id: 16020000, name: 'Vacuum Explosion', category: 'Active', base: 14, icon: 'ICON_EL_SKILL_002' },
    { id: 16030000, name: 'Earth Tremor', category: 'Active', base: 13, icon: 'ICON_EL_SKILL_003' },
    { id: 16040000, name: 'Combustion', category: 'Active', base: 13, icon: 'ICON_EL_SKILL_004' },
    { id: 16050000, name: 'Ashy Call', category: 'Active', base: 12, icon: 'ICON_EL_SKILL_005' },
    { id: 16060000, name: 'Siphon', category: 'Active', base: 12, icon: 'ICON_EL_SKILL_006' },
    { id: 16070000, name: "Soul's Cry", category: 'Active', base: 13, icon: 'ICON_EL_SKILL_007' },
    { id: 16210000, name: 'Curse of Despair', category: 'Active', base: 13, icon: 'ICON_EL_SKILL_008' },
    { id: 16220000, name: 'Cursed Cloud', category: 'Active', base: 14, icon: 'ICON_EL_SKILL_009' },
    { id: 16150000, name: 'Jointstrike: Corrode', category: 'Active', base: 13, icon: 'ICON_EL_SKILL_010' },
    { id: 16300000, name: 'Elemental Fusion', category: 'Active', base: 14, icon: 'ICON_EL_SKILL_011' },
    { id: 16340000, name: 'Rapid Scattershot', category: 'Active', base: 12, icon: 'ICON_EL_SKILL_012' },
    { id: 16710000, name: 'Spirit Strike', category: 'Passive', base: 14, icon: 'ICON_EL_SKILL_Passive_001' },
    { id: 16720000, name: 'Spirit Protection', category: 'Passive', base: 12, icon: 'ICON_EL_SKILL_Passive_002' },
    { id: 16730000, name: "Spirit's Descent", category: 'Passive', base: 13, icon: 'ICON_EL_SKILL_Passive_003' },
    { id: 16740000, name: 'Corrode', category: 'Passive', base: 14, icon: 'ICON_EL_SKILL_Passive_004' },
    { id: 16750000, name: 'Spirit Revitalization', category: 'Passive', base: 12, icon: 'ICON_EL_SKILL_Passive_005' },
    { id: 16760000, name: 'Mental Focus', category: 'Passive', base: 13, icon: 'ICON_EL_SKILL_Passive_006' },
    { id: 16770000, name: 'Spirit Communion', category: 'Passive', base: 13, icon: 'ICON_EL_SKILL_Passive_007' },
    { id: 16780000, name: 'Element Unification', category: 'Passive', base: 14, icon: 'ICON_EL_SKILL_Passive_008' },
    { id: 16790000, name: 'Revitalization Contract', category: 'Passive', base: 11, icon: 'ICON_EL_SKILL_Passive_009' },
    { id: 16800000, name: 'Consecutive Countercurrent', category: 'Passive', base: 12, icon: 'ICON_EL_SKILL_Passive_010' },
    { id: 16080000, name: 'Cry of Terror', category: 'Stigma', base: 20, icon: 'ICON_EL_SKILL_010' },
    { id: 16360000, name: "Kaisinel's Power", category: 'Stigma', base: 18, icon: 'ICON_EL_SKILL_011' }
  ],
  Cleric: [
    { id: 17120000, name: 'Radiant Recovery', category: 'Active', base: 15, icon: 'ICON_CL_SKILL_001' },
    { id: 17350000, name: 'Condemnation', category: 'Active', base: 14, icon: 'ICON_CL_SKILL_002' },
    { id: 17010000, name: "Earth's Retribution", category: 'Active', base: 13, icon: 'ICON_CL_SKILL_003' },
    { id: 17100000, name: 'Healing Light', category: 'Active', base: 15, icon: 'ICON_CL_SKILL_004' },
    { id: 17070000, name: 'Chain of Torment', category: 'Active', base: 12, icon: 'ICON_CL_SKILL_005' },
    { id: 17050000, name: 'Divine Punishment', category: 'Active', base: 13, icon: 'ICON_CL_SKILL_006' },
    { id: 17040000, name: 'Judgment Thunder', category: 'Active', base: 14, icon: 'ICON_CL_SKILL_007' },
    { id: 17150000, name: 'Divine Aura', category: 'Active', base: 14, icon: 'ICON_CL_SKILL_008' },
    { id: 17090000, name: 'Light of Regeneration', category: 'Active', base: 14, icon: 'ICON_CL_SKILL_009' },
    { id: 17020000, name: 'Thunder and Lightning', category: 'Active', base: 13, icon: 'ICON_CL_SKILL_010' },
    { id: 17030000, name: 'Discharge', category: 'Active', base: 12, icon: 'ICON_CL_SKILL_011' },
    { id: 17280000, name: 'Power Burst', category: 'Active', base: 12, icon: 'ICON_CL_SKILL_012' },
    { id: 17710000, name: 'Warm Benediction', category: 'Passive', base: 14, icon: 'ICON_CL_SKILL_Passive_001' },
    { id: 17720000, name: "Empyrean Lords' Benediction", category: 'Passive', base: 14, icon: 'ICON_CL_SKILL_Passive_002' },
    { id: 17730000, name: "Empyrean Lord's Grace", category: 'Passive', base: 13, icon: 'ICON_CL_SKILL_Passive_003' },
    { id: 17740000, name: 'Healing Enhancement', category: 'Passive', base: 15, icon: 'ICON_CL_SKILL_Passive_004' },
    { id: 17750000, name: 'Immortal Veil', category: 'Passive', base: 12, icon: 'ICON_CL_SKILL_Passive_005' },
    { id: 17760000, name: 'Heal Block', category: 'Passive', base: 11, icon: 'ICON_CL_SKILL_Passive_006' },
    { id: 17770000, name: 'Prayer of Concentration', category: 'Passive', base: 13, icon: 'ICON_CL_SKILL_Passive_007' },
    { id: 17780000, name: "Earth's Grace", category: 'Passive', base: 13, icon: 'ICON_CL_SKILL_Passive_008' },
    { id: 17790000, name: 'Survival Willpower', category: 'Passive', base: 12, icon: 'ICON_CL_SKILL_Passive_009' },
    { id: 17800000, name: 'Radiant Benediction', category: 'Passive', base: 14, icon: 'ICON_CL_SKILL_Passive_010' },
    { id: 17160000, name: 'Benevolence', category: 'Stigma', base: 20, icon: 'ICON_CL_SKILL_010' },
    { id: 17420000, name: "Yustiel's Power", category: 'Stigma', base: 18, icon: 'ICON_CL_SKILL_011' }
  ],
  Chanter: [
    { id: 18100000, name: 'Dark Crush', category: 'Active', base: 15, icon: 'ICON_CH_SKILL_001' },
    { id: 18020000, name: 'Resonance Crush', category: 'Active', base: 14, icon: 'ICON_CH_SKILL_002' },
    { id: 18030000, name: 'Bolt Crush', category: 'Active', base: 13, icon: 'ICON_CH_SKILL_003' },
    { id: 18040000, name: 'Incandescent Blow', category: 'Active', base: 13, icon: 'ICON_CH_SKILL_004' },
    { id: 18050000, name: 'Bursting Blow', category: 'Active', base: 12, icon: 'ICON_CH_SKILL_005' },
    { id: 18060000, name: 'Impactful Crush', category: 'Active', base: 13, icon: 'ICON_CH_SKILL_006' },
    { id: 18070000, name: 'Crushing Blow', category: 'Active', base: 14, icon: 'ICON_CH_SKILL_007' },
    { id: 18080000, name: 'Wave Blow', category: 'Active', base: 13, icon: 'ICON_CH_SKILL_008' },
    { id: 18090000, name: 'Rushing Smash', category: 'Active', base: 12, icon: 'ICON_CH_SKILL_009' },
    { id: 18250000, name: 'Power of the Storm', category: 'Active', base: 14, icon: 'ICON_CH_SKILL_010' },
    { id: 18300000, name: 'Gust Rampage', category: 'Active', base: 13, icon: 'ICON_CH_SKILL_011' },
    { id: 18290000, name: 'Spinning Strike', category: 'Active', base: 12, icon: 'ICON_CH_SKILL_012' },
    { id: 18710000, name: 'Blessing of Life', category: 'Passive', base: 14, icon: 'ICON_CH_SKILL_Passive_001' },
    { id: 18720000, name: 'Crossguard', category: 'Passive', base: 12, icon: 'ICON_CH_SKILL_Passive_002' },
    { id: 18730000, name: 'Protection Circle', category: 'Passive', base: 13, icon: 'ICON_CH_SKILL_Passive_003' },
    { id: 18740000, name: 'Inspiring Spell', category: 'Passive', base: 14, icon: 'ICON_CH_SKILL_Passive_004' },
    { id: 18750000, name: 'Attack Preparation', category: 'Passive', base: 14, icon: 'ICON_CH_SKILL_Passive_005' },
    { id: 18760000, name: 'Impact Hit', category: 'Passive', base: 14, icon: 'ICON_CH_SKILL_Passive_006' },
    { id: 18770000, name: 'Raging Spell', category: 'Passive', base: 13, icon: 'ICON_CH_SKILL_Passive_007' },
    { id: 18780000, name: "Earth's Promise", category: 'Passive', base: 12, icon: 'ICON_CH_SKILL_Passive_008' },
    { id: 18790000, name: 'Survival Willpower', category: 'Passive', base: 12, icon: 'ICON_CH_SKILL_Passive_009' },
    { id: 18800000, name: "Wind's Promise", category: 'Passive', base: 13, icon: 'ICON_CH_SKILL_Passive_010' },
    { id: 18330000, name: "Marchutan's Wrath", category: 'Stigma', base: 20, icon: 'ICON_CH_SKILL_010' },
    { id: 18190000, name: 'Undefeated Mantra', category: 'Stigma', base: 18, icon: 'ICON_CH_SKILL_011' }
  ],
  Brawler: [
    { id: 19010000, name: 'Flurry', category: 'Active', base: 15, icon: 'ICON_GT_SKILL_001' },
    { id: 19020000, name: 'Torrent', category: 'Active', base: 14, icon: 'ICON_GT_SKILL_002' },
    { id: 19030000, name: 'Beatdown', category: 'Active', base: 14, icon: 'ICON_GT_SKILL_003' },
    { id: 19040000, name: 'Roundhouse', category: 'Active', base: 13, icon: 'ICON_GT_SKILL_004' },
    { id: 19050000, name: 'Cross Hook', category: 'Active', base: 13, icon: 'ICON_GT_SKILL_005' },
    { id: 19060000, name: 'Haymaker', category: 'Active', base: 14, icon: 'ICON_GT_SKILL_006' },
    { id: 19070000, name: 'Whirlwind', category: 'Active', base: 13, icon: 'ICON_GT_SKILL_007' },
    { id: 19090000, name: 'Ground Smash', category: 'Active', base: 13, icon: 'ICON_GT_SKILL_008' },
    { id: 19110000, name: 'Relentless Kick', category: 'Active', base: 13, icon: 'ICON_GT_SKILL_009' },
    { id: 19160000, name: 'Ascending Blow', category: 'Active', base: 12, icon: 'ICON_GT_SKILL_010' },
    { id: 19200000, name: 'Exploding Fist', category: 'Active', base: 14, icon: 'ICON_GT_SKILL_011' },
    { id: 19250000, name: 'Typhoon Flurry', category: 'Active', base: 14, icon: 'ICON_GT_SKILL_012' },
    { id: 19710000, name: 'Hold the Line', category: 'Passive', base: 13, icon: 'ICON_GT_SKILL_Passive_001' },
    { id: 19720000, name: 'Shatter Frontline', category: 'Passive', base: 14, icon: 'ICON_GT_SKILL_Passive_002' },
    { id: 19730000, name: 'Mental Conversion', category: 'Passive', base: 12, icon: 'ICON_GT_SKILL_Passive_003' },
    { id: 19740000, name: 'Dominance', category: 'Passive', base: 14, icon: 'ICON_GT_SKILL_Passive_004' },
    { id: 19750000, name: 'Rampage Boost', category: 'Passive', base: 14, icon: 'ICON_GT_SKILL_Passive_005' },
    { id: 19760000, name: 'Impact Hit', category: 'Passive', base: 14, icon: 'ICON_GT_SKILL_Passive_006' },
    { id: 19770000, name: 'Massive Rage', category: 'Passive', base: 13, icon: 'ICON_GT_SKILL_Passive_007' },
    { id: 19780000, name: 'Impact Blow', category: 'Passive', base: 13, icon: 'ICON_GT_SKILL_Passive_008' },
    { id: 19790000, name: 'Revitalization Contract', category: 'Passive', base: 11, icon: 'ICON_GT_SKILL_Passive_009' },
    { id: 19800000, name: 'Lightweight', category: 'Passive', base: 12, icon: 'ICON_GT_SKILL_Passive_010' },
    { id: 19360000, name: 'Unstoppable', category: 'Stigma', base: 20, icon: 'ICON_GT_SKILL_010' },
    { id: 19370000, name: 'Full Force', category: 'Stigma', base: 18, icon: 'ICON_GT_SKILL_011' }
  ]
};

const KNOWN_STIGMA_NAMES = new Set(
  Object.values(CLASS_DEFAULT_SKILLS)
    .flat()
    .filter((s) => s.category === 'Stigma')
    .map((s) => s.name.toLowerCase())
);

function getArcanaMaxSkillRolls(rarity) {
  const key = strictRarity(rarity).key;
  return ARCANA_MAX_ROLLS_BY_RARITY[key] || 4;
}

function canonicalLordStat(rawName) {
  const s = String(rawName || '').trim().toLowerCase();
  if (!s) return '';
  if (s.includes('siel') || s.startsWith('time') || s.startsWith('zeit')) return 'Time [Siel]';
  if (s.includes('israphel') || s.startsWith('space') || s.startsWith('raum')) return 'Space [Israphel]';
  if (s.includes('yustiel') || s.startsWith('life') || s.startsWith('leben')) return 'Life [Yustiel]';
  if (s.includes('marchutan') || s.startsWith('destiny') || s.startsWith('schicksal')) return 'Destiny [Marchutan]';
  if (s.includes('vaizel') || s.startsWith('freedom') || s.startsWith('freiheit')) return 'Freedom [Vaizel]';
  if (s.includes('triniel') || s.startsWith('death') || s === 'tod' || s.startsWith('tod [')) return 'Death [Triniel]';
  if (s.includes('nezekan') || s.startsWith('justice') || s.startsWith('gerechtigkeit')) return 'Justice [Nezekan]';
  if (s.includes('zikel') || s.startsWith('destruction') || s.startsWith('zerstörung') || s.startsWith('zerstoerung')) return 'Destruction [Zikel]';
  if (s.includes('kaisinel') || s.startsWith('illusion')) return 'Illusion [Kaisinel]';
  if (s.includes('lumiel') || s.startsWith('wisdom') || s.startsWith('weisheit')) return 'Wisdom [Lumiel]';
  return '';
}

function isEmpyreanLordStatName(rawName) {
  return Boolean(canonicalLordStat(rawName));
}

function isStigmaOrDpSkill(sk, importedChar = null) {
  if (!sk) return true;
  const cat = String(sk.category || '').trim().toLowerCase();
  if (cat === 'stigma' || cat === 'dp' || cat.includes('stigma')) return true;
  const lowName = String(sk.name || '').trim().toLowerCase();
  if (!lowName) return true;
  const importedStigmas = Array.isArray(importedChar?.stigmaSkills) ? importedChar.stigmaSkills : [];
  if (importedStigmas.some((st) => String(st?.name || '').trim().toLowerCase() === lowName)) return true;
  // When using synthetic/draft skill lists without explicit live PlayNC category, guard known Stigma names
  if (!importedChar && KNOWN_STIGMA_NAMES.has(lowName)) return true;
  return false;
}

function sortSkillsDeterministically(list) {
  return [...list].sort((a, b) => {
    const na = Number(a?.id);
    const nb = Number(b?.id);
    const aNum = Number.isFinite(na) && na > 0;
    const bNum = Number.isFinite(nb) && nb > 0;
    if (aNum && bNum && na !== nb) return na - nb;
    return 0;
  });
}

function partitionByCuratedAndFallback(items, poolANames, poolAIds, poolBNames, poolBIds, targetACount) {
  const setANames = new Set((poolANames || []).map((n) => n.toLowerCase()));
  const setAIds = new Set((poolAIds || []).map(Number));
  const setBNames = new Set((poolBNames || []).map((n) => n.toLowerCase()));
  const setBIds = new Set((poolBIds || []).map(Number));

  const poolA = [];
  const poolB = [];
  const unmatched = [];
  const seen = new Set();

  for (const sk of sortSkillsDeterministically(items)) {
    const low = String(sk?.name || '').trim().toLowerCase();
    if (!low || seen.has(low)) continue;
    seen.add(low);
    const numId = Number(sk?.id || 0);
    if (setANames.has(low) || (numId > 0 && setAIds.has(numId))) {
      poolA.push(sk);
    } else if (setBNames.has(low) || (numId > 0 && setBIds.has(numId))) {
      poolB.push(sk);
    } else {
      unmatched.push(sk);
    }
  }

  const desiredA = Math.min(targetACount, Math.ceil((poolA.length + poolB.length + unmatched.length) / 2));
  for (const sk of unmatched) {
    if (poolA.length < desiredA) poolA.push(sk);
    else poolB.push(sk);
  }

  return { poolA, poolB };
}

// Compute exact in-game Arcana skill pool for any of the 6 slots (strictly excludes Stigma/DP skills!)
function getArcanaSlotSkillPool(slotKey, className, skills, importedChar = null) {
  const src = Array.isArray(skills) && skills.length > 0 ? skills : buildDefaultSkillsList(className);
  const regular = src.filter((sk) => !isStigmaOrDpSkill(sk, importedChar));

  const actives = regular.filter((sk) => String(sk.category || 'Active').toLowerCase() !== 'passive');
  const passives = regular.filter((sk) => String(sk.category || '').toLowerCase() === 'passive');

  const curated = CLASS_ARCANA_POOLS[className] || {};
  const activeSplit = partitionByCuratedAndFallback(
    actives,
    curated.parchment,
    curated.parchmentIds,
    curated.compass,
    curated.compassIds,
    6
  );
  const passiveSplit = partitionByCuratedAndFallback(
    passives,
    curated.bell,
    curated.bellIds,
    curated.mirror,
    curated.mirrorIds,
    5
  );

  switch (slotKey) {
    case 'Chalice':
      return [...activeSplit.poolA, ...activeSplit.poolB, ...passiveSplit.poolA, ...passiveSplit.poolB];
    case 'Parchment':
      return activeSplit.poolA;
    case 'Compass':
      return activeSplit.poolB;
    case 'Bell':
      return passiveSplit.poolA;
    case 'Mirror':
      return passiveSplit.poolB;
    case 'Scales':
      return [...activeSplit.poolA, ...activeSplit.poolB, ...passiveSplit.poolA, ...passiveSplit.poolB];
    default:
      return regular;
  }
}

function getArcanaPoolBadgeText(meta, poolCount, t) {
  if (meta.poolType === 'all') {
    return `${t(meta.poolBadgeDe, meta.poolBadgeEn)} (${poolCount})`;
  }
  if (meta.poolType === 'scalesHybrid') {
    return `${t(meta.poolBadgeDe, meta.poolBadgeEn)} (${poolCount})`;
  }
  return `${t(meta.poolBadgeDe, meta.poolBadgeEn)} (${poolCount})`;
}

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

function esc(val) {
  return String(val ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function cdnSkillIcon(iconName) {
  if (!iconName) return '';
  if (iconName.startsWith('http')) return iconName;
  return `https://assets.playnccdn.com/static-aion2-gamedata/resources/${iconName}.png`;
}

async function fetchJson(url, opts) {
  const res = await fetch(url, opts);
  const txt = await res.text();
  const data = txt ? JSON.parse(txt) : null;
  if (!res.ok) throw new Error(data?.error || data?.message || `HTTP ${res.status}`);
  return data;
}

// Word-boundary safe trim (never slices mid-word and never appends "...")
function trimWordSafe(str, maxLen = 15) {
  const s = String(str || '').replace(/\s+/g, ' ').trim();
  if (s.length <= maxLen) return s;
  const cut = s.slice(0, maxLen);
  const sp = cut.lastIndexOf(' ');
  return sp >= Math.floor(maxLen * 0.45) ? cut.slice(0, sp).trim() : cut.trim();
}

const PB_DAEV_SHORT_STATS = [
  [/pvp-angriff|pvp\s*attack(?:\s*power)?/i, 'PVP-ANGR.', 'PVP ATK'],
  [/pvp-vert|pvp\s*defense/i, 'PVP-VERT.', 'PVP DEF'],
  [/pve-angriff|pve\s*attack(?:\s*power)?/i, 'PVE-ANGR.', 'PVE ATK'],
  [/pve-vert|pve\s*defense/i, 'PVE-VERT.', 'PVE DEF'],
  [/krit.*resist|crit(?:ical)?\s*(?:hit\s*)?resist/i, 'KRIT-RES.', 'CRIT RES'],
  [/krit.*schaden|crit(?:ical)?\s*damage(?:\s*boost)?/i, 'KRIT-SCH.', 'CRIT DMG'],
  [/krit.*treffer|krit.*rate|^krit$|crit(?:ical)?\s*(?:hit|rate)/i, 'KRIT', 'CRIT'],
  [/boss-schaden|boss\s*damage(?:\s*boost)?/i, 'BOSS-SCH.', 'BOSS DMG'],
  [/waffenschaden|weapon\s*damage(?:\s*boost)?/i, 'WAFF.-SCH.', 'WPN DMG'],
  [/schadenstoleranz|schadensred|damage\s*tolerance|damage\s*reduction/i, 'SCH.-RES.', 'DMG RES'],
  [/schadensverst|schadensbonus|damage\s*boost/i, 'SCHADEN+', 'DMG+'],
  [/kampftempo|angriffstempo|combat\s*speed|attack\s*speed/i, 'TEMPO', 'SPD'],
  [/wirkgeschwindigkeit|zaubertempo|cast(?:ing)?\s*speed/i, 'ZAUB.-TMP', 'CAST SPD'],
  [/bewegungstempo|move(?:ment)?\s*speed/i, 'BEW.-TMP', 'MOVE SPD'],
  [/abklingzeit|cooldown/i, 'ABKL.', 'CD'],
  [/mehrfachtreffer|multi-?hit(?:\s*chance)?/i, 'MEHRFACH', 'MULTI-HIT'],
  [/magieresist|magic\s*resist(?:ance)?/i, 'M.RES.', 'M.RES'],
  [/magieverst|magic\s*boost/i, 'M.VERST.', 'M.BOOST'],
  [/magieangriff|magic\s*attack/i, 'M.ANGR.', 'M.ATK'],
  [/magiepräz|magic\s*acc/i, 'M.PRÄZ.', 'M.ACC'],
  [/angriffskraft|angriffsbonus|^angriff$|attack\s*(?:power|bonus)?/i, 'ANGRIFF', 'ATK'],
  [/präzision|genauigkeit|accuracy/i, 'PRÄZ.', 'ACC'],
  [/verteidigung|abwehr|defense/i, 'VERTEID.', 'DEF'],
  [/ausweichen|evasion/i, 'AUSW.', 'EVA'],
  [/parieren|parry/i, 'PARIEREN', 'PARRY'],
  [/block/i, 'BLOCK', 'BLOCK'],
  [/tp-regen|lp-regen|hp\s*regen/i, 'LP-REG.', 'HP REG'],
  [/mp-regen|mp\s*regen/i, 'MP-REG.', 'MP REG'],
  [/lebenspunkte|max\.?\s*tp|^tp$|^lp$|max\.?\s*hp|^hp$/i, 'LP', 'HP'],
  [/max\.?\s*mp|^mp$|mana/i, 'MP', 'MP'],
  [/ausdauer|stamina/i, 'AUSD.', 'STAM'],
  [/heilung|heal(?:ing)?/i, 'HEIL.', 'HEAL'],
  [/durchschlag|penetrat/i, 'DURCH.', 'PEN']
];

function abbreviatePbStat(rawStat, maxLen = 11, isEn = false) {
  const clean = String(rawStat || '').replace(/\s+/g, ' ').trim();
  if (!clean) return '';
  for (const [rx, labelDe, labelEn] of PB_DAEV_SHORT_STATS) {
    if (rx.test(clean)) return isEn ? labelEn : labelDe;
  }
  const stripped = clean
    .replace(/\b(bonus|increase|erhöhung|power|kraft|rate|chance)\b/gi, '')
    .replace(/\s+/g, ' ')
    .trim();
  return trimWordSafe(stripped || clean, maxLen);
}

// Parse crisp 2-line inside-node labels for In-Game Daevanion Tiles (never overflows, never uses "...")
function formatNodeCaption(node, boardTitle = '', isEn = false) {
  const eff = Array.isArray(node?.effects) && node.effects.length > 0 ? String(node.effects[0]).trim() : '';
  const typeStr = String(node?.type || '');
  const isStart = /start|origin|center/i.test(typeStr) || /\bstart\b/i.test(String(node?.name || ''));
  const isSkill = /skill|core|keystone/i.test(typeStr) || /lv\.?\s*\+/i.test(eff);

  if (isStart) {
    const cleanBoard = String(boardTitle || node?.name || 'Start')
      .replace(/empyrean\s*lord\s*/gi, '')
      .replace(/\(.*?\)/g, '')
      .replace(/\b(start|origin|core|node|board)\b/gi, '')
      .replace(/\s*[-–—:]\s*/g, ' ')
      .replace(/\s+/g, ' ')
      .trim();
    const label = trimWordSafe(cleanBoard || 'Start', 12);
    return {
      text: label,
      line1: label,
      line2: label.toLowerCase() === 'start' ? '' : 'START',
      isSkill: false
    };
  }

  const m = eff.match(/^(.+?)\s*(?:Lv\.?\s*)?([+\-]\s*[\d.,]+%?)$/i);
  if (m) {
    const rawStat = m[1].replace(/\s*Lv\.?$/i, '').replace(/\s+/g, ' ').trim();
    const val = m[2].replace(/\s+/g, '');
    if (isSkill) {
      const skillLabel = trimWordSafe(rawStat, 15);
      return {
        text: `${skillLabel} ${val}`,
        line1: skillLabel,
        line2: val,
        isSkill: true
      };
    }
    const shortStat = abbreviatePbStat(rawStat, 11, isEn);
    const keyLabel = trimWordSafe(rawStat, 14);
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
    const cleanEff = trimWordSafe(eff.replace(/\s*[-–—]\s*/g, ' '), 13);
    return { text: cleanEff, line1: cleanEff, line2: '', isSkill };
  }

  const nm = String(node?.name || '')
    .replace(/empyrean\s*lord\s*/gi, '')
    .replace(/\b(empyrean|minor|major|node)\b/gi, '')
    .replace(/\s*[-–—:]\s*/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
  const cleanNm = trimWordSafe(nm || 'Node', 12);
  return { text: cleanNm, line1: cleanNm, line2: '', isSkill };
}

function getValidDaevanionIconUrl(node) {
  const raw = String(node?.iconUrl || '').trim();
  if (!raw || /UT_FWindow_Daevanion_Node_/i.test(raw)) {
    return '';
  }
  return /^https?:\/\/[^/]*playnccdn\.com\//i.test(raw) ? raw : '';
}

function renderPbRuneSvg(node, tier, isOn, nr, size = 30) {
  const isStart = tier === 'start';
  const isHeroic = nr.key === 'heroic';
  const isUnique = nr.key === 'unique';
  const isSpecialOrRare = nr.key === 'special' || nr.key === 'rare';
  const c = isOn
    ? (isStart ? '#fde047' : isHeroic ? '#fb923c' : isUnique ? '#60a5fa' : isSpecialOrRare ? '#34d399' : '#e2e8f0')
    : '#64748b';
  const glow = isOn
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

function hasValidIconUrl(url) {
  return Boolean(url && String(url).trim() && !/UT_FWindow_Daevanion_Node_/i.test(String(url)));
}

function normalizePbSkillKey(raw) {
  return String(raw || '')
    .toLowerCase()
    .replace(/\s*(?:lv\.?|stufe)\s*[+\-]?\s*\d+.*$/i, '')
    .replace(/\s*[+\-]\s*\d+\s*$/i, '')
    .replace(/[^a-z0-9äöüß]+/gi, ' ')
    .trim();
}

function buildPbSkillIconLookup() {
  const map = new Map();
  const add = (name, url) => {
    if (!hasValidIconUrl(url)) return;
    const key = normalizePbSkillKey(name);
    if (key && !map.has(key)) map.set(key, String(url).trim());
  };
  const ch = ui.importedChar;
  const pools = [
    ...(Array.isArray(ui.skills) ? ui.skills : []),
    ...(Array.isArray(ch?.skills) ? ch.skills : []),
    ...(Array.isArray(ch?.activeSkills) ? ch.activeSkills : []),
    ...(Array.isArray(ch?.passiveSkills) ? ch.passiveSkills : []),
    ...(Array.isArray(ch?.stigmas) ? ch.stigmas : [])
  ];
  for (const sk of pools) {
    if (!sk) continue;
    const url = hasValidIconUrl(sk.iconUrl) ? sk.iconUrl : (sk.icon ? cdnSkillIcon(sk.icon) : '');
    add(sk.name || sk.skillName, url);
    if (sk.nameEn) add(sk.nameEn, url);
    if (sk.nameDe) add(sk.nameDe, url);
  }
  return map;
}

function lookupPbSkillIcon(skillLookup, rawName) {
  if (!skillLookup || skillLookup.size === 0 || !rawName) return '';
  const key = normalizePbSkillKey(rawName);
  if (!key) return '';
  if (skillLookup.has(key)) return skillLookup.get(key);
  for (const [k, url] of skillLookup.entries()) {
    if (k.length >= 4 && (key.includes(k) || k.includes(key))) return url;
  }
  return '';
}

function resolvePbDaevanionSkillIcon(node, skillLookup) {
  const direct = getValidDaevanionIconUrl(node);
  if (direct && /skill|sk_|ability/i.test(direct)) return direct;
  const cands = [];
  if (Array.isArray(node?.effects)) {
    for (const ef of node.effects) cands.push(ef);
  }
  if (node?.name) cands.push(node.name);
  for (const c of cands) {
    const found = lookupPbSkillIcon(skillLookup, c);
    if (found) return found;
  }
  return direct || '';
}

function renderDaevanionNodeGlyph(node, isOn, nr, size = 24) {
  const iconUrl = resolvePbDaevanionSkillIcon(node, buildPbSkillIconLookup());
  const tier = node?._isStart || /\bstart\b/i.test(String(node?.type || node?.name || '')) ? 'start' : 'minor';
  const fallbackSvg = renderPbRuneSvg(node, tier, isOn, nr, size);
  if (iconUrl) {
    return `<img src="${esc(iconUrl)}" referrerpolicy="no-referrer" alt="" style="width:${size}px;height:${size}px;object-fit:cover;border-radius:5px;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline-flex';"/><span style="display:none">${fallbackSvg}</span>`;
  }
  return fallbackSvg;
}

// Build an authentic 15x15 template board if live PlayNC board isn't available
function buildTemplateBoard(boardId, className, skills) {
  const meta = EMPYREAN_BOARDS.find((b) => b.id === Number(boardId)) || EMPYREAN_BOARDS[0];
  const primarySkills = (skills || []).filter((s) => s.category !== 'Stigma').slice(0, 6);
  const sAt = (i) => primarySkills[i % Math.max(1, primarySkills.length)] || { name: 'Rending Blow', iconUrl: '' };
  const nodes = [];
  let nodeId = boardId * 1000 + 1;

  for (let r = 1; r <= 15; r++) {
    for (let c = 1; c <= 15; c++) {
      const dr = Math.abs(r - 8);
      const dc = Math.abs(c - 8);
      const dist = dr + dc;
      const onAxis = dr === 0 || dc === 0 || dr === dc;
      const inRing = (dist <= 9 && (dist % 2 === 0 || onAxis));
      if (!inRing) continue;

      let grade = 'Common';
      let type = 'Stat';
      let name = `${meta.name} Minor Node`;
      let effects = ['Attack Power +12'];
      let iconUrl = '';
      let open = dist <= 4;

      if (r === 8 && c === 8) {
        const sk = sAt(0);
        grade = 'Heroic';
        type = 'Core';
        name = `${meta.name} Empyrean Core`;
        effects = [`${sk.name} +2`, 'Attack Power +85'];
        iconUrl = sk.iconUrl || '';
        open = true;
      } else if ((dr === 4 && dc === 0) || (dr === 0 && dc === 4) || (dr === 4 && dc === 4)) {
        const sk = sAt((r + c) % 4);
        grade = 'Heroic';
        type = 'Skill';
        name = `${sk.name} Keystone`;
        effects = [`${sk.name} +1`, 'Boss Damage +2.5%'];
        iconUrl = sk.iconUrl || '';
        open = dr === 0 || dc === 0;
      } else if ((dr === 6 && dc === 0) || (dr === 0 && dc === 6) || (dr === 2 && dc === 2)) {
        const sk = sAt((r * 3 + c) % 5);
        grade = 'Unique';
        type = 'Skill';
        name = `${sk.name} Node`;
        effects = [`${sk.name} +1`, 'Critical Hit +35'];
        iconUrl = sk.iconUrl || '';
        open = dist <= 4;
      } else if (dist === 6 || dist === 8) {
        grade = 'Special';
        type = 'Stat';
        name = `${meta.name} Precision Node`;
        effects = [(r + c) % 2 === 0 ? 'Critical Hit +22' : 'Accuracy +30', 'Max HP +180'];
        open = false;
      } else {
        grade = 'Rare';
        type = 'Stat';
        effects = [(r + c) % 3 === 0 ? 'Defense +30' : (r + c) % 3 === 1 ? 'Attack Power +16' : 'Crit Resist +5'];
      }

      nodes.push({
        nodeId: nodeId++,
        boardId: Number(boardId),
        row: r,
        col: c,
        grade,
        type,
        name,
        iconUrl,
        open,
        effects
      });
    }
  }
  return {
    boardId: Number(boardId),
    boardName: `${meta.name} (${className})`,
    nodes,
    openStatEffects: [],
    openSkillEffects: []
  };
}

function parseNumericStatValue(rawVal) {
  const s = String(rawVal ?? '').trim();
  const isPct = s.includes('%');
  const num = parseFloat(s.replace(/[^0-9.\-]/g, ''));
  return {
    value: Number.isFinite(num) ? num : 0,
    unit: isPct ? '%' : ''
  };
}

function parseStatTextLine(line) {
  const txt = String(line || '').trim();
  if (!txt) return null;
  const m = txt.match(/^(.+?)\s*([+\-]?\s*[\d.,]+)(%?)$/);
  if (m) {
    const val = parseFloat(m[2].replace(/\s+/g, '').replace(',', '.'));
    return {
      name: m[1].trim(),
      value: Number.isFinite(val) ? val : 0,
      extra: 0,
      unit: m[3] || ''
    };
  }
  return { name: txt, value: 0, extra: 0, unit: '' };
}

function normalizeArcanaSlotFromPlayNc(found, slot) {
  const rolledStats = [];
  const seenKeys = new Set();

  for (const ms of (found?.mainStats || [])) {
    if (!ms?.name) continue;
    const baseParsed = parseNumericStatValue(ms.value);
    const extraParsed = parseNumericStatValue(ms.extra);
    const totalVal = Math.round((baseParsed.value + extraParsed.value) * 10) / 10;
    const unit = baseParsed.unit || extraParsed.unit || '';
    const key = `${ms.name.toLowerCase()}|${totalVal}|${unit}`;
    if (!seenKeys.has(key)) {
      seenKeys.add(key);
      rolledStats.push({
        name: ms.name,
        value: baseParsed.value,
        extra: extraParsed.value,
        unit,
        isMain: true
      });
    }
  }

  for (const ss of (found?.subStats || [])) {
    if (!ss?.name) continue;
    const parsed = parseNumericStatValue(ss.value);
    const key = `${ss.name.toLowerCase()}|${parsed.value}|${parsed.unit}`;
    if (!seenKeys.has(key)) {
      seenKeys.add(key);
      rolledStats.push({
        name: ss.name,
        value: parsed.value,
        extra: 0,
        unit: parsed.unit,
        isMain: false
      });
    }
  }

  if (rolledStats.length === 0 && Array.isArray(found?.bonusStats)) {
    for (const line of found.bonusStats) {
      const parsed = parseStatTextLine(line);
      if (parsed) rolledStats.push({ ...parsed, isMain: false });
    }
  }

  if (rolledStats.length === 0 && slot?.defaultStat) {
    rolledStats.push({ ...slot.defaultStat, isMain: true });
  }

  return {
    slotPos: slot.pos,
    slotKey: slot.key,
    itemName: found?.itemName || '',
    iconUrl: found?.iconUrl || '',
    enchantLevel: Number(found?.enchantLevel || 0),
    exceedLevel: Number(found?.exceedLevel || 0),
    itemLevel: Number(found?.itemLevel || found?.baseItemLevel || 0),
    soulBindRate: Number(found?.soulBindRate || 0),
    setName: found?.setName || '',
    setBonuses: Array.isArray(found?.setBonuses) ? [...found.setBonuses] : [],
    rarity: strictRarity(found?.rarity || 'Unique').label,
    rolledStats,
    subSkills: (found?.subSkills || []).map((ss) => ({
      skillId: Number(ss.skillId || 0),
      skillName: ss.skillName || '',
      bonusLevel: Math.max(1, Math.min(5, Number(ss.bonusLevel || 1))),
      iconUrl: ss.iconUrl || ''
    })).filter((ss) => ss.skillName)
  };
}

function normalizeArcanaFromSaved(parsed, meta) {
  const defaultRolled = meta.defaultSecondStat
    ? [{ ...meta.defaultStat, isMain: true }, { ...meta.defaultSecondStat, isMain: true }]
    : [{ ...meta.defaultStat, isMain: true }];

  if (!parsed || typeof parsed !== 'object') {
    return {
      slotPos: meta.pos,
      slotKey: meta.key,
      itemName: '',
      iconUrl: '',
      enchantLevel: 5,
      exceedLevel: 0,
      itemLevel: 90,
      soulBindRate: 100,
      setName: 'Punishing Overture',
      setBonuses: [],
      rarity: 'Unique',
      rolledStats: defaultRolled,
      subSkills: []
    };
  }
  let rolledStats = Array.isArray(parsed.rolledStats) ? parsed.rolledStats.map((st) => ({
    name: String(st?.name || ''),
    value: Number(st?.value || 0),
    extra: Number(st?.extra || 0),
    unit: st?.unit === '%' ? '%' : '',
    isMain: Boolean(st?.isMain)
  })).filter((st) => st.name) : [];

  if (rolledStats.length === 0 && parsed.empyreanStat) {
    const p = parseStatTextLine(parsed.empyreanStat);
    if (p) rolledStats = [{ ...p, isMain: true }];
  }
  if (rolledStats.length === 0 && meta.defaultStat) {
    rolledStats = defaultRolled;
  }

  return {
    slotPos: meta.pos,
    slotKey: meta.key,
    itemName: parsed.itemName || '',
    iconUrl: parsed.iconUrl || '',
    enchantLevel: Number(parsed.enchantLevel || 0),
    exceedLevel: Number(parsed.exceedLevel || 0),
    itemLevel: Number(parsed.itemLevel || 0),
    soulBindRate: Number(parsed.soulBindRate || 0),
    setName: parsed.setName ?? 'Punishing Overture',
    setBonuses: Array.isArray(parsed.setBonuses) ? [...parsed.setBonuses] : [],
    rarity: strictRarity(parsed.rarity || 'Unique').label,
    rolledStats,
    subSkills: Array.isArray(parsed.subSkills) ? parsed.subSkills.map((ss) => ({
      skillId: Number(ss?.skillId || 0),
      skillName: String(ss?.skillName || ''),
      bonusLevel: Math.max(1, Math.min(5, Number(ss?.bonusLevel || 1))),
      iconUrl: ss?.iconUrl || ''
    })).filter((ss) => ss.skillName) : []
  };
}

function defaultArcanasForClass(className, skills) {
  const secondSet = 'Magic Armor';
  return ARCANA_SLOTS.map((slot, i) => {
    const pool = getArcanaSlotSkillPool(slot.key, className, skills, ui.importedChar);
    const pick1 = pool[0];
    const pick2 = pool[1];
    const rolledStats = slot.defaultSecondStat
      ? [{ ...slot.defaultStat, isMain: true }, { ...slot.defaultSecondStat, isMain: true }]
      : [{ ...slot.defaultStat, isMain: true }];
    const subSkills = [];
    if (pick1?.name) {
      subSkills.push({ skillName: pick1.name, bonusLevel: i < 2 ? 3 : 2, iconUrl: pick1.iconUrl || '' });
    }
    if (pick2?.name && pick2.name.toLowerCase() !== pick1?.name?.toLowerCase()) {
      subSkills.push({ skillName: pick2.name, bonusLevel: 2, iconUrl: pick2.iconUrl || '' });
    }
    return {
      slotPos: slot.pos,
      slotKey: slot.key,
      itemName: `${slot.labelEn} of ${i < 4 ? 'Punishment' : 'Magic'}`,
      iconUrl: '',
      enchantLevel: 5,
      exceedLevel: 0,
      itemLevel: i < 4 ? 90 : 80,
      soulBindRate: 100,
      setName: i < 4 ? 'Punishing Overture' : secondSet,
      setBonuses: [],
      rarity: i < 2 ? 'Heroic' : 'Unique',
      rolledStats,
      subSkills
    };
  });
}

function buildDefaultSkillsList(className) {
  const list = CLASS_DEFAULT_SKILLS[className] || CLASS_DEFAULT_SKILLS.Gladiator;
  return list.map((s, idx) => ({
    id: s.id || `${className}-${idx}`,
    name: s.name,
    category: s.category,
    skillLevel: s.base,
    equipped: true,
    iconUrl: cdnSkillIcon(s.icon)
  }));
}

const SPECIALTY_ROMAN = ['I', 'II', 'III', 'IV', 'V'];
const DEFAULT_SPEC_UNLOCK_LEVELS = [8, 8, 12, 16, 20];
const PB_SPEC_STORAGE_KEY = 'aetherlog.prebuilder.activeSpecialties.v1';
const BOARD_MEM_CACHE = new Map();

function readStoredSpecialtiesMap() {
  try {
    const raw = localStorage.getItem(PB_SPEC_STORAGE_KEY);
    const parsed = raw ? JSON.parse(raw) : null;
    return parsed && typeof parsed === 'object' ? parsed : {};
  } catch {
    return {};
  }
}

function writeStoredSpecialtiesMap(map) {
  try {
    localStorage.setItem(PB_SPEC_STORAGE_KEY, JSON.stringify(map || {}));
  } catch {}
}

function getSpecialtyContextKey() {
  if (ui.selectedDraftId) return `draft:${ui.selectedDraftId}`;
  if (ui.importedChar?.id) return `char:${String(ui.importedChar.region || 'eu').toLowerCase()}:${ui.importedChar.serverId || 0}:${ui.importedChar.id}`;
  return `class:${ui.className || 'Gladiator'}`;
}

function loadLocalSpecialtiesForContext(key = getSpecialtyContextKey()) {
  const all = readStoredSpecialtiesMap();
  const entry = all[key];
  if (!entry || typeof entry !== 'object') return {};
  const out = {};
  for (const [k, arr] of Object.entries(entry)) {
    if (Array.isArray(arr)) {
      out[k] = arr.map(Number).filter((n) => Number.isFinite(n) && n >= 1 && n <= 5).slice(0, 3);
    }
  }
  return out;
}

function persistLocalSpecialtiesForContext(key = getSpecialtyContextKey()) {
  const all = readStoredSpecialtiesMap();
  all[key] = ui.skillSpecialties || {};
  writeStoredSpecialtiesMap(all);
}

function getActiveSkillSpecKey(sk) {
  const numId = Number(sk?.id || 0);
  if (Number.isFinite(numId) && numId > 0) return String(numId);
  return String(sk?.name || '').trim().toLowerCase();
}

function getUnlockedActiveSpecialtyPickCap(effectiveLevel) {
  const lv = Number(effectiveLevel || 0);
  if (lv >= 20) return 3;
  if (lv >= 12) return 2;
  if (lv >= 8) return 1;
  return 0;
}

// Strictly ONLY for Active Skills — NEVER for Passive Skills, Stigmas, or Soul Bindings!
function normalizePbActiveSkillSpecialties(sk, effectiveLvl, t) {
  if (!sk || String(sk.category || '') !== 'Active') return null;
  const lv = Math.max(1, Number(effectiveLvl || sk.skillLevel || 1));
  const maxPicks = getUnlockedActiveSpecialtyPickCap(lv);
  const rawList = Array.isArray(sk.specialties) ? sk.specialties.filter((x) => x && typeof x === 'object') : [];
  const bySlot = new Map();
  const zeroBased = rawList.length > 0 && rawList.some((x) => Number(x.slotIndex) === 0) && !rawList.some((x) => Number(x.slotIndex) === 5);

  rawList.forEach((item, idx) => {
    let slotNum = null;
    const rawIdx = Number(item.slotIndex);
    if (Number.isFinite(rawIdx)) {
      const candidate = zeroBased ? rawIdx + 1 : rawIdx;
      if (candidate >= 1 && candidate <= 5) slotNum = Math.round(candidate);
    }
    if (slotNum === null && idx < 5) slotNum = idx + 1;
    if (slotNum !== null && !bySlot.has(slotNum)) bySlot.set(slotNum, item);
  });

  const specKeyId = getActiveSkillSpecKey(sk);
  const specKeyName = String(sk.name || '').trim().toLowerCase();
  const savedPicks = ui.skillSpecialties[specKeyId]
    ?? ui.skillSpecialties[specKeyName]
    ?? ui.skillSpecialties[String(sk.name || '')]
    ?? null;
  const savedSet = Array.isArray(savedPicks) ? new Set(savedPicks.map(Number)) : null;

  const slots = [];
  for (let i = 1; i <= 5; i++) {
    const raw = bySlot.get(i);
    const parsedUnlock = Number(raw?.unlockLevel);
    const unlockLevel = Number.isFinite(parsedUnlock) && parsedUnlock > 0 ? Math.round(parsedUnlock) : DEFAULT_SPEC_UNLOCK_LEVELS[i - 1];
    const selected = savedSet ? savedSet.has(i) : Boolean(raw?.selected);
    const unlocked = lv >= unlockLevel || selected;
    const roman = SPECIALTY_ROMAN[i - 1];
    const name = String(raw?.name || '').trim() || t(`Spezialität ${roman}`, `Specialty ${roman}`);
    const description = String(raw?.description || '').trim() || (
      unlocked
        ? t(`Freigeschaltet ab Skill-Stufe ${unlockLevel} (effektiv Lv.${lv})`, `Unlocked at Skill Lv.${unlockLevel} (effective Lv.${lv})`)
        : t(`Wird auf Skill-Stufe ${unlockLevel} freigeschaltet (effektiv Lv.${lv})`, `Unlocks at Skill Lv.${unlockLevel} (effective Lv.${lv})`)
    );
    const iconUrl = String(raw?.iconUrl ?? raw?.icon ?? '').trim();
    slots.push({
      slotIndex: i,
      roman,
      name,
      description,
      unlockLevel,
      unlocked,
      selected: selected && unlocked,
      iconUrl
    });
  }

  // Enforce max 3 selected (and never more than unlocked pick cap unless imported)
  const selectedSlots = slots.filter((s) => s.selected).map((s) => s.slotIndex);
  return {
    slots,
    maxPicks,
    selectedSlots,
    selectedCount: selectedSlots.length
  };
}

const ui = {
  initialized: false,
  lastLangRev: -1,
  lastLang: '',
  activeTab: 'daevanion', // daevanion | skills | arcanas | meta
  className: 'Gladiator',
  level: 45,
  mode: 'pve',
  importedCharName: '',
  importedChar: null,
  previewTitleName: '',
  syncingChar: false,
  // Skills & Active-Skill Specialties state (ONLY Active Skills!)
  skills: [],
  skillSpecialties: {}, // { [skillKey]: number[] (1..5, max 3) }
  expandedSpecSkills: new Set(),
  specSaving: false,
  skillFilter: 'all',
  skillQuery: '',
  // Daevanion Constellation state
  activeBoardId: 11,
  boardLoading: false,
  boardZoom: 0.72, // 0.35 - 1.50 (auto-fitted on open & board switch)
  needsAutoFit: true,
  boardFullscreen: false,
  boardShowLabels: true,
  fullscreenInspectorOpen: true,
  boardScrollLeft: null,
  boardScrollTop: null,
  boardsData: {},
  baselineOpen: {},
  simulatedOpen: {},
  inspectedNodeId: null,
  // Arcanas 6-slot state + live baseline snapshot
  arcanas: [],
  liveArcanas: [],
  selectedArcanaIdx: 0,
  loadingAllBoards: false,
  // Meta, kisk.app Benchmark & Drafts
  metaGuide: null,
  metaLoading: false,
  kiskMeta: null,
  kiskMetaRegion: '',
  kiskLoading: false,
  specialtyMeta: null,
  specialtyMetaClass: '',
  specialtyLoading: false,
  drafts: [],
  draftName: '',
  selectedDraftId: ''
};

// ==================== BONUS COMPUTATION ENGINE ====================

function computeDaevanionSpSummary() {
  const charBoards = Array.isArray(ui.importedChar?.daevanionBoards) ? ui.importedChar.daevanionBoards : [];
  let totalCapAll7 = 0;
  let totalOpenAll7 = 0;
  let totalBaseAll7 = 0;

  for (const b of EMPYREAN_BOARDS) {
    const bId = b.id;
    const loaded = ui.boardsData[bId];
    const summary = charBoards.find((cb) => Number(cb.id) === bId);

    const boardCap = Array.isArray(loaded?.nodes) && loaded.nodes.length > 0
      ? loaded.nodes.filter((n) => n && String(n.type || '').toLowerCase() !== 'none').length
      : Number(summary?.totalNodeCount || 0);

    const boardSimOpen = ui.simulatedOpen[bId]
      ? ui.simulatedOpen[bId].size
      : Number(summary?.openNodeCount || 0);

    const boardBaseOpen = ui.baselineOpen[bId]
      ? ui.baselineOpen[bId].size
      : Number(summary?.openNodeCount || 0);

    totalCapAll7 += boardCap;
    totalOpenAll7 += boardSimOpen;
    totalBaseAll7 += boardBaseOpen;
  }

  // Real current Aion 2 Daevanion SP cap across all 7 Empyrean Lord boards (>= 450, NEVER 200!)
  const maxSpCap = Math.max(450, totalCapAll7, totalOpenAll7);
  return {
    totalOpenAll7,
    totalBaseAll7,
    totalCapAll7,
    maxSpCap
  };
}

function computeSkillPointBudget() {
  const daevSp = computeDaevanionSpSummary();
  const charAvail = Number(ui.importedChar?.availableSkillPoints || 0);
  const guideAvail = Number(ui.metaGuide?.availableSkillPoints || 0);
  const levelCap = Math.max(450, Math.round(Number(ui.level || 45) * 10));
  // Real Aion 2 SP cap is dynamically computed from all 7 Daevanion boards / level cap (>= 450, never showing 348 / 200!)
  return Math.max(450, levelCap, charAvail, guideAvail, daevSp.maxSpCap);
}

function computeSpentSkillPoints() {
  return ui.skills.reduce((sum, sk) => {
    if (sk.category === 'Stigma') return sum;
    return sum + Math.max(0, Number(sk.skillLevel || 0));
  }, 0);
}

function parseSkillBonusFromEffect(effectText, knownSkillNames) {
  const txt = String(effectText || '').trim();
  if (!txt) return null;

  for (const name of knownSkillNames) {
    if (!name) continue;
    const idx = txt.toLowerCase().indexOf(name.toLowerCase());
    if (idx !== -1) {
      const m = txt.match(/\+\s*(\d+)/);
      const lvl = m ? Number(m[1]) : 1;
      if (lvl > 0 && lvl <= 10) return { skillName: name, bonus: lvl };
    }
  }
  const m2 = txt.match(/^([A-Za-zÀ-ÿ'\-\s]{3,36}?)\s*(?:Lv\.?\s*)?\+(\d+)$/);
  if (m2) {
    const candidate = m2[1].trim();
    if (!/(attack|power|crit|accuracy|hp|mp|defense|speed|damage|resist|pvp|boss|penetr|stamina|regen|block|evasion|might|multi)/i.test(candidate)) {
      return { skillName: candidate, bonus: Number(m2[2]) };
    }
  }
  return null;
}

function computeSimulatedBonuses() {
  const knownNames = ui.skills.map((s) => s.name);
  const daevSkillBonuses = new Map();
  const arcanaSkillBonuses = new Map();
  const daevStatTotals = new Map();
  let totalLiveNodes = 0;
  let totalSimNodes = 0;
  let addedNodes = 0;
  let removedNodes = 0;

  for (const [bId, detail] of Object.entries(ui.boardsData)) {
    const simSet = ui.simulatedOpen[bId];
    const baseSet = ui.baselineOpen[bId] || new Set();
    if (!simSet || !Array.isArray(detail?.nodes)) continue;
    totalLiveNodes += baseSet.size;
    totalSimNodes += simSet.size;
    for (const id of simSet) {
      if (!baseSet.has(id)) addedNodes++;
    }
    for (const id of baseSet) {
      if (!simSet.has(id)) removedNodes++;
    }

    for (const node of detail.nodes) {
      if (!simSet.has(Number(node.nodeId))) continue;
      for (const eff of (node.effects || [])) {
        const parsed = parseSkillBonusFromEffect(eff, knownNames);
        if (parsed) {
          const key = parsed.skillName.toLowerCase();
          const cur = daevSkillBonuses.get(key) || { name: parsed.skillName, total: 0 };
          cur.total += parsed.bonus;
          daevSkillBonuses.set(key, cur);
        } else {
          const sm = String(eff).match(/^(.+?)\s*\+\s*([\d.,]+)(%?)$/);
          if (sm) {
            const label = sm[1].trim();
            const val = parseFloat(sm[2].replace(',', '.'));
            const unit = sm[3] || '';
            const statKey = `${label}|${unit}`;
            daevStatTotals.set(statKey, (daevStatTotals.get(statKey) || 0) + (Number.isFinite(val) ? val : 0));
          }
        }
      }
    }
  }

  const setCounts = new Map();
  const liveSetBonusMap = new Map();
  const arcanaStatTotals = new Map();

  for (const slot of ui.arcanas) {
    if (!slot) continue;
    if (slot.setName && slot.setName !== 'None') {
      setCounts.set(slot.setName, (setCounts.get(slot.setName) || 0) + 1);
      if (Array.isArray(slot.setBonuses) && slot.setBonuses.length > 0 && !liveSetBonusMap.has(slot.setName)) {
        liveSetBonusMap.set(slot.setName, slot.setBonuses);
      }
    }
    for (const st of (slot.rolledStats || [])) {
      if (!st?.name) continue;
      const val = Number(st.value || 0) + Number(st.extra || 0);
      if (!Number.isFinite(val) || val === 0) continue;
      const unit = st.unit === '%' ? '%' : '';
      const key = `${st.name}|${unit}`;
      arcanaStatTotals.set(key, (arcanaStatTotals.get(key) || 0) + val);
    }
    for (const sub of (slot.subSkills || [])) {
      if (!sub?.skillName || Number(sub.bonusLevel || 0) <= 0) continue;
      const key = sub.skillName.toLowerCase();
      const cur = arcanaSkillBonuses.get(key) || { name: sub.skillName, total: 0, iconUrl: sub.iconUrl || '' };
      cur.total += Number(sub.bonusLevel);
      if (!cur.iconUrl && sub.iconUrl) cur.iconUrl = sub.iconUrl;
      arcanaSkillBonuses.set(key, cur);
    }
  }

  const activeSetBonuses = [];
  for (const [name, count] of setCounts.entries()) {
    if (count >= 2) {
      const def = ARCANA_SETS[name];
      const liveLines = liveSetBonusMap.get(name) || [];
      const tiers = [];
      if (liveLines.length > 0) {
        for (const line of liveLines) {
          const m = String(line).match(/^(\d+)\s*-?\s*(?:set|pc|er)[:\s]+(.+)$/i);
          const reqPc = m ? Number(m[1]) : 2;
          const desc = m ? m[2].trim() : String(line);
          if (count >= reqPc) {
            tiers.push({ pc: reqPc, de: desc, en: desc });
          }
        }
      }
      if (tiers.length === 0) {
        if (count >= 2) tiers.push({ pc: 2, de: def?.twoPcDe || '2er Set-Bonus aktiv', en: def?.twoPcEn || '2pc Set Bonus active' });
        if (count >= 4) tiers.push({ pc: 4, de: def?.fourPcDe || '4er Set-Bonus aktiv', en: def?.fourPcEn || '4pc Set Bonus active' });
        if (count >= 6 && (def?.sixPcDe || def?.sixPcEn)) tiers.push({ pc: 6, de: def.sixPcDe, en: def.sixPcEn });
      }
      activeSetBonuses.push({
        name,
        count,
        color: def?.color || '#fbbf24',
        tiers
      });
    }
  }

  const sixPcAllActive = 0;

  let totalDaevSkillBonusLevels = 0;
  let totalArcanaSkillBonusLevels = 0;
  for (const v of daevSkillBonuses.values()) totalDaevSkillBonusLevels += v.total;
  for (const v of arcanaSkillBonuses.values()) totalArcanaSkillBonusLevels += v.total;
  const totalBonusLevels = totalDaevSkillBonusLevels + totalArcanaSkillBonusLevels;

  return {
    daevSkillBonuses,
    arcanaSkillBonuses,
    daevStatTotals,
    arcanaStatTotals,
    activeSetBonuses,
    sixPcAllActive,
    totalLiveNodes,
    totalNodesOn: totalSimNodes,
    deltaNodes: totalSimNodes - totalLiveNodes,
    addedNodes,
    removedNodes,
    totalDaevSkillBonusLevels,
    totalArcanaSkillBonusLevels,
    totalBonusLevels
  };
}

// ==================== DATA LOADERS ====================

async function loadMetaGuide(container, ctx) {
  ui.metaLoading = true;
  if (container.querySelector('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
    draw(container, ctx);
  }
  try {
    const lang = resolvePlayNcLang(ctx);
    const data = ctx.api?.getPreBuilderMeta
      ? await ctx.api.getPreBuilderMeta({ className: ui.className, mode: ui.mode, level: ui.level, lang })
      : await fetchJson(`/api/prebuilder/meta?${new URLSearchParams({
          className: ui.className,
          mode: ui.mode,
          level: String(ui.level),
          lang
        }).toString()}`);
    ui.metaGuide = data || null;
  } catch {
    ui.metaGuide = null;
  } finally {
    ui.metaLoading = false;
    if (container.querySelector('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
      draw(container, ctx);
    }
  }
}

function isUserTypingInPreBuilder(container) {
  const ae = document.activeElement;
  if (!ae || !container.contains(ae)) return false;
  const tag = String(ae.tagName || '').toUpperCase();
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT';
}

async function loadKiskBenchmark(container, ctx, force = false) {
  const region = String(ui.importedChar?.region || ctx.state?.settings?.defaultRegion || 'eu').toLowerCase();
  const cls = ui.className || 'Gladiator';
  const needKisk = force || !ui.kiskMeta || ui.kiskMetaRegion !== region;
  const needSpec = force || ui.specialtyMetaClass !== cls;
  if (!needKisk && !needSpec) return;

  if (needKisk) ui.kiskLoading = true;
  if (needSpec) ui.specialtyLoading = true;

  const jobs = [];
  if (needKisk) {
    jobs.push(
      (ctx.api?.getKiskMeta
        ? ctx.api.getKiskMeta(region, '')
        : fetchJson(`/api/kisk/meta?${new URLSearchParams({ region }).toString()}`)
      )
        .then((res) => {
          ui.kiskMeta = res || null;
          ui.kiskMetaRegion = region;
        })
        .catch(() => {
          ui.kiskMetaRegion = region;
        })
        .finally(() => {
          ui.kiskLoading = false;
        })
    );
  }
  if (needSpec) {
    jobs.push(
      (ctx.api?.getSpecialtyMeta
        ? ctx.api.getSpecialtyMeta(cls)
        : fetchJson(`/api/specialties/meta?${new URLSearchParams({ className: cls }).toString()}`)
      )
        .then((res) => {
          if (ui.className === cls) {
            ui.specialtyMeta = res || null;
            ui.specialtyMetaClass = cls;
          }
        })
        .catch(() => {
          if (ui.className === cls) {
            ui.specialtyMeta = null;
            ui.specialtyMetaClass = cls;
          }
        })
        .finally(() => {
          ui.specialtyLoading = false;
        })
    );
  }

  await Promise.allSettled(jobs);
  if (container.querySelector('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
    draw(container, ctx);
  }
}

async function loadDrafts(ctx) {
  try {
    const data = ctx.api?.getPreBuilderDrafts
      ? await ctx.api.getPreBuilderDrafts()
      : await fetchJson('/api/prebuilder/drafts');
    ui.drafts = Array.isArray(data) ? data : [];
    if (ctx?.state) ctx.state.prebuilderDrafts = ui.drafts;
  } catch {
    ui.drafts = [];
  }
}

async function loadDaevanionBoard(boardId, container, ctx, { silent = false } = {}) {
  const numBoardId = Number(boardId);
  if (!silent) {
    ui.activeBoardId = numBoardId;
    ui.inspectedNodeId = null;
    ui.needsAutoFit = true;
    ui.boardScrollLeft = null;
    ui.boardScrollTop = null;
  }

  const lang = resolvePlayNcLang(ctx);
  const ch = ui.importedChar || ctx.state?.myCharacter?.profile;
  const cacheKey = `${ch?.id || `tpl:${ui.className}`}|${lang}|${numBoardId}`;

  if (ui.boardsData[numBoardId] && ui.boardsData[numBoardId]._lang === lang) {
    if (!silent) draw(container, ctx);
    return;
  }

  const memCached = BOARD_MEM_CACHE.get(cacheKey);
  if (memCached && Array.isArray(memCached.nodes) && memCached.nodes.length > 0) {
    ui.boardsData[numBoardId] = memCached;
    const openIds = new Set(memCached.nodes.filter((n) => n.open).map((n) => Number(n.nodeId)));
    ui.baselineOpen[numBoardId] = new Set(openIds);
    if (!ui.simulatedOpen[numBoardId]) {
      ui.simulatedOpen[numBoardId] = new Set(openIds);
    }
    if (!silent && container.querySelector('[data-prebuilder-root]')) draw(container, ctx);
    return;
  }

  if (ch?.id) {
    if (!silent) {
      ui.boardLoading = true;
      draw(container, ctx);
    }
    try {
      const reg = String(ch.region || 'eu').toLowerCase();
      const detail = ctx.api?.getDaevanionBoard
        ? await ctx.api.getDaevanionBoard({ id: ch.id, region: reg, serverId: ch.serverId || '', boardId: numBoardId, lang })
        : await fetchJson(`/api/armory/daevanion?${new URLSearchParams({
            id: String(ch.id),
            region: reg,
            serverId: String(ch.serverId || ''),
            boardId: String(numBoardId),
            lang
          }).toString()}`);
      if (detail && Array.isArray(detail.nodes) && detail.nodes.length > 0) {
        detail._lang = lang;
        BOARD_MEM_CACHE.set(cacheKey, detail);
        ui.boardsData[numBoardId] = detail;
        const openIds = new Set(detail.nodes.filter((n) => n.open).map((n) => Number(n.nodeId)));
        ui.baselineOpen[numBoardId] = new Set(openIds);
        if (!ui.simulatedOpen[numBoardId]) {
          ui.simulatedOpen[numBoardId] = new Set(openIds);
        }
        if (!silent) {
          ui.boardLoading = false;
          if (container.querySelector('[data-prebuilder-root]')) draw(container, ctx);
        }
        return;
      }
    } catch {
      // Fall through cleanly to structured 15x15 template board
    } finally {
      if (!silent) ui.boardLoading = false;
    }
  }

  const tpl = buildTemplateBoard(numBoardId, ui.className, ui.skills);
  tpl._lang = lang;
  ui.boardsData[numBoardId] = tpl;
  const openIds = new Set(tpl.nodes.filter((n) => n.open).map((n) => Number(n.nodeId)));
  ui.baselineOpen[numBoardId] = new Set(openIds);
  if (!ui.simulatedOpen[numBoardId]) {
    ui.simulatedOpen[numBoardId] = new Set(openIds);
  }
  if (!silent && container.querySelector('[data-prebuilder-root]')) draw(container, ctx);
}

async function loadAllPbDaevanionBoardsSilent(container, ctx) {
  if (ui.loadingAllBoards) return;
  const lang = resolvePlayNcLang(ctx);
  const charBoards = Array.isArray(ui.importedChar?.daevanionBoards) && ui.importedChar.daevanionBoards.length > 0
    ? ui.importedChar.daevanionBoards
    : EMPYREAN_BOARDS;
  const missingIds = charBoards
    .map((b) => Number(b.id))
    .filter((id) => id && !(ui.boardsData[id] && ui.boardsData[id]._lang === lang));
  if (missingIds.length === 0) return;
  ui.loadingAllBoards = true;
  try {
    await Promise.allSettled(missingIds.map((id) => loadDaevanionBoard(id, container, ctx, { silent: true })));
  } finally {
    ui.loadingAllBoards = false;
    if (ui.activeTab === 'daevanion' && container?.querySelector?.('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
      draw(container, ctx);
    }
  }
}

function hydrateProfileIntoUi(profile) {
  if (!profile) return;
  ui.importedChar = profile;
  ui.importedCharName = profile.name || '';
  ui.previewTitleName = '';
  if (AION2_CLASSES.includes(profile.className)) {
    ui.className = profile.className;
  }
  if (Number(profile.level) > 0) {
    ui.level = Number(profile.level);
  }

  const importedSkills = [];
  const rawSkills = Array.isArray(profile.skills) ? profile.skills : [];
  const rawStigmas = Array.isArray(profile.stigmaSkills) ? profile.stigmaSkills : [];

  for (const sk of rawSkills) {
    const isPassive = /passive/i.test(String(sk.category || ''));
    const isStigma = /^(dp|stigma)$/i.test(String(sk.category || ''));
    importedSkills.push({
      id: sk.id || sk.name,
      name: sk.name,
      category: isStigma ? 'Stigma' : isPassive ? 'Passive' : 'Active',
      skillLevel: Number(sk.skillLevel || 1),
      equipped: sk.equipped !== false,
      iconUrl: sk.iconUrl || '',
      specialties: !isPassive && !isStigma && Array.isArray(sk.specialties) ? sk.specialties : []
    });
  }
  for (const st of rawStigmas) {
    if (importedSkills.some((x) => x.name === st.name && x.category === 'Stigma')) continue;
    if (!st.equipped && Number(st.skillLevel || 0) <= 0) continue;
    importedSkills.push({
      id: st.id || st.name,
      name: st.name,
      category: 'Stigma',
      skillLevel: Number(st.skillLevel || 1),
      equipped: Boolean(st.equipped),
      iconUrl: st.iconUrl || '',
      specialties: []
    });
  }
  ui.skills = importedSkills.length > 0 ? importedSkills : buildDefaultSkillsList(ui.className);

  // Hydrate Active-Skill Specialties from profile + localStorage
  const localSpecMap = loadLocalSpecialtiesForContext();
  const nextSpecMap = { ...localSpecMap };
  for (const sk of ui.skills) {
    if (sk.category !== 'Active') continue;
    const key = getActiveSkillSpecKey(sk);
    if (!nextSpecMap[key] && Array.isArray(sk.specialties) && sk.specialties.length > 0) {
      const sel = sk.specialties
        .filter((sp) => sp && sp.selected && Number(sp.slotIndex) >= 1 && Number(sp.slotIndex) <= 5)
        .map((sp) => Number(sp.slotIndex))
        .slice(0, 3);
      if (sel.length > 0) nextSpecMap[key] = sel;
    }
  }
  ui.skillSpecialties = nextSpecMap;

  const rawArcs = Array.isArray(profile.arcanas) ? profile.arcanas : [];
  if (rawArcs.length > 0) {
    const importedArcs = ARCANA_SLOTS.map((slot, idx) => {
      const found = rawArcs.find((a) => Number(a.slotPos) === slot.pos)
        || rawArcs.find((a) => String(a.slot || '').toLowerCase().includes(slot.key.toLowerCase()))
        || rawArcs[idx];
      if (!found) {
        return normalizeArcanaFromSaved(null, slot);
      }
      return normalizeArcanaSlotFromPlayNc(found, slot);
    });
    ui.arcanas = importedArcs;
    ui.liveArcanas = structuredClone(importedArcs);
  } else {
    ui.arcanas = defaultArcanasForClass(ui.className, ui.skills);
    ui.liveArcanas = [];
  }

  const firstBoardId = profile.daevanionBoards?.[0]?.id || 11;
  if (!ui.activeBoardId || !EMPYREAN_BOARDS.some((b) => b.id === Number(ui.activeBoardId))) {
    ui.activeBoardId = Number(firstBoardId);
  }
}

async function hydrateSavedCharacterSpecialties(profile, container, ctx) {
  if (!profile?.id) return;
  try {
    const reg = String(profile.region || 'eu').toLowerCase();
    const srvId = String(profile.serverId || '');
    const rec = ctx.api?.getCharacterSpecialties
      ? await ctx.api.getCharacterSpecialties(profile.id, reg, srvId)
      : await fetchJson(`/api/armory/specialties?${new URLSearchParams({ id: String(profile.id), region: reg, serverId: srvId }).toString()}`);
    if (rec?.skills && typeof rec.skills === 'object') {
      let changed = false;
      for (const [k, arr] of Object.entries(rec.skills)) {
        if (Array.isArray(arr)) {
          const clean = arr.map(Number).filter((n) => Number.isFinite(n) && n >= 1 && n <= 5).slice(0, 3);
          ui.skillSpecialties[k] = clean;
          changed = true;
        }
      }
      if (changed) {
        persistLocalSpecialtiesForContext();
        if (container.querySelector('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
          draw(container, ctx);
        }
      }
    }
  } catch {}
}

async function importFromMyCharacter(container, ctx, silent = false, forceDeepRefresh = false) {
  const t = ctx.t || ((de, en) => en);
  const lang = resolvePlayNcLang(ctx);
  let profile = ctx.state?.myCharacter?.profile;

  if (!profile) {
    if (!silent) {
      ctx.notify?.(t('Kein aktiver Charakter synchronisiert. Nutze zuerst Armory oder Npcap.', 'No active character synced yet. Sync via Armory or Npcap first.'), 'warn');
    }
    return;
  }

  // Instant zero-wait paint from cached character immediately!
  const prevCharId = ui.importedChar?.id;
  if (prevCharId !== profile.id || forceDeepRefresh) {
    ui.boardsData = {};
    ui.baselineOpen = {};
    ui.simulatedOpen = {};
  }
  hydrateProfileIntoUi(profile);
  const needsDeep = forceDeepRefresh || (profile?.id && (!(profile.arcanas?.length) || !(profile.skills?.length)));
  ui.syncingChar = Boolean(needsDeep);
  draw(container, ctx);

  // Fire non-blocking background fetches in parallel so UI stays 100% responsive with zero 4-5s freeze!
  const bgJobs = [
    loadMetaGuide(container, ctx),
    loadDaevanionBoard(ui.activeBoardId, container, ctx),
    hydrateSavedCharacterSpecialties(profile, container, ctx)
  ];

  if (needsDeep && profile?.id) {
    bgJobs.push(
      (ctx.api?.getCharacter
        ? ctx.api.getCharacter({
            id: String(profile.id),
            name: String(profile.name || ''),
            region: String(profile.region || 'eu').toLowerCase(),
            serverId: String(profile.serverId || ''),
            live: true,
            deep: true,
            lang
          })
        : fetchJson(`/api/armory/character?${new URLSearchParams({
            id: String(profile.id),
            name: String(profile.name || ''),
            region: String(profile.region || 'eu').toLowerCase(),
            serverId: String(profile.serverId || ''),
            live: 'true',
            deep: 'true',
            lang
          }).toString()}`))
        .then((res) => {
          if (res?.character) {
            profile = res.character;
            hydrateProfileIntoUi(profile);
            if (ctx.state?.myCharacter && ctx.state.myCharacter.profile?.id === profile.id) {
              ctx.state.myCharacter.profile = profile;
            }
          }
        })
        .catch(() => {})
        .finally(() => {
          ui.syncingChar = false;
          if (container.querySelector('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
            draw(container, ctx);
          }
        })
    );
  } else {
    ui.syncingChar = false;
  }

  await Promise.allSettled(bgJobs);
  loadKiskBenchmark(container, ctx, false);
  if (!silent) {
    ctx.notify?.(t(`✨ ${profile.name} (${profile.className} Lv.${profile.level}) erfolgreich in den Pre-Builder importiert!`, `✨ Imported ${profile.name} (${profile.className} Lv.${profile.level}) into Pre-Builder!`), 'success', 3000);
  }
}

// ==================== SUB-TAB RENDERERS ====================

function renderSkillsTab(bonuses, ctx) {
  const t = ctx.t || ((de, en) => en);
  const budget = computeSkillPointBudget();
  const spent = computeSpentSkillPoints();
  const remaining = budget - spent;
  const pct = budget > 0 ? Math.min(100, Math.round((spent / budget) * 100)) : 0;
  const over = remaining < 0;

  const q = ui.skillQuery.trim().toLowerCase();
  const list = ui.skills.filter((sk) => {
    if (ui.skillFilter !== 'all' && sk.category !== ui.skillFilter) return false;
    if (q && !String(sk.name || '').toLowerCase().includes(q)) return false;
    return true;
  });

  const activeSkillsAll = ui.skills.filter((s) => s.category === 'Active');
  let configuredActiveSpecSkills = 0;
  let totalSelectedActiveSpecs = 0;
  for (const sk of activeSkillsAll) {
    const key = String(sk.name || '').toLowerCase();
    const daevB = bonuses.daevSkillBonuses.get(key)?.total || 0;
    const arcB = (bonuses.arcanaSkillBonuses.get(key)?.total || 0) + bonuses.sixPcAllActive;
    const effLvl = Number(sk.skillLevel || 0) + daevB + arcB;
    const specInfo = normalizePbActiveSkillSpecialties(sk, effLvl, t);
    if (specInfo && specInfo.selectedCount > 0) {
      configuredActiveSpecSkills++;
      totalSelectedActiveSpecs += specInfo.selectedCount;
    }
  }

  const groups = [
    { key: 'Active', labelDe: 'Aktive Skills & Spezialitäten (I–V)', labelEn: 'Active Skills & Specialties (I–V)', accent: '#60a5fa', icon: '⚡' },
    { key: 'Passive', labelDe: 'Passive Skills', labelEn: 'Passive Skills', accent: '#38bdf8', icon: '🛡' },
    { key: 'Stigma', labelDe: 'Ausgerüstete Stigmas', labelEn: 'Equipped Stigmas', accent: '#f59e0b', icon: '✨' }
  ];

  const filterLabels = {
    all: t('Alle', 'All'),
    Active: t('Aktiv', 'Active'),
    Passive: t('Passiv', 'Passive'),
    Stigma: t('Stigma', 'Stigma')
  };

  return `
    <div class="card" style="padding:13px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:8px;">
        <div style="display:flex;align-items:center;gap:14px;flex-wrap:wrap;">
          <div>
            <div style="font-size:0.69em;text-transform:uppercase;letter-spacing:0.08em;color:var(--text-muted);font-weight:700;">${t('Skillpunkte- & Daevanion-SP-Cap', 'Skill Points & Daevanion SP Cap')} (Lv.${ui.level})</div>
            <div class="mono" style="font-size:1.18rem;font-weight:800;">
              <span style="color:${over ? '#ef4444' : 'var(--text-primary)'};">${spent}</span>
              <span style="color:var(--text-muted);font-size:0.78em;"> / ${budget} SP</span>
              <span class="badge" style="margin-left:8px;background:${over ? 'rgba(239,68,68,0.16)' : 'rgba(34,197,94,0.14)'};color:${over ? '#f87171' : '#4ade80'};border:1px solid ${over ? 'rgba(239,68,68,0.45)' : 'rgba(34,197,94,0.4)'};">
                ${over ? `${t('Überschritten', 'Over')}: ${remaining}` : `${t('Verfügbar', 'Remaining')}: ${remaining}`}
              </span>
            </div>
          </div>
        </div>
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          ${['all', 'Active', 'Passive', 'Stigma'].map((f) => `
            <button type="button" data-pb-skill-filter="${f}" class="pill-btn ${ui.skillFilter === f ? 'active' : ''}">
              ${filterLabels[f] || f}
            </button>`).join('')}
          <input class="input" data-pb-skill-search value="${esc(ui.skillQuery)}" placeholder="${t('Skill filtern…', 'Filter skill…')}" style="width:175px;font-size:0.82em;" />
        </div>
      </div>
      <div style="height:6px;border-radius:999px;background:rgba(148,163,184,0.14);overflow:hidden;">
        <div style="width:${pct}%;height:100%;background:${over ? '#ef4444' : 'linear-gradient(90deg, var(--accent), #38bdf8)'};transition:width 0.2s ease;"></div>
      </div>
      <div style="font-size:0.74em;color:var(--text-muted);margin-top:6px;">
        💡 ${t('Grüne +X Badges zeigen Bonus-Level aus Daevanion & Arkanas. Klicke bei Aktiven Skills auf Spezialitäten I–V (max. 3 aktiv, freigeschaltet ab Lv.8 / Lv.12 / Lv.20).', 'Green +X badges show bonus levels from Daevanion & Arcanas. Click Specialties I–V on Active Skills to toggle up to 3 active perks (unlocked at Lv.8 / Lv.12 / Lv.20).')}
      </div>
    </div>

    ${groups.map((g) => {
      const items = list.filter((x) => x.category === g.key);
      if (items.length === 0) return '';
      const isActiveGroup = g.key === 'Active';
      return `
        <div class="card" style="padding:13px 15px;margin-bottom:11px;border-left:3px solid ${g.accent};">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:9px;">
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
              <h4 style="font-size:0.9rem;margin:0;">${g.icon} ${t(g.labelDe, g.labelEn)} (${items.length})</h4>
              ${isActiveGroup ? `
                <span class="badge" style="font-size:0.69em;background:rgba(245,158,11,0.14);color:#fde047;border:1px solid rgba(251,191,36,0.42);">
                  ✦ ${t(`${totalSelectedActiveSpecs} Spezialitäten aktiv (${configuredActiveSpecSkills}/${activeSkillsAll.length} Skills)`, `${totalSelectedActiveSpecs} Specialties active (${configuredActiveSpecSkills}/${activeSkillsAll.length} Skills)`)}
                </span>
                <span class="pill" style="font-size:0.68em;color:#7dd3fc;">
                  ${ui.importedChar?.id
                    ? (ui.specSaving ? `⏳ ${t('Synchronisiere…', 'Syncing…')}` : `💾 ${t('Auto-Sync an Charakter', 'Auto-Sync to Character')}`)
                    : `💾 ${t('Im Entwurf gespeichert', 'Saved in Draft')}`}
                </span>` : ''}
            </div>
            ${isActiveGroup ? `
              <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
                ${ui.importedChar?.id ? `
                  <button type="button" class="btn btn-xs btn-primary" data-pb-save-all-specs ${ui.specSaving ? 'disabled' : ''}>
                    💾 ${t('Spezialitäten speichern', 'Save Specialties')}
                  </button>` : ''}
                ${totalSelectedActiveSpecs > 0 ? `
                  <button type="button" class="btn btn-xs btn-ghost" data-pb-reset-all-specs style="border:1px solid var(--border-subtle);">
                    ↺ ${t('Zurücksetzen', 'Reset')}
                  </button>` : ''}
              </div>` : ''}
          </div>
          <div class="${isActiveGroup ? 'grid-2' : 'grid-3'}" style="gap:8px;">
            ${items.map((sk) => {
              const key = String(sk.name || '').toLowerCase();
              const daevB = bonuses.daevSkillBonuses.get(key)?.total || 0;
              const arcB = (bonuses.arcanaSkillBonuses.get(key)?.total || 0) + (sk.category === 'Active' ? bonuses.sixPcAllActive : 0);
              const totalBonus = daevB + arcB;
              const baseLvl = Number(sk.skillLevel || 0);
              const effectiveLvl = baseLvl + totalBonus;

              // Strictly ONLY Active Skills get the interactive Specialties I-V picker (NEVER Passive, Stigma, or Soul Bindings!)
              const specInfo = isActiveGroup ? normalizePbActiveSkillSpecialties(sk, effectiveLvl, t) : null;
              const specKey = getActiveSkillSpecKey(sk);
              const isExpanded = isActiveGroup && ui.expandedSpecSkills.has(specKey);

              return `
                <div class="panel" style="padding:8px 10px;display:flex;flex-direction:column;border-color:${totalBonus > 0 ? 'rgba(74,222,128,0.42)' : (specInfo?.selectedCount > 0 ? 'rgba(251,191,36,0.38)' : 'var(--border-subtle)')};">
                  <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
                    <div style="display:flex;align-items:center;gap:8px;min-width:0;flex:1;">
                      ${hasValidIconUrl(sk.iconUrl)
                        ? `<img src="${esc(sk.iconUrl)}" referrerpolicy="no-referrer" style="width:32px;height:32px;border-radius:6px;object-fit:cover;border:1px solid ${g.accent}55;background:rgba(0,0,0,0.4);flex-shrink:0;" onerror="this.style.display='none';" />`
                        : `<div style="width:32px;height:32px;border-radius:6px;border:1px solid ${g.accent}44;background:${g.accent}18;display:grid;place-items:center;color:${g.accent};font-size:0.8em;flex-shrink:0;">${g.icon}</div>`}
                      <div style="min-width:0;">
                        <div style="font-weight:600;font-size:0.83em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(sk.name)}">${esc(sk.name)}</div>
                        <div style="display:flex;align-items:center;gap:4px;flex-wrap:wrap;margin-top:2px;">
                          <span class="mono" style="font-size:0.72em;color:var(--text-secondary);">Lv.${effectiveLvl}</span>
                          ${totalBonus > 0 ? `
                            <span class="mono" title="${t(`Daevanion +${daevB}, Arkanas +${arcB}`, `Daevanion +${daevB}, Arcanas +${arcB}`)}"
                              style="font-size:0.68em;font-weight:800;padding:1px 5px;border-radius:4px;background:rgba(74,222,128,0.16);color:#4ade80;border:1px solid rgba(74,222,128,0.4);">
                              +${totalBonus} ${daevB > 0 && arcB > 0 ? '💠🃏' : daevB > 0 ? '💠' : '🃏'}
                            </span>` : ''}
                        </div>
                      </div>
                    </div>
                    <div style="display:flex;align-items:center;gap:5px;flex-shrink:0;">
                      <button type="button" class="btn btn-xs" data-skill-step="${esc(sk.name)}" data-step="-1" style="width:28px;height:28px;min-height:28px;padding:0;">−</button>
                      <span class="mono" style="min-width:22px;text-align:center;font-size:0.85em;font-weight:800;">${baseLvl}</span>
                      <button type="button" class="btn btn-xs" data-skill-step="${esc(sk.name)}" data-step="1" style="width:28px;height:28px;min-height:28px;padding:0;">+</button>
                    </div>
                  </div>

                  ${specInfo ? `
                    <div class="pb-spec-row">
                      <div class="pb-spec-pips">
                        <span style="font-size:0.66em;text-transform:uppercase;letter-spacing:0.04em;color:var(--text-muted);font-weight:700;margin-right:2px;">
                          ${t('Spez.', 'Spec')}:
                        </span>
                        ${specInfo.slots.map((sp) => {
                          const cls = sp.selected ? 'is-selected' : (sp.unlocked ? 'is-unlocked' : 'is-locked');
                          const titleTxt = `${sp.name} (${t('Ab', 'Lv.')}${sp.unlockLevel}) — ${sp.description}`;
                          return `
                            <button type="button"
                              class="pb-spec-btn ${cls}"
                              data-pb-toggle-spec="${esc(sk.name)}"
                              data-spec-slot="${sp.slotIndex}"
                              ${!sp.unlocked ? 'disabled' : ''}
                              title="${esc(titleTxt)}">
                              ${sp.iconUrl ? `<img src="${esc(sp.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:13px;height:13px;border-radius:3px;object-fit:cover;" onerror="this.style.display='none';" />` : ''}
                              <span>${sp.unlocked ? (sp.selected ? `✓${sp.roman}` : sp.roman) : `🔒${sp.roman}`}</span>
                            </button>`;
                        }).join('')}
                      </div>
                      <div style="display:flex;align-items:center;gap:4px;flex-shrink:0;">
                        <span class="mono" style="font-size:0.68em;color:${specInfo.selectedCount > 0 ? '#fde047' : 'var(--text-muted)'};font-weight:700;"
                          title="${t(`Bis zu ${specInfo.maxPicks} aktive Spezialitäten (max. 3 auf Lv.20)`, `Up to ${specInfo.maxPicks} active specialties (max 3 at Lv.20)`)}">
                          ${specInfo.selectedCount}/${Math.max(specInfo.maxPicks, specInfo.selectedCount)}
                        </span>
                        <button type="button" class="btn btn-ghost btn-xs" data-pb-expand-spec="${esc(specKey)}"
                          style="padding:1px 5px;min-height:20px;font-size:0.68em;"
                          title="${t('Spezialitäten-Details anzeigen', 'Show specialty details')}">
                          ${isExpanded ? '▴' : '▾'}
                        </button>
                      </div>
                    </div>

                    ${isExpanded ? `
                      <div class="pb-spec-drawer">
                        <div style="display:flex;align-items:center;justify-content:space-between;font-size:0.67em;color:#7dd3fc;font-weight:700;margin-bottom:2px;">
                          <span>✦ ${t('Spezialitäten 1–5 (Klick zum Umschalten · max. 3 aktiv)', 'Specialties 1–5 (Click to toggle · max 3 active)')}</span>
                          <span class="mono">${specInfo.selectedCount}/${specInfo.maxPicks} ${t('Slots', 'Slots')}</span>
                        </div>
                        ${specInfo.slots.map((sp) => {
                          const cls = sp.selected ? 'is-selected' : (sp.unlocked ? 'is-unlocked' : 'is-locked');
                          return `
                            <button type="button"
                              class="pb-spec-drawer-item ${cls}"
                              data-pb-toggle-spec="${esc(sk.name)}"
                              data-spec-slot="${sp.slotIndex}"
                              ${!sp.unlocked ? 'disabled' : ''}>
                              <div style="display:flex;align-items:center;gap:6px;min-width:0;">
                                <span class="mono" style="min-width:20px;text-align:center;font-size:0.72em;font-weight:800;color:${sp.selected ? '#fde047' : (sp.unlocked ? '#7dd3fc' : '#64748b')};">${sp.roman}</span>
                                ${sp.iconUrl ? `<img src="${esc(sp.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:18px;height:18px;border-radius:4px;object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />` : ''}
                                <div style="min-width:0;">
                                  <div style="font-size:0.74em;font-weight:700;color:${sp.selected ? '#fef08a' : 'var(--text-primary)'};">${esc(sp.name)}</div>
                                  <div style="font-size:0.67em;color:var(--text-muted);line-height:1.3;">${esc(sp.description)}</div>
                                </div>
                              </div>
                              <span class="badge mono" style="font-size:0.63em;flex-shrink:0;${sp.selected
                                ? 'background:rgba(245,158,11,0.22);color:#fde047;border-color:rgba(251,191,36,0.55);'
                                : (sp.unlocked
                                  ? 'background:rgba(56,189,248,0.12);color:#7dd3fc;border-color:rgba(56,189,248,0.35);'
                                  : 'background:rgba(148,163,184,0.1);color:#64748b;border-color:rgba(148,163,184,0.25);')}">
                                ${sp.selected ? `✓ ${t('Aktiv', 'Active')}` : (sp.unlocked ? `Lv.${sp.unlockLevel}` : `🔒 Lv.${sp.unlockLevel}`)}
                              </span>
                            </button>`;
                        }).join('')}
                      </div>` : ''}
                  ` : ''}
                </div>`;
            }).join('')}
          </div>
        </div>`;
    }).join('')}
  `;
}

// ==================== IN-GAME-ACCURATE VISUAL CONSTELLATION DAEVANION BOARD ====================

function classifyPbDaevNode(node, isStart, cap, nr) {
  if (isStart) return 'start';
  const typeStr = String(node.type || '');
  const effectsStr = Array.isArray(node.effects) ? node.effects.join(' ') : '';
  const isSkillOrCore = cap.isSkill || /skill|core|keystone|legend|empyrean/i.test(typeStr) || /lv\.?\s*\+/i.test(effectsStr);
  if (isSkillOrCore || nr.key === 'heroic' || nr.key === 'unique') return 'keystone';
  if (nr.key === 'special' || nr.key === 'rare' || (Array.isArray(node.effects) && node.effects.length >= 2)) return 'major';
  return 'minor';
}

function renderPbOfficialRuneTile(node, tier, isOn, nr, boardTitle = '', { isAdded = false, isRemoved = false, isEn = false, skillLookup = null } = {}) {
  const cap = formatNodeCaption(node, boardTitle, isEn);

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
      ? '#ffedd5'
      : isUnique
        ? '#f0f9ff'
        : isSpecialOrRare
          ? '#ecfdf5'
          : '#ffffff';

  const statColor = isStart
    ? '#fde68a'
    : isHeroic
      ? '#fdba74'
      : isUnique
        ? '#7dd3fc'
        : isSpecialOrRare
          ? '#6ee7b7'
          : '#e2e8f0';

  const pillBg = isHeroic
    ? 'rgba(154, 52, 18, 0.9)'
    : isUnique
      ? 'rgba(8, 51, 68, 0.92)'
      : 'rgba(120, 53, 15, 0.88)';

  const realSkillIcon = (!isStart && (cap.isSkill || tier === 'keystone'))
    ? resolvePbDaevanionSkillIcon(node, skillLookup)
    : '';
  const runeSvg = realSkillIcon ? '' : renderPbRuneSvg(node, tier, isOn, nr, isStart ? 48 : isHeroic ? 46 : 42);

  let inTileHtml = '';
  if (isStart) {
    const boardShort = trimWordSafe(cap.line1 || boardTitle || 'Start', 10);
    inTileHtml = `
      <span class="daev-rune-in-star">★</span>
      <span class="daev-rune-in-board">${esc(boardShort)}</span>
      <span class="daev-rune-in-start-tag">START</span>`;
  } else if (cap.isSkill) {
    const skillName = trimWordSafe(cap.line1 || node.name || 'Skill', 20);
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
    <span class="daev-rune-stone${realSkillIcon ? ' has-skill-icon' : ''}" style="--tile-border:${borderCol};--tile-bg:${bgGrad};--tile-val-color:${valColor};--tile-stat-color:${statColor};--tile-pill-bg:${pillBg};">
      ${realSkillIcon
        ? `<img class="daev-rune-skill-bg" src="${esc(realSkillIcon)}" alt="" referrerpolicy="no-referrer" onerror="this.style.display='none';" />
           <span class="daev-rune-skill-scrim" aria-hidden="true"></span>`
        : `<span class="daev-rune-watermark" aria-hidden="true">${runeSvg}</span>`}
      <span class="daev-rune-in-body">${inTileHtml}</span>
    </span>
    ${isAdded ? '<span class="daev-rune-diff-badge is-add">+</span>' : ''}
    ${isRemoved ? '<span class="daev-rune-diff-badge is-rem">−</span>' : ''}
  `;
}

function computeBoardMetrics(nodes) {
  const activeNodes = nodes.filter(n => n && String(n.type || '').toLowerCase() !== 'none');
  if (activeNodes.length === 0) return { normNodes: [], edges: [], boardW: 1000, boardH: 1000 };

  const minR = Math.min(...activeNodes.map(n => Number(n.row || 0)));
  const maxRawR = Math.max(...activeNodes.map(n => Number(n.row || 0)));
  const minC = Math.min(...activeNodes.map(n => Number(n.col || 0)));
  const maxRawC = Math.max(...activeNodes.map(n => Number(n.col || 0)));

  const STRIDE_X = 82;
  const STRIDE_Y = 82;
  const PAD = 60;

  const normNodes = activeNodes.map(n => {
    const r = Math.max(0, Number(n.row || 0) - minR);
    const col = Math.max(0, Number(n.col || 0) - minC);
    return {
      ...n,
      _r: r,
      _c: col,
      _x: PAD + col * STRIDE_X,
      _y: PAD + r * STRIDE_Y,
      _nid: Number(n.nodeId)
    };
  });

  const spanR = Math.max(1, maxRawR - minR);
  const spanC = Math.max(1, maxRawC - minC);
  const boardW = PAD * 2 + spanC * STRIDE_X;
  const boardH = PAD * 2 + spanR * STRIDE_Y;

  const centerR = spanR / 2;
  const centerC = spanC / 2;
  let startNode = normNodes.find((n) => /start|origin|center/i.test(String(n.type || '')))
    || normNodes.find((n) => /\b(start|origin|core)\b/i.test(String(n.name || '')));
  if (!startNode) {
    startNode = normNodes.reduce((best, cur) => {
      const dCur = Math.hypot(cur._r - centerR, cur._c - centerC);
      const dBest = best ? Math.hypot(best._r - centerR, best._c - centerC) : Infinity;
      return dCur < dBest ? cur : best;
    }, null);
  }
  for (const n of normNodes) {
    n._isStart = Boolean(startNode && n._nid === startNode._nid);
  }

  const coordMap = new Map(normNodes.map(n => [`${n._r}:${n._c}`, n]));
  const edges = [];
  for (const n of normNodes) {
    const right = coordMap.get(`${n._r}:${n._c + 1}`);
    const down = coordMap.get(`${n._r + 1}:${n._c}`);
    if (right) edges.push([n, right]);
    if (down) edges.push([n, down]);
    const diagSE = coordMap.get(`${n._r + 1}:${n._c + 1}`);
    if (diagSE && !right && !down) edges.push([n, diagSE]);
    const diagSW = coordMap.get(`${n._r + 1}:${n._c - 1}`);
    const left = coordMap.get(`${n._r}:${n._c - 1}`);
    if (diagSW && !left && !down) edges.push([n, diagSW]);
  }

  return { normNodes, edges, boardW, boardH };
}

function renderConstellationBoardCanvas(nodes, simSet, baseSet, ctx, boardTitle = '') {
  const { normNodes, edges, boardW, boardH } = computeBoardMetrics(nodes);
  if (normNodes.length === 0) {
    return `<div style="padding:56px;text-align:center;color:var(--text-muted);">${ctx.t('Keine Nodes in diesem Board.', 'No nodes in this board.')}</div>`;
  }

  const zoom = Math.max(0.35, Math.min(1.5, Number(ui.boardZoom || 0.72)));

  // Partition edges into clean z-order layers so luminous cyan/indigo roads ALWAYS sit crisply behind the tiles
  const inactiveEdges = [];
  const frontierEdges = [];
  const removedEdges = [];
  const activeLiveEdges = [];
  const activeAddedEdges = [];

  for (const pair of edges) {
    const [a, b] = pair;
    const aOn = simSet.has(a._nid);
    const bOn = simSet.has(b._nid);
    const aWas = baseSet.has(a._nid);
    const bWas = baseSet.has(b._nid);

    if (aOn && bOn) {
      if (!aWas || !bWas) activeAddedEdges.push(pair);
      else activeLiveEdges.push(pair);
    } else if (aWas && bWas && (!aOn || !bOn)) {
      removedEdges.push(pair);
    } else if (aOn || bOn) {
      frontierEdges.push(pair);
    } else {
      inactiveEdges.push(pair);
    }
  }

  return `
    <div class="daev-board-viewport" data-daev-viewport data-board-w="${boardW}" data-board-h="${boardH}">
      <div class="daev-board-zoom-wrap" data-daev-zoom-wrap style="width:${Math.round(boardW * zoom)}px; height:${Math.round(boardH * zoom)}px;">
        <div class="daev-board-canvas${ui.boardShowLabels ? ' show-rune-labels' : ''}" data-daev-canvas style="width:${boardW}px; height:${boardH}px; transform:scale(${zoom}); transform-origin:top left;">
          <svg class="daev-svg-edges" width="${boardW}" height="${boardH}" viewBox="0 0 ${boardW} ${boardH}" style="z-index:1;">
            <defs>
              <linearGradient id="pbRoadActiveGrad" x1="0%" y1="0%" x2="100%" y2="100%">
                <stop offset="0%" stop-color="#38bdf8" />
                <stop offset="50%" stop-color="#60a5fa" />
                <stop offset="100%" stop-color="#818cf8" />
              </linearGradient>
              <linearGradient id="pbRoadAddedGrad" x1="0%" y1="0%" x2="100%" y2="100%">
                <stop offset="0%" stop-color="#4ade80" />
                <stop offset="100%" stop-color="#2dd4bf" />
              </linearGradient>
              <filter id="pbRoadGlow" x="-30%" y="-30%" width="160%" height="160%">
                <feGaussianBlur stdDeviation="3.4" result="blur" />
                <feMerge>
                  <feMergeNode in="blur" />
                  <feMergeNode in="SourceGraphic" />
                </feMerge>
              </filter>
            </defs>

            <!-- Layer 1: Ultra-subtle dark slate unskilled lattice -->
            <g class="pb-edges-inactive">
              ${inactiveEdges.map(([a, b]) =>
                `<line x1="${a._x}" y1="${a._y}" x2="${b._x}" y2="${b._y}" stroke="rgba(148,163,184,0.16)" stroke-width="1.2" stroke-linecap="round" />`
              ).join('')}
            </g>

            <!-- Layer 2: Reachable frontier connectors & removed-from-live diff -->
            <g class="pb-edges-frontier">
              ${frontierEdges.map(([a, b]) =>
                `<line x1="${a._x}" y1="${a._y}" x2="${b._x}" y2="${b._y}" stroke="rgba(129,140,248,0.34)" stroke-width="1.7" stroke-dasharray="4 4" stroke-linecap="round" />`
              ).join('')}
              ${removedEdges.map(([a, b]) =>
                `<line x1="${a._x}" y1="${a._y}" x2="${b._x}" y2="${b._y}" stroke="rgba(248,113,113,0.52)" stroke-width="2.0" stroke-dasharray="4 4" stroke-linecap="round" />`
              ).join('')}
            </g>

            <!-- Layer 3: Dual-layer luminous cyan/indigo active skilled roads -->
            <g class="pb-edges-active-glow" filter="url(#pbRoadGlow)">
              ${activeLiveEdges.map(([a, b]) =>
                `<line x1="${a._x}" y1="${a._y}" x2="${b._x}" y2="${b._y}" stroke="#38bdf8" stroke-width="6.8" stroke-opacity="0.28" stroke-linecap="round" />`
              ).join('')}
              ${activeAddedEdges.map(([a, b]) =>
                `<line x1="${a._x}" y1="${a._y}" x2="${b._x}" y2="${b._y}" stroke="#4ade80" stroke-width="7.2" stroke-opacity="0.32" stroke-linecap="round" />`
              ).join('')}
            </g>
            <g class="pb-edges-active-core">
              ${activeLiveEdges.map(([a, b]) =>
                `<line x1="${a._x}" y1="${a._y}" x2="${b._x}" y2="${b._y}" stroke="url(#pbRoadActiveGrad)" stroke-width="2.6" stroke-opacity="0.96" stroke-linecap="round" />`
              ).join('')}
              ${activeAddedEdges.map(([a, b]) =>
                `<line x1="${a._x}" y1="${a._y}" x2="${b._x}" y2="${b._y}" stroke="url(#pbRoadAddedGrad)" stroke-width="2.8" stroke-opacity="0.98" stroke-linecap="round" />`
              ).join('')}
            </g>
          </svg>

          ${(() => {
            const isEn = resolveEffectiveLang(ctx) === 'en';
            const skillLookup = buildPbSkillIconLookup();
            return normNodes.map(node => {
              const nid = node._nid;
              const isOn = simSet.has(nid);
              const wasOn = baseSet.has(nid);
              const isAdded = isOn && !wasOn;
              const isRemoved = !isOn && wasOn;
              const isSel = Number(ui.inspectedNodeId) === nid;
              const nr = strictRarity(node.grade);
              const cap = formatNodeCaption(node, boardTitle, isEn);
              const tier = classifyPbDaevNode(node, node._isStart, cap, nr);
              const isKeystone = tier === 'keystone';
              const isStart = tier === 'start';

              const classes = [
                'daev-rune-tile',
                `daev-rune-${tier}`,
                `daev-grade-${nr.key}`,
                `daev-tier-${tier}`,
                isOn ? 'is-active' : 'is-locked',
                isAdded ? 'is-added' : '',
                isRemoved ? 'is-removed' : '',
                isKeystone ? 'is-skill is-keystone' : '',
                isSel ? 'is-selected' : ''
              ].filter(Boolean).join(' ');

              const glowCol = isStart
                ? 'rgba(251,191,36,0.72)'
                : isKeystone && nr.key === 'heroic'
                  ? 'rgba(239,68,68,0.72)'
                  : isKeystone
                    ? 'rgba(245,158,11,0.7)'
                    : `${nr.color}aa`;

              return `
                <button type="button"
                  data-pb-node="${nid}"
                  data-daev-node-id="${nid}"
                  class="${classes}"
                  style="left:${node._x}px; top:${node._y}px; --tile-glow:${glowCol}; --node-glow:${glowCol}; --node-color:${nr.color}; z-index:${isStart ? 6 : isKeystone ? 5 : (isOn ? 4 : 2)};">
                  ${renderPbOfficialRuneTile(node, tier, isOn, nr, boardTitle, { isAdded, isRemoved, isEn, skillLookup })}
                </button>`;
            }).join('');
          })()}
        </div>
      </div>
      <div class="daev-hover-card" data-daev-hover-card style="display:none;"></div>
    </div>
  `;
}

function renderNodeInspectorContent(inspected, simSet, baseSet, ctx) {
  const t = ctx.t || ((de, en) => en);
  if (!inspected) {
    return `<div style="font-size:0.8em;color:var(--text-muted);">${t('Klicke einen Node auf dem Board an.', 'Click any node on the board.')}</div>`;
  }
  const nid = Number(inspected.nodeId);
  const isOn = simSet.has(nid);
  const wasOn = baseSet.has(nid);
  const nr = strictRarity(inspected.grade);
  return `
    <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:8px;">
      <div style="display:flex;align-items:center;gap:9px;min-width:0;">
        <div style="width:38px;height:38px;border-radius:8px;border:1.5px solid ${nr.border};background:${nr.bg};box-shadow:0 0 12px ${nr.color}30;display:grid;place-items:center;flex-shrink:0;">
          ${renderDaevanionNodeGlyph(inspected, isOn, nr, 24)}
        </div>
        <div style="min-width:0;">
          <div style="font-weight:700;font-size:0.92em;color:${nr.text};">${esc(inspected.name || `Node #${nid}`)}</div>
          <div style="font-size:0.74em;color:var(--text-secondary);">${nr.label} · ${esc(inspected.type || 'Node')} · (${inspected.row},${inspected.col})</div>
        </div>
      </div>
      <span class="badge" style="background:${isOn ? 'rgba(34,197,94,0.16)' : 'rgba(148,163,184,0.14)'};color:${isOn ? '#4ade80' : '#94a3b8'};border:1px solid ${isOn ? 'rgba(34,197,94,0.45)' : 'rgba(148,163,184,0.3)'};">
        ${isOn && !wasOn ? t('Vorschau +', 'Preview +') : !isOn && wasOn ? t('Entfernt', 'Removed') : isOn ? t('Aktiv Live', 'Active Live') : t('Gesperrt', 'Locked')}
      </span>
    </div>
    ${Array.isArray(inspected.effects) && inspected.effects.length > 0
      ? `<div style="display:flex;flex-direction:column;gap:4px;font-size:0.81em;margin-bottom:9px;">
          ${inspected.effects.map((ef) => `<div style="color:#86efac;">✦ ${esc(ef)}</div>`).join('')}
        </div>`
      : `<div style="font-size:0.78em;color:var(--text-muted);margin-bottom:9px;">${t('Standard-Verbindungsnode', 'Standard path node')}</div>`}
    <button type="button" class="btn btn-sm btn-cta ${isOn ? 'btn-danger' : 'btn-success'}" data-pb-node="${nid}" style="width:100%;">
      ${isOn ? t('Node in Vorschau deaktivieren', 'Disable Node in Preview') : t('Node in Vorschau aktivieren', 'Enable Node in Preview')}
    </button>
  `;
}

function renderDaevanionTab(bonuses, ctx) {
  const t = ctx.t || ((de, en) => en);
  const charBoards = Array.isArray(ui.importedChar?.daevanionBoards) && ui.importedChar.daevanionBoards.length > 0
    ? ui.importedChar.daevanionBoards
    : EMPYREAN_BOARDS;

  const detail = ui.boardsData[ui.activeBoardId];
  const simSet = ui.simulatedOpen[ui.activeBoardId] || new Set();
  const baseSet = ui.baselineOpen[ui.activeBoardId] || new Set();
  const nodes = Array.isArray(detail?.nodes) ? detail.nodes : [];

  const boardAdded = Array.from(simSet).filter(id => !baseSet.has(id)).length;
  const boardRemoved = Array.from(baseSet).filter(id => !simSet.has(id)).length;
  const daevSp = computeDaevanionSpSummary();

  const inspected = nodes.find((n) => Number(n.nodeId) === Number(ui.inspectedNodeId))
    || nodes.find((n) => simSet.has(Number(n.nodeId)) && n.effects?.length)
    || nodes[0]
    || null;

  const statSummary = Array.from(bonuses.daevStatTotals.entries())
    .map(([k, v]) => {
      const [label, unit] = k.split('|');
      return { label, value: Math.round(v * 10) / 10, unit };
    })
    .sort((a, b) => b.value - a.value);

  const zoomPct = Math.round((ui.boardZoom || 0.72) * 100);

  const boardSwitcherHtml = EMPYREAN_BOARDS.map((b, idx) => {
    const matched = charBoards.find((cb) => Number(cb.id) === b.id) || charBoards[idx];
    const bId = matched?.id || b.id;
    const active = Number(ui.activeBoardId) === Number(bId);
    const openCount = ui.simulatedOpen[bId]?.size;
    return `
      <button type="button" data-pb-board="${bId}" class="btn btn-sm ${active ? 'btn-primary' : 'btn-ghost'}"
        style="${active ? '' : 'border:1px solid var(--border-subtle);'}padding:5px 10px;font-size:0.79em;">
        <span style="width:7px;height:7px;border-radius:50%;background:${active ? '#090b12' : b.color};display:inline-block;"></span>
        <span>${esc(matched?.name || b.name)}</span>
        ${openCount !== undefined ? `<span class="mono" style="opacity:0.8;font-size:0.88em;">(${openCount})</span>` : ''}
      </button>`;
  }).join('');

  const zoomControlsHtml = `
    <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
      <button type="button" class="btn btn-sm ${ui.boardShowLabels ? 'btn-primary' : 'btn-ghost'}" data-pb-toggle-labels aria-pressed="${ui.boardShowLabels ? 'true' : 'false'}" style="border:1px solid ${ui.boardShowLabels ? 'rgba(56,189,248,0.65)' : 'var(--border-subtle)'};" title="${t('Stat-Texte direkt in den Runen-Kacheln ein-/ausblenden', 'Toggle stat text inside rune tiles')}">🏷 ${t('Texte', 'Labels')}</button>
      <button type="button" class="btn btn-sm" data-pb-fit-view title="${t('Gesamtes Board einpassen', 'Fit full board into view')}">⊡ ${t('Einpassen', 'Fit')}</button>
      <button type="button" class="btn btn-sm" data-pb-zoom-step="-0.1" title="${t('Herauszoomen', 'Zoom out')}">−</button>
      <input type="range" data-pb-zoom-range min="0.35" max="1.5" step="0.05" value="${ui.boardZoom || 0.72}" style="width:105px;" />
      <button type="button" class="btn btn-sm" data-pb-zoom-step="0.1" title="${t('Hineinzoomen', 'Zoom in')}">+</button>
      <span class="mono muted" data-pb-zoom-label style="font-size:0.78em;min-width:42px;text-align:right;">${zoomPct}%</span>
      <button type="button" class="btn btn-sm btn-cta ${ui.boardFullscreen ? 'btn-danger' : 'btn-primary'}" data-pb-toggle-fullscreen title="${t('Vollbild / Theater-Modus umschalten', 'Toggle Fullscreen / Theater Mode')}">
        ${ui.boardFullscreen ? `✕ ${t('Vollbild beenden', 'Exit Fullscreen')}` : `⛶ ${t('Vollbild / Theater', 'Fullscreen / Theater')}`}
      </button>
    </div>
  `;

  if (ui.boardFullscreen) {
    return `
      <div class="daev-fullscreen" data-daev-fullscreen-shell>
        <div class="daev-fullscreen-bar">
          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
            <strong style="font-size:0.9rem;margin-right:4px;">💠 ${esc(detail?.boardName || `Board #${ui.activeBoardId}`)}</strong>
            ${boardSwitcherHtml}
          </div>
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <span class="pill mono" style="font-size:0.74em;">
              Live <strong style="color:#fbbf24;">${baseSet.size}</strong> → <strong style="color:#38bdf8;">${simSet.size}</strong>
              ${boardAdded > 0 ? `<span style="color:#4ade80;"> +${boardAdded}</span>` : ''}
              ${boardRemoved > 0 ? `<span style="color:#f87171;"> −${boardRemoved}</span>` : ''}
            </span>
            <button type="button" class="btn btn-ghost btn-xs" data-pb-board-action="reset" style="border:1px solid var(--border-subtle);">↺ Live</button>
            <button type="button" class="btn btn-ghost btn-xs" data-pb-board-action="meta" style="border:1px solid var(--border-subtle);">✦ Keystones</button>
            <button type="button" class="btn btn-ghost btn-xs" data-pb-board-action="clear" style="border:1px solid var(--border-subtle);">✕ ${t('Leeren', 'Clear')}</button>
            ${zoomControlsHtml}
          </div>
        </div>

        <div class="daev-fullscreen-stage">
          ${ui.boardLoading
            ? `<div style="padding:72px;text-align:center;color:var(--text-secondary);">${t('Lade echtes 225-Node-Raster von PlayNC…', 'Loading real 225-node constellation from PlayNC…')}</div>`
            : renderConstellationBoardCanvas(nodes, simSet, baseSet, ctx, detail?.boardName || '')}

          <div class="daev-fullscreen-inspector ${ui.fullscreenInspectorOpen ? '' : 'is-collapsed'}">
            <div class="flex-between" style="margin-bottom:${ui.fullscreenInspectorOpen ? '8px' : '0'};">
              <strong style="font-size:0.84rem;">🔎 ${t('Node-Inspektor', 'Node Inspector')}</strong>
              <button type="button" class="btn btn-ghost btn-xs" data-pb-toggle-fs-inspector>
                ${ui.fullscreenInspectorOpen ? '▾' : '▴'}
              </button>
            </div>
            ${ui.fullscreenInspectorOpen ? renderNodeInspectorContent(inspected, simSet, baseSet, ctx) : ''}
          </div>
        </div>
      </div>
    `;
  }

  return `
    <!-- 7 Empyrean Lord Board Tabs + Live vs Pre-Build Point Counter -->
    <div class="card" style="padding:12px 14px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:9px;">
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          ${boardSwitcherHtml}
        </div>
        <div style="display:flex;gap:6px;flex-wrap:wrap;">
          <button type="button" class="btn btn-sm" data-pb-board-action="reset">↺ ${t('Auf Live zurücksetzen', 'Reset to Live')}</button>
          <button type="button" class="btn btn-sm" data-pb-board-action="meta">✦ ${t('Keystones aktivieren', 'Enable Keystones')}</button>
          <button type="button" class="btn btn-danger btn-sm" data-pb-board-action="clear">✕ ${t('Leeren', 'Clear')}</button>
        </div>
      </div>

      <!-- Active Live vs Pre-Build Preview Diff Bar -->
      <div class="daev-diff-bar">
        <span style="color:var(--text-secondary);">
          ${t('Aktiv Live', 'Active Live')}: <strong class="mono" style="color:#fbbf24;">${baseSet.size}</strong>
        </span>
        <span style="opacity:0.35;">→</span>
        <span style="color:var(--text-secondary);">
          ${t('Pre-Build Vorschau', 'Pre-Build Preview')}: <strong class="mono" style="color:#38bdf8;">${simSet.size}</strong> / ${nodes.length}
        </span>
        <span class="pill mono" style="font-size:0.86em;color:#7dd3fc;border-color:rgba(56,189,248,0.38);" title="${t('Gesamte Daevanion-SP über alle 7 Empyrean-Lord Boards', 'Total Daevanion SP across all 7 Empyrean Lord boards')}">
          💠 ${t('Alle 7 Boards', 'All 7 Boards')}: <strong>${daevSp.totalOpenAll7}</strong> / ${daevSp.maxSpCap} SP
        </span>
        ${boardAdded > 0 ? `<span class="badge" style="background:rgba(34,197,94,0.16);color:#4ade80;border-color:rgba(34,197,94,0.45);">+${boardAdded} ${t('hinzugefügt', 'added')}</span>` : ''}
        ${boardRemoved > 0 ? `<span class="badge" style="background:rgba(239,68,68,0.16);color:#f87171;border-color:rgba(239,68,68,0.45);">−${boardRemoved} ${t('entfernt', 'removed')}</span>` : ''}
        <span class="muted" style="margin-left:auto;font-size:0.88em;">
          ${t('Mausrad = Zoom · Ziehen = Schwenken · Klick = Node umschalten', 'Mouse wheel = Zoom · Drag = Pan · Click = Toggle node')}
        </span>
      </div>
    </div>

    <!-- Full-Width Big Interactive Constellation Board Canvas (min-height: 760px) -->
    <div class="card" style="padding:14px;margin-bottom:12px;">
      <div class="daev-board-toolbar">
        <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;">
          <h4 style="font-size:0.96rem;">${esc(detail?.boardName || `Board #${ui.activeBoardId}`)}</h4>
          <div style="display:flex;gap:8px;font-size:0.72em;color:var(--text-muted);flex-wrap:wrap;">
            <span><span style="color:#38bdf8;">━</span> ${t('Geskillter Pfad', 'Skilled Path')}</span>
            <span><span style="color:#4ade80;">━</span> ${t('Vorschau +', 'Preview +')}</span>
            <span><span style="color:#ef4444;">■</span> Heroic</span>
            <span><span style="color:#f59e0b;">■</span> Unique</span>
            <span><span style="color:#38bdf8;">■</span> Special</span>
            <span><span style="color:#60a5fa;">■</span> Rare</span>
          </div>
        </div>
        ${zoomControlsHtml}
      </div>

      ${ui.boardLoading
        ? `<div style="padding:84px;text-align:center;color:var(--text-secondary);">${t('Lade echtes 225-Node-Raster von PlayNC…', 'Loading real 225-node constellation from PlayNC…')}</div>`
        : renderConstellationBoardCanvas(nodes, simSet, baseSet, ctx, detail?.boardName || '')}
    </div>

    <!-- Node Inspector -->
    <div class="card" style="padding:13px 15px;margin-bottom:12px;">
      <h4 style="font-size:0.88rem;margin-bottom:8px;">🔎 ${t('Node-Inspektor', 'Node Inspector')}</h4>
      ${renderNodeInspectorContent(inspected, simSet, baseSet, ctx)}
    </div>

    <!-- Full-Width ALL BOARDS · TOTALS Summary Card -->
    ${(() => {
      const skillLookup = buildPbSkillIconLookup();
      const loadedBoardsCount = Object.keys(ui.boardsData || {}).length;
      const totalBoards = charBoards.length || 7;
      const daevSkillList = Array.from(bonuses.daevSkillBonuses.values())
        .sort((a, b) => b.total - a.total || a.name.localeCompare(b.name));
      return `
        <div class="daev-all-boards-totals">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:12px;">
            <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;">
              <span style="font-size:0.8rem;font-weight:900;letter-spacing:0.1em;text-transform:uppercase;color:#f8fafc;">
                💠 ${t('ALLE BOARDS · GESAMT', 'ALL BOARDS · TOTALS')}
              </span>
              <span class="badge mono" style="font-size:0.7rem;padding:2px 8px;background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.4);">
                ${daevSp.totalOpenAll7} ${t(`Nodes über ${totalBoards} Boards freigeschaltet`, `nodes unlocked across ${totalBoards} boards`)}
              </span>
              <span class="pill mono" style="font-size:0.7rem;color:${bonuses.deltaNodes >= 0 ? '#4ade80' : '#f87171'};">
                ${bonuses.deltaNodes >= 0 ? `+${bonuses.deltaNodes}` : bonuses.deltaNodes} ${t('Vorschau-Delta', 'preview delta')}
              </span>
              <span class="muted mono" style="font-size:0.69rem;">(${loadedBoardsCount}/${totalBoards} ${t('Boards geladen', 'boards loaded')})</span>
            </div>
            ${loadedBoardsCount < totalBoards ? `
              <button type="button" class="btn btn-xs btn-primary" data-pb-load-all-boards ${ui.loadingAllBoards ? 'disabled' : ''}>
                ${ui.loadingAllBoards ? `⏳ ${t('Lade alle 7 Boards…', 'Loading all 7 boards…')}` : `↻ ${t('Alle 7 Boards laden', 'Load all 7 boards')}`}
              </button>` : ''}
          </div>

          <div style="margin-bottom:14px;">
            <div style="font-size:0.68rem;font-weight:800;letter-spacing:0.09em;text-transform:uppercase;color:#5eead4;margin-bottom:7px;">
              ◈ ${t('STATS', 'STATS')} (${statSummary.length})
            </div>
            ${statSummary.length > 0
              ? `<div class="daev-totals-stats-grid">
                  ${statSummary.map((st) => `
                    <div class="daev-totals-stat-pill">
                      <span style="color:#cbd5e1;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(st.label)}">${esc(st.label)}</span>
                      <strong class="mono" style="color:${st.value >= 0 ? '#5eead4' : '#fca5a5'};flex-shrink:0;">${st.value >= 0 ? '+' : ''}${st.value}${st.unit}</strong>
                    </div>`).join('')}
                </div>`
              : `<div class="muted" style="font-size:0.76rem;">${t('Aktiviere Nodes im Board oder lade alle 7 Boards, um aggregierte Stats zu sehen.', 'Toggle nodes or load all 7 boards to see aggregated stats.')}</div>`}
          </div>

          <div>
            <div style="font-size:0.68rem;font-weight:800;letter-spacing:0.09em;text-transform:uppercase;color:#38bdf8;margin-bottom:7px;">
              ⚡ ${t('SKILL-STUFEN', 'SKILL LEVELS')} (${daevSkillList.length})
            </div>
            ${daevSkillList.length > 0
              ? `<div class="daev-totals-skills-grid">
                  ${daevSkillList.map((sb) => {
                    const ic = resolveSkillIconUrl(sb.name, '') || lookupPbSkillIcon(skillLookup, sb.name);
                    return `
                      <div class="daev-totals-skill-item" title="${esc(sb.name)} +${sb.total}">
                        ${ic
                          ? `<img src="${esc(ic)}" alt="" referrerpolicy="no-referrer" style="width:28px;height:28px;border-radius:6px;object-fit:cover;border:1px solid rgba(56,189,248,0.55);flex-shrink:0;" onerror="this.style.display='none';" />`
                          : `<span style="width:28px;height:28px;border-radius:6px;display:grid;place-items:center;background:rgba(56,189,248,0.16);border:1px solid rgba(56,189,248,0.4);color:#38bdf8;flex-shrink:0;">⚡</span>`}
                        <span style="font-size:0.77rem;font-weight:700;color:#f1f5f9;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;flex:1;min-width:0;">${esc(sb.name)}</span>
                        <span class="mono" style="font-size:0.82rem;font-weight:900;color:#38bdf8;text-shadow:0 0 8px rgba(56,189,248,0.45);flex-shrink:0;">+${sb.total}</span>
                      </div>`;
                  }).join('')}
                </div>`
              : `<div class="muted" style="font-size:0.76rem;">${t('Keine Skill-Level Boni in den geladenen Boards aktiv.', 'No skill level bonuses active in loaded boards yet.')}</div>`}
          </div>
        </div>`;
    })()}
  `;
}

function resolveSkillIconUrl(skillName, fallbackUrl = '') {
  if (hasValidIconUrl(fallbackUrl)) return fallbackUrl;
  const low = String(skillName || '').toLowerCase();
  const match = ui.skills.find((s) => String(s.name || '').toLowerCase() === low);
  if (hasValidIconUrl(match?.iconUrl)) return match.iconUrl;
  return '';
}

function renderArcanasTab(bonuses, ctx) {
  const t = ctx.t || ((de, en) => en);
  const regularSkillNames = Array.from(new Set(
    ui.skills.filter((s) => !isStigmaOrDpSkill(s, ui.importedChar)).map((s) => s.name).filter(Boolean)
  ));

  const allSetNames = Array.from(new Set([
    ...Object.keys(ARCANA_SETS),
    ...ui.arcanas.map((a) => a?.setName).filter((s) => s && s !== 'None')
  ]));

  const arcanaStatList = Array.from(bonuses.arcanaStatTotals.entries())
    .map(([k, v]) => {
      const [label, unit] = k.split('|');
      return { label, value: Math.round(v * 10) / 10, unit };
    })
    .sort((a, b) => b.value - a.value);

  const arcanaSkillList = Array.from(bonuses.arcanaSkillBonuses.values())
    .sort((a, b) => b.total - a.total || a.name.localeCompare(b.name));

  const hasLiveCharArcanas = Boolean(
    (ui.liveArcanas && ui.liveArcanas.length > 0) ||
    (ctx.state?.myCharacter?.profile?.arcanas?.length > 0)
  );
  const liveCharLabel = ui.importedCharName || ctx.state?.myCharacter?.name || '';

  const metaSets = Array.isArray(ui.metaGuide?.bestArcanaSets) ? ui.metaGuide.bestArcanaSets : [
    '4pc Punishing Overture + 2pc Magic Armor (PvE DPS)',
    '4pc Punishing Overture + 2pc Vigor (Melee/Physical PvE)',
    '4pc Punishing Overture + 2pc Protected Soul (Abyss PvP)'
  ];
  const rawMetaTargets = Array.isArray(ui.metaGuide?.targetArcanaSkills) ? ui.metaGuide.targetArcanaSkills : regularSkillNames.slice(0, 5);
  const metaTargetSkills = rawMetaTargets.filter((name) => {
    const low = String(name || '').trim().toLowerCase();
    if (!low) return false;
    const match = ui.skills.find((s) => String(s.name || '').trim().toLowerCase() === low);
    if (match) return !isStigmaOrDpSkill(match, ui.importedChar);
    return !KNOWN_STIGMA_NAMES.has(low);
  });

  return `
    <!-- Combined Arcana Summary: Set Bonuses + Total Empyrean/Sub-Stats + Total Skill Level Bonuses -->
    <div class="card" style="padding:14px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:flex-start;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:11px;">
        <div>
          <h4 style="font-size:0.95rem;margin-bottom:4px;">🃏 ${t('6-Slot Arkana Deck & Gesamt-Boni', '6-Slot Arcana Deck & Combined Totals')}</h4>
          <div style="font-size:0.75em;color:var(--text-muted);">
            ${t(
              'Exakte In-Game Skill-Pools pro Slot (keine Stigmas, keine Duplikate pro Karte, Seltenheits-Limit 1–5 Rolls, echte Empyrean-Lord Stats).',
              'Authentic in-game skill pools per slot (no Stigmas, no duplicates per card, rarity-capped 1–5 rolls, authentic Empyrean Lord stats).'
            )}
          </div>
        </div>
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          <button type="button" class="btn btn-sm ${hasLiveCharArcanas ? 'btn-primary' : ''}" data-pb-load-live-arcanas>
            ↻ ${liveCharLabel ? t(`Live von ${liveCharLabel} laden`, `Load Live (${liveCharLabel})`) : t('Live Arkanas laden', 'Load Live Arcanas')}
          </button>
          <button type="button" class="btn btn-sm" data-pb-apply-meta-arcanas>
            ✨ ${t('Meta 4+2 Deck', 'Meta 4+2 Deck')}
          </button>
          <button type="button" class="btn btn-ghost btn-sm" data-pb-reset-arcanas style="border:1px solid var(--border-subtle);">
            ↺ ${t('Zurücksetzen', 'Reset')}
          </button>
        </div>
      </div>

      <div class="grid-3" style="gap:10px;">
        <!-- Active Set Bonuses -->
        <div class="panel" style="padding:10px 12px;">
          <div style="font-size:0.69em;text-transform:uppercase;color:#fbbf24;font-weight:700;margin-bottom:6px;">
            ${t('Aktive Set-Boni', 'Active Set Bonuses')}
          </div>
          ${bonuses.activeSetBonuses.length > 0
            ? `<div style="display:flex;flex-direction:column;gap:6px;">
                ${bonuses.activeSetBonuses.map((sb) => `
                  <div style="padding:6px 8px;border-radius:6px;border:1px solid ${sb.color}55;background:${sb.color}12;">
                    <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:2px;">
                      <strong style="color:${sb.color};font-size:0.82em;">${esc(sb.name)}</strong>
                      <span class="badge mono" style="background:${sb.color}28;color:${sb.color};border:1px solid ${sb.color}66;font-size:0.68em;">${sb.count}/6</span>
                    </div>
                    ${sb.tiers.map((tr) => `<div style="font-size:0.72em;color:var(--text-primary);line-height:1.35;"><strong>${t(`${tr.pc}er:`, `${tr.pc}pc:`)}</strong> ${esc(t(tr.de, tr.en))}</div>`).join('')}
                  </div>`).join('')}
              </div>`
            : `<div style="font-size:0.76em;color:var(--text-muted);">${t('Wähle mind. 2 gleiche Sets für einen Set-Bonus.', 'Select at least 2 matching sets to activate a set bonus.')}</div>`}
        </div>

        <!-- Combined Arcana Stats -->
        <div class="panel" style="padding:10px 12px;">
          <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:6px;">
            <span style="font-size:0.69em;text-transform:uppercase;color:#38bdf8;font-weight:700;">${t('Gesamte Arkana-Stats', 'Combined Arcana Stats')}</span>
            <span class="mono muted" style="font-size:0.69em;">${arcanaStatList.length} Stats</span>
          </div>
          ${arcanaStatList.length > 0
            ? `<div style="display:flex;flex-wrap:wrap;gap:5px;">
                ${arcanaStatList.map((st) => `
                  <span class="pill mono" style="font-size:0.72em;padding:2px 7px;border-color:rgba(56,189,248,0.35);">
                    ${esc(st.label)} <strong style="color:#38bdf8;">+${st.value}${st.unit}</strong>
                  </span>`).join('')}
              </div>`
            : `<div style="font-size:0.76em;color:var(--text-muted);">${t('Füge Empyrean- oder Sub-Stats in den 6 Slots hinzu.', 'Add Empyrean or sub-stats in the 6 slots below.')}</div>`}
        </div>

        <!-- Combined Arcana Skill Bonuses -->
        <div class="panel" style="padding:10px 12px;">
          <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:6px;">
            <span style="font-size:0.69em;text-transform:uppercase;color:#4ade80;font-weight:700;">${t('Gesamte Skill-Boni', 'Combined Skill Bonuses')}</span>
            <span class="badge mono" style="background:rgba(74,222,128,0.16);color:#4ade80;border:1px solid rgba(74,222,128,0.4);font-size:0.69em;">+${bonuses.totalArcanaSkillBonusLevels} Lv.</span>
          </div>
          ${arcanaSkillList.length > 0
            ? `<div style="display:flex;flex-wrap:wrap;gap:5px;">
                ${arcanaSkillList.map((sk) => {
                  const ic = resolveSkillIconUrl(sk.name, sk.iconUrl);
                  return `
                    <span class="badge" style="background:rgba(74,222,128,0.12);color:#86efac;border:1px solid rgba(74,222,128,0.38);font-size:0.72em;gap:4px;">
                      ${ic ? `<img src="${esc(ic)}" referrerpolicy="no-referrer" style="width:14px;height:14px;border-radius:3px;object-fit:cover;" onerror="this.style.display='none';" />` : '⚡'}
                      <span>${esc(sk.name)}</span>
                      <strong class="mono" style="color:#4ade80;">+${sk.total}</strong>
                    </span>`;
                }).join('')}
              </div>`
            : `<div style="font-size:0.76em;color:var(--text-muted);">${t('Keine Skill-Level Rolls konfiguriert.', 'No skill level rolls configured.')}</div>`}
        </div>
      </div>
    </div>

    <!-- 6-Column Vertical Tarot-Style Arcana Meta Showcase (Click any card to edit rolls & stats below, or click level pips directly!) -->
    <div class="a2-arcana-tarot-grid" style="margin-bottom:12px;">
      ${ARCANA_SLOTS.map((meta, idx) => {
        const slot = ui.arcanas[idx] || normalizeArcanaFromSaved(null, meta);
        const r = strictRarity(slot.rarity);
        const stats = Array.isArray(slot.rolledStats) ? slot.rolledStats : [];
        const subs = Array.isArray(slot.subSkills) ? slot.subSkills : [];
        const enchant = Math.max(0, Math.min(20, Number(slot.enchantLevel || 0)));
        const exceed = Math.max(0, Math.min(10, Number(slot.exceedLevel || 0)));
        const slotLabel = t(meta.labelDe, meta.labelEn);
        const cardTitle = slot.itemName || `${slotLabel} ${t('Arkana', 'Arcana')}`;
        const primaryStat = stats[0] || null;
        const primaryStatChip = primaryStat
          ? `${primaryStat.name} +${Math.round((Number(primaryStat.value || 0) + Number(primaryStat.extra || 0)) * 10) / 10}${primaryStat.unit || ''}`
          : '';
        const metaKeySet = new Set(metaTargetSkills.map((n) => normalizePbSkillKey(n)).filter(Boolean));
        let metaHits = 0;
        let totalLv = 0;
        const annotated = subs.map((ss, sIdx) => {
          const nk = normalizePbSkillKey(ss.skillName);
          let onMeta = false;
          if (nk && metaKeySet.size > 0) {
            if (metaKeySet.has(nk)) onMeta = true;
            else {
              for (const mk of metaKeySet) {
                if (mk.length >= 4 && (nk.includes(mk) || mk.includes(nk))) { onMeta = true; break; }
              }
            }
          }
          if (onMeta) metaHits += 1;
          totalLv += Number(ss.bonusLevel || 1);
          return { ...ss, sIdx, onMeta };
        });
        const displayHits = Math.min(4, metaHits);
        let verdict = 'craft';
        let verdictIcon = '✦';
        let verdictText = t('Neu herstellen', 'Craft a new one');
        if (subs.length > 0 && (metaHits >= 3 || (metaHits >= 2 && totalLv >= 7))) {
          verdict = 'meta'; verdictIcon = '✓'; verdictText = t('Auf Meta', 'On meta');
        } else if (subs.length > 0 && (metaHits >= 2 || (metaHits >= 1 && totalLv >= 5))) {
          verdict = 'keep'; verdictIcon = '🔒'; verdictText = t('Behalten', 'Keep');
        }
        const isSelected = Number(ui.selectedArcanaIdx || 0) === idx;
        const radialCol = r.key === 'heroic' ? 'rgba(239,68,68,0.28)' : r.key === 'unique' ? 'rgba(245,158,11,0.28)' : r.key === 'special' ? 'rgba(56,189,248,0.26)' : 'rgba(148,163,184,0.18)';
        const emptyPad = Math.max(0, 4 - annotated.length);

        return `
          <div class="a2-arcana-tarot-card${isSelected ? ' is-selected' : ''}" data-pb-select-arcana="${idx}"
            style="--arc-border:${r.border};--arc-hover-border:${r.color};--arc-glow:${r.color}44;--arc-radial:${radialCol};cursor:pointer;"
            title="${t('Klicken, um diesen Arkana-Slot unten interaktiv zu bearbeiten', 'Click to edit this Arcana slot interactively below')}">
            <div class="a2-arcana-tarot-art-wrap">
              <span class="a2-arcana-slot-corner">${esc(slotLabel)}</span>
              ${enchant > 0 ? `<span class="a2-arcana-enchant-badge">+${enchant}</span>` : ''}
              <div class="a2-arcana-tarot-frame">
                <div class="a2-arcana-tarot-frame-inner">
                  ${hasValidIconUrl(slot.iconUrl)
                    ? `<img src="${esc(slot.iconUrl)}" alt="${esc(cardTitle)}" referrerpolicy="no-referrer"
                        onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                       <span style="display:none;font-size:1.85rem;">${meta.icon}</span>`
                    : `<span style="font-size:1.85rem;">${meta.icon}</span>`}
                  <div class="a2-arcana-tarot-vignette"></div>
                </div>
              </div>
              ${exceed > 0 ? `<div class="a2-exceed-diamonds" style="position:absolute;bottom:4px;left:50%;transform:translateX(-50%);font-size:0.55rem;z-index:3;">${Array.from({ length: Math.min(5, exceed) }, () => '<span class="a2-exceed-diamond lit">♦</span>').join('')}</div>` : ''}
            </div>

            <div class="a2-arcana-tarot-body">
              <div class="a2-arcana-tarot-title" title="${esc(cardTitle)}">${esc(String(cardTitle).toUpperCase())}</div>
              <div class="a2-arcana-tarot-chips">
                ${slot.setName && slot.setName !== 'None' ? `<span class="a2-arcana-tarot-chip">✦ ${esc(slot.setName)}</span>` : ''}
                ${primaryStatChip ? `<span class="a2-arcana-tarot-chip" style="background:rgba(56,189,248,0.1);border-color:rgba(56,189,248,0.28);color:#bae6fd;">${esc(primaryStatChip)}</span>` : ''}
              </div>

              <div class="a2-arcana-diamond-meter">
                <span class="a2-arcana-diamonds" aria-hidden="true">
                  ${[1, 2, 3, 4].map((d) => `<span class="${d <= displayHits ? 'is-lit' : 'is-dim'}">◆</span>`).join('')}
                </span>
                <span>${displayHits} ${t('von 4 Meta-Skills', 'of 4 best skills')}</span>
              </div>

              <div class="a2-arcana-skill-list">
                ${annotated.slice(0, 5).map((ss) => {
                  const skIcon = resolveSkillIconUrl(ss.skillName, ss.iconUrl);
                  const lv = Math.max(1, Math.min(5, Number(ss.bonusLevel || 1)));
                  const pips = [1, 2, 3, 4].map((p) => `<span class="a2-arcana-level-pip${p <= lv ? ' is-on' : ''}"></span>`).join('');
                  return `
                    <div class="a2-arcana-skill-row ${ss.onMeta ? 'is-meta' : 'is-offmeta'}" data-pb-cycle-arc-lvl="${idx}:${ss.sIdx}"
                      title="${t('Klicken, um Roll-Stufe (+1 bis +4) schnell umzuschalten', 'Click to quick-cycle roll level (+1 to +4)')}">
                      <div style="display:flex;align-items:center;gap:5px;min-width:0;flex:1;">
                        ${skIcon
                          ? `<img src="${esc(skIcon)}" alt="" referrerpolicy="no-referrer" style="width:19px;height:19px;border-radius:4px;object-fit:cover;border:1px solid ${ss.onMeta ? 'rgba(52,211,153,0.6)' : 'rgba(148,163,184,0.3)'};flex-shrink:0;" onerror="this.style.display='none';" />`
                          : `<span style="width:19px;height:19px;border-radius:4px;display:grid;place-items:center;font-size:0.7rem;background:rgba(15,23,42,0.8);color:${ss.onMeta ? '#34d399' : '#94a3b8'};flex-shrink:0;">⚡</span>`}
                        <span style="font-size:0.7rem;font-weight:${ss.onMeta ? '700' : '600'};color:${ss.onMeta ? '#f8fafc' : '#cbd5e1'};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(ss.skillName)}</span>
                      </div>
                      <div style="display:flex;align-items:center;gap:4px;flex-shrink:0;">
                        <span class="a2-arcana-level-pips">${pips}</span>
                        <span class="mono" style="font-size:0.68rem;font-weight:800;color:${ss.onMeta ? '#6ee7b7' : '#7dd3fc'};">+${lv}</span>
                      </div>
                    </div>`;
                }).join('')}
                ${Array.from({ length: emptyPad }, () => `
                  <div class="a2-arcana-skill-row is-empty">
                    <span style="font-size:0.66rem;color:var(--text-muted);">+ ${t('Roll bearbeiten', 'Edit roll')}</span>
                  </div>`).join('')}
              </div>
            </div>

            <div class="a2-arcana-verdict a2-arcana-verdict--${verdict}">
              <span>${verdictIcon}</span>
              <span>${esc(verdictText)}</span>
            </div>
          </div>`;
      }).join('')}
    </div>

    <!-- Interactive Selected Arcana Slot Editor (Full Slot-Rules Editor: Zero Stigmas, Zero Duplicates, Rarity Roll Caps) -->
    <div style="margin-bottom:12px;">
      ${(() => {
        const idx = Math.max(0, Math.min(ARCANA_SLOTS.length - 1, Number(ui.selectedArcanaIdx || 0)));
        const meta = ARCANA_SLOTS[idx];
        const slot = ui.arcanas[idx] || normalizeArcanaFromSaved(null, meta);
        const r = strictRarity(slot.rarity);
        const stats = Array.isArray(slot.rolledStats) ? slot.rolledStats : [];
        const subs = Array.isArray(slot.subSkills) ? slot.subSkills : [];
        const hasLiveSlot = Boolean(ui.liveArcanas?.[idx]);
        const enchant = Math.max(0, Math.min(20, Number(slot.enchantLevel || 0)));
        const exceed = Math.max(0, Math.min(10, Number(slot.exceedLevel || 0)));
        const cardTitle = slot.itemName || `${t(meta.labelDe, meta.labelEn)} ${t('Arkana', 'Arcana')}`;
        const slotSkillSum = subs.reduce((acc, s) => acc + Number(s.bonusLevel || 0), 0);

        const slotPool = getArcanaSlotSkillPool(meta.key, ui.className, ui.skills, ui.importedChar);
        const slotPoolNames = slotPool.map((sk) => sk.name);
        const slotPoolLower = new Set(slotPoolNames.map((n) => n.toLowerCase()));
        const maxRolls = getArcanaMaxSkillRolls(slot.rarity);
        const usedSkillLower = new Set(subs.map((s) => String(s.skillName || '').toLowerCase()).filter(Boolean));
        const hasUnusedPoolSkill = slotPool.some((sk) => !usedSkillLower.has(sk.name.toLowerCase()));
        const canAddRoll = subs.length < maxRolls && hasUnusedPoolSkill;
        const poolBadgeText = getArcanaPoolBadgeText(meta, slotPool.length, t);

        const poolColor = meta.poolType === 'activeA' || meta.poolType === 'activeB'
          ? '#60a5fa'
          : meta.poolType === 'passiveA' || meta.poolType === 'passiveB'
            ? '#38bdf8'
            : meta.poolType === 'scalesHybrid'
              ? '#c084fc'
              : '#fbbf24';

        return `
          <div class="card" style="padding:13px 15px;border:1px solid ${r.border};background:linear-gradient(180deg, ${r.bg} 0%, rgba(14,19,32,0.95) 44%);display:flex;flex-direction:column;gap:10px;">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;padding-bottom:8px;border-bottom:1px solid rgba(148,163,184,0.14);">
              <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                <span style="font-size:0.74rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#7dd3fc;">✎ ${t('Slot-Editor', 'Slot Editor')}:</span>
                ${ARCANA_SLOTS.map((m, i) => `
                  <button type="button" data-pb-select-arcana="${i}" class="btn btn-xs ${i === idx ? 'btn-primary' : 'btn-ghost'}" style="${i === idx ? '' : 'border:1px solid var(--border-subtle);'}padding:2px 8px;font-size:0.72rem;">
                    ${m.icon} ${t(m.labelDe, m.labelEn)}
                  </button>`).join('')}
              </div>
              <div style="display:flex;align-items:center;gap:5px;flex-shrink:0;">
                <select class="select" data-arc-rarity="${idx}" style="width:auto;padding:3px 7px;font-size:0.74em;color:${r.text};border-color:${r.border};font-weight:700;">
                  <option value="Heroic" ${r.label === 'Heroic' ? 'selected' : ''}>Heroic (5)</option>
                  <option value="Unique" ${r.label === 'Unique' ? 'selected' : ''}>Unique (4)</option>
                  <option value="Special" ${r.label === 'Special' ? 'selected' : ''}>Special (3)</option>
                  <option value="Rare" ${r.label === 'Rare' ? 'selected' : ''}>Rare (2)</option>
                  <option value="Common" ${r.label === 'Common' ? 'selected' : ''}>Common (1)</option>
                </select>
                ${hasLiveSlot ? `<button type="button" class="btn btn-ghost btn-xs" data-arc-reset-slot="${idx}" title="${t('Diesen Slot auf Live-Charakter zurücksetzen', 'Reset this slot to live character')}" style="padding:3px 7px;border:1px solid var(--border-subtle);">↺ Live</button>` : ''}
              </div>
            </div>

            <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;">
              <div style="display:flex;align-items:center;gap:9px;min-width:0;">
                ${hasValidIconUrl(slot.iconUrl)
                  ? `<img src="${esc(slot.iconUrl)}" referrerpolicy="no-referrer" style="width:38px;height:38px;border-radius:8px;border:1.5px solid ${r.border};background:rgba(0,0,0,0.45);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                  : `<div style="width:38px;height:38px;border-radius:8px;border:1.5px solid ${r.border};background:${r.bg};display:grid;place-items:center;font-size:1.15rem;flex-shrink:0;">${meta.icon}</div>`}
                <div style="min-width:0;">
                  <div style="font-weight:800;font-size:0.9rem;color:${r.text};">
                    ${enchant > 0 ? `<span class="mono">+${enchant} </span>` : ''}${esc(cardTitle)}
                  </div>
                  <div style="font-size:0.72em;color:var(--text-muted);display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                    <span>${t(meta.labelDe, meta.labelEn)} #${meta.pos}</span>
                    ${slot.itemLevel > 0 ? `<span class="mono">· iLvl ${slot.itemLevel}</span>` : ''}
                    ${exceed > 0 ? `<span class="mono" style="color:#38bdf8;">· ♦+${exceed}</span>` : ''}
                    ${slotSkillSum > 0 ? `<span class="mono" style="color:#4ade80;font-weight:700;">· +${slotSkillSum} Sk</span>` : ''}
                  </div>
                </div>
              </div>
              <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
                <span class="badge" style="font-size:0.66em;padding:2px 7px;color:${poolColor};background:${poolColor}16;border:1px solid ${poolColor}48;">🎯 ${esc(poolBadgeText)}</span>
                <span class="badge" style="font-size:0.66em;padding:2px 7px;color:#7dd3fc;background:rgba(56,189,248,0.12);border:1px solid rgba(56,189,248,0.35);">✦ ${esc(t(meta.lordHintDe, meta.lordHintEn))}</span>
              </div>
            </div>

            <div style="display:grid;grid-template-columns:1fr 86px 80px;gap:8px;align-items:end;">
              <div style="min-width:0;">
                <label style="font-size:0.66em;text-transform:uppercase;color:var(--text-muted);display:block;margin-bottom:2px;">${t('Arkana-Set', 'Arcana Set')}</label>
                <select class="select" data-arc-set="${idx}" style="width:100%;padding:4px 7px;font-size:0.79em;">
                  <option value="None" ${!slot.setName || slot.setName === 'None' ? 'selected' : ''}>${t('Kein Set', 'No Set')}</option>
                  ${allSetNames.map((sn) => `<option value="${esc(sn)}" ${slot.setName === sn ? 'selected' : ''}>${esc(sn)}</option>`).join('')}
                </select>
              </div>
              <div>
                <label style="font-size:0.66em;text-transform:uppercase;color:var(--text-muted);display:block;margin-bottom:2px;">${t('Verst.', 'Enchant')}</label>
                <input type="number" class="input mono" data-arc-enchant="${idx}" min="0" max="20" value="${enchant}" style="width:100%;padding:4px 6px;font-size:0.79em;text-align:center;" />
              </div>
              <div>
                <label style="font-size:0.66em;text-transform:uppercase;color:var(--text-muted);display:block;margin-bottom:2px;">Exceed</label>
                <input type="number" class="input mono" data-arc-exceed="${idx}" min="0" max="10" value="${exceed}" style="width:100%;padding:4px 6px;font-size:0.79em;text-align:center;" />
              </div>
            </div>

            <div class="grid-2" style="gap:12px;align-items:start;">
              <div class="panel" style="padding:9px 11px;">
                <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:6px;">
                  <span style="font-size:0.69em;text-transform:uppercase;color:#7dd3fc;font-weight:700;">
                    ${meta.isHalfValueLord ? t('Empyrean Lords (2× ½) & Sub-Stats', 'Empyrean Lords (2× ½) & Sub-Stats') : t('Empyrean Lord & Sub-Stats', 'Empyrean Lord & Sub-Stats')}
                  </span>
                  ${stats.length < 4 ? `<button type="button" class="btn btn-ghost btn-xs" data-arc-add-stat="${idx}" style="font-size:0.7em;padding:1px 7px;">+ Stat</button>` : ''}
                </div>
                <div style="display:flex;flex-direction:column;gap:5px;">
                  ${stats.map((st, stIdx) => {
                    const totalDisplay = Math.round((Number(st.value || 0) + Number(st.extra || 0)) * 10) / 10;
                    const canonLord = canonicalLordStat(st.name);
                    const isLordRow = Boolean(st.isMain || canonLord || stIdx < meta.maxLordStats);
                    const otherUsedLords = new Set(
                      stats.filter((_, otherIdx) => otherIdx !== stIdx).map((other) => canonicalLordStat(other.name)).filter(Boolean)
                    );
                    let optionsHtml = '';
                    let isImportedStat = false;
                    if (isLordRow) {
                      const allowedSet = new Set(meta.allowedLords);
                      const matchedAllowed = canonLord && allowedSet.has(canonLord) ? canonLord : '';
                      if (!matchedAllowed && st.name) {
                        isImportedStat = true;
                        optionsHtml += `<option value="${esc(st.name)}" selected>${esc(st.name)} (${t('In-Game Import', 'In-Game Import')})</option>`;
                      }
                      optionsHtml += meta.allowedLords.map((lordOpt) => {
                        const isSelectedOpt = matchedAllowed ? (matchedAllowed === lordOpt) : (st.name === lordOpt);
                        const isDup = !isSelectedOpt && otherUsedLords.has(lordOpt);
                        const suffix = meta.isHalfValueLord ? ' (½)' : '';
                        return `<option value="${esc(lordOpt)}" ${isSelectedOpt ? 'selected' : ''} ${isDup ? 'disabled' : ''}>${esc(lordOpt)}${suffix}${isDup ? ` · ${t('belegt', 'used')}` : ''}</option>`;
                      }).join('');
                    } else {
                      const inSubPresets = ARCANA_SUBSTAT_PRESETS.includes(st.name);
                      if (!inSubPresets && st.name) {
                        isImportedStat = true;
                        optionsHtml += `<option value="${esc(st.name)}" selected>${esc(st.name)} (${t('In-Game Import', 'In-Game Import')})</option>`;
                      }
                      optionsHtml += ARCANA_SUBSTAT_PRESETS.map((opt) =>
                        `<option value="${esc(opt)}" ${st.name === opt ? 'selected' : ''}>${esc(opt)}</option>`
                      ).join('');
                    }
                    return `
                      <div style="display:flex;align-items:center;gap:4px;">
                        <select class="select" data-arc-stat-name="${idx}:${stIdx}" style="flex:1;min-width:0;padding:3px 5px;font-size:0.75em;${isLordRow ? 'border-color:rgba(56,189,248,0.42);' : ''}">
                          ${optionsHtml}
                        </select>
                        ${isImportedStat ? `<span class="badge" style="font-size:0.6em;padding:1px 4px;color:#fbbf24;background:rgba(251,191,36,0.12);border-color:rgba(251,191,36,0.38);flex-shrink:0;">Import</span>` : ''}
                        <input type="number" step="any" class="input mono" data-arc-stat-val="${idx}:${stIdx}" value="${totalDisplay}"
                          style="width:58px;padding:3px 5px;font-size:0.75em;text-align:right;color:#7dd3fc;font-weight:700;" />
                        <select class="select mono" data-arc-stat-unit="${idx}:${stIdx}" style="width:42px;padding:3px 2px;font-size:0.73em;">
                          <option value="" ${st.unit !== '%' ? 'selected' : ''}>#</option>
                          <option value="%" ${st.unit === '%' ? 'selected' : ''}>%</option>
                        </select>
                        <button type="button" class="btn btn-ghost btn-xs" data-arc-rem-stat="${idx}:${stIdx}" style="padding:2px 5px;color:#f87171;">✕</button>
                      </div>`;
                  }).join('')}
                  ${stats.length === 0 ? `<div style="font-size:0.73em;color:var(--text-muted);">${t('Klicke "+ Stat" für Empyrean-/Sub-Stat', 'Click "+ Stat" to add Empyrean/sub-stat')}</div>` : ''}
                </div>
              </div>

              <div class="panel" style="padding:9px 11px;">
                <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:6px;gap:6px;">
                  <span style="font-size:0.69em;text-transform:uppercase;color:#86efac;font-weight:700;">${t('Skill-Level Rolls', 'Skill Level Rolls')} (${subs.length}/${maxRolls})</span>
                  ${canAddRoll
                    ? `<button type="button" class="btn btn-ghost btn-xs" data-arc-add-skill="${idx}" style="font-size:0.7em;padding:1px 7px;">+ Roll</button>`
                    : `<span class="mono muted" style="font-size:0.65em;">${subs.length >= maxRolls ? `Max ${maxRolls} (${r.label})` : t('Pool voll', 'Pool full')}</span>`}
                </div>
                <div style="display:flex;flex-direction:column;gap:5px;">
                  ${subs.map((ss, sIdx) => {
                    const skIcon = resolveSkillIconUrl(ss.skillName, ss.iconUrl);
                    const curLow = String(ss.skillName || '').toLowerCase();
                    const isInSlotPool = curLow && slotPoolLower.has(curLow);
                    const usedOnOtherRows = new Set(
                      subs.filter((_, otherIdx) => otherIdx !== sIdx).map((other) => String(other.skillName || '').toLowerCase()).filter(Boolean)
                    );
                    return `
                      <div style="display:flex;align-items:center;gap:4px;">
                        ${skIcon
                          ? `<img src="${esc(skIcon)}" referrerpolicy="no-referrer" style="width:20px;height:20px;border-radius:4px;border:1px solid rgba(74,222,128,0.4);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                          : `<span style="width:20px;height:20px;display:grid;place-items:center;font-size:0.75em;color:#4ade80;flex-shrink:0;">⚡</span>`}
                        <select class="select" data-arc-skill-name="${idx}:${sIdx}" style="flex:1;min-width:0;padding:3px 5px;font-size:0.75em;">
                          ${!isInSlotPool && ss.skillName ? `<option value="${esc(ss.skillName)}" selected>${esc(ss.skillName)} (${t('In-Game Import', 'In-Game Import')})</option>` : ''}
                          ${slotPoolNames.map((n) => {
                            const lowN = n.toLowerCase();
                            const isSelectedOpt = lowN === curLow;
                            const isDup = !isSelectedOpt && usedOnOtherRows.has(lowN);
                            return `<option value="${esc(n)}" ${isSelectedOpt ? 'selected' : ''} ${isDup ? 'disabled' : ''}>${esc(n)}${isDup ? ` · ${t('bereits gerollt', 'already rolled')}` : ''}</option>`;
                          }).join('')}
                        </select>
                        <select class="select mono" data-arc-skill-lvl="${idx}:${sIdx}" style="width:54px;padding:3px 4px;font-size:0.75em;color:#4ade80;font-weight:700;">
                          ${[1, 2, 3, 4, 5].map((lv) => `<option value="${lv}" ${Number(ss.bonusLevel) === lv ? 'selected' : ''}>+${lv}</option>`).join('')}
                        </select>
                        <button type="button" class="btn btn-ghost btn-xs" data-arc-rem-skill="${idx}:${sIdx}" style="padding:2px 5px;color:#f87171;">✕</button>
                      </div>`;
                  }).join('')}
                  ${subs.length === 0 ? `<div style="font-size:0.73em;color:var(--text-muted);">${t('Klicke "+ Roll" für Skill-Bonus', 'Click "+ Roll" to add skill bonus')}</div>` : ''}
                </div>
              </div>
            </div>
          </div>`;
      })()}
    </div>

    <div class="card" style="padding:14px 16px;">
      <h4 style="font-size:0.9rem;margin-bottom:8px;">✦ ${t('Meta Arkana Roll-Empfehlungen', 'Meta Arcana Roll Recommendations')} (${esc(ui.className)} · ${ui.mode.toUpperCase()})</h4>
      <div class="grid-2" style="gap:12px;">
        <div class="panel" style="padding:10px 12px;">
          <div style="font-size:0.72em;text-transform:uppercase;color:#fbbf24;font-weight:700;margin-bottom:5px;">${t('Beste Set-Kombinationen', 'Best Set Combinations')}</div>
          <div style="display:flex;flex-direction:column;gap:4px;font-size:0.8em;color:var(--text-secondary);">
            ${metaSets.map((s) => `<div>• ${esc(s)}</div>`).join('')}
          </div>
        </div>
        <div class="panel" style="padding:10px 12px;">
          <div style="font-size:0.72em;text-transform:uppercase;color:#4ade80;font-weight:700;margin-bottom:5px;">${t('Prioritäts-Skills zum Rollen (+2 / +3 · Nur reguläre Skills)', 'Priority Skills to Roll (+2 / +3 · Regular Skills Only)')}</div>
          <div style="display:flex;flex-wrap:wrap;gap:6px;">
            ${(metaTargetSkills.length > 0 ? metaTargetSkills : regularSkillNames.slice(0, 5)).map((sk, i) => `
              <span class="badge" style="background:rgba(74,222,128,0.14);color:#86efac;border:1px solid rgba(74,222,128,0.4);">
                #${i + 1} ${esc(sk)}
              </span>`).join('')}
          </div>
        </div>
      </div>
    </div>
  `;
}

// Strictly EXCLUDE Amulet / Offenbarungsamulett, Belt / Gürtel, Rune 1, and Rune 2 from ALL Soul Binding Rate calculations & piece tables!
function isExcludedFromSoulBinding(piece) {
  if (!piece) return false;
  const pos = Number(piece.slotPos || 0);
  // Exact PlayNC SlotPos: 17 = Belt, 22 = Amulet, 23 = Rune 1, 24 = Rune 2
  if (pos === 17 || pos === 22 || pos === 23 || pos === 24) return true;
  const slot = String(piece.slot || piece.slotName || '').trim().toLowerCase();
  const name = String(piece.itemName || piece.name || '').trim().toLowerCase();
  if (/(^|\b)(amulet|amulett|offenbarungsamulett|talisman|charm|belt|gürtel|guertel|waist|rune\s*1|rune\s*2|rune1|rune2|clash\s*rune|kampfrune)(\b|$)/i.test(slot)) {
    return true;
  }
  if (/(offenbarungsamulett|amulett|\bamulet\b|gürtel|guertel|\bbelt\b|clash\s*rune|kampfrune|\brune\s*[12]\b)/i.test(name)) {
    return true;
  }
  if (slot.includes('rune') || (pos >= 20 && name.includes('rune'))) {
    return true;
  }
  return false;
}

function getSoulBindingSlotWeight(piece) {
  const pos = Number(piece?.slotPos || 0);
  const s = String(piece?.slot || '').toLowerCase();
  if (pos === 1 || s.includes('main') || s.includes('hauptwaffe')) return 1.60;
  if (pos === 2 || s.includes('sub') || s.includes('off') || s.includes('guard') || s.includes('shield')) return 1.30;
  if (pos === 10 || s.includes('neck') || s.includes('halskette')) return 1.20;
  if (pos === 13 || pos === 14 || s.includes('ring')) return 1.18;
  if (pos === 11 || pos === 12 || s.includes('ear') || s.includes('ohrring')) return 1.15;
  if (pos === 15 || pos === 16 || s.includes('brace') || s.includes('armband')) return 1.12;
  if (pos === 3 || pos === 4 || pos === 19 || s.includes('helm') || s.includes('shoulder') || s.includes('cape') || s.includes('cloak')) return 1.05;
  if (pos === 5 || s.includes('torso') || s.includes('chest') || s.includes('brust')) return 1.00;
  if (pos === 7 || s.includes('glove') || s.includes('hand')) return 0.98;
  if (pos === 6 || s.includes('pant') || s.includes('leg') || s.includes('bein')) return 0.95;
  if (pos === 8 || s.includes('boot') || s.includes('shoe') || s.includes('stiefel')) return 0.92;
  return 0.95;
}

function computeFilteredSoulBindingScore(eligiblePieces, fallbackScore = 0) {
  if (!Array.isArray(eligiblePieces) || eligiblePieces.length === 0) {
    return Number(fallbackScore || 0);
  }
  let weightedSum = 0;
  let totalWeight = 0;
  for (const p of eligiblePieces) {
    const w = getSoulBindingSlotWeight(p);
    weightedSum += (Number(p.score) || 0) * w;
    totalWeight += w;
  }
  return totalWeight > 0 ? Math.round(weightedSum / totalWeight) : Number(fallbackScore || 0);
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

function resolveUpgradeTypeMeta(piece, t) {
  if (isClashRunePiece(piece)) {
    return {
      key: 'EnchantOnly',
      label: t('Nur Enchant', 'Enchant Only'),
      icon: '⚒',
      color: '#fb923c',
      bg: 'rgba(251,146,60,0.16)',
      border: 'rgba(251,146,60,0.55)'
    };
  }
  const raw = String(piece.upgradeType || '').toLowerCase();
  const rec = String(piece.recommendation || '').toLowerCase();
  if (raw === 'optimal' || (Number(piece.score || 0) >= 90 && !rec.includes('reroll') && !rec.includes('exceed'))) {
    return {
      key: 'Optimal',
      label: t('Optimal', 'Optimal'),
      icon: '✓',
      color: '#4ade80',
      bg: 'rgba(34,197,94,0.14)',
      border: 'rgba(34,197,94,0.5)'
    };
  }
  if (raw === 'exceed' || (rec.includes('exceed') && !rec.includes('reroll'))) {
    return {
      key: 'Exceed',
      label: 'Exceed',
      icon: '♦',
      color: '#38bdf8',
      bg: 'rgba(56,189,248,0.15)',
      border: 'rgba(56,189,248,0.55)'
    };
  }
  if (raw === 'socket' || rec.includes('theostone') || rec.includes('manastone')) {
    return {
      key: 'Socket',
      label: 'Manastones / Theostone',
      icon: '◆',
      color: '#2dd4bf',
      bg: 'rgba(45,212,191,0.15)',
      border: 'rgba(45,212,191,0.52)'
    };
  }
  if (raw === 'arcana') {
    return {
      key: 'Arcana',
      label: 'Arcana',
      icon: '🃏',
      color: '#facc15',
      bg: 'rgba(250,204,21,0.15)',
      border: 'rgba(250,204,21,0.55)'
    };
  }
  return {
    key: 'SoulBindReroll',
    label: 'Soul Binding Reroll',
    icon: '✦',
    color: '#c084fc',
    bg: 'rgba(192,132,252,0.16)',
    border: 'rgba(192,132,252,0.55)'
  };
}

function renderMetaTab(ctx) {
  const t = ctx.t || ((de, en) => en);
  const g = ui.metaGuide;

  const statPriority = Array.isArray(g?.statPriority) && g.statPriority.length > 0
    ? g.statPriority
    : (ui.mode === 'pvp'
      ? ['PvP Damage', 'Accuracy', 'Critical Hit', 'Combat Speed', 'PvP Defense', 'Max HP']
      : ['Damage Boost', 'Combat Speed', 'Weapon Damage Boost', 'Multi-Hit Chance', 'Critical Hit', 'Might']);

  const rawSlotRerolls = Array.isArray(g?.slotRerolls) && g.slotRerolls.length > 0
    ? g.slotRerolls
    : [
        { slot: t('Hauptwaffe & Nebenhand', 'Main Weapon & Guard'), idealLines: ['Damage Boost', 'Combat Speed', 'Weapon Damage Boost', 'Multi-Hit Chance', 'Might'], manastones: ['Attack', 'Critical Hit'] },
        { slot: t('Rüstung (Helm/Schulter/Brust)', 'Armor (Helm/Shoulder/Torso)'), idealLines: ['Damage Boost', 'Critical Damage Boost', 'Double Chance', 'Defense', 'HP'], manastones: ['Attack', 'Critical Hit', 'HP'] },
        { slot: t('Handschuhe & Stiefel', 'Gloves & Boots'), idealLines: ['Combat Speed', 'Critical Hit', 'Accuracy', 'Might'], manastones: ['Critical Hit', 'Accuracy'] },
        { slot: t('Ringe & Ohrringe', 'Rings & Earrings'), idealLines: ['Attack', 'Critical Hit', 'Damage Boost', 'Multi-Hit Chance', 'Accuracy'], manastones: ['Attack', 'Critical Hit'] },
        { slot: t('Halskette & Armband', 'Necklace & Bracelet'), idealLines: ['Attack', 'Damage Boost', 'Critical Hit', 'Combat Speed', 'HP'], manastones: ['Attack', 'Critical Hit'] }
      ];
  const slotRerolls = rawSlotRerolls
    .filter((sr) => !/^(amulet|amulett|offenbarungsamulett|belt|gürtel|guertel|rune\s*1|rune\s*2|clash\s*rune|kampfrune)$/i.test(String(sr?.slot || '').trim()))
    .map((sr) => ({
      ...sr,
      slot: String(sr?.slot || '')
        .replace(/,\s*(Gürtel|Belt)\s*&/gi, ' &')
        .replace(/\b(Gürtel|Belt|Amulett|Amulet)\s*[,/&]\s*/gi, '')
        .trim()
    }));

  const charSb = ui.mode === 'pvp' ? ui.importedChar?.resonancePvp : ui.importedChar?.resonancePve;
  const rawAllPieces = Array.isArray(charSb?.pieces) ? charSb.pieces : [];
  // Strictly EXCLUDE Amulet / Offenbarungsamulett, Belt / Gürtel, Rune 1 & Rune 2 from ALL Soul Binding Rate calculations & piece tables!
  const eligiblePieces = rawAllPieces.filter((p) => !isExcludedFromSoulBinding(p));
  const rawUpgrades = Array.isArray(charSb?.upgradePriority) ? charSb.upgradePriority : [];
  const charUpgrades = rawUpgrades.filter((p) => !isExcludedFromSoulBinding(p)).slice(0, 6);
  const arcanaAdvice = Array.isArray(charSb?.arcanaAdvice) ? charSb.arcanaAdvice : [];
  const rawStatRerollGuide = Array.isArray(charSb?.statRerollGuide) ? charSb.statRerollGuide : [];
  const statRerollGuide = rawStatRerollGuide.filter((note) =>
    !/(offenbarungsamulett|\bamulett?\b|\bgürtel\b|\bbelt\b|\brune\s*[12]\b|clash\s*rune|kampfrune)/i.test(String(note || ''))
  );
  const filteredOverallScore = charSb ? computeFilteredSoulBindingScore(eligiblePieces, charSb.overallScore) : 0;
  const overallTier = charSb ? soulBindingTierInfo(filteredOverallScore) : null;

  // Build equipment icon lookup so every Soul Binding row / upgrade / BiS slot shows authentic PlayNC item icons
  const importedEq = Array.isArray(ui.importedChar?.equipment) ? ui.importedChar.equipment : [];
  const eqByPos = new Map(importedEq.map((e) => [String(e.slotPos || ''), e]));
  const eqBySlot = new Map(importedEq.map((e) => [String(e.slot || '').trim().toLowerCase(), e]));
  const eqByName = new Map(importedEq.map((e) => [String(e.itemName || '').trim().toLowerCase(), e]));

  const resolvePieceIcon = (pc) => {
    if (!pc) return '';
    if (hasValidIconUrl(pc.iconUrl)) return pc.iconUrl;
    const match = eqByPos.get(String(pc.slotPos || ''))
      || eqBySlot.get(String(pc.slot || '').trim().toLowerCase())
      || eqByName.get(String(pc.itemName || '').trim().toLowerCase());
    return match && hasValidIconUrl(match.iconUrl) ? match.iconUrl : '';
  };

  const resolveSlotGlyph = (slotText) => {
    const s = String(slotText || '').toLowerCase();
    if (s.includes('main') || s.includes('waffe') || s.includes('weapon')) return '⚔';
    if (s.includes('sub') || s.includes('guard') || s.includes('shield')) return '🛡';
    if (s.includes('helm') || s.includes('kopf')) return '🪖';
    if (s.includes('shoulder') || s.includes('schulter')) return '❖';
    if (s.includes('torso') || s.includes('chest') || s.includes('brust') || s.includes('rüst') || s.includes('armor')) return '🥋';
    if (s.includes('pant') || s.includes('bein') || s.includes('greave')) return '👖';
    if (s.includes('glove') || s.includes('hand')) return '🧤';
    if (s.includes('boot') || s.includes('schuh')) return '🥾';
    if (s.includes('neck') || s.includes('hals')) return '📿';
    if (s.includes('ear') || s.includes('ohr')) return '✦';
    if (s.includes('ring')) return '💍';
    if (s.includes('brace') || s.includes('armband')) return '⭕';
    if (s.includes('cape') || s.includes('cloak') || s.includes('umhang')) return '🧣';
    if (s.includes('wing') || s.includes('flügel')) return '🪽';
    return '◈';
  };

  const resolveGroupIcons = (slotGroupText) => {
    const s = String(slotGroupText || '').toLowerCase();
    const icons = [];
    const pick = (pred) => {
      const found = importedEq.find((e) => pred(String(e.slot || '').toLowerCase()) && hasValidIconUrl(e.iconUrl));
      if (found && !icons.some((x) => x.iconUrl === found.iconUrl)) icons.push(found);
    };
    if (s.includes('weapon') || s.includes('waff') || s.includes('main')) {
      pick((sl) => sl.includes('main'));
      pick((sl) => sl.includes('sub'));
    }
    if (s.includes('armor') || s.includes('rüst') || s.includes('torso') || s.includes('helm')) {
      pick((sl) => sl.includes('torso'));
      pick((sl) => sl.includes('helmet'));
      pick((sl) => sl.includes('glove'));
    }
    if (s.includes('accessor') || s.includes('schmuck') || s.includes('ring') || s.includes('neck') || s.includes('ear')) {
      pick((sl) => sl.includes('necklace'));
      pick((sl) => sl.includes('ring'));
      pick((sl) => sl.includes('earring'));
    }
    if (s.includes('cape') || s.includes('umhang') || s.includes('brace')) {
      pick((sl) => sl.includes('cape'));
      pick((sl) => sl.includes('bracelet'));
    }
    return icons.slice(0, 3);
  };

  return `
    ${ui.metaLoading ? `<div class="card" style="padding:18px;text-align:center;color:var(--text-muted);margin-bottom:12px;">${t('Lade Klassen-Meta-Daten…', 'Loading class meta guide…')}</div>` : ''}

    <!-- Aion 2 Rarity Tiers Reference for Soul Binding Rate -->
    <div class="card" style="padding:13px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:9px;">
        <div>
          <h4 style="font-size:0.92rem;color:#22d3ee;">✦ Soul Binding Rate — ${t('Aion 2 Seltenheitsstufen', 'Aion 2 Rarity Tiers')}</h4>
          <div style="font-size:0.75em;color:var(--text-muted);">
            ${t(
              'Bewertung deiner Soul Binding Sub-Stat Rolls nach offizieller Aion 2 Skala (Amulett, Gürtel, Rune 1 & Rune 2 vollständig ausgeschlossen).',
              'Evaluates your Soul Binding sub-stat rolls on the official Aion 2 scale (Amulet, Belt, Rune 1 & Rune 2 completely excluded).'
            )}
          </div>
        </div>
        ${charSb && overallTier ? `
          <span class="badge mono" style="background:${overallTier.bg};color:${overallTier.textColor};border:1px solid ${overallTier.border};font-size:0.82em;padding:4px 10px;">
            ${esc(ui.importedCharName)}: ${filteredOverallScore}% · ${overallTier.label}
          </span>` : ''}
      </div>
      <div style="display:grid;grid-template-columns:repeat(5, minmax(0, 1fr));gap:7px;">
        ${[
          { key: 'Common', range: '0–39%', stars: '★☆☆☆☆' },
          { key: 'Rare', range: '40–59%', stars: '★★☆☆☆' },
          { key: 'Special', range: '60–74%', stars: '★★★☆☆' },
          { key: 'Unique', range: '75–89%', stars: '★★★★☆' },
          { key: 'Heroic', range: '90–100%', stars: '★★★★★' }
        ].map(tier => {
          const r = strictRarity(tier.key);
          return `
            <div class="panel" style="padding:8px 10px;border:1px solid ${r.border};background:${r.bg};text-align:center;">
              <div style="font-weight:800;font-size:0.84em;color:${r.text};">${r.label}</div>
              <div class="mono" style="font-size:0.74em;color:var(--text-primary);margin-top:2px;">${tier.range}</div>
              <div style="font-size:0.7em;color:${r.text};letter-spacing:1px;margin-top:2px;">${tier.stars}</div>
            </div>`;
        }).join('')}
      </div>
    </div>

    <!-- Aion 2 Index Upgrade Priority (Strictly Excluding Amulet, Belt, Rune 1 & Rune 2) -->
    ${charUpgrades.length > 0 ? `
      <div class="card" style="padding:14px 16px;margin-bottom:12px;border-color:rgba(245,158,11,0.42);">
        <div class="flex-between flex-wrap" style="margin-bottom:10px;">
          <div>
            <h4 style="font-size:0.95rem;">🔥 ${t(`Aion 2 Index Upgrade-Priorität für ${ui.importedCharName}`, `Aion 2 Index Upgrade Priority for ${ui.importedCharName}`)}</h4>
            <div style="font-size:0.75em;color:var(--text-muted);margin-top:2px;">
              ${t(
                'Gewichtet nach Slot-Impact (Waffe > Schmuck > Rüstung). Amulett, Gürtel, Rune 1 & Rune 2 sind komplett ausgeschlossen.',
                'Weighted by Aion 2 Index slot impact (Weapon > Accessories > Armor). Amulet, Belt, Rune 1 & Rune 2 are completely excluded.'
              )}
            </div>
          </div>
          <div class="flex-wrap" style="gap:5px;">
            <span class="badge" style="background:rgba(192,132,252,0.16);color:#c084fc;border-color:rgba(192,132,252,0.5);font-size:0.68em;">✦ Soul Binding Reroll</span>
            <span class="badge" style="background:rgba(56,189,248,0.15);color:#38bdf8;border-color:rgba(56,189,248,0.5);font-size:0.68em;">♦ Exceed</span>
            <span class="badge" style="background:rgba(45,212,191,0.15);color:#2dd4bf;border-color:rgba(45,212,191,0.5);font-size:0.68em;">◆ Manastones / Theostone</span>
            <span class="badge" style="background:rgba(250,204,21,0.15);color:#facc15;border-color:rgba(250,204,21,0.5);font-size:0.68em;">🃏 Arcana</span>
          </div>
        </div>

        <div class="grid-3" style="gap:10px;">
          ${charUpgrades.map((up, i) => {
            const r = strictRarity(up.rarity);
            const tInfo = soulBindingTierInfo(up.score);
            const typeMeta = resolveUpgradeTypeMeta(up, t);
            const ench = Number(up.enchantLevel || 0);
            const impactVal = Number(up.priorityImpact || 0);
            const cleanRec = up.recommendation || '';

            return `
              <div class="panel" style="padding:11px 13px;border-left:3px solid ${r.color};display:flex;flex-direction:column;gap:7px;">
                <div class="flex-between" style="gap:6px;">
                  <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
                    <span class="badge mono" style="font-size:0.7em;font-weight:800;">#${i + 1} ${esc(up.slot)}</span>
                    <span class="badge" style="background:${typeMeta.bg};color:${typeMeta.color};border:1px solid ${typeMeta.border};font-size:0.66em;">
                      ${typeMeta.icon} ${esc(typeMeta.label)}
                    </span>
                  </div>
                  <span class="badge mono" style="font-size:0.73em;font-weight:800;color:${tInfo.textColor};background:${tInfo.bg};border:1px solid ${tInfo.border};">${up.score}% ${tInfo.label}</span>
                </div>

                <div style="display:flex;align-items:center;gap:8px;">
                  ${(() => {
                    const iconSrc = resolvePieceIcon(up);
                    return iconSrc
                      ? `<img src="${esc(iconSrc)}" referrerpolicy="no-referrer" width="32" height="32" style="width:32px;height:32px;border-radius:6px;border:1px solid ${r.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                      : `<span style="width:32px;height:32px;border-radius:6px;border:1px solid ${r.border};background:${r.bg};display:inline-flex;align-items:center;justify-content:center;color:${r.text};font-size:0.9rem;flex-shrink:0;">${resolveSlotGlyph(up.slot)}</span>`;
                  })()}
                  <div style="min-width:0;">
                    <div style="font-weight:700;font-size:0.84em;color:${r.text};overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${esc(up.itemName)}">
                      ${ench > 0 ? `+${ench} ` : ''}${esc(up.itemName)}
                    </div>
                    <div class="mono muted" style="font-size:0.7em;">
                      ${r.label}${Number(up.exceedLevel || 0) > 0 ? ` · Exceed +${up.exceedLevel}` : ''}${impactVal > 0 ? ` · Impact ${impactVal.toFixed(1)}` : ''}
                    </div>
                  </div>
                </div>

                <div style="font-size:0.75em;color:var(--text-secondary);line-height:1.42;">${esc(cleanRec)}</div>
                ${Array.isArray(up.idealLines) && up.idealLines.length > 0 ? `
                  <div style="display:flex;flex-wrap:wrap;gap:4px;margin-top:2px;">
                    ${up.idealLines.slice(0, 4).map((l) => `<span class="badge" style="background:rgba(56,189,248,0.1);color:#7dd3fc;border-color:rgba(56,189,248,0.32);font-size:0.65em;">✦ ${esc(l)}</span>`).join('')}
                  </div>` : ''}
              </div>`;
          }).join('')}
        </div>

        ${eligiblePieces.length > 0 ? `
          <div style="margin-top:12px;padding-top:10px;border-top:1px solid var(--border-subtle);">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:7px;">
              <strong style="font-size:0.82rem;color:#22d3ee;">✦ ${t(`Soul Binding Piece-Tabelle (${eligiblePieces.length} Teile)`, `Soul Binding Piece Table (${eligiblePieces.length} pieces)`)}</strong>
              <span class="muted" style="font-size:0.71em;">${t('Ausgeschlossen: Amulett, Gürtel, Rune 1 & Rune 2', 'Excluded: Amulet, Belt, Rune 1 & Rune 2')}</span>
            </div>
            <div style="overflow-x:auto;">
              <table style="width:100%;border-collapse:collapse;font-size:0.77em;">
                <thead>
                  <tr style="border-bottom:1px solid var(--border-subtle);color:var(--text-muted);text-align:left;">
                    <th style="padding:5px 7px;">${t('Slot', 'Slot')}</th>
                    <th style="padding:5px 7px;">${t('Gegenstand', 'Item')}</th>
                    <th style="padding:5px 7px;">${t('Seltenheit', 'Rarity')}</th>
                    <th style="padding:5px 7px;text-align:right;">${t('Bewertung', 'Score')}</th>
                    <th style="padding:5px 7px;text-align:right;">${t('Stufe', 'Tier')}</th>
                  </tr>
                </thead>
                <tbody>
                  ${eligiblePieces.map((pc) => {
                    const pr = strictRarity(pc.rarity);
                    const pt = soulBindingTierInfo(pc.score);
                    const ench = Number(pc.enchantLevel || 0);
                    const exc = Number(pc.exceedLevel || 0);
                    const scoreVal = Math.max(0, Math.min(100, Number(pc.score || 0)));
                    const iconSrc = resolvePieceIcon(pc);
                    const slotGlyph = resolveSlotGlyph(pc.slot);
                    return `
                      <tr style="border-bottom:1px solid rgba(148,163,184,0.08);">
                        <td class="mono" style="padding:6px 7px;color:var(--text-secondary);white-space:nowrap;">
                          <span style="display:inline-flex;align-items:center;gap:6px;">
                            <span style="width:20px;height:20px;border-radius:5px;background:rgba(148,163,184,0.1);border:1px solid rgba(148,163,184,0.2);display:inline-flex;align-items:center;justify-content:center;font-size:0.78em;flex-shrink:0;">${slotGlyph}</span>
                            <span>${esc(pc.slot)}</span>
                          </span>
                        </td>
                        <td style="padding:6px 7px;">
                          <div style="display:flex;align-items:center;gap:9px;min-width:0;">
                            <div style="position:relative;flex-shrink:0;">
                              ${iconSrc
                                ? `<img src="${esc(iconSrc)}" alt="${esc(pc.itemName)}" referrerpolicy="no-referrer" width="30" height="30"
                                    style="width:30px;height:30px;border-radius:6px;border:1.5px solid ${pr.border};background:rgba(9,13,24,0.75);object-fit:cover;display:block;"
                                    onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline-flex';" />
                                   <span style="display:none;width:30px;height:30px;border-radius:6px;border:1.5px solid ${pr.border};background:${pr.bg};align-items:center;justify-content:center;color:${pr.text};font-size:0.85rem;">${slotGlyph}</span>`
                                : `<span style="display:inline-flex;width:30px;height:30px;border-radius:6px;border:1.5px solid ${pr.border};background:${pr.bg};align-items:center;justify-content:center;color:${pr.text};font-size:0.85rem;">${slotGlyph}</span>`}
                              ${exc > 0
                                ? `<span class="mono" style="position:absolute;top:-4px;right:-5px;font-size:0.62em;font-weight:800;padding:0 3px;border-radius:3px;background:#38bdf8;color:#090b12;line-height:1.25;">♦${exc}</span>`
                                : ench > 0
                                  ? `<span class="mono" style="position:absolute;top:-4px;right:-5px;font-size:0.62em;font-weight:800;padding:0 3px;border-radius:3px;background:rgba(15,23,42,0.95);color:${pr.text};border:1px solid ${pr.border};line-height:1.25;">+${ench}</span>`
                                  : ''}
                            </div>
                            <span style="color:${pr.text};font-weight:700;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${esc(pc.itemName)}">
                              ${ench > 0 ? `+${ench} ` : ''}${esc(pc.itemName)}
                            </span>
                          </div>
                        </td>
                        <td style="padding:6px 7px;white-space:nowrap;">
                          <span class="badge" style="font-size:0.84em;background:${pr.bg};color:${pr.text};border:1px solid ${pr.border};padding:2px 8px;">◆ ${esc(pr.label)}</span>
                        </td>
                        <td class="mono" style="padding:6px 7px;text-align:right;white-space:nowrap;">
                          <div style="display:inline-flex;align-items:center;gap:7px;justify-content:flex-end;">
                            <div style="width:48px;height:5px;border-radius:999px;background:rgba(148,163,184,0.16);overflow:hidden;">
                              <div style="height:100%;width:${scoreVal}%;background:${pt.textColor};border-radius:999px;"></div>
                            </div>
                            <span style="font-weight:800;color:${pt.textColor};min-width:32px;text-align:right;">${scoreVal}%</span>
                          </div>
                        </td>
                        <td style="padding:6px 7px;text-align:right;white-space:nowrap;">
                          <span class="badge mono" style="font-size:0.86em;background:${pt.bg};color:${pt.textColor};border-color:${pt.border};">✦ ${esc(pt.label)}</span>
                        </td>
                      </tr>`;
                  }).join('')}
                </tbody>
              </table>
            </div>
          </div>` : ''}

        ${statRerollGuide.length > 0 ? `
          <div style="margin-top:11px;padding-top:10px;border-top:1px solid var(--border-subtle);">
            <div style="font-size:0.74em;font-weight:700;color:#7dd3fc;margin-bottom:5px;">
              ✦ ${t('Slot-spezifische Soul Binding Hinweise', 'Slot-Specific Soul Binding Notes')}
            </div>
            <div style="display:flex;flex-direction:column;gap:3px;font-size:0.76em;color:var(--text-secondary);">
              ${statRerollGuide.slice(0, 5).map((note) => `<div>• ${esc(note)}</div>`).join('')}
            </div>
          </div>` : ''}

        ${arcanaAdvice.length > 0 ? `
          <div style="margin-top:11px;padding-top:10px;border-top:1px solid var(--border-subtle);">
            <div style="display:flex;align-items:center;gap:6px;margin-bottom:6px;">
              <span class="badge" style="background:rgba(250,204,21,0.16);color:#facc15;border:1px solid rgba(250,204,21,0.55);font-size:0.7em;">🃏 Arcana</span>
              <strong style="font-size:0.82rem;">${t('Arcana Deck Upgrade-Hinweise', 'Arcana Deck Upgrade Advice')}</strong>
            </div>
            <div style="display:flex;flex-direction:column;gap:4px;font-size:0.77em;color:var(--text-secondary);">
              ${arcanaAdvice.slice(0, 3).map((adv) => `<div>• ${esc(adv)}</div>`).join('')}
            </div>
          </div>` : ''}
      </div>` : ''}

    <!-- Class Stat Priorities -->
    <div class="card" style="padding:14px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
        <h4 style="font-size:0.94rem;">🎯 ${t('Stat-Priorität', 'Stat Priority')} — ${esc(ui.className)} (${ui.mode.toUpperCase()})</h4>
        <span class="pill">${t('Reihenfolge nach DPS/Wert-Skalierung', 'Ordered by stat weight')}</span>
      </div>
      <div style="display:flex;flex-wrap:wrap;gap:8px;">
        ${statPriority.map((st, idx) => {
          const weight = Math.max(45, 100 - idx * 10);
          const col = idx === 0 ? '#ef4444' : idx === 1 ? '#f59e0b' : idx === 2 ? '#38bdf8' : '#94a3b8';
          return `
            <div class="panel" style="padding:8px 12px;min-width:140px;flex:1;border-top:2px solid ${col};">
              <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:4px;">
                <span class="mono" style="font-size:0.72em;font-weight:800;color:${col};">#${idx + 1}</span>
                <span class="mono" style="font-size:0.7em;color:var(--text-muted);">${weight}%</span>
              </div>
              <div style="font-weight:700;font-size:0.86em;">${esc(typeof st === 'string' ? st : st.name || st.stat)}</div>
            </div>`;
        }).join('')}
      </div>
    </div>

    <!-- Per-Slot Best-in-Slot Soul Binding & Stones -->
    <div class="card" style="padding:14px 16px;margin-bottom:12px;">
      <h4 style="font-size:0.94rem;margin-bottom:10px;">💎 ${t('Slot-spezifische BiS Soul Binding Rerolls & Steine', 'Per-Slot BiS Soul Binding Rerolls & Manastones/Soulstones')}</h4>
      <div class="grid-2" style="gap:10px;">
        ${slotRerolls.map((sr) => {
          const groupIcons = resolveGroupIcons(sr.slot);
          return `
          <div class="panel" style="padding:11px 13px;">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:6px;">
              <div style="display:flex;align-items:center;gap:7px;font-weight:700;font-size:0.88em;color:#fbbf24;">
                <span style="font-size:1em;">${resolveSlotGlyph(sr.slot)}</span>
                <span>${esc(sr.slot)}</span>
              </div>
              ${groupIcons.length > 0 ? `
                <div style="display:flex;align-items:center;gap:4px;">
                  ${groupIcons.map((gi) => {
                    const gr = strictRarity(gi.rarity);
                    return `<img src="${esc(gi.iconUrl)}" alt="${esc(gi.itemName || gi.slot)}" title="${esc(gi.itemName || gi.slot)}" referrerpolicy="no-referrer" width="22" height="22" style="width:22px;height:22px;border-radius:5px;border:1px solid ${gr.border};object-fit:cover;" onerror="this.style.display='none';" />`;
                  }).join('')}
                </div>` : ''}
            </div>
            <div style="margin-bottom:6px;">
              <div style="font-size:0.69em;text-transform:uppercase;color:var(--text-muted);margin-bottom:3px;">${t('Ideale Soul Binding Linien', 'Ideal Soul Binding Lines')}</div>
              <div style="display:flex;flex-wrap:wrap;gap:4px;">
                ${(sr.idealLines || []).map((l) => `<span class="badge" style="background:rgba(74,222,128,0.12);color:#86efac;border:1px solid rgba(74,222,128,0.35);font-size:0.73em;">✦ ${esc(l)}</span>`).join('')}
              </div>
            </div>
            ${Array.isArray(sr.manastones) && sr.manastones.length > 0 ? `
              <div>
                <div style="font-size:0.69em;text-transform:uppercase;color:var(--text-muted);margin-bottom:3px;">Manastones / Soulstones</div>
                <div style="display:flex;flex-wrap:wrap;gap:4px;">
                  ${sr.manastones.map((m) => `<span class="pill" style="font-size:0.72em;">◆ ${esc(m)}</span>`).join('')}
                </div>
              </div>` : ''}
          </div>`;
        }).join('')}
      </div>
    </div>
  `;
}

// ==================== KISK.APP CLASS META BENCHMARK BAR ====================

function extractKiskClassCensusEntry(kiskMeta, className) {
  const list = kiskMeta?.classes || kiskMeta?.classCensus || kiskMeta?.census || [];
  if (!Array.isArray(list) || list.length === 0) return null;
  const target = String(className || '').trim().toLowerCase();
  const aliases = target === 'spiritmaster' ? ['spiritmaster', 'elementalist'] : [target];
  return list.find((c) => {
    const nm = String(c?.className || c?.name || c?.class || '').trim().toLowerCase();
    return aliases.includes(nm);
  }) || null;
}

function extractKiskClassMetaProfile(kiskMeta, className) {
  const list = kiskMeta?.topClassMeta || [];
  if (!Array.isArray(list) || list.length === 0) return null;
  const target = String(className || '').trim().toLowerCase();
  const aliases = target === 'spiritmaster' ? ['spiritmaster', 'elementalist'] : [target];
  return list.find((c) => aliases.includes(String(c?.className || '').trim().toLowerCase())) || null;
}

function extractTopObservedSpecialties(specMeta, kiskMeta, className) {
  const raw = Array.isArray(specMeta)
    ? specMeta
    : (specMeta?.picks || specMeta?.topPicks || specMeta?.specialties || specMeta?.entries || specMeta?.skills || []);
  const fallbackKisk = Array.isArray(kiskMeta?.metaSkillPicks) ? kiskMeta.metaSkillPicks : [];
  const sourceList = (Array.isArray(raw) && raw.length > 0) ? raw : fallbackKisk;
  if (!Array.isArray(sourceList)) return [];

  const target = String(className || '').trim().toLowerCase();
  return sourceList
    .filter((item) => {
      if (!item) return false;
      const itemCls = String(item.className || item.class || '').trim().toLowerCase();
      if (!itemCls || !target) return true;
      return itemCls === target || (target === 'spiritmaster' && itemCls === 'elementalist');
    })
    .slice(0, 5)
    .map((item) => {
      const skillName = item.skillName || item.name || item.skill || '';
      const slotArr = Array.isArray(item.topSpecialtySlots) ? item.topSpecialtySlots
        : Array.isArray(item.recommendedSpecialtySlots) ? item.recommendedSpecialtySlots
          : Array.isArray(item.slots) ? item.slots
            : Array.isArray(item.observedSlots) ? item.observedSlots
              : Array.isArray(item.specialtySlots) ? item.specialtySlots
                : (Number(item.specialtySlot || item.slot) > 0 ? [Number(item.specialtySlot || item.slot)] : []);
      const slotLabel = item.specialtyName || item.traitName || item.label
        || (slotArr.length > 0 ? slotArr.map((n) => `#${n}`).join(', ') : '');
      const rawRate = item.pickRatePercent ?? item.pickRate ?? item.sharePercent ?? item.rate;
      const rateNum = Number(rawRate);
      const ratePct = Number.isFinite(rateNum) && rateNum > 0
        ? (rateNum <= 1 ? Math.round(rateNum * 100) : Math.round(rateNum))
        : null;
      const samples = Number(item.totalObservations ?? item.observations ?? item.sampleCount ?? item.count ?? item.hits ?? 0);
      const isLiveObserved = Boolean(item.isLiveObserved) || item.evidenceSource === 'observed-live';
      return { skillName, slotLabel, ratePct, samples, isLiveObserved };
    })
    .filter((x) => x.skillName);
}

function renderKiskBenchmarkBar(ctx) {
  const t = ctx.t || ((de, en) => en);
  const kisk = ui.kiskMeta;
  const spec = ui.specialtyMeta;
  const sourceUrl = kisk?.sourceUrl || 'https://kisk.app';
  const sourceLabel = kisk?.source || 'Data from kisk.app';
  const censusEntry = extractKiskClassCensusEntry(kisk, ui.className);
  const classProfile = extractKiskClassMetaProfile(kisk, ui.className);
  const shareVal = censusEntry ? Number(censusEntry.sharePercent ?? censusEntry.percentage ?? censusEntry.share ?? 0) : 0;
  const countVal = censusEntry ? Number(censusEntry.characterCount ?? censusEntry.count ?? censusEntry.playerCount ?? censusEntry.players ?? 0) : 0;
  const topSpecs = extractTopObservedSpecialties(spec, kisk, ui.className);
  const totalObs = Number(spec?.totalCombatEvents ?? spec?.totalObservations ?? spec?.totalSamples ?? spec?.sampleCount ?? 0);
  const playersTracked = Number(spec?.playersTracked ?? 0);
  const isLoading = ui.kiskLoading || ui.specialtyLoading;
  const apiModeLabel = kisk?.apiMode === 'api-v1' ? 'API v1' : kisk?.isLive ? 'Live' : '';

  return `
    <div class="card" style="padding:9px 13px;margin-bottom:12px;border-color:rgba(56,189,248,0.28);background:linear-gradient(90deg, rgba(14,24,42,0.9) 0%, rgba(16,22,36,0.92) 100%);">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
        <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
          <strong style="font-size:0.79rem;color:#7dd3fc;display:inline-flex;align-items:center;gap:5px;">
            <span>🌐</span>
            <span>${t('kisk.app Klassen-Meta', 'kisk.app Class Meta')}</span>
          </strong>
          <span class="badge" style="font-size:0.68em;padding:1px 6px;background:rgba(56,189,248,0.12);color:#bae6fd;border-color:rgba(56,189,248,0.35);">
            ${esc(ui.className)}${shareVal > 0 ? ` · ${shareVal.toFixed(1)}%` : ''}${countVal > 0 ? ` (${countVal.toLocaleString()})` : ''}
          </span>
          ${apiModeLabel ? `<span class="badge mono" style="font-size:0.63em;padding:1px 5px;color:#4ade80;background:rgba(34,197,94,0.12);border-color:rgba(34,197,94,0.38);">● ${esc(apiModeLabel)}</span>` : ''}
          ${classProfile?.keyArcanaFocus ? `<span class="muted" style="font-size:0.69em;" title="${esc(classProfile.metaSummary || '')}">🃏 ${esc(classProfile.keyArcanaFocus)}</span>` : ''}
          <a href="${esc(sourceUrl)}" target="_blank" rel="noopener noreferrer"
            style="font-size:0.69em;color:#38bdf8;text-decoration:none;border-bottom:1px dotted rgba(56,189,248,0.55);padding-bottom:1px;">
            ${esc(sourceLabel)} ↗
          </a>
        </div>

        <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
          <span style="font-size:0.67em;text-transform:uppercase;letter-spacing:0.04em;color:var(--text-muted);font-weight:700;">
            ${t('Gear-Skala', 'Gear Grade')}:
          </span>
          <span class="mono" style="font-size:0.69em;padding:1px 6px;border-radius:4px;background:rgba(239,68,68,0.16);color:#f87171;border:1px solid rgba(239,68,68,0.4);font-weight:700;" title="Best-in-Slot ≥90%">BiS ≥90%</span>
          <span class="mono" style="font-size:0.69em;padding:1px 6px;border-radius:4px;background:rgba(245,158,11,0.16);color:#fbbf24;border:1px solid rgba(245,158,11,0.4);font-weight:700;" title="S+ Tier 55–89%">S+ ≥55%</span>
          <span class="mono" style="font-size:0.69em;padding:1px 6px;border-radius:4px;background:rgba(56,189,248,0.14);color:#38bdf8;border:1px solid rgba(56,189,248,0.38);font-weight:700;" title="S Tier 35–54%">S ≥35%</span>
          <span class="mono" style="font-size:0.69em;padding:1px 6px;border-radius:4px;background:rgba(96,165,250,0.14);color:#93c5fd;border:1px solid rgba(96,165,250,0.35);font-weight:700;" title="A Tier 22–34%">A ≥22%</span>
          <button type="button" class="btn btn-ghost btn-xs" data-pb-kisk-refresh title="${t('kisk.app Meta & beobachtete Spezialisierungen aktualisieren', 'Refresh kisk.app Meta & Observed Specialties')}" style="padding:1px 6px;font-size:0.72em;">
            ${isLoading ? '…' : '↻'}
          </button>
        </div>
      </div>

      <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;margin-top:6px;padding-top:6px;border-top:1px solid rgba(148,163,184,0.12);font-size:0.72em;">
        <span style="font-size:0.92em;color:#a78bfa;font-weight:700;flex-shrink:0;">
          📡 ${t('Top beobachtete Skill-Spezialisierungen', 'Top Observed Skill Specialties')}:
        </span>
        ${topSpecs.length > 0
          ? `${topSpecs.map((sp) => `
              <span class="pill" style="font-size:0.94em;padding:1px 7px;border-color:${sp.isLiveObserved ? 'rgba(74,222,128,0.42)' : 'rgba(167,139,250,0.38)'};background:${sp.isLiveObserved ? 'rgba(34,197,94,0.1)' : 'rgba(167,139,250,0.1)'};color:#e9d5ff;" title="${sp.isLiveObserved ? t('Live per Npcap beobachtet', 'Live observed via Npcap') : t('Klassen-Meta Basis', 'Class Meta Baseline')}">
                <strong>${esc(sp.skillName)}</strong>${sp.slotLabel ? ` <span style="color:#c4b5fd;">· ${esc(sp.slotLabel)}</span>` : ''}${sp.ratePct !== null ? ` <span class="mono" style="color:#4ade80;font-weight:700;">${sp.ratePct}%</span>` : ''}${sp.samples > 0 ? ` <span class="mono muted">(${sp.samples})</span>` : ''}
              </span>`).join('')}
            ${totalObs > 0 ? `<span class="mono muted" style="margin-left:auto;font-size:0.9em;">${playersTracked > 0 ? `${playersTracked}P · ` : ''}${totalObs.toLocaleString()} ${t('Events', 'events')}</span>` : ''}`
          : `<span class="muted">${isLoading
              ? t('Lade Live-Meta & Skill-Spezialisierungen…', 'Loading live meta & skill specialties…')
              : t(`Noch keine Npcap-Beobachtungen für ${ui.className} — füllt sich automatisch im Live-Kampf.`, `No live Npcap specialty observations for ${ui.className} yet — populates automatically in combat.`)}</span>`}
      </div>
    </div>
  `;
}

// ==================== MAIN DRAW & EVENTS ====================

function draw(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const me = ctx.state?.myCharacter;
  const myName = me?.name || me?.profile?.name || '';
  const bonuses = computeSimulatedBonuses();
  const budget = computeSkillPointBudget();
  const spent = computeSpentSkillPoints();
  const daevSp = computeDaevanionSpSummary();
  const isBusy = Boolean(ui.syncingChar || ui.boardLoading || ui.metaLoading);

  container.innerHTML = `
    <div data-prebuilder-root>
      ${isBusy ? `<div class="pb-sync-bar" aria-label="${esc(t('Synchronisiere Live-Daten…', 'Syncing live data…'))}"><div class="pb-sync-bar-fill"></div></div>` : ''}
      <div class="view-header" style="margin-bottom:0.85rem;">
        <div>
          <h1 class="view-title">✦ ${t('Soul Binding Rate & Charakter Pre-Builder', 'Soul Binding Rate & Character Pre-Builder')}</h1>
          <p class="view-subtitle">${t('Teste interaktive Daevanion-Konstellationen, Skillpunkte, Aktive Spezialitäten, 6-Slot Arkanas & Soul Binding Rerolls — bevor du Kinah ausgibst.', 'Simulate interactive Daevanion constellations, Skill Points, Active Specialties, 6-slot Arcanas & Soul Binding rerolls before spending Kinah.')}</p>
        </div>
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          ${(() => {
            const availTitles = [];
            const seenT = new Set();
            if (ui.importedChar?.title) {
              const n = sanitizePbTitleText(ui.importedChar.title);
              if (n && !seenT.has(n.toLowerCase())) {
                seenT.add(n.toLowerCase());
                availTitles.push({ name: n, grade: ui.importedChar.titleGrade || 'Common' });
              }
            }
            if (Array.isArray(ui.importedChar?.titles)) {
              for (const ti of ui.importedChar.titles) {
                const n = sanitizePbTitleText(ti?.name);
                if (n && !seenT.has(n.toLowerCase())) {
                  seenT.add(n.toLowerCase());
                  availTitles.push({ name: n, grade: ti?.grade || 'Common' });
                }
              }
            }
            const activeTitleObj = availTitles.find((x) => x.name.toLowerCase() === String(ui.previewTitleName || '').toLowerCase()) || availTitles[0] || null;
            if (!activeTitleObj) return '';
            return `
              <div style="display:inline-flex;align-items:center;gap:6px;flex-wrap:wrap;">
                ${renderPbTitlePlaque(activeTitleObj.name, activeTitleObj.grade, ui.importedChar?.titles)}
                ${availTitles.length > 1 ? `
                  <select class="select" data-pb-title-select title="${esc(t('In-Game Titel-Vorschau wechseln', 'Switch in-game title preview'))}" style="max-width:170px;font-size:0.74em;padding:2px 6px;">
                    ${availTitles.map((ti) => `<option value="${esc(ti.name)}" ${ti.name === activeTitleObj.name ? 'selected' : ''}>${esc(ti.name)}</option>`).join('')}
                  </select>` : ''}
              </div>`;
          })()}
          ${isBusy ? `<span class="pill mono" style="font-size:0.74em;color:#7dd3fc;border-color:rgba(56,189,248,0.4);">↻ ${t('Aktualisiere Live…', 'Refreshing live…')}</span>` : ''}
          <button type="button" class="btn btn-primary btn-cta" data-pb-import-me>
            ✨ ${myName ? t(`Von ${myName} importieren`, `Import from ${myName}`) : t('Meinen Charakter importieren', 'Import My Character')}
          </button>
        </div>
      </div>

      <!-- Control Header Bar: Class (with Real Class Icon), Level, Mode, Save/Load Drafts -->
      <div class="card" style="padding:12px 14px;margin-bottom:12px;">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <div style="display:inline-flex;align-items:center;gap:6px;">
              ${renderClassIcon(ui.className, 26)}
              <select class="select" data-pb-class style="min-width:144px;border-color:${pbClassColor(ui.className, ctx)}66;">
                ${AION2_CLASSES.map((cls) => `<option value="${cls}" ${ui.className === cls ? 'selected' : ''}>${esc(pbClassLabel(cls, ctx))}</option>`).join('')}
              </select>
              <span class="badge" style="background:${pbClassColor(ui.className, ctx)}1f;color:${pbClassColor(ui.className, ctx)};border:1px solid ${pbClassColor(ui.className, ctx)}55;font-weight:700;font-size:0.72em;">
                ${esc(pbClassLabel(ui.className, ctx))}
              </span>
            </div>
            <div style="display:inline-flex;align-items:center;gap:5px;padding:3px 9px;border-radius:8px;border:1px solid var(--border-subtle);background:rgba(var(--surface-2-rgb),0.75);">
              <span style="font-size:0.75em;color:var(--text-muted);">Lv.</span>
              <input type="number" min="1" max="60" value="${ui.level}" data-pb-level class="mono"
                style="width:46px;background:transparent;border:none;color:var(--text-primary);font-weight:700;font-size:0.88em;outline:none;" />
              <span class="mono" style="font-size:0.72em;color:#38bdf8;">(${budget} SP)</span>
            </div>
            <div class="lang-toggle" style="padding:2px;gap:2px;">
              <button type="button" data-pb-mode="pve" class="lang-btn ${ui.mode === 'pve' ? 'active' : ''}" style="padding:4px 11px;font-size:0.76em;">⚔ PvE</button>
              <button type="button" data-pb-mode="pvp" class="lang-btn ${ui.mode === 'pvp' ? 'active' : ''}" style="padding:4px 11px;font-size:0.76em;">🛡 PvP</button>
            </div>
          </div>

          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
            <input class="input" data-pb-draft-name value="${esc(ui.draftName)}" placeholder="${t('Entwurfsname…', 'Draft name…')}" style="width:160px;font-size:0.82em;" />
            <button type="button" class="btn btn-success btn-sm btn-cta" data-pb-save-draft>💾 ${t('Speichern', 'Save')}</button>
            <select class="select" data-pb-load-draft style="max-width:175px;font-size:0.82em;">
              <option value="">📂 ${t(`Entwürfe (${ui.drafts.length})`, `Drafts (${ui.drafts.length})`)}</option>
              ${ui.drafts.map((d) => `<option value="${esc(d.id)}" ${ui.selectedDraftId === d.id ? 'selected' : ''}>${esc(d.name)} (${esc(d.className)} Lv.${d.level})</option>`).join('')}
            </select>
            ${ui.selectedDraftId ? `<button type="button" class="btn btn-danger btn-sm" data-pb-del-draft="${esc(ui.selectedDraftId)}" title="${t('Entwurf löschen', 'Delete draft')}">🗑</button>` : ''}
          </div>
        </div>

        <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;padding-top:10px;border-top:1px solid var(--border-subtle);">
          <div class="tab-bar">
            ${[
              { id: 'daevanion', label: `💠 ${t('Visuelles Daevanion-Board', 'Visual Daevanion Board')}` },
              { id: 'skills', label: `⚡ ${t('Skills & Spezialitäten', 'Skills & Specialties')}` },
              { id: 'arcanas', label: `🃏 ${t('Arkanas Deck-Planer (6)', 'Arcanas Deck Planner (6)')}` },
              { id: 'meta', label: `🎯 ${t('Soul Binding Rate & Meta', 'Soul Binding Rate & Meta')}` }
            ].map((tb) => `
              <button type="button" data-pb-tab="${tb.id}" class="tab-btn ${ui.activeTab === tb.id ? 'active' : ''}">
                ${tb.label}
              </button>`).join('')}
          </div>

          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
            <span class="pill mono" style="font-size:0.74em;">SP: <strong style="color:${spent > budget ? '#ef4444' : '#4ade80'};">${spent} / ${budget}</strong></span>
            <span class="pill mono" style="font-size:0.74em;" title="${t('Daevanion-Knoten über alle 7 Empyrean-Lord Boards', 'Daevanion nodes across all 7 Empyrean Lord boards')}">💠 <strong>${daevSp.totalOpenAll7}</strong>/${daevSp.maxSpCap}${bonuses.deltaNodes !== 0 ? ` <span style="color:${bonuses.deltaNodes > 0 ? '#4ade80' : '#f87171'};">(${bonuses.deltaNodes > 0 ? '+' : ''}${bonuses.deltaNodes})</span>` : ''}</span>
            <span class="pill mono" style="font-size:0.74em;color:#4ade80;">+${bonuses.totalBonusLevels} ${t('Bonus-Lv.', 'Bonus Lv.')}</span>
            ${bonuses.activeSetBonuses.map((s) => `<span class="badge" style="color:${s.color};border-color:${s.color}55;background:${s.color}16;font-size:0.72em;">${esc(s.name)} ${s.count}/6</span>`).join('')}
          </div>
        </div>
      </div>

      ${renderKiskBenchmarkBar(ctx)}

      ${ui.activeTab === 'daevanion' ? renderDaevanionTab(bonuses, ctx) : ''}
      ${ui.activeTab === 'skills' ? renderSkillsTab(bonuses, ctx) : ''}
      ${ui.activeTab === 'arcanas' ? renderArcanasTab(bonuses, ctx) : ''}
      ${ui.activeTab === 'meta' ? renderMetaTab(ctx) : ''}
    </div>
  `;

  bindEvents(container, ctx);
}

let cleanupDaevWindowListeners = null;

function bindEvents(container, ctx) {
  if (typeof cleanupDaevWindowListeners === 'function') {
    cleanupDaevWindowListeners();
    cleanupDaevWindowListeners = null;
  }
  const activeCleanups = [];
  const addWinListener = (evt, fn, opts) => {
    window.addEventListener(evt, fn, opts);
    activeCleanups.push(() => window.removeEventListener(evt, fn, opts));
  };
  cleanupDaevWindowListeners = () => {
    for (const fn of activeCleanups) {
      try { fn(); } catch {}
    }
  };

  const t = ctx.t || ((de, en) => en);

  container.querySelector('[data-pb-import-me]')?.addEventListener('click', () => {
    importFromMyCharacter(container, ctx, false);
  });

  container.querySelector('[data-pb-title-select]')?.addEventListener('change', (e) => {
    ui.previewTitleName = String(e.target.value || '');
    draw(container, ctx);
  });

  container.querySelector('[data-pb-kisk-refresh]')?.addEventListener('click', () => {
    loadKiskBenchmark(container, ctx, true);
  });

  container.querySelector('[data-pb-class]')?.addEventListener('change', (e) => {
    ui.className = e.target.value;
    ui.importedChar = null;
    ui.importedCharName = '';
    ui.previewTitleName = '';
    ui.selectedDraftId = '';
    ui.skills = buildDefaultSkillsList(ui.className);
    ui.skillSpecialties = loadLocalSpecialtiesForContext(`class:${ui.className}`);
    ui.expandedSpecSkills.clear();
    ui.arcanas = defaultArcanasForClass(ui.className, ui.skills);
    ui.boardsData = {};
    ui.baselineOpen = {};
    ui.simulatedOpen = {};
    draw(container, ctx);
    loadMetaGuide(container, ctx);
    loadDaevanionBoard(ui.activeBoardId, container, ctx);
    loadKiskBenchmark(container, ctx, false);
  });

  container.querySelector('[data-pb-level]')?.addEventListener('change', (e) => {
    ui.level = Math.max(1, Math.min(60, Number(e.target.value) || 45));
    loadMetaGuide(container, ctx);
  });

  container.querySelectorAll('[data-pb-mode]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const m = btn.getAttribute('data-pb-mode');
      if (m && m !== ui.mode) {
        ui.mode = m;
        loadMetaGuide(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-pb-tab]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const tb = btn.getAttribute('data-pb-tab');
      if (!tb) return;
      ui.activeTab = tb;
      if (tb === 'daevanion') {
        ui.needsAutoFit = true;
        if (!ui.boardsData[ui.activeBoardId]) {
          loadDaevanionBoard(ui.activeBoardId, container, ctx);
          return;
        }
      }
      draw(container, ctx);
    });
  });

  // Drafts Save / Load / Delete
  container.querySelector('[data-pb-draft-name]')?.addEventListener('input', (e) => {
    ui.draftName = e.target.value;
  });

  container.querySelector('[data-pb-save-draft]')?.addEventListener('click', async () => {
    const name = (ui.draftName || `${ui.className} ${ui.mode.toUpperCase()} Lv.${ui.level}`).trim();
    const skillLevels = {};
    for (const sk of ui.skills) skillLevels[sk.name] = Number(sk.skillLevel || 0);
    const daevSelected = {};
    for (const [bId, set] of Object.entries(ui.simulatedOpen)) {
      daevSelected[String(bId)] = Array.from(set);
    }
    const payload = {
      name,
      className: ui.className,
      level: ui.level,
      mode: ui.mode,
      skillLevels,
      daevanionSelectedNodes: daevSelected,
      arcanaSlots: ui.arcanas.map((a) => JSON.stringify(a))
    };
    try {
      const saved = ctx.api?.savePreBuilderDraft
        ? await ctx.api.savePreBuilderDraft(payload)
        : await fetchJson('/api/prebuilder/drafts', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) });
      await loadDrafts(ctx);
      if (saved?.id) {
        ui.selectedDraftId = saved.id;
        persistLocalSpecialtiesForContext(`draft:${saved.id}`);
      } else {
        persistLocalSpecialtiesForContext();
      }
      ui.draftName = name;
      ctx.notify?.(t(`💾 Entwurf "${name}" gespeichert!`, `💾 Saved draft "${name}"!`), 'success', 2400);
      draw(container, ctx);
    } catch (err) {
      ctx.notify?.(err?.message || t('Speichern fehlgeschlagen', 'Save draft failed'), 'error');
    }
  });

  container.querySelector('[data-pb-load-draft]')?.addEventListener('change', async (e) => {
    const id = e.target.value;
    ui.selectedDraftId = id;
    const d = ui.drafts.find((x) => x.id === id);
    if (!d) return;
    ui.draftName = d.name || '';
    ui.className = AION2_CLASSES.includes(d.className) ? d.className : ui.className;
    ui.level = Number(d.level || 45);
    ui.mode = d.mode === 'pvp' ? 'pvp' : 'pve';

    const baseList = buildDefaultSkillsList(ui.className);
    const lvlMap = d.skillLevels || {};
    for (const sk of baseList) {
      if (lvlMap[sk.name] !== undefined) sk.skillLevel = Number(lvlMap[sk.name]);
    }
    for (const [k, v] of Object.entries(lvlMap)) {
      if (!baseList.some((x) => x.name === k)) {
        const isStig = KNOWN_STIGMA_NAMES.has(String(k || '').toLowerCase());
        baseList.push({ id: k, name: k, category: isStig ? 'Stigma' : 'Active', skillLevel: Number(v), equipped: true, iconUrl: '' });
      }
    }
    ui.skills = baseList;
    ui.skillSpecialties = loadLocalSpecialtiesForContext(`draft:${id}`);
    ui.expandedSpecSkills.clear();

    if (Array.isArray(d.arcanaSlots) && d.arcanaSlots.length > 0) {
      ui.arcanas = ARCANA_SLOTS.map((meta, idx) => {
        try {
          const parsed = JSON.parse(d.arcanaSlots[idx]);
          if (parsed && typeof parsed === 'object') return normalizeArcanaFromSaved(parsed, meta);
        } catch {}
        return normalizeArcanaFromSaved({ setName: d.arcanaSlots[idx] || 'Punishing Overture' }, meta);
      });
    }

    ui.simulatedOpen = {};
    for (const [bId, arr] of Object.entries(d.daevanionSelectedNodes || {})) {
      if (Array.isArray(arr)) ui.simulatedOpen[bId] = new Set(arr.map(Number));
    }
    ctx.notify?.(t(`📂 Entwurf "${d.name}" geladen.`, `📂 Loaded draft "${d.name}".`), 'info', 2200);
    await loadMetaGuide(container, ctx);
    await loadDaevanionBoard(ui.activeBoardId, container, ctx);
    loadKiskBenchmark(container, ctx, false);
  });

  container.querySelector('[data-pb-del-draft]')?.addEventListener('click', async (e) => {
    const id = e.currentTarget.getAttribute('data-pb-del-draft');
    if (!id) return;
    try {
      if (ctx.api?.deletePreBuilderDraft) await ctx.api.deletePreBuilderDraft(id);
      else await fetch(`/api/prebuilder/drafts/${encodeURIComponent(id)}`, { method: 'DELETE' });
      ui.selectedDraftId = '';
      await loadDrafts(ctx);
      ctx.notify?.(t('Entwurf gelöscht.', 'Draft deleted.'), 'info', 2000);
      draw(container, ctx);
    } catch (err) {
      ctx.notify?.(err?.message || t('Löschen fehlgeschlagen', 'Delete failed'), 'error');
    }
  });

  // Tab 1: Skills filter, search, +/- steppers
  container.querySelectorAll('[data-pb-skill-filter]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.skillFilter = btn.getAttribute('data-pb-skill-filter') || 'all';
      draw(container, ctx);
    });
  });

  container.querySelector('[data-pb-skill-search]')?.addEventListener('input', (e) => {
    ui.skillQuery = e.target.value || '';
    const pos = e.target.selectionStart;
    draw(container, ctx);
    const inp = container.querySelector('[data-pb-skill-search]');
    if (inp) {
      inp.focus();
      try { inp.setSelectionRange(pos, pos); } catch {}
    }
  });

  container.querySelectorAll('[data-skill-step]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const name = btn.getAttribute('data-skill-step');
      const delta = Number(btn.getAttribute('data-step') || 0);
      const sk = ui.skills.find((x) => x.name === name);
      if (!sk) return;
      sk.skillLevel = Math.max(0, Math.min(20, Number(sk.skillLevel || 0) + delta));
      draw(container, ctx);
    });
  });

  // Active-Skill Specialties Editor (STRICTLY ONLY Active Skills — NEVER Passive, Stigma, or Soul Bindings!)
  container.querySelectorAll('[data-pb-expand-spec]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.getAttribute('data-pb-expand-spec');
      if (!key) return;
      if (ui.expandedSpecSkills.has(key)) ui.expandedSpecSkills.delete(key);
      else ui.expandedSpecSkills.add(key);
      draw(container, ctx);
    });
  });

  const syncSkillSpecialtyToServer = async (sk, nextSelected) => {
    const ch = ui.importedChar;
    if (!ch?.id) return;
    const payload = {
      region: String(ch.region || 'eu').toLowerCase(),
      serverId: Number(ch.serverId || 0),
      characterId: String(ch.id),
      characterName: String(ch.name || ''),
      skillId: Number(sk.id || 0) || null,
      skillName: String(sk.name || ''),
      selectedSlots: nextSelected
    };
    ui.specSaving = true;
    try {
      if (ctx.api?.saveCharacterSpecialties) {
        await ctx.api.saveCharacterSpecialties(payload);
      } else {
        await fetchJson('/api/armory/specialties', {
          method: 'PUT',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });
      }
    } catch (err) {
      ctx.notify?.(err?.message || t('Spezialität konnte nicht synchronisiert werden.', 'Could not sync specialty to character.'), 'warn', 2400);
    } finally {
      ui.specSaving = false;
    }
  };

  container.querySelectorAll('[data-pb-toggle-spec]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const skillName = btn.getAttribute('data-pb-toggle-spec');
      const slotIndex = Number(btn.getAttribute('data-spec-slot') || 0);
      if (!skillName || slotIndex < 1 || slotIndex > 5) return;

      const sk = ui.skills.find((x) => x.name === skillName && x.category === 'Active');
      if (!sk) return;

      const bonuses = computeSimulatedBonuses();
      const low = String(sk.name || '').toLowerCase();
      const daevB = bonuses.daevSkillBonuses.get(low)?.total || 0;
      const arcB = (bonuses.arcanaSkillBonuses.get(low)?.total || 0) + bonuses.sixPcAllActive;
      const effLvl = Number(sk.skillLevel || 0) + daevB + arcB;
      const specInfo = normalizePbActiveSkillSpecialties(sk, effLvl, t);
      if (!specInfo) return;

      const slotObj = specInfo.slots.find((s) => s.slotIndex === slotIndex);
      if (!slotObj || !slotObj.unlocked) return;

      const maxPicks = Math.min(3, Math.max(1, specInfo.maxPicks));
      const cur = [...specInfo.selectedSlots];
      let nextSelected;
      if (cur.includes(slotIndex)) {
        nextSelected = cur.filter((idx) => idx !== slotIndex);
      } else {
        nextSelected = [...cur];
        while (nextSelected.length >= maxPicks) {
          nextSelected.shift();
        }
        nextSelected.push(slotIndex);
        nextSelected.sort((a, b) => a - b);
      }

      const specKey = getActiveSkillSpecKey(sk);
      ui.skillSpecialties[specKey] = nextSelected;
      if (Array.isArray(sk.specialties) && sk.specialties.length > 0) {
        const nextSet = new Set(nextSelected);
        sk.specialties.forEach((sp) => {
          sp.selected = nextSet.has(Number(sp.slotIndex));
        });
      }
      persistLocalSpecialtiesForContext();
      draw(container, ctx);

      await syncSkillSpecialtyToServer(sk, nextSelected);
      if (container.querySelector('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
        draw(container, ctx);
      }
    });
  });

  container.querySelector('[data-pb-save-all-specs]')?.addEventListener('click', async () => {
    const ch = ui.importedChar;
    if (!ch?.id) return;
    const skillsMap = {};
    for (const sk of ui.skills) {
      if (sk.category !== 'Active') continue;
      const key = getActiveSkillSpecKey(sk);
      const picks = ui.skillSpecialties[key];
      if (Array.isArray(picks) && picks.length > 0) {
        skillsMap[key] = picks.slice(0, 3);
      }
    }
    ui.specSaving = true;
    draw(container, ctx);
    try {
      const payload = {
        region: String(ch.region || 'eu').toLowerCase(),
        serverId: Number(ch.serverId || 0),
        characterId: String(ch.id),
        characterName: String(ch.name || ''),
        skills: skillsMap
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
      persistLocalSpecialtiesForContext();
      ctx.notify?.(t('💾 Alle Aktiven Skill-Spezialitäten für deinen Charakter gespeichert!', '💾 Saved all Active-Skill Specialties to your character!'), 'success', 2400);
    } catch (err) {
      ctx.notify?.(err?.message || t('Speichern fehlgeschlagen', 'Failed to save specialties'), 'error');
    } finally {
      ui.specSaving = false;
      if (container.querySelector('[data-prebuilder-root]')) draw(container, ctx);
    }
  });

  container.querySelector('[data-pb-reset-all-specs]')?.addEventListener('click', async () => {
    ui.skillSpecialties = {};
    for (const sk of ui.skills) {
      if (sk.category === 'Active' && Array.isArray(sk.specialties)) {
        sk.specialties.forEach((sp) => { sp.selected = false; });
      }
    }
    persistLocalSpecialtiesForContext();
    draw(container, ctx);
    const ch = ui.importedChar;
    if (ch?.id) {
      try {
        const reg = String(ch.region || 'eu').toLowerCase();
        const srv = String(ch.serverId || '');
        if (ctx.api?.resetCharacterSpecialties) {
          await ctx.api.resetCharacterSpecialties(ch.id, reg, srv);
        } else {
          await fetch(`/api/armory/specialties?${new URLSearchParams({ id: String(ch.id), region: reg, serverId: srv }).toString()}`, { method: 'DELETE' });
        }
      } catch {}
    }
    ctx.notify?.(t('↺ Aktive Skill-Spezialitäten zurückgesetzt.', '↺ Active-Skill Specialties reset.'), 'info', 2000);
  });

  // Daevanion Board switcher, zoom (35%-150%), Instant Auto-Fit, Fullscreen/Theater, Panning, Wheel Zoom & Instant Hover Card
  const applyLiveZoom = (nextZoom, centerViewport = false) => {
    const clamped = Math.max(0.35, Math.min(1.5, Math.round(nextZoom * 100) / 100));
    ui.boardZoom = clamped;
    const vp = container.querySelector('[data-daev-viewport]');
    const wrap = container.querySelector('[data-daev-zoom-wrap]');
    const canvas = container.querySelector('[data-daev-canvas]');
    const label = container.querySelector('[data-pb-zoom-label]');
    const range = container.querySelector('[data-pb-zoom-range]');
    if (vp && wrap && canvas) {
      const bw = Number(vp.dataset.boardW || 1236);
      const bh = Number(vp.dataset.boardH || 1236);
      const prevW = wrap.offsetWidth || bw * clamped;
      const prevH = wrap.offsetHeight || bh * clamped;
      const cxRatio = (vp.scrollLeft + vp.clientWidth / 2) / Math.max(1, prevW);
      const cyRatio = (vp.scrollTop + vp.clientHeight / 2) / Math.max(1, prevH);

      const newW = Math.round(bw * clamped);
      const newH = Math.round(bh * clamped);
      wrap.style.width = `${newW}px`;
      wrap.style.height = `${newH}px`;
      canvas.style.transform = `scale(${clamped})`;

      if (centerViewport) {
        vp.scrollLeft = Math.max(0, (newW - vp.clientWidth) / 2);
        vp.scrollTop = Math.max(0, (newH - vp.clientHeight) / 2);
      } else {
        vp.scrollLeft = Math.max(0, cxRatio * newW - vp.clientWidth / 2);
        vp.scrollTop = Math.max(0, cyRatio * newH - vp.clientHeight / 2);
      }
      ui.boardScrollLeft = vp.scrollLeft;
      ui.boardScrollTop = vp.scrollTop;
    }
    if (label) label.textContent = `${Math.round(clamped * 100)}%`;
    if (range) range.value = String(clamped);
  };

  const fitBoardToViewport = (padPx = 32) => {
    const vp = container.querySelector('[data-daev-viewport]');
    if (!vp || vp.clientWidth < 80 || vp.clientHeight < 80) return false;
    const bw = Number(vp.dataset.boardW || 1236);
    const bh = Number(vp.dataset.boardH || 1236);
    const fitZoom = Math.min((vp.clientWidth - padPx) / bw, (vp.clientHeight - padPx) / bh);
    if (Number.isFinite(fitZoom) && fitZoom > 0) {
      applyLiveZoom(Math.max(0.35, Math.min(1.45, fitZoom)), true);
      return true;
    }
    return false;
  };

  container.querySelectorAll('[data-pb-board]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const bid = Number(btn.getAttribute('data-pb-board'));
      ui.boardScrollLeft = null;
      ui.boardScrollTop = null;
      ui.needsAutoFit = true;
      if (bid) loadDaevanionBoard(bid, container, ctx);
    });
  });

  container.querySelectorAll('[data-pb-zoom-step]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const delta = Number(btn.getAttribute('data-pb-zoom-step') || 0);
      applyLiveZoom((ui.boardZoom || 0.72) + delta);
    });
  });

  container.querySelector('[data-pb-zoom-range]')?.addEventListener('input', (e) => {
    applyLiveZoom(Number(e.target.value) || 0.72);
  });

  container.querySelector('[data-pb-fit-view]')?.addEventListener('click', () => {
    fitBoardToViewport(32);
  });

  container.querySelectorAll('[data-pb-toggle-labels]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.boardShowLabels = !ui.boardShowLabels;
      const canvas = container.querySelector('[data-daev-canvas]');
      if (canvas) canvas.classList.toggle('show-rune-labels', ui.boardShowLabels);
      container.querySelectorAll('[data-pb-toggle-labels]').forEach((b) => {
        b.classList.toggle('btn-primary', ui.boardShowLabels);
        b.classList.toggle('btn-ghost', !ui.boardShowLabels);
        b.setAttribute('aria-pressed', ui.boardShowLabels ? 'true' : 'false');
        b.style.borderColor = ui.boardShowLabels ? 'rgba(56,189,248,0.65)' : 'var(--border-subtle)';
      });
    });
  });

  container.querySelector('[data-pb-toggle-fullscreen]')?.addEventListener('click', () => {
    ui.boardFullscreen = !ui.boardFullscreen;
    ui.needsAutoFit = true;
    draw(container, ctx);
  });

  container.querySelector('[data-pb-toggle-fs-inspector]')?.addEventListener('click', () => {
    ui.fullscreenInspectorOpen = !ui.fullscreenInspectorOpen;
    draw(container, ctx);
  });

  // Auto-Fit on open / board switch / fullscreen, or restore scroll position cleanly on re-render
  const vpEl = container.querySelector('[data-daev-viewport]');
  let didPanDrag = false;
  if (vpEl) {
    if (ui.needsAutoFit) {
      ui.needsAutoFit = false;
      requestAnimationFrame(() => {
        if (!vpEl.isConnected) return;
        fitBoardToViewport(ui.boardFullscreen ? 44 : 28);
      });
    } else if (ui.boardScrollLeft !== null && ui.boardScrollTop !== null) {
      vpEl.scrollLeft = ui.boardScrollLeft;
      vpEl.scrollTop = ui.boardScrollTop;
    } else {
      const wrap = vpEl.querySelector('[data-daev-zoom-wrap]');
      if (wrap) {
        vpEl.scrollLeft = Math.max(0, (wrap.offsetWidth - vpEl.clientWidth) / 2);
        vpEl.scrollTop = Math.max(0, (wrap.offsetHeight - vpEl.clientHeight) / 2);
      }
    }

    let isPanning = false;
    let startX = 0;
    let startY = 0;
    let startScrollL = 0;
    let startScrollT = 0;

    vpEl.addEventListener('mousedown', (e) => {
      if (e.button !== 0) return;
      isPanning = true;
      didPanDrag = false;
      startX = e.clientX;
      startY = e.clientY;
      startScrollL = vpEl.scrollLeft;
      startScrollT = vpEl.scrollTop;
    });

    const onMove = (e) => {
      if (!container.querySelector('[data-prebuilder-root]')) {
        cleanupDaevWindowListeners?.();
        cleanupDaevWindowListeners = null;
        ui.boardFullscreen = false;
        return;
      }
      if (!isPanning) return;
      const dx = e.clientX - startX;
      const dy = e.clientY - startY;
      if (Math.abs(dx) > 5 || Math.abs(dy) > 5) {
        didPanDrag = true;
        vpEl.classList.add('is-panning');
      }
      if (didPanDrag) {
        vpEl.scrollLeft = startScrollL - dx;
        vpEl.scrollTop = startScrollT - dy;
        ui.boardScrollLeft = vpEl.scrollLeft;
        ui.boardScrollTop = vpEl.scrollTop;
      }
    };

    const onUp = () => {
      if (!isPanning) return;
      isPanning = false;
      vpEl.classList.remove('is-panning');
      setTimeout(() => { didPanDrag = false; }, 30);
    };

    addWinListener('mousemove', onMove);
    addWinListener('mouseup', onUp);

    // Mouse-Wheel Zoom (smooth 35% - 150%)
    vpEl.addEventListener('wheel', (e) => {
      e.preventDefault();
      const step = e.deltaY < 0 ? 0.08 : -0.08;
      applyLiveZoom((ui.boardZoom || 0.72) + step);
    }, { passive: false });

    // Instant Floating Hover Card at EVERY zoom level
    const hoverCard = vpEl.querySelector('[data-daev-hover-card]');
    const detail = ui.boardsData[ui.activeBoardId];
    const nodeMap = new Map((detail?.nodes || []).map((n) => [Number(n.nodeId), n]));
    const simSet = ui.simulatedOpen[ui.activeBoardId] || new Set();
    const baseSet = ui.baselineOpen[ui.activeBoardId] || new Set();

    vpEl.querySelectorAll('[data-pb-node]').forEach((tile) => {
      tile.addEventListener('mouseenter', () => {
        if (!hoverCard || isPanning) return;
        const nid = Number(tile.getAttribute('data-pb-node'));
        const node = nodeMap.get(nid);
        if (!node) return;
        const nr = strictRarity(node.grade);
        const isOn = simSet.has(nid);
        const wasOn = baseSet.has(nid);
        const statusTxt = isOn && !wasOn
          ? t('Vorschau +', 'Preview +')
          : !isOn && wasOn
            ? t('Entfernt', 'Removed')
            : isOn
              ? t('Aktiv Live', 'Active Live')
              : t('Gesperrt', 'Locked');
        const statusCol = isOn ? '#4ade80' : '#94a3b8';

        hoverCard.innerHTML = `
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:4px;">
            <div style="display:flex;align-items:center;gap:6px;min-width:0;">
              <span style="display:inline-flex;align-items:center;justify-content:center;width:22px;height:22px;border-radius:6px;border:1px solid ${nr.border};background:${nr.bg};flex-shrink:0;">
                ${renderDaevanionNodeGlyph(node, isOn, nr, 16)}
              </span>
              <strong style="color:${nr.text};font-size:0.84rem;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">${esc(node.name || `Node #${nid}`)}</strong>
            </div>
            <span class="badge" style="font-size:0.65rem;color:${statusCol};border-color:${statusCol}66;background:${statusCol}18;flex-shrink:0;">${statusTxt}</span>
          </div>
          <div class="muted" style="font-size:0.71rem;margin-bottom:5px;">${nr.label} · ${esc(node.type || 'Node')} · (${node.row},${node.col})</div>
          ${Array.isArray(node.effects) && node.effects.length > 0
            ? `<div style="display:flex;flex-direction:column;gap:2px;font-size:0.77rem;color:#86efac;">
                ${node.effects.map((ef) => `<div>✦ ${esc(ef)}</div>`).join('')}
              </div>`
            : `<div class="muted" style="font-size:0.74rem;">${t('Standard-Verbindungsnode', 'Path connector node')}</div>`}
        `;

        const vpRect = vpEl.getBoundingClientRect();
        const tileRect = tile.getBoundingClientRect();
        const relLeft = tileRect.left - vpRect.left + vpEl.scrollLeft + tileRect.width / 2 + 16;
        const relTop = tileRect.top - vpRect.top + vpEl.scrollTop - 12;
        hoverCard.style.display = 'block';
        hoverCard.style.left = `${Math.max(12, Math.min(relLeft, vpEl.scrollLeft + vpEl.clientWidth - 275))}px`;
        hoverCard.style.top = `${Math.max(12, Math.min(relTop, vpEl.scrollTop + vpEl.clientHeight - 130))}px`;
      });

      tile.addEventListener('mouseleave', () => {
        if (hoverCard) hoverCard.style.display = 'none';
      });
    });
  }

  // Escape key exits Daevanion Fullscreen cleanly (and self-cleans if view unmounted)
  if (ui.boardFullscreen) {
    const onKey = (e) => {
      if (!container.querySelector('[data-prebuilder-root]')) {
        ui.boardFullscreen = false;
        cleanupDaevWindowListeners?.();
        cleanupDaevWindowListeners = null;
        return;
      }
      if (e.key === 'Escape' && ui.boardFullscreen) {
        ui.boardFullscreen = false;
        draw(container, ctx);
      }
    };
    addWinListener('keydown', onKey);
  }

  container.querySelectorAll('[data-pb-node]').forEach((btn) => {
    btn.addEventListener('click', () => {
      if (didPanDrag) return;
      const vp = container.querySelector('[data-daev-viewport]');
      if (vp) {
        ui.boardScrollLeft = vp.scrollLeft;
        ui.boardScrollTop = vp.scrollTop;
      }
      const nid = Number(btn.getAttribute('data-pb-node'));
      ui.inspectedNodeId = nid;
      if (!ui.simulatedOpen[ui.activeBoardId]) ui.simulatedOpen[ui.activeBoardId] = new Set();
      const set = ui.simulatedOpen[ui.activeBoardId];
      if (set.has(nid)) set.delete(nid);
      else set.add(nid);
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-pb-board-action]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const act = btn.getAttribute('data-pb-board-action');
      const detail = ui.boardsData[ui.activeBoardId];
      if (!detail) return;
      if (act === 'reset') {
        ui.simulatedOpen[ui.activeBoardId] = new Set(ui.baselineOpen[ui.activeBoardId] || []);
      } else if (act === 'clear') {
        ui.simulatedOpen[ui.activeBoardId] = new Set();
      } else if (act === 'meta') {
        const set = new Set(ui.simulatedOpen[ui.activeBoardId] || []);
        for (const n of (detail.nodes || [])) {
          const r = strictRarity(n.grade).label;
          if (r === 'Heroic' || r === 'Unique') set.add(Number(n.nodeId));
        }
        ui.simulatedOpen[ui.activeBoardId] = set;
      }
      draw(container, ctx);
    });
  });

  // Arcana controls (Live Sync, Meta 4+2, Reset, Set, Rarity, Enchant/Exceed, Rolled Stats & Rolled Skill Bonuses)
  container.querySelector('[data-pb-load-live-arcanas]')?.addEventListener('click', async () => {
    if (ui.liveArcanas && ui.liveArcanas.length === 6) {
      ui.arcanas = structuredClone(ui.liveArcanas);
      ctx.notify?.(t('↻ Live-Arkanas wiederhergestellt!', '↻ Restored live character Arcanas!'), 'success', 2000);
      draw(container, ctx);
      return;
    }
    await importFromMyCharacter(container, ctx, false);
  });

  container.querySelector('[data-pb-apply-meta-arcanas]')?.addEventListener('click', () => {
    ui.arcanas = defaultArcanasForClass(ui.className, ui.skills);
    if (ui.mode === 'pvp') {
      if (ui.arcanas[4]) ui.arcanas[4].setName = 'Protected Soul';
      if (ui.arcanas[5]) ui.arcanas[5].setName = 'Protected Soul';
    }
    ctx.notify?.(t('✨ Meta 4+2 Arkana-Deck angewendet!', '✨ Applied Meta 4+2 Arcana deck!'), 'success', 2000);
    draw(container, ctx);
  });

  container.querySelector('[data-pb-reset-arcanas]')?.addEventListener('click', () => {
    ui.arcanas = ARCANA_SLOTS.map((meta) => ({
      slotPos: meta.pos,
      slotKey: meta.key,
      itemName: '',
      iconUrl: '',
      enchantLevel: 0,
      exceedLevel: 0,
      itemLevel: 0,
      soulBindRate: 0,
      setName: 'None',
      setBonuses: [],
      rarity: 'Unique',
      rolledStats: [],
      subSkills: []
    }));
    ctx.notify?.(t('↺ Alle 6 Arkana-Slots geleert.', '↺ Cleared all 6 Arcana slots.'), 'info', 2000);
    draw(container, ctx);
  });

  container.querySelectorAll('[data-arc-reset-slot]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const idx = Number(btn.getAttribute('data-arc-reset-slot'));
      if (ui.liveArcanas?.[idx]) {
        ui.arcanas[idx] = structuredClone(ui.liveArcanas[idx]);
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-arc-set]').forEach((sel) => {
    sel.addEventListener('change', (e) => {
      const idx = Number(sel.getAttribute('data-arc-set'));
      if (ui.arcanas[idx]) {
        const nextSet = e.target.value;
        ui.arcanas[idx].setName = nextSet;
        // Clear live setBonuses if user switched away from the imported set name so ARCANA_SETS or matching card bonuses apply accurately
        const matchingLive = ui.liveArcanas?.find((la) => la?.setName === nextSet && la?.setBonuses?.length > 0);
        ui.arcanas[idx].setBonuses = matchingLive ? [...matchingLive.setBonuses] : [];
      }
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-arc-rarity]').forEach((sel) => {
    sel.addEventListener('change', (e) => {
      const idx = Number(sel.getAttribute('data-arc-rarity'));
      if (ui.arcanas[idx]) {
        const nextRarity = e.target.value;
        ui.arcanas[idx].rarity = nextRarity;
        const maxRolls = getArcanaMaxSkillRolls(nextRarity);
        if (Array.isArray(ui.arcanas[idx].subSkills) && ui.arcanas[idx].subSkills.length > maxRolls) {
          const trimmed = ui.arcanas[idx].subSkills.length - maxRolls;
          ui.arcanas[idx].subSkills = ui.arcanas[idx].subSkills.slice(0, maxRolls);
          ctx.notify?.(
            t(
              `${nextRarity} erlaubt max. ${maxRolls} Skill-Rolls (${trimmed} entfernt).`,
              `${nextRarity} allows max ${maxRolls} skill rolls (${trimmed} trimmed).`
            ),
            'info',
            2200
          );
        }
      }
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-arc-enchant]').forEach((inp) => {
    inp.addEventListener('change', (e) => {
      const idx = Number(inp.getAttribute('data-arc-enchant'));
      if (ui.arcanas[idx]) {
        ui.arcanas[idx].enchantLevel = Math.max(0, Math.min(20, Number(e.target.value) || 0));
      }
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-arc-exceed]').forEach((inp) => {
    inp.addEventListener('change', (e) => {
      const idx = Number(inp.getAttribute('data-arc-exceed'));
      if (ui.arcanas[idx]) {
        ui.arcanas[idx].exceedLevel = Math.max(0, Math.min(10, Number(e.target.value) || 0));
      }
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-arc-add-stat]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const idx = Number(btn.getAttribute('data-arc-add-stat'));
      const meta = ARCANA_SLOTS[idx];
      if (!ui.arcanas[idx] || !meta) return;
      if (!Array.isArray(ui.arcanas[idx].rolledStats)) ui.arcanas[idx].rolledStats = [];
      const curStats = ui.arcanas[idx].rolledStats;
      if (curStats.length >= 4) return;

      const usedLords = new Set(curStats.map((st) => canonicalLordStat(st.name)).filter(Boolean));
      const lordCount = curStats.filter((st) => st.isMain || isEmpyreanLordStatName(st.name)).length;

      if (lordCount < meta.maxLordStats) {
        const nextLord = meta.allowedLords.find((l) => !usedLords.has(l)) || meta.defaultStat.name;
        const baseVal = meta.isHalfValueLord ? 10 : 20;
        const extraVal = meta.isHalfValueLord ? 5 : 10;
        curStats.push({ name: nextLord, value: baseVal, extra: extraVal, unit: '', isMain: true });
      } else {
        const usedSubs = new Set(curStats.map((st) => String(st.name || '').toLowerCase()));
        const nextSub = ARCANA_SUBSTAT_PRESETS.find((s) => !usedSubs.has(s.toLowerCase())) || 'Attack';
        curStats.push({ name: nextSub, value: 25, extra: 0, unit: '', isMain: false });
      }
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-arc-rem-stat]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const [idx, stIdx] = btn.getAttribute('data-arc-rem-stat').split(':').map(Number);
      if (ui.arcanas[idx]?.rolledStats) {
        ui.arcanas[idx].rolledStats.splice(stIdx, 1);
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-arc-stat-name]').forEach((sel) => {
    sel.addEventListener('change', (e) => {
      const [idx, stIdx] = sel.getAttribute('data-arc-stat-name').split(':').map(Number);
      const meta = ARCANA_SLOTS[idx];
      const slot = ui.arcanas[idx];
      if (!slot?.rolledStats?.[stIdx] || !meta) return;
      const nextVal = e.target.value;
      const nextCanonLord = canonicalLordStat(nextVal);
      if (nextCanonLord) {
        if (!meta.allowedLords.includes(nextCanonLord)) {
          ctx.notify?.(
            t(
              `${nextVal} ist für ${t(meta.labelDe, meta.labelEn)} nicht erlaubt.`,
              `${nextVal} cannot roll on ${meta.labelEn}.`
            ),
            'warn',
            2200
          );
          draw(container, ctx);
          return;
        }
        const dupLord = slot.rolledStats.some((other, otherIdx) =>
          otherIdx !== stIdx && canonicalLordStat(other.name) === nextCanonLord
        );
        if (dupLord) {
          ctx.notify?.(
            t('Dieser Empyrean-Lord Stat ist bereits auf dieser Karte aktiv.', 'This Empyrean Lord stat is already active on this card.'),
            'warn',
            2200
          );
          draw(container, ctx);
          return;
        }
      }
      slot.rolledStats[stIdx].name = nextVal;
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-arc-stat-val]').forEach((inp) => {
    inp.addEventListener('change', (e) => {
      const [idx, stIdx] = inp.getAttribute('data-arc-stat-val').split(':').map(Number);
      if (ui.arcanas[idx]?.rolledStats?.[stIdx]) {
        const num = parseFloat(e.target.value);
        ui.arcanas[idx].rolledStats[stIdx].value = Number.isFinite(num) ? num : 0;
        ui.arcanas[idx].rolledStats[stIdx].extra = 0;
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-arc-stat-unit]').forEach((sel) => {
    sel.addEventListener('change', (e) => {
      const [idx, stIdx] = sel.getAttribute('data-arc-stat-unit').split(':').map(Number);
      if (ui.arcanas[idx]?.rolledStats?.[stIdx]) {
        ui.arcanas[idx].rolledStats[stIdx].unit = e.target.value === '%' ? '%' : '';
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-arc-add-skill]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const idx = Number(btn.getAttribute('data-arc-add-skill'));
      const meta = ARCANA_SLOTS[idx];
      const slot = ui.arcanas[idx];
      if (!slot || !meta) return;
      if (!Array.isArray(slot.subSkills)) slot.subSkills = [];

      const maxRolls = getArcanaMaxSkillRolls(slot.rarity);
      if (slot.subSkills.length >= maxRolls) {
        ctx.notify?.(
          t(
            `${strictRarity(slot.rarity).label} Arkanas erlauben max. ${maxRolls} Skill-Rolls.`,
            `${strictRarity(slot.rarity).label} Arcanas allow max ${maxRolls} skill rolls.`
          ),
          'warn',
          2200
        );
        return;
      }

      const pool = getArcanaSlotSkillPool(meta.key, ui.className, ui.skills, ui.importedChar);
      const existingLower = new Set(slot.subSkills.map((s) => String(s.skillName || '').toLowerCase()));
      const candidate = pool.find((s) => !existingLower.has(String(s.name || '').toLowerCase()));
      if (!candidate) {
        ctx.notify?.(
          t(
            `Alle verfügbaren Skills im ${t(meta.labelDe, meta.labelEn)}-Pool sind bereits auf dieser Karte gerollt.`,
            `All available skills in the ${meta.labelEn} pool are already rolled on this card.`
          ),
          'warn',
          2400
        );
        return;
      }

      slot.subSkills.push({
        skillId: Number(candidate.id || 0),
        skillName: candidate.name,
        bonusLevel: 2,
        iconUrl: candidate.iconUrl || ''
      });
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-arc-rem-skill]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const [idx, sIdx] = btn.getAttribute('data-arc-rem-skill').split(':').map(Number);
      if (ui.arcanas[idx]?.subSkills) {
        ui.arcanas[idx].subSkills.splice(sIdx, 1);
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-arc-skill-name]').forEach((sel) => {
    sel.addEventListener('change', (e) => {
      const [idx, sIdx] = sel.getAttribute('data-arc-skill-name').split(':').map(Number);
      const meta = ARCANA_SLOTS[idx];
      const slot = ui.arcanas[idx];
      if (!slot?.subSkills?.[sIdx] || !meta) return;

      const nextName = e.target.value;
      const nextLow = String(nextName || '').toLowerCase();
      const pool = getArcanaSlotSkillPool(meta.key, ui.className, ui.skills, ui.importedChar);
      const poolMatch = pool.find((sk) => String(sk.name || '').toLowerCase() === nextLow);

      if (!poolMatch) {
        ctx.notify?.(
          t(
            `"${nextName}" gehört nicht zum erlaubten In-Game Pool von ${t(meta.labelDe, meta.labelEn)} (Stigmas ausgeschlossen).`,
            `"${nextName}" is not in the valid in-game pool for ${meta.labelEn} (Stigmas excluded).`
          ),
          'warn',
          2400
        );
        draw(container, ctx);
        return;
      }

      const isDuplicate = slot.subSkills.some((other, otherIdx) =>
        otherIdx !== sIdx && String(other.skillName || '').toLowerCase() === nextLow
      );
      if (isDuplicate) {
        ctx.notify?.(
          t(
            `"${nextName}" ist bereits auf einer anderen Zeile dieser Arkana-Karte gerollt.`,
            `"${nextName}" is already rolled on another line of this Arcana card.`
          ),
          'warn',
          2400
        );
        draw(container, ctx);
        return;
      }

      slot.subSkills[sIdx].skillId = Number(poolMatch.id || 0);
      slot.subSkills[sIdx].skillName = poolMatch.name;
      slot.subSkills[sIdx].iconUrl = resolveSkillIconUrl(poolMatch.name, poolMatch.iconUrl || '');
      draw(container, ctx);
    });
  });

  container.querySelector('[data-pb-load-all-boards]')?.addEventListener('click', () => {
    loadAllPbDaevanionBoardsSilent(container, ctx);
  });

  container.querySelectorAll('[data-pb-select-arcana]').forEach((el) => {
    el.addEventListener('click', () => {
      const idx = Number(el.getAttribute('data-pb-select-arcana') || 0);
      if (idx !== ui.selectedArcanaIdx) {
        ui.selectedArcanaIdx = idx;
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-pb-cycle-arc-lvl]').forEach((el) => {
    el.addEventListener('click', (e) => {
      e.stopPropagation();
      const [idx, sIdx] = String(el.getAttribute('data-pb-cycle-arc-lvl') || '').split(':').map(Number);
      if (ui.arcanas[idx]?.subSkills?.[sIdx]) {
        const cur = Number(ui.arcanas[idx].subSkills[sIdx].bonusLevel || 1);
        ui.arcanas[idx].subSkills[sIdx].bonusLevel = cur >= 4 ? 1 : cur + 1;
        ui.selectedArcanaIdx = idx;
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-arc-skill-lvl]').forEach((sel) => {
    sel.addEventListener('change', (e) => {
      const [idx, sIdx] = sel.getAttribute('data-arc-skill-lvl').split(':').map(Number);
      if (ui.arcanas[idx]?.subSkills?.[sIdx]) {
        ui.arcanas[idx].subSkills[sIdx].bonusLevel = Math.max(1, Math.min(5, Number(e.target.value || 1)));
        draw(container, ctx);
      }
    });
  });
}

export function cleanupPreBuilder() {
  ui.boardFullscreen = false;
  if (typeof cleanupDaevWindowListeners === 'function') {
    cleanupDaevWindowListeners();
    cleanupDaevWindowListeners = null;
  }
}

export async function renderPreBuilder(container, ctx) {
  if (!container) return;
  ensurePreBuilderDaevStyles();

  const langRev = ctx.state?.languageRevision || 0;
  const curLang = resolvePlayNcLang(ctx);
  const langChanged = ui.initialized && (ui.lastLangRev !== langRev || ui.lastLang !== curLang);

  if (ctx.state?.prebuilderInitialTab) {
    ui.activeTab = ctx.state.prebuilderInitialTab;
    ctx.state.prebuilderInitialTab = null;
  }

  if (langChanged) {
    ui.lastLangRev = langRev;
    ui.lastLang = curLang;
    ui.boardsData = {};
    ui.metaGuide = null;
    ui.needsAutoFit = true;
    // Instant re-render in the new language immediately while PlayNC data refreshes in background!
    draw(container, ctx);
    if (ctx.state?.myCharacter?.profile) {
      importFromMyCharacter(container, ctx, true, true);
      return;
    }
    Promise.allSettled([
      loadMetaGuide(container, ctx),
      loadDaevanionBoard(ui.activeBoardId, container, ctx)
    ]);
    loadKiskBenchmark(container, ctx, false);
    return;
  }

  if (!ui.initialized) {
    ui.initialized = true;
    ui.lastLangRev = langRev;
    ui.lastLang = curLang;
    ui.needsAutoFit = true;

    // Instant zero-wait initial render from cached active character OR default class/draft!
    if (ctx.state?.myCharacter?.profile) {
      hydrateProfileIntoUi(ctx.state.myCharacter.profile);
    } else {
      ui.skills = buildDefaultSkillsList(ui.className);
      ui.skillSpecialties = loadLocalSpecialtiesForContext(`class:${ui.className}`);
      ui.arcanas = defaultArcanasForClass(ui.className, ui.skills);
    }
    if (Array.isArray(ctx.state?.prebuilderDrafts) && ctx.state.prebuilderDrafts.length > 0) {
      ui.drafts = ctx.state.prebuilderDrafts;
    }
    draw(container, ctx);

    // Non-blocking parallel background hydration (zero 4-5s blocking wait!)
    loadDrafts(ctx).then(() => {
      if (container.querySelector('[data-prebuilder-root]') && !isUserTypingInPreBuilder(container)) {
        draw(container, ctx);
      }
    });
    if (ctx.state?.myCharacter?.profile) {
      importFromMyCharacter(container, ctx, true, false);
      return;
    }
    Promise.allSettled([
      loadMetaGuide(container, ctx),
      loadDaevanionBoard(ui.activeBoardId, container, ctx)
    ]);
    loadKiskBenchmark(container, ctx, false);
    return;
  }

  // If active character switched or arrived asynchronously after initial open, auto-import cleanly
  const activeCharProfile = ctx.state?.myCharacter?.profile;
  if (activeCharProfile?.id && activeCharProfile.id !== ui.importedChar?.id) {
    importFromMyCharacter(container, ctx, true, false);
    return;
  }

  if (ui.activeTab === 'daevanion') {
    ui.needsAutoFit = true;
  }
  draw(container, ctx);
  loadKiskBenchmark(container, ctx, false);
}
