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
  for (const legacyId of ['armory-v712-styles', 'armory-v713-styles', 'aetherlog-daev-ingame-v713', 'aetherlog-daev-rune-styles', 'aetherlog-daev-rune-styles-v715']) {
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
      .daev-board-canvas .daev-rune-tile.daev-rune-start {
        width: 78px;
        height: 78px;
      }
      .daev-board-canvas .daev-rune-tile.daev-rune-keystone {
        width: 76px;
        height: 76px;
      }
      .daev-board-canvas .daev-rune-tile:hover {
        transform: translate(-50%, -50%) scale(1.1) !important;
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
        background: linear-gradient(160deg, rgba(22, 30, 46, 0.97) 0%, rgba(9, 13, 23, 0.99) 100%);
        border: 1.6px solid var(--tile-border, rgba(148, 163, 184, 0.38));
        box-shadow:
          inset 0 1px 0 rgba(255, 255, 255, 0.14),
          inset 0 -2px 4px rgba(0, 0, 0, 0.72),
          0 4px 10px rgba(0, 0, 0, 0.66);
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

      /* Real PlayNC Skill Icon inside Skill/Keystone Daevanion Tiles */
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
      .daev-rune-tile.is-locked .daev-rune-skill-bg {
        opacity: 0.5;
        filter: grayscale(0.55) brightness(0.68);
      }
      .daev-rune-tile.is-locked:hover .daev-rune-skill-bg {
        opacity: 0.84;
        filter: grayscale(0.15) brightness(0.92);
      }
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
        position: absolute;
        inset: 0;
        display: grid;
        place-items: center;
        pointer-events: none;
        z-index: 1;
        opacity: 0.2;
        transition: opacity 0.16s ease, filter 0.16s ease;
      }
      .daev-rune-watermark svg {
        width: 78%;
        height: 78%;
        display: block;
      }
      .daev-rune-tile.is-active .daev-rune-watermark {
        opacity: 0.22;
        filter: drop-shadow(0 0 5px var(--tile-glow, rgba(56, 189, 248, 0.45)));
      }
      .daev-rune-tile.is-locked .daev-rune-watermark {
        opacity: 0.14;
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
        z-index: 3;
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
      .daev-rune-stone.has-skill-icon .daev-rune-in-body {
        height: 100%;
        justify-content: flex-end;
        padding-bottom: 2px;
      }
      .daev-rune-in-val {
        font-family: var(--font-mono);
        font-variant-numeric: tabular-nums;
        font-size: 13.5px;
        font-weight: 900;
        line-height: 1.05;
        letter-spacing: -0.02em;
        color: var(--tile-val-color, #ffffff);
        text-shadow:
          0 1px 2px rgba(0, 0, 0, 1),
          0 0 7px rgba(0, 0, 0, 0.92);
        max-width: 100%;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .daev-rune-in-stat {
        font-size: 9.5px;
        font-weight: 800;
        line-height: 1.08;
        letter-spacing: 0.015em;
        text-transform: uppercase;
        color: var(--tile-stat-color, #e2e8f0);
        text-shadow: 0 1px 3px rgba(0, 0, 0, 1);
        max-width: 100%;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .daev-rune-in-skill {
        font-size: 9.8px;
        font-weight: 900;
        line-height: 1.08;
        letter-spacing: -0.01em;
        color: #ffffff;
        text-shadow:
          -1px -1px 0 rgba(0, 0, 0, 0.95),
           1px -1px 0 rgba(0, 0, 0, 0.95),
          -1px  1px 0 rgba(0, 0, 0, 0.95),
           1px  1px 0 rgba(0, 0, 0, 0.95),
           0 2px 4px rgba(0, 0, 0, 0.98);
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
        padding: 1px 6px;
        min-height: 15px;
        border-radius: 999px;
        font-family: var(--font-mono);
        font-size: 9.5px;
        font-weight: 900;
        line-height: 1.1;
        color: #ecfeff;
        background: var(--tile-pill-bg, rgba(8, 51, 68, 0.9));
        border: 1px solid var(--tile-border, rgba(56, 189, 248, 0.85));
        text-shadow: 0 1px 2px rgba(0, 0, 0, 0.95);
        box-shadow: 0 1px 5px rgba(0, 0, 0, 0.72);
      }
      .daev-rune-in-star {
        font-size: 14px;
        line-height: 1;
        color: #fde047;
        text-shadow: 0 0 8px rgba(250, 204, 21, 0.85), 0 1px 2px rgba(0, 0, 0, 0.95);
      }
      .daev-rune-in-board {
        font-size: 9.5px;
        font-weight: 900;
        line-height: 1.08;
        letter-spacing: 0.02em;
        text-transform: uppercase;
        color: #fef08a;
        text-shadow: 0 1px 3px rgba(0, 0, 0, 0.98);
        max-width: 100%;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .daev-rune-in-start-tag {
        font-family: var(--font-mono);
        font-size: 7.5px;
        font-weight: 900;
        letter-spacing: 0.1em;
        color: #fde68a;
        padding: 0 4px;
        border-radius: 3px;
        background: rgba(250, 204, 21, 0.22);
        border: 1px solid rgba(250, 204, 21, 0.58);
        line-height: 1.3;
      }

      /* Active (Open) Luminous Rune Stone */
      .daev-rune-tile.is-active .daev-rune-stone {
        background: var(--tile-bg, linear-gradient(160deg, rgba(22, 44, 74, 0.96) 0%, rgba(9, 14, 26, 0.98) 100%));
        border-color: var(--tile-border, rgba(56, 189, 248, 0.88));
        box-shadow:
          0 0 15px var(--tile-glow, rgba(56, 189, 248, 0.58)),
          inset 0 1px 0 rgba(255, 255, 255, 0.26),
          inset 0 -2px 4px rgba(0, 0, 0, 0.55),
          0 4px 12px rgba(0, 0, 0, 0.68);
      }

      /* Locked Dark Stone (crisp readable text even zoomed out) */
      .daev-rune-tile.is-locked .daev-rune-stone {
        background: linear-gradient(160deg, rgba(16, 22, 35, 0.96) 0%, rgba(7, 10, 18, 0.99) 100%);
        border-color: rgba(100, 116, 139, 0.4);
        box-shadow:
          inset 0 1px 0 rgba(255, 255, 255, 0.06),
          inset 0 -2px 5px rgba(0, 0, 0, 0.8),
          0 3px 8px rgba(0, 0, 0, 0.6);
      }
      .daev-rune-tile.is-locked .daev-rune-in-val,
      .daev-rune-tile.is-locked .daev-rune-in-skill {
        color: #e2e8f0;
        opacity: 0.88;
      }
      .daev-rune-tile.is-locked .daev-rune-in-stat {
        color: #cbd5e1;
        opacity: 0.82;
      }
      .daev-rune-tile.is-locked .daev-rune-in-pill {
        background: rgba(30, 41, 59, 0.85);
        border-color: rgba(148, 163, 184, 0.52);
        color: #e2e8f0;
      }
      .daev-rune-tile.is-locked:hover .daev-rune-stone {
        border-color: rgba(148, 163, 184, 0.78);
      }
      .daev-rune-tile.is-locked:hover .daev-rune-in-val,
      .daev-rune-tile.is-locked:hover .daev-rune-in-skill,
      .daev-rune-tile.is-locked:hover .daev-rune-in-stat {
        opacity: 1;
        color: #ffffff;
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

      /* ALL BOARDS · TOTALS Summary Card */
      .daev-all-boards-totals {
        margin-top: 12px;
        padding: 14px 16px;
        border-radius: 12px;
        background: linear-gradient(160deg, rgba(13, 19, 32, 0.96) 0%, rgba(8, 12, 22, 0.98) 100%);
        border: 1px solid rgba(56, 189, 248, 0.24);
        box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.05), 0 8px 24px rgba(0, 0, 0, 0.34);
      }
      .daev-totals-stats-grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(175px, 1fr));
        gap: 6px;
      }
      .daev-totals-stat-pill {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 8px;
        padding: 6px 10px;
        border-radius: 8px;
        background: rgba(15, 23, 42, 0.76);
        border: 1px solid rgba(148, 163, 184, 0.16);
        font-size: 0.76rem;
        min-width: 0;
      }
      .daev-totals-skills-grid {
        display: grid;
        grid-template-columns: repeat(4, minmax(0, 1fr));
        gap: 8px;
      }
      .daev-totals-skill-item {
        display: flex;
        align-items: center;
        gap: 8px;
        padding: 6px 9px;
        border-radius: 9px;
        background: rgba(15, 23, 42, 0.82);
        border: 1px solid rgba(56, 189, 248, 0.28);
        min-width: 0;
      }
      @media (max-width: 1120px) {
        .daev-totals-skills-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
      }
      @media (max-width: 640px) {
        .daev-totals-skills-grid { grid-template-columns: 1fr; }
      }

      /* Tarot-Style 6-Column Arcana Meta Showcase (Armory & Pre-Builder) */
      .a2-arcana-tarot-grid {
        display: grid;
        grid-template-columns: repeat(6, minmax(0, 1fr));
        gap: 10px;
        align-items: stretch;
      }
      @media (max-width: 1340px) {
        .a2-arcana-tarot-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); }
      }
      @media (max-width: 760px) {
        .a2-arcana-tarot-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
      }
      @media (max-width: 500px) {
        .a2-arcana-tarot-grid { grid-template-columns: 1fr; }
      }
      .a2-arcana-tarot-card {
        position: relative;
        display: flex;
        flex-direction: column;
        border-radius: 13px;
        background: linear-gradient(180deg, rgba(20, 24, 38, 0.97) 0%, rgba(11, 14, 24, 0.99) 52%, rgba(9, 12, 20, 1) 100%);
        border: 1px solid var(--arc-border, rgba(212, 175, 95, 0.34));
        box-shadow: inset 0 1px 0 rgba(255, 235, 180, 0.12), 0 10px 26px rgba(0, 0, 0, 0.45);
        overflow: hidden;
        transition: transform 0.16s cubic-bezier(0.22, 1, 0.36, 1), border-color 0.16s ease, box-shadow 0.16s ease;
        min-width: 0;
      }
      .a2-arcana-tarot-card:hover {
        transform: translateY(-3px);
        border-color: var(--arc-hover-border, rgba(251, 191, 36, 0.72));
        box-shadow: inset 0 1px 0 rgba(255, 240, 200, 0.22), 0 14px 32px rgba(0, 0, 0, 0.56), 0 0 18px var(--arc-glow, rgba(245, 158, 11, 0.18));
      }
      .a2-arcana-tarot-card.is-selected {
        border-color: #38bdf8;
        box-shadow: 0 0 0 1.5px rgba(56, 189, 248, 0.75), 0 12px 28px rgba(0, 0, 0, 0.56);
      }
      .a2-arcana-tarot-art-wrap {
        position: relative;
        padding: 14px 12px 10px;
        display: flex;
        align-items: center;
        justify-content: center;
        background: radial-gradient(circle at 50% 42%, var(--arc-radial, rgba(245, 158, 11, 0.22)) 0%, rgba(10, 13, 22, 0.92) 74%);
        border-bottom: 1px solid rgba(251, 191, 36, 0.14);
        min-height: 126px;
      }
      .a2-arcana-tarot-frame {
        position: relative;
        width: 78px;
        height: 102px;
        border-radius: 8px;
        padding: 3px;
        background: linear-gradient(155deg, #f7dd94 0%, #b8842e 45%, #f2cf78 100%);
        box-shadow: 0 8px 20px rgba(0, 0, 0, 0.72), 0 0 14px var(--arc-glow, rgba(245, 158, 11, 0.24));
        transform: rotate(-3.2deg);
        transition: transform 0.22s cubic-bezier(0.22, 1, 0.36, 1);
      }
      .a2-arcana-tarot-card:hover .a2-arcana-tarot-frame {
        transform: rotate(0deg) scale(1.04);
      }
      .a2-arcana-tarot-frame-inner {
        position: relative;
        width: 100%;
        height: 100%;
        border-radius: 5px;
        overflow: hidden;
        background: radial-gradient(circle at 50% 35%, #272235 0%, #0d0f1a 100%);
        border: 1px solid rgba(255, 243, 199, 0.42);
        display: grid;
        place-items: center;
      }
      .a2-arcana-tarot-frame-inner img {
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
      }
      .a2-arcana-tarot-vignette {
        position: absolute;
        inset: 0;
        pointer-events: none;
        background: radial-gradient(circle at 50% 42%, transparent 48%, rgba(6, 8, 16, 0.62) 100%);
      }
      .a2-arcana-enchant-badge {
        position: absolute;
        top: 8px;
        right: 9px;
        padding: 1px 6px;
        border-radius: 6px;
        font-family: var(--font-mono);
        font-size: 0.71rem;
        font-weight: 900;
        color: #fef3c7;
        background: linear-gradient(135deg, rgba(180, 83, 9, 0.92), rgba(120, 53, 15, 0.96));
        border: 1px solid rgba(253, 224, 71, 0.7);
        box-shadow: 0 2px 8px rgba(0, 0, 0, 0.62);
        z-index: 3;
      }
      .a2-arcana-slot-corner {
        position: absolute;
        top: 8px;
        left: 9px;
        font-size: 0.62rem;
        font-weight: 800;
        letter-spacing: 0.06em;
        text-transform: uppercase;
        color: #cbd5e1;
        background: rgba(9, 13, 24, 0.78);
        border: 1px solid rgba(148, 163, 184, 0.28);
        border-radius: 5px;
        padding: 1px 5px;
        z-index: 3;
      }
      .a2-arcana-tarot-body {
        padding: 9px 10px 8px;
        display: flex;
        flex-direction: column;
        gap: 7px;
        flex: 1;
        min-width: 0;
      }
      .a2-arcana-tarot-title {
        font-size: 0.72rem;
        font-weight: 900;
        letter-spacing: 0.055em;
        text-transform: uppercase;
        text-align: center;
        color: #f3d08a;
        line-height: 1.22;
        text-shadow: 0 1px 4px rgba(0, 0, 0, 0.85);
        min-height: 2.4em;
        display: -webkit-box;
        -webkit-line-clamp: 2;
        -webkit-box-orient: vertical;
        overflow: hidden;
      }
      .a2-arcana-tarot-chips {
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 4px;
        flex-wrap: wrap;
      }
      .a2-arcana-tarot-chip {
        font-size: 0.62rem;
        padding: 1px 6px;
        border-radius: 999px;
        background: rgba(251, 191, 36, 0.1);
        border: 1px solid rgba(251, 191, 36, 0.28);
        color: #fde68a;
        max-width: 100%;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .a2-arcana-diamond-meter {
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 6px;
        padding: 4px 6px;
        border-radius: 7px;
        background: rgba(15, 23, 42, 0.72);
        border: 1px solid rgba(148, 163, 184, 0.14);
        font-size: 0.66rem;
        font-weight: 700;
        color: #cbd5e1;
      }
      .a2-arcana-diamonds {
        display: inline-flex;
        align-items: center;
        gap: 2px;
        font-size: 0.76rem;
        line-height: 1;
      }
      .a2-arcana-diamonds .is-lit {
        color: #fbbf24;
        text-shadow: 0 0 6px rgba(251, 191, 36, 0.65);
      }
      .a2-arcana-diamonds .is-dim {
        color: rgba(148, 163, 184, 0.28);
      }
      .a2-arcana-skill-list {
        display: flex;
        flex-direction: column;
        gap: 4px;
        margin-top: 2px;
      }
      .a2-arcana-skill-row {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 5px;
        padding: 4px 6px;
        border-radius: 7px;
        background: rgba(15, 23, 42, 0.74);
        border: 1px solid rgba(148, 163, 184, 0.16);
        min-width: 0;
        transition: opacity 0.14s ease, border-color 0.14s ease, background 0.14s ease;
      }
      .a2-arcana-skill-row.is-meta {
        background: linear-gradient(90deg, rgba(16, 185, 129, 0.16) 0%, rgba(14, 116, 144, 0.14) 100%);
        border-color: rgba(52, 211, 153, 0.44);
      }
      .a2-arcana-skill-row.is-offmeta {
        opacity: 0.56;
      }
      .a2-arcana-skill-row.is-empty {
        opacity: 0.34;
        border-style: dashed;
      }
      .a2-arcana-level-pips {
        display: inline-flex;
        align-items: center;
        gap: 2px;
        flex-shrink: 0;
      }
      .a2-arcana-level-pip {
        width: 8px;
        height: 4px;
        border-radius: 2px;
        background: rgba(148, 163, 184, 0.2);
      }
      .a2-arcana-level-pip.is-on {
        background: #38bdf8;
        box-shadow: 0 0 5px rgba(56, 189, 248, 0.7);
      }
      .a2-arcana-skill-row.is-meta .a2-arcana-level-pip.is-on {
        background: #34d399;
        box-shadow: 0 0 5px rgba(52, 211, 153, 0.7);
      }
      .a2-arcana-verdict {
        padding: 7px 10px;
        font-size: 0.71rem;
        font-weight: 800;
        letter-spacing: 0.02em;
        text-align: center;
        border-top: 1px solid rgba(148, 163, 184, 0.14);
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 5px;
      }
      .a2-arcana-verdict--meta {
        background: linear-gradient(90deg, rgba(16, 185, 129, 0.2), rgba(5, 150, 105, 0.14));
        color: #6ee7b7;
        border-top-color: rgba(52, 211, 153, 0.38);
      }
      .a2-arcana-verdict--keep {
        background: linear-gradient(90deg, rgba(71, 85, 105, 0.32), rgba(30, 41, 59, 0.34));
        color: #cbd5e1;
        border-top-color: rgba(148, 163, 184, 0.26);
      }
      .a2-arcana-verdict--craft {
        background: linear-gradient(90deg, rgba(220, 38, 38, 0.24), rgba(153, 27, 27, 0.18));
        color: #fca5a5;
        border-top-color: rgba(248, 113, 113, 0.42);
      }
    `;
    document.head.appendChild(shared);
  }

  for (const oldLayoutId of ['armory-layout-styles', 'armory-layout-styles-v716', 'armory-layout-styles-v717', 'armory-layout-styles-v718', 'armory-layout-styles-v719']) {
    const oldLayout = document.getElementById(oldLayoutId);
    if (oldLayout) oldLayout.remove();
  }
  if (document.getElementById('armory-layout-styles-v720')) return;
  const style = document.createElement('style');
  style.id = 'armory-layout-styles-v720';
  style.textContent = `
    [data-armory-root] {
      width: 100%;
      max-width: 100%;
      min-width: 0;
      box-sizing: border-box;
      overflow-x: clip;
    }
    /* Sleek Stale-While-Revalidate Top Shimmer Bar */
    .armory-swr-bar {
      height: 3px;
      width: 100%;
      border-radius: 999px;
      overflow: hidden;
      background: rgba(56, 189, 248, 0.14);
      margin-bottom: 8px;
      position: relative;
    }
    .armory-swr-bar::after {
      content: '';
      position: absolute;
      inset: 0;
      width: 42%;
      border-radius: 999px;
      background: linear-gradient(90deg, transparent, #38bdf8, #818cf8, transparent);
      animation: armorySwrSlide 1.15s ease-in-out infinite;
    }
    @keyframes armorySwrSlide {
      0% { transform: translateX(-110%); }
      100% { transform: translateX(260%); }
    }

    /* Authentic Aion 2 1:1 In-Game Title Styles (v7.19): 3 Ornate Overlapping-Emblem Banners, 2 Notched Plaques & Frameless Text — ZERO Emojis */
    .a2-title-banner {
      position: relative;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 7px;
      min-height: 30px;
      padding: 4px 16px 4px 14px;
      margin: 3px 12px;
      border-radius: 4px;
      border: 1.5px solid var(--tb-border, #d4a24c);
      background: var(--tb-bg, linear-gradient(180deg, #3c2814 0%, #24160a 52%, #150c05 100%));
      box-shadow:
        inset 0 1px 0 rgba(255, 255, 255, 0.2),
        inset 0 -1px 0 rgba(0, 0, 0, 0.72),
        0 3px 12px rgba(0, 0, 0, 0.65),
        0 0 16px var(--tb-glow, rgba(245, 158, 11, 0.28));
      vertical-align: middle;
      max-width: calc(100% - 24px);
      box-sizing: border-box;
      overflow: visible !important;
      isolation: isolate;
    }
    .a2-title-banner::before {
      content: '' !important;
      position: absolute;
      inset: 2px;
      border-radius: 2.5px;
      border: 1px solid var(--tb-inner, rgba(253, 224, 130, 0.44));
      pointer-events: none;
      z-index: 0;
    }
    .a2-title-banner::after {
      content: '' !important;
      position: absolute;
      inset: 1px;
      border-radius: 3px;
      background: var(--tb-sheen, linear-gradient(108deg, transparent 8%, rgba(251, 191, 36, 0.16) 24%, rgba(254, 240, 138, 0.24) 30%, transparent 46%, rgba(245, 158, 11, 0.12) 68%, transparent 86%));
      pointer-events: none;
      z-index: 0;
    }
    .a2-title-banner.is-size-hero {
      min-height: 34px;
      padding: 5px 19px 5px 17px;
      margin: 4px 14px;
      max-width: calc(100% - 28px);
    }
    .a2-title-banner.is-size-compact {
      min-height: 24px;
      padding: 2px 12px 2px 11px;
      margin: 2px 10px;
      gap: 5px;
      max-width: calc(100% - 20px);
    }
    .a2-title-banner.is-size-card {
      min-height: 30px;
      padding: 4px 14px 4px 13px;
      margin: 3px 11px;
      gap: 6px;
      width: calc(100% - 22px);
      max-width: calc(100% - 22px);
      justify-content: space-between;
    }
    .a2-title-banner-icon {
      position: relative;
      z-index: 3;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
      line-height: 0;
      pointer-events: none;
      filter: drop-shadow(0 2px 5px rgba(0, 0, 0, 0.82)) drop-shadow(0 0 6px var(--tb-icon-glow, rgba(56, 189, 248, 0.42)));
    }
    .a2-title-banner-icon--left {
      margin-left: -22px;
      margin-top: -3px;
      margin-bottom: -3px;
    }
    .a2-title-banner-icon--right {
      margin-right: -24px;
      margin-top: -4px;
      margin-bottom: -4px;
    }
    .a2-title-banner.is-size-compact .a2-title-banner-icon--left { margin-left: -17px; }
    .a2-title-banner.is-size-compact .a2-title-banner-icon--right { margin-right: -19px; }
    .a2-title-banner.is-size-card .a2-title-banner-icon--left { margin-left: -19px; }
    .a2-title-banner.is-size-card .a2-title-banner-icon--right { margin-right: -21px; }
    .a2-title-banner-text {
      position: relative;
      z-index: 2;
      font-family: Georgia, 'Palatino Linotype', 'Book Antiqua', 'Times New Roman', serif;
      font-size: 0.92rem;
      font-weight: 800;
      letter-spacing: 0.02em;
      line-height: 1.18;
      color: var(--tb-text, #fb923c);
      text-shadow:
        -1px -1px 0 var(--tb-stroke, #160903),
         1px -1px 0 var(--tb-stroke, #160903),
        -1px  1px 0 var(--tb-stroke, #160903),
         1px  1px 0 var(--tb-stroke, #160903),
         0px  2px 5px rgba(0, 0, 0, 0.94),
         0px  0px 10px var(--tb-text-glow, rgba(249, 115, 22, 0.34));
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      min-width: 0;
    }
    .a2-title-banner.is-size-hero .a2-title-banner-text { font-size: 0.98rem; }
    .a2-title-banner.is-size-compact .a2-title-banner-text { font-size: 0.78rem; }
    .a2-title-banner.is-size-card .a2-title-banner-text { font-size: 0.84rem; flex: 1; text-align: center; }

    /* 1. Transcendence [Season 1]: Dark-bronze/gold metallic frame + golden light streaks + orange serif */
    .a2-title-banner--transcendence {
      --tb-border: #d4a24c;
      --tb-inner: rgba(253, 224, 130, 0.45);
      --tb-bg: linear-gradient(180deg, #422c14 0%, #26180b 48%, #150c05 100%);
      --tb-sheen: linear-gradient(106deg, transparent 6%, rgba(245, 180, 60, 0.14) 20%, rgba(254, 240, 138, 0.26) 27%, transparent 40%, rgba(251, 191, 36, 0.12) 64%, rgba(253, 224, 130, 0.18) 70%, transparent 84%);
      --tb-text: #fb923c;
      --tb-stroke: #170802;
      --tb-text-glow: rgba(249, 115, 22, 0.36);
      --tb-glow: rgba(217, 148, 45, 0.3);
      --tb-icon-glow: rgba(56, 189, 248, 0.48);
    }
    /* 2. Abyss Marshal / Commander / Governor: Metallic silver-indigo + astral sheen + silver-white serif */
    .a2-title-banner--abyss-marshal {
      --tb-border: #c4b5e8;
      --tb-inner: rgba(233, 213, 255, 0.42);
      --tb-bg: linear-gradient(180deg, #31234a 0%, #1d1430 50%, #100b1d 100%);
      --tb-sheen: linear-gradient(108deg, transparent 8%, rgba(216, 180, 254, 0.14) 24%, rgba(255, 255, 255, 0.22) 32%, transparent 46%, rgba(192, 132, 252, 0.16) 70%, transparent 88%);
      --tb-text: #f1f5ff;
      --tb-stroke: #120820;
      --tb-text-glow: rgba(216, 180, 254, 0.42);
      --tb-glow: rgba(168, 85, 247, 0.34);
      --tb-icon-glow: rgba(232, 121, 249, 0.52);
    }
    /* 3. Winter / Holiday Event: Deep pine-and-crimson metallic frame + luminous mint-cyan serif */
    .a2-title-banner--winter-event {
      --tb-border: #d9b05b;
      --tb-inner: rgba(253, 230, 138, 0.38);
      --tb-bg: linear-gradient(92deg, #43121b 0%, #271a19 18%, #133226 50%, #271a19 82%, #43121b 100%);
      --tb-sheen: linear-gradient(108deg, transparent 10%, rgba(94, 234, 212, 0.12) 30%, rgba(254, 240, 138, 0.18) 44%, transparent 60%, rgba(248, 113, 113, 0.14) 80%, transparent 94%);
      --tb-text: #5eead4;
      --tb-stroke: #071c16;
      --tb-text-glow: rgba(94, 234, 212, 0.34);
      --tb-glow: rgba(217, 176, 91, 0.28);
      --tb-icon-glow: rgba(251, 191, 36, 0.46);
    }

    /* Authentic Aion 2 1:1 Notched-Corner Title Plaques (Divine Skill / Guiding Light) — Neutralizes theme.css pseudo collisions */
    .a2-title-plaque {
      --plaque-bg: #3b2326;
      --plaque-bg-end: #251417;
      --plaque-border: #d88c8c;
      --plaque-inner-border: rgba(216, 140, 140, 0.62);
      --plaque-text: #22e5d3;
      --plaque-stroke: #08181a;
      --plaque-glow: rgba(216, 140, 140, 0.3);
      position: relative;
      display: inline-flex;
      align-items: center;
      padding: 2px !important;
      background: var(--plaque-border) !important;
      clip-path: polygon(
        7px 0, calc(100% - 7px) 0,
        100% 7px, 100% calc(100% - 7px),
        calc(100% - 7px) 100%, 7px 100%,
        0 calc(100% - 7px), 0 7px
      );
      filter: drop-shadow(0 2px 6px rgba(0, 0, 0, 0.62)) drop-shadow(0 0 8px var(--plaque-glow));
      vertical-align: middle;
      max-width: 100%;
      box-sizing: border-box;
    }
    .a2-title-plaque::before,
    .a2-title-plaque::after {
      content: none !important;
      display: none !important;
    }
    .a2-title-plaque-inner {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 6px;
      padding: 4px 15px;
      background: linear-gradient(180deg, var(--plaque-bg) 0%, var(--plaque-bg-end) 100%);
      box-shadow:
        inset 0 0 0 1px var(--plaque-inner-border),
        inset 0 1px 0 rgba(255, 255, 255, 0.12),
        inset 0 -1px 0 rgba(0, 0, 0, 0.52);
      clip-path: polygon(
        6px 0, calc(100% - 6px) 0,
        100% 6px, 100% calc(100% - 6px),
        calc(100% - 6px) 100%, 6px 100%,
        0 calc(100% - 6px), 0 6px
      );
      min-width: 0;
      box-sizing: border-box;
    }
    .a2-title-plaque.is-size-hero .a2-title-plaque-inner { padding: 5px 17px; }
    .a2-title-plaque.is-size-compact .a2-title-plaque-inner { padding: 2px 10px; gap: 4px; }
    .a2-title-plaque.is-size-card { width: 100%; }
    .a2-title-plaque.is-size-card .a2-title-plaque-inner {
      padding: 4px 12px;
      gap: 6px;
      width: 100%;
      justify-content: center;
    }
    .a2-title-plaque-text {
      font-family: Georgia, 'Palatino Linotype', 'Book Antiqua', 'Times New Roman', serif !important;
      font-size: 0.92rem;
      font-weight: 800;
      letter-spacing: 0.02em;
      line-height: 1.18;
      color: var(--plaque-text) !important;
      text-shadow:
        -1px -1px 0 var(--plaque-stroke, #08181a),
         1px -1px 0 var(--plaque-stroke, #08181a),
        -1px  1px 0 var(--plaque-stroke, #08181a),
         1px  1px 0 var(--plaque-stroke, #08181a),
         0px  2px 4px rgba(0, 0, 0, 0.9) !important;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .a2-title-plaque.is-size-hero .a2-title-plaque-text { font-size: 0.96rem; }
    .a2-title-plaque.is-size-compact .a2-title-plaque-text { font-size: 0.77rem; }
    .a2-title-plaque.is-size-card .a2-title-plaque-text { font-size: 0.84rem; }
    .a2-title-plaque-tag {
      font-size: 0.58rem;
      font-weight: 800;
      letter-spacing: 0.07em;
      text-transform: uppercase;
      padding: 1px 5px;
      border-radius: 3px;
      background: rgba(0, 0, 0, 0.44);
      border: 1px solid var(--plaque-inner-border, rgba(255, 255, 255, 0.28));
      color: #f8fafc;
      flex-shrink: 0;
    }
    /* 4. Divine Skill: Notched rosy/salmon double-edged border (#d88c8c), dark maroon-brown (#3b2326), bright cyan-turquoise serif (#22e5d3) */
    .a2-title-plaque--divine {
      --plaque-bg: #3b2326;
      --plaque-bg-end: #241316;
      --plaque-border: #d88c8c;
      --plaque-inner-border: rgba(216, 140, 140, 0.64);
      --plaque-text: #22e5d3;
      --plaque-stroke: #07191c;
      --plaque-glow: rgba(216, 140, 140, 0.32);
    }
    /* 5. Guiding Light & Heroic/Unique: Notched antique-gold border (#c8a962), dark olive-charcoal (#24221a), pale champagne-gold serif (#efe0b0) */
    .a2-title-plaque--gold,
    .a2-title-plaque--unique,
    .a2-title-plaque--heroic,
    .a2-title-plaque--ludra {
      --plaque-bg: #24221a;
      --plaque-bg-end: #161510;
      --plaque-border: #c8a962;
      --plaque-inner-border: rgba(200, 169, 98, 0.58);
      --plaque-text: #efe0b0;
      --plaque-stroke: #171307;
      --plaque-glow: rgba(200, 169, 98, 0.28);
    }

    /* 6. Standard / Frameless Titles: Pure frameless glowing cyan/teal serif lettering with dark outline — NO border, NO box, NO emojis */
    .a2-title-frameless {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 2px 3px;
      background: transparent !important;
      border: none !important;
      box-shadow: none !important;
      font-family: Georgia, 'Palatino Linotype', 'Book Antiqua', 'Times New Roman', serif;
      font-size: 0.94rem;
      font-weight: 800;
      letter-spacing: 0.02em;
      line-height: 1.22;
      color: var(--tf-color, #5eead4) !important;
      text-shadow:
        -1px -1px 0 rgba(4, 10, 16, 0.96),
         1px -1px 0 rgba(4, 10, 16, 0.96),
        -1px  1px 0 rgba(4, 10, 16, 0.96),
         1px  1px 0 rgba(4, 10, 16, 0.96),
         0px  0px 11px var(--tf-glow, rgba(45, 212, 191, 0.48)) !important;
      vertical-align: middle;
      max-width: 100%;
    }
    .a2-title-frameless.is-size-hero { font-size: 1rem; }
    .a2-title-frameless.is-size-compact { font-size: 0.8rem; }
    .a2-title-frameless.is-size-card { font-size: 0.88rem; width: 100%; justify-content: center; text-align: center; }
    .a2-title-frameless--rare { --tf-color: #6ee7b7; --tf-glow: rgba(52, 211, 153, 0.44); }
    .a2-title-frameless--special { --tf-color: #5eead4; --tf-glow: rgba(45, 212, 191, 0.5); }
    .a2-title-frameless--legend { --tf-color: #38bdf8; --tf-glow: rgba(56, 189, 248, 0.48); }
    .a2-title-frameless--common { --tf-color: #67e8f9; --tf-glow: rgba(56, 189, 248, 0.44); }

    /* Titles Tab Showcase & Authentic Card Presentation */
    .a2-title-showcase-stage {
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 12px 18px;
      margin-top: 8px;
      border-radius: 10px;
      background: radial-gradient(ellipse at 50% 45%, rgba(30, 41, 59, 0.72) 0%, rgba(7, 11, 20, 0.94) 100%);
      border: 1px solid rgba(148, 163, 184, 0.18);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.05);
      overflow: visible;
    }
    .a2-title-card-stage {
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 6px 4px;
      min-height: 36px;
      overflow: visible;
    }
    .a2-title-cat-icon {
      width: 20px;
      height: 20px;
      object-fit: contain;
      flex-shrink: 0;
      vertical-align: middle;
      filter: drop-shadow(0 1px 3px rgba(0, 0, 0, 0.65));
    }
    .a2-title-stat-pip {
      display: inline-block;
      width: 5px;
      height: 5px;
      border-radius: 1px;
      transform: rotate(45deg);
      flex-shrink: 0;
      background: currentColor;
      opacity: 0.9;
    }
    .a2-title-active-pill {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      font-size: 0.65rem;
      font-weight: 800;
      letter-spacing: 0.05em;
      text-transform: uppercase;
      padding: 1px 7px;
      border-radius: 999px;
      background: rgba(250, 204, 21, 0.14);
      border: 1px solid rgba(250, 204, 21, 0.45);
      color: #fde047;
    }
    .a2-title-active-dot {
      width: 5px;
      height: 5px;
      border-radius: 50%;
      background: #fde047;
      box-shadow: 0 0 6px rgba(253, 224, 71, 0.85);
    }

    /* Authentic Abyss Rank Emblem Badge Card */
    .a2-abyss-rank-badge {
      display: inline-flex;
      align-items: center;
      gap: 10px;
      padding: 8px 13px 8px 10px;
      border-radius: 12px;
      background: linear-gradient(150deg, var(--abyss-bg-a, rgba(30, 20, 48, 0.94)) 0%, var(--abyss-bg-b, rgba(11, 15, 28, 0.97)) 100%);
      border: 1px solid var(--abyss-border, rgba(168, 85, 247, 0.45));
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.08), 0 8px 22px rgba(0, 0, 0, 0.36), 0 0 14px var(--abyss-glow, rgba(168, 85, 247, 0.16));
      min-width: 0;
    }
    .a2-abyss-rank-badge.is-standing {
      width: 100%;
      box-sizing: border-box;
      padding: 9px 11px;
      border-radius: 10px;
      justify-content: space-between;
    }
    .a2-abyss-rank-emblem {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
      filter: drop-shadow(0 2px 7px var(--abyss-glow, rgba(168, 85, 247, 0.42)));
    }
    .a2-abyss-rank-meta {
      display: flex;
      flex-direction: column;
      gap: 2px;
      min-width: 0;
    }
    .a2-abyss-rank-kicker {
      font-size: 0.6rem;
      font-weight: 800;
      letter-spacing: 0.1em;
      text-transform: uppercase;
      color: var(--abyss-accent, #c4b5fd);
    }
    .a2-abyss-rank-title {
      font-size: 0.88rem;
      font-weight: 800;
      color: #f8fafc;
      line-height: 1.15;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .a2-abyss-rank-sub {
      font-size: 0.7rem;
      color: #cbd5e1;
      display: flex;
      align-items: center;
      gap: 6px;
      flex-wrap: wrap;
    }

    /* Favorite Legions Quick-Access Bar */
    .a2-fav-legions-bar {
      display: flex;
      align-items: center;
      gap: 7px;
      flex-wrap: wrap;
      padding: 7px 12px;
      margin-bottom: 12px;
      border-radius: 11px;
      background: linear-gradient(90deg, rgba(245, 158, 11, 0.08) 0%, rgba(15, 23, 42, 0.86) 45%, rgba(12, 17, 30, 0.92) 100%);
      border: 1px solid rgba(251, 191, 36, 0.24);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.04);
    }
    .a2-fav-legions-label {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      font-size: 0.7rem;
      font-weight: 800;
      letter-spacing: 0.08em;
      text-transform: uppercase;
      color: #fbbf24;
      flex-shrink: 0;
      margin-right: 2px;
    }
    .a2-fav-legion-chip {
      display: inline-flex;
      align-items: center;
      gap: 0;
      border-radius: 999px;
      background: rgba(15, 23, 42, 0.88);
      border: 1px solid rgba(251, 191, 36, 0.34);
      overflow: hidden;
      transition: border-color 0.14s ease, transform 0.12s ease, box-shadow 0.14s ease;
      max-width: 100%;
    }
    .a2-fav-legion-chip:hover {
      border-color: rgba(251, 191, 36, 0.72);
      transform: translateY(-1px);
      box-shadow: 0 4px 12px rgba(0, 0, 0, 0.36);
    }
    .a2-fav-legion-open-btn {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 4px 8px 4px 10px;
      background: transparent;
      border: none;
      color: #f8fafc;
      font-size: 0.77rem;
      font-weight: 700;
      cursor: pointer;
      font-family: inherit;
    }
    .a2-fav-legion-open-btn:hover { color: #fde68a; }
    .a2-fav-legion-unpin-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      padding: 4px 8px 4px 5px;
      background: transparent;
      border: none;
      border-left: 1px solid rgba(148, 163, 184, 0.16);
      color: #94a3b8;
      font-size: 0.78rem;
      cursor: pointer;
      line-height: 1;
    }
    .a2-fav-legion-unpin-btn:hover { color: #fca5a5; background: rgba(239, 68, 68, 0.14); }
    .a2-fav-legion-toggle {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 2px 8px;
      border-radius: 999px;
      font-size: 0.74rem;
      font-weight: 700;
      cursor: pointer;
      border: 1px solid rgba(148, 163, 184, 0.28);
      background: rgba(15, 23, 42, 0.72);
      color: #cbd5e1;
      transition: all 0.14s ease;
    }
    .a2-fav-legion-toggle:hover {
      border-color: rgba(251, 191, 36, 0.65);
      color: #fde68a;
    }
    .a2-fav-legion-toggle.is-fav {
      border-color: rgba(251, 191, 36, 0.75);
      background: rgba(245, 158, 11, 0.2);
      color: #fde047;
      box-shadow: 0 0 10px rgba(245, 158, 11, 0.22);
    }

    /* Direct Navigation Loading Card */
    .a2-direct-loading-card {
      padding: 36px 24px;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 12px;
      text-align: center;
      border: 1px solid rgba(56, 189, 248, 0.35);
      background: radial-gradient(circle at 50% 0%, rgba(56, 189, 248, 0.12), transparent 65%), rgba(12, 18, 30, 0.94);
    }

    /* Armory History Tab (KPIs + SVG Combat Power Chart + Daily Activity Strip + What Changed) */
    .a2-history-kpi-grid {
      display: grid;
      grid-template-columns: repeat(5, minmax(0, 1fr));
      gap: 9px;
      margin-bottom: 12px;
    }
    @media (max-width: 1080px) {
      .a2-history-kpi-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); }
    }
    @media (max-width: 640px) {
      .a2-history-kpi-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    }
    .a2-history-chart {
      position: relative;
      width: 100%;
      border-radius: 12px;
      background: linear-gradient(180deg, rgba(10, 15, 28, 0.94) 0%, rgba(7, 10, 18, 0.98) 100%);
      border: 1px solid rgba(56, 189, 248, 0.22);
      padding: 12px 14px 10px;
      box-sizing: border-box;
    }
    .a2-history-tooltip {
      position: absolute;
      pointer-events: none;
      z-index: 20;
      min-width: 170px;
      max-width: 240px;
      padding: 8px 10px;
      border-radius: 9px;
      background: rgba(8, 12, 22, 0.97);
      border: 1px solid rgba(56, 189, 248, 0.55);
      box-shadow: 0 10px 26px rgba(0, 0, 0, 0.72);
      font-size: 0.73rem;
      display: none;
    }
    .a2-history-activity-strip {
      display: flex;
      align-items: flex-end;
      gap: 3px;
      height: 22px;
      margin-top: 8px;
      padding-top: 6px;
      border-top: 1px solid rgba(148, 163, 184, 0.12);
    }
    .a2-history-activity-cell {
      flex: 1;
      min-width: 4px;
      border-radius: 2px;
      background: rgba(148, 163, 184, 0.14);
      transition: transform 0.12s ease, background 0.14s ease;
    }
    .a2-history-activity-cell.is-active {
      background: linear-gradient(180deg, #38bdf8, #0284c7);
      box-shadow: 0 0 6px rgba(56, 189, 248, 0.45);
    }
    .a2-what-changed-list {
      display: flex;
      flex-direction: column;
      gap: 9px;
    }
    .a2-what-changed-card {
      padding: 11px 14px;
      border-radius: 10px;
      background: rgba(13, 19, 32, 0.86);
      border: 1px solid rgba(148, 163, 184, 0.16);
      display: flex;
      flex-direction: column;
      gap: 8px;
    }

    /* Upgraded Hero Combat Power & Item Level Showcase Cards */
    .armory-hero-kpi-card {
      position: relative;
      padding: 10px 15px 12px;
      border-radius: 12px;
      background: linear-gradient(155deg, rgba(14, 20, 34, 0.92) 0%, rgba(8, 12, 22, 0.96) 100%);
      border: 1px solid rgba(148, 163, 184, 0.22);
      min-width: 144px;
      overflow: hidden;
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.06), 0 8px 22px rgba(0, 0, 0, 0.34);
    }
    .armory-hero-kpi-bar {
      position: absolute;
      left: 0;
      right: 0;
      bottom: 0;
      height: 3px;
    }

    /* Overview 2-Column Layout */
    .armory-equip-3d-layout {
      display: grid;
      grid-template-columns: minmax(360px, 434px) minmax(0, 1fr);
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
      grid-template-columns: minmax(290px, 340px) minmax(0, 1fr);
    }
    .armory-overview-left-col,
    .armory-overview-right-col {
      display: flex;
      flex-direction: column;
      gap: 10px;
      min-width: 0;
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
    .armory-gear-grid-compact {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 6px;
    }
    .armory-gear-card-compact {
      padding: 6px 9px;
      border-radius: 9px;
      display: flex;
      gap: 8px;
      align-items: flex-start;
      cursor: pointer;
      transition: transform 0.12s ease, border-color 0.14s ease, background 0.14s ease;
      min-width: 0;
    }
    .armory-gear-card-compact:hover {
      transform: translateY(-1px);
    }

    /* Combat Power Breakdown + Standing 2-Column Grid */
    .armory-intel-grid {
      display: grid;
      grid-template-columns: minmax(0, 1.35fr) minmax(0, 1fr);
      gap: 10px;
      align-items: stretch;
    }
    .cp-breakdown-bar {
      display: flex;
      width: 100%;
      height: 10px;
      border-radius: 999px;
      overflow: hidden;
      background: rgba(15, 23, 42, 0.85);
      border: 1px solid rgba(148, 163, 184, 0.18);
      gap: 1px;
    }
    .cp-breakdown-row {
      display: flex;
      flex-direction: column;
      border-radius: 7px;
      border: 1px solid transparent;
      transition: background 0.12s ease, border-color 0.12s ease;
    }
    .cp-breakdown-row-btn {
      width: 100%;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      padding: 4px 7px;
      background: transparent;
      border: none;
      color: inherit;
      cursor: pointer;
      text-align: left;
      font-family: inherit;
    }
    .cp-breakdown-row:hover {
      background: rgba(30, 41, 59, 0.45);
      border-color: rgba(148, 163, 184, 0.16);
    }
    .cp-breakdown-row.is-open {
      background: rgba(30, 41, 59, 0.62);
      border-color: rgba(56, 189, 248, 0.34);
    }
    .standing-row {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 10px;
      padding: 8px 10px;
      border-radius: 9px;
      background: rgba(15, 23, 42, 0.68);
      border: 1px solid rgba(148, 163, 184, 0.16);
    }

    /* Gear Upgrades & Soul Imprint Panel */
    .gear-upgrades-layout {
      display: grid;
      grid-template-columns: minmax(0, 1.35fr) minmax(250px, 1fr);
      gap: 10px;
      align-items: start;
    }
    .gear-upgrade-row {
      display: grid;
      grid-template-columns: minmax(110px, 1.4fr) 54px repeat(4, minmax(42px, 0.65fr));
      align-items: center;
      gap: 6px;
      padding: 5px 8px;
      border-radius: 7px;
      border: 1px solid transparent;
      cursor: pointer;
      font-size: 0.74rem;
      transition: background 0.12s ease, border-color 0.12s ease;
    }
    .gear-upgrade-row:hover {
      background: rgba(30, 41, 59, 0.52);
      border-color: rgba(148, 163, 184, 0.2);
    }
    .gear-upgrade-row.is-selected {
      background: rgba(56, 189, 248, 0.12);
      border-color: rgba(56, 189, 248, 0.5);
    }
    .roll-bars {
      display: inline-flex;
      align-items: flex-end;
      gap: 2px;
      height: 13px;
    }
    .roll-bar-pip {
      width: 4px;
      height: 12px;
      border-radius: 1.5px;
      background: rgba(148, 163, 184, 0.22);
    }

    /* Genus Insight Grid */
    .genus-insight-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(175px, 1fr));
      gap: 8px;
    }

    /* Daevanion Board Layout */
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
    @media (max-width: 1180px) {
      .armory-equip-3d-layout,
      .armory-equip-3d-layout.is-3d-hidden,
      .armory-intel-grid,
      .gear-upgrades-layout {
        grid-template-columns: 1fr;
      }
    }
    @media (max-width: 780px) {
      .armory-gear-grid-compact {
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

    /* AetherLog v7.20 — Browser-Style Multi-Character Tab Bar */
    .a2-armory-tabs-bar {
      display: flex;
      align-items: center;
      gap: 6px;
      padding: 6px 8px;
      margin-bottom: 10px;
      border-radius: 12px;
      background: linear-gradient(180deg, rgba(13, 19, 34, 0.94) 0%, rgba(8, 12, 22, 0.98) 100%);
      border: 1px solid rgba(148, 163, 184, 0.2);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.05), 0 6px 18px rgba(0, 0, 0, 0.34);
      min-width: 0;
      max-width: 100%;
      box-sizing: border-box;
    }
    .a2-armory-tabs-scroll {
      display: flex;
      align-items: center;
      gap: 6px;
      flex: 1 1 auto;
      min-width: 0;
      overflow-x: auto;
      scrollbar-width: thin;
      padding-bottom: 1px;
    }
    .a2-armory-tab {
      position: relative;
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 5px 7px 5px 9px;
      border-radius: 9px;
      background: rgba(15, 23, 42, 0.72);
      border: 1px solid rgba(148, 163, 184, 0.22);
      color: var(--text-secondary);
      font-size: 0.77rem;
      cursor: pointer;
      flex-shrink: 0;
      max-width: 260px;
      transition: border-color 0.14s ease, background 0.14s ease, box-shadow 0.14s ease, transform 0.12s ease;
    }
    .a2-armory-tab:hover {
      background: rgba(30, 41, 59, 0.85);
      border-color: rgba(148, 163, 184, 0.45);
      color: #f8fafc;
    }
    .a2-armory-tab.is-active {
      background: linear-gradient(135deg, rgba(14, 165, 233, 0.2) 0%, rgba(30, 41, 59, 0.92) 60%, rgba(15, 23, 42, 0.96) 100%);
      border-color: var(--tab-accent, #38bdf8);
      color: #f8fafc;
      box-shadow: 0 0 0 1px var(--tab-accent-soft, rgba(56, 189, 248, 0.45)), 0 0 14px var(--tab-accent-glow, rgba(56, 189, 248, 0.28));
    }
    .a2-armory-tab-btn {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      background: transparent;
      border: none;
      color: inherit;
      padding: 0;
      cursor: pointer;
      font-family: inherit;
      font-size: inherit;
      min-width: 0;
      text-align: left;
    }
    .a2-armory-tab-name {
      font-weight: 800;
      color: #f8fafc;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      max-width: 112px;
    }
    .a2-armory-tab-srv {
      font-size: 0.68rem;
      color: #94a3b8;
      white-space: nowrap;
    }
    .a2-armory-tab-cp {
      font-family: var(--font-mono);
      font-size: 0.68rem;
      font-weight: 800;
      color: var(--tab-accent, #7dd3fc);
      padding: 1px 5px;
      border-radius: 5px;
      background: rgba(15, 23, 42, 0.8);
      border: 1px solid rgba(148, 163, 184, 0.2);
      flex-shrink: 0;
    }
    .a2-armory-tab-close {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 18px;
      height: 18px;
      border-radius: 5px;
      border: none;
      background: transparent;
      color: #94a3b8;
      font-size: 0.78rem;
      line-height: 1;
      cursor: pointer;
      flex-shrink: 0;
      transition: background 0.12s ease, color 0.12s ease;
    }
    .a2-armory-tab-close:hover {
      background: rgba(239, 68, 68, 0.22);
      color: #fca5a5;
    }
    .a2-armory-tabs-actions {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      flex-shrink: 0;
      padding-left: 6px;
      border-left: 1px solid rgba(148, 163, 184, 0.18);
    }
    .a2-armory-tab-add {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 28px;
      height: 28px;
      border-radius: 8px;
      border: 1px dashed rgba(148, 163, 184, 0.42);
      background: rgba(15, 23, 42, 0.75);
      color: #cbd5e1;
      font-size: 1rem;
      font-weight: 800;
      cursor: pointer;
      transition: all 0.14s ease;
    }
    .a2-armory-tab-add:hover {
      border-color: #38bdf8;
      color: #7dd3fc;
      background: rgba(56, 189, 248, 0.14);
    }
    .a2-armory-tab-compare-btn {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      padding: 5px 10px;
      border-radius: 8px;
      border: 1px solid rgba(56, 189, 248, 0.55);
      background: linear-gradient(135deg, rgba(14, 165, 233, 0.24), rgba(99, 102, 241, 0.24));
      color: #e0f2fe;
      font-size: 0.74rem;
      font-weight: 800;
      cursor: pointer;
      white-space: nowrap;
      transition: all 0.14s ease;
    }
    .a2-armory-tab-compare-btn:hover {
      border-color: #7dd3fc;
      box-shadow: 0 0 12px rgba(56, 189, 248, 0.34);
      transform: translateY(-1px);
    }

    /* AetherLog v7.20 — Deep Side-by-Side Character Comparison */
    .a2-cmp-vs-banner {
      display: grid;
      grid-template-columns: minmax(0, 1fr) auto minmax(0, 1fr);
      gap: 12px;
      align-items: center;
      padding: 13px 16px;
      border-radius: 12px;
      background: linear-gradient(135deg, rgba(15, 23, 42, 0.94) 0%, rgba(10, 14, 26, 0.98) 50%, rgba(15, 23, 42, 0.94) 100%);
      border: 1px solid rgba(148, 163, 184, 0.22);
      margin-bottom: 12px;
    }
    @media (max-width: 860px) {
      .a2-cmp-vs-banner { grid-template-columns: 1fr; text-align: center; }
    }
    .a2-cmp-subtabs {
      display: flex;
      align-items: center;
      gap: 6px;
      flex-wrap: wrap;
      margin-bottom: 12px;
    }
    .a2-cmp-section-card {
      padding: 14px 16px;
      margin-bottom: 12px;
    }
    .a2-cmp-delta {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      padding: 1px 7px;
      border-radius: 999px;
      font-family: var(--font-mono);
      font-size: 0.76rem;
      font-weight: 800;
      white-space: nowrap;
    }
    .a2-cmp-delta.is-pos {
      color: #4ade80;
      background: rgba(34, 197, 94, 0.14);
      border: 1px solid rgba(74, 222, 128, 0.36);
    }
    .a2-cmp-delta.is-neg {
      color: #f87171;
      background: rgba(239, 68, 68, 0.14);
      border: 1px solid rgba(248, 113, 113, 0.36);
    }
    .a2-cmp-delta.is-zero {
      color: #94a3b8;
      background: rgba(148, 163, 184, 0.1);
      border: 1px solid rgba(148, 163, 184, 0.22);
    }
    .a2-cmp-gear-list {
      display: flex;
      flex-direction: column;
      gap: 6px;
    }
    .a2-cmp-gear-row {
      border-radius: 10px;
      border: 1px solid rgba(148, 163, 184, 0.18);
      background: rgba(12, 18, 32, 0.84);
      overflow: hidden;
      transition: border-color 0.14s ease, background 0.14s ease;
    }
    .a2-cmp-gear-row:hover {
      border-color: rgba(56, 189, 248, 0.42);
    }
    .a2-cmp-gear-row.is-open {
      border-color: rgba(56, 189, 248, 0.65);
      box-shadow: 0 6px 20px rgba(0, 0, 0, 0.35);
    }
    .a2-cmp-gear-head {
      display: grid;
      grid-template-columns: 112px minmax(0, 1fr) 150px minmax(0, 1fr);
      gap: 10px;
      align-items: center;
      padding: 8px 11px;
      cursor: pointer;
    }
    @media (max-width: 1020px) {
      .a2-cmp-gear-head {
        grid-template-columns: 1fr;
        gap: 6px;
      }
    }
    .a2-cmp-gear-cell {
      display: flex;
      align-items: center;
      gap: 8px;
      min-width: 0;
    }
    .a2-cmp-gear-expand {
      padding: 10px 14px 12px;
      border-top: 1px dashed rgba(148, 163, 184, 0.22);
      background: rgba(7, 11, 21, 0.92);
      display: grid;
      grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
      gap: 12px;
    }
    @media (max-width: 820px) {
      .a2-cmp-gear-expand { grid-template-columns: 1fr; }
    }
    .a2-cmp-delta-chips {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: center;
      gap: 4px;
    }
    .a2-cmp-mini-chip {
      font-family: var(--font-mono);
      font-size: 0.65rem;
      font-weight: 800;
      padding: 1px 5px;
      border-radius: 5px;
      white-space: nowrap;
    }
    .a2-cmp-mini-chip.is-pos { background: rgba(34, 197, 94, 0.16); color: #4ade80; border: 1px solid rgba(74, 222, 128, 0.36); }
    .a2-cmp-mini-chip.is-neg { background: rgba(239, 68, 68, 0.16); color: #f87171; border: 1px solid rgba(248, 113, 113, 0.36); }
    .a2-cmp-mini-chip.is-zero { background: rgba(148, 163, 184, 0.12); color: #94a3b8; border: 1px solid rgba(148, 163, 184, 0.2); }

    /* AetherLog v7.20 — Larger Legion Modal (generous viewport footprint + tall scrollable member table) */
    [data-legion-modal-shell] {
      padding: 0.75rem !important;
    }
    [data-legion-modal-shell] .legion-modal {
      width: min(95vw, 1440px) !important;
      max-width: 95vw !important;
      height: min(92vh, 960px) !important;
      max-height: 92vh !important;
      display: flex !important;
      flex-direction: column !important;
    }
    [data-legion-modal-shell] .legion-modal-header {
      flex-shrink: 0 !important;
    }
    [data-legion-modal-shell] .legion-modal-body {
      flex: 1 1 auto !important;
      min-height: 0 !important;
      display: flex !important;
      flex-direction: column !important;
      overflow-y: auto !important;
      gap: 10px !important;
      padding: 14px 18px 16px !important;
    }
    [data-legion-modal-shell] .legion-modal-body > *:not(.legion-roster-table-wrap) {
      flex-shrink: 0;
    }
    [data-legion-modal-shell] .legion-roster-table-wrap {
      flex: 1 1 auto !important;
      min-height: 460px !important;
      max-height: none !important;
      overflow-y: auto !important;
    }
  `;
  document.head.appendChild(style);
}

const REGIONS = [
  { id: 'eu', label: 'EU', labelDe: 'Europa (EU)', labelEn: 'Europe (EU)' },
  { id: 'nae', label: 'NAE', labelDe: 'NA Ost (NAE)', labelEn: 'NA East (NAE)' },
  { id: 'naw', label: 'NAW', labelDe: 'NA West (NAW)', labelEn: 'NA West (NAW)' },
  { id: 'la', label: 'LA', labelDe: 'Lateinamerika (LA)', labelEn: 'Latin America (LA)' },
  { id: 'as', label: 'AS', labelDe: 'Asien (AS)', labelEn: 'Asia (AS)' },
  { id: 'kr', label: 'KR', labelDe: 'Korea (KR)', labelEn: 'Korea (KR)' },
  { id: 'tw', label: 'TW', labelDe: 'Taiwan (TW)', labelEn: 'Taiwan (TW)' }
];

const ARMORY_CLASS_META = {
  templar: { key: 'Templar', de: 'Templer', en: 'Templar', color: '#38bdf8' },
  gladiator: { key: 'Gladiator', de: 'Gladiator', en: 'Gladiator', color: '#60a5fa' },
  assassin: { key: 'Assassin', de: 'Assassine', en: 'Assassin', color: '#f43f5e' },
  ranger: { key: 'Ranger', de: 'Jäger', en: 'Ranger', color: '#4ade80' },
  sorcerer: { key: 'Sorcerer', de: 'Zauberer', en: 'Sorcerer', color: '#c084fc' },
  spiritmaster: { key: 'Spiritmaster', de: 'Beschwörer', en: 'Spiritmaster', color: '#2dd4bf' },
  elementalist: { key: 'Elementalist', de: 'Elementalist', en: 'Elementalist', color: '#2dd4bf' },
  cleric: { key: 'Cleric', de: 'Kleriker', en: 'Cleric', color: '#facc15' },
  chanter: { key: 'Chanter', de: 'Kantor', en: 'Chanter', color: '#f472b6' },
  brawler: { key: 'Brawler', de: 'Raufbold', en: 'Brawler', color: '#fb923c' }
};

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

const DE_TO_EN_STAT_TRANSLATIONS = [
  [/^pve-angriffskraft|^pve-angriff$/i, 'PvE Attack'],
  [/^pvp-angriffskraft|^pvp-angriff$/i, 'PvP Attack'],
  [/^pve-verteidigung$/i, 'PvE Defense'],
  [/^pvp-verteidigung$/i, 'PvP Defense'],
  [/^pve-schadenstoleranz$/i, 'PvE Damage Tolerance'],
  [/^pvp-schadenstoleranz$/i, 'PvP Damage Tolerance'],
  [/^pve-schadensverst[äa]rkung$/i, 'PvE Damage Boost'],
  [/^pvp-schadensverst[äa]rkung$/i, 'PvP Damage Boost'],
  [/^boss-schadensverst[äa]rkung|^boss-schaden$/i, 'Boss Damage Boost'],
  [/^krit\.?\s*schadensverst[äa]rkung|^kritischer?\s*schaden$/i, 'Critical Damage Boost'],
  [/^krit\.?\s*treffer(?:rate)?|^kritischer?\s*treffer$/i, 'Critical Hit'],
  [/^krit\.?\s*resistenz|^kritische?\s*resistenz$/i, 'Critical Hit Resist'],
  [/^waffenschadensverst[äa]rkung|^waffenschaden$/i, 'Weapon Damage Boost'],
  [/^schadensverst[äa]rkung|^schadensbonus$/i, 'Damage Boost'],
  [/^schadenstoleranz|^schadensreduktion$/i, 'Damage Tolerance'],
  [/^angriffskraft|^angriff$/i, 'Attack'],
  [/^magieangriff$/i, 'Magic Attack'],
  [/^magieverst[äa]rkung$/i, 'Magic Boost'],
  [/^magieresistenz$/i, 'Magic Resist'],
  [/^magiepr[äa]zision$/i, 'Magic Accuracy'],
  [/^pr[äa]zision|^genauigkeit$/i, 'Accuracy'],
  [/^verteidigung|^abwehr$/i, 'Defense'],
  [/^kampftempo|^angriffstempo$/i, 'Combat Speed'],
  [/^wirkgeschwindigkeit|^zaubertempo$/i, 'Cast Speed'],
  [/^bewegungstempo$/i, 'Movement Speed'],
  [/^mehrfachtreffer(?:chance)?$/i, 'Multi-Hit Chance'],
  [/^abklingzeit(?:verringerung)?$/i, 'Cooldown Reduction'],
  [/^max\.?\s*(?:tp|lp|lebenspunkte)|^lebenspunkte$|^tp$|^lp$/i, 'Max HP'],
  [/^max\.?\s*mp$|^mp$/i, 'Max MP'],
  [/^(?:tp|lp)-regeneration$/i, 'HP Regen'],
  [/^mp-regeneration$/i, 'MP Regen'],
  [/^ausdauer$/i, 'Stamina'],
  [/^ausweichen$/i, 'Evasion'],
  [/^parieren$/i, 'Parry'],
  [/^blocken$/i, 'Block'],
  [/^heilungsverst[äa]rkung|^heilung$/i, 'Healing Boost'],
  [/^durchschlag$/i, 'Penetration'],
  [/^haupthand$/i, 'Main Hand'],
  [/^nebenhand$/i, 'Off Hand'],
  [/^helm$|^kopfschutz$/i, 'Helmet'],
  [/^schultern?$|^schulterschutz$/i, 'Pauldrons'],
  [/^brust(?:r[üu]stung)?$|^oberteil$/i, 'Chest'],
  [/^handschuhe$/i, 'Gloves'],
  [/^beine$|^beinschutz$|^hose$/i, 'Legs'],
  [/^schuhe$|^stiefel$/i, 'Boots'],
  [/^umhang$/i, 'Cloak'],
  [/^halskette$/i, 'Necklace'],
  [/^ohrring(\s*\d)?$/i, 'Earring$1'],
  [/^armband(\s*\d)?$/i, 'Bracelet$1'],
  [/^g[üu]rtel$/i, 'Belt'],
  [/^amulett$|^offenbarungsamulett$/i, 'Amulet']
];

function translateGearStatName(raw, isEn = false) {
  const s = String(raw || '').trim();
  if (!s || !isEn) return s;
  for (const [rx, en] of DE_TO_EN_STAT_TRANSLATIONS) {
    if (rx.test(s)) return s.replace(rx, en);
  }
  // Inline phrase fallback for compound lines like "Angriffskraft +42"
  return s
    .replace(/\bKrit\.?\s*Schadensverst[äa]rkung\b/gi, 'Critical Damage Boost')
    .replace(/\bKrit(?:ischer?)?\s*Treffer\b/gi, 'Critical Hit')
    .replace(/\bBoss-Schadensverst[äa]rkung\b/gi, 'Boss Damage Boost')
    .replace(/\bBoss-Schaden\b/gi, 'Boss Damage')
    .replace(/\bWaffenschaden\b/gi, 'Weapon Damage')
    .replace(/\bSchadensverst[äa]rkung\b/gi, 'Damage Boost')
    .replace(/\bSchadenstoleranz\b/gi, 'Damage Tolerance')
    .replace(/\bPvE-Angriff\b/gi, 'PvE Attack')
    .replace(/\bPvP-Angriff\b/gi, 'PvP Attack')
    .replace(/\bPvE-Verteidigung\b/gi, 'PvE Defense')
    .replace(/\bPvP-Verteidigung\b/gi, 'PvP Defense')
    .replace(/\bAngriffskraft\b/gi, 'Attack')
    .replace(/\bAngriff\b/gi, 'Attack')
    .replace(/\bVerteidigung\b/gi, 'Defense')
    .replace(/\bKampftempo\b/gi, 'Combat Speed')
    .replace(/\bPr[äa]zision\b/gi, 'Accuracy')
    .replace(/\bMehrfachtreffer\b/gi, 'Multi-Hit Chance')
    .replace(/\bMagieverst[äa]rkung\b/gi, 'Magic Boost')
    .replace(/\bMagieresistenz\b/gi, 'Magic Resist')
    .replace(/\bLebenspunkte\b/gi, 'Max HP')
    .replace(/\bAusweichen\b/gi, 'Evasion')
    .replace(/\bParieren\b/gi, 'Parry')
    .replace(/\bAbklingzeit\b/gi, 'Cooldown')
    .replace(/\bStufe\b/gi, 'Lv.');
}

function normalizeSkillMatchKey(raw) {
  return String(raw || '')
    .toLowerCase()
    .replace(/\s*(?:lv\.?|stufe)\s*[+\-]?\s*\d+.*$/i, '')
    .replace(/\s*[+\-]\s*\d+\s*$/i, '')
    .replace(/[^a-z0-9äöüß]+/gi, ' ')
    .trim();
}

function buildSkillIconLookup(c) {
  const map = new Map();
  if (!c || typeof c !== 'object') return map;
  const addEntry = (name, iconUrl) => {
    const cleanUrl = String(iconUrl || '').trim();
    if (!cleanUrl || /UT_FWindow_Daevanion_Node_/i.test(cleanUrl)) return;
    const key = normalizeSkillMatchKey(name);
    if (key && !map.has(key)) map.set(key, cleanUrl);
  };
  const pools = [
    ...(Array.isArray(c.skills) ? c.skills : []),
    ...(Array.isArray(c.activeSkills) ? c.activeSkills : []),
    ...(Array.isArray(c.passiveSkills) ? c.passiveSkills : []),
    ...(Array.isArray(c.stigmas) ? c.stigmas : [])
  ];
  for (const sk of pools) {
    if (!sk) continue;
    addEntry(sk.name || sk.skillName, sk.iconUrl || sk.icon);
    if (sk.nameEn) addEntry(sk.nameEn, sk.iconUrl || sk.icon);
    if (sk.nameDe) addEntry(sk.nameDe, sk.iconUrl || sk.icon);
  }
  for (const item of [...(Array.isArray(c.arcanas) ? c.arcanas : []), ...(Array.isArray(c.equipment) ? c.equipment : [])]) {
    for (const ss of extractSubSkills(item)) {
      addEntry(ss.skillName, ss.iconUrl);
    }
  }
  return map;
}

function lookupSkillIconFromMap(skillLookup, rawName) {
  if (!skillLookup || skillLookup.size === 0 || !rawName) return '';
  const key = normalizeSkillMatchKey(rawName);
  if (!key) return '';
  if (skillLookup.has(key)) return skillLookup.get(key);
  for (const [k, url] of skillLookup.entries()) {
    if (k.length >= 4 && (key.includes(k) || k.includes(key))) return url;
  }
  return '';
}

function resolveDaevanionNodeSkillIcon(node, skillLookup) {
  const direct = getValidDaevanionIconUrl(node);
  if (direct && /skill|sk_|ability/i.test(direct)) return direct;
  const candidates = [];
  if (Array.isArray(node?.effects)) {
    for (const ef of node.effects) candidates.push(ef);
  }
  if (node?.name) candidates.push(node.name);
  if (node?._cap?.line1) candidates.push(node._cap.line1);
  for (const cand of candidates) {
    const found = lookupSkillIconFromMap(skillLookup, cand);
    if (found) return found;
  }
  return direct || '';
}

const ARMORY_CLASS_META_SKILLS = {
  gladiator: ['rending blow', 'overhead slam', 'ruinous blow', 'rush strike', 'impact hit', 'destructive impulse', 'identify weakness', 'attack preparation', 'fury', 'zerreißen', 'überkopfschlag', 'sturmhieb', 'vernichtender schlag', 'angriffsvorbereitung', 'schwäche erkennen', 'zerstörerischer impuls', 'wut'],
  templar: ['judgment', 'punishing strike', 'shield smite', 'executing blade', 'blade storm', 'shield rush', 'impact hit', 'enhance health', 'ironclad defense', 'fury', 'urteil', 'strafender schlag', 'schildschlag'],
  assassin: ['heart gore', 'ambush', 'shadowstrike', 'savage fang', 'insignia explosion', 'spiral slice', 'exploit weakness', 'rear smite', 'heightened sixth sense', 'impact hit', 'hinterhalt', 'schattenschlag'],
  ranger: ['snipe', 'rapid fire', 'spiral arrow', 'deadshot', 'gale arrow', 'tempest arrow', 'concentrated fire', 'vigilant eye', 'focused eye', 'scharfschuss', 'schnellfeuer'],
  sorcerer: ['firestorm', 'blaze', 'hellfire', 'glacial smite', 'cold storm', 'pyroclasm', 'fire mark', 'absorb essence', 'grace of enhancement', 'feuersturm', 'höllenfeuer'],
  spiritmaster: ['cold shock', 'vacuum explosion', 'combustion', 'elemental fusion', 'curse of despair', 'spirit strike', 'element unification', 'mental focus'],
  cleric: ['radiant recovery', 'condemnation', 'healing light', 'divine punishment', 'judgment thunder', 'warm benediction', 'healing enhancement', 'prayer of concentration'],
  chanter: ['dark crush', 'resonance crush', 'incandescent blow', 'crushing blow', 'power of the storm', 'blessing of life', 'inspiring spell', 'attack preparation', 'impact hit'],
  brawler: ['flurry', 'torrent', 'beatdown', 'whirlwind', 'exploding fist', 'typhoon flurry', 'shatter frontline', 'dominance', 'impact hit', 'massive rage']
};

function getClassMetaSkillSet(className, res = null) {
  const out = new Set();
  const lowCls = String(className || '').trim().toLowerCase();
  const base = ARMORY_CLASS_META_SKILLS[lowCls] || ARMORY_CLASS_META_SKILLS.gladiator;
  for (const s of base) out.add(normalizeSkillMatchKey(s));
  if (Array.isArray(res?.arcanaAdvice)) {
    for (const tip of res.arcanaAdvice) {
      const matches = String(tip || '').match(/[A-Za-zÄÖÜäöüß'\-]{4,}(?:\s+[A-Za-zÄÖÜäöüß'\-]{3,}){0,2}/g) || [];
      for (const m of matches) {
        const nk = normalizeSkillMatchKey(m);
        if (nk.length >= 5) out.add(nk);
      }
    }
  }
  return out;
}

function isSkillOnArcanaMeta(skillName, metaSkillSet) {
  const key = normalizeSkillMatchKey(skillName);
  if (!key || !metaSkillSet || metaSkillSet.size === 0) return false;
  if (metaSkillSet.has(key)) return true;
  for (const m of metaSkillSet) {
    if (m.length >= 5 && (key.includes(m) || m.includes(key))) return true;
  }
  return false;
}

function evaluateArcanaTarotMeta(item, subSkills, metaSkillSet, t) {
  const skills = Array.isArray(subSkills) ? subSkills : [];
  let metaHits = 0;
  let totalLv = 0;
  const annotated = skills.map((sk) => {
    const onMeta = isSkillOnArcanaMeta(sk.skillName, metaSkillSet);
    if (onMeta) metaHits += 1;
    totalLv += Number(sk.bonusLevel || 1);
    return { ...sk, onMeta };
  });
  const denom = 4;
  const displayHits = Math.min(denom, metaHits);
  let verdict = 'craft';
  let verdictIcon = '✦';
  let verdictText = t('Neu herstellen', 'Craft a new one');
  if (!item || skills.length === 0) {
    verdict = 'craft';
    verdictIcon = '✦';
    verdictText = t('Neu herstellen', 'Craft a new one');
  } else if (metaHits >= 3 || (metaHits >= 2 && totalLv >= 7)) {
    verdict = 'meta';
    verdictIcon = '✓';
    verdictText = t('Auf Meta', 'On meta');
  } else if (metaHits >= 2 || (metaHits >= 1 && totalLv >= 5)) {
    verdict = 'keep';
    verdictIcon = '🔒';
    verdictText = t('Behalten', 'Keep');
  }
  return { annotated, metaHits: displayHits, denom, totalLv, verdict, verdictIcon, verdictText };
}

function normalizeRegion(reg) {
  const r = String(reg || 'eu').toLowerCase().trim();
  if (r === 'europe' || r === 'eu') return 'eu';
  if (r === 'naev' || r === 'na-east' || r === 'na_east' || r === 'na' || r === 'nae') return 'nae';
  if (r === 'na-west' || r === 'na_west' || r === 'naw') return 'naw';
  if (r === 'sa' || r === 'latam' || r === 'latin-america' || r === 'south-america' || r === 'la') return 'la';
  if (r === 'asia' || r === 'as') return 'as';
  if (r === 'korea' || r === 'kr') return 'kr';
  if (r === 'taiwan' || r === 'tw') return 'tw';
  return REGIONS.some((x) => x.id === r) ? r : 'eu';
}

function getRegionDisplayLabel(reg, ctx) {
  const code = normalizeRegion(reg);
  const hit = REGIONS.find((x) => x.id === code);
  if (!hit) return code.toUpperCase();
  return resolveEffectiveLang(ctx) === 'en' ? hit.labelEn : hit.labelDe;
}

function armoryClassLabel(className, ctx) {
  const clean = String(className || '').trim();
  if (!clean) return '—';
  const meta = ARMORY_CLASS_META[clean.toLowerCase()];
  if (!meta) return clean;
  return resolveEffectiveLang(ctx) === 'en' ? meta.en : meta.de;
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
  const clean = String(className || '').trim();
  const meta = ARMORY_CLASS_META[clean.toLowerCase()];
  if (ctx?.classColor) {
    const resolved = ctx.classColor(meta?.key || clean);
    if (resolved && resolved !== '#94a3b8' && resolved !== '#64748b') return resolved;
  }
  return ctx?.state?.settings?.classColors?.[meta?.key || clean] || meta?.color || '#60a5fa';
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

function abbreviateDaevStat(rawStat, maxLen = 11, isEn = false) {
  const clean = String(rawStat || '').replace(/\s+/g, ' ').trim();
  if (!clean) return '';
  for (const [rx, labelDe, labelEn] of DAEV_SHORT_STAT_MAP) {
    if (rx.test(clean)) return isEn ? labelEn : labelDe;
  }
  const stripped = clean
    .replace(/\b(bonus|increase|erhöhung|power|kraft|rate|chance)\b/gi, '')
    .replace(/\s+/g, ' ')
    .trim();
  return trimAtWordBoundary(stripped || clean, maxLen);
}

// Parse concise 2-line inside-node labels for In-Game Daevanion Tiles (never overflows, never uses "...")
function compactNodeCaption(node, boardTitle = '', isEn = false) {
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
      const skillLabel = trimAtWordBoundary(rawStat, 16);
      return {
        text: `${skillLabel} ${val}`,
        line1: skillLabel,
        line2: val,
        isSkill: true
      };
    }

    const shortStat = abbreviateDaevStat(rawStat, 11, isEn);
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
  lastLang: '',
  lastMyCharKey: '',
  profileTab: 'overview',
  get detailTab() { return this.profileTab; },
  set detailTab(v) { this.profileTab = v; },
  resonanceMode: 'pve',
  expandedPieces: new Set(),
  expandedSkillKey: null,
  expandedCpCategory: null,
  selectedUpgradeSlotKey: null,
  modalItem: null,
  // Browser-Style Multi-Character Open Tabs (up to 8, persisted in sessionStorage)
  openTabs: [],
  activeTabKey: '',
  openTabsLoaded: false,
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
  // Roster, Pinned & Favorite Legions
  roster: [],
  pinned: [],
  favoriteLegions: [],
  favoriteLegionsLoaded: false,
  // Direct Rankings->Armory loading target
  directLoadingTarget: null,
  // Inspected character (Stale-While-Revalidate + Language-Keyed Cache + Deep Background Hydration)
  charCache: {},
  swrRefreshing: false,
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
  // User Card showcase (active by default in left Overview column)
  show3dModel: true,
  // External Intel Caches (Non-blocking async enrichment: Npcap Observed Specialties + kisk.app Character Intel + Aion2Index History/Genus)
  observedSpecCache: {},
  observedSpecLoading: false,
  kiskCharCache: {},
  kiskCharLoading: false,
  specialtyMetaCache: {},
  genusCache: {},
  genusLoading: false,
  daevAllLoading: false,
  // Armory History tab state
  historyDays: 30,
  historyFilter: 'progress',
  historyCache: {},
  historyLoading: false,
  historyError: null,
  historyRivalOpen: false,
  historyRivalQuery: '',
  historyRivalData: null,
  historyRivalLoading: false,
  // Soul Binding Rate cache
  resonanceCache: {},
  // Compare state
  compareIds: [],
  compareDetails: {},
  compareSection: 'all',
  compareExpandedSlots: new Set(),
  compareLoadingIds: new Set(),
  compareSearch: [
    { query: '', region: '', loading: false, results: [], error: '', open: false },
    { query: '', region: '', loading: false, results: [], error: '', open: false }
  ],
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
let _directEventBound = false;
let _inspectSeq = 0;
let _lastMount = { container: null, ctx: null };

const FAV_LEGIONS_LS_KEY = 'aetherlog.favoriteLegions.v1';
const OPEN_TABS_SS_KEY = 'aetherlog.armoryOpenTabs.v1';
const ACTIVE_TAB_SS_KEY = 'aetherlog.armoryActiveTabKey.v1';
const MAX_OPEN_TABS = 8;

function makeOpenTabKey(ch) {
  if (!ch) return '';
  const reg = normalizeRegion(ch.region || ui.region || 'eu');
  const sid = Number(ch.serverId || 0) > 0
    ? String(Number(ch.serverId))
    : String(ch.server || ch.serverName || '').trim().toLowerCase();
  const ident = String(ch.id || ch.name || '').trim().toLowerCase();
  if (!ident) return '';
  return `${reg}:${sid}:${ident}`;
}

function findOpenTabIndex(chOrKey) {
  if (!chOrKey) return -1;
  if (typeof chOrKey === 'string') {
    const k = chOrKey.trim().toLowerCase();
    return ui.openTabs.findIndex((t) =>
      String(t.key || '').toLowerCase() === k ||
      String(t.id || '').toLowerCase() === k
    );
  }
  const key = makeOpenTabKey(chOrKey).toLowerCase();
  const id = String(chOrKey.id || '').trim().toLowerCase();
  const name = String(chOrKey.name || '').trim().toLowerCase();
  const reg = normalizeRegion(chOrKey.region || ui.region || 'eu');
  const sid = Number(chOrKey.serverId || 0);
  return ui.openTabs.findIndex((t) => {
    if (key && String(t.key || '').toLowerCase() === key) return true;
    if (id && t.id && String(t.id).toLowerCase() === id) return true;
    if (name && t.name && String(t.name).toLowerCase() === name && normalizeRegion(t.region || reg) === reg) {
      if (!sid || !Number(t.serverId || 0) || Number(t.serverId) === sid) return true;
    }
    return false;
  });
}

function saveOpenTabsToSession() {
  if (typeof sessionStorage === 'undefined') return;
  const trimmed = ui.openTabs.slice(0, MAX_OPEN_TABS);
  try {
    sessionStorage.setItem(OPEN_TABS_SS_KEY, JSON.stringify(trimmed));
    sessionStorage.setItem(ACTIVE_TAB_SS_KEY, String(ui.activeTabKey || ''));
  } catch {
    // Quota fallback: keep detail on active + newest tab, store lightweight metadata for older tabs
    try {
      const compact = trimmed.map((tab, idx) => ({
        ...tab,
        detail: (tab.key === ui.activeTabKey || idx >= trimmed.length - 2) ? tab.detail : null
      }));
      sessionStorage.setItem(OPEN_TABS_SS_KEY, JSON.stringify(compact));
      sessionStorage.setItem(ACTIVE_TAB_SS_KEY, String(ui.activeTabKey || ''));
    } catch {
      try {
        const metaOnly = trimmed.map((tab) => ({ ...tab, detail: null }));
        sessionStorage.setItem(OPEN_TABS_SS_KEY, JSON.stringify(metaOnly));
        sessionStorage.setItem(ACTIVE_TAB_SS_KEY, String(ui.activeTabKey || ''));
      } catch {}
    }
  }
}

function loadOpenTabsFromSession(ctx) {
  if (ui.openTabsLoaded || typeof sessionStorage === 'undefined') return;
  ui.openTabsLoaded = true;
  try {
    const raw = sessionStorage.getItem(OPEN_TABS_SS_KEY);
    const activeKey = sessionStorage.getItem(ACTIVE_TAB_SS_KEY) || '';
    if (!raw) return;
    const parsed = JSON.parse(raw);
    if (!Array.isArray(parsed)) return;
    const lang = resolvePlayNcLang(ctx);
    const valid = [];
    const seen = new Set();
    for (const item of parsed) {
      if (!item || (!item.id && !item.name) || isDemoCharacter(item) || isDemoCharacter(item.detail)) continue;
      const key = item.key || makeOpenTabKey(item);
      if (!key || seen.has(key.toLowerCase())) continue;
      seen.add(key.toLowerCase());
      const entry = {
        key,
        id: String(item.id || item.name),
        name: String(item.name || item.id),
        server: String(item.server || item.serverName || ''),
        serverId: Number(item.serverId || 0) || 0,
        region: normalizeRegion(item.region || ui.region || 'eu'),
        className: String(item.className || ''),
        combatPower: Number(item.combatPower || 0) || 0,
        profileImageUrl: String(item.profileImageUrl || ''),
        detail: (item.detail && typeof item.detail === 'object' && !isDemoCharacter(item.detail)) ? item.detail : null
      };
      valid.push(entry);
      if (entry.detail) {
        ui.compareDetails[entry.id] = entry.detail;
        if (entry.detail.id) ui.compareDetails[entry.detail.id] = entry.detail;
        putCachedChar(entry.detail, entry.region, entry.serverId || '', lang);
      }
      if (valid.length >= MAX_OPEN_TABS) break;
    }
    ui.openTabs = valid;
    if (activeKey && valid.some((t) => t.key === activeKey)) {
      ui.activeTabKey = activeKey;
    } else if (valid.length > 0) {
      ui.activeTabKey = valid[0].key;
    }
  } catch {}
}

function upsertOpenTab(char, { activate = true } = {}) {
  if (!char || (!char.id && !char.name) || isDemoCharacter(char)) return null;
  const reg = normalizeRegion(char.region || ui.region || 'eu');
  const sid = Number(char.serverId || 0) || 0;
  const serverName = String(char.server || char.serverName || '').trim();
  const idx = findOpenTabIndex(char);
  const existing = idx >= 0 ? ui.openTabs[idx] : null;
  const key = existing?.key || makeOpenTabKey({ ...char, region: reg, serverId: sid, server: serverName });
  const mergedDetail = existing?.detail
    ? mergeHydratedCharacter(existing.detail, char)
    : char;
  const entry = {
    key,
    id: String(char.id || existing?.id || char.name),
    name: String(char.name || existing?.name || char.id),
    server: serverName || existing?.server || '',
    serverId: sid || existing?.serverId || 0,
    region: reg,
    className: String(char.className || existing?.className || ''),
    combatPower: Number(char.combatPower || existing?.combatPower || 0) || 0,
    profileImageUrl: String(char.profileImageUrl || existing?.profileImageUrl || ''),
    detail: mergedDetail
  };
  if (idx >= 0) {
    ui.openTabs[idx] = entry;
  } else {
    if (ui.openTabs.length >= MAX_OPEN_TABS) {
      const evictIdx = ui.openTabs.findIndex((t) => t.key !== ui.activeTabKey);
      ui.openTabs.splice(evictIdx >= 0 ? evictIdx : 0, 1);
    }
    ui.openTabs.push(entry);
  }
  if (activate) {
    ui.activeTabKey = entry.key;
  }
  if (mergedDetail && entry.id) {
    ui.compareDetails[entry.id] = mergedDetail;
  }
  saveOpenTabsToSession();
  return entry;
}

function switchOpenTab(tabKey, container, ctx) {
  const idx = findOpenTabIndex(tabKey);
  if (idx < 0) return;
  const tab = ui.openTabs[idx];
  ui.activeTabKey = tab.key;
  ui.profileTab = 'overview';
  ui.searchOpen = false;
  ui.inspectError = null;
  ui.deepWarning = null;
  ui.inspectedWarning = null;
  ui.directLoadingTarget = null;
  ui.selectedBoardId = null;
  ui.selectedNodeId = null;
  ui.boardAutoFitKey = '';
  ui.boardUserAdjusted = false;
  ui.expandedSkillKey = null;
  ui.expandedPieces = new Set();
  ui.selectedUpgradeSlotKey = null;
  ui.modalItem = null;
  saveOpenTabsToSession();

  if (tab.detail && !isDemoCharacter(tab.detail)) {
    _inspectSeq++;
    ui.inspectLoading = false;
    ui.swrRefreshing = false;
    ui.deepHydrating = false;
    ui.inspectedChar = tab.detail;
    ui.inspectedSource = 'plaync';
    ui.compareDetails[tab.detail.id || tab.id] = tab.detail;
    draw(container, ctx);
    // Silently hydrate if deep equipment details are missing
    const eq = Array.isArray(tab.detail.equipment) ? tab.detail.equipment : [];
    const needsDeep = eq.length === 0 || !eq.some((e) => Array.isArray(e.mainStats) && e.mainStats.length > 0);
    if (needsDeep && (tab.id || tab.name)) {
      hydrateCharacterDeep(_inspectSeq, tab.id || tab.name, tab.region, tab.serverId ? String(tab.serverId) : '', container, ctx, { fallbackName: tab.name });
    }
  } else {
    inspectCharacter(tab.id || tab.name, tab.region, tab.serverId ? String(tab.serverId) : '', container, ctx, { fallbackName: tab.name });
  }
}

function closeOpenTab(tabKey, container, ctx) {
  const idx = findOpenTabIndex(tabKey);
  if (idx < 0) return;
  const wasActive = ui.openTabs[idx].key === ui.activeTabKey;
  ui.openTabs.splice(idx, 1);
  if (wasActive) {
    const nextTab = ui.openTabs[idx] || ui.openTabs[idx - 1] || null;
    if (nextTab) {
      switchOpenTab(nextTab.key, container, ctx);
      return;
    }
    ui.activeTabKey = '';
    ui.inspectedChar = null;
    ui.profileTab = 'overview';
  }
  saveOpenTabsToSession();
  draw(container, ctx);
}

function renderOpenTabsBar(ctx) {
  if (!Array.isArray(ui.openTabs) || ui.openTabs.length < 1) return '';
  const t = ctx.t || ((de, en) => en);
  const canCompare = ui.openTabs.length >= 2;

  return `
    <div class="a2-armory-tabs-bar" role="tablist" aria-label="${esc(t('Geöffnete Charaktere', 'Open Characters'))}">
      <div class="a2-armory-tabs-scroll">
        ${ui.openTabs.map((tab) => {
          const isActive = tab.key === ui.activeTabKey || (
            !ui.activeTabKey && ui.inspectedChar && String(ui.inspectedChar.id || '').toLowerCase() === String(tab.id || '').toLowerCase()
          );
          const col = getClassColor(ctx, tab.className);
          const cpVal = Number(tab.combatPower || tab.detail?.combatPower || 0);
          return `
            <div class="a2-armory-tab${isActive ? ' is-active' : ''}"
              role="tab"
              aria-selected="${isActive ? 'true' : 'false'}"
              style="--tab-accent:${col};--tab-accent-soft:${col}66;--tab-accent-glow:${col}44;">
              <button type="button" class="a2-armory-tab-btn" data-armory-tab-select="${esc(tab.key)}"
                title="${esc(`${tab.name}${tab.server ? ` · ${tab.server}` : ''}${tab.region ? ` (${tab.region.toUpperCase()})` : ''}${cpVal > 0 ? ` — ${fmtNum(ctx, cpVal)} CP` : ''}`)}">
                ${renderClassIcon(tab.className, 16)}
                ${isAetherLogOwner(tab) ? `<span title="${esc(t('AetherLog Besitzer (Lumiel · EU)', 'AetherLog Owner (Lumiel · EU)'))}" style="color:#fbbf24;filter:drop-shadow(0 0 5px rgba(251,191,36,0.65));font-size:0.82rem;line-height:1;">👑</span>` : ''}
                <span class="a2-armory-tab-name">${esc(tab.name)}</span>
                ${tab.server ? `<span class="a2-armory-tab-srv">· ${esc(tab.server)}</span>` : ''}
                ${cpVal > 0 ? `<span class="a2-armory-tab-cp">${fmtNum(ctx, cpVal)}</span>` : ''}
              </button>
              <button type="button" class="a2-armory-tab-close" data-armory-tab-close="${esc(tab.key)}"
                aria-label="${esc(t(`Tab ${tab.name} schließen`, `Close tab ${tab.name}`))}"
                title="${esc(t('Tab schließen', 'Close tab'))}">×</button>
            </div>`;
        }).join('')}
      </div>
      <div class="a2-armory-tabs-actions">
        <button type="button" class="a2-armory-tab-add" data-armory-tab-add
          title="${esc(t('Weiteren Charakter in neuem Tab suchen (max. 8)', 'Search another character to open in a new tab (max 8)'))}"
          aria-label="${esc(t('Neuer Charakter-Tab', 'New character tab'))}">+</button>
        ${canCompare ? `
          <button type="button" class="a2-armory-tab-compare-btn" data-armory-compare-open-tabs
            title="${esc(t('Geöffnete Charakter-Tabs direkt nebeneinander vergleichen', 'Compare open character tabs side-by-side'))}">
            ⇄ ${t('Vergleichen', 'Compare Open Tabs')}
          </button>` : ''}
      </div>
    </div>
  `;
}

async function ensureCompareCharDetail(idOrKey, container, ctx) {
  if (!idOrKey) return null;
  const existing = ui.compareDetails[idOrKey]
    || (ui.inspectedChar && String(ui.inspectedChar.id || ui.inspectedChar.name) === String(idOrKey) ? ui.inspectedChar : null)
    || ui.openTabs.find((tab) => String(tab.id) === String(idOrKey) || String(tab.key) === String(idOrKey))?.detail
    || null;

  const hasDeepGear = Boolean(
    existing &&
    Array.isArray(existing.equipment) &&
    existing.equipment.length > 0 &&
    existing.equipment.some((e) => Array.isArray(e.mainStats) && e.mainStats.length > 0)
  );
  if (hasDeepGear) {
    ui.compareDetails[idOrKey] = existing;
    return existing;
  }
  if (ui.compareLoadingIds.has(String(idOrKey))) return existing;

  const cand = existing
    || ui.openTabs.find((tab) => String(tab.id) === String(idOrKey) || String(tab.key) === String(idOrKey))
    || ui.roster.find((x) => String(x.id || x.name) === String(idOrKey))
    || ui.pinned.find((x) => String(x.id || x.name) === String(idOrKey))
    || ui.results.find((x) => String(x.id || x.name) === String(idOrKey))
    || (ui.compareSearch?.[0]?.results || []).find((x) => String(x.id || x.name) === String(idOrKey))
    || (ui.compareSearch?.[1]?.results || []).find((x) => String(x.id || x.name) === String(idOrKey));
  if (!cand) return existing;

  ui.compareLoadingIds.add(String(idOrKey));
  if (ui.profileTab === 'compare' && container?.querySelector?.('[data-armory-root]')) {
    drawPreservingArmoryState(container, ctx);
  }
  try {
    const res = await fetchCharacterDetail(
      cand.id || cand.name || idOrKey,
      cand.region || ui.region || 'eu',
      cand.serverId ? String(cand.serverId) : '',
      true,
      ctx,
      { deep: true, fallbackName: cand.name || '' }
    );
    if (res?.character && !isDemoCharacter(res.character)) {
      const merged = existing ? mergeHydratedCharacter(existing, res.character) : res.character;
      ui.compareDetails[idOrKey] = merged;
      if (merged.id) ui.compareDetails[merged.id] = merged;
      putCachedChar(merged, merged.region || cand.region || ui.region, merged.serverId || cand.serverId || '', resolvePlayNcLang(ctx));
      if (findOpenTabIndex(merged) >= 0) {
        upsertOpenTab(merged, { activate: false });
      }
      return merged;
    }
  } catch {}
  finally {
    ui.compareLoadingIds.delete(String(idOrKey));
    if (ui.profileTab === 'compare' && container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
  }
  return existing;
}

function makeFavoriteLegionKey(legionName, region, serverId, serverName) {
  const reg = normalizeRegion(region || ui.region || 'eu');
  const srv = Number(serverId || 0) > 0
    ? String(Number(serverId))
    : String(serverName || '').trim().toLowerCase();
  const nm = String(legionName || '').trim().toLowerCase();
  return `${reg}:${srv}:${nm}`;
}

function normalizeFavoriteLegionEntry(raw) {
  if (!raw || typeof raw !== 'object') return null;
  const legionName = String(raw.legionName ?? raw.LegionName ?? raw.name ?? '').trim();
  if (!legionName) return null;
  const region = normalizeRegion(raw.region ?? raw.Region ?? ui.region ?? 'eu');
  const serverId = Number(raw.serverId ?? raw.ServerId ?? 0) || 0;
  const serverName = String(raw.serverName ?? raw.ServerName ?? raw.server ?? '').trim();
  const faction = String(raw.faction ?? raw.Faction ?? '').trim();
  const memberCount = Number(raw.memberCount ?? raw.MemberCount ?? 0) || 0;
  const avgCombatPower = Number(raw.avgCombatPower ?? raw.AvgCombatPower ?? raw.averageCombatPower ?? 0) || 0;
  const addedUtc = String(raw.addedUtc ?? raw.AddedUtc ?? new Date().toISOString());
  const key = String(raw.key ?? raw.Key ?? '').trim() || makeFavoriteLegionKey(legionName, region, serverId, serverName);
  return { key, legionName, region, serverId, serverName, faction, memberCount, avgCombatPower, addedUtc };
}

function loadFavoriteLegionsLocal() {
  try {
    if (typeof localStorage === 'undefined') return [];
    const raw = localStorage.getItem(FAV_LEGIONS_LS_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    return parsed.map(normalizeFavoriteLegionEntry).filter(Boolean);
  } catch {
    return [];
  }
}

function saveFavoriteLegionsLocal(list) {
  try {
    if (typeof localStorage === 'undefined') return;
    localStorage.setItem(FAV_LEGIONS_LS_KEY, JSON.stringify(Array.isArray(list) ? list : []));
  } catch {}
}

function extractFavLegionsList(payload) {
  if (Array.isArray(payload)) return payload.map(normalizeFavoriteLegionEntry).filter(Boolean);
  const arr = payload?.favorites ?? payload?.Favorites ?? payload?.items ?? null;
  if (Array.isArray(arr)) return arr.map(normalizeFavoriteLegionEntry).filter(Boolean);
  return null;
}

function findFavoriteLegionMatch(legionName, region, serverId, serverName) {
  const cleanName = String(legionName || '').trim().toLowerCase();
  if (!cleanName) return null;
  const reg = normalizeRegion(region || ui.region || 'eu');
  const sid = Number(serverId || 0) || 0;
  const sName = String(serverName || '').trim().toLowerCase();
  const canonical = makeFavoriteLegionKey(legionName, reg, sid, sName);
  return ui.favoriteLegions.find((f) => {
    if (f.key && f.key.toLowerCase() === canonical.toLowerCase()) return true;
    if (f.legionName.toLowerCase() !== cleanName) return false;
    if (normalizeRegion(f.region) !== reg) return false;
    if (sid > 0 && Number(f.serverId || 0) > 0) return Number(f.serverId) === sid;
    if (sName && f.serverName) return f.serverName.toLowerCase() === sName;
    return true;
  }) || null;
}

function isFavoriteLegion(legionName, region, serverId, serverName) {
  return Boolean(findFavoriteLegionMatch(legionName, region, serverId, serverName));
}

async function fetchFavoriteLegions(ctx) {
  if (!ui.favoriteLegionsLoaded) {
    const localList = loadFavoriteLegionsLocal();
    if (localList.length > 0 && ui.favoriteLegions.length === 0) {
      ui.favoriteLegions = localList;
    }
  }
  try {
    const res = ctx?.api?.getFavoriteLegions
      ? await ctx.api.getFavoriteLegions()
      : await fetchJson('/api/legion/favorites');
    const list = extractFavLegionsList(res);
    if (list !== null) {
      ui.favoriteLegions = list;
      saveFavoriteLegionsLocal(list);
    }
    ui.favoriteLegionsLoaded = true;
  } catch {
    if (!ui.favoriteLegionsLoaded) {
      ui.favoriteLegions = loadFavoriteLegionsLocal();
      ui.favoriteLegionsLoaded = true;
    }
  }
}

async function toggleFavoriteLegion(entry, container, ctx) {
  const t = ctx?.t || ((de, en) => en);
  const norm = normalizeFavoriteLegionEntry(entry);
  if (!norm) return;
  const existing = findFavoriteLegionMatch(norm.legionName, norm.region, norm.serverId, norm.serverName);
  const wasFav = Boolean(existing);

  // Optimistic instant local update
  if (wasFav) {
    ui.favoriteLegions = ui.favoriteLegions.filter((f) => f !== existing && f.key !== existing.key);
  } else {
    ui.favoriteLegions = [norm, ...ui.favoriteLegions.filter((f) => f.key !== norm.key)];
  }
  saveFavoriteLegionsLocal(ui.favoriteLegions);
  if (container?.querySelector?.('[data-armory-root]')) {
    drawPreservingArmoryState(container, ctx);
    // If Legion modal is open, also patch the toggle button inside modal header and background fav bar in-place
    const nowFav = !wasFav;
    container.querySelectorAll(`[data-toggle-fav-legion]`).forEach((btn) => {
      if (String(btn.getAttribute('data-toggle-fav-legion') || '').trim().toLowerCase() === norm.legionName.toLowerCase()) {
        btn.classList.toggle('is-fav', nowFav);
        btn.setAttribute('aria-pressed', nowFav ? 'true' : 'false');
        btn.innerHTML = nowFav ? `★ ${t('Favorit', 'Favorited')}` : `☆ ${t('Favorit', 'Favorite')}`;
      }
    });
    const favBar = container.querySelector('[data-fav-legions-bar]');
    if (favBar && ui.legionModal.open) {
      favBar.outerHTML = renderFavoriteLegionsBar(ctx);
    }
  }

  const payload = {
    key: existing?.key || norm.key,
    legionName: norm.legionName,
    region: norm.region,
    serverId: norm.serverId,
    serverName: norm.serverName,
    faction: norm.faction,
    memberCount: norm.memberCount,
    avgCombatPower: norm.avgCombatPower
  };

  try {
    const res = ctx?.api?.toggleFavoriteLegion
      ? await ctx.api.toggleFavoriteLegion(payload)
      : await fetchJson('/api/legion/favorites/toggle', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });
    const serverList = extractFavLegionsList(res);
    if (serverList !== null) {
      ui.favoriteLegions = serverList;
      saveFavoriteLegionsLocal(serverList);
      if (container?.querySelector?.('[data-armory-root]')) {
        drawPreservingArmoryState(container, ctx);
      }
    }
    ctx?.notify?.(
      wasFav
        ? t(`Legion „${norm.legionName}“ aus Favoriten entfernt.`, `Removed Legion "${norm.legionName}" from favorites.`)
        : t(`★ Legion „${norm.legionName}“ als Favorit gespeichert!`, `★ Pinned Legion "${norm.legionName}" to favorites!`),
      wasFav ? 'info' : 'success',
      2200
    );
  } catch {
    // Graceful localStorage fallback already applied!
    ctx?.notify?.(
      wasFav
        ? t(`Legion „${norm.legionName}“ lokal entfernt.`, `Removed Legion "${norm.legionName}" locally.`)
        : t(`★ Legion „${norm.legionName}“ lokal angepinnt!`, `★ Pinned Legion "${norm.legionName}" locally!`),
      wasFav ? 'info' : 'success',
      2200
    );
  }
}

async function removeFavoriteLegion(key, legionName, container, ctx) {
  const t = ctx?.t || ((de, en) => en);
  if (!key) return;
  ui.favoriteLegions = ui.favoriteLegions.filter((f) => f.key !== key);
  saveFavoriteLegionsLocal(ui.favoriteLegions);
  if (container?.querySelector?.('[data-armory-root]')) {
    drawPreservingArmoryState(container, ctx);
  }
  try {
    const res = ctx?.api?.removeFavoriteLegion
      ? await ctx.api.removeFavoriteLegion(key)
      : await fetchJson(`/api/legion/favorites/${encodeURIComponent(key)}`, { method: 'DELETE' });
    const serverList = extractFavLegionsList(res);
    if (serverList !== null) {
      ui.favoriteLegions = serverList;
      saveFavoriteLegionsLocal(serverList);
      if (container?.querySelector?.('[data-armory-root]')) {
        drawPreservingArmoryState(container, ctx);
      }
    }
  } catch {
    // Graceful localStorage fallback already applied
  }
  if (legionName) {
    ctx?.notify?.(t(`Legion „${legionName}“ entpinnt.`, `Unpinned Legion "${legionName}".`), 'info', 1800);
  }
}

function renderFavoriteLegionsBar(ctx) {
  const t = ctx?.t || ((de, en) => en);
  const favs = Array.isArray(ui.favoriteLegions) ? ui.favoriteLegions : [];
  return `
    <div class="a2-fav-legions-bar" data-fav-legions-bar>
      <span class="a2-fav-legions-label">
        <span>★</span>
        <span>${t('Favoriten-Legionen', 'Favorite Legions')}</span>
      </span>
      ${favs.length === 0
        ? `<span style="font-size:0.75rem;color:var(--text-muted);">${t('Klicke ★ bei einer Legion oder im Legions-Fenster für 1-Klick-Zugriff.', 'Click ★ on any Legion chip or in the Legion modal for 1-click access.')}</span>`
        : favs.map((f) => {
            const facLower = String(f.faction || '').toLowerCase();
            const facDot = facLower === 'elyos'
              ? `<span style="width:6px;height:6px;border-radius:50%;background:#60a5fa;display:inline-block;flex-shrink:0;" title="Elyos"></span>`
              : facLower === 'asmodian'
                ? `<span style="width:6px;height:6px;border-radius:50%;background:#f43f5e;display:inline-block;flex-shrink:0;" title="${t('Asmodier', 'Asmodian')}"></span>`
                : '';
            const srvPart = f.serverName ? ` · <span style="color:var(--text-secondary);font-weight:500;">${esc(f.serverName)}</span>` : '';
            const regPart = f.region ? ` <span class="mono" style="font-size:0.68rem;color:#7dd3fc;opacity:0.9;">${esc(String(f.region).toUpperCase())}</span>` : '';
            const cntPart = f.memberCount > 0 ? ` · <span class="mono" style="color:#fde68a;font-size:0.71rem;">${f.memberCount}</span>` : '';
            return `
              <span class="a2-fav-legion-chip">
                <button type="button" class="a2-fav-legion-open-btn"
                  data-open-fav-legion="${esc(f.legionName)}"
                  data-fav-legion-region="${esc(f.region || 'eu')}"
                  data-fav-legion-server-id="${esc(f.serverId || '')}"
                  data-fav-legion-server-name="${esc(f.serverName || '')}"
                  data-fav-legion-faction="${esc(f.faction || '')}"
                  title="${esc(`${f.legionName}${f.serverName ? ` · ${f.serverName}` : ''} (${String(f.region || 'eu').toUpperCase()})`)}">
                  ${facDot}
                  <span>⚔ ${esc(f.legionName)}</span>${srvPart}${cntPart}${regPart}
                </button>
                <button type="button" class="a2-fav-legion-unpin-btn"
                  data-unpin-fav-legion="${esc(f.key)}"
                  data-unpin-fav-name="${esc(f.legionName)}"
                  title="${t('Aus Favoriten entfernen', 'Remove from favorites')}"
                  aria-label="${t('Entfernen', 'Remove')}">×</button>
              </span>`;
          }).join('')
      }
    </div>`;
}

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
    const lang = resolvePlayNcLang(ctx);
    const data = ctx.api?.getServers
      ? await ctx.api.getServers(ui.region, lang)
      : await fetchJson(`/api/armory/servers?region=${encodeURIComponent(ui.region)}&lang=${encodeURIComponent(lang)}`);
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
  const lang = resolvePlayNcLang(ctx);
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
  // Never tear down / flicker an already-open Legion modal from background hydration
  if (ui.legionModal.open && container.querySelector('[data-legion-modal-shell]')) {
    updateLegionModalInPlace(container, ctx);
    return;
  }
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

  const genusKey = makeGenusKey(char);
  if (ui.genusCache[genusKey] === undefined) {
    const pGenus = (ctx.api?.getArmoryGenus
      ? ctx.api.getArmoryGenus({ region: reg, server, name })
      : fetchJson(`/api/armory/genus?${new URLSearchParams({ region: reg, server, name }).toString()}`))
      .then((res) => { ui.genusCache[genusKey] = res || null; })
      .catch(() => { ui.genusCache[genusKey] = null; });
    tasks.push(pGenus);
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

function makeCharCacheKey(idOrName, reg, sid, lang) {
  const cleanLang = String(lang || resolvePlayNcLang() || 'de').toLowerCase();
  const cleanReg = normalizeRegion(reg || ui.region || 'eu');
  const cleanSid = String(sid || '').trim();
  const cleanId = String(idOrName || '').trim().toLowerCase();
  return `${cleanLang}|${cleanReg}|${cleanSid}|${cleanId}`;
}

function putCachedChar(char, reg, sid, lang) {
  if (!char || isDemoCharacter(char)) return;
  const effReg = normalizeRegion(char.region || reg || ui.region || 'eu');
  const effSid = String(char.serverId || sid || '').trim();
  const effLang = String(lang || resolvePlayNcLang() || 'de').toLowerCase();
  if (char.id) {
    ui.charCache[makeCharCacheKey(char.id, effReg, effSid, effLang)] = char;
    ui.charCache[makeCharCacheKey(char.id, effReg, '', effLang)] = char;
  }
  if (char.name) {
    ui.charCache[makeCharCacheKey(char.name, effReg, effSid, effLang)] = char;
    ui.charCache[makeCharCacheKey(char.name, effReg, '', effLang)] = char;
  }
}

function getCachedChar(id, fallbackName, reg, sid, lang, ctx) {
  const effLang = String(lang || resolvePlayNcLang(ctx) || 'de').toLowerCase();
  const effReg = normalizeRegion(reg || ui.region || 'eu');
  const effSid = String(sid || '').trim();
  const keys = [];
  if (id) {
    keys.push(makeCharCacheKey(id, effReg, effSid, effLang));
    keys.push(makeCharCacheKey(id, effReg, '', effLang));
  }
  if (fallbackName) {
    keys.push(makeCharCacheKey(fallbackName, effReg, effSid, effLang));
    keys.push(makeCharCacheKey(fallbackName, effReg, '', effLang));
  }
  for (const k of keys) {
    if (ui.charCache[k]) return ui.charCache[k];
  }
  // Check pre-warmed active character from app.js boot pre-warm (instant <30ms open!)
  const prewarm = ctx?.state?.prewarmedArmory?.character || ctx?.state?.prewarmedArmory;
  const prewarmLang = String(ctx?.state?.prewarmedArmory?.lang || '').toLowerCase();
  if (prewarm && typeof prewarm === 'object' && !isDemoCharacter(prewarm) && (!prewarmLang || prewarmLang.startsWith(effLang.slice(0, 2)))) {
    const idMatch = id && prewarm.id && String(prewarm.id).toLowerCase() === String(id).toLowerCase();
    const nameMatch = (fallbackName || id) && prewarm.name
      && prewarm.name.toLowerCase() === String(fallbackName || id).toLowerCase();
    if (idMatch || nameMatch) return prewarm;
  }
  // Check if active myCharacter profile matches and matches current language
  const myProf = ctx?.state?.myCharacter?.profile;
  if (myProf && !isDemoCharacter(myProf) && (!ui.lastLang || ui.lastLang === effLang)) {
    const idMatch = id && myProf.id && String(myProf.id).toLowerCase() === String(id).toLowerCase();
    const nameMatch = (fallbackName || id) && myProf.name
      && myProf.name.toLowerCase() === String(fallbackName || id).toLowerCase();
    if (idMatch || nameMatch) return myProf;
  }
  return null;
}

async function hydrateCharacterDeep(seq, id, region, serverId, container, ctx, { fallbackName = '' } = {}) {
  ui.deepHydrating = true;
  ui.deepWarning = null;
  const lang = resolvePlayNcLang(ctx);
  if (container?.querySelector?.('[data-armory-root]')) {
    drawPreservingArmoryState(container, ctx);
  }
  try {
    const deepRes = await fetchCharacterDetail(id, region, serverId, ui.live, ctx, { deep: true, fallbackName });
    if (seq !== _inspectSeq) return;
    if (deepRes?.character && !isDemoCharacter(deepRes.character)) {
      const merged = mergeHydratedCharacter(ui.inspectedChar, deepRes.character);
      ui.inspectedChar = merged;
      putCachedChar(merged, region, serverId, lang);
      ui.compareDetails[merged.id] = merged;
      upsertOpenTab(merged, { activate: false });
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

async function inspectCharacter(id, region, serverId, container, ctx, { silentLoading = false, deepOnly = false, fallbackName = '', keepTab = false } = {}) {
  if (!id && !fallbackName) return;
  const seq = ++_inspectSeq;
  const reg = normalizeRegion(region || ui.region || 'eu');
  const sid = serverId ? String(serverId) : '';
  const cleanFallbackName = String(fallbackName || '').trim();
  const effectiveId = String(id || cleanFallbackName);
  const lang = resolvePlayNcLang(ctx);
  ui.lastInspectTarget = { id: effectiveId, region: reg, serverId: sid, name: cleanFallbackName };
  ui.inspectError = null;
  ui.deepWarning = null;
  if (!deepOnly && !silentLoading && !keepTab) {
    ui.profileTab = 'overview';
  }

  if (deepOnly && ui.inspectedChar && String(ui.inspectedChar.id) === effectiveId) {
    await hydrateCharacterDeep(seq, effectiveId, reg, sid, container, ctx, { fallbackName: ui.inspectedChar.name || cleanFallbackName });
    return;
  }

  // Stale-While-Revalidate: render cached character IMMEDIATELY (<30ms, zero blank screen!) with sleek top loading bar
  const cachedChar = getCachedChar(effectiveId, cleanFallbackName, reg, sid, lang, ctx);
  const hadImmediateCache = Boolean(cachedChar);
  if (cachedChar) {
    const switching = !ui.inspectedChar || String(ui.inspectedChar.id || '').toLowerCase() !== String(cachedChar.id || '').toLowerCase();
    ui.inspectedChar = cachedChar;
    ui.inspectedSource = 'plaync';
    ui.swrRefreshing = true;
    ui.inspectLoading = false;
    upsertOpenTab(cachedChar, { activate: true });
    if (switching) {
      if (!keepTab) ui.profileTab = 'overview';
      ui.selectedBoardId = null;
      ui.selectedNodeId = null;
      ui.boardAutoFitKey = '';
      ui.boardUserAdjusted = false;
      ui.expandedSkillKey = null;
      ui.expandedPieces = new Set();
      ui.selectedUpgradeSlotKey = null;
      ui.modalItem = null;
    }
    ui.searchOpen = false;
    draw(container, ctx);
  } else if (!silentLoading) {
    ui.inspectLoading = true;
    ui.swrRefreshing = true;
    ui.deepHydrating = false;
    draw(container, ctx);
  } else {
    ui.swrRefreshing = true;
    if (container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
  }

  let fastLoaded = false;
  try {
    // Phase 1: Fast Load (deep=false) refreshing live in background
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
      putCachedChar(ui.inspectedChar, reg, sid, lang);
      ui.compareDetails[incoming.id] = ui.inspectedChar;
      upsertOpenTab(ui.inspectedChar, { activate: true });
      if (!sameChar && !hadImmediateCache) {
        ui.selectedBoardId = null;
        ui.selectedNodeId = null;
        ui.boardAutoFitKey = '';
        ui.boardUserAdjusted = false;
        ui.expandedSkillKey = null;
        ui.expandedPieces = new Set();
        ui.selectedUpgradeSlotKey = null;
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
    if (!silentLoading && !hadImmediateCache) {
      ctx.notify?.(msg, 'error');
    }
  } finally {
    if (seq === _inspectSeq) {
      ui.inspectLoading = false;
      ui.swrRefreshing = false;
      if (container.querySelector('[data-armory-root]')) {
        if (silentLoading || hadImmediateCache) drawPreservingArmoryState(container, ctx);
        else draw(container, ctx);
      }
    }
  }

  // Phase 2: Asynchronous Background Deep Hydration + External Intel + Zero-PlayNC Legion Cache Check
  if (fastLoaded && seq === _inspectSeq) {
    ui.directLoadingTarget = null;
    const c = ui.inspectedChar;
    const targetId = c?.id || effectiveId;
    const targetReg = normalizeRegion(c?.region || reg);
    const targetSid = c?.serverId ? String(c.serverId) : sid;
    const targetName = c?.name || cleanFallbackName;
    hydrateCharacterDeep(seq, targetId, targetReg, targetSid, container, ctx, { fallbackName: targetName });
    enrichCharacterExternalIntel(seq, c, container, ctx);
    if (c?.legion && isLegionAutoScanEnabled(ctx)) {
      triggerSilentBackgroundLegionScan(c, container, ctx);
    }
  }
}

function matchDirectSearchCandidate(results, target) {
  const list = Array.isArray(results) ? results.filter((ch) => ch && !isDemoCharacter(ch)) : [];
  if (list.length === 0) return null;
  const wantName = String(target?.name || '').trim().toLowerCase();
  const wantSid = String(target?.serverId || '').trim();
  const wantSrvName = String(target?.serverName || target?.serverSlug || '').trim().toLowerCase();

  const exactNameAndServer = list.find((ch) => {
    const nmOk = wantName && String(ch.name || '').trim().toLowerCase() === wantName;
    if (!nmOk) return false;
    if (wantSid && ch.serverId && String(ch.serverId) === wantSid) return true;
    const chSrv = String(ch.server || ch.serverName || '').trim().toLowerCase();
    if (wantSrvName && chSrv && (chSrv === wantSrvName || chSrv.replace(/\s+/g, '-') === wantSrvName)) return true;
    return false;
  });
  if (exactNameAndServer) return exactNameAndServer;

  const exactName = list.find((ch) => wantName && String(ch.name || '').trim().toLowerCase() === wantName);
  return exactName || list[0];
}

async function openDirectCharacterProfile(target, container, ctx, { langRev, currentLang } = {}) {
  const cleanName = String(target?.name || '').trim();
  const charId = String(target?.characterId || '').trim();
  if (!cleanName && !charId) return;

  const reg = normalizeRegion(target?.region || ui.region || 'eu');
  const sid = String(target?.serverId || '').trim();
  const serverHint = sid || String(target?.serverSlug || target?.serverName || '').trim();
  const prevRegion = ui.region;

  ui.region = reg;
  ui.serverId = sid || '';
  ui.keyword = '';
  ui.searchOpen = false;
  ui.searchWarning = null;
  ui.inspectError = null;
  ui.deepWarning = null;
  ui.profileTab = 'overview';
  ui.directLoadingTarget = {
    name: cleanName || charId,
    region: reg,
    serverId: sid,
    serverName: String(target?.serverName || target?.serverSlug || '').trim(),
    className: String(target?.className || target?.classKey || '').trim(),
    faction: String(target?.faction || '').trim(),
    profileImageUrl: String(target?.profileImage || '').trim()
  };

  if (!ui.initialized) {
    ui.initialized = true;
    if (langRev !== undefined) ui.lastLangRev = langRev;
    if (currentLang) ui.lastLang = currentLang;
    // Non-blocking background metadata loads so direct inspect starts immediately
    Promise.allSettled([fetchServers(ctx), fetchRosterAndPinned(ctx), fetchFavoriteLegions(ctx)]).then(() => {
      if (container?.querySelector?.('[data-armory-root]')) {
        drawPreservingArmoryState(container, ctx);
      }
    });
  } else if (prevRegion !== reg) {
    fetchServers(ctx).then(() => {
      if (container?.querySelector?.('[data-armory-root]')) {
        drawPreservingArmoryState(container, ctx);
      }
    }).catch(() => {});
  }

  // Immediately clear stale inspected char if switching to a different player so sleek loading card renders cleanly
  const sameAsCurrent = ui.inspectedChar && (
    (charId && ui.inspectedChar.id && String(ui.inspectedChar.id).toLowerCase() === charId.toLowerCase()) ||
    (cleanName && ui.inspectedChar.name && ui.inspectedChar.name.toLowerCase() === cleanName.toLowerCase() && normalizeRegion(ui.inspectedChar.region || ui.region) === reg)
  );
  if (!sameAsCurrent) {
    ui.inspectedChar = null;
  }

  const seq = ++_inspectSeq;
  const lang = resolvePlayNcLang(ctx);
  ui.lastInspectTarget = { id: charId || cleanName, region: reg, serverId: serverHint, name: cleanName };
  ui.inspectLoading = true;
  ui.swrRefreshing = true;
  draw(container, ctx);

  let resolvedChar = null;
  let resolvedSource = 'plaync';
  let lastWarning = null;

  // Step 1: Try direct character detail endpoint (supports PlayNC direct + aion2index.com fallback in real region!)
  try {
    const fastRes = await fetchCharacterDetail(charId || cleanName, reg, serverHint, true, ctx, {
      deep: false,
      fallbackName: cleanName
    });
    if (seq !== _inspectSeq) return;
    if (fastRes?.character && !isDemoCharacter(fastRes.character)) {
      resolvedChar = fastRes.character;
      resolvedSource = fastRes.source || 'plaync';
      lastWarning = fastRes.warning || null;
    } else if (fastRes?.warning || fastRes?.error) {
      lastWarning = fastRes.warning || fastRes.error;
    }
  } catch (err) {
    if (seq !== _inspectSeq) return;
    lastWarning = err?.message || null;
  }

  // Step 2: If direct detail missed, silently search in target.region -> auto-pick exact name + server match -> open full detail!
  if (!resolvedChar && cleanName) {
    try {
      const searchRes = ctx?.api?.searchArmory
        ? await ctx.api.searchArmory({ keyword: cleanName, region: reg, serverId: sid, live: true, lang })
        : await fetchJson(`/api/armory/search?${new URLSearchParams({
            keyword: cleanName,
            region: reg,
            serverId: sid,
            live: 'true',
            lang
          }).toString()}`);
      if (seq !== _inspectSeq) return;
      const picked = matchDirectSearchCandidate(searchRes?.results, target);
      if (picked && (picked.id || picked.name)) {
        const detailRes = await fetchCharacterDetail(
          picked.id || picked.name,
          normalizeRegion(picked.region || reg),
          picked.serverId ? String(picked.serverId) : serverHint,
          true,
          ctx,
          { deep: false, fallbackName: picked.name || cleanName }
        );
        if (seq !== _inspectSeq) return;
        if (detailRes?.character && !isDemoCharacter(detailRes.character)) {
          resolvedChar = detailRes.character;
          resolvedSource = detailRes.source || searchRes?.source || 'plaync';
          lastWarning = detailRes.warning || null;
        }
      } else if (searchRes?.warning) {
        lastWarning = searchRes.warning;
      }
    } catch (err) {
      if (seq !== _inspectSeq) return;
      if (!lastWarning) lastWarning = err?.message || null;
    }
  }

  if (seq !== _inspectSeq) return;
  ui.inspectLoading = false;
  ui.swrRefreshing = false;
  ui.directLoadingTarget = null;

  if (resolvedChar) {
    ui.inspectedChar = resolvedChar;
    ui.inspectedSource = resolvedSource;
    ui.inspectedWarning = lastWarning;
    ui.inspectError = null;
    ui.selectedBoardId = null;
    ui.selectedNodeId = null;
    ui.boardAutoFitKey = '';
    ui.boardUserAdjusted = false;
    ui.expandedSkillKey = null;
    ui.expandedPieces = new Set();
    ui.selectedUpgradeSlotKey = null;
    ui.modalItem = null;
    putCachedChar(resolvedChar, reg, resolvedChar.serverId || sid, lang);
    ui.compareDetails[resolvedChar.id] = resolvedChar;
    upsertOpenTab(resolvedChar, { activate: true });
    if (container.querySelector('[data-armory-root]')) draw(container, ctx);

    const targetId = resolvedChar.id || charId || cleanName;
    const targetReg = normalizeRegion(resolvedChar.region || reg);
    const targetSid = resolvedChar.serverId ? String(resolvedChar.serverId) : serverHint;
    const targetName = resolvedChar.name || cleanName;
    hydrateCharacterDeep(seq, targetId, targetReg, targetSid, container, ctx, { fallbackName: targetName });
    enrichCharacterExternalIntel(seq, resolvedChar, container, ctx);
    if (resolvedChar.legion && isLegionAutoScanEnabled(ctx)) {
      triggerSilentBackgroundLegionScan(resolvedChar, container, ctx);
    }
  } else {
    const t = ctx?.t || ((de, en) => en);
    const regName = getRegionDisplayLabel(reg, ctx);
    const srvLabel = target?.serverName ? ` (${target.serverName})` : '';
    ui.inspectError = {
      message: lastWarning || t(
        `Charakter „${cleanName || charId}“${srvLabel} konnte in Region ${regName} nicht direkt geladen werden.`,
        `Could not load character "${cleanName || charId}"${srvLabel} in region ${regName}.`
      ),
      isRateLimit: isRateLimitMessage(lastWarning, 0),
      target: ui.lastInspectTarget
    };
    if (container.querySelector('[data-armory-root]')) draw(container, ctx);
  }
}

async function runSearch(container, ctx) {
  ui.searchLoading = true;
  ui.searchOpen = true;
  draw(container, ctx);
  try {
    const lang = resolvePlayNcLang(ctx);
    const res = ctx.api?.searchArmory
      ? await ctx.api.searchArmory(ui.keyword || '', ui.region || 'eu', ui.serverId || '', Boolean(ui.live), lang)
      : await fetchJson(`/api/armory/search?${new URLSearchParams({
          keyword: ui.keyword || '',
          region: ui.region || 'eu',
          serverId: ui.serverId || '',
          live: String(Boolean(ui.live)),
          lang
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

async function loadDaevanionBoard(boardId, container, ctx, { silent = false } = {}) {
  const c = ui.inspectedChar;
  if (!c || !boardId) return null;
  const lang = resolvePlayNcLang(ctx);
  if (!silent) {
    ui.selectedBoardId = Number(boardId);
    ui.selectedNodeId = null;
    ui.boardAutoFitKey = '';
    ui.boardUserAdjusted = false;
  }
  const cacheKey = `${c.id}:${boardId}:${lang}`;
  if (ui.boardCache[cacheKey]) {
    if (!silent) draw(container, ctx);
    return ui.boardCache[cacheKey];
  }
  if (!silent) {
    ui.boardLoading = true;
    draw(container, ctx);
  }
  try {
    const reg = normalizeRegion(c.region || ui.region || 'eu');
    const data = ctx.api?.getDaevanionBoard
      ? await ctx.api.getDaevanionBoard({ id: c.id, region: reg, serverId: c.serverId || '', boardId, lang })
      : await fetchJson(`/api/armory/daevanion?${new URLSearchParams({
          id: String(c.id),
          region: reg,
          serverId: String(c.serverId || ''),
          boardId: String(boardId),
          lang
        }).toString()}`);
    if (data) {
      ui.boardCache[cacheKey] = data;
    }
    return data || null;
  } catch (err) {
    if (!silent) {
      ctx.notify?.(err?.message || ctx.t('Daevanion-Board konnte nicht geladen werden', 'Daevanion board load failed'), 'warn');
    }
    return null;
  } finally {
    if (!silent) {
      ui.boardLoading = false;
      if (container.querySelector('[data-armory-root]')) draw(container, ctx);
    }
  }
}

async function loadAllDaevanionBoardsSilent(c, container, ctx) {
  if (!c || !Array.isArray(c.daevanionBoards) || c.daevanionBoards.length === 0 || ui.daevAllLoading) return;
  const lang = resolvePlayNcLang(ctx);
  const missing = c.daevanionBoards.filter((bd) => bd?.id && !ui.boardCache[`${c.id}:${bd.id}:${lang}`]);
  if (missing.length === 0) return;
  ui.daevAllLoading = true;
  const charId = c.id;
  try {
    await Promise.allSettled(missing.map((bd) => loadDaevanionBoard(bd.id, container, ctx, { silent: true })));
  } finally {
    ui.daevAllLoading = false;
    if (ui.inspectedChar?.id === charId && ui.profileTab === 'daevanion' && container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
  }
}

function makeGenusKey(char) {
  const reg = normalizeRegion(char?.region || ui.region || 'eu');
  const srv = String(char?.server || char?.serverName || '').trim().toLowerCase();
  const nm = String(char?.name || '').trim().toLowerCase();
  return `${reg}:${srv}:${nm}`;
}

async function loadGenusInsight(c, container, ctx, { force = false } = {}) {
  if (!c || !c.name) return;
  const key = makeGenusKey(c);
  if (!force && ui.genusCache[key] !== undefined) return;
  ui.genusLoading = true;
  if (ui.profileTab === 'genus' && container?.querySelector?.('[data-armory-root]')) {
    drawPreservingArmoryState(container, ctx);
  }
  try {
    const reg = normalizeRegion(c.region || ui.region || 'eu');
    const server = String(c.server || c.serverName || '').trim();
    const name = String(c.name || '').trim();
    const res = ctx.api?.getArmoryGenus
      ? await ctx.api.getArmoryGenus({ region: reg, server, name })
      : await fetchJson(`/api/armory/genus?${new URLSearchParams({ region: reg, server, name }).toString()}`);
    ui.genusCache[key] = res || null;
  } catch {
    ui.genusCache[key] = null;
  } finally {
    ui.genusLoading = false;
    if (ui.profileTab === 'genus' && container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
  }
}

function makeHistoryKey(char, days) {
  const reg = normalizeRegion(char?.region || ui.region || 'eu');
  const srv = String(char?.server || char?.serverName || '').trim().toLowerCase();
  const nm = String(char?.name || '').trim().toLowerCase();
  return `${reg}:${srv}:${nm}:${Number(days || 0)}`;
}

async function loadCharacterHistory(c, days, container, ctx, { force = false } = {}) {
  if (!c || !c.name) return;
  const effDays = Number(days ?? ui.historyDays ?? 30);
  ui.historyDays = effDays;
  const key = makeHistoryKey(c, effDays);
  if (!force && ui.historyCache[key]) {
    ui.historyError = null;
    if (ui.profileTab === 'history' && container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
    return;
  }
  ui.historyLoading = true;
  ui.historyError = null;
  if (ui.profileTab === 'history' && container?.querySelector?.('[data-armory-root]')) {
    drawPreservingArmoryState(container, ctx);
  }
  try {
    const reg = normalizeRegion(c.region || ui.region || 'eu');
    const server = String(c.server || c.serverName || '').trim();
    const name = String(c.name || '').trim();
    const daysParam = effDays > 0 ? effDays : 3650;
    const data = ctx.api?.getArmoryHistory
      ? await ctx.api.getArmoryHistory({ region: reg, server, name, days: daysParam })
      : await fetchJson(`/api/armory/history?${new URLSearchParams({
          region: reg,
          server,
          name,
          days: String(daysParam)
        }).toString()}`);
    ui.historyCache[key] = data || { series: [], whatChanged: [] };
  } catch (err) {
    ui.historyError = err?.message || ctx.t('Verlauf konnte nicht geladen werden.', 'Failed to load character history.');
  } finally {
    ui.historyLoading = false;
    if (ui.profileTab === 'history' && container?.querySelector?.('[data-armory-root]')) {
      drawPreservingArmoryState(container, ctx);
    }
  }
}

async function loadHistoryRival(rivalName, rivalServer, rivalRegion, c, container, ctx) {
  const cleanName = String(rivalName || '').trim();
  if (!cleanName) return;
  ui.historyRivalLoading = true;
  if (container?.querySelector?.('[data-armory-root]')) drawPreservingArmoryState(container, ctx);
  try {
    const reg = normalizeRegion(rivalRegion || c?.region || ui.region || 'eu');
    const server = String(rivalServer || c?.server || c?.serverName || '').trim();
    const daysParam = Number(ui.historyDays || 30) > 0 ? Number(ui.historyDays || 30) : 3650;
    const data = ctx.api?.getArmoryHistory
      ? await ctx.api.getArmoryHistory({ region: reg, server, name: cleanName, days: daysParam })
      : await fetchJson(`/api/armory/history?${new URLSearchParams({
          region: reg,
          server,
          name: cleanName,
          days: String(daysParam)
        }).toString()}`);
    ui.historyRivalData = {
      name: cleanName,
      server,
      region: reg,
      raw: data || null
    };
    ui.historyRivalOpen = false;
    ui.historyRivalQuery = '';
  } catch (err) {
    ctx.notify?.(err?.message || ctx.t('Rivale konnte nicht geladen werden.', 'Failed to load rival history.'), 'warn');
  } finally {
    ui.historyRivalLoading = false;
    if (container?.querySelector?.('[data-armory-root]')) drawPreservingArmoryState(container, ctx);
  }
}

async function loadSoulBindingMode(mode, container, ctx) {
  ui.resonanceMode = mode;
  const c = ui.inspectedChar;
  if (!c) {
    draw(container, ctx);
    return;
  }
  const lang = resolvePlayNcLang(ctx);
  const existing = mode === 'pvp' ? c.resonancePvp : c.resonancePve;
  const cacheKey = `${c.id}:${mode}:${lang}`;
  if (existing || ui.resonanceCache[cacheKey]) {
    draw(container, ctx);
    return;
  }
  draw(container, ctx);
  try {
    const reg = normalizeRegion(c.region || ui.region || 'eu');
    const report = ctx.api?.getResonance
      ? await ctx.api.getResonance({ id: c.id, region: reg, serverId: c.serverId || '', mode, lang })
      : await fetchJson(`/api/armory/resonance?${new URLSearchParams({
          id: String(c.id),
          region: reg,
          serverId: String(c.serverId || ''),
          mode,
          lang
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

// STRICT Soul Binding Rate Exclusions:
// Exclude Amulet / Offenbarungsamulett (pos 22), Belt / Gürtel (pos 17), Rune 1 (pos 23), and Rune 2 (pos 24) completely!
function isExcludedFromSoulBinding(piece) {
  if (!piece) return true;
  if (isClashRunePiece(piece)) return true;
  const pos = Number(piece.slotPos || 0);
  if (pos === 17 || pos === 22 || pos === 23 || pos === 24) return true;
  const slot = String(piece.slot || '').toLowerCase();
  const name = String(piece.itemName || '').toLowerCase();
  const combined = `${slot} ${name}`;
  if (/(amulet|amulett|offenbarungsamulett|revelation\s*amulet|talisman|charm)/i.test(combined)) return true;
  if (/(^|\b)(belt|gürtel|guertel|waist)(\b|$)/i.test(combined)) return true;
  if (/(rune\s*1|rune\s*2|clash\s*rune|kampfrune|\brune\b)/i.test(combined)) return true;
  return false;
}

function sanitizeSoulBindingReport(report) {
  if (!report || typeof report !== 'object') return report;
  const rawPieces = Array.isArray(report.pieces) ? report.pieces : [];
  const filteredPieces = rawPieces.filter((p) => !isExcludedFromSoulBinding(p));
  if (filteredPieces.length === 0) {
    return {
      ...report,
      pieces: [],
      upgradePriority: []
    };
  }
  const recomputedOverall = Math.round(
    filteredPieces.reduce((s, p) => s + Number(p.score || 0), 0) / filteredPieces.length
  );
  const recomputedPotential = Math.max(
    recomputedOverall,
    Math.min(99, Number(report.potentialScore || recomputedOverall + 10))
  );
  const rawPriority = Array.isArray(report.upgradePriority) ? report.upgradePriority : [];
  const filteredPriority = rawPriority.filter((p) => !isExcludedFromSoulBinding(p));
  const upgradePriority = filteredPriority.length > 0
    ? filteredPriority.slice(0, 3)
    : [...filteredPieces].sort((a, b) => Number(a.score || 0) - Number(b.score || 0)).slice(0, 3);
  return {
    ...report,
    overallScore: recomputedOverall,
    potentialScore: recomputedPotential,
    tier: tierStyle(recomputedOverall).label,
    pieces: filteredPieces,
    upgradePriority
  };
}

function getSoulBindingReport(c, mode, ctx) {
  if (!c) return null;
  const t = ctx.t || ((de, en) => en);
  const cacheKey = `${c.id}:${mode}:${resolvePlayNcLang(ctx)}`;
  if (ui.resonanceCache[cacheKey]) return sanitizeSoulBindingReport(ui.resonanceCache[cacheKey]);
  const direct = mode === 'pvp' ? c.resonancePvp : c.resonancePve;
  if (direct && Array.isArray(direct.pieces) && direct.pieces.length > 0) {
    return sanitizeSoulBindingReport(direct);
  }

  const eq = (Array.isArray(c.equipment) ? c.equipment : []).filter((e) => !isExcludedFromSoulBinding(e));
  if (!eq.length) return direct ? sanitizeSoulBindingReport(direct) : null;
  const pieces = eq.map((e) => {
    const r = strictRarity(e.rarity);
    const base = r.label === 'Heroic' ? 58 : r.label === 'Unique' ? 48 : 34;
    const bonus = Math.min(22, (Number(e.enchantLevel || 0) * 1.1) + (Number(e.exceedLevel || 0) * 3.5));
    const subCount = Array.isArray(e.subStats) && e.subStats.length > 0
      ? e.subStats.length
      : (Array.isArray(e.bonusStats) ? e.bonusStats.length : 0);
    const subBonus = Math.min(20, subCount * 5);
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
  // Zero-PlayNC background lookup: calls instant local + kisk.app cached roster endpoint
  // (NEVER fires PlayNC discovery loops in background, eliminating HTTP 429 storms!)
  const legionName = String(c?.legion || '').trim();
  if (!legionName || !isLegionAutoScanEnabled(ctx)) return;
  const reg = normalizeRegion(c?.region || ui.region || 'eu');
  const srvId = Number(c?.serverId || 0);
  const key = makeLegionKey(legionName, srvId, reg);
  const now = Date.now();
  const prev = _bgLegionScanState.get(key);

  if (!force && prev?.updatedAt && (now - prev.updatedAt) < LEGION_DISCOVERY_COOLDOWN_MS) {
    return;
  }

  _bgLegionScanState.set(key, { running: true, startedAt: now, memberCount: prev?.memberCount || 0, updatedAt: prev?.updatedAt || 0 });
  try {
    const roster = await fetchLegionRosterRaw(legionName, srvId || '', reg, ctx);
    const cnt = Number(roster?.memberCount || roster?.members?.length || prev?.memberCount || 0);
    _bgLegionScanState.set(key, { running: false, startedAt: now, memberCount: cnt, updatedAt: Date.now() });
    if (cnt > 0 && container?.isConnected && container.querySelector('[data-armory-root]') && !ui.legionModal.open) {
      drawPreservingArmoryState(container, ctx);
    }
  } catch {
    _bgLegionScanState.set(key, { running: false, startedAt: now, memberCount: prev?.memberCount || 0, updatedAt: Date.now() });
  }
}

export function cleanupArmory() {
  _legionSessionId += 1;
  stopLegionDiscoveryPolling();
  stopBackgroundLegionPoll();
}

function computeFilteredLegionMembers(lm) {
  const roster = lm?.data || {};
  const members = Array.isArray(roster.members) ? roster.members : [];
  const q = String(lm?.search || '').trim().toLowerCase();
  const filtered = members.filter((m) => {
    if (!q) return true;
    return `${m.name || ''} ${m.className || ''} ${m.source || ''}`.toLowerCase().includes(q);
  });
  const dirMul = lm?.sortDir === 'asc' ? 1 : -1;
  filtered.sort((a, b) => {
    if (lm?.sortBy === 'name') return dirMul * String(a.name || '').localeCompare(String(b.name || ''));
    if (lm?.sortBy === 'class') return dirMul * String(a.className || '').localeCompare(String(b.className || ''));
    if (lm?.sortBy === 'level') return dirMul * (Number(a.level || 0) - Number(b.level || 0));
    if (lm?.sortBy === 'ilvl') return dirMul * (Number(a.itemLevel || 0) - Number(b.itemLevel || 0));
    return dirMul * (Number(a.combatPower || 0) - Number(b.combatPower || 0));
  });
  return { members, filtered };
}

function renderLegionMemberRowsHtml(filteredMembers, lm, ctx, t) {
  return filteredMembers.map((m) => {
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
            ${renderOwnerBadge(m, ctx, { compact: true, fallbackServer: lm.serverName || m.server || '', fallbackRegion: lm.region || m.region || 'eu' })}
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
  }).join('');
}

function renderLegionScanActionBtn(lm, isScanning, t) {
  return isScanning
    ? `<button type="button" class="btn btn-sm btn-danger" data-legion-stop-scan ${lm.stopping ? 'disabled' : ''}
        title="${t('Laufenden PlayNC Armory-Scan stoppen — alle bisher gefundenen Mitglieder bleiben sichtbar', 'Stop the running PlayNC Armory scan — all discovered members remain visible')}">
        ⏹ ${lm.stopping ? t('Stoppe…', 'Stopping…') : t('Scan stoppen', 'Stop Scan')}
      </button>`
    : `<button type="button" class="btn btn-sm btn-primary" data-legion-start-scan ${lm.loading ? 'disabled' : ''}
        title="${t('Manuellen PlayNC Armory-Scan starten, um Mitglieder dieser Legion auf diesem Server zu finden & aktualisieren', 'Start a manual PlayNC Armory scan to discover & refresh members of this Legion on this server')}">
        ▶ ${t('Scan starten', 'Start Scan')}
      </button>`;
}

function updateLegionModalInPlace(container, ctx) {
  if (!container || !container.isConnected || !container.querySelector('[data-armory-root]')) return;
  const shell = container.querySelector('[data-legion-modal-shell]');
  const lm = ui.legionModal;
  if (!lm.open) {
    if (shell) shell.remove();
    return;
  }
  if (!shell) {
    draw(container, ctx);
    return;
  }

  const t = ctx.t || ((de, en) => en);
  const roster = lm.data || {};
  const { members, filtered: filteredMembers } = computeFilteredLegionMembers(lm);
  const memberCount = Number(roster.memberCount || members.length || 0);
  const avgCp = Number(roster.averageCombatPower || (members.length > 0 ? Math.round(members.reduce((s, m) => s + Number(m.combatPower || 0), 0) / members.length) : 0));
  const avgIlvl = Number(roster.averageItemLevel || (members.length > 0 ? Math.round(members.reduce((s, m) => s + Number(m.itemLevel || 0), 0) / members.length) : 0));
  const faction = roster.faction || lm.faction || '';
  const serverName = roster.serverName || lm.serverName || (lm.serverId ? `Server #${lm.serverId}` : 'Lumiel');
  const regUpper = String(roster.region || lm.region || 'eu').toUpperCase();
  const classDist = normalizeClassBreakdown(roster);
  const isScanning = Boolean(lm.discovering || lm.refreshing || lm.discovery?.running);

  // 1) Update ONLY progress banner in place
  const progressHost = shell.querySelector('[data-legion-progress-bar]');
  if (progressHost) {
    progressHost.innerHTML = renderLegionDiscoveryBanner(lm, members, serverName, regUpper, faction, t);
  }

  // 2) Update scan Start/Stop action button ONLY if state changed
  const scanSlot = shell.querySelector('[data-legion-scan-btn-slot]');
  if (scanSlot) {
    const nextKey = `${isScanning ? '1' : '0'}:${lm.stopping ? '1' : '0'}:${lm.loading ? '1' : '0'}`;
    if (scanSlot.getAttribute('data-scan-state') !== nextKey) {
      scanSlot.setAttribute('data-scan-state', nextKey);
      scanSlot.innerHTML = renderLegionScanActionBtn(lm, isScanning, t);
      scanSlot.querySelector('[data-legion-start-scan]')?.addEventListener('click', () => startManualLegionScan(container, ctx));
      scanSlot.querySelector('[data-legion-stop-scan]')?.addEventListener('click', () => stopManualLegionScan(container, ctx));
    }
  }

  // 3) Update KPI values in place
  const kpiHost = shell.querySelector('[data-legion-kpi-row]');
  if (kpiHost) {
    kpiHost.innerHTML = `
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
      </div>`;
  }

  // 4) Update Class Distribution in place
  const classHost = shell.querySelector('[data-legion-class-dist]');
  if (classHost) {
    if (classDist.length > 0) {
      classHost.style.display = '';
      classHost.innerHTML = `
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
        </div>`;
    } else {
      classHost.style.display = 'none';
    }
  }

  // 5) Update count label in place
  const countEl = shell.querySelector('[data-legion-count]');
  if (countEl) {
    countEl.textContent = t(
      `${filteredMembers.length} von ${members.length} Mitgliedern · Klicke einen Namen für Armory`,
      `${filteredMembers.length} of ${members.length} members · Click any name to inspect in Armory`
    );
  }

  // 6) Update sort arrows in table headers without recreating table
  const sortArrow = (col) => (lm.sortBy === col ? (lm.sortDir === 'asc' ? ' ▲' : ' ▼') : '');
  const headerLabels = {
    name: t('Mitglied', 'Member'),
    class: t('Klasse', 'Class'),
    level: 'Level',
    cp: 'CP',
    ilvl: 'Item Level'
  };
  shell.querySelectorAll('[data-legion-sort]').forEach((th) => {
    const col = th.getAttribute('data-legion-sort');
    if (col && headerLabels[col]) th.textContent = `${headerLabels[col]}${sortArrow(col)}`;
  });

  // 7) Update ONLY tbody + empty state visibility (NEVER touches modal shell, scrollTop, or search input!)
  const tableWrap = shell.querySelector('[data-legion-table-wrap]');
  const tbody = shell.querySelector('[data-legion-tbody]');
  const emptyHost = shell.querySelector('[data-legion-empty-state]');

  if (filteredMembers.length > 0 && tbody) {
    if (emptyHost) emptyHost.style.display = 'none';
    if (tableWrap) tableWrap.style.display = '';
    tbody.innerHTML = renderLegionMemberRowsHtml(filteredMembers, lm, ctx, t);
    tbody.querySelectorAll('[data-legion-inspect-member]').forEach((btn) => {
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
  } else {
    if (tableWrap) tableWrap.style.display = 'none';
    if (tbody) tbody.innerHTML = '';
    if (emptyHost) {
      emptyHost.style.display = '';
      emptyHost.innerHTML = (lm.loading || isScanning) && members.length === 0
        ? `<div class="empty-state" style="padding:2rem;display:flex;flex-direction:column;align-items:center;gap:10px;">
            <span class="legion-spinner" style="width:26px;height:26px;border-width:3px;"></span>
            <div>${lm.loading
              ? t(`Lade Legions-Roster für ${lm.legionName} (${regUpper} · ${serverName})…`, `Loading Legion roster for ${lm.legionName} (${regUpper} · ${serverName})…`)
              : t(`Suche Mitglieder von ${lm.legionName} (${regUpper} · ${serverName}) über die PlayNC Armory…`, `Searching PlayNC Armory for ${lm.legionName} (${regUpper} · ${serverName}) members…`)}</div>
          </div>`
        : `<div class="empty-state" style="padding:1.6rem;">
            ${members.length === 0
              ? t('Noch keine Mitglieder im Cache. Klicke oben auf „▶ Scan starten“, öffne im Spiel das Legionsfenster (Taste G), nutze „+ Mitglied hinzufügen“ oder „📋 Batch-Import“.', 'No cached members yet. Click "▶ Start Scan" above, open your Legion window (G) in-game, use "+ Add Member", or "📋 Batch Import".')
              : t('Keine Mitglieder entsprechen deinem Filter.', 'No members match your filter.')}
          </div>`;
    }
  }
}

function drawPreservingLegionFocus(container, ctx, { forceFullModal = false } = {}) {
  if (!container || !container.isConnected || !container.querySelector('[data-armory-root]')) return;
  if (!forceFullModal && ui.legionModal.open && container.querySelector('[data-legion-modal-shell]')) {
    updateLegionModalInPlace(container, ctx);
    return;
  }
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

function canonicalizeLegionClassName(raw) {
  const s = String(raw || '').trim();
  if (!s) return 'Unknown';
  const low = s.toLowerCase();
  if (low.includes('gladiator') || low === '검성') return 'Gladiator';
  if (low.includes('templar') || low.includes('templer') || low === '수호성') return 'Templar';
  if (low.includes('assassin') || low === '살성') return 'Assassin';
  if (low.includes('ranger') || low.includes('waldl') || low.includes('jäger') || low === '궁성') return 'Ranger';
  if (low.includes('sorcerer') || low.includes('zauberer') || low.includes('magier') || low === '마도성') return 'Sorcerer';
  if (low.includes('spiritmaster') || low.includes('elementalist') || low.includes('beschw') || low === '정령성') return 'Spiritmaster';
  if (low.includes('cleric') || low.includes('kleriker') || low === '치유성') return 'Cleric';
  if (low.includes('chanter') || low.includes('kantor') || low === '호법성') return 'Chanter';
  return s;
}

function normalizeClassBreakdown(roster) {
  const members = Array.isArray(roster?.members) ? roster.members : [];
  const rawMap = roster?.classBreakdown && typeof roster.classBreakdown === 'object' ? roster.classBreakdown : null;
  const counts = new Map();
  if (rawMap && Object.keys(rawMap).length > 0) {
    for (const [k, v] of Object.entries(rawMap)) {
      const n = Number(v || 0);
      const cls = canonicalizeLegionClassName(k);
      if (cls && n > 0) counts.set(cls, (counts.get(cls) || 0) + n);
    }
  } else {
    for (const m of members) {
      const cls = canonicalizeLegionClassName(m.className || 'Unknown');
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
  const isEn = resolveEffectiveLang(ctx) === 'en';
  const roster = lm.data || {};
  const { members, filtered: filteredMembers } = computeFilteredLegionMembers(lm);
  const memberCount = Number(roster.memberCount || members.length || 0);
  const avgCp = Number(roster.averageCombatPower || (members.length > 0 ? Math.round(members.reduce((s, m) => s + Number(m.combatPower || 0), 0) / members.length) : 0));
  const avgIlvl = Number(roster.averageItemLevel || (members.length > 0 ? Math.round(members.reduce((s, m) => s + Number(m.itemLevel || 0), 0) / members.length) : 0));
  const faction = roster.faction || lm.faction || '';
  const serverName = roster.serverName || lm.serverName || (lm.serverId ? `Server #${lm.serverId}` : 'Lumiel');
  const regUpper = String(roster.region || lm.region || 'eu').toUpperCase();
  const autoHarvest = Boolean(roster.autoHarvestActive || (ctx.state?.combat?.mode === 'npcap' && ctx.state?.combat?.active));
  const classDist = normalizeClassBreakdown(roster);
  const parsedBatchCount = parseBatchMemberNames(lm.batchText).length;

  const sortArrow = (col) => (lm.sortBy === col ? (lm.sortDir === 'asc' ? ' ▲' : ' ▼') : '');
  const autoScanOn = isLegionAutoScanEnabled(ctx);
  const isScanning = Boolean(lm.discovering || lm.refreshing || lm.discovery?.running);
  const updatedStr = roster.lastUpdatedUtc
    ? new Date(roster.lastUpdatedUtc).toLocaleTimeString(isEn ? 'en-US' : 'de-DE', { hour: '2-digit', minute: '2-digit' })
    : '';
  const scanStateKey = `${isScanning ? '1' : '0'}:${lm.stopping ? '1' : '0'}:${lm.loading ? '1' : '0'}`;

  return `
    <div class="legion-modal-backdrop" data-close-legion-modal data-legion-modal-shell>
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
            ${(() => {
              const lName = roster.legionName || lm.legionName;
              const lReg = normalizeRegion(roster.region || lm.region || ui.region || 'eu');
              const lSid = Number(roster.serverId || lm.serverId || 0) || 0;
              const isFav = isFavoriteLegion(lName, lReg, lSid, serverName);
              return `
                <button type="button"
                  class="a2-fav-legion-toggle${isFav ? ' is-fav' : ''}"
                  data-toggle-fav-legion="${esc(lName)}"
                  data-fav-region="${esc(lReg)}"
                  data-fav-server-id="${esc(lSid)}"
                  data-fav-server-name="${esc(serverName)}"
                  data-fav-faction="${esc(faction)}"
                  data-fav-member-count="${esc(memberCount)}"
                  data-fav-avg-cp="${esc(avgCp)}"
                  aria-pressed="${isFav ? 'true' : 'false'}"
                  style="padding:5px 10px;border-radius:8px;"
                  title="${isFav ? t('Legion aus Favoriten entfernen', 'Remove Legion from Favorites') : t('Legion als Favorit speichern', 'Pin Legion to Favorites')}">
                  ${isFav ? `★ ${t('Favorit', 'Favorited')}` : `☆ ${t('Favorit', 'Favorite')}`}
                </button>`;
            })()}
            <button type="button"
              class="btn btn-sm ${autoScanOn ? 'btn-success' : 'btn-ghost'}"
              data-legion-toggle-autoscan
              aria-pressed="${autoScanOn ? 'true' : 'false'}"
              style="border:1px solid ${autoScanOn ? 'rgba(34,197,94,0.55)' : 'var(--border-subtle)'};"
              title="${t('Wenn aktiviert, wird die Legion eines Spielers automatisch im Hintergrund beim Armory-Aufruf & Öffnen gescannt. Jederzeit manuell umschaltbar.', 'When enabled, a player\'s Legion is scanned automatically in the background on Armory inspect & modal open. Toggle off anytime for manual-only scans.')}">
              ${autoScanOn ? `⚡ ${t('Auto-Scan: AN', 'Auto-Scan: ON')}` : `⏸ ${t('Auto-Scan: AUS', 'Auto-Scan: OFF')}`}
            </button>
            <span data-legion-scan-btn-slot data-scan-state="${scanStateKey}">${renderLegionScanActionBtn(lm, isScanning, t)}</span>
            <button type="button" class="btn btn-ghost btn-sm" data-close-legion-modal-btn aria-label="${t('Schließen', 'Close')}">✕</button>
          </div>
        </div>

        <div class="legion-modal-body">
          <!-- Live Armory Discovery Loading / Progress Banner (Updated in-place without modal flicker) -->
          <div data-legion-progress-bar>${renderLegionDiscoveryBanner(lm, members, serverName, regUpper, faction, t)}</div>

          <!-- KPI Row -->
          <div class="legion-kpi-row" data-legion-kpi-row>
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
          <div class="panel" data-legion-class-dist style="padding:10px 12px;${classDist.length === 0 ? 'display:none;' : ''}">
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
          </div>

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
            <span class="muted" data-legion-count style="font-size:0.75em;">
              ${t(`${filteredMembers.length} von ${members.length} Mitgliedern · Klicke einen Namen für Armory`, `${filteredMembers.length} of ${members.length} members · Click any name to inspect in Armory`)}
            </span>
          </div>

          <div data-legion-empty-state style="${filteredMembers.length > 0 ? 'display:none;' : ''}">
            ${(lm.loading || isScanning) && members.length === 0
              ? `<div class="empty-state" style="padding:2rem;display:flex;flex-direction:column;align-items:center;gap:10px;">
                  <span class="legion-spinner" style="width:26px;height:26px;border-width:3px;"></span>
                  <div>${lm.loading
                    ? t(`Lade Legions-Roster für ${lm.legionName} (${regUpper} · ${serverName})…`, `Loading Legion roster for ${lm.legionName} (${regUpper} · ${serverName})…`)
                    : t(`Suche Mitglieder von ${lm.legionName} (${regUpper} · ${serverName}) über die PlayNC Armory…`, `Searching PlayNC Armory for ${lm.legionName} (${regUpper} · ${serverName}) members…`)}</div>
                </div>`
              : `<div class="empty-state" style="padding:1.6rem;">
                  ${members.length === 0
                    ? t('Noch keine Mitglieder im Cache. Klicke oben auf „▶ Scan starten“, öffne im Spiel das Legionsfenster (Taste G), nutze „+ Mitglied hinzufügen“ oder „📋 Batch-Import“.', 'No cached members yet. Click "▶ Start Scan" above, open your Legion window (G) in-game, use "+ Add Member", or "📋 Batch Import".')
                    : t('Keine Mitglieder entsprechen deinem Filter.', 'No members match your filter.')}
                </div>`}
          </div>

          <div class="table-wrap legion-roster-table-wrap" data-legion-table-wrap style="${filteredMembers.length === 0 ? 'display:none;' : ''}">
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
              <tbody data-legion-tbody>
                ${filteredMembers.length > 0 ? renderLegionMemberRowsHtml(filteredMembers, lm, ctx, t) : ''}
              </tbody>
            </table>
          </div>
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

// ==================== AUTHENTIC 1:1 IN-GAME TITLE STYLES (6 VARIANTS — ZERO EMOJIS) ====================

const PLAYNC_TITLE_CDN = {
  Attack: 'https://assets.playnccdn.com/static-aion2/characters/img/info/title_icon_attack.png',
  Defense: 'https://assets.playnccdn.com/static-aion2/characters/img/info/title_icon_defense.png',
  Etc: 'https://assets.playnccdn.com/static-aion2/characters/img/info/title_icon_etc.png',
  Collection: 'https://assets.playnccdn.com/static-aion2-gamedata/resources/Icon_Item_Currency_Get_Title_Event_A_r_001.png'
};

const TITLE_RX_WINTER_EVENT = /winter|holiday|christmas|solorius|festival|festtag|weihnacht|snowfall|schnee|neujahr|new\s*year|feiertag|202\d\s+winter|frost|yule/i;
const TITLE_RX_ABYSS_MARSHAL = /abyss\s*\[?season|marshal|marschall|commander|kommandant|oberbefehlshaber|governor|gouverneur|statthalter|supreme|erhaben|great\s*general|großgeneral|\bgeneral\b|star\s*officer|sternenoffizier|guardian\s*general|wächtergeneral|warlord|kriegsherr/i;
const TITLE_RX_TRANSCENDENCE = /transcendence|transzendenz|\[season\s*\d+\]|\[saison\s*\d+\]|season\s*\d+\s*(conqueror|champion|master|clear|hero|legend|sanctuary|transcend)/i;
const TITLE_RX_PLAQUE_DIVINE = /divine\s*skill|himmlische\s*kunst|g[öo]ttliche|divine|ludra|first\s*sealer|erste[rn]?\s*versiegler|world\s*first|welterst|first\s*clear|erstbezwinger/i;
const TITLE_RX_PLAQUE_GOLD = /guiding\s*light|leitlicht|empyrean|sovereign|herrscher|immortal|unsterblich|conqueror|eroberer|sanctuary|sanktuarium|dragon\s*lord|drachenlord/i;
const TITLE_RX_FRAMELESS_EXPLICIT = /vanguard\s+of\s+atreia|dweller\s+of\s+the\s+abyssal\s+forge/i;
const TITLE_RX_STRIP_EMOJI = /[\u{1F300}-\u{1FAFF}\u{2600}-\u{27BF}\uFE0E\uFE0F]/gu;

let _armoryTitleSvgUid = 0;

function sanitizeTitleDisplayText(raw) {
  return String(raw || '').replace(TITLE_RX_STRIP_EMOJI, '').replace(/\s{2,}/g, ' ').trim();
}

function classifyInGameTitle(titleName, titleGrade, titlesArray) {
  const cleanName = sanitizeTitleDisplayText(titleName);
  const list = Array.isArray(titlesArray) ? titlesArray : [];
  const matched = cleanName
    ? list.find((ti) => sanitizeTitleDisplayText(ti?.name).toLowerCase() === cleanName.toLowerCase())
    : null;
  const resolvedGrade = matched?.grade || titleGrade || 'Common';
  const r = strictRarity(resolvedGrade);

  // 1. Holiday / Festive Event Banner (e.g. "2026 Winter Welcome")
  if (TITLE_RX_WINTER_EVENT.test(cleanName)) {
    return { style: 'banner', variant: 'winter-event', tier: 'winter-event', tag: 'EVENT', rarity: r, matched };
  }
  // 2. Season Abyss / Marshal Banner (e.g. "Abyss [Season 1] Marshal", Commander, Governor, Supreme)
  if (TITLE_RX_ABYSS_MARSHAL.test(cleanName)) {
    return { style: 'banner', variant: 'abyss-marshal', tier: 'abyss-marshal', tag: 'ABYSS', rarity: r, matched };
  }
  // 3. Season / Transcendence Banner (e.g. "Transcendence [Season 1]...")
  if (TITLE_RX_TRANSCENDENCE.test(cleanName)) {
    return { style: 'banner', variant: 'transcendence', tier: 'transcendence', tag: 'SEASON', rarity: r, matched };
  }
  // Explicit frameless titles (never boxed even if high grade)
  if (TITLE_RX_FRAMELESS_EXPLICIT.test(cleanName)) {
    return { style: 'frameless', variant: r.key, tier: r.key, tag: r.label, rarity: r, matched };
  }
  // 4a. Divine Notched Plaque (e.g. "Divine Skill")
  if (TITLE_RX_PLAQUE_DIVINE.test(cleanName) || /mythic/i.test(String(resolvedGrade))) {
    return { style: 'plaque', variant: 'divine', tier: 'divine', tag: 'DIVINE', rarity: r, matched };
  }
  // 4b. Gold Notched Plaque (e.g. "Guiding Light" & Heroic/Unique notched plaques)
  if (TITLE_RX_PLAQUE_GOLD.test(cleanName) || r.key === 'heroic' || r.key === 'unique') {
    return { style: 'plaque', variant: 'gold', tier: 'gold', tag: r.label, rarity: r, matched };
  }
  // 5. Pure Frameless Colored In-Game Text Title (Common / Rare / Special / Legend)
  const framelessVar = /legend/i.test(String(resolvedGrade)) ? 'legend' : r.key;
  return { style: 'frameless', variant: framelessVar, tier: framelessVar, tag: r.label, rarity: r, matched };
}

function renderTitleBannerSvg(variant, side, size = 24) {
  const uid = ++_armoryTitleSvgUid;
  const wWing = Math.round(size * 1.48);

  if (variant === 'transcendence') {
    if (side === 'left') {
      // Glowing blue teardrop crystal emblem in sculpted gold filigree bezel (overlaps left border)
      return `<svg viewBox="0 0 28 32" width="${Math.round(size * 1.02)}" height="${Math.round(size * 1.16)}" fill="none" aria-hidden="true">
        <defs>
          <radialGradient id="a2tj_${uid}" cx="42%" cy="34%" r="64%">
            <stop offset="0%" stop-color="#f0f9ff"/>
            <stop offset="32%" stop-color="#38bdf8"/>
            <stop offset="72%" stop-color="#0284c7"/>
            <stop offset="100%" stop-color="#1e3a8a"/>
          </radialGradient>
          <linearGradient id="a2tg_${uid}" x1="14" y1="1" x2="14" y2="31" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#fef08a"/>
            <stop offset="48%" stop-color="#d4a24c"/>
            <stop offset="100%" stop-color="#7c4d12"/>
          </linearGradient>
        </defs>
        <path d="M14 1.2L22.8 13.8C25.2 17.4 25.4 22.4 22.6 26.2C20.2 29.2 17.2 30.8 14 30.8C10.8 30.8 7.8 29.2 5.4 26.2C2.6 22.4 2.8 17.4 5.2 13.8L14 1.2Z" fill="#2b1b0a" stroke="url(#a2tg_${uid})" stroke-width="1.6"/>
        <path d="M14 3.6C14 3.6 21.8 13.6 21.8 19.6C21.8 24.4 18.4 28.2 14 28.2C9.6 28.2 6.2 24.4 6.2 19.6C6.2 13.6 14 3.6 14 3.6Z" fill="url(#a2tj_${uid})" stroke="#fde68a" stroke-width="1.05"/>
        <path d="M14 6.5L18.4 17.6L14 25.8L9.6 17.6L14 6.5Z" fill="rgba(224,242,254,0.28)"/>
        <path d="M11.6 11.4C9.8 14.3 9 17.1 9.6 19.8" stroke="#ffffff" stroke-width="1.5" stroke-linecap="round" opacity="0.92"/>
        <circle cx="15.8" cy="21.4" r="1.5" fill="#bae6fd" opacity="0.82"/>
        <path d="M5.4 19.5L2.4 20.8L5.8 22.4M22.6 19.5L25.6 20.8L22.2 22.4" stroke="#f6c76b" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round"/>
      </svg>`;
    }
    // Sculpted blue-and-gold layered feathered wing (sweeps past right border)
    return `<svg viewBox="0 0 40 28" width="${wWing}" height="${Math.round(size * 1.06)}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="a2tw_${uid}" x1="3" y1="22" x2="37" y2="3" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#0369a1"/>
          <stop offset="38%" stop-color="#38bdf8"/>
          <stop offset="76%" stop-color="#bae6fd"/>
          <stop offset="100%" stop-color="#f0f9ff"/>
        </linearGradient>
        <linearGradient id="a2twg_${uid}" x1="2" y1="20" x2="34" y2="4" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#92400e"/>
          <stop offset="50%" stop-color="#f5c451"/>
          <stop offset="100%" stop-color="#fef08a"/>
        </linearGradient>
      </defs>
      <path d="M2.5 20.8C9.2 19.4 16.4 14.2 25.4 3.4C29.4 2.2 34.4 1.8 38.2 2.5C34.8 7.4 29.8 11.4 24.4 13.8C29 12.6 33.4 11.1 36.6 9.5C32.4 14.6 25.8 18.2 18.4 19.8C22.8 19.5 27 18.6 30.8 17.2C25.4 21.8 16.8 24.1 6.2 23.4L2.5 20.8Z" fill="url(#a2tw_${uid})" stroke="url(#a2twg_${uid})" stroke-width="1.35" stroke-linejoin="round"/>
      <path d="M6.4 19.6C13.8 17.1 21.4 12.2 29.2 5.4" stroke="#fef08a" stroke-width="1.25" stroke-linecap="round"/>
      <path d="M10.4 21.2C16.8 19.5 22.8 16.6 28.4 12.6" stroke="#e0f2fe" stroke-width="1" stroke-linecap="round" opacity="0.86"/>
      <path d="M3.2 19.2L7.8 16.6L6.6 22.8Z" fill="#f5c451" stroke="#fef08a" stroke-width="0.8"/>
    </svg>`;
  }

  if (variant === 'abyss-marshal') {
    if (side === 'left') {
      // Glowing purple-white faceted diamond crest in silver filigree (overlaps left border)
      return `<svg viewBox="0 0 30 30" width="${Math.round(size * 1.1)}" height="${Math.round(size * 1.1)}" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="a2ag_${uid}" x1="15" y1="2" x2="15" y2="28" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#ffffff"/>
            <stop offset="32%" stop-color="#e879f9"/>
            <stop offset="68%" stop-color="#9333ea"/>
            <stop offset="100%" stop-color="#3b0764"/>
          </linearGradient>
          <linearGradient id="a2as_${uid}" x1="15" y1="1" x2="15" y2="29" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#f8fafc"/>
            <stop offset="50%" stop-color="#cbd5e1"/>
            <stop offset="100%" stop-color="#64748b"/>
          </linearGradient>
        </defs>
        <polygon points="15,1.4 27.6,15 15,28.6 2.4,15" fill="#1b102d" stroke="url(#a2as_${uid})" stroke-width="1.6"/>
        <polygon points="15,4.2 24.4,15 15,25.8 5.6,15" fill="url(#a2ag_${uid})" stroke="#f5d0fe" stroke-width="1"/>
        <polygon points="15,7.8 20.6,15 15,22.2 9.4,15" fill="rgba(255,255,255,0.3)" stroke="#ffffff" stroke-width="0.85"/>
        <path d="M15 10.6L16.4 13.6L19.4 15L16.4 16.4L15 19.4L13.6 16.4L10.6 15L13.6 13.6Z" fill="#ffffff"/>
      </svg>`;
    }
    // Glowing magenta-white layered feathered wing (sweeps past right border)
    return `<svg viewBox="0 0 40 28" width="${wWing}" height="${Math.round(size * 1.06)}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="a2aw_${uid}" x1="2" y1="22" x2="38" y2="3" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#ffffff"/>
          <stop offset="44%" stop-color="#f5d0fe"/>
          <stop offset="76%" stop-color="#d946ef"/>
          <stop offset="100%" stop-color="#a21caf"/>
        </linearGradient>
      </defs>
      <path d="M2.5 20.8C9.2 19.3 16.6 14 25.6 3.2C29.6 2.1 34.4 1.8 38.2 2.6C34.8 7.6 29.8 11.6 24.4 14C29 12.8 33.4 11.3 36.4 9.7C32.2 14.8 25.6 18.4 18.2 20C22.6 19.7 26.8 18.7 30.6 17.3C25.2 22 16.6 24.2 6.2 23.4L2.5 20.8Z" fill="url(#a2aw_${uid})" stroke="#e2e8f0" stroke-width="1.2" stroke-linejoin="round"/>
      <path d="M6.4 19.6C14 17 21.6 12 29.2 5.4" stroke="#ffffff" stroke-width="1.2" stroke-linecap="round" opacity="0.92"/>
      <path d="M10.8 21.2C17.2 19.5 23.2 16.5 28.6 12.6" stroke="#fae8ff" stroke-width="0.95" stroke-linecap="round" opacity="0.82"/>
      <path d="M3.2 19.2L7.8 16.8L6.6 22.8Z" fill="#e2e8f0" stroke="#ffffff" stroke-width="0.8"/>
    </svg>`;
  }

  // Winter / Holiday Event Banner (Golden bells + crimson ribbon bow on left; royal ruby-gold winter ornament on right)
  if (side === 'left') {
    return `<svg viewBox="0 0 32 30" width="${Math.round(size * 1.18)}" height="${Math.round(size * 1.1)}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="a2wb_${uid}" x1="8" y1="9" x2="14" y2="25" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#fef08a"/>
          <stop offset="48%" stop-color="#eab308"/>
          <stop offset="100%" stop-color="#92400e"/>
        </linearGradient>
        <linearGradient id="a2wr_${uid}" x1="16" y1="4" x2="16" y2="14" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#f87171"/>
          <stop offset="52%" stop-color="#dc2626"/>
          <stop offset="100%" stop-color="#7f1d1d"/>
        </linearGradient>
      </defs>
      <path d="M7.5 11.4C4.2 10.2 2.4 12.4 4.2 15.2C5.4 16.2 7.2 15.4 8.6 14Z" fill="#15803d" stroke="#4ade80" stroke-width="0.7"/>
      <path d="M24.5 11.4C27.8 10.2 29.6 12.4 27.8 15.2C26.6 16.2 24.8 15.4 23.4 14Z" fill="#15803d" stroke="#4ade80" stroke-width="0.7"/>
      <path d="M12.6 10.2C8.6 11.3 6.2 15 5.2 20.4L14.8 23C15.8 18 15.3 13.4 12.6 10.2Z" fill="url(#a2wb_${uid})" stroke="#fef08a" stroke-width="1.15" stroke-linejoin="round"/>
      <path d="M19.4 10.2C23.4 11.3 25.8 15 26.8 20.4L17.2 23C16.2 18 16.7 13.4 19.4 10.2Z" fill="url(#a2wb_${uid})" stroke="#fef08a" stroke-width="1.15" stroke-linejoin="round"/>
      <path d="M8.8 14.2C8 15.8 7.5 17.4 7.3 19" stroke="#ffffff" stroke-width="1.1" stroke-linecap="round" opacity="0.78"/>
      <path d="M21.4 13.8C22.4 15.4 23 17.2 23.2 18.8" stroke="#fef9c3" stroke-width="1" stroke-linecap="round" opacity="0.65"/>
      <circle cx="9.8" cy="23.1" r="1.9" fill="#fde047" stroke="#92400e" stroke-width="0.8"/>
      <circle cx="22.2" cy="23.1" r="1.9" fill="#fde047" stroke="#92400e" stroke-width="0.8"/>
      <path d="M16 9.2C12.8 5.2 8.2 5.6 9 9.2C9.8 11.8 13.4 10.8 16 9.2ZM16 9.2C19.2 5.2 23.8 5.6 23 9.2C22.2 11.8 18.6 10.8 16 9.2Z" fill="url(#a2wr_${uid})" stroke="#fecaca" stroke-width="0.95" stroke-linejoin="round"/>
      <path d="M14.4 10.4L12.6 14.4M17.6 10.4L19.4 14.4" stroke="#ef4444" stroke-width="1.6" stroke-linecap="round"/>
      <circle cx="16" cy="9.2" r="2.1" fill="#dc2626" stroke="#fde68a" stroke-width="0.9"/>
    </svg>`;
  }
  return `<svg viewBox="0 0 28 30" width="${Math.round(size * 1.06)}" height="${Math.round(size * 1.12)}" fill="none" aria-hidden="true">
    <defs>
      <radialGradient id="a2wo_${uid}" cx="38%" cy="34%" r="65%">
        <stop offset="0%" stop-color="#fca5a5"/>
        <stop offset="42%" stop-color="#dc2626"/>
        <stop offset="85%" stop-color="#7f1d1d"/>
        <stop offset="100%" stop-color="#450a0a"/>
      </radialGradient>
    </defs>
    <circle cx="14" cy="3.2" r="1.8" stroke="#fde047" stroke-width="1.2"/>
    <rect x="11" y="4.8" width="6" height="3.4" rx="1" fill="#eab308" stroke="#fef08a" stroke-width="0.85"/>
    <circle cx="14" cy="17.8" r="9.4" fill="url(#a2wo_${uid})" stroke="#f5c451" stroke-width="1.45"/>
    <path d="M14 11.4V24.2M7.6 17.8H20.4M9.6 13.4L18.4 22.2M18.4 13.4L9.6 22.2" stroke="#fef08a" stroke-width="1.15" stroke-linecap="round" opacity="0.9"/>
    <circle cx="14" cy="17.8" r="2.1" fill="#ffffff" stroke="#fde047" stroke-width="0.8"/>
    <path d="M9.6 12.6C8.2 14 7.4 15.8 7.5 17.6" stroke="#ffffff" stroke-width="1.2" stroke-linecap="round" opacity="0.65"/>
  </svg>`;
}

function renderTitleCategoryIcon(catKey, size = 18) {
  const url = PLAYNC_TITLE_CDN[catKey] || PLAYNC_TITLE_CDN.Collection;
  return `<img src="${url}" alt="${esc(catKey)}" class="a2-title-cat-icon" style="width:${size}px;height:${size}px;" referrerpolicy="no-referrer" onerror="this.style.display='none';" />`;
}

// Authentic 1:1 Aion 2 In-Game Title Renderer (6 real styles: 3 Overlapping Banners, 2 Notched Plaques & Frameless Text — ZERO Emojis)
function renderInGameTitleCrest(titleName, titleGrade, titlesArray, opts = {}) {
  const cleanName = sanitizeTitleDisplayText(titleName);
  if (!cleanName) return '';
  const size = opts.size || 'hero';
  const showGradeTag = Boolean(opts.showGradeTag);
  const info = classifyInGameTitle(cleanName, titleGrade, titlesArray);
  const tooltipStats = Array.isArray(info.matched?.equipStats) && info.matched.equipStats.length > 0
    ? ` — ${info.matched.equipStats.join(' · ')}`
    : '';
  const tip = esc(`${cleanName} (${info.tag})${tooltipStats}`);

  if (info.style === 'banner') {
    const iconPx = size === 'compact' ? 19 : size === 'card' ? 21 : 25;
    return `
      <span class="a2-title-banner a2-title-banner--${info.variant} is-size-${size}" title="${tip}">
        <span class="a2-title-banner-icon a2-title-banner-icon--left">${renderTitleBannerSvg(info.variant, 'left', iconPx)}</span>
        <span class="a2-title-banner-text">${esc(cleanName)}</span>
        <span class="a2-title-banner-icon a2-title-banner-icon--right">${renderTitleBannerSvg(info.variant, 'right', iconPx)}</span>
      </span>`;
  }

  if (info.style === 'plaque') {
    return `
      <span class="a2-title-plaque a2-title-plaque--${info.variant} is-size-${size}" title="${tip}">
        <span class="a2-title-plaque-inner">
          <span class="a2-title-plaque-text">${esc(cleanName)}</span>
          ${showGradeTag ? `<span class="a2-title-plaque-tag">${esc(info.tag)}</span>` : ''}
        </span>
      </span>`;
  }

  return `
    <span class="a2-title-frameless a2-title-frameless--${info.variant} is-size-${size}" title="${tip}">
      <span>${esc(cleanName)}</span>
      ${showGradeTag ? `<span class="a2-title-plaque-tag" style="opacity:0.78;">${esc(info.tag)}</span>` : ''}
    </span>`;
}

// ==================== AUTHENTIC AION 2 ABYSS RANK EMBLEM ====================

const ABYSS_GRADE_LADDER = {
  1: { tier: 'soldier-low', rankNum: 9, en: 'Soldier, Rank 9', de: 'Soldat, Rang 9' },
  2: { tier: 'soldier-low', rankNum: 8, en: 'Soldier, Rank 8', de: 'Soldat, Rang 8' },
  3: { tier: 'soldier-low', rankNum: 7, en: 'Soldier, Rank 7', de: 'Soldat, Rang 7' },
  4: { tier: 'soldier-low', rankNum: 6, en: 'Soldier, Rank 6', de: 'Soldat, Rang 6' },
  5: { tier: 'soldier-low', rankNum: 5, en: 'Soldier, Rank 5', de: 'Soldat, Rang 5' },
  6: { tier: 'soldier-high', rankNum: 4, en: 'Soldier, Rank 4', de: 'Soldat, Rang 4' },
  7: { tier: 'soldier-high', rankNum: 3, en: 'Soldier, Rank 3', de: 'Soldat, Rang 3' },
  8: { tier: 'soldier-high', rankNum: 2, en: 'Soldier, Rank 2', de: 'Soldat, Rang 2' },
  9: { tier: 'soldier-high', rankNum: 1, en: 'Soldier, Rank 1', de: 'Soldat, Rang 1' },
  10: { tier: 'officer', stars: 1, en: '1-Star Officer', de: '1-Sterne-Offizier' },
  11: { tier: 'officer', stars: 2, en: '2-Star Officer', de: '2-Sterne-Offizier' },
  12: { tier: 'officer', stars: 3, en: '3-Star Officer', de: '3-Sterne-Offizier' },
  13: { tier: 'officer', stars: 4, en: '4-Star Officer', de: '4-Sterne-Offizier' },
  14: { tier: 'officer', stars: 5, en: '5-Star Officer', de: '5-Sterne-Offizier' },
  15: { tier: 'general', en: 'General', de: 'General' },
  16: { tier: 'great-general', en: 'Great General', de: 'Großgeneral' },
  17: { tier: 'commander', en: 'Commander', de: 'Kommandant' },
  18: { tier: 'governor', en: 'Governor', de: 'Gouverneur' }
};

const ABYSS_TIER_THEME = {
  'soldier-low': { accent: '#94a3b8', border: 'rgba(148, 163, 184, 0.42)', glow: 'rgba(148, 163, 184, 0.22)', bgA: 'rgba(30, 41, 59, 0.92)', bgB: 'rgba(11, 16, 28, 0.97)' },
  'soldier-high': { accent: '#60a5fa', border: 'rgba(96, 165, 250, 0.48)', glow: 'rgba(56, 189, 248, 0.28)', bgA: 'rgba(20, 38, 66, 0.92)', bgB: 'rgba(9, 15, 28, 0.97)' },
  officer: { accent: '#fbbf24', border: 'rgba(251, 191, 36, 0.52)', glow: 'rgba(245, 158, 11, 0.34)', bgA: 'rgba(56, 38, 14, 0.92)', bgB: 'rgba(17, 13, 10, 0.97)' },
  general: { accent: '#f59e0b', border: 'rgba(245, 158, 11, 0.62)', glow: 'rgba(245, 158, 11, 0.44)', bgA: 'rgba(66, 40, 12, 0.94)', bgB: 'rgba(19, 13, 8, 0.98)' },
  'great-general': { accent: '#fb923c', border: 'rgba(251, 146, 60, 0.66)', glow: 'rgba(249, 115, 22, 0.46)', bgA: 'rgba(72, 32, 16, 0.94)', bgB: 'rgba(22, 11, 9, 0.98)' },
  commander: { accent: '#f43f5e', border: 'rgba(244, 63, 94, 0.68)', glow: 'rgba(244, 63, 94, 0.48)', bgA: 'rgba(72, 18, 32, 0.94)', bgB: 'rgba(22, 9, 14, 0.98)' },
  governor: { accent: '#e879f9', border: 'rgba(232, 121, 249, 0.72)', glow: 'rgba(192, 132, 252, 0.56)', bgA: 'rgba(58, 22, 74, 0.95)', bgB: 'rgba(17, 9, 26, 0.98)' }
};

function classifyAbyssRankLadder(rawTitle, rawGrade) {
  const s = String(rawTitle || '').trim();
  const gNum = Number(rawGrade || 0);

  // Match explicit rank text first
  if (s) {
    if (/governor|gouverneur|statthalter|supreme\s*commander|marshal|marschall|총사령관|총독/i.test(s)) {
      return { tier: 'governor', en: 'Governor', de: 'Gouverneur', raw: s };
    }
    if (/commander|kommandant|oberbefehlshaber|사령관/i.test(s)) {
      return { tier: 'commander', en: 'Commander', de: 'Kommandant', raw: s };
    }
    if (/great\s*general|großgeneral|grossgeneral|대장군/i.test(s)) {
      return { tier: 'great-general', en: 'Great General', de: 'Großgeneral', raw: s };
    }
    if (/\bgeneral\b|brigade|장군/i.test(s)) {
      return { tier: 'general', en: 'General', de: 'General', raw: s };
    }
    const starMatch = s.match(/([1-5])\s*[-–]?\s*(star|stern|sterne|★|성)/i) || s.match(/([1-5])성\s*장교/);
    if (starMatch) {
      const stars = Math.min(5, Math.max(1, Number(starMatch[1])));
      return { tier: 'officer', stars, en: `${stars}-Star Officer`, de: `${stars}-Sterne-Offizier`, raw: s };
    }
    if (/officer|offizier|장교/i.test(s)) {
      return { tier: 'officer', stars: 1, en: '1-Star Officer', de: '1-Sterne-Offizier', raw: s };
    }
    const soldierMatch = s.match(/(?:soldier|soldat|병사)[^0-9]*([1-9])/i) || s.match(/(?:rank|rang|급)\s*([1-9])\b/i);
    if (soldierMatch) {
      const rn = Math.min(9, Math.max(1, Number(soldierMatch[1])));
      return {
        tier: rn <= 4 ? 'soldier-high' : 'soldier-low',
        rankNum: rn,
        en: `Soldier, Rank ${rn}`,
        de: `Soldat, Rang ${rn}`,
        raw: s
      };
    }
  }

  if (gNum >= 1 && gNum <= 18 && ABYSS_GRADE_LADDER[gNum]) {
    return { ...ABYSS_GRADE_LADDER[gNum], raw: s || ABYSS_GRADE_LADDER[gNum].en };
  }
  return null;
}

function resolveAbyssRankInfo(c, intel, ctx) {
  if (!c && !intel) return null;
  const isEn = resolveEffectiveLang(ctx) === 'en';
  const rankings = Array.isArray(c?.rankings) ? c.rankings : [];
  const abyssRankingRow = rankings.find((r) =>
    /abyss|ap|어비스/i.test(String(r?.rankingType || r?.type || r?.category || r?.name || ''))
  ) || null;
  const abyssObj = (c?.abyssRank && typeof c.abyssRank === 'object') ? c.abyssRank : null;
  const abyssStr = typeof c?.abyssRank === 'string' ? c.abyssRank : '';

  const statsArr = Array.isArray(c?.stats) ? c.stats : [];
  const abyssStat = statsArr.find((st) => /abyss\s*point|abyss\s*rank|어비스/i.test(String(st?.name || st?.type || '')));

  const rawTitle = String(
    c?.abyssRankTitle ||
    abyssObj?.title || abyssObj?.rankTitle || abyssObj?.gradeName || abyssObj?.rankName ||
    abyssStr ||
    abyssRankingRow?.gradeName || abyssRankingRow?.rankTitle || abyssRankingRow?.title ||
    intel?.abyssRankTitle || intel?.abyssRank || ''
  ).trim();

  // Check verified equipped/unlocked Season Abyss Rank title (e.g. "Abyss [Season 1] Marshal", "Commander", "Governor")
  let seasonAbyssTitle = '';
  if (!rawTitle) {
    const candidateTitles = [];
    if (c?.title) candidateTitles.push(String(c.title));
    if (Array.isArray(c?.titles)) {
      for (const tt of c.titles) {
        const n = String(tt?.name || tt?.title || '').trim();
        if (n && (tt?.equipped || /abyss\s*\[season|governor|commander|marshal|great\s*general/i.test(n))) {
          candidateTitles.push(n);
        }
      }
    }
    const foundSeasonTitle = candidateTitles.find((n) =>
      /abyss\s*\[season\s*\d+\]\s*(marshal|governor|commander|general|officer|soldier)|^(abyss\s+)?(governor|commander|great\s*general|general|[1-5]-star\s*officer)/i.test(n)
    );
    if (foundSeasonTitle) seasonAbyssTitle = foundSeasonTitle;
  }

  const effectiveRawTitle = rawTitle || seasonAbyssTitle;

  const rawGrade = Number(
    c?.abyssRankGrade || c?.abyssRankTier ||
    abyssObj?.grade || abyssObj?.tier ||
    abyssRankingRow?.grade || abyssRankingRow?.tier || 0
  );

  const isMe = ctx?.state?.myCharacter?.name && c?.name &&
    String(ctx.state.myCharacter.name).toLowerCase() === String(c.name).toLowerCase();
  const liveSessionAp = isMe ? Number(ctx?.state?.pvpState?.abyssPointsGained || 0) : 0;

  const points = Number(
    c?.abyssRankPoints ||
    abyssObj?.points || abyssObj?.abyssPoints ||
    abyssRankingRow?.point || abyssRankingRow?.points || abyssRankingRow?.abyssPoints ||
    intel?.abyssPoints || intel?.ap ||
    (abyssStat && /point|ap/i.test(String(abyssStat.name || '')) ? Number(String(abyssStat.value || '0').replace(/[^\d]/g, '')) : 0) ||
    liveSessionAp ||
    0
  );

  const position = Number(
    c?.abyssRankPosition ||
    abyssObj?.rank || abyssObj?.position ||
    abyssRankingRow?.rank || abyssRankingRow?.position ||
    0
  );

  // Strictly return null if zero real Abyss Rank / AP data exists (no fabrication!)
  if (!effectiveRawTitle && !(rawGrade > 0) && !(points > 0)) return null;

  const classified = classifyAbyssRankLadder(effectiveRawTitle, rawGrade) || {
    tier: points >= 500000 ? 'officer' : 'soldier-high',
    stars: points >= 500000 ? 1 : 0,
    rankNum: 1,
    en: effectiveRawTitle || 'Abyss Rank',
    de: effectiveRawTitle || 'Abyss-Rang',
    raw: effectiveRawTitle
  };

  const theme = ABYSS_TIER_THEME[classified.tier] || ABYSS_TIER_THEME['soldier-high'];
  const displayTitle = effectiveRawTitle && !/^(soldier|soldat|officer|offizier|general|great general|commander|governor|[1-5]-star)/i.test(effectiveRawTitle)
    ? effectiveRawTitle
    : (isEn ? classified.en : classified.de);

  return {
    tier: classified.tier,
    stars: classified.stars || 0,
    rankNum: classified.rankNum || 0,
    title: displayTitle,
    points,
    position,
    isSeasonTitle: !rawTitle && Boolean(seasonAbyssTitle),
    isSessionApOnly: !effectiveRawTitle && !(rawGrade > 0) && liveSessionAp > 0 && points === liveSessionAp,
    theme
  };
}

function renderAbyssRankEmblemSvg(info, size = 44) {
  const tier = info?.tier || 'soldier-high';
  const uid = `abyss_${tier.replace(/[^a-z0-9]/g, '')}_${size}`;

  if (tier === 'governor') {
    // Crowned Phoenix Imperial Emblem
    return `<svg viewBox="0 0 48 48" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="${uid}_g" x1="24" y1="3" x2="24" y2="45" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#fef08a"/><stop offset="48%" stop-color="#e879f9"/><stop offset="100%" stop-color="#7e22ce"/>
        </linearGradient>
        <linearGradient id="${uid}_w" x1="4" y1="10" x2="44" y2="38" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#fde047"/><stop offset="50%" stop-color="#f59e0b"/><stop offset="100%" stop-color="#f0abfc"/>
        </linearGradient>
      </defs>
      <path d="M24 4L28.5 11L35 7.5L32.5 14.5H15.5L13 7.5L19.5 11L24 4Z" fill="#fde047" stroke="#fffbeb" stroke-width="1"/>
      <path d="M3 16C9.5 15 15 18 19.5 23C14 23.5 9.5 22.8 5.5 20.8C9 25.5 13.5 28.5 19.5 30C15 31.2 11.2 31 8 30C12 34.8 17.5 37.5 24 38.5C30.5 37.5 36 34.8 40 30C36.8 31 33 31.2 28.5 30C34.5 28.5 39 25.5 42.5 20.8C38.5 22.8 34 23.5 28.5 23C33 18 38.5 15 45 16C40.5 24 34.5 33 24 44C13.5 33 7.5 24 3 16Z" fill="url(#${uid}_w)" stroke="#fef08a" stroke-width="1.15" stroke-linejoin="round"/>
      <polygon points="24,15 32.5,24.5 24,36 15.5,24.5" fill="url(#${uid}_g)" stroke="#ffffff" stroke-width="1.3"/>
      <polygon points="24,19.5 28,24.5 24,30 20,24.5" fill="#fffbeb" opacity="0.9"/>
    </svg>`;
  }

  if (tier === 'commander') {
    // Imperial Crimson-Gold Shield & Outstretched Wings
    return `<svg viewBox="0 0 48 48" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="${uid}_s" x1="24" y1="6" x2="24" y2="43" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#fda4af"/><stop offset="45%" stop-color="#e11d48"/><stop offset="100%" stop-color="#4c0519"/>
        </linearGradient>
      </defs>
      <path d="M4 17C10.5 15.8 16 18.8 19.5 24L9 25.5C13 29.8 18 32.5 24 34C30 32.5 35 29.8 39 25.5L28.5 24C32 18.8 37.5 15.8 44 17C40.5 25.5 33.5 33.5 24 41C14.5 33.5 7.5 25.5 4 17Z" fill="#f59e0b" stroke="#fde68a" stroke-width="1.1" stroke-linejoin="round"/>
      <path d="M24 7L35.5 12V24.5C35.5 32.5 30.2 38.4 24 42C17.8 38.4 12.5 32.5 12.5 24.5V12L24 7Z" fill="url(#${uid}_s)" stroke="#fde047" stroke-width="1.6"/>
      <path d="M24 13V34M18 22H30" stroke="#fef08a" stroke-width="2" stroke-linecap="round"/>
      <polygon points="24,17.5 27.5,22 24,26.5 20.5,22" fill="#fffbeb"/>
    </svg>`;
  }

  if (tier === 'great-general') {
    // Twin-Plumed Ornate Golden Winged Crest with Ruby Core
    return `<svg viewBox="0 0 48 48" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="${uid}_g" x1="6" y1="10" x2="42" y2="38" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#fef08a"/><stop offset="50%" stop-color="#f59e0b"/><stop offset="100%" stop-color="#b45309"/>
        </linearGradient>
      </defs>
      <path d="M4 14.5C10.8 14.2 16 17.6 19.8 22.8C14.8 23.2 10.6 22.4 7 20.6C10.5 26 15.5 29.8 24 34.5C32.5 29.8 37.5 26 41 20.6C37.4 22.4 33.2 23.2 28.2 22.8C32 17.6 37.2 14.2 44 14.5C40.5 24 34 32.5 24 41.5C14 32.5 7.5 24 4 14.5Z" fill="url(#${uid}_g)" stroke="#fef9c3" stroke-width="1.15" stroke-linejoin="round"/>
      <polygon points="24,10 31.5,22.5 24,35 16.5,22.5" fill="#ea580c" stroke="#fde047" stroke-width="1.5"/>
      <polygon points="24,15.5 28,22.5 24,29.5 20,22.5" fill="#fde047"/>
      <circle cx="24" cy="22.5" r="2.4" fill="#fff7ed"/>
    </svg>`;
  }

  if (tier === 'general') {
    // Golden Winged Crest
    return `<svg viewBox="0 0 48 48" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="${uid}_g" x1="24" y1="8" x2="24" y2="40" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#fef08a"/><stop offset="55%" stop-color="#f59e0b"/><stop offset="100%" stop-color="#92400e"/>
        </linearGradient>
      </defs>
      <path d="M5 18C11.5 16.5 17 19.5 20.5 24.5L11 26.8C15 31 19.2 33.8 24 36C28.8 33.8 33 31 37 26.8L27.5 24.5C31 19.5 36.5 16.5 43 18C39.2 26 32.8 33.5 24 39.5C15.2 33.5 8.8 26 5 18Z" fill="url(#${uid}_g)" stroke="#fef08a" stroke-width="1.15" stroke-linejoin="round"/>
      <polygon points="24,11 31,23.5 24,34 17,23.5" fill="#1e293b" stroke="#fbbf24" stroke-width="1.6"/>
      <polygon points="24,15.5 27.6,23.5 24,29.5 20.4,23.5" fill="#fbbf24"/>
    </svg>`;
  }

  if (tier === 'officer') {
    // 1-Star to 5-Star Officer Crest with exact star count
    const stars = Math.min(5, Math.max(1, Number(info?.stars || 1)));
    const starCoords = {
      1: [[24, 24]],
      2: [[19, 24], [29, 24]],
      3: [[24, 19.5], [18.5, 27], [29.5, 27]],
      4: [[19, 20], [29, 20], [19, 28], [29, 28]],
      5: [[24, 17], [17, 22.2], [31, 22.2], [19.5, 29.8], [28.5, 29.8]]
    }[stars] || [[24, 24]];
    const starR = stars >= 4 ? 3.1 : stars === 3 ? 3.5 : 4.2;
    const renderStar = (cx, cy, r) => {
      const pts = [];
      for (let i = 0; i < 10; i++) {
        const ang = (Math.PI / 5) * i - Math.PI / 2;
        const rad = i % 2 === 0 ? r : r * 0.44;
        pts.push(`${(cx + Math.cos(ang) * rad).toFixed(1)},${(cy + Math.sin(ang) * rad).toFixed(1)}`);
      }
      return `<polygon points="${pts.join(' ')}" fill="#fde047" stroke="#fffbeb" stroke-width="0.6"/>`;
    };
    return `<svg viewBox="0 0 48 48" width="${size}" height="${size}" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="${uid}_o" x1="24" y1="6" x2="24" y2="43" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="#3b2c12"/><stop offset="100%" stop-color="#17120a"/>
        </linearGradient>
      </defs>
      <path d="M24 5L38 11.5V25.5C38 33.8 31.8 39.8 24 43.2C16.2 39.8 10 33.8 10 25.5V11.5L24 5Z" fill="url(#${uid}_o)" stroke="#fbbf24" stroke-width="1.8"/>
      <path d="M24 8.5L34.8 13.5V25C34.8 31.6 30 36.4 24 39.2C18 36.4 13.2 31.6 13.2 25V13.5L24 8.5Z" fill="none" stroke="rgba(253,224,71,0.42)" stroke-width="1"/>
      ${starCoords.map(([x, y]) => renderStar(x, y, starR)).join('')}
    </svg>`;
  }

  // Soldier Tier (Rank 1..4 Azure/Silver, Rank 5..9 Steel/Bronze)
  const isHigh = tier === 'soldier-high';
  const strokeCol = isHigh ? '#60a5fa' : '#94a3b8';
  const chevCol = isHigh ? '#bae6fd' : '#cbd5e1';
  const chevCount = isHigh ? Math.min(3, Math.max(1, 5 - (info?.rankNum || 1))) : Math.min(2, Math.max(1, 10 - (info?.rankNum || 9)));
  return `<svg viewBox="0 0 48 48" width="${size}" height="${size}" fill="none" aria-hidden="true">
    <path d="M24 6L37 12V25C37 32.8 31.2 38.6 24 42C16.8 38.6 11 32.8 11 25V12L24 6Z" fill="${isHigh ? '#13243f' : '#1e2430'}" stroke="${strokeCol}" stroke-width="1.7"/>
    ${Array.from({ length: chevCount }, (_, i) => {
      const y = 18 + i * 6.5;
      return `<path d="M16.5 ${y}L24 ${y + 5}L31.5 ${y}" stroke="${chevCol}" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/>`;
    }).join('')}
    ${isHigh ? `<polygon points="24,11.5 26.8,14.8 24,18 21.2,14.8" fill="#38bdf8"/>` : ''}
  </svg>`;
}

function renderAbyssRankBadge(c, intel, ctx, { mode = 'hero' } = {}) {
  const t = ctx?.t || ((de, en) => en);
  const info = resolveAbyssRankInfo(c, intel, ctx);
  if (!info) {
    if (mode !== 'standing') return '';
    // Honest Standing slot when PlayNC Global returns rankingList: null (zero fabrication)
    const neutralInfo = { tier: 'soldier-low', rankNum: 9, stars: 0 };
    return `
      <div class="a2-abyss-rank-badge is-standing" style="--abyss-accent:#94a3b8;--abyss-border:rgba(148,163,184,0.28);--abyss-glow:rgba(148,163,184,0.12);--abyss-bg-a:rgba(17,24,39,0.88);--abyss-bg-b:rgba(10,14,24,0.95);"
           title="${esc(t('PlayNC Global liefert derzeit noch keinen aktiven Abyss-Saison-Rang über die öffentliche API (rankingList: null). Sobald PlayNC die Saison freischaltet, erscheint hier automatisch dein Rang-Emblem.', 'PlayNC Global currently returns no active Abyss season rank via its public API (rankingList: null). Once PlayNC publishes the season ladder, your rank emblem appears here automatically.'))}">
        <div style="display:flex;align-items:center;gap:10px;min-width:0;">
          <span class="a2-abyss-rank-emblem" style="opacity:0.72;">${renderAbyssRankEmblemSvg(neutralInfo, 38)}</span>
          <div class="a2-abyss-rank-meta">
            <span class="a2-abyss-rank-kicker">${t('ABYSS-RANG', 'ABYSS RANK')}</span>
            <span class="a2-abyss-rank-title" style="color:#cbd5e1;font-size:0.82rem;">${t('Saison-API ausstehend', 'Season API pending')}</span>
          </div>
        </div>
        <span style="font-size:0.68rem;color:#64748b;white-space:nowrap;">PlayNC Live</span>
      </div>`;
  }
  const th = info.theme;
  const svgSize = mode === 'standing' ? 40 : 44;
  const styleVars = `--abyss-accent:${th.accent};--abyss-border:${th.border};--abyss-glow:${th.glow};--abyss-bg-a:${th.bgA};--abyss-bg-b:${th.bgB};`;

  if (mode === 'standing') {
    return `
      <div class="a2-abyss-rank-badge is-standing" style="${styleVars}">
        <div style="display:flex;align-items:center;gap:10px;min-width:0;">
          <span class="a2-abyss-rank-emblem">${renderAbyssRankEmblemSvg(info, svgSize)}</span>
          <div class="a2-abyss-rank-meta">
            <span class="a2-abyss-rank-kicker">${t('ABYSS-RANG', 'ABYSS RANK')}${info.isSessionApOnly ? ` · ${t('LIVE-SESSION', 'LIVE SESSION')}` : ''}</span>
            <span class="a2-abyss-rank-title">${esc(info.title)}</span>
          </div>
        </div>
        <div style="text-align:right;display:flex;flex-direction:column;align-items:flex-end;gap:2px;flex-shrink:0;">
          ${info.position > 0 ? `<span class="mono" style="font-size:0.86rem;font-weight:800;color:#f8fafc;">#${fmtNum(ctx, info.position)}</span>` : ''}
          ${info.points > 0 ? `<span class="mono" style="font-size:0.71rem;font-weight:700;color:${th.accent};">${fmtNum(ctx, info.points)} AP</span>` : ''}
        </div>
      </div>`;
  }

  return `
    <div class="a2-abyss-rank-badge" style="${styleVars}" title="${esc(`${info.title}${info.points > 0 ? ` · ${fmtNum(ctx, info.points)} AP` : ''}${info.position > 0 ? ` · #${info.position}` : ''}`)}">
      <span class="a2-abyss-rank-emblem">${renderAbyssRankEmblemSvg(info, svgSize)}</span>
      <div class="a2-abyss-rank-meta">
        <span class="a2-abyss-rank-kicker">${t('ABYSS-RANG', 'ABYSS RANK')}</span>
        <span class="a2-abyss-rank-title">${esc(info.title)}</span>
        <div class="a2-abyss-rank-sub">
          ${info.points > 0 ? `<span class="mono" style="color:${th.accent};font-weight:700;">${fmtNum(ctx, info.points)} AP</span>` : ''}
          ${info.position > 0 ? `<span class="mono" style="color:#f8fafc;font-weight:700;">#${fmtNum(ctx, info.position)}</span>` : ''}
        </div>
      </div>
    </div>`;
}

function isAetherLogOwner(c, fallbackServer = '', fallbackRegion = '') {
  if (!c) return false;
  const name = String(c.name || c.characterName || '').trim().toLowerCase();
  if (name !== 'polearmstark') return false;
  const srv = String(c.server || c.serverName || fallbackServer || '').trim().toLowerCase();
  const reg = normalizeRegion(c.region || fallbackRegion || ui.region || 'eu');
  const srvId = Number(c.serverId || 0);
  const isLumiel = srv.includes('lumiel') || srvId === 1001;
  return reg === 'eu' && isLumiel;
}

function renderOwnerBadge(c, ctx, { compact = false, fallbackServer = '', fallbackRegion = '' } = {}) {
  if (!isAetherLogOwner(c, fallbackServer, fallbackRegion)) return '';
  const t = ctx?.t || ((de, en) => en);
  const label = compact ? t('Besitzer', 'Owner') : t('BESITZER', 'OWNER');
  const tip = t('AetherLog Besitzer · Polearmstark (Lumiel · EU)', 'AetherLog Owner · Polearmstark (Lumiel · EU)');
  return `
    <span class="badge" title="${esc(tip)}" style="
      display:inline-flex;align-items:center;gap:${compact ? '3px' : '5px'};
      padding:${compact ? '1px 6px' : '2px 9px'};
      font-size:${compact ? '0.66rem' : '0.72rem'};
      font-weight:900;
      letter-spacing:${compact ? '0.03em' : '0.07em'};
      color:#fef08a;
      background:linear-gradient(135deg, rgba(251,191,36,0.28) 0%, rgba(168,85,247,0.26) 100%);
      border:1px solid rgba(251,191,36,0.78);
      box-shadow:0 0 14px rgba(251,191,36,0.28), inset 0 1px 0 rgba(255,255,255,0.22);
      text-shadow:0 1px 6px rgba(251,191,36,0.45);
      white-space:nowrap;
    ">
      <span style="font-size:${compact ? '0.78rem' : '0.88rem'};line-height:1;filter:drop-shadow(0 0 4px rgba(251,191,36,0.75));">👑</span>
      <span>${esc(label)}</span>
    </span>`;
}

function renderHeroHeader(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const col = getClassColor(ctx, c.className);
  const pinned = isPinned(c.id);
  const ilvl = computeItemLevel(c);
  const isMe = ctx.state?.myCharacter?.name?.toLowerCase() === String(c.name || '').toLowerCase();
  const isOwner = isAetherLogOwner(c);
  const autoScanOn = isLegionAutoScanEnabled(ctx);
  const cpPct = Math.min(100, Math.max(12, Math.round((Number(c.combatPower || 0) / 400000) * 100)));
  const ilvlPct = Math.min(100, Math.max(12, Math.round((Number(ilvl || 0) / 4200) * 100)));
  const intel = ui.kiskCharCache[makeKiskCharKey(c)];
  const abyssBadgeHtml = renderAbyssRankBadge(c, intel, ctx, { mode: 'hero' });
  const cRegion = normalizeRegion(c.region || ui.region || 'eu');
  const legionIsFav = c.legion ? isFavoriteLegion(c.legion, cRegion, c.serverId, c.server) : false;

  return `
    <div class="card hero-profile-banner" style="padding:14px 18px;margin-bottom:12px;border-top:2px solid ${isOwner ? '#fbbf24' : col};${isOwner ? 'box-shadow:0 0 28px rgba(251,191,36,0.12), inset 0 1px 0 rgba(251,191,36,0.25);' : ''}background:linear-gradient(135deg, rgba(var(--surface-rgb), 0.94), rgba(var(--surface-2-rgb), 0.86));">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:16px;flex-wrap:wrap;">
        <div style="display:flex;align-items:center;gap:14px;min-width:0;flex:1;">
          ${renderAvatar(c, col, 62)}
          <div style="min-width:0;">
            ${c.title ? `<div style="margin-bottom:5px;max-width:100%;">${renderInGameTitleCrest(c.title, c.titleGrade, c.titles, { size: 'hero' })}</div>` : ''}
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:5px;">
              <h2 style="margin:0;font-size:1.42rem;font-weight:900;letter-spacing:-0.02em;color:#f8fafc;">${esc(c.name)}</h2>
              ${renderOwnerBadge(c, ctx)}
              <span class="badge" style="background:${col}1f;color:${col};border:1px solid ${col}55;font-weight:700;gap:5px;">
                ${renderClassIcon(c.className, 16)} ${esc(armoryClassLabel(c.className, ctx))}
              </span>
              <span class="pill mono" style="font-weight:700;">Lv. ${Number(c.level || 45)}</span>
              ${factionBadge(c.faction)}
              ${isMe ? `<span class="badge badge-live" style="font-size:0.7em;">● ${t('Aktiv', 'Active')}</span>` : ''}
              ${ui.deepHydrating ? `<span class="badge" style="font-size:0.68em;background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.42);display:inline-flex;align-items:center;gap:5px;"><span class="legion-spinner" style="width:10px;height:10px;border-width:1.8px;"></span> ${t('Synchronisiere Details…', 'Syncing details…')}</span>` : ''}
            </div>
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;font-size:0.81em;color:var(--text-secondary);">
              <span>🌐 <strong style="color:var(--text-primary);">${esc(c.server || 'Lumiel')}</strong> · ${esc(cRegion.toUpperCase())}</span>
              ${c.legion ? `
                ${renderLegionBadge(c.legion, { serverId: c.serverId, serverName: c.server, region: cRegion, faction: c.faction })}
                <button type="button"
                  class="a2-fav-legion-toggle${legionIsFav ? ' is-fav' : ''}"
                  data-toggle-fav-legion="${esc(c.legion)}"
                  data-fav-region="${esc(cRegion)}"
                  data-fav-server-id="${esc(c.serverId || '')}"
                  data-fav-server-name="${esc(c.server || '')}"
                  data-fav-faction="${esc(c.faction || '')}"
                  data-fav-member-count="${esc(_bgLegionScanState.get(makeLegionKey(c.legion, c.serverId, cRegion))?.memberCount || 0)}"
                  aria-pressed="${legionIsFav ? 'true' : 'false'}"
                  title="${legionIsFav ? t('Legion aus Favoriten entfernen', 'Remove Legion from Favorites') : t('Legion als Favorit speichern', 'Pin Legion to Favorites')}">
                  ${legionIsFav ? `★ ${t('Favorit', 'Favorited')}` : `☆ ${t('Favorit', 'Favorite')}`}
                </button>
                <button type="button"
                  class="legion-autoscan-pill${autoScanOn ? ' is-on' : ''}"
                  data-legion-toggle-autoscan
                  aria-pressed="${autoScanOn ? 'true' : 'false'}"
                  title="${t('Automatischen Hintergrund-Sync der Legion beim Aufrufen der Armory ein-/ausschalten', 'Toggle automatic background Legion sync when viewing Armory profiles')}">
                  ${autoScanOn ? `⚡ ${t('Auto-Scan: AN', 'Auto-Scan: ON')}` : `⏸ ${t('Auto-Scan: AUS', 'Auto-Scan: OFF')}`}
                </button>` : ''}
              ${!abyssBadgeHtml && c.serverRank ? `<span>🏆 #${c.serverRank}</span>` : ''}
            </div>
          </div>
        </div>

        <!-- Upgraded Combat Power, Item Level & Abyss Rank Emblem Showcase Cards -->
        <div style="display:flex;align-items:stretch;gap:10px;flex-wrap:wrap;">
          ${abyssBadgeHtml}
          <div class="armory-hero-kpi-card" style="border-color:${col}55;">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
              <span style="font-size:0.65rem;font-weight:800;letter-spacing:0.1em;text-transform:uppercase;color:#94a3b8;">${t('COMBAT POWER', 'COMBAT POWER')}</span>
              <span style="font-size:0.85rem;color:${col};filter:drop-shadow(0 0 6px ${col}88);">⚔</span>
            </div>
            <div class="mono" style="font-size:1.42rem;font-weight:900;color:${col};line-height:1.15;margin-top:3px;text-shadow:0 0 18px ${col}38;">
              ${fmtNum(ctx, c.combatPower)}
            </div>
            <div class="armory-hero-kpi-bar" style="background:linear-gradient(90deg, ${col}33 0%, ${col} ${cpPct}%, rgba(148,163,184,0.12) ${cpPct}%);"></div>
          </div>
          <div class="armory-hero-kpi-card" style="border-color:rgba(245,158,11,0.42);">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
              <span style="font-size:0.65rem;font-weight:800;letter-spacing:0.1em;text-transform:uppercase;color:#94a3b8;">${t('ITEM LEVEL', 'ITEM LEVEL')}</span>
              <span style="font-size:0.85rem;color:#fbbf24;filter:drop-shadow(0 0 6px rgba(251,191,36,0.6));">🛡</span>
            </div>
            <div class="mono" style="font-size:1.42rem;font-weight:900;color:#fbbf24;line-height:1.15;margin-top:3px;text-shadow:0 0 18px rgba(251,191,36,0.28);">
              ${ilvl > 0 ? fmtNum(ctx, ilvl) : '—'}
            </div>
            <div class="armory-hero-kpi-bar" style="background:linear-gradient(90deg, rgba(245,158,11,0.28) 0%, #fbbf24 ${ilvlPct}%, rgba(148,163,184,0.12) ${ilvlPct}%);"></div>
          </div>
        </div>
      </div>

      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-top:12px;padding-top:10px;border-top:1px solid var(--border-subtle);">
        <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
          ${[
            { id: 'overview', label: t('Übersicht', 'Overview') },
            { id: 'history', label: t('📈 Verlauf', '📈 History') },
            { id: 'daevanion', label: `Daevanion (${(c.daevanionBoards || []).length})` },
            { id: 'upgrades', label: t('Soul Binding Rate', 'Soul Binding Rate') },
            { id: 'arcanas', label: `Arcanas (${(c.arcanas || []).length}/6)` },
            { id: 'genus', label: t('Genus Insight', 'Genus Insight') },
            { id: 'skills', label: t('Skills & Stigmas', 'Skills & Stigmas') },
            { id: 'titles', label: `${t('Titel', 'Titles')}${c.titlesOwnedCount ? ` (${c.titlesOwnedCount})` : ''}` },
            { id: 'compare', label: `⇄ ${t('Vergleich', 'Compare')}${ui.compareIds.length ? ` (${ui.compareIds.length})` : ''}` }
          ].map((tab) => `
            <button type="button" data-profile-tab="${tab.id}" class="btn btn-sm ${ui.profileTab === tab.id ? 'btn-primary' : 'btn-ghost'}"
              style="padding:5px 10px;font-size:0.79em;">
              ${tab.label}
            </button>
          `).join('')}
        </div>
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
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
    <div class="card" style="padding:11px 12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;flex-wrap:wrap;margin-bottom:8px;">
        <h4 style="font-size:0.84rem;margin:0;">👘 ${t('Ausgerüstete Skins', 'Equipped Skins')} (${rawSkins.length})</h4>
        ${rawSkins.length > 0 ? `<span class="pill mono" style="font-size:0.65rem;padding:1px 6px;">${rawSkins.length} ${t('aktiv', 'active')}</span>` : ''}
      </div>
      ${rawSkins.length === 0
        ? `<div class="panel" style="padding:12px 10px;text-align:center;color:var(--text-muted);font-size:0.76em;border-style:dashed;">
            ✨ ${t('Keine Skins ausgerüstet.', 'No equipped skins.')}
          </div>`
        : `<div class="armory-skins-grid" style="display:grid;grid-template-columns:repeat(2, minmax(0, 1fr));gap:6px;">
            ${rawSkins.map((sk) => {
              const name = String(sk.name || sk.itemName || '').trim() || t('Unbekannter Skin', 'Unknown Skin');
              const slotName = String(sk.slotName || sk.slot || (sk.slotPos ? `Slot #${sk.slotPos}` : 'Skin')).trim();
              const iconUrl = String(sk.iconUrl || sk.icon || '').trim();
              const r = strictRarity(sk.rarity || sk.grade || 'Unique');
              return `
                <div class="skin-card rarity-${r.key} panel"
                  style="padding:6px 7px;border:1px solid ${r.border};background:${r.bg};display:flex;align-items:center;gap:7px;min-width:0;border-radius:8px;"
                  title="${esc(`${name} (${r.label}) — ${slotName}`)}">
                  <div style="position:relative;flex-shrink:0;">
                    ${iconUrl
                      ? `<img src="${esc(iconUrl)}" alt="${esc(name)}" referrerpolicy="no-referrer"
                          style="width:32px;height:32px;border-radius:6px;object-fit:cover;border:1px solid ${r.border};background:rgba(0,0,0,0.45);display:block;"
                          onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                        <div style="display:none;width:32px;height:32px;border-radius:6px;border:1px solid ${r.border};background:rgba(0,0,0,0.35);place-items:center;font-size:0.9em;color:${r.text};">👘</div>`
                      : `<div style="width:32px;height:32px;border-radius:6px;border:1px solid ${r.border};background:rgba(0,0,0,0.35);display:grid;place-items:center;font-size:0.9em;color:${r.text};">👘</div>`}
                  </div>
                  <div style="flex:1;min-width:0;">
                    <div style="font-size:0.62rem;font-weight:700;text-transform:uppercase;letter-spacing:0.04em;color:var(--text-muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">
                      ${esc(slotName)}
                    </div>
                    <div style="font-weight:700;font-size:0.74rem;color:${r.text};line-height:1.2;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">
                      ${esc(name)}
                    </div>
                  </div>
                </div>`;
            }).join('')}
          </div>`}
    </div>`;
}

function renderWingsAndPetPanel(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const pw = c?.petWing || null;
  const hasWing = Boolean(pw?.wingName);
  const hasPet = Boolean(pw?.petName);

  return `
    <div class="card" data-armory-wings-pet style="padding:11px 12px;">
      <h4 style="font-size:0.84rem;margin:0 0 8px;">🪽 ${t('Flügel & Begleiter', 'Wings & Pet')}</h4>
      ${(!hasWing && !hasPet)
        ? `<div class="panel" style="padding:10px;text-align:center;color:var(--text-muted);font-size:0.75em;border-style:dashed;">
            ${t('Keine Flügel- oder Begleiterdaten verfügbar.', 'No wings or pet data available.')}
          </div>`
        : `<div style="display:flex;flex-direction:column;gap:6px;">
            ${hasWing ? (() => {
              const wr = strictRarity(pw.wingGrade || 'Unique');
              return `
                <div class="panel" style="padding:7px 9px;display:flex;align-items:center;gap:9px;border-color:${wr.border};background:${wr.bg};">
                  ${pw.wingIconUrl ? `<img src="${esc(pw.wingIconUrl)}" referrerpolicy="no-referrer" style="width:34px;height:34px;border-radius:7px;object-fit:cover;border:1px solid ${wr.border};flex-shrink:0;" onerror="this.style.display='none';" />` : '<span style="font-size:1.2rem;">🪽</span>'}
                  <div style="min-width:0;flex:1;">
                    <div style="font-size:0.64rem;color:var(--text-muted);text-transform:uppercase;letter-spacing:0.04em;">${t('Flügel', 'Wings')} · ${wr.label}</div>
                    <div style="font-weight:700;font-size:0.82rem;color:${wr.text};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(pw.wingName)}</div>
                  </div>
                </div>`;
            })() : ''}
            ${hasPet ? `
              <div class="panel" style="padding:7px 9px;display:flex;align-items:center;gap:9px;border-color:rgba(56,189,248,0.34);background:rgba(56,189,248,0.07);">
                ${pw.petIconUrl ? `<img src="${esc(pw.petIconUrl)}" referrerpolicy="no-referrer" style="width:34px;height:34px;border-radius:7px;object-fit:cover;border:1px solid rgba(56,189,248,0.45);flex-shrink:0;" onerror="this.style.display='none';" />` : '<span style="font-size:1.2rem;">🐾</span>'}
                <div style="min-width:0;flex:1;">
                  <div style="font-size:0.64rem;color:var(--text-muted);text-transform:uppercase;letter-spacing:0.04em;">${t('Begleiter', 'Pet')}${pw.petLevel ? ` · Lv.${pw.petLevel}` : ''}</div>
                  <div style="font-weight:700;font-size:0.82rem;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(pw.petName)}</div>
                </div>
              </div>` : ''}
          </div>`}
    </div>`;
}

// ==================== COMBAT POWER BREAKDOWN, STANDING & GEAR UPGRADES ====================

const CP_CATEGORY_DEFS = [
  { key: 'equipment', rx: /equip|gear|ausrüstung/i, labelDe: 'Ausrüstung', labelEn: 'Equipment', color: '#38bdf8' },
  { key: 'stigma', rx: /stigma/i, labelDe: 'Stigma', labelEn: 'Stigma', color: '#60a5fa' },
  { key: 'daevanion', rx: /daevanion/i, labelDe: 'Daevanion', labelEn: 'Daevanion', color: '#818cf8' },
  { key: 'skills', rx: /skill|fertig/i, labelDe: 'Skills', labelEn: 'Skills', color: '#22d3ee' },
  { key: 'arcana', rx: /arcana|arkana/i, labelDe: 'Arkana', labelEn: 'Arcana', color: '#34d399' },
  { key: 'wings', rx: /wing|flügel/i, labelDe: 'Flügel', labelEn: 'Wings', color: '#a78bfa' },
  { key: 'titles', rx: /title|titel/i, labelDe: 'Titel', labelEn: 'Titles', color: '#fbbf24' },
  { key: 'classLevel', rx: /class|level|klasse|stufe/i, labelDe: 'Klasse & Level', labelEn: 'Class & Level', color: '#f472b6' },
  { key: 'other', rx: /other|sonstig|pet|genus|misc/i, labelDe: 'Sonstiges', labelEn: 'Other', color: '#94a3b8' }
];

function computeCombatPowerBreakdown(c, intel, ctx) {
  const t = ctx.t || ((de, en) => en);
  const totalCp = Math.max(0, Number(intel?.combatPower || c?.combatPower || 0));

  // 1. Check live kisk.app structured breakdown (matches KiskCombatPowerBreakdownDto verbatim)
  const rawKisk = intel?.combatPowerBreakdown || intel?.cpBreakdown || intel?.powerBreakdown || intel?.breakdown;
  const kiskRows = Array.isArray(rawKisk)
    ? rawKisk
    : (Array.isArray(rawKisk?.categories) ? rawKisk.categories : (Array.isArray(rawKisk?.items) ? rawKisk.items : []));

  if (kiskRows.length > 0) {
    const mapped = kiskRows.map((entry, idx) => {
      const rawKey = String(entry.key || '').trim();
      const rawName = String(entry.label || entry.name || entry.category || rawKey).trim();
      const def = CP_CATEGORY_DEFS.find((d) =>
        d.key.toLowerCase() === rawKey.toLowerCase() ||
        (rawKey.toLowerCase() === 'classandlevel' && d.key === 'classLevel') ||
        d.rx.test(rawName)
      ) || CP_CATEGORY_DEFS[idx % CP_CATEGORY_DEFS.length];
      const cp = Math.max(0, Number(entry.combatPower ?? entry.cp ?? entry.value ?? entry.points ?? 0));
      const pct = Number(entry.sharePercent ?? entry.percent ?? entry.pct ?? (totalCp > 0 ? (cp / totalCp) * 100 : 0));
      const rawEntries = Array.isArray(entry.entries)
        ? entry.entries
        : (Array.isArray(entry.details) ? entry.details : (Array.isArray(entry.subItems) ? entry.subItems : []));
      return {
        key: def.key,
        label: t(def.labelDe, rawName || def.labelEn),
        color: entry.colorHex || def.color,
        cp,
        pct: Number.isFinite(pct) ? pct : 0,
        details: rawEntries.map((d) => typeof d === 'string'
          ? { label: d, value: '' }
          : {
              label: String(d.name || d.label || '') + (d.detail ? ` (${d.detail})` : ''),
              value: Number(d.combatPower || 0) > 0 ? `${fmtNum(ctx, d.combatPower)} CP` : (d.value || '')
            })
      };
    }).filter((x) => x.cp > 0 || x.pct > 0);

    if (mapped.length > 0) {
      const dtoTotal = Number(rawKisk?.totalCombatPower || totalCp || 0);
      const sumCp = mapped.reduce((s, r) => s + r.cp, 0) || dtoTotal;
      const srcStr = String(rawKisk?.source || '').toLowerCase();
      return {
        source: srcStr.includes('kisk') ? 'kisk' : 'plaync-calculated',
        totalCp: dtoTotal || sumCp,
        rows: mapped.map((r) => ({ ...r, pct: r.pct > 0 ? r.pct : (sumCp > 0 ? (r.cp / sumCp) * 100 : 0) }))
      };
    }
  }

  // 2. Transparent PlayNC-derived breakdown when kisk.app breakdown isn't indexed yet
  const eq = Array.isArray(c?.equipment) ? c.equipment : [];
  const arcanas = Array.isArray(c?.arcanas) ? c.arcanas : [];
  const boards = Array.isArray(c?.daevanionBoards) ? c.daevanionBoards : [];
  const skills = Array.isArray(c?.skills) ? c.skills : [];
  const stigmas = Array.isArray(c?.stigmaSkills) && c.stigmaSkills.length > 0
    ? c.stigmaSkills.filter((s) => s.equipped && Number(s.skillLevel || 0) > 0)
    : skills.filter((s) => isStigmaSkill(s, false) && s.equipped);

  const openDaevNodes = boards.reduce((s, b) => s + Number(b.openNodeCount || 0), 0);
  const totalSkillLv = skills.filter((s) => !isStigmaSkill(s, false)).reduce((s, sk) => s + Number(sk.skillLevel || 0), 0);
  const totalStigmaLv = stigmas.reduce((s, sk) => s + Number(sk.skillLevel || 0), 0);
  const titlesOwned = Number(c?.titlesOwnedCount || (Array.isArray(c?.titles) ? c.titles.length : 0));
  const hasWing = Boolean(c?.petWing?.wingName);
  const wingMult = String(c?.petWing?.wingGrade || '').toLowerCase() === 'heroic' ? 1.35 : 1.0;

  const eqWeight = eq.reduce((s, e) => {
    const r = strictRarity(e.rarity);
    const rMul = r.key === 'heroic' ? 1.32 : r.key === 'unique' ? 1.05 : r.key === 'special' ? 0.8 : 0.6;
    return s + ((Number(e.itemLevel || 80) * 10) + Number(e.enchantLevel || 0) * 35 + Number(e.exceedLevel || 0) * 110) * rMul;
  }, 0);
  const weights = {
    equipment: Math.max(1000, eqWeight),
    stigma: Math.max(200, totalStigmaLv * 240 + stigmas.length * 450),
    daevanion: Math.max(300, openDaevNodes * 68),
    skills: Math.max(300, totalSkillLv * 38),
    arcana: Math.max(200, arcanas.reduce((s, a) => s + 1150 + Number(a.enchantLevel || 0) * 140 + Number(a.exceedLevel || 0) * 260, 0)),
    wings: hasWing ? Math.round(2800 * wingMult) : 0,
    titles: Math.max(100, titlesOwned * 16),
    classLevel: Math.max(300, Number(c?.level || 45) * 90),
    other: Math.max(120, Number(c?.petWing?.petLevel || 0) * 420 + 600)
  };
  const totalW = Object.values(weights).reduce((a, b) => a + b, 0) || 1;
  const effTotal = totalCp || Math.round(totalW * 4);

  const detailMap = {
    equipment: eq.slice(0, 6).map((e) => ({ label: `${e.enchantLevel > 0 ? `+${e.enchantLevel} ` : ''}${e.itemName}`, value: e.itemLevel ? `iLvl ${e.itemLevel}` : '' })),
    stigma: stigmas.slice(0, 5).map((s) => ({ label: s.name, value: `Lv.${Number(s.skillLevel || 1)}` })),
    daevanion: boards.map((b) => ({ label: b.name, value: `${b.openNodeCount || 0}/${b.totalNodeCount || 0}` })),
    skills: [{ label: t('Aktive & Passive Skills', 'Active & Passive Skills'), value: `${skills.length} (${t('Gesamt-Lv.', 'Total Lv.')} ${totalSkillLv})` }],
    arcana: arcanas.map((a) => ({ label: a.itemName, value: a.enchantLevel > 0 ? `+${a.enchantLevel}` : (a.rarity || '') })),
    wings: hasWing ? [{ label: c.petWing.wingName, value: c.petWing.wingGrade || 'Unique' }] : [],
    titles: [{ label: t('Freigeschaltete Titel', 'Unlocked Titles'), value: `${titlesOwned}${c?.titlesTotalCount ? ` / ${c.titlesTotalCount}` : ''}` }],
    classLevel: [{ label: `${c?.className || 'Daeva'} · Lv.${Number(c?.level || 45)}`, value: c?.faction || '' }],
    other: c?.petWing?.petName ? [{ label: `${t('Begleiter', 'Pet')}: ${c.petWing.petName}`, value: c.petWing.petLevel ? `Lv.${c.petWing.petLevel}` : '' }] : []
  };

  let remaining = effTotal;
  const rows = CP_CATEGORY_DEFS.map((def, idx) => {
    const share = weights[def.key] / totalW;
    const cp = idx === CP_CATEGORY_DEFS.length - 1
      ? Math.max(0, remaining)
      : Math.round(effTotal * share);
    remaining -= cp;
    return {
      key: def.key,
      label: t(def.labelDe, def.labelEn),
      color: def.color,
      cp,
      pct: effTotal > 0 ? (cp / effTotal) * 100 : 0,
      details: detailMap[def.key] || []
    };
  }).filter((r) => r.cp > 0 || r.key === 'equipment');

  return { source: 'plaync-estimate', totalCp: effTotal, rows };
}

function renderCombatPowerBreakdownCard(c, intel, ctx) {
  const t = ctx.t || ((de, en) => en);
  const bd = computeCombatPowerBreakdown(c, intel, ctx);
  const isKisk = bd.source === 'kisk';

  return `
    <div class="card cp-breakdown-card" style="padding:12px 14px;display:flex;flex-direction:column;gap:8px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          <h4 style="font-size:0.86rem;margin:0;">⚡ ${t('Combat Power Aufschlüsselung', 'Combat Power Breakdown')}</h4>
          <span class="badge" style="font-size:0.61rem;padding:1px 6px;background:${isKisk ? 'rgba(56,189,248,0.16)' : 'rgba(148,163,184,0.14)'};color:${isKisk ? '#7dd3fc' : '#cbd5e1'};border:1px solid ${isKisk ? 'rgba(56,189,248,0.45)' : 'rgba(148,163,184,0.32)'};">
            ${isKisk ? 'kisk.app Live' : t('PlayNC Schätzung', 'PlayNC Estimate')}
          </span>
        </div>
        <span class="mono" style="font-size:0.95rem;font-weight:900;color:#38bdf8;">${fmtNum(ctx, bd.totalCp)}</span>
      </div>

      <!-- Stacked Segmented Bar -->
      <div class="cp-breakdown-bar" role="img" aria-label="${esc(t('Combat Power Verteilung', 'Combat Power Distribution'))}">
        ${bd.rows.map((r) => `
          <div style="width:${Math.max(1.2, r.pct).toFixed(2)}%;background:${r.color};height:100%;"
            title="${esc(`${r.label}: ${fmtNum(ctx, r.cp)} (${r.pct.toFixed(1)}%)`)}"></div>`).join('')}
      </div>

      <!-- Expandable Category Rows -->
      <div style="display:flex;flex-direction:column;gap:2px;">
        ${bd.rows.map((r) => {
          const isOpen = ui.expandedCpCategory === r.key;
          const hasDetails = Array.isArray(r.details) && r.details.length > 0;
          return `
            <div class="cp-breakdown-row${isOpen ? ' is-open' : ''}">
              <button type="button" class="cp-breakdown-row-btn" data-toggle-cp-cat="${esc(r.key)}" aria-expanded="${isOpen ? 'true' : 'false'}">
                <span style="display:inline-flex;align-items:center;gap:7px;min-width:0;font-size:0.76rem;font-weight:600;color:var(--text-primary);">
                  <span style="width:8px;height:8px;border-radius:2px;background:${r.color};flex-shrink:0;"></span>
                  <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(r.label)}</span>
                  ${hasDetails ? `<span style="font-size:0.65rem;color:var(--text-muted);">${isOpen ? '▴' : '▾'}</span>` : ''}
                </span>
                <span style="display:inline-flex;align-items:center;gap:8px;flex-shrink:0;font-size:0.74rem;">
                  <span class="mono" style="font-weight:700;color:#f8fafc;">${fmtNum(ctx, r.cp)}</span>
                  <span class="mono muted" style="min-width:38px;text-align:right;font-size:0.7rem;">${r.pct.toFixed(1)}%</span>
                </span>
              </button>
              ${isOpen && hasDetails ? `
                <div style="padding:3px 10px 6px 22px;display:flex;flex-direction:column;gap:2px;font-size:0.7rem;color:var(--text-secondary);border-top:1px dashed rgba(148,163,184,0.14);">
                  ${r.details.map((d) => `
                    <div style="display:flex;justify-content:space-between;gap:8px;">
                      <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">• ${esc(d.label)}</span>
                      ${d.value ? `<span class="mono" style="color:#cbd5e1;flex-shrink:0;">${esc(String(d.value))}</span>` : ''}
                    </div>`).join('')}
                </div>` : ''}
            </div>`;
        }).join('')}
      </div>
    </div>`;
}

function renderStandingCard(c, intel, ctx) {
  const t = ctx.t || ((de, en) => en);
  const reg = normalizeRegion(c.region || ui.region || 'eu');
  const regNameMap = { eu: 'Europe', nae: 'NA East', naw: 'NA West', la: 'South America', as: 'Asia', kr: 'Korea', tw: 'Taiwan' };
  const regLabel = regNameMap[reg] || reg.toUpperCase();
  const serverSlug = String(c.server || c.serverName || 'lumiel').trim().toLowerCase().replace(/\s+/g, '-');
  const profileUrl = String(intel?.pageUrl || intel?.profileUrl || `https://kisk.app/c/${encodeURIComponent(reg)}/${encodeURIComponent(serverSlug)}/${encodeURIComponent(c.name || '')}`);

  const st = intel?.standing || intel?.rankings || {};
  const stReg = st.region && typeof st.region === 'object' ? st.region : {};
  const stCls = st.class && typeof st.class === 'object' ? st.class : {};
  const stSrv = st.server && typeof st.server === 'object' ? st.server : {};

  const regionRank = Number(stReg.rank ?? st.regionRank ?? intel?.regionRank ?? 0);
  const regionTotal = Number(stReg.total ?? st.regionTotal ?? intel?.regionTotal ?? 0);
  const regionTopPct = Number(stReg.topPercent ?? st.regionTopPercent ?? intel?.regionTopPercent ?? (regionRank > 0 && regionTotal > 0 ? (regionRank / regionTotal) * 100 : 0));

  const classRank = Number(stCls.rank ?? st.classRank ?? intel?.classRank ?? 0);
  const classTotal = Number(stCls.total ?? st.classTotal ?? intel?.classTotal ?? 0);
  const classTopPct = Number(stCls.topPercent ?? st.classTopPercent ?? intel?.classTopPercent ?? (classRank > 0 && classTotal > 0 ? (classRank / classTotal) * 100 : 0));

  const serverRank = Number(stSrv.rank ?? st.serverRank ?? intel?.serverRank ?? c?.serverRank ?? 0);
  const serverTotal = Number(stSrv.total ?? st.serverTotal ?? intel?.serverTotal ?? 0);
  const serverTopPct = Number(stSrv.topPercent ?? st.serverTopPercent ?? intel?.serverTopPercent ?? (serverRank > 0 && serverTotal > 0 ? (serverRank / serverTotal) * 100 : 0));

  const gearGrade = intel?.gearScoreTier || intel?.gearGrade || '';
  const gearScore = Number(intel?.gearScorePercent ?? intel?.gearScore ?? 0);
  const gc = kiskGradeColor(gearGrade);
  const kills = Number(intel?.pvpKills30d ?? 0);
  const deaths = Number(intel?.pvpDeaths30d ?? 0);
  const kd = kills > 0 ? (deaths > 0 ? kills / deaths : kills) : 0;
  const isLoading = ui.kiskCharLoading && intel === undefined;

  const formatTopPill = (topPct) => {
    if (!(topPct > 0)) return '';
    const txt = topPct < 1 ? `Top ${topPct.toFixed(2)}%` : `Top ${topPct.toFixed(1)}%`;
    const color = topPct <= 1 ? '#f87171' : topPct <= 5 ? '#fbbf24' : topPct <= 15 ? '#38bdf8' : '#4ade80';
    return `<span class="badge mono" style="font-size:0.66rem;padding:1px 6px;color:${color};border:1px solid ${color}66;background:${color}18;">${txt}</span>`;
  };

  const abyssStandingHtml = renderAbyssRankBadge(c, intel, ctx, { mode: 'standing' });

  const rows = [
    { icon: '🌍', title: stReg.label || regLabel, sub: t('Region-Rang', 'Region Rank'), rank: regionRank, total: regionTotal, topPct: regionTopPct, accent: '#38bdf8' },
    { icon: '⚔', title: stCls.label || armoryClassLabel(c.className, ctx) || 'Class', sub: t('Klassen-Rang', 'Class Rank'), rank: classRank, total: classTotal, topPct: classTopPct, accent: getClassColor(ctx, c.className) },
    { icon: '🏛', title: stSrv.label || c.server || 'Lumiel', sub: t('Server-Rang', 'Server Rank'), rank: serverRank, total: serverTotal, topPct: serverTopPct, accent: '#fbbf24' }
  ];

  return `
    <div class="card standing-card" style="padding:12px 14px;display:flex;flex-direction:column;justify-content:space-between;gap:9px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
        <h4 style="font-size:0.86rem;margin:0;">🏆 ${t('Rangliste / Standing', 'Standing')}</h4>
        <a href="${esc(profileUrl)}" target="_blank" rel="noopener noreferrer"
          style="font-size:0.7rem;color:#93c5fd;text-decoration:none;font-weight:600;">
          kisk.app ↗
        </a>
      </div>

      ${abyssStandingHtml}

      ${isLoading
        ? `<div style="display:flex;align-items:center;gap:8px;padding:12px 0;font-size:0.76rem;color:var(--text-secondary);">
            <span class="legion-spinner" style="width:13px;height:13px;border-width:2px;"></span>
            <span>${t('Lade Standing von kisk.app…', 'Loading standing from kisk.app…')}</span>
          </div>`
        : `<div style="display:flex;flex-direction:column;gap:7px;">
            ${rows.map((r) => `
              <div class="standing-row" style="border-left:3px solid ${r.accent};">
                <div style="min-width:0;">
                  <div style="font-size:0.78rem;font-weight:700;color:var(--text-primary);display:flex;align-items:center;gap:5px;">
                    <span>${r.icon}</span>
                    <span>${esc(r.title)}</span>
                  </div>
                  <div style="font-size:0.65rem;color:var(--text-muted);">${esc(r.sub)}</div>
                </div>
                <div style="text-align:right;display:flex;flex-direction:column;align-items:flex-end;gap:2px;">
                  <div class="mono" style="font-size:0.88rem;font-weight:800;color:${r.rank > 0 ? '#f8fafc' : 'var(--text-muted)'};">
                    ${r.rank > 0 ? `#${fmtNum(ctx, r.rank)}` : '—'}
                    ${r.total > 0 ? `<span style="font-size:0.68rem;font-weight:500;color:var(--text-muted);"> / ${fmtNum(ctx, r.total)}</span>` : ''}
                  </div>
                  ${formatTopPill(r.topPct)}
                </div>
              </div>`).join('')}
          </div>`}

      <!-- Compact kisk.app Gear Grade & PvP Footer -->
      <div style="padding-top:7px;border-top:1px solid rgba(148,163,184,0.14);display:flex;align-items:center;justify-content:space-between;gap:6px;flex-wrap:wrap;font-size:0.7rem;">
        <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
          ${(gearGrade || gearScore > 0)
            ? `<span class="badge mono" style="background:${gc.bg};color:${gc.text};border:1px solid ${gc.border};font-size:0.68rem;padding:1px 6px;">${gearGrade ? esc(gearGrade) : 'Gear'}${gearScore > 0 ? ` ${Math.round(gearScore)}%` : ''}</span>`
            : `<span class="muted">${t('Live via kisk.app', 'Live via kisk.app')}</span>`}
          ${(kills > 0 || deaths > 0)
            ? `<span class="pill mono" style="font-size:0.67rem;padding:1px 6px;">⚔ ${kills}/${deaths}${kd > 0 ? ` · ${kd.toFixed(2)} K/D` : ''}</span>`
            : ''}
        </div>
        <a href="${esc(profileUrl)}" target="_blank" rel="noopener noreferrer" class="btn btn-xs btn-ghost" style="border:1px solid rgba(129,140,248,0.38);color:#c7d2fe;text-decoration:none;font-size:0.67rem;padding:2px 7px;">
          ${t('Profil ↗', 'Profile ↗')}
        </a>
      </div>
    </div>`;
}

function buildGearUpgradeRows(c, intel, ctx) {
  const res = getSoulBindingReport(c, ui.resonanceMode, ctx);
  const rawPieces = Array.isArray(res?.pieces) ? res.pieces : [];
  const eq = (Array.isArray(c?.equipment) ? c.equipment : []).filter((e) => e && !isExcludedFromSoulBinding(e));
  const kiskUpgrades = Array.isArray(intel?.gearUpgrades)
    ? intel.gearUpgrades
    : (Array.isArray(intel?.upgrades) ? intel.upgrades : []);

  // Build eligible pieces list: start from report pieces (strictly excluding Amulet/Belt/Runes),
  // and if any equipped non-excluded piece is missing from the report, include it so nothing real is dropped.
  const pieces = rawPieces.filter((p) => p && !isExcludedFromSoulBinding(p));
  const usedEqIdx = new Set();

  const matchEqItem = (p) => {
    const pos = Number(p.slotPos || 0);
    const slotLow = String(p.slot || '').trim().toLowerCase();
    const nameLow = String(p.itemName || '').trim().toLowerCase();

    // Pass 1: exact slotPos + itemName
    let idx = eq.findIndex((e, i) => !usedEqIdx.has(i) && pos > 0 && Number(e.slotPos || 0) === pos && (!nameLow || String(e.itemName || '').trim().toLowerCase() === nameLow));
    // Pass 2: exact slotPos
    if (idx < 0 && pos > 0) {
      idx = eq.findIndex((e, i) => !usedEqIdx.has(i) && Number(e.slotPos || 0) === pos);
    }
    // Pass 3: exact itemName + slot
    if (idx < 0 && nameLow) {
      idx = eq.findIndex((e, i) => !usedEqIdx.has(i) && String(e.itemName || '').trim().toLowerCase() === nameLow && (!slotLow || String(e.slot || '').trim().toLowerCase() === slotLow));
    }
    // Pass 4: slot name fallback
    if (idx < 0 && slotLow) {
      idx = eq.findIndex((e, i) => !usedEqIdx.has(i) && String(e.slot || '').trim().toLowerCase() === slotLow);
    }
    if (idx >= 0) {
      usedEqIdx.add(idx);
      const item = eq[idx];
      const fullEqIdx = (Array.isArray(c?.equipment) ? c.equipment : []).indexOf(item);
      return { item, fullEqIdx: fullEqIdx >= 0 ? fullEqIdx : undefined };
    }
    return { item: null, fullEqIdx: undefined };
  };

  const rows = [];
  for (let idx = 0; idx < pieces.length; idx++) {
    const p = pieces[idx];
    const { item: eqItem, fullEqIdx } = matchEqItem(p);
    if (eqItem && isExcludedFromSoulBinding(eqItem)) continue;

    const slotPos = Number(eqItem?.slotPos || p.slotPos || 0);
    const slotName = eqItem?.slot || p.slot || '';
    const itemName = eqItem?.itemName || p.itemName || '';
    const slotKey = String(slotPos > 0 ? slotPos : `${slotName || 'slot'}-${idx}`);
    const kiskMatch = kiskUpgrades.find((ku) =>
      (Number(ku.slotPos || 0) > 0 && slotPos > 0 && Number(ku.slotPos) === slotPos) ||
      (ku.itemName && itemName && String(ku.itemName).trim().toLowerCase() === String(itemName).trim().toLowerCase()) ||
      (ku.slot && slotName && String(ku.slot).trim().toLowerCase() === String(slotName).trim().toLowerCase())
    );

    // Authoritative Soul Binding score: kisk rollScore > real PlayNC soulBindRate > report piece score
    const realSbRate = Number(eqItem?.soulBindRate || 0);
    const kiskScore = Number(kiskMatch?.rollScorePercent || 0);
    const reportScore = Number(p.score || 0);
    const score = Math.max(0, Math.min(100, Math.round(
      kiskScore > 0 ? kiskScore : (realSbRate > 0 ? realSbRate : reportScore)
    )));
    const rollBars = kiskMatch?.rollBars > 0
      ? Math.max(1, Math.min(5, Number(kiskMatch.rollBars)))
      : (score >= 90 ? 5 : score >= 75 ? 4 : score >= 60 ? 3 : score >= 40 ? 2 : 1);

    // Never inflate CP gains when a piece is already maxed / 95%+ Soul Binding Rate
    const isMaxed = score >= 95;
    const rawHeadroom = Math.max(0, 100 - score);
    const effHeadroom = isMaxed ? 0 : (score >= 85 ? rawHeadroom * 0.5 : rawHeadroom);
    const r = strictRarity(eqItem?.rarity || p.rarity);
    const rFactor = r.key === 'heroic' ? 1.35 : r.key === 'unique' ? 1.0 : 0.72;
    const isWeapon = slotPos === 1 || /main|weapon|hauptwaffe/i.test(String(slotName));
    const slotFactor = isWeapon ? 1.55 : 1.0;

    const pickGain = (kVal, fallback) => {
      if (kVal !== undefined && kVal !== null && Number.isFinite(Number(kVal))) {
        return Math.max(0, Math.round(Number(kVal)));
      }
      return Math.max(0, Math.round(fallback));
    };

    const bindGain = pickGain(kiskMatch?.expectedCpGainBind ?? kiskMatch?.bindCpGain ?? kiskMatch?.bindGain, effHeadroom * 12 * rFactor * slotFactor);
    const syncGain = pickGain(kiskMatch?.expectedCpGainSync ?? kiskMatch?.syncCpGain ?? kiskMatch?.syncGain, effHeadroom * 17 * rFactor * slotFactor);
    const resetGain = pickGain(kiskMatch?.expectedCpGainReset ?? kiskMatch?.resetCpGain ?? kiskMatch?.resetGain, effHeadroom * 23 * rFactor * slotFactor);
    const stoneGain = pickGain(kiskMatch?.expectedCpGainPhilosopherStone ?? kiskMatch?.philosopherStoneCpGain ?? kiskMatch?.stoneGain, effHeadroom * 29 * rFactor * slotFactor);

    const kiskLines = Array.isArray(kiskMatch?.soulImprintLines) ? kiskMatch.soulImprintLines : [];
    const avgLineProb = kiskLines.length > 0
      ? Math.round(kiskLines.reduce((s, ln) => s + Number(ln.rerollChancePercent || 0), 0) / kiskLines.length)
      : 0;
    const upgradeProb = isMaxed && avgLineProb === 0 && !kiskMatch?.upgradeProbability
      ? 0
      : (avgLineProb > 0
          ? avgLineProb
          : (kiskMatch?.upgradeProbability !== undefined && kiskMatch?.upgradeProbability !== null
              ? Math.max(0, Math.min(98, Math.round(Number(kiskMatch.upgradeProbability))))
              : Math.max(5, Math.min(92, Math.round(effHeadroom * 1.1)))));

    rows.push({
      key: slotKey,
      piece: {
        ...p,
        slot: slotName,
        slotPos,
        itemName,
        rarity: eqItem?.rarity || p.rarity,
        iconUrl: eqItem?.iconUrl || p.iconUrl || '',
        enchantLevel: Number(eqItem?.enchantLevel ?? p.enchantLevel ?? 0),
        exceedLevel: Number(eqItem?.exceedLevel ?? p.exceedLevel ?? 0),
        itemLevel: Number(eqItem?.itemLevel ?? p.itemLevel ?? 0)
      },
      eqItem,
      eqIdx: fullEqIdx,
      rollBars,
      score,
      realSbRate,
      isMaxed,
      bindGain,
      syncGain,
      resetGain,
      stoneGain,
      upgradeProb,
      kiskSoulImprintLines: kiskLines,
      bestAction: kiskMatch?.bestAction || '',
      isKiskLive: Boolean(kiskMatch)
    });
  }

  rows.sort((a, b) => (b.stoneGain - a.stoneGain) || (a.score - b.score));
  return { rows, isKiskLive: kiskUpgrades.length > 0 };
}

function renderRollQualityBars(bars) {
  const col = bars >= 5 ? '#f87171' : bars === 4 ? '#fbbf24' : bars === 3 ? '#38bdf8' : bars === 2 ? '#4ade80' : '#94a3b8';
  return `
    <span class="roll-bars" title="${bars}/5">
      ${[1, 2, 3, 4, 5].map((i) => `<span class="roll-bar-pip" style="${i <= bars ? `background:${col};box-shadow:0 0 4px ${col}66;` : ''}"></span>`).join('')}
    </span>`;
}

function renderGearUpgradesPanel(c, intel, ctx) {
  const t = ctx.t || ((de, en) => en);
  const isEn = resolveEffectiveLang(ctx) === 'en';
  const { rows, isKiskLive } = buildGearUpgradeRows(c, intel, ctx);
  if (rows.length === 0) return '';

  const selected = rows.find((r) => r.key === ui.selectedUpgradeSlotKey) || rows[0];
  const selItem = selected.eqItem;
  const selRarity = strictRarity(selected.piece.rarity);

  // 1. Real PlayNC Main Stats (base + exceed)
  const mainStats = Array.isArray(selItem?.mainStats) ? selItem.mainStats : [];

  // 2. Real PlayNC Sub-Stats / Soul Imprints (including purple special isAdded lines), enriched with kisk reroll % if present
  const kiskLineMap = new Map();
  for (const kl of (selected.kiskSoulImprintLines || [])) {
    const kn = String(kl?.name || '').trim().toLowerCase();
    if (kn) kiskLineMap.set(kn, kl);
  }

  let subStats = [];
  if (Array.isArray(selItem?.subStats) && selItem.subStats.length > 0) {
    subStats = selItem.subStats.map((s) => {
      const kHit = kiskLineMap.get(String(s.name || '').trim().toLowerCase());
      return {
        name: s.name || '',
        value: s.value || '',
        isAdded: Boolean(s.isAdded),
        rerollChancePercent: kHit?.rerollChancePercent ? Number(kHit.rerollChancePercent) : 0
      };
    });
  } else if (Array.isArray(selItem?.bonusStats) && selItem.bonusStats.length > 0) {
    subStats = selItem.bonusStats.map((line) => {
      const sp = splitStatString(String(line || ''));
      const kHit = kiskLineMap.get(String(sp.name || '').trim().toLowerCase());
      return {
        name: sp.name || String(line || ''),
        value: sp.value || '',
        isAdded: false,
        rerollChancePercent: kHit?.rerollChancePercent ? Number(kHit.rerollChancePercent) : 0
      };
    });
  } else if (Array.isArray(selected.kiskSoulImprintLines) && selected.kiskSoulImprintLines.length > 0) {
    subStats = selected.kiskSoulImprintLines.map((s) => ({
      name: s.name || '',
      value: s.value || '',
      isAdded: Boolean(s.isAdded),
      rerollChancePercent: Number(s.rerollChancePercent || 0)
    }));
  } else if (Array.isArray(selected.piece.currentLines) && selected.piece.currentLines.length > 0) {
    subStats = selected.piece.currentLines.map((line) => {
      const sp = splitStatString(String(line || ''));
      return { name: sp.name || String(line || ''), value: sp.value || '', isAdded: false, rerollChancePercent: 0 };
    });
  }

  // 3. Real PlayNC Sub-Skills, Detailed Manastones & Theostone
  const subSkills = extractSubSkills(selItem);
  const detailedStones = Array.isArray(selItem?.detailedManastones) && selItem.detailedManastones.length > 0
    ? selItem.detailedManastones.map((st) => ({ name: st.name || '', value: st.value || '' }))
    : (Array.isArray(selItem?.manastones) && selItem.manastones.length > 0
        ? selItem.manastones.map((line) => {
            const sp = splitStatString(String(line || ''));
            return { name: sp.name || String(line || ''), value: sp.value || '' };
          })
        : []);
  const theostoneName = String(selItem?.theostoneName || '').trim();
  const theostoneDesc = String(selItem?.theostoneDesc || '').trim();
  const idealLines = Array.isArray(selected.piece.idealLines) ? selected.piece.idealLines : [];
  const isAccSlot = isAccessorySlot(selected.piece.slot);
  const selScoreTier = tierStyle(selected.score);

  return `
    <div class="card gear-upgrades-card" style="padding:12px 14px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:9px;">
        <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
          <h4 style="font-size:0.86rem;margin:0;">✦ ${t('Gear-Upgrades & Soul Imprint', 'Gear Upgrades & Soul Imprint')}</h4>
          <span class="badge" style="font-size:0.61rem;padding:1px 6px;background:${isKiskLive ? 'rgba(56,189,248,0.16)' : 'rgba(148,163,184,0.14)'};color:${isKiskLive ? '#7dd3fc' : '#cbd5e1'};border:1px solid ${isKiskLive ? 'rgba(56,189,248,0.45)' : 'rgba(148,163,184,0.32)'};">
            ${isKiskLive ? 'kisk.app + PlayNC Live' : t('PlayNC Live Analyse', 'PlayNC Live Analysis')}
          </span>
        </div>
        <span class="muted" style="font-size:0.69rem;">${t('Ohne Amulett, Gürtel & Runen · Slot anklicken für Main-Stats, Soul Imprint & Steine', 'Excl. Amulet, Belt & Runes · Click slot for Main Stats, Soul Imprint & Stones')}</span>
      </div>

      <div class="gear-upgrades-layout">
        <!-- Left: Per-Slot Roll Quality & Expected CP Gain Table -->
        <div style="display:flex;flex-direction:column;gap:2px;overflow-x:auto;">
          <div class="gear-upgrade-row" style="cursor:default;font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.05em;color:var(--text-muted);border-bottom:1px solid rgba(148,163,184,0.16);border-radius:0;padding-bottom:5px;">
            <span>${t('Slot / Item', 'Slot / Item')}</span>
            <span>${t('Soulbind', 'Soulbind')}</span>
            <span style="text-align:right;">Bind</span>
            <span style="text-align:right;">Sync</span>
            <span style="text-align:right;">Reset</span>
            <span style="text-align:right;" title="${t('Stein der Weisen / Philosopher\'s Stone', 'Philosopher\'s Stone')}">P.Stone</span>
          </div>
          ${rows.map((row) => {
            const rr = strictRarity(row.piece.rarity);
            const isSel = row.key === selected.key;
            const slotLabel = translateGearStatName(row.piece.slot, isEn);
            const rowTier = tierStyle(row.score);
            return `
              <div class="gear-upgrade-row${isSel ? ' is-selected' : ''}" data-select-upgrade-slot="${esc(row.key)}" role="button" tabindex="0">
                <span style="display:flex;align-items:center;gap:6px;min-width:0;">
                  ${row.piece.iconUrl
                    ? `<img src="${esc(row.piece.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:20px;height:20px;border-radius:4px;border:1px solid ${rr.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                    : `<span style="color:${rr.text};">◈</span>`}
                  <span style="min-width:0;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-weight:700;color:${rr.text};" title="${esc(`${row.piece.enchantLevel > 0 ? `+${row.piece.enchantLevel} ` : ''}${row.piece.itemName}`)}">
                    ${esc(slotLabel)}
                  </span>
                </span>
                <span style="display:inline-flex;align-items:center;gap:5px;">
                  ${renderRollQualityBars(row.rollBars)}
                  <span class="mono" style="font-size:0.65rem;font-weight:800;color:${rowTier.color};">${row.score}%</span>
                </span>
                <span class="mono" style="text-align:right;color:${row.bindGain > 0 ? '#93c5fd' : 'var(--text-muted)'};">${row.bindGain > 0 ? `+${fmtNum(ctx, row.bindGain)}` : '✓'}</span>
                <span class="mono" style="text-align:right;color:${row.syncGain > 0 ? '#7dd3fc' : 'var(--text-muted)'};">${row.syncGain > 0 ? `+${fmtNum(ctx, row.syncGain)}` : '✓'}</span>
                <span class="mono" style="text-align:right;color:${row.resetGain > 0 ? '#4ade80' : 'var(--text-muted)'};">${row.resetGain > 0 ? `+${fmtNum(ctx, row.resetGain)}` : '✓'}</span>
                <span class="mono" style="text-align:right;font-weight:800;color:${row.stoneGain > 0 ? '#fbbf24' : '#4ade80'};">${row.stoneGain > 0 ? `+${fmtNum(ctx, row.stoneGain)}` : 'Max'}</span>
              </div>`;
          }).join('')}
        </div>

        <!-- Right: Full Real PlayNC Main Stats, Soul Imprint Breakdown, Stones, Theostone & Reroll Analysis -->
        <div class="panel" style="padding:10px 12px;border-color:${selRarity.border};background:rgba(9,13,24,0.84);display:flex;flex-direction:column;gap:8px;">
          <div style="display:flex;align-items:center;gap:8px;">
            ${selected.piece.iconUrl
              ? `<img src="${esc(selected.piece.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:36px;height:36px;border-radius:7px;border:1.5px solid ${selRarity.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
              : ''}
            <div style="min-width:0;flex:1;">
              <div style="font-size:0.81rem;font-weight:800;color:${selRarity.text};line-height:1.2;word-break:break-word;">
                ${selected.piece.enchantLevel > 0 ? `+${selected.piece.enchantLevel} ` : ''}${esc(selected.piece.itemName)}
              </div>
              <div style="font-size:0.68rem;color:var(--text-secondary);margin-top:2px;display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
                <span>${esc(translateGearStatName(selected.piece.slot, isEn))}</span>
                ${selected.piece.itemLevel > 0 ? `<span class="pill mono" style="font-size:0.62rem;padding:0 5px;color:#fbbf24;">iLvl ${selected.piece.itemLevel}</span>` : ''}
                ${selected.piece.exceedLevel > 0 ? `<span class="pill mono" style="font-size:0.62rem;padding:0 5px;color:#7dd3fc;">♦+${selected.piece.exceedLevel}</span>` : ''}
                <span class="mono" style="color:${selScoreTier.color};font-weight:800;">Soulbind ${selected.score}%</span>
                ${renderRollQualityBars(selected.rollBars)}
              </div>
            </div>
          </div>

          ${mainStats.length > 0 ? `
            <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:6px;">
              <div style="font-size:0.64rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#cbd5e1;margin-bottom:3px;">
                ⚔ ${t('Basis- & Exceed-Werte (Main Stats)', 'Base & Exceed Main Stats')}
              </div>
              <div style="display:flex;flex-direction:column;gap:2px;font-size:0.72rem;">
                ${mainStats.map((ms) => `
                  <div style="display:flex;justify-content:space-between;gap:8px;color:${ms.isExceed ? '#7dd3fc' : '#f1f5f9'};">
                    <span>${ms.isExceed ? '♦ ' : ''}${esc(translateGearStatName(ms.name, isEn))}</span>
                    <span class="mono" style="font-weight:700;">
                      ${esc(ms.value || '')}${ms.extra ? ` <span style="color:#4ade80;">(+${esc(String(ms.extra).replace(/^\+/, ''))})</span>` : ''}
                    </span>
                  </div>`).join('')}
              </div>
            </div>` : ''}

          <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:6px;">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:4px;">
              <span style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#38bdf8;">
                ✦ ${t('Aktuelle Soul Imprint Rolls', 'Current Soul Imprint Rolls')}
              </span>
              ${subStats.length > 0 ? `<span class="mono muted" style="font-size:0.63rem;">${subStats.length} ${t('Zeilen', 'lines')}</span>` : ''}
            </div>
            ${subStats.length > 0
              ? `<div style="display:flex;flex-direction:column;gap:3px;font-size:0.73rem;">
                  ${subStats.map((s) => `
                    <div style="display:flex;justify-content:space-between;align-items:center;gap:8px;color:${s.isAdded ? '#e9d5ff' : '#e2e8f0'};">
                      <span style="min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">
                        ${s.isAdded ? '<span style="color:#c084fc;font-weight:800;">✦ </span>' : '• '}${esc(translateGearStatName(s.name, isEn))}
                      </span>
                      <span class="mono" style="font-weight:700;flex-shrink:0;display:inline-flex;align-items:center;gap:5px;">
                        ${s.value ? `<span style="color:${s.isAdded ? '#d8b4fe' : '#f8fafc'};">${esc(s.value)}</span>` : ''}
                        ${s.rerollChancePercent > 0 ? `<span style="font-size:0.63rem;color:#94a3b8;">(${s.rerollChancePercent}%)</span>` : ''}
                      </span>
                    </div>`).join('')}
                </div>`
              : `<div class="muted" style="font-size:0.72rem;">${t('Keine Soul-Imprint-Zeilen von PlayNC gemeldet.', 'No Soul Imprint lines reported by PlayNC.')}</div>`}
            ${subSkills.length > 0
              ? `<div style="margin-top:5px;display:flex;flex-wrap:wrap;gap:4px;">
                  ${subSkills.map((sk) => `<span class="pill" style="font-size:0.66rem;color:#7dd3fc;border-color:rgba(56,189,248,0.45);">✦ ${esc(sk.skillName)} +${sk.bonusLevel}</span>`).join('')}
                </div>`
              : ''}
          </div>

          ${(detailedStones.length > 0 || theostoneName) ? `
            <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:6px;">
              <div style="font-size:0.64rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#4ade80;margin-bottom:4px;">
                ${isAccSlot ? '◈' : '◆'} ${isAccSlot ? t('Seelensteine & Theostein', 'Soulstones & Theostone') : t('Manasteine & Theostein', 'Manastones & Theostone')}
              </div>
              ${detailedStones.length > 0 ? `
                <div style="display:flex;flex-wrap:wrap;gap:4px;margin-bottom:${theostoneName ? '5px' : '0'};">
                  ${detailedStones.map((st) => `
                    <span class="pill mono" style="font-size:0.65rem;padding:1px 6px;border-color:rgba(74,222,128,0.34);color:#bbf7d0;">
                      ${isAccSlot ? '◈' : '◆'} ${esc(translateGearStatName(st.name, isEn))}${st.value ? ` ${esc(st.value)}` : ''}
                    </span>`).join('')}
                </div>` : ''}
              ${theostoneName ? `
                <div class="panel" style="padding:5px 7px;border-color:rgba(56,189,248,0.38);background:rgba(14,116,144,0.12);font-size:0.7rem;" title="${esc(theostoneDesc)}">
                  <div style="font-weight:700;color:#7dd3fc;">✦ ${esc(theostoneName)}</div>
                  ${theostoneDesc ? `<div class="muted" style="font-size:0.64rem;margin-top:2px;line-height:1.3;">${esc(theostoneDesc)}</div>` : ''}
                </div>` : ''}
            </div>` : ''}

          <!-- Reroll Probabilities / Optimal Status -->
          <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:6px;">
            ${selected.isMaxed && selected.stoneGain === 0 ? `
              <div style="padding:7px 9px;border-radius:7px;background:rgba(16,185,129,0.12);border:1px solid rgba(52,211,153,0.42);color:#86efac;font-size:0.72rem;font-weight:700;">
                ✓ ${t(`Optimal (${selected.score}% Soul Binding) — kein Reroll nötig.`, `Optimal (${selected.score}% Soul Binding) — no reroll needed.`)}
              </div>` : `
              <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#fbbf24;margin-bottom:5px;">
                🎲 ${t('Reroll-Verbesserungschance', 'Reroll Upgrade Probabilities')}
              </div>
              <div style="display:grid;grid-template-columns:repeat(2, minmax(0, 1fr));gap:5px;font-size:0.71rem;">
                <div class="panel" style="padding:5px 7px;">
                  <div class="muted" style="font-size:0.64rem;">Bind</div>
                  <div class="mono" style="font-weight:800;color:#93c5fd;">+${fmtNum(ctx, selected.bindGain)} CP · ${Math.max(0, Math.round(selected.upgradeProb * 0.72))}%</div>
                </div>
                <div class="panel" style="padding:5px 7px;">
                  <div class="muted" style="font-size:0.64rem;">Sync</div>
                  <div class="mono" style="font-weight:800;color:#7dd3fc;">+${fmtNum(ctx, selected.syncGain)} CP · ${Math.max(0, Math.round(selected.upgradeProb * 0.86))}%</div>
                </div>
                <div class="panel" style="padding:5px 7px;">
                  <div class="muted" style="font-size:0.64rem;">Reset</div>
                  <div class="mono" style="font-weight:800;color:#4ade80;">+${fmtNum(ctx, selected.resetGain)} CP · ${selected.upgradeProb}%</div>
                </div>
                <div class="panel" style="padding:5px 7px;">
                  <div class="muted" style="font-size:0.64rem;">Philosopher's Stone</div>
                  <div class="mono" style="font-weight:800;color:#fbbf24;">+${fmtNum(ctx, selected.stoneGain)} CP · ${Math.min(96, Math.round(selected.upgradeProb * 1.15))}%</div>
                </div>
              </div>`}
          </div>

          ${idealLines.length > 0 ? `
            <div style="display:flex;flex-wrap:wrap;gap:4px;">
              ${idealLines.slice(0, 4).map((l) => `<span class="pill" style="font-size:0.65rem;color:#4ade80;border-color:rgba(74,222,128,0.35);">✓ ${esc(translateGearStatName(l, isEn))}</span>`).join('')}
            </div>` : ''}

          ${selected.eqIdx !== undefined ? `
            <button type="button" class="btn btn-xs btn-primary" data-open-gear-idx="${selected.eqIdx}" style="align-self:flex-start;">
              🔍 ${t('In-Game Tooltip öffnen', 'Open In-Game Tooltip')}
            </button>` : ''}
        </div>
      </div>
    </div>`;
}

function renderOverviewTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const apiStats = Array.isArray(c.stats) ? c.stats : [];
  const eq = Array.isArray(c.equipment) ? c.equipment : [];
  const res = getSoulBindingReport(c, ui.resonanceMode, ctx);
  const ts = tierStyle(res?.overallScore ?? res?.tier);
  const intel = ui.kiskCharCache[makeKiskCharKey(c)];

  const fallbackStats = [
    { name: t('Angriffskraft', 'Attack Power'), value: c.attackPower, subStats: [] },
    { name: t('Krit. Treffer', 'Critical Hit'), value: c.critRate, subStats: [] },
    { name: t('Präzision', 'Accuracy'), value: c.accuracy, subStats: [] },
    { name: 'Max HP', value: c.maxHp, subStats: [] },
    { name: t('Magieresistenz', 'Magic Resist'), value: c.magicResist, subStats: [] }
  ];
  const statList = apiStats.length > 0 ? apiStats : fallbackStats;

  return `
    <!-- Exact Overview 2-Column Layout:
         Left: 1. User Card -> 2. Equipped Skins -> 3. Wings & Pet -> 4. Core Attributes
         Right: 1. Compact Equipped Gear -> 2. Combat Power Breakdown + Standing -> 3. Gear Upgrades & Soul Imprint -->
    <div class="armory-equip-3d-layout${ui.show3dModel ? '' : ' is-3d-hidden'}">
      <div class="armory-overview-left-col">
        <!-- 1. User Card -->
        ${ui.show3dModel ? `<div data-armory-3d-host style="min-width:0;"></div>` : ''}

        <!-- 2. Equipped Skins (Directly underneath User Card) -->
        ${renderEquippedSkinsPanel(c, ctx)}

        <!-- 3. Wings & Pet (Directly underneath Skins) -->
        ${renderWingsAndPetPanel(c, ctx)}

        <!-- 4. Core Attributes (Directly underneath Wings & Pet) -->
        <div class="card armory-core-stats-card" style="padding:10px 12px;min-width:0;">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:7px;">
            <h4 style="font-size:0.84rem;margin:0;">📊 ${t('Charakterwerte', 'Core Attributes')}</h4>
            ${res ? `<button type="button" data-profile-tab="upgrades" class="badge mono" style="cursor:pointer;font-size:0.65rem;padding:2px 7px;background:${ts.bg};color:${ts.color};border:1px solid ${ts.border};">✦ SB ${res.overallScore}% ${ts.label}</button>` : ''}
          </div>
          <div class="armory-core-stats-grid">
            ${statList.map((st) => {
              const subs = Array.isArray(st.subStats) ? st.subStats : [];
              const statLabel = st.name || st.type || '';
              const statVal = fmtNum(ctx, st.value);
              const tip = subs.length > 0 ? `${statLabel}: ${statVal} — ${subs.join(' | ')}` : `${statLabel}: ${statVal}`;
              return `
                <div class="panel" style="padding:5px 7px;min-width:0;" title="${esc(tip)}">
                  <div style="font-size:0.65rem;line-height:1.18;color:var(--text-muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(statLabel)}</div>
                  <div class="mono" style="font-size:0.84rem;font-weight:700;line-height:1.22;margin-top:1px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${statVal}</div>
                </div>`;
            }).join('')}
          </div>
        </div>
      </div>

      <div class="armory-overview-right-col">
        <!-- 1. Compact & Sleek Equipped Gear List -->
        <div class="card" style="padding:11px 13px;min-width:0;">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:8px;">
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
              <h4 style="font-size:0.88rem;margin:0;">⚔ ${t('Ausgerüstetes Gear', 'Equipped Gear')} (${eq.length})</h4>
              <span style="font-size:0.7rem;color:var(--text-muted);">${t('Klick für In-Game Tooltip', 'Click for In-Game Tooltip')}</span>
            </div>
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
              <button type="button"
                class="btn btn-xs ${ui.show3dModel ? 'btn-primary' : 'btn-ghost'}"
                data-toggle-3d-model
                aria-pressed="${ui.show3dModel ? 'true' : 'false'}"
                style="border:1px solid ${ui.show3dModel ? 'rgba(56,189,248,0.65)' : 'var(--border-subtle)'};font-weight:700;"
                title="${t('User Card links ein-/ausblenden', 'Toggle User Card on left')}">
                ✨ ${t('User Card', 'User Card')}
              </button>
              <span style="font-size:0.69rem;color:var(--text-muted);">
                <span style="color:#ef4444;font-weight:700;">■ Heroic</span> ·
                <span style="color:#f59e0b;font-weight:700;">■ Unique</span> ·
                <span style="color:#38bdf8;font-weight:700;">■ Special</span>
              </span>
            </div>
          </div>
          ${eq.length === 0
            ? `<div style="padding:20px;text-align:center;color:var(--text-muted);font-size:0.82rem;">${t('Keine Ausrüstungsdaten verfügbar.', 'No equipment data available.')}</div>`
            : `<div class="armory-gear-grid-compact">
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
                  const conciseSubs = subStats.filter(s => !s.isAdded).slice(0, 2).map((b) => esc(b.value ? `${b.name} ${b.value}` : b.name)).join(' · ');
                  return `
                    <div class="panel armory-gear-card-compact" data-open-gear-idx="${idx}"
                      title="${t('Klicken für vollständigen In-Game Gear Tooltip', 'Click for full In-Game Gear Tooltip')}"
                      style="border:1px solid ${r.border};background:${r.bg};">
                      <div style="position:relative;flex-shrink:0;display:flex;flex-direction:column;align-items:center;gap:2px;">
                        ${item.iconUrl
                          ? `<img src="${esc(item.iconUrl)}" alt="${esc(item.itemName)}" referrerpolicy="no-referrer"
                              style="width:36px;height:36px;border-radius:7px;object-fit:cover;border:1.5px solid ${r.border};background:rgba(0,0,0,0.45);display:block;"
                              onerror="this.style.display='none';" />`
                          : `<div style="width:36px;height:36px;border-radius:7px;border:1.5px solid ${r.border};background:rgba(0,0,0,0.35);display:grid;place-items:center;font-size:0.8em;color:${r.text};">◈</div>`}
                        ${exc > 0 ? `<div class="a2-exceed-diamonds" style="font-size:0.48rem;letter-spacing:0;">${Array.from({ length: Math.min(5, exc) }, () => '<span class="a2-exceed-diamond lit">♦</span>').join('')}</div>` : ''}
                      </div>
                      <div style="flex:1;min-width:0;">
                        <div style="display:flex;align-items:center;justify-content:space-between;gap:4px;">
                          <span style="font-size:0.63rem;text-transform:uppercase;letter-spacing:0.04em;color:var(--text-muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(item.weaponType || item.slot)}</span>
                          <div style="display:flex;align-items:center;gap:4px;flex-shrink:0;">
                            ${item.soulBindRate ? `<span class="mono" style="font-size:0.63rem;color:#fbbf24;font-weight:700;">${item.soulBindRate}%</span>` : ''}
                            ${item.itemLevel ? `<span class="pill mono" style="font-size:0.62rem;padding:0 5px;line-height:1.35;">${item.baseItemLevel ? `${item.baseItemLevel}${item.bonusItemLevel ? `(+${item.bonusItemLevel})` : ''}` : item.itemLevel}</span>` : ''}
                          </div>
                        </div>
                        <div style="font-weight:700;font-size:0.79rem;color:${r.text};line-height:1.22;margin:1px 0 2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(item.itemName)}">
                          ${ench > 0 ? `<span class="mono">+${ench}</span> ` : ''}${esc(item.itemName)}
                        </div>
                        ${addedSub ? `<div style="font-size:0.64rem;padding:1px 5px;border-radius:4px;background:rgba(139,92,246,0.24);border:1px solid rgba(167,139,250,0.48);color:#e9d5ff;font-weight:700;margin-bottom:2px;display:inline-block;max-width:100%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">✦ ${esc(addedSub.name)} ${esc(addedSub.value)}</div>` : ''}
                        ${subSkills.length > 0 ? `<div style="display:flex;flex-wrap:wrap;gap:3px;margin-bottom:2px;">${subSkills.slice(0, 2).map((sk) => `
                          <span style="display:inline-flex;align-items:center;gap:3px;font-size:0.63rem;padding:1px 5px;border-radius:4px;background:rgba(56,189,248,0.13);border:1px solid rgba(56,189,248,0.4);color:#7dd3fc;font-weight:700;max-width:100%;" title="${esc(sk.skillName)} +${sk.bonusLevel}">
                            <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">✦ ${esc(sk.skillName)}</span>
                            <span class="mono" style="flex-shrink:0;">+${sk.bonusLevel}</span>
                          </span>`).join('')}</div>` : ''}
                        ${conciseSubs ? `<div style="font-size:0.66rem;color:var(--text-secondary);line-height:1.28;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${conciseSubs}</div>` : ''}
                        ${(stones.length > 0 || item.theostoneName) ? `
                          <div style="display:flex;align-items:center;gap:4px;flex-wrap:wrap;margin-top:2px;">
                            ${stones.length > 0 ? `<span style="font-size:0.62rem;color:var(--text-muted);">${acc ? '◈' : '◆'} ${stones.length} ${acc ? 'Soulstones' : 'Manastones'}</span>` : ''}
                            ${item.theostoneName ? `<span style="font-size:0.63rem;color:#38bdf8;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">✦ ${esc(item.theostoneName)}</span>` : ''}
                          </div>` : ''}
                      </div>
                    </div>`;
                }).join('')}
              </div>`
          }
        </div>

        <!-- 2. Combat Power Breakdown + Standing (Clean 2-Col Grid directly below Gear) -->
        <div class="armory-intel-grid">
          ${renderCombatPowerBreakdownCard(c, intel, ctx)}
          ${renderStandingCard(c, intel, ctx)}
        </div>

        <!-- 3. Gear Upgrades & Soul Imprint Panel -->
        ${renderGearUpgradesPanel(c, intel, ctx)}
      </div>
    </div>
  `;
}

// ==================== DEDICATED GENUS INSIGHT TAB ====================

function renderGenusInsightTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const isEn = resolveEffectiveLang(ctx) === 'en';
  const intel = ui.kiskCharCache[makeKiskCharKey(c)];
  const extGenus = ui.genusCache[makeGenusKey(c)] || null;
  const gi = (extGenus && (extGenus.available || extGenus.genera?.length || extGenus.effects?.length || extGenus.totalInsight > 0 || extGenus.maxAttack))
    ? { ...(intel?.genusInsight || {}), ...(c?.genusInsight || {}), ...extGenus }
    : (c?.genusInsight || intel?.genusInsight || extGenus || null);
  const pw = c?.petWing || null;

  const rawEffects = Array.isArray(gi?.effects)
    ? gi.effects
    : (Array.isArray(gi?.analyzedEffects)
        ? gi.analyzedEffects
        : (Array.isArray(gi?.rolledStats) ? gi.rolledStats : (Array.isArray(gi?.stats) ? gi.stats : [])));
  const rawGenera = Array.isArray(gi?.genera)
    ? gi.genera
    : (Array.isArray(gi?.species) ? gi.species : (Array.isArray(gi?.categories) ? gi.categories : []));
  const rawCogni = Array.isArray(gi?.cogniBots)
    ? gi.cogniBots
    : (Array.isArray(gi?.cognibots) ? gi.cognibots : rawGenera.filter((g) => /cogni|bot/i.test(String(g?.name || ''))));
  const rawPets = Array.isArray(gi?.pets)
    ? gi.pets
    : (Array.isArray(c?.pets) ? c.pets : (Array.isArray(intel?.pets) ? intel.pets : []));
  const activePetName = gi?.equippedPetName || pw?.petName || '';
  const activePetLevel = Number(gi?.equippedPetLevel || pw?.petLevel || 0);
  const activePetIcon = gi?.equippedPetIconUrl || pw?.petIconUrl || '';

  const findEffectVal = (rx) => {
    const found = rawEffects.find((e) => rx.test(String(e?.name || e?.stat || e?.label || '')));
    if (found) return String(found.value ?? found.display ?? found.amount ?? '').trim();
    return '';
  };

  const effectCards = [
    { key: 'maxAttack', icon: '⚔', labelDe: 'Max. Angriff', labelEn: 'Max Attack', color: '#f87171', val: gi?.maxAttack || findEffectVal(/max.*attack|angriff/i) },
    { key: 'hpIncrease', icon: '❤', labelDe: 'TP-Erhöhung', labelEn: 'HP Increase', color: '#4ade80', val: gi?.hpIncrease || findEffectVal(/hp|lebenspunkte|tp/i) },
    { key: 'critAttack', icon: '💥', labelDe: 'Krit. Angriff', labelEn: 'Crit Attack', color: '#fbbf24', val: gi?.critAttack || findEffectVal(/crit|krit/i) },
    { key: 'damage', icon: '🔥', labelDe: 'Schaden', labelEn: 'Damage', color: '#fb923c', val: gi?.damage || findEffectVal(/damage|schaden/i) },
    { key: 'defense', icon: '🛡', labelDe: 'Verteidigung', labelEn: 'Defense', color: '#38bdf8', val: gi?.defense || findEffectVal(/defen|verteid/i) },
    { key: 'accuracy', icon: '🎯', labelDe: 'Präzision', labelEn: 'Accuracy', color: '#c084fc', val: gi?.accuracy || findEffectVal(/accur|präz/i) }
  ];

  const hasLiveEffects = Boolean(gi?.available) || effectCards.some((e) => Boolean(e.val)) || rawEffects.length > 0 || rawGenera.length > 0 || Number(gi?.totalInsight || 0) > 0;
  const collectedCount = Number(gi?.collectedPetsCount ?? gi?.petsOwned ?? (rawPets.length || (activePetName ? 1 : 0)));
  const totalPetsCount = Number(gi?.totalPetsCount ?? gi?.petsTotal ?? 0);
  const petPct = totalPetsCount > 0 ? Math.min(100, Math.round((collectedCount / totalPetsCount) * 100)) : 0;
  const sourceLabel = gi?.source === 'kisk-api-v1'
    ? 'kisk.app API v1 Live'
    : (hasLiveEffects ? (gi?.source || 'aion2index.com / PlayNC Live') : t('PlayNC Begleiter-Sync (ohne Schätzwerte)', 'PlayNC Pet Sync (Zero Fabricated Values)'));

  return `
    <div class="card" style="padding:15px 18px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:10px;">
        <div>
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <h4 style="font-size:0.98rem;margin:0;">🧬 ${t('Genus Insight & Begleiter-Analyse', 'Genus Insight & Pet Analysis')}</h4>
            <span class="badge" style="font-size:0.66rem;padding:2px 8px;background:${hasLiveEffects ? 'rgba(34,197,94,0.16)' : 'rgba(56,189,248,0.14)'};color:${hasLiveEffects ? '#86efac' : '#7dd3fc'};border:1px solid ${hasLiveEffects ? 'rgba(34,197,94,0.45)' : 'rgba(56,189,248,0.4)'};">
              ${esc(sourceLabel)}
            </span>
            ${ui.genusLoading ? `<span class="badge" style="font-size:0.64rem;background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.38);">${t('Lade Genus-Daten…', 'Fetching Genus data…')}</span>` : ''}
          </div>
          <div style="font-size:0.76rem;color:var(--text-secondary);margin-top:3px;">
            ${t('Analysierte Genus-Stufen, gerollte Effekte, Cogni-Bots & gefarmte Begleiter direkt aus verifizierten Quellen.', 'Analyzed Genus levels, rolled stats, Cogni-Bots & farmed pets sourced strictly from verified character data.')}
          </div>
        </div>
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          ${totalPetsCount > 0
            ? `<div style="text-align:right;">
                <div class="mono" style="font-size:1.25rem;font-weight:900;color:#38bdf8;">${collectedCount} <span style="font-size:0.72rem;color:var(--text-muted);">/ ${totalPetsCount}</span></div>
                <div style="font-size:0.7rem;color:#4ade80;">${petPct}% ${t('Begleiter gesammelt', 'Pets Collected')}</div>
              </div>`
            : `<span class="pill mono" style="font-size:0.74rem;">🐾 ${collectedCount} ${t('erfasst', 'synced')}</span>`}
          <button type="button" class="btn btn-xs btn-ghost" data-refresh-genus style="border:1px solid var(--border-subtle);" ${ui.genusLoading ? 'disabled' : ''}>
            ↻ ${t('Sync', 'Refresh')}
          </button>
        </div>
      </div>

      ${!hasLiveEffects ? `
        <div style="display:flex;align-items:flex-start;gap:8px;padding:8px 11px;border-radius:8px;background:rgba(56,189,248,0.09);border:1px solid rgba(56,189,248,0.32);font-size:0.75rem;color:#bae6fd;margin-bottom:12px;">
          <span style="flex-shrink:0;">ℹ</span>
          <span>${t(
            'Hinweis: Die öffentliche PlayNC Web-Armory & aion2index.com liefern für diesen Charakter aktuell nur den aktiven Begleiter (keine detaillierten Genus-Insight-Stufen). Es werden keine geschätzten oder erfundenen Werte angezeigt — sobald externe Quellen Genus-Stufen & gerollte Stats bereitstellen, erscheinen sie hier live.',
            'Info: PlayNC public Web Armory & aion2index.com currently expose the active pet only (no detailed Genus Insight levels yet) for this character. Zero fabricated numbers are shown — as soon as PlayNC / aion2index / kisk.app exposes Genus Insight levels & rolled stats, they populate live here.'
          )}</span>
        </div>` : ''}

      <!-- Analyzed Genus Effects Grid -->
      <div style="font-size:0.72rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:var(--text-muted);margin-bottom:7px;">
        ✦ ${t('Analysierte Genus-Effekte', 'Analyzed Genus Effects')}
      </div>
      <div class="genus-insight-grid" style="margin-bottom:12px;">
        ${effectCards.map((ef) => `
          <div class="panel" style="padding:10px 12px;border-left:3px solid ${ef.color};">
            <div style="font-size:0.72rem;color:var(--text-secondary);display:flex;align-items:center;gap:5px;">
              <span>${ef.icon}</span>
              <span>${esc(t(ef.labelDe, ef.labelEn))}</span>
            </div>
            <div class="mono" style="font-size:1.05rem;font-weight:800;color:${ef.val ? ef.color : 'var(--text-muted)'};margin-top:3px;">
              ${ef.val ? esc(String(ef.val)) : '—'}
            </div>
          </div>`).join('')}
      </div>

      ${rawEffects.length > 0 ? `
        <div class="panel" style="padding:9px 11px;margin-bottom:10px;border-color:rgba(74,222,128,0.28);background:rgba(16,185,129,0.06);">
          <div style="font-size:0.7rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#86efac;margin-bottom:6px;">
            ✦ ${t('Alle gerollten Genus-Stats', 'All Rolled Genus Stats')} (${rawEffects.length})
          </div>
          <div style="display:flex;flex-wrap:wrap;gap:6px;">
            ${rawEffects.map((ef) => {
              const nm = translateGearStatName(ef?.name || ef?.stat || ef?.label || (typeof ef === 'string' ? ef : ''), isEn);
              const val = ef?.value ?? ef?.display ?? ef?.amount ?? '';
              return `<span class="pill mono" style="font-size:0.72rem;border-color:rgba(74,222,128,0.34);">${esc(nm)}${val ? ` <strong style="color:#4ade80;">${esc(String(val))}</strong>` : ''}</span>`;
            }).join('')}
          </div>
        </div>` : ''}

      <!-- Genera & Rolled Stats Breakdown -->
      ${rawGenera.length > 0 ? `
        <div class="panel" style="padding:10px 12px;margin-bottom:10px;border-color:rgba(56,189,248,0.32);background:rgba(14,116,144,0.12);">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:6px;">
            <span style="font-size:0.78rem;font-weight:800;color:#7dd3fc;">🧬 ${t('Analysierte Gattungen (Genera & Rolls)', 'Analyzed Genera & Rolled Stats')} (${rawGenera.length})</span>
            ${Number(gi?.totalInsight || 0) > 0 ? `<span class="badge mono" style="font-size:0.68rem;background:rgba(56,189,248,0.18);color:#bae6fd;border:1px solid rgba(56,189,248,0.45);">${t('Gesamt-Insight', 'Total Insight')}: ${fmtNum(ctx, gi.totalInsight)}</span>` : ''}
          </div>
          <div class="genus-insight-grid">
            ${rawGenera.map((g) => {
              const gRolls = Array.isArray(g.rolledStats) ? g.rolledStats
                : (Array.isArray(g.stats) ? g.stats
                : (Array.isArray(g.effects) ? g.effects : []));
              return `
                <div class="panel" style="padding:8px 10px;display:flex;flex-direction:column;gap:4px;">
                  <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
                    <span style="font-weight:700;font-size:0.79rem;color:#f8fafc;">${esc(g.name || `Genus #${g.id || ''}`)}</span>
                    <span class="badge mono" style="font-size:0.66rem;background:rgba(56,189,248,0.18);color:#7dd3fc;border:1px solid rgba(56,189,248,0.4);">Lv.${Number(g.level || 0)}</span>
                  </div>
                  ${Number(g.insight || g.points || 0) > 0 ? `<div class="mono" style="font-size:0.69rem;color:#94a3b8;">Insight ${fmtNum(ctx, g.insight || g.points || 0)}</div>` : ''}
                  ${gRolls.length > 0 ? `
                    <div style="display:flex;flex-direction:column;gap:2px;margin-top:2px;padding-top:4px;border-top:1px solid rgba(148,163,184,0.14);font-size:0.7rem;">
                      ${gRolls.map((rs) => {
                        if (typeof rs === 'string') return `<div style="color:#86efac;">✦ ${esc(translateGearStatName(rs, isEn))}</div>`;
                        const rn = translateGearStatName(rs?.name || rs?.stat || rs?.label || '', isEn);
                        const rv = rs?.value ?? rs?.amount ?? '';
                        return `<div style="display:flex;justify-content:space-between;gap:6px;color:#cbd5e1;"><span>✦ ${esc(rn)}</span>${rv ? `<strong class="mono" style="color:#4ade80;">${esc(String(rv))}</strong>` : ''}</div>`;
                      }).join('')}
                    </div>` : ''}
                </div>`;
            }).join('')}
          </div>
        </div>` : ''}

      <div class="panel" style="padding:10px 12px;border-color:rgba(129,140,248,0.32);background:rgba(30,27,75,0.22);">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:6px;">
          <span style="font-size:0.78rem;font-weight:800;color:#c7d2fe;">🤖 ${t('Cogni-Bots Aufschlüsselung', 'Cogni-Bots Breakdown')}</span>
          <span class="mono muted" style="font-size:0.7rem;">${rawCogni.length > 0 ? `${rawCogni.length} ${t('aktiv', 'active')}` : t('Wartet auf Sync', 'Awaiting Sync')}</span>
        </div>
        ${rawCogni.length > 0
          ? `<div class="genus-insight-grid">
              ${rawCogni.map((cb) => `
                <div class="panel" style="padding:7px 9px;">
                  <div style="font-weight:700;font-size:0.78rem;color:#e0e7ff;">${esc(cb.name || cb.label || 'Cogni-Bot')}</div>
                  <div class="mono" style="font-size:0.72rem;color:#7dd3fc;margin-top:2px;">${esc(cb.effect || cb.value || (cb.level ? `Lv.${cb.level}${cb.insight ? ` · ${cb.insight}` : ''}` : '—'))}</div>
                </div>`).join('')}
            </div>`
          : `<div class="muted" style="font-size:0.74rem;">${t('Keine Cogni-Bot Einträge von PlayNC / kisk.app für diesen Charakter gemeldet.', 'No Cogni-Bot entries reported by PlayNC / kisk.app for this character yet.')}</div>`}
      </div>
    </div>

    <!-- Collected / Farmed Pets Card -->
    <div class="card" style="padding:14px 16px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
        <h4 style="font-size:0.92rem;margin:0;">🐾 ${t('Gesammelte & Ausgerüstete Begleiter', 'Collected & Equipped Pets')}</h4>
        ${totalPetsCount > 0 ? `<span class="badge mono" style="background:rgba(56,189,248,0.16);color:#7dd3fc;border:1px solid rgba(56,189,248,0.42);">${collectedCount} / ${totalPetsCount} (${petPct}%)</span>` : ''}
      </div>

      ${activePetName ? `
        <div class="panel" style="padding:10px 12px;margin-bottom:10px;border-color:rgba(56,189,248,0.48);background:rgba(56,189,248,0.08);display:flex;align-items:center;gap:12px;">
          ${activePetIcon
            ? `<img src="${esc(activePetIcon)}" alt="${esc(activePetName)}" referrerpolicy="no-referrer" style="width:44px;height:44px;border-radius:9px;border:1.5px solid rgba(56,189,248,0.6);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
            : `<div style="width:44px;height:44px;border-radius:9px;display:grid;place-items:center;background:rgba(56,189,248,0.18);font-size:1.3rem;">🐾</div>`}
          <div style="min-width:0;flex:1;">
            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
              <strong style="font-size:0.92rem;color:#f8fafc;">${esc(activePetName)}</strong>
              <span class="badge badge-live" style="font-size:0.65rem;">● ${t('Ausgerüstet', 'Equipped')}</span>
              ${activePetLevel ? `<span class="pill mono" style="font-size:0.68rem;">Lv.${activePetLevel}</span>` : ''}
            </div>
            <div style="font-size:0.73rem;color:var(--text-secondary);margin-top:2px;">
              ${t('Aktiver Begleiter live aus PlayNC Armory geladen', 'Active pet synced live from PlayNC Armory')}
            </div>
          </div>
        </div>` : ''}

      ${rawPets.length > 0
        ? `<div class="genus-insight-grid">
            ${rawPets.map((pet) => {
              const pr = strictRarity(pet.grade || pet.rarity || 'Rare');
              return `
                <div class="panel" style="padding:8px 10px;display:flex;align-items:center;gap:8px;border-color:${pr.border};background:${pr.bg};">
                  ${pet.iconUrl
                    ? `<img src="${esc(pet.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:32px;height:32px;border-radius:6px;object-fit:cover;border:1px solid ${pr.border};flex-shrink:0;" onerror="this.style.display='none';" />`
                    : `<span style="font-size:1.1rem;">🐾</span>`}
                  <div style="min-width:0;flex:1;">
                    <div style="font-weight:700;font-size:0.78rem;color:${pr.text};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(pet.name || 'Pet')}</div>
                    <div style="font-size:0.66rem;color:var(--text-secondary);">
                      ${pet.level ? `Lv.${pet.level}` : pr.label}${pet.genus ? ` · ${esc(pet.genus)}` : ''}
                    </div>
                  </div>
                </div>`;
            }).join('')}
          </div>`
        : (!pw?.petName ? `<div class="muted" style="font-size:0.8rem;text-align:center;padding:16px;">${t('Keine Begleiter-Sammlungsdaten verfügbar.', 'No pet collection data available.')}</div>` : '')}
    </div>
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
  const intel = ui.kiskCharCache[makeKiskCharKey(c)];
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
            <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
              <span style="font-size:0.78em;font-weight:700;color:#22d3ee;">Soul Binding Rate · ${esc(c.className)}</span>
              <span class="pill" style="font-size:0.65em;padding:1px 6px;color:var(--text-muted);">${t('Ohne Amulett, Gürtel & Runen', 'Excl. Amulet, Belt & Runes')}</span>
            </div>
            <div style="font-size:0.76em;color:var(--text-secondary);margin-top:2px;">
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
            const eqMatch = eqByPos.get(String(p.slotPos)) || eqBySlot.get(String(p.slot || '').toLowerCase());
            const iconSrc = p.iconUrl || eqMatch?.item?.iconUrl || '';
            return `
              <div class="panel" style="padding:10px 12px;border-left:3px solid ${r.color};">
                <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:5px;">
                  <span class="badge" style="background:rgba(245,158,11,0.16);color:#fbbf24;border:1px solid rgba(245,158,11,0.4);font-size:0.7em;">#${idx + 1} ${esc(p.slot)}</span>
                  <span class="badge mono" style="background:${pts.bg};color:${pts.color};border:1px solid ${pts.border};font-size:0.72em;">${p.score}% ${pts.label}</span>
                </div>
                <div style="display:flex;align-items:center;gap:8px;margin-bottom:6px;">
                  ${iconSrc ? `<img src="${esc(iconSrc)}" referrerpolicy="no-referrer" style="width:30px;height:30px;border-radius:6px;border:1px solid ${r.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />` : ''}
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
                  ${(p.iconUrl || eqItem?.iconUrl)
                    ? `<img src="${esc(p.iconUrl || eqItem?.iconUrl)}" alt="${esc(p.itemName)}" referrerpolicy="no-referrer"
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

    <!-- Gear Upgrades & Soul Imprint Sub-Section -->
    <div style="margin-bottom:12px;">
      ${renderGearUpgradesPanel(c, intel, ctx)}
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
  const isEn = resolveEffectiveLang(ctx) === 'en';
  const arcanas = Array.isArray(c.arcanas) ? c.arcanas.filter(Boolean) : [];
  const res = getSoulBindingReport(c, ui.resonanceMode, ctx);
  const skillLookup = buildSkillIconLookup(c);
  const metaSkillSet = getClassMetaSkillSet(c.className, res);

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

    <!-- 6-Column Vertical Tarot-Style Arcana Meta Showcase -->
    <div class="a2-arcana-tarot-grid" style="margin-bottom:12px;">
      ${slots.map(({ meta, item }) => {
        const slotName = t(meta.labelDe, meta.labelEn);
        if (!item) {
          return `
            <div class="a2-arcana-tarot-card" style="opacity:0.65;border-style:dashed;--arc-border:rgba(148,163,184,0.28);">
              <div class="a2-arcana-tarot-art-wrap" style="--arc-radial:rgba(148,163,184,0.12);">
                <span class="a2-arcana-slot-corner">${esc(slotName)}</span>
                <div class="a2-arcana-tarot-frame" style="background:linear-gradient(155deg,#64748b,#334155);">
                  <div class="a2-arcana-tarot-frame-inner" style="font-size:1.8rem;opacity:0.6;">${meta.icon}</div>
                </div>
              </div>
              <div class="a2-arcana-tarot-body">
                <div class="a2-arcana-tarot-title" style="color:#94a3b8;">${esc(slotName.toUpperCase())}</div>
                <div class="a2-arcana-diamond-meter">
                  <span class="a2-arcana-diamonds"><span class="is-dim">◇◇◇◇</span></span>
                  <span>0 ${t('von 4', 'of 4')}</span>
                </div>
                <div class="a2-arcana-skill-list">
                  ${[0, 1, 2, 3].map(() => `<div class="a2-arcana-skill-row is-empty"><span style="font-size:0.68rem;color:var(--text-muted);">${t('Leer', 'Empty')}</span></div>`).join('')}
                </div>
              </div>
              <div class="a2-arcana-verdict a2-arcana-verdict--craft">✦ ${t('Neu herstellen', 'Craft a new one')}</div>
            </div>`;
        }
        const r = strictRarity(item.rarity);
        const arcanaIdx = arcanas.indexOf(item);
        const subSkills = extractSubSkills(item);
        const evalRes = evaluateArcanaTarotMeta(item, subSkills, metaSkillSet, t);
        const mainStats = Array.isArray(item.mainStats) ? item.mainStats : [];
        const structuredSubStats = Array.isArray(item.subStats) && item.subStats.length > 0
          ? item.subStats
          : (Array.isArray(item.bonusStats) ? item.bonusStats.map((line) => {
              const sp = splitStatString(line);
              return { name: sp.name, value: sp.value, isAdded: false };
            }) : []);
        const primaryStat = mainStats[0] || structuredSubStats[0] || null;
        const primaryStatChip = primaryStat
          ? `${translateGearStatName(primaryStat.name, isEn)}${primaryStat.value ? ` ${primaryStat.value}` : ''}`
          : '';
        const exc = Number(item.exceedLevel || 0);
        const ench = Number(item.enchantLevel || 0);
        const rowSlots = evalRes.annotated.slice(0, 5);
        const emptyPad = Math.max(0, 4 - rowSlots.length);

        const radialCol = r.key === 'heroic'
          ? 'rgba(239, 68, 68, 0.28)'
          : r.key === 'unique'
            ? 'rgba(245, 158, 11, 0.28)'
            : r.key === 'special'
              ? 'rgba(56, 189, 248, 0.26)'
              : 'rgba(148, 163, 184, 0.18)';

        return `
          <div class="a2-arcana-tarot-card" ${arcanaIdx >= 0 ? `data-open-arcana-idx="${arcanaIdx}"` : ''}
            title="${t('Klicken für vollständigen Soul Binding In-Game Tooltip', 'Click for full Soul Binding In-Game Tooltip')}"
            style="--arc-border:${r.border};--arc-hover-border:${r.color};--arc-glow:${r.color}44;--arc-radial:${radialCol};${arcanaIdx >= 0 ? 'cursor:pointer;' : ''}">
            <div class="a2-arcana-tarot-art-wrap">
              <span class="a2-arcana-slot-corner">${esc(slotName)}</span>
              ${ench > 0 ? `<span class="a2-arcana-enchant-badge">+${ench}</span>` : ''}
              <div class="a2-arcana-tarot-frame">
                <div class="a2-arcana-tarot-frame-inner">
                  ${item.iconUrl
                    ? `<img src="${esc(item.iconUrl)}" alt="${esc(item.itemName)}" referrerpolicy="no-referrer"
                        onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                       <span style="display:none;font-size:1.9rem;">${meta.icon}</span>`
                    : `<span style="font-size:1.9rem;">${meta.icon}</span>`}
                  <div class="a2-arcana-tarot-vignette"></div>
                </div>
              </div>
              ${exc > 0 ? `<div class="a2-exceed-diamonds" style="position:absolute;bottom:4px;left:50%;transform:translateX(-50%);font-size:0.55rem;z-index:3;">${Array.from({ length: Math.min(5, exc) }, () => '<span class="a2-exceed-diamond lit">♦</span>').join('')}</div>` : ''}
            </div>

            <div class="a2-arcana-tarot-body">
              <div class="a2-arcana-tarot-title" title="${esc(item.itemName)}">${esc(String(item.itemName || slotName).toUpperCase())}</div>
              <div class="a2-arcana-tarot-chips">
                ${item.setName ? `<span class="a2-arcana-tarot-chip">✦ ${esc(item.setName)}</span>` : ''}
                ${primaryStatChip ? `<span class="a2-arcana-tarot-chip" style="background:rgba(56,189,248,0.1);border-color:rgba(56,189,248,0.28);color:#bae6fd;">${esc(primaryStatChip)}</span>` : ''}
              </div>

              <!-- Diamond Meter: ◆◆◆◆ X of 4 best skills -->
              <div class="a2-arcana-diamond-meter">
                <span class="a2-arcana-diamonds" aria-hidden="true">
                  ${[1, 2, 3, 4].map((d) => `<span class="${d <= evalRes.metaHits ? 'is-lit' : 'is-dim'}">◆</span>`).join('')}
                </span>
                <span>${evalRes.metaHits} ${t('von 4 Meta-Skills', 'of 4 best skills')}</span>
              </div>

              <!-- 4 Rolled Skill Rows with Real PlayNC Skill Icons & Segmented Level Pips -->
              <div class="a2-arcana-skill-list">
                ${rowSlots.map((sk) => {
                  const skIcon = sk.iconUrl || lookupSkillIconFromMap(skillLookup, sk.skillName);
                  const lv = Math.max(1, Math.min(5, Number(sk.bonusLevel || 1)));
                  const pips = [1, 2, 3, 4].map((p) => `<span class="a2-arcana-level-pip${p <= lv ? ' is-on' : ''}"></span>`).join('');
                  return `
                    <div class="a2-arcana-skill-row ${sk.onMeta ? 'is-meta' : 'is-offmeta'}" title="${esc(sk.skillName)} +${lv}${sk.onMeta ? ' · Meta' : ''}">
                      <div style="display:flex;align-items:center;gap:5px;min-width:0;flex:1;">
                        ${skIcon
                          ? `<img src="${esc(skIcon)}" alt="" referrerpolicy="no-referrer" style="width:19px;height:19px;border-radius:4px;object-fit:cover;border:1px solid ${sk.onMeta ? 'rgba(52,211,153,0.6)' : 'rgba(148,163,184,0.3)'};flex-shrink:0;" onerror="this.style.display='none';" />`
                          : `<span style="width:19px;height:19px;border-radius:4px;display:grid;place-items:center;font-size:0.7rem;background:rgba(15,23,42,0.8);color:${sk.onMeta ? '#34d399' : '#94a3b8'};flex-shrink:0;">✦</span>`}
                        <span style="font-size:0.7rem;font-weight:${sk.onMeta ? '700' : '600'};color:${sk.onMeta ? '#f8fafc' : '#cbd5e1'};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(sk.skillName)}</span>
                      </div>
                      <div style="display:flex;align-items:center;gap:4px;flex-shrink:0;">
                        <span class="a2-arcana-level-pips" aria-label="+${lv}">${pips}</span>
                        <span class="mono" style="font-size:0.68rem;font-weight:800;color:${sk.onMeta ? '#6ee7b7' : '#7dd3fc'};">+${lv}</span>
                      </div>
                    </div>`;
                }).join('')}
                ${Array.from({ length: emptyPad }, () => `
                  <div class="a2-arcana-skill-row is-empty">
                    <span style="font-size:0.66rem;color:var(--text-muted);">${ui.deepHydrating ? t('Lade Roll…', 'Loading roll…') : '—'}</span>
                  </div>`).join('')}
              </div>
            </div>

            <!-- Verdict Bar: 🔒 Keep | ✓ On meta | ✦ Craft a new one -->
            <div class="a2-arcana-verdict a2-arcana-verdict--${evalRes.verdict}">
              <span>${evalRes.verdictIcon}</span>
              <span>${esc(evalRes.verdictText)}</span>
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

function buildDaevanionBoardGraph(detail, boardTitle = '', isEn = false) {
  const rawNodes = Array.isArray(detail?.nodes)
    ? detail.nodes.filter((n) => n && String(n.type || '').toLowerCase() !== 'none')
    : [];
  if (rawNodes.length === 0) return null;

  const minR = Math.min(...rawNodes.map((n) => Number(n.row || 0)));
  const maxR = Math.max(...rawNodes.map((n) => Number(n.row || 0)));
  const minC = Math.min(...rawNodes.map((n) => Number(n.col || 0)));
  const maxC = Math.max(...rawNodes.map((n) => Number(n.col || 0)));

  const STRIDE_X = 82;
  const STRIDE_Y = 82;
  const PAD = 60;
  const normNodes = rawNodes.map((n) => {
    const r = Number(n.row || 0) - minR;
    const col = Number(n.col || 0) - minC;
    return {
      ...n,
      _r: r,
      _c: col,
      _x: PAD + col * STRIDE_X,
      _y: PAD + r * STRIDE_Y,
      _cap: compactNodeCaption(n, boardTitle || detail?.boardName || '', isEn)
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

function renderOfficialRuneDaevTile(node, nr, boardTitle = '', skillLookup = null, isEn = false) {
  const tier = node._tier;
  const open = Boolean(node.open);
  const cap = node._cap || compactNodeCaption(node, boardTitle, isEn);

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
    ? resolveDaevanionNodeSkillIcon(node, skillLookup)
    : '';
  const runeSvg = realSkillIcon ? '' : renderDaevanionRuneSvg(node, tier, open, nr, isStart ? 48 : isHeroic ? 46 : 42);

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
    <span class="daev-rune-stone${realSkillIcon ? ' has-skill-icon' : ''}" style="--tile-border:${borderCol};--tile-bg:${bgGrad};--tile-val-color:${valColor};--tile-stat-color:${statColor};--tile-pill-bg:${pillBg};">
      ${realSkillIcon
        ? `<img class="daev-rune-skill-bg" src="${esc(realSkillIcon)}" alt="" referrerpolicy="no-referrer" onerror="this.style.display='none';" />
           <span class="daev-rune-skill-scrim" aria-hidden="true"></span>`
        : `<span class="daev-rune-watermark" aria-hidden="true">${runeSvg}</span>`}
      <span class="daev-rune-in-body">${inTileHtml}</span>
    </span>
  `;
}

function renderArmoryConstellationBoard(detail, ctx, boardKey, boardTitle = '', skillLookup = null) {
  const isEn = resolveEffectiveLang(ctx) === 'en';
  const graph = buildDaevanionBoardGraph(detail, boardTitle, isEn);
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
              ${renderOfficialRuneDaevTile(node, nr, boardTitle || detail?.boardName || '', skillLookup, isEn)}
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
      const iconUrl = resolveDaevanionNodeSkillIcon(node, buildSkillIconLookup(ui.inspectedChar));
      const hoverGlyph = iconUrl
        ? `<img src="${esc(iconUrl)}" referrerpolicy="no-referrer" alt="" style="width:26px;height:26px;object-fit:cover;border-radius:6px;background:rgba(15,23,42,0.85);border:1px solid ${nr.border};flex-shrink:0;" onerror="this.style.display='none';" />`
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

function aggregateAllLoadedDaevanionBoards(c, ctx, skillLookup) {
  const isEn = resolveEffectiveLang(ctx) === 'en';
  const lang = resolvePlayNcLang(ctx);
  const boards = Array.isArray(c?.daevanionBoards) ? c.daevanionBoards : [];
  const statTotals = new Map();
  const skillTotals = new Map();
  let loadedBoardsCount = 0;
  let unlockedFromLoaded = 0;

  const addEffectLine = (rawLine, isKnownSkill = false) => {
    const line = String(rawLine || '').trim();
    if (!line) return;
    const skillMatch = line.match(/^(.+?)\s*(?:Lv\.?|Stufe)\s*\+\s*(\d+)$/i);
    if (skillMatch || isKnownSkill) {
      const m = skillMatch || line.match(/^(.+?)\s*\+\s*(\d+)$/);
      if (m) {
        const name = m[1].replace(/\s*(?:Lv\.?|Stufe)$/i, '').trim();
        const lv = Number(m[2] || 1);
        const key = normalizeSkillMatchKey(name) || name.toLowerCase();
        const prev = skillTotals.get(key) || { name, total: 0, iconUrl: lookupSkillIconFromMap(skillLookup, name) };
        prev.total += lv;
        if (!prev.iconUrl) prev.iconUrl = lookupSkillIconFromMap(skillLookup, name);
        skillTotals.set(key, prev);
        return;
      }
    }
    const statMatch = line.match(/^(.+?)\s*([+\-])\s*([\d.,]+)(%?)$/);
    if (statMatch) {
      const rawName = translateGearStatName(statMatch[1].replace(/[:\-]+$/, '').trim(), isEn);
      const sign = statMatch[2] === '-' ? -1 : 1;
      const num = parseFloat(statMatch[3].replace(',', '.'));
      const unit = statMatch[4] || '';
      if (!Number.isNaN(num) && rawName) {
        const key = `${rawName.toLowerCase()}|${unit}`;
        const prev = statTotals.get(key) || { label: rawName, value: 0, unit };
        prev.value = Math.round((prev.value + sign * num) * 100) / 100;
        statTotals.set(key, prev);
      }
    }
  };

  for (const bd of boards) {
    const detail = ui.boardCache[`${c.id}:${bd.id}:${lang}`];
    if (!detail) continue;
    loadedBoardsCount += 1;
    const nodes = Array.isArray(detail.nodes) ? detail.nodes : [];
    const openNodes = nodes.filter((n) => n && n.open && String(n.type || '').toLowerCase() !== 'none');
    if (openNodes.length > 0) {
      unlockedFromLoaded += openNodes.length;
      for (const n of openNodes) {
        const isSk = /skill|core|keystone/i.test(String(n.type || ''));
        for (const ef of (Array.isArray(n.effects) ? n.effects : [])) {
          addEffectLine(ef, isSk && /lv\.?\s*\+|\+\s*\d+$/i.test(String(ef)));
        }
      }
    } else {
      for (const ef of (Array.isArray(detail.openSkillEffects) ? detail.openSkillEffects : [])) addEffectLine(ef, true);
      for (const ef of (Array.isArray(detail.openStatEffects) ? detail.openStatEffects : [])) addEffectLine(ef, false);
    }
  }

  const totalUnlockedAll7 = boards.reduce((sum, bd) => sum + Number(bd.openNodeCount || 0), 0) || unlockedFromLoaded;
  const stats = Array.from(statTotals.values()).sort((a, b) => Math.abs(b.value) - Math.abs(a.value) || a.label.localeCompare(b.label));
  const skills = Array.from(skillTotals.values()).sort((a, b) => b.total - a.total || a.name.localeCompare(b.name));
  return {
    totalBoards: boards.length || 7,
    loadedBoardsCount,
    totalUnlockedAll7,
    stats,
    skills
  };
}

function renderDaevanionTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const lang = resolvePlayNcLang(ctx);
  const boards = Array.isArray(c.daevanionBoards) ? c.daevanionBoards : [];
  const activeBoardId = ui.selectedBoardId || (boards[0]?.id ?? null);
  const boardKey = activeBoardId ? `${c.id}:${activeBoardId}:${lang}` : '';
  const detail = activeBoardId ? ui.boardCache[boardKey] : null;
  const skillLookup = buildSkillIconLookup(c);
  const nodes = Array.isArray(detail?.nodes) ? detail.nodes : [];
  const inspectedNode = nodes.find((n) => Number(n.nodeId) === Number(ui.selectedNodeId)) || nodes.find((n) => n.open && n.effects?.length) || null;
  const activeNodeCount = nodes.filter((n) => n && String(n.type || '').toLowerCase() !== 'none' && n.open).length;
  const totalNodeCount = nodes.filter((n) => n && String(n.type || '').toLowerCase() !== 'none').length;
  const skillEffects = Array.isArray(detail?.openSkillEffects) ? detail.openSkillEffects : [];
  const statEffects = Array.isArray(detail?.openStatEffects) ? detail.openStatEffects : [];
  const boardTitle = detail?.boardName || boards.find((b) => Number(b.id) === Number(activeBoardId))?.name || `Board #${activeBoardId}`;
  // Real Aion 2 Daevanion SP cap computed dynamically across all 7 Empyrean Lord boards (never capped at 200!)
  const totalDaevSpentSp = boards.reduce((sum, bd) => sum + Number(bd.openNodeCount || 0), 0);
  const totalDaevBoardNodes = boards.reduce((sum, bd) => sum + Number(bd.totalNodeCount || 0), 0);
  const totalDaevMaxSp = Math.max(450, totalDaevBoardNodes, totalDaevSpentSp);
  const allTotals = aggregateAllLoadedDaevanionBoards(c, ctx, skillLookup);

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
          const inspIcon = resolveDaevanionNodeSkillIcon(inspectedNode, skillLookup);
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
              : detail ? renderArmoryConstellationBoard(detail, ctx, boardKey, boardTitle, skillLookup) : ''}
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
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <h4 style="font-size:0.92rem;margin:0;">💠 ${t('Empyrean Lord Daevanion-Boards', 'Empyrean Lord Daevanion Boards')}</h4>
            ${boards.length > 0 ? `<span class="badge mono" style="font-size:0.71rem;padding:2px 8px;background:rgba(45,212,191,0.14);color:#5eead4;border:1px solid rgba(45,212,191,0.45);" title="${t('Gesamte aktivierte Daevanion-Knoten / Maximal verfügbare Daevanion-SP über alle 7 Boards', 'Total unlocked Daevanion nodes / real max Daevanion SP across all 7 boards')}">SP ${totalDaevSpentSp} / ${totalDaevMaxSp}</span>` : ''}
          </div>
          <div style="font-size:0.74em;color:var(--text-muted);margin-top:2px;">${t('Klicke ein Board an — alle Nodes, Labels & geskillten Pfade werden automatisch eingepasst.', 'Click any board — all nodes, labels & skilled paths auto-fit cleanly.')}</div>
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
              : renderArmoryConstellationBoard(detail, ctx, boardKey, boardTitle, skillLookup)}
        </div>

        ${sidePanelHtml}
      </div>` : ''}

    <!-- Full-Width ALL BOARDS · TOTALS Summary Card -->
    ${boards.length > 0 ? `
      <div class="daev-all-boards-totals">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:12px;">
          <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;">
            <span style="font-size:0.8rem;font-weight:900;letter-spacing:0.1em;text-transform:uppercase;color:#f8fafc;">
              💠 ${t('ALLE BOARDS · GESAMT', 'ALL BOARDS · TOTALS')}
            </span>
            <span class="badge mono" style="font-size:0.7rem;padding:2px 8px;background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.4);">
              ${allTotals.totalUnlockedAll7} ${t(`Nodes über ${allTotals.totalBoards} Boards freigeschaltet`, `nodes unlocked across ${allTotals.totalBoards} boards`)}
            </span>
            <span class="muted mono" style="font-size:0.7rem;">
              (${allTotals.loadedBoardsCount}/${allTotals.totalBoards} ${t('Boards aggregiert', 'boards loaded')})
            </span>
          </div>
          ${allTotals.loadedBoardsCount < allTotals.totalBoards ? `
            <button type="button" class="btn btn-xs btn-primary" data-armory-daev-load-all ${ui.daevAllLoading ? 'disabled' : ''}>
              ${ui.daevAllLoading ? `⏳ ${t('Lade alle 7 Boards…', 'Loading all 7 boards…')}` : `↻ ${t('Alle 7 Boards laden', 'Load all 7 boards')}`}
            </button>` : ''}
        </div>

        <!-- STATS Compact Multi-Column Pill Grid -->
        <div style="margin-bottom:14px;">
          <div style="font-size:0.68rem;font-weight:800;letter-spacing:0.09em;text-transform:uppercase;color:#5eead4;margin-bottom:7px;">
            ◈ ${t('STATS', 'STATS')} (${allTotals.stats.length})
          </div>
          ${allTotals.stats.length > 0
            ? `<div class="daev-totals-stats-grid">
                ${allTotals.stats.map((st) => `
                  <div class="daev-totals-stat-pill">
                    <span style="color:#cbd5e1;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(st.label)}">${esc(st.label)}</span>
                    <strong class="mono" style="color:${st.value >= 0 ? '#5eead4' : '#fca5a5'};flex-shrink:0;">${st.value >= 0 ? '+' : ''}${st.value}${st.unit}</strong>
                  </div>`).join('')}
              </div>`
            : `<div class="muted" style="font-size:0.76rem;">${ui.daevAllLoading ? t('Aggregiere alle Daevanion-Boards…', 'Aggregating all Daevanion boards…') : t('Klicke ein Board oder „Alle 7 Boards laden“, um alle Gesamt-Stats zu summieren.', 'Select a board or click "Load all 7 boards" to aggregate all unlocked stats.')}</div>`}
        </div>

        <!-- SKILL LEVELS 4-Column Grid with Real PlayNC Skill Icons & +N Cyan Bonus -->
        <div>
          <div style="font-size:0.68rem;font-weight:800;letter-spacing:0.09em;text-transform:uppercase;color:#38bdf8;margin-bottom:7px;">
            ⚡ ${t('SKILL-STUFEN', 'SKILL LEVELS')} (${allTotals.skills.length})
          </div>
          ${allTotals.skills.length > 0
            ? `<div class="daev-totals-skills-grid">
                ${allTotals.skills.map((sk) => `
                  <div class="daev-totals-skill-item" title="${esc(sk.name)} +${sk.total}">
                    ${sk.iconUrl
                      ? `<img src="${esc(sk.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:28px;height:28px;border-radius:6px;object-fit:cover;border:1px solid rgba(56,189,248,0.55);flex-shrink:0;" onerror="this.style.display='none';" />`
                      : `<span style="width:28px;height:28px;border-radius:6px;display:grid;place-items:center;background:rgba(56,189,248,0.16);border:1px solid rgba(56,189,248,0.4);color:#38bdf8;flex-shrink:0;">⚡</span>`}
                    <span style="font-size:0.77rem;font-weight:700;color:#f1f5f9;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;flex:1;min-width:0;">${esc(sk.name)}</span>
                    <span class="mono" style="font-size:0.82rem;font-weight:900;color:#38bdf8;text-shadow:0 0 8px rgba(56,189,248,0.45);flex-shrink:0;">+${sk.total}</span>
                  </div>`).join('')}
              </div>`
            : `<div class="muted" style="font-size:0.76rem;">${t('Keine freigeschalteten Skill-Nodes in den bisher geladenen Boards.', 'No unlocked skill nodes found in loaded boards yet.')}</div>`}
        </div>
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
    { key: 'Attack', labelDe: 'Angriff-Titel', labelEn: 'Attack Titles', color: '#ef4444' },
    { key: 'Defense', labelDe: 'Verteidigung-Titel', labelEn: 'Defense Titles', color: '#38bdf8' },
    { key: 'Etc', labelDe: 'Sonstige Titel', labelEn: 'Misc / Etc Titles', color: '#f59e0b' }
  ];

  const syncNote = c.titleSyncNote || t(
    'Hinweis: Die PlayNC Web-API zählt Basis-Kodex-Titel (Attack / Defense / Etc). Saisonale & Event-Titel (z. B. Transcendence Season) werden nur direkt im Spiel gezählt.',
    'Info: PlayNC Web API reports base Codex titles (Attack / Defense / Etc). Seasonal & event titles (e.g. Transcendence Season) are tracked in-game only.'
  );

  return `
    <div class="card" style="padding:15px 18px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:10px;">
        <div style="display:flex;align-items:center;gap:9px;min-width:0;">
          ${renderTitleCategoryIcon('Collection', 24)}
          <div>
            <h4 style="font-size:0.95rem;margin:0;">${t('Titel-Sammlung', 'Title Collection')}</h4>
            <div style="font-size:0.74rem;color:var(--text-muted);margin-top:2px;">
              ${t('Authentische 1:1 In-Game-Darstellung aller Titel', 'Authentic 1:1 in-game visual rendering of all titles')}
            </div>
          </div>
        </div>
        <div style="text-align:right;">
          <div class="mono" style="font-size:1.28rem;font-weight:800;">${owned} <span style="color:var(--text-muted);font-size:0.72em;">/ ${total || '?'}</span></div>
          ${total > 0 ? `<div style="font-size:0.73em;color:#4ade80;">${pct}% ${t('freigeschaltet', 'unlocked')}</div>` : ''}
        </div>
      </div>

      ${c.title ? `
        <div style="margin-bottom:12px;">
          <div style="font-size:0.72rem;font-weight:700;text-transform:uppercase;letter-spacing:0.08em;color:var(--text-muted);margin-bottom:4px;">
            ${t('Aktiver In-Game Anzeige-Titel', 'Active In-Game Display Title')}
          </div>
          <div class="a2-title-showcase-stage">
            ${renderInGameTitleCrest(c.title, c.titleGrade, titles, { size: 'hero' })}
          </div>
        </div>` : ''}

      ${total > 0 ? `
        <div style="height:8px;border-radius:999px;background:rgba(148,163,184,0.14);overflow:hidden;margin-bottom:12px;">
          <div style="width:${pct}%;height:100%;background:linear-gradient(90deg, var(--accent), #fbbf24);"></div>
        </div>` : ''}

      <!-- Attack / Defense / Etc Category Progress Bars (Verified Official PlayNC Icons) -->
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
              <div style="display:flex;align-items:center;justify-content:space-between;font-size:0.78em;margin-bottom:5px;gap:6px;">
                <span style="font-weight:700;display:inline-flex;align-items:center;gap:6px;">
                  ${renderTitleCategoryIcon(g.key, 18)}
                  <span>${t(g.labelDe, g.labelEn)}</span>
                </span>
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
        <span style="flex-shrink:0;font-weight:800;">i</span>
        <span>${esc(syncNote)}</span>
      </div>
    </div>

    <div class="grid-3" style="gap:12px;">
      ${groups.map((g) => {
        const list = titles.filter((ti) => String(ti.equipCategory || 'Etc').toLowerCase() === g.key.toLowerCase());
        return `
          <div class="card" style="padding:14px;border-top:2px solid ${g.color};">
            <h4 style="font-size:0.9rem;margin-bottom:10px;display:flex;align-items:center;gap:7px;">
              ${renderTitleCategoryIcon(g.key, 20)}
              <span>${t(g.labelDe, g.labelEn)} (${list.length})</span>
            </h4>
            ${list.length === 0
              ? `<div style="font-size:0.8em;color:var(--text-muted);">${t('Kein Titel in dieser Kategorie ausgerüstet.', 'No title equipped in this category.')}</div>`
              : `<div style="display:flex;flex-direction:column;gap:9px;">
                  ${list.map((ti) => {
                    const isEquippedDisplay = Boolean(c.title && sanitizeTitleDisplayText(ti.name).toLowerCase() === sanitizeTitleDisplayText(c.title).toLowerCase());
                    const equipStats = Array.isArray(ti.equipStats) ? ti.equipStats.filter(Boolean) : [];
                    const ownedStats = Array.isArray(ti.ownedStats) ? ti.ownedStats.filter(Boolean) : (Array.isArray(ti.bonusStats) ? ti.bonusStats.filter(Boolean) : []);
                    const info = classifyInGameTitle(ti.name, ti.grade || 'Common', titles);
                    return `
                      <div class="a2-title-card${isEquippedDisplay ? ' is-equipped' : ''}">
                        <div class="a2-title-card-stage">
                          ${renderInGameTitleCrest(ti.name, ti.grade || 'Common', titles, { size: 'card', showGradeTag: false })}
                        </div>
                        ${equipStats.length > 0
                          ? `<div class="a2-title-card-stats">
                              ${equipStats.map((st) => `<div class="a2-title-card-stat-row"><span class="a2-title-stat-pip" style="color:#fbbf24;"></span><span>${esc(st)}</span></div>`).join('')}
                            </div>`
                          : ''}
                        ${ownedStats.length > 0
                          ? `<div class="a2-title-card-stats" style="color:#86efac;">
                              ${ownedStats.map((st) => `<div class="a2-title-card-stat-row"><span class="a2-title-stat-pip" style="color:#4ade80;"></span><span>${esc(st)}</span></div>`).join('')}
                            </div>`
                          : ''}
                        <div class="a2-title-card-foot">
                          <span style="display:inline-flex;align-items:center;gap:6px;">
                            <span style="font-size:0.65rem;font-weight:700;letter-spacing:0.06em;text-transform:uppercase;color:${info.rarity?.text || '#94a3b8'};">${esc(info.tag)}</span>
                            ${isEquippedDisplay ? `<span class="a2-title-active-pill"><span class="a2-title-active-dot"></span>${t('Angezeigt', 'Displayed')}</span>` : ''}
                          </span>
                          ${ti.ownedPercent ? `<span>${t('Besitzrate', 'Owned by')}: <strong class="mono" style="color:var(--text-secondary);">${ti.ownedPercent}%</strong></span>` : ''}
                        </div>
                      </div>`;
                  }).join('')}
                </div>`}
          </div>`;
      }).join('')}
    </div>
  `;
}

const COMPARE_GEAR_SLOTS = [
  { key: 'mainhand', labelDe: 'Hauptwaffe', labelEn: 'Main Hand', rx: /main\s*hand|hauptwaffe|weapon\s*1/i, pos: [1] },
  { key: 'subhand', labelDe: 'Nebenwaffe', labelEn: 'Sub Hand', rx: /sub\s*hand|off\s*hand|nebenwaffe|guard|shield/i, pos: [2] },
  { key: 'helmet', labelDe: 'Helm', labelEn: 'Helmet', rx: /helm/i, pos: [3] },
  { key: 'torso', labelDe: 'Brustschutz', labelEn: 'Torso', rx: /torso|chest|brust|oberteil|cuirass|breastplate|jacket|tunic|robe/i, pos: [5] },
  { key: 'shoulder', labelDe: 'Schultern', labelEn: 'Shoulders', rx: /shoulder|pauldron|schulter/i, pos: [4] },
  { key: 'gloves', labelDe: 'Handschuhe', labelEn: 'Gloves', rx: /glove|gauntlet|handschuh/i, pos: [7] },
  { key: 'pants', labelDe: 'Beinschutz', labelEn: 'Pants', rx: /pant|greave|legging|hose|bein/i, pos: [6] },
  { key: 'boots', labelDe: 'Stiefel', labelEn: 'Boots', rx: /boot|shoe|sabaton|stiefel|schuh/i, pos: [8] },
  { key: 'cape', labelDe: 'Umhang', labelEn: 'Cape', rx: /cape|cloak|umhang/i, pos: [19, 9] },
  { key: 'belt', labelDe: 'Gürtel', labelEn: 'Belt', rx: /belt|g[üu]rtel/i, pos: [17, 15] },
  { key: 'necklace', labelDe: 'Halskette', labelEn: 'Necklace', rx: /neck|halskette/i, pos: [10] },
  { key: 'earring1', labelDe: 'Ohrring 1', labelEn: 'Earring 1', rx: /earring\s*1|ohrring\s*1/i, genericRx: /earring|ohrring/i, pos: [11] },
  { key: 'earring2', labelDe: 'Ohrring 2', labelEn: 'Earring 2', rx: /earring\s*2|ohrring\s*2/i, genericRx: /earring|ohrring/i, pos: [12] },
  { key: 'ring1', labelDe: 'Ring 1', labelEn: 'Ring 1', rx: /ring\s*1/i, genericRx: /^ring$/i, pos: [13] },
  { key: 'ring2', labelDe: 'Ring 2', labelEn: 'Ring 2', rx: /ring\s*2/i, genericRx: /^ring$/i, pos: [14] },
  { key: 'bracelet1', labelDe: 'Armband', labelEn: 'Bracelet', labelDeMulti: 'Armband 1', labelEnMulti: 'Bracelet 1', rx: /bracelet\s*1|armband\s*1/i, genericRx: /bracelet|armband/i, pos: [15, 16] },
  { key: 'bracelet2', labelDe: 'Armband 2', labelEn: 'Bracelet 2', rx: /bracelet\s*2|armband\s*2/i, genericRx: /bracelet|armband/i, pos: [16], optional: true },
  { key: 'amulet', labelDe: 'Amulett', labelEn: 'Amulet', rx: /amulet/i, pos: [22, 18] },
  { key: 'rune1', labelDe: 'Rune 1', labelEn: 'Rune 1', rx: /rune\s*1/i, genericRx: /^rune$/i, pos: [23, 19] },
  { key: 'rune2', labelDe: 'Rune 2', labelEn: 'Rune 2', rx: /rune\s*2/i, genericRx: /^rune$/i, pos: [24, 20] },
  { key: 'wings', labelDe: 'Flügel', labelEn: 'Wings', rx: /wing|fl[üu]gel/i, pos: [99] }
];

const COMPARE_DAEVANION_LORDS = [
  { key: 'nezekan', label: 'Nezekan', rx: /nezekan|justice|gerechtigkeit/i, id: 11 },
  { key: 'zikel', label: 'Zikel', rx: /zikel|destruction|zerst[öo]rung/i, id: 12 },
  { key: 'vaizel', label: 'Vaizel', rx: /vaizel|freedom|freiheit/i, id: 13 },
  { key: 'triniel', label: 'Triniel', rx: /triniel|death|tod/i, id: 14 },
  { key: 'azphel', label: 'Azphel', rx: /azphel|asfel/i, id: 16 },
  { key: 'ariel', label: 'Ariel', rx: /ariel/i, id: 15 },
  { key: 'marchutan', label: 'Marchutan', rx: /marchutan|destiny|schicksal/i, id: 17 }
];

function parseStatNumeric(raw) {
  if (raw === null || raw === undefined) return { val: 0, isPct: false, valid: false };
  const s = String(raw).trim();
  if (!s) return { val: 0, isPct: false, valid: false };
  const isPct = s.includes('%');
  const m = s.replace(/\s+/g, '').match(/[+-]?\d+(?:[.,]\d+)?/);
  if (!m) return { val: 0, isPct, valid: false };
  let numStr = m[0];
  if (numStr.includes(',') && !numStr.includes('.')) {
    const parts = numStr.split(',');
    numStr = parts[1] && parts[1].length === 3 ? parts.join('') : parts.join('.');
  } else if (numStr.includes(',') && numStr.includes('.')) {
    numStr = numStr.replace(/,/g, '');
  }
  const n = Number(numStr);
  return { val: Number.isFinite(n) ? n : 0, isPct, valid: Number.isFinite(n) };
}

function extractCoreStats(c, ctx) {
  const resPve = getSoulBindingReport(c, 'pve', ctx);
  const statEntries = Array.isArray(c?.stats) && c.stats.length > 0
    ? c.stats
    : (Array.isArray(c?.statList) ? c.statList : []);
  const eq = Array.isArray(c?.equipment) ? c.equipment : [];
  const arcanas = Array.isArray(c?.arcanas) ? c.arcanas : [];

  const BASE_ATTR_TYPES = new Set(['STR', 'DEX', 'INT', 'CON', 'AGI', 'WIS', 'ITEMLEVEL']);
  const acc = {
    directAttack: 0,
    directCrit: 0,
    directAccuracy: 0,
    directHp: 0,
    directDefense: 0,
    attackFlat: 0,
    attackPct: 0,
    critFlat: 0,
    critPct: 0,
    accuracyFlat: 0,
    accuracyPct: 0,
    hpFlat: 0,
    hpPct: 0,
    defenseFlat: 0,
    defensePct: 0,
    damageBoostPct: 0,
    pveDmgBoostPct: 0,
    pvpDmgBoostPct: 0,
    multiHitPct: 0,
    combatSpeedPct: 0,
    cooldownReductionPct: 0
  };

  const applyStatEntry = (rawId, rawName, numVal, isPct) => {
    if (!Number.isFinite(numVal) || numVal === 0) return;
    const id = String(rawId || '').trim().toLowerCase();
    const nm = String(rawName || '').trim().toLowerCase();
    const both = `${id} ${nm}`;

    // Skip base attribute points & unrelated resistances/penetrations
    if (/^(str|dex|int|con|agi|wis|might|dexterity|intelligence|constitution|precision|willpower|macht|agilit[äa]t|intelligenz|gesundheit|wille)$/.test(nm)) return;

    // Cooldown Reduction (often negative e.g. "Cooldown -6.6%" -> +6.6% CDR)
    if (id === 'cooltime' || id === 'cooldownreduction' || /cooldown|abklingzeit|cooltime/i.test(nm)) {
      acc.cooldownReductionPct += Math.abs(numVal);
      return;
    }
    // Combat Speed
    if (id === 'combatspeed' || /combat\s*speed|kampftempo|angriffstempo/i.test(nm)) {
      acc.combatSpeedPct += numVal;
      return;
    }
    // Multi-Hit Chance
    if (id === 'additionalhitrate' || /multi-?hit|mehrfachtreffer/i.test(nm)) {
      acc.multiHitPct += numVal;
      return;
    }
    // PvE Damage Boost (exclude Tolerance / Resist / Defense)
    if ((id === 'amplifypvedamage' || /pve.*(?:damage|schaden).*(?:boost|amplif|verst[äa]rk|bonus)/i.test(nm)) && !/toleran|resist|reduce|verringer/i.test(nm)) {
      acc.pveDmgBoostPct += numVal;
      return;
    }
    // PvP Damage Boost
    if ((id === 'amplifypvpdamage' || /pvp.*(?:damage|schaden).*(?:boost|amplif|verst[äa]rk|bonus)/i.test(nm)) && !/toleran|resist|reduce|verringer/i.test(nm)) {
      acc.pvpDmgBoostPct += numVal;
      return;
    }
    // General Damage Boost (exclude Weapon/Critical/Back/Front/Skill/Tolerance)
    if (id === 'amplifyalldamage' || (/^(?:damage\s*boost|schadensverst[äa]rkung|all\s*damage\s*boost)$/i.test(nm.trim()))) {
      acc.damageBoostPct += numVal;
      return;
    }
    // Attack Power (flat vs %)
    if ((id === 'weaponfixingdamage' || id === 'damageratio' || /(?:^|\b)(?:attack|angriffskraft|angriff)(?:\s*(?:power|increase|bonus|erh[öo]hung))?$/i.test(nm)) && !/pve|pvp|speed|tempo|back|front|r[üu]ck|boss/i.test(nm)) {
      if (isPct || id === 'damageratio' || /increase|erh[öo]hung/i.test(nm)) acc.attackPct += numVal;
      else acc.attackFlat += numVal;
      return;
    }
    // Critical Hit (exclude Critical Damage / Critical Resist / Tolerance)
    if ((id === 'critical' || /(?:crit(?:ical)?\s*(?:hit|rate|strike)|krit(?:\.|ischer)?\s*treffer)/i.test(nm)) && !/damage|schaden|resist|widerstand|toleran|defense|vert/i.test(nm)) {
      if (isPct || /increase|erh[öo]hung/i.test(nm)) acc.critPct += numVal;
      else acc.critFlat += numVal;
      return;
    }
    // Accuracy (exclude Status Effect / Abnormal Accuracy)
    if ((id === 'weaponaccuracy' || /(?:accuracy|pr[äa]zision|genauigkeit)/i.test(nm)) && !/status|abnormal|zustand|effekt/i.test(both)) {
      if (isPct || /increase|erh[öo]hung/i.test(nm)) acc.accuracyPct += numVal;
      else acc.accuracyFlat += numVal;
      return;
    }
    // Max HP (exclude Potion / Heal / Recovery / MP)
    if ((id === 'hp' || id === 'maxhp' || /^(?:max\.?\s*)?(?:hp|lp|lebenspunkte)(?:\s*(?:increase|erh[öo]hung|bonus))?$/i.test(nm)) && !/potion|trank|heal|heil|reg|recover|mp/i.test(nm)) {
      if (isPct || /increase|erh[öo]hung/i.test(nm)) acc.hpPct += numVal;
      else acc.hpFlat += numVal;
      return;
    }
    // Defense (exclude Magic Defense/Resist unless plain Defense)
    if ((id === 'defense' || /^(?:defense|verteidigung)(?:\s*(?:increase|erh[öo]hung|bonus))?$/i.test(nm)) && !/pvp|pve|magic|magie|crit|krit/i.test(nm)) {
      if (isPct || /increase|erh[öo]hung/i.test(nm)) acc.defensePct += numVal;
      else acc.defenseFlat += numVal;
    }
  };

  // 1. Parse c.stats (Base/Empyrean Attributes + subStats% + any direct combat stats)
  const attrList = [];
  for (const st of statEntries) {
    if (!st || typeof st !== 'object') continue;
    const stType = String(st.type || '').trim();
    const stName = String(st.name || stType).trim();
    const stVal = Number(st.value || 0);
    const typeUpper = stType.toUpperCase();

    if (typeUpper !== 'ITEMLEVEL' && !/item\s*level/i.test(stName)) {
      attrList.push({
        key: (stType || stName).toLowerCase(),
        type: stType,
        name: stName,
        value: stVal,
        subStats: Array.isArray(st.subStats) ? st.subStats : []
      });
    }

    // Parse derived % effects from statSecondList / subStats (e.g. "Attack increase +13.3%", "Cooldown -6.6%", "Combat Speed +5.1%")
    if (Array.isArray(st.subStats)) {
      for (const line of st.subStats) {
        const sp = splitStatString(String(line || ''));
        const parsed = parseStatNumeric(sp.value || line);
        if (parsed.valid) applyStatEntry('', sp.name || line, parsed.val, parsed.isPct);
      }
    }

    // Check for explicit non-base-attribute direct combat stats (e.g. if API provides real flat Attack/HP/Crit/Defense in c.stats)
    if (!BASE_ATTR_TYPES.has(typeUpper) && stVal > 0) {
      const low = `${stType} ${stName}`.toLowerCase();
      if (/attack\s*power|^attack$|angriffskraft/i.test(low) && !/might|str|destruction|zikel/i.test(low)) {
        acc.directAttack = Math.max(acc.directAttack, stVal);
      } else if (/crit(?:ical)?\s*(?:hit|rate)|krit.*treffer/i.test(low) && !/death|triniel|resist|damage/i.test(low)) {
        acc.directCrit = Math.max(acc.directCrit, stVal);
      } else if (/^accuracy$|pr[äa]zision|genauigkeit/i.test(low) && !/agi|freedom|vaizel/i.test(low)) {
        acc.directAccuracy = Math.max(acc.directAccuracy, stVal);
      } else if (/max\s*hp|^hp$|lebenspunkte/i.test(low) && !/con|life|yustiel/i.test(low)) {
        acc.directHp = Math.max(acc.directHp, stVal);
      } else if (/^defense$|verteidigung/i.test(low) && !/justice|nezekan/i.test(low)) {
        acc.directDefense = Math.max(acc.directDefense, stVal);
      }
    }
  }

  // 2. Aggregate real Equipment + Arcana stats (mainStats + subStats + manastones)
  const consumeItemStats = (item) => {
    if (!item || typeof item !== 'object') return;
    if (Array.isArray(item.mainStats)) {
      for (const ms of item.mainStats) {
        const pVal = parseStatNumeric(ms.value);
        const pExt = parseStatNumeric(ms.extra);
        const total = (pVal.valid ? pVal.val : 0) + (pExt.valid ? pExt.val : 0);
        applyStatEntry('', ms.name, total, pVal.isPct || pExt.isPct);
      }
    }
    if (Array.isArray(item.subStats) && item.subStats.length > 0) {
      for (const ss of item.subStats) {
        const parsed = parseStatNumeric(ss.value);
        if (parsed.valid) applyStatEntry(ss.id, ss.name, parsed.val, parsed.isPct);
      }
    } else if (Array.isArray(item.bonusStats)) {
      for (const line of item.bonusStats) {
        const sp = splitStatString(String(line || ''));
        const parsed = parseStatNumeric(sp.value || line);
        if (parsed.valid) applyStatEntry('', sp.name || line, parsed.val, parsed.isPct);
      }
    }
    if (Array.isArray(item.detailedManastones) && item.detailedManastones.length > 0) {
      for (const stone of item.detailedManastones) {
        const parsed = parseStatNumeric(stone.value);
        if (parsed.valid) applyStatEntry('', stone.name, parsed.val, parsed.isPct);
      }
    } else if (Array.isArray(item.manastones)) {
      for (const line of item.manastones) {
        const sp = splitStatString(String(line || ''));
        const parsed = parseStatNumeric(sp.value || line);
        if (parsed.valid) applyStatEntry('', sp.name || line, parsed.val, parsed.isPct);
      }
    }
  };
  eq.forEach(consumeItemStats);
  arcanas.forEach(consumeItemStats);

  const attackPower = acc.directAttack > 0
    ? Math.round(acc.directAttack)
    : (acc.attackFlat > 0 ? Math.round(acc.attackFlat * (1 + acc.attackPct / 100)) : 0);
  const critHit = acc.directCrit > 0
    ? Math.round(acc.directCrit)
    : (acc.critFlat > 0 ? Math.round(acc.critFlat * (1 + acc.critPct / 100)) : 0);
  const accuracy = acc.directAccuracy > 0
    ? Math.round(acc.directAccuracy)
    : (acc.accuracyFlat > 0 ? Math.round(acc.accuracyFlat * (1 + acc.accuracyPct / 100)) : 0);
  const maxHp = acc.directHp > 0
    ? Math.round(acc.directHp)
    : (acc.hpFlat > 0 ? Math.round(acc.hpFlat * (1 + acc.hpPct / 100)) : 0);
  const defense = acc.directDefense > 0
    ? Math.round(acc.directDefense)
    : (acc.defenseFlat > 0 ? Math.round(acc.defenseFlat * (1 + acc.defensePct / 100)) : 0);

  return {
    combatPower: Number(c?.combatPower || 0),
    itemLevel: computeItemLevel(c),
    soulBindingPve: Number(resPve?.overallScore || 0),
    level: Number(c?.level || 0),
    titlesOwned: Number(c?.titlesOwnedCount || (Array.isArray(c?.titles) ? c.titles.length : 0)),
    attackPower,
    attackFlat: Math.round(acc.attackFlat),
    attackPct: Number(acc.attackPct.toFixed(1)),
    critHit,
    critPct: Number(acc.critPct.toFixed(1)),
    accuracy,
    maxHp,
    defense,
    damageBoostPct: Number(acc.damageBoostPct.toFixed(1)),
    pveDmgBoostPct: Number(acc.pveDmgBoostPct.toFixed(1)),
    pvpDmgBoostPct: Number(acc.pvpDmgBoostPct.toFixed(1)),
    multiHitPct: Number(acc.multiHitPct.toFixed(1)),
    combatSpeedPct: Number(acc.combatSpeedPct.toFixed(1)),
    cooldownReductionPct: Number(acc.cooldownReductionPct.toFixed(1)),
    attrList,
    hasDeepGear: eq.some((e) => (Array.isArray(e?.mainStats) && e.mainStats.length > 0) || (Array.isArray(e?.subStats) && e.subStats.length > 0))
  };
}

function matchEquipmentForCompare(c) {
  const eq = Array.isArray(c?.equipment) ? c.equipment.filter(Boolean) : [];
  const used = new Set();
  const map = new Map();

  // Pass 1: Strict slot name match
  for (const spec of COMPARE_GEAR_SLOTS) {
    const hit = eq.find((e) => !used.has(e) && spec.rx.test(String(e.slot || '')));
    if (hit) {
      used.add(hit);
      map.set(spec.key, hit);
    }
  }
  // Pass 2: Generic slot name match (e.g. duplicate "Ring" / "Earring" / "Bracelet" / "Rune")
  for (const spec of COMPARE_GEAR_SLOTS) {
    if (map.has(spec.key) || !spec.genericRx) continue;
    const hit = eq.find((e) => !used.has(e) && spec.genericRx.test(String(e.slot || '')));
    if (hit) {
      used.add(hit);
      map.set(spec.key, hit);
    }
  }
  // Pass 3: SlotPos fallback
  for (const spec of COMPARE_GEAR_SLOTS) {
    if (map.has(spec.key)) continue;
    const hit = eq.find((e) => !used.has(e) && spec.pos.includes(Number(e.slotPos || 0)));
    if (hit) {
      used.add(hit);
      map.set(spec.key, hit);
    }
  }
  // Synthesize Wings from c.petWing if not present in c.equipment
  if (!map.has('wings') && c?.petWing?.wingName) {
    map.set('wings', {
      slot: 'Wings',
      slotPos: 99,
      itemName: c.petWing.wingName,
      rarity: c.petWing.wingGrade || 'Unique',
      iconUrl: c.petWing.wingIconUrl || '',
      itemLevel: 0,
      enchantLevel: 0,
      exceedLevel: 0,
      soulBindRate: 0,
      mainStats: [],
      subStats: [],
      detailedManastones: [],
      manastones: [],
      isSyntheticWing: true
    });
  }
  return map;
}

function countItemManastones(item) {
  if (!item) return 0;
  if (Array.isArray(item.detailedManastones) && item.detailedManastones.length > 0) return item.detailedManastones.length;
  if (Array.isArray(item.manastones) && item.manastones.length > 0) return item.manastones.length;
  return 0;
}

function formatCompareDeltaBadge(diff, ctx, { suffix = '', decimals = 0, neutralZero = true } = {}) {
  const rounded = decimals > 0 ? Number(diff.toFixed(decimals)) : Math.round(diff);
  if (rounded === 0) {
    return `<span class="a2-cmp-delta is-zero">${neutralZero ? '0' : `0${suffix}`}</span>`;
  }
  const cls = rounded > 0 ? 'is-pos' : 'is-neg';
  const sign = rounded > 0 ? '+' : '';
  const txt = decimals > 0 ? rounded.toFixed(decimals) : fmtNum(ctx, rounded);
  return `<span class="a2-cmp-delta ${cls}">${sign}${txt}${suffix}</span>`;
}

function renderComparePieceDetailColumn(item, ownerName, ownerCol, ctx) {
  const t = ctx.t || ((de, en) => en);
  const isEn = resolveEffectiveLang(ctx) === 'en';
  if (!item) {
    return `
      <div class="panel" style="padding:10px 12px;border-style:dashed;opacity:0.65;">
        <div style="font-size:0.74rem;font-weight:800;color:${ownerCol};margin-bottom:4px;">${esc(ownerName)}</div>
        <div class="muted" style="font-size:0.74rem;">${t('Kein Item ausgerüstet.', 'No item equipped.')}</div>
      </div>`;
  }
  const r = strictRarity(item.rarity);
  const mainStats = Array.isArray(item.mainStats) ? item.mainStats : [];
  const subStats = Array.isArray(item.subStats) && item.subStats.length > 0
    ? item.subStats
    : (Array.isArray(item.bonusStats) ? item.bonusStats.map((line) => {
        const sp = splitStatString(line);
        return { name: sp.name, value: sp.value, isAdded: false };
      }) : []);
  const subSkills = extractSubSkills(item);
  const stones = Array.isArray(item.detailedManastones) && item.detailedManastones.length > 0
    ? item.detailedManastones
    : (Array.isArray(item.manastones) ? item.manastones.map((m) => {
        const sp = splitStatString(m);
        return { name: sp.name, value: sp.value, iconUrl: '' };
      }) : []);
  const acc = isAccessorySlot(item.slot);
  const ench = Number(item.enchantLevel || 0);
  const exc = Number(item.exceedLevel || 0);
  const ilvl = Number(item.itemLevel || 0);
  const sb = Number(item.soulBindRate || 0);

  return `
    <div class="panel" style="padding:10px 12px;border-color:${r.border};background:rgba(12,17,30,0.88);display:flex;flex-direction:column;gap:8px;min-width:0;">
      <div style="display:flex;align-items:center;gap:8px;min-width:0;">
        ${item.iconUrl
          ? `<img src="${esc(item.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:34px;height:34px;border-radius:7px;border:1.5px solid ${r.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
          : `<div style="width:34px;height:34px;border-radius:7px;border:1.5px solid ${r.border};display:grid;place-items:center;color:${r.text};flex-shrink:0;">◈</div>`}
        <div style="min-width:0;flex:1;">
          <div style="font-size:0.66rem;font-weight:800;color:${ownerCol};text-transform:uppercase;letter-spacing:0.05em;">${esc(ownerName)}</div>
          <div style="font-size:0.82rem;font-weight:800;color:${r.text};line-height:1.22;word-break:break-word;">
            ${ench > 0 ? `+${ench} ` : ''}${esc(item.itemName)}
          </div>
          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;font-size:0.68rem;color:var(--text-secondary);margin-top:2px;">
            <span>${r.label}</span>
            ${ilvl > 0 ? `<span class="mono">iLvl ${ilvl}${item.bonusItemLevel ? ` (+${item.bonusItemLevel})` : ''}</span>` : ''}
            ${exc > 0 ? `<span class="mono" style="color:#7dd3fc;">♦ Exceed +${exc}</span>` : ''}
            ${sb > 0 ? `<span class="mono" style="color:#fbbf24;">SB ${sb}%</span>` : ''}
          </div>
        </div>
      </div>

      ${mainStats.length > 0 ? `
        <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:6px;">
          <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#94a3b8;margin-bottom:3px;">
            ${t('Basis- & Exceed-Werte', 'Main & Exceed Stats')}
          </div>
          <div style="display:flex;flex-direction:column;gap:2px;font-size:0.73rem;">
            ${mainStats.map((st) => {
              const rawExtra = String(st.extra || '').trim();
              const hasExtra = rawExtra && rawExtra !== '0' && rawExtra !== '0%' && rawExtra !== '+0';
              const rawVal = String(st.value || '').trim();
              const valIsZero = !rawVal || rawVal === '0' || rawVal === '0%' || rawVal === '+0';
              const disp = st.isExceed
                ? (valIsZero && hasExtra ? rawExtra.replace(/^\+/, '') : `${rawVal}${hasExtra ? ` (+${rawExtra.replace(/^\+/, '')})` : ''}`)
                : `${rawVal}${hasExtra ? ` (+${rawExtra.replace(/^\+/, '')})` : ''}`;
              return `
                <div style="display:flex;justify-content:space-between;gap:8px;color:${st.isExceed ? '#fb923c' : '#e2e8f0'};">
                  <span>${st.isExceed ? '♦ ' : ''}${esc(translateGearStatName(st.name, isEn))}</span>
                  <span class="mono" style="font-weight:700;">${esc(disp)}</span>
                </div>`;
            }).join('')}
          </div>
        </div>` : ''}

      ${(subStats.length > 0 || subSkills.length > 0) ? `
        <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:6px;">
          <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#38bdf8;margin-bottom:3px;">
            ✦ ${t('Soul Imprint & Bonus-Werte', 'Soul Imprint & Bonus Stats')}
          </div>
          <div style="display:flex;flex-direction:column;gap:2px;font-size:0.73rem;">
            ${subStats.map((sub) => `
              <div style="display:flex;justify-content:space-between;gap:8px;color:${sub.isAdded ? '#e9d5ff' : '#cbd5e1'};${sub.isAdded ? 'background:rgba(139,92,246,0.16);padding:2px 6px;border-radius:5px;border:1px solid rgba(167,139,250,0.35);' : ''}">
                <span>${sub.isAdded ? '✦ ' : '• '}${esc(translateGearStatName(sub.name, isEn))}</span>
                ${sub.value ? `<span class="mono" style="font-weight:700;">${esc(sub.value)}</span>` : ''}
              </div>`).join('')}
            ${subSkills.map((sk) => `
              <div style="display:flex;justify-content:space-between;gap:8px;color:#7dd3fc;">
                <span>✦ ${esc(sk.skillName)}</span>
                <span class="mono" style="font-weight:800;">+${sk.bonusLevel}</span>
              </div>`).join('')}
          </div>
        </div>` : ''}

      ${(stones.length > 0 || item.theostoneName) ? `
        <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:6px;">
          <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#fbbf24;margin-bottom:4px;">
            ${acc ? '◈ Soulstones' : '◆ Manastones'} (${stones.length})
          </div>
          ${stones.length > 0 ? `
            <div style="display:flex;flex-wrap:wrap;gap:4px;">
              ${stones.map((m) => `
                <span class="pill" style="font-size:0.67rem;padding:2px 7px;background:rgba(15,23,42,0.85);border-color:rgba(148,163,184,0.28);">
                  ${esc(translateGearStatName(m.name, isEn))}${m.value ? ` <strong class="mono" style="color:#f8fafc;">${esc(m.value)}</strong>` : ''}
                </span>`).join('')}
            </div>` : ''}
          ${item.theostoneName ? `<div style="margin-top:5px;font-size:0.71rem;color:#38bdf8;">✦ ${esc(item.theostoneName)}</div>` : ''}
        </div>` : ''}
    </div>`;
}

function renderCompareTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const isEn = resolveEffectiveLang(ctx) === 'en';

  // Candidate pool: Open Tabs first, then current char, Roster, Pinned, Search results
  const poolMap = new Map();
  const addCand = (ch) => {
    if ((!ch?.id && !ch?.name) || isDemoCharacter(ch)) return;
    const id = String(ch.id || ch.name);
    const existing = poolMap.get(id);
    if (!existing || ((ch.equipment?.length || 0) > (existing.equipment?.length || 0))) {
      poolMap.set(id, ch);
    }
  };
  for (const tab of ui.openTabs) {
    addCand(tab.detail || {
      id: tab.id,
      name: tab.name,
      server: tab.server,
      serverId: tab.serverId,
      region: tab.region,
      className: tab.className,
      combatPower: tab.combatPower,
      profileImageUrl: tab.profileImageUrl
    });
  }
  if (c) addCand(c);
  for (const det of Object.values(ui.compareDetails || {})) addCand(det);
  for (const r of ui.roster) addCand(r);
  for (const p of ui.pinned) addCand(p);
  for (const s of ui.results) addCand(s);
  const candidates = Array.from(poolMap.values());

  const idA = String(ui.compareIds[0] || c?.id || ui.openTabs[0]?.id || '');
  let idB = String(ui.compareIds[1] || '');
  if (!idB && ui.openTabs.length >= 2) {
    const otherTab = ui.openTabs.find((tab) => String(tab.id) !== idA);
    if (otherTab) idB = String(otherTab.id);
  }
  const resolveChar = (id) => {
    if (!id) return null;
    return ui.compareDetails[id]
      || (c && String(c.id || c.name) === id ? c : null)
      || ui.openTabs.find((tab) => String(tab.id) === id)?.detail
      || poolMap.get(id)
      || null;
  };
  const a = resolveChar(idA);
  const b = resolveChar(idB);
  const isHydratingAny = ui.compareLoadingIds.has(idA) || ui.compareLoadingIds.has(idB);

  const renderDeepComparisonBody = () => {
    if (!a || !b) {
      return `
        <div class="card" style="padding:32px 24px;text-align:center;color:var(--text-muted);">
          <div style="font-size:1rem;font-weight:700;color:var(--text-primary);margin-bottom:6px;">
            ⇄ ${t('Zwei Charaktere für den Tiefenvergleich auswählen', 'Select Two Characters for Deep Comparison')}
          </div>
          <div style="font-size:0.83rem;max-width:560px;margin:0 auto;">
            ${t(
              'Öffne mindestens zwei Charaktere in den oberen Armory-Tabs (oder wähle sie in den Dropdowns oben aus), um Stats, alle 20 Ausrüstungs-Slots, 6 Arcanas, 7 Daevanion-Boards und Skills/Stigmas nebeneinander zu vergleichen.',
              'Open two or more characters in the Armory tabs above (or choose them in the dropdowns above) to compare core stats, all 20 gear slots, 6 Arcanas, 7 Daevanion boards, and Skills/Stigmas side-by-side.'
            )}
          </div>
        </div>`;
    }

    const colA = getClassColor(ctx, a.className);
    const colB = getClassColor(ctx, b.className);
    const statsA = extractCoreStats(a, ctx);
    const statsB = extractCoreStats(b, ctx);
    const intelA = ui.kiskCharCache[makeKiskCharKey(a)];
    const intelB = ui.kiskCharCache[makeKiskCharKey(b)];
    const bdA = computeCombatPowerBreakdown(a, intelA, ctx);
    const bdB = computeCombatPowerBreakdown(b, intelB, ctx);
    const eqMapA = matchEquipmentForCompare(a);
    const eqMapB = matchEquipmentForCompare(b);
    const hasBracelet2 = Boolean(eqMapA.get('bracelet2') || eqMapB.get('bracelet2'));
    const activeGearSlots = COMPARE_GEAR_SLOTS.filter((s) => !s.optional || hasBracelet2);
    const sec = ui.compareSection || 'all';
    const showSec = (key) => sec === 'all' || sec === key;

    // 1. Core Stats & CP Breakdown
    const coreRows = [
      { label: 'Combat Power', va: statsA.combatPower, vb: statsB.combatPower, bold: true },
      { label: 'Item Level', va: statsA.itemLevel, vb: statsB.itemLevel, bold: true },
      { label: 'Soul Binding Rate (PvE)', va: statsA.soulBindingPve, vb: statsB.soulBindingPve, suffix: '%' },
      { label: 'Level', va: statsA.level, vb: statsB.level },
      { label: t('Titel gesammelt', 'Titles'), va: statsA.titlesOwned, vb: statsB.titlesOwned },
      { label: t('Angriffskraft (Ausrüstung + %)', 'Attack Power (Gear + %)'), va: statsA.attackPower, vb: statsB.attackPower, noteA: statsA.attackPct > 0 ? `+${statsA.attackPct}%` : '', noteB: statsB.attackPct > 0 ? `+${statsB.attackPct}%` : '' },
      { label: t('Krit. Treffer', 'Critical Hit'), va: statsA.critHit, vb: statsB.critHit, noteA: statsA.critPct > 0 ? `+${statsA.critPct}%` : '', noteB: statsB.critPct > 0 ? `+${statsB.critPct}%` : '' },
      { label: t('Präzision', 'Accuracy'), va: statsA.accuracy, vb: statsB.accuracy },
      { label: 'Max HP', va: statsA.maxHp, vb: statsB.maxHp },
      { label: t('Verteidigung', 'Defense'), va: statsA.defense, vb: statsB.defense },
      { label: t('Schadensverstärkung (Alle)', 'Damage Boost (All)'), va: statsA.damageBoostPct, vb: statsB.damageBoostPct, suffix: '%', decimals: 1 },
      { label: t('PvE-Schadensverstärkung', 'PvE Damage Boost'), va: statsA.pveDmgBoostPct, vb: statsB.pveDmgBoostPct, suffix: '%', decimals: 1 },
      { label: t('PvP-Schadensverstärkung', 'PvP Damage Boost'), va: statsA.pvpDmgBoostPct, vb: statsB.pvpDmgBoostPct, suffix: '%', decimals: 1 },
      { label: t('Mehrfachtrefferchance', 'Multi-Hit Chance'), va: statsA.multiHitPct, vb: statsB.multiHitPct, suffix: '%', decimals: 1 },
      { label: t('Kampftempo', 'Combat Speed'), va: statsA.combatSpeedPct, vb: statsB.combatSpeedPct, suffix: '%', decimals: 1 },
      { label: t('Abklingzeitverringerung', 'Cooldown Reduction'), va: statsA.cooldownReductionPct, vb: statsB.cooldownReductionPct, suffix: '%', decimals: 1 }
    ];

    // Match PlayNC Base & Empyrean Lord Attributes
    const attrKeys = [];
    const attrSeen = new Set();
    const mapAttrA = new Map();
    const mapAttrB = new Map();
    for (const at of statsA.attrList) {
      mapAttrA.set(at.key, at);
      if (!attrSeen.has(at.key)) { attrSeen.add(at.key); attrKeys.push(at.key); }
    }
    for (const at of statsB.attrList) {
      mapAttrB.set(at.key, at);
      if (!attrSeen.has(at.key)) { attrSeen.add(at.key); attrKeys.push(at.key); }
    }

    // 2. Equipment Summary Totals across all 20 slots
    let sumEnchA = 0, sumEnchB = 0, sumExcA = 0, sumExcB = 0, sumStonesA = 0, sumStonesB = 0, sumSbA = 0, sumSbB = 0, cntSbA = 0, cntSbB = 0, heroicA = 0, heroicB = 0;
    for (const slot of activeGearSlots) {
      const ia = eqMapA.get(slot.key);
      const ib = eqMapB.get(slot.key);
      if (ia && !ia.isSyntheticWing) {
        sumEnchA += Number(ia.enchantLevel || 0);
        sumExcA += Number(ia.exceedLevel || 0);
        sumStonesA += countItemManastones(ia);
        if (Number(ia.soulBindRate || 0) > 0) { sumSbA += Number(ia.soulBindRate); cntSbA++; }
        if (strictRarity(ia.rarity).key === 'heroic') heroicA++;
      }
      if (ib && !ib.isSyntheticWing) {
        sumEnchB += Number(ib.enchantLevel || 0);
        sumExcB += Number(ib.exceedLevel || 0);
        sumStonesB += countItemManastones(ib);
        if (Number(ib.soulBindRate || 0) > 0) { sumSbB += Number(ib.soulBindRate); cntSbB++; }
        if (strictRarity(ib.rarity).key === 'heroic') heroicB++;
      }
    }
    const avgSbA = cntSbA > 0 ? Math.round(sumSbA / cntSbA) : 0;
    const avgSbB = cntSbB > 0 ? Math.round(sumSbB / cntSbB) : 0;

    // 3. Arcanas Matching (6 Tarot Slots)
    const matchArcanas = (ch) => {
      const list = Array.isArray(ch?.arcanas) ? ch.arcanas.filter(Boolean) : [];
      const used = new Set();
      return ARCANA_SLOT_ORDER.map((meta) => {
        const hit = list.find((x) => !used.has(x) && Number(x.slotPos) === meta.pos)
          || list.find((x) => {
            if (used.has(x)) return false;
            const sl = String(x.slot || '').toLowerCase();
            return sl.includes(meta.key.toLowerCase()) || sl.includes(meta.labelDe.toLowerCase()) || sl.includes(meta.labelEn.toLowerCase());
          })
          || null;
        if (hit) used.add(hit);
        return { meta, item: hit };
      });
    };
    const arcA = matchArcanas(a);
    const arcB = matchArcanas(b);
    const summarizeArcanaSets = (ch) => {
      const list = Array.isArray(ch?.arcanas) ? ch.arcanas.filter(Boolean) : [];
      const sets = new Map();
      for (const item of list) {
        if (!item.setName) continue;
        sets.set(item.setName, Number(item.setEquippedCount || 0) || ((sets.get(item.setName) || 0) + 1));
      }
      return Array.from(sets.entries()).map(([name, count]) => ({ name, count }));
    };
    const arcSetsA = summarizeArcanaSets(a);
    const arcSetsB = summarizeArcanaSets(b);

    // 4. Daevanion Boards (7 Empyrean Lords)
    const matchDaevBoards = (ch) => {
      const list = Array.isArray(ch?.daevanionBoards) ? ch.daevanionBoards : [];
      const out = new Map();
      for (const lord of COMPARE_DAEVANION_LORDS) {
        const hit = list.find((bd) => lord.rx.test(String(bd.name || '')) || Number(bd.id) === lord.id) || null;
        out.set(lord.key, hit);
      }
      return out;
    };
    const daevA = matchDaevBoards(a);
    const daevB = matchDaevBoards(b);
    const totalDaevA = COMPARE_DAEVANION_LORDS.reduce((s, l) => s + Number(daevA.get(l.key)?.openNodeCount || 0), 0);
    const totalDaevB = COMPARE_DAEVANION_LORDS.reduce((s, l) => s + Number(daevB.get(l.key)?.openNodeCount || 0), 0);
    const totalDaevMaxA = COMPARE_DAEVANION_LORDS.reduce((s, l) => s + Number(daevA.get(l.key)?.totalNodeCount || 0), 0);
    const totalDaevMaxB = COMPARE_DAEVANION_LORDS.reduce((s, l) => s + Number(daevB.get(l.key)?.totalNodeCount || 0), 0);

    // 5. Skills & Stigmas Pairing
    const splitSkills = (ch) => {
      const all = Array.isArray(ch?.skills) ? ch.skills : [];
      const stigmasRaw = Array.isArray(ch?.stigmaSkills) && ch.stigmaSkills.length > 0
        ? ch.stigmaSkills
        : all.filter((s) => /^(dp|stigma)$/i.test(String(s.category || '')));
      const stigmas = stigmasRaw.filter((s) => s.equipped && Number(s.skillLevel || 0) > 0);
      const active = all.filter((s) => !/^(dp|stigma|passive)$/i.test(String(s.category || '')));
      const passive = all.filter((s) => /passive/i.test(String(s.category || '')));
      return { stigmas, active, passive };
    };
    const skA = splitSkills(a);
    const skB = splitSkills(b);
    const pairSkillLists = (listA, listB) => {
      const map = new Map();
      const keyOf = (s) => {
        const idNum = Number(s?.id || 0);
        if (idNum > 0) return `id:${idNum}`;
        return `nm:${normalizeSkillMatchKey(s?.name || '')}`;
      };
      for (const s of listA) {
        const k = keyOf(s);
        map.set(k, { key: k, name: s.name, iconUrl: s.iconUrl || '', a: s, b: null });
      }
      for (const s of listB) {
        const k = keyOf(s);
        const byNameKey = !map.has(k)
          ? Array.from(map.keys()).find((mk) => normalizeSkillMatchKey(map.get(mk)?.name) === normalizeSkillMatchKey(s.name))
          : null;
        const targetKey = byNameKey || k;
        if (map.has(targetKey)) {
          const entry = map.get(targetKey);
          entry.b = s;
          if (!entry.iconUrl && s.iconUrl) entry.iconUrl = s.iconUrl;
        } else {
          map.set(targetKey, { key: targetKey, name: s.name, iconUrl: s.iconUrl || '', a: null, b: s });
        }
      }
      return Array.from(map.values()).sort((x, y) => {
        const bothX = x.a && x.b ? 1 : 0;
        const bothY = y.a && y.b ? 1 : 0;
        if (bothX !== bothY) return bothY - bothX;
        const maxLvX = Math.max(Number(x.a?.skillLevel || 0), Number(x.b?.skillLevel || 0));
        const maxLvY = Math.max(Number(y.a?.skillLevel || 0), Number(y.b?.skillLevel || 0));
        if (maxLvX !== maxLvY) return maxLvY - maxLvX;
        return String(x.name || '').localeCompare(String(y.name || ''));
      });
    };
    const pairedStigmas = pairSkillLists(skA.stigmas, skB.stigmas);
    const pairedActive = pairSkillLists(skA.active, skB.active);
    const pairedPassive = pairSkillLists(skA.passive, skB.passive);
    const totalStigmaLvA = skA.stigmas.reduce((s, x) => s + Number(x.skillLevel || 0), 0);
    const totalStigmaLvB = skB.stigmas.reduce((s, x) => s + Number(x.skillLevel || 0), 0);
    const totalActiveLvA = skA.active.reduce((s, x) => s + Number(x.skillLevel || 0), 0);
    const totalActiveLvB = skB.active.reduce((s, x) => s + Number(x.skillLevel || 0), 0);

    const renderGearCell = (item, alignRight) => {
      if (!item) {
        return `<div class="muted" style="font-size:0.75rem;${alignRight ? 'text-align:right;width:100%;' : ''}">— ${t('Leer', 'Empty')} —</div>`;
      }
      const r = strictRarity(item.rarity);
      const ench = Number(item.enchantLevel || 0);
      const exc = Number(item.exceedLevel || 0);
      const ilvl = Number(item.itemLevel || 0);
      const sb = Number(item.soulBindRate || 0);
      const stones = countItemManastones(item);
      const iconHtml = item.iconUrl
        ? `<img src="${esc(item.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:32px;height:32px;border-radius:6px;border:1.5px solid ${r.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
        : `<div style="width:32px;height:32px;border-radius:6px;border:1.5px solid ${r.border};display:grid;place-items:center;color:${r.text};font-size:0.8rem;flex-shrink:0;">◈</div>`;
      const metaHtml = `
        <div style="min-width:0;flex:1;${alignRight ? 'text-align:right;' : ''}">
          <div style="font-weight:700;font-size:0.79rem;color:${r.text};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(item.itemName)}">
            ${ench > 0 ? `<span class="mono">+${ench}</span> ` : ''}${esc(item.itemName)}
          </div>
          <div style="display:flex;align-items:center;${alignRight ? 'justify-content:flex-end;' : ''}gap:5px;flex-wrap:wrap;font-size:0.67rem;color:var(--text-secondary);margin-top:2px;">
            ${ilvl > 0 ? `<span class="mono" style="color:#fbbf24;">iLvl ${ilvl}</span>` : `<span style="color:${r.text};">${r.label}</span>`}
            ${exc > 0 ? `<span class="mono" style="color:#7dd3fc;">♦+${exc}</span>` : ''}
            ${sb > 0 ? `<span class="mono" style="color:#fde68a;">SB ${sb}%</span>` : ''}
            ${stones > 0 ? `<span class="mono muted">◆${stones}</span>` : ''}
          </div>
        </div>`;
      return `<div class="a2-cmp-gear-cell" style="${alignRight ? 'flex-direction:row-reverse;' : ''}">${iconHtml}${metaHtml}</div>`;
    };

    const miniChip = (prefix, diff, suffix = '') => {
      if (diff === 0) return '';
      const cls = diff > 0 ? 'is-pos' : 'is-neg';
      return `<span class="a2-cmp-mini-chip ${cls}">${prefix} ${diff > 0 ? '+' : ''}${diff}${suffix}</span>`;
    };

    // 6. Actionable Upgrade Checklist: Concrete Gaps Where B Beats A (and A Beats B if A is ahead)
    const rarityRankOf = (rar) => ({ common: 1, rare: 2, special: 3, unique: 4, heroic: 5 }[strictRarity(rar).key] || 1);

    const buildDirectionalGaps = (src, ref, srcEqMap, refEqMap, srcArc, refArc, srcArcSets, refArcSets, srcDaev, refDaev, isReverse) => {
      // Gear Gaps
      const gearGaps = [];
      for (const slot of activeGearSlots) {
        const iSrc = srcEqMap.get(slot.key) || null;
        const iRef = refEqMap.get(slot.key) || null;
        if (!iRef) continue;
        const slotLabel = (slot.key === 'bracelet1' && hasBracelet2)
          ? t(slot.labelDeMulti, slot.labelEnMulti)
          : t(slot.labelDe, slot.labelEn);
        const diffs = [];
        let weight = 0;

        if (!iSrc) {
          diffs.push({ text: t('Slot leer → ausgerüstet', 'Empty → Equipped'), color: '#f87171' });
          weight += 120;
        } else {
          const rSrc = strictRarity(iSrc.rarity);
          const rRef = strictRarity(iRef.rarity);
          if (rarityRankOf(iRef.rarity) > rarityRankOf(iSrc.rarity)) {
            diffs.push({ text: `${rSrc.label} → ${rRef.label}`, color: rRef.text });
            weight += 65;
          }
          const eSrc = Number(iSrc.enchantLevel || 0);
          const eRef = Number(iRef.enchantLevel || 0);
          if (eRef > eSrc) {
            diffs.push({ text: `+${eSrc} → +${eRef}`, color: '#fbbf24' });
            weight += (eRef - eSrc) * 14;
          }
          const xSrc = Number(iSrc.exceedLevel || 0);
          const xRef = Number(iRef.exceedLevel || 0);
          if (xRef > xSrc) {
            diffs.push({ text: `♦${xSrc} → ♦${xRef}`, color: '#7dd3fc' });
            weight += (xRef - xSrc) * 28;
          }
          const ilSrc = Number(iSrc.itemLevel || 0);
          const ilRef = Number(iRef.itemLevel || 0);
          if (ilRef > ilSrc) {
            diffs.push({ text: `iLvl ${ilSrc} → ${ilRef} (+${ilRef - ilSrc})`, color: '#fde68a' });
            weight += Math.min(60, (ilRef - ilSrc) * 1.2);
          }
          if (!isExcludedFromSoulBinding(iRef) && !iRef.isSyntheticWing) {
            const sbSrc = Number(iSrc.soulBindRate || 0);
            const sbRef = Number(iRef.soulBindRate || 0);
            if (sbRef > 0 && sbRef - sbSrc >= 2) {
              diffs.push({ text: `SB ${sbSrc}% → ${sbRef}% (+${sbRef - sbSrc}%)`, color: '#c084fc' });
              weight += (sbRef - sbSrc) * 1.5;
            }
          }
          if (!iRef.isSyntheticWing) {
            const stSrc = countItemManastones(iSrc);
            const stRef = countItemManastones(iRef);
            if (stRef > stSrc) {
              diffs.push({ text: `◆${stSrc} → ◆${stRef} (+${stRef - stSrc})`, color: '#4ade80' });
              weight += (stRef - stSrc) * 16;
            }
          }
        }

        if (diffs.length > 0) {
          gearGaps.push({
            slotKey: slot.key,
            slotLabel,
            refItem: iRef,
            srcItem: iSrc,
            diffs,
            weight
          });
        }
      }
      gearGaps.sort((x, y) => y.weight - x.weight);

      // Daevanion Gaps
      const daevGaps = [];
      for (const lord of COMPARE_DAEVANION_LORDS) {
        const oSrc = Number(srcDaev.get(lord.key)?.openNodeCount || 0);
        const oRef = Number(refDaev.get(lord.key)?.openNodeCount || 0);
        const maxRef = Number(refDaev.get(lord.key)?.totalNodeCount || 0);
        if (oRef > oSrc) {
          daevGaps.push({
            lord: lord.label,
            oSrc,
            oRef,
            diff: oRef - oSrc,
            maxRef
          });
        }
      }
      daevGaps.sort((x, y) => y.diff - x.diff);

      // Arcana Gaps (per 6 Tarot slots + Set Bonus count)
      const arcanaGaps = [];
      for (let i = 0; i < ARCANA_SLOT_ORDER.length; i++) {
        const meta = ARCANA_SLOT_ORDER[i];
        const aSrc = srcArc[i]?.item || null;
        const aRef = refArc[i]?.item || null;
        if (!aRef) continue;
        const diffs = [];
        if (!aSrc) {
          diffs.push({ text: t('Leer → ausgerüstet', 'Empty → Equipped'), color: '#f87171' });
        } else {
          if (rarityRankOf(aRef.rarity) > rarityRankOf(aSrc.rarity)) {
            const rSrc = strictRarity(aSrc.rarity);
            const rRef = strictRarity(aRef.rarity);
            diffs.push({ text: `${rSrc.label} → ${rRef.label}`, color: rRef.text });
          }
          const eSrc = Number(aSrc.enchantLevel || 0);
          const eRef = Number(aRef.enchantLevel || 0);
          if (eRef > eSrc) diffs.push({ text: `+${eSrc} → +${eRef}`, color: '#fbbf24' });
          const xSrc = Number(aSrc.exceedLevel || 0);
          const xRef = Number(aRef.exceedLevel || 0);
          if (xRef > xSrc) diffs.push({ text: `♦${xSrc} → ♦${xRef}`, color: '#7dd3fc' });
        }
        if (diffs.length > 0) {
          arcanaGaps.push({
            slotLabel: t(meta.labelDe, meta.labelEn),
            refItem: aRef,
            diffs
          });
        }
      }
      const arcSetGaps = [];
      const srcSetMap = new Map(srcArcSets.map((s) => [String(s.name || '').toLowerCase(), s.count]));
      for (const sRef of refArcSets) {
        const cntSrc = srcSetMap.get(String(sRef.name || '').toLowerCase()) || 0;
        if (sRef.count > cntSrc) {
          arcSetGaps.push({ name: sRef.name, cntSrc, cntRef: sRef.count });
        }
      }

      // Stigma & Active Skill Gaps
      const skillGaps = [];
      const collectSkillGaps = (paired, isStigma) => {
        for (const row of paired) {
          const itemSrc = isReverse ? row.b : row.a;
          const itemRef = isReverse ? row.a : row.b;
          const lvSrc = Number(itemSrc?.skillLevel || 0);
          const lvRef = Number(itemRef?.skillLevel || 0);
          if (lvRef > lvSrc) {
            skillGaps.push({
              name: row.name || itemRef?.name || 'Skill',
              iconUrl: row.iconUrl || itemRef?.iconUrl || '',
              isStigma,
              lvSrc,
              lvRef,
              diff: lvRef - lvSrc
            });
          }
        }
      };
      collectSkillGaps(pairedStigmas, true);
      collectSkillGaps(pairedActive, false);
      skillGaps.sort((x, y) => (Number(y.isStigma) - Number(x.isStigma)) || (y.diff - x.diff) || (y.lvRef - x.lvRef));

      const totalCount = gearGaps.length + daevGaps.length + arcanaGaps.length + arcSetGaps.length + skillGaps.length;
      return { gearGaps, daevGaps, arcanaGaps, arcSetGaps, skillGaps, totalCount };
    };

    const gapsBOverA = buildDirectionalGaps(a, b, eqMapA, eqMapB, arcA, arcB, arcSetsA, arcSetsB, daevA, daevB, false);
    const gapsAOverB = buildDirectionalGaps(b, a, eqMapB, eqMapA, arcB, arcA, arcSetsB, arcSetsA, daevB, daevA, true);

    const renderUpgradeChecklistGrid = (g, targetName, refName, refCol) => `
      <div style="display:grid;grid-template-columns:repeat(2, minmax(0, 1fr));gap:10px;" class="a2-cmp-gap-grid">
        <!-- 1. Gear Gaps -->
        <div class="panel" style="padding:10px 12px;border-color:rgba(251,191,36,0.28);background:rgba(9,13,24,0.72);">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:7px;">
            <span style="font-size:0.78rem;font-weight:800;color:#fbbf24;">⚔ ${t('Ausrüstungs-Lücken', 'Gear Gaps')}</span>
            <span class="pill mono" style="font-size:0.66rem;padding:1px 7px;">${g.gearGaps.length} ${t('Slots', 'slots')}</span>
          </div>
          ${g.gearGaps.length === 0
            ? `<div style="font-size:0.74rem;color:#4ade80;">✓ ${t(`${targetName} ist bei allen Ausrüstungs-Slots gleichauf oder vorne.`, `${targetName} matches or leads across all equipment slots.`)}</div>`
            : `<div style="display:flex;flex-direction:column;gap:5px;max-height:290px;overflow-y:auto;padding-right:2px;">
                ${g.gearGaps.map((gg) => {
                  const rr = strictRarity(gg.refItem.rarity);
                  return `
                    <div style="display:flex;align-items:center;gap:8px;padding:5px 7px;border-radius:7px;background:rgba(15,23,42,0.72);border:1px solid rgba(148,163,184,0.16);">
                      ${gg.refItem.iconUrl
                        ? `<img src="${esc(gg.refItem.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:26px;height:26px;border-radius:5px;border:1px solid ${rr.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                        : `<span style="width:26px;height:26px;border-radius:5px;border:1px solid ${rr.border};display:grid;place-items:center;color:${rr.text};flex-shrink:0;">◈</span>`}
                      <div style="min-width:0;flex:1;">
                        <div style="display:flex;align-items:center;gap:5px;font-size:0.73rem;">
                          <strong style="color:#f8fafc;flex-shrink:0;">${esc(gg.slotLabel)}</strong>
                          <span class="muted" style="font-size:0.67rem;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${esc(gg.refItem.itemName)}">${esc(gg.refItem.itemName)}</span>
                        </div>
                        <div style="display:flex;flex-wrap:wrap;gap:4px;margin-top:3px;">
                          ${gg.diffs.map((d) => `<span class="mono" style="font-size:0.65rem;font-weight:700;padding:1px 5px;border-radius:4px;background:rgba(2,6,23,0.72);border:1px solid ${d.color}55;color:${d.color};">${esc(d.text)}</span>`).join('')}
                        </div>
                      </div>
                    </div>`;
                }).join('')}
              </div>`}
        </div>

        <!-- 2. Daevanion & Arcana Gaps -->
        <div style="display:flex;flex-direction:column;gap:10px;">
          <div class="panel" style="padding:10px 12px;border-color:rgba(129,140,248,0.3);background:rgba(9,13,24,0.72);">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:7px;">
              <span style="font-size:0.78rem;font-weight:800;color:#818cf8;">✦ ${t('Daevanion-Vorsprung', 'Daevanion Gaps')}</span>
              <span class="pill mono" style="font-size:0.66rem;padding:1px 7px;">${g.daevGaps.length > 0 ? `+${g.daevGaps.reduce((s, d) => s + d.diff, 0)} Nodes` : '✓ 0'}</span>
            </div>
            ${g.daevGaps.length === 0
              ? `<div style="font-size:0.74rem;color:#4ade80;">✓ ${t('Kein Daevanion-Rückstand auf den 7 Boards.', 'No Daevanion deficit across the 7 boards.')}</div>`
              : `<div style="display:flex;flex-wrap:wrap;gap:5px;">
                  ${g.daevGaps.map((dg) => `
                    <span class="pill mono" style="font-size:0.69rem;padding:3px 8px;border-color:rgba(129,140,248,0.45);background:rgba(129,140,248,0.12);color:#e0e7ff;">
                      <strong>${esc(dg.lord)}:</strong> ${dg.oSrc} → ${dg.oRef} <strong style="color:#7dd3fc;">(+${dg.diff})</strong>
                    </span>`).join('')}
                </div>`}
          </div>

          <div class="panel" style="padding:10px 12px;border-color:rgba(52,211,153,0.3);background:rgba(9,13,24,0.72);flex:1;">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:7px;">
              <span style="font-size:0.78rem;font-weight:800;color:#34d399;">🃏 ${t('Arcana-Lücken', 'Arcana Gaps')}</span>
              <span class="pill mono" style="font-size:0.66rem;padding:1px 7px;">${g.arcanaGaps.length + g.arcSetGaps.length}</span>
            </div>
            ${(g.arcanaGaps.length === 0 && g.arcSetGaps.length === 0)
              ? `<div style="font-size:0.74rem;color:#4ade80;">✓ ${t('Keine Arcana-Rückstände bei Slots oder Set-Boni.', 'No Arcana slot or set bonus gaps.')}</div>`
              : `<div style="display:flex;flex-direction:column;gap:4px;">
                  ${g.arcSetGaps.map((sg) => `
                    <div style="font-size:0.7rem;padding:3px 7px;border-radius:6px;background:rgba(245,158,11,0.12);border:1px solid rgba(245,158,11,0.36);color:#fde68a;">
                      ★ Set <strong>${esc(sg.name)}</strong>: <span class="mono">${sg.cntSrc}/6 → ${sg.cntRef}/6</span>
                    </div>`).join('')}
                  ${g.arcanaGaps.map((ag) => {
                    const rr = strictRarity(ag.refItem.rarity);
                    return `
                      <div style="display:flex;align-items:center;gap:7px;padding:4px 6px;border-radius:6px;background:rgba(15,23,42,0.7);border:1px solid rgba(148,163,184,0.16);">
                        ${ag.refItem.iconUrl
                          ? `<img src="${esc(ag.refItem.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:22px;height:22px;border-radius:4px;border:1px solid ${rr.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                          : `<span style="color:${rr.text};">🃏</span>`}
                        <span style="font-size:0.71rem;font-weight:700;color:#f1f5f9;flex-shrink:0;">${esc(ag.slotLabel)}</span>
                        <div style="display:flex;flex-wrap:wrap;gap:4px;margin-left:auto;">
                          ${ag.diffs.map((d) => `<span class="mono" style="font-size:0.64rem;font-weight:700;color:${d.color};">${esc(d.text)}</span>`).join('')}
                        </div>
                      </div>`;
                  }).join('')}
                </div>`}
          </div>
        </div>

        <!-- 3. Stigma & Active Skill Gaps (Full Width) -->
        <div class="panel" style="grid-column:1 / -1;padding:10px 12px;border-color:rgba(56,189,248,0.28);background:rgba(9,13,24,0.72);">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:7px;">
            <span style="font-size:0.78rem;font-weight:800;color:#38bdf8;">✨ ${t('Stigma- & Skill-Level-Lücken', 'Stigma & Active Skill Level Gaps')}</span>
            <span class="pill mono" style="font-size:0.66rem;padding:1px 7px;">${g.skillGaps.length} ${t('Skills höher bei', 'skills higher on')} ${esc(refName)}</span>
          </div>
          ${g.skillGaps.length === 0
            ? `<div style="font-size:0.74rem;color:#4ade80;">✓ ${t(`${targetName} hat keine niedrigeren Stigma- oder Skill-Level als ${refName}.`, `${targetName} has no lower Stigma or Active Skill levels than ${refName}.`)}</div>`
            : `<div style="display:grid;grid-template-columns:repeat(auto-fill, minmax(220px, 1fr));gap:5px;">
                ${g.skillGaps.slice(0, 12).map((sk) => `
                  <div style="display:flex;align-items:center;gap:7px;padding:4px 7px;border-radius:6px;background:rgba(15,23,42,0.72);border:1px solid ${sk.isStigma ? 'rgba(96,165,250,0.34)' : 'rgba(148,163,184,0.16)'};min-width:0;">
                    ${sk.iconUrl
                      ? `<img src="${esc(sk.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:20px;height:20px;border-radius:4px;border:1px solid rgba(148,163,184,0.35);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                      : `<span style="font-size:0.75rem;color:${sk.isStigma ? '#60a5fa' : '#38bdf8'};">✦</span>`}
                    <span style="font-size:0.71rem;font-weight:600;color:#e2e8f0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;flex:1;" title="${esc(sk.name)}">
                      ${sk.isStigma ? '<span style="color:#60a5fa;font-size:0.62rem;font-weight:800;margin-right:3px;">STIGMA</span>' : ''}${esc(sk.name)}
                    </span>
                    <span class="mono" style="font-size:0.67rem;font-weight:800;color:${refCol};flex-shrink:0;">
                      Lv.${sk.lvSrc} → ${sk.lvRef} <span style="color:#4ade80;">(+${sk.diff})</span>
                    </span>
                  </div>`).join('')}
              </div>`}
        </div>
      </div>
    `;

    const primaryIsA = gapsBOverA.totalCount > 0 || statsB.combatPower >= statsA.combatPower;
    const primaryGaps = primaryIsA ? gapsBOverA : gapsAOverB;
    const secondaryGaps = primaryIsA ? gapsAOverB : gapsBOverA;
    const targetName = primaryIsA ? a.name : b.name;
    const targetCol = primaryIsA ? colA : colB;
    const refName = primaryIsA ? b.name : a.name;
    const refCol = primaryIsA ? colB : colA;

    return `
      <!-- Character A vs Character B VS Banner -->
      <div class="a2-cmp-vs-banner">
        <div style="display:flex;align-items:center;gap:11px;min-width:0;">
          ${renderAvatar(a, colA, 48)}
          <div style="min-width:0;">
            ${a.title ? `<div style="margin-bottom:3px;">${renderInGameTitleCrest(a.title, a.titleGrade, a.titles, { size: 'compact' })}</div>` : ''}
            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
              <strong style="font-size:1.05rem;color:${colA};">${esc(a.name)}</strong>
              ${renderOwnerBadge(a, ctx, { compact: true })}
              <span class="badge" style="font-size:0.68rem;background:${colA}20;color:${colA};border:1px solid ${colA}55;">${renderClassIcon(a.className, 14)} ${esc(armoryClassLabel(a.className, ctx))}</span>
            </div>
            <div style="font-size:0.73rem;color:var(--text-secondary);margin-top:2px;">
              ${esc(a.server || '')}${a.region ? ` · ${esc(String(a.region).toUpperCase())}` : ''}${a.legion ? ` · ⚔ ${esc(a.legion)}` : ''}
            </div>
          </div>
        </div>

        <div style="display:flex;flex-direction:column;align-items:center;gap:4px;padding:0 8px;">
          <div style="font-size:0.68rem;font-weight:800;letter-spacing:0.12em;text-transform:uppercase;color:#94a3b8;">COMBAT POWER Δ</div>
          ${formatCompareDeltaBadge(statsA.combatPower - statsB.combatPower, ctx)}
          <div style="font-size:0.68rem;color:var(--text-muted);" class="mono">
            iLvl ${statsA.itemLevel - statsB.itemLevel >= 0 ? '+' : ''}${fmtNum(ctx, statsA.itemLevel - statsB.itemLevel)}
          </div>
        </div>

        <div style="display:flex;align-items:center;justify-content:flex-end;gap:11px;min-width:0;text-align:right;">
          <div style="min-width:0;">
            ${b.title ? `<div style="margin-bottom:3px;display:flex;justify-content:flex-end;">${renderInGameTitleCrest(b.title, b.titleGrade, b.titles, { size: 'compact' })}</div>` : ''}
            <div style="display:flex;align-items:center;justify-content:flex-end;gap:6px;flex-wrap:wrap;">
              <span class="badge" style="font-size:0.68rem;background:${colB}20;color:${colB};border:1px solid ${colB}55;">${renderClassIcon(b.className, 14)} ${esc(armoryClassLabel(b.className, ctx))}</span>
              ${renderOwnerBadge(b, ctx, { compact: true })}
              <strong style="font-size:1.05rem;color:${colB};">${esc(b.name)}</strong>
            </div>
            <div style="font-size:0.73rem;color:var(--text-secondary);margin-top:2px;">
              ${esc(b.server || '')}${b.region ? ` · ${esc(String(b.region).toUpperCase())}` : ''}${b.legion ? ` · ⚔ ${esc(b.legion)}` : ''}
            </div>
          </div>
          ${renderAvatar(b, colB, 48)}
        </div>
      </div>

      <!-- Sub-Section Filter / Quick Jump Pills -->
      <div class="a2-cmp-subtabs">
        ${[
          { id: 'all', label: `⊞ ${t('Alle Bereiche', 'All Sections')}` },
          { id: 'stats', label: `📊 ${t('Übersicht & Stats', 'Overview & Stats')}` },
          { id: 'equipment', label: `⚔ ${t(`Ausrüstung (${activeGearSlots.length} Slots)`, `Equipment (${activeGearSlots.length} Slots)`)}` },
          { id: 'arcanas', label: '🃏 Arcanas (6)' },
          { id: 'daevanion', label: '✦ Daevanion (7)' },
          { id: 'skills', label: `✨ ${t('Skills & Stigmas', 'Skills & Stigmas')}` }
        ].map((pill) => `
          <button type="button" data-compare-section="${pill.id}"
            class="btn btn-sm ${sec === pill.id ? 'btn-primary' : 'btn-ghost'}"
            style="border:1px solid ${sec === pill.id ? 'rgba(56,189,248,0.65)' : 'var(--border-subtle)'};font-size:0.78rem;">
            ${pill.label}
          </button>`).join('')}
      </div>

      ${showSec('stats') ? `
        <!-- ACTIONABLE UPGRADE CHECKLIST: WHAT THE OTHER PLAYER HAS OVER YOU -->
        <div class="card a2-cmp-section-card" style="border-top:2px solid ${refCol};">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
            <div>
              <h4 style="font-size:0.94rem;margin:0;">
                🎯 ${t(
                  `Was <span style="color:${refCol};">${esc(refName)}</span> gegenüber <span style="color:${targetCol};">${esc(targetName)}</span> voraus hat — Konkrete Upgrade-Checkliste`,
                  `What <span style="color:${refCol};">${esc(refName)}</span> Has Over <span style="color:${targetCol};">${esc(targetName)}</span> — Concrete Upgrade Checklist`
                )}
              </h4>
              <div class="muted" style="font-size:0.72rem;margin-top:2px;">
                ${t(
                  'Direkte, echte PlayNC-Unterschiede bei Ausrüstung, Daevanion, Arcanas & Skills — sofort sichtbar, was du gezielt verbessern kannst.',
                  'Exact live PlayNC differences across Gear, Daevanion, Arcanas & Skills — showing concretely what to upgrade next.'
                )}
              </div>
            </div>
            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
              <span class="badge mono" style="background:rgba(251,191,36,0.14);color:#fde68a;border:1px solid rgba(251,191,36,0.42);font-size:0.72rem;">
                ${primaryGaps.totalCount} ${t('konkrete Punkte', 'actionable gaps')}
              </span>
            </div>
          </div>

          ${primaryGaps.totalCount === 0
            ? `<div style="padding:12px 14px;border-radius:9px;background:rgba(16,185,129,0.12);border:1px solid rgba(52,211,153,0.4);color:#86efac;font-size:0.8rem;font-weight:700;">
                ✓ ${t(
                  `Keine Rückstände gefunden — ${targetName} ist in allen verglichenen PlayNC-Bereichen mindestens gleichauf mit ${refName}!`,
                  `No gaps detected — ${targetName} matches or leads ${refName} across all compared PlayNC categories!`
                )}
              </div>`
            : renderUpgradeChecklistGrid(primaryGaps, targetName, refName, refCol)}

          ${secondaryGaps.totalCount > 0 ? `
            <details style="margin-top:10px;padding-top:9px;border-top:1px solid var(--border-subtle);">
              <summary style="cursor:pointer;font-size:0.78rem;font-weight:700;color:${targetCol};user-select:none;">
                ✦ ${t(
                  `Umgekehrt: Wo ${esc(targetName)} vor ${esc(refName)} liegt (${secondaryGaps.totalCount} Punkte anzeigen)`,
                  `Reverse View: Where ${esc(targetName)} Leads ${esc(refName)} (Show ${secondaryGaps.totalCount} advantages)`
                )}
              </summary>
              <div style="margin-top:9px;">
                ${renderUpgradeChecklistGrid(secondaryGaps, refName, targetName, targetCol)}
              </div>
            </details>` : ''}
        </div>

        <!-- SECTION 1: CORE STATS & 9-CATEGORY CP BREAKDOWN -->
        <div class="card a2-cmp-section-card">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
            <h4 style="font-size:0.92rem;margin:0;">📊 ${t('Kernwerte & Combat-Stats', 'Core Stats & Combat Attributes')}</h4>
            <span class="muted" style="font-size:0.72rem;">${t('Berechnet aus echten PlayNC Charakter- & Ausrüstungswerten', 'Computed from live PlayNC character & equipment stats')}</span>
          </div>
          <div style="overflow-x:auto;">
            <table class="table" style="width:100%;">
              <thead>
                <tr>
                  <th>${t('Metrik', 'Metric')}</th>
                  <th style="text-align:right;color:${colA};">${renderClassIcon(a.className, 15)} ${esc(a.name)}</th>
                  <th style="text-align:center;">Δ (A − B)</th>
                  <th style="text-align:left;color:${colB};">${renderClassIcon(b.className, 15)} ${esc(b.name)}</th>
                </tr>
              </thead>
              <tbody>
                ${coreRows.map((r) => {
                  const va = Number(r.va || 0);
                  const vb = Number(r.vb || 0);
                  const diff = va - vb;
                  const suf = r.suffix || '';
                  const dec = r.decimals || 0;
                  const fmtV = (v) => (dec > 0 ? v.toFixed(dec) : fmtNum(ctx, v)) + suf;
                  return `
                    <tr>
                      <td style="font-weight:${r.bold ? '800' : '600'};">${r.label}</td>
                      <td class="mono" style="text-align:right;font-weight:${diff > 0 || r.bold ? '800' : '500'};color:${diff > 0 ? '#f8fafc' : 'var(--text-secondary)'};">
                        ${fmtV(va)}${r.noteA ? ` <span class="muted" style="font-size:0.78em;">(${r.noteA})</span>` : ''}
                      </td>
                      <td style="text-align:center;">${formatCompareDeltaBadge(diff, ctx, { suffix: suf, decimals: dec })}</td>
                      <td class="mono" style="text-align:left;font-weight:${diff < 0 || r.bold ? '800' : '500'};color:${diff < 0 ? '#f8fafc' : 'var(--text-secondary)'};">
                        ${fmtV(vb)}${r.noteB ? ` <span class="muted" style="font-size:0.78em;">(${r.noteB})</span>` : ''}
                      </td>
                    </tr>`;
                }).join('')}
              </tbody>
            </table>
          </div>

          <!-- 9-Category CP Breakdown Side-by-Side -->
          <div style="margin-top:14px;padding-top:12px;border-top:1px solid var(--border-subtle);">
            <h4 style="font-size:0.86rem;margin:0 0 8px;">⚡ ${t('9-Kategorien Combat Power Aufschlüsselung', '9-Category Combat Power Breakdown')}</h4>
            <div style="overflow-x:auto;">
              <table class="table" style="width:100%;">
                <thead>
                  <tr>
                    <th>${t('Kategorie', 'Category')}</th>
                    <th style="text-align:right;color:${colA};">${esc(a.name)}</th>
                    <th style="text-align:center;">Δ CP</th>
                    <th style="text-align:left;color:${colB};">${esc(b.name)}</th>
                  </tr>
                </thead>
                <tbody>
                  ${CP_CATEGORY_DEFS.map((def) => {
                    const rowA = bdA.rows.find((x) => x.key === def.key);
                    const rowB = bdB.rows.find((x) => x.key === def.key);
                    const cpA = Number(rowA?.cp || 0);
                    const cpB = Number(rowB?.cp || 0);
                    const pctA = Number(rowA?.pct || 0);
                    const pctB = Number(rowB?.pct || 0);
                    const diff = cpA - cpB;
                    return `
                      <tr>
                        <td>
                          <span style="display:inline-flex;align-items:center;gap:7px;font-weight:600;">
                            <span style="width:8px;height:8px;border-radius:2px;background:${def.color};flex-shrink:0;"></span>
                            <span>${t(def.labelDe, def.labelEn)}</span>
                          </span>
                        </td>
                        <td class="mono" style="text-align:right;font-weight:${diff > 0 ? '800' : '500'};">
                          ${fmtNum(ctx, cpA)} <span class="muted" style="font-size:0.76em;">(${pctA.toFixed(1)}%)</span>
                        </td>
                        <td style="text-align:center;">${formatCompareDeltaBadge(diff, ctx)}</td>
                        <td class="mono" style="text-align:left;font-weight:${diff < 0 ? '800' : '500'};">
                          ${fmtNum(ctx, cpB)} <span class="muted" style="font-size:0.76em;">(${pctB.toFixed(1)}%)</span>
                        </td>
                      </tr>`;
                  }).join('')}
                </tbody>
              </table>
            </div>
          </div>

          ${attrKeys.length > 0 ? `
            <details style="margin-top:12px;padding-top:10px;border-top:1px solid var(--border-subtle);">
              <summary style="cursor:pointer;font-size:0.82rem;font-weight:700;color:#7dd3fc;user-select:none;">
                ✦ ${t(`Basis- & Empyrean-Lord-Attribute vergleichen (${attrKeys.length})`, `Compare Base & Empyrean Lord Attributes (${attrKeys.length})`)}
              </summary>
              <div style="overflow-x:auto;margin-top:8px;">
                <table class="table" style="width:100%;">
                  <thead>
                    <tr>
                      <th>${t('Attribut', 'Attribute')}</th>
                      <th style="text-align:right;color:${colA};">${esc(a.name)}</th>
                      <th style="text-align:center;">Δ</th>
                      <th style="text-align:left;color:${colB};">${esc(b.name)}</th>
                    </tr>
                  </thead>
                  <tbody>
                    ${attrKeys.map((k) => {
                      const atA = mapAttrA.get(k);
                      const atB = mapAttrB.get(k);
                      const va = Number(atA?.value || 0);
                      const vb = Number(atB?.value || 0);
                      const label = atA?.name || atB?.name || k;
                      return `
                        <tr>
                          <td>${esc(label)}</td>
                          <td class="mono" style="text-align:right;font-weight:${va > vb ? '800' : '500'};">${fmtNum(ctx, va)}</td>
                          <td style="text-align:center;">${formatCompareDeltaBadge(va - vb, ctx)}</td>
                          <td class="mono" style="text-align:left;font-weight:${vb > va ? '800' : '500'};">${fmtNum(ctx, vb)}</td>
                        </tr>`;
                    }).join('')}
                  </tbody>
                </table>
              </div>
            </details>` : ''}
        </div>` : ''}

      ${showSec('equipment') ? `
        <!-- SECTION 2: SLOT-BY-SLOT EQUIPMENT COMPARISON (ALL 20 SLOTS + CLICKABLE EXPAND) -->
        <div class="card a2-cmp-section-card">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
            <div>
              <h4 style="font-size:0.92rem;margin:0;">⚔ ${t(`Ausrüstungs-Vergleich (${activeGearSlots.length} Slots)`, `Slot-by-Slot Equipment Comparison (${activeGearSlots.length} Slots)`)}</h4>
              <div class="muted" style="font-size:0.72rem;margin-top:2px;">
                ${t('Klicke auf einen beliebigen Slot, um Basis-Werte, Soul Imprint & Manastones nebeneinander aufzuklappen.', 'Click any gear slot row to expand individual main/bonus/soul-imprint stats & manastones side-by-side.')}
              </div>
            </div>
            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;font-size:0.71rem;">
              <span class="pill mono">Heroic: <strong style="color:${colA};">${heroicA}</strong> vs <strong style="color:${colB};">${heroicB}</strong></span>
              <span class="pill mono">${t('Verzaub.', 'Enchant')}: <strong>+${sumEnchA}</strong> vs <strong>+${sumEnchB}</strong> (${sumEnchA - sumEnchB >= 0 ? '+' : ''}${sumEnchA - sumEnchB})</span>
              <span class="pill mono">Exceed: <strong>+${sumExcA}</strong> vs <strong>+${sumExcB}</strong> (${sumExcA - sumExcB >= 0 ? '+' : ''}${sumExcA - sumExcB})</span>
              <span class="pill mono">Ø SB: <strong>${avgSbA}%</strong> vs <strong>${avgSbB}%</strong></span>
              <span class="pill mono">◆ ${t('Steine', 'Stones')}: <strong>${sumStonesA}</strong> vs <strong>${sumStonesB}</strong></span>
            </div>
          </div>

          <div class="a2-cmp-gear-list">
            ${activeGearSlots.map((slot) => {
              const ia = eqMapA.get(slot.key) || null;
              const ib = eqMapB.get(slot.key) || null;
              const isOpen = ui.compareExpandedSlots.has(slot.key);
              const slotLabel = (slot.key === 'bracelet1' && hasBracelet2)
                ? t(slot.labelDeMulti, slot.labelEnMulti)
                : t(slot.labelDe, slot.labelEn);
              const dIlvl = Number(ia?.itemLevel || 0) - Number(ib?.itemLevel || 0);
              const dEnch = Number(ia?.enchantLevel || 0) - Number(ib?.enchantLevel || 0);
              const dExc = Number(ia?.exceedLevel || 0) - Number(ib?.exceedLevel || 0);
              const dSb = Number(ia?.soulBindRate || 0) - Number(ib?.soulBindRate || 0);
              const dStones = countItemManastones(ia) - countItemManastones(ib);
              const chips = [
                miniChip('iLvl', dIlvl),
                miniChip('+', dEnch),
                miniChip('♦', dExc),
                miniChip('SB', dSb, '%'),
                miniChip('◆', dStones)
              ].filter(Boolean).join('');

              return `
                <div class="a2-cmp-gear-row${isOpen ? ' is-open' : ''}">
                  <div class="a2-cmp-gear-head" data-compare-expand-slot="${esc(slot.key)}" role="button" tabindex="0" aria-expanded="${isOpen ? 'true' : 'false'}">
                    <div style="display:flex;align-items:center;gap:6px;font-size:0.75rem;font-weight:800;color:#cbd5e1;">
                      <span style="color:${isOpen ? '#38bdf8' : '#64748b'};font-size:0.72rem;">${isOpen ? '▾' : '▸'}</span>
                      <span>${esc(slotLabel)}</span>
                    </div>
                    ${renderGearCell(ia, true)}
                    <div class="a2-cmp-delta-chips">
                      ${chips || `<span class="a2-cmp-mini-chip is-zero">=</span>`}
                    </div>
                    ${renderGearCell(ib, false)}
                  </div>
                  ${isOpen ? `
                    <div class="a2-cmp-gear-expand">
                      ${renderComparePieceDetailColumn(ia, a.name, colA, ctx)}
                      ${renderComparePieceDetailColumn(ib, b.name, colB, ctx)}
                    </div>` : ''}
                </div>`;
            }).join('')}
          </div>
        </div>` : ''}

      ${showSec('arcanas') ? `
        <!-- SECTION 3: ARCANAS (6 TAROT SLOTS) -->
        <div class="card a2-cmp-section-card">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
            <h4 style="font-size:0.92rem;margin:0;">🃏 ${t('Arcanas Vergleich (6 Tarot-Slots)', 'Arcanas Comparison (6 Tarot Slots)')}</h4>
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;font-size:0.72rem;">
              <span style="color:${colA};font-weight:700;">${esc(a.name)}: ${arcSetsA.length ? arcSetsA.map((s) => `${esc(s.name)} (${s.count}/6)`).join(' · ') : t('Kein Set', 'No Set')}</span>
              <span class="muted">vs</span>
              <span style="color:${colB};font-weight:700;">${esc(b.name)}: ${arcSetsB.length ? arcSetsB.map((s) => `${esc(s.name)} (${s.count}/6)`).join(' · ') : t('Kein Set', 'No Set')}</span>
            </div>
          </div>

          <div class="a2-cmp-gear-list">
            ${ARCANA_SLOT_ORDER.map((meta, idx) => {
              const ia = arcA[idx]?.item || null;
              const ib = arcB[idx]?.item || null;
              const slotName = t(meta.labelDe, meta.labelEn);
              const dEnch = Number(ia?.enchantLevel || 0) - Number(ib?.enchantLevel || 0);
              const dExc = Number(ia?.exceedLevel || 0) - Number(ib?.exceedLevel || 0);
              const dIlvl = Number(ia?.itemLevel || 0) - Number(ib?.itemLevel || 0);
              const chips = [miniChip('+', dEnch), miniChip('♦', dExc), miniChip('iLvl', dIlvl)].filter(Boolean).join('');

              const renderArcCell = (item, alignRight) => {
                if (!item) return `<div class="muted" style="font-size:0.75rem;${alignRight ? 'text-align:right;width:100%;' : ''}">— ${t('Leer', 'Empty')} —</div>`;
                const r = strictRarity(item.rarity);
                const skills = extractSubSkills(item);
                const ench = Number(item.enchantLevel || 0);
                const exc = Number(item.exceedLevel || 0);
                return `
                  <div style="display:flex;align-items:flex-start;gap:8px;min-width:0;${alignRight ? 'flex-direction:row-reverse;text-align:right;' : ''}">
                    ${item.iconUrl
                      ? `<img src="${esc(item.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:34px;height:34px;border-radius:6px;border:1.5px solid ${r.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                      : `<div style="width:34px;height:34px;border-radius:6px;border:1.5px solid ${r.border};display:grid;place-items:center;flex-shrink:0;">${meta.icon}</div>`}
                    <div style="min-width:0;flex:1;">
                      <div style="font-weight:800;font-size:0.79rem;color:${r.text};">
                        ${ench > 0 ? `<span class="mono">+${ench}</span> ` : ''}${esc(item.itemName)}
                        ${exc > 0 ? `<span class="mono" style="color:#7dd3fc;font-size:0.86em;"> ♦+${exc}</span>` : ''}
                      </div>
                      ${item.setName ? `<div style="font-size:0.68rem;color:#fde68a;margin-top:1px;">✦ ${esc(item.setName)}</div>` : ''}
                      ${skills.length > 0 ? `
                        <div style="display:flex;flex-wrap:wrap;gap:3px;margin-top:4px;${alignRight ? 'justify-content:flex-end;' : ''}">
                          ${skills.map((sk) => `<span class="pill" style="font-size:0.64rem;padding:1px 5px;border-color:rgba(56,189,248,0.4);color:#7dd3fc;">${esc(sk.skillName)} <strong class="mono">+${sk.bonusLevel}</strong></span>`).join('')}
                        </div>` : ''}
                    </div>
                  </div>`;
              };

              return `
                <div class="a2-cmp-gear-row">
                  <div class="a2-cmp-gear-head" style="cursor:default;">
                    <div style="font-size:0.76rem;font-weight:800;color:#fde68a;">${meta.icon} ${esc(slotName)}</div>
                    ${renderArcCell(ia, true)}
                    <div class="a2-cmp-delta-chips">${chips || `<span class="a2-cmp-mini-chip is-zero">=</span>`}</div>
                    ${renderArcCell(ib, false)}
                  </div>
                </div>`;
            }).join('')}
          </div>
        </div>` : ''}

      ${showSec('daevanion') ? `
        <!-- SECTION 4: DAEVANION BOARDS (7 EMPYREAN LORDS) -->
        <div class="card a2-cmp-section-card">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
            <h4 style="font-size:0.92rem;margin:0;">✦ ${t('Daevanion-Boards Vergleich (7 Empyrean Lords)', 'Daevanion Boards Comparison (7 Empyrean Lords)')}</h4>
            <div style="display:flex;align-items:center;gap:8px;font-size:0.76rem;">
              <span class="mono" style="color:${colA};font-weight:800;">${esc(a.name)}: ${totalDaevA} SP</span>
              ${formatCompareDeltaBadge(totalDaevA - totalDaevB, ctx, { suffix: ' SP' })}
              <span class="mono" style="color:${colB};font-weight:800;">${esc(b.name)}: ${totalDaevB} SP</span>
            </div>
          </div>
          <div style="overflow-x:auto;">
            <table class="table" style="width:100%;">
              <thead>
                <tr>
                  <th>${t('Empyrean Lord Board', 'Empyrean Lord Board')}</th>
                  <th style="text-align:right;color:${colA};">${esc(a.name)}</th>
                  <th style="text-align:center;">Δ Nodes</th>
                  <th style="text-align:left;color:${colB};">${esc(b.name)}</th>
                </tr>
              </thead>
              <tbody>
                ${COMPARE_DAEVANION_LORDS.map((lord) => {
                  const ba = daevA.get(lord.key);
                  const bb = daevB.get(lord.key);
                  const openA = Number(ba?.openNodeCount || 0);
                  const totA = Number(ba?.totalNodeCount || 0);
                  const openB = Number(bb?.openNodeCount || 0);
                  const totB = Number(bb?.totalNodeCount || 0);
                  const pctA = totA > 0 ? Math.min(100, Math.round((openA / totA) * 100)) : 0;
                  const pctB = totB > 0 ? Math.min(100, Math.round((openB / totB) * 100)) : 0;
                  const diff = openA - openB;
                  return `
                    <tr>
                      <td style="font-weight:700;">✦ ${esc(lord.label)}</td>
                      <td style="text-align:right;">
                        <div class="mono" style="font-weight:${diff > 0 ? '800' : '600'};">${openA}${totA > 0 ? ` / ${totA}` : ''} <span class="muted" style="font-size:0.76em;">(${pctA}%)</span></div>
                        <div style="height:4px;border-radius:999px;background:rgba(148,163,184,0.16);overflow:hidden;margin-top:3px;max-width:160px;margin-left:auto;">
                          <div style="height:100%;width:${pctA}%;background:${colA};"></div>
                        </div>
                      </td>
                      <td style="text-align:center;">${formatCompareDeltaBadge(diff, ctx)}</td>
                      <td style="text-align:left;">
                        <div class="mono" style="font-weight:${diff < 0 ? '800' : '600'};">${openB}${totB > 0 ? ` / ${totB}` : ''} <span class="muted" style="font-size:0.76em;">(${pctB}%)</span></div>
                        <div style="height:4px;border-radius:999px;background:rgba(148,163,184,0.16);overflow:hidden;margin-top:3px;max-width:160px;">
                          <div style="height:100%;width:${pctB}%;background:${colB};"></div>
                        </div>
                      </td>
                    </tr>`;
                }).join('')}
                <tr style="border-top:2px solid rgba(56,189,248,0.35);background:rgba(56,189,248,0.06);">
                  <td style="font-weight:900;color:#7dd3fc;">${t('Gesamt SP freigeschaltet', 'Total SP Unlocked')}</td>
                  <td class="mono" style="text-align:right;font-weight:900;color:${colA};">${totalDaevA}${totalDaevMaxA > 0 ? ` / ${totalDaevMaxA}` : ''}</td>
                  <td style="text-align:center;">${formatCompareDeltaBadge(totalDaevA - totalDaevB, ctx, { suffix: ' SP' })}</td>
                  <td class="mono" style="text-align:left;font-weight:900;color:${colB};">${totalDaevB}${totalDaevMaxB > 0 ? ` / ${totalDaevMaxB}` : ''}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>` : ''}

      ${showSec('skills') ? `
        <!-- SECTION 5: SKILLS & STIGMAS COMPARISON -->
        <div class="card a2-cmp-section-card">
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
            <h4 style="font-size:0.92rem;margin:0;">✨ ${t('Skills & Stigmas Vergleich', 'Skills & Stigmas Comparison')}</h4>
            <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;font-size:0.73rem;">
              <span class="pill mono">Stigmas: <strong style="color:${colA};">Lv.${totalStigmaLvA}</strong> vs <strong style="color:${colB};">Lv.${totalStigmaLvB}</strong></span>
              <span class="pill mono">${t('Aktive', 'Active')}: <strong style="color:${colA};">Lv.${totalActiveLvA}</strong> vs <strong style="color:${colB};">Lv.${totalActiveLvB}</strong></span>
            </div>
          </div>

          <!-- Equipped Stigmas -->
          <div style="margin-bottom:14px;">
            <div style="font-size:0.76rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#fbbf24;margin-bottom:6px;">
              ✨ ${t('Ausgerüstete Stigmas', 'Equipped Stigmas')} (${pairedStigmas.length})
            </div>
            ${pairedStigmas.length === 0
              ? `<div class="muted" style="font-size:0.78rem;">${t('Keine Stigma-Daten verfügbar.', 'No stigma data available.')}</div>`
              : `<div style="overflow-x:auto;">
                  <table class="table" style="width:100%;">
                    <thead>
                      <tr>
                        <th>Stigma</th>
                        <th style="text-align:right;color:${colA};">${esc(a.name)}</th>
                        <th style="text-align:center;">Δ Lv.</th>
                        <th style="text-align:left;color:${colB};">${esc(b.name)}</th>
                      </tr>
                    </thead>
                    <tbody>
                      ${pairedStigmas.map((row) => {
                        const la = Number(row.a?.skillLevel || 0);
                        const lb = Number(row.b?.skillLevel || 0);
                        return `
                          <tr>
                            <td>
                              <div style="display:flex;align-items:center;gap:7px;">
                                ${row.iconUrl ? `<img src="${esc(row.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:24px;height:24px;border-radius:5px;border:1px solid rgba(245,158,11,0.5);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />` : '<span style="color:#fbbf24;">✦</span>'}
                                <span style="font-weight:700;">${esc(row.name)}</span>
                              </div>
                            </td>
                            <td class="mono" style="text-align:right;font-weight:${la > lb ? '800' : '500'};color:${la > 0 ? '#fde68a' : 'var(--text-muted)'};">${la > 0 ? `Lv.${la}` : '—'}</td>
                            <td style="text-align:center;">${formatCompareDeltaBadge(la - lb, ctx)}</td>
                            <td class="mono" style="text-align:left;font-weight:${lb > la ? '800' : '500'};color:${lb > 0 ? '#fde68a' : 'var(--text-muted)'};">${lb > 0 ? `Lv.${lb}` : '—'}</td>
                          </tr>`;
                      }).join('')}
                    </tbody>
                  </table>
                </div>`}
          </div>

          <!-- Active Skills -->
          <div>
            <div style="font-size:0.76rem;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:#38bdf8;margin-bottom:6px;">
              ⚡ ${t('Aktive Skills', 'Active Skills')} (${pairedActive.length})
            </div>
            ${pairedActive.length === 0
              ? `<div class="muted" style="font-size:0.78rem;">${t('Keine Skill-Daten verfügbar.', 'No active skill data available.')}</div>`
              : `<div style="overflow-x:auto;max-height:420px;overflow-y:auto;">
                  <table class="table" style="width:100%;">
                    <thead>
                      <tr>
                        <th>Skill</th>
                        <th style="text-align:right;color:${colA};">${esc(a.name)}</th>
                        <th style="text-align:center;">Δ Lv.</th>
                        <th style="text-align:left;color:${colB};">${esc(b.name)}</th>
                      </tr>
                    </thead>
                    <tbody>
                      ${pairedActive.map((row) => {
                        const la = Number(row.a?.skillLevel || 0);
                        const lb = Number(row.b?.skillLevel || 0);
                        return `
                          <tr>
                            <td>
                              <div style="display:flex;align-items:center;gap:7px;">
                                ${row.iconUrl ? `<img src="${esc(row.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:24px;height:24px;border-radius:5px;border:1px solid rgba(56,189,248,0.45);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />` : '<span style="color:#38bdf8;">⚡</span>'}
                                <span style="font-weight:600;">${esc(row.name)}</span>
                              </div>
                            </td>
                            <td class="mono" style="text-align:right;font-weight:${la > lb ? '800' : '500'};color:${la > 0 ? '#f8fafc' : 'var(--text-muted)'};">${la > 0 ? `Lv.${la}` : '—'}</td>
                            <td style="text-align:center;">${formatCompareDeltaBadge(la - lb, ctx)}</td>
                            <td class="mono" style="text-align:left;font-weight:${lb > la ? '800' : '500'};color:${lb > 0 ? '#f8fafc' : 'var(--text-muted)'};">${lb > 0 ? `Lv.${lb}` : '—'}</td>
                          </tr>`;
                      }).join('')}
                    </tbody>
                  </table>
                </div>`}
          </div>

          ${pairedPassive.length > 0 ? `
            <details style="margin-top:12px;padding-top:10px;border-top:1px solid var(--border-subtle);">
              <summary style="cursor:pointer;font-size:0.8rem;font-weight:700;color:#93c5fd;user-select:none;">
                🛡 ${t(`Passive Skills vergleichen (${pairedPassive.length})`, `Compare Passive Skills (${pairedPassive.length})`)}
              </summary>
              <div style="overflow-x:auto;max-height:340px;overflow-y:auto;margin-top:8px;">
                <table class="table" style="width:100%;">
                  <thead>
                    <tr>
                      <th>${t('Passiver Skill', 'Passive Skill')}</th>
                      <th style="text-align:right;color:${colA};">${esc(a.name)}</th>
                      <th style="text-align:center;">Δ Lv.</th>
                      <th style="text-align:left;color:${colB};">${esc(b.name)}</th>
                    </tr>
                  </thead>
                  <tbody>
                    ${pairedPassive.map((row) => {
                      const la = Number(row.a?.skillLevel || 0);
                      const lb = Number(row.b?.skillLevel || 0);
                      return `
                        <tr>
                          <td>
                            <div style="display:flex;align-items:center;gap:7px;">
                              ${row.iconUrl ? `<img src="${esc(row.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:22px;height:22px;border-radius:4px;border:1px solid rgba(56,189,248,0.4);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />` : '<span>🛡</span>'}
                              <span>${esc(row.name)}</span>
                            </div>
                          </td>
                          <td class="mono" style="text-align:right;font-weight:${la > lb ? '800' : '500'};">${la > 0 ? `Lv.${la}` : '—'}</td>
                          <td style="text-align:center;">${formatCompareDeltaBadge(la - lb, ctx)}</td>
                          <td class="mono" style="text-align:left;font-weight:${lb > la ? '800' : '500'};">${lb > 0 ? `Lv.${lb}` : '—'}</td>
                        </tr>`;
                    }).join('')}
                  </tbody>
                </table>
              </div>
            </details>` : ''}
        </div>` : ''}
    `;
  };

  const renderCompareSlotPicker = (slotIdx, selectedId, activeChar) => {
    const cs = ui.compareSearch[slotIdx] || (ui.compareSearch[slotIdx] = { query: '', region: '', loading: false, results: [], error: '', open: false });
    const activeReg = normalizeRegion(cs.region || activeChar?.region || ui.region || 'eu');
    const slotTitle = slotIdx === 0 ? t('Charakter A', 'Character A') : t('Charakter B', 'Character B');
    const accent = slotIdx === 0 ? '#38bdf8' : '#c084fc';
    const placeholder = activeChar?.name
      ? t(`Suchen… (aktuell: ${activeChar.name})`, `Type name… (current: ${activeChar.name})`)
      : t('Charaktername eintippen…', 'Type character name…');

    return `
      <div class="a2-cmp-picker-col" data-compare-picker-col="${slotIdx}" style="flex:1 1 280px;min-width:240px;position:relative;padding:9px 10px;border-radius:10px;background:rgba(9,13,24,0.68);border:1px solid ${accent}38;">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:6px;">
          <span style="font-size:0.7rem;font-weight:800;letter-spacing:0.08em;text-transform:uppercase;color:${accent};">
            ${slotIdx === 0 ? '🅰' : '🅱'} ${slotTitle}
          </span>
          ${activeChar?.name ? `<span class="mono" style="font-size:0.69rem;color:var(--text-secondary);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;max-width:190px;">${esc(activeChar.name)}${activeChar.server ? ` · ${esc(activeChar.server)}` : ''}</span>` : ''}
        </div>
        <div style="display:flex;align-items:center;gap:5px;margin-bottom:6px;">
          <input type="text"
            class="input"
            data-compare-search-input="${slotIdx}"
            value="${esc(cs.query || '')}"
            placeholder="${esc(placeholder)}"
            autocomplete="off"
            spellcheck="false"
            style="flex:1 1 auto;min-width:110px;padding:6px 9px;font-size:0.79rem;" />
          <select class="select" data-compare-search-region="${slotIdx}" style="width:74px;padding:6px 5px;font-size:0.74rem;" title="${t('Suchregion', 'Search Region')}">
            ${['eu', 'nae', 'naw', 'la', 'as', 'kr', 'tw'].map((rk) => `<option value="${rk}" ${activeReg === rk ? 'selected' : ''}>${rk.toUpperCase()}</option>`).join('')}
          </select>
          <button type="button" class="btn btn-xs btn-primary" data-compare-search-btn="${slotIdx}" style="padding:6px 9px;flex-shrink:0;" title="${t('Charakter suchen', 'Search character')}">🔍</button>
        </div>
        <div data-compare-search-dropdown="${slotIdx}" style="display:${cs.open ? 'block' : 'none'};position:absolute;left:10px;right:10px;top:72px;z-index:80;max-height:270px;overflow-y:auto;border-radius:10px;background:rgba(10,14,26,0.98);border:1px solid ${accent}66;box-shadow:0 16px 38px rgba(0,0,0,0.68);padding:5px;">
          ${renderCompareSearchResultsHtml(slotIdx, ctx)}
        </div>
        <select class="select" data-compare-slot="${slotIdx}" style="width:100%;font-size:0.76rem;padding:5px 8px;opacity:0.9;">
          <option value="">— ${t('Oder aus offenen / gespeicherten wählen', 'Or pick from open / saved')} —</option>
          ${candidates.map((x) => {
            const cid = String(x.id || x.name);
            const srv = x.server || x.serverName || '';
            return `<option value="${esc(cid)}" ${selectedId === cid ? 'selected' : ''}>${esc(x.name)}${x.className ? ` (${esc(x.className)})` : ''}${srv ? ` · ${esc(srv)}` : ''}</option>`;
          }).join('')}
        </select>
      </div>`;
  };

  return `
    <div class="card" style="padding:13px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          <h4 style="font-size:0.96rem;margin:0;">⇄ ${t('Tiefen-Charaktervergleich', 'Deep Character Comparison')}</h4>
          ${isHydratingAny ? `<span class="badge" style="font-size:0.68rem;background:rgba(56,189,248,0.16);color:#7dd3fc;border:1px solid rgba(56,189,248,0.45);display:inline-flex;align-items:center;gap:5px;"><span class="legion-spinner" style="width:10px;height:10px;border-width:1.8px;"></span> ${t('Lade Gear-Details…', 'Loading deep gear…')}</span>` : ''}
        </div>
        <span class="muted" style="font-size:0.73rem;">${t('Tippe links oder rechts direkt einen beliebigen Spielernamen ein (Enter oder Klick wählt sofort)', 'Type any player name on the left or right (press Enter or click to compare live)')}</span>
      </div>
      <div style="display:flex;align-items:stretch;gap:10px;flex-wrap:wrap;">
        ${renderCompareSlotPicker(0, idA, a)}
        <div style="display:flex;align-items:center;justify-content:center;">
          <button type="button" class="btn btn-sm btn-ghost" data-compare-swap style="border:1px solid var(--border-subtle);height:38px;width:38px;padding:0;font-size:1rem;" title="${t('Charakter A & B tauschen', 'Swap Character A & B')}">⇄</button>
        </div>
        ${renderCompareSlotPicker(1, idB, b)}
      </div>
    </div>
    ${renderDeepComparisonBody()}
  `;
}

const _compareSearchTimers = [null, null];
const _compareSearchSeq = [0, 0];

function renderCompareSearchResultsHtml(slotIdx, ctx) {
  const t = ctx?.t || ((de, en) => en);
  const cs = ui.compareSearch[slotIdx];
  if (!cs) return '';
  if (cs.loading) {
    return `<div style="padding:10px 12px;font-size:0.77rem;color:#7dd3fc;display:flex;align-items:center;gap:8px;"><span class="legion-spinner" style="width:12px;height:12px;border-width:2px;"></span> ${t('Suche in PlayNC Armory…', 'Searching PlayNC Armory…')}</div>`;
  }
  if (cs.error) {
    return `<div style="padding:9px 11px;font-size:0.76rem;color:#fca5a5;">⚠ ${esc(cs.error)}</div>`;
  }
  const list = Array.isArray(cs.results) ? cs.results : [];
  if (list.length === 0) {
    return `<div style="padding:9px 11px;font-size:0.76rem;color:var(--text-muted);">${cs.query && cs.query.trim().length >= 2
      ? t(`Keine Treffer für „${cs.query.trim()}“ in ${(cs.region || ui.region || 'eu').toUpperCase()}.`, `No characters found for "${cs.query.trim()}" in ${(cs.region || ui.region || 'eu').toUpperCase()}.`)
      : t('Mindestens 2 Zeichen eintippen…', 'Type at least 2 characters…')}</div>`;
  }
  return list.slice(0, 12).map((ch, idx) => {
    const col = getClassColor(ctx, ch.className);
    const srv = ch.server || ch.serverName || '';
    const reg = normalizeRegion(ch.region || cs.region || ui.region || 'eu');
    const cpVal = Number(ch.combatPower || 0);
    return `
      <button type="button"
        data-compare-pick-slot="${slotIdx}"
        data-compare-pick-idx="${idx}"
        style="width:100%;display:flex;align-items:center;justify-content:space-between;gap:8px;padding:7px 9px;border-radius:7px;border:1px solid transparent;background:transparent;color:var(--text-primary);cursor:pointer;text-align:left;transition:background 0.12s ease,border-color 0.12s ease;"
        onmouseenter="this.style.background='rgba(56,189,248,0.14)';this.style.borderColor='rgba(56,189,248,0.35)';"
        onmouseleave="this.style.background='transparent';this.style.borderColor='transparent';">
        <div style="display:flex;align-items:center;gap:8px;min-width:0;">
          ${renderAvatar(ch, col, 28)}
          <div style="min-width:0;">
            <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
              <strong style="font-size:0.8rem;color:#f8fafc;">${esc(ch.name)}</strong>
              ${renderOwnerBadge(ch, ctx, { compact: true, fallbackServer: srv, fallbackRegion: reg })}
              <span style="display:inline-flex;align-items:center;gap:3px;font-size:0.7rem;color:${col};font-weight:700;">
                ${renderClassIcon(ch.className, 14)} ${esc(armoryClassLabel(ch.className, ctx))}
              </span>
            </div>
            <div style="font-size:0.69rem;color:var(--text-secondary);">
              ${esc(srv || 'Server')} · ${esc(reg.toUpperCase())}${ch.level ? ` · Lv.${ch.level}` : ''}${ch.legion ? ` · ⚔ ${esc(ch.legion)}` : ''}
            </div>
          </div>
        </div>
        <div class="mono" style="font-size:0.74rem;font-weight:800;color:${col};flex-shrink:0;">
          ${cpVal > 0 ? `${fmtNum(ctx, cpVal)} CP` : '→'}
        </div>
      </button>`;
  }).join('');
}

function updateCompareSearchDropdownDom(slotIdx, container, ctx) {
  const dd = container?.querySelector?.(`[data-compare-search-dropdown="${slotIdx}"]`);
  if (!dd) return;
  const cs = ui.compareSearch[slotIdx];
  if (!cs || !cs.open) {
    dd.style.display = 'none';
    return;
  }
  dd.style.display = 'block';
  dd.innerHTML = renderCompareSearchResultsHtml(slotIdx, ctx);
  dd.querySelectorAll(`[data-compare-pick-slot="${slotIdx}"]`).forEach((btn) => {
    btn.addEventListener('click', async () => {
      const pickIdx = Number(btn.getAttribute('data-compare-pick-idx'));
      const picked = cs.results?.[pickIdx];
      if (!picked) return;
      await applyCompareSearchSelection(slotIdx, picked, container, ctx);
    });
  });
}

async function applyCompareSearchSelection(slotIdx, picked, container, ctx) {
  const cs = ui.compareSearch[slotIdx];
  const reg = normalizeRegion(picked.region || cs?.region || ui.region || 'eu');
  const normalized = { ...picked, region: reg };
  const cid = String(normalized.id || normalized.name);
  if (cs) {
    cs.query = normalized.name || '';
    cs.open = false;
    cs.error = '';
  }
  ui.compareDetails[cid] = ui.compareDetails[cid]
    ? mergeHydratedCharacter(ui.compareDetails[cid], normalized)
    : normalized;
  ui.compareIds[slotIdx] = cid;
  drawPreservingArmoryState(container, ctx);
  await ensureCompareCharDetail(cid, container, ctx);
}

async function runCompareSlotSearch(slotIdx, container, ctx, { autoPickOnExact = false } = {}) {
  const cs = ui.compareSearch[slotIdx];
  if (!cs) return;
  const q = String(cs.query || '').trim();
  const reg = normalizeRegion(cs.region || ui.region || 'eu');
  cs.region = reg;

  if (q.length < 2) {
    cs.loading = false;
    cs.results = [];
    cs.error = '';
    cs.open = false;
    updateCompareSearchDropdownDom(slotIdx, container, ctx);
    return;
  }

  const seq = ++_compareSearchSeq[slotIdx];
  cs.loading = true;
  cs.error = '';
  cs.open = true;
  updateCompareSearchDropdownDom(slotIdx, container, ctx);

  try {
    const lang = resolvePlayNcLang(ctx);
    const res = await fetchJson(`/api/armory/search?${new URLSearchParams({
      keyword: q,
      region: reg,
      live: 'true',
      lang
    }).toString()}`);
    if (seq !== _compareSearchSeq[slotIdx]) return;
    const raw = Array.isArray(res?.results) ? res.results.filter((ch) => !isDemoCharacter(ch)) : [];
    cs.results = raw.map((ch) => ({ ...ch, region: normalizeRegion(ch.region || reg) }));
    cs.loading = false;
    cs.open = true;

    if (autoPickOnExact && cs.results.length > 0) {
      const exact = cs.results.find((ch) => String(ch.name || '').trim().toLowerCase() === q.toLowerCase()) || cs.results[0];
      if (exact) {
        await applyCompareSearchSelection(slotIdx, exact, container, ctx);
        return;
      }
    }
    updateCompareSearchDropdownDom(slotIdx, container, ctx);
  } catch (err) {
    if (seq !== _compareSearchSeq[slotIdx]) return;
    cs.loading = false;
    cs.results = [];
    cs.error = err?.message || (ctx?.t ? ctx.t('Suche fehlgeschlagen', 'Search failed') : 'Search failed');
    cs.open = true;
    updateCompareSearchDropdownDom(slotIdx, container, ctx);
  }
}

// ==================== MAIN DRAW & EVENT BINDING ====================

// ==================== ARMORY HISTORY TAB (CP LINE CHART + WHAT CHANGED TIMELINE) ====================

function normalizeHistorySeries(rawData, fallbackChar = null) {
  const rawPts = Array.isArray(rawData?.series) ? rawData.series
    : (Array.isArray(rawData?.points) ? rawData.points
    : (Array.isArray(rawData?.snapshots) ? rawData.snapshots
    : (Array.isArray(rawData?.history) ? rawData.history : [])));

  const milestoneByDay = new Map();
  if (Array.isArray(rawData?.milestones)) {
    for (const ms of rawData.milestones) {
      const dKey = String(ms?.day || ms?.date || '').slice(0, 10);
      const txt = String(ms?.text || ms?.short || ms?.summary || '').trim();
      if (dKey && txt) milestoneByDay.set(dKey, txt);
    }
  }

  const pts = rawPts
    .map((p, idx) => {
      const ts = p?.day || p?.timestampUtc || p?.timestamp || p?.recordedAtUtc || p?.date || p?.dateUtc || '';
      const dObj = ts ? new Date(ts) : null;
      const validDate = dObj && !Number.isNaN(dObj.getTime()) ? dObj : null;
      const label = p?.label || (validDate ? validDate.toISOString().slice(0, 10) : String(ts || `#${idx + 1}`).slice(0, 10));
      const cp = Number(p?.combatPower ?? p?.cp ?? p?.power ?? 0);
      const ilvl = Number(p?.itemLevel ?? p?.ilvl ?? 0);
      const gain = p?.gain !== undefined ? Number(p.gain) : null;
      const milestone = String(p?.milestone || p?.note || p?.summary || milestoneByDay.get(label) || '').trim();
      const active = p?.state ? String(p.state).toLowerCase() === 'active' : (Number(p?.changes || 0) > 0 || Number(p?.pieces || 0) > 0 || (gain !== null && gain !== 0));
      return { ts: validDate ? validDate.getTime() : idx, dateStr: label, cp, ilvl, gain, milestone, active };
    })
    .filter((p) => p.cp > 0)
    .sort((a, b) => a.ts - b.ts);

  if (pts.length === 0 && fallbackChar && Number(fallbackChar.combatPower || 0) > 0) {
    const today = new Date().toISOString().slice(0, 10);
    pts.push({
      ts: Date.now(),
      dateStr: today,
      cp: Number(fallbackChar.combatPower),
      ilvl: computeItemLevel(fallbackChar),
      gain: 0,
      milestone: 'Current Live Snapshot',
      active: true
    });
  }
  return pts;
}

function formatPieceDeltaTag(item) {
  if (!item) return '';
  const parts = [];
  if (Number(item.enchantLevel || 0) > 0) parts.push(`+${item.enchantLevel}`);
  if (Number(item.exceedLevel || 0) > 0) parts.push(`♦${item.exceedLevel}`);
  return parts.join(' ');
}

function normalizeHistoryChanges(rawData) {
  const raw = Array.isArray(rawData?.whatChanged) ? rawData.whatChanged
    : (Array.isArray(rawData?.changes) ? rawData.changes
    : (Array.isArray(rawData?.events) ? rawData.events
    : (Array.isArray(rawData?.timeline) ? rawData.timeline : [])));
  return raw.map((ev) => {
    const cpDelta = Number(ev?.gain ?? ev?.cpDelta ?? ev?.combatPowerDelta ?? ev?.deltaCp ?? 0);
    const moments = Array.isArray(ev?.moments) ? ev.moments : [];

    // Flatten Aion2IndexService moments (gear / arcana / upgrades / boards) AND accept direct arrays
    const swaps = Array.isArray(ev?.itemSwaps) ? [...ev.itemSwaps]
      : (Array.isArray(ev?.swaps) ? [...ev.swaps]
      : (Array.isArray(ev?.gearChanges) ? [...ev.gearChanges]
      : (Array.isArray(ev?.items) ? [...ev.items] : [])));
    const enchants = Array.isArray(ev?.enchantJumps) ? [...ev.enchantJumps]
      : (Array.isArray(ev?.enchants) ? [...ev.enchants] : []);
    const arcanas = Array.isArray(ev?.arcanaSwaps) ? [...ev.arcanaSwaps]
      : (Array.isArray(ev?.arcanas) ? [...ev.arcanas] : []);
    const daevanion = Array.isArray(ev?.daevanion) ? [...ev.daevanion]
      : (Array.isArray(ev?.daevanionProgress) ? [...ev.daevanionProgress] : []);

    for (const m of moments) {
      if (!m || typeof m !== 'object') continue;
      for (const g of (Array.isArray(m.gear) ? m.gear : [])) {
        const oldTag = formatPieceDeltaTag(g.before);
        const newTag = formatPieceDeltaTag(g.after);
        swaps.push({
          slot: g.slot || '',
          oldName: g.before?.name ? `${oldTag ? `${oldTag} ` : ''}${g.before.name}` : '',
          oldRarity: g.before?.grade || 'Unique',
          oldIconUrl: g.before?.iconUrl || '',
          newName: g.after?.name ? `${newTag ? `${newTag} ` : ''}${g.after.name}` : (g.slot || 'Item'),
          newRarity: g.after?.grade || 'Heroic',
          newIconUrl: g.after?.iconUrl || ''
        });
      }
      for (const ar of (Array.isArray(m.arcana) ? m.arcana : [])) {
        arcanas.push({
          slot: ar.slot || 'Arcana',
          oldName: ar.before?.name || '',
          newName: ar.after?.name || ar.before?.name || 'Arcana',
          oldIconUrl: ar.before?.iconUrl || '',
          newIconUrl: ar.after?.iconUrl || ''
        });
      }
      for (const up of (Array.isArray(m.upgrades) ? m.upgrades : [])) {
        enchants.push({
          itemName: up.after?.name || up.before?.name || up.slot || 'Upgrade',
          slot: up.slot || '',
          from: formatPieceDeltaTag(up.before) || '+0',
          to: formatPieceDeltaTag(up.after) || '+0'
        });
      }
      for (const bd of (Array.isArray(m.boards) ? m.boards : [])) {
        daevanion.push({
          boardName: bd.name || 'Board',
          iconUrl: bd.iconUrl || '',
          from: Number(bd.from || 0),
          to: Number(bd.open ?? bd.to ?? 0),
          total: Number(bd.total || 64)
        });
      }
    }

    const notes = Array.isArray(ev?.notes) ? [...ev.notes] : [];
    if (ev?.note && !notes.includes(ev.note)) notes.push(ev.note);
    if (ev?.summary && !notes.includes(ev.summary)) notes.push(ev.summary);
    const isProgress = ev?.isProgress !== undefined
      ? Boolean(ev.isProgress)
      : (Boolean(ev?.big) || cpDelta > 0 || swaps.length > 0 || enchants.length > 0 || arcanas.length > 0 || daevanion.length > 0);
    const dateLabel = String(
      ev?.dateLabel ||
      ev?.day ||
      (ev?.from && ev?.to ? `${ev.from} → ${ev.to}` : '') ||
      ev?.date ||
      (ev?.timestampUtc ? String(ev.timestampUtc).slice(0, 10) : '—')
    );
    return {
      dateLabel,
      cpDelta,
      ilvlDelta: Number(ev?.ilvlDelta ?? ev?.itemLevelDelta ?? 0),
      swaps,
      enchants,
      arcanas,
      daevanion,
      notes,
      isProgress
    };
  });
}

function renderHistorySvgChart(series, rivalSeries, rivalName, c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const W = 860;
  const H = 248;
  const PAD_L = 64;
  const PAD_R = 24;
  const PAD_T = 22;
  const PAD_B = 34;
  const plotW = W - PAD_L - PAD_R;
  const plotH = H - PAD_T - PAD_B;

  const allCps = [
    ...series.map((p) => p.cp),
    ...(Array.isArray(rivalSeries) ? rivalSeries.map((p) => p.cp) : [])
  ].filter((v) => v > 0);

  if (allCps.length === 0) {
    return `<div style="padding:44px;text-align:center;color:var(--text-muted);font-size:0.84rem;">${t('Noch keine historischen Combat-Power-Datenpunkte für diesen Zeitraum.', 'No historical Combat Power data points for this range yet.')}</div>`;
  }

  let minCp = Math.min(...allCps);
  let maxCp = Math.max(...allCps);
  if (minCp === maxCp) {
    minCp = Math.max(0, minCp - 1500);
    maxCp = maxCp + 1500;
  } else {
    const pad = Math.round((maxCp - minCp) * 0.14);
    minCp = Math.max(0, minCp - pad);
    maxCp = maxCp + pad;
  }

  const xOf = (idx, len) => (len <= 1 ? PAD_L + plotW / 2 : PAD_L + (idx / (len - 1)) * plotW);
  const yOf = (cp) => PAD_T + plotH - ((cp - minCp) / Math.max(1, maxCp - minCp)) * plotH;

  const mainCoords = series.map((p, i) => ({ ...p, x: xOf(i, series.length), y: yOf(p.cp), delta: i > 0 ? p.cp - series[i - 1].cp : 0 }));
  const linePath = mainCoords.map((pt, i) => `${i === 0 ? 'M' : 'L'} ${pt.x.toFixed(1)} ${pt.y.toFixed(1)}`).join(' ');
  const areaPath = mainCoords.length > 1
    ? `${linePath} L ${mainCoords[mainCoords.length - 1].x.toFixed(1)} ${(PAD_T + plotH).toFixed(1)} L ${mainCoords[0].x.toFixed(1)} ${(PAD_T + plotH).toFixed(1)} Z`
    : '';

  const rivalCoords = Array.isArray(rivalSeries) && rivalSeries.length > 0
    ? rivalSeries.map((p, i) => ({ ...p, x: xOf(i, rivalSeries.length), y: yOf(p.cp) }))
    : [];
  const rivalPath = rivalCoords.length > 1
    ? rivalCoords.map((pt, i) => `${i === 0 ? 'M' : 'L'} ${pt.x.toFixed(1)} ${pt.y.toFixed(1)}`).join(' ')
    : '';

  const yTicks = [0, 0.25, 0.5, 0.75, 1].map((frac) => {
    const val = Math.round(minCp + (maxCp - minCp) * frac);
    const y = yOf(val);
    return { val, y };
  });

  const xTickIndices = [];
  if (mainCoords.length <= 6) {
    mainCoords.forEach((_, i) => xTickIndices.push(i));
  } else {
    for (let k = 0; k < 6; k++) {
      xTickIndices.push(Math.round((k / 5) * (mainCoords.length - 1)));
    }
  }

  // Daily activity strip (up to 30 cells)
  const stripPts = mainCoords.slice(-30);

  return `
    <div class="a2-history-chart" data-history-chart-wrap>
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:6px;">
        <div style="display:flex;align-items:center;gap:12px;flex-wrap:wrap;font-size:0.74rem;">
          <span style="display:inline-flex;align-items:center;gap:5px;color:#7dd3fc;font-weight:700;">
            <span style="width:12px;height:3px;border-radius:2px;background:#38bdf8;box-shadow:0 0 8px #38bdf8;display:inline-block;"></span>
            ${esc(c.name)} (${fmtNum(ctx, mainCoords[mainCoords.length - 1]?.cp || c.combatPower)} CP)
          </span>
          ${rivalName ? `
            <span style="display:inline-flex;align-items:center;gap:5px;color:#fbbf24;font-weight:700;">
              <span style="width:12px;height:3px;border-radius:2px;background:#f59e0b;display:inline-block;"></span>
              ${esc(rivalName)}${rivalCoords.length ? ` (${fmtNum(ctx, rivalCoords[rivalCoords.length - 1].cp)} CP)` : ''}
              <button type="button" class="btn btn-ghost btn-xs" data-history-clear-rival style="padding:0 4px;font-size:0.68rem;color:#fca5a5;">✕</button>
            </span>` : ''}
        </div>
        <span class="muted" style="font-size:0.68rem;">${t('Fahre über Datenpunkte für Meilenstein-Details', 'Hover any data point for milestone tooltip')}</span>
      </div>

      <svg viewBox="0 0 ${W} ${H}" style="width:100%;height:auto;display:block;overflow:visible;" role="img" aria-label="Combat Power History Chart">
        <defs>
          <linearGradient id="a2HistAreaGrad" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#38bdf8" stop-opacity="0.28" />
            <stop offset="100%" stop-color="#38bdf8" stop-opacity="0.01" />
          </linearGradient>
          <filter id="a2HistGlow" x="-20%" y="-20%" width="140%" height="140%">
            <feGaussianBlur stdDeviation="3.2" result="blur" />
            <feMerge>
              <feMergeNode in="blur" />
              <feMergeNode in="SourceGraphic" />
            </feMerge>
          </filter>
        </defs>

        <!-- Horizontal Gridlines & Y Ticks -->
        ${yTicks.map((tk) => `
          <line x1="${PAD_L}" y1="${tk.y.toFixed(1)}" x2="${W - PAD_R}" y2="${tk.y.toFixed(1)}" stroke="rgba(148,163,184,0.12)" stroke-width="1" />
          <text x="${PAD_L - 8}" y="${(tk.y + 3.5).toFixed(1)}" text-anchor="end" fill="#94a3b8" font-size="10.5" font-family="var(--font-mono)">${esc(fmtNum(ctx, tk.val))}</text>
        `).join('')}

        <!-- Area Fill -->
        ${areaPath ? `<path d="${areaPath}" fill="url(#a2HistAreaGrad)" />` : ''}

        <!-- Optional Rival Curve -->
        ${rivalPath ? `<path d="${rivalPath}" fill="none" stroke="#f59e0b" stroke-width="2" stroke-dasharray="5 4" stroke-opacity="0.88" />` : ''}

        <!-- Glowing Cyan Combat Power Stroke -->
        ${mainCoords.length > 1 ? `<path d="${linePath}" fill="none" stroke="#38bdf8" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round" filter="url(#a2HistGlow)" />` : ''}

        <!-- X Axis Date Labels -->
        ${Array.from(new Set(xTickIndices)).map((idx) => {
          const pt = mainCoords[idx];
          if (!pt) return '';
          return `<text x="${pt.x.toFixed(1)}" y="${H - 8}" text-anchor="middle" fill="#94a3b8" font-size="10" font-family="var(--font-mono)">${esc(pt.dateStr.slice(5))}</text>`;
        }).join('')}

        <!-- Interactive Points + Milestone Rings -->
        ${mainCoords.map((pt, i) => {
          const isMilestone = Boolean(pt.milestone) || pt.delta >= 1500;
          return `
            <g class="a2-hist-pt" data-hist-pt-idx="${i}"
              data-hist-date="${esc(pt.dateStr)}"
              data-hist-cp="${esc(fmtNum(ctx, pt.cp))}"
              data-hist-delta="${pt.delta >= 0 ? `+${esc(fmtNum(ctx, pt.delta))}` : esc(fmtNum(ctx, pt.delta))}"
              data-hist-ilvl="${pt.ilvl > 0 ? esc(fmtNum(ctx, pt.ilvl)) : ''}"
              data-hist-milestone="${esc(pt.milestone)}"
              style="cursor:pointer;">
              <circle cx="${pt.x.toFixed(1)}" cy="${pt.y.toFixed(1)}" r="10" fill="transparent" />
              ${isMilestone ? `<circle cx="${pt.x.toFixed(1)}" cy="${pt.y.toFixed(1)}" r="6.5" fill="rgba(56,189,248,0.22)" stroke="#7dd3fc" stroke-width="1.2" />` : ''}
              <circle cx="${pt.x.toFixed(1)}" cy="${pt.y.toFixed(1)}" r="${isMilestone ? 4 : 3}" fill="${pt.delta > 0 ? '#38bdf8' : '#94a3b8'}" stroke="#070a12" stroke-width="1.4" />
            </g>`;
        }).join('')}
      </svg>

      <!-- Floating Milestone Callout Tooltip -->
      <div class="a2-history-tooltip" data-history-tooltip></div>

      <!-- Daily Activity Strip -->
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-top:4px;">
        <span style="font-size:0.64rem;font-weight:800;letter-spacing:0.08em;text-transform:uppercase;color:var(--text-muted);">${t('Tägliche Aktivität', 'Daily Activity Strip')}</span>
        <span class="mono muted" style="font-size:0.65rem;">${stripPts.length} ${t('Snapshots', 'snapshots')}</span>
      </div>
      <div class="a2-history-activity-strip">
        ${stripPts.map((pt) => {
          const active = pt.delta !== 0 || Boolean(pt.milestone);
          const barH = active ? Math.min(100, Math.max(38, 38 + Math.min(62, Math.round(Math.abs(pt.delta) / 100)))) : 24;
          return `<div class="a2-history-activity-cell${active ? ' is-active' : ''}" style="height:${barH}%;" title="${esc(`${pt.dateStr}: ${fmtNum(ctx, pt.cp)} CP (${pt.delta >= 0 ? '+' : ''}${fmtNum(ctx, pt.delta)})`)}"></div>`;
        }).join('')}
      </div>
    </div>
  `;
}

function renderHistoryTab(c, ctx) {
  const t = ctx.t || ((de, en) => en);
  const key = makeHistoryKey(c, ui.historyDays);
  const raw = ui.historyCache[key] || null;
  const series = normalizeHistorySeries(raw, c);
  const rivalSeries = ui.historyRivalData?.raw ? normalizeHistorySeries(ui.historyRivalData.raw, null) : [];
  const allChanges = normalizeHistoryChanges(raw);
  const visibleChanges = ui.historyFilter === 'progress'
    ? allChanges.filter((ev) => ev.isProgress)
    : allChanges;

  const firstPt = series[0] || null;
  const lastPt = series[series.length - 1] || null;
  const kpiSummary = raw?.kpis || raw?.summary || raw || {};
  const cpGained = Number(kpiSummary.cpGained ?? kpiSummary.combatPowerGained ?? kpiSummary.cpDelta ?? (firstPt && lastPt ? lastPt.cp - firstPt.cp : 0));
  const curIlvl = computeItemLevel(c) || lastPt?.ilvl || 0;
  const ilvlDelta = Number(kpiSummary.itemLevelDelta ?? kpiSummary.ilvlDelta ?? (firstPt && lastPt && firstPt.ilvl && lastPt.ilvl ? lastPt.ilvl - firstPt.ilvl : 0));
  const newPieces = Number(kpiSummary.newPieces ?? kpiSummary.piecesChanged ?? allChanges.reduce((acc, ev) => acc + ev.swaps.length + ev.arcanas.length, 0));
  const activeDays = Number(kpiSummary.activeDays ?? allChanges.filter((ev) => ev.isProgress).length);
  const totalDays = Number(kpiSummary.totalDays ?? (ui.historyDays > 0 ? ui.historyDays : Math.max(1, series.length)));
  const lastChangeLabel = String(kpiSummary.lastChangeLabel || kpiSummary.lastChange || (allChanges[0]?.dateLabel) || (lastPt?.dateStr) || '—');
  const sourceTag = raw?.source || 'aion2index.com + Local Snapshots';

  const rivalCands = [...ui.roster, ...ui.pinned]
    .filter((x) => x?.name && x.name.toLowerCase() !== String(c.name || '').toLowerCase())
    .slice(0, 6);

  return `
    <!-- History Controls Bar -->
    <div class="card" style="padding:13px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;">
        <div>
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <h4 style="font-size:0.96rem;margin:0;">📈 ${t('Charakter-Verlauf & Fortschritt', 'Character Progression History')}</h4>
            <span class="badge" style="font-size:0.65rem;background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.4);">${esc(sourceTag)}</span>
          </div>
          <div style="font-size:0.74rem;color:var(--text-secondary);margin-top:2px;">
            ${t('Historische Combat-Power-Entwicklung, Ausrüstungswechsel, Verzauberungs-Sprünge & Daevanion-Fortschritt.', 'Historical Combat Power progression, item swaps, enchant/exceed jumps & Daevanion board progress.')}
          </div>
        </div>
        <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
          <div style="display:inline-flex;border-radius:8px;border:1px solid var(--border-subtle);overflow:hidden;">
            ${[
              { d: 7, label: '7d' },
              { d: 30, label: '30d' },
              { d: 90, label: '90d' },
              { d: 0, label: t('Alle', 'All') }
            ].map((opt) => `
              <button type="button" data-history-days="${opt.d}"
                class="btn btn-xs ${Number(ui.historyDays) === opt.d ? 'btn-primary' : 'btn-ghost'}"
                style="border-radius:0;padding:4px 9px;font-size:0.74rem;">
                ${opt.label}
              </button>`).join('')}
          </div>
          <button type="button" class="btn btn-xs ${ui.historyRivalOpen ? 'btn-primary' : 'btn-ghost'}" data-history-toggle-rival style="border:1px solid var(--border-subtle);">
            + ${t('Rivalen vergleichen', 'Add a rival')}
          </button>
          <button type="button" class="btn btn-xs btn-ghost" data-history-refresh style="border:1px solid var(--border-subtle);" ${ui.historyLoading ? 'disabled' : ''}>
            ↻ ${t('Sync', 'Refresh')}
          </button>
        </div>
      </div>

      ${ui.historyRivalOpen ? `
        <div class="panel" style="margin-top:10px;padding:10px 12px;border-color:rgba(245,158,11,0.42);background:rgba(245,158,11,0.07);">
          <form data-history-rival-form style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <input class="input" data-history-rival-input value="${esc(ui.historyRivalQuery)}"
              placeholder="${t('Rivalen-Charaktername eingeben…', 'Enter rival character name…')}"
              style="flex:1;min-width:190px;padding:5px 10px;font-size:0.8rem;" />
            <button type="submit" class="btn btn-primary btn-xs" ${ui.historyRivalLoading ? 'disabled' : ''}>
              ${ui.historyRivalLoading ? t('Lade…', 'Loading…') : `⚔ ${t('Vergleichen', 'Compare')}`}
            </button>
          </form>
          ${rivalCands.length > 0 ? `
            <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;margin-top:7px;">
              <span class="muted" style="font-size:0.69rem;">${t('Schnellwahl:', 'Quick pick:')}</span>
              ${rivalCands.map((rc) => `
                <button type="button" class="btn btn-ghost btn-xs" data-history-pick-rival="${esc(rc.name)}" data-history-pick-server="${esc(rc.server || '')}" data-history-pick-region="${esc(rc.region || ui.region)}" style="border:1px solid var(--border-subtle);font-size:0.7rem;">
                  ${esc(rc.name)}
                </button>`).join('')}
            </div>` : ''}
        </div>` : ''}
    </div>

    ${ui.historyError ? `<div class="card" style="padding:10px 14px;margin-bottom:12px;border-color:rgba(245,158,11,0.45);color:#fde68a;font-size:0.8rem;">⚠ ${esc(ui.historyError)}</div>` : ''}

    <!-- 5 KPI Cards -->
    <div class="a2-history-kpi-grid">
      <div class="card" style="padding:10px 13px;border-top:2px solid ${cpGained >= 0 ? '#4ade80' : '#f87171'};">
        <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.07em;color:var(--text-muted);">${t('Combat Power Gewinn', 'Combat Power Gained')}</div>
        <div class="mono" style="font-size:1.2rem;font-weight:900;color:${cpGained > 0 ? '#4ade80' : cpGained < 0 ? '#f87171' : '#e2e8f0'};margin-top:3px;">
          ${cpGained > 0 ? '+' : ''}${fmtNum(ctx, cpGained)}
        </div>
      </div>
      <div class="card" style="padding:10px 13px;border-top:2px solid #fbbf24;">
        <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.07em;color:var(--text-muted);">${t('Item Level', 'Item Level')}</div>
        <div class="mono" style="font-size:1.2rem;font-weight:900;color:#fbbf24;margin-top:3px;">
          ${curIlvl > 0 ? fmtNum(ctx, curIlvl) : '—'}
          ${ilvlDelta !== 0 ? `<span style="font-size:0.72rem;color:${ilvlDelta > 0 ? '#4ade80' : '#f87171'};margin-left:4px;">${ilvlDelta > 0 ? '+' : ''}${ilvlDelta}</span>` : ''}
        </div>
      </div>
      <div class="card" style="padding:10px 13px;border-top:2px solid #38bdf8;">
        <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.07em;color:var(--text-muted);">${t('Neue Ausrüstung', 'New Pieces')}</div>
        <div class="mono" style="font-size:1.2rem;font-weight:900;color:#38bdf8;margin-top:3px;">${newPieces}</div>
      </div>
      <div class="card" style="padding:10px 13px;border-top:2px solid #a78bfa;">
        <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.07em;color:var(--text-muted);">${t('Aktive Tage', 'Active Days')}</div>
        <div class="mono" style="font-size:1.2rem;font-weight:900;color:#c4b5fd;margin-top:3px;">${activeDays} <span style="font-size:0.72rem;color:var(--text-muted);">/ ${totalDays}</span></div>
      </div>
      <div class="card" style="padding:10px 13px;border-top:2px solid #2dd4bf;">
        <div style="font-size:0.65rem;font-weight:800;text-transform:uppercase;letter-spacing:0.07em;color:var(--text-muted);">${t('Letzte Änderung', 'Last Change')}</div>
        <div class="mono" style="font-size:0.96rem;font-weight:800;color:#5eead4;margin-top:5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(lastChangeLabel)}">${esc(lastChangeLabel)}</div>
      </div>
    </div>

    <!-- Combat Power Line Chart + Daily Activity Strip -->
    <div style="margin-bottom:12px;">
      ${ui.historyLoading && !raw
        ? `<div class="card" style="padding:48px;text-align:center;color:var(--text-secondary);">⏳ ${t('Lade Combat-Power-Verlauf…', 'Loading Combat Power history…')}</div>`
        : renderHistorySvgChart(series, rivalSeries, ui.historyRivalData?.name || '', c, ctx)}
    </div>

    <!-- WHAT CHANGED Timeline -->
    <div class="card" style="padding:14px 16px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
        <div style="display:flex;align-items:center;gap:8px;">
          <h4 style="font-size:0.9rem;margin:0;letter-spacing:0.06em;text-transform:uppercase;">⚡ ${t('WAS SICH GEÄNDERT HAT', 'WHAT CHANGED')}</h4>
          <span class="pill mono" style="font-size:0.7rem;">${visibleChanges.length}</span>
        </div>
        <div style="display:inline-flex;border-radius:8px;border:1px solid var(--border-subtle);overflow:hidden;">
          <button type="button" data-history-filter="progress" class="btn btn-xs ${ui.historyFilter === 'progress' ? 'btn-primary' : 'btn-ghost'}" style="border-radius:0;padding:4px 10px;font-size:0.73rem;">
            ${t('Fortschritt', 'Progress')}
          </button>
          <button type="button" data-history-filter="all" class="btn btn-xs ${ui.historyFilter === 'all' ? 'btn-primary' : 'btn-ghost'}" style="border-radius:0;padding:4px 10px;font-size:0.73rem;">
            ${t('Alle Änderungen', 'All changes')}
          </button>
        </div>
      </div>

      ${visibleChanges.length === 0
        ? `<div class="empty-state" style="padding:1.4rem;font-size:0.8rem;">
            ${t('Noch keine Ausrüstungs- oder Fortschrittsänderungen in diesem Zeitraum erfasst. Jeder Armory-Abruf speichert automatisch einen lokalen Snapshot.', 'No gear or progression changes recorded in this range yet. Every Armory inspect automatically saves a local progression snapshot.')}
          </div>`
        : `<div class="a2-what-changed-list">
            ${visibleChanges.map((ev) => `
              <div class="a2-what-changed-card">
                <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
                  <span class="mono" style="font-size:0.8rem;font-weight:800;color:#e2e8f0;">📅 ${esc(ev.dateLabel)}</span>
                  <div style="display:flex;align-items:center;gap:6px;">
                    ${ev.cpDelta !== 0 ? `<span class="badge mono" style="font-size:0.72rem;background:${ev.cpDelta > 0 ? 'rgba(34,197,94,0.16)' : 'rgba(239,68,68,0.16)'};color:${ev.cpDelta > 0 ? '#4ade80' : '#fca5a5'};border:1px solid ${ev.cpDelta > 0 ? 'rgba(34,197,94,0.45)' : 'rgba(239,68,68,0.45)'};">${ev.cpDelta > 0 ? '+' : ''}${fmtNum(ctx, ev.cpDelta)} CP</span>` : ''}
                    ${ev.ilvlDelta !== 0 ? `<span class="pill mono" style="font-size:0.7rem;color:#fbbf24;">${ev.ilvlDelta > 0 ? '+' : ''}${ev.ilvlDelta} iLvl</span>` : ''}
                  </div>
                </div>

                <!-- Old -> New Item Icon Swaps -->
                ${ev.swaps.length > 0 ? `
                  <div style="display:flex;flex-direction:column;gap:6px;">
                    ${ev.swaps.map((sw) => {
                      const oldR = strictRarity(sw.oldRarity || 'Unique');
                      const newR = strictRarity(sw.newRarity || sw.rarity || 'Heroic');
                      return `
                        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;padding:6px 9px;border-radius:8px;background:rgba(15,23,42,0.72);border:1px solid rgba(148,163,184,0.14);font-size:0.75rem;">
                          ${sw.slot ? `<span class="pill" style="font-size:0.65rem;padding:1px 6px;">${esc(sw.slot)}</span>` : ''}
                          ${sw.oldName ? `
                            <span style="display:inline-flex;align-items:center;gap:5px;opacity:0.78;">
                              ${sw.oldIconUrl ? `<img src="${esc(sw.oldIconUrl)}" alt="" referrerpolicy="no-referrer" style="width:22px;height:22px;border-radius:4px;border:1px solid ${oldR.border};object-fit:cover;" onerror="this.style.display='none';" />` : ''}
                              <span style="color:${oldR.text};">${esc(sw.oldName)}</span>
                            </span>
                            <span style="color:#38bdf8;font-weight:900;">→</span>` : ''}
                          <span style="display:inline-flex;align-items:center;gap:5px;">
                            ${(sw.newIconUrl || sw.iconUrl) ? `<img src="${esc(sw.newIconUrl || sw.iconUrl)}" alt="" referrerpolicy="no-referrer" style="width:24px;height:24px;border-radius:5px;border:1.5px solid ${newR.border};object-fit:cover;" onerror="this.style.display='none';" />` : ''}
                            <strong style="color:${newR.text};">${esc(sw.newName || sw.name || 'Item')}</strong>
                          </span>
                        </div>`;
                    }).join('')}
                  </div>` : ''}

                <!-- Enchant / Exceed Jumps -->
                ${ev.enchants.length > 0 ? `
                  <div style="display:flex;flex-wrap:wrap;gap:6px;">
                    ${ev.enchants.map((en) => {
                      const eqHit = (Array.isArray(c.equipment) ? c.equipment : []).find((x) =>
                        (en.itemName && String(x.itemName || '').toLowerCase() === String(en.itemName).toLowerCase()) ||
                        (en.slot && String(x.slot || '').toLowerCase() === String(en.slot).toLowerCase())
                      );
                      const enIcon = en.iconUrl || eqHit?.iconUrl || '';
                      return `
                      <span class="badge" style="display:inline-flex;align-items:center;gap:5px;font-size:0.71rem;background:rgba(245,158,11,0.14);color:#fde68a;border:1px solid rgba(245,158,11,0.38);">
                        ${enIcon ? `<img src="${esc(enIcon)}" alt="" referrerpolicy="no-referrer" style="width:16px;height:16px;border-radius:3px;object-fit:cover;" onerror="this.style.display='none';" />` : '✦'}
                        <span>${esc(en.itemName || en.slot || 'Enchant')}: <strong class="mono">${esc(en.from || '')} → ${esc(en.to || '')}</strong></span>
                      </span>`;
                    }).join('')}
                  </div>` : ''}

                <!-- Arcana Swaps -->
                ${ev.arcanas.length > 0 ? `
                  <div style="display:flex;flex-wrap:wrap;gap:6px;">
                    ${ev.arcanas.map((ar) => {
                      const arHit = (Array.isArray(c.arcanas) ? c.arcanas : []).find((x) =>
                        (ar.newName && String(x.itemName || '').toLowerCase() === String(ar.newName).toLowerCase()) ||
                        (ar.slot && String(x.slot || '').toLowerCase() === String(ar.slot).toLowerCase())
                      );
                      const arIcon = ar.iconUrl || ar.newIconUrl || arHit?.iconUrl || '';
                      return `
                      <span class="badge" style="display:inline-flex;align-items:center;gap:5px;font-size:0.71rem;background:rgba(168,85,247,0.16);color:#e9d5ff;border:1px solid rgba(168,85,247,0.42);">
                        ${arIcon ? `<img src="${esc(arIcon)}" alt="" referrerpolicy="no-referrer" style="width:16px;height:16px;border-radius:3px;object-fit:cover;" onerror="this.style.display='none';" />` : '🃏'}
                        <span>${esc(ar.slot || 'Arcana')}: ${ar.oldName ? `${esc(ar.oldName)} → ` : ''}<strong>${esc(ar.newName || ar.name || '')}</strong></span>
                      </span>`;
                    }).join('')}
                  </div>` : ''}

                <!-- Daevanion Board Progress Bars -->
                ${ev.daevanion.length > 0 ? `
                  <div style="display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:6px;">
                    ${ev.daevanion.map((dv) => {
                      const cur = Number(dv.to ?? dv.openNodes ?? dv.current ?? 0);
                      const prev = Number(dv.from ?? dv.previous ?? 0);
                      const max = Math.max(cur, Number(dv.total ?? dv.max ?? 64), 1);
                      const pct = Math.min(100, Math.round((cur / max) * 100));
                      return `
                        <div class="panel" style="padding:6px 8px;">
                          <div style="display:flex;justify-content:space-between;font-size:0.7rem;margin-bottom:4px;">
                            <span style="font-weight:700;color:#5eead4;">💠 ${esc(dv.boardName || dv.name || 'Board')}</span>
                            <span class="mono" style="color:#7dd3fc;">${prev > 0 ? `${prev} → ` : ''}${cur}/${max}</span>
                          </div>
                          <div style="height:4px;border-radius:999px;background:rgba(148,163,184,0.16);overflow:hidden;">
                            <div style="width:${pct}%;height:100%;background:linear-gradient(90deg,#14b8a6,#38bdf8);"></div>
                          </div>
                        </div>`;
                    }).join('')}
                  </div>` : ''}

                ${ev.notes.length > 0 ? `
                  <div style="font-size:0.73rem;color:var(--text-secondary);">
                    ${ev.notes.map((n) => `<div>• ${esc(n)}</div>`).join('')}
                  </div>` : ''}
              </div>`).join('')}
          </div>`}
    </div>
  `;
}

function draw(container, ctx) {
  ensureArmoryStyles();
  destroyAllArmory3dViewers();
  const t = ctx.t || ((de, en) => en);
  const c = ui.inspectedChar;

  container.innerHTML = `
    <div data-armory-root>
      ${ui.swrRefreshing ? `<div class="armory-swr-bar" role="progressbar" aria-label="${esc(t('Aktualisiere Charakterdaten…', 'Refreshing character data…'))}"></div>` : ''}
      ${renderRosterStrip(ctx)}

      <!-- Compact Search Bar -->
      <div class="card" style="padding:10px 12px;margin-bottom:12px;">
        <form data-armory-search-form class="armory-search-grid">
          <input class="input" name="keyword" value="${esc(ui.keyword)}" placeholder="${t('Charaktername suchen…', 'Search character name…')}" />
          <select class="select" name="region">
            ${REGIONS.map((r) => `<option value="${r.id}" ${ui.region === r.id ? 'selected' : ''}>${esc(resolveEffectiveLang(ctx) === 'en' ? r.labelEn : r.labelDe)}</option>`).join('')}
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

      ${renderFavoriteLegionsBar(ctx)}

      ${renderOpenTabsBar(ctx)}

      ${ui.inspectLoading && !c
        ? (ui.directLoadingTarget
            ? `<div class="card a2-direct-loading-card">
                <div style="display:flex;align-items:center;gap:12px;">
                  ${renderAvatar(ui.directLoadingTarget, getClassColor(ctx, ui.directLoadingTarget.className), 52)}
                  <div style="text-align:left;">
                    <div style="font-size:1.12rem;font-weight:800;color:#f8fafc;">${esc(ui.directLoadingTarget.name)}</div>
                    <div style="font-size:0.8rem;color:var(--text-secondary);display:flex;align-items:center;gap:6px;flex-wrap:wrap;margin-top:2px;">
                      ${ui.directLoadingTarget.className ? `${renderClassIcon(ui.directLoadingTarget.className, 15)} <span>${esc(armoryClassLabel(ui.directLoadingTarget.className, ctx))}</span> ·` : ''}
                      <span>🌐 ${esc(ui.directLoadingTarget.serverName || 'Server')} · ${esc(getRegionDisplayLabel(ui.directLoadingTarget.region, ctx))}</span>
                    </div>
                  </div>
                </div>
                <div style="display:inline-flex;align-items:center;gap:8px;font-size:0.84rem;color:#7dd3fc;">
                  <span class="legion-spinner" style="width:16px;height:16px;border-width:2.2px;"></span>
                  <span>${t('Öffne direktes Armory-Profil…', 'Opening direct Armory profile…')}</span>
                </div>
              </div>`
            : `<div class="card" style="padding:44px;text-align:center;color:var(--text-secondary);">✦ ${t('Lade Live Charakter-Profil von PlayNC…', 'Loading live character profile from PlayNC…')}</div>`)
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
            ${ui.profileTab === 'history' ? renderHistoryTab(c, ctx) : ''}
            ${ui.profileTab === 'daevanion' ? renderDaevanionTab(c, ctx) : ''}
            ${ui.profileTab === 'upgrades' ? renderSoulBindingTab(c, ctx) : ''}
            ${ui.profileTab === 'arcanas' ? renderArcanasTab(c, ctx) : ''}
            ${ui.profileTab === 'genus' ? renderGenusInsightTab(c, ctx) : ''}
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

  // Multi-Character Browser Tabs (Switch, Close, Add +, Compare Open Tabs)
  container.querySelectorAll('[data-armory-tab-select]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const key = btn.getAttribute('data-armory-tab-select');
      if (key) switchOpenTab(key, container, ctx);
    });
  });
  container.querySelectorAll('[data-armory-tab-close]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const key = btn.getAttribute('data-armory-tab-close');
      if (key) closeOpenTab(key, container, ctx);
    });
  });
  container.querySelector('[data-armory-tab-add]')?.addEventListener('click', () => {
    const searchInput = container.querySelector('[data-armory-search-form] input[name="keyword"]');
    if (searchInput) {
      searchInput.scrollIntoView({ behavior: 'smooth', block: 'center' });
      searchInput.focus();
      searchInput.select?.();
    }
  });
  container.querySelector('[data-armory-compare-open-tabs]')?.addEventListener('click', () => {
    if (ui.openTabs.length < 2) return;
    const activeTab = ui.openTabs.find((tab) => tab.key === ui.activeTabKey) || ui.openTabs[0];
    const otherTab = ui.openTabs.find((tab) => tab.key !== activeTab.key) || ui.openTabs[1];
    if (!activeTab || !otherTab) return;
    const idA = String(activeTab.id || activeTab.name);
    const idB = String(otherTab.id || otherTab.name);
    if (activeTab.detail) ui.compareDetails[idA] = activeTab.detail;
    if (otherTab.detail) ui.compareDetails[idB] = otherTab.detail;
    ui.compareIds = [idA, idB];
    ui.profileTab = 'compare';
    draw(container, ctx);
    ensureCompareCharDetail(idA, container, ctx);
    ensureCompareCharDetail(idB, container, ctx);
  });

  // Mount User Card showcase when Overview tab & toggle active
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

  // Toggle User Card Showcase
  container.querySelector('[data-toggle-3d-model]')?.addEventListener('click', () => {
    ui.show3dModel = !ui.show3dModel;
    drawPreservingArmoryState(container, ctx);
  });

  // Expand / collapse Combat Power Breakdown category row
  container.querySelectorAll('[data-toggle-cp-cat]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.getAttribute('data-toggle-cp-cat');
      if (!key) return;
      ui.expandedCpCategory = ui.expandedCpCategory === key ? null : key;
      drawPreservingArmoryState(container, ctx);
    });
  });

  // Select Gear Upgrade slot to inspect Soul Imprint breakdown & reroll probabilities
  container.querySelectorAll('[data-select-upgrade-slot]').forEach((row) => {
    const selectSlot = () => {
      const key = row.getAttribute('data-select-upgrade-slot');
      if (!key) return;
      ui.selectedUpgradeSlotKey = key;
      drawPreservingArmoryState(container, ctx);
    };
    row.addEventListener('click', selectSlot);
    row.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        selectSlot();
      }
    });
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

  // Favorite Legions Quick-Access Bar & Toggle Buttons (Hero Header + Legion Modal Header)
  container.querySelectorAll('[data-open-fav-legion]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const legionName = btn.getAttribute('data-open-fav-legion') || '';
      const region = btn.getAttribute('data-fav-legion-region') || ui.region;
      const serverId = Number(btn.getAttribute('data-fav-legion-server-id') || 0);
      const serverName = btn.getAttribute('data-fav-legion-server-name') || '';
      const faction = btn.getAttribute('data-fav-legion-faction') || '';
      if (legionName) {
        openLegionModal({ legionName, serverId, serverName, region, faction }, container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-unpin-fav-legion]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const key = btn.getAttribute('data-unpin-fav-legion') || '';
      const name = btn.getAttribute('data-unpin-fav-name') || '';
      if (key) removeFavoriteLegion(key, name, container, ctx);
    });
  });

  container.querySelectorAll('[data-toggle-fav-legion]').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const legionName = btn.getAttribute('data-toggle-fav-legion') || '';
      if (!legionName) return;
      const entry = {
        legionName,
        region: btn.getAttribute('data-fav-region') || ui.region,
        serverId: Number(btn.getAttribute('data-fav-server-id') || 0) || 0,
        serverName: btn.getAttribute('data-fav-server-name') || '',
        faction: btn.getAttribute('data-fav-faction') || '',
        memberCount: Number(btn.getAttribute('data-fav-member-count') || 0) || 0,
        avgCombatPower: Number(btn.getAttribute('data-fav-avg-cp') || 0) || 0
      };
      toggleFavoriteLegion(entry, container, ctx);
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
    drawPreservingLegionFocus(container, ctx, { forceFullModal: true });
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
      const name = btn.getAttribute('data-roster-name') || '';
      const region = btn.getAttribute('data-roster-region') || ui.region;
      const serverId = btn.getAttribute('data-roster-server-id') || '';
      inspectCharacter(id, region, serverId, container, ctx, { fallbackName: name });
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
      if (tab === 'daevanion' && ui.inspectedChar?.daevanionBoards?.length) {
        if (!ui.selectedBoardId) {
          loadDaevanionBoard(ui.inspectedChar.daevanionBoards[0].id, container, ctx);
        } else {
          draw(container, ctx);
        }
        loadAllDaevanionBoardsSilent(ui.inspectedChar, container, ctx);
        return;
      }
      if (tab === 'history' && ui.inspectedChar) {
        draw(container, ctx);
        loadCharacterHistory(ui.inspectedChar, ui.historyDays, container, ctx);
        return;
      }
      if (tab === 'genus' && ui.inspectedChar) {
        draw(container, ctx);
        loadGenusInsight(ui.inspectedChar, container, ctx);
        return;
      }
      if (tab === 'compare') {
        if (ui.inspectedChar?.id) ui.compareDetails[ui.inspectedChar.id] = ui.inspectedChar;
        const idA = String(ui.compareIds[0] || ui.inspectedChar?.id || '');
        const idB = String(ui.compareIds[1] || (ui.openTabs.find((tb) => String(tb.id) !== idA)?.id || ''));
        if (idA) ui.compareIds[0] = idA;
        if (idB) ui.compareIds[1] = idB;
        draw(container, ctx);
        if (idA) ensureCompareCharDetail(idA, container, ctx);
        if (idB) ensureCompareCharDetail(idB, container, ctx);
        return;
      }
      draw(container, ctx);
    });
  });

  // Load all 7 Daevanion boards button (ALL BOARDS · TOTALS)
  container.querySelector('[data-armory-daev-load-all]')?.addEventListener('click', () => {
    if (ui.inspectedChar) loadAllDaevanionBoardsSilent(ui.inspectedChar, container, ctx);
  });

  // Genus Insight manual refresh
  container.querySelector('[data-refresh-genus]')?.addEventListener('click', () => {
    if (ui.inspectedChar) loadGenusInsight(ui.inspectedChar, container, ctx, { force: true });
  });

  // History Tab controls (Range toggle, Filter toggle, Refresh, Rival comparison & SVG hover tooltip)
  container.querySelectorAll('[data-history-days]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const d = Number(btn.getAttribute('data-history-days') || 0);
      if (ui.inspectedChar) loadCharacterHistory(ui.inspectedChar, d, container, ctx);
    });
  });
  container.querySelectorAll('[data-history-filter]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const f = btn.getAttribute('data-history-filter');
      if (f && f !== ui.historyFilter) {
        ui.historyFilter = f;
        drawPreservingArmoryState(container, ctx);
      }
    });
  });
  container.querySelector('[data-history-refresh]')?.addEventListener('click', () => {
    if (ui.inspectedChar) loadCharacterHistory(ui.inspectedChar, ui.historyDays, container, ctx, { force: true });
  });
  container.querySelector('[data-history-toggle-rival]')?.addEventListener('click', () => {
    ui.historyRivalOpen = !ui.historyRivalOpen;
    drawPreservingArmoryState(container, ctx);
  });
  container.querySelector('[data-history-clear-rival]')?.addEventListener('click', () => {
    ui.historyRivalData = null;
    drawPreservingArmoryState(container, ctx);
  });
  container.querySelector('[data-history-rival-input]')?.addEventListener('input', (e) => {
    ui.historyRivalQuery = e.target.value || '';
  });
  container.querySelector('[data-history-rival-form]')?.addEventListener('submit', (e) => {
    e.preventDefault();
    const nm = String(ui.historyRivalQuery || '').trim();
    if (nm && ui.inspectedChar) {
      loadHistoryRival(nm, ui.inspectedChar.server || '', ui.inspectedChar.region || ui.region, ui.inspectedChar, container, ctx);
    }
  });
  container.querySelectorAll('[data-history-pick-rival]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const nm = btn.getAttribute('data-history-pick-rival') || '';
      const srv = btn.getAttribute('data-history-pick-server') || ui.inspectedChar?.server || '';
      const reg = btn.getAttribute('data-history-pick-region') || ui.inspectedChar?.region || ui.region;
      if (nm && ui.inspectedChar) {
        loadHistoryRival(nm, srv, reg, ui.inspectedChar, container, ctx);
      }
    });
  });
  const histChartWrap = container.querySelector('[data-history-chart-wrap]');
  const histTip = histChartWrap?.querySelector('[data-history-tooltip]');
  if (histChartWrap && histTip) {
    histChartWrap.querySelectorAll('[data-hist-pt-idx]').forEach((ptEl) => {
      ptEl.addEventListener('mouseenter', (e) => {
        const dt = ptEl.getAttribute('data-hist-date') || '';
        const cp = ptEl.getAttribute('data-hist-cp') || '';
        const delta = ptEl.getAttribute('data-hist-delta') || '';
        const ilvl = ptEl.getAttribute('data-hist-ilvl') || '';
        const ms = ptEl.getAttribute('data-hist-milestone') || '';
        histTip.innerHTML = `
          <div class="mono" style="font-weight:800;color:#7dd3fc;">${esc(dt)}</div>
          <div class="mono" style="font-size:0.86rem;font-weight:900;color:#f8fafc;margin-top:2px;">${esc(cp)} CP <span style="font-size:0.72rem;color:${delta.startsWith('-') ? '#fca5a5' : '#4ade80'};">(${esc(delta)})</span></div>
          ${ilvl ? `<div class="mono" style="font-size:0.7rem;color:#fbbf24;">iLvl ${esc(ilvl)}</div>` : ''}
          ${ms ? `<div style="margin-top:4px;padding-top:4px;border-top:1px solid rgba(148,163,184,0.18);color:#cbd5e1;font-size:0.7rem;">✦ ${esc(ms)}</div>` : ''}
        `;
        const rect = histChartWrap.getBoundingClientRect();
        const relX = Math.min(rect.width - 210, Math.max(10, e.clientX - rect.left + 12));
        const relY = Math.max(10, e.clientY - rect.top - 58);
        histTip.style.left = `${Math.round(relX)}px`;
        histTip.style.top = `${Math.round(relY)}px`;
        histTip.style.display = 'block';
      });
      ptEl.addEventListener('mouseleave', () => {
        histTip.style.display = 'none';
      });
    });
  }

  container.querySelector('[data-hero-refresh]')?.addEventListener('click', async () => {
    const c = ui.inspectedChar;
    if (!c) return;
    ui.charCache = {};
    ui.resonanceCache = {};
    ui.boardCache = {};
    delete ui.observedSpecCache[makeObservedSpecKey(c)];
    delete ui.kiskCharCache[makeKiskCharKey(c)];
    await inspectCharacter(c.id, c.region || ui.region, c.serverId || '', container, ctx, { fallbackName: c.name || '', keepTab: true });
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
      if (ui.compareSearch[slotIdx]) {
        ui.compareSearch[slotIdx].open = false;
        ui.compareSearch[slotIdx].query = '';
      }
      draw(container, ctx);
      if (val) {
        await ensureCompareCharDetail(val, container, ctx);
      }
    });
  });

  // Live type-to-search inputs inside Deep Character Compare (Char A & Char B)
  container.querySelectorAll('[data-compare-search-input]').forEach((inp) => {
    const slotIdx = Number(inp.getAttribute('data-compare-search-input'));
    const cs = ui.compareSearch[slotIdx] || (ui.compareSearch[slotIdx] = { query: '', region: '', loading: false, results: [], error: '', open: false });

    inp.addEventListener('input', () => {
      cs.query = inp.value;
      if (_compareSearchTimers[slotIdx]) clearTimeout(_compareSearchTimers[slotIdx]);
      if (cs.query.trim().length < 2) {
        cs.open = false;
        cs.results = [];
        cs.error = '';
        updateCompareSearchDropdownDom(slotIdx, container, ctx);
        return;
      }
      _compareSearchTimers[slotIdx] = setTimeout(() => {
        runCompareSlotSearch(slotIdx, container, ctx, { autoPickOnExact: false });
      }, 300);
    });

    inp.addEventListener('focus', () => {
      if ((cs.results?.length || 0) > 0 || cs.loading) {
        cs.open = true;
        updateCompareSearchDropdownDom(slotIdx, container, ctx);
      }
    });

    inp.addEventListener('keydown', (e) => {
      if (e.key === 'Enter') {
        e.preventDefault();
        if (_compareSearchTimers[slotIdx]) clearTimeout(_compareSearchTimers[slotIdx]);
        if (cs.results?.length > 0 && !cs.loading) {
          const q = cs.query.trim().toLowerCase();
          const match = cs.results.find((ch) => String(ch.name || '').trim().toLowerCase() === q) || cs.results[0];
          if (match) {
            applyCompareSearchSelection(slotIdx, match, container, ctx);
            return;
          }
        }
        runCompareSlotSearch(slotIdx, container, ctx, { autoPickOnExact: true });
      } else if (e.key === 'Escape') {
        cs.open = false;
        updateCompareSearchDropdownDom(slotIdx, container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-compare-search-region]').forEach((sel) => {
    const slotIdx = Number(sel.getAttribute('data-compare-search-region'));
    sel.addEventListener('change', () => {
      const cs = ui.compareSearch[slotIdx];
      if (!cs) return;
      cs.region = normalizeRegion(sel.value || 'eu');
      if (String(cs.query || '').trim().length >= 2) {
        runCompareSlotSearch(slotIdx, container, ctx, { autoPickOnExact: false });
      }
    });
  });

  container.querySelectorAll('[data-compare-search-btn]').forEach((btn) => {
    const slotIdx = Number(btn.getAttribute('data-compare-search-btn'));
    btn.addEventListener('click', () => {
      if (_compareSearchTimers[slotIdx]) clearTimeout(_compareSearchTimers[slotIdx]);
      const inp = container.querySelector(`[data-compare-search-input="${slotIdx}"]`);
      if (inp && ui.compareSearch[slotIdx]) ui.compareSearch[slotIdx].query = inp.value;
      runCompareSlotSearch(slotIdx, container, ctx, { autoPickOnExact: false });
    });
  });

  // Bind clicks on already-open compare search dropdowns and close on outside click
  [0, 1].forEach((slotIdx) => {
    if (ui.compareSearch[slotIdx]?.open) {
      updateCompareSearchDropdownDom(slotIdx, container, ctx);
    }
  });
  container.querySelectorAll('[data-compare-picker-col]').forEach((colEl) => {
    colEl.addEventListener('focusout', () => {
      const slotIdx = Number(colEl.getAttribute('data-compare-picker-col'));
      setTimeout(() => {
        if (!colEl.contains(document.activeElement) && ui.compareSearch[slotIdx]?.open) {
          ui.compareSearch[slotIdx].open = false;
          updateCompareSearchDropdownDom(slotIdx, container, ctx);
        }
      }, 180);
    });
  });

  container.querySelector('[data-compare-swap]')?.addEventListener('click', () => {
    const aId = ui.compareIds[0] || ui.inspectedChar?.id || '';
    const bId = ui.compareIds[1] || (ui.openTabs.find((tb) => String(tb.id) !== String(aId))?.id || '');
    ui.compareIds = [bId, aId];
    const tmp = ui.compareSearch[0];
    ui.compareSearch[0] = ui.compareSearch[1];
    ui.compareSearch[1] = tmp;
    drawPreservingArmoryState(container, ctx);
  });

  container.querySelectorAll('[data-compare-section]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const sec = btn.getAttribute('data-compare-section');
      if (sec && sec !== ui.compareSection) {
        ui.compareSection = sec;
        drawPreservingArmoryState(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-compare-expand-slot]').forEach((row) => {
    const toggleSlot = () => {
      const key = row.getAttribute('data-compare-expand-slot');
      if (!key) return;
      if (ui.compareExpandedSlots.has(key)) ui.compareExpandedSlots.delete(key);
      else ui.compareExpandedSlots.add(key);
      drawPreservingArmoryState(container, ctx);
    };
    row.addEventListener('click', toggleSlot);
    row.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        toggleSlot();
      }
    });
  });
}

export async function renderArmory(container, ctx) {
  if (!container) return;

  const isFreshArmoryEntry = !container.querySelector('[data-armory-root]');
  if (isFreshArmoryEntry) {
    // Armory ALWAYS starts on Overview when entered fresh from another view
    ui.profileTab = 'overview';
  }

  if (!_directEventBound && typeof window !== 'undefined') {
    _directEventBound = true;
    window.addEventListener('aetherlog:armory-direct', (ev) => {
      const detail = ev?.detail;
      if (!detail || (!detail.name && !detail.characterId)) return;
      if (_lastMount.container && _lastMount.ctx && _lastMount.container.querySelector('[data-armory-root]')) {
        window.__aetherPendingArmoryDirect = null;
        openDirectCharacterProfile(detail, _lastMount.container, _lastMount.ctx);
      }
    });
  }

  const langRev = ctx.state?.languageRevision || 0;
  const currentLang = String(resolvePlayNcLang(ctx) || 'de-de').toLowerCase();

  // Direct Global Rankings -> Armory Inspection (NEVER stops at search bar, preserves real region!)
  const pendingDirect = (typeof window !== 'undefined' && window.__aetherPendingArmoryDirect)
    ? window.__aetherPendingArmoryDirect
    : null;
  if (pendingDirect && (pendingDirect.name || pendingDirect.characterId)) {
    window.__aetherPendingArmoryDirect = null;
    if (ctx.state) {
      ctx.state.armoryQuickSearch = null;
      ctx.state.selectedArmoryCharacterId = null;
      ctx.state.selectedArmoryServerId = null;
      ctx.state.selectedArmoryRegion = null;
    }
    loadOpenTabsFromSession(ctx);
    await openDirectCharacterProfile(pendingDirect, container, ctx, { langRev, currentLang });
    return;
  }

  if (ui.initialized && (ui.lastLangRev !== langRev || (ui.lastLang && ui.lastLang !== currentLang))) {
    // Language changed (DE <-> EN) -> clear ALL stale wrong-language caches and reload active character + Daevanion board!
    ui.lastLangRev = langRev;
    ui.lastLang = currentLang;
    ui.charCache = {};
    ui.boardCache = {};
    ui.resonanceCache = {};
    ui.compareDetails = {};
    ui.modalItem = null;
    ui.openTabs = ui.openTabs.map((tab) => ({ ...tab, detail: null }));
    saveOpenTabsToSession();
    fetchServers(ctx).catch(() => {});
    if (ui.inspectedChar?.id || ui.inspectedChar?.name) {
      const targetId = ui.inspectedChar.id || ui.inspectedChar.name;
      const targetName = ui.inspectedChar.name || '';
      const targetReg = ui.inspectedChar.region || ui.region;
      const targetSrv = ui.inspectedChar.serverId || '';
      await inspectCharacter(targetId, targetReg, targetSrv, container, ctx, { silentLoading: true, fallbackName: targetName, keepTab: !isFreshArmoryEntry });
      if (ui.profileTab === 'daevanion' && ui.inspectedChar?.daevanionBoards?.length && container.querySelector('[data-armory-root]')) {
        const activeBid = ui.selectedBoardId || ui.inspectedChar.daevanionBoards[0].id;
        await loadDaevanionBoard(activeBid, container, ctx);
      }
      return;
    }
  }

  const requestedId = ctx.state?.selectedArmoryCharacterId;
  const requestedServerId = ctx.state?.selectedArmoryServerId;
  const requestedRegion = ctx.state?.selectedArmoryRegion;

  if (requestedRegion) {
    ui.region = normalizeRegion(requestedRegion);
    ctx.state.selectedArmoryRegion = null;
  }

  // Handle Ctrl+K Armory Quick Search (preserving requestedRegion if supplied)
  if (ctx.state?.armoryQuickSearch) {
    ui.keyword = ctx.state.armoryQuickSearch;
    ctx.state.armoryQuickSearch = null;
    ui.profileTab = 'overview';
    loadOpenTabsFromSession(ctx);
    if (!ui.initialized) {
      ui.initialized = true;
      ui.lastLangRev = langRev;
      ui.lastLang = currentLang;
      await Promise.all([fetchServers(ctx), fetchRosterAndPinned(ctx), fetchFavoriteLegions(ctx)]);
    }
    await runSearch(container, ctx);
    return;
  }

  if (requestedServerId && !requestedId) {
    ui.serverId = String(requestedServerId);
    ctx.state.selectedArmoryServerId = null;
  }

  if (!ui.initialized) {
    ui.initialized = true;
    ui.lastLangRev = langRev;
    ui.lastLang = currentLang;
    ui.profileTab = 'overview';
    if (!requestedRegion) {
      ui.region = normalizeRegion(ctx.state?.myCharacter?.region || ctx.state?.settings?.defaultRegion || 'eu');
    }
    // Load localStorage favorite legions & sessionStorage open character tabs synchronously before first paint
    if (!ui.favoriteLegionsLoaded && ui.favoriteLegions.length === 0) {
      ui.favoriteLegions = loadFavoriteLegionsLocal();
    }
    loadOpenTabsFromSession(ctx);

    const restoredActiveTab = !requestedId && ui.openTabs.length > 0
      ? (ui.openTabs.find((tb) => tb.key === ui.activeTabKey) || ui.openTabs[0])
      : null;
    const prewarmed = ctx.state?.prewarmedArmory?.character || ctx.state?.prewarmedArmory;
    const myProfile = (prewarmed && typeof prewarmed === 'object' && !isDemoCharacter(prewarmed))
      ? prewarmed
      : ctx.state?.myCharacter?.profile;

    if (restoredActiveTab?.detail && !isDemoCharacter(restoredActiveTab.detail)) {
      ui.inspectedChar = restoredActiveTab.detail;
      ui.activeTabKey = restoredActiveTab.key;
      ui.inspectedSource = 'plaync';
      ui.compareDetails[restoredActiveTab.detail.id || restoredActiveTab.id] = restoredActiveTab.detail;
      if (myProfile && !isDemoCharacter(myProfile)) {
        ui.lastMyCharKey = `${myProfile.id || myProfile.name || ''}:${myProfile.serverId || ''}`;
      }
    } else if (myProfile && !isDemoCharacter(myProfile) && !requestedId) {
      ui.inspectedChar = myProfile;
      ui.inspectedSource = 'plaync';
      putCachedChar(myProfile, myProfile.region || ui.region, myProfile.serverId || '', currentLang);
      ui.compareDetails[myProfile.id] = myProfile;
      upsertOpenTab(myProfile, { activate: true });
      ui.lastMyCharKey = `${myProfile.id || myProfile.name || ''}:${myProfile.serverId || ''}`;
    }

    // Instant <30ms paint from cached profile before any network round-trip!
    draw(container, ctx);
    await Promise.all([fetchServers(ctx), fetchRosterAndPinned(ctx), fetchFavoriteLegions(ctx)]);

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

    if (!ui.inspectedChar && restoredActiveTab) {
      await inspectCharacter(restoredActiveTab.id || restoredActiveTab.name, restoredActiveTab.region || ui.region, restoredActiveTab.serverId ? String(restoredActiveTab.serverId) : '', container, ctx, { fallbackName: restoredActiveTab.name || '' });
      return;
    }

    if (ui.inspectedChar) {
      const needsDeep = !ui.inspectedChar.resonancePve || !(ui.inspectedChar.arcanas?.length) || !Array.isArray(ui.inspectedChar.skins);
      if (needsDeep && ui.inspectedChar.id) {
        inspectCharacter(ui.inspectedChar.id, ui.inspectedChar.region || ui.region, ui.inspectedChar.serverId || '', container, ctx, { silentLoading: true, deepOnly: true });
      }
      enrichCharacterExternalIntel(_inspectSeq, ui.inspectedChar, container, ctx);
      if (ui.inspectedChar.legion && isLegionAutoScanEnabled(ctx)) {
        triggerSilentBackgroundLegionScan(ui.inspectedChar, container, ctx);
      }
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
      await inspectCharacter(first.id || first.name, first.region || ui.region, first.serverId || '', container, ctx, { fallbackName: first.name || '' });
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
      upsertOpenTab(curMeProf, { activate: true });
      ui.profileTab = 'overview';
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
