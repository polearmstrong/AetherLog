// AetherLog v7.18 — Precision Visual Overlay Editor & Unified Layouts Studio
// Full Dark Precision Grid (#070a11), True Responsive 8-Way Box Resize, Independent Font Scale,
// Single stageScale projection (1920x1080), ALL 35 Widgets + Movable/Scalable Timer Spawn Pop-up with Realistic Live-Styled MMO HUD Previews,
// 4-Category Picker, Per-Widget Inspector, 8 Visual Mini-Preview Style Cards, Layouts & A2OV-/A2WL- Share Codes (EN & DE).

import { AION2_CLASS_ABBR, DEFAULT_CLASS_COLORS, getClassIconUrl, hexToRgbString, escapeHtml, computeNextOccurrence, rarityInfo } from '../state.js';

const VIRTUAL_W = 1920;
const VIRTUAL_H = 1080;
const SNAP_STEP = 16;
const MIN_FONT_SCALE = 0.75;
const MAX_FONT_SCALE = 1.60;
const MIN_TIMER_POPUP_SCALE = 0.65;
const MAX_TIMER_POPUP_SCALE = 1.85;
const TIMER_POPUP_BASE_W = 380;
const TIMER_POPUP_BASE_H = 86;
const DEFAULT_TIMER_POPUP_Y = 24;
const NARROW_THRESHOLD = 260;
const XS_THRESHOLD = 195;
const SHORT_THRESHOLD = 130;
const MIN_ZOOM_PCT = 50;
const MAX_ZOOM_PCT = 150;

const EDIT_HOTKEYS = ['Alt+E', 'Ctrl+Shift+L', 'Alt+Shift+L', 'Ctrl+Shift+F9', 'F9', 'Alt+L'];
const TOGGLE_HOTKEYS = ['Ctrl+Shift+O', 'Alt+Shift+O', 'F10', 'Ctrl+Shift+H', 'Alt+O'];
const UPDATE_RATES = [
  { ms: 50, label: '50 ms' },
  { ms: 100, label: '100 ms' },
  { ms: 250, label: '250 ms' },
  { ms: 500, label: '500 ms' },
  { ms: 1000, label: '1 s' }
];

const STYLE_PRESETS = [
  { id: 'Default', name: 'Default', bg: '#0b0f1a', border: '#6366f1', accent: '#818cf8', bar1: '#6366f1', bar2: '#38bdf8', radius: 10, blur: 10 },
  { id: 'Aion', name: 'Aion', bg: '#0e1422', border: '#d97706', accent: '#f59e0b', bar1: '#f59e0b', bar2: '#fbbf24', radius: 8, blur: 12 },
  { id: 'FLOAT', name: 'FLOAT', bg: '#090d16', border: '#38bdf8', accent: '#38bdf8', bar1: '#38bdf8', bar2: '#818cf8', radius: 14, blur: 16 },
  { id: 'NEON', name: 'NEON', bg: '#090714', border: '#e879f9', accent: '#22d3ee', bar1: '#e879f9', bar2: '#22d3ee', radius: 10, blur: 10 },
  { id: 'CARBON', name: 'CARBON', bg: '#111317', border: '#52525b', accent: '#e4e4e7', bar1: '#a1a1aa', bar2: '#52525b', radius: 6, blur: 6 },
  { id: 'Tide', name: 'Tide', bg: '#07171c', border: '#14b8a6', accent: '#2dd4bf', bar1: '#14b8a6', bar2: '#38bdf8', radius: 12, blur: 14 },
  { id: 'Iris', name: 'Iris', bg: '#110d1f', border: '#a78bfa', accent: '#c084fc', bar1: '#a78bfa', bar2: '#f472b6', radius: 12, blur: 14 },
  { id: 'GILDED', name: 'GILDED', bg: '#14100a', border: '#eab308', accent: '#facc15', bar1: '#eab308', bar2: '#f97316', radius: 8, blur: 10 }
];

// ALL 35 QuestLog Widgets across 4 categories (10 + 11 + 8 + 6 = 35)
// Clean canonical 1920x1080 coordinates & responsive (baseW, baseH, minW..maxW, minH..maxH)
const WIDGET_GROUPS = [
  {
    id: 'combat',
    labelDe: 'Kampf',
    labelEn: 'Combat',
    items: [
      { id: 'action-bars', icon: '⚡', labelDe: 'Aktionsleisten', labelEn: 'Action Bars', x: 656, y: 896, baseW: 600, baseH: 72, minW: 220, maxW: 960, minH: 52, maxH: 180, defaultOn: false },
      { id: 'class-stacks', icon: '💠', labelDe: 'Klassen-Stacks', labelEn: 'Class Stacks', x: 848, y: 736, baseW: 220, baseH: 52, minW: 150, maxW: 480, minH: 42, maxH: 110, defaultOn: false },
      { id: 'damage-meter', icon: '📊', labelDe: 'Damage Meter', labelEn: 'Damage Meter', x: 32, y: 128, baseW: 360, baseH: 260, minW: 180, maxW: 720, minH: 90, maxH: 560, rowH: 30, defaultOn: true, hasMaxItems: true },
      { id: 'damage-numbers', icon: '💥', labelDe: 'Schadenszahlen', labelEn: 'Damage Numbers', x: 1040, y: 432, baseW: 240, baseH: 132, minW: 150, maxW: 480, minH: 64, maxH: 300, defaultOn: false },
      { id: 'damage-taken', icon: '🛡', labelDe: 'Erlittener Schaden', labelEn: 'Damage Taken', x: 32, y: 400, baseW: 320, baseH: 150, minW: 180, maxW: 640, minH: 76, maxH: 420, rowH: 28, defaultOn: false, hasMaxItems: true },
      { id: 'death-recap', icon: '💀', labelDe: 'Todes-Rückblick', labelEn: 'Death Recap', x: 768, y: 304, baseW: 380, baseH: 184, minW: 190, maxW: 700, minH: 88, maxH: 460, rowH: 28, defaultOn: false, hasMaxItems: true },
      { id: 'loss-of-control', icon: '⛓', labelDe: 'Kontrollverlust (CC)', labelEn: 'Loss of Control', x: 784, y: 384, baseW: 340, baseH: 60, minW: 170, maxW: 600, minH: 46, maxH: 120, defaultOn: false },
      { id: 'pvp-hud', icon: '⚔', labelDe: 'PvP & Abyss HUD', labelEn: 'PvP HUD', x: 32, y: 576, baseW: 320, baseH: 134, minW: 180, maxW: 600, minH: 74, maxH: 260, defaultOn: false },
      { id: 'skill-popups', icon: '✨', labelDe: 'Skill-Popups', labelEn: 'Skill Popups', x: 816, y: 656, baseW: 290, baseH: 60, minW: 170, maxW: 560, minH: 48, maxH: 130, defaultOn: false },
      { id: 'training-dummy', icon: '🎯', labelDe: 'Trainingspuppe', labelEn: 'Training Dummy', x: 416, y: 128, baseW: 260, baseH: 124, minW: 170, maxW: 520, minH: 74, maxH: 240, defaultOn: false }
    ]
  },
  {
    id: 'health-party',
    labelDe: 'Leben & Gruppe',
    labelEn: 'Health and party',
    items: [
      { id: 'boss-health', icon: '👹', labelDe: 'Boss-Leben', labelEn: 'Boss Health', x: 688, y: 112, baseW: 540, baseH: 56, minW: 200, maxW: 960, minH: 42, maxH: 120, defaultOn: true },
      { id: 'buffs', icon: '🟢', labelDe: 'Buffs', labelEn: 'Buffs', x: 688, y: 784, baseW: 260, baseH: 56, minW: 150, maxW: 640, minH: 44, maxH: 180, defaultOn: false, hasMaxItems: true },
      { id: 'debuffs', icon: '🔴', labelDe: 'Debuffs', labelEn: 'Debuffs', x: 976, y: 784, baseW: 260, baseH: 56, minW: 150, maxW: 640, minH: 44, maxH: 180, defaultOn: false, hasMaxItems: true },
      { id: 'party-debuffs', icon: '🧪', labelDe: 'Gruppen-Debuffs', labelEn: 'Party Debuffs', x: 400, y: 320, baseW: 260, baseH: 148, minW: 170, maxW: 560, minH: 72, maxH: 360, rowH: 30, defaultOn: false, hasMaxItems: true },
      { id: 'party-frames', icon: '👥', labelDe: 'Gruppenfenster', labelEn: 'Party Frames', x: 400, y: 496, baseW: 260, baseH: 210, minW: 160, maxW: 540, minH: 84, maxH: 480, rowH: 31, defaultOn: false, hasMaxItems: true },
      { id: 'player-health', icon: '❤', labelDe: 'Spieler-Leben', labelEn: 'Player Health', x: 688, y: 832, baseW: 260, baseH: 40, minW: 150, maxW: 560, minH: 34, maxH: 96, defaultOn: false },
      { id: 'player-stamina', icon: '⚡', labelDe: 'Ausdauer / MP', labelEn: 'Player Stamina', x: 976, y: 832, baseW: 260, baseH: 40, minW: 150, maxW: 560, minH: 34, maxH: 96, defaultOn: false },
      { id: 'target-buffs', icon: '🔷', labelDe: 'Ziel-Buffs', labelEn: 'Target Buffs', x: 1040, y: 176, baseW: 250, baseH: 52, minW: 150, maxW: 600, minH: 40, maxH: 160, defaultOn: false, hasMaxItems: true },
      { id: 'target-debuffs', icon: '🔥', labelDe: 'Ziel-Debuffs', labelEn: 'Target Debuffs', x: 688, y: 176, baseW: 320, baseH: 52, minW: 150, maxW: 640, minH: 40, maxH: 160, defaultOn: false, hasMaxItems: true },
      { id: 'target-health', icon: '🎯', labelDe: 'Ziel-Leben', labelEn: 'Target Health', x: 688, y: 240, baseW: 410, baseH: 48, minW: 170, maxW: 760, minH: 36, maxH: 110, defaultOn: false },
      { id: 'target-player', icon: '👤', labelDe: 'Ziel-Spieler', labelEn: 'Target Player', x: 1120, y: 224, baseW: 280, baseH: 68, minW: 170, maxW: 540, minH: 52, maxH: 140, defaultOn: false }
    ]
  },
  {
    id: 'world-travel',
    labelDe: 'Welt & Reise',
    labelEn: 'World and travel',
    items: [
      { id: 'event-alerts', icon: '🔔', labelDe: 'Event-Alerts', labelEn: 'Event Alerts', x: 768, y: 32, baseW: 400, baseH: 66, minW: 180, maxW: 720, minH: 50, maxH: 140, defaultOn: true },
      { id: 'timer-popup', icon: '🚨', labelDe: 'Timer Spawn Pop-up', labelEn: 'Timer Spawn Pop-up', x: 770, y: 24, baseW: 380, baseH: 86, minW: 247, maxW: 703, minH: 56, maxH: 159, defaultOn: true, isTimerPopup: true },
      { id: 'flight-time', icon: '🪽', labelDe: 'Flugzeit', labelEn: 'Flight Time', x: 896, y: 608, baseW: 170, baseH: 46, minW: 120, maxW: 420, minH: 36, maxH: 96, defaultOn: false },
      { id: 'hidden-cubes', icon: '🧊', labelDe: 'Versteckte Würfel', labelEn: 'Hidden Cubes', x: 1536, y: 560, baseW: 340, baseH: 88, minW: 180, maxW: 600, minH: 56, maxH: 180, defaultOn: false },
      { id: 'loot-popup', icon: '🎁', labelDe: 'Loot-Popup', labelEn: 'Loot Popup', x: 1536, y: 672, baseW: 340, baseH: 96, minW: 180, maxW: 600, minH: 58, maxH: 180, defaultOn: false },
      { id: 'loot-tracker', icon: '💰', labelDe: 'Loot-Tracker', labelEn: 'Loot Tracker', x: 1536, y: 784, baseW: 340, baseH: 156, minW: 180, maxW: 640, minH: 76, maxH: 420, rowH: 23, defaultOn: false, hasMaxItems: true },
      { id: 'timers', icon: '⏱', labelDe: 'Timer (Bosse)', labelEn: 'Timers', x: 1536, y: 128, baseW: 340, baseH: 210, minW: 180, maxW: 640, minH: 80, maxH: 480, rowH: 25, defaultOn: true, hasMaxItems: true },
      { id: 'tracker', icon: '📌', labelDe: 'Quest-Tracker', labelEn: 'Tracker', x: 1536, y: 352, baseW: 340, baseH: 132, minW: 180, maxW: 640, minH: 76, maxH: 380, rowH: 24, defaultOn: false, hasMaxItems: true },
      { id: 'tracker-map', icon: '🗺', labelDe: 'Tracker-Karte', labelEn: 'Tracker Map', x: 1248, y: 736, baseW: 260, baseH: 216, minW: 150, maxW: 520, minH: 130, maxH: 460, defaultOn: false }
    ]
  },
  {
    id: 'status',
    labelDe: 'Status',
    labelEn: 'Status',
    items: [
      { id: 'checklist', icon: '☑', labelDe: 'Checkliste', labelEn: 'Checklist', x: 32, y: 832, baseW: 340, baseH: 168, minW: 180, maxW: 600, minH: 76, maxH: 360, defaultOn: false, hasMaxItems: true },
      { id: 'clock', icon: '🕒', labelDe: 'Uhr (UTC/Lokal)', labelEn: 'Clock', x: 1552, y: 16, baseW: 164, baseH: 40, minW: 110, maxW: 360, minH: 32, maxH: 90, defaultOn: false },
      { id: 'currencies', icon: '💎', labelDe: 'Währungen', labelEn: 'Currencies', x: 1184, y: 16, baseW: 354, baseH: 40, minW: 160, maxW: 640, minH: 32, maxH: 96, defaultOn: false },
      { id: 'party-check', icon: '✅', labelDe: 'Gruppen-Check', labelEn: 'Party Check', x: 400, y: 720, baseW: 270, baseH: 146, minW: 170, maxW: 540, minH: 76, maxH: 360, rowH: 24, defaultOn: false, hasMaxItems: true },
      { id: 'ping', icon: '📶', labelDe: 'Ping', labelEn: 'Ping', x: 1744, y: 16, baseW: 156, baseH: 40, minW: 96, maxW: 320, minH: 32, maxH: 90, defaultOn: true },
      { id: 'character-card', icon: '🪪', labelDe: 'Charakter-Karte', labelEn: 'Character Card', x: 32, y: 16, baseW: 450, baseH: 54, minW: 180, maxW: 760, minH: 42, maxH: 120, defaultOn: true }
    ]
  }
];

const ALL_WIDGET_DEFS = WIDGET_GROUPS.flatMap((g) => g.items.map((it) => ({ ...it, category: g.id })));
const WIDGET_DEF_BY_ID = new Map(ALL_WIDGET_DEFS.map((w) => [w.id, w]));

// Widget-specific QuestLog configuration schema for the Per-Widget Inspector
const WIDGET_CUSTOM_OPTIONS = {
  'damage-meter': [
    { key: 'showHps', type: 'bool', defaultVal: true, de: 'HPS anzeigen', en: 'Show HPS' },
    { key: 'showCrit', type: 'bool', defaultVal: true, de: 'Crit % anzeigen', en: 'Show Crit %' },
    { key: 'showMultiHit', type: 'bool', defaultVal: true, de: 'Multi-Hit % anzeigen', en: 'Show Multi-Hit %' },
    { key: 'showTotal', type: 'bool', defaultVal: false, de: 'Gesamtschaden anzeigen', en: 'Show Total Damage' },
    { key: 'showBossBar', type: 'bool', defaultVal: true, de: 'Boss-HP-Leiste anzeigen', en: 'Show Boss HP Bar' },
    { key: 'barStyle', type: 'select', defaultVal: 'gradient', de: 'Balken-Stil', en: 'Bar Style', options: [
      { value: 'gradient', de: 'Verlauf', en: 'Gradient' },
      { value: 'solid', de: 'Solid', en: 'Solid' },
      { value: 'minimal', de: 'Minimal', en: 'Minimal' }
    ]}
  ],
  'timers': [
    { key: 'favoritesOnly', type: 'bool', defaultVal: false, de: '★ Nur Favoriten', en: '★ Favorites Only' },
    { key: 'showFieldBosses', type: 'bool', defaultVal: true, de: 'Field-Bosse anzeigen', en: 'Show Field Bosses' },
    { key: 'voiceAlert', type: 'bool', defaultVal: true, de: 'Sprach-Alarm (TTS)', en: 'Voice Alert (TTS)' },
    { key: 'showZone', type: 'bool', defaultVal: true, de: 'Zone anzeigen', en: 'Show Zone' }
  ],
  'event-alerts': [
    { key: 'voiceAlert', type: 'bool', defaultVal: true, de: 'Sprach-Alarm (TTS)', en: 'Voice Alert (TTS)' },
    { key: 'showProgress', type: 'bool', defaultVal: true, de: 'Fortschrittsbalken', en: 'Progress Bar' },
    { key: 'leadMinutes', type: 'number', defaultVal: 5, min: 1, max: 30, de: 'Vorwarnzeit (Min.)', en: 'Lead Warning (min)' }
  ],
  'ping': [
    { key: 'warnThresholdMs', type: 'number', defaultVal: 70, min: 20, max: 300, de: 'Warn-Schwelle (ms)', en: 'Warning Threshold (ms)' },
    { key: 'critThresholdMs', type: 'number', defaultVal: 130, min: 40, max: 500, de: 'Kritisch-Schwelle (ms)', en: 'Critical Threshold (ms)' },
    { key: 'showBars', type: 'bool', defaultVal: true, de: '4-Balken Signal-Icon', en: '4-Bar Signal Icon' }
  ],
  'damage-numbers': [
    { key: 'critOnly', type: 'bool', defaultVal: false, de: 'Nur Crits anzeigen', en: 'Crit Hits Only' },
    { key: 'showSkillName', type: 'bool', defaultVal: true, de: 'Skill-Namen anzeigen', en: 'Show Skill Name' },
    { key: 'showMultiHit', type: 'bool', defaultVal: true, de: 'Double/Multi-Hit Badge', en: 'Show Multi-Hit Badge' }
  ],
  'boss-health': [
    { key: 'showPhaseMarkers', type: 'bool', defaultVal: true, de: 'Phasen-Marker (75/50/25%)', en: 'Phase Markers (75/50/25%)' },
    { key: 'showExactHp', type: 'bool', defaultVal: true, de: 'Exakte HP-Werte', en: 'Show Exact HP' }
  ],
  'target-player': [
    { key: 'showCp', type: 'bool', defaultVal: true, de: 'Combat Power (CP)', en: 'Show Combat Power' },
    { key: 'showGs', type: 'bool', defaultVal: true, de: 'Gear Score (GS)', en: 'Show Gear Score' },
    { key: 'showClassIcon', type: 'bool', defaultVal: true, de: 'Klassen-Icon', en: 'Show Class Icon' }
  ],
  'character-card': [
    { key: 'showPing', type: 'bool', defaultVal: true, de: 'Live-Ping anzeigen', en: 'Show Live Ping' },
    { key: 'showServer', type: 'bool', defaultVal: true, de: 'Server-Kürzel', en: 'Show Server Tag' },
    { key: 'showCpGs', type: 'bool', defaultVal: true, de: 'CP & GS anzeigen', en: 'Show CP & GS' }
  ],
  'pvp-hud': [
    { key: 'showApPerHour', type: 'bool', defaultVal: true, de: 'AP/Std anzeigen', en: 'Show AP/hr' },
    { key: 'showArenaStatus', type: 'bool', defaultVal: true, de: 'Arena-Status anzeigen', en: 'Show Arena Status' }
  ],
  'checklist': [
    { key: 'cadenceFilter', type: 'select', defaultVal: 'all', de: 'Intervall-Filter', en: 'Cadence Filter', options: [
      { value: 'all', de: 'Alle (Daily + Weekly)', en: 'All (Daily + Weekly)' },
      { value: 'daily', de: 'Nur Daily', en: 'Daily Only' },
      { value: 'weekly', de: 'Nur Weekly', en: 'Weekly Only' }
    ]}
  ],
  'clock': [
    { key: 'showSeconds', type: 'bool', defaultVal: true, de: 'Sekunden anzeigen', en: 'Show Seconds' },
    { key: 'showUtc', type: 'bool', defaultVal: true, de: 'Server-UTC anzeigen', en: 'Show Server UTC' }
  ],
  'action-bars': [
    { key: 'showKeybinds', type: 'bool', defaultVal: true, de: 'Tastenbelegung', en: 'Show Keybinds' },
    { key: 'showCooldowns', type: 'bool', defaultVal: true, de: 'Abklingzeiten', en: 'Show Cooldowns' }
  ],
  'hidden-cubes': [
    { key: 'showKeyCount', type: 'bool', defaultVal: true, de: 'Schlüsselanzahl', en: 'Show Key Count' },
    { key: 'soundPing', type: 'bool', defaultVal: true, de: 'Akustischer Hinweis', en: 'Proximity Sound' }
  ],
  'loot-popup': [
    { key: 'minRarity', type: 'select', defaultVal: 'Rare', de: 'Mindest-Seltenheit', en: 'Min Rarity', options: [
      { value: 'Common', de: 'Common', en: 'Common' },
      { value: 'Rare', de: 'Rare', en: 'Rare' },
      { value: 'Special', de: 'Special', en: 'Special' },
      { value: 'Unique', de: 'Unique', en: 'Unique' },
      { value: 'Heroic', de: 'Heroic', en: 'Heroic' }
    ]},
    { key: 'showKinah', type: 'bool', defaultVal: true, de: 'Gesch. Kinah', en: 'Show Est. Kinah' }
  ],
  'loot-tracker': [
    { key: 'showKinah', type: 'bool', defaultVal: true, de: 'Kinah-Summe', en: 'Show Kinah Total' },
    { key: 'showRarityBadge', type: 'bool', defaultVal: true, de: 'Seltenheits-Badge', en: 'Show Rarity Badge' }
  ],
  'loss-of-control': [
    { key: 'flashAlert', type: 'bool', defaultVal: true, de: 'Warn-Pulsieren', en: 'Flash Alert Border' }
  ],
  'training-dummy': [
    { key: 'showPeakDps', type: 'bool', defaultVal: true, de: 'Peak-DPS anzeigen', en: 'Show Peak DPS' },
    { key: 'benchmarkDps', type: 'number', defaultVal: 30000, min: 1000, max: 500000, de: 'Ziel-DPS Benchmark', en: 'Target DPS Benchmark' }
  ]
};

const QUICK_LAYOUT_DEFAULTS = {
  'default-raid': {
    labelDe: 'Standard',
    labelEn: 'Default',
    descDe: 'Ausgewogenes QuestLog-Setup mit Damage Meter, Boss-HP, Timern, Event-Alerts, Ping & Charakter-Karte.',
    descEn: 'Balanced QuestLog setup with Damage Meter, Boss Health, Timers, Event Alerts, Ping & Character Card.',
    enabledIds: ['damage-meter', 'boss-health', 'event-alerts', 'timers', 'ping', 'character-card']
  },
  'compact-dps': {
    labelDe: 'Raid DPS',
    labelEn: 'Raid DPS',
    descDe: 'Fokus auf Raid-Kampf: Damage Meter, Boss-HP, Buffs, Debuffs, Gruppen-Debuffs & Ping.',
    descEn: 'Raid combat focus: Damage Meter, Boss Health, Buffs, Debuffs, Party Debuffs & Ping.',
    enabledIds: ['damage-meter', 'boss-health', 'buffs', 'debuffs', 'party-debuffs', 'ping']
  },
  'pvp-abyss': {
    labelDe: 'PvP Abyss',
    labelEn: 'PvP Abyss',
    descDe: 'Abyss & Arena HUD: PvP HUD, Ziel-Spieler, Kontrollverlust (CC), Flugzeit, Timer & Ping.',
    descEn: 'Abyss & Arena HUD: PvP HUD, Target Player, Loss of Control, Flight Time, Timers & Ping.',
    enabledIds: ['pvp-hud', 'target-player', 'loss-of-control', 'flight-time', 'timers', 'ping', 'character-card']
  },
  'streamer-clean': {
    labelDe: 'Minimal',
    labelEn: 'Minimal',
    descDe: 'Ultraklares minimalistisches HUD für Streams & Guides.',
    descEn: 'Ultra-clean minimalist HUD tailored for streams and guides.',
    enabledIds: ['damage-meter', 'ping', 'character-card']
  }
};

const AUTO_HIDE_MODES = [
  { value: 'off', de: 'Aus (Immer sichtbar)', en: 'Off (Always Visible)' },
  { value: 'minimized', de: 'Nur wenn minimiert', en: 'Minimized Only' },
  { value: 'fade', de: 'Im Menü abdunkeln (Fade)', en: 'Fade in Menus' },
  { value: 'hide', de: 'Im Menü ausblenden', en: 'Hide in Menus' }
];

function normalizeAutoHideMode(mode) {
  const m = String(mode || '').trim().toLowerCase();
  return AUTO_HIDE_MODES.some((o) => o.value === m) ? m : 'minimized';
}

const ui = {
  layouts: [],
  layoutsLoading: false,
  layoutsLoaded: false,
  lastLayoutsFetchMs: 0,
  lastLiveFetchMs: 0,
  commandInFlight: false,
  testingPopup: false,
  viewMode: 'editor', // 'editor' | 'layouts'
  rightTab: 'overlays', // 'overlays' | 'layouts'
  pickerOpen: false,
  pickerQuery: '',
  simulateMenuOpen: false,
  inGameEditActive: false,
  zoomPct: 100, // 50..150 (100 = clean 16:9 stage fit)
  monitor: 1,
  selectedWidgetId: null,
  inspectorOpen: false,
  pinnedInList: new Set(),
  isInteracting: false,
  livePingMs: 13,
  newLayoutName: '',
  newLayoutDesc: '',
  importCode: '',
  widgetShareCode: '',
  widgetsSynced: false,
  widgetPrefsCache: new Map(),
  liveData: {
    telemetry: null,
    snapshot: null,
    pvp: null,
    checklists: null,
    timers: null,
    me: null
  },
  pollTimer: null,
  resizeRaf: null,
  resizeHandler: null,
  escHandler: null,
  stageScale: 0.48
};

function clamp(v, min, max) {
  return Math.max(min, Math.min(max, v));
}

function esc(s) {
  return escapeHtml ? escapeHtml(s) : String(s ?? '');
}

function fsPx(px) {
  return `calc(${px}px * var(--ql-font-scale, 1))`;
}

function getWidgetBounds(def) {
  const baseW = Math.round(Number(def?.baseW) || 260);
  const baseH = Math.round(Number(def?.baseH) || 80);
  return {
    minW: Math.round(Number(def?.minW) || Math.max(96, Math.round(baseW * 0.5))),
    maxW: Math.round(Number(def?.maxW) || Math.min(1200, Math.round(baseW * 2.2))),
    minH: Math.round(Number(def?.minH) || Math.max(32, Math.round(baseH * 0.5))),
    maxH: Math.round(Number(def?.maxH) || Math.min(800, Math.round(baseH * 2.4)))
  };
}

function getWidgetFontScale(w) {
  const raw = Number(w?.fontScale);
  return Math.round(clamp(Number.isFinite(raw) && raw > 0 ? raw : 1.0, MIN_FONT_SCALE, MAX_FONT_SCALE) * 100) / 100;
}

function getAutoCompact(w) {
  if (w?.autoCompact !== undefined) return Boolean(w.autoCompact);
  const opt = w?.customOptions?.autoCompact;
  if (opt !== undefined && opt !== null && opt !== '') {
    return String(opt).toLowerCase() !== 'false';
  }
  return true;
}

function classIconUrl(cls) {
  if (typeof getClassIconUrl === 'function') {
    return getClassIconUrl(cls);
  }
  if (typeof window !== 'undefined' && typeof window.getClassIconUrl === 'function') {
    return window.getClassIconUrl(cls);
  }
  return '/assets/classes/gladiator.png';
}

function renderClassImg(cls, size = 16) {
  const url = classIconUrl(cls);
  const abbr = AION2_CLASS_ABBR[cls] || String(cls || 'GLD').slice(0, 3).toUpperCase();
  const px = Math.max(12, Math.min(48, Number(size) || 16));
  return `<img src="${esc(url)}" alt="${esc(abbr)}" width="${px}" height="${px}" style="width:${px}px;height:${px}px;border-radius:4px;object-fit:contain;flex-shrink:0;vertical-align:middle;" onerror="if(!this.dataset.fb){this.dataset.fb='1';this.src='/assets/classes/gladiator.png';}else{this.style.display='none';}" />`;
}

function fmtNum(ctx, n) {
  if (ctx?.formatNumber) return ctx.formatNumber(n);
  const v = Number(n || 0);
  if (Math.abs(v) >= 1_000_000) return `${(v / 1_000_000).toFixed(2)}M`;
  if (Math.abs(v) >= 10_000) return `${(v / 1_000).toFixed(1)}K`;
  return Math.round(v).toLocaleString('en-US');
}

function fmtDur(ctx, sec) {
  if (ctx?.formatDuration) return ctx.formatDuration(sec);
  const s = Math.max(0, Math.floor(Number(sec || 0)));
  const m = Math.floor(s / 60);
  const r = s % 60;
  return `${String(m).padStart(2, '0')}:${String(r).padStart(2, '0')}`;
}

function getOpt(w, key, fallback) {
  const raw = w?.customOptions?.[key];
  if (raw === undefined || raw === null || raw === '') return fallback;
  if (typeof fallback === 'boolean') return String(raw).toLowerCase() === 'true' || raw === true;
  if (typeof fallback === 'number') {
    const num = Number(raw);
    return Number.isFinite(num) ? num : fallback;
  }
  return String(raw);
}

function getStylePreset(id) {
  return STYLE_PRESETS.find((p) => p.id.toLowerCase() === String(id || 'Default').toLowerCase()) || STYLE_PRESETS[0];
}

function getGlobalUiScale(settings) {
  const raw = Number(settings?.overlay?.scale);
  return clamp(Number.isFinite(raw) && raw > 0 ? raw : 1.0, 0.75, 1.50);
}

function getTimerPopupScale(ov) {
  const raw = Number(ov?.timerPopupScale);
  return Math.round(clamp(Number.isFinite(raw) && raw > 0 ? raw : 1.0, MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) * 100) / 100;
}

function syncTimerPopupWidgetFromOverlay(ov, existing = null) {
  const scale = getTimerPopupScale(ov);
  const w = Math.round(TIMER_POPUP_BASE_W * scale);
  const h = Math.round(TIMER_POPUP_BASE_H * scale);
  const rawX = Number(ov?.timerPopupX);
  const rawY = Number(ov?.timerPopupY);
  const isAutoX = !Number.isFinite(rawX) || rawX < 0;
  const x = isAutoX
    ? Math.round((VIRTUAL_W - w) / 2)
    : clamp(Math.round(rawX), 0, Math.max(0, VIRTUAL_W - w));
  const y = Number.isFinite(rawY) && rawY >= 0
    ? clamp(Math.round(rawY), 0, Math.max(0, VIRTUAL_H - h))
    : DEFAULT_TIMER_POPUP_Y;
  const target = existing || {
    id: 'timer-popup',
    category: 'world-travel',
    label: 'Timer Spawn Pop-up',
    customOptions: {}
  };
  target.id = 'timer-popup';
  target.category = 'world-travel';
  target.label = 'Timer Spawn Pop-up';
  target.enabled = ov?.timerPopupEnabled !== false;
  target.x = x;
  target.y = y;
  target.w = w;
  target.h = h;
  target.scale = scale;
  target.opacity = 1.0;
  target.fontScale = 1.0;
  target.autoCompact = false;
  target.showHeader = false;
  target.showBackground = false;
  target.compactMode = false;
  target.maxItems = 2;
  target._isAutoX = isAutoX;
  return target;
}

async function persistOverlayPopupPatchHelper(ctx, patch) {
  const next = structuredClone(ctx.state.settings);
  if (!next.overlay) next.overlay = {};
  Object.assign(next.overlay, patch);
  ctx.state.settings = next;
  try {
    let res = null;
    if (ctx.api?.saveOverlaySettings) {
      res = await ctx.api.saveOverlaySettings(patch);
    } else {
      const r = await fetch('/api/overlay/settings', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(patch)
      });
      res = r.ok ? await r.json().catch(() => null) : null;
    }
    if (res?.settings) {
      ctx.state.settings = res.settings;
    } else if (res?.overlay && ctx.state.settings) {
      ctx.state.settings.overlay = res.overlay;
    } else if (!res) {
      await ctx.saveSettings?.(next, { silent: true, rerender: false });
    }
    ctx.syncChrome?.();
  } catch {
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  }
}

async function triggerTestSpawnPopupAction(container, ctx) {
  const t = ctx.t || ((de) => de);
  if (ui.testingPopup) return;
  ui.testingPopup = true;
  draw(container, ctx);
  try {
    const res = ctx.api?.testTimerPopup
      ? await ctx.api.testTimerPopup({ category: 'field-boss' })
      : await fetch('/api/timers/test-popup', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ category: 'field-boss' })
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
    if (container.querySelector('[data-ov-editor-root]')) draw(container, ctx);
  }
}

function localizeLayoutMeta(ly, isEn) {
  const key = String(ly?.id || '').toLowerCase();
  const known = QUICK_LAYOUT_DEFAULTS[key];
  if (known) {
    return {
      name: isEn ? known.labelEn : known.labelDe,
      description: isEn ? known.descEn : known.descDe
    };
  }
  return { name: ly?.name || 'Layout', description: ly?.description || '' };
}

function cacheWidgetPrefs(w) {
  if (!w || !w.id) return;
  ui.widgetPrefsCache.set(w.id, {
    w: Number(w.w) || undefined,
    h: Number(w.h) || undefined,
    scale: 1.0,
    opacity: clamp(Number(w.opacity) || 0.86, 0.20, 1.0),
    fontScale: getWidgetFontScale(w),
    autoCompact: getAutoCompact(w),
    showHeader: w.showHeader !== false,
    showBackground: w.showBackground !== false,
    compactMode: Boolean(w.compactMode),
    maxItems: Math.max(1, Math.min(12, Number(w.maxItems) || 5)),
    customOptions: w.customOptions && typeof w.customOptions === 'object' ? { ...w.customOptions } : {}
  });
}

