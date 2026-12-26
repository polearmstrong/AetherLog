// Shared reactive client state, theme applicator, strict Aion 2 rarity mapper,
// Real Class Icon helpers, Human Neural Voice Playback, layout presets & UTC timer scheduler

export const AION2_CLASSES = [
  'Templar',
  'Gladiator',
  'Assassin',
  'Ranger',
  'Sorcerer',
  'Spiritmaster',
  'Cleric',
  'Chanter',
  'Brawler'
];

export const AION2_CLASS_ABBR = {
  Templar: 'TMP',
  Gladiator: 'GLD',
  Assassin: 'ASN',
  Ranger: 'RNG',
  Sorcerer: 'SOR',
  Spiritmaster: 'SPM',
  Elementalist: 'ELM',
  Cleric: 'CLR',
  Chanter: 'CHN',
  Brawler: 'BRW'
};

export const DEFAULT_CLASS_COLORS = {
  Templar: '#38bdf8',
  Gladiator: '#60a5fa',
  Assassin: '#f43f5e',
  Ranger: '#4ade80',
  Sorcerer: '#c084fc',
  Spiritmaster: '#2dd4bf',
  Elementalist: '#2dd4bf',
  Cleric: '#facc15',
  Chanter: '#f472b6',
  Brawler: '#f97316'
};

export const CLASS_LABELS = {
  gladiator: { de: 'Gladiator', en: 'Gladiator' },
  templar: { de: 'Templer', en: 'Templar' },
  assassin: { de: 'Assassine', en: 'Assassin' },
  ranger: { de: 'Jäger', en: 'Ranger' },
  sorcerer: { de: 'Zauberer', en: 'Sorcerer' },
  spiritmaster: { de: 'Beschwörer', en: 'Spiritmaster' },
  elementalist: { de: 'Beschwörer', en: 'Elementalist' },
  cleric: { de: 'Kleriker', en: 'Cleric' },
  chanter: { de: 'Kantor', en: 'Chanter' },
  brawler: { de: 'Brawler', en: 'Brawler' }
};

const CLASS_ICON_SLUGS = {
  gladiator: 'gladiator',
  gladi: 'gladiator',
  gl: 'gladiator',
  '11': 'gladiator',
  templar: 'templar',
  templer: 'templar',
  te: 'templar',
  '12': 'templar',
  assassin: 'assassin',
  assassine: 'assassin',
  as: 'assassin',
  '13': 'assassin',
  ranger: 'ranger',
  'jäger': 'ranger',
  jaeger: 'ranger',
  ra: 'ranger',
  '14': 'ranger',
  sorcerer: 'sorcerer',
  zauberer: 'sorcerer',
  so: 'sorcerer',
  '15': 'sorcerer',
  spiritmaster: 'spiritmaster',
  'beschwörer': 'spiritmaster',
  beschwoerer: 'spiritmaster',
  sm: 'spiritmaster',
  spm: 'spiritmaster',
  '16': 'spiritmaster',
  elementalist: 'elementalist',
  el: 'elementalist',
  cleric: 'cleric',
  kleriker: 'cleric',
  cl: 'cleric',
  '17': 'cleric',
  chanter: 'chanter',
  kantor: 'chanter',
  ch: 'chanter',
  '18': 'chanter',
  brawler: 'brawler',
  raufbold: 'brawler',
  brw: 'brawler',
  gt: 'brawler',
  gauntlet: 'brawler',
  '19': 'brawler'
};

export function getClassSlug(className) {
  const raw = String(className || '').trim().toLowerCase();
  if (!raw) return 'gladiator';
  if (CLASS_ICON_SLUGS[raw]) return CLASS_ICON_SLUGS[raw];
  for (const [key, slug] of Object.entries(CLASS_ICON_SLUGS)) {
    if (key.length > 2 && raw.includes(key)) return slug;
  }
  return 'gladiator';
}

export function getClassLabel(className, langOverride) {
  const raw = String(className || '').trim();
  if (!raw) return '';
  const slug = getClassSlug(raw);
  const entry = CLASS_LABELS[slug];
  if (!entry) return raw;
  const lang = String(langOverride || getActiveLanguage() || 'de').toLowerCase().startsWith('en') ? 'en' : 'de';
  return entry[lang] || raw;
}

/**
 * Resolve the official Aion 2 class icon PNG path (/assets/classes/{slug}.png).
 */
export function getClassIconUrl(className) {
  const slug = getClassSlug(className);
  return `/assets/classes/${slug}.png`;
}

/**
 * Render an authentic Aion 2 official class icon PNG with crisp framing.
 */
export function renderClassIcon(className, size = 20, extraClass = '') {
  const url = getClassIconUrl(className);
  const label = escapeHtml(getClassLabel(className) || className || 'Class');
  const px = Math.max(12, Math.min(72, Number(size) || 20));
  const cls = extraClass ? `class-icon-img ${extraClass}` : 'class-icon-img';
  return `<img src="${url}" alt="${label}" title="${label}" class="${cls}" width="${px}" height="${px}" style="width:${px}px;height:${px}px;" loading="lazy" decoding="async" />`;
}

export const NEURAL_VOICES = [
  { id: '', lang: 'auto', labelDe: 'Automatisch (Katja DE / Aria EN)', labelEn: 'Auto (Katja DE / Aria EN)' },
  { id: 'de-DE-KatjaNeural', lang: 'de', labelDe: 'Katja (Natural DE)', labelEn: 'Katja (Natural DE)' },
  { id: 'de-DE-ConradNeural', lang: 'de', labelDe: 'Conrad (Natural DE)', labelEn: 'Conrad (Natural DE)' },
  { id: 'en-US-AriaNeural', lang: 'en', labelDe: 'Aria (Natural EN)', labelEn: 'Aria (Natural EN)' },
  { id: 'en-US-GuyNeural', lang: 'en', labelDe: 'Guy (Natural EN)', labelEn: 'Guy (Natural EN)' }
];

