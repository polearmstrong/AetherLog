// AetherLog v7.20 — Modern Settings Studio (Themes, Atmospheres, Class Colors, Customizable Program & Overlay Keybinds, Windows Autostart & UAC Admin Status, Natural Neural Voice FIFO Queue & Volume, Npcap, PlayNC API, kisk.app API, Patcher/Updater, Widgets, Profile Export/Import)

import {
  AION2_CLASSES,
  DEFAULT_CLASS_COLORS,
  NEURAL_VOICES,
  THEME_PRESETS,
  ATMOSPHERE_PRESETS,
  LAYOUT_PRESETS,
  applyTheme,
  applyPresetToSettings,
  renderClassIcon,
  speakAlert,
  stopVoiceQueue,
  playAlertChime,
  setLiveVoiceVolume,
  getEffectiveVoiceVolume,
  escapeHtml
} from '../state.js';

let activeSettingsTab = 'design';
let lastNonZeroVolPct = 85;
let stopActiveKeybindCapture = null;

const DEFAULT_KEYBINDS = {
  overlayControls: 'Alt+E',
  overlayEditHotkey: 'Ctrl+Shift+L',
  overlayToggleHotkey: 'Ctrl+Shift+O',
  combatResetHotkey: 'Ctrl+Shift+R',
  quickSearchHotkey: 'Ctrl+K',
  navBackHotkey: 'Alt+Left'
};

const KEYBIND_DEFINITIONS = [
  {
    id: 'overlayControls',
    path: 'overlay.hotkeyControls',
    defaultValue: DEFAULT_KEYBINDS.overlayControls,
    scopeDe: 'In-Game HUD',
    scopeEn: 'In-Game HUD',
    titleDe: 'Overlay Edit-Modus (In-Game)',
    titleEn: 'Overlay Edit Mode (In-Game)',
    descDe: 'Öffnet/schließt die Overlay-Steuerung und erlaubt Ziehen & Skalieren aller Widgets.',
    descEn: 'Opens/closes Overlay Controls and unlocks widget dragging & resizing.'
  },
  {
    id: 'overlayEditHotkey',
    path: 'overlayEditHotkey',
    defaultValue: DEFAULT_KEYBINDS.overlayEditHotkey,
    scopeDe: 'In-Game HUD',
    scopeEn: 'In-Game HUD',
    titleDe: 'Overlay Sperren / Click-Through',
    titleEn: 'Overlay Lock / Click-Through',
    descDe: 'Wechselt direkt zwischen Click-Through Spielmodus und entsperrtem Edit-Modus.',
    descEn: 'Instantly toggles between locked click-through Play Mode and unlocked Edit Mode.'
  },
  {
    id: 'overlayToggleHotkey',
    path: 'overlayToggleHotkey',
    defaultValue: DEFAULT_KEYBINDS.overlayToggleHotkey,
    scopeDe: 'In-Game HUD',
    scopeEn: 'In-Game HUD',
    titleDe: 'Overlay Ein- / Ausblenden',
    titleEn: 'Overlay Show / Hide',
    descDe: 'Blendet das gesamte AetherLog In-Game Overlay jederzeit ein oder aus.',
    descEn: 'Instantly shows or hides the entire AetherLog In-Game Overlay.'
  },
  {
    id: 'combatResetHotkey',
    path: 'combatResetHotkey',
    defaultValue: DEFAULT_KEYBINDS.combatResetHotkey,
    scopeDe: 'In-Game + App',
    scopeEn: 'In-Game + App',
    titleDe: 'Combat DPS Reset',
    titleEn: 'Combat DPS Reset',
    descDe: 'Setzt das aktuelle DPS-Meter sofort global zurück (auch direkt aus Aion 2).',
    descEn: 'Immediately resets the active DPS meter globally (works directly inside Aion 2).'
  },
  {
    id: 'quickSearchHotkey',
    path: 'quickSearchHotkey',
    defaultValue: DEFAULT_KEYBINDS.quickSearchHotkey,
    scopeDe: 'Desktop App',
    scopeEn: 'Desktop App',
    titleDe: 'Schnellsuche / Suche',
    titleEn: 'Quick Search',
    descDe: 'Fokussiert sofort die globale Charakter-, Datenbank- & App-Suche.',
    descEn: 'Immediately focuses the global character, database & app search bar.'
  },
  {
    id: 'navBackHotkey',
    path: 'navBackHotkey',
    defaultValue: DEFAULT_KEYBINDS.navBackHotkey,
    scopeDe: 'Desktop App',
    scopeEn: 'Desktop App',
    titleDe: 'Schritt Zurück / Zurück',
    titleEn: 'Step Back / Back',
    descDe: 'Navigiert in der AetherLog-Oberfläche einen Ansichtsschritt zurück.',
    descEn: 'Navigates one view back in the AetherLog interface.'
  }
];

function getKeybindValue(settings, def) {
  if (def.path === 'overlay.hotkeyControls') {
    return String(settings?.overlay?.hotkeyControls || '').trim() || def.defaultValue;
  }
  return String(settings?.[def.path] || '').trim() || def.defaultValue;
}

function setKeybindValue(settings, def, value) {
  if (def.path === 'overlay.hotkeyControls') {
    settings.overlay = settings.overlay || {};
    settings.overlay.hotkeyControls = value;
  } else {
    settings[def.path] = value;
  }
}

function resolveKeyNameFromEvent(e) {
  const code = String(e.code || '');
  const key = String(e.key || '');

  if (/^Key([A-Z])$/.test(code)) return code.slice(3);
  if (/^Digit([0-9])$/.test(code)) return code.slice(5);
  if (/^F([1-9]|1[0-2])$/.test(code)) return code;
  if (/^Numpad([0-9])$/.test(code)) return `Num${code.slice(6)}`;

  const codeMap = {
    ArrowLeft: 'Left',
    ArrowRight: 'Right',
    ArrowUp: 'Up',
    ArrowDown: 'Down',
    Insert: 'Insert',
    Delete: 'Delete',
    Home: 'Home',
    End: 'End',
    PageUp: 'PageUp',
    PageDown: 'PageDown',
    Space: 'Space',
    Tab: 'Tab',
    Pause: 'Pause',
    Minus: '-',
    Equal: '=',
    Comma: ',',
    Period: '.',
    Slash: '/',
    Semicolon: ';',
    BracketLeft: '[',
    BracketRight: ']',
    Backslash: '\\',
    Backquote: '`'
  };
  if (codeMap[code]) return codeMap[code];

  if (/^[a-zA-Z]$/.test(key)) return key.toUpperCase();
  if (/^[0-9]$/.test(key)) return key;
  if (/^F([1-9]|1[0-2])$/i.test(key)) return key.toUpperCase();
  return null;
}

function renderKeybindsTab(s, ctx) {
  return `
    <div class="stack gap-md">
      <section class="card stack">
        <div class="card-header" style="margin-bottom:0;align-items:center;">
          <div>
            <h2 class="card-title">⌨ ${ctx.t('Tastenkürzel & Hotkeys', 'Program & Overlay Keybinds')}</h2>
            <p class="card-subtitle">${ctx.t(
              'Klicke ein Tastenkürzel an und drücke deine gewünschte Kombination (Ctrl/Alt/Shift + Taste oder F1–F12). Änderungen greifen sofort live ohne Neustart — auch im In-Game Overlay.',
              'Click any keybind and press your preferred combo (Ctrl/Alt/Shift + key or F1–F12). Changes take effect live immediately without restart — including in the In-Game Overlay.'
            )}</p>
          </div>
          <button type="button" class="btn btn-sm btn-cta" data-action="reset-keybinds">
            ↺ ${ctx.t('Standard-Keybinds wiederherstellen', 'Reset Default Keybinds')}
          </button>
        </div>

        <div class="panel" style="padding:10px 13px;border-color:rgba(56,189,248,0.34);background:rgba(14,24,42,0.52);font-size:0.78rem;color:var(--text-secondary);line-height:1.45;">
          🛡 <strong style="color:var(--text-primary);">${ctx.t('Aion 2 Skill-Schutz aktiv:', 'Aion 2 Skill Protection Active:')}</strong>
          ${ctx.t(
            'Einzelne Buchstaben oder Zahlen ohne Modifikator (z. B. 1–9, WASD) werden automatisch blockiert, damit deine Aion 2 Kampf- & Bewegungstasten niemals abgefangen werden.',
            'Bare single letters or numbers without a modifier (e.g. 1–9, WASD) are automatically blocked so your Aion 2 combat & movement keys are never hijacked.'
          )}
        </div>

        <div class="stack" style="gap:8px;">
          ${KEYBIND_DEFINITIONS.map(def => {
            const currentVal = getKeybindValue(s, def);
            const isDefault = currentVal.toLowerCase() === def.defaultValue.toLowerCase();
            return `
              <div class="keybind-recorder-row flex-wrap">
                <div style="flex:1;min-width:230px;">
                  <div class="flex gap-sm" style="align-items:center;margin-bottom:3px;">
                    <strong style="font-size:0.87rem;">${ctx.t(def.titleDe, def.titleEn)}</strong>
                    <span class="badge badge-idle" style="font-size:0.66rem;padding:2px 7px;">${ctx.t(def.scopeDe, def.scopeEn)}</span>
                    ${!isDefault ? `<span class="badge badge-accent" style="font-size:0.65rem;padding:2px 6px;">${ctx.t('Angepasst', 'Custom')}</span>` : ''}
                  </div>
                  <div class="muted" style="font-size:0.74rem;line-height:1.4;">${ctx.t(def.descDe, def.descEn)}</div>
                </div>
                <div class="flex gap-sm" style="align-items:center;flex-shrink:0;">
                  <span class="muted mono" style="font-size:0.68rem;">${ctx.t('Standard', 'Default')}: ${escapeHtml(def.defaultValue)}</span>
                  <button
                    type="button"
                    class="keybind-recorder-btn"
                    data-keybind-id="${escapeHtml(def.id)}"
                    data-current-value="${escapeHtml(currentVal)}"
                    data-keybind-recording="false"
                    title="${ctx.t('Klicken, um neues Tastenkürzel aufzunehmen', 'Click to record a new keybind')}"
                  >${escapeHtml(currentVal)}</button>
                  ${!isDefault ? `<button type="button" class="keybind-reset-btn" data-reset-keybind-id="${escapeHtml(def.id)}" title="${ctx.t(`Auf Standard (${def.defaultValue}) zurücksetzen`, `Reset to default (${def.defaultValue})`)}">↺</button>` : ''}
                </div>
              </div>
            `;
          }).join('')}
        </div>
      </section>
    </div>
  `;
}

const REGIONS = [
  { id: 'eu', label: 'Europe (EU)' },
  { id: 'nae', label: 'North America East (NAE)' },
  { id: 'naw', label: 'North America West (NAW)' },
  { id: 'la', label: 'Latin America (LA)' },
  { id: 'as', label: 'Asia (AS)' },
  { id: 'kr', label: 'Korea (KR)' },
  { id: 'tw', label: 'Taiwan (TW)' }
];