function ensureWidgetsMap(settings) {
  const ov = settings.overlay || (settings.overlay = {});
  if (!ov.widgets || typeof ov.widgets !== 'object') {
    ov.widgets = {};
  }
  // Remove legacy Black Market widgets cleanly if present in persisted settings
  delete ov.widgets['black-market'];
  delete ov.widgets['black-market-cards'];
  ui.pinnedInList.delete('black-market');
  ui.pinnedInList.delete('black-market-cards');
  if (ui.selectedWidgetId === 'black-market' || ui.selectedWidgetId === 'black-market-cards') {
    ui.selectedWidgetId = null;
    ui.inspectorOpen = false;
  }

  for (const def of ALL_WIDGET_DEFS) {
    const existing = ov.widgets[def.id];
    if (def.isTimerPopup) {
      ov.widgets[def.id] = syncTimerPopupWidgetFromOverlay(ov, existing);
      if (ov.widgets[def.id].enabled) {
        ui.pinnedInList.add(def.id);
      }
      continue;
    }
    const cached = ui.widgetPrefsCache.get(def.id);
    const bounds = getWidgetBounds(def);
    if (!existing) {
      let defaultEnabled = def.defaultOn;
      if (def.id === 'damage-meter' && ov.showDpsModule !== undefined) defaultEnabled = Boolean(ov.showDpsModule);
      if (def.id === 'timers' && ov.showTimerModule !== undefined) defaultEnabled = Boolean(ov.showTimerModule);
      ov.widgets[def.id] = {
        id: def.id,
        category: def.category,
        label: def.labelEn,
        enabled: defaultEnabled,
        x: def.x,
        y: def.y,
        w: clamp(Math.round(cached?.w ?? def.baseW), bounds.minW, bounds.maxW),
        h: clamp(Math.round(cached?.h ?? def.baseH), bounds.minH, bounds.maxH),
        scale: 1.0,
        opacity: cached?.opacity ?? (Number(ov.opacity) || 0.86),
        fontScale: cached?.fontScale ?? 1.0,
        autoCompact: cached ? cached.autoCompact : true,
        showHeader: cached ? cached.showHeader : true,
        showBackground: cached ? cached.showBackground : true,
        compactMode: cached ? cached.compactMode : false,
        maxItems: cached?.maxItems ?? (def.id === 'damage-meter' ? (Number(ov.maxRows) || 6) : 5),
        customOptions: cached?.customOptions ? { ...cached.customOptions } : {}
      };
    } else {
      if (!existing.id) existing.id = def.id;
      if (!existing.category) existing.category = def.category;
      if (!existing.label) existing.label = def.labelEn;
      if (!Number.isFinite(Number(existing.x))) existing.x = def.x;
      if (!Number.isFinite(Number(existing.y))) existing.y = def.y;

      const rawW = Number(existing.w);
      const rawH = Number(existing.h);
      existing.w = clamp(
        Number.isFinite(rawW) && rawW >= 40 ? Math.round(rawW) : Math.round(cached?.w ?? def.baseW),
        bounds.minW,
        bounds.maxW
      );
      existing.h = clamp(
        Number.isFinite(rawH) && rawH >= 24 ? Math.round(rawH) : Math.round(cached?.h ?? def.baseH),
        bounds.minH,
        bounds.maxH
      );
      existing.scale = 1.0;

      if (!Number.isFinite(Number(existing.opacity)) || Number(existing.opacity) <= 0) {
        existing.opacity = cached?.opacity ?? (Number(ov.opacity) || 0.86);
      }
      existing.fontScale = clamp(
        Number.isFinite(Number(existing.fontScale)) && Number(existing.fontScale) > 0
          ? Number(existing.fontScale)
          : (cached?.fontScale ?? 1.0),
        MIN_FONT_SCALE,
        MAX_FONT_SCALE
      );
      if (existing.autoCompact === undefined) {
        const optAc = existing.customOptions?.autoCompact;
        existing.autoCompact = optAc !== undefined ? String(optAc).toLowerCase() !== 'false' : (cached ? cached.autoCompact : true);
      }
      if (existing.showHeader === undefined) existing.showHeader = cached ? cached.showHeader : true;
      if (existing.showBackground === undefined) existing.showBackground = cached ? cached.showBackground : true;
      if (existing.compactMode === undefined) existing.compactMode = cached ? cached.compactMode : false;
      if (!Number.isFinite(Number(existing.maxItems)) || Number(existing.maxItems) <= 0) {
        existing.maxItems = cached?.maxItems ?? 5;
      }
      if (!existing.customOptions || typeof existing.customOptions !== 'object') {
        existing.customOptions = cached?.customOptions ? { ...cached.customOptions } : {};
      }
    }
    if (ov.widgets[def.id].enabled) {
      ui.pinnedInList.add(def.id);
    }
  }
  return ov.widgets;
}

function serializeWidgetForApi(w, ov, idx = 10) {
  const def = WIDGET_DEF_BY_ID.get(w.id);
  const baseW = Math.round(Number(def?.baseW) || 240);
  const baseH = Math.round(Number(def?.baseH) || 80);
  const bounds = getWidgetBounds(def);
  const realW = clamp(Math.round(Number(w.w) || baseW), bounds.minW, bounds.maxW);
  const realH = clamp(Math.round(Number(w.h) || baseH), bounds.minH, bounds.maxH);
  const opts = { ...(w.customOptions || {}) };
  const fontScale = getWidgetFontScale(w);
  const autoCompact = getAutoCompact(w);
  const showHeader = w.showHeader !== false;
  const showBackground = w.showBackground !== false;
  const compactMode = Boolean(w.compactMode);
  const maxItems = Math.max(1, Math.min(12, Number(w.maxItems) || 5));

  opts.fontScale = String(fontScale);
  opts.autoCompact = String(autoCompact);
  opts.showHeader = String(showHeader);
  opts.showBackground = String(showBackground);
  opts.compactMode = String(compactMode);
  opts.maxItems = String(maxItems);

  return {
    id: w.id,
    enabled: Boolean(w.enabled),
    x: Math.round(Number(w.x) || 0),
    y: Math.round(Number(w.y) || 0),
    w: realW,
    h: realH,
    baseW,
    baseH,
    scale: 1.0,
    opacity: Number(clamp(Number(w.opacity ?? ov.opacity ?? 0.86), 0.20, 1.0).toFixed(2)),
    fontScale,
    showHeader,
    showBackground,
    compactMode,
    maxItems,
    monitorIndex: Number(ov.monitorIndex) || ui.monitor || 1,
    locked: Boolean(ov.clickThrough),
    zIndex: idx + 1,
    options: opts,
    customOptions: opts
  };
}

// Fast single-widget persistence (used on pointerup after drag/resize, inspector edits & widget toggles)
async function persistSingleWidget(ctx, wid) {
  const s = ctx.state?.settings;
  if (!s) return;
  const ov = s.overlay || (s.overlay = {});
  const map = ensureWidgetsMap(s);
  const w = map[wid];
  if (!w) return;

  if (wid === 'timer-popup') {
    const scale = Math.round(clamp(Number(w.scale) || getTimerPopupScale(ov), MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) * 100) / 100;
    const popupX = w._isAutoX ? -1 : Math.round(clamp(Number(w.x) || 0, 0, VIRTUAL_W));
    const popupY = Math.round(clamp(Number(w.y) || DEFAULT_TIMER_POPUP_Y, 0, VIRTUAL_H));
    await persistOverlayPopupPatchHelper(ctx, {
      timerPopupEnabled: Boolean(w.enabled),
      timerPopupX: popupX,
      timerPopupY: popupY,
      timerPopupScale: scale
    });
    return;
  }

  cacheWidgetPrefs(w);

  if (wid === 'damage-meter') {
    ov.showDpsModule = Boolean(w.enabled);
    ov.posX = Math.round(w.x);
    ov.posY = Math.round(w.y);
    ov.width = Math.round(w.w);
  }
  if (wid === 'timers' || wid === 'event-alerts') {
    ov.showTimerModule = Boolean(map['timers']?.enabled || map['event-alerts']?.enabled);
  }
  const dto = serializeWidgetForApi(w, ov, 10);
  try {
    let res;
    if (ctx.api?.updateOverlayWidget) {
      res = await ctx.api.updateOverlayWidget(wid, dto);
    } else {
      const r = await fetch(`/api/overlay/widgets/${encodeURIComponent(wid)}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(dto)
      });
      res = r.ok ? await r.json().catch(() => null) : null;
    }
    if (res?.settings) {
      ctx.state.settings = res.settings;
    }
  } catch {
    // fallback to full settings save if single-widget endpoint fails
    await ctx.saveSettings?.(structuredClone(s), { silent: true, rerender: false }).catch(() => {});
  }
}

// Single-request global overlay layout persistence (styles, scale, opacity, rate, snap, monitor, bulk layouts)
async function pushOverlayWidgets(ctx, nextSettings) {
  const ov = nextSettings.overlay || (nextSettings.overlay = {});
  const map = ensureWidgetsMap(nextSettings);
  for (const w of Object.values(map)) cacheWidgetPrefs(w);

  if (map['damage-meter']) {
    ov.showDpsModule = Boolean(map['damage-meter'].enabled);
    ov.posX = Math.round(map['damage-meter'].x);
    ov.posY = Math.round(map['damage-meter'].y);
    ov.width = Math.round(map['damage-meter'].w);
    ov.maxRows = Math.max(1, Number(map['damage-meter'].maxItems) || ov.maxRows || 6);
    ov.showCritColumn = getOpt(map['damage-meter'], 'showCrit', ov.showCritColumn !== false);
    ov.showHpsColumn = getOpt(map['damage-meter'], 'showHps', Boolean(ov.showHpsColumn));
    ov.showTotalColumn = getOpt(map['damage-meter'], 'showTotal', Boolean(ov.showTotalColumn));
    ov.barStyle = getOpt(map['damage-meter'], 'barStyle', ov.barStyle || 'gradient');
  }
  if (map['timers'] || map['event-alerts']) {
    ov.showTimerModule = Boolean(map['timers']?.enabled || map['event-alerts']?.enabled);
    if (map['timers']) {
      ov.showFavoriteTimersOnly = getOpt(map['timers'], 'favoritesOnly', Boolean(ov.showFavoriteTimersOnly));
    }
  }

  // Keep local state updated immediately before single REST round-trip
  ctx.state.settings = nextSettings;

  const widgetList = ALL_WIDGET_DEFS
    .filter((def) => !def.isTimerPopup)
    .map((def, idx) => (map[def.id] ? serializeWidgetForApi(map[def.id], ov, idx) : null))
    .filter(Boolean);
  const payload = {
    stylePreset: ov.stylePreset || 'Default',
    uiScale: getGlobalUiScale(nextSettings),
    opacity: Number(ov.opacity) || 0.86,
    updateRateMs: Number(ov.updateRateMs) || 100,
    snapToGrid: ov.snapToGrid !== false,
    gridSize: SNAP_STEP,
    showGameButton: ov.showGameButton !== false,
    gameButtonHotkey: ov.hotkeyControls || nextSettings.overlayEditHotkey || 'Alt+E',
    activeMonitor: Number(ov.monitorIndex) || ui.monitor || 1,
    autoHideMode: normalizeAutoHideMode(ov.autoHideMode),
    widgets: widgetList
  };

  try {
    // PUT /api/overlay/widgets persists overlay-widgets.json AND syncs ConfigStore.Settings in ONE single SSE broadcast
    let res;
    if (ctx.api?.saveOverlayWidgets) {
      res = await ctx.api.saveOverlayWidgets(payload);
    } else {
      const r = await fetch('/api/overlay/widgets', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload)
      });
      if (!r.ok) throw new Error(`HTTP ${r.status}`);
      res = await r.json().catch(() => null);
    }
    if (res?.settings) {
      ctx.state.settings = res.settings;
      ctx.syncChrome?.();
    }
  } catch {
    await ctx.saveSettings?.(nextSettings, { silent: true, rerender: false }).catch(() => {});
  }
}

async function fetchLayouts(ctx) {
  if (ctx.api?.getOverlayLayouts) return await ctx.api.getOverlayLayouts();
  return await fetch('/api/overlay/layouts').then((r) => r.json());
}

async function apiCreateLayout(ctx, payload) {
  if (ctx.api?.createOverlayLayout) return await ctx.api.createOverlayLayout(payload);
  return await fetch('/api/overlay/layouts', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload)
  }).then((r) => r.json());
}

async function apiDeleteLayout(ctx, id) {
  if (ctx.api?.deleteOverlayLayout) return await ctx.api.deleteOverlayLayout(id);
  await fetch(`/api/overlay/layouts/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

async function apiActivateLayout(ctx, id) {
  if (ctx.api?.activateOverlayLayout) return await ctx.api.activateOverlayLayout(id);
  return await fetch(`/api/overlay/layouts/${encodeURIComponent(id)}/activate`, { method: 'POST' }).then((r) => r.json());
}

async function apiImportCode(ctx, code) {
  const trimmed = String(code || '').trim();
  if (/^A2WL-/i.test(trimmed)) {
    const res = await fetch('/api/overlay/widgets/import-code', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ code: trimmed })
    });
    if (!res.ok) throw new Error((await res.json().catch(() => ({})))?.error || `HTTP ${res.status}`);
    return { kind: 'widget', ...(await res.json()) };
  }
  if (ctx.api?.importOverlayShareCode) return { kind: 'layout', ...(await ctx.api.importOverlayShareCode(trimmed)) };
  const res = await fetch('/api/overlay/layouts/import-code', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ code: trimmed })
  });
  if (!res.ok) throw new Error((await res.json().catch(() => ({})))?.error || `HTTP ${res.status}`);
  return { kind: 'layout', ...(await res.json()) };
}

async function sendInGameOverlayCommand(ctx, command) {
  try {
    if (ctx.api?.sendOverlayCommand) {
      return await ctx.api.sendOverlayCommand(command);
    }
    const res = await fetch('/api/overlay/command', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ command })
    });
    if (res.ok) return await res.json().catch(() => ({ ok: true }));
    return { ok: false, status: res.status };
  } catch {
    // Only fall back to WebView2 bridge when local REST transport is unreachable (never double-fire!)
    try {
      window.chrome?.webview?.postMessage({ type: `overlay:${command}` });
    } catch {}
    return { ok: true, viaWebViewFallback: true };
  }
}

// ==================== LIVE DATA RESOLUTION & ALL 35 WIDGET RENDERERS ====================

function getMergedLiveContext(ctx) {
  const me = ui.liveData.me || ctx.state?.myCharacter || {};
  const profile = me.profile || {};
  const snap = ui.liveData.snapshot || ctx.state?.combat || {};
  const tel = ui.liveData.telemetry || {};
  const pvp = ui.liveData.pvp || ctx.state?.pvp || {};
  const timers = Array.isArray(ui.liveData.timers) ? ui.liveData.timers : (ctx.state?.timers || []);
  const checklists = ui.liveData.checklists || ctx.state?.checklists || {};
  const pingMs = ui.livePingMs || Number(ctx.state?.livePing?.pingMs) || 13;

  return { me, profile, snap, tel, pvp, timers, checklists, pingMs };
}

function renderWidgetHeader(w, def, titleHtml, rightHtml, accent, rightSecondary = false) {
  if (w.showHeader === false) return '';
  const pad = w.compactMode ? '4px 8px' : '6px 10px';
  return `
    <div class="ql-widget-header" style="padding:${pad};font-size:${fsPx(11.5)};">
      <div style="display:flex;align-items:center;gap:5px;min-width:0;font-weight:700;color:${accent};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">
        ${titleHtml}
      </div>
      <div class="mono ${rightSecondary ? 'ql-sec-badge' : ''}" style="font-size:${fsPx(10)};color:#cbd5e1;flex-shrink:0;white-space:nowrap;">${rightHtml}</div>
    </div>`;
}

function renderSignalBarsHtml(pingMs, warnMs = 70, critMs = 130) {
  const color = pingMs <= warnMs ? '#4ade80' : pingMs <= critMs ? '#fbbf24' : '#f87171';
  const barsOn = pingMs <= warnMs ? 4 : pingMs <= critMs ? 3 : 2;
  return {
    color,
    html: `
      <span style="display:inline-flex;align-items:flex-end;gap:2px;height:13px;">
        <span style="width:3px;height:4px;background:${barsOn >= 1 ? color : 'rgba(255,255,255,0.18)'};border-radius:1px;"></span>
        <span style="width:3px;height:7px;background:${barsOn >= 2 ? color : 'rgba(255,255,255,0.18)'};border-radius:1px;"></span>
        <span style="width:3px;height:10px;background:${barsOn >= 3 ? color : 'rgba(255,255,255,0.18)'};border-radius:1px;"></span>
        <span style="width:3px;height:13px;background:${barsOn >= 4 ? color : 'rgba(255,255,255,0.18)'};border-radius:1px;"></span>
      </span>`
  };
}

// ==================== v7 GRAPHICAL MMO HUD SVG PRIMITIVES ====================

function renderIsometricCubeSvg(nearby = true, size = 44) {
  return `
    <svg viewBox="0 0 64 64" width="${size}" height="${size}" style="flex-shrink:0;overflow:visible;filter:drop-shadow(0 0 8px rgba(56,189,248,${nearby ? '0.68' : '0.35'}));" aria-hidden="true">
      ${nearby ? `
        <circle cx="32" cy="32" r="29" fill="none" stroke="rgba(56,189,248,0.28)" stroke-width="1.2" stroke-dasharray="4 3" />
        <circle cx="32" cy="32" r="23" fill="rgba(56,189,248,0.08)" stroke="rgba(129,140,248,0.34)" stroke-width="1" />
      ` : ''}
      <!-- Top lit cyan/gold face -->
      <polygon points="32,9 52,20 32,31 12,20" fill="#38bdf8" fill-opacity="0.92" stroke="#e0f2fe" stroke-width="1.1" />
      <!-- Left violet midtone face -->
      <polygon points="12,20 32,31 32,54 12,43" fill="#6366f1" fill-opacity="0.88" stroke="#a5b4fc" stroke-width="1" />
      <!-- Right deep abyssal face -->
      <polygon points="52,20 32,31 32,54 52,43" fill="#312e81" fill-opacity="0.95" stroke="#818cf8" stroke-width="1" />
      <!-- Inner glowing Aether crystal diamond -->
      <polygon points="32,16 39,20 32,24 25,20" fill="#fef08a" fill-opacity="0.95" />
      <line x1="32" y1="31" x2="32" y2="54" stroke="#bae6fd" stroke-width="1.3" stroke-opacity="0.85" />
      <circle cx="32" cy="31" r="2.2" fill="#ffffff" />
    </svg>`;
}

function renderKeyEmblemSvg(size = 14) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" style="flex-shrink:0;vertical-align:middle;" aria-hidden="true">
      <circle cx="8" cy="12" r="4.5" fill="none" stroke="#facc15" stroke-width="2.2" />
      <circle cx="8" cy="12" r="1.4" fill="#fef08a" />
      <path d="M12.5 12H21M17.5 12V15.5M20.5 12V14.8" stroke="#f59e0b" stroke-width="2.2" stroke-linecap="round" />
    </svg>`;
}

function renderCrystalPipSvg(lit, accent = '#38bdf8', w = 22, h = 24) {
  const fillMain = lit ? accent : 'rgba(30,41,59,0.75)';
  const fillLeft = lit ? '#e0f2fe' : 'rgba(148,163,184,0.16)';
  const strokeCol = lit ? '#bae6fd' : 'rgba(148,163,184,0.34)';
  const glow = lit ? `filter:drop-shadow(0 0 6px ${accent});` : '';
  return `
    <svg viewBox="0 0 24 28" width="${w}" height="${h}" style="${glow}flex-shrink:0;" aria-hidden="true">
      <polygon points="12,2 22,14 12,26 2,14" fill="${fillMain}" fill-opacity="${lit ? '0.92' : '0.55'}" stroke="${strokeCol}" stroke-width="1.4" />
      <polygon points="12,2 12,26 2,14" fill="${fillLeft}" fill-opacity="${lit ? '0.36' : '0.12'}" />
      ${lit ? `<polygon points="12,6 16,14 12,22 8,14" fill="#ffffff" fill-opacity="0.48" />` : ''}
    </svg>`;
}

function renderSkillVectorSvg(kind, color = '#e2e8f0', size = 20) {
  const s = Math.max(12, Math.min(36, Number(size) || 20));
  switch (kind) {
    case 'shield':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><path d="M12 2L4 5.5V11.5C4 16.5 7.4 20.9 12 22C16.6 20.9 20 16.5 20 11.5V5.5L12 2Z" fill="${color}" fill-opacity="0.26" stroke="${color}" stroke-width="1.8" stroke-linejoin="round"/></svg>`;
    case 'bolt':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><polygon points="13,2 4,14 11,14 10,22 20,10 13,10" fill="${color}" fill-opacity="0.35" stroke="${color}" stroke-width="1.7" stroke-linejoin="round"/></svg>`;
    case 'flame':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><path d="M12 2C12 2 18 7.5 18 13.2C18 17.6 15.2 21 12 21C8.8 21 6 17.6 6 13.2C6 10.6 7.5 8.1 9 6.7C8.8 8.7 9.8 9.9 11 10.2C10.4 7.6 12 2 12 2Z" fill="${color}" fill-opacity="0.34" stroke="${color}" stroke-width="1.7" stroke-linejoin="round"/></svg>`;
    case 'burst':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><polygon points="12,2 14.8,9.2 22,12 14.8,14.8 12,22 9.2,14.8 2,12 9.2,9.2" fill="${color}" fill-opacity="0.34" stroke="${color}" stroke-width="1.6" stroke-linejoin="round"/></svg>`;
    case 'arrowUp':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><path d="M12 4L5 12H9.5V20H14.5V12H19L12 4Z" fill="${color}" fill-opacity="0.34" stroke="${color}" stroke-width="1.7" stroke-linejoin="round"/></svg>`;
    case 'skull':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><path d="M12 3C7.5 3 4.5 6.1 4.5 10.2C4.5 12.7 5.7 14.7 7.5 15.9V19H16.5V15.9C18.3 14.7 19.5 12.7 19.5 10.2C19.5 6.1 16.5 3 12 3Z" fill="${color}" fill-opacity="0.28" stroke="${color}" stroke-width="1.7"/><circle cx="9.2" cy="10.8" r="1.4" fill="${color}"/><circle cx="14.8" cy="10.8" r="1.4" fill="${color}"/></svg>`;
    case 'coin':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><circle cx="12" cy="12" r="9" fill="${color}" fill-opacity="0.24" stroke="${color}" stroke-width="1.9"/><circle cx="12" cy="12" r="5" fill="none" stroke="${color}" stroke-width="1.2" stroke-opacity="0.7"/></svg>`;
    case 'ap':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><polygon points="12,2 20,7 17.5,19 12,22 6.5,19 4,7" fill="${color}" fill-opacity="0.26" stroke="${color}" stroke-width="1.7" stroke-linejoin="round"/><polygon points="12,7 15,12 12,17 9,12" fill="${color}"/></svg>`;
    case 'crystal':
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><polygon points="12,2 20,12 12,22 4,12" fill="${color}" fill-opacity="0.3" stroke="${color}" stroke-width="1.8" stroke-linejoin="round"/><polygon points="12,6 15.5,12 12,18 8.5,12" fill="#ffffff" fill-opacity="0.35"/></svg>`;
    case 'sword':
    default:
      return `<svg viewBox="0 0 24 24" width="${s}" height="${s}" aria-hidden="true"><path d="M19.5 4.5L14 5.5L6.5 13L11 17.5L18.5 10L19.5 4.5Z" fill="${color}" fill-opacity="0.3" stroke="${color}" stroke-width="1.7" stroke-linejoin="round"/><path d="M5 19L8.5 15.5M6.5 11.5L12.5 17.5" stroke="${color}" stroke-width="1.9" stroke-linecap="round"/></svg>`;
  }
}

function renderAuraIconTile({ name, iconUrl = '', cd = '', pct = 65, stacks = 0, color = '#4ade80', vectorKind = 'arrowUp', isDebuff = false }) {
  const safeIcon = (iconUrl && (iconUrl.startsWith('/') || iconUrl.startsWith('https://') || iconUrl.startsWith('http://'))) ? iconUrl : '';
  const borderCol = isDebuff ? `${color}cc` : `${color}bb`;
  const bgTint = isDebuff ? 'rgba(69,10,10,0.72)' : 'rgba(6,28,22,0.72)';
  return `
    <div title="${esc(name)}" style="position:relative;width:38px;height:38px;border-radius:7px;border:1.5px solid ${borderCol};background:${bgTint};box-shadow:0 0 10px ${color}33, inset 0 0 8px ${color}22;display:grid;place-items:center;overflow:hidden;flex-shrink:0;">
      ${safeIcon
        ? `<img src="${esc(safeIcon)}" alt="${esc(name)}" style="width:100%;height:100%;object-fit:cover;opacity:0.86;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" /><span style="display:none;place-items:center;width:100%;height:100%;">${renderSkillVectorSvg(vectorKind, color, 20)}</span>`
        : renderSkillVectorSvg(vectorKind, color, 20)}
      <div style="position:absolute;inset:0;background:linear-gradient(180deg,rgba(2,6,23,0.18),rgba(2,6,23,0.68));pointer-events:none;"></div>
      <span class="mono" style="position:relative;z-index:2;font-size:${fsPx(10)};font-weight:900;color:#ffffff;text-shadow:0 1px 4px #000;">${esc(cd)}</span>
      ${Number(stacks) > 1 ? `
        <span class="mono" style="position:absolute;top:1px;right:2px;z-index:3;padding:0 3px;border-radius:3px;background:rgba(15,23,42,0.92);border:1px solid rgba(250,204,21,0.7);color:#fde047;font-size:${fsPx(8)};font-weight:900;line-height:1.25;">×${Number(stacks)}</span>
      ` : ''}
      <div style="position:absolute;left:0;right:0;bottom:0;height:3.5px;background:rgba(0,0,0,0.55);z-index:2;">
        <div style="height:100%;width:${clamp(Number(pct) || 50, 8, 100)}%;background:${color};"></div>
      </div>
    </div>`;
}