export const THEME_PRESETS = [
  {
    id: 'abyss-violet',
    nameDe: 'Aether Obsidian',
    nameEn: 'Aether Obsidian',
    descDe: 'Ruhiges Obsidian-Navy & kühles Indigo',
    descEn: 'Calm obsidian-navy & refined indigo',
    defaultAccent: '#818cf8',
    swatchBg: 'linear-gradient(135deg, #090d16 0%, #151c2d 55%, #818cf8 100%)'
  },
  {
    id: 'elyos-gold',
    nameDe: 'Elyos Gold',
    nameEn: 'Elyos Gold',
    descDe: 'Tiefes Marine-Schiefer & himmlisches Gold',
    descEn: 'Deep navy-slate & celestial gold',
    defaultAccent: '#f59e0b',
    swatchBg: 'linear-gradient(135deg, #090d16 0%, #2a2417 55%, #f59e0b 100%)'
  },
  {
    id: 'asmodian-crimson',
    nameDe: 'Asmodian Crimson',
    nameEn: 'Asmodian Crimson',
    descDe: 'Obsidian-Anthrazit & Rubin-Akzent',
    descEn: 'Obsidian charcoal & crimson accent',
    defaultAccent: '#ef4444',
    swatchBg: 'linear-gradient(135deg, #0a0910 0%, #3a151c 55%, #ef4444 100%)'
  },
  {
    id: 'aether-cyan',
    nameDe: 'Aether Cyan',
    nameEn: 'Aether Cyan',
    descDe: 'Mitternachts-Teal & klares Eis-Cyan',
    descEn: 'Midnight teal & crisp ice cyan',
    defaultAccent: '#38bdf8',
    swatchBg: 'linear-gradient(135deg, #070e15 0%, #102a3b 55%, #38bdf8 100%)'
  },
  {
    id: 'obsidian-minimal',
    nameDe: 'Obsidian Minimal',
    nameEn: 'Obsidian Minimal',
    descDe: 'Mattes Neutral-Dunkel & klare Akzente',
    descEn: 'Pure matte neutral dark & crisp contrast',
    defaultAccent: '#e2e8f0',
    swatchBg: 'linear-gradient(135deg, #090a0d 0%, #22252d 60%, #e2e8f0 100%)'
  }
];

export const ATMOSPHERE_PRESETS = [
  {
    id: 'clean',
    nameDe: 'Clean (Standard)',
    nameEn: 'Clean (Default)',
    descDe: 'Klare, ruhige Obsidian-Fläche ohne Muster',
    descEn: 'Crisp, distraction-free dark obsidian surface',
    swatchBg: 'linear-gradient(145deg, #070a12 0%, #111827 100%)'
  },
  {
    id: 'atreia-mist',
    nameDe: 'Atreia Mist',
    nameEn: 'Atreia Mist',
    descDe: 'Geschichteter ätherischer Cyan- & Indigo-Schleier',
    descEn: 'Layered ethereal cyan & indigo Aether mist glow',
    swatchBg: 'radial-gradient(circle at 22% 24%, rgba(56,189,248,0.44), transparent 56%), radial-gradient(circle at 82% 72%, rgba(129,140,248,0.42), transparent 58%), radial-gradient(circle at 50% 96%, rgba(45,212,191,0.30), transparent 55%), #070c17'
  },
  {
    id: 'abyssal-nebula',
    nameDe: 'Abyssal Nebula',
    nameEn: 'Abyssal Nebula',
    descDe: 'Tiefer Sternennebel mit funkelnden Sternenpunkten',
    descEn: 'Rich deep-space nebula & drifting celestial starlight',
    swatchBg: 'radial-gradient(rgba(255,255,255,0.55) 1px, transparent 1px), radial-gradient(circle at 22% 28%, rgba(168,85,247,0.46), transparent 54%), radial-gradient(circle at 78% 72%, rgba(244,63,94,0.34), transparent 56%), #090613'
  },
  {
    id: 'sanctum-ember',
    nameDe: 'Sanctum Ember',
    nameEn: 'Sanctum Ember',
    descDe: 'Warmer goldener Horizont-Schimmer & Bernstein-Licht',
    descEn: 'Warm celestial gold horizon & molten amber veil',
    swatchBg: 'radial-gradient(circle at 22% 18%, rgba(251,191,36,0.46), transparent 56%), radial-gradient(circle at 80% 82%, rgba(234,88,12,0.34), transparent 56%), linear-gradient(130deg, rgba(254,240,138,0.14), transparent 55%), #120d08'
  },
  {
    id: 'empyrean-grid',
    nameDe: 'Empyrean Grid',
    nameEn: 'Empyrean Grid',
    descDe: 'Präzises architektonisches Sternenraster mit Aether-Glow',
    descEn: 'Precision architectural Empyrean grid with Aether aura',
    swatchBg: 'linear-gradient(rgba(129,140,248,0.28) 1px, transparent 1px), linear-gradient(90deg, rgba(129,140,248,0.28) 1px, transparent 1px), radial-gradient(circle at 50% 35%, rgba(56,189,248,0.28), transparent 65%), #070b14'
  }
];

export const LAYOUT_PRESETS = {
  'all-in-one': {
    id: 'all-in-one',
    labelDe: 'Kompakt',
    labelEn: 'Compact',
    descDe: 'Ruhige Übersicht: Shop/Odyle-Limits, Live DPS, Favoriten-Timer, Checkliste & Server-Status',
    descEn: 'Calm overview: Shop/Odyle Limits, Live DPS, Favorite Timers, Checklist & Server Status',
    widgets: [
      { id: 'shop-tracker', title: 'Shop, Odyle Energy & Limits', enabled: true, order: 0, span: 2 },
      { id: 'dps-live', title: 'Live DPS Meter', enabled: true, order: 1, span: 1 },
      { id: 'timers-next', title: 'Next Events & Bosses', enabled: true, order: 2, span: 1 },
      { id: 'checklists-quick', title: 'Daily & Weekly Checklist', enabled: true, order: 3, span: 1 },
      { id: 'server-status', title: 'Server Status', enabled: true, order: 4, span: 1 },
      { id: 'armory-pinned', title: 'Account Roster & Pins', enabled: false, order: 5, span: 1 },
      { id: 'builds-quick', title: 'Soul Binding & Pre-Builder', enabled: false, order: 6, span: 1 }
    ]
  },
  'raid-leader': {
    id: 'raid-leader',
    labelDe: 'Raid',
    labelEn: 'Raid',
    descDe: 'Fokus auf Live-DPS, Boss-/Siege-Timer & Server-Status',
    descEn: 'Focused on live DPS, boss/siege timers & server status',
    widgets: [
      { id: 'dps-live', title: 'Live DPS Meter', enabled: true, order: 0, span: 2 },
      { id: 'timers-next', title: 'Next Events & Bosses', enabled: true, order: 1, span: 1 },
      { id: 'server-status', title: 'Server Status', enabled: true, order: 2, span: 1 },
      { id: 'shop-tracker', title: 'Shop, Odyle Energy & Limits', enabled: false, order: 3, span: 2 },
      { id: 'armory-pinned', title: 'Account Roster & Pins', enabled: false, order: 4, span: 1 },
      { id: 'checklists-quick', title: 'Daily & Weekly Checklist', enabled: false, order: 5, span: 1 },
      { id: 'builds-quick', title: 'Soul Binding & Pre-Builder', enabled: false, order: 6, span: 1 }
    ]
  },
  'dps-focus': {
    id: 'dps-focus',
    labelDe: 'DPS Focus',
    labelEn: 'DPS Focus',
    descDe: 'Maximaler Fokus auf Kampf-Meter & Builds',
    descEn: 'Maximum focus on combat meter & builds',
    widgets: [
      { id: 'dps-live', title: 'Live DPS Meter', enabled: true, order: 0, span: 2 },
      { id: 'builds-quick', title: 'Soul Binding & Pre-Builder', enabled: true, order: 1, span: 1 },
      { id: 'timers-next', title: 'Next Events & Bosses', enabled: true, order: 2, span: 1 },
      { id: 'shop-tracker', title: 'Shop, Odyle Energy & Limits', enabled: false, order: 3, span: 2 },
      { id: 'armory-pinned', title: 'Account Roster & Pins', enabled: false, order: 4, span: 1 },
      { id: 'checklists-quick', title: 'Daily & Weekly Checklist', enabled: false, order: 5, span: 1 },
      { id: 'server-status', title: 'Server Status', enabled: false, order: 6, span: 1 }
    ]
  },
  'farming': {
    id: 'farming',
    labelDe: 'Farming',
    labelEn: 'Farming',
    descDe: 'Ideal für Shop-/Odyle-Limits, Shugo-Festivals, Bosse & Multi-Char Checklisten',
    descEn: 'Ideal for Shop/Odyle limits, Shugo festivals, bosses & multi-character checklists',
    widgets: [
      { id: 'shop-tracker', title: 'Shop, Odyle Energy & Limits', enabled: true, order: 0, span: 2 },
      { id: 'timers-next', title: 'Next Events & Bosses', enabled: true, order: 1, span: 1 },
      { id: 'checklists-quick', title: 'Daily & Weekly Checklist', enabled: true, order: 2, span: 1 },
      { id: 'server-status', title: 'Server Status', enabled: true, order: 3, span: 2 },
      { id: 'dps-live', title: 'Live DPS Meter', enabled: false, order: 4, span: 1 },
      { id: 'armory-pinned', title: 'Account Roster & Pins', enabled: false, order: 5, span: 1 },
      { id: 'builds-quick', title: 'Soul Binding & Pre-Builder', enabled: false, order: 6, span: 1 }
    ]
  }
};