const QUICK_ACCENTS = ['#8b5cf6', '#f59e0b', '#ef4444', '#06b6d4', '#22c55e', '#ec4899', '#38bdf8', '#e4e4e7'];

function renderDesignTab(s, ctx) {
  const activeAtmosphere = s.atmosphere || 'clean';
  return `
    <div class="stack gap-md">
      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">${ctx.t('Farbthema (5 Themes)', 'Color Theme (5 Themes)')}</h2>
            <p class="card-subtitle">${ctx.t('Alle 5 kuratierten Aion 2 Farbthemen — Änderungen werden live angewendet.', 'All 5 curated Aion 2 color themes — every change updates live.')}</p>
          </div>
        </div>

        <div class="theme-cards-grid">
          ${THEME_PRESETS.map(th => `
            <button class="theme-card ${s.theme === th.id ? 'active' : ''}" data-action="pick-theme" data-theme-id="${th.id}" data-default-accent="${th.defaultAccent}">
              <div class="theme-swatch" style="background:${th.swatchBg};"></div>
              <div style="font-weight:700;font-size:0.86rem;">${ctx.t(th.nameDe, th.nameEn)}</div>
              <div class="muted" style="font-size:0.72rem;margin-top:2px;">${ctx.t(th.descDe, th.descEn)}</div>
            </button>
          `).join('')}
        </div>
      </section>

      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">✨ ${ctx.t('Hintergrund-Atmosphäre (Optional)', 'Background Atmosphere (Optional)')}</h2>
            <p class="card-subtitle">${ctx.t('Dezente, kombinierbare Hintergrund-Texturen für jedes Farbthema — Armory & Karten bleiben jederzeit glasklar lesbar.', 'Ultra-subtle layered atmospheres combinable with any color theme — Armory & cards remain 100% crisp.')}</p>
          </div>
          <span class="badge badge-accent mono" style="font-size:0.7rem;">${escapeHtml(activeAtmosphere)}</span>
        </div>

        <div class="atmosphere-cards-grid">
          ${ATMOSPHERE_PRESETS.map(at => `
            <button type="button" class="theme-card atmosphere-card ${activeAtmosphere === at.id ? 'active' : ''}" data-action="pick-atmosphere" data-atmosphere-id="${at.id}">
              <div class="theme-swatch atmosphere-swatch atmosphere-swatch--${at.id}" style="background:${at.swatchBg};">
                ${activeAtmosphere === at.id ? `<span class="atmosphere-active-check" aria-hidden="true">✓</span>` : ''}
              </div>
              <div style="font-weight:700;font-size:0.84rem;">${ctx.t(at.nameDe, at.nameEn)}</div>
              <div class="muted" style="font-size:0.71rem;margin-top:2px;">${ctx.t(at.descDe, at.descEn)}</div>
            </button>
          `).join('')}
        </div>
      </section>

      <section class="card">
        <div class="card-header">
          <h2 class="card-title">${ctx.t('Akzentfarbe, UI-Skalierung, Dichte & Sprache', 'Accent Color, Interface Scale, Density & Language')}</h2>
        </div>

        <div class="grid-2">
          <div class="form-group">
            <label class="form-label">
              <span>${ctx.t('Eigene Akzentfarbe', 'Custom Accent Color')}</span>
              <span class="mono" id="accent-hex-label">${escapeHtml(s.accentColor || '#818cf8')}</span>
            </label>
            <div class="flex-wrap">
              <input type="color" id="inp-accent-color" value="${escapeHtml(s.accentColor || '#818cf8')}" />
              ${QUICK_ACCENTS.map(hex => `
                <button
                  class="btn btn-xs btn-icon"
                  style="background:${hex};border-color:${s.accentColor?.toLowerCase() === hex ? '#fff' : 'rgba(255,255,255,0.2)'};width:30px;height:30px;min-width:30px;min-height:30px;border-radius:8px;"
                  data-action="quick-accent"
                  data-hex="${hex}"
                  title="${hex}"
                ></button>
              `).join('')}
            </div>
          </div>

          <div class="form-group">
            <label class="form-label"><span>${ctx.t('Sprache & UI-Dichte', 'Language & UI Density')}</span></label>
            <div class="flex-wrap">
              <div class="tabs">
                <button class="tab-btn ${s.density === 'compact' ? 'active' : ''}" data-action="set-density" data-val="compact">${ctx.t('Kompakt', 'Compact')}</button>
                <button class="tab-btn ${s.density !== 'compact' ? 'active' : ''}" data-action="set-density" data-val="comfortable">${ctx.t('Komfortabel', 'Comfortable')}</button>
              </div>
              <div class="tabs">
                <button class="tab-btn ${s.language !== 'en' ? 'active' : ''}" data-action="set-lang" data-val="de">Deutsch</button>
                <button class="tab-btn ${s.language === 'en' ? 'active' : ''}" data-action="set-lang" data-val="en">English</button>
              </div>
            </div>
          </div>

          <div class="form-group">
            <label class="form-label">
              <span>${ctx.t('UI-Skalierung (Interface Scale)', 'Interface Scale')}</span>
              <span class="mono" id="font-scale-val">${Math.round((Number(s.fontScale) || 1) * 100)}%</span>
            </label>
            <input type="range" id="inp-font-scale" min="0.85" max="1.25" step="0.02" value="${Number(s.fontScale) || 1}" />
            <div class="muted" style="font-size:0.7rem;">${ctx.t('Skaliert die gesamte Benutzeroberfläche proportional (85% – 125%).', 'Scales the entire interface proportionally (85% – 125%).')}</div>
          </div>

          <div class="form-group">
            <label class="form-label">
              <span>${ctx.t('Glas-Deckkraft', 'Glass Opacity')}</span>
              <span class="mono" id="glass-opacity-val">${Math.round((Number(s.glassOpacity) || 0.92) * 100)}%</span>
            </label>
            <input type="range" id="inp-glass-opacity" min="0.40" max="0.98" step="0.02" value="${Number(s.glassOpacity) || 0.92}" />
          </div>
        </div>
      </section>

      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">${ctx.t('9 Aion 2 Klassenfarben', '9 Aion 2 Class Colors')}</h2>
            <p class="card-subtitle">${ctx.t('Synchronisiert in DPS-Meter, PvP, Armory, Checklisten & Overlay.', 'Synced across DPS meter, PvP, Armory, Checklists & Overlay.')}</p>
          </div>
          <button class="btn btn-sm btn-cta" data-action="reset-class-colors">↺ ${ctx.t('Standardfarben', 'Reset Colors')}</button>
        </div>

        <div class="class-color-grid">
          ${AION2_CLASSES.map(cls => {
            const val = s.classColors?.[cls] || DEFAULT_CLASS_COLORS[cls] || '#8b5cf6';
            return `
              <label class="class-color-item">
                <span class="flex gap-sm">
                  ${renderClassIcon(cls, 20)}
                  <span class="dot" style="background:${escapeHtml(val)};"></span>
                  <strong>${cls}</strong>
                </span>
                <input type="color" data-class-color="${cls}" value="${escapeHtml(val)}" />
              </label>
            `;
          }).join('')}
        </div>
      </section>
    </div>
  `;
}