function renderWidgetBody(w, def, s, preset, ctx) {
  const t = ctx.t || ((de) => de);
  const ov = s.overlay || {};
  const { me, profile, snap, tel, pvp, timers, checklists, pingMs } = getMergedLiveContext(ctx);
  const meName = me.name || tel.selfName || 'Player';
  const meClass = me.className || profile.className || tel.selfClassName || 'Gladiator';
  const meLvl = profile.level || 45;
  const meLegion = (profile.legion || me.legion || 'LEGION').slice(0, 6).toUpperCase();
  const meSrv = (me.serverName || profile.server || 'EU').slice(0, 3).toUpperCase();
  const meCp = Number(profile.combatPower || me.combatPower || 0);
  const meGs = Number(profile.itemLevel || 0);
  const accent = preset.accent || s.accentColor || '#818cf8';
  const maxItems = Math.max(1, Math.min(12, Number(w.maxItems) || 5));
  const compact = Boolean(w.compactMode);
  const pad = compact ? '4px 7px' : '7px 10px';

  switch (w.id) {
    // ===================== COMBAT (10) =====================
    case 'action-bars': {
      const showKeybinds = getOpt(w, 'showKeybinds', true);
      const showCooldowns = getOpt(w, 'showCooldowns', true);
      const liveCd = Array.isArray(tel.actionBarCooldowns) ? tel.actionBarCooldowns : [];
      const liveCasts = Array.isArray(tel.recentSkillCasts) ? tel.recentSkillCasts.filter((c) => c.isSelf) : [];
      const profileSkills = Array.isArray(profile.skills) ? profile.skills.filter((sk) => sk.equipped) : [];
      const keys = ['1', '2', '3', '4', '5', 'Q', 'E', 'R', 'F', 'T'];
      const vectorKinds = ['sword', 'burst', 'flame', 'bolt', 'crystal', 'shield', 'arrowUp', 'burst', 'sword', 'coin'];
      const slotColors = ['#60a5fa', '#f97316', '#ef4444', '#38bdf8', '#c084fc', '#4ade80', '#2dd4bf', '#facc15', '#f472b6', '#fbbf24'];
      const slots = keys.map((k, i) => {
        const cdObj = liveCd[i];
        const sk = profileSkills[i];
        const cast = liveCasts[i];
        const name = cdObj?.skillName || cast?.skillName || sk?.name || ['Cleave', 'Ferocious', 'Body Smash', 'Zikel Wave', 'Aether Surge', 'Parry', 'Dash', 'Burst', 'Stigma', 'Elixir'][i];
        const rawIcon = String(cdObj?.iconUrl || cast?.skillIconUrl || sk?.iconUrl || '').trim();
        const icon = (rawIcon.startsWith('/') || rawIcon.startsWith('https://') || rawIcon.startsWith('http://')) ? rawIcon : '';
        const rem = cdObj ? Number(cdObj.remainingSeconds || 0) : (i === 2 ? 4.2 : i === 6 ? 11 : i === 7 ? 28 : 0);
        const tot = cdObj ? Math.max(rem, Number(cdObj.totalSeconds || 15)) : (i === 2 ? 12 : i === 6 ? 20 : i === 7 ? 45 : 10);
        const sweepPct = rem > 0.1 ? clamp(Math.round((rem / Math.max(1, tot)) * 100), 12, 95) : 0;
        const cd = rem > 0.1 ? `${rem >= 10 ? Math.round(rem) : rem.toFixed(1)}s` : '';
        return {
          k: cdObj?.hotkey || k,
          name,
          icon,
          cd,
          sweepPct,
          vec: vectorKinds[i % vectorKinds.length],
          col: slotColors[i % slotColors.length],
          active: cdObj ? Boolean(cdObj.isReady) : (i === 0 || i === 4)
        };
      });
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;flex-wrap:wrap;align-items:center;align-content:center;justify-content:center;gap:6px;height:100%;">
          ${slots.map((sl) => `
            <div title="${esc(sl.name)}" style="position:relative;width:44px;height:44px;border-radius:8px;border:1.5px solid ${sl.active ? '#facc15' : sl.cd ? 'rgba(248,113,113,0.62)' : 'rgba(148,163,184,0.34)'};background:radial-gradient(circle at 30% 25%, ${sl.col}24, rgba(9,13,24,0.95));box-shadow:${sl.active ? '0 0 10px rgba(250,204,21,0.36), inset 0 0 8px rgba(250,204,21,0.18)' : 'inset 0 1px 0 rgba(255,255,255,0.1)'};display:grid;place-items:center;overflow:hidden;flex-shrink:0;">
              ${sl.icon
                ? `<img src="${esc(sl.icon)}" alt="${esc(sl.name)}" style="width:100%;height:100%;object-fit:cover;opacity:${sl.cd ? '0.42' : '0.96'};" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" /><span style="display:none;place-items:center;width:100%;height:100%;">${renderSkillVectorSvg(sl.vec, sl.col, 22)}</span>`
                : renderSkillVectorSvg(sl.vec, sl.cd ? '#64748b' : sl.col, 22)}
              ${showCooldowns && sl.cd ? `
                <div style="position:absolute;left:0;right:0;bottom:0;height:${sl.sweepPct}%;background:rgba(2,6,23,0.76);border-top:1.5px solid rgba(248,113,113,0.85);pointer-events:none;"></div>
                <span class="mono" style="position:absolute;inset:0;display:grid;place-items:center;color:#fef2f2;font-size:${fsPx(11.5)};font-weight:900;text-shadow:0 1px 5px #000;">${sl.cd}</span>
              ` : ''}
              ${showKeybinds ? `<span class="mono" style="position:absolute;top:2px;left:2px;padding:0 3px;border-radius:3px;background:rgba(2,6,23,0.86);border:1px solid rgba(255,255,255,0.22);font-size:${fsPx(8)};font-weight:800;color:#e2e8f0;line-height:1.25;">${sl.k}</span>` : ''}
            </div>`).join('')}
        </div>`;
    }

    case 'class-stacks': {
      const stk = Array.isArray(tel.classStacks) && tel.classStacks.length > 0 ? tel.classStacks[0] : null;
      const buffs = Array.isArray(tel.activeBuffs) ? tel.activeBuffs.filter((b) => b.isSelfTarget) : [];
      const primary = buffs[0];
      const stacks = stk?.stacks ?? primary?.stacks ?? 4;
      const maxStacks = Math.max(1, Math.min(8, stk?.maxStacks ?? 5));
      const label = stk?.name || primary?.skillName || `${meClass} Aether`;
      const remPct = stk?.remainingSeconds && stk?.totalSeconds
        ? clamp(Math.round((Number(stk.remainingSeconds) / Number(stk.totalSeconds)) * 100), 5, 100)
        : 76;
      return `
        <div class="ql-widget-body" style="padding:${pad};justify-content:center;gap:4px;height:100%;">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(10.5)};">
            <span style="display:flex;align-items:center;gap:5px;min-width:0;font-weight:700;color:#e2e8f0;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${renderClassImg(meClass, 15)} <span style="overflow:hidden;text-overflow:ellipsis;">${esc(label)}</span></span>
            <span class="mono" style="color:${accent};font-weight:900;flex-shrink:0;">${stacks}/${maxStacks}</span>
          </div>
          <div style="display:flex;align-items:center;justify-content:center;gap:5px;">
            ${Array.from({ length: maxStacks }, (_, i) => renderCrystalPipSvg(i < stacks, accent, 20, 22)).join('')}
          </div>
          <div style="height:3.5px;border-radius:99px;background:rgba(255,255,255,0.1);overflow:hidden;">
            <div style="width:${remPct}%;height:100%;background:linear-gradient(90deg,${accent},#38bdf8);"></div>
          </div>
        </div>`;
    }

    case 'damage-meter': {
      const showHps = getOpt(w, 'showHps', Boolean(ov.showHpsColumn));
      const showCrit = getOpt(w, 'showCrit', ov.showCritColumn !== false);
      const showMulti = getOpt(w, 'showMultiHit', true);
      const showTotal = getOpt(w, 'showTotal', Boolean(ov.showTotalColumn));
      const showBossBar = getOpt(w, 'showBossBar', true);
      const barStyle = getOpt(w, 'barStyle', ov.barStyle || 'gradient');

      const extMap = new Map((tel.combatantsExtended || []).map((c) => [c.name, c]));
      const liveRows = Array.isArray(snap.combatants) && snap.combatants.length > 0 ? snap.combatants : [
        { name: meName, className: meClass, isSelf: true, dps: 28420, hps: 340, totalDamage: 3921960, critPercent: 48.2 },
        { name: 'Lyraen', className: 'Sorcerer', isSelf: false, dps: 25180, hps: 0, totalDamage: 3474840, critPercent: 44.5 },
        { name: 'Vexx', className: 'Assassin', isSelf: false, dps: 22950, hps: 0, totalDamage: 3167100, critPercent: 54.8 },
        { name: 'Kaelor', className: 'Templar', isSelf: false, dps: 12190, hps: 1850, totalDamage: 1682220, critPercent: 31.0 },
        { name: 'Aurelia', className: 'Cleric', isSelf: false, dps: 6820, hps: 18420, totalDamage: 941160, critPercent: 22.4 }
      ];
      const rows = liveRows.slice(0, maxItems);
      const top = Math.max(1, ...rows.map((r) => Number(r.dps) || 0));
      const encName = snap.encounterName && snap.encounterName !== 'Bereit' && snap.encounterName !== 'Ready'
        ? snap.encounterName
        : 'Abyssal Forge: Ludra';
      const dur = fmtDur(ctx, snap.durationSeconds || 138);
      const partyDps = fmtNum(ctx, snap.partyDps || rows.reduce((a, b) => a + (Number(b.dps) || 0), 0));
      const bossPct = Number.isFinite(Number(snap.bossHpPercent)) ? Number(snap.bossHpPercent) : 62.4;

      return `
        ${renderWidgetHeader(w, def, `${renderClassImg(meClass, 16)} <span style="overflow:hidden;text-overflow:ellipsis;">${esc(encName)}</span>`, `${dur}<span class="ql-sec-badge"> · ${partyDps}</span>`, '#f8fafc')}
        ${showBossBar ? `<div class="ql-short-hide" style="height:3px;background:rgba(255,255,255,0.08);flex-shrink:0;"><div style="height:100%;width:${clamp(bossPct, 0, 100)}%;background:linear-gradient(90deg,#ef4444,#f59e0b);"></div></div>` : ''}
        <div class="ql-widget-body ql-row-list" style="padding:${compact ? '4px 5px' : '6px 7px'};gap:${compact ? '3px' : '4px'};">
          ${rows.map((c, idx) => {
            const col = s.classColors?.[c.className] || DEFAULT_CLASS_COLORS[c.className] || accent;
            const pct = Math.max(10, Math.round(((Number(c.dps) || 0) / top) * 100));
            const ext = extMap.get(c.name);
            const mh = ext?.multihitPercent ?? Math.round((Number(c.critPercent) || 32) * 0.72);
            const barBg = barStyle === 'solid'
              ? `${col}55`
              : barStyle === 'minimal'
                ? 'transparent'
                : `linear-gradient(90deg,${col}78,${col}18)`;
            return `
              <div data-ql-row-item style="position:relative;border-radius:5px;overflow:hidden;background:rgba(255,255,255,0.04);border:1px solid ${c.isSelf ? 'rgba(255,255,255,0.32)' : 'rgba(255,255,255,0.06)'};flex-shrink:0;">
                <div style="position:absolute;inset:0 auto 0 0;width:${pct}%;background:${barBg};pointer-events:none;"></div>
                ${barStyle === 'minimal' ? `<div style="position:absolute;left:0;bottom:0;height:2px;width:${pct}%;background:${col};"></div>` : ''}
                <div class="ql-dmg-row-inner" style="position:relative;z-index:1;display:flex;align-items:center;justify-content:space-between;padding:${compact ? '3px 6px' : '4px 7px'};font-size:${fsPx(11)};gap:6px;min-width:0;">
                  <div style="display:flex;align-items:center;gap:5px;min-width:0;flex:1;">
                    <span class="mono ql-xs-hide" style="font-size:${fsPx(10)};color:#94a3b8;width:12px;flex-shrink:0;">${idx + 1}</span>
                    ${renderClassImg(c.className, 16)}
                    <span style="${c.isSelf ? 'font-weight:700;color:#fff;' : 'color:#e2e8f0;'}white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(c.name)}</span>
                  </div>
                  <div class="mono" style="display:flex;align-items:center;gap:5px;font-size:${fsPx(10.5)};flex-shrink:0;white-space:nowrap;">
                    <strong style="color:#f8fafc;">${fmtNum(ctx, c.dps)}</strong>
                    ${showTotal ? `<span class="ql-sec-col" style="color:#94a3b8;">${fmtNum(ctx, c.totalDamage || 0)}</span>` : ''}
                    ${showCrit ? `<span class="ql-sec-col" style="color:#fbbf24;">${Math.round(Number(c.critPercent) || 0)}%</span>` : ''}
                    ${showMulti ? `<span class="ql-sec-col" style="color:#38bdf8;">×${Math.round(mh)}%</span>` : ''}
                    ${showHps && Number(c.hps) > 0 ? `<span class="ql-sec-col" style="color:#4ade80;">+${fmtNum(ctx, c.hps)}</span>` : ''}
                  </div>
                </div>
              </div>`;
          }).join('')}
        </div>`;
    }

    case 'damage-numbers': {
      const critOnly = getOpt(w, 'critOnly', false);
      const showSkill = getOpt(w, 'showSkillName', true);
      const showMulti = getOpt(w, 'showMultiHit', true);
      const dmgNums = Array.isArray(tel.recentDamageNumbers)
        ? tel.recentDamageNumbers.filter((n) => !n.isHeal && (!critOnly || n.isCrit)).slice(0, 3)
        : [];
      const evts = (snap.recentEvents || []).filter((e) => e.type === 'damage' && (!critOnly || e.isCrit)).slice(0, 3);
      const hits = dmgNums.length > 0
        ? dmgNums.map((n) => ({
            amt: fmtNum(ctx, n.amount),
            crit: Boolean(n.isCrit),
            skill: n.skill || 'Hit',
            tag: n.isCrit && n.isDouble ? 'Crit Double Hit' : n.isCrit ? 'Crit' : n.isMulti ? 'Multi-Hit' : ''
          }))
        : evts.length > 0
          ? evts.map((e) => ({ amt: fmtNum(ctx, e.amount), crit: e.isCrit, skill: e.skill || 'Hit', tag: e.isCrit ? 'Crit Double Hit' : 'Multi-Hit' }))
          : [
              { amt: '74.2K', crit: true, skill: 'Cleave of Zikel', tag: 'Crit Double Hit' },
              { amt: '28.6K', crit: true, skill: 'Aether Meteor', tag: 'Crit Back' },
              { amt: '14.9K', crit: false, skill: 'Ferocious Strike', tag: 'Multi ×2' }
            ];
      return `
        <div class="ql-widget-body" style="padding:${pad};align-items:center;justify-content:center;gap:4px;height:100%;">
          ${hits.map((h, i) => `
            <div class="${i === 2 ? 'ql-short-hide' : ''}" style="text-align:center;line-height:1.15;max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">
              <span class="mono" style="font-size:${fsPx(i === 0 ? 19 : i === 1 ? 14.5 : 12)};font-weight:900;color:${h.crit ? '#fbbf24' : '#38bdf8'};text-shadow:0 0 12px ${h.crit ? 'rgba(251,191,36,0.55)' : 'rgba(56,189,248,0.45)'};">
                ${esc(h.amt)}
              </span>
              ${showMulti && h.tag ? `<span class="ql-xs-hide" style="font-size:${fsPx(9.5)};font-weight:800;color:${h.crit ? '#fde68a' : '#7dd3fc'};margin-left:4px;">${esc(h.tag)}</span>` : ''}
              ${showSkill && i === 0 ? `<div class="ql-short-hide" style="font-size:${fsPx(9.5)};color:#cbd5e1;overflow:hidden;text-overflow:ellipsis;">${esc(h.skill)}</div>` : ''}
            </div>`).join('')}
        </div>`;
    }

    case 'damage-taken': {
      const recap = Array.isArray(tel.damageTakenRecap) && tel.damageTakenRecap.length > 0
        ? tel.damageTakenRecap
        : [
            { sourceName: 'Ludra the Forgemaster', skillName: 'Abyssal Cleave', amount: 18420, isCrit: true },
            { sourceName: 'Ludra the Forgemaster', skillName: 'Molten Slam', amount: 11290, isCrit: false },
            { sourceName: 'Shadowfang', skillName: 'Ambush', amount: 8940, isCrit: true }
          ];
      const grouped = recap.slice(0, maxItems);
      const total = grouped.reduce((a, b) => a + Number(b.amount || 0), 0) || 1;
      return `
        ${renderWidgetHeader(w, def, `🛡 <span style="overflow:hidden;text-overflow:ellipsis;">${t('Erlittener Schaden', 'Damage Taken')}</span>`, `-${fmtNum(ctx, total)}`, '#f87171')}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:5px;">
          ${grouped.map((r) => {
            const pct = Math.max(12, Math.round((Number(r.amount || 0) / total) * 100));
            return `
              <div data-ql-row-item style="position:relative;border-radius:4px;overflow:hidden;background:rgba(239,68,68,0.08);border:1px solid rgba(239,68,68,0.22);flex-shrink:0;">
                <div style="position:absolute;inset:0 auto 0 0;width:${pct}%;background:linear-gradient(90deg,rgba(239,68,68,0.45),rgba(239,68,68,0.08));"></div>
                <div style="position:relative;z-index:1;display:flex;justify-content:space-between;padding:3px 7px;font-size:${fsPx(10.5)};gap:6px;">
                  <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(r.skillName || r.sourceName)}</span>
                  <span class="mono" style="color:#fca5a5;font-weight:800;flex-shrink:0;">-${fmtNum(ctx, r.amount)}${r.isCrit ? ' ★' : ''}</span>
                </div>
              </div>`;
          }).join('')}
        </div>`;
    }

    case 'death-recap': {
      const srcRecap = Array.isArray(tel.deathRecap) && tel.deathRecap.length > 0
        ? tel.deathRecap
        : (Array.isArray(tel.damageTakenRecap) && tel.damageTakenRecap.length > 0 ? tel.damageTakenRecap : null);
      const recap = srcRecap
        ? srcRecap.slice(0, maxItems)
        : [
            { timestamp: '-0.2s', sourceName: 'Ludra', skillName: 'Execution Cleave', amount: 24820, isCrit: true },
            { timestamp: '-1.4s', sourceName: 'Ludra', skillName: 'Abyssal Burn (DoT)', amount: 6410, isCrit: false },
            { timestamp: '-2.8s', sourceName: 'Ludra', skillName: 'Molten Shockwave', amount: 14190, isCrit: false },
            { timestamp: '-4.1s', sourceName: 'Forge Add', skillName: 'Searing Bolt', amount: 5280, isCrit: false }
          ];
      return `
        ${renderWidgetHeader(w, def, `💀 <span style="overflow:hidden;text-overflow:ellipsis;">${t('Todes-Rückblick', 'Death Recap')}</span>`, `${recap.length} ${t('Treffer', 'hits')}`, '#f87171', true)}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:4px;font-size:${fsPx(10.5)};">
          ${recap.map((r, idx) => `
            <div data-ql-row-item style="display:flex;justify-content:space-between;align-items:center;gap:6px;padding:3px 6px;border-radius:4px;background:${idx === 0 ? 'rgba(239,68,68,0.22)' : 'rgba(255,255,255,0.03)'};border-left:2.5px solid ${idx === 0 ? '#ef4444' : '#f97316'};flex-shrink:0;">
              <span class="mono ql-sec-col" style="font-size:${fsPx(9.5)};color:#94a3b8;width:36px;flex-shrink:0;">${esc(r.timestamp || `-${idx + 1}s`)}</span>
              <span style="flex:1;min-width:0;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;"><strong>${esc(r.skillName)}</strong> <span class="ql-sec-badge" style="color:#94a3b8;font-size:${fsPx(9.5)};">(${esc(r.sourceName)})</span></span>
              <span class="mono" style="color:#fca5a5;font-weight:800;flex-shrink:0;">-${fmtNum(ctx, r.amount)}</span>
            </div>`).join('')}
        </div>`;
    }

    case 'loss-of-control': {
      const flash = getOpt(w, 'flashAlert', true);
      const newLoc = Array.isArray(tel.lossOfControl) && tel.lossOfControl.length > 0 ? tel.lossOfControl[0] : null;
      const locs = Array.isArray(tel.lossOfControlEffects) ? tel.lossOfControlEffects : [];
      const cur = locs[0];
      const ccName = newLoc?.name || cur?.skillName || 'Stunned';
      const secLeft = newLoc?.remainingSeconds !== undefined
        ? Number(newLoc.remainingSeconds).toFixed(1)
        : (cur?.durationMs ? (cur.durationMs / 1000).toFixed(1) : '1.8');
      const pct = newLoc?.totalSeconds > 0
        ? clamp(Math.round((Number(newLoc.remainingSeconds) / Number(newLoc.totalSeconds)) * 100), 10, 100)
        : (cur?.durationMs ? clamp(Math.round((cur.durationMs / 3000) * 100), 15, 100) : 62);
      return `
        <div class="ql-widget-body ${flash ? 'ov-cc-flash' : ''}" style="padding:${pad};flex-direction:row;align-items:center;gap:9px;height:100%;background:linear-gradient(90deg,rgba(185,28,28,0.42),rgba(127,29,29,0.22) 60%,rgba(15,23,42,0.55));">
          <div class="ql-xs-hide" style="width:32px;height:32px;border-radius:8px;background:rgba(239,68,68,0.24);border:1.5px solid rgba(248,113,113,0.75);box-shadow:0 0 12px rgba(239,68,68,0.45);display:grid;place-items:center;font-size:${fsPx(15)};flex-shrink:0;">⛓</div>
          <div style="flex:1;min-width:0;display:flex;flex-direction:column;gap:4px;">
            <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(12)};">
              <strong style="color:#fecaca;letter-spacing:0.06em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(ccName.toUpperCase())}</strong>
              <span class="mono" style="color:#fde047;font-weight:900;font-size:${fsPx(13.5)};text-shadow:0 0 8px rgba(250,204,21,0.5);flex-shrink:0;">${secLeft}s</span>
            </div>
            <div style="height:6px;border-radius:99px;background:rgba(0,0,0,0.42);border:1px solid rgba(248,113,113,0.35);overflow:hidden;">
              <div style="width:${pct}%;height:100%;background:linear-gradient(90deg,#ef4444,#f97316,#facc15);box-shadow:0 0 8px rgba(239,68,68,0.65);"></div>
            </div>
          </div>
        </div>`;
    }

    case 'pvp-hud': {
      const showApHr = getOpt(w, 'showApPerHour', true);
      const sess = pvp.activeAbyssSession;
      const arena = pvp.activeArenaMatch;
      const kills = Number(sess?.kills ?? pvp.stats?.totalAbyssKills ?? 0);
      const deaths = Number(sess?.deaths ?? pvp.stats?.totalAbyssDeaths ?? 0);
      const ap = Number(sess?.abyssPointsGained ?? pvp.stats?.totalAbyssPoints ?? 0);
      const enemySrv = pvp.detectedOpponentServerName || pvp.detectedOpponentServer || sess?.opponentServer || '';
      const zone = arena
        ? `Arena vs ${arena.opponentName || t('Gegner', 'Opponent')}`
        : enemySrv
          ? `Abyss ⚔ ${enemySrv}`
          : (sess?.zone || 'Reshanta (Abyss)');
      const durSec = sess?.startedUtc ? Math.max(1, Math.floor((Date.now() - new Date(sess.startedUtc).getTime()) / 1000)) : 0;
      const apHr = durSec >= 30 ? Math.round((ap / durSec) * 3600) : 0;
      return `
        ${renderWidgetHeader(w, def, `⚔ <span style="overflow:hidden;text-overflow:ellipsis;">${esc(zone)}</span>`, sess ? `● LIVE ${fmtDur(ctx, durSec)}` : t('Standby', 'Standby'), '#f87171', true)}
        <div class="ql-widget-body ql-pvp-grid" style="padding:${pad};display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:6px;align-items:center;">
          <div style="text-align:center;background:rgba(255,255,255,0.04);border-radius:6px;padding:5px 4px;min-width:0;">
            <div style="font-size:${fsPx(9)};color:#94a3b8;">K / D</div>
            <div class="mono" style="font-size:${fsPx(13)};font-weight:800;"><span style="color:#4ade80;">${kills}</span>/<span style="color:#f87171;">${deaths}</span></div>
          </div>
          <div style="text-align:center;background:rgba(255,255,255,0.04);border-radius:6px;padding:5px 4px;min-width:0;">
            <div style="font-size:${fsPx(9)};color:#94a3b8;">AP</div>
            <div class="mono" style="font-size:${fsPx(12.5)};font-weight:800;color:#f59e0b;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">+${fmtNum(ctx, ap)}</div>
          </div>
          <div class="ql-sec-col" style="text-align:center;background:rgba(255,255,255,0.04);border-radius:6px;padding:5px 4px;min-width:0;">
            <div style="font-size:${fsPx(9)};color:#94a3b8;">${showApHr ? 'AP/h' : 'K/D'}</div>
            <div class="mono" style="font-size:${fsPx(12)};font-weight:800;color:#38bdf8;">${showApHr ? fmtNum(ctx, apHr) : (deaths > 0 ? (kills / deaths).toFixed(2) : kills.toFixed(1))}</div>
          </div>
        </div>`;
    }

    case 'skill-popups': {
      const pop = Array.isArray(tel.skillPopups) && tel.skillPopups.length > 0 ? tel.skillPopups[0] : null;
      const cast = (tel.recentSkillCasts || []).find((c) => c.isSelf);
      const skill = pop?.skillName || cast?.skillName || 'Theostone Proc · Aether Surge';
      const tag = pop?.tag || 'PROC READY';
      const rightVal = pop?.amount > 0 ? fmtNum(ctx, pop.amount) : '+18% ATK';
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;align-items:center;gap:9px;height:100%;background:linear-gradient(90deg,rgba(245,158,11,0.18),transparent);">
          <div class="ql-xs-hide" style="width:34px;height:34px;border-radius:8px;border:1.5px solid #facc15;background:rgba(250,204,21,0.16);display:grid;place-items:center;font-size:${fsPx(16)};flex-shrink:0;">✨</div>
          <div style="min-width:0;flex:1;">
            <div style="font-size:${fsPx(9.5)};font-weight:800;color:#facc15;letter-spacing:0.06em;">${esc(tag)}</div>
            <div style="font-size:${fsPx(12)};font-weight:800;color:#fff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(skill)}</div>
          </div>
          <span class="mono ql-sec-badge" style="font-size:${fsPx(11)};color:#4ade80;font-weight:800;flex-shrink:0;">${esc(rightVal)}</span>
        </div>`;
    }

    case 'training-dummy': {
      const showPeak = getOpt(w, 'showPeakDps', true);
      const bench = getOpt(w, 'benchmarkDps', 30000);
      const td = tel.trainingDummy?.isActive ? tel.trainingDummy : null;
      const dummy = td || (tel.targets || []).find((tg) => tg.isDummy);
      const selfC = (snap.combatants || []).find((c) => c.isSelf);
      const dps = dummy?.dps || selfC?.dps || 31450;
      const dur = fmtDur(ctx, dummy?.durationSeconds || snap.durationSeconds || 120);
      const critPct = Math.round(Number(td?.critPercent ?? selfC?.critPercent ?? 49));
      const deltaPct = bench > 0 ? Math.round(((dps - bench) / bench) * 100) : 0;
      return `
        ${renderWidgetHeader(w, def, `🎯 <span style="overflow:hidden;text-overflow:ellipsis;">${esc(td?.targetName || t('Trainingspuppe', 'Training Dummy'))}</span>`, dur, '#38bdf8')}
        <div class="ql-widget-body" style="padding:${pad};justify-content:center;gap:4px;">
          <div style="display:flex;justify-content:space-between;align-items:baseline;gap:6px;">
            <span class="mono" style="font-size:${fsPx(19)};font-weight:900;color:#fff;white-space:nowrap;">${fmtNum(ctx, dps)} <span style="font-size:${fsPx(10)};color:#94a3b8;">DPS</span></span>
            <span class="mono" style="font-size:${fsPx(11)};font-weight:800;color:${deltaPct >= 0 ? '#4ade80' : '#f87171'};flex-shrink:0;">${deltaPct >= 0 ? `+${deltaPct}%` : `${deltaPct}%`}</span>
          </div>
          <div class="mono ql-short-hide" style="display:flex;justify-content:space-between;font-size:${fsPx(10)};color:#94a3b8;">
            <span>${showPeak ? `Peak ${fmtNum(ctx, Math.round(dps * 1.34))}` : `Bench ${fmtNum(ctx, bench)}`}</span>
            <span class="ql-sec-badge">Crit ${critPct}%</span>
          </div>
        </div>`;
    }

    // ===================== HEALTH AND PARTY (11) =====================
    case 'boss-health': {
      const showPhases = getOpt(w, 'showPhaseMarkers', true);
      const showExact = getOpt(w, 'showExactHp', true);
      const pct = Number.isFinite(Number(snap.bossHpPercent)) && snap.active ? Number(snap.bossHpPercent) : 64.2;
      const curHp = snap.bossCurrentHp || 46224000;
      const maxHp = snap.bossMaxHp || 72000000;
      const bossName = snap.encounterName && snap.encounterName !== 'Bereit' && snap.encounterName !== 'Ready'
        ? snap.encounterName
        : 'Abyssal Forge: Ludra';
      return `
        <div class="ql-widget-body ql-bar-strip" style="padding:${pad};justify-content:center;gap:5px;height:100%;">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(12)};min-width:0;">
            <strong style="color:#fff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">👹 ${esc(bossName)}</strong>
            <span class="mono" style="font-weight:800;color:#fca5a5;flex-shrink:0;white-space:nowrap;">${showExact ? `<span class="ql-sec-col">${fmtNum(ctx, curHp)} / ${fmtNum(ctx, maxHp)} · </span>` : ''}${pct.toFixed(1)}%</span>
          </div>
          <div style="position:relative;height:13px;border-radius:6px;background:rgba(255,255,255,0.1);overflow:hidden;border:1px solid rgba(239,68,68,0.45);">
            <div style="width:${clamp(pct, 0, 100)}%;height:100%;background:linear-gradient(90deg,#b91c1c,#ef4444,#f59e0b);"></div>
            ${showPhases ? `
              <div style="position:absolute;top:0;bottom:0;left:25%;width:1.5px;background:rgba(255,255,255,0.45);"></div>
              <div style="position:absolute;top:0;bottom:0;left:50%;width:1.5px;background:rgba(255,255,255,0.45);"></div>
              <div style="position:absolute;top:0;bottom:0;left:75%;width:1.5px;background:rgba(255,255,255,0.45);"></div>` : ''}
          </div>
        </div>`;
    }

    case 'buffs': {
      const liveBuffs = (Array.isArray(tel.buffs) && tel.buffs.length > 0
        ? tel.buffs
        : (tel.activeBuffs || []).filter((b) => b.isSelf || b.isSelfTarget)
      ).slice(0, maxItems);
      const list = liveBuffs.length > 0
        ? liveBuffs.map((b, i) => {
            const remS = Number(b.remainingSeconds || 0) > 0 ? Number(b.remainingSeconds) : Math.max(1, (b.durationMs || 12000) / 1000);
            const totS = Math.max(remS, Number(b.durationSeconds || b.totalSeconds || (b.durationMs ? b.durationMs / 1000 : 30)));
            return {
              name: b.name || b.skillName || 'Buff',
              iconUrl: b.iconUrl || b.skillIconUrl || '',
              cd: `${remS >= 10 ? Math.round(remS) : remS.toFixed(1)}s`,
              pct: clamp(Math.round((remS / Math.max(1, totS)) * 100), 15, 100),
              stacks: Number(b.stacks || 1),
              color: ['#4ade80', '#38bdf8', '#f59e0b', '#a855f7'][i % 4],
              vectorKind: ['arrowUp', 'bolt', 'shield', 'burst'][i % 4]
            };
          })
        : [
            { name: 'Attack Up', cd: '18s', pct: 74, stacks: 3, color: '#f59e0b', vectorKind: 'sword' },
            { name: 'Combat Speed', cd: '11s', pct: 55, stacks: 1, color: '#38bdf8', vectorKind: 'bolt' },
            { name: 'Crit Surge', cd: '24s', pct: 86, stacks: 2, color: '#4ade80', vectorKind: 'arrowUp' },
            { name: 'Aether Barrier', cd: '9s', pct: 42, stacks: 1, color: '#2dd4bf', vectorKind: 'shield' }
          ];
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;flex-wrap:wrap;align-items:center;align-content:center;gap:6px;height:100%;">
          ${list.map((b) => renderAuraIconTile({ ...b, isDebuff: false })).join('')}
        </div>`;
    }

    case 'debuffs': {
      const liveDebuffs = (Array.isArray(tel.debuffs) && tel.debuffs.length > 0
        ? tel.debuffs
        : (tel.activeDebuffs || []).filter((b) => b.isSelf || b.isSelfTarget)
      ).slice(0, maxItems);
      const list = liveDebuffs.length > 0
        ? liveDebuffs.map((b, i) => {
            const remS = Number(b.remainingSeconds || 0) > 0 ? Number(b.remainingSeconds) : Math.max(1, (b.durationMs || 8000) / 1000);
            const totS = Math.max(remS, Number(b.durationSeconds || b.totalSeconds || (b.durationMs ? b.durationMs / 1000 : 15)));
            return {
              name: b.name || b.skillName || 'Debuff',
              iconUrl: b.iconUrl || b.skillIconUrl || '',
              cd: `${remS >= 10 ? Math.round(remS) : remS.toFixed(1)}s`,
              pct: clamp(Math.round((remS / Math.max(1, totS)) * 100), 15, 100),
              stacks: Number(b.stacks || 1),
              color: ['#ef4444', '#fb923c', '#c084fc'][i % 3],
              vectorKind: ['flame', 'skull', 'burst'][i % 3]
            };
          })
        : [
            { name: 'Bleed', cd: '6.2s', pct: 52, stacks: 3, color: '#ef4444', vectorKind: 'flame' },
            { name: 'Weaken', cd: '12s', pct: 78, stacks: 1, color: '#a855f7', vectorKind: 'skull' },
            { name: 'Abyssal Burn', cd: '4.5s', pct: 34, stacks: 2, color: '#fb923c', vectorKind: 'burst' }
          ];
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;flex-wrap:wrap;align-items:center;align-content:center;gap:6px;height:100%;">
          ${list.map((b) => renderAuraIconTile({ ...b, isDebuff: true })).join('')}
        </div>`;
    }

    case 'party-debuffs': {
      const livePartyDebuffs = Array.isArray(tel.partyDebuffs) && tel.partyDebuffs.length > 0
        ? tel.partyDebuffs
        : (tel.activeDebuffs || []).filter((b) => !b.isSelf && !b.isSelfTarget);
      const rows = livePartyDebuffs.length > 0
        ? livePartyDebuffs.slice(0, maxItems).map((b) => {
            const remS = Number(b.remainingSeconds || 0) > 0 ? Number(b.remainingSeconds) : Math.max(1, (b.durationMs || 9000) / 1000);
            return {
              text: `${b.name || b.skillName} (${b.memberName || b.targetName || 'Party'})`,
              cd: `${remS >= 10 ? Math.round(remS) : remS.toFixed(1)}s`,
              urgent: b.dispellable !== false
            };
          })
        : [
            { text: 'Heal Block on 3 members', cd: '8.4s', urgent: true },
            { text: 'Eclipse Curse · Lyraen', cd: '11.2s', urgent: true },
            { text: 'Armor Shatter · Kaelor', cd: '6.0s', urgent: false }
          ];
      return `
        ${renderWidgetHeader(w, def, `🧪 <span style="overflow:hidden;text-overflow:ellipsis;">${t('Gruppen-Debuffs', 'Party Debuffs')}</span>`, `${rows.length} ${t('Dispel', 'dispel')}`, '#fca5a5', true)}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:5px;">
          ${rows.map((r) => `
            <div data-ql-row-item style="display:flex;justify-content:space-between;align-items:center;gap:6px;padding:4px 7px;border-radius:5px;background:${r.urgent ? 'rgba(239,68,68,0.22)' : 'rgba(168,85,247,0.18)'};border:1px solid ${r.urgent ? 'rgba(239,68,68,0.55)' : 'rgba(168,85,247,0.45)'};font-size:${fsPx(10.5)};flex-shrink:0;">
              <span style="color:#fee2e2;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(r.text)}</span>
              <span class="mono" style="color:#fde68a;font-weight:800;flex-shrink:0;">${esc(r.cd)}</span>
            </div>`).join('')}
        </div>`;
    }

    case 'party-frames': {
      const frames = Array.isArray(tel.partyFrames) && tel.partyFrames.length > 0 ? tel.partyFrames : null;
      const members = frames
        ? frames.map((m) => ({ name: m.name, className: m.className || 'Gladiator', hpPct: Math.round(Number(m.hpPercent ?? 100)) }))
        : (tel.partyMembers && tel.partyMembers.length > 0)
          ? tel.partyMembers.map((m, i) => ({ name: m.name, className: m.className || 'Gladiator', hpPct: [96, 84, 72, 100, 61][i % 5] }))
          : [
              { name: meName, className: meClass, hpPct: 96 },
              { name: 'Kaelor', className: 'Templar', hpPct: 88 },
              { name: 'Lyraen', className: 'Sorcerer', hpPct: 74 },
              { name: 'Vexx', className: 'Assassin', hpPct: 62 },
              { name: 'Aurelia', className: 'Cleric', hpPct: 100 }
            ];
      return `
        ${renderWidgetHeader(w, def, `👥 <span style="overflow:hidden;text-overflow:ellipsis;">${t('Gruppe', 'Party Frames')}</span>`, `${members.length}/6`, accent)}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:5px;">
          ${members.slice(0, maxItems).map((m) => {
            const col = s.classColors?.[m.className] || DEFAULT_CLASS_COLORS[m.className] || '#22c55e';
            return `
              <div data-ql-row-item style="display:flex;align-items:center;gap:6px;flex-shrink:0;">
                ${renderClassImg(m.className, 18)}
                <div style="flex:1;min-width:0;">
                  <div style="display:flex;justify-content:space-between;gap:4px;font-size:${fsPx(10.5)};">
                    <strong style="color:#f1f5f9;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(m.name)}</strong>
                    <span class="mono" style="color:${m.hpPct < 70 ? '#fbbf24' : '#4ade80'};flex-shrink:0;">${m.hpPct}%</span>
                  </div>
                  <div style="height:5px;border-radius:99px;background:rgba(255,255,255,0.1);margin-top:2px;overflow:hidden;">
                    <div style="width:${m.hpPct}%;height:100%;background:${col};"></div>
                  </div>
                </div>
              </div>`;
          }).join('')}
        </div>`;
    }

    case 'player-health': {
      const ph = tel.playerHealth?.max > 0 ? tel.playerHealth : null;
      const maxHp = ph?.max || profile.maxHp || 68400;
      const curHp = ph?.current || Math.round(maxHp * 0.91);
      const pct = Math.round(ph?.percent ?? ((curHp / Math.max(1, maxHp)) * 100));
      return `
        <div class="ql-widget-body ql-bar-strip" style="padding:6px 10px;justify-content:center;gap:4px;height:100%;">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(11)};">
            <strong style="color:#bbf7d0;flex-shrink:0;">❤ HP</strong>
            <span class="mono" style="color:#fff;font-weight:800;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${fmtNum(ctx, curHp)}<span class="ql-sec-col"> / ${fmtNum(ctx, maxHp)}</span> (${pct}%)</span>
          </div>
          <div style="height:8px;border-radius:99px;background:rgba(255,255,255,0.12);overflow:hidden;">
            <div style="width:${clamp(pct, 0, 100)}%;height:100%;background:linear-gradient(90deg,#16a34a,#4ade80);"></div>
          </div>
        </div>`;
    }

    case 'player-stamina': {
      const ps = tel.playerStamina?.max > 0 ? tel.playerStamina : null;
      const cur = ps?.current ?? 840;
      const max = ps?.max ?? 1000;
      const pct = Math.round(ps?.percent ?? ((cur / Math.max(1, max)) * 100));
      return `
        <div class="ql-widget-body ql-bar-strip" style="padding:6px 10px;justify-content:center;gap:4px;height:100%;">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(11)};">
            <strong style="color:#fde68a;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">⚡ ${t('Ausdauer / MP', 'Stamina / MP')}</strong>
            <span class="mono" style="color:#fde68a;font-weight:800;flex-shrink:0;white-space:nowrap;">${fmtNum(ctx, cur)}<span class="ql-sec-col"> / ${fmtNum(ctx, max)}</span></span>
          </div>
          <div style="height:8px;border-radius:99px;background:rgba(255,255,255,0.12);overflow:hidden;">
            <div style="width:${clamp(pct, 0, 100)}%;height:100%;background:linear-gradient(90deg,#eab308,#38bdf8);"></div>
          </div>
        </div>`;
    }

    case 'target-buffs': {
      const list = (Array.isArray(tel.targetBuffs) && tel.targetBuffs.length > 0
        ? tel.targetBuffs
        : (tel.activeBuffs || []).filter((b) => !b.isSelf && !b.isSelfTarget)
      ).slice(0, maxItems);
      const items = list.length > 0
        ? list.map((b, i) => {
            const remS = Number(b.remainingSeconds || 0) > 0 ? Number(b.remainingSeconds) : Math.max(1, (b.durationMs || 10000) / 1000);
            const totS = Math.max(remS, Number(b.durationSeconds || b.totalSeconds || (b.durationMs ? b.durationMs / 1000 : 25)));
            return {
              name: b.name || b.skillName || 'Buff',
              iconUrl: b.iconUrl || b.skillIconUrl || '',
              cd: `${remS >= 10 ? Math.round(remS) : remS.toFixed(1)}s`,
              pct: clamp(Math.round((remS / Math.max(1, totS)) * 100), 15, 100),
              stacks: Number(b.stacks || 1),
              color: i % 2 === 0 ? '#38bdf8' : '#facc15',
              vectorKind: i % 2 === 0 ? 'shield' : 'burst'
            };
          })
        : [
            { name: 'Iron Skin', cd: '14s', pct: 64, stacks: 1, color: '#38bdf8', vectorKind: 'shield' },
            { name: 'Enrage', cd: '22s', pct: 82, stacks: 2, color: '#f59e0b', vectorKind: 'burst' }
          ];
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;flex-wrap:wrap;align-items:center;align-content:center;gap:6px;height:100%;">
          ${items.map((it) => renderAuraIconTile({ ...it, isDebuff: false })).join('')}
        </div>`;
    }

    case 'target-debuffs': {
      const list = (Array.isArray(tel.targetDebuffs) && tel.targetDebuffs.length > 0
        ? tel.targetDebuffs
        : (tel.activeDebuffs || []).filter((b) => !b.isSelf && !b.isSelfTarget)
      ).slice(0, maxItems);
      const items = list.length > 0
        ? list.map((b, i) => {
            const remS = Number(b.remainingSeconds || 0) > 0 ? Number(b.remainingSeconds) : Math.max(1, (b.durationMs || 9000) / 1000);
            const totS = Math.max(remS, Number(b.durationSeconds || b.totalSeconds || (b.durationMs ? b.durationMs / 1000 : 16)));
            return {
              name: b.name || b.skillName || 'Debuff',
              iconUrl: b.iconUrl || b.skillIconUrl || '',
              cd: `${remS >= 10 ? Math.round(remS) : remS.toFixed(1)}s`,
              pct: clamp(Math.round((remS / Math.max(1, totS)) * 100), 15, 100),
              stacks: Number(b.stacks || 1),
              color: ['#ef4444', '#fb923c', '#38bdf8'][i % 3],
              vectorKind: ['sword', 'flame', 'skull'][i % 3]
            };
          })
        : [
            { name: 'Armor Break', cd: '9.1s', pct: 68, stacks: 1, color: '#fb923c', vectorKind: 'sword' },
            { name: 'Bleed', cd: '6.4s', pct: 46, stacks: 3, color: '#ef4444', vectorKind: 'flame' },
            { name: 'Frostbite', cd: '11s', pct: 74, stacks: 2, color: '#38bdf8', vectorKind: 'crystal' }
          ];
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;flex-wrap:wrap;align-items:center;align-content:center;gap:6px;height:100%;">
          ${items.map((it) => renderAuraIconTile({ ...it, isDebuff: true })).join('')}
        </div>`;
    }

    case 'target-health': {
      const th = tel.targetHealth?.max > 0 || tel.targetHealth?.maxHp > 0 ? tel.targetHealth : null;
      const tg = (tel.targets || [])[0];
      const tName = th?.name || tg?.targetName || (snap.encounterName && snap.encounterName !== 'Bereit' && snap.encounterName !== 'Ready' ? snap.encounterName : 'Balaur Dreadguard');
      const pct = th && Number.isFinite(Number(th.percent))
        ? clamp(Number(th.percent), 0, 100)
        : (snap.active && Number.isFinite(Number(snap.bossHpPercent)) ? Number(snap.bossHpPercent) : 58.6);
      return `
        <div class="ql-widget-body ql-bar-strip" style="padding:6px 10px;justify-content:center;gap:4px;height:100%;">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(11.5)};">
            <strong style="color:#fda4af;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">🎯 ${esc(tName)}</strong>
            <span class="mono" style="color:#fff;font-weight:800;flex-shrink:0;">${pct.toFixed(1)}%</span>
          </div>
          <div style="height:9px;border-radius:99px;background:rgba(255,255,255,0.12);overflow:hidden;">
            <div style="width:${clamp(pct, 0, 100)}%;height:100%;background:linear-gradient(90deg,#ef4444,#fb7185);"></div>
          </div>
        </div>`;
    }

    case 'target-player': {
      const showCp = getOpt(w, 'showCp', true);
      const showGs = getOpt(w, 'showGs', true);
      const showIcon = getOpt(w, 'showClassIcon', true);
      const tp = tel.targetPlayer;
      const arenaOpp = pvp.activeArenaMatch;
      const tName = tp?.name || arenaOpp?.opponentName || 'AegisVanguard';
      const tClass = tp?.className || arenaOpp?.opponentClass || 'Templar';
      const tCol = s.classColors?.[tClass] || DEFAULT_CLASS_COLORS[tClass] || '#38bdf8';
      const tCp = tp?.combatPower > 0 ? fmtNum(ctx, tp.combatPower) : (tp ? '—' : '3.4M');
      const tGs = tp?.gearScore > 0 ? Number(tp.gearScore).toLocaleString('en-US') : (tp ? '—' : '1,605');
      const tHpPct = Number.isFinite(Number(tp?.hpPercent)) ? clamp(Number(tp.hpPercent), 0, 100) : 78;
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;align-items:center;gap:9px;height:100%;background:linear-gradient(90deg,${tCol}18,transparent 65%);">
          ${showIcon ? `<div style="width:36px;height:36px;border-radius:8px;border:1.5px solid ${tCol}99;background:rgba(7,10,18,0.85);box-shadow:0 0 12px ${tCol}35;display:grid;place-items:center;flex-shrink:0;">${renderClassImg(tClass, 26)}</div>` : ''}
          <div style="flex:1;min-width:0;">
            <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(12)};">
              <strong style="color:#fff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(tName)}</strong>
              <span class="ql-sec-badge" style="padding:1px 6px;border-radius:999px;background:${tCol}22;border:1px solid ${tCol}66;font-size:${fsPx(9.5)};color:${tCol};font-weight:800;flex-shrink:0;">${esc(tClass)}</span>
            </div>
            <div class="mono" style="display:flex;align-items:center;justify-content:space-between;gap:6px;font-size:${fsPx(10)};color:#cbd5e1;margin-top:2px;white-space:nowrap;">
              <span style="overflow:hidden;text-overflow:ellipsis;">${showCp ? `CP <strong style="color:#facc15;">${esc(tCp)}</strong>` : ''}${showGs ? `<span class="ql-sec-col"> · GS <strong style="color:#38bdf8;">${tGs}</strong></span>` : ''}</span>
              <span style="color:#fca5a5;font-weight:800;flex-shrink:0;">${tHpPct}%</span>
            </div>
            <div style="height:5px;border-radius:99px;background:rgba(255,255,255,0.12);margin-top:4px;overflow:hidden;">
              <div style="width:${tHpPct}%;height:100%;background:linear-gradient(90deg,#dc2626,#ef4444,#fb7185);box-shadow:0 0 8px rgba(239,68,68,0.5);"></div>
            </div>
          </div>
        </div>`;
    }

    // ===================== WORLD AND TRAVEL (8) =====================
    case 'timer-popup': {
      const now = new Date();
      const bossTimers = (timers || [])
        .filter((tm) => {
          const cat = String(tm.category || '').toLowerCase();
          return cat.includes('boss') || cat.includes('field');
        })
        .map((tm) => ({ tm, occ: computeNextOccurrence(tm, now) }))
        .sort((a, b) => a.occ.secondsRemaining - b.occ.secondsRemaining);
      const sample = bossTimers[0]?.tm || null;
      const bossTitle = sample?.name || t('Feldboss Spawn-Vorschau', 'Field Boss Spawn Preview');
      const bossZone = [sample?.zone, sample?.serverName || meSrv].filter(Boolean).join(' · ') || t('Drag & Scale im Editor', 'Drag & Scale in Editor');
      const cdText = bossTimers[0]?.occ?.formattedCountdown || '02:45';
      const popScalePct = Math.round(getTimerPopupScale(ov) * 100);
      return `
        <div style="
          width:${TIMER_POPUP_BASE_W}px;
          height:${TIMER_POPUP_BASE_H}px;
          border-radius:11px;
          background:linear-gradient(110deg, rgba(29,11,16,0.96), rgba(7,11,22,0.95));
          border:1.5px solid rgba(239,68,68,0.82);
          box-shadow:0 0 0 1px rgba(251,191,36,0.32) inset, 0 10px 26px rgba(0,0,0,0.62);
          display:flex;
          flex-direction:column;
          overflow:hidden;
        ">
          <div style="flex:1;display:flex;align-items:center;gap:11px;padding:8px 12px;">
            <div style="
              width:44px;height:44px;border-radius:10px;flex-shrink:0;
              background:radial-gradient(circle at 40% 35%, rgba(251,191,36,0.44), rgba(239,68,68,0.16));
              border:1.2px solid rgba(251,191,36,0.72);
              display:grid;place-items:center;font-size:21px;
            ">👹</div>
            <div style="flex:1;min-width:0;display:flex;flex-direction:column;gap:2px;">
              <div style="display:flex;align-items:center;gap:5px;">
                <span class="mono" style="
                  padding:1px 5px;border-radius:4px;
                  background:rgba(239,68,68,0.22);
                  border:1px solid rgba(251,191,36,0.58);
                  color:#fbbf24;font-size:8.5px;font-weight:800;letter-spacing:0.06em;
                ">FIELD BOSS · ${popScalePct}%</span>
              </div>
              <div style="font-size:13.5px;font-weight:800;color:#f8fafc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(bossTitle)}</div>
              <div style="font-size:10px;color:#94a3b8;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(bossZone)}</div>
            </div>
            <div style="display:flex;flex-direction:column;align-items:flex-end;flex-shrink:0;min-width:68px;">
              <div class="mono" style="font-size:18px;font-weight:800;color:#fde047;line-height:1.1;">${esc(cdText)}</div>
              <div class="mono" style="font-size:8.5px;font-weight:700;color:#94a3b8;letter-spacing:0.06em;">${t('SPAWNT IN', 'SPAWN IN')}</div>
            </div>
          </div>
          <div style="height:3px;background:rgba(5,8,18,0.68);">
            <div style="width:68%;height:100%;background:linear-gradient(90deg,#ef4444,#fbbf24);"></div>
          </div>
        </div>`;
    }

    case 'event-alerts': {
      const showProg = getOpt(w, 'showProgress', true);
      const now = new Date();
      const sorted = (timers || [])
        .map((tm) => ({ tm, occ: computeNextOccurrence(tm, now) }))
        .sort((a, b) => (a.occ.isActive !== b.occ.isActive ? (a.occ.isActive ? -1 : 1) : a.occ.secondsRemaining - b.occ.secondsRemaining));
      const next = sorted.find((x) => String(x.tm.category || '').toLowerCase().startsWith('event')) || sorted[0];
      const evName = next ? next.tm.name : 'Shugo Festival';
      const evZone = next?.tm?.zone || next?.tm?.serverName || 'Atreia';
      const isLive = Boolean(next?.occ?.isActive);
      const cd = next ? (isLive ? `LIVE · ${next.occ.formattedCountdown}` : next.occ.formattedCountdown) : '04:55';
      const pct = next ? Math.round(next.occ.progressPercent || 78) : 78;
      return `
        <div class="ql-widget-body" style="padding:${pad};justify-content:center;gap:4px;height:100%;background:linear-gradient(90deg,${isLive ? 'rgba(34,197,94,0.16)' : 'rgba(245,158,11,0.16)'},transparent 70%);">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(10)};">
            <span style="display:inline-flex;align-items:center;gap:5px;color:${isLive ? '#4ade80' : '#fbbf24'};font-weight:800;letter-spacing:0.06em;white-space:nowrap;">
              <span style="width:7px;height:7px;border-radius:50%;background:${isLive ? '#22c55e' : '#f59e0b'};box-shadow:0 0 8px ${isLive ? '#22c55e' : '#f59e0b'};"></span>
              🔔 ${t('EVENT-ALERT', 'EVENT ALERT')}
            </span>
            <span class="mono" style="padding:1px 6px;border-radius:999px;background:rgba(0,0,0,0.42);border:1px solid ${isLive ? 'rgba(74,222,128,0.5)' : 'rgba(251,191,36,0.45)'};color:${isLive ? '#86efac' : '#fde68a'};font-weight:900;font-size:${fsPx(11)};flex-shrink:0;">${esc(cd)}</span>
          </div>
          <div style="display:flex;align-items:baseline;justify-content:space-between;gap:8px;">
            <div style="font-size:${fsPx(12.5)};font-weight:800;color:#fff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(evName)}</div>
            <span class="ql-sec-badge" style="font-size:${fsPx(9.5)};color:#94a3b8;flex-shrink:0;">${esc(evZone)}</span>
          </div>
          ${showProg ? `<div style="height:4.5px;border-radius:99px;background:rgba(255,255,255,0.1);overflow:hidden;"><div style="width:${clamp(pct, 8, 100)}%;height:100%;background:linear-gradient(90deg,#f59e0b,#38bdf8,#4ade80);"></div></div>` : ''}
        </div>`;
    }

    case 'timers': {
      const favOnly = getOpt(w, 'favoritesOnly', Boolean(ov.showFavoriteTimersOnly));
      const showZone = getOpt(w, 'showZone', true);
      const now = new Date();
      const filtered = (timers || [])
        .filter((tm) => (favOnly ? tm.favorite : true))
        .map((tm) => ({ tm, occ: computeNextOccurrence(tm, now) }))
        .sort((a, b) => (a.occ.isActive !== b.occ.isActive ? (a.occ.isActive ? -1 : 1) : a.occ.secondsRemaining - b.occ.secondsRemaining))
        .slice(0, maxItems);
      const list = filtered.length > 0
        ? filtered.map(({ tm, occ }) => ({
            name: tm.name,
            zone: tm.serverName || tm.zone || tm.category || '',
            cd: occ.isActive ? `LIVE · ${occ.formattedCountdown}` : occ.formattedCountdown,
            live: occ.isActive,
            liveSrv: tm.spawnSource === 'live-server',
            fav: Boolean(tm.favorite),
            color: tm.color || '#f59e0b'
          }))
        : [
            { name: 'Watcher Kaira', zone: 'Abyss', cd: '18:15', live: false, liveSrv: false, fav: true, color: '#ef4444' },
            { name: 'Melted Danar', zone: meSrv, cd: '12:50', live: false, liveSrv: true, fav: true, color: '#22c55e' },
            { name: 'Abyss Siege Rift', zone: 'Core', cd: '42:10', live: false, liveSrv: false, fav: false, color: '#818cf8' }
          ];
      return `
        ${renderWidgetHeader(w, def, `⏱ <span style="overflow:hidden;text-overflow:ellipsis;">${t('Boss- & Field-Timer', 'Boss & Field Timers')}</span>`, esc(me.serverName || profile.server || t('Separat', 'Independent')), accent, true)}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:6px;font-size:${fsPx(11)};">
          ${list.map((it) => `
            <div data-ql-row-item style="display:flex;justify-content:space-between;align-items:center;gap:8px;flex-shrink:0;">
              <div style="display:flex;align-items:center;gap:6px;min-width:0;flex:1;">
                <span style="width:7px;height:7px;border-radius:50%;background:${it.liveSrv ? '#22c55e' : it.color};box-shadow:${it.liveSrv ? '0 0 6px #22c55e' : 'none'};flex-shrink:0;"></span>
                <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${it.fav ? '★ ' : ''}${esc(it.name)}${showZone && it.zone ? ` <span class="ql-sec-badge" style="color:${it.liveSrv ? '#4ade80' : '#64748b'};font-size:${fsPx(9.5)};">· ${esc(it.zone)}</span>` : ''}</span>
              </div>
              <span class="mono" style="font-weight:800;color:${it.live ? '#4ade80' : '#f8fafc'};flex-shrink:0;">${esc(it.cd)}</span>
            </div>`).join('')}
        </div>`;
    }

    case 'flight-time': {
      const fCur = Number(tel.flightTimeSeconds || 102);
      const fMax = Math.max(1, Number(tel.flightTimeMaxSeconds || 120));
      const fPct = clamp(Math.round((fCur / fMax) * 100), 0, 100);
      return `
        <div class="ql-widget-body ql-bar-strip" style="padding:6px 10px;justify-content:center;gap:4px;height:100%;">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;font-size:${fsPx(11)};">
            <strong style="color:#7dd3fc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">🪽 ${t('Flugzeit', 'Flight')}</strong>
            <span class="mono" style="color:#38bdf8;font-weight:800;flex-shrink:0;">${fmtDur(ctx, fCur)}</span>
          </div>
          <div style="height:6px;border-radius:99px;background:rgba(255,255,255,0.12);overflow:hidden;">
            <div style="width:${fPct}%;height:100%;background:linear-gradient(90deg,#0284c7,#38bdf8);"></div>
          </div>
        </div>`;
    }

    case 'hidden-cubes': {
      const showKeys = getOpt(w, 'showKeyCount', true);
      const hc = tel.hiddenCubeAlert;
      const nearby = Boolean(hc?.active);
      const hint = nearby && hc.hint
        ? hc.hint
        : t('Sensor bereit · Suche Würfel…', 'Sensor Armed · Scanning Cubes…');
      const distNum = nearby && Number(hc.distanceMeters) > 0 ? Number(hc.distanceMeters) : 0;
      const distLabel = distNum > 0 ? `${distNum}m` : t('Bereit', 'Armed');
      const hasKeys = hc && Number.isFinite(Number(hc.keysRemaining));
      const keysLabel = hasKeys ? String(Math.max(0, Number(hc.keysRemaining))) : '—';
      const proxPct = distNum > 0 ? clamp(Math.round(100 - (distNum / 80) * 100), 18, 96) : 32;
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;align-items:center;gap:10px;height:100%;background:radial-gradient(circle at 14% 50%, rgba(56,189,248,0.24), rgba(99,102,241,0.12) 48%, transparent 88%);">
          <div class="ql-xs-hide" style="display:grid;place-items:center;flex-shrink:0;">
            ${renderIsometricCubeSvg(true, 44)}
          </div>
          <div style="flex:1;min-width:0;display:flex;flex-direction:column;gap:4px;">
            <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
              <span style="font-size:${fsPx(9.5)};font-weight:900;color:#7dd3fc;letter-spacing:0.08em;">HIDDEN CUBE</span>
              <span class="mono" style="font-size:${fsPx(10.5)};font-weight:800;color:#38bdf8;">${esc(distLabel)}</span>
            </div>
            <div style="font-size:${fsPx(11.5)};font-weight:800;color:#ffffff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(hint)}</div>
            <div style="height:6px;border-radius:999px;background:rgba(15,23,42,0.85);border:1px solid rgba(56,189,248,0.38);overflow:hidden;">
              <div style="width:${proxPct}%;height:100%;background:linear-gradient(90deg,#6366f1,#38bdf8,#fef08a);box-shadow:0 0 8px rgba(56,189,248,0.75);"></div>
            </div>
          </div>
          ${showKeys ? `
            <div class="ql-sec-badge" style="display:flex;flex-direction:column;align-items:center;justify-content:center;padding:5px 8px;border-radius:8px;background:rgba(245,158,11,0.14);border:1px solid rgba(250,204,21,0.52);flex-shrink:0;">
              ${renderKeyEmblemSvg(16)}
              <span class="mono" style="font-size:${fsPx(11)};font-weight:900;color:#fde047;margin-top:1px;">${esc(keysLabel)}</span>
            </div>` : ''}
        </div>`;
    }

    case 'loot-popup': {
      const showKinah = getOpt(w, 'showKinah', true);
      const telLoot = Array.isArray(tel.recentLootPopups) && tel.recentLootPopups.length > 0 ? tel.recentLootPopups[0] : null;
      const lootArr = Array.isArray(pvp.lootItems) ? pvp.lootItems : [];
      const latest = telLoot || lootArr[0] || null;
      const title = latest?.itemName || t('Warte auf Live-Loot (0x561E)…', 'Awaiting Live Loot (0x561E)…');
      const kinahVal = latest ? Number(latest.estimatedKinah || 0) * Math.max(1, Number(latest.quantity || 1)) : 0;
      const rarInfo = rarityInfo(latest?.rarity || 'Unique');
      const rawIcon = String(latest?.iconUrl || '').trim();
      const safeIcon = (rawIcon.startsWith('/') || rawIcon.startsWith('https://') || rawIcon.startsWith('http://')) ? rawIcon : '';
      return `
        <div class="ql-widget-body" style="padding:${pad};flex-direction:row;align-items:center;gap:10px;height:100%;background:linear-gradient(90deg,${rarInfo.bg},rgba(9,13,24,0.65));">
          <div class="ql-xs-hide" style="position:relative;width:44px;height:44px;border-radius:9px;background:radial-gradient(circle at 35% 30%, ${rarInfo.color}38, rgba(9,13,24,0.95));border:2px solid ${rarInfo.color};box-shadow:0 0 14px ${rarInfo.color}55, inset 0 0 10px ${rarInfo.color}28;display:grid;place-items:center;overflow:hidden;flex-shrink:0;">
            ${safeIcon
              ? `<img src="${esc(safeIcon)}" alt="${esc(title)}" style="width:100%;height:100%;object-fit:cover;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" /><span style="display:none;place-items:center;width:100%;height:100%;">${renderSkillVectorSvg('crystal', rarInfo.textColor, 24)}</span>`
              : renderSkillVectorSvg('crystal', rarInfo.textColor, 24)}
          </div>
          <div style="flex:1;min-width:0;">
            <div style="display:flex;align-items:center;gap:5px;margin-bottom:2px;">
              <span style="padding:1px 6px;border-radius:4px;background:${rarInfo.bg};border:1px solid ${rarInfo.border};color:${rarInfo.textColor};font-size:${fsPx(8.5)};font-weight:900;letter-spacing:0.06em;">${latest ? esc(rarInfo.label.toUpperCase()) : 'LIVE LOOT'}</span>
              ${Number(latest?.quantity || 1) > 1 ? `<span class="mono" style="font-size:${fsPx(9.5)};color:#cbd5e1;font-weight:800;">×${Number(latest.quantity)}</span>` : ''}
            </div>
            <div style="font-size:${fsPx(12)};font-weight:800;color:${latest ? rarInfo.textColor : '#e2e8f0'};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(title)}</div>
            ${showKinah && kinahVal > 0 ? `<div class="mono" style="font-size:${fsPx(10)};color:#facc15;">~${fmtNum(ctx, kinahVal)} Kinah</div>` : (!latest ? `<div style="font-size:${fsPx(9.5)};color:#94a3b8;">${t('Keine Dummy-Werte · Npcap Live', 'No fake values · Npcap Live')}</div>` : '')}
          </div>
        </div>`;
    }

    case 'loot-tracker': {
      const showKinah = getOpt(w, 'showKinah', true);
      const showBadge = getOpt(w, 'showRarityBadge', true);
      const rawLoot = Array.isArray(pvp.lootItems) ? pvp.lootItems : [];
      const lootArr = rawLoot.slice(0, maxItems);
      const totalK = rawLoot.reduce((acc, it) => acc + Number(it.estimatedKinah || 0) * Math.max(1, Number(it.quantity || 1)), 0);
      return `
        ${renderWidgetHeader(w, def, `💰 <span style="overflow:hidden;text-overflow:ellipsis;">${t('Loot-Tracker', 'Loot Tracker')}</span>`, showKinah && totalK > 0 ? `${fmtNum(ctx, totalK)} K` : `${rawLoot.length}`, '#facc15')}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:4px;font-size:${fsPx(10.5)};${lootArr.length === 0 ? 'justify-content:center;align-items:center;text-align:center;' : ''}">
          ${lootArr.length === 0
            ? `<div style="color:#94a3b8;font-size:${fsPx(10)};">${t('Keine Live-Drops erfasst (0x561E aktiv)', 'No live drops captured yet (0x561E armed)')}</div>`
            : lootArr.map((it) => {
                const ri = rarityInfo(it.rarity || 'Unique');
                const rowK = Number(it.estimatedKinah || 0) * Math.max(1, Number(it.quantity || 1));
                return `
                  <div data-ql-row-item style="display:flex;justify-content:space-between;align-items:center;gap:6px;flex-shrink:0;">
                    <span style="display:flex;align-items:center;gap:5px;min-width:0;flex:1;">
                      ${showBadge ? `<span style="width:6px;height:6px;border-radius:50%;background:${ri.color};flex-shrink:0;"></span>` : ''}
                      <span style="color:${ri.textColor};font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(it.itemName)} ×${it.quantity || 1}</span>
                    </span>
                    ${showKinah && rowK > 0 ? `<span class="mono" style="color:#f59e0b;flex-shrink:0;">${fmtNum(ctx, rowK)}</span>` : ''}
                  </div>`;
              }).join('')}
        </div>`;
    }

    case 'tracker': {
      const tasks = (checklists.tasks || []).slice(0, maxItems);
      const activeCid = checklists.activeCharacterId || checklists.characters?.[0]?.id || '';
      const progress = checklists.progress || {};
      const rows = tasks.length > 0
        ? tasks.map((tk) => ({
            title: tk.title,
            cur: Number(progress[`${activeCid}:${tk.id}`] || 0),
            max: Number(tk.maxCount || 1)
          }))
        : [
            { title: 'Abyss Weekly Kills', cur: 14, max: 20 },
            { title: 'Sanctuary Raid: Ludra', cur: 1, max: 1 },
            { title: 'Shugo Festival Coins', cur: 2, max: 3 }
          ];
      return `
        ${renderWidgetHeader(w, def, `📌 <span style="overflow:hidden;text-overflow:ellipsis;">${t('Quest-Tracker', 'Objective Tracker')}</span>`, `${rows.filter((r) => r.cur >= r.max).length}/${rows.length}`, '#38bdf8')}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:5px;font-size:${fsPx(10.5)};">
          ${rows.map((r) => `
            <div data-ql-row-item style="display:flex;justify-content:space-between;align-items:center;gap:6px;flex-shrink:0;">
              <span style="color:${r.cur >= r.max ? '#4ade80' : '#e2e8f0'};text-decoration:${r.cur >= r.max ? 'line-through' : 'none'};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${r.cur >= r.max ? '✓ ' : '◦ '}${esc(r.title)}</span>
              <span class="mono" style="color:${r.cur >= r.max ? '#4ade80' : '#94a3b8'};flex-shrink:0;">${r.cur}/${r.max}</span>
            </div>`).join('')}
        </div>`;
    }

    case 'tracker-map': {
      return `
        ${renderWidgetHeader(w, def, `🗺 <span style="overflow:hidden;text-overflow:ellipsis;">${t('Tracker-Karte', 'Tracker Map')}</span>`, 'Reshanta', '#38bdf8', true)}
        <div class="ql-widget-body" style="position:relative;display:grid;place-items:center;padding:6px;">
          <svg viewBox="0 0 180 140" style="width:100%;height:100%;max-height:100%;">
            <circle cx="90" cy="70" r="56" fill="rgba(15,23,42,0.7)" stroke="rgba(56,189,248,0.35)" stroke-width="1.2" />
            <circle cx="90" cy="70" r="34" fill="none" stroke="rgba(56,189,248,0.22)" stroke-dasharray="3 3" />
            <line x1="34" y1="70" x2="146" y2="70" stroke="rgba(148,163,184,0.16)" />
            <line x1="90" y1="14" x2="90" y2="126" stroke="rgba(148,163,184,0.16)" />
            <circle cx="118" cy="44" r="5" fill="#38bdf8" />
            <text x="126" y="47" fill="#7dd3fc" font-size="8" font-family="monospace">CUBE</text>
            <circle cx="60" cy="52" r="5.5" fill="#ef4444" />
            <text x="41" y="45" fill="#fca5a5" font-size="8" font-family="monospace">BOSS</text>
            <circle cx="112" cy="96" r="4" fill="#facc15" />
            <polygon points="90,62 96,76 90,73 84,76" fill="#4ade80" />
          </svg>
        </div>`;
    }

    // ===================== STATUS (6) =====================
    case 'checklist': {
      const cadence = getOpt(w, 'cadenceFilter', 'all');
      const allTasks = Array.isArray(checklists.tasks) ? checklists.tasks : [];
      const activeCid = checklists.activeCharacterId || checklists.characters?.[0]?.id || '';
      const progress = checklists.progress || {};
      const filtered = allTasks.filter((tk) => cadence === 'all' || (tk.cadence || 'daily').toLowerCase() === cadence);
      const daily = filtered.filter((tk) => (tk.cadence || 'daily').toLowerCase() === 'daily');
      const weekly = filtered.filter((tk) => (tk.cadence || '').toLowerCase() === 'weekly');
      const countDone = (arr) => arr.filter((tk) => Number(progress[`${activeCid}:${tk.id}`] || 0) >= Number(tk.maxCount || 1)).length;
      const dDone = daily.length ? countDone(daily) : 4;
      const dTot = daily.length || 6;
      const wDone = weekly.length ? countDone(weekly) : 3;
      const wTot = weekly.length || 5;
      return `
        ${renderWidgetHeader(w, def, `☑ <span style="overflow:hidden;text-overflow:ellipsis;">${t('Checkliste', 'Checklist')}</span>`, `${dDone + wDone}/${dTot + wTot}`, '#4ade80')}
        <div class="ql-widget-body" style="padding:${pad};gap:7px;justify-content:center;">
          ${cadence !== 'weekly' ? `
            <div>
              <div style="display:flex;justify-content:space-between;font-size:${fsPx(11)};margin-bottom:3px;">
                <span>Daily</span>
                <span class="mono" style="color:#4ade80;font-weight:800;">${dDone}/${dTot}</span>
              </div>
              <div style="height:6px;border-radius:99px;background:rgba(255,255,255,0.1);overflow:hidden;">
                <div style="width:${Math.round((dDone / Math.max(1, dTot)) * 100)}%;height:100%;background:linear-gradient(90deg,#22c55e,#4ade80);"></div>
              </div>
            </div>` : ''}
          ${cadence !== 'daily' ? `
            <div>
              <div style="display:flex;justify-content:space-between;font-size:${fsPx(11)};margin-bottom:3px;">
                <span>Weekly</span>
                <span class="mono" style="color:#38bdf8;font-weight:800;">${wDone}/${wTot}</span>
              </div>
              <div style="height:6px;border-radius:99px;background:rgba(255,255,255,0.1);overflow:hidden;">
                <div style="width:${Math.round((wDone / Math.max(1, wTot)) * 100)}%;height:100%;background:linear-gradient(90deg,#38bdf8,#818cf8);"></div>
              </div>
            </div>` : ''}
        </div>`;
    }

    case 'clock': {
      const showSec = getOpt(w, 'showSeconds', true);
      const showUtc = getOpt(w, 'showUtc', true);
      const now = new Date();
      const pad2 = (n) => String(n).padStart(2, '0');
      const loc = `${pad2(now.getHours())}:${pad2(now.getMinutes())}${showSec ? `:${pad2(now.getSeconds())}` : ''}`;
      const utc = `${pad2(now.getUTCHours())}:${pad2(now.getUTCMinutes())}`;
      return `
        <div class="ql-widget-body mono" style="padding:5px 8px;flex-direction:row;align-items:center;justify-content:center;gap:7px;height:100%;white-space:nowrap;">
          <strong style="font-size:${fsPx(12.5)};color:#f8fafc;">🕒 ${loc}</strong>
          ${showUtc ? `<span class="ql-xs-hide" style="font-size:${fsPx(10)};color:#94a3b8;">UTC ${utc}</span>` : ''}
        </div>`;
    }

    case 'currencies': {
      const lootKinah = Math.max(
        Number(pvp.stats?.totalLootKinah || 0),
        (Array.isArray(pvp.lootItems) ? pvp.lootItems : [])
          .reduce((acc, it) => acc + Number(it.estimatedKinah || 0) * Math.max(1, Number(it.quantity || 1)), 0)
      );
      const kinah = Number(profile.kinah || me.kinah || tel.kinah || lootKinah || 0);
      const ap = Number(pvp.activeAbyssSession?.abyssPointsGained ?? pvp.stats?.totalAbyssPoints ?? profile.abyssRankPoints ?? 0);
      const cpVal = Number(profile.combatPower || me.combatPower || 0);
      return `
        <div class="ql-widget-body mono" style="padding:4px 8px;flex-direction:row;align-items:center;justify-content:space-between;gap:6px;height:100%;font-size:${fsPx(10.5)};white-space:nowrap;">
          <span style="display:inline-flex;align-items:center;gap:4px;padding:2px 7px;border-radius:6px;background:rgba(248,113,113,0.12);border:1px solid rgba(248,113,113,0.35);">
            ${renderSkillVectorSvg('ap', '#f87171', 13)}
            <strong style="color:#fca5a5;">${fmtNum(ctx, ap)}</strong>
            <span class="ql-sec-badge" style="color:#94a3b8;font-size:${fsPx(9)};">AP</span>
          </span>
          <span style="display:inline-flex;align-items:center;gap:4px;padding:2px 7px;border-radius:6px;background:rgba(250,204,21,0.12);border:1px solid rgba(250,204,21,0.35);">
            ${renderSkillVectorSvg('coin', '#facc15', 13)}
            <strong style="color:#fde047;">${fmtNum(ctx, kinah)}</strong>
            <span class="ql-sec-badge" style="color:#94a3b8;font-size:${fsPx(9)};">Kinah</span>
          </span>
          <span class="ql-sec-col" style="display:inline-flex;align-items:center;gap:4px;padding:2px 7px;border-radius:6px;background:rgba(56,189,248,0.12);border:1px solid rgba(56,189,248,0.35);">
            ${renderSkillVectorSvg('crystal', '#38bdf8', 13)}
            <strong style="color:#7dd3fc;">${cpVal > 0 ? fmtNum(ctx, cpVal) : '—'}</strong>
            <span class="ql-sec-badge" style="color:#94a3b8;font-size:${fsPx(9)};">CP</span>
          </span>
        </div>`;
    }

    case 'party-check': {
      const liveParty = Array.isArray(tel.partyFrames) && tel.partyFrames.length > 0
        ? tel.partyFrames
        : (Array.isArray(tel.partyMembers) && tel.partyMembers.length > 0 ? tel.partyMembers : null);
      const members = liveParty
        ? liveParty.map((m) => ({
            name: m.name,
            className: m.className || 'Gladiator',
            ready: m.isDead ? false : (m.isReady !== false),
            cp: Number(m.combatPower) > 0 ? fmtNum(ctx, m.combatPower) : '—'
          }))
        : [
            { name: meName, className: meClass, ready: true, cp: meCp > 0 ? fmtNum(ctx, meCp) : '—' },
            { name: 'Kaelor', className: 'Templar', ready: true, cp: '312K' },
            { name: 'Lyraen', className: 'Sorcerer', ready: true, cp: '288K' },
            { name: 'Aurelia', className: 'Cleric', ready: false, cp: '264K' }
          ];
      return `
        ${renderWidgetHeader(w, def, `✅ <span style="overflow:hidden;text-overflow:ellipsis;">${t('Gruppen-Check', 'Party Check')}</span>`, `${members.filter((m) => m.ready).length}/${members.length} RDY`, '#4ade80')}
        <div class="ql-widget-body ql-row-list" style="padding:${pad};gap:5px;font-size:${fsPx(10.5)};">
          ${members.slice(0, maxItems).map((m) => `
            <div data-ql-row-item style="display:flex;justify-content:space-between;align-items:center;gap:6px;flex-shrink:0;">
              <span style="display:flex;align-items:center;gap:5px;min-width:0;flex:1;">
                ${renderClassImg(m.className, 15)}
                <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(m.name)}</span>
              </span>
              <span class="mono" style="display:flex;align-items:center;gap:6px;flex-shrink:0;">
                <span class="ql-sec-col" style="color:#facc15;">${esc(m.cp)}</span>
                <span style="color:${m.ready ? '#4ade80' : '#fbbf24'};font-weight:800;">${m.ready ? '✓' : '…'}</span>
              </span>
            </div>`).join('')}
        </div>`;
    }

    case 'ping': {
      const warnMs = getOpt(w, 'warnThresholdMs', 70);
      const critMs = getOpt(w, 'critThresholdMs', 130);
      const showBars = getOpt(w, 'showBars', true);
      const sig = renderSignalBarsHtml(pingMs, warnMs, critMs);
      return `
        <div class="ql-widget-body" style="padding:5px 8px;flex-direction:row;align-items:center;justify-content:center;gap:7px;height:100%;white-space:nowrap;">
          ${showBars ? sig.html : ''}
          <strong class="mono" style="font-size:${fsPx(13.5)};color:${sig.color};">${pingMs} ms</strong>
        </div>`;
    }

    case 'character-card': {
      const showPing = getOpt(w, 'showPing', true);
      const showSrv = getOpt(w, 'showServer', true);
      const showCpGs = getOpt(w, 'showCpGs', true);
      return `
        <div class="ql-widget-body ql-char-strip" style="padding:7px 11px;flex-direction:row;align-items:center;justify-content:space-between;gap:9px;height:100%;font-size:${fsPx(12)};">
          <div style="display:flex;align-items:center;gap:7px;min-width:0;flex:1;">
            ${renderClassImg(meClass, 24)}
            <strong style="color:#fff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(meName)}</strong>
            <span class="mono ql-xs-hide" style="color:#94a3b8;flex-shrink:0;">Lv.${meLvl}</span>
            ${showSrv ? `<span class="ql-sec-col" style="color:#38bdf8;font-weight:800;flex-shrink:0;">${esc(meLegion)}</span><span class="ql-sec-col" style="color:#c084fc;font-weight:800;flex-shrink:0;">${esc(meSrv)}</span>` : ''}
          </div>
          <div class="mono" style="display:flex;align-items:center;gap:7px;flex-shrink:0;font-size:${fsPx(11)};white-space:nowrap;">
            ${showCpGs ? `<span>CP <strong style="color:#facc15;">${meCp > 0 ? fmtNum(ctx, meCp) : '—'}</strong></span><span class="ql-sec-col">GS <strong style="color:#38bdf8;">${meGs > 0 ? Number(meGs).toLocaleString('en-US') : '—'}</strong></span>` : ''}
            ${showPing ? `<span style="color:#4ade80;font-weight:800;">${pingMs} ms</span>` : ''}
          </div>
        </div>`;
    }

    default:
      return `
        <div class="ql-widget-body" style="padding:${pad};justify-content:center;gap:4px;height:100%;">
          <div style="font-size:${fsPx(12)};font-weight:800;color:${accent};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(w.label || def?.labelEn || w.id)}</div>
          <div class="mono" style="font-size:${fsPx(10)};color:#94a3b8;">${Math.round(w.w)}×${Math.round(w.h)} · X:${Math.round(w.x)} Y:${Math.round(w.y)}</div>
        </div>`;
  }
}

// ==================== TRUE RESPONSIVE BOX PROJECTION ENGINE (ZERO RESIZEOBSERVER) ====================

function fitVisibleListRows(contentEl, w, def, effFontScale = 1.0) {
  if (!contentEl || !def?.rowH) return;
  const rows = contentEl.querySelectorAll('[data-ql-row-item]');
  if (!rows || rows.length === 0) return;

  const autoCompact = getAutoCompact(w);
  const isShort = autoCompact && w.h < SHORT_THRESHOLD;
  const headerH = w.showHeader !== false ? (isShort || w.compactMode ? 24 : 30) : 0;
  const padY = (isShort || w.compactMode) ? 8 : 14;
  const availH = Math.max(20, Number(w.h || def.baseH) - headerH - padY);
  const baseRowH = Number(def.rowH) || 26;
  const scaledRowH = Math.max(18, baseRowH * (0.65 + 0.35 * clamp(effFontScale, 0.75, 1.60)) * (isShort || w.compactMode ? 0.88 : 1.0));
  const maxFit = Math.max(1, Math.floor(availH / scaledRowH));

  rows.forEach((rowEl, idx) => {
    rowEl.style.display = idx < maxFit ? '' : 'none';
  });
}

function getResponsiveModeLabel(w, isEn) {
  const autoCompact = getAutoCompact(w);
  if (!autoCompact) return isEn ? 'Full' : 'Voll';
  const narrow = Number(w.w) < NARROW_THRESHOLD;
  const short = Number(w.h) < SHORT_THRESHOLD;
  if (narrow && short) return isEn ? 'Narrow + Short' : 'Schmal + Kompakt';
  if (narrow) return isEn ? 'Narrow Reflow' : 'Schmal-Reflow';
  if (short) return isEn ? 'Short Reflow' : 'Kurz-Reflow';
  return isEn ? 'Standard' : 'Standard';
}

function applyWidgetGeometryDom(el, w, def, stageScale, globalScale) {
  if (def?.isTimerPopup) {
    const popScale = Math.round(clamp(Number(w.scale) || 1.0, MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) * 100) / 100;
    const realW = Math.round(TIMER_POPUP_BASE_W * popScale);
    const realH = Math.round(TIMER_POPUP_BASE_H * popScale);
    w.scale = popScale;
    w.w = realW;
    w.h = realH;
    w.x = clamp(Math.round(Number(w.x) || 0), 0, Math.max(0, VIRTUAL_W - realW));
    w.y = clamp(Math.round(Number(w.y) || 0), 0, Math.max(0, VIRTUAL_H - realH));

    el.style.left = `${(w.x * stageScale).toFixed(2)}px`;
    el.style.top = `${(w.y * stageScale).toFixed(2)}px`;
    el.style.width = `${(realW * stageScale).toFixed(2)}px`;
    el.style.height = `${(realH * stageScale).toFixed(2)}px`;
    el.classList.toggle('is-near-top', w.y < 52);

    const content = el.querySelector('.ql-scale-content');
    if (content) {
      content.style.width = `${TIMER_POPUP_BASE_W}px`;
      content.style.height = `${TIMER_POPUP_BASE_H}px`;
      content.style.transform = `scale(${(stageScale * popScale).toFixed(5)})`;
    }

    const badge = el.querySelector('[data-ql-badge]');
    if (badge) {
      const posLabel = w._isAutoX ? `Auto,${Math.round(w.y)}` : `${Math.round(w.x)},${Math.round(w.y)}`;
      badge.textContent = `🚨 ${Math.round(popScale * 100)}% · ${posLabel}`;
    }
    return;
  }

  const bounds = getWidgetBounds(def);
  const realW = clamp(Math.round(Number(w.w) || def.baseW), bounds.minW, bounds.maxW);
  const realH = clamp(Math.round(Number(w.h) || def.baseH), bounds.minH, bounds.maxH);
  w.w = realW;
  w.h = realH;

  const fontScale = getWidgetFontScale(w);
  const effFontScale = clamp(fontScale * globalScale, 0.75, 1.80);
  const autoCompact = getAutoCompact(w);

  const leftPx = w.x * stageScale;
  const topPx = w.y * stageScale;
  const widthPx = realW * stageScale;
  const heightPx = realH * stageScale;

  el.style.left = `${leftPx.toFixed(2)}px`;
  el.style.top = `${topPx.toFixed(2)}px`;
  el.style.width = `${widthPx.toFixed(2)}px`;
  el.style.height = `${heightPx.toFixed(2)}px`;
  el.classList.toggle('is-near-top', w.y < 52);

  const content = el.querySelector('.ql-scale-content');
  if (content) {
    content.style.width = `${realW}px`;
    content.style.height = `${realH}px`;
    content.style.transform = `scale(${stageScale.toFixed(5)})`;
    content.style.setProperty('--ql-font-scale', effFontScale.toFixed(3));
    content.style.fontSize = '';
    content.classList.toggle('ql-narrow', autoCompact && realW < NARROW_THRESHOLD);
    content.classList.toggle('ql-xs', autoCompact && realW < XS_THRESHOLD);
    content.classList.toggle('ql-short', autoCompact && realH < SHORT_THRESHOLD);
    fitVisibleListRows(content, w, def, effFontScale);
  }

  const badge = el.querySelector('[data-ql-badge]');
  if (badge) {
    const fsTag = Math.round(fontScale * 100) !== 100 ? ` · A:${Math.round(fontScale * 100)}%` : '';
    badge.textContent = `${realW}×${realH} · ${Math.round(w.x)},${Math.round(w.y)}${fsTag}`;
  }
}

function computeAndApplyStageScale(container, ctx) {
  const stage = container.querySelector('#ql-stage');
  const canvas = container.querySelector('#ql-canvas');
  if (!stage || !canvas) return ui.stageScale;

  const availW = Math.max(320, stage.clientWidth - 2);
  const fitScale = availW / VIRTUAL_W;
  const stageScale = fitScale * (ui.zoomPct / 100);
  ui.stageScale = stageScale;

  canvas.style.width = `${Math.round(VIRTUAL_W * stageScale)}px`;
  canvas.style.height = `${Math.round(VIRTUAL_H * stageScale)}px`;

  const gridPx = Math.max(8, SNAP_STEP * stageScale);
  const majorPx = gridPx * 5;
  canvas.style.backgroundSize = `${gridPx.toFixed(2)}px ${gridPx.toFixed(2)}px, ${gridPx.toFixed(2)}px ${gridPx.toFixed(2)}px, ${majorPx.toFixed(2)}px ${majorPx.toFixed(2)}px, ${majorPx.toFixed(2)}px ${majorPx.toFixed(2)}px`;

  const settings = ctx.state?.settings || {};
  const widgets = ensureWidgetsMap(settings);
  const globalScale = getGlobalUiScale(settings);

  canvas.querySelectorAll('[data-ql-widget]').forEach((el) => {
    const wid = el.getAttribute('data-ql-widget');
    const w = widgets[wid];
    const def = WIDGET_DEF_BY_ID.get(wid);
    if (w && def) {
      applyWidgetGeometryDom(el, w, def, stageScale, globalScale);
    }
  });

  const zoomLbl = container.querySelector('#ql-zoom-val');
  if (zoomLbl) zoomLbl.textContent = `${ui.zoomPct}%`;
  return stageScale;
}

function attachWindowResizeListener(container, ctx) {
  if (ui.resizeHandler) {
    window.removeEventListener('resize', ui.resizeHandler);
    ui.resizeHandler = null;
  }
  ui.resizeHandler = () => {
    if (ui.resizeRaf) cancelAnimationFrame(ui.resizeRaf);
    ui.resizeRaf = requestAnimationFrame(() => {
      ui.resizeRaf = null;
      if (!container.querySelector('[data-ov-editor-root]')) {
        if (ui.resizeHandler) {
          window.removeEventListener('resize', ui.resizeHandler);
          ui.resizeHandler = null;
        }
        return;
      }
      computeAndApplyStageScale(container, ctx);
    });
  };
  window.addEventListener('resize', ui.resizeHandler, { passive: true });
}

// ==================== CANVAS WIDGETS HTML ====================

function renderCanvasWidgetsHtml(s, ctx) {
  const t = ctx.t || ((de) => de);
  const ov = s.overlay || {};
  const widgets = ensureWidgetsMap(s);
  const preset = getStylePreset(ov.stylePreset || 'Default');
  const globalOpacity = clamp(Number(ov.opacity) || 0.86, 0.20, 1.0);
  const globalScale = getGlobalUiScale(s);
  const stageScale = ui.stageScale || 0.48;
  const autoHideMode = normalizeAutoHideMode(ov.autoHideMode);
  const menuFade = clamp(Number(ov.menuFadeOpacity) || 0.14, 0.05, 0.60);

  if (ui.simulateMenuOpen && autoHideMode === 'hide') {
    return `
      <div style="position:absolute;inset:0;display:grid;place-items:center;pointer-events:none;padding:24px;">
        <div class="badge badge-sim" style="font-size:0.9rem;padding:12px 20px;">
          👁 ${t('Overlay im Inventar/Menü automatisch ausgeblendet (Auto-Hide = Im Menü ausblenden)', 'Overlay automatically hidden in Inventory/Menu (Auto-Hide = Hide in Menus)')}
        </div>
      </div>`;
  }

  const menuMul = ui.simulateMenuOpen && autoHideMode === 'fade' ? menuFade : 1;
  const bgRgb = hexToRgbString(preset.bg || ov.backgroundHex || '#0b0f1a');
  const borderRgb = hexToRgbString(preset.border || s.accentColor || '#6366f1');

  const enabledWidgets = ALL_WIDGET_DEFS
    .map((def) => widgets[def.id])
    .filter((w) => w && w.enabled);

  return enabledWidgets.map((w) => {
    const def = WIDGET_DEF_BY_ID.get(w.id);
    if (!def) return '';
    const isSel = ui.selectedWidgetId === w.id;
    const isTimerPopup = Boolean(def.isTimerPopup);
    const bounds = getWidgetBounds(def);
    const popScale = isTimerPopup ? clamp(Number(w.scale) || getTimerPopupScale(ov), MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) : 1.0;
    const realW = isTimerPopup ? Math.round(TIMER_POPUP_BASE_W * popScale) : clamp(Math.round(Number(w.w) || def.baseW), bounds.minW, bounds.maxW);
    const realH = isTimerPopup ? Math.round(TIMER_POPUP_BASE_H * popScale) : clamp(Math.round(Number(w.h) || def.baseH), bounds.minH, bounds.maxH);
    const leftPx = (w.x * stageScale).toFixed(2);
    const topPx = (w.y * stageScale).toFixed(2);
    const widthPx = (realW * stageScale).toFixed(2);
    const heightPx = (realH * stageScale).toFixed(2);
    const wOpacity = clamp(Number(w.opacity ?? globalOpacity), 0.15, 1.0);
    const showBg = !isTimerPopup && w.showBackground !== false;
    const fontScale = getWidgetFontScale(w);
    const effFontScale = clamp(fontScale * globalScale, 0.75, 1.80);
    const autoCompact = !isTimerPopup && getAutoCompact(w);
    const respClasses = [
      autoCompact && realW < NARROW_THRESHOLD ? 'ql-narrow' : '',
      autoCompact && realW < XS_THRESHOLD ? 'ql-xs' : '',
      autoCompact && realH < SHORT_THRESHOLD ? 'ql-short' : ''
    ].filter(Boolean).join(' ');
    const scaledRadius = Math.max(3, Math.round((isTimerPopup ? 11 : preset.radius) * stageScale * (isTimerPopup ? popScale : 1)));
    const fsTag = Math.round(fontScale * 100) !== 100 ? ` · A:${Math.round(fontScale * 100)}%` : '';
    const nearTopCls = w.y < 52 ? ' is-near-top' : '';
    const contentW = isTimerPopup ? TIMER_POPUP_BASE_W : realW;
    const contentH = isTimerPopup ? TIMER_POPUP_BASE_H : realH;
    const contentScale = isTimerPopup ? (stageScale * popScale) : stageScale;
    const badgeLabel = isTimerPopup
      ? `🚨 ${Math.round(popScale * 100)}% · ${w._isAutoX ? `Auto,${Math.round(w.y)}` : `${Math.round(w.x)},${Math.round(w.y)}`}`
      : `${realW}×${realH} · ${Math.round(w.x)},${Math.round(w.y)}${fsTag}`;

    return `
      <div class="ql-widget ${isSel ? 'is-selected' : ''}${nearTopCls}" data-ql-widget="${esc(w.id)}" style="
        left:${leftPx}px;
        top:${topPx}px;
        width:${widthPx}px;
        height:${heightPx}px;
        border-radius:${scaledRadius}px;
      ">
        <div class="ql-widget-surface" data-ql-surface style="
          opacity:${menuMul};
          background:${showBg ? `rgba(${bgRgb}, ${wOpacity})` : 'transparent'};
          border:${isTimerPopup
            ? `1.5px dashed rgba(245, 158, 11, ${isSel ? '0.96' : '0.68'})`
            : (showBg ? `1px solid rgba(${borderRgb}, ${isSel ? '0.92' : '0.48'})` : `1px dashed rgba(${borderRgb}, ${isSel ? '0.8' : '0.28'})`)};
          border-radius:${scaledRadius}px;
          backdrop-filter:${showBg ? `blur(${Math.max(4, Math.round(preset.blur * stageScale * 1.4))}px)` : 'none'};
          box-shadow:${showBg ? '0 10px 28px rgba(0,0,0,0.52)' : 'none'};
        ">
          <div class="ql-scale-content ${respClasses}" data-ql-content="${esc(w.id)}" style="
            width:${contentW}px;
            height:${contentH}px;
            transform:scale(${contentScale.toFixed(5)});
            transform-origin:top left;
            --ql-font-scale:${effFontScale.toFixed(3)};
          ">
            ${renderWidgetBody(w, def, s, preset, ctx)}
          </div>
        </div>
        <div class="ql-widget-outline"></div>
        <div class="ql-size-badge" data-ql-badge>${badgeLabel}</div>
        <div class="ql-edge ql-edge-n" data-ql-resize="n" title="${t('Höhe anpassen (Nord)', 'Resize height (N)')}"></div>
        <div class="ql-edge ql-edge-s" data-ql-resize="s" title="${t('Höhe anpassen (Süd)', 'Resize height (S)')}"></div>
        <div class="ql-edge ql-edge-w" data-ql-resize="w" title="${t('Breite anpassen (West)', 'Resize width (W)')}"></div>
        <div class="ql-edge ql-edge-e" data-ql-resize="e" title="${t('Breite anpassen (Ost)', 'Resize width (E)')}"></div>
        <div class="ql-corner ql-corner-nw" data-ql-corner="nw" data-ql-resize="nw" title="${t('Box-Größe anpassen (NW)', 'Resize box (NW)')}"></div>
        <div class="ql-corner ql-corner-ne" data-ql-corner="ne" data-ql-resize="ne" title="${t('Box-Größe anpassen (NE)', 'Resize box (NE)')}"></div>
        <div class="ql-corner ql-corner-sw" data-ql-corner="sw" data-ql-resize="sw" title="${t('Box-Größe anpassen (SW)', 'Resize box (SW)')}"></div>
        <div class="ql-corner ql-corner-se" data-ql-corner="se" data-ql-resize="se" title="${t('Box-Größe anpassen (SE)', 'Resize box (SE)')}"></div>
      </div>`;
  }).join('');
}

// ==================== COMPACT PER-WIDGET INSPECTOR ====================

function renderWidgetInspectorHtml(w, def, ctx) {
  if (!w || !def || !ui.inspectorOpen) return '';
  const t = ctx.t || ((de) => de);
  const isEn = ctx.state?.settings?.language === 'en';
  const lbl = isEn ? def.labelEn : def.labelDe;

  if (def.isTimerPopup) {
    const ov = ctx.state?.settings?.overlay || {};
    const popScale = getTimerPopupScale(ov);
    const popLead = Number(ov.timerPopupLeadSeconds) || 180;
    const popStay = Number(ov.timerPopupStayAfterSpawnSeconds) || 45;
    const popField = ov.timerPopupFieldBosses !== false;
    const popWorld = ov.timerPopupWorldBosses !== false;
    const popEvents = ov.timerPopupEvents !== false;
    const posDesc = w._isAutoX
      ? `${t('Auto Top-Center', 'Auto Top-Center')} · Y:${Math.round(w.y)}`
      : `X:${Math.round(w.x)} Y:${Math.round(w.y)}`;

    return `
      <div class="ql-inspector" data-ql-inspector="${esc(w.id)}" style="border-color:rgba(245,158,11,0.52);">
        <div class="flex-between" style="gap:6px;">
          <div style="display:flex;align-items:center;gap:6px;min-width:0;">
            <span>🚨</span>
            <div style="min-width:0;">
              <div style="font-size:0.8rem;font-weight:800;color:#fde68a;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(lbl)}</div>
              <div class="mono text-muted" style="font-size:0.66rem;" id="ql-insp-coords">
                ${Math.round(popScale * 100)}% · ${posDesc}
              </div>
            </div>
          </div>
          <button type="button" class="ql-icon-btn" data-insp-close title="${t('Schließen', 'Close')}">✕</button>
        </div>

        <div class="ql-insp-font-hero" style="border-color:rgba(245,158,11,0.4);background:rgba(245,158,11,0.08);">
          <div class="flex-between" style="gap:6px;">
            <span style="font-size:0.75rem;font-weight:800;color:#fde68a;">⤢ ${t('Pop-up Skalierung', 'Pop-up Scale')}</span>
            <span class="ql-insp-font-badge" id="ql-insp-lbl-popupScale" style="background:rgba(245,158,11,0.22);color:#fef08a;">${Math.round(popScale * 100)}%</span>
          </div>
          <input type="range" min="${MIN_TIMER_POPUP_SCALE.toFixed(2)}" max="${MAX_TIMER_POPUP_SCALE.toFixed(2)}" step="0.05" data-insp-popup-scale value="${popScale.toFixed(2)}" />
          <div class="flex-between" style="font-size:0.63rem;color:var(--text-muted);">
            <span>65%</span>
            <span>${t('Ziehbar & skalierbar im Overlay', 'Draggable & scalable in HUD')}</span>
            <span>185%</span>
          </div>
        </div>

        <div style="display:grid;grid-template-columns:1fr 1fr;gap:6px;">
          <div class="form-group">
            <label class="form-label"><span>${t('Vorlauf', 'Lead Time')}</span></label>
            <select class="select mono" data-insp-popup-num="timerPopupLeadSeconds" style="font-size:0.72rem;padding:4px 6px;">
              <option value="60" ${popLead === 60 ? 'selected' : ''}>60s (1m)</option>
              <option value="180" ${popLead === 180 ? 'selected' : ''}>180s (3m)</option>
              <option value="300" ${popLead === 300 ? 'selected' : ''}>300s (5m)</option>
              <option value="600" ${popLead === 600 ? 'selected' : ''}>600s (10m)</option>
            </select>
          </div>
          <div class="form-group">
            <label class="form-label"><span>${t('Nach Spawn', 'Stay After')}</span></label>
            <select class="select mono" data-insp-popup-num="timerPopupStayAfterSpawnSeconds" style="font-size:0.72rem;padding:4px 6px;">
              <option value="30" ${popStay === 30 ? 'selected' : ''}>30s</option>
              <option value="45" ${popStay === 45 ? 'selected' : ''}>45s</option>
              <option value="60" ${popStay === 60 ? 'selected' : ''}>60s</option>
            </select>
          </div>
        </div>

        <div style="display:flex;flex-wrap:wrap;gap:5px;">
          <label class="pill" style="cursor:pointer;gap:4px;font-size:0.68rem;padding:2px 7px;">
            <input type="checkbox" data-insp-popup-bool="timerPopupFieldBosses" ${popField ? 'checked' : ''} />
            <span>👹 ${t('Fieldbosse', 'Field Bosses')}</span>
          </label>
          <label class="pill" style="cursor:pointer;gap:4px;font-size:0.68rem;padding:2px 7px;">
            <input type="checkbox" data-insp-popup-bool="timerPopupWorldBosses" ${popWorld ? 'checked' : ''} />
            <span>👑 ${t('World-Bosse', 'World Bosses')}</span>
          </label>
          <label class="pill" style="cursor:pointer;gap:4px;font-size:0.68rem;padding:2px 7px;">
            <input type="checkbox" data-insp-popup-bool="timerPopupEvents" ${popEvents ? 'checked' : ''} />
            <span>🌐 ${t('Events', 'Events')}</span>
          </label>
        </div>

        <div class="ql-insp-actions">
          <button type="button" class="btn btn-sm" data-insp-test-popup ${ui.testingPopup ? 'disabled' : ''} style="justify-content:center;border-color:rgba(245,158,11,0.55);color:#fde68a;">
            🔔 ${t('Test Spawn Popup', 'Test Spawn Popup')}
          </button>
          <button type="button" class="btn btn-sm" data-insp-popup-reset style="justify-content:center;">
            ⌖ ${t('Top-Center (100%)', 'Top-Center (100%)')}
          </button>
        </div>
      </div>`;
  }

  const bounds = getWidgetBounds(def);
  const curW = clamp(Math.round(Number(w.w) || def.baseW), bounds.minW, bounds.maxW);
  const curH = clamp(Math.round(Number(w.h) || def.baseH), bounds.minH, bounds.maxH);
  const op = clamp(Number(w.opacity) || 0.86, 0.20, 1.0);
  const fs = getWidgetFontScale(w);
  const autoCompact = getAutoCompact(w);
  const reflowLbl = getResponsiveModeLabel(w, isEn);
  const customSchema = WIDGET_CUSTOM_OPTIONS[w.id] || [];

  return `
    <div class="ql-inspector" data-ql-inspector="${esc(w.id)}">
      <div class="flex-between" style="gap:6px;">
        <div style="display:flex;align-items:center;gap:6px;min-width:0;">
          <span>${def.icon || '🪟'}</span>
          <div style="min-width:0;">
            <div style="font-size:0.8rem;font-weight:800;color:#f8fafc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(lbl)}</div>
            <div class="mono text-muted" style="font-size:0.66rem;" id="ql-insp-coords">
              ${curW}×${curH} · X:${Math.round(w.x)} Y:${Math.round(w.y)}
            </div>
          </div>
        </div>
        <button type="button" class="ql-icon-btn" data-insp-close title="${t('Schließen', 'Close')}">✕</button>
      </div>

      <!-- Prominent Independent Text / Font Size Control -->
      <div class="ql-insp-font-hero">
        <div class="flex-between" style="gap:6px;">
          <span style="font-size:0.75rem;font-weight:800;color:#e0f2fe;">🔤 ${t('Text / Schriftgröße', 'Text / Font Size')}</span>
          <span class="ql-insp-font-badge" id="ql-insp-lbl-fontScale">${Math.round(fs * 100)}%</span>
        </div>
        <input type="range" min="${MIN_FONT_SCALE.toFixed(2)}" max="${MAX_FONT_SCALE.toFixed(2)}" step="0.05" data-insp-range="fontScale" value="${fs.toFixed(2)}" />
        <div class="flex-between" style="font-size:0.63rem;color:var(--text-muted);">
          <span>75%</span>
          <span>${t('Unabhängig von Box-Größe', 'Independent of box size')}</span>
          <span>160%</span>
        </div>
      </div>

      <!-- Responsive Container Dimensions (Width & Height) -->
      <div class="ql-insp-dims-grid">
        <div class="form-group">
          <label class="form-label">
            <span>${t('Breite', 'Width')}</span>
            <span class="mono" id="ql-insp-lbl-w">${curW}px</span>
          </label>
          <input type="range" min="${bounds.minW}" max="${bounds.maxW}" step="4" data-insp-dim="w" value="${curW}" />
        </div>
        <div class="form-group">
          <label class="form-label">
            <span>${t('Höhe', 'Height')}</span>
            <span class="mono" id="ql-insp-lbl-h">${curH}px</span>
          </label>
          <input type="range" min="${bounds.minH}" max="${bounds.maxH}" step="4" data-insp-dim="h" value="${curH}" />
        </div>
      </div>

      <!-- Opacity & Auto-Compact -->
      <div class="form-group">
        <label class="form-label">
          <span>${t('Deckkraft', 'Opacity')}</span>
          <span class="mono" id="ql-insp-lbl-opacity">${Math.round(op * 100)}%</span>
        </label>
        <input type="range" min="0.20" max="1.00" step="0.05" data-insp-range="opacity" value="${op.toFixed(2)}" />
      </div>

      <div class="flex-between" style="gap:6px;">
        <label class="switch" style="font-size:0.73rem;">
          <input type="checkbox" data-insp-bool="autoCompact" ${autoCompact ? 'checked' : ''} />
          <span class="switch-track"></span>
          <span>${t('Auto-Kompakt', 'Auto-Compact')}</span>
        </label>
        <span class="ql-insp-reflow-pill" id="ql-insp-reflow">${esc(reflowLbl)}</span>
      </div>

      <div style="display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px;">
        <label class="switch" style="font-size:0.72rem;">
          <input type="checkbox" data-insp-bool="showHeader" ${w.showHeader !== false ? 'checked' : ''} />
          <span class="switch-track"></span>
          <span>${t('Header', 'Show Header')}</span>
        </label>
        <label class="switch" style="font-size:0.72rem;">
          <input type="checkbox" data-insp-bool="showBackground" ${w.showBackground !== false ? 'checked' : ''} />
          <span class="switch-track"></span>
          <span>${t('Hintergrund', 'Show Background')}</span>
        </label>
        <label class="switch" style="font-size:0.72rem;">
          <input type="checkbox" data-insp-bool="compactMode" ${w.compactMode ? 'checked' : ''} />
          <span class="switch-track"></span>
          <span>${t('Kompakt', 'Compact Mode')}</span>
        </label>
        ${def.hasMaxItems ? `
          <div style="display:flex;align-items:center;justify-content:space-between;gap:4px;">
            <span style="font-size:0.7rem;color:var(--text-secondary);">${t('Max. Einträge', 'Max Items')}</span>
            <input class="input mono" type="number" min="1" max="12" style="width:52px;padding:2px 5px;font-size:0.72rem;" data-insp-maxitems value="${Math.max(1, Number(w.maxItems) || 5)}" />
          </div>` : ''}
      </div>

      ${customSchema.length > 0 ? `
        <div style="border-top:1px solid rgba(148,163,184,0.16);padding-top:7px;display:flex;flex-direction:column;gap:6px;">
          <div class="ql-section-label"><span>⚙ ${t('Widget-Optionen', 'Widget Options')}</span></div>
          <div style="display:grid;grid-template-columns:1fr;gap:6px;">
            ${customSchema.map((opt) => {
              const oLabel = isEn ? opt.en : opt.de;
              const curVal = getOpt(w, opt.key, opt.defaultVal);
              if (opt.type === 'bool') {
                return `
                  <label class="switch" style="font-size:0.72rem;">
                    <input type="checkbox" data-insp-custom-bool="${esc(opt.key)}" ${curVal ? 'checked' : ''} />
                    <span class="switch-track"></span>
                    <span>${esc(oLabel)}</span>
                  </label>`;
              }
              if (opt.type === 'select') {
                return `
                  <div class="form-group">
                    <label class="form-label">${esc(oLabel)}</label>
                    <select class="select" style="padding:3px 7px;font-size:0.74rem;" data-insp-custom-val="${esc(opt.key)}">
                      ${opt.options.map((o) => `<option value="${esc(o.value)}" ${String(curVal) === String(o.value) ? 'selected' : ''}>${esc(isEn ? o.en : o.de)}</option>`).join('')}
                    </select>
                  </div>`;
              }
              return `
                <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
                  <span style="font-size:0.72rem;color:var(--text-secondary);">${esc(oLabel)}</span>
                  <input class="input mono" type="number" style="width:76px;padding:2px 6px;font-size:0.72rem;" min="${opt.min ?? 0}" max="${opt.max ?? 999999}" data-insp-custom-val="${esc(opt.key)}" value="${esc(curVal)}" />
                </div>`;
            }).join('')}
          </div>
        </div>` : ''}

      <div class="ql-insp-actions">
        <button type="button" class="btn btn-sm" data-insp-reset-size style="justify-content:center;">
          ⤢ ${t('Größe zurücksetzen', 'Reset Size')}
        </button>
        <button type="button" class="btn btn-sm" data-insp-reset style="justify-content:center;">
          ⌖ ${t('Alles zurücksetzen', 'Reset All')}
        </button>
      </div>
    </div>`;
}

// ==================== 4-CATEGORY 35-WIDGET OVERLAY PICKER MODAL ====================

function renderOverlayPickerModalHtml(widgets, ctx) {
  if (!ui.pickerOpen) return '';
  const t = ctx.t || ((de) => de);
  const isEn = ctx.state?.settings?.language === 'en';
  const totalCount = ALL_WIDGET_DEFS.length;
  const enabledCount = ALL_WIDGET_DEFS.filter((d) => widgets[d.id]?.enabled).length;
  const q = ui.pickerQuery.trim().toLowerCase();

  return `
    <div class="ql-picker-backdrop" data-ql-picker-backdrop>
      <div class="ql-picker-modal" role="dialog" aria-modal="true">
        <div class="ql-picker-header">
          <div style="display:flex;align-items:center;gap:8px;min-width:0;">
            <strong style="font-size:0.95rem;color:#f8fafc;">＋ ${t('Overlay hinzufügen', 'Add an overlay')}</strong>
            <span class="ql-count-pill">${enabledCount}/${totalCount}</span>
          </div>
          <div style="display:flex;align-items:center;gap:8px;">
            <input class="input" type="search" data-ql-picker-search value="${esc(ui.pickerQuery)}" placeholder="${t('Widgets filtern…', 'Filter widgets…')}" style="width:205px;font-size:0.8rem;" />
            <button type="button" class="btn btn-primary btn-sm btn-cta" data-ql-picker-close>${t('Fertig', 'Done')}</button>
          </div>
        </div>
        <div class="ql-picker-body">
          ${WIDGET_GROUPS.map((grp) => {
            const gLabel = isEn ? grp.labelEn : grp.labelDe;
            const visibleItems = grp.items.filter((it) => {
              if (!q) return true;
              return it.labelEn.toLowerCase().includes(q)
                || it.labelDe.toLowerCase().includes(q)
                || it.id.toLowerCase().includes(q);
            });
            if (visibleItems.length === 0) return '';
            const activeInGroup = grp.items.filter((it) => widgets[it.id]?.enabled).length;
            return `
              <div>
                <div class="ql-picker-cat-head">
                  <span>${esc(gLabel)} [${grp.items.length}]</span>
                  <span class="mono" style="color:var(--text-muted);">${activeInGroup}/${grp.items.length} ${t('aktiv', 'on')}</span>
                </div>
                <div class="ql-picker-grid">
                  ${visibleItems.map((it) => {
                    const isOn = Boolean(widgets[it.id]?.enabled);
                    const lbl = isEn ? it.labelEn : it.labelDe;
                    return `
                      <button type="button" class="ql-picker-item ${isOn ? 'active' : ''}" data-picker-toggle="${esc(it.id)}">
                        <span>${it.icon}</span>
                        <span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">${esc(lbl)}</span>
                        <span class="ql-picker-check">${isOn ? '✓' : '+'}</span>
                      </button>`;
                  }).join('')}
                </div>
              </div>`;
          }).join('')}
        </div>
      </div>
    </div>`;
}

// ==================== MAIN QUESTLOG EDITOR RENDER ====================

function renderRightOverlaysTabHtml(s, widgets, ctx) {
  const t = ctx.t || ((de) => de);
  const isEn = ctx.state?.settings?.language === 'en';
  const ov = s.overlay || {};
  const activeStyle = ov.stylePreset || 'Default';
  const updateRateMs = Number(ov.updateRateMs) || 100;
  const showGameButton = ov.showGameButton !== false;
  const globalUiScale = getGlobalUiScale(s);
  const globalOpacity = clamp(Number(ov.opacity) || 0.86, 0.25, 1.0);

  const enabledList = ALL_WIDGET_DEFS.filter((def) => widgets[def.id]?.enabled);
  const enabledCount = enabledList.length;

  // Build "On this layout" rows: all enabled widgets + any toggled-off via Eye during this session
  const listDefs = ALL_WIDGET_DEFS.filter((def) => widgets[def.id]?.enabled || ui.pinnedInList.has(def.id));

  // Build Layout dropdown options (Default, Raid DPS, PvP Abyss, Minimal + custom layouts)
  const activeLayoutId = String(ov.activeLayoutId || 'default-raid');
  const dropdownLayouts = [];
  const seenIds = new Set();
  for (const [id, meta] of Object.entries(QUICK_LAYOUT_DEFAULTS)) {
    dropdownLayouts.push({ id, label: isEn ? meta.labelEn : meta.labelDe });
    seenIds.add(id);
  }
  for (const ly of ui.layouts) {
    if (!ly?.id || seenIds.has(ly.id)) continue;
    dropdownLayouts.push({ id: ly.id, label: ly.name || ly.id });
    seenIds.add(ly.id);
  }

  const selectedW = ui.selectedWidgetId ? widgets[ui.selectedWidgetId] : null;
  const selectedDef = selectedW ? WIDGET_DEF_BY_ID.get(selectedW.id) : null;

  return `
    <!-- On this layout -->
    <div class="ql-section-head">
      <div class="ql-section-label">
        <span>${t('In diesem Layout', 'On this layout')}</span>
        <span class="ql-count-pill">${enabledCount}</span>
      </div>
      <select class="ql-layout-select" data-ql-layout-dropdown title="${t('Layout wechseln', 'Switch Layout')}">
        ${dropdownLayouts.map((ly) => `
          <option value="${esc(ly.id)}" ${activeLayoutId === ly.id ? 'selected' : ''}>${esc(ly.label)}</option>
        `).join('')}
      </select>
    </div>

    <div class="ql-active-list">
      ${listDefs.length === 0
        ? `<div class="text-muted" style="font-size:0.75rem;padding:10px 6px;text-align:center;">${t('Keine Overlays aktiv — klicke auf „+ Overlay hinzufügen“.', 'No active overlays — click "+ Add an overlay".')}</div>`
        : listDefs.map((def) => {
            const w = widgets[def.id];
            const isOn = Boolean(w?.enabled);
            const isSel = ui.selectedWidgetId === def.id;
            const lbl = isEn ? def.labelEn : def.labelDe;
            return `
              <div class="ql-active-row ${isSel ? 'is-selected' : ''} ${!isOn ? 'is-hidden' : ''}" data-ql-row="${esc(def.id)}">
                <span style="font-size:0.86rem;flex-shrink:0;">${def.icon}</span>
                <span class="ql-active-row-name">${esc(lbl)}</span>
                <button type="button" class="ql-icon-btn ${isOn ? '' : 'is-active'}" data-row-eye="${esc(def.id)}" title="${isOn ? t('Ausblenden', 'Hide') : t('Einblenden', 'Show')}">
                  ${isOn ? '👁' : '◌'}
                </button>
                <button type="button" class="ql-icon-btn ${isSel && ui.inspectorOpen ? 'is-active' : ''}" data-row-cfg="${esc(def.id)}" title="${t('Einstellungen', 'Widget Settings')}">⚙</button>
                <button type="button" class="ql-icon-btn is-danger" data-row-del="${esc(def.id)}" title="${t('Entfernen', 'Remove')}">🗑</button>
              </div>`;
          }).join('')}
    </div>

    <button type="button" class="ql-add-overlay-btn" data-ql-open-picker>
      <span>＋</span>
      <span>${t(`Overlay hinzufügen (${enabledCount}/${ALL_WIDGET_DEFS.length})`, `Add an overlay (${enabledCount}/${ALL_WIDGET_DEFS.length})`)}</span>
    </button>

    <!-- Compact Per-Widget Settings Inspector -->
    <div id="ql-inspector-slot">
      ${renderWidgetInspectorHtml(selectedW, selectedDef, ctx)}
    </div>

    <!-- ALL OVERLAYS -->
    <div class="ql-panel-box">
      <div class="ql-section-label"><span>${t('ALLE OVERLAYS', 'ALL OVERLAYS')}</span></div>

      <div class="form-group">
        <label class="form-label">
          <span>🔤 ${t('Globale Schrift- & UI-Größe', 'Global Font & UI Size')}</span>
          <button type="button" class="mono ql-scale-reset-chip" id="ql-lbl-scale" data-ov-reset-scale title="${t('Auf 100% zurücksetzen', 'Reset to 100%')}">${Math.round(globalUiScale * 100)}%</button>
        </label>
        <input type="range" min="0.75" max="1.50" step="0.05" data-ov-range="scale" value="${globalUiScale.toFixed(2)}" />
        <div class="flex-between" style="font-size:0.62rem;color:var(--text-muted);">
          <span>75%</span>
          <span>${t('Unabhängig von Box-Größen', 'Independent of box dimensions')}</span>
          <span>150%</span>
        </div>
      </div>

      <div class="form-group">
        <label class="form-label">
          <span>${t('Deckkraft', 'Opacity')}</span>
          <span class="mono" id="ql-lbl-opacity">${Math.round(globalOpacity * 100)}%</span>
        </label>
        <input type="range" min="0.25" max="1.00" step="0.05" data-ov-range="opacity" value="${globalOpacity.toFixed(2)}" />
      </div>

      <div class="form-group">
        <label class="form-label"><span>${t('Update-Rate', 'Update rate')}</span></label>
        <div class="ql-rate-pills">
          ${UPDATE_RATES.map((r) => `
            <button type="button" class="ql-rate-pill ${updateRateMs === r.ms ? 'active' : ''}" data-ov-rate="${r.ms}">${r.label}</button>
          `).join('')}
        </div>
      </div>

      <div class="form-group">
        <label class="form-label"><span>👁 ${t('Auto-Hide Modus', 'Auto-Hide Mode')}</span></label>
        <select class="select" data-ov-autohide style="font-size:0.75rem;padding:5px 8px;">
          ${AUTO_HIDE_MODES.map((m) => `
            <option value="${m.value}" ${normalizeAutoHideMode(ov.autoHideMode) === m.value ? 'selected' : ''}>${esc(isEn ? m.en : m.de)}</option>
          `).join('')}
        </select>
      </div>

      <label class="switch" style="font-size:0.75rem;margin-top:2px;" title="${t('Zeigt das Overlay ausschließlich im Spiel Aion 2 an und blendet es beim Alt-Tab sofort aus', 'Only displays the overlay inside Aion 2 and hides it immediately on Alt-Tab')}">
        <input type="checkbox" data-ov-bool="onlyShowInGame" ${ov.onlyShowInGame !== false ? 'checked' : ''} />
        <span class="switch-track"></span>
        <span>🎮 ${t('Nur im Spiel (Auto-Hide bei Alt-Tab)', 'Game-Only (Auto-Hide on Alt-Tab)')}</span>
      </label>

      <label class="switch" style="font-size:0.75rem;margin-top:2px;">
        <input type="checkbox" data-ov-bool="showGameButton" ${showGameButton ? 'checked' : ''} />
        <span class="switch-track"></span>
        <span>${t(`Button über dem Spiel (${esc(ov.hotkeyControls || s.overlayEditHotkey || 'Alt+E')})`, `Button over the game (${esc(ov.hotkeyControls || s.overlayEditHotkey || 'Alt+E')})`)}</span>
      </label>
    </div>

    <!-- OVERLAY SPAWN POPUPS (v7.14) -->
    ${(() => {
      const popOn = ov.timerPopupEnabled !== false;
      const popLead = Number(ov.timerPopupLeadSeconds) || 180;
      const popStay = Number(ov.timerPopupStayAfterSpawnSeconds) || 45;
      const popField = ov.timerPopupFieldBosses !== false;
      const popWorld = ov.timerPopupWorldBosses !== false;
      const popEvents = ov.timerPopupEvents !== false;
      const dis = popOn ? '' : 'disabled';
      return `
        <div class="ql-panel-box">
          <div class="ql-section-head" style="margin-bottom:2px;">
            <div class="ql-section-label"><span>🔔 ${t('SPAWN-POPUPS', 'SPAWN POPUPS')}</span></div>
            <span class="mono" style="font-size:0.65rem;color:${popOn ? '#4ade80' : 'var(--text-muted)'};">${popOn ? t('AN', 'ON') : t('AUS', 'OFF')}</span>
          </div>

          <label class="switch" style="font-size:0.74rem;">
            <input type="checkbox" data-ov-popup-bool="timerPopupEnabled" ${popOn ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span>${t('Boss- & Event-Popups im Overlay', 'Boss & Event Overlay Popups')}</span>
          </label>

          <div style="display:grid;grid-template-columns:1fr 1fr;gap:6px;${popOn ? '' : 'opacity:0.5;'}">
            <div class="form-group">
              <label class="form-label"><span>${t('Vorlauf', 'Lead Time')}</span></label>
              <select class="select mono" data-ov-popup-num="timerPopupLeadSeconds" style="font-size:0.72rem;padding:4px 6px;" ${dis}>
                <option value="60" ${popLead === 60 ? 'selected' : ''}>60s (1m)</option>
                <option value="180" ${popLead === 180 ? 'selected' : ''}>180s (3m)</option>
                <option value="300" ${popLead === 300 ? 'selected' : ''}>300s (5m)</option>
                <option value="600" ${popLead === 600 ? 'selected' : ''}>600s (10m)</option>
              </select>
            </div>
            <div class="form-group">
              <label class="form-label"><span>${t('Nach Spawn', 'Stay After')}</span></label>
              <select class="select mono" data-ov-popup-num="timerPopupStayAfterSpawnSeconds" style="font-size:0.72rem;padding:4px 6px;" ${dis}>
                <option value="30" ${popStay === 30 ? 'selected' : ''}>30s</option>
                <option value="45" ${popStay === 45 ? 'selected' : ''}>45s</option>
                <option value="60" ${popStay === 60 ? 'selected' : ''}>60s</option>
              </select>
            </div>
          </div>

          <div style="display:flex;flex-wrap:wrap;gap:5px;${popOn ? '' : 'opacity:0.5;'}">
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.68rem;padding:2px 7px;">
              <input type="checkbox" data-ov-popup-bool="timerPopupFieldBosses" ${popField ? 'checked' : ''} ${dis} />
              <span>👹 ${t('Fieldbosse', 'Field Bosses')}</span>
            </label>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.68rem;padding:2px 7px;">
              <input type="checkbox" data-ov-popup-bool="timerPopupWorldBosses" ${popWorld ? 'checked' : ''} ${dis} />
              <span>👑 ${t('World-Bosse', 'World Bosses')}</span>
            </label>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.68rem;padding:2px 7px;">
              <input type="checkbox" data-ov-popup-bool="timerPopupEvents" ${popEvents ? 'checked' : ''} ${dis} />
              <span>🌐 ${t('Events', 'Events')}</span>
            </label>
          </div>

          <div class="form-group" style="${popOn ? '' : 'opacity:0.5;'}">
            <label class="form-label">
              <span>⤢ ${t('Pop-up Skalierung', 'Pop-up Scale')}</span>
              <span class="mono" id="ql-lbl-timerPopupScale" style="color:#fde68a;">${Math.round(getTimerPopupScale(ov) * 100)}%</span>
            </label>
            <input type="range" min="${MIN_TIMER_POPUP_SCALE.toFixed(2)}" max="${MAX_TIMER_POPUP_SCALE.toFixed(2)}" step="0.05" data-ov-popup-scale value="${getTimerPopupScale(ov).toFixed(2)}" ${dis} />
          </div>

          <div style="display:grid;grid-template-columns:1fr auto;gap:6px;">
            <button type="button" class="btn btn-sm" data-action="test-timer-popup" ${ui.testingPopup ? 'disabled' : ''} style="justify-content:center;border-color:rgba(245,158,11,0.52);color:#fde68a;">
              🔔 ${ui.testingPopup ? t('Sende Popup…', 'Sending Popup…') : t('Test Spawn Popup', 'Test Spawn Popup')}
            </button>
            <button type="button" class="btn btn-sm" data-action="reset-timer-popup-pos" title="${t('Position & Größe auf Top-Center (100%) zurücksetzen', 'Reset position & scale to Top-Center (100%)')}">
              ⌖
            </button>
          </div>
        </div>
      `;
    })()}

    <!-- STYLE (2-column mini preview cards) -->
    <div class="stack" style="gap:6px;">
      <div class="ql-section-head">
        <div class="ql-section-label"><span>${t('STIL', 'STYLE')}</span></div>
        <span class="mono text-muted" style="font-size:0.68rem;">${esc(activeStyle)}</span>
      </div>
      <div class="ql-style-grid-2col">
        ${STYLE_PRESETS.map((st) => {
          const isAct = activeStyle.toLowerCase() === st.id.toLowerCase();
          return `
            <button type="button" class="ql-style-preview-card ${isAct ? 'active' : ''}" data-ov-style="${esc(st.id)}">
              <div class="ql-style-mini-hud" style="background:${st.bg};border-color:${st.border};border-radius:${Math.min(8, Math.round(st.radius * 0.65))}px;box-shadow:inset 0 1px 0 rgba(255,255,255,0.08), 0 4px 12px rgba(0,0,0,0.4);">
                <div style="display:flex;justify-content:space-between;align-items:center;padding-bottom:3px;border-bottom:1px solid ${st.border}44;">
                  <span style="display:inline-flex;align-items:center;gap:3px;">
                    <span style="width:5px;height:5px;border-radius:50%;background:${st.accent};box-shadow:0 0 5px ${st.accent};"></span>
                    <span style="width:32px;height:3px;border-radius:2px;background:${st.accent};opacity:0.92;"></span>
                  </span>
                  <span style="width:16px;height:3px;border-radius:2px;background:rgba(255,255,255,0.4);"></span>
                </div>
                <div class="ql-style-mini-bar" style="width:88%;background:linear-gradient(90deg,${st.bar1},${st.bar2}66);"></div>
                <div class="ql-style-mini-bar" style="width:64%;background:linear-gradient(90deg,${st.bar2}dd,${st.bar1}44);"></div>
                <div class="ql-style-mini-bar" style="width:42%;background:linear-gradient(90deg,${st.accent}99,transparent);"></div>
              </div>
              <div style="display:flex;align-items:center;justify-content:space-between;padding:2px 2px 0;">
                <span style="font-weight:700;">${esc(st.name)}</span>
                ${isAct ? `<span style="color:${st.accent};font-size:0.72rem;font-weight:800;">✓</span>` : `<span style="width:6px;height:6px;border-radius:50%;background:${st.border};opacity:0.65;"></span>`}
              </div>
            </button>`;
        }).join('')}
      </div>
    </div>`;
}

function renderRightLayoutsTabHtml(s, ctx) {
  const t = ctx.t || ((de) => de);
  const isEn = ctx.state?.settings?.language === 'en';
  const ov = s.overlay || {};

  return `
    <div class="ql-section-head">
      <div class="ql-section-label"><span>📐 ${t('Gespeicherte Layouts', 'Saved Layouts')}</span></div>
      <span class="ql-count-pill">${ui.layouts.length}</span>
    </div>

    <div class="stack" style="gap:6px;max-height:240px;overflow-y:auto;padding-right:2px;">
      ${ui.layoutsLoading && ui.layouts.length === 0
        ? `<div class="muted" style="font-size:0.78rem;">${t('Lade Layouts…', 'Loading layouts…')}</div>`
        : ui.layouts.length === 0
          ? Object.entries(QUICK_LAYOUT_DEFAULTS).map(([id, meta]) => {
              const isActive = (ov.activeLayoutId || 'default-raid') === id;
              return `
                <div class="ql-panel-box" style="padding:8px;border-color:${isActive ? 'rgba(59,130,246,0.65)' : 'var(--border-subtle)'};">
                  <div class="flex-between" style="gap:6px;">
                    <strong style="font-size:0.8rem;">${esc(isEn ? meta.labelEn : meta.labelDe)}</strong>
                    ${isActive
                      ? `<span class="badge badge-live" style="font-size:0.62rem;">✓ ${t('Aktiv', 'Active')}</span>`
                      : `<button type="button" class="btn btn-primary btn-xs" data-ly-activate="${esc(id)}">${t('Laden', 'Load')}</button>`}
                  </div>
                  <div class="text-muted" style="font-size:0.7rem;">${esc(isEn ? meta.descEn : meta.descDe)}</div>
                </div>`;
            }).join('')
          : ui.layouts.map((ly) => {
              const isActive = (ov.activeLayoutId || '') === ly.id;
              const loc = localizeLayoutMeta(ly, isEn);
              return `
                <div class="ql-panel-box" style="padding:8px;border-color:${isActive ? 'rgba(59,130,246,0.65)' : 'var(--border-subtle)'};">
                  <div class="flex-between" style="gap:6px;">
                    <div style="min-width:0;">
                      <strong style="font-size:0.8rem;">${esc(loc.name)}</strong>
                      ${isActive ? `<span class="badge badge-live" style="font-size:0.6rem;margin-left:4px;">✓ ${t('Aktiv', 'Active')}</span>` : ''}
                    </div>
                    <div style="display:flex;gap:4px;flex-shrink:0;">
                      ${!isActive ? `<button type="button" class="btn btn-primary btn-xs" data-ly-activate="${esc(ly.id)}">${t('Laden', 'Load')}</button>` : ''}
                      <button type="button" class="btn btn-xs" data-ly-copy="${esc(ly.shareCode || '')}" title="${t('A2OV- Share-Code kopieren', 'Copy A2OV- Share Code')}">📋</button>
                      <button type="button" class="btn btn-ghost btn-xs" data-ly-del="${esc(ly.id)}" style="color:#fda4af;">✕</button>
                    </div>
                  </div>
                  ${loc.description ? `<div class="text-muted" style="font-size:0.7rem;">${esc(loc.description)}</div>` : ''}
                </div>`;
            }).join('')}
    </div>

    <form data-save-layout-form class="ql-panel-box">
      <div class="ql-section-label"><span>💾 ${t('Eigenes Layout speichern', 'Save Custom Layout')}</span></div>
      <input class="input" name="name" required value="${esc(ui.newLayoutName)}" placeholder="${t('Layout-Name (z.B. Sanctuary Raid)', 'Layout name (e.g. Sanctuary Raid)')}" style="font-size:0.8rem;" />
      <input class="input" name="description" value="${esc(ui.newLayoutDesc)}" placeholder="${t('Kurzbeschreibung…', 'Short description…')}" style="font-size:0.78rem;" />
      <button type="submit" class="btn btn-primary btn-sm btn-cta" style="justify-content:center;">💾 ${t('Layout speichern', 'Save Layout')}</button>
    </form>

    <div class="ql-panel-box">
      <div class="ql-section-label"><span>📥 ${t('Share-Code Import / Export (A2OV / A2WL)', 'Share Code Import / Export (A2OV / A2WL)')}</span></div>
      <input class="input mono" data-import-code-inp value="${esc(ui.importCode)}" placeholder="A2OV-... / A2WL-..." style="font-size:0.76rem;" />
      <div style="display:flex;gap:6px;">
        <button type="button" class="btn btn-sm" data-import-code-btn style="flex:1;justify-content:center;">📥 ${t('Importieren', 'Import Code')}</button>
        <button type="button" class="btn btn-sm" data-export-active-code style="flex:1;justify-content:center;">📋 ${t('Aktuellen kopieren', 'Copy Active')}</button>
      </div>
    </div>

    <div class="ql-panel-box">
      <div class="ql-section-label"><span>⚙ ${t('In-Game Verhalten & Hotkeys', 'In-Game Behavior & Hotkeys')}</span></div>
      <div class="form-group">
        <label class="form-label"><span>👁 ${t('Auto-Hide Modus', 'Auto-Hide Mode')}</span></label>
        <select class="select" data-ov-autohide style="font-size:0.76rem;padding:5px 8px;">
          ${AUTO_HIDE_MODES.map((m) => `
            <option value="${m.value}" ${normalizeAutoHideMode(ov.autoHideMode) === m.value ? 'selected' : ''}>${esc(isEn ? m.en : m.de)}</option>
          `).join('')}
        </select>
      </div>

      <label class="switch" style="font-size:0.74rem;">
        <input type="checkbox" data-sim-menu ${ui.simulateMenuOpen ? 'checked' : ''} />
        <span class="switch-track"></span>
        <span>${t('Inventar/Menü-Vorschau testen', 'Preview Menu Open')}</span>
      </label>

      <div style="display:grid;grid-template-columns:1fr 1fr;gap:6px;">
        <div class="form-group">
          <label class="form-label"><span>${t('Edit Keybind', 'Edit Hotkey')}</span></label>
          <select class="select mono" data-hotkey="overlayEditHotkey" style="font-size:0.72rem;padding:4px 6px;">
            ${EDIT_HOTKEYS.map((hk) => `<option value="${hk}" ${(s.overlayEditHotkey || 'Alt+E') === hk ? 'selected' : ''}>${hk}</option>`).join('')}
          </select>
        </div>
        <div class="form-group">
          <label class="form-label"><span>${t('Toggle Keybind', 'Toggle Hotkey')}</span></label>
          <select class="select mono" data-hotkey="overlayToggleHotkey" style="font-size:0.72rem;padding:4px 6px;">
            ${TOGGLE_HOTKEYS.map((hk) => `<option value="${hk}" ${(s.overlayToggleHotkey || 'Ctrl+Shift+O') === hk ? 'selected' : ''}>${hk}</option>`).join('')}
          </select>
        </div>
      </div>

      <label class="switch" style="font-size:0.74rem;">
        <input type="checkbox" data-ov-bool="onlyShowInGame" ${ov.onlyShowInGame !== false ? 'checked' : ''} />
        <span class="switch-track"></span>
        <span>🎮 ${t('Nur im Spiel (Auto-Hide bei Alt-Tab)', 'Game-Only (Auto-Hide on Alt-Tab)')}</span>
      </label>

      <label class="switch" style="font-size:0.74rem;">
        <input type="checkbox" data-ov-bool="alwaysOnTop" ${ov.alwaysOnTop !== false ? 'checked' : ''} />
        <span class="switch-track"></span>
        <span>${t('Immer im Vordergrund', 'Always On Top')}</span>
      </label>

      <button type="button" class="btn btn-danger btn-sm btn-cta" data-action="reset-all-widgets" style="width:100%;justify-content:center;">
        ⌖ ${t(`Alle ${ALL_WIDGET_DEFS.length} Widgets zurücksetzen`, `Reset All ${ALL_WIDGET_DEFS.length} Widgets`)}
      </button>
    </div>`;
}

function renderFullLayoutsWorkspaceHtml(s, ctx) {
  const t = ctx.t || ((de) => de);
  const isEn = ctx.state?.settings?.language === 'en';
  const ov = s.overlay || {};
  const layoutCardsHtml = ui.layoutsLoading && ui.layouts.length === 0
    ? `<div class="empty-state">${t('Lade gespeicherte Overlay-Layouts…', 'Loading saved overlay layouts…')}</div>`
    : ui.layouts.length === 0
      ? Object.entries(QUICK_LAYOUT_DEFAULTS).map(([id, meta]) => {
          const isActive = (ov.activeLayoutId || 'default-raid') === id;
          return `
            <div class="panel ov-layout-card ${isActive ? 'is-active' : ''}">
              <div class="flex-between" style="gap:8px;">
                <strong style="font-size:0.9rem;">${esc(isEn ? meta.labelEn : meta.labelDe)}</strong>
                ${isActive
                  ? `<span class="badge badge-live" style="font-size:0.68rem;">✓ ${t('Aktiv', 'Active')}</span>`
                  : `<button type="button" class="btn btn-primary btn-xs" data-ly-activate="${esc(id)}">${t('Laden', 'Load')}</button>`}
              </div>
              <p class="muted" style="font-size:0.76rem;line-height:1.45;">${esc(isEn ? meta.descEn : meta.descDe)}</p>
              <div class="flex-between" style="margin-top:auto;padding-top:6px;border-top:1px solid var(--border-subtle);">
                <span class="pill mono" style="font-size:0.68rem;">${meta.enabledIds.length} Widgets</span>
                <button type="button" class="btn btn-xs" data-ov-viewmode="editor">🪟 ${t('Im Editor anpassen', 'Customize in Editor')}</button>
              </div>
            </div>`;
        }).join('')
      : ui.layouts.map((ly) => {
          const isActive = (ov.activeLayoutId || '') === ly.id;
          const loc = localizeLayoutMeta(ly, isEn);
          return `
            <div class="panel ov-layout-card ${isActive ? 'is-active' : ''}">
              <div class="flex-between" style="gap:8px;">
                <div style="min-width:0;display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                  <strong style="font-size:0.9rem;">${esc(loc.name)}</strong>
                  ${isActive ? `<span class="badge badge-live" style="font-size:0.66rem;">✓ ${t('Aktiv', 'Active')}</span>` : ''}
                </div>
                <div style="display:flex;gap:5px;flex-shrink:0;">
                  ${!isActive ? `<button type="button" class="btn btn-primary btn-xs" data-ly-activate="${esc(ly.id)}">${t('Laden', 'Load')}</button>` : ''}
                  <button type="button" class="btn btn-xs" data-ly-copy="${esc(ly.shareCode || '')}" title="${t('A2OV- Share-Code kopieren', 'Copy A2OV- Share Code')}">📋</button>
                  <button type="button" class="btn btn-ghost btn-xs" data-ly-del="${esc(ly.id)}" style="color:#fda4af;" title="${t('Löschen', 'Delete')}">✕</button>
                </div>
              </div>
              ${loc.description ? `<p class="muted" style="font-size:0.76rem;line-height:1.45;">${esc(loc.description)}</p>` : ''}
              <div class="flex-between" style="margin-top:auto;padding-top:6px;border-top:1px solid var(--border-subtle);">
                <span class="mono muted" style="font-size:0.68rem;">${ly.shareCode ? `${esc(String(ly.shareCode).slice(0, 18))}…` : 'Preset'}</span>
                <button type="button" class="btn btn-xs" data-ov-viewmode="editor">🪟 ${t('Im Editor öffnen', 'Open in Editor')}</button>
              </div>
            </div>`;
        }).join('');

  return `
    <div class="stack gap-md ov-layouts-workspace">
      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">⧉ ${t('Overlay-Layouts & Presets', 'Overlay Layouts & Presets')}</h2>
            <p class="card-subtitle">${t('Wechsle mit einem Klick zwischen Raid-, PvP-, Streamer- oder eigenen Layouts und teile Setups über A2OV-/A2WL-Codes.', 'Switch between Raid, PvP, Streamer, or custom layouts in one click and share setups via A2OV-/A2WL- codes.')}</p>
          </div>
          <div class="flex gap-sm">
            <span class="ql-count-pill">${ui.layouts.length || Object.keys(QUICK_LAYOUT_DEFAULTS).length}</span>
            <button type="button" class="btn btn-sm btn-primary" data-ov-viewmode="editor">🪟 ${t('Zum visuellen Editor', 'Back to Visual Editor')}</button>
          </div>
        </div>
        <div class="ov-layouts-grid">
          ${layoutCardsHtml}
        </div>
      </section>

      <div class="grid-3">
        <form data-save-layout-form class="card stack">
          <h3 class="card-title">💾 ${t('Aktuelles Layout speichern', 'Save Current Layout')}</h3>
          <p class="muted" style="font-size:0.76rem;">${t('Sichert alle aktiven Widgets, Positionen, Größen & Stile als wiederverwendbares Preset.', 'Saves all enabled widgets, positions, sizes & styles as a reusable preset.')}</p>
          <input class="input" name="name" required value="${esc(ui.newLayoutName)}" placeholder="${t('Layout-Name (z.B. Sanctuary Raid)', 'Layout name (e.g. Sanctuary Raid)')}" />
          <input class="input" name="description" value="${esc(ui.newLayoutDesc)}" placeholder="${t('Kurzbeschreibung…', 'Short description…')}" />
          <button type="submit" class="btn btn-primary btn-sm btn-cta" style="justify-content:center;margin-top:auto;">💾 ${t('Layout speichern', 'Save Layout')}</button>
        </form>

        <section class="card stack">
          <h3 class="card-title">📥 ${t('Share-Code Import / Export', 'Share Code Import / Export')}</h3>
          <p class="muted" style="font-size:0.76rem;">${t('Unterstützt vollständige Layout-Codes (A2OV-) und einzelne Widget-Pakete (A2WL-).', 'Supports full layout codes (A2OV-) and widget bundle codes (A2WL-).')}</p>
          <input class="input mono" data-import-code-inp value="${esc(ui.importCode)}" placeholder="A2OV-... / A2WL-..." />
          <div style="display:flex;gap:8px;margin-top:auto;">
            <button type="button" class="btn btn-sm btn-primary" data-import-code-btn style="flex:1;justify-content:center;">📥 ${t('Importieren', 'Import Code')}</button>
            <button type="button" class="btn btn-sm" data-export-active-code style="flex:1;justify-content:center;">📋 ${t('Aktuellen kopieren', 'Copy Active')}</button>
          </div>
        </section>

        <section class="card stack">
          <h3 class="card-title">⚙ ${t('In-Game Verhalten & Hotkeys', 'In-Game Behavior & Hotkeys')}</h3>
          <div class="form-group">
            <label class="form-label"><span>👁 ${t('Auto-Hide Modus', 'Auto-Hide Mode')}</span></label>
            <select class="select" data-ov-autohide>
              ${AUTO_HIDE_MODES.map((m) => `
                <option value="${m.value}" ${normalizeAutoHideMode(ov.autoHideMode) === m.value ? 'selected' : ''}>${esc(isEn ? m.en : m.de)}</option>
              `).join('')}
            </select>
          </div>
          <div class="grid-2" style="gap:8px;">
            <div class="form-group">
              <label class="form-label"><span>${t('Edit Keybind', 'Edit Hotkey')}</span></label>
              <select class="select mono" data-hotkey="overlayEditHotkey">
                ${EDIT_HOTKEYS.map((hk) => `<option value="${hk}" ${(s.overlayEditHotkey || 'Alt+E') === hk ? 'selected' : ''}>${hk}</option>`).join('')}
              </select>
            </div>
            <div class="form-group">
              <label class="form-label"><span>${t('Toggle Keybind', 'Toggle Hotkey')}</span></label>
              <select class="select mono" data-hotkey="overlayToggleHotkey">
                ${TOGGLE_HOTKEYS.map((hk) => `<option value="${hk}" ${(s.overlayToggleHotkey || 'Ctrl+Shift+O') === hk ? 'selected' : ''}>${hk}</option>`).join('')}
              </select>
            </div>
          </div>
          <label class="switch" style="font-size:0.78rem;">
            <input type="checkbox" data-ov-bool="onlyShowInGame" ${ov.onlyShowInGame !== false ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span>🎮 ${t('Nur im Spiel (Auto-Hide bei Alt-Tab)', 'Game-Only (Auto-Hide on Alt-Tab)')}</span>
          </label>
          <label class="switch" style="font-size:0.78rem;">
            <input type="checkbox" data-ov-bool="alwaysOnTop" ${ov.alwaysOnTop !== false ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span>${t('Immer im Vordergrund', 'Always On Top')}</span>
          </label>
          <button type="button" class="btn btn-danger btn-sm btn-cta" data-action="reset-all-widgets" style="width:100%;justify-content:center;margin-top:auto;">
            ⌖ ${t(`Alle ${ALL_WIDGET_DEFS.length} Widgets zurücksetzen`, `Reset All ${ALL_WIDGET_DEFS.length} Widgets`)}
          </button>
        </section>
      </div>
    </div>`;
}

function draw(container, ctx) {
  const t = ctx.t || ((de) => de);
  const s = ctx.state?.settings || {};
  const ov = s.overlay || (s.overlay = {});
  const widgets = ensureWidgetsMap(s);
  const simRunning = (ctx.state?.combat?.mode || '').toLowerCase() === 'simulator' && Boolean(ctx.state?.combat?.active);
  const snapToGrid = ov.snapToGrid !== false;
  const showGameButton = ov.showGameButton !== false;
  const activeMonitor = Number(ov.monitorIndex) || ui.monitor || 1;
  ui.monitor = activeMonitor;

  const enabledCount = ALL_WIDGET_DEFS.filter((d) => widgets[d.id]?.enabled).length;
  const pingMs = ui.livePingMs || Number(ctx.state?.livePing?.pingMs) || 13;
  const pingSig = renderSignalBarsHtml(pingMs);
  const overlayMasterOn = ov.enabled !== false;
  const isLocked = Boolean(ov.clickThrough);
  const isEditMode = !isLocked;
  ui.inGameEditActive = isEditMode;
  const editHotkey = ov.hotkeyControls || s.overlayEditHotkey || 'Alt+E';

  container.innerHTML = `
    <div data-ov-editor-root class="ql-editor-root">
      <!-- Unified Top Mode Bar (Overlay-Editor | Overlay-Layouts) + Quick Controls -->
      <div class="ql-topbar">
        <div class="ql-topbar-left">
          <div class="tabs ov-unified-tabs" role="tablist" aria-label="${t('Overlay Modus', 'Overlay Mode')}">
            <button type="button" class="tab-btn ${ui.viewMode === 'editor' ? 'active' : ''}" data-ov-viewmode="editor" role="tab" aria-selected="${ui.viewMode === 'editor'}">
              <span>🪟</span>
              <span>${t('Overlay-Editor', 'Overlay Editor')}</span>
            </button>
            <button type="button" class="tab-btn ${ui.viewMode === 'layouts' ? 'active' : ''}" data-ov-viewmode="layouts" role="tab" aria-selected="${ui.viewMode === 'layouts'}">
              <span>⧉</span>
              <span>${t('Overlay-Layouts', 'Overlay Layouts')}</span>
            </button>
          </div>
          <span class="ql-count-pill">${enabledCount}/${ALL_WIDGET_DEFS.length}</span>
          <label class="switch ql-master-switch ${overlayMasterOn ? 'is-on' : 'is-off'}" title="${t('In-Game Overlay Hauptschalter (An / Aus)', 'In-Game Overlay Master Switch (On / Off)')}">
            <input type="checkbox" data-action="toggle-overlay-master" ${overlayMasterOn ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span class="ql-master-label">${overlayMasterOn ? t('Overlay AN', 'Overlay ON') : t('Overlay AUS', 'Overlay OFF')}</span>
          </label>
        </div>

        ${ui.viewMode === 'editor' ? `
        <div class="ql-monitor-bar" role="group" aria-label="${t('Monitor auswählen', 'Select Monitor')}">
          ${[1, 2, 3].map((m) => `
            <button type="button" class="ql-monitor-btn ${activeMonitor === m ? 'active' : ''}" data-ov-monitor="${m}" title="${t(`Monitor ${m}`, `Monitor ${m}`)}">
              <span>${m}</span>
              ${activeMonitor === m ? `<span class="ql-monitor-count">${enabledCount}</span>` : ''}
            </button>
          `).join('')}
        </div>` : ''}

        <div class="ql-topbar-right">
          <button type="button" class="btn btn-sm ql-lock-btn ${isLocked ? 'is-locked' : 'is-unlocked'}" data-action="toggle-overlay-lock" title="${isLocked ? t('Overlay ist gesperrt (Klick-Durchlass aktiv) — klicken zum Entsperren', 'Overlay is locked (Click-through active) — click to unlock') : t('Overlay ist entsperrt — klicken zum Sperren', 'Overlay is unlocked — click to lock')}">
            <span>${isLocked ? '🔒' : '🔓'}</span>
            <span>${isLocked ? t('Gesperrt', 'Locked') : t('Entsperrt', 'Unlocked')}</span>
          </button>
          <button type="button" class="btn btn-sm ${simRunning ? 'btn-danger' : ''}" data-action="toggle-sim" title="${t('Kampf-Simulator für Live-Vorschau', 'Combat simulator for live preview')}">
            ${simRunning ? `■ ${t('Sim stoppen', 'Stop Sim')}` : `▶ ${t('Live-Sim', 'Live Sim')}`}
          </button>
          <button type="button" class="ql-edit-ingame-btn ${isEditMode ? 'active' : ''}" data-action="edit-ingame" title="${t(`In-Game Edit-Modus umschalten (${editHotkey})`, `Toggle In-Game Edit Mode (${editHotkey})`)}">
            <span class="ql-edit-dot"></span>
            <span>${isEditMode ? t(`Edit aktiv (${editHotkey})`, `Edit Active (${editHotkey})`) : t(`Im Spiel bearbeiten (${editHotkey})`, `Edit In-Game (${editHotkey})`)}</span>
          </button>
        </div>
      </div>

      ${ui.viewMode === 'layouts' ? renderFullLayoutsWorkspaceHtml(s, ctx) : `
      <!-- Main QuestLog 2-Column Workspace -->
      <div class="ql-editor-grid">
        <!-- LEFT: Clean Dark Fine-Grid 16:9 Canvas + Docked Bottom Controls (Zero Widget Overlap!) -->
        <div class="ql-stage-card ${overlayMasterOn ? '' : 'is-overlay-off'}">
          <div id="ql-stage" class="ql-stage">
            <div id="ql-canvas" class="ql-canvas" style="${overlayMasterOn ? '' : 'opacity:0.42;filter:grayscale(0.45);'}">
              <div class="ql-canvas-crosshair" aria-hidden="true"></div>
              ${renderCanvasWidgetsHtml(s, ctx)}
              ${showGameButton ? `
                <div style="position:absolute;right:12px;bottom:12px;z-index:45;padding:4px 10px;border-radius:999px;background:rgba(15,23,42,0.92);border:1px solid rgba(56,189,248,0.58);font-size:10.5px;font-family:var(--font-mono);color:#7dd3fc;pointer-events:none;box-shadow:0 4px 14px rgba(0,0,0,0.5);">
                  ⚙ ${esc(editHotkey)}
                </div>` : ''}
            </div>
          </div>
          ${!overlayMasterOn ? `
            <div class="ql-overlay-disabled-banner">
              <span>👁 ${t('In-Game Overlay ist deaktiviert — schalte „Overlay AN“ ein, um es im Spiel anzuzeigen.', 'In-Game Overlay is turned off — toggle "Overlay ON" to show it in-game.')}</span>
            </div>` : ''}

          <!-- Docked Bottom QuestLog Controls: - 100% + | Snap to grid | 1920x1080 | XX ms -->
          <div class="ql-canvas-hud">
            <div class="ql-canvas-hud-left">
              <div class="ql-hud-pill ql-zoom-pill">
                <button type="button" class="ql-zoom-btn" data-ql-zoom-step="-10" title="${t('Verkleinern', 'Zoom out')}">−</button>
                <button type="button" class="ql-zoom-val" id="ql-zoom-val" data-ql-zoom-reset title="${t('Auf 100% zurücksetzen', 'Reset zoom to 100%')}">${ui.zoomPct}%</button>
                <button type="button" class="ql-zoom-btn" data-ql-zoom-step="10" title="${t('Vergrößern', 'Zoom in')}">+</button>
              </div>

              <button type="button" class="ql-hud-pill ql-snap-pill ${snapToGrid ? 'active' : ''}" data-ql-toggle-snap title="${t('Am 16px-Raster einrasten', 'Snap to 16px grid')}">
                <span style="font-size:0.8rem;">⊞</span>
                <span>${t('Am Raster ausrichten', 'Snap to grid')}</span>
              </button>
            </div>

            <div class="ql-canvas-hud-right">
              <span class="ql-hud-pill mono" style="font-size:0.72rem;color:var(--text-muted);">1920 × 1080</span>
              <div class="ql-hud-pill ql-ping-pill" id="ql-hud-ping" title="${t('Live Server-Ping', 'Live Server Ping')}">
                ${pingSig.html}
                <span style="color:${pingSig.color};">${pingMs} ms</span>
              </div>
            </div>
          </div>
        </div>

        <!-- RIGHT: QuestLog Panel (Overlays | Layouts) -->
        <aside class="ql-panel">
          <div class="ql-panel-tabs">
            <button type="button" class="ql-panel-tab ${ui.rightTab === 'overlays' ? 'active' : ''}" data-ql-tab="overlays">
              ${t('Overlays', 'Overlays')}
            </button>
            <button type="button" class="ql-panel-tab ${ui.rightTab === 'layouts' ? 'active' : ''}" data-ql-tab="layouts">
              ${t('Layouts & Codes', 'Layouts & Codes')}
            </button>
          </div>

          ${ui.rightTab === 'overlays'
            ? renderRightOverlaysTabHtml(s, widgets, ctx)
            : renderRightLayoutsTabHtml(s, ctx)}
        </aside>
      </div>

      ${renderOverlayPickerModalHtml(widgets, ctx)}`}
    </div>
  `;

  if (ui.viewMode === 'editor') {
    computeAndApplyStageScale(container, ctx);
    attachWindowResizeListener(container, ctx);
  }
  wireEvents(container, ctx);
}

// ==================== SELECTION & INSPECTOR IN-PLACE UPDATES ====================

function updateSelectionVisuals(container, wid) {
  container.querySelectorAll('[data-ql-widget]').forEach((box) => {
    box.classList.toggle('is-selected', box.getAttribute('data-ql-widget') === wid);
  });
  container.querySelectorAll('[data-ql-row]').forEach((row) => {
    row.classList.toggle('is-selected', row.getAttribute('data-ql-row') === wid);
  });
  container.querySelectorAll('[data-row-cfg]').forEach((btn) => {
    btn.classList.toggle('is-active', btn.getAttribute('data-row-cfg') === wid && ui.inspectorOpen);
  });
}

function refreshInspectorSlot(container, ctx) {
  const slot = container.querySelector('#ql-inspector-slot');
  if (!slot) return;
  const s = ctx.state?.settings || {};
  const widgets = ensureWidgetsMap(s);
  const w = ui.selectedWidgetId ? widgets[ui.selectedWidgetId] : null;
  const def = w ? WIDGET_DEF_BY_ID.get(w.id) : null;
  slot.innerHTML = renderWidgetInspectorHtml(w, def, ctx);
  wireInspectorEvents(container, ctx);
}

// ==================== POINTERCAPTURE DRAGGING & 8-WAY RESPONSIVE BOX RESIZE ENGINE ====================

function wireCanvasInteractions(container, ctx) {
  const canvas = container.querySelector('#ql-canvas');
  if (!canvas) return;
  const isEn = ctx.state?.settings?.language === 'en';

  canvas.querySelectorAll('[data-ql-widget]').forEach((el) => {
    const wid = el.getAttribute('data-ql-widget');
    const def = WIDGET_DEF_BY_ID.get(wid);
    if (!def) return;

    // 1. 4-Corner L-Brackets (NW, NE, SW, SE) + 4 Edge Handles (N, S, E, W) Free-Form Responsive Box Resize
    el.querySelectorAll('[data-ql-resize]').forEach((handle) => {
      handle.addEventListener('pointerdown', (e) => {
        if (e.button !== 0 && e.pointerType === 'mouse') return;
        e.preventDefault();
        e.stopPropagation();

        const settings = ctx.state?.settings || {};
        const widgets = ensureWidgetsMap(settings);
        const w = widgets[wid];
        if (!w) return;

        handle.setPointerCapture(e.pointerId);
        ui.isInteracting = true;
        ui.selectedWidgetId = wid;
        ui.inspectorOpen = true;
        el.classList.add('is-resizing');
        updateSelectionVisuals(container, wid);

        const dir = handle.getAttribute('data-ql-resize') || 'se';
        const stageScale = ui.stageScale || 0.48;
        const globalScale = getGlobalUiScale(settings);
        const snapOn = settings.overlay?.snapToGrid !== false;
        const bounds = getWidgetBounds(def);

        const startClientX = e.clientX;
        const startClientY = e.clientY;
        const startX = Math.round(Number(w.x) || 0);
        const startY = Math.round(Number(w.y) || 0);
        const startW = clamp(Math.round(Number(w.w) || def.baseW), bounds.minW, bounds.maxW);
        const startH = clamp(Math.round(Number(w.h) || def.baseH), bounds.minH, bounds.maxH);
        const startRight = startX + startW;
        const startBottom = startY + startH;
        let changed = false;

        const onMove = (ev) => {
          const dx = (ev.clientX - startClientX) / stageScale;
          const dy = (ev.clientY - startClientY) / stageScale;

          if (def.isTimerPopup) {
            const startScale = clamp(Number(w.scale) || getTimerPopupScale(settings.overlay), MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE);
            const signedDx = dir.includes('w') ? -dx : (dir.includes('e') ? dx : 0);
            const signedDy = dir.includes('n') ? -dy : (dir.includes('s') ? dy : 0);
            const deltaScale = dir.includes('e') || dir.includes('w')
              ? (signedDx / TIMER_POPUP_BASE_W)
              : (signedDy / TIMER_POPUP_BASE_H);
            const nextScale = Math.round(clamp(startScale + deltaScale, MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) * 20) / 20;
            const nextW = Math.round(TIMER_POPUP_BASE_W * nextScale);
            const nextH = Math.round(TIMER_POPUP_BASE_H * nextScale);
            let nextX = dir.includes('w') ? (startRight - nextW) : startX;
            let nextY = dir.includes('n') ? (startBottom - nextH) : startY;
            nextX = Math.round(clamp(nextX, 0, Math.max(0, VIRTUAL_W - nextW)));
            nextY = Math.round(clamp(nextY, 0, Math.max(0, VIRTUAL_H - nextH)));

            if (Math.abs(nextScale - w.scale) >= 0.001 || nextX !== w.x || nextY !== w.y) {
              changed = true;
            }
            w.scale = nextScale;
            w.w = nextW;
            w.h = nextH;
            w.x = nextX;
            w.y = nextY;
            if (!settings.overlay) settings.overlay = {};
            settings.overlay.timerPopupScale = nextScale;
            if (!w._isAutoX || dir.includes('w')) {
              w._isAutoX = false;
              settings.overlay.timerPopupX = nextX;
            }
            settings.overlay.timerPopupY = nextY;

            applyWidgetGeometryDom(el, w, def, stageScale, globalScale);

            const scaleRng = container.querySelector('[data-ov-popup-scale]');
            const scaleLbl = container.querySelector('#ql-lbl-timerPopupScale');
            if (scaleRng) scaleRng.value = nextScale.toFixed(2);
            if (scaleLbl) scaleLbl.textContent = `${Math.round(nextScale * 100)}%`;

            const insp = container.querySelector(`[data-ql-inspector="${CSS.escape(wid)}"]`);
            if (insp) {
              const iRng = insp.querySelector('[data-insp-popup-scale]');
              const iLbl = insp.querySelector('#ql-insp-lbl-popupScale');
              const coords = insp.querySelector('#ql-insp-coords');
              if (iRng) iRng.value = nextScale.toFixed(2);
              if (iLbl) iLbl.textContent = `${Math.round(nextScale * 100)}%`;
              if (coords) coords.textContent = `${Math.round(nextScale * 100)}% · ${w._isAutoX ? `Auto · Y:${w.y}` : `X:${w.x} Y:${w.y}`}`;
            }
            return;
          }

          let newX = startX;
          let newY = startY;
          let newW = startW;
          let newH = startH;

          if (dir.includes('e')) {
            let rawW = startW + dx;
            if (snapOn) rawW = Math.round(rawW / SNAP_STEP) * SNAP_STEP;
            newW = clamp(rawW, bounds.minW, Math.min(bounds.maxW, VIRTUAL_W - startX));
          } else if (dir.includes('w')) {
            let rawX = startX + dx;
            if (snapOn) rawX = Math.round(rawX / SNAP_STEP) * SNAP_STEP;
            const maxAllowedW = Math.min(bounds.maxW, startRight);
            newW = clamp(startRight - rawX, bounds.minW, maxAllowedW);
            newX = startRight - newW;
          }

          if (dir.includes('s')) {
            let rawH = startH + dy;
            if (snapOn) rawH = Math.round(rawH / SNAP_STEP) * SNAP_STEP;
            newH = clamp(rawH, bounds.minH, Math.min(bounds.maxH, VIRTUAL_H - startY));
          } else if (dir.includes('n')) {
            let rawY = startY + dy;
            if (snapOn) rawY = Math.round(rawY / SNAP_STEP) * SNAP_STEP;
            const maxAllowedH = Math.min(bounds.maxH, startBottom);
            newH = clamp(startBottom - rawY, bounds.minH, maxAllowedH);
            newY = startBottom - newH;
          }

          newX = Math.round(clamp(newX, 0, Math.max(0, VIRTUAL_W - newW)));
          newY = Math.round(clamp(newY, 0, Math.max(0, VIRTUAL_H - newH)));
          newW = Math.round(newW);
          newH = Math.round(newH);

          if (newW !== w.w || newH !== w.h || newX !== w.x || newY !== w.y) {
            changed = true;
          }

          w.x = newX;
          w.y = newY;
          w.w = newW;
          w.h = newH;
          w.scale = 1.0;

          applyWidgetGeometryDom(el, w, def, stageScale, globalScale);

          // Live-update Inspector Width/Height sliders, coordinates & reflow pill if open for this widget
          const insp = container.querySelector(`[data-ql-inspector="${CSS.escape(wid)}"]`);
          if (insp) {
            const wInp = insp.querySelector('[data-insp-dim="w"]');
            const hInp = insp.querySelector('[data-insp-dim="h"]');
            const wLbl = insp.querySelector('#ql-insp-lbl-w');
            const hLbl = insp.querySelector('#ql-insp-lbl-h');
            const coords = insp.querySelector('#ql-insp-coords');
            const reflow = insp.querySelector('#ql-insp-reflow');
            if (wInp) wInp.value = String(newW);
            if (hInp) hInp.value = String(newH);
            if (wLbl) wLbl.textContent = `${newW}px`;
            if (hLbl) hLbl.textContent = `${newH}px`;
            if (coords) coords.textContent = `${newW}×${newH} · X:${w.x} Y:${w.y}`;
            if (reflow) reflow.textContent = getResponsiveModeLabel(w, isEn);
          }
        };

        const onEnd = async (ev) => {
          handle.removeEventListener('pointermove', onMove);
          handle.removeEventListener('pointerup', onEnd);
          handle.removeEventListener('pointercancel', onEnd);
          try { handle.releasePointerCapture(ev.pointerId); } catch {}
          el.classList.remove('is-resizing');
          ui.isInteracting = false;

          refreshInspectorSlot(container, ctx);
          if (changed) {
            await persistSingleWidget(ctx, wid);
          }
        };

        handle.addEventListener('pointermove', onMove);
        handle.addEventListener('pointerup', onEnd);
        handle.addEventListener('pointercancel', onEnd);
      });
    });

    // 2. Smooth 60fps PointerCapture Body Dragging
    el.addEventListener('pointerdown', (e) => {
      if (e.target.closest('[data-ql-resize]')) return;
      if (e.button !== 0 && e.pointerType === 'mouse') return;
      e.preventDefault();

      const settings = ctx.state?.settings || {};
      const widgets = ensureWidgetsMap(settings);
      const w = widgets[wid];
      if (!w) return;

      el.setPointerCapture(e.pointerId);
      ui.isInteracting = true;
      const prevSelected = ui.selectedWidgetId;
      ui.selectedWidgetId = wid;
      ui.inspectorOpen = true;
      el.classList.add('is-dragging');
      updateSelectionVisuals(container, wid);

      const stageScale = ui.stageScale || 0.48;
      const snapOn = settings.overlay?.snapToGrid !== false;
      const bounds = getWidgetBounds(def);
      const effW = clamp(Math.round(Number(w.w) || def.baseW), bounds.minW, bounds.maxW);
      const effH = clamp(Math.round(Number(w.h) || def.baseH), bounds.minH, bounds.maxH);

      const startClientX = e.clientX;
      const startClientY = e.clientY;
      const startX = Number(w.x) || 0;
      const startY = Number(w.y) || 0;
      let moved = false;

      const onMove = (ev) => {
        const dx = (ev.clientX - startClientX) / stageScale;
        const dy = (ev.clientY - startClientY) / stageScale;
        if (Math.abs(dx) > 1.5 || Math.abs(dy) > 1.5) moved = true;

        let nx = startX + dx;
        let ny = startY + dy;
        if (snapOn) {
          nx = Math.round(nx / SNAP_STEP) * SNAP_STEP;
          ny = Math.round(ny / SNAP_STEP) * SNAP_STEP;
        }
        nx = clamp(nx, 0, Math.max(0, VIRTUAL_W - effW));
        ny = clamp(ny, 0, Math.max(0, VIRTUAL_H - effH));

        w.x = Math.round(nx);
        w.y = Math.round(ny);
        if (def.isTimerPopup) {
          w._isAutoX = false;
          if (!settings.overlay) settings.overlay = {};
          settings.overlay.timerPopupX = w.x;
          settings.overlay.timerPopupY = w.y;
        }

        el.style.left = `${(w.x * stageScale).toFixed(2)}px`;
        el.style.top = `${(w.y * stageScale).toFixed(2)}px`;

        const fontScale = getWidgetFontScale(w);
        const fsTag = Math.round(fontScale * 100) !== 100 ? ` · A:${Math.round(fontScale * 100)}%` : '';
        const badge = el.querySelector('[data-ql-badge]');
        if (badge) {
          badge.textContent = def.isTimerPopup
            ? `🚨 ${Math.round((Number(w.scale) || 1.0) * 100)}% · ${w.x},${w.y}`
            : `${effW}×${effH} · ${w.x},${w.y}${fsTag}`;
        }
        const coords = container.querySelector('#ql-insp-coords');
        if (coords && ui.selectedWidgetId === wid) {
          coords.textContent = def.isTimerPopup
            ? `${Math.round((Number(w.scale) || 1.0) * 100)}% · X:${w.x} Y:${w.y}`
            : `${effW}×${effH} · X:${w.x} Y:${w.y}`;
        }
      };

      const onEnd = async (ev) => {
        el.removeEventListener('pointermove', onMove);
        el.removeEventListener('pointerup', onEnd);
        el.removeEventListener('pointercancel', onEnd);
        try { el.releasePointerCapture(ev.pointerId); } catch {}
        el.classList.remove('is-dragging');
        ui.isInteracting = false;

        if (ui.rightTab === 'overlays' && (prevSelected !== wid || !container.querySelector(`[data-ql-inspector="${CSS.escape(wid)}"]`))) {
          refreshInspectorSlot(container, ctx);
        }
        if (moved) {
          await persistSingleWidget(ctx, wid);
        }
      };

      el.addEventListener('pointermove', onMove);
      el.addEventListener('pointerup', onEnd);
      el.addEventListener('pointercancel', onEnd);
    });
  });
}

// ==================== INSPECTOR EVENT WIRING ====================

function wireInspectorEvents(container, ctx) {
  const insp = container.querySelector('[data-ql-inspector]');
  if (!insp) return;
  const wid = insp.getAttribute('data-ql-inspector');
  const def = WIDGET_DEF_BY_ID.get(wid);
  if (!def) return;
  const isEn = ctx.state?.settings?.language === 'en';
  const bounds = getWidgetBounds(def);

  const getWidgetAndBox = () => {
    const s = ctx.state?.settings || {};
    const map = ensureWidgetsMap(s);
    const w = map[wid];
    const box = container.querySelector(`[data-ql-widget="${CSS.escape(wid)}"]`);
    return { s, w, box };
  };

  insp.querySelector('[data-insp-close]')?.addEventListener('click', () => {
    ui.inspectorOpen = false;
    updateSelectionVisuals(container, ui.selectedWidgetId);
    refreshInspectorSlot(container, ctx);
  });

  if (def.isTimerPopup) {
    const scaleInp = insp.querySelector('[data-insp-popup-scale]');
    if (scaleInp) {
      scaleInp.addEventListener('input', () => {
        const { s, w, box } = getWidgetAndBox();
        if (!w) return;
        const nextScale = Math.round(clamp(Number(scaleInp.value) || 1.0, MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) * 100) / 100;
        if (!s.overlay) s.overlay = {};
        s.overlay.timerPopupScale = nextScale;
        w.scale = nextScale;
        w.w = Math.round(TIMER_POPUP_BASE_W * nextScale);
        w.h = Math.round(TIMER_POPUP_BASE_H * nextScale);
        if (w._isAutoX) {
          w.x = Math.round((VIRTUAL_W - w.w) / 2);
        } else {
          w.x = clamp(w.x, 0, Math.max(0, VIRTUAL_W - w.w));
        }
        w.y = clamp(w.y, 0, Math.max(0, VIRTUAL_H - w.h));
        const lbl = insp.querySelector('#ql-insp-lbl-popupScale');
        if (lbl) lbl.textContent = `${Math.round(nextScale * 100)}%`;
        const coords = insp.querySelector('#ql-insp-coords');
        if (coords) coords.textContent = `${Math.round(nextScale * 100)}% · ${w._isAutoX ? `Auto · Y:${w.y}` : `X:${w.x} Y:${w.y}`}`;
        const panelRng = container.querySelector('[data-ov-popup-scale]');
        const panelLbl = container.querySelector('#ql-lbl-timerPopupScale');
        if (panelRng) panelRng.value = nextScale.toFixed(2);
        if (panelLbl) panelLbl.textContent = `${Math.round(nextScale * 100)}%`;
        if (box) applyWidgetGeometryDom(box, w, def, ui.stageScale, getGlobalUiScale(s));
      });
      scaleInp.addEventListener('change', async () => {
        await persistSingleWidget(ctx, 'timer-popup');
      });
    }

    insp.querySelector('[data-insp-popup-reset]')?.addEventListener('click', async () => {
      await persistOverlayPopupPatchHelper(ctx, {
        timerPopupX: -1,
        timerPopupY: DEFAULT_TIMER_POPUP_Y,
        timerPopupScale: 1.0
      });
      draw(container, ctx);
    });

    insp.querySelector('[data-insp-test-popup]')?.addEventListener('click', async () => {
      await triggerTestSpawnPopupAction(container, ctx);
    });

    insp.querySelectorAll('[data-insp-popup-bool]').forEach((chk) => {
      chk.onchange = async () => {
        const key = chk.getAttribute('data-insp-popup-bool');
        if (!key) return;
        await persistOverlayPopupPatchHelper(ctx, { [key]: Boolean(chk.checked) });
        draw(container, ctx);
      };
    });

    insp.querySelectorAll('[data-insp-popup-num]').forEach((sel) => {
      sel.onchange = async () => {
        const key = sel.getAttribute('data-insp-popup-num');
        if (!key) return;
        const val = Math.max(1, parseInt(sel.value, 10) || (key === 'timerPopupLeadSeconds' ? 180 : 45));
        await persistOverlayPopupPatchHelper(ctx, { [key]: val });
        draw(container, ctx);
      };
    });
    return;
  }

  insp.querySelector('[data-insp-reset-size]')?.addEventListener('click', async () => {
    const { s, w, box } = getWidgetAndBox();
    if (!w) return;
    w.w = def.baseW;
    w.h = def.baseH;
    w.scale = 1.0;
    w.fontScale = 1.0;
    w.x = clamp(w.x, 0, Math.max(0, VIRTUAL_W - w.w));
    w.y = clamp(w.y, 0, Math.max(0, VIRTUAL_H - w.h));
    if (box) applyWidgetGeometryDom(box, w, def, ui.stageScale, getGlobalUiScale(s));
    refreshInspectorSlot(container, ctx);
    await persistSingleWidget(ctx, wid);
  });

  insp.querySelector('[data-insp-reset]')?.addEventListener('click', async () => {
    const { s, w, box } = getWidgetAndBox();
    if (!w) return;
    w.x = def.x;
    w.y = def.y;
    w.scale = 1.0;
    w.w = def.baseW;
    w.h = def.baseH;
    w.fontScale = 1.0;
    w.autoCompact = true;
    if (box) applyWidgetGeometryDom(box, w, def, ui.stageScale, getGlobalUiScale(s));
    refreshInspectorSlot(container, ctx);
    await persistSingleWidget(ctx, wid);
  });

  // Width & Height Sliders (real responsive box dimensions, zero font shrinkage!)
  insp.querySelectorAll('[data-insp-dim]').forEach((rng) => {
    const dim = rng.getAttribute('data-insp-dim'); // 'w' | 'h'
    rng.addEventListener('input', () => {
      const { s, w, box } = getWidgetAndBox();
      if (!w) return;
      const val = dim === 'w'
        ? clamp(Math.round(Number(rng.value) || def.baseW), bounds.minW, bounds.maxW)
        : clamp(Math.round(Number(rng.value) || def.baseH), bounds.minH, bounds.maxH);
      w[dim] = val;
      w.scale = 1.0;
      if (dim === 'w') w.x = clamp(w.x, 0, Math.max(0, VIRTUAL_W - w.w));
      if (dim === 'h') w.y = clamp(w.y, 0, Math.max(0, VIRTUAL_H - w.h));

      const lbl = insp.querySelector(`#ql-insp-lbl-${dim}`);
      if (lbl) lbl.textContent = `${val}px`;
      const coords = insp.querySelector('#ql-insp-coords');
      if (coords) coords.textContent = `${Math.round(w.w)}×${Math.round(w.h)} · X:${Math.round(w.x)} Y:${Math.round(w.y)}`;
      const reflow = insp.querySelector('#ql-insp-reflow');
      if (reflow) reflow.textContent = getResponsiveModeLabel(w, isEn);

      if (box) applyWidgetGeometryDom(box, w, def, ui.stageScale, getGlobalUiScale(s));
    });
    rng.addEventListener('change', async () => {
      await persistSingleWidget(ctx, wid);
    });
  });

  insp.querySelectorAll('[data-insp-range]').forEach((rng) => {
    const key = rng.getAttribute('data-insp-range');
    rng.addEventListener('input', () => {
      const { s, w, box } = getWidgetAndBox();
      if (!w) return;
      const rawVal = Number(rng.value);
      const val = key === 'fontScale'
        ? Math.round(clamp(rawVal || 1.0, MIN_FONT_SCALE, MAX_FONT_SCALE) * 100) / 100
        : clamp(rawVal || 0.86, 0.20, 1.0);
      w[key] = val;
      const lbl = insp.querySelector(`#ql-insp-lbl-${key}`);
      if (lbl) lbl.textContent = `${Math.round(val * 100)}%`;
      if (box) {
        if (key === 'fontScale') {
          applyWidgetGeometryDom(box, w, def, ui.stageScale, getGlobalUiScale(s));
        } else if (key === 'opacity') {
          const surface = box.querySelector('[data-ql-surface]');
          const preset = getStylePreset(s.overlay?.stylePreset || 'Default');
          const bgRgb = hexToRgbString(preset.bg || '#0b0f1a');
          if (surface && w.showBackground !== false) {
            surface.style.background = `rgba(${bgRgb}, ${clamp(val, 0.15, 1.0)})`;
          }
        }
      }
    });
    rng.addEventListener('change', async () => {
      await persistSingleWidget(ctx, wid);
    });
  });

  insp.querySelector('[data-insp-maxitems]')?.addEventListener('change', async (e) => {
    const { s, w, box } = getWidgetAndBox();
    if (!w) return;
    w.maxItems = Math.max(1, Math.min(12, Math.round(Number(e.target.value) || 5)));
    e.target.value = String(w.maxItems);
    if (box) {
      const content = box.querySelector('.ql-scale-content');
      if (content) {
        content.innerHTML = renderWidgetBody(w, def, s, getStylePreset(s.overlay?.stylePreset), ctx);
        fitVisibleListRows(content, w, def, getWidgetFontScale(w) * getGlobalUiScale(s));
      }
    }
    await persistSingleWidget(ctx, wid);
  });

  insp.querySelectorAll('[data-insp-bool]').forEach((chk) => {
    const key = chk.getAttribute('data-insp-bool');
    chk.addEventListener('change', async () => {
      const { s, w, box } = getWidgetAndBox();
      if (!w) return;
      w[key] = chk.checked;
      if (key === 'autoCompact') {
        w.customOptions = { ...(w.customOptions || {}), autoCompact: String(chk.checked) };
        if (box) applyWidgetGeometryDom(box, w, def, ui.stageScale, getGlobalUiScale(s));
        const reflow = insp.querySelector('#ql-insp-reflow');
        if (reflow) reflow.textContent = getResponsiveModeLabel(w, isEn);
        await persistSingleWidget(ctx, wid);
        return;
      }
      await persistSingleWidget(ctx, wid);
      draw(container, ctx);
    });
  });

  insp.querySelectorAll('[data-insp-custom-bool]').forEach((chk) => {
    const key = chk.getAttribute('data-insp-custom-bool');
    chk.addEventListener('change', async () => {
      const { s, w, box } = getWidgetAndBox();
      if (!w) return;
      w.customOptions = { ...(w.customOptions || {}), [key]: String(chk.checked) };
      if (box) {
        const content = box.querySelector('.ql-scale-content');
        if (content) {
          content.innerHTML = renderWidgetBody(w, def, s, getStylePreset(s.overlay?.stylePreset), ctx);
          fitVisibleListRows(content, w, def, getWidgetFontScale(w) * getGlobalUiScale(s));
        }
      }
      await persistSingleWidget(ctx, wid);
    });
  });

  insp.querySelectorAll('[data-insp-custom-val]').forEach((el) => {
    const key = el.getAttribute('data-insp-custom-val');
    el.addEventListener('change', async () => {
      const { s, w, box } = getWidgetAndBox();
      if (!w) return;
      w.customOptions = { ...(w.customOptions || {}), [key]: String(el.value) };
      if (box) {
        const content = box.querySelector('.ql-scale-content');
        if (content) {
          content.innerHTML = renderWidgetBody(w, def, s, getStylePreset(s.overlay?.stylePreset), ctx);
          fitVisibleListRows(content, w, def, getWidgetFontScale(w) * getGlobalUiScale(s));
        }
      }
      await persistSingleWidget(ctx, wid);
    });
  });
}