export const DEFAULT_WIDGETS = LAYOUT_PRESETS['all-in-one'].widgets;

/**
 * STRICT Official Aion 2 Rarity Color Mapping.
 * PlayNC "Epic" and "Heroic" ALWAYS map to Heroic RED (#ef4444) — NEVER purple/pink!
 * Unique ALWAYS maps to GOLD (#f59e0b).
 * Special ALWAYS maps to CYAN (#38bdf8).
 * Rare ALWAYS maps to BLUE (#60a5fa).
 * Common ALWAYS maps to SLATE (#94a3b8).
 */
export function rarityInfo(rarity) {
  const raw = String(rarity || 'Common').trim().toLowerCase();
  if (raw === 'heroic' || raw === 'epic' || raw === 'mythic') {
    return {
      key: 'heroic',
      label: 'Heroic',
      cssClass: 'rarity-heroic',
      color: '#ef4444',
      bannerStart: '#dc2626',
      bannerEnd: '#7f1d1d',
      textColor: '#f87171',
      bg: 'rgba(239,68,68,0.14)',
      border: 'rgba(239,68,68,0.55)'
    };
  }
  if (raw === 'unique' || raw === 'fabled' || raw === 'radiant') {
    return {
      key: 'unique',
      label: 'Unique',
      cssClass: 'rarity-unique',
      color: '#f59e0b',
      bannerStart: '#d97706',
      bannerEnd: '#78350f',
      textColor: '#fbbf24',
      bg: 'rgba(245,158,11,0.14)',
      border: 'rgba(245,158,11,0.55)'
    };
  }
  if (raw === 'special' || raw === 'legend' || raw === 'legendary' || raw === 'strong') {
    return {
      key: 'special',
      label: 'Special',
      cssClass: 'rarity-special',
      color: '#38bdf8',
      bannerStart: '#0891b2',
      bannerEnd: '#164e63',
      textColor: '#7dd3fc',
      bg: 'rgba(56,189,248,0.14)',
      border: 'rgba(56,189,248,0.52)'
    };
  }
  if (raw === 'rare' || raw === 'superior' || raw === 'stirring') {
    return {
      key: 'rare',
      label: 'Rare',
      cssClass: 'rarity-rare',
      color: '#60a5fa',
      bannerStart: '#2563eb',
      bannerEnd: '#1e3a8a',
      textColor: '#93c5fd',
      bg: 'rgba(96,165,250,0.14)',
      border: 'rgba(96,165,250,0.5)'
    };
  }
  return {
    key: 'common',
    label: 'Common',
    cssClass: 'rarity-common',
    color: '#94a3b8',
    bannerStart: '#475569',
    bannerEnd: '#1e293b',
    textColor: '#cbd5e1',
    bg: 'rgba(148,163,184,0.10)',
    border: 'rgba(148,163,184,0.35)'
  };
}

/**
 * Map a Soul Binding Rate score (0..100) or tier string to authentic Aion 2 Rarity Tiers:
 * 0-39 Common (Slate) | 40-59 Rare (Blue) | 60-74 Special (Cyan) | 75-89 Unique (Gold) | 90-100 Heroic (Red)
 */
export function soulBindingTierInfo(scoreOrTier) {
  if (typeof scoreOrTier === 'number' && Number.isFinite(scoreOrTier)) {
    if (scoreOrTier >= 90) return rarityInfo('Heroic');
    if (scoreOrTier >= 75) return rarityInfo('Unique');
    if (scoreOrTier >= 60) return rarityInfo('Special');
    if (scoreOrTier >= 40) return rarityInfo('Rare');
    return rarityInfo('Common');
  }
  const s = String(scoreOrTier || '').trim().toLowerCase();
  if (s === 'heroic' || s === 'epic') return rarityInfo('Heroic');
  if (s === 'unique' || s === 'radiant') return rarityInfo('Unique');
  if (s === 'special' || s === 'strong') return rarityInfo('Special');
  if (s === 'rare' || s === 'stirring') return rarityInfo('Rare');
  return rarityInfo('Common');
}

/**
 * Render crisp 4-bar latency signal strength indicator (green <=55ms, amber <=115ms, red >115ms).
 */
export function renderSignalBars(pingMs) {
  const ms = Number(pingMs || 0);
  let level = 0;
  let tone = 'muted';
  if (ms > 0 && ms <= 55) {
    level = 4;
    tone = 'good';
  } else if (ms > 55 && ms <= 90) {
    level = 3;
    tone = 'good';
  } else if (ms > 90 && ms <= 140) {
    level = 2;
    tone = 'warn';
  } else if (ms > 140) {
    level = 1;
    tone = 'bad';
  }
  return `
    <span class="signal-bars signal-${tone}" aria-hidden="true">
      <i class="${level >= 1 ? 'on' : ''}"></i>
      <i class="${level >= 2 ? 'on' : ''}"></i>
      <i class="${level >= 3 ? 'on' : ''}"></i>
      <i class="${level >= 4 ? 'on' : ''}"></i>
    </span>
  `;
}

// ==================== STRICT NON-OVERLAPPING FIFO TEXT-TO-SPEECH QUEUE ====================