function renderAlertsNpcapApiTab(s, ctx) {
  const ep = s.armoryEndpoints || {};
  const health = ctx.state.health || {};
  const selectedVoice = s.preferredVoice || s.voiceName || '';
  const voiceVol = getEffectiveVoiceVolume(s.voiceVolume);
  const voiceVolPct = Math.round(voiceVol * 100);
  const volIcon = voiceVolPct === 0 ? '🔇' : voiceVolPct < 50 ? '🔉' : '🔊';
  const isAdminRunning = Boolean(health.isAdmin);
  const startWithWindowsOn = Boolean(s.startWithWindows);

  return `
    <div class="stack gap-md">
      <section class="card stack">
        <div class="card-header" style="margin-bottom:0;">
          <div>
            <h2 class="card-title">🛡 ${ctx.t('Windows Autostart & Administrator-Modus', 'Windows Autostart & Administrator Mode')}</h2>
            <p class="card-subtitle">${ctx.t('Automatischer Start mit Windows sowie dauerhafte Administrator-Rechte für Npcap & globale In-Game Hotkeys.', 'Automatic launch with Windows plus persistent Administrator privileges for Npcap & global in-game hotkeys.')}</p>
          </div>
          ${isAdminRunning
            ? `<span class="badge badge-live" id="admin-status-badge" style="font-size:0.74rem;padding:0.24rem 0.65rem;">🛡 ${ctx.t('Admin-Modus aktiv (UAC Manifest)', 'Admin Mode Active (UAC Manifest)')}</span>`
            : `<div class="flex gap-sm" style="align-items:center;">
                 <span class="badge badge-sim" id="admin-status-badge" style="font-size:0.74rem;">⚠ ${ctx.t('Standard-Benutzer (Kein Admin)', 'Standard User (Non-Admin)')}</span>
                 <button type="button" class="btn btn-xs btn-warning" data-action="elevate-admin">🛡 ${ctx.t('Als Admin neu starten', 'Restart as Admin')}</button>
               </div>`}
        </div>

        <label class="switch panel" style="padding:10px 14px;display:flex;align-items:center;justify-content:space-between;gap:12px;cursor:pointer;border-color:rgba(var(--accent-rgb),0.34);">
          <div style="display:flex;align-items:center;gap:10px;">
            <input type="checkbox" id="inp-start-with-windows" ${startWithWindowsOn ? 'checked' : ''} />
            <span class="switch-track"></span>
            <div>
              <div style="font-weight:700;font-size:0.85rem;">🚀 ${ctx.t('Mit Windows starten', 'Start with Windows')}</div>
              <div class="muted" style="font-size:0.73rem;">${ctx.t('Startet AetherLog automatisch nach der Windows-Anmeldung (HKCU Run Registry).', 'Automatically launches AetherLog when you sign in to Windows (HKCU Run registry).')}</div>
            </div>
          </div>
          <span class="badge ${startWithWindowsOn ? 'badge-live' : 'badge-idle'}" id="start-with-windows-badge" style="font-size:0.7rem;flex-shrink:0;">
            ${startWithWindowsOn ? ctx.t('Aktiv', 'On') : ctx.t('Aus', 'Off')}
          </span>
        </label>
      </section>

      <section class="card stack">
        <div class="card-header" style="margin-bottom:0;">
          <div>
            <h2 class="card-title">🔊 ${ctx.t('Natürliche Neural-Stimme, Lautstärke, Alerts & Npcap', 'Natural Neural Voice, Volume, Alerts & Npcap')}</h2>
            <p class="card-subtitle">${ctx.t('Menschlich klingende Microsoft Neural Voices (Katja/Conrad DE, Aria/Guy EN) mit stufenloser Lautstärke (0%–100%) & strikter FIFO-Warteschlange.', 'Human-sounding Microsoft Neural Voices (Katja/Conrad DE, Aria/Guy EN) with adjustable 0%–100% volume & strict non-overlapping FIFO queue.')}</p>
          </div>
        </div>

        <div class="grid-2">
          <label class="switch panel" style="padding:9px 12px;">
            <input type="checkbox" id="inp-voice-alerts" ${s.voiceAlertsEnabled !== false ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span>🗣 ${ctx.t('Sprach-Erinnerungen (Neural Voice) aktivieren', 'Enable Natural Voice Alerts')}</span>
          </label>
          <label class="switch panel" style="padding:9px 12px;">
            <input type="checkbox" id="inp-sound-alerts" ${s.soundAlertsEnabled !== false ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span>🔔 ${ctx.t('Audio-Signalton für Timer', 'Enable Timer Audio Chime')}</span>
          </label>
          <label class="switch panel" style="padding:9px 12px;">
            <input type="checkbox" id="inp-autostart-npcap" ${s.autoStartNpcap !== false ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span>📡 ${ctx.t('Npcap beim Start automatisch aktivieren', 'Auto-Start Npcap Capture on Boot')}</span>
          </label>
          <div class="form-group panel" style="padding:9px 12px;margin:0;border-color:rgba(var(--accent-rgb),0.4);">
            <label class="form-label" style="margin-bottom:6px;">
              <span><span id="voice-volume-icon">${volIcon}</span> ${ctx.t('Sprach-Alert Lautstärke (0% – 100%)', 'Voice Alert Volume (0% – 100%)')}</span>
              <span class="mono" id="voice-volume-val" style="font-weight:800;color:${voiceVolPct === 0 ? '#f87171' : 'var(--accent)'};">
                ${voiceVolPct === 0 ? ctx.t('Stumm (0%)', 'Muted (0%)') : `${voiceVolPct}%`}
              </span>
            </label>
            <div class="flex gap-sm" style="align-items:center;">
              <button type="button" class="btn btn-sm btn-icon" data-action="toggle-voice-mute" title="${ctx.t('Stummschalten / Ton einschalten', 'Mute / Unmute Voice Alerts')}">
                <span id="voice-mute-btn-icon">${volIcon}</span>
              </button>
              <input type="range" id="inp-voice-volume" min="0" max="100" step="1" value="${voiceVolPct}" style="flex:1;" />
            </div>
          </div>
        </div>

        <div class="form-group">
          <label class="form-label"><span>🎙 ${ctx.t('Neural-Stimme auswählen & testen', 'Select & Test Natural Neural Voice')}</span></label>
          <div class="flex gap-sm flex-wrap">
            <select class="select" id="inp-voice-name" style="flex:1;min-width:210px;">
              ${NEURAL_VOICES.map(v => `
                <option value="${escapeHtml(v.id)}" ${selectedVoice === v.id ? 'selected' : ''}>
                  ${ctx.t(v.labelDe, v.labelEn)}
                </option>
              `).join('')}
            </select>
            <button type="button" class="btn btn-primary btn-sm btn-cta" data-action="test-voice">
              🔊 ${ctx.t('Stimme testen', 'Test Voice')}
            </button>
            <button type="button" class="btn btn-sm" data-action="test-voice-queue"
              title="${ctx.t('Reiht 2 Ansagen zeitgleich ein, um die sequenzielle FIFO-Warteschlange ohne Überlappung zu prüfen', 'Enqueues 2 alerts simultaneously to verify sequential non-overlapping FIFO playback')}">
              ⏭ ${ctx.t('2 Alerts nacheinander testen', 'Test Sequential Queue (2 Alerts)')}
            </button>
            <button type="button" class="btn btn-danger btn-sm btn-icon" data-action="stop-voice"
              title="${ctx.t('Aktive Sprachausgabe & Warteschlange stoppen', 'Stop active voice playback & clear queue')}">
              ⏹
            </button>
          </div>
        </div>

        <div class="grid-2">
          <div class="form-group">
            <label class="form-label"><span>${ctx.t('Vorlaufzeit für Timer-Ansagen (Min.)', 'Timer Alert Lead Time (min)')}</span></label>
            <input type="number" min="1" max="60" class="input mono" id="inp-alert-lead" value="${s.alertLeadMinutes ?? 5}" />
          </div>
          <div class="form-group">
            <label class="form-label"><span>${ctx.t('Kampf-Idle Reset (Sek.)', 'Combat Idle Reset (sec)')}</span></label>
            <input type="number" min="5" max="120" class="input mono" id="inp-idle-reset" value="${s.combatIdleResetSeconds ?? 12}" />
          </div>
        </div>
      </section>

      <section class="card stack">
        <div class="card-header" style="margin-bottom:0;">
          <div>
            <h2 class="card-title">🔌 ${ctx.state?.health?.isAdminClient
              ? ctx.t('Region, Client & PlayNC API Endpunkte (Admin)', 'Region, Client & PlayNC API Endpoints (Admin)')
              : ctx.t('Region & Spiel-Client', 'Region & Game Client')}</h2>
            <p class="card-subtitle">${ctx.state?.health?.isAdminClient
              ? ctx.t('Admin-Modus: PlayNC API-Endpunkte und Regionen sind frei konfigurierbar.', 'Admin Mode: PlayNC API endpoints and regions are fully configurable.')
              : ctx.t('Standard-Region, Server und optionaler Aion 2 Spielpfad. API-Endpunkte werden automatisch sicher verwaltet.', 'Default region, server and optional Aion 2 install path. PlayNC API endpoints are managed automatically.')}</p>
          </div>
          ${ctx.state?.health?.isAdminClient ? `
            <label class="switch">
              <input type="checkbox" id="inp-prefer-live" ${ep.preferLiveApi !== false ? 'checked' : ''} />
              <span class="switch-track"></span>
              <span>${ctx.t('Live API bevorzugen', 'Prefer Live API')}</span>
            </label>` : `
            <span class="badge badge-idle" style="font-size:0.72rem;">🔒 ${ctx.t('User Client (API geschützt)', 'User Client (API Protected)')}</span>`}
        </div>

        <div class="grid-3">
          <div class="form-group">
            <label class="form-label"><span>${ctx.t('Standard-Region', 'Default Region')}</span></label>
            <select class="select" id="inp-default-region">
              ${REGIONS.map(r => `<option value="${r.id}" ${s.defaultRegion === r.id ? 'selected' : ''}>${r.label}</option>`).join('')}
            </select>
          </div>
          <div class="form-group">
            <label class="form-label"><span>${ctx.t('Standard-Server', 'Default Server')}</span></label>
            <input type="text" class="input" id="inp-default-server" value="${escapeHtml(s.defaultServer || 'Lumiel')}" />
          </div>
          <div class="form-group">
            <label class="form-label"><span>${ctx.t('Aion 2 Client-Pfad', 'Aion 2 Client Path')}</span></label>
            <input type="text" class="input mono" id="inp-client-path" placeholder="C:\\Program Files (x86)\\NCSoft\\Aion2" value="${escapeHtml(s.gameClientPath || '')}" />
          </div>
        </div>

        <label class="switch panel" style="padding:10px 14px;display:flex;align-items:center;justify-content:space-between;gap:12px;cursor:pointer;border-color:rgba(var(--accent-rgb),0.32);">
          <div style="display:flex;align-items:center;gap:10px;">
            <input type="checkbox" id="inp-autoscan-legion-armory" ${s.autoScanLegionOnArmory !== false ? 'checked' : ''} />
            <span class="switch-track"></span>
            <div>
              <div style="font-weight:700;font-size:0.84rem;">🛡️ ${ctx.t('Legion beim Armory-Öffnen automatisch im Hintergrund scannen', 'Auto-Scan Legion in Background on Armory Open')}</div>
              <div class="muted" style="font-size:0.73rem;">${ctx.t('Lädt beim Inspizieren eines Spielers still den vollständigen Legions-Kader & cached echte PlayNC-IDs (mit 15-Min.-Cooldown, jederzeit umschaltbar).', 'Silently imports the full Legion roster & caches real PlayNC IDs when inspecting a player in Armory (15-min cooldown, toggleable anytime).')}</div>
            </div>
          </div>
          <span class="badge ${s.autoScanLegionOnArmory !== false ? 'badge-live' : 'badge-idle'}" id="autoscan-legion-badge" style="font-size:0.7rem;flex-shrink:0;">
            ${s.autoScanLegionOnArmory !== false ? ctx.t('Aktiv', 'On') : ctx.t('Aus', 'Off')}
          </span>
        </label>

        ${ctx.state?.health?.isAdminClient ? `
        <div class="grid-2">
          <div class="form-group">
            <label class="form-label"><span>Search Base URL</span></label>
            <input type="text" class="input mono" id="inp-ep-search" value="${escapeHtml(ep.searchBaseUrl || '')}" />
          </div>
          <div class="form-group">
            <label class="form-label"><span>Character Info URL</span></label>
            <input type="text" class="input mono" id="inp-ep-info" value="${escapeHtml(ep.infoBaseUrl || '')}" />
          </div>
          <div class="form-group">
            <label class="form-label"><span>Equipment URL</span></label>
            <input type="text" class="input mono" id="inp-ep-equip" value="${escapeHtml(ep.equipmentBaseUrl || '')}" />
          </div>
          <div class="form-group">
            <label class="form-label"><span>CDN Base URL</span></label>
            <input type="text" class="input mono" id="inp-ep-cdn" value="${escapeHtml(ep.cdnBaseUrl || '')}" />
          </div>
        </div>` : ''}

        <div class="panel stack" style="padding:12px 14px;gap:8px;border-color:rgba(56,189,248,0.28);background:rgba(15,23,42,0.55);">
          <div class="flex-between flex-wrap" style="gap:8px;">
            <div class="flex gap-sm" style="align-items:center;">
              <strong style="font-size:0.86rem;">🌐 ${ctx.t('kisk.app API Token (Optional)', 'kisk.app API Token (Optional)')}</strong>
              ${s.kiskApiToken
                ? `<span class="badge" style="background:rgba(34,197,94,0.16);color:#86efac;border:1px solid rgba(34,197,94,0.42);font-size:0.7rem;">🔑 API v1 Bearer ${ctx.t('aktiv', 'Active')}</span>`
                : `<span class="badge" style="background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.38);font-size:0.7rem;">🌐 Public Live (${ctx.t('kein Token nötig', 'No Token Needed')})</span>`}
            </div>
            <a class="btn btn-xs" href="https://kisk.app/api" target="_blank" rel="noopener">
              🔗 ${ctx.t('Kostenlosen Token bei kisk.app/api holen', 'Get Free Token at kisk.app/api')} ↗
            </a>
          </div>
          <p class="muted" style="font-size:0.76rem;line-height:1.45;margin:0;">
            ${ctx.t(
              'Öffentliche kisk.app Live-Meta (Klassen-Census, Gear-Grading & Abyss-Schlachten) funktioniert automatisch ohne Key. Ein optionaler kostenloser Bearer-Token schaltet volle /api/v1/ JSON-Rate-Limits sowie detaillierte Charakter-Killmails & Gear-Intel frei.',
              'Public kisk.app live meta (class census, gear grading & Abyss battles) works automatically out-of-the-box without a key. An optional free Bearer token unlocks full /api/v1/ JSON rate limits & detailed character killmails/gear.'
            )}
          </p>
          <div class="flex gap-sm flex-wrap" style="align-items:center;">
            <input
              type="password"
              class="input mono"
              id="inp-kisk-token"
              autocomplete="off"
              spellcheck="false"
              style="flex:1;min-width:220px;"
              placeholder="${ctx.t('Optional: kisk_… Bearer Token einfügen', 'Optional: paste kisk_… Bearer token')}"
              value="${escapeHtml(s.kiskApiToken || '')}"
            />
            <button type="button" class="btn btn-sm btn-icon" data-action="toggle-kisk-token" title="${ctx.t('Token anzeigen / verbergen', 'Show / Hide Token')}">👁</button>
            <button type="button" class="btn btn-sm btn-primary" data-action="save-kisk-token">💾 ${ctx.t('Token speichern', 'Save Token')}</button>
            ${s.kiskApiToken ? `<button type="button" class="btn btn-sm btn-danger" data-action="clear-kisk-token" title="${ctx.t('Token entfernen', 'Clear Token')}">✕</button>` : ''}
          </div>
        </div>

        <div class="flex-between flex-wrap" style="padding-top:6px;">
          <div class="flex gap-sm">
            <span class="badge ${health.npcapAvailable ? 'badge-live' : 'badge-idle'}">
              <span class="dot ${health.npcapAvailable ? 'dot-online' : 'dot-maintenance'}"></span>
              Npcap: ${health.npcapAvailable ? ctx.t('Installiert', 'Installed') : ctx.t('Nicht gefunden', 'Not Detected')}
            </span>
            ${health.npcapPath ? `<span class="mono muted" style="font-size:0.74rem;">${escapeHtml(health.npcapPath)}</span>` : ''}
          </div>
          <div class="flex gap-sm">
            <button type="button" class="btn btn-sm" data-action="goto-overlay">🪟 ${ctx.t('Overlay-Editor öffnen →', 'Open Overlay Editor →')}</button>
            <button type="button" class="btn btn-primary btn-cta" data-action="save-api-client">💾 ${ctx.t('Änderungen speichern', 'Save Changes')}</button>
          </div>
        </div>
      </section>
    </div>
  `;
}