// ==================== ALL EDITOR CONTROLS WIRING ====================

async function applyQuickOrSavedLayout(layoutId, container, ctx) {
  const t = ctx.t || ((de) => de);
  const existing = ui.layouts.find((x) => x.id === layoutId);
  if (existing) {
    try {
      const res = await apiActivateLayout(ctx, layoutId);
      if (res?.settings) ctx.state.settings = res.settings;
      else {
        const fresh = await ctx.api?.getSettings?.();
        if (fresh) ctx.state.settings = fresh;
      }
      const freshWidgets = await (ctx.api?.getOverlayWidgets ? ctx.api.getOverlayWidgets() : fetch('/api/overlay/widgets').then((r) => r.json())).catch(() => null);
      if (freshWidgets) hydrateWidgetsFromServer(freshWidgets, ctx);
      ui.pinnedInList.clear();
      ensureWidgetsMap(ctx.state.settings);
      ctx.syncChrome?.();
      ctx.notify?.(t('Overlay-Layout geladen!', 'Overlay layout loaded!'), 'success');
      draw(container, ctx);
      return;
    } catch {
      // fall through to built-in quick preset if server activation fails
    }
  }

  const preset = QUICK_LAYOUT_DEFAULTS[layoutId];
  if (preset) {
    const next = structuredClone(ctx.state.settings);
    const map = ensureWidgetsMap(next);
    const enabledSet = new Set(preset.enabledIds);
    ui.pinnedInList.clear();
    for (const def of ALL_WIDGET_DEFS) {
      if (def.isTimerPopup) {
        map[def.id].enabled = next.overlay.timerPopupEnabled !== false;
      } else {
        map[def.id].enabled = enabledSet.has(def.id);
      }
      if (map[def.id].enabled) ui.pinnedInList.add(def.id);
    }
    next.overlay.activeLayoutId = layoutId;
    await pushOverlayWidgets(ctx, next);
    ctx.notify?.(t(`Layout „${preset.labelDe}“ aktiviert!`, `Layout "${preset.labelEn}" activated!`), 'success');
    draw(container, ctx);
  }
}