const TTS_DEDUP_WINDOW_MS = 12_000;
const TTS_ITEM_TIMEOUT_MS = 14_000;
const TTS_FETCH_TIMEOUT_MS = 6_000;
const TTS_GAP_MS = 380;
const TTS_MAX_QUEUE_LENGTH = 24;

const _ttsQueue = [];
let _ttsActive = false;
let _ttsCurrentAudio = null;
let _ttsCurrentBlobUrl = null;
let _ttsCurrentUtterance = null;
let _ttsCurrentNormKey = '';
let _ttsCurrentAbort = null;
let _ttsCurrentFinish = null;
let _ttsGapTimer = null;
let _ttsGapResolve = null;
let _ttsStopGen = 0;
const _ttsRecentMap = new Map();
let _chimeAudioCtx = null;
let _lastChimeAtMs = 0;

/**
 * Clamp and resolve the effective TTS/alert volume (0.0..1.0, default 0.85).
 */
export function getEffectiveVoiceVolume(override) {
  const candidate = override !== undefined && override !== null
    ? override
    : (state?.settings?.voiceVolume !== undefined && state?.settings?.voiceVolume !== null
        ? state.settings.voiceVolume
        : 0.85);
  const num = Number(candidate);
  if (!Number.isFinite(num)) return 0.85;
  return Math.max(0, Math.min(1, num));
}

/**
 * Update TTS voice volume live (including any currently playing Neural MP3 audio element).
 */
export function setLiveVoiceVolume(val) {
  const num = Number(val);
  const clamped = Number.isFinite(num) ? Math.max(0, Math.min(1, num)) : 0.85;
  if (state?.settings) {
    state.settings.voiceVolume = clamped;
  }
  if (_ttsCurrentAudio) {
    try {
      _ttsCurrentAudio.volume = clamped;
      if (clamped <= 0.001) {
        _ttsCurrentAudio.muted = true;
      } else {
        _ttsCurrentAudio.muted = false;
      }
    } catch {}
  }
  if (typeof window !== 'undefined' && typeof window.dispatchEvent === 'function') {
    try {
      window.dispatchEvent(new CustomEvent('aetherlog:voice-volume', { detail: clamped }));
    } catch {}
  }
  return clamped;
}

/**
 * Volume-aware gentle WebAudio chime (scales gain strictly by settings.voiceVolume).
 * Silently skips playback when volume <= 0.001.
 */
export function playAlertChime(volumeOverride) {
  const vol = getEffectiveVoiceVolume(volumeOverride);
  if (vol <= 0.001) return;

  const nowMs = Date.now();
  if (nowMs - _lastChimeAtMs < 1200) return;
  _lastChimeAtMs = nowMs;

  try {
    const AudioContextCtor = window.AudioContext || window.webkitAudioContext;
    if (!AudioContextCtor) return;
    if (!_chimeAudioCtx) _chimeAudioCtx = new AudioContextCtor();
    if (_chimeAudioCtx.state === 'suspended') {
      _chimeAudioCtx.resume().catch(() => {});
    }

    const now = _chimeAudioCtx.currentTime;
    const peakGain = Math.max(0.0002, 0.11 * vol);
    const notes = [587.33, 880.0]; // D5 -> A5 gentle chime
    notes.forEach((freq, i) => {
      const osc = _chimeAudioCtx.createOscillator();
      const gain = _chimeAudioCtx.createGain();
      osc.type = 'sine';
      osc.frequency.setValueAtTime(freq, now + i * 0.14);

      gain.gain.setValueAtTime(0.0001, now + i * 0.14);
      gain.gain.exponentialRampToValueAtTime(peakGain, now + i * 0.14 + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.0001, now + i * 0.14 + 0.42);

      osc.connect(gain);
      gain.connect(_chimeAudioCtx.destination);
      osc.start(now + i * 0.14);
      osc.stop(now + i * 0.14 + 0.45);
    });
  } catch {
    // Web Audio may be blocked until user interacts
  }
}

function _normalizeTtsKey(text) {
  return String(text || '').replace(/\s+/g, ' ').trim().toLowerCase();
}

function _pruneTtsRecentMap(nowMs = Date.now()) {
  for (const [k, ts] of _ttsRecentMap.entries()) {
    if (nowMs - ts >= TTS_DEDUP_WINDOW_MS) {
      _ttsRecentMap.delete(k);
    }
  }
}

function _cleanupCurrentAudio() {
  if (_ttsCurrentAudio) {
    try {
      _ttsCurrentAudio.onended = null;
      _ttsCurrentAudio.onerror = null;
      _ttsCurrentAudio.pause();
      _ttsCurrentAudio.removeAttribute('src');
      _ttsCurrentAudio.load?.();
    } catch {}
    _ttsCurrentAudio = null;
  }
  if (_ttsCurrentBlobUrl) {
    try { URL.revokeObjectURL(_ttsCurrentBlobUrl); } catch {}
    _ttsCurrentBlobUrl = null;
  }
}

function _sleepCancelable(ms, gen) {
  return new Promise((resolve) => {
    if (gen !== _ttsStopGen) {
      resolve();
      return;
    }
    _ttsGapResolve = resolve;
    _ttsGapTimer = setTimeout(() => {
      _ttsGapTimer = null;
      _ttsGapResolve = null;
      resolve();
    }, ms);
  });
}

/**
 * Immediately stops current voice playback and clears all queued voice alerts.
 * This is the ONLY place speechSynthesis.cancel() is invoked.
 */
export function stopVoiceQueue() {
  _ttsStopGen += 1;

  while (_ttsQueue.length > 0) {
    const dropped = _ttsQueue.shift();
    try { dropped?.resolve?.(false); } catch {}
  }

  if (_ttsCurrentAbort) {
    try { _ttsCurrentAbort.abort(); } catch {}
    _ttsCurrentAbort = null;
  }

  _cleanupCurrentAudio();

  if (typeof window !== 'undefined' && 'speechSynthesis' in window) {
    try { window.speechSynthesis.cancel(); } catch {}
  }
  _ttsCurrentUtterance = null;
  _ttsCurrentNormKey = '';

  if (_ttsCurrentFinish) {
    const fn = _ttsCurrentFinish;
    _ttsCurrentFinish = null;
    try { fn(false); } catch {}
  }

  if (_ttsGapTimer) {
    clearTimeout(_ttsGapTimer);
    _ttsGapTimer = null;
  }
  if (_ttsGapResolve) {
    const res = _ttsGapResolve;
    _ttsGapResolve = null;
    try { res(); } catch {}
  }
}

export function getVoiceQueueStatus() {
  return {
    active: _ttsActive,
    queued: _ttsQueue.length
  };
}

