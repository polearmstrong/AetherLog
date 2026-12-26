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
  for (const legacyId of ['aetherlog-daev-ingame-v713', 'aetherlog-daev-rune-styles']) {
    const legacy = document.getElementById(legacyId);
    if (legacy) legacy.remove();
  }
  if (document.getElementById('aetherlog-daev-rune-styles-v715')) return;
  const style = document.createElement('style');
  style.id = 'aetherlog-daev-rune-styles-v715';
  style.textContent = `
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

    .daev-rune-tile.is-active .daev-rune-stone {
      background: var(--tile-bg, linear-gradient(160deg, rgba(22, 44, 74, 0.96) 0%, rgba(9, 14, 26, 0.98) 100%));
      border-color: var(--tile-border, rgba(56, 189, 248, 0.85));
      box-shadow:
        0 0 14px var(--tile-glow, rgba(56, 189, 248, 0.55)),
        inset 0 1px 0 rgba(255, 255, 255, 0.24),
        inset 0 -2px 4px rgba(0, 0, 0, 0.55),
        0 4px 12px rgba(0, 0, 0, 0.68);
    }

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
  document.head.appendChild(style);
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

function abbreviatePbStat(rawStat, maxLen = 11) {
  const clean = String(rawStat || '').replace(/\s+/g, ' ').trim();
  if (!clean) return '';
  for (const [rx, label] of PB_DAEV_SHORT_STATS) {
    if (rx.test(clean)) return label;
  }
  const stripped = clean
    .replace(/\b(bonus|increase|erhöhung|power|kraft|rate|chance)\b/gi, '')
    .replace(/\s+/g, ' ')
    .trim();
  return trimWordSafe(stripped || clean, maxLen);
}

// Parse crisp 2-line inside-node labels for In-Game Daevanion Tiles (never overflows, never uses "...")
function formatNodeCaption(node, boardTitle = '') {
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
    const shortStat = abbreviatePbStat(rawStat, 11);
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

function renderDaevanionNodeGlyph(node, isOn, nr, size = 24) {
  const iconUrl = getValidDaevanionIconUrl(node);
  const tier = node?._isStart || /\bstart\b/i.test(String(node?.type || node?.name || '')) ? 'start' : 'minor';
  const fallbackSvg = renderPbRuneSvg(node, tier, isOn, nr, size);
  if (iconUrl) {
    return `<img src="${esc(iconUrl)}" referrerpolicy="no-referrer" alt="" style="width:${size}px;height:${size}px;object-fit:contain;border-radius:5px;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline-flex';"/><span style="display:none">${fallbackSvg}</span>`;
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

const ui = {
  initialized: false,
  lastLangRev: -1,
  activeTab: 'daevanion', // daevanion | skills | arcanas | meta
  className: 'Gladiator',
  level: 45,
  mode: 'pve',
  importedCharName: '',
  importedChar: null,
  // Skills state
  skills: [],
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

function computeSkillPointBudget() {
  if (Number(ui.metaGuide?.availableSkillPoints) > 0) {
    return Number(ui.metaGuide.availableSkillPoints);
  }
  return Math.max(0, Number(ui.level || 45) * 4 + 20);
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
  draw(container, ctx);
  try {
    const data = ctx.api?.getPreBuilderMeta
      ? await ctx.api.getPreBuilderMeta({ className: ui.className, mode: ui.mode, level: ui.level })
      : await fetchJson(`/api/prebuilder/meta?${new URLSearchParams({
          className: ui.className,
          mode: ui.mode,
          level: String(ui.level),
          lang: getPlayNcLang()
        }).toString()}`);
    ui.metaGuide = data || null;
  } catch {
    ui.metaGuide = null;
  } finally {
    ui.metaLoading = false;
    if (container.querySelector('[data-prebuilder-root]')) draw(container, ctx);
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

async function loadDaevanionBoard(boardId, container, ctx) {
  ui.activeBoardId = Number(boardId);
  ui.inspectedNodeId = null;
  ui.needsAutoFit = true;
  ui.boardScrollLeft = null;
  ui.boardScrollTop = null;

  if (ui.boardsData[boardId]) {
    draw(container, ctx);
    return;
  }

  const ch = ui.importedChar || ctx.state?.myCharacter?.profile;
  if (ch?.id) {
    ui.boardLoading = true;
    draw(container, ctx);
    try {
      const reg = String(ch.region || 'eu').toLowerCase();
      const detail = ctx.api?.getDaevanionBoard
        ? await ctx.api.getDaevanionBoard({ id: ch.id, region: reg, serverId: ch.serverId || '', boardId })
        : await fetchJson(`/api/armory/daevanion?${new URLSearchParams({
            id: String(ch.id),
            region: reg,
            serverId: String(ch.serverId || ''),
            boardId: String(boardId),
            lang: getPlayNcLang()
          }).toString()}`);
      if (detail && Array.isArray(detail.nodes) && detail.nodes.length > 0) {
        ui.boardsData[boardId] = detail;
        const openIds = new Set(detail.nodes.filter((n) => n.open).map((n) => Number(n.nodeId)));
        ui.baselineOpen[boardId] = new Set(openIds);
        if (!ui.simulatedOpen[boardId]) {
          ui.simulatedOpen[boardId] = new Set(openIds);
        }
        ui.boardLoading = false;
        if (container.querySelector('[data-prebuilder-root]')) draw(container, ctx);
        return;
      }
    } catch {
      // Fall through cleanly to structured 15x15 template board
    } finally {
      ui.boardLoading = false;
    }
  }

  const tpl = buildTemplateBoard(boardId, ui.className, ui.skills);
  ui.boardsData[boardId] = tpl;
  const openIds = new Set(tpl.nodes.filter((n) => n.open).map((n) => Number(n.nodeId)));
  ui.baselineOpen[boardId] = new Set(openIds);
  if (!ui.simulatedOpen[boardId]) {
    ui.simulatedOpen[boardId] = new Set(openIds);
  }
  if (container.querySelector('[data-prebuilder-root]')) draw(container, ctx);
}

async function importFromMyCharacter(container, ctx, silent = false) {
  const t = ctx.t || ((de, en) => en);
  let profile = ctx.state?.myCharacter?.profile;

  if (profile?.id && (!(profile.arcanas?.length) || !(profile.skills?.length))) {
    try {
      const res = ctx.api?.getCharacter
        ? await ctx.api.getCharacter({ id: String(profile.id), region: String(profile.region || 'eu').toLowerCase(), serverId: String(profile.serverId || ''), live: true, deep: true })
        : await fetchJson(`/api/armory/character?${new URLSearchParams({
            id: String(profile.id),
            region: String(profile.region || 'eu').toLowerCase(),
            serverId: String(profile.serverId || ''),
            live: 'true',
            deep: 'true',
            lang: getPlayNcLang()
          }).toString()}`);
      if (res?.character) profile = res.character;
    } catch {}
  }

  if (!profile) {
    if (!silent) {
      ctx.notify?.(t('Kein aktiver Charakter synchronisiert. Nutze zuerst Armory oder Npcap.', 'No active character synced yet. Sync via Armory or Npcap first.'), 'warn');
    }
    return;
  }

  ui.importedChar = profile;
  ui.importedCharName = profile.name || '';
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
      iconUrl: sk.iconUrl || ''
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
      iconUrl: st.iconUrl || ''
    });
  }
  ui.skills = importedSkills.length > 0 ? importedSkills : buildDefaultSkillsList(ui.className);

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

  ui.boardsData = {};
  ui.baselineOpen = {};
  ui.simulatedOpen = {};
  const firstBoardId = profile.daevanionBoards?.[0]?.id || 11;
  ui.activeBoardId = Number(firstBoardId);

  await Promise.all([loadMetaGuide(container, ctx), loadDaevanionBoard(ui.activeBoardId, container, ctx)]);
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

  const groups = [
    { key: 'Active', labelDe: 'Aktive Skills', labelEn: 'Active Skills', accent: '#60a5fa', icon: '⚡' },
    { key: 'Passive', labelDe: 'Passive Skills', labelEn: 'Passive Skills', accent: '#38bdf8', icon: '🛡' },
    { key: 'Stigma', labelDe: 'Ausgerüstete Stigmas', labelEn: 'Equipped Stigmas', accent: '#f59e0b', icon: '✨' }
  ];

  return `
    <div class="card" style="padding:13px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:8px;">
        <div style="display:flex;align-items:center;gap:14px;flex-wrap:wrap;">
          <div>
            <div style="font-size:0.69em;text-transform:uppercase;letter-spacing:0.08em;color:var(--text-muted);font-weight:700;">${t('Skillpunkte-Budget', 'Skill Points Budget')} (Lv.${ui.level})</div>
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
              ${f === 'all' ? t('Alle', 'All') : f}
            </button>`).join('')}
          <input class="input" data-pb-skill-search value="${esc(ui.skillQuery)}" placeholder="${t('Skill filtern…', 'Filter skill…')}" style="width:175px;font-size:0.82em;" />
        </div>
      </div>
      <div style="height:6px;border-radius:999px;background:rgba(148,163,184,0.14);overflow:hidden;">
        <div style="width:${pct}%;height:100%;background:${over ? '#ef4444' : 'linear-gradient(90deg, var(--accent), #38bdf8)'};transition:width 0.2s ease;"></div>
      </div>
      <div style="font-size:0.74em;color:var(--text-muted);margin-top:6px;">
        💡 ${t('Grüne +X Badges zeigen Bonus-Level an, die automatisch aus deinen aktiven Daevanion-Nodes & Arkanas addiert werden!', 'Green +X badges show bonus levels automatically added from your simulated Daevanion nodes & Arcanas!')}
      </div>
    </div>

    ${groups.map((g) => {
      const items = list.filter((x) => x.category === g.key);
      if (items.length === 0) return '';
      return `
        <div class="card" style="padding:13px 15px;margin-bottom:11px;border-left:3px solid ${g.accent};">
          <h4 style="font-size:0.9rem;margin-bottom:9px;">${g.icon} ${t(g.labelDe, g.labelEn)} (${items.length})</h4>
          <div class="grid-3" style="gap:8px;">
            ${items.map((sk) => {
              const key = String(sk.name || '').toLowerCase();
              const daevB = bonuses.daevSkillBonuses.get(key)?.total || 0;
              const arcB = (bonuses.arcanaSkillBonuses.get(key)?.total || 0) + (sk.category === 'Active' ? bonuses.sixPcAllActive : 0);
              const totalBonus = daevB + arcB;
              const baseLvl = Number(sk.skillLevel || 0);
              const effectiveLvl = baseLvl + totalBonus;

              return `
                <div class="panel" style="padding:8px 10px;display:flex;align-items:center;justify-content:space-between;gap:8px;border-color:${totalBonus > 0 ? 'rgba(74,222,128,0.42)' : 'var(--border-subtle)'};">
                  <div style="display:flex;align-items:center;gap:8px;min-width:0;flex:1;">
                    ${hasValidIconUrl(sk.iconUrl)
                      ? `<img src="${esc(sk.iconUrl)}" referrerpolicy="no-referrer" style="width:30px;height:30px;border-radius:6px;object-fit:cover;border:1px solid ${g.accent}55;background:rgba(0,0,0,0.4);flex-shrink:0;" onerror="this.style.display='none';" />`
                      : `<div style="width:30px;height:30px;border-radius:6px;border:1px solid ${g.accent}44;background:${g.accent}18;display:grid;place-items:center;color:${g.accent};font-size:0.8em;flex-shrink:0;">${g.icon}</div>`}
                    <div style="min-width:0;">
                      <div style="font-weight:600;font-size:0.82em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(sk.name)}">${esc(sk.name)}</div>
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
                    <button type="button" class="btn btn-xs" data-skill-step="${esc(sk.name)}" data-step="-1" style="width:30px;height:30px;min-height:30px;padding:0;">−</button>
                    <span class="mono" style="min-width:24px;text-align:center;font-size:0.86em;font-weight:800;">${baseLvl}</span>
                    <button type="button" class="btn btn-xs" data-skill-step="${esc(sk.name)}" data-step="1" style="width:30px;height:30px;min-height:30px;padding:0;">+</button>
                  </div>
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

function renderPbOfficialRuneTile(node, tier, isOn, nr, boardTitle = '', { isAdded = false, isRemoved = false } = {}) {
  const cap = formatNodeCaption(node, boardTitle);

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

  const runeSvg = renderPbRuneSvg(node, tier, isOn, nr, isStart ? 46 : isHeroic ? 44 : 40);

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
    <span class="daev-rune-stone" style="--tile-border:${borderCol};--tile-bg:${bgGrad};--tile-val-color:${valColor};--tile-stat-color:${statColor};--tile-pill-bg:${pillBg};">
      <span class="daev-rune-watermark" aria-hidden="true">${runeSvg}</span>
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

  const STRIDE_X = 78;
  const STRIDE_Y = 78;
  const PAD = 58;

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

          ${normNodes.map(node => {
            const nid = node._nid;
            const isOn = simSet.has(nid);
            const wasOn = baseSet.has(nid);
            const isAdded = isOn && !wasOn;
            const isRemoved = !isOn && wasOn;
            const isSel = Number(ui.inspectedNodeId) === nid;
            const nr = strictRarity(node.grade);
            const cap = formatNodeCaption(node, boardTitle);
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
                ${renderPbOfficialRuneTile(node, tier, isOn, nr, boardTitle, { isAdded, isRemoved })}
              </button>`;
          }).join('')}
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

    <!-- Compact 2-Column Bottom Inspector & Simulated Gains Strip -->
    <div class="grid-2" style="gap:12px;align-items:start;">
      <div class="card" style="padding:13px 15px;">
        <h4 style="font-size:0.88rem;margin-bottom:8px;">🔎 ${t('Node-Inspektor', 'Node Inspector')}</h4>
        ${renderNodeInspectorContent(inspected, simSet, baseSet, ctx)}
      </div>

      <div class="card" style="padding:13px 15px;">
        <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:8px;">
          <h4 style="font-size:0.88rem;">📈 ${t('Simulierte Gesamt-Boni', 'Simulated Total Gains')}</h4>
          <span class="pill mono" style="font-size:0.72em;color:${bonuses.deltaNodes >= 0 ? '#4ade80' : '#f87171'};">
            ${bonuses.deltaNodes >= 0 ? `+${bonuses.deltaNodes}` : bonuses.deltaNodes} Nodes
          </span>
        </div>
        ${bonuses.daevSkillBonuses.size > 0 ? `
          <div style="margin-bottom:9px;">
            <div style="font-size:0.7em;text-transform:uppercase;color:#fbbf24;font-weight:700;margin-bottom:4px;">${t('Skill-Level Boni', 'Skill Level Bonuses')}</div>
            <div style="display:flex;flex-wrap:wrap;gap:5px;">
              ${Array.from(bonuses.daevSkillBonuses.values()).map((sb) => `
                <span class="badge" style="background:rgba(245,158,11,0.14);color:#fbbf24;border:1px solid rgba(245,158,11,0.45);">
                  ⚡ ${esc(sb.name)} <strong class="mono">+${sb.total}</strong>
                </span>`).join('')}
            </div>
          </div>` : ''}
        ${statSummary.length > 0 ? `
          <div>
            <div style="font-size:0.7em;text-transform:uppercase;color:#5eead4;font-weight:700;margin-bottom:4px;">${t('Aggregierte Stats', 'Aggregated Stats')}</div>
            <div style="display:flex;flex-wrap:wrap;gap:5px;">
              ${statSummary.slice(0, 18).map((st) => `
                <span class="pill mono" style="font-size:0.73em;">${esc(st.label)} <strong style="color:#5eead4;">+${st.value}${st.unit}</strong></span>
              `).join('')}
            </div>
          </div>` : `<div style="font-size:0.78em;color:var(--text-muted);">${t('Aktiviere Nodes im Board, um Live-Boni zu sehen.', 'Toggle nodes on the board to see live bonuses.')}</div>`}
      </div>
    </div>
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
                    ${sb.tiers.map((tr) => `<div style="font-size:0.72em;color:var(--text-primary);line-height:1.35;"><strong>${tr.pc}pc:</strong> ${esc(t(tr.de, tr.en))}</div>`).join('')}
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

    <!-- 6 Interactive Arcana Slot Cards (Exact In-Game Pool & Empyrean Lord Rules) -->
    <div class="grid-3" style="gap:11px;margin-bottom:12px;">
      ${ARCANA_SLOTS.map((meta, idx) => {
        const slot = ui.arcanas[idx] || normalizeArcanaFromSaved(null, meta);
        const r = strictRarity(slot.rarity);
        const stats = Array.isArray(slot.rolledStats) ? slot.rolledStats : [];
        const subs = Array.isArray(slot.subSkills) ? slot.subSkills : [];
        const hasLiveSlot = Boolean(ui.liveArcanas?.[idx]);
        const enchant = Math.max(0, Math.min(20, Number(slot.enchantLevel || 0)));
        const exceed = Math.max(0, Math.min(10, Number(slot.exceedLevel || 0)));
        const cardTitle = slot.itemName || `${t(meta.labelDe, meta.labelEn)} Arcana`;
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
          <div class="card" style="padding:12px 13px;border:1px solid ${r.border};background:linear-gradient(180deg, ${r.bg} 0%, rgba(16,22,36,0.92) 44%);display:flex;flex-direction:column;gap:9px;">
            <!-- Header: Icon, Name, Slot #, Rarity, Reset-to-Live -->
            <div style="display:flex;align-items:flex-start;justify-content:space-between;gap:8px;">
              <div style="display:flex;align-items:center;gap:8px;min-width:0;flex:1;">
                ${hasValidIconUrl(slot.iconUrl)
                  ? `<img src="${esc(slot.iconUrl)}" referrerpolicy="no-referrer" style="width:36px;height:36px;border-radius:8px;border:1.5px solid ${r.border};background:rgba(0,0,0,0.45);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                  : `<div style="width:36px;height:36px;border-radius:8px;border:1.5px solid ${r.border};background:${r.bg};display:grid;place-items:center;font-size:1.15rem;flex-shrink:0;">${meta.icon}</div>`}
                <div style="min-width:0;flex:1;">
                  <div style="font-weight:700;font-size:0.85em;color:${r.text};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(cardTitle)}">
                    ${enchant > 0 ? `<span class="mono">+${enchant} </span>` : ''}${esc(cardTitle)}
                  </div>
                  <div style="font-size:0.69em;color:var(--text-muted);display:flex;align-items:center;gap:5px;flex-wrap:wrap;margin-top:1px;">
                    <span>${t(meta.labelDe, meta.labelEn)} #${meta.pos}</span>
                    ${slot.itemLevel > 0 ? `<span class="mono">· iLvl ${slot.itemLevel}</span>` : ''}
                    ${exceed > 0 ? `<span class="mono" style="color:#38bdf8;">· ♦+${exceed}</span>` : ''}
                    ${slotSkillSum > 0 ? `<span class="mono" style="color:#4ade80;font-weight:700;">· +${slotSkillSum} Sk</span>` : ''}
                  </div>
                </div>
              </div>
              <div style="display:flex;align-items:center;gap:4px;flex-shrink:0;">
                <select class="select" data-arc-rarity="${idx}" style="width:auto;padding:2px 6px;font-size:0.72em;color:${r.text};border-color:${r.border};font-weight:700;">
                  <option value="Heroic" ${r.label === 'Heroic' ? 'selected' : ''}>Heroic (5)</option>
                  <option value="Unique" ${r.label === 'Unique' ? 'selected' : ''}>Unique (4)</option>
                  <option value="Special" ${r.label === 'Special' ? 'selected' : ''}>Special (3)</option>
                  <option value="Rare" ${r.label === 'Rare' ? 'selected' : ''}>Rare (2)</option>
                  <option value="Common" ${r.label === 'Common' ? 'selected' : ''}>Common (1)</option>
                </select>
                ${hasLiveSlot ? `<button type="button" class="btn btn-ghost btn-xs" data-arc-reset-slot="${idx}" title="${t('Diesen Slot auf Live-Charakter zurücksetzen', 'Reset this slot to live character')}" style="padding:2px 6px;">↺</button>` : ''}
              </div>
            </div>

            <!-- In-Game Pool & Empyrean Lord Rule Badges -->
            <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
              <span class="badge" style="font-size:0.64em;padding:2px 6px;color:${poolColor};background:${poolColor}16;border:1px solid ${poolColor}48;" title="${t('Authentischer In-Game Skill-Pool dieses Slots (Stigmas ausgeschlossen)', 'Authentic in-game skill pool for this slot (Stigmas excluded)')}">
                🎯 ${esc(poolBadgeText)}
              </span>
              <span class="badge" style="font-size:0.64em;padding:2px 6px;color:#7dd3fc;background:rgba(56,189,248,0.12);border:1px solid rgba(56,189,248,0.35);" title="${t('Erlaubte Empyrean-Lord Stats für diese Karte', 'Allowed Empyrean Lord stats for this card')}">
                ✦ ${esc(t(meta.lordHintDe, meta.lordHintEn))}
              </span>
            </div>

            <!-- Set, Enchant (+N) & Exceed (♦N) Controls -->
            <div style="display:grid;grid-template-columns:1fr 66px 62px;gap:6px;align-items:end;">
              <div style="min-width:0;">
                <label style="font-size:0.66em;text-transform:uppercase;color:var(--text-muted);display:block;margin-bottom:2px;">Arcana Set</label>
                <select class="select" data-arc-set="${idx}" style="width:100%;padding:3px 6px;font-size:0.77em;">
                  <option value="None" ${!slot.setName || slot.setName === 'None' ? 'selected' : ''}>${t('Kein Set', 'No Set')}</option>
                  ${allSetNames.map((sn) => `<option value="${esc(sn)}" ${slot.setName === sn ? 'selected' : ''}>${esc(sn)}</option>`).join('')}
                </select>
              </div>
              <div>
                <label style="font-size:0.66em;text-transform:uppercase;color:var(--text-muted);display:block;margin-bottom:2px;">Enchant</label>
                <input type="number" class="input mono" data-arc-enchant="${idx}" min="0" max="20" value="${enchant}" style="width:100%;padding:3px 6px;font-size:0.77em;text-align:center;" />
              </div>
              <div>
                <label style="font-size:0.66em;text-transform:uppercase;color:var(--text-muted);display:block;margin-bottom:2px;">Exceed</label>
                <input type="number" class="input mono" data-arc-exceed="${idx}" min="0" max="10" value="${exceed}" style="width:100%;padding:3px 6px;font-size:0.77em;text-align:center;" />
              </div>
            </div>

            <!-- Empyrean Lord (Slot-Restricted) & Combat Sub-Stats Editor -->
            <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:7px;">
              <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:5px;">
                <span style="font-size:0.68em;text-transform:uppercase;color:#7dd3fc;font-weight:700;">
                  ${meta.isHalfValueLord ? t('Empyrean Lords (2× ½) & Sub-Stats', 'Empyrean Lords (2× ½) & Sub-Stats') : t('Empyrean Lord & Sub-Stats', 'Empyrean Lord & Sub-Stats')}
                </span>
                ${stats.length < 4 ? `<button type="button" class="btn btn-ghost btn-xs" data-arc-add-stat="${idx}" style="font-size:0.69em;padding:1px 6px;">+ Stat</button>` : ''}
              </div>
              <div style="display:flex;flex-direction:column;gap:4px;">
                ${stats.map((st, stIdx) => {
                  const totalDisplay = Math.round((Number(st.value || 0) + Number(st.extra || 0)) * 10) / 10;
                  const canonLord = canonicalLordStat(st.name);
                  const isLordRow = Boolean(st.isMain || canonLord || stIdx < meta.maxLordStats);
                  const otherUsedLords = new Set(
                    stats
                      .filter((_, otherIdx) => otherIdx !== stIdx)
                      .map((other) => canonicalLordStat(other.name))
                      .filter(Boolean)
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
                      const isSelected = matchedAllowed ? (matchedAllowed === lordOpt) : (st.name === lordOpt);
                      const isDup = !isSelected && otherUsedLords.has(lordOpt);
                      const suffix = meta.isHalfValueLord ? ' (½)' : '';
                      return `<option value="${esc(lordOpt)}" ${isSelected ? 'selected' : ''} ${isDup ? 'disabled' : ''}>${esc(lordOpt)}${suffix}${isDup ? ` · ${t('belegt', 'used')}` : ''}</option>`;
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
                      <select class="select" data-arc-stat-name="${idx}:${stIdx}" style="flex:1;min-width:0;padding:3px 5px;font-size:0.74em;${isLordRow ? 'border-color:rgba(56,189,248,0.42);' : ''}">
                        ${optionsHtml}
                      </select>
                      ${isImportedStat ? `<span class="badge" style="font-size:0.6em;padding:1px 4px;color:#fbbf24;background:rgba(251,191,36,0.12);border-color:rgba(251,191,36,0.38);flex-shrink:0;" title="${t('Direkt aus PlayNC-Charakter importiert', 'Imported directly from PlayNC character')}">Import</span>` : ''}
                      <input type="number" step="any" class="input mono" data-arc-stat-val="${idx}:${stIdx}" value="${totalDisplay}"
                        title="${st.extra > 0 ? t(`Basis ${st.value} + Enchant ${st.extra}`, `Base ${st.value} + Enchant ${st.extra}`) : t('Stat-Wert', 'Stat value')}"
                        style="width:56px;padding:3px 5px;font-size:0.74em;text-align:right;color:#7dd3fc;font-weight:700;" />
                      <select class="select mono" data-arc-stat-unit="${idx}:${stIdx}" style="width:42px;padding:3px 2px;font-size:0.72em;">
                        <option value="" ${st.unit !== '%' ? 'selected' : ''}>#</option>
                        <option value="%" ${st.unit === '%' ? 'selected' : ''}>%</option>
                      </select>
                      <button type="button" class="btn btn-ghost btn-xs" data-arc-rem-stat="${idx}:${stIdx}" style="padding:2px 5px;color:#f87171;">✕</button>
                    </div>`;
                }).join('')}
                ${stats.length === 0 ? `<div style="font-size:0.73em;color:var(--text-muted);">${t('Klicke "+ Stat" für Empyrean-/Sub-Stat', 'Click "+ Stat" to add Empyrean/sub-stat')}</div>` : ''}
              </div>
            </div>

            <!-- Rolled Skill Level Bonuses Editor (Strict Per-Card Pool + No Stigmas + No Duplicates + Grade Cap) -->
            <div style="border-top:1px solid rgba(148,163,184,0.14);padding-top:7px;">
              <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:5px;gap:6px;">
                <span style="font-size:0.68em;text-transform:uppercase;color:#86efac;font-weight:700;">${t('Skill-Level Rolls', 'Skill Level Rolls')} (${subs.length}/${maxRolls})</span>
                ${canAddRoll
                  ? `<button type="button" class="btn btn-ghost btn-xs" data-arc-add-skill="${idx}" style="font-size:0.69em;padding:1px 6px;">+ Roll</button>`
                  : `<span class="mono muted" style="font-size:0.65em;">${subs.length >= maxRolls ? `Max ${maxRolls} (${r.label})` : t('Pool voll', 'Pool full')}</span>`}
              </div>
              <div style="display:flex;flex-direction:column;gap:4px;">
                ${subs.map((ss, sIdx) => {
                  const skIcon = resolveSkillIconUrl(ss.skillName, ss.iconUrl);
                  const curLow = String(ss.skillName || '').toLowerCase();
                  const isInSlotPool = curLow && slotPoolLower.has(curLow);
                  const usedOnOtherRows = new Set(
                    subs
                      .filter((_, otherIdx) => otherIdx !== sIdx)
                      .map((other) => String(other.skillName || '').toLowerCase())
                      .filter(Boolean)
                  );

                  return `
                    <div style="display:flex;align-items:center;gap:4px;">
                      ${skIcon
                        ? `<img src="${esc(skIcon)}" referrerpolicy="no-referrer" style="width:20px;height:20px;border-radius:4px;border:1px solid rgba(74,222,128,0.4);object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />`
                        : `<span style="width:20px;height:20px;display:grid;place-items:center;font-size:0.75em;color:#4ade80;flex-shrink:0;">⚡</span>`}
                      <select class="select" data-arc-skill-name="${idx}:${sIdx}" style="flex:1;min-width:0;padding:3px 5px;font-size:0.74em;">
                        ${!isInSlotPool && ss.skillName
                          ? `<option value="${esc(ss.skillName)}" selected>${esc(ss.skillName)} (${t('In-Game Import', 'In-Game Import')})</option>`
                          : ''}
                        ${slotPoolNames.map((n) => {
                          const lowN = n.toLowerCase();
                          const isSelected = lowN === curLow;
                          const isDup = !isSelected && usedOnOtherRows.has(lowN);
                          return `<option value="${esc(n)}" ${isSelected ? 'selected' : ''} ${isDup ? 'disabled' : ''}>${esc(n)}${isDup ? ` · ${t('bereits gerollt', 'already rolled')}` : ''}</option>`;
                        }).join('')}
                      </select>
                      ${!isInSlotPool && ss.skillName
                        ? `<span class="badge" style="font-size:0.59em;padding:1px 4px;color:#fbbf24;background:rgba(251,191,36,0.12);border:1px solid rgba(251,191,36,0.4);flex-shrink:0;" title="${t('Außerhalb des Standard-Pools — direkt aus PlayNC importiert', 'Out-of-pool skill safely preserved from PlayNC import')}">In-Game Import</span>`
                        : ''}
                      <select class="select mono" data-arc-skill-lvl="${idx}:${sIdx}" style="width:52px;padding:3px 4px;font-size:0.74em;color:#4ade80;font-weight:700;">
                        ${[1, 2, 3, 4, 5].map((lv) => `<option value="${lv}" ${Number(ss.bonusLevel) === lv ? 'selected' : ''}>+${lv}</option>`).join('')}
                      </select>
                      <button type="button" class="btn btn-ghost btn-xs" data-arc-rem-skill="${idx}:${sIdx}" style="padding:2px 5px;color:#f87171;">✕</button>
                    </div>`;
                }).join('')}
                ${subs.length === 0 ? `<div style="font-size:0.73em;color:var(--text-muted);">${t('Klicke "+ Roll" für Skill-Bonus', 'Click "+ Roll" to add skill bonus')}</div>` : ''}
              </div>
            </div>
          </div>`;
      }).join('')}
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

  const slotRerolls = Array.isArray(g?.slotRerolls) && g.slotRerolls.length > 0
    ? g.slotRerolls
    : [
        { slot: t('Hauptwaffe & Nebenhand', 'Main Weapon & Guard'), idealLines: ['Damage Boost', 'Combat Speed', 'Weapon Damage Boost', 'Multi-Hit Chance', 'Might'], manastones: ['Attack', 'Critical Hit'] },
        { slot: t('Rüstung (Helm/Schulter/Brust)', 'Armor (Helm/Shoulder/Torso)'), idealLines: ['Damage Boost', 'Critical Damage Boost', 'Double Chance', 'Defense', 'HP'], manastones: ['Attack', 'Critical Hit', 'HP'] },
        { slot: t('Handschuhe & Stiefel', 'Gloves & Boots'), idealLines: ['Combat Speed', 'Critical Hit', 'Accuracy', 'Might'], manastones: ['Critical Hit', 'Accuracy'] },
        { slot: t('Ringe & Ohrringe', 'Rings & Earrings'), idealLines: ['Attack', 'Critical Hit', 'Damage Boost', 'Multi-Hit Chance', 'Accuracy'], manastones: ['Attack', 'Critical Hit'] },
        { slot: t('Halskette, Gürtel & Armband', 'Necklace, Belt & Bracelet'), idealLines: ['Attack', 'Damage Boost', 'Critical Hit', 'Combat Speed', 'HP'], manastones: ['Attack', 'Critical Hit'] }
      ];

  const charSb = ui.mode === 'pvp' ? ui.importedChar?.resonancePvp : ui.importedChar?.resonancePve;
  const charUpgrades = Array.isArray(charSb?.upgradePriority) ? charSb.upgradePriority.slice(0, 6) : [];
  const allPieces = Array.isArray(charSb?.pieces) ? charSb.pieces : [];
  const arcanaAdvice = Array.isArray(charSb?.arcanaAdvice) ? charSb.arcanaAdvice : [];
  const statRerollGuide = Array.isArray(charSb?.statRerollGuide) ? charSb.statRerollGuide : [];
  const overallTier = charSb ? soulBindingTierInfo(charSb.overallScore) : null;

  return `
    ${ui.metaLoading ? `<div class="card" style="padding:18px;text-align:center;color:var(--text-muted);margin-bottom:12px;">${t('Lade Klassen-Meta-Daten…', 'Loading class meta guide…')}</div>` : ''}

    <!-- Aion 2 Rarity Tiers Reference for Soul Binding Rate -->
    <div class="card" style="padding:13px 16px;margin-bottom:12px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:9px;">
        <div>
          <h4 style="font-size:0.92rem;color:#22d3ee;">✦ Soul Binding Rate — ${t('Aion 2 Seltenheitsstufen', 'Aion 2 Rarity Tiers')}</h4>
          <div style="font-size:0.75em;color:var(--text-muted);">${t('Bewertung deiner Soul Binding Sub-Stat Rolls nach offizieller Aion 2 Seltenheits-Skala', 'Evaluates your Soul Binding sub-stat rolls along the official Aion 2 rarity scale')}</div>
        </div>
        ${charSb && overallTier ? `
          <span class="badge mono" style="background:${overallTier.bg};color:${overallTier.textColor};border:1px solid ${overallTier.border};font-size:0.82em;padding:4px 10px;">
            ${esc(ui.importedCharName)}: ${charSb.overallScore}% · ${overallTier.label}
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

    <!-- Aion 2 Index Upgrade Priority (with Clash Rune Enchant-Only handling) -->
    ${charUpgrades.length > 0 ? `
      <div class="card" style="padding:14px 16px;margin-bottom:12px;border-color:rgba(245,158,11,0.42);">
        <div class="flex-between flex-wrap" style="margin-bottom:10px;">
          <div>
            <h4 style="font-size:0.95rem;">🔥 ${t(`Aion 2 Index Upgrade-Priorität für ${ui.importedCharName}`, `Aion 2 Index Upgrade Priority for ${ui.importedCharName}`)}</h4>
            <div style="font-size:0.75em;color:var(--text-muted);margin-top:2px;">
              ${t(
                'Gewichtet nach Slot-Impact (Waffe > Schmuck > Rüstung > Clash Runen). Clash Runen sind korrekt als Nur-Enchant markiert (keine Stat-Rerolls!).',
                'Weighted by Aion 2 Index slot impact (Weapon > Accessories > Armor > Clash Runes). Clash Runes are strictly Enchant-Only (never prompted for stat rerolls!).'
              )}
            </div>
          </div>
          <div class="flex-wrap" style="gap:5px;">
            <span class="badge" style="background:rgba(192,132,252,0.16);color:#c084fc;border-color:rgba(192,132,252,0.5);font-size:0.68em;">✦ Soul Binding Reroll</span>
            <span class="badge" style="background:rgba(251,146,60,0.16);color:#fb923c;border-color:rgba(251,146,60,0.5);font-size:0.68em;">⚒ ${t('Nur Enchant', 'Enchant Only')}</span>
            <span class="badge" style="background:rgba(56,189,248,0.15);color:#38bdf8;border-color:rgba(56,189,248,0.5);font-size:0.68em;">♦ Exceed</span>
            <span class="badge" style="background:rgba(45,212,191,0.15);color:#2dd4bf;border-color:rgba(45,212,191,0.5);font-size:0.68em;">◆ Manastones / Theostone</span>
            <span class="badge" style="background:rgba(250,204,21,0.15);color:#facc15;border-color:rgba(250,204,21,0.5);font-size:0.68em;">🃏 Arcana</span>
          </div>
        </div>

        <div class="grid-3" style="gap:10px;">
          ${charUpgrades.map((up, i) => {
            const r = strictRarity(up.rarity);
            const tInfo = soulBindingTierInfo(up.score);
            const isRune = isClashRunePiece(up);
            const typeMeta = resolveUpgradeTypeMeta(up, t);
            const ench = Number(up.enchantLevel || 0);
            const maxEnch = Number(up.maxEnchantLevel) > 0 ? Number(up.maxEnchantLevel) : 15;
            const enchPct = Math.min(100, Math.round((ench / maxEnch) * 100));
            const impactVal = Number(up.priorityImpact || 0);

            const cleanRec = isRune
              ? (ench >= maxEnch
                  ? t(`+${ench} Max. Verstärkung erreicht (Optimal · Nicht umrollbar)`, `+${ench} Max Enchant Reached (Optimal · Not Rerollable)`)
                  : t(
                      `+${ench} → +${maxEnch} Nur verstärkbar (Enchant Only) · Nicht umrollbar`,
                      `+${ench} → +${maxEnch} Enchant Only · Not Rerollable`
                    ))
              : (up.recommendation || '');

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
                  ${hasValidIconUrl(up.iconUrl) ? `<img src="${esc(up.iconUrl)}" referrerpolicy="no-referrer" width="32" height="32" style="width:32px;height:32px;border-radius:6px;border:1px solid ${r.border};object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />` : ''}
                  <div style="min-width:0;">
                    <div style="font-weight:700;font-size:0.84em;color:${r.text};overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${esc(up.itemName)}">
                      ${ench > 0 ? `+${ench} ` : ''}${esc(up.itemName)}
                    </div>
                    <div class="mono muted" style="font-size:0.7em;">
                      ${r.label}${Number(up.exceedLevel || 0) > 0 ? ` · Exceed +${up.exceedLevel}` : ''}${impactVal > 0 ? ` · Impact ${impactVal.toFixed(1)}` : ''}
                    </div>
                  </div>
                </div>

                ${isRune ? `
                  <div style="padding:6px 8px;border-radius:6px;background:rgba(251,146,60,0.1);border:1px solid rgba(251,146,60,0.35);">
                    <div class="flex-between" style="font-size:0.73em;color:#fdba74;font-weight:700;margin-bottom:4px;">
                      <span>⚒ ${esc(cleanRec)}</span>
                      <span class="mono">+${ench}/+${maxEnch}</span>
                    </div>
                    <div class="progress-bar" style="height:5px;">
                      <div class="progress-fill" style="width:${enchPct}%;background:linear-gradient(90deg,#f97316,#fbbf24);"></div>
                    </div>
                  </div>` : `
                  <div style="font-size:0.75em;color:var(--text-secondary);line-height:1.42;">${esc(cleanRec)}</div>
                  ${Array.isArray(up.idealLines) && up.idealLines.length > 0 ? `
                    <div style="display:flex;flex-wrap:wrap;gap:4px;margin-top:2px;">
                      ${up.idealLines.slice(0, 4).map((l) => `<span class="badge" style="background:rgba(56,189,248,0.1);color:#7dd3fc;border-color:rgba(56,189,248,0.32);font-size:0.65em;">✦ ${esc(l)}</span>`).join('')}
                    </div>` : ''}`}
              </div>`;
          }).join('')}
        </div>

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

        ${allPieces.some(isClashRunePiece) ? `
          <div style="margin-top:11px;padding-top:10px;border-top:1px solid var(--border-subtle);">
            <div style="font-size:0.74em;font-weight:700;color:#fb923c;margin-bottom:6px;">
              ⚒ ${t('Clash Runen Status (Nur Enchant · Keine Soul-Binding-Rerolls)', 'Clash Runes Status (Enchant Only · Not Rerollable)')}
            </div>
            <div class="grid-2" style="gap:8px;">
              ${allPieces.filter(isClashRunePiece).map((rn) => {
                const rr = strictRarity(rn.rarity);
                const ench = Number(rn.enchantLevel || 0);
                const maxE = Number(rn.maxEnchantLevel) > 0 ? Number(rn.maxEnchantLevel) : 15;
                return `
                  <div class="panel" style="padding:8px 11px;display:flex;align-items:center;justify-content:space-between;gap:8px;border-color:rgba(251,146,60,0.4);">
                    <div style="display:flex;align-items:center;gap:8px;min-width:0;">
                      ${hasValidIconUrl(rn.iconUrl) ? `<img src="${esc(rn.iconUrl)}" referrerpolicy="no-referrer" width="28" height="28" style="width:28px;height:28px;border-radius:6px;border:1px solid ${rr.border};" onerror="this.style.display='none';" />` : ''}
                      <div style="min-width:0;">
                        <div style="font-weight:700;font-size:0.8em;color:${rr.text};">+${ench} ${esc(rn.itemName)} <span class="muted">(${esc(rn.slot)})</span></div>
                        <div style="font-size:0.71em;color:#fdba74;">${ench >= maxE ? `+${ench} ${t('Max. Verstärkung erreicht · Nicht umrollbar', 'Max Enchant Reached · Not Rerollable')}` : `+${ench} → +${maxE} ${t('Nur verstärkbar · Nicht umrollbar', 'Enchant Only · Not Rerollable')}`}</div>
                      </div>
                    </div>
                    <span class="badge" style="background:rgba(251,146,60,0.16);color:#fb923c;border-color:rgba(251,146,60,0.55);font-size:0.68em;">⚒ ${t('Nur Enchant', 'Enchant Only')}</span>
                  </div>`;
              }).join('')}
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
        ${slotRerolls.map((sr) => `
          <div class="panel" style="padding:11px 13px;">
            <div style="font-weight:700;font-size:0.88em;color:#fbbf24;margin-bottom:6px;">${esc(sr.slot)}</div>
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
          </div>`).join('')}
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

  container.innerHTML = `
    <div data-prebuilder-root>
      <div class="view-header" style="margin-bottom:0.85rem;">
        <div>
          <h1 class="view-title">✦ ${t('Soul Binding Rate & Charakter Pre-Builder', 'Soul Binding Rate & Character Pre-Builder')}</h1>
          <p class="view-subtitle">${t('Teste interaktive Daevanion-Konstellationen, Skillpunkte, 6-Slot Arkanas & Soul Binding Rerolls — bevor du Kinah ausgibst.', 'Simulate interactive Daevanion constellations, Skill Points, 6-slot Arcanas & Soul Binding rerolls before spending Kinah.')}</p>
        </div>
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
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
              <select class="select" data-pb-class style="min-width:140px;">
                ${AION2_CLASSES.map((cls) => `<option value="${cls}" ${ui.className === cls ? 'selected' : ''}>${cls}</option>`).join('')}
              </select>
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
              { id: 'skills', label: `⚡ ${t('Skills & Skillpunkte', 'Skills & Skill Points')}` },
              { id: 'arcanas', label: `🃏 ${t('Arkanas Deck-Planer (6)', 'Arcanas Deck Planner (6)')}` },
              { id: 'meta', label: `🎯 ${t('Soul Binding Rate & Meta', 'Soul Binding Rate & Meta')}` }
            ].map((tb) => `
              <button type="button" data-pb-tab="${tb.id}" class="tab-btn ${ui.activeTab === tb.id ? 'active' : ''}">
                ${tb.label}
              </button>`).join('')}
          </div>

          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
            <span class="pill mono" style="font-size:0.74em;">SP: <strong style="color:${spent > budget ? '#ef4444' : '#4ade80'};">${spent}/${budget}</strong></span>
            <span class="pill mono" style="font-size:0.74em;">💠 <strong>${bonuses.totalNodesOn}</strong>${bonuses.deltaNodes !== 0 ? ` <span style="color:${bonuses.deltaNodes > 0 ? '#4ade80' : '#f87171'};">(${bonuses.deltaNodes > 0 ? '+' : ''}${bonuses.deltaNodes})</span>` : ''}</span>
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

  container.querySelector('[data-pb-kisk-refresh]')?.addEventListener('click', () => {
    loadKiskBenchmark(container, ctx, true);
  });

  container.querySelector('[data-pb-class]')?.addEventListener('change', (e) => {
    ui.className = e.target.value;
    ui.importedChar = null;
    ui.importedCharName = '';
    ui.skills = buildDefaultSkillsList(ui.className);
    ui.arcanas = defaultArcanasForClass(ui.className, ui.skills);
    ui.boardsData = {};
    ui.baselineOpen = {};
    ui.simulatedOpen = {};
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
      if (saved?.id) ui.selectedDraftId = saved.id;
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
  if (ui.initialized && ui.lastLangRev !== langRev) {
    ui.lastLangRev = langRev;
    ui.boardsData = {};
    ui.needsAutoFit = true;
    if (ctx.state?.myCharacter?.profile) {
      await importFromMyCharacter(container, ctx, true);
      return;
    }
    await Promise.all([loadMetaGuide(container, ctx), loadDaevanionBoard(ui.activeBoardId, container, ctx)]);
    loadKiskBenchmark(container, ctx, false);
    return;
  }

  if (ctx.state?.prebuilderInitialTab) {
    ui.activeTab = ctx.state.prebuilderInitialTab;
    ctx.state.prebuilderInitialTab = null;
  }

  if (!ui.initialized) {
    ui.initialized = true;
    ui.lastLangRev = langRev;
    ui.needsAutoFit = true;
    ui.skills = buildDefaultSkillsList(ui.className);
    ui.arcanas = defaultArcanasForClass(ui.className, ui.skills);
    draw(container, ctx);

    await loadDrafts(ctx);
    if (ctx.state?.myCharacter?.profile) {
      await importFromMyCharacter(container, ctx, true);
      return;
    }
    await Promise.all([loadMetaGuide(container, ctx), loadDaevanionBoard(ui.activeBoardId, container, ctx)]);
    loadKiskBenchmark(container, ctx, false);
    return;
  }

  // If active character profile arrived asynchronously after initial open, auto-import once
  if (!ui.importedCharName && ctx.state?.myCharacter?.profile?.id) {
    await importFromMyCharacter(container, ctx, true);
    return;
  }

  if (ui.activeTab === 'daevanion') {
    ui.needsAutoFit = true;
  }
  draw(container, ctx);
  loadKiskBenchmark(container, ctx, false);
}