function wireEvents(container, ctx) {
  const t = ctx.t || ((de) => de);

  wireCanvasInteractions(container, ctx);
  wireInspectorEvents(container, ctx);

  // Escape closes 4-Category Overlay Picker
  if (ui.escHandler) {
    window.removeEventListener('keydown', ui.escHandler);
    ui.escHandler = null;
  }
  if (ui.pickerOpen) {
    ui.escHandler = (e) => {
      if (e.key === 'Escape' && ui.pickerOpen) {
        ui.pickerOpen = false;
        draw(container, ctx);
      }
    };
    window.addEventListener('keydown', ui.escHandler);
  }

  // Unified top mode tabs (Overlay-Editor | Overlay-Layouts)
  container.querySelectorAll('[data-ov-viewmode]').forEach((btn) => {
    btn.onclick = () => {
      const mode = btn.getAttribute('data-ov-viewmode') === 'layouts' ? 'layouts' : 'editor';
      ui.viewMode = mode;
      ui.rightTab = mode === 'layouts' ? 'layouts' : 'overlays';
      draw(container, ctx);
    };
  });

  // Top Monitor Selector (1, 2, 3)
  container.querySelectorAll('[data-ov-monitor]').forEach((btn) => {
    btn.onclick = async () => {
      const m = Number(btn.getAttribute('data-ov-monitor')) || 1;
      ui.monitor = m;
      const next = structuredClone(ctx.state.settings);
      next.overlay.monitorIndex = m;
      await pushOverlayWidgets(ctx, next);
      draw(container, ctx);
    };
  });

  // Top Master Overlay On/Off Switch (ONE clean idempotent command — never double-toggles!)
  container.querySelector('[data-action="toggle-overlay-master"]')?.addEventListener('change', async (e) => {
    if (ui.commandInFlight) return;
    ui.commandInFlight = true;
    try {
      const wantOn = Boolean(e.target.checked);
      if (!ctx.state.settings.overlay) ctx.state.settings.overlay = {};
      ctx.state.settings.overlay.enabled = wantOn;
      await sendInGameOverlayCommand(ctx, wantOn ? 'set-enabled:true' : 'set-enabled:false');
      ctx.syncChrome?.();
      ctx.notify?.(
        wantOn
          ? t('👁 In-Game Overlay aktiviert.', '👁 In-Game Overlay enabled.')
          : t('👁 In-Game Overlay deaktiviert.', '👁 In-Game Overlay disabled.'),
        wantOn ? 'success' : 'info'
      );
      draw(container, ctx);
    } finally {
      ui.commandInFlight = false;
    }
  });

  // Top Overlay Lock / Unlock Button (synced live with clickThrough, single REST request)
  container.querySelector('[data-action="toggle-overlay-lock"]')?.addEventListener('click', async () => {
    if (ui.commandInFlight) return;
    ui.commandInFlight = true;
    try {
      const res = ctx.api?.toggleOverlayLock
        ? await ctx.api.toggleOverlayLock()
        : await sendInGameOverlayCommand(ctx, 'toggle-lock');
      const nextLocked = Boolean(res?.clickThrough ?? !ctx.state.settings?.overlay?.clickThrough);
      if (ctx.state.settings?.overlay) {
        ctx.state.settings.overlay.clickThrough = nextLocked;
        if (!nextLocked) ctx.state.settings.overlay.enabled = true;
      }
      ui.inGameEditActive = !nextLocked;
      ctx.syncChrome?.();
      ctx.notify?.(
        nextLocked
          ? t('🔒 Overlay gesperrt (Klick-Durchlass aktiv).', '🔒 Overlay locked (Click-through active).')
          : t('🔓 Overlay entsperrt — frei verschiebbar.', '🔓 Overlay unlocked — drag freely.'),
        nextLocked ? 'warn' : 'success'
      );
      draw(container, ctx);
    } catch (err) {
      ctx.notify?.(err?.message || t('Sperren fehlgeschlagen.', 'Lock toggle failed.'), 'error');
    } finally {
      ui.commandInFlight = false;
    }
  });

  // Top "Edit In-Game (Alt+E)" toggle (real transparent HUD, single REST request)
  container.querySelector('[data-action="edit-ingame"]')?.addEventListener('click', async () => {
    if (ui.commandInFlight) return;
    ui.commandInFlight = true;
    try {
      const nextEdit = !ui.inGameEditActive;
      ui.inGameEditActive = nextEdit;
      await sendInGameOverlayCommand(ctx, 'toggle-edit');
      if (ctx.state.settings?.overlay) {
        if (nextEdit) ctx.state.settings.overlay.enabled = true;
        ctx.state.settings.overlay.clickThrough = !nextEdit;
      }
      ctx.syncChrome?.();
      ctx.notify?.(
        nextEdit
          ? t('In-Game Edit-Modus aktiviert (Alt+E zum Sperren).', 'In-Game Edit Mode enabled (Alt+E to lock).')
          : t('In-Game Edit-Modus gesperrt (Klick-Durchlass aktiv).', 'In-Game Edit Mode locked (Click-through active).'),
        'info'
      );
      draw(container, ctx);
    } finally {
      ui.commandInFlight = false;
    }
  });

  // Reset Global Font & UI Scale to 100%
  container.querySelector('[data-ov-reset-scale]')?.addEventListener('click', async () => {
    const next = structuredClone(ctx.state.settings);
    next.overlay.scale = 1.0;
    await pushOverlayWidgets(ctx, next);
    draw(container, ctx);
  });

  // Top Live Sim toggle
  container.querySelector('[data-action="toggle-sim"]')?.addEventListener('click', async () => {
    const running = (ctx.state?.combat?.mode || '').toLowerCase() === 'simulator' && Boolean(ctx.state?.combat?.active);
    try {
      if (running) {
        await ctx.api.stopSim();
        ctx.notify?.(t('Live-Sim gestoppt.', 'Live Sim stopped.'), 'info');
      } else {
        await ctx.api.startSim('Abyssal Forge: Ludra (10-Player Sanctuary)');
        ctx.notify?.(t('Live-Sim gestartet — Live-Daten streamen ans Overlay!', 'Live Sim started — streaming live data to the overlay!'), 'success');
      }
      setTimeout(async () => {
        if (container.querySelector('[data-ov-editor-root]')) {
          await fetchLiveOverlaySources(ctx);
          draw(container, ctx);
        }
      }, 350);
    } catch (err) {
      ctx.notify?.(err?.message || 'Sim failed', 'error');
    }
  });

  // Bottom-left Canvas Zoom (- 100% +)
  container.querySelectorAll('[data-ql-zoom-step]').forEach((btn) => {
    btn.onclick = () => {
      const delta = Number(btn.getAttribute('data-ql-zoom-step')) || 0;
      ui.zoomPct = clamp(ui.zoomPct + delta, MIN_ZOOM_PCT, MAX_ZOOM_PCT);
      computeAndApplyStageScale(container, ctx);
    };
  });
  container.querySelector('[data-ql-zoom-reset]')?.addEventListener('click', () => {
    ui.zoomPct = 100;
    computeAndApplyStageScale(container, ctx);
  });

  // Bottom-left Snap to grid pill
  container.querySelector('[data-ql-toggle-snap]')?.addEventListener('click', async () => {
    const next = structuredClone(ctx.state.settings);
    next.overlay.snapToGrid = !(next.overlay.snapToGrid !== false);
    await pushOverlayWidgets(ctx, next);
    draw(container, ctx);
  });

  // Right panel tabs (Overlays | Layouts)
  container.querySelectorAll('[data-ql-tab]').forEach((btn) => {
    btn.onclick = () => {
      ui.rightTab = btn.getAttribute('data-ql-tab') || 'overlays';
      draw(container, ctx);
    };
  });

  // Right panel Layout dropdown
  container.querySelector('[data-ql-layout-dropdown]')?.addEventListener('change', async (e) => {
    const id = e.target.value;
    if (id) await applyQuickOrSavedLayout(id, container, ctx);
  });

  // Active Overlays list rows
  container.querySelectorAll('[data-ql-row]').forEach((row) => {
    row.addEventListener('click', (e) => {
      if (e.target.closest('button')) return;
      const wid = row.getAttribute('data-ql-row');
      ui.selectedWidgetId = wid;
      ui.inspectorOpen = true;
      updateSelectionVisuals(container, wid);
      refreshInspectorSlot(container, ctx);
    });
  });

  // Row Eye toggle (hide/show without dropping from active list — single PUT /api/overlay/widgets/{id})
  container.querySelectorAll('[data-row-eye]').forEach((btn) => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      const wid = btn.getAttribute('data-row-eye');
      const map = ensureWidgetsMap(ctx.state.settings);
      if (map[wid]) {
        map[wid].enabled = !map[wid].enabled;
        ui.pinnedInList.add(wid);
      }
      draw(container, ctx);
      await persistSingleWidget(ctx, wid);
    };
  });

  // Row ⚙ Inspector button
  container.querySelectorAll('[data-row-cfg]').forEach((btn) => {
    btn.onclick = (e) => {
      e.stopPropagation();
      const wid = btn.getAttribute('data-row-cfg');
      if (ui.selectedWidgetId === wid && ui.inspectorOpen) {
        ui.inspectorOpen = false;
      } else {
        ui.selectedWidgetId = wid;
        ui.inspectorOpen = true;
      }
      updateSelectionVisuals(container, wid);
      refreshInspectorSlot(container, ctx);
    };
  });

  // Row 🗑 Trash / Remove button (single PUT /api/overlay/widgets/{id})
  container.querySelectorAll('[data-row-del]').forEach((btn) => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      const wid = btn.getAttribute('data-row-del');
      const map = ensureWidgetsMap(ctx.state.settings);
      if (map[wid]) map[wid].enabled = false;
      ui.pinnedInList.delete(wid);
      if (ui.selectedWidgetId === wid) {
        ui.selectedWidgetId = null;
        ui.inspectorOpen = false;
      }
      draw(container, ctx);
      await persistSingleWidget(ctx, wid);
    };
  });

  // Bright blue "+ Add an overlay (active/35)" button
  container.querySelector('[data-ql-open-picker]')?.addEventListener('click', () => {
    ui.pickerOpen = true;
    draw(container, ctx);
    container.querySelector('[data-ql-picker-search]')?.focus();
  });

  // 4-Category Overlay Picker modal controls
  container.querySelector('[data-ql-picker-close]')?.addEventListener('click', () => {
    ui.pickerOpen = false;
    draw(container, ctx);
  });
  container.querySelector('[data-ql-picker-backdrop]')?.addEventListener('click', (e) => {
    if (e.target.hasAttribute('data-ql-picker-backdrop')) {
      ui.pickerOpen = false;
      draw(container, ctx);
    }
  });
  container.querySelector('[data-ql-picker-search]')?.addEventListener('input', (e) => {
    ui.pickerQuery = e.target.value;
    const pos = e.target.selectionStart || ui.pickerQuery.length;
    draw(container, ctx);
    const inp = container.querySelector('[data-ql-picker-search]');
    if (inp) {
      inp.focus();
      try { inp.setSelectionRange(pos, pos); } catch {}
    }
  });
  container.querySelectorAll('[data-picker-toggle]').forEach((btn) => {
    btn.onclick = async () => {
      const wid = btn.getAttribute('data-picker-toggle');
      const map = ensureWidgetsMap(ctx.state.settings);
      if (map[wid]) {
        map[wid].enabled = !map[wid].enabled;
        if (map[wid].enabled) {
          ui.pinnedInList.add(wid);
          ui.selectedWidgetId = wid;
        } else {
          ui.pinnedInList.delete(wid);
        }
      }
      draw(container, ctx);
      await persistSingleWidget(ctx, wid);
    };
  });

  // ALL OVERLAYS: UI scale & Opacity sliders (live 60fps DOM update on input, persist on change!)
  container.querySelectorAll('[data-ov-range]').forEach((inp) => {
    const key = inp.dataset.ovRange;
    inp.addEventListener('input', () => {
      const val = Number(inp.value);
      const s = ctx.state.settings;
      s.overlay[key] = val;
      const lbl = container.querySelector(`#ql-lbl-${key}`);
      if (lbl) lbl.textContent = `${Math.round(val * 100)}%`;

      if (key === 'scale') {
        computeAndApplyStageScale(container, ctx);
      } else if (key === 'opacity') {
        const map = ensureWidgetsMap(s);
        const preset = getStylePreset(s.overlay?.stylePreset || 'Default');
        const bgRgb = hexToRgbString(preset.bg || '#0b0f1a');
        for (const w of Object.values(map)) w.opacity = val;
        container.querySelectorAll('[data-ql-widget]').forEach((box) => {
          const wid = box.getAttribute('data-ql-widget');
          const surface = box.querySelector('[data-ql-surface]');
          if (surface && map[wid]?.showBackground !== false) {
            surface.style.background = `rgba(${bgRgb}, ${clamp(val, 0.15, 1.0)})`;
          }
        });
      }
    });
    inp.addEventListener('change', async () => {
      const val = Number(inp.value);
      const next = structuredClone(ctx.state.settings);
      next.overlay[key] = val;
      if (key === 'opacity') {
        const map = ensureWidgetsMap(next);
        for (const w of Object.values(map)) w.opacity = val;
      }
      await pushOverlayWidgets(ctx, next);
    });
  });

  // ALL OVERLAYS: Update rate pills
  container.querySelectorAll('[data-ov-rate]').forEach((btn) => {
    btn.onclick = async () => {
      const ms = Number(btn.getAttribute('data-ov-rate')) || 100;
      const next = structuredClone(ctx.state.settings);
      next.overlay.updateRateMs = ms;
      await pushOverlayWidgets(ctx, next);
      draw(container, ctx);
    };
  });

  // ALL OVERLAYS: Boolean toggles (Game-Only, Button over the game, Always On Top)
  container.querySelectorAll('[data-ov-bool]').forEach((chk) => {
    chk.onchange = async () => {
      const key = chk.dataset.ovBool;
      const next = structuredClone(ctx.state.settings);
      next.overlay[key] = chk.checked;
      if (key === 'alwaysOnTop' || key === 'onlyShowInGame') {
        await ctx.saveSettings?.(next, { silent: true, rerender: false });
      } else {
        await pushOverlayWidgets(ctx, next);
      }
      draw(container, ctx);
    };
  });

  // STYLE 2-column mini preview cards
  container.querySelectorAll('[data-ov-style]').forEach((btn) => {
    btn.onclick = async () => {
      const styleId = btn.getAttribute('data-ov-style') || 'Default';
      const preset = getStylePreset(styleId);
      const next = structuredClone(ctx.state.settings);
      next.overlay.stylePreset = preset.id;
      next.overlay.backgroundHex = preset.bg;
      await pushOverlayWidgets(ctx, next);
      draw(container, ctx);
    };
  });

  // Auto-Hide Mode dropdown (off / minimized / fade / hide) — single PUT /api/settings
  container.querySelectorAll('[data-ov-autohide]').forEach((el) => {
    const handler = async () => {
      const val = normalizeAutoHideMode(el.tagName === 'SELECT' ? el.value : el.getAttribute('data-ov-autohide'));
      const next = structuredClone(ctx.state.settings);
      if (!next.overlay) next.overlay = {};
      next.overlay.autoHideMode = val;
      await ctx.saveSettings?.(next, { silent: true, rerender: false });
      draw(container, ctx);
    };
    if (el.tagName === 'SELECT') el.onchange = handler;
    else el.onclick = handler;
  });

  // OVERLAY SPAWN POPUP settings (v7.14 / v7.18 — persisted via PUT /api/overlay/settings)
  const persistOverlayPopupPatch = (patch) => persistOverlayPopupPatchHelper(ctx, patch);

  container.querySelectorAll('[data-ov-popup-bool]').forEach((chk) => {
    chk.onchange = async () => {
      const key = chk.getAttribute('data-ov-popup-bool');
      if (!key) return;
      await persistOverlayPopupPatch({ [key]: Boolean(chk.checked) });
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-ov-popup-num]').forEach((sel) => {
    sel.onchange = async () => {
      const key = sel.getAttribute('data-ov-popup-num');
      if (!key) return;
      const val = Math.max(1, parseInt(sel.value, 10) || (key === 'timerPopupLeadSeconds' ? 180 : 45));
      await persistOverlayPopupPatch({ [key]: val });
    };
  });

  const panelPopupScale = container.querySelector('[data-ov-popup-scale]');
  if (panelPopupScale) {
    panelPopupScale.addEventListener('input', () => {
      const s = ctx.state?.settings || {};
      if (!s.overlay) s.overlay = {};
      const nextScale = Math.round(clamp(Number(panelPopupScale.value) || 1.0, MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) * 100) / 100;
      s.overlay.timerPopupScale = nextScale;
      const lbl = container.querySelector('#ql-lbl-timerPopupScale');
      if (lbl) lbl.textContent = `${Math.round(nextScale * 100)}%`;

      const map = ensureWidgetsMap(s);
      const w = map['timer-popup'];
      const def = WIDGET_DEF_BY_ID.get('timer-popup');
      const box = container.querySelector('[data-ql-widget="timer-popup"]');
      if (w && def && box) {
        applyWidgetGeometryDom(box, w, def, ui.stageScale, getGlobalUiScale(s));
      }
      const inspRng = container.querySelector('[data-insp-popup-scale]');
      const inspLbl = container.querySelector('#ql-insp-lbl-popupScale');
      if (inspRng) inspRng.value = nextScale.toFixed(2);
      if (inspLbl) inspLbl.textContent = `${Math.round(nextScale * 100)}%`;
    });
    panelPopupScale.addEventListener('change', async () => {
      const nextScale = Math.round(clamp(Number(panelPopupScale.value) || 1.0, MIN_TIMER_POPUP_SCALE, MAX_TIMER_POPUP_SCALE) * 100) / 100;
      await persistOverlayPopupPatch({ timerPopupScale: nextScale });
    });
  }

  container.querySelector('[data-action="reset-timer-popup-pos"]')?.addEventListener('click', async () => {
    await persistOverlayPopupPatch({
      timerPopupX: -1,
      timerPopupY: DEFAULT_TIMER_POPUP_Y,
      timerPopupScale: 1.0
    });
    draw(container, ctx);
    ctx.notify?.(t('⌖ Timer Spawn Pop-up auf Top-Center (100%) zurückgesetzt.', '⌖ Timer Spawn Pop-up reset to Top-Center (100%).'), 'success');
  });

  container.querySelector('[data-action="test-timer-popup"]')?.addEventListener('click', async () => {
    await triggerTestSpawnPopupAction(container, ctx);
  });

  // Layouts tab controls
  container.querySelector('[data-sim-menu]')?.addEventListener('change', (e) => {
    ui.simulateMenuOpen = Boolean(e.target.checked);
    draw(container, ctx);
  });

  container.querySelectorAll('[data-hotkey]').forEach((sel) => {
    sel.onchange = async () => {
      const key = sel.getAttribute('data-hotkey');
      const next = structuredClone(ctx.state.settings);
      next[key] = sel.value;
      if (key === 'overlayEditHotkey') next.overlay.hotkeyControls = sel.value;
      await ctx.saveSettings?.(next, { silent: true, rerender: false });
      draw(container, ctx);
    };
  });

  container.querySelector('[data-action="reset-all-widgets"]')?.addEventListener('click', async () => {
    if (ui.commandInFlight) return;
    ui.commandInFlight = true;
    try {
      // Single clean POST /api/overlay/widgets/reset (resets overlay-widgets.json + settings.json + 1 SSE sync)
      const res = ctx.api?.resetOverlayWidgets
        ? await ctx.api.resetOverlayWidgets()
        : await fetch('/api/overlay/widgets/reset', { method: 'POST' }).then((r) => r.json());
      ui.pinnedInList.clear();
      ui.widgetPrefsCache.clear();
      ui.selectedWidgetId = null;
      ui.inspectorOpen = false;
      if (res?.settings) {
        ctx.state.settings = res.settings;
      }
      if (res?.layout) {
        hydrateWidgetsFromServer(res, ctx);
      } else {
        ensureWidgetsMap(ctx.state.settings);
      }
      await persistOverlayPopupPatchHelper(ctx, {
        timerPopupX: -1,
        timerPopupY: DEFAULT_TIMER_POPUP_Y,
        timerPopupScale: 1.0
      });
      ctx.syncChrome?.();
      draw(container, ctx);
      ctx.notify?.(t(`⌖ Alle ${ALL_WIDGET_DEFS.length} Widget-Positionen & Größen zurückgesetzt.`, `⌖ All ${ALL_WIDGET_DEFS.length} widget positions & sizes reset to default.`), 'success');
    } catch (err) {
      ctx.notify?.(err?.message || 'Reset failed', 'error');
    } finally {
      ui.commandInFlight = false;
    }
  });

  container.querySelectorAll('[data-ly-activate]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-ly-activate');
      if (id) await applyQuickOrSavedLayout(id, container, ctx);
    };
  });

  container.querySelectorAll('[data-ly-copy]').forEach((btn) => {
    btn.onclick = async () => {
      const code = btn.getAttribute('data-ly-copy') || '';
      if (!code) return;
      try {
        await navigator.clipboard.writeText(code);
        ctx.notify?.(t('Share-Code in Zwischenablage kopiert!', 'Share code copied to clipboard!'), 'success');
      } catch {
        window.prompt('Overlay Share Code:', code);
      }
    };
  });

  container.querySelector('[data-export-active-code]')?.addEventListener('click', async () => {
    const activeId = ctx.state.settings?.overlay?.activeLayoutId;
    const match = ui.layouts.find((l) => l.id === activeId) || ui.layouts[0];
    let code = match?.shareCode || ui.widgetShareCode || '';
    if (!code) {
      try {
        const res = ctx.api?.getOverlayWidgets ? await ctx.api.getOverlayWidgets() : await fetch('/api/overlay/widgets').then((r) => r.json());
        code = res?.layout?.shareCode || res?.shareCode || '';
        if (code) ui.widgetShareCode = code;
      } catch {}
    }
    if (!code) {
      ctx.notify?.(t('Speichere zuerst ein Layout, um einen Share-Code zu kopieren.', 'Save a layout first to copy a share code.'), 'warn');
      return;
    }
    try {
      await navigator.clipboard.writeText(code);
      ctx.notify?.(t('Aktiver Share-Code kopiert!', 'Active share code copied!'), 'success');
    } catch {
      window.prompt('Overlay Share Code:', code);
    }
  });

  container.querySelectorAll('[data-ly-del]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-ly-del');
      try {
        await apiDeleteLayout(ctx, id);
        ui.layouts = ui.layouts.filter((x) => x.id !== id);
        ctx.notify?.(t('Layout gelöscht.', 'Layout deleted.'), 'info');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'Delete failed', 'error');
      }
    };
  });

  const saveForm = container.querySelector('[data-save-layout-form]');
  if (saveForm) {
    saveForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(saveForm);
      const name = String(fd.get('name') || '').trim();
      const description = String(fd.get('description') || '').trim();
      if (!name) return;
      try {
        await apiCreateLayout(ctx, {
          name,
          description,
          accentColor: ctx.state.settings?.accentColor || '#818cf8',
          overlay: structuredClone(ctx.state.settings?.overlay || {})
        });
        ui.newLayoutName = '';
        ui.newLayoutDesc = '';
        ui.layouts = await fetchLayouts(ctx);
        ctx.notify?.(t(`Layout „${name}“ gespeichert!`, `Layout "${name}" saved!`), 'success');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'Save layout failed', 'error');
      }
    };
  }

  const impInp = container.querySelector('[data-import-code-inp]');
  if (impInp) impInp.oninput = () => { ui.importCode = impInp.value; };

  container.querySelector('[data-import-code-btn]')?.addEventListener('click', async () => {
    const code = (container.querySelector('[data-import-code-inp]')?.value || ui.importCode || '').trim();
    if (!code) {
      ctx.notify?.(t('Bitte einen A2OV- oder A2WL- Share-Code einfügen.', 'Please paste an A2OV- or A2WL- share code.'), 'warn');
      return;
    }
    try {
      const res = await apiImportCode(ctx, code);
      ui.importCode = '';
      if (res?.kind === 'widget') {
        if (res.settings) ctx.state.settings = res.settings;
        if (res.layout) hydrateWidgetsFromServer(res, ctx);
        ctx.syncChrome?.();
        ctx.notify?.(t('Widget-Layout (A2WL-) importiert & aktiviert!', 'Widget layout (A2WL-) imported & activated!'), 'success');
      } else {
        ui.layouts = await fetchLayouts(ctx);
        if (res?.layout?.id) {
          await applyQuickOrSavedLayout(res.layout.id, container, ctx);
          return;
        }
        ctx.notify?.(t('Overlay-Layout per Share-Code importiert!', 'Overlay layout imported from share code!'), 'success');
      }
      draw(container, ctx);
    } catch (err) {
      ctx.notify?.(t(`Ungültiger Share-Code: ${err.message}`, `Invalid share code: ${err.message}`), 'error');
    }
  });
}