async function _playMp3Item(item, gen) {
  if (gen !== _ttsStopGen) return false;
  const vol = getEffectiveVoiceVolume(item.explicitVolume);
  if (vol <= 0.001) return true;

  const params = new URLSearchParams({ text: item.text, lang: item.lang });
  if (item.voice) params.set('voice', item.voice);
  const url = `/api/voice/speak?${params.toString()}`;

  const controller = typeof AbortController !== 'undefined' ? new AbortController() : null;
  _ttsCurrentAbort = controller;
  const fetchTimer = controller ? setTimeout(() => {
    try { controller.abort(); } catch {}
  }, TTS_FETCH_TIMEOUT_MS) : null;

  let blob = null;
  try {
    const res = await fetch(url, {
      headers: { Accept: 'audio/mpeg, audio/*' },
      signal: controller?.signal
    });
    if (fetchTimer) clearTimeout(fetchTimer);
    if (_ttsCurrentAbort === controller) _ttsCurrentAbort = null;

    if (gen !== _ttsStopGen) return false;
    if (!res.ok || res.status !== 200) return false;

    const ct = res.headers.get('content-type') || '';
    if (!ct.includes('audio') && !ct.includes('octet-stream')) return false;

    blob = await res.blob();
    if (!blob || blob.size <= 128 || gen !== _ttsStopGen) return false;
  } catch {
    if (fetchTimer) clearTimeout(fetchTimer);
    if (_ttsCurrentAbort === controller) _ttsCurrentAbort = null;
    return false;
  }

  return await new Promise((resolve) => {
    if (gen !== _ttsStopGen) {
      resolve(false);
      return;
    }

    const liveVol = getEffectiveVoiceVolume(item.explicitVolume);
    if (liveVol <= 0.001) {
      resolve(true);
      return;
    }

    let settled = false;
    let safetyTimer = null;
    const blobUrl = URL.createObjectURL(blob);
    const audio = new Audio(blobUrl);
    audio.volume = liveVol;
    _ttsCurrentBlobUrl = blobUrl;
    _ttsCurrentAudio = audio;

    const finish = (ok) => {
      if (settled) return;
      settled = true;
      if (safetyTimer) {
        clearTimeout(safetyTimer);
        safetyTimer = null;
      }
      if (_ttsCurrentFinish === finish) _ttsCurrentFinish = null;
      if (_ttsCurrentAudio === audio) {
        _cleanupCurrentAudio();
      } else {
        try {
          audio.onended = null;
          audio.onerror = null;
          audio.pause();
        } catch {}
        try { URL.revokeObjectURL(blobUrl); } catch {}
      }
      resolve(ok);
    };

    _ttsCurrentFinish = finish;
    audio.onended = () => finish(true);
    audio.onerror = () => finish(false);

    safetyTimer = setTimeout(() => finish(true), TTS_ITEM_TIMEOUT_MS);

    try {
      const playPromise = audio.play();
      if (playPromise && typeof playPromise.catch === 'function') {
        playPromise.catch(() => finish(false));
      }
    } catch {
      finish(false);
    }
  });
}

function _playSpeechSynthesisItem(item, gen) {
  if (gen !== _ttsStopGen) return Promise.resolve(false);
  const vol = getEffectiveVoiceVolume(item.explicitVolume);
  if (vol <= 0.001) return Promise.resolve(true);
  if (!item.text || typeof window === 'undefined' || !('speechSynthesis' in window)) {
    return Promise.resolve(false);
  }

  return new Promise((resolve) => {
    let settled = false;
    let safetyTimer = null;

    const finish = (ok) => {
      if (settled) return;
      settled = true;
      if (safetyTimer) {
        clearTimeout(safetyTimer);
        safetyTimer = null;
      }
      if (_ttsCurrentFinish === finish) _ttsCurrentFinish = null;
      if (_ttsCurrentUtterance === utterance) _ttsCurrentUtterance = null;
      resolve(ok);
    };

    let utterance;
    try {
      const synth = window.speechSynthesis;
      const effectiveLang = item.lang === 'en' ? 'en-US' : 'de-DE';
      const langPrefix = effectiveLang.slice(0, 2).toLowerCase();

      // IMPORTANT: NEVER call synth.cancel() here so an active utterance is never cut off mid-sentence!
      utterance = new SpeechSynthesisUtterance(String(item.text));
      utterance.lang = effectiveLang;
      utterance.rate = 1.02;
      utterance.pitch = 1.0;
      utterance.volume = vol;

      const voices = synth.getVoices ? synth.getVoices() : [];
      if (voices && voices.length > 0) {
        const preferred =
          voices.find(v => /online.*natural|natural/i.test(v.name || '') && v.lang?.toLowerCase() === effectiveLang.toLowerCase()) ||
          voices.find(v => /online.*natural|natural/i.test(v.name || '') && v.lang?.toLowerCase().startsWith(langPrefix)) ||
          voices.find(v => v.lang && v.lang.toLowerCase() === effectiveLang.toLowerCase()) ||
          voices.find(v => v.lang && v.lang.toLowerCase().startsWith(langPrefix));
        if (preferred) utterance.voice = preferred;
      }

      _ttsCurrentUtterance = utterance;
      _ttsCurrentFinish = finish;
      utterance.onend = () => finish(true);
      utterance.onerror = () => finish(false);

      safetyTimer = setTimeout(() => finish(true), TTS_ITEM_TIMEOUT_MS);
      synth.speak(utterance);
    } catch {
      finish(false);
    }
  });
}

async function _drainTtsQueue() {
  if (_ttsActive) return;
  _ttsActive = true;

  try {
    while (_ttsQueue.length > 0) {
      const item = _ttsQueue.shift();
      if (!item) continue;

      const gen = _ttsStopGen;
      _ttsCurrentNormKey = item.normKey;

      let played = false;
      try {
        played = await _playMp3Item(item, gen);
        if (!played && gen === _ttsStopGen) {
          played = await _playSpeechSynthesisItem(item, gen);
        }
      } catch {
        played = false;
      }

      if (gen === _ttsStopGen) {
        _ttsRecentMap.set(item.normKey, Date.now());
      }
      _ttsCurrentNormKey = '';
      try { item.resolve?.(played); } catch {}

      if (_ttsQueue.length > 0 && gen === _ttsStopGen) {
        await _sleepCancelable(TTS_GAP_MS, gen);
      }
    }
  } finally {
    _ttsActive = false;
    _ttsCurrentNormKey = '';
    if (_ttsQueue.length > 0) {
      _drainTtsQueue();
    }
  }
}

/**
 * Strict Non-Overlapping FIFO Neural Voice Queue (/api/voice/speak with WebView2 speechSynthesis fallback).
 * Guarantees zero overlap even when multiple alerts fire in the exact same millisecond.
 * Deduplicates identical alerts that are currently speaking, already queued, or finished within 12s (unless opts.force === true).
 */