function localizeWidgetDisplayTitle(w, ctx) {
  const defaults = {
    'shop-tracker': { de: 'Shop-, Odyle-Energie & Limit-Übersicht', en: 'Shop, Odyle Energy & Limits', aliases: ['shop, odyle energy & limits', 'shop-, odyle-energie & limit-übersicht'] },
    'dps-live': { de: 'Live DPS Meter', en: 'Live DPS Meter', aliases: ['live dps', 'live dps meter'] },
    'timers-next': { de: 'Nächste Events & Bosse', en: 'Next Events & Bosses', aliases: ['nächste events & bosse', 'next events & bosses', 'favoriten & nächste timer'] },
    'armory-pinned': { de: 'Account-Charaktere', en: 'Account Roster & Pins', aliases: ['gepinnte charaktere', 'account roster & pins', 'account-charaktere'] },
    'checklists-quick': { de: 'Daily & Weekly Checkliste', en: 'Daily & Weekly Checklist', aliases: ['daily & weekly checkliste', 'daily & weekly checklist'] },
    'server-status': { de: 'Server-Status', en: 'Server Status', aliases: ['server-status', 'server status', 'server & live-ping'] },
    'builds-quick': { de: 'Soul Binding & Pre-Builder', en: 'Soul Binding & Pre-Builder', aliases: ['aktive builds & notizen', 'soul binding & pre-builder'] }
  };
  const def = defaults[w?.id];
  const raw = String(w?.title || '').trim();
  if (def && (!raw || def.aliases.includes(raw.toLowerCase()))) {
    return ctx.t(def.de, def.en);
  }
  return raw || w?.id || '';
}

function renderWidgetsTab(s, ctx) {
  const ordered = [...(s.dashboardWidgets || [])].sort((a, b) => (a.order ?? 0) - (b.order ?? 0));

  return `
    <div class="stack gap-md">
      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">${ctx.t('Dashboard Layout-Presets', 'Dashboard Layout Presets')}</h2>
            <p class="card-subtitle">${ctx.t('Ein Klick passt Reihenfolge, Breite & aktive Module für deinen Spielstil an.', 'One click tunes widget order, width & enabled modules for your playstyle.')}</p>
          </div>
        </div>

        <div class="grid-4">
          ${Object.values(LAYOUT_PRESETS).map(p => `
            <button class="theme-card ${s.activePreset === p.id ? 'active' : ''}" data-action="settings-preset" data-preset="${p.id}">
              <div style="font-weight:800;font-size:0.88rem;margin-bottom:4px;">${ctx.t(p.labelDe, p.labelEn)}</div>
              <div class="muted" style="font-size:0.74rem;">${ctx.t(p.descDe, p.descEn)}</div>
            </button>
          `).join('')}
        </div>
      </section>

      <section class="card">
        <div class="card-header">
          <h2 class="card-title">${ctx.t('Dashboard Widget-Manager', 'Dashboard Widget Manager')}</h2>
        </div>

        <div class="stack" style="gap:6px;">
          ${ordered.map((w, idx) => `
            <div class="panel flex-between flex-wrap" style="padding:8px 11px;">
              <div class="flex gap-md" style="flex:1;min-width:220px;">
                <label class="switch">
                  <input type="checkbox" data-widget-toggle="${escapeHtml(w.id)}" ${w.enabled ? 'checked' : ''} />
                  <span class="switch-track"></span>
                </label>
                <input type="text" class="input" style="max-width:250px;padding:4px 8px;" data-widget-title="${escapeHtml(w.id)}" value="${escapeHtml(localizeWidgetDisplayTitle(w, ctx))}" />
                <span class="pill mono" style="font-size:0.68rem;">${escapeHtml(w.id)}</span>
              </div>
              <div class="flex gap-sm">
                <button class="btn btn-xs" data-widget-span="${escapeHtml(w.id)}">
                  ${w.span === 2 ? ctx.t('2 Spalten', '2 Cols') : ctx.t('1 Spalte', '1 Col')}
                </button>
                <button class="btn btn-xs" data-widget-move="${escapeHtml(w.id)}" data-dir="-1" ${idx === 0 ? 'disabled' : ''}>▲</button>
                <button class="btn btn-xs" data-widget-move="${escapeHtml(w.id)}" data-dir="1" ${idx === ordered.length - 1 ? 'disabled' : ''}>▼</button>
              </div>
            </div>
          `).join('')}
        </div>
      </section>
    </div>
  `;
}