// ==================== LIVE DATA POLLING (ZERO DOM TEARDOWN) ====================

async function fetchLiveOverlaySources(ctx) {
  const reg = ctx.state?.myCharacter?.region || ctx.state?.settings?.defaultRegion || 'eu';
  const lang = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';
  const safeJson = (url) => fetch(url).then((r) => (r.ok ? r.json() : null)).catch(() => null);

  const [tel, snap, ping, pvp, cl, tm, me] = await Promise.all([
    safeJson('/api/combat/telemetry'),
    safeJson('/api/combat/snapshot').then((d) => d || safeJson('/api/combat/state')),
    safeJson(`/api/servers/ping?region=${encodeURIComponent(reg)}`),
    safeJson('/api/pvp/state').then((d) => d || safeJson('/api/pvp')),
    safeJson(`/api/checklists?lang=${encodeURIComponent(lang)}`),
    safeJson(`/api/timers?lang=${encodeURIComponent(lang)}`),
    safeJson(`/api/character/me?lang=${encodeURIComponent(lang)}`).then((d) => d || safeJson(`/api/me?lang=${encodeURIComponent(lang)}`))
  ]);

  if (tel) ui.liveData.telemetry = tel;
  if (snap) ui.liveData.snapshot = snap;
  if (ping && Number(ping.pingMs) > 0) ui.livePingMs = Math.round(Number(ping.pingMs));
  if (pvp) ui.liveData.pvp = pvp;
  if (cl) ui.liveData.checklists = cl;
  if (Array.isArray(tm)) ui.liveData.timers = tm;
  if (me) ui.liveData.me = me;
}