export function speakAlert(text, opts = {}) {
  const cleanText = String(text || '').trim();
  if (!cleanText || typeof window === 'undefined') return Promise.resolve(false);

  const optsObj = typeof opts === 'string' ? { lang: opts } : (opts || {});
  const force = Boolean(optsObj.force);
  const normKey = _normalizeTtsKey(cleanText);
  if (!normKey) return Promise.resolve(false);

  const nowMs = Date.now();
  _pruneTtsRecentMap(nowMs);

  if (!force) {
    if (_ttsActive && _ttsCurrentNormKey === normKey) {
      return Promise.resolve(false);
    }
    if (_ttsQueue.some((q) => q.normKey === normKey)) {
      return Promise.resolve(false);
    }
    const lastSpokenAt = _ttsRecentMap.get(normKey);
    if (lastSpokenAt && (nowMs - lastSpokenAt) < TTS_DEDUP_WINDOW_MS) {
      return Promise.resolve(false);
    }
  }

  const lang = (optsObj.lang || state.settings?.language || 'de').toLowerCase().startsWith('en') ? 'en' : 'de';
  const configuredVoice = optsObj.voice !== undefined
    ? optsObj.voice
    : (state.settings?.preferredVoice || state.settings?.voiceName || '');
  const voice = configuredVoice || (lang === 'en' ? 'en-US-AriaNeural' : 'de-DE-KatjaNeural');
  const explicitVolume = optsObj.volume !== undefined && optsObj.volume !== null ? Number(optsObj.volume) : null;
  const vol = Math.max(0, Math.min(1, Number(optsObj?.volume ?? state.settings?.voiceVolume ?? 0.85)));
  const volume = Number.isFinite(vol) ? vol : 0.85;
  if (volume <= 0.001) return Promise.resolve(false);

  // Prevent runaway unbounded queues if something spams alerts
  while (_ttsQueue.length >= TTS_MAX_QUEUE_LENGTH) {
    const oldest = _ttsQueue.shift();
    try { oldest?.resolve?.(false); } catch {}
  }

  return new Promise((resolve) => {
    _ttsQueue.push({
      text: cleanText,
      normKey,
      lang,
      voice,
      volume,
      explicitVolume: Number.isFinite(explicitVolume) ? Math.max(0, Math.min(1, explicitVolume)) : null,
      force,
      resolve
    });
    _drainTtsQueue();
  });
}

// Backward-compatible export alias
export const speakVoiceAlert = speakAlert;

// ==================== PERSISTENT LANGUAGE GUARD (FIXES EN -> DE REVERT BUG) ====================

const LANG_STORAGE_KEY = 'aetherlog.lang';
let _langLockTarget = '';
let _langLockAtMs = 0;

function readStoredLanguage() {
  try {
    if (typeof window !== 'undefined') {
      const w = String(window.__aetherLang || '').trim().toLowerCase();
      if (w === 'en' || w === 'de') return w;
      const stored = String(window.localStorage?.getItem(LANG_STORAGE_KEY) || '').trim().toLowerCase();
      if (stored === 'en' || stored === 'de') return stored;
    }
  } catch {
    // ignore storage errors
  }
  return '';
}

export function createDefaultSettings() {
  const initialLang = readStoredLanguage() || 'de';
  return {
    language: initialLang,
    preferredVoice: '',
    voiceVolume: 0.85,
    theme: 'abyss-violet',
    atmosphere: 'clean',
    accentColor: '#818cf8',
    fontScale: 1.0,
    density: 'compact',
    glassOpacity: 0.92,
    startWithWindows: false,
    activePreset: 'all-in-one',
    defaultRegion: 'eu',
    defaultServer: 'Lumiel',
    gameClientPath: '',
    armoryEndpoints: {
      searchBaseUrl: 'https://api-search.plaync.com/aion2global/search/v2/character',
      infoBaseUrl: 'https://aion2.plaync.com/api/character/info',
      equipmentBaseUrl: 'https://aion2.plaync.com/api/character/equipment',
      cdnBaseUrl: 'https://assets.playnccdn.com',
      preferLiveApi: true
    },
    dashboardWidgets: structuredClone(LAYOUT_PRESETS['all-in-one'].widgets),
    overlay: {
      enabled: true,
      clickThrough: false,
      alwaysOnTop: true,
      posX: 32,
      posY: 120,
      width: 360,
      opacity: 0.85,
      scale: 1.0,
      maxRows: 6,
      showDpsModule: true,
      showTimerModule: true,
      showHpsColumn: true,
      showCritColumn: true,
      showTotalColumn: true,
      showClassBadge: true,
      barStyle: 'gradient',
      backgroundHex: '#0b0d17',
      autoHideMode: 'fade',
      menuFadeOpacity: 0.14,
      showFavoriteTimersOnly: true,
      showShopAdvisorModule: false,
      showSkillIcons: true,
      activeLayoutId: 'default-raid',
      updateRateMs: 100,
      snapToGrid: true,
      showGameButton: true,
      stylePreset: 'Default',
      monitorIndex: 1,
      hotkeyControls: 'Alt+E',
      timerPopupEnabled: true,
      timerPopupLeadSeconds: 180,
      timerPopupStayAfterSpawnSeconds: 45,
      timerPopupFieldBosses: true,
      timerPopupWorldBosses: true,
      timerPopupEvents: true,
      timerPopupX: -1,
      timerPopupY: 24,
      timerPopupScale: 1.0,
      widgets: {}
    },
    classColors: { ...DEFAULT_CLASS_COLORS },
    soundAlertsEnabled: true,
    voiceAlertsEnabled: true,
    alertLeadMinutes: 5,
    autoStartNpcap: true,
    legionAutoScan: false,
    autoScanLegionOnArmory: true,
    combatIdleResetSeconds: 12,
    overlayEditHotkey: 'Ctrl+Shift+L',
    overlayToggleHotkey: 'Ctrl+Shift+O',
    quickSearchHotkey: 'Ctrl+K',
    navBackHotkey: 'Alt+Left',
    combatResetHotkey: 'Ctrl+Shift+R'
  };
}

export const state = {
  settings: createDefaultSettings(),
  languageRevision: 0,
  livePing: {
    region: 'eu',
    pingMs: 0,
    targetHost: '',
    measuredAtUtc: '',
    status: 'pending'
  },
  health: {
    status: 'connecting',
    version: '7.20.0',
    edition: 'user',
    isAdminClient: false,
    npcapAvailable: false,
    npcapPath: '',
    isAdmin: false,
    overlayRunning: false,
    serverTimeUtc: ''
  },
  combat: {
    mode: 'idle',
    active: false,
    encounterName: 'Ready',
    activeDevice: '',
    durationSeconds: 0,
    partyTotalDamage: 0,
    partyDps: 0,
    bossHpPercent: 100,
    packetsCaptured: 0,
    combatPacketsMatched: 0,
    combatants: [],
    recentEvents: [],
    statusMessage: ''
  },
  combatStreamStatus: 'connecting',
  myCharacter: null,
  roster: [],
  overlayLayouts: [],
  pvp: null,
  timers: [],
  checklists: {
    characters: [],
    tasks: [],
    progress: {}
  },
  shopTracker: null,
  shopTrackerStatus: 'idle', // 'idle' | 'loading' | 'ready' | 'restarting' | 'error'
  shopTrackerError: '',
  builds: [],
  prebuilderDrafts: [],
  servers: [],
  pinned: [],
  activeView: 'dashboard',
  activeNavKey: 'dashboard',
  sidebarCollapsed: false,
  dashboardEditMode: false,
  selectedArmoryCharacterId: null,
  selectedArmoryServerId: null,
  selectedArmoryRegion: null,
  favoriteLegions: [],
  changelog: null,
  overlayEditorInitialTab: null,
  prewarmedArmory: null,
  databaseCategories: null,
  loadingCount: 0,
  firedAlerts: new Set()
};