function renderProfileTab(ctx) {
  const s = ctx.state.settings || {};
  const u = ctx.state.updateStatus || {};
  const curVer = u.currentVersion || ctx.state?.health?.version || '7.20.0';
  const latestVer = u.latestVersion || curVer;
  const st = u.state || 'idle';
  const isBusy = st === 'checking' || st === 'downloading' || st === 'installing';
  const pct = Math.max(0, Math.min(100, Number(u.downloadProgress) || 0));
  const autoCheck = s.autoCheckUpdates !== false;
  const autoInstall = s.autoInstallUpdates !== false;
  const isPortable = Boolean(u.isPortableInstall);
  const errMsg = u.error || u.lastError || '';
  const releaseNotes = String(u.releaseNotes || '').trim();
  const publishedAt = u.publishedAtUtc
    ? new Date(u.publishedAtUtc).toLocaleDateString(s.language === 'en' ? 'en-US' : 'de-DE')
    : '';
  const lastChecked = u.lastCheckedUtc
    ? new Date(u.lastCheckedUtc).toLocaleString()
    : ctx.t('Noch nicht geprüft', 'Not checked yet');

  const installModeBadge = isPortable
    ? `<span class="badge" style="background:rgba(245,158,11,0.16);color:#fcd34d;border:1px solid rgba(245,158,11,0.42);">📦 Portable</span>`
    : `<span class="badge" style="background:rgba(129,140,248,0.16);color:#a5b4fc;border:1px solid rgba(129,140,248,0.42);">💿 Installer</span>`;

  const statusBadge = st === 'checking'
    ? `<span class="badge" style="background:rgba(56,189,248,0.16);color:#7dd3fc;">🔄 ${ctx.t('Prüfe GitHub…', 'Checking GitHub…')}</span>`
    : st === 'downloading'
      ? `<span class="badge" style="background:rgba(56,189,248,0.2);color:#38bdf8;">⬇ ${ctx.t(`Lädt herunter (${pct}%)`, `Downloading (${pct}%)`)}</span>`
      : st === 'installing'
        ? `<span class="badge" style="background:rgba(245,158,11,0.22);color:#fde047;">⚡ ${ctx.t('Installiert & startet neu…', 'Installing & restarting…')}</span>`
        : u.updateAvailable
          ? `<span class="badge" style="background:rgba(34,197,94,0.2);color:#86efac;">⬆ ${ctx.t(`Update v${latestVer} verfügbar`, `Update v${latestVer} available`)}${u.sha256Verified ? ' · SHA-256 ✓' : ''}</span>`
          : st === 'error'
            ? `<span class="badge" style="background:rgba(239,68,68,0.2);color:#fca5a5;">⚠ ${escapeHtml(errMsg || ctx.t('Fehler bei Prüfung', 'Check failed'))}</span>`
            : `<span class="badge" style="background:rgba(34,197,94,0.14);color:#86efac;">✓ ${ctx.t('Aktuell', 'Up to date')}</span>`;

  return `
    <div class="stack gap-md">
      <section class="card stack" style="border-left:3px solid #38bdf8;">
        <div class="card-header" style="align-items:center;">
          <div>
            <h2 class="card-title">🔄 ${ctx.t('GitHub Auto-Updater & Patcher', 'GitHub Auto-Updater & Patcher')}</h2>
            <p class="card-subtitle">${ctx.t('Prüft automatisch das neueste GitHub Release, verifiziert SHA-256 und aktualisiert nahtlos im Hintergrund (deine lokalen data/-Daten bleiben erhalten).', 'Automatically checks the latest GitHub Release, verifies SHA-256, and updates seamlessly in-place (preserves your local data/ folder).')}</p>
          </div>
          <div class="flex gap-sm flex-wrap" style="align-items:center;">
            ${installModeBadge}
            ${statusBadge}
          </div>
        </div>

        <div class="grid-2" style="gap:12px;">
          <div class="panel stack" style="padding:10px 12px;gap:6px;">
            <div class="flex-between">
              <span class="muted" style="font-size:0.78rem;">${ctx.t('Installierte Version', 'Installed Version')}</span>
              <strong class="mono">v${escapeHtml(curVer)}</strong>
            </div>
            <div class="flex-between">
              <span class="muted" style="font-size:0.78rem;">${ctx.t('Neuestes GitHub Release', 'Latest GitHub Release')}</span>
              <strong class="mono" style="color:${u.updateAvailable ? '#4ade80' : 'var(--text-primary)'};">v${escapeHtml(latestVer)}${publishedAt ? ` <span class="muted" style="font-weight:500;font-size:0.72rem;">(${escapeHtml(publishedAt)})</span>` : ''}</strong>
            </div>
            <div class="flex-between">
              <span class="muted" style="font-size:0.78rem;">${ctx.t('Installationsmodus', 'Install Mode')}</span>
              <span class="mono" style="font-size:0.76rem;color:var(--text-secondary);">${isPortable ? ctx.t('Portable ZIP (Self-Updater)', 'Portable ZIP (Self-Updater)') : ctx.t('Windows Installer (Inno Setup)', 'Windows Installer (Inno Setup)')}</span>
            </div>
            <div class="flex-between">
              <span class="muted" style="font-size:0.78rem;">${ctx.t('Zuletzt geprüft', 'Last Checked')}</span>
              <span class="mono" style="font-size:0.76rem;color:var(--text-secondary);">${escapeHtml(lastChecked)}</span>
            </div>
          </div>

          <div class="panel stack" style="padding:10px 12px;gap:8px;justify-content:center;">
            <label class="flex-between" style="cursor:pointer;gap:10px;">
              <div>
                <div style="font-weight:700;font-size:0.84rem;">${ctx.t('Automatisch nach Updates suchen', 'Auto-check for updates')}</div>
                <div class="muted" style="font-size:0.72rem;">${ctx.t('Beim Start und alle 4 Stunden gegen GitHub prüfen', 'Checks GitHub on startup and every 4 hours')}</div>
              </div>
              <span class="switch">
                <input type="checkbox" id="chk-auto-check-updates" ${autoCheck ? 'checked' : ''} />
                <span class="switch-track"></span>
              </span>
            </label>

            <label class="flex-between" style="cursor:pointer;gap:10px;">
              <div>
                <div style="font-weight:700;font-size:0.84rem;">${ctx.t('Automatisch herunterladen & installieren', 'Auto-download & install updates')}</div>
                <div class="muted" style="font-size:0.72rem;">${ctx.t('Startet das stille Update automatisch außerhalb des Kampfes', 'Applies silent in-place update automatically outside active combat')}</div>
              </div>
              <span class="switch">
                <input type="checkbox" id="chk-auto-install-updates" ${autoInstall ? 'checked' : ''} />
                <span class="switch-track"></span>
              </span>
            </label>
          </div>
        </div>

        ${releaseNotes ? `
          <div class="panel stack" style="padding:10px 12px;gap:6px;border-color:rgba(56,189,248,0.28);background:rgba(10,16,30,0.62);">
            <div class="flex-between">
              <strong style="font-size:0.8rem;color:#7dd3fc;">📋 ${ctx.t(`Release Notes Vorschau (v${latestVer})`, `Release Notes Preview (v${latestVer})`)}</strong>
              ${u.sha256Verified ? `<span class="badge" style="font-size:0.68rem;background:rgba(34,197,94,0.14);color:#86efac;">SHA-256 ✓</span>` : ''}
            </div>
            <div style="max-height:135px;overflow-y:auto;font-size:0.77rem;line-height:1.48;color:var(--text-secondary);white-space:pre-wrap;padding-right:4px;">${escapeHtml(releaseNotes.length > 900 ? `${releaseNotes.slice(0, 900)}…` : releaseNotes)}</div>
          </div>` : ''}

        ${st === 'downloading' ? `
          <div style="height:8px;border-radius:99px;background:rgba(15,23,42,0.75);overflow:hidden;border:1px solid rgba(56,189,248,0.35);">
            <div style="height:100%;width:${pct}%;background:linear-gradient(90deg,#38bdf8,#818cf8);transition:width 0.2s;"></div>
          </div>` : ''}

        <div class="flex-wrap" style="gap:8px;">
          <button type="button" class="btn btn-primary btn-cta" data-action="open-patcher" style="background:linear-gradient(135deg,#0284c7,#6366f1);border-color:rgba(56,189,248,0.6);">
            ⚡ ${ctx.t('Patcher-Fenster öffnen', 'Open Patcher Window')}
          </button>
          <button class="btn btn-cta" data-action="check-updates" ${isBusy ? 'disabled' : ''}>
            🔄 ${ctx.t('Jetzt nach Updates suchen', 'Check for Updates Now')}
          </button>
          ${u.updateAvailable ? `
            <button class="btn btn-primary btn-cta" data-action="install-update" ${isBusy ? 'disabled' : ''}>
              ⬇ ${st === 'ready' ? ctx.t('Jetzt installieren & neu starten', 'Install & Restart Now') : ctx.t(`Update v${latestVer} installieren`, `Download & Install v${latestVer}`)}
            </button>` : ''}
          <a class="btn btn-sm" href="${escapeHtml(u.releaseUrl || 'https://github.com/polearmstrong/AetherLog/releases')}" target="_blank" rel="noopener">
            🌐 ${ctx.t('GitHub Releases öffnen', 'Open GitHub Releases')}
          </a>
          <button type="button" class="btn btn-sm" data-action="replay-tour">
            🎓 ${ctx.t('Einführung erneut starten', 'Replay Guided Tour')}
          </button>
          <button type="button" class="btn btn-sm" data-action="launch-setup-wizard">
            ⚙ ${ctx.t('Grundeinstellungen-Assistent starten', 'Launch Initial Setup Wizard')}
          </button>
        </div>
      </section>

      <div class="grid-2">
        <section class="card stack">
          <h2 class="card-title">⬇ ${ctx.t('Profil exportieren (Backup)', 'Export Full Profile (Backup)')}</h2>
          <p class="muted" style="font-size:0.82rem;">
            ${ctx.t('Exportiert Design, Klassenfarben, Overlay-Einstellungen, Timer, Checklisten, Builds, Specialties und Opcodes als JSON.', 'Exports theme, class colors, overlay settings, timers, checklists, builds, specialties and opcodes as JSON.')}
          </p>
          <div>
            <button class="btn btn-primary btn-cta" data-action="export-profile">⬇ ${ctx.t('Profil als JSON herunterladen', 'Download Profile JSON')}</button>
          </div>

          <hr style="border:none;border-top:1px solid var(--border-subtle);width:100%;" />

          <h3 style="font-size:0.92rem;color:#fda4af;">↺ ${ctx.t('Auf Standard zurücksetzen', 'Reset to Defaults')}</h3>
          <p class="muted" style="font-size:0.8rem;">
            ${ctx.t('Setzt Theme, Dashboard-Widgets, Alerts & API-URLs auf die Werkseinstellungen zurück.', 'Resets theme, dashboard widgets, alerts & API URLs to factory defaults.')}
          </p>
          <div>
            <button class="btn btn-danger btn-cta" data-action="reset-settings">↺ ${ctx.t('Einstellungen zurücksetzen', 'Reset Settings')}</button>
          </div>
        </section>

        <section class="card stack">
          <h2 class="card-title">⬆ ${ctx.t('Profil importieren', 'Import Profile')}</h2>
          <p class="muted" style="font-size:0.82rem;">
            ${ctx.t('Lade eine exportierte AetherLog JSON-Datei hoch oder füge das JSON direkt ein.', 'Upload an exported AetherLog JSON file or paste the JSON directly.')}
          </p>

          <div class="form-group">
            <label class="form-label"><span>${ctx.t('JSON-Datei auswählen', 'Choose JSON File')}</span></label>
            <input type="file" id="inp-import-file" accept=".json,application/json" class="input" />
          </div>

          <div class="form-group">
            <label class="form-label"><span>${ctx.t('Oder Profil-JSON einfügen', 'Or Paste Profile JSON')}</span></label>
            <textarea id="inp-import-json" class="textarea mono" style="min-height:130px;font-size:0.76rem;" placeholder='{ "settings": { ... } }'></textarea>
          </div>

          <div>
            <button class="btn btn-primary btn-cta" data-action="import-profile">⬆ ${ctx.t('Profil importieren', 'Import Profile')}</button>
          </div>
        </section>
      </div>
    </div>
  `;
}

export function renderSettings(container, ctx) {
  if (typeof stopActiveKeybindCapture === 'function') {
    stopActiveKeybindCapture();
    stopActiveKeybindCapture = null;
  }
  const s = ctx.state.settings;

  container.innerHTML = `
    <div class="view-header">
      <div>
        <h1 class="view-title">⚙ ${ctx.t('Einstellungen', 'Settings Studio')}</h1>
        <p class="view-subtitle">${ctx.t('Kompaktes Studio für Themes, Klassenfarben, Tastenkürzel, Neural-Voice Alerts, Npcap, PlayNC API & Profile.', 'Compact studio for themes, class colors, keybinds, neural voice alerts, Npcap, PlayNC API & profile backups.')}</p>
      </div>
      <div class="tabs" role="tablist">
        <button class="tab-btn ${activeSettingsTab === 'design' ? 'active' : ''}" data-stab="design">🎨 ${ctx.t('Design & Klassen', 'Design & Classes')}</button>
        <button class="tab-btn ${activeSettingsTab === 'keybinds' ? 'active' : ''}" data-stab="keybinds">⌨ ${ctx.t('Tastenkürzel', 'Keybinds')}</button>
        <button class="tab-btn ${activeSettingsTab === 'api' ? 'active' : ''}" data-stab="api">🔊 ${ctx.state?.health?.isAdminClient ? ctx.t('Stimme, Npcap & API', 'Voice, Npcap & API') : ctx.t('Stimme & Client', 'Voice & Client')}</button>
        <button class="tab-btn ${activeSettingsTab === 'widgets' ? 'active' : ''}" data-stab="widgets">⊞ ${ctx.t('Dashboard', 'Dashboard')}</button>
        <button class="tab-btn ${activeSettingsTab === 'profile' ? 'active' : ''}" data-stab="profile">💾 ${ctx.t('Profil & Reset', 'Profile & Reset')}</button>
      </div>
    </div>

    <div id="settings-tab-body">
      ${activeSettingsTab === 'design' ? renderDesignTab(s, ctx) : ''}
      ${activeSettingsTab === 'keybinds' ? renderKeybindsTab(s, ctx) : ''}
      ${activeSettingsTab === 'api' ? renderAlertsNpcapApiTab(s, ctx) : ''}
      ${activeSettingsTab === 'widgets' ? renderWidgetsTab(s, ctx) : ''}
      ${activeSettingsTab === 'profile' ? renderProfileTab(ctx) : ''}
    </div>
  `;

  bindSettingsEvents(container, ctx);
}