// Refresh widget inner content & bottom-left ping pill in-place without rebuilding outer boxes!
function refreshLivePreviewInPlace(container, ctx) {
  if (ui.isInteracting) return;
  const s = ctx.state?.settings;
  if (!s) return;
  const widgets = ensureWidgetsMap(s);
  const preset = getStylePreset(s.overlay?.stylePreset || 'Default');
  const globalScale = getGlobalUiScale(s);

  container.querySelectorAll('[data-ql-content]').forEach((contentEl) => {
    const wid = contentEl.getAttribute('data-ql-content');
    const w = widgets[wid];
    const def = WIDGET_DEF_BY_ID.get(wid);
    if (w && def && w.enabled) {
      contentEl.innerHTML = renderWidgetBody(w, def, s, preset, ctx);
      fitVisibleListRows(contentEl, w, def, getWidgetFontScale(w) * globalScale);
    }
  });

  const pingHud = container.querySelector('#ql-hud-ping');
  if (pingHud) {
    const pingMs = ui.livePingMs || Number(ctx.state?.livePing?.pingMs) || 13;
    const sig = renderSignalBarsHtml(pingMs);
    pingHud.innerHTML = `${sig.html}<span style="color:${sig.color};">${pingMs} ms</span>`;
  }
}

function hydrateWidgetsFromServer(res, ctx) {
  const layout = res?.layout || res;
  const incoming = layout?.widgets;
  if (!incoming || !ctx.state?.settings?.overlay) return;
  const baseMap = ensureWidgetsMap(ctx.state.settings);

  const applyItem = (item, fallbackId) => {
    const id = item?.id || fallbackId;
    if (!id || !baseMap[id]) return;
    const def = WIDGET_DEF_BY_ID.get(id);
    if (!def) return;
    const bounds = getWidgetBounds(def);
    const rawOpts = item.options || item.customOptions;
    const opts = rawOpts && typeof rawOpts === 'object' ? { ...rawOpts } : {};

    const rawW = Number(item.w);
    const rawH = Number(item.h);
    const realW = clamp(
      Number.isFinite(rawW) && rawW >= 40 ? Math.round(rawW) : def.baseW,
      bounds.minW,
      bounds.maxW
    );
    const realH = clamp(
      Number.isFinite(rawH) && rawH >= 24 ? Math.round(rawH) : def.baseH,
      bounds.minH,
      bounds.maxH
    );

    const autoCompact = opts.autoCompact !== undefined
      ? String(opts.autoCompact).toLowerCase() !== 'false'
      : getAutoCompact(baseMap[id]);

    const rawX = Number(item.x);
    const rawY = Number(item.y);
    baseMap[id] = {
      ...baseMap[id],
      enabled: Boolean(item.enabled),
      x: clamp(Number.isFinite(rawX) ? Math.round(rawX) : baseMap[id].x, 0, Math.max(0, VIRTUAL_W - realW)),
      y: clamp(Number.isFinite(rawY) ? Math.round(rawY) : baseMap[id].y, 0, Math.max(0, VIRTUAL_H - realH)),
      w: realW,
      h: realH,
      scale: 1.0,
      opacity: clamp(Number(item.opacity) || Number(layout.opacity) || 0.86, 0.20, 1.0),
      fontScale: clamp(Number(item.fontScale || opts.fontScale) || baseMap[id].fontScale || 1.0, MIN_FONT_SCALE, MAX_FONT_SCALE),
      autoCompact,
      showHeader: item.showHeader !== undefined ? Boolean(item.showHeader) : (opts.showHeader !== undefined ? String(opts.showHeader) !== 'false' : (baseMap[id].showHeader !== false)),
      showBackground: item.showBackground !== undefined ? Boolean(item.showBackground) : (opts.showBackground !== undefined ? String(opts.showBackground) !== 'false' : (baseMap[id].showBackground !== false)),
      compactMode: item.compactMode !== undefined ? Boolean(item.compactMode) : (opts.compactMode !== undefined ? String(opts.compactMode) === 'true' : Boolean(baseMap[id].compactMode)),
      maxItems: Math.max(1, Math.min(12, Number(item.maxItems || opts.maxItems) || baseMap[id].maxItems || 5)),
      customOptions: opts
    };
    if (baseMap[id].enabled) ui.pinnedInList.add(id);
    cacheWidgetPrefs(baseMap[id]);
  };

  if (Array.isArray(incoming)) {
    for (const item of incoming) applyItem(item, null);
  } else if (typeof incoming === 'object') {
    for (const [k, v] of Object.entries(incoming)) applyItem(v, k);
  }

  if (layout.stylePreset) ctx.state.settings.overlay.stylePreset = layout.stylePreset;
  if (layout.uiScale) ctx.state.settings.overlay.scale = clamp(Number(layout.uiScale) || 1.0, 0.75, 1.50);
  if (layout.updateRateMs) ctx.state.settings.overlay.updateRateMs = layout.updateRateMs;
  if (layout.shareCode) ui.widgetShareCode = layout.shareCode;
  if (layout.activeMonitor) {
    ctx.state.settings.overlay.monitorIndex = layout.activeMonitor;
    ui.monitor = layout.activeMonitor;
  }
}