export function setActiveLanguage(lang, { markUserIntent = false } = {}) {
  const normalized = String(lang || '').trim().toLowerCase().startsWith('en') ? 'en' : 'de';
  if (state.settings) {
    state.settings.language = normalized;
  }
  if (typeof window !== 'undefined') {
    window.__aetherLang = normalized;
    try {
      window.localStorage?.setItem(LANG_STORAGE_KEY, normalized);
    } catch {
      // ignore storage errors
    }
  }
  if (typeof document !== 'undefined' && document.documentElement) {
    document.documentElement.lang = normalized;
  }
  if (markUserIntent) {
    _langLockTarget = normalized;
    _langLockAtMs = Date.now();
  }
  return normalized;
}

export function isWithinLanguageLockWindow(windowMs = 5000) {
  return Boolean(_langLockTarget && _langLockAtMs > 0 && (Date.now() - _langLockAtMs) < windowMs);
}

export function getLanguageLockTarget() {
  return _langLockTarget;
}

export function getActiveLanguage() {
  if (isWithinLanguageLockWindow(5000) && _langLockTarget) {
    return _langLockTarget;
  }
  const fromSettings = String(state.settings?.language || '').trim().toLowerCase();
  if (fromSettings === 'en' || fromSettings === 'de') return fromSettings;
  const fromStored = readStoredLanguage();
  if (fromStored) return fromStored;
  return 'de';
}

export function getShortLang() {
  return getActiveLanguage();
}

export function getPlayNcLang() {
  return getActiveLanguage() === 'en' ? 'en-US' : 'de-DE';
}

export function hexToRgbString(hex) {
  if (!hex || typeof hex !== 'string') return '129, 140, 248';
  let clean = hex.replace('#', '').trim();
  if (clean.length === 3) {
    clean = clean.split('').map(c => c + c).join('');
  }
  if (clean.length !== 6) return '129, 140, 248';
  const num = parseInt(clean, 16);
  if (Number.isNaN(num)) return '129, 140, 248';
  const r = (num >> 16) & 255;
  const g = (num >> 8) & 255;
  const b = num & 255;
  return `${r}, ${g}, ${b}`;
}

export function applyTheme(settings) {
  const s = settings || state.settings || createDefaultSettings();
  const root = document.documentElement;

  const theme = s.theme || 'abyss-violet';
  const atmosphere = s.atmosphere || 'clean';
  const density = s.density === 'comfortable' ? 'comfortable' : 'compact';
  const fontScale = Math.min(1.25, Math.max(0.85, Number(s.fontScale) || 1.0));
  const glassOpacity = Math.min(0.98, Math.max(0.35, Number(s.glassOpacity) || 0.92));
  const accent = s.accentColor || '#818cf8';

  const effectiveLang = (s.language === 'en' || s.language === 'de') ? s.language : getActiveLanguage();
  root.setAttribute('data-theme', theme);
  root.setAttribute('data-atmosphere', atmosphere);
  root.setAttribute('data-density', density);
  root.lang = effectiveLang;
  if (typeof window !== 'undefined') {
    window.__aetherLang = effectiveLang;
  }

  root.style.setProperty('--accent', accent);
  root.style.setProperty('--accent-rgb', hexToRgbString(accent));
  root.style.setProperty('--font-scale', String(fontScale));
  root.style.setProperty('--glass-opacity', String(glassOpacity));
  root.style.setProperty('--density-pad', density === 'compact' ? '0.56rem' : '1.18rem');
  root.style.setProperty('--card-gap', density === 'compact' ? '0.55rem' : '1.05rem');
  root.style.setProperty('--row-pad-y', density === 'compact' ? '0.32rem' : '0.64rem');
  root.style.setProperty('--radius', density === 'compact' ? '8px' : '13px');
  root.style.setProperty('--radius-sm', density === 'compact' ? '6px' : '9px');
}

export function t(de, en) {
  return getActiveLanguage() === 'en' ? en : de;
}