function bindSettingsEvents(container, ctx) {
  container.querySelectorAll('[data-stab]').forEach(btn => {
    btn.addEventListener('click', () => {
      activeSettingsTab = btn.dataset.stab;
      renderSettings(container, ctx);
    });
  });

  // Interactive Keybind Recorders (Live Program & Overlay Rebinding)
  container.querySelectorAll('.keybind-recorder-btn[data-keybind-id]').forEach(btn => {
    btn.addEventListener('click', () => {
      const def = KEYBIND_DEFINITIONS.find(d => d.id === btn.dataset.keybindId);
      if (!def) return;

      const wasSameButton = btn.classList.contains('is-recording');
      if (typeof stopActiveKeybindCapture === 'function') {
        stopActiveKeybindCapture();
        stopActiveKeybindCapture = null;
      }
      if (wasSameButton) return;

      const prevLabel = btn.dataset.currentValue || getKeybindValue(ctx.state.settings, def);
      btn.classList.add('is-recording', 'recording');
      btn.setAttribute('data-keybind-recording', 'true');
      btn.textContent = ctx.t(
        '⌨ Tastenkombination drücken… (Esc = Abbruch)',
        '⌨ Press key combo… (Esc = cancel)'
      );
      btn.style.minWidth = '248px';

      const finishRecording = (restoreLabel = true) => {
        window.removeEventListener('keydown', onKeyDown, true);
        window.removeEventListener('blur', onWindowBlur);
        btn.classList.remove('is-recording', 'recording');
        btn.setAttribute('data-keybind-recording', 'false');
        btn.style.minWidth = '';
        if (restoreLabel) {
          btn.textContent = prevLabel;
        }
        if (stopActiveKeybindCapture === cancelHandler) {
          stopActiveKeybindCapture = null;
        }
      };

      const cancelHandler = () => finishRecording(true);
      const onWindowBlur = () => finishRecording(true);

      const onKeyDown = async (e) => {
        e.preventDefault();
        e.stopPropagation();

        if (e.key === 'Escape') {
          finishRecording(true);
          ctx.notify(ctx.t('Keybind-Aufnahme abgebrochen.', 'Keybind recording cancelled.'), 'info', 1800);
          return;
        }

        // Ignore bare modifier presses while user is building the chord
        if (['Control', 'Shift', 'Alt', 'Meta', 'AltGraph'].includes(e.key)) {
          return;
        }

        const keyName = resolveKeyNameFromEvent(e);
        if (!keyName) {
          ctx.notify(
            ctx.t('Taste nicht unterstützt. Bitte nutze Ctrl/Alt/Shift + Taste oder F1–F12.', 'Unsupported key. Please use Ctrl/Alt/Shift + key or F1–F12.'),
            'warn',
            3000
          );
          return;
        }

        const mods = [];
        if (e.ctrlKey) mods.push('Ctrl');
        if (e.altKey) mods.push('Alt');
        if (e.shiftKey) mods.push('Shift');

        const isFunctionKey = /^F([1-9]|1[0-2])$/.test(keyName);
        if (mods.length === 0 && !isFunctionKey) {
          ctx.notify(
            ctx.t(
              '⚠ Einzelne Tasten ohne Modifikator (z. B. 1–9, WASD) sind gesperrt, damit Aion 2 Skill-Tasten nie blockiert werden. Nutze Ctrl/Alt/Shift + Taste oder F1–F12.',
              '⚠ Bare single keys without a modifier (e.g. 1–9, WASD) are blocked so Aion 2 skill keys are never hijacked. Use Ctrl/Alt/Shift + key or F1–F12.'
            ),
            'warn',
            4200
          );
          return;
        }

        const combo = mods.length > 0 ? `${mods.join('+')}+${keyName}` : keyName;

        // Warn & prevent duplicate conflicts across the 6 customizable keybinds
        const conflict = KEYBIND_DEFINITIONS.find(other =>
          other.id !== def.id &&
          getKeybindValue(ctx.state.settings, other).toLowerCase() === combo.toLowerCase()
        );
        if (conflict) {
          ctx.notify(
            ctx.t(
              `⚠ Konflikt: "${combo}" wird bereits für "${conflict.titleDe}" verwendet. Bitte wähle eine andere Kombination.`,
              `⚠ Conflict: "${combo}" is already assigned to "${conflict.titleEn}". Please choose a different combo.`
            ),
            'warn',
            4200
          );
          return;
        }

        finishRecording(false);
        btn.dataset.currentValue = combo;
        btn.textContent = combo;

        const next = structuredClone(ctx.state.settings);
        setKeybindValue(next, def, combo);
        try {
          await ctx.saveSettings(next, { silent: true, rerender: false });
          ctx.notify(
            ctx.t(
              `⌨ ${def.titleDe} → ${combo} gespeichert & sofort aktiv!`,
              `⌨ ${def.titleEn} → ${combo} saved & active immediately!`
            ),
            'success',
            2800
          );
          renderSettings(container, ctx);
        } catch (err) {
          btn.dataset.currentValue = prevLabel;
          btn.textContent = prevLabel;
          ctx.notify(err?.message || String(err), 'error');
        }
      };

      stopActiveKeybindCapture = cancelHandler;
      window.addEventListener('keydown', onKeyDown, true);
      window.addEventListener('blur', onWindowBlur);
    });
  });

  container.querySelectorAll('[data-reset-keybind-id]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const def = KEYBIND_DEFINITIONS.find(d => d.id === btn.dataset.resetKeybindId);
      if (!def) return;
      if (typeof stopActiveKeybindCapture === 'function') {
        stopActiveKeybindCapture();
        stopActiveKeybindCapture = null;
      }
      const next = structuredClone(ctx.state.settings);
      setKeybindValue(next, def, def.defaultValue);
      try {
        await ctx.saveSettings(next, { silent: true, rerender: false });
        ctx.notify(
          ctx.t(
            `↺ ${def.titleDe} → ${def.defaultValue} wiederhergestellt.`,
            `↺ ${def.titleEn} restored to ${def.defaultValue}.`
          ),
          'success',
          2400
        );
        renderSettings(container, ctx);
      } catch (err) {
        ctx.notify(err?.message || String(err), 'error');
      }
    });
  });

  container.querySelector('[data-action="reset-keybinds"]')?.addEventListener('click', async () => {
    if (typeof stopActiveKeybindCapture === 'function') {
      stopActiveKeybindCapture();
      stopActiveKeybindCapture = null;
    }
    const next = structuredClone(ctx.state.settings);
    KEYBIND_DEFINITIONS.forEach(def => setKeybindValue(next, def, def.defaultValue));
    try {
      await ctx.saveSettings(next, { silent: true, rerender: false });
      ctx.notify(
        ctx.t('↺ Alle 6 Tastenkürzel auf Standard zurückgesetzt & live aktualisiert.', '↺ All 6 keybinds restored to defaults & rebound live.'),
        'success',
        2800
      );
      renderSettings(container, ctx);
    } catch (err) {
      ctx.notify(err?.message || String(err), 'error');
    }
  });

  // Design & Theme
  container.querySelectorAll('[data-action="pick-theme"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const next = structuredClone(ctx.state.settings);
      next.theme = btn.dataset.themeId;
      next.accentColor = btn.dataset.defaultAccent || next.accentColor;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderSettings(container, ctx);
    });
  });

  // Optional Subtle Background Atmosphere
  container.querySelectorAll('[data-action="pick-atmosphere"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const next = structuredClone(ctx.state.settings);
      next.atmosphere = btn.dataset.atmosphereId || 'clean';
      applyTheme(next);
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderSettings(container, ctx);
    });
  });

  // Windows Autostart Toggle & UAC Admin Elevation
  const autostartChk = container.querySelector('#inp-start-with-windows');
  if (autostartChk) {
    // Hydrate live registry status from backend on tab open (non-blocking)
    if (typeof ctx.api?.getAutostart === 'function') {
      ctx.api.getAutostart().then((res) => {
        if (!res || typeof res !== 'object') return;
        const liveEnabled = Boolean(res.enabled);
        if (ctx.state?.settings) ctx.state.settings.startWithWindows = liveEnabled;
        if (container.contains(autostartChk)) {
          autostartChk.checked = liveEnabled;
          const badge = container.querySelector('#start-with-windows-badge');
          if (badge) {
            badge.className = `badge ${liveEnabled ? 'badge-live' : 'badge-idle'}`;
            badge.textContent = liveEnabled ? ctx.t('Aktiv', 'On') : ctx.t('Aus', 'Off');
          }
        }
        if (res.isAdmin !== undefined && ctx.state?.health) {
          ctx.state.health.isAdmin = Boolean(res.isAdmin);
        }
      }).catch(() => {});
    }

    autostartChk.addEventListener('change', async (e) => {
      const enabled = Boolean(e.target.checked);
      autostartChk.disabled = true;
      const badge = container.querySelector('#start-with-windows-badge');
      try {
        const res = await ctx.api.setAutostart(enabled);
        const actual = res?.enabled !== undefined ? Boolean(res.enabled) : enabled;
        const next = structuredClone(ctx.state.settings);
        next.startWithWindows = actual;
        autostartChk.checked = actual;
        if (badge) {
          badge.className = `badge ${actual ? 'badge-live' : 'badge-idle'}`;
          badge.textContent = actual ? ctx.t('Aktiv', 'On') : ctx.t('Aus', 'Off');
        }
        await ctx.saveSettings(next, { silent: true, rerender: false });
        ctx.notify(
          actual
            ? ctx.t('🚀 Windows Autostart aktiviert', '🚀 Start with Windows enabled')
            : ctx.t('Windows Autostart deaktiviert', 'Start with Windows disabled'),
          'success',
          2600
        );
      } catch (err) {
        autostartChk.checked = !enabled;
        ctx.notify(
          ctx.t(`Windows Autostart konnte nicht geändert werden: ${err?.message || err}`, `Failed to update Windows autostart: ${err?.message || err}`),
          'error'
        );
      } finally {
        autostartChk.disabled = false;
      }
    });
  }

  container.querySelector('[data-action="elevate-admin"]')?.addEventListener('click', async () => {
    try {
      await ctx.api.elevateAdmin();
      ctx.notify(ctx.t('🛡 Starte AetherLog mit Administrator-Rechten neu…', '🛡 Restarting AetherLog with Administrator privileges…'), 'info', 3600);
    } catch (err) {
      ctx.notify(err?.message || String(err), 'error');
    }
  });

  const accentInp = container.querySelector('#inp-accent-color');
  if (accentInp) {
    accentInp.addEventListener('input', () => {
      const next = structuredClone(ctx.state.settings);
      next.accentColor = accentInp.value;
      applyTheme(next);
      const lbl = container.querySelector('#accent-hex-label');
      if (lbl) lbl.textContent = accentInp.value;
    });
    accentInp.addEventListener('change', async () => {
      const next = structuredClone(ctx.state.settings);
      next.accentColor = accentInp.value;
      await ctx.saveSettings(next, { silent: true, rerender: false });
    });
  }

  container.querySelectorAll('[data-action="quick-accent"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const next = structuredClone(ctx.state.settings);
      next.accentColor = btn.dataset.hex;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderSettings(container, ctx);
    });
  });

  const fontSlider = container.querySelector('#inp-font-scale');
  if (fontSlider) {
    fontSlider.addEventListener('input', () => {
      const val = Number(fontSlider.value);
      const next = structuredClone(ctx.state.settings);
      next.fontScale = val;
      applyTheme(next);
      const lbl = container.querySelector('#font-scale-val');
      if (lbl) lbl.textContent = `${Math.round(val * 100)}%`;
    });
    fontSlider.addEventListener('change', async () => {
      const next = structuredClone(ctx.state.settings);
      next.fontScale = Number(fontSlider.value);
      await ctx.saveSettings(next, { silent: true, rerender: false });
    });
  }

  const glassSlider = container.querySelector('#inp-glass-opacity');
  if (glassSlider) {
    glassSlider.addEventListener('input', () => {
      const val = Number(glassSlider.value);
      const next = structuredClone(ctx.state.settings);
      next.glassOpacity = val;
      applyTheme(next);
      const lbl = container.querySelector('#glass-opacity-val');
      if (lbl) lbl.textContent = `${Math.round(val * 100)}%`;
    });
    glassSlider.addEventListener('change', async () => {
      const next = structuredClone(ctx.state.settings);
      next.glassOpacity = Number(glassSlider.value);
      await ctx.saveSettings(next, { silent: true, rerender: false });
    });
  }

  container.querySelectorAll('[data-action="set-density"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const next = structuredClone(ctx.state.settings);
      next.density = btn.dataset.val;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderSettings(container, ctx);
    });
  });

  container.querySelectorAll('[data-action="set-lang"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const targetLang = btn.dataset.val;
      if (typeof ctx.switchLanguage === 'function') {
        await ctx.switchLanguage(targetLang);
      } else {
        const next = structuredClone(ctx.state.settings);
        next.language = targetLang;
        await ctx.saveSettings(next, { silent: true, rerender: true });
      }
    });
  });

  container.querySelectorAll('[data-class-color]').forEach(inp => {
    inp.addEventListener('change', async () => {
      const cls = inp.dataset.classColor;
      const next = structuredClone(ctx.state.settings);
      next.classColors = next.classColors || {};
      next.classColors[cls] = inp.value;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderSettings(container, ctx);
    });
  });

  container.querySelector('[data-action="reset-class-colors"]')?.addEventListener('click', async () => {
    const next = structuredClone(ctx.state.settings);
    next.classColors = { ...DEFAULT_CLASS_COLORS };
    await ctx.saveSettings(next, { silent: false, rerender: false });
    renderSettings(container, ctx);
  });

  // Natural Neural Voice selector auto-save
  container.querySelector('#inp-voice-name')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.preferredVoice = e.target.value || '';
    await ctx.saveSettings(next, { silent: true, rerender: false });
  });

  // TTS Voice Alert Volume (0% - 100%) slider live update + auto-save
  const voiceVolSlider = container.querySelector('#inp-voice-volume');
  const syncVoiceVolUi = (pct) => {
    const clampedPct = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
    const icon = clampedPct === 0 ? '🔇' : clampedPct < 50 ? '🔉' : '🔊';
    const lbl = container.querySelector('#voice-volume-val');
    if (lbl) {
      lbl.textContent = clampedPct === 0 ? ctx.t('Stumm (0%)', 'Muted (0%)') : `${clampedPct}%`;
      lbl.style.color = clampedPct === 0 ? '#f87171' : 'var(--accent)';
    }
    const ic1 = container.querySelector('#voice-volume-icon');
    const ic2 = container.querySelector('#voice-mute-btn-icon');
    if (ic1) ic1.textContent = icon;
    if (ic2) ic2.textContent = icon;
    if (voiceVolSlider && Number(voiceVolSlider.value) !== clampedPct) {
      voiceVolSlider.value = String(clampedPct);
    }
  };
  const currentVolPct = Math.round(getEffectiveVoiceVolume(ctx.state.settings?.voiceVolume) * 100);
  if (currentVolPct > 0) lastNonZeroVolPct = currentVolPct;

  if (voiceVolSlider) {
    voiceVolSlider.addEventListener('input', () => {
      const pct = Math.max(0, Math.min(100, Number(voiceVolSlider.value) || 0));
      if (pct > 0) lastNonZeroVolPct = pct;
      setLiveVoiceVolume(pct / 100);
      syncVoiceVolUi(pct);
    });
    voiceVolSlider.addEventListener('change', async () => {
      const pct = Math.max(0, Math.min(100, Number(voiceVolSlider.value) || 0));
      const next = structuredClone(ctx.state.settings);
      next.voiceVolume = Math.round(pct) / 100;
      setLiveVoiceVolume(next.voiceVolume);
      await ctx.saveSettings(next, { silent: true, rerender: false });
    });
  }

  container.querySelector('[data-action="toggle-voice-mute"]')?.addEventListener('click', async () => {
    const curPct = Math.round(getEffectiveVoiceVolume(ctx.state.settings?.voiceVolume) * 100);
    const targetPct = curPct > 0 ? 0 : (lastNonZeroVolPct || 85);
    if (curPct > 0) lastNonZeroVolPct = curPct;
    const next = structuredClone(ctx.state.settings);
    next.voiceVolume = targetPct / 100;
    setLiveVoiceVolume(next.voiceVolume);
    syncVoiceVolUi(targetPct);
    await ctx.saveSettings(next, { silent: true, rerender: false });
  });

  // Alerts, Natural Voice Test, Sequential FIFO Queue Test, Npcap & API
  container.querySelector('[data-action="test-voice"]')?.addEventListener('click', () => {
    const vol = getEffectiveVoiceVolume(ctx.state.settings?.voiceVolume);
    if (vol <= 0.001) {
      ctx.notify(ctx.t('🔇 Sprach-Lautstärke steht auf 0% (Stumm). Schiebe den Regler hoch zum Testen.', '🔇 Voice volume is set to 0% (Muted). Slide volume up to test.'), 'warn', 3000);
      return;
    }
    const lead = Math.max(1, Number(container.querySelector('#inp-alert-lead')?.value || ctx.state.settings?.alertLeadMinutes || 5));
    const chosenVoice = container.querySelector('#inp-voice-name')?.value || '';
    const isEnVoice = chosenVoice.startsWith('en-') || (!chosenVoice && ctx.state.settings?.language === 'en');
    const lang = isEnVoice ? 'en' : 'de';
    const msg = isEnVoice
      ? `Shugo Festival starts in ${lead} minutes.`
      : `Achtung, Shugo Festival startet in ${lead} Minuten.`;
    playAlertChime(vol);
    (ctx.speakAlert || speakAlert)(msg, { lang, voice: chosenVoice, volume: vol, force: true });
    ctx.notify(`🔊 ${Math.round(vol * 100)}% · ${msg}`, 'info', 2800);
  });

  container.querySelector('[data-action="test-voice-queue"]')?.addEventListener('click', () => {
    const vol = getEffectiveVoiceVolume(ctx.state.settings?.voiceVolume);
    if (vol <= 0.001) {
      ctx.notify(ctx.t('🔇 Sprach-Lautstärke steht auf 0% (Stumm). Schiebe den Regler hoch zum Testen.', '🔇 Voice volume is set to 0% (Muted). Slide volume up to test.'), 'warn', 3000);
      return;
    }
    const lead = Math.max(1, Number(container.querySelector('#inp-alert-lead')?.value || ctx.state.settings?.alertLeadMinutes || 5));
    const chosenVoice = container.querySelector('#inp-voice-name')?.value || '';
    const isEnVoice = chosenVoice.startsWith('en-') || (!chosenVoice && ctx.state.settings?.language === 'en');
    const lang = isEnVoice ? 'en' : 'de';
    const alert1 = isEnVoice
      ? `Alert one: Shugo Festival starts in ${lead} minutes.`
      : `Erste Ansage: Shugo Festival startet in ${lead} Minuten.`;
    const alert2 = isEnVoice
      ? 'Alert two: Abyss Fortress Siege begins shortly.'
      : 'Zweite Ansage: Abyss Festungsschlacht beginnt in Kürze.';
    const speak = ctx.speakAlert || speakAlert;
    playAlertChime(vol);
    // Fire both in the exact same millisecond to prove strict non-overlapping FIFO playback
    speak(alert1, { lang, voice: chosenVoice, volume: vol, force: true });
    speak(alert2, { lang, voice: chosenVoice, volume: vol, force: true });
    ctx.notify(
      ctx.t(
        '⏭ 2 Sprach-Alerts eingereiht — Alert 1 spricht komplett zu Ende, danach startet Alert 2.',
        '⏭ Queued 2 voice alerts — Alert 1 finishes cleanly before Alert 2 begins.'
      ),
      'info',
      4200
    );
  });

  container.querySelector('[data-action="stop-voice"]')?.addEventListener('click', () => {
    (ctx.stopVoiceQueue || stopVoiceQueue)();
    ctx.notify(ctx.t('⏹ Sprach-Warteschlange gestoppt.', '⏹ Voice queue stopped.'), 'info', 2000);
  });

  container.querySelector('[data-action="goto-overlay"]')?.addEventListener('click', () => {
    ctx.navigate('overlayEditor');
  });

  container.querySelector('[data-action="toggle-kisk-token"]')?.addEventListener('click', () => {
    const inp = container.querySelector('#inp-kisk-token');
    if (inp) inp.type = inp.type === 'password' ? 'text' : 'password';
  });

  container.querySelector('[data-action="save-kisk-token"]')?.addEventListener('click', async () => {
    const next = structuredClone(ctx.state.settings);
    next.kiskApiToken = container.querySelector('#inp-kisk-token')?.value?.trim() || '';
    await ctx.saveSettings(next, { silent: true, rerender: false });
    ctx.notify(
      next.kiskApiToken
        ? ctx.t('🔑 kisk.app API Token gespeichert (API v1 aktiviert).', '🔑 kisk.app API Token saved (API v1 enabled).')
        : ctx.t('🌐 kisk.app Token geleert (Public Live Modus aktiv).', '🌐 kisk.app token cleared (Public Live mode active).'),
      'success'
    );
    renderSettings(container, ctx);
  });

  container.querySelector('[data-action="clear-kisk-token"]')?.addEventListener('click', async () => {
    const next = structuredClone(ctx.state.settings);
    next.kiskApiToken = '';
    await ctx.saveSettings(next, { silent: true, rerender: false });
    ctx.notify(ctx.t('🌐 kisk.app Token entfernt (Public Live Modus aktiv).', '🌐 kisk.app token removed (Public Live mode active).'), 'info');
    renderSettings(container, ctx);
  });

  container.querySelector('#inp-autoscan-legion-armory')?.addEventListener('change', async (e) => {
    const enabled = Boolean(e.target.checked);
    const next = structuredClone(ctx.state.settings);
    next.autoScanLegionOnArmory = enabled;
    next.legionAutoScan = enabled;
    const badge = container.querySelector('#autoscan-legion-badge');
    if (badge) {
      badge.className = `badge ${enabled ? 'badge-live' : 'badge-idle'}`;
      badge.textContent = enabled ? ctx.t('Aktiv', 'On') : ctx.t('Aus', 'Off');
    }
    await ctx.saveSettings(next, { silent: true, rerender: false });
    ctx.notify(
      enabled
        ? ctx.t('🛡️ Automatischer Hintergrund-Legionsscan aktiviert', '🛡️ Background Legion Auto-Scan enabled')
        : ctx.t('🛡️ Automatischer Hintergrund-Legionsscan deaktiviert', '🛡️ Background Legion Auto-Scan disabled'),
      'info',
      2400
    );
  });

  container.querySelector('[data-action="save-api-client"]')?.addEventListener('click', async () => {
    const next = structuredClone(ctx.state.settings);
    next.voiceAlertsEnabled = Boolean(container.querySelector('#inp-voice-alerts')?.checked);
    next.soundAlertsEnabled = Boolean(container.querySelector('#inp-sound-alerts')?.checked);
    next.preferredVoice = container.querySelector('#inp-voice-name')?.value || '';
    const volSliderEl = container.querySelector('#inp-voice-volume');
    if (volSliderEl) {
      next.voiceVolume = Math.max(0, Math.min(1, Number(volSliderEl.value) / 100));
    } else {
      next.voiceVolume = getEffectiveVoiceVolume(next.voiceVolume);
    }
    setLiveVoiceVolume(next.voiceVolume);
    next.autoStartNpcap = Boolean(container.querySelector('#inp-autostart-npcap')?.checked);
    const startWinEl = container.querySelector('#inp-start-with-windows');
    if (startWinEl) {
      next.startWithWindows = Boolean(startWinEl.checked);
    }
    const autoScanLegionEl = container.querySelector('#inp-autoscan-legion-armory');
    if (autoScanLegionEl) {
      next.autoScanLegionOnArmory = Boolean(autoScanLegionEl.checked);
      next.legionAutoScan = next.autoScanLegionOnArmory;
    }
    next.alertLeadMinutes = Math.max(1, Math.min(60, Number(container.querySelector('#inp-alert-lead')?.value) || 5));
    next.combatIdleResetSeconds = Math.max(5, Math.min(120, Number(container.querySelector('#inp-idle-reset')?.value) || 12));
    next.defaultRegion = container.querySelector('#inp-default-region')?.value || 'eu';
    next.defaultServer = container.querySelector('#inp-default-server')?.value?.trim() || 'Lumiel';
    next.gameClientPath = container.querySelector('#inp-client-path')?.value?.trim() || '';
    const kiskInp = container.querySelector('#inp-kisk-token');
    if (kiskInp) {
      next.kiskApiToken = kiskInp.value.trim();
    }

    const prevEp = next.armoryEndpoints || {};
    if (ctx.state?.health?.isAdminClient) {
      next.armoryEndpoints = {
        searchBaseUrl: container.querySelector('#inp-ep-search')?.value?.trim() || prevEp.searchBaseUrl || '',
        infoBaseUrl: container.querySelector('#inp-ep-info')?.value?.trim() || prevEp.infoBaseUrl || '',
        equipmentBaseUrl: container.querySelector('#inp-ep-equip')?.value?.trim() || prevEp.equipmentBaseUrl || '',
        cdnBaseUrl: container.querySelector('#inp-ep-cdn')?.value?.trim() || prevEp.cdnBaseUrl || '',
        preferLiveApi: Boolean(container.querySelector('#inp-prefer-live')?.checked)
      };
    }

    await ctx.saveSettings(next, { silent: false, rerender: false });
    try {
      const servers = await ctx.api.getServers(next.defaultRegion);
      if (Array.isArray(servers)) ctx.state.servers = servers;
    } catch {}
  });

  // Dashboard Widgets
  container.querySelectorAll('[data-action="settings-preset"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const next = applyPresetToSettings(ctx.state.settings, btn.dataset.preset);
      await ctx.saveSettings(next, { silent: false, rerender: false });
      renderSettings(container, ctx);
    });
  });

  container.querySelectorAll('[data-widget-toggle]').forEach(chk => {
    chk.addEventListener('change', async () => {
      const next = structuredClone(ctx.state.settings);
      next.dashboardWidgets = Array.isArray(next.dashboardWidgets) ? next.dashboardWidgets : [];
      const w = next.dashboardWidgets.find(x => x.id === chk.dataset.widgetToggle);
      if (w) w.enabled = chk.checked;
      await ctx.saveSettings(next, { silent: true, rerender: false });
    });
  });

  container.querySelectorAll('[data-widget-title]').forEach(inp => {
    inp.addEventListener('change', async () => {
      const next = structuredClone(ctx.state.settings);
      next.dashboardWidgets = Array.isArray(next.dashboardWidgets) ? next.dashboardWidgets : [];
      const w = next.dashboardWidgets.find(x => x.id === inp.dataset.widgetTitle);
      if (w) w.title = inp.value.trim() || w.id;
      await ctx.saveSettings(next, { silent: true, rerender: false });
    });
  });

  container.querySelectorAll('[data-widget-span]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const next = structuredClone(ctx.state.settings);
      next.dashboardWidgets = Array.isArray(next.dashboardWidgets) ? next.dashboardWidgets : [];
      const w = next.dashboardWidgets.find(x => x.id === btn.dataset.widgetSpan);
      if (w) w.span = w.span === 2 ? 1 : 2;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderSettings(container, ctx);
    });
  });

  container.querySelectorAll('[data-widget-move]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const id = btn.dataset.id || btn.dataset.widgetMove;
      const dir = Number(btn.dataset.dir);
      const next = structuredClone(ctx.state.settings);
      const ordered = [...(next.dashboardWidgets || [])].sort((a, b) => (a.order ?? 0) - (b.order ?? 0));
      const idx = ordered.findIndex(w => w.id === id);
      const swapIdx = idx + dir;
      if (idx < 0 || swapIdx < 0 || swapIdx >= ordered.length) return;
      [ordered[idx], ordered[swapIdx]] = [ordered[swapIdx], ordered[idx]];
      ordered.forEach((w, i) => { w.order = i; });
      next.dashboardWidgets = ordered;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderSettings(container, ctx);
    });
  });

  // GitHub Auto-Updater Controls
  container.querySelector('#chk-auto-check-updates')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.autoCheckUpdates = Boolean(e.target.checked);
    await ctx.saveSettings(next, { silent: true, rerender: false });
    ctx.notify(
      next.autoCheckUpdates
        ? ctx.t('Automatische Update-Prüfung aktiviert', 'Automatic update checking enabled')
        : ctx.t('Automatische Update-Prüfung deaktiviert', 'Automatic update checking disabled'),
      'info'
    );
  });

  container.querySelector('#chk-auto-install-updates')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.autoInstallUpdates = Boolean(e.target.checked);
    await ctx.saveSettings(next, { silent: true, rerender: false });
    ctx.notify(
      next.autoInstallUpdates
        ? ctx.t('Automatisches Update aktiviert', 'Auto-update enabled')
        : ctx.t('Automatisches Update deaktiviert (manuelle Installation)', 'Auto-update disabled (manual install)'),
      'info'
    );
  });

  container.querySelector('[data-action="open-patcher"]')?.addEventListener('click', () => {
    if (typeof ctx.openPatcherModal === 'function') {
      ctx.openPatcherModal();
    } else {
      ctx.notify(ctx.t('Patcher-Fenster wird geladen…', 'Loading Patcher window…'), 'info');
    }
  });

  container.querySelector('[data-action="check-updates"]')?.addEventListener('click', async () => {
    try {
      const res = await ctx.api.checkUpdate(false);
      ctx.state.updateStatus = res;
      renderSettings(container, ctx);
      if (res?.updateAvailable) {
        ctx.notify(ctx.t(`Neue Version v${res.latestVersion} gefunden!`, `New version v${res.latestVersion} found!`), 'success');
      } else if (res?.state === 'error') {
        ctx.notify(res.error || res.lastError || ctx.t('Update-Prüfung fehlgeschlagen', 'Update check failed'), 'error');
      } else {
        ctx.notify(ctx.t(`AetherLog v${res?.currentVersion || '7.20.0'} ist auf dem neuesten Stand.`, `AetherLog v${res?.currentVersion || '7.20.0'} is up to date.`), 'success');
      }
    } catch (err) {
      ctx.notify(err?.message || String(err), 'error');
    }
  });

  container.querySelector('[data-action="install-update"]')?.addEventListener('click', async () => {
    try {
      const res = await ctx.api.installUpdate();
      ctx.state.updateStatus = res;
      renderSettings(container, ctx);
      if (res?.state === 'error') {
        ctx.notify(res.error || ctx.t('Update fehlgeschlagen', 'Update failed'), 'error');
      } else {
        ctx.notify(ctx.t('Update wird installiert — AetherLog startet gleich neu…', 'Installing update — AetherLog will restart shortly…'), 'success');
      }
    } catch (err) {
      ctx.notify(err?.message || String(err), 'error');
    }
  });

  container.querySelector('[data-action="replay-tour"]')?.addEventListener('click', () => {
    ctx.startGuidedTour?.({ skipAsk: true });
  });

  container.querySelector('[data-action="launch-setup-wizard"]')?.addEventListener('click', () => {
    if (typeof ctx.startSetupWizard === 'function') {
      ctx.startSetupWizard();
    } else {
      ctx.startGuidedTour?.({ skipAsk: true });
    }
  });

  // Profile Export / Import & Reset
  container.querySelector('[data-action="export-profile"]')?.addEventListener('click', async () => {
    try {
      const bundle = await ctx.api.exportProfile();
      const json = JSON.stringify(bundle, null, 2);
      const blob = new Blob([json], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `aetherlog-profile-${new Date().toISOString().slice(0, 10)}.json`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      ctx.notify(ctx.t('Profil erfolgreich exportiert', 'Profile exported successfully'), 'success');
    } catch (err) {
      ctx.notify(err.message, 'error');
    }
  });

  const fileInput = container.querySelector('#inp-import-file');
  if (fileInput) {
    fileInput.addEventListener('change', async () => {
      const file = fileInput.files?.[0];
      if (!file) return;
      try {
        const text = await file.text();
        const ta = container.querySelector('#inp-import-json');
        if (ta) ta.value = text;
      } catch (err) {
        ctx.notify(ctx.t(`Datei konnte nicht gelesen werden: ${err?.message || err}`, `Failed to read file: ${err?.message || err}`), 'error');
      }
    });
  }

  container.querySelector('[data-action="import-profile"]')?.addEventListener('click', async () => {
    const raw = container.querySelector('#inp-import-json')?.value?.trim();
    if (!raw) {
      ctx.notify(ctx.t('Bitte zuerst eine JSON-Datei wählen oder einfügen.', 'Please select or paste a JSON profile first.'), 'warn');
      return;
    }
    try {
      const parsed = JSON.parse(raw);
      await ctx.api.importProfile(parsed);
      await ctx.refreshAll();
      ctx.notify(ctx.t('Profil importiert & angewendet!', 'Profile imported & applied!'), 'success');
    } catch (err) {
      ctx.notify(ctx.t(`Import fehlgeschlagen: ${err.message}`, `Import failed: ${err.message}`), 'error');
    }
  });

  container.querySelector('[data-action="reset-settings"]')?.addEventListener('click', async () => {
    const ok = window.confirm(ctx.t(
      'Wirklich alle Einstellungen auf die Werkseinstellungen zurücksetzen?',
      'Really reset all settings back to factory defaults?'
    ));
    if (!ok) return;
    try {
      const reset = await ctx.api.resetSettings();
      if (reset) {
        ctx.state.settings = reset;
        applyTheme(reset);
      }
      await ctx.refreshAll();
      ctx.notify(ctx.t('Einstellungen zurückgesetzt', 'Settings reset to defaults'), 'info');
    } catch (err) {
      ctx.notify(err.message, 'error');
    }
  });
}