export function isOverlayEditorInteracting() {
  return Boolean(ui.isInteracting);
}

export function cleanupOverlayEditor() {
  if (ui.pollTimer) {
    clearInterval(ui.pollTimer);
    ui.pollTimer = null;
  }
  if (ui.resizeRaf) {
    cancelAnimationFrame(ui.resizeRaf);
    ui.resizeRaf = null;
  }
  if (ui.resizeHandler) {
    window.removeEventListener('resize', ui.resizeHandler);
    ui.resizeHandler = null;
  }
  if (ui.escHandler) {
    window.removeEventListener('keydown', ui.escHandler);
    ui.escHandler = null;
  }
  ui.pickerOpen = false;
  ui.simulateMenuOpen = false;
  ui.isInteracting = false;
}

export function renderOverlayEditor(container, ctx) {
  if (ctx.state?.overlayEditorInitialTab) {
    const wantLayouts = ctx.state.overlayEditorInitialTab === 'layouts';
    ui.viewMode = wantLayouts ? 'layouts' : 'editor';
    ui.rightTab = wantLayouts ? 'layouts' : 'overlays';
    ctx.state.overlayEditorInitialTab = null;
  }
  draw(container, ctx);

  // Sync live data if stale (>1.5s) and refresh in-place every 3s without interrupting drag/resize
  const nowMs = Date.now();
  if (nowMs - ui.lastLiveFetchMs > 1500) {
    ui.lastLiveFetchMs = nowMs;
    fetchLiveOverlaySources(ctx).then(() => {
      if (container.querySelector('[data-ov-editor-root]') && !ui.isInteracting) {
        refreshLivePreviewInPlace(container, ctx);
      }
    });
  }

  if (ui.pollTimer) clearInterval(ui.pollTimer);
  ui.pollTimer = setInterval(async () => {
    if (!container.querySelector('[data-ov-editor-root]')) {
      clearInterval(ui.pollTimer);
      ui.pollTimer = null;
      return;
    }
    if (ui.isInteracting) return;
    ui.lastLiveFetchMs = Date.now();
    await fetchLiveOverlaySources(ctx);
    if (container.querySelector('[data-ov-editor-root]') && !ui.isInteracting) {
      refreshLivePreviewInPlace(container, ctx);
    }
  }, 3000);

  if (!ui.widgetsSynced) {
    ui.widgetsSynced = true;
    (ctx.api?.getOverlayWidgets ? ctx.api.getOverlayWidgets() : fetch('/api/overlay/widgets').then((r) => r.json()))
      .then((res) => {
        hydrateWidgetsFromServer(res, ctx);
        if (container.querySelector('[data-ov-editor-root]') && !ui.isInteracting) {
          draw(container, ctx);
        }
      })
      .catch(() => {});
  }

  if (!ui.layoutsLoaded || nowMs - ui.lastLayoutsFetchMs > 15000) {
    ui.layoutsLoading = true;
    ui.lastLayoutsFetchMs = nowMs;
    fetchLayouts(ctx)
      .then((list) => {
        ui.layouts = Array.isArray(list) ? list : [];
        ui.layoutsLoaded = true;
        if (ctx.state) ctx.state.overlayLayouts = ui.layouts;
      })
      .catch(() => {})
      .finally(() => {
        ui.layoutsLoading = false;
        if (container.querySelector('[data-ov-editor-root]') && !ui.isInteracting) {
          draw(container, ctx);
        }
      });
  }
}