export function escapeHtml(val) {
  return String(val ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

export function formatNumber(n) {
  const num = Number(n);
  if (!Number.isFinite(num)) return '0';
  const abs = Math.abs(num);
  if (abs >= 1_000_000_000) return `${(num / 1_000_000_000).toFixed(2)}B`;
  if (abs >= 1_000_000) return `${(num / 1_000_000).toFixed(2)}M`;
  if (abs >= 10_000) return `${(num / 1_000).toFixed(1)}K`;
  return Math.round(num).toLocaleString(getActiveLanguage() === 'en' ? 'en-US' : 'de-DE');
}

export function formatDuration(sec) {
  const total = Math.max(0, Math.floor(Number(sec) || 0));
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  const pad = (v) => String(v).padStart(2, '0');
  if (h > 0) return `${h}:${pad(m)}:${pad(s)}`;
  return `${pad(m)}:${pad(s)}`;
}

export function formatCountdown(sec) {
  const total = Math.max(0, Math.floor(Number(sec) || 0));
  const d = Math.floor(total / 86400);
  const h = Math.floor((total % 86400) / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  const pad = (v) => String(v).padStart(2, '0');
  if (d > 0) return `${d}d ${pad(h)}h ${pad(m)}m`;
  if (h > 0) return `${h}h ${pad(m)}m ${pad(s)}s`;
  return `${pad(m)}:${pad(s)}`;
}

export function classColor(name) {
  if (!name) return state.settings?.accentColor || '#818cf8';
  const custom = state.settings?.classColors?.[name];
  if (custom) return custom;
  if (DEFAULT_CLASS_COLORS[name]) return DEFAULT_CLASS_COLORS[name];
  const lower = String(name).trim().toLowerCase();
  for (const [k, v] of Object.entries(state.settings?.classColors || DEFAULT_CLASS_COLORS)) {
    if (k.toLowerCase() === lower) return v;
  }
  const slug = getClassSlug(name);
  const canonical = slug.charAt(0).toUpperCase() + slug.slice(1);
  if (state.settings?.classColors?.[canonical]) return state.settings.classColors[canonical];
  if (DEFAULT_CLASS_COLORS[canonical]) return DEFAULT_CLASS_COLORS[canonical];
  return '#818cf8';
}

/**
 * Accurate UTC-based scheduler for Aion 2 timers.
 * Prioritizes live per-server `nextSpawnUtc` whenever present & valid (> now - 20m),
 * then falls back to scheduleType: 'hourly' | 'interval_hours' | 'daily_utc' | 'weekly_utc'.
 * Returns { isActive, secondsRemaining, nextAt, endsAt, formattedCountdown, progressPercent, spawnSource }
 */
export function computeNextOccurrence(timer, nowInput = new Date()) {
  const now = nowInput instanceof Date ? nowInput : new Date(nowInput);
  const nowMs = now.getTime();
  const durationMin = Math.max(1, Number(timer?.durationMinutes) || 15);
  const durationMs = durationMin * 60_000;

  // Priority 1: Live per-server / Npcap nextSpawnUtc timestamp (> now - 20m)
  if (timer?.nextSpawnUtc) {
    const liveSpawnMs = Date.parse(timer.nextSpawnUtc);
    const liveValidityFloorMs = nowMs - Math.max(20 * 60_000, durationMs);
    if (Number.isFinite(liveSpawnMs) && liveSpawnMs > liveValidityFloorMs) {
      const endMs = liveSpawnMs + durationMs;
      const src = timer.spawnSource || 'live-server';
      if (nowMs >= liveSpawnMs && nowMs < endMs) {
        const remainingSec = Math.max(0, Math.ceil((endMs - nowMs) / 1000));
        const elapsedPct = Math.min(100, Math.max(0, ((nowMs - liveSpawnMs) / durationMs) * 100));
        return {
          isActive: true,
          secondsRemaining: remainingSec,
          nextAt: new Date(liveSpawnMs),
          endsAt: new Date(endMs),
          formattedCountdown: formatCountdown(remainingSec),
          progressPercent: elapsedPct,
          spawnSource: src
        };
      }
      if (liveSpawnMs > nowMs) {
        const remainingSec = Math.max(0, Math.ceil((liveSpawnMs - nowMs) / 1000));
        const intervalSec = Math.max(1, Number(timer?.intervalHours) || 4) * 3600;
        const progressPercent = Math.min(100, Math.max(0, (1 - remainingSec / intervalSec) * 100));
        return {
          isActive: false,
          secondsRemaining: remainingSec,
          nextAt: new Date(liveSpawnMs),
          endsAt: new Date(endMs),
          formattedCountdown: formatCountdown(remainingSec),
          progressPercent,
          spawnSource: src
        };
      }
    }
  }

  const minute = Math.min(59, Math.max(0, Number(timer?.minuteOfHour) || 0));
  const anchorHour = Math.min(23, Math.max(0, Number(timer?.anchorHourUtc) || 0));
  const scheduleType = timer?.scheduleType || 'hourly';

  const candidates = [];

  if (scheduleType === 'hourly') {
    const baseHourMs = Date.UTC(
      now.getUTCFullYear(),
      now.getUTCMonth(),
      now.getUTCDate(),
      now.getUTCHours(),
      minute,
      0,
      0
    );
    for (let offset = -2; offset <= 2; offset++) {
      candidates.push(baseHourMs + offset * 3600_000);
    }
  } else if (scheduleType === 'interval_hours') {
    const intervalH = Math.max(1, Number(timer?.intervalHours) || 2);
    const intervalMs = intervalH * 3600_000;
    const anchorDayMs = Date.UTC(
      now.getUTCFullYear(),
      now.getUTCMonth(),
      now.getUTCDate(),
      anchorHour,
      minute,
      0,
      0
    );
    const diff = nowMs - anchorDayMs;
    const step = Math.floor(diff / intervalMs);
    for (let k = step - 2; k <= step + 3; k++) {
      candidates.push(anchorDayMs + k * intervalMs);
    }
  } else if (scheduleType === 'daily_utc') {
    const todaySlot = Date.UTC(
      now.getUTCFullYear(),
      now.getUTCMonth(),
      now.getUTCDate(),
      anchorHour,
      minute,
      0,
      0
    );
    for (let d = -1; d <= 2; d++) {
      candidates.push(todaySlot + d * 86400_000);
    }
  } else if (scheduleType === 'weekly_utc') {
    const days = Array.isArray(timer?.daysOfWeek) && timer.daysOfWeek.length > 0
      ? timer.daysOfWeek.map(Number)
      : [3];
    const daySet = new Set(days);
    const baseMidnight = Date.UTC(
      now.getUTCFullYear(),
      now.getUTCMonth(),
      now.getUTCDate(),
      anchorHour,
      minute,
      0,
      0
    );
    for (let d = -1; d <= 8; d++) {
      const slotMs = baseMidnight + d * 86400_000;
      const dow = new Date(slotMs).getUTCDay();
      if (daySet.has(dow)) {
        candidates.push(slotMs);
      }
    }
  } else {
    candidates.push(nowMs + 3600_000);
  }

  candidates.sort((a, b) => a - b);

  for (const startMs of candidates) {
    const endMs = startMs + durationMs;
    if (nowMs >= startMs && nowMs < endMs) {
      const remainingSec = Math.max(0, Math.ceil((endMs - nowMs) / 1000));
      const elapsedPct = Math.min(100, Math.max(0, ((nowMs - startMs) / durationMs) * 100));
      return {
        isActive: true,
        secondsRemaining: remainingSec,
        nextAt: new Date(startMs),
        endsAt: new Date(endMs),
        formattedCountdown: formatCountdown(remainingSec),
        progressPercent: elapsedPct
      };
    }
  }

  const nextStartMs = candidates.find(ms => ms > nowMs) ?? (nowMs + 3600_000);
  const remainingSec = Math.max(0, Math.ceil((nextStartMs - nowMs) / 1000));
  const windowSec = scheduleType === 'hourly'
    ? 3600
    : scheduleType === 'interval_hours'
      ? Math.max(1, Number(timer?.intervalHours) || 2) * 3600
      : 86400;
  const progressPercent = Math.min(100, Math.max(0, (1 - remainingSec / windowSec) * 100));

  return {
    isActive: false,
    secondsRemaining: remainingSec,
    nextAt: new Date(nextStartMs),
    endsAt: new Date(nextStartMs + durationMs),
    formattedCountdown: formatCountdown(remainingSec),
    progressPercent
  };
}

export function applyPresetToSettings(settings, presetId) {
  const preset = LAYOUT_PRESETS[presetId];
  if (!preset) return settings;
  const next = structuredClone(settings);
  next.activePreset = presetId;
  next.dashboardWidgets = structuredClone(preset.widgets);
  return next;
}

// Expose global helpers so every view (including overlayEditor, dps, pvp, timers, armory, rankings) can use them directly
if (typeof window !== 'undefined') {
  window.__aetherLang = getActiveLanguage();
  window.getClassIconUrl = getClassIconUrl;
  window.getClassLabel = getClassLabel;
  window.renderClassIcon = renderClassIcon;
  window.speakAlert = speakAlert;
  window.speakVoiceAlert = speakAlert;
  window.stopVoiceQueue = stopVoiceQueue;
  window.getVoiceQueueStatus = getVoiceQueueStatus;
  window.playAlertChime = playAlertChime;
  window.setLiveVoiceVolume = setLiveVoiceVolume;
  window.getEffectiveVoiceVolume = getEffectiveVoiceVolume;
}
